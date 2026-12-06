Flutter 的测试比很多人以为的简单：`flutter_test` 自带 `WidgetTester`，能在没有设备的情况下渲染整个应用、断言界面、模拟点击与输入。这一章讲分工、写法与调试。

## 测试分层

| 层 | 测什么 | 工具 | 速度 |
| --- | --- | --- | --- |
| 单元测试 | 纯函数、模型、状态逻辑 | `test` / `flutter_test` | 毫秒级 |
| Widget 测试 | 页面渲染、交互、状态变化 | `WidgetTester` | 秒级 |
| 集成测试 | 真实设备上的端到端流程 | `integration_test` | 分钟级 |
| Golden 测试 | 像素级视觉回归 | `matchesGoldenFile` | 秒级 |

建议比例：大量单元 + 适量 Widget + 少量关键路径集成。

## 单元测试

```dart title="test/cart_test.dart"
import 'package:flutter_test/flutter_test.dart';
import 'package:my_app/cart.dart';

void main() {
  group('Cart', () {
    test('加入同一商品会累加数量', () {
      final cart = Cart();
      cart.add('sku-1');
      cart.add('sku-1');

      expect(cart.items['sku-1'], 2);
    });

    test('总价包含折扣', () {
      final cart = Cart()..add('sku-1', price: 100);
      expect(cart.total, 90);
    });
  });
}
```

```bash title="运行"
flutter test
flutter test test/cart_test.dart
flutter test --coverage
```

## Widget 测试

```dart title="test/counter_test.dart"
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:my_app/counter.dart';

void main() {
  testWidgets('点击按钮后计数增加', (tester) async {
    await tester.pumpWidget(
      const MaterialApp(home: CounterPage()),
    );

    expect(find.text('0'), findsOneWidget);

    await tester.tap(find.byIcon(Icons.add));
    await tester.pump();          // 处理一次 setState

    expect(find.text('1'), findsOneWidget);
  });
}
```

关键 API：

| API | 作用 |
| --- | --- |
| `pumpWidget` | 挂载一棵 Widget 树 |
| `pump()` | 触发一帧 |
| `pumpAndSettle()` | 持续渲染直到没有动画 |
| `find.text` / `find.byKey` / `find.byType` | 查找 |
| `tester.tap` / `enterText` / `drag` | 交互 |
| `tester.binding.setSurfaceSize` | 设置屏幕尺寸 |

```dart title="带异步的数据加载"
testWidgets('加载完成后显示列表', (tester) async {
  await tester.pumpWidget(
    ProviderScope(
      overrides: [ordersRepoProvider.overrideWithValue(FakeOrdersRepo())],
      child: const MaterialApp(home: OrderListPage()),
    ),
  );

  expect(find.byType(CircularProgressIndicator), findsOneWidget);

  await tester.pumpAndSettle();   // 等异步数据回来

  expect(find.text('订单 A'), findsOneWidget);
});
```

::: warn 网络请求不要真的发出去
Widget 测试里应该 mock 掉数据层。`tester.pumpAndSettle()` 遇到一直转的动画会超时，加载中的测试用 `pump(Duration(milliseconds: 300))` 手动推进。
:::

## 定位与可测试性

- 用 `find.byKey(const Key('submit'))` 定位交互元素，比按文本定位稳；
- 用 `find.byType` 定位结构，用 `find.text` 定位内容；
- 给关键组件加 `ValueKey`，既方便测试也避免列表状态错位。

## Golden 测试

Golden 测试把渲染结果与一张基准截图逐像素比较：

```dart title="test/golden/card_test.dart"
testWidgets('订单卡片外观不变', (tester) async {
  await tester.pumpWidget(
    MaterialApp(home: Scaffold(body: OrderCard(order: sample))),
  );

  await expectLater(
    find.byType(OrderCard),
    matchesGoldenFile('goldens/order_card.png'),
  );
});
```

```bash title="更新基准图"
flutter test --update-goldens
```

Golden 测试对字体与平台敏感，**在 CI 上要固定同一台环境**，否则每次都会因为字体渲染差异失败。

## 集成测试

```dart title="integration_test/app_test.dart"
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:my_app/main.dart' as app;

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  testWidgets('登录后能看到首页', (tester) async {
    app.main();
    await tester.pumpAndSettle();

    await tester.enterText(find.byKey(const Key('email')), 'ada@example.com');
    await tester.enterText(find.byKey(const Key('pwd')), 'secret123');
    await tester.tap(find.byKey(const Key('login')));
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('home')), findsOneWidget);
  });
}
```

```bash title="在设备上运行"
flutter test integration_test -d <device_id>
```

集成测试只保留**最关键的业务链路**（登录、下单、支付），因为它慢且容易受环境影响。

## 调试工具

| 工具 | 用法 |
| --- | --- |
| 日志 | `debugPrint`（release 不输出）、`print`（慎用） |
| 断点 | VS Code / Android Studio 直接打断点 |
| Widget 检查器 | `flutter run` 按 `w`，或在 DevTools 里 |
| 布局检查 | 检查器里打开「Toggle debug paint」看边距 |
| 性能分析 | DevTools Performance，配合 `--profile` |
| 日志分级 | 用 `logging` 包统一管理 |

```dart title="日志与断言"
import 'package:flutter/foundation.dart';

void load() {
  assert(() {
    debugPrint('仅 debug 模式输出');
    return true;
  }());
}
```

## 常见崩溃

| 报错 | 原因 | 处理 |
| --- | --- | --- |
| `RenderFlex overflowed` | Row/Column 溢出 | 用 `Expanded`、`Flexible`、`Wrap`、滚动 |
| `setState() called after dispose()` | 页面销毁后回调 | 检查 `mounted` |
| `Null check operator used on a null value` | 对 `null!` 强制解包 | 先判空或用 `??` |
| `No Directionality widget found` | 没有 `MaterialApp` 包裹 | 加 `MaterialApp` |
| `Unhandled exception`（无堆栈） | release 混淆 | 保留符号表 |
| 白屏 | 第一个路由异常 | 打开 `debugShowCheckedModeBanner` 并看控制台 |

```dart title="安全地更新状态"
Future<void> load() async {
  final data = await api.fetch();
  if (!mounted) return;     // 页面已销毁，别再 setState
  setState(() => _data = data);
}
```

## 小结

- 分层测试：单元、Widget、Golden、集成，按成本选；
- Widget 测试用 `pumpWidget` + `tap` + `pumpAndSettle`，异步数据要 mock；
- 用 `Key` 定位交互元素，比文本更稳；
- Golden 测试固定环境，避免字体差异；
- 集成测试只测关键链路；
- 常见崩溃都能从报错名称定位到原因，`mounted` 检查是必备习惯。

下一章讲打包与发布。
