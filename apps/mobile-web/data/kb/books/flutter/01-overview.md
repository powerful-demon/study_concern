Flutter 是 Google 开源的跨平台 UI 工具包，但它和「用 WebView 套壳」「用原生组件桥接」的方案完全不同：**它自带渲染引擎，自己把每一个像素画出来。**

理解这一点，就能解释 Flutter 的很多「奇怪」设计：为什么组件长得不像原生控件、为什么一切皆 Widget、为什么调试时能看到三棵树。

## 它到底解决了什么问题

做跨平台应用，市面上有三条路：

| 方案 | 代表 | 原理 | 优点 | 代价 |
| --- | --- | --- | --- | --- |
| WebView 套壳 | Cordova、早期的 uni-app | 用浏览器渲染 HTML | 一套代码、生态成熟 | 性能与手势体验差，做不到真正的原生质感 |
| 桥接原生控件 | React Native | JS 控制原生组件 | 观感原生 | 每个组件的桥接都有开销，跨平台一致性依赖第三方 |
| 自绘渲染 | **Flutter** | 自带引擎，用 Dart 直接绘制 | 两端像素级一致、动画流畅、不依赖平台控件 | 包体更大、需要学新的布局心智 |

Flutter 走的是第三条路：`widget` 只是描述，真正的绘制由 Skia / Impeller 引擎完成。所以 iOS 和 Android 上同一份代码出来的界面**完全一致**，动画可以在每个平台都跑到 60/120 fps。

::: key 一句话概括
**Flutter = 自绘引擎 + 声明式可组合 Widget + Dart 运行时。** 你写的是「界面应该长什么样」，而不是「怎么一步步改界面」。
:::

## 三层架构

```text title="Flutter 的三层"
Framework 层（Dart）：Widgets、Material/Cupertino、动画、手势、渲染管线
  ├── widgets 层：可组合的 Widget
  ├── rendering 层：RenderObject（布局与绘制）
  └── foundation 层：Key、BuildContext、InheritedWidget
Engine 层（C++）：Impeller / Skia 光栅化、文本排版、Dart VM、平台通道
Embedder 层（各平台）：把引擎嵌入 Android/iOS/macOS/Windows/Linux 的宿主
```

日常开发几乎都在 Framework 层；遇到性能问题才需要往 rendering 层看；Engine 与 Embedder 基本不用碰。

## 3.50 你可能不知道的几个变化

Flutter 的版本节奏是「约每个月一个稳定版」，2026 年 11 月发布的是 **3.50**（配 Dart 3.14）。几个会影响现有项目的变化：

| 变化 | 说明 |
| --- | --- |
| Material / Cupertino 拆成独立包 | 内置的 `package:flutter/material.dart` 已**正式废弃**，改用 `package:material_ui` 与 `package:cupertino_ui` |
| 原生互操作稳定 | 可以直接在 Dart 与平台原生 API 之间调用，不再强依赖平台通道的序列化开销 |
| Web 端性能提升 | Safari / Firefox 上的 WebAssembly 路径提速，并使用浏览器原生文本布局 |
| Impeller 成为默认 | iOS 上只有 Impeller，Android 上较新设备默认使用，逐步取代 Skia |
| Dart 3 的语言特性 | records、模式匹配、sealed class、dot shorthands 等，新代码应该直接用 |

```bash title="迁移到独立的 Material 包"
dart fix --apply --code=migrate_design_widgets
```

```dart title="迁移前后"
// 迁移前（3.50 起废弃，但暂未移除）
import 'package:flutter/material.dart';

// 迁移后
import 'package:material_ui/material_ui.dart';
```

::: tip 本手册的写法
为了与大量现有资料和包保持兼容，示例仍以 `package:flutter/material.dart` 为主。如果你在 3.50 之后新建项目，建议直接使用 `material_ui`，并把第 06 章的说明作为迁移指南。
:::

## 一切皆 Widget

Flutter 的界面由 Widget 组合而成。**布局、样式、间距甚至手势都是 Widget**：

```dart title="一个页面的组合"
import 'package:flutter/material.dart';

class ProfilePage extends StatelessWidget {
  const ProfilePage({super.key, required this.name});

  final String name;

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('个人资料')),
      body: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            CircleAvatar(child: Text(name.characters.first)),
            const SizedBox(height: 12),
            Text(name, style: Theme.of(context).textTheme.titleLarge),
            const SizedBox(height: 24),
            const FilledButton(onPressed: null, child: Text('编辑')),
          ],
        ),
      ),
    );
  }
}
```

没有「样式对象」单独存在，`Padding` 是一个 Widget，`SizedBox` 是一个 Widget，`Center` 也是一个 Widget。**嵌套就是布局**，这也是为什么 Flutter 代码看起来「一层套一层」。

