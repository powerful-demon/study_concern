点了按钮，界面没更新；改了列表顺序，一张卡片的状态跟着跑了；`setState() called after dispose` 在控制台刷屏。这些 bug 看起来互不相干，其实同一个根源：没搞清楚 Widget、Element、State 三者各活在哪个阶段。

先把结论摆出来：Widget 是**不可变的配置**，Element 是**可变的实例**，RenderObject 是**真正测量和绘制的东西**。你写的 `build()` 每次返回一批新的 Widget，框架拿它们去更新已有的 Element，尽力保留状态、只重画变化的部分。本章把这条链路走一遍。

## 三棵树

一个 `Text('你好')` 出现在屏幕上，背后至少有三个层次的对象。

```text
Widget 树（不可变，每帧重新生成）
  Column
    ├─ Text('标题')
    └─ Container

Element 树（可变，带生命周期，是「身份」）
  ColumnElement
    ├─ StatelessElement / StatefulElement
    ├─ TextElement → StatefulElement（依赖了 InheritedWidget）
    └─ ContainerElement → ...（Container 内部还有好几层）

RenderObject 树（可变，负责 layout / paint）
  RenderFlex
    ├─ RenderParagraph
    └─ RenderConstrainedBox → ...
```

前面说「每次父级重建时生成 Widget」，指的是 `build()` 会**重新被调用**；但如果父级给这个子 Widget 的是一个 `const` 实例，框架能直接判定它没变，跳过整个 `build`。这也是第 03 章强调 `const` 构造函数的原因。

| 层 | 是什么 | 谁创建 | 何时重建 | 能持有状态吗 |
| --- | --- | --- | --- | --- |
| Widget | 不可变的配置描述，`==` 比较、`const` 缓存 | 你写的 `build()` | 每次父级重建时重新生成 | 不能，字段必须是 `final` |
| Element | Widget 在树上的位置，持有 `State` 和子 Element | 框架调用 `createElement` | 只在类型或 `key` 变化时换新 | 能，这是状态的宿主 |
| RenderObject | 布局与绘制的执行者，持有 size 与 transform | 框架在挂载时创建 | 不随 Widget 重建而重建 | 不参与业务状态 |

三者的关系可以一句话概括：**Widget 告诉框架「我想要这样」，Element 负责「维持这份身份」，RenderObject 负责「量出尺寸、画到屏幕上」**。

::: key 记住这条因果链
`setState` → Element 标记 dirty → 下一帧 `build()` 产出新 Widget → `updateRenderObject` 把差异写进 RenderObject → `layout` → `paint`。调试卡顿时，要知道卡在哪一段。
:::

## Widget 为什么必须不可变

Widget 是声明式的描述：`Text('价格：$price')` 这种写法本身就说明了，价格变了就应该换一个全新的 Widget。如果允许在原来的 Widget 上改状态，框架就无法安全地在多帧之间复用它，也没法做 `==` 比较来判断「这棵子树要不要跳过」。

不可变的直接好处有三点：

1. 比较便宜。两个 Widget 的字段互相 `==` 就够了，不用 diff 内部状态。
2. 可以缓存在 `const` 常量池里，重复使用零成本。
3. 重建本身很便宜，真正的开销在 RenderObject 的 layout 和 paint，而框架会尽量复用它们。

```dart title="lib/widgets/price_tag.dart"
import 'package:flutter/widgets.dart';

class PriceTag extends StatelessWidget {
  const PriceTag({
    super.key,
    required this.price,
    this.color = const Color(0xFF1F2937),
  });

  final double price;
  final Color color;

  @override
  Widget build(BuildContext context) {
    return Text(
      '¥${price.toStringAsFixed(2)}',
      style: TextStyle(color: color, fontSize: 18),
    );
  }
}
```

`super.key` 写成 `const` 构造函数之后，父级写 `const PriceTag(price: 19.9)` 就能命中常量池。参数没变的子树在重建时由 `Element.update` 判定为可跳过（`identical` 或 `==` 成立），整个 `build` 都不会跑。

## StatelessWidget 与 StatefulWidget

选择标准只有一条：**这个 Widget 有没有「跨帧保留、并且改变时需要触发重建」的数据**。没有就用 `StatelessWidget`，有就用 `StatefulWidget`。

`build()` 被调用的时机决定了你**不能**在它里面做什么：

- 父级重建且判定需要更新；
- 自己调用了 `setState`；
- 依赖的 `InheritedWidget` 变化（`Theme.of`、`MediaQuery.of` 都算）；
- 第一次挂载；
- 热重载。

