这一章是查漏补缺用的。前半部分是真实项目里反复出现的坑，中间是面试常问的问题，最后一页是速查表。

## 20 个高频坑

### Widget 与状态

**1. 在 `build` 里调用 `setState` 或启动请求。** 每次重建都会触发，形成死循环或重复请求。放到 `initState` 或状态管理里。

**2. async 之后直接用 `context`。** 页面可能已销毁，报「deactivated widget」。先用 `if (!context.mounted) return;`。

**3. 忘记 `dispose` `TextEditingController` / `AnimationController` / `FocusNode`。** 内存泄漏，测试里会报错。

**4. 在列表里用 index 当 `key`。** 重排或删除后状态错位。用业务 ID 作为 `ValueKey`。

**5. 整页 `setState`。** 一改就重建整棵树，卡顿。把变化下沉到小组件，多用 `const`。

### 布局

**6. `RenderFlex overflowed` 黄黑条。** Row/Column 溢出。用 `Expanded`、`Flexible`、`Wrap`，或放进可滚动容器。

**7. 在 `ListView` 里用 `Expanded`。** 高度无界，报错。给固定高度或用 `shrinkWrap`（注意性能）。

**8. 写死像素尺寸。** 小屏截断、大屏浪费。用断点、`LayoutBuilder`、`FractionallySizedBox`。

### 渲染与性能

**9. 用 debug 模式测性能。** debug 是 JIT，慢好几倍。用 `--profile` 在真机上测。

**10. 列表不用 `builder`。** 一次性构建全部项，内存与首帧都受影响。

**11. 大图不限制解码尺寸。** 内存暴涨甚至 OOM。用 `cacheWidth` / `cacheHeight`。

**12. 在主 isolate 解析大 JSON。** 首屏卡顿。用 `compute` 移到 isolate。

### 数据与网络

**13. 把 token 存在 `SharedPreferences`。** 明文可读。用 `flutter_secure_storage`。

**14. 请求没有超时与取消。** 页面销毁后回调仍执行。配 `timeout` 与 `CancelToken`。

**15. 在 `redirect` 里做异步判断。** go_router 的 redirect 是同步的，必须提前把登录态读进内存。

### 工程与发布

**16. 混淆后不保留符号表。** 线上崩溃只能看到 `a1`、`b2`。每次发布都归档 `--split-debug-info` 的产物。

**17. 用热更新下发功能。** 违反商店政策，有下架风险。改用服务端开关。

**18. `pubspec.lock` 没提交。** 不同机器装出不同版本，出现「我这儿好的」。应用项目必须提交。

**19. 权限只在 Dart 侧申请。** 原生 `AndroidManifest` / `Info.plist` 没声明，审核或运行时报错。

**20. 升级 Flutter 版本后直接发布。** 3.50 起 Material/Cupertino 已废弃，先跑 `dart fix` 与回归测试。

::: tip 怎么避免这些坑
靠工具：`flutter analyze`、`flutter test`、DevTools 三件套，加上 CI 里的 format / analyze / test。把检查放进流水线，比背清单有效。
:::

## 面试题

### 基础

**Q：Flutter 和 React Native 的区别？**

Flutter 自带渲染引擎自绘 UI，跨平台一致性最高；React Native 通过桥接调用原生控件，观感更原生但性能与一致性受桥接影响。Flutter 用 Dart，RN 用 JS/TS。

**Q：Widget、Element、RenderObject 的关系？**

Widget 是不可变的配置描述；Element 是 Widget 在树上的实例，持有 State 并管理子树；RenderObject 负责布局与绘制。重建时对比 Widget 并复用 Element。

**Q：StatelessWidget 和 StatefulWidget 的区别？**

前者无可变状态，重新构建即更新；后者持有一个独立的 `State` 对象，跨重建保存状态，可用 `setState` 触发更新，有完整的生命周期。

**Q：`setState` 做了什么？**

把 State 对应的 Element 标记为脏，触发下一帧重建该子树。不能在 `build` 中调用，也不应该在 `dispose` 之后调用。

**Q：`BuildContext` 是什么？**

Element 的句柄，用来向上查找祖先节点（`Theme.of`、`Navigator.of`、`InheritedWidget`）。它与 Element 生命周期绑定，异步之后要检查 `mounted`。

### 布局与渲染

**Q：Flutter 的布局规则？**

