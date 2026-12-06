Flutter 的跨平台优势在桌面和 Web 上最容易被低估：同一份代码能上 Windows、macOS、Linux 和浏览器。但「能跑」和「好用」之间，差着一份平台差异清单。

## 平台支持现状

| 平台 | 状态 | 说明 |
| --- | --- | --- |
| Android / iOS | 一等公民 | 默认目标 |
| Web | 一等公民，生产可用 | 3.50 提升 WebAssembly 与文本布局性能 |
| Windows | 稳定 | 桌面端大量使用 |
| macOS | 稳定 | 需要 Xcode 构建与签名 |
| Linux | 稳定 | 依赖 GTK |
| 嵌入式 | 部分场景 | 需要自定义 embedder |

```bash title="启用桌面支持"
flutter config --enable-windows-desktop
flutter config --enable-macos-desktop
flutter config --enable-linux-desktop
flutter config --enable-web
flutter create --platforms=windows,macos,linux,web .
```

最后一条命令会给已有项目补上桌面与 Web 目录。

## Flutter Web 的渲染模式

Web 上有两种主要渲染方式：

| 模式 | 原理 | 优点 | 缺点 |
| --- | --- | --- | --- |
| CanvasKit | 下载 WebAssembly 渲染引擎，自绘 Canvas | 与移动端像素一致、动画流畅 | 首次加载较大 |
| HTML（Legacy） | 用 DOM 渲染 | 首屏轻 | 性能与一致性差，已不推荐 |

```bash title="指定渲染方式"
flutter build web --wasm
flutter build web --web-renderer canvaskit
```

3.50 之前用 `--web-renderer html` 还能跑，现在它已经不是推荐选项。**新项目直接接受 CanvasKit**，并在首屏做加载优化（见下）。

::: tip WASM 的收益
`--wasm` 会编译成 WebAssembly，在 Safari / Firefox 上性能和一致性明显更好。但某些浏览器会回退到 JS，且部分插件还不支持 WASM，**上之前要先验证依赖**。
:::

## Web 端的加载优化

Flutter Web 首屏要下载引擎与业务代码，体积比普通网页大得多。几个有效手段：

```text title="首屏优化清单"
- flutter build web --release --tree-shake-icons   # 剔除没用到的图标
- 首屏尽量少依赖，用 deferred import 延迟加载
- 用 loading / 骨架 HTML 占位，避免白屏
- 静态资源走 CDN 并开启 gzip / brotli
- 只在需要 SEO 的页面配 SSR / 预渲染（Flutter Web 本身不适合做 SEO）
```

```dart title="延迟加载重页面"
import 'package:go_router/go_router.dart';

final router = GoRouter(
  routes: [
    GoRoute(
      path: '/heavy',
      builder: (context, state) => const LoadingPage(),
      routes: const [],
      pageBuilder: (context, state) => NoTransitionPage(
        child: _HeavyLoader(),
      ),
    ),
  ],
);
```

更直接的做法是拆分入口：`main.dart` 只负责最小启动，重功能放到用户第一次进入时再加载。

::: warn Flutter Web 不适合 SEO 站
搜索引擎能看到的是 Canvas，而不是 DOM。需要被搜索引擎索引的页面，用普通 Web 技术栈或服务端渲染的方案，Flutter 更适合「Web 应用」而不是「内容网站」。
:::

## 桌面端：窗口与菜单

```yaml title="pubspec.yaml"
dependencies:
  window_manager: ^0.4.0
  flutter_acrylic: ^1.1.4
```

```dart title="lib/main.dart（桌面窗口）"
import 'package:window_manager/window_manager.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();

  if (Platform.isWindows || Platform.isLinux || Platform.isMacOS) {
    await windowManager.ensureInitialized();

    const options = WindowOptions(
      size: Size(1280, 800),
      minimumSize: Size(960, 640),
      center: true,
      title: 'My App',
    );
    await windowManager.waitUntilReadyToShow(options, () async {
      await windowManager.show();
      await windowManager.focus();
    });
  }

  runApp(const MyApp());
}
```

桌面端还需要注意：

| 项目 | 说明 |
| --- | --- |
| 快捷键 | `Shortcuts` + `Actions` 或 `Focus` 处理 Ctrl/Cmd |
| 右键菜单 | `contextMenuBuilder` 或自绘 `Overlay` |
| 鼠标悬停 | `MouseRegion`、`InkWell` 的 hover 效果 |
| 滚动 | 桌面习惯用鼠标滚轮与拖拽滚动条 |
| 窗口关闭 | 拦截 `onWindowClose` 做「是否保存」确认 |

## 与移动端的差异清单

| 维度 | 移动端 | 桌面 / Web |
| --- | --- | --- |
| 输入 | 触屏、软键盘 | 鼠标、物理键盘 |
| 尺寸 | 固定竖屏 | 可缩放、多窗口 |
| 返回 | 系统返回键 | 浏览器后退、Esc |
| 性能 | GPU 受限 | 内存更充裕，但窗口管理更多 |
| 字体渲染 | 平台字体 | 需要内置字体保证一致 |
| 权限 | 系统弹窗 | 桌面按操作系统能力不同 |

```dart title="按平台分支的布局"
final isDesktop = MediaQuery.sizeOf(context).width >= 900;

return Scaffold(
  body: Row(
    children: [
      if (isDesktop) const NavigationRail(destinations: []),
      Expanded(child: childForRoute),
    ],
  ),
);
```

## 桌面与 Web 的坑

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| Web 上 `dart:io` 报错 | 浏览器没有文件系统 | 用 `universal_io` 或条件导入 |
| 中文显示成方块 | 字体没内置 | 打包中文字体并设置 `fontFamilyFallback` |
| Web 刷新 404 | 路由没有回退到 `index.html` | 服务器配置 SPA fallback |
| 桌面启动白屏 | 窗口尺寸为 0 | 用 `window_manager` 设置初始尺寸 |
| 键盘事件收不到 | 组件没有焦点 | 用 `Focus` 或 `Shortcuts` 包住 |
| 网页上滚动卡 | 与其他滚动容器冲突 | 检查 HTML 模板与渲染模式 |

```bash title="构建命令"
flutter build windows --release
flutter build macos --release
flutter build linux --release
flutter build web --release --wasm
```

## 小结

- 一份代码覆盖移动、桌面、Web，但行为差异要逐项处理；
- Web 用 CanvasKit / WASM 自绘，做的是「Web 应用」而不是 SEO 网站；
- 首屏优化靠树摇、延迟加载、CDN 与占位骨架；
- 桌面端用 `window_manager` 控制窗口，注意快捷键、右键菜单与关闭确认；
- 用宽度断点做布局分支，而不是硬编码平台判断；
- `dart:io` 在 Web 上不可用，用条件导入或 `universal_io`。

下一章讲项目架构与工程化，把零散知识组织成能长期维护的结构。