所以 `build()` 必须是纯函数：只读成员、只返回 Widget，不发请求、不写日志、不 `Navigator.push`、不创建 controller。

## State 生命周期

`State` 对象挂在 `StatefulElement` 上，生命周期和 Element 一致，和 Widget 的「一次性」完全不同。一个 `StatefulWidget` 可以被重建几十次，但 `State` 只有一个。

```text
createState()               ← Widget 创建时调用一次
  └─ initState()            ← 挂载完成，只调用一次
       └─ didChangeDependencies()   ← 首次 + 依赖（如 Theme）变化时
            └─ build(context)       ← 每次需要重建
                 ↑
                 └─ setState()      ← 触发 dirty，下一帧重建
            └─ didUpdateWidget(old) ← 父级重新创建了同类型 Widget
  └─ deactivate()           ← 从树上移除（可能被复用）
       └─ dispose()         ← 永久销毁，只调用一次
```

| 回调 | 调用次数 | 该做什么 | 不该做什么 |
| --- | --- | --- | --- |
| `createState` | 1 | 返回 `State` 实例 | 在此之外持有引用 |
| `initState` | 1 | 初始化 controller、订阅、一次性请求 | `BuildContext` 的依赖查询、`setState` |
| `didChangeDependencies` | 多次 | 处理依赖变化（如 `MediaQuery`、`Theme`） | 创建一次性 controller |
| `didUpdateWidget` | 多次 | 新旧配置对比，必要时重启动画或重新请求 | 无脑 `setState` |
| `setState` | 多次 | 包住改变字段的那段代码 | 包整个 `build`、在 `build` 里调用 |
| `deactivate` | 1 | 一般不用重写 | 释放资源（可能被复用） |
| `dispose` | 1 | 取消订阅、`controller.dispose()`、关闭计时器 | 调用 `setState` |

```dart title="lib/pages/ticker_page.dart"
import 'dart:async';

import 'package:flutter/widgets.dart';

class TickerPage extends StatefulWidget {
  const TickerPage({super.key, required this.interval});

  final Duration interval;

  @override
  State<TickerPage> createState() => _TickerPageState();
}

class _TickerPageState extends State<TickerPage> {
  int _seconds = 0;
  Timer? _timer;

  @override
  void initState() {
    super.initState();
    _startTimer();
  }

  @override
  void didUpdateWidget(TickerPage oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.interval != widget.interval) {
      _timer?.cancel();
      _startTimer();
    }
  }

  void _startTimer() {
    _timer = Timer.periodic(widget.interval, (_) {
      if (!mounted) return;
      setState(() => _seconds++);
    });
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Text('已运行 $_seconds 秒');
  }
}
```

注意 `didUpdateWidget` 里读的是 `widget.interval`（新值），和 `oldWidget.interval`（旧值）对比。这是这个回调存在的唯一理由。

```dart title="lib/pages/counter_page.dart"
import 'package:flutter/widgets.dart';

/// 完整用起来：父级每点一次就换掉 step，观察 didUpdateWidget。
class CounterPage extends StatefulWidget {
  const CounterPage({super.key});

  @override
  State<CounterPage> createState() => _CounterPageState();
}

class _CounterPageState extends State<CounterPage> {
  int _step = 1;
  int _count = 0;

  @override
  Widget build(BuildContext context) {
    return Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        Text('计数 $_count（步长 $_step）'),
        GestureDetector(
          onTap: () => setState(() => _count += _step),
          child: const Text('加一次'),
        ),
        GestureDetector(
          onTap: () => setState(() => _step++),
          child: const Text('调大步长'),
        ),
      ],
    );
  }
}
```

这个例子里 `_step` 和 `_count` 都只属于这一个页面，属于典型的局部状态，`setState` 就是最合适的工具，第 07 章会专门讨论「什么时候该换方案」。

## setState 到底做了什么

`setState` 的实现非常短：先断言当前不在 `build` 阶段、State 已经挂载，然后执行你传入的回调，最后把对应的 Element 标记为 `dirty`。真正重建发生在**下一帧**的 `buildScope`，不在调用 `setState` 的那一刻。

为什么要到下一帧？因为一帧里可能触发很多次状态变化，如果每次 `setState` 都同步重建，同一帧会重复跑很多遍 `build`。标记 dirty、统一在帧回调里处理，天然就实现了合批。