父组件给约束（BoxConstraints），子组件在约束内决定自己的尺寸，父组件再决定子组件的位置。`Unbounded` 会让依赖无限高度的组件报错。

**Q：为什么 Flutter 能保证高帧率？**

自绘渲染 + 预编译着色器（Impeller）避免了运行时着色器编译卡顿；AOT 编译让 Dart 代码执行稳定；渲染管线可以精确分析每帧耗时。

**Q：Impeller 与 Skia 的区别？**

Impeller 在构建时预编译着色器，直接使用 Metal / Vulkan；Skia 在运行时编译，首帧可能卡顿。Impeller 已是 iOS 唯一引擎，Android 上逐步默认。

**Q：`const` 为什么重要？**

`const` 构造的 Widget 是编译期常量，重建时可以复用、跳过 build，是成本最低的性能优化。

### 状态与异步

**Q：状态管理方案怎么选？**

局部用 `setState`；跨页面共享用 Provider / Riverpod；大团队与复杂业务流程用 BLoC；没有「最好」，只有与团队规模与业务复杂度匹配。

**Q：Dart 的 isolate 和线程的区别？**

isolate 有独立内存堆与事件循环，不共享内存，只能通过消息通信；线程通常共享内存。Dart 用 isolate 规避了锁竞争。

**Q：CPU 密集任务怎么处理？**

放到 isolate（`compute` 或长期 isolate），避免阻塞主 isolate 的事件循环，导致 UI 掉帧。

**Q：Future 和 Stream 的区别？**

Future 表示单个异步结果；Stream 是随时间推送的多个值，适合搜索建议、WebSocket、传感器等持续数据。

### 工程与发布

**Q：如何减小包体积？**

拆分 ABI、树摇图标、压缩图片、减少依赖、延迟加载重模块、开启混淆与资源裁剪。

**Q：Flutter 应用怎么做热更新？**

商店政策基本禁止动态下发可执行代码。合规替代方案是服务端配置开关控制功能显隐，代码修复走加急审核。

**Q：Widget 测试怎么写？**

用 `tester.pumpWidget` 挂载、`find.byKey`/`find.text` 定位、`tester.tap`/`enterText` 交互、`pumpAndSettle` 等待，断言用 `expect`。数据层要 mock。

## 速查表

### 常用命令

```bash title="日常命令"
flutter create my_app
flutter run -d chrome
flutter run --profile
flutter pub get
flutter analyze
flutter test
dart format lib
flutter build appbundle --release
flutter build apk --split-per-abi
flutter clean
```

### 核心 Widget

| 用途 | Widget |
| --- | --- |
| 页面骨架 | `Scaffold`、`SafeArea` |
| 布局 | `Row`、`Column`、`Stack`、`Wrap`、`Expanded` |
| 间距 | `Padding`、`SizedBox`、`Spacer` |
| 列表 | `ListView.builder`、`GridView.builder` |
| 滚动 | `SingleChildScrollView`、`CustomScrollView` |
| 输入 | `TextField`、`TextFormField` |
| 弹层 | `showDialog`、`showModalBottomSheet` |
| 动画 | `AnimatedContainer`、`AnimationController`、`Hero` |

### 生命周期

```text title="State 生命周期"
createState
 → initState
 → didChangeDependencies
 → build
 → didUpdateWidget（父重建时）
 → setState → build
 → deactivate
 → dispose
```

### 常见错误对照

| 报错 | 处理 |
| --- | --- |
| RenderFlex overflowed | `Expanded` / `Wrap` / 滚动 |
| setState() called after dispose | 检查 `mounted` |
| Null check operator on null | 先判空 |
| No Directionality found | 用 `MaterialApp` 包裹 |
| Deactivated widget's ancestor | async 后用 `context.mounted` |
| Asset not found | 检查 pubspec 与路径 |

## 写在最后

Flutter 的知识点不算多，难的是把「Widget 不可变 → 布局约束 → 状态归属 → 渲染性能」这条线打通。

如果你能独立完成下面这件事，这本手册的内容就算真正掌握了：

> 用 Flutter 做一个带登录、列表分页、表单校验、状态管理、路由与本地缓存的应用，并且能解释「为什么这样布局」「为什么这样放状态」「为什么这个页面流畅」，最后打包上架。

从第 1 章读到这里，你已经有了全部素材。剩下的就是动手。
