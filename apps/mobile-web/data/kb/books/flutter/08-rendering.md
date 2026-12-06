`flutter run` 在手机上跑得还行，一进 release 就卡；或者列表滚动时掉帧，但代码看起来「没什么问题」。这类问题需要理解渲染管线：一帧是怎么从 Widget 变成像素的。

## 一帧的生命周期

```text title="从 build 到上屏"
用户操作 / 状态变化
  → setState 标记脏
  → 下一帧：Build（build/build 方法）
  → Layout（RenderObject 计算尺寸与位置）
  → Paint（生成 Layer 的绘制指令）
  → Compositing（合成图层）
  → Raster（Impeller/Skia 光栅化成像素）
  → 交给 GPU 显示
```

Android 上一帧的预算是 **16.6ms**（60Hz）或 **8.3ms**（120Hz）。超了就会掉帧。

DevTools 的 Performance 面板会把每一帧拆成 **UI 线程**（Build/Layout/Paint）和 **Raster 线程**（GPU 光栅化）两段：

| 症状 | 含义 | 方向 |
| --- | --- | --- |
| UI 线程超时 | build/layout/paint 太重 | 减少重建、减少嵌套、用 `const` |
| Raster 线程超时 | 绘制过于复杂 | 减少透明层、阴影、裁剪、大图 |
| 两者都正常但仍卡 | 主线程被 Dart 计算或 IO 堵住 | 移到 isolate |

## 三棵树再讲一次

| 树 | 节点 | 可变性 | 职责 |
| --- | --- | --- | --- |
| Widget | `StatelessWidget`/`StatefulWidget` | 不可变 | 描述「应该长什么样」 |
| Element | 对应一个 Widget 的实例 | 可变 | 持有 State、管理子树、决定复用 |
| RenderObject | `RenderBox` 等 | 可变 | 真正做布局与绘制 |

重建时 Flutter 对比新旧 Widget，能复用的 Element 保留，不可用的重建。**`key` 的作用就是告诉框架「这个 Element 对应哪个 Widget」**，列表重排、表单切换时没写对 key 会导致状态错位。

## 减少重建

第一原则：**能 `const` 就 `const`**。

```dart title="让不变化的子树变成 const"
Widget build(BuildContext context) {
  return Column(
    children: [
      const AppHeader(),          // 不受状态影响，const 避免重建
      Text(_counter.toString()),  // 只有这一小块变
      const Spacer(),
    ],
  );
}
```

第二个原则：**把变化的范围缩小**。整页 `setState` 会让整页重建，把变化的部分抽成一个小组件：

```dart title="变化下沉到叶子"
class CounterText extends StatelessWidget {
  const CounterText({super.key, required this.value});

  final int value;

  @override
  Widget build(BuildContext context) => Text('$value');
}
```

第三个原则：**列表用 `builder`**。`ListView(children: [...])` 会一次性构建全部；`ListView.builder` 只构建可见范围。

```dart title="长列表用 builder"
ListView.builder(
  itemCount: items.length,
  itemExtent: 64,               // 固定高度能让滚动更快
  itemBuilder: (context, i) => ItemTile(item: items[i]),
);
```

::: tip 给列表项固定高度
`itemExtent` 能避免每帧测量所有项的高度，对长列表的滚动性能提升明显。如果高度不固定，至少给 `prototypeItem`。
:::

## 绘制层面的优化

| 问题 | 原因 | 优化 |
| --- | --- | --- |
| 大量阴影 | 阴影要额外绘制与模糊 | 用 `Card` 的 elevation 而不是手画多层 `BoxShadow` |
| 大范围裁剪 | `ClipRRect` 嵌套 | 减少嵌套，或用 `Clip.antiAlias` 而非 `hardEdge` |
| 半透明叠层 | 合成代价高 | 尽量不叠 `Opacity`，用颜色 alpha 代替 |
| 背景大图 | 每帧采样 | 压缩尺寸，加 `cacheWidth` / `cacheHeight` |
| 复杂自绘 | `CustomPainter` 每帧重画 | 加 `shouldRepaint` 判断，必要时用 `RepaintBoundary` |

```dart title="限制图片解码尺寸"
Image.network(
  url,
  cacheWidth: 600,     // 只解码到显示需要的尺寸，省内存
  fit: BoxFit.cover,
);
```

`RepaintBoundary` 在列表项、动画区域周围使用，可以把某块单独合成，减少重绘范围——但要适度，滥用会反而增加合成开销。

## Impeller 的意义

Flutter 长期使用 Skia 作为渲染引擎，3.50 之后 **Impeller 成为默认**：

| | Skia | Impeller |
| --- | --- | --- |
| 着色器 | 运行时编译，首帧可能卡顿（jank） | 构建时预编译，首帧稳定 |
| 平台 API | 依赖 OpenGL/GPU 驱动 | 直接使用 Metal（iOS）/ Vulkan（Android） |
| 表现 | 老设备兼容好 | 新设备动画更稳 |

**Impeller 最大的收益是消除「首帧卡顿」**——以前列表第一次滚动、页面第一次进入动画时偶发的掉帧，很多是着色器运行时编译造成的。

::: warn 性能测试要用真机
模拟器的 GPU 是软件模拟的，Impeller 的优势在模拟器上体现不出来，甚至更慢。测性能一律用真机 + `--profile`。
:::

## 数据与渲染

- **图片**：优先 `Image.asset`（本地）与 `cached_network_image`（远程带缓存），限制解码尺寸；
- **字体**：用 `fontFamily` 与 `fontFamilyFallback`，避免每个 Text 单独指定；
- **长文本**：`Text` 会自动断行，但 `maxLines` + `overflow` 能减少测量开销；
- **动画**：用 `AnimatedXxx`/`AnimationController` 而不是在每帧 `setState` 改数值。

## 测量工具

```text title="常用的观测手段"
flutter run --profile                    # 真机 profile 模式
flutter run --trace-startup              # 记录启动时间线
flutter build apk --analyze-size         # 看包体构成
```

| 工具 | 看什么 |
| --- | --- |
| DevTools Performance | 每帧 UI / Raster 耗时 |
| DevTools Widget Inspector | 组件树与重建情况 |
| DevTools Memory | 堆内存、图片缓存、泄漏 |
| `flutter run --trace-startup` | 冷启动各阶段耗时 |
| Integration Test + `traceAction` | 自动化性能回归 |

## 启动时间

冷启动时间由几部分组成：

| 阶段 | 影响 | 优化 |
| --- | --- | --- |
| 引擎初始化 | 固定开销 | 升级 Flutter、开启 AOT |
| 首帧渲染 | 依赖首屏复杂度 | 首屏简化、延迟加载非关键内容 |
| 依赖初始化 | 网络、数据库、广告 SDK | 懒加载、并行初始化、骨架屏 |

一个有效的技巧是 **先把骨架屏画出来**，再异步初始化重依赖，让用户感知更早。

## 小结

- 一帧分 UI 线程与 Raster 线程，先判断是哪边超时；
- 三棵树决定复用，`key` 影响状态是否正确；
- `const`、缩小重建范围、列表 `builder` 是最有效的三个优化；
- 绘制级问题看阴影、裁剪、透明度、图片解码尺寸；
- Impeller 默认后首帧更稳，但性能测试必须用真机；
- 启动时间优先做骨架屏 + 懒加载。

下一章讲异步与并发：Dart 的单线程模型与 isolate。