为什么不能在 `build` 里调用 `setState`？那会把「重建」写进「重建」内部，形成递归；而且此时 Element 正处于构建中的中间态，标记 dirty 没有意义。框架会直接抛错。同理，在 `initState` 里调 `setState` 虽然不报错，但完全没必要——反正马上就会执行第一次 `build`。

坑在这里：异步回调里 `setState` 前一定要判 `if (!mounted) return;`。页面已经被 pop 掉、State 已经 `dispose`，此时 `setState` 会抛 `setState() called after dispose`。

## BuildContext 是什么

`BuildContext` 就是 **Element 的接口**。你在 `build(BuildContext context)` 里拿到的是当前 Element，`Theme.of(context)`、`MediaQuery.of(context)`、`Navigator.of(context)` 做的事情都一样：从当前 Element 开始向上遍历祖先，找到最近的对应类型的 `InheritedWidget`。

这意味着 `context` 有「位置」语义。同一个 `Scaffold` 里的两个 `Builder`，因为位置不同，`Theme.of` 拿到的主题可能不是一个；在 `Scaffold` 外部调 `ScaffoldMessenger.of(context)` 会直接报 `No ScaffoldMessenger widget found`。

```dart title="lib/pages/context_demo.dart"
import 'package:flutter/widgets.dart';

class ContextDemo extends StatelessWidget {
  const ContextDemo({super.key});

  @override
  Widget build(BuildContext context) {
    final scale = MediaQuery.textScalerOf(context).scale(16);
    // 包一层 Builder，拿到 Scaffold 内部的 context
    return Builder(
      builder: (inner) => GestureDetector(
        onTap: () => Navigator.of(inner).maybePop(),
        child: Text('字号缩放后 $scale'),
      ),
    );
  }
}
```

### 跨 async gap 用 context

`await` 之后，页面可能已经被销毁，此处的 `context` 指向一个已经失效的 Element。凡是 `await` 之后再碰 `context` 的地方，都先检查 `mounted`。

```dart title="lib/pages/save_button.dart"
import 'package:flutter/widgets.dart';

class SaveButton extends StatefulWidget {
  const SaveButton({super.key, required this.onSave});

  final Future<void> Function() onSave;

  @override
  State<SaveButton> createState() => _SaveButtonState();
}

class _SaveButtonState extends State<SaveButton> {
  bool _saving = false;

  Future<void> _handleTap() async {
    setState(() => _saving = true);
    try {
      await widget.onSave();
    } finally {
      if (!mounted) return; // async gap 之后必须检查
      setState(() => _saving = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    return GestureDetector(
      onTap: _saving ? null : _handleTap,
      child: Text(_saving ? '保存中…' : '保存'),
    );
  }
}
```

::: warn lint 救不了你
`use_build_context_synchronously` 这条 lint 只在 `context` 是参数变量时生效。如果你在 `State` 里直接用 `this.context`（即 `context` 隐式属性），分析器不一定报错，但风险完全一样。养成 `await` 后先 `if (!mounted) return;` 的习惯。
:::

## key：Element 的身份标识

当父级的子 Widget 列表变化时，框架按**类型和位置**去匹配新旧 Widget。位置一变，类型又相同，框架就会把老 Element 复用给新位置的 Widget——状态就串了。

```dart title="lib/pages/todo_list.dart"
import 'package:flutter/widgets.dart';

class TodoList extends StatefulWidget {
  const TodoList({super.key, required this.labels});

  final List<String> labels;

  @override
  State<TodoList> createState() => _TodoListState();
}

class _TodoListState extends State<TodoList> {
  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        for (final label in widget.labels)
          TodoTile(key: ValueKey(label), label: label),
      ],
    );
  }
}

class TodoTile extends StatefulWidget {
  const TodoTile({super.key, required this.label});

  final String label;

  @override
  State<TodoTile> createState() => _TodoTileState();
}

class _TodoTileState extends State<TodoTile> {
  bool _done = false;

  @override
  Widget build(BuildContext context) {
    return GestureDetector(
      onTap: () => setState(() => _done = !_done),
      child: Text(_done ? '✓ ${widget.label}' : widget.label),
    );
  }
}
```

把 `key: ValueKey(label)` 去掉，然后勾选第一项、再交换列表顺序：勾选状态会留在原来的**位置**上，而不是跟着那一项走。这就是「状态串位」的经典复现。

`ValueKey` 按值比较，适合业务 id 或一段稳定的字符串。`GlobalKey` 在整个应用内唯一，可以跨树拿到某个 Element 的 State（`key.currentState`）或 RenderObject（`key.currentContext?.findRenderObject()`），代价是它会**阻止**这棵子树在移动时复用 Element，滥用会让性能明显下降。