## Widget 不可变

Widget 是**描述**，不是**对象**。它不可变，状态变化时你重新构建一棵新的 Widget 树，框架对比差异后更新真正的渲染树。

这带来两个重要结论：

1. **重建 Widget 很便宜**，不要为了「减少重建」写复杂的缓存逻辑；
2. **`const` 构造函数很值钱**，能跳过重建，是 Flutter 里最有效的性能优化之一。

```dart title="const 的差别"
// 每次 build 都创建新实例
const label = Text('确定');

// 用 const 构造，编译期就确定，可以真正复用于不同 rebuild
const price = Text('¥99', style: TextStyle(fontWeight: FontWeight.w600));
```

## 状态：什么时候用 StatefulWidget

| 场景 | 选择 |
| --- | --- |
| 纯展示，只依赖传入参数 | `StatelessWidget` |
| 组件内部有会变的 UI 状态 | `StatefulWidget` + `setState` |
| 跨多个页面共享的状态 | 状态管理库（第 07 章） |
| 来自服务端的数据 | 数据层 + 异步状态管理 |

判断标准很简单：**「这个变化会不会影响其他组件」**。只影响自己就用 `setState`，影响别人再考虑更重的方案。

## 适合什么项目

**适合：**

- 一套代码做 iOS + Android，且两边要求一致的视觉；
- 需要复杂动画、自绘图表、高度定制 UI 的应用；
- 同时要出桌面端（Windows / macOS / Linux）或 Web 的应用；
- 中小团队想用一份人力覆盖多端；
- 已有 Dart / Flutter 经验、或团队愿意接受一次学习成本。

**要谨慎：**

- 极度依赖平台原生控件与行为（例如系统级的手势、控件外观适配）；
- 包体大小极其敏感（Flutter 应用基础体积比纯原生大约几 MB 到十几 MB）；
- 需要大量原生 SDK（支付、地图、推送）但缺少成熟插件的领域，要评估自研成本；
- 对首屏冷启动时间要求极致且设备很老（需要针对性优化）。

## 和 React Native、原生、Compose 的对比

| 维度 | Flutter | React Native | 原生 | Compose Multiplatform |
| --- | --- | --- | --- | --- |
| 渲染方式 | 自绘 | 原生控件桥接（新架构改进） | 平台原生 | 自绘（Skia） |
| 跨平台一致性 | 最高 | 中 | 无 | 高 |
| 语言 | Dart | JS/TS | Kotlin / Swift | Kotlin |
| 生态 | 大，插件多 | 很大 | 平台原生 | 成长中 |
| 上手成本 | 中 | 中（会 React 更快） | 高（要学两端） | 中（会 Kotlin） |

选型没有标准答案，但有两条务实建议：**团队已有 Dart/Flutter 能力就直接用**；**如果 App 主要靠原生 SDK 能力，并且两端都有原生团队，纯原生往往更省心**。

## 这本手册怎么读

全书 20 章，分七个部分：

- **起步（1–3）**：认识框架、装好环境、掌握必要的 Dart；
- **Widget 与布局（4–6）**：三棵树、布局约束、Material/Cupertino；
- **状态与渲染（7–9）**：状态管理、渲染原理与性能、异步与 isolate；
- **工程能力（10–13）**：路由、表单与动画、本地存储、网络；
- **平台与网络（14–15）**：原生互操作、测试与调试；
- **质量与交付（16–18）**：发布、无障碍与国际化、桌面与 Web；
- **实战（19–20）**：项目架构与工程化、避坑与面试。

建议先读 4–5 章。Flutter 里最常见的「布局溢出」「为什么不更新」，答案都在 Widget 生命周期和布局约束里。

::: tip 需要的前置知识
读下去需要：任意一门 OOP 语言基础（Java/Kotlin/TS 都行）、了解异步与回调。Dart 会在第 3 章从 Flutter 用得到的角度讲一遍，不需要提前学。
:::

## 小结

- Flutter 是自绘渲染的跨平台工具包，界面由 Widget 组合而成；
- 三层架构：Framework（Dart）→ Engine（渲染引擎）→ Embedder（平台宿主）；
- 3.50 的要点：Material/Cupertino 拆成独立包、原生互操作稳定、Impeller 成为默认；
- Widget 不可变、重建成本低，`const` 是最有效的优化；
- 局部状态用 `setState`，跨页面共享才需要状态管理库；
- 适合需要多端一致视觉与复杂动画的应用，包体与原生 SDK 依赖是主要成本。

下一章从零把环境装好，创建第一个 Flutter 项目。