::: tip key 的选法
列表项用 `ValueKey(item.id)`，不要用下标（`UniqueKey()` 每次重建都不同，等于放弃复用）。只有一个层级、不会重排的静态组件，不写 key 也行。`GlobalKey` 只在真的需要访问另一个 Widget 的 State 或 RenderObject 时用。
:::

## InheritedWidget 与 InheritedNotifier

`InheritedWidget` 是 Flutter 自带的「向下传数据并自动触发订阅者重建」机制。`Theme.of(context)` 之所以能让用到主题的 Widget 在主题切换时重建，就是因为它内部是 `InheritedTheme`。

```dart title="lib/widgets/app_scale.dart"
import 'package:flutter/widgets.dart';

class AppScale extends InheritedWidget {
  const AppScale({
    super.key,
    required this.factor,
    required super.child,
  });

  final double factor;

  static AppScale of(BuildContext context) {
    final scope = context.dependOnInheritedWidgetOfExactType<AppScale>();
    assert(scope != null, 'AppScale 未找到，请检查它是否在祖先上');
    return scope!;
  }

  @override
  bool updateShouldNotify(AppScale oldWidget) {
    return factor != oldWidget.factor;
  }
}

class ScalableText extends StatelessWidget {
  const ScalableText(this.text, {super.key});

  final String text;

  @override
  Widget build(BuildContext context) {
    final app = AppScale.of(context);
    return Text(text, textScaler: TextScaler.linear(app.factor));
  }
}
```

`dependOnInheritedWidgetOfExactType` 会把当前 Element 注册成依赖；`updateShouldNotify` 返回 `true` 时，所有依赖者被标记重建。两件事缺一不可。

`InheritedNotifier` 是它的便捷版：数据源是一个 `Listenable`（比如 `ChangeNotifier`），通知触发就用不到手写 `updateShouldNotify` 了。`provider` 包底层的 `InheritedProvider` 就是基于这两个类包装出来的，Riverpod 的 `ProviderScope` 同理——理解了这一层，状态管理库的「找不到 Provider」报错就不再神秘。

## 常见误用

| 误用 | 后果 | 正确做法 |
| --- | --- | --- |
| 在 `build` 里创建 `AnimationController` | 每帧 new 一个，动画不连贯且泄漏 | 放在 `initState`，`dispose` 里释放 |
| 在 `build` 里 `setState` | 框架直接报错或死循环 | 改为在回调里触发 |
| 用 `setState` 包住整个 `build` | 无意义的全量重建 | 只包住改变字段的那一行 |
| `await` 后直接用旧 `context` | 页面已销毁，抛异常 | `if (!mounted) return;` |
| 列表项不写 `key` | 排序、删除后状态串位 | `ValueKey(item.id)` |
| 把 `State` 当成 `Widget` 的字段 | 状态丢失、无法 `dispose` | 状态放 `State` 子类 |
| 在 `State` 里保存 `BuildContext` 引用 | 生命周期错配、内存泄漏 | 需要时现取，或在 `didChangeDependencies` 里取 |

::: note 关于 Material 包
从 Flutter 3.50 起，`package:flutter/material.dart` 和 `package:flutter/cupertino.dart` 已废弃，官方拆出了 `package:material_ui` 与 `package:cupertino_ui`。本章示例只用 `package:flutter/widgets.dart`，不受影响；新项目请按第 06 章的说明选用新包。
:::

## 小结

- Widget 描述、Element 实例、RenderObject 布局绘制，三层各司其职，状态只活在 Element 和 State 里。
- Widget 不可变是为了让比较和重建足够便宜，`const` 构造可以让整棵子树跳过重建。
- `build()` 是纯函数，可能因为父级重建、`setState`、依赖变化、热重载而被反复调用。
- `State` 生命周期里，`initState` 做初始化、`didUpdateWidget` 处理配置变化、`dispose` 释放资源，`deactivate` 别用来释放。
- `setState` 只把 Element 标记 dirty，真正重建在下一帧，所以别在 `build` 里调用。
- `BuildContext` 就是 Element，带位置语义；跨 `await` 之后再使用一定要 `mounted` 检查。
- `key` 决定 Element 的身份，列表重排必须用稳定的 `ValueKey`，`GlobalKey` 慎用。
- `InheritedWidget` 是依赖注入与状态管理库的底层机制，`provider` 和 Riverpod 都建立在它之上。
