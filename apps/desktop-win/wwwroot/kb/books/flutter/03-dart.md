写 Flutter 时遇到的绝大多数「莫名其妙」的问题，最后都会落回 Dart 本身：`setState` 之后为什么界面没变、异步回调里为什么拿不到 `context`、列表重建为什么一卡一顿。Dart 不难，但它有自己的一套规则——单线程事件循环、全空安全、编译期常量、sealed 类型，这四条决定了 Flutter 能跑得这么快、代码也能写得这么稳。

这一章只讲 Flutter 项目里真正用得到的 Dart 子集。每个特性都配一段能直接丢进项目编译的代码，重点放在「什么时候该用」和「坑在哪里」。

## 为什么 Flutter 选了 Dart

一句话：Dart 同时支持 JIT（just-in-time，即时编译）和 AOT（ahead-of-time，提前编译），并且把并发模型做成了「多个 isolate、每个 isolate 单线程」。

开发阶段用 JIT，改一行代码热重载（hot reload）几百毫秒就能看到效果；发布阶段用 AOT，编译成各平台的原生机器码，启动快、无解释器开销。这一点是 Flutter 敢说「自绘渲染也能流畅」的前提。

Dart 的并发不是共享内存的多线程，而是 isolate（隔离区）：每个 isolate 有自己的堆和事件循环，互不共享对象，只能靠消息通信。所以写 UI 时不需要锁，也不会有数据竞争，代价是跨 isolate 传数据要序列化。

```text title="dart 的两种并发方式"
主 isolate（UI）
  ├─ 事件循环：microtask 队列 → event 队列
  │    ├─ 一帧渲染
  │    ├─ 点击回调
  │    └─ 网络回调（Future 完成）
  └─ Isolate.spawn / compute：重活丢过去，结果用消息传回
```

Flutter 框架层本身就是 Dart 写的，Widget、状态、路由全是普通 Dart 对象。你写 Dart 的水平，基本等于你写 Flutter 的水平。

## 变量与类型：var、final、const、late

```dart title="lib/basics/vars.dart"
void vars() {
  var count = 0; // 推断为 int，之后不能再赋别的类型
  count = 1;

  final now = DateTime.now(); // final：运行时确定，只赋值一次
  const pi = 3.14159; // const：编译期常量

  late final String name; // 延迟初始化，第一次读的时候赋值
  name = 'Flutter';
  print('$now $pi $name $count');
}
```

| 关键字 | 何时确定值 | 能否修改 | 典型场景 |
| --- | --- | --- | --- |
| `var` | 运行时 | 可以 | 局部变量、循环变量 |
| `final` | 运行时 | 不能，但可以是运行时结果 | `DateTime.now()`、依赖其他值的对象 |
| `const` | 编译期 | 不能，整个对象常量 | 颜色、字符串常量、`const` Widget |
| `late` | 延迟到首次访问 | 看混用的关键字 | 不能在声明处初始化的 `final` 字段 |

`late` 有两种用法，风险完全不同。一种是**延迟初始化**（`late final _controller = TextEditingController();`），很安全；另一种是**给非空字段拖时间**（`late String title;` 然后在 `initState` 里赋值），一旦忘了赋值，第一次读取会抛 `LateInitializationError`，而且报错点离真正的原因很远。

`const` 构造函数的意义在 Widget 体系里很直接：一个 `const` Widget 在重建时如果参数没变，框架可以直接跳过，连 `build` 都不执行。所以凡是能加 `const` 的 Widget，加上；`flutter analyze` 的 `prefer_const_constructors` 就是为这个。

```dart title="lib/basics/const_ctor.dart"
class Money {
  const Money(this.cents, [this.currency = 'CNY']);

  final int cents;
  final String currency;

  @override
  String toString() => '$currency ${(cents / 100).toStringAsFixed(2)}';
}

void useConst() {
  const a = Money(1999);
  const b = Money(1999);
  print(identical(a, b)); // true，编译期合并成同一个常量实例
  const price = Money(1999);
  print(price.cents + b.cents);
}
```

## 空安全：把 null 挡在编译期

Dart 3 起所有代码都在**空安全**（null safety）模式下。`String` 不能是 null，`String?` 才可以；编译器会强制你在使用前处理掉 `null`。

| 运算符 | 写法 | 含义 |
| --- | --- | --- |
| `?` 后缀 | `String?` | 可空类型，值可能为 null |
| `!` | `name!` | 断言非空，为 null 时抛异常 |
| `?.` | `user?.name` | 左边为 null 时整个表达式为 null |
| `??` | `name ?? '匿名'` | 左边为 null 时用右边 |
| `??=` | `count ??= 0` | 左边为 null 时才赋值 |
| `late` | `late String id;` | 跳过检查，在首次读取时才校验 |

```dart title="lib/basics/nullsafety.dart"
String greeting(String? name, {required int times}) {
  final who = name ?? '访客';
  final suffix = name?.toUpperCase() ?? '-';
  return List.filled(times, '$who($suffix)').join('，');
}

void main() {
  print(greeting(null, times: 2));
  print(greeting('flutter', times: 1));
}
```

坑在这里：`required` 只保证命名参数被传了，不保证不是 null。要表达「这个参数必须传且不能为 null」，写成 `required String name`；要允许传 null 但又必须显式传，写成 `required String? name`。

::: warn 少用 `!`
`!` 不是修复，是承诺。用在 `map['key']!`、`list.first!` 这类地方，null 出现时抛的是 `Null check operator used on a null value`，看不到任何业务信息。能改就改成 `??` 给默认值，或者用模式匹配把「有值」和「没值」两个分支都写出来。
:::

## 构造函数：一个类有五种写法

Flutter 代码里到处都是构造函数，认清楚几种形式之后读框架源码会顺很多。

```dart title="lib/models/user.dart"
class User {
  // 1. 普通构造 + initializer list（初始化列表）
  User({required this.id, required String email})
      : email = email.trim().toLowerCase(),
        createdAt = DateTime.now();

  // 2. 命名构造函数
  User.guest()
      : id = 'guest',
        email = 'guest@example.com',
        createdAt = DateTime.utc(2020);

  // 3. const 构造：所有字段都必须是 final
  const User.system()
      : id = 'system',
        email = 'system@example.com',
        createdAt = null;

  // 4. 工厂构造函数：可以返回子类或缓存实例
  factory User.fromJson(Map<String, dynamic> json) {
    return User(
      id: json['id'] as String,
      email: json['email'] as String? ?? '',
    );
  }

  final String id;
  final String email;
  final DateTime? createdAt;
}
```

`initializer list` 在函数体执行之前运行，适合做字段校验和转换；`this.field` 参数语法只是 `field = field` 的简写。

工厂构造函数和普通构造函数最大的区别是：它不必 `new` 一个当前类的实例，可以返回缓存、子类，或者抛异常。

### extends、implements、mixin

- `extends`：继承父类，复用实现，只能有一个父类。
- `implements`：只承诺接口，必须自己实现全部成员，可以「实现」多个类。
- `mixin`：横向复用一组方法，用 `with` 组合，可以叠加多个。

```dart title="lib/models/logger.dart"
mixin Loggable {
  String get tag;

  void log(String message) => print('[$tag] $message');
}

abstract class Repository<T> {
  Future<T> load();
}

class UserRepository with Loggable implements Repository<User> {
  @override
  String get tag => 'UserRepository';

  @override
  Future<User> load() async {
    log('load start');
    return const User.system();
  }
}
```

### sealed class 与穷尽性检查

`sealed` 限定的类只能在同一库里被继承，编译器因此知道它的全部子类，`switch` 必须覆盖每一个，漏了就编译不过。

```dart title="lib/models/result.dart"
sealed class FetchResult<T> {
  const FetchResult();
}

class Loading<T> extends FetchResult<T> {
  const Loading();
}

class Success<T> extends FetchResult<T> {
  const Success(this.value);

  final T value;
}

class Failure<T> extends FetchResult<T> {
  const Failure(this.message);

  final String message;
}

String describe<T>(FetchResult<T> r) => switch (r) {
      Loading() => '加载中',
      Success(:final value) => '成功：$value',
      Failure(:final message) => '失败：$message',
    };
```

`switch` 表达式的结果被 `describe` 返回，也正因为三个子类都被覆盖了，这里不需要 `_` 分支。以后有人给 `FetchResult` 加一个 `Timeout` 子类，所有没处理的 switch 会同时编译失败——这就是 `sealed` 在大型项目里最值钱的地方。

## 函数、闭包与 typedef

Dart 的函数是一等公民：能存进变量、能当参数、能返回。可选参数分位置可选 `[...]` 和命名可选 `{...}` 两种。

```dart title="lib/basics/functions.dart"
typedef Validator = String? Function(String value);

String format(double amount, {int decimals = 2, String symbol = '¥'}) {
  return '$symbol${amount.toStringAsFixed(decimals)}';
}

Validator requiredField = (String value) {
  return value.trim().isEmpty ? '不能为空' : null;
};

void closures() {
  var counter = 0;
  final next = () => ++counter; // 闭包捕获了 counter
  print('${next()} ${next()}'); // 1 2
  print(format(12.345));
  print(requiredField(' '));
}
```

坑在这里：闭包捕获的是**变量本身**而不是值。在 `for` 循环里创建闭包时，如果循环变量是 `var i = 0; i < n;` 形式，每个闭包共用同一个 `i`；用 `for (final i in list)` 才是每次迭代一个新变量。

## 集合：字面量、展开、collection-if/for

```dart title="lib/basics/collections.dart"
void collections(bool showHidden) {
  final scores = <String, int>{'dart': 95, 'flutter': 90};
  final tags = <String>{'dart', 'ui'};
  final list = <int>[1, 2, 3];

  final merged = [
    ...list,
    ...?null, // spread 一个可能为 null 的可迭代对象
    if (showHidden) 4,
    for (final s in scores.values) s ~/ 10,
  ];

  print(merged);
  print(tags.contains('ui'));
  print(scores.keys.toList()..sort());
}
```

`...?` 是可空的展开：右边的 `Iterable` 为 null 时什么都展开，不会抛异常。

日常打交道最多的是 `Iterable` 的链式操作。这些方法都是惰性的（lazy），真正触发计算的是 `toList()`、`fold()`、`every()` 这类终结操作。

三个容器的差异先对齐：

- `List`：有序、可重复，按下标访问；`List<String>` 是最常用的集合类型。
- `Map`：键值对，键唯一；读不到键时返回 `null`，所以类型是 `V?`。
- `Set`：每个元素唯一，插入成本比 `List` 高，但 `contains` 快；去重必用。

`map` 返回的是 `Iterable`，不是 `List`。直接 `map(...)[0]` 编译不过，要先 `.toList()`；同理，`where` 的结果拿给需要 `List` 的 API 时也得转。这个惰性特性在链式短的时候是性能优势，在链式长的时候要注意别反复遍历。

```dart title="lib/basics/iterables.dart"
class CartItem {
  const CartItem(this.sku, this.unitPrice, this.qty);
  final String sku;
  final double unitPrice;
  final int qty;
}

double total(Iterable<CartItem> items) => items.fold(
      0,
      (sum, item) => sum + item.unitPrice * item.qty,
    );

void iterables(List<CartItem> items) {
  final expensive = items.where((c) => c.unitPrice > 100).toList();
  final skus = items.map((c) => c.sku).toSet();
  final skuList = items.map((c) => c.sku).toList();
  print('${total(items)} ${expensive.length}');
  print('${skus.first} ${skuList.join(',')}');
  print(items.every((c) => c.qty > 0));
}
```

## records 与模式匹配

record（记录类型）是一次性打包几个值、又不想专门建类的方案。它按位置或字段名解构，而且 `==` 是按值比较。

```dart title="lib/basics/records.dart"
({double width, double height}) sizeOf(List<double> raw) {
  final (w, h) = (raw[0], raw[1]);
  return (width: w, height: h);
}

String grade(int score) => switch (score) {
      < 60 => '不及格',
      >= 60 && < 85 => '及格',
      _ => '优秀',
    };

void recordsExample(Object value) {
  // switch 表达式 + 解构
  final label = switch (value) {
    (int x, int y) => '坐标 $x,$y',
    [1, ...final rest] => '以 1 开头，后面 ${rest.length} 个',
    {'name': final String name} => '名字是 $name',
    _ => '其它',
  };

  // if-case：给单条分支用
  if (value case (int a, int b) when a == b) {
    print('对角点 $a');
  }

  final s = sizeOf([320, 480]);
  print('$label ${grade(88)} ${s.width}x${s.height}');
}
```

符号都在那里，有几个细节要留意：

- `switch` 表达式必须有返回值，每个分支都是表达式，用 `=>`。
- 模式里 `final x` 是声明变量，`:` 后面是重命名。
- `if-case` 配合 `when` 守卫，比写一层 `if (x is T)` 再强转干净。
- 对 `sealed` 类型做 switch 时，如果不写 `_` 默认分支，漏分支会直接编译失败——这是让「新增一种状态」不再静默出错的关键。

坑在这里：`(double, double)` 和 `(num, num)` 不是同一个类型，record 的类型是「结构性的」，两个字段都按位置参与比较。把 `int` 存进 `(num, num)` 里没问题，但反过来要强转。跨图层传递时，record 适合做「函数内部的多返回值」，公共 API 还是类更稳。

::: key 用 sealed 代替「字符串状态」？
很多项目用 `String status = 'loading'` 表示页面状态，结果拼错、漏处理都只能上线后发现。换成 `sealed class`，编译器和 `switch` 会把每个状态都逼出来处理。
:::

## 扩展方法与 extension type

扩展方法（extension）能给已有类型加上方法，不用改源码、不用包装类。Flutter 里 `context` 的 `.l10n`、很多社区的 `.x` 链式 API 都靠它。

```dart title="lib/utils/extensions.dart"
extension PriceX on double {
  String get cny => '¥${toStringAsFixed(2)}';
}

extension IterableX<T> on Iterable<T> {
  T? get firstOrNull => isEmpty ? null : first;
}

extension NullableStringX on String? {
  bool get isBlank => this == null || this!.trim().isEmpty;
}

void extensions() {
  print(19.9.cny);
  print(<int>[3, 1, 2].firstOrNull);
  final String? input = '  ';
  print(input.isBlank);
}
```

extension type 是 Dart 3 的零开销包装：编译后在运行时就是一个普通值，只在静态分析阶段有类型，适合给 `String` 加约束、防止把 userId 和 orderId 混用。

```dart title="lib/models/ids.dart"
extension type const OrderId(String value) {
  bool get isValid => value.length >= 8;
}

extension type const UserId(String value) {}

void lookup(OrderId id) => print('lookup $id');

void extensionTypes() {
  const order = OrderId('ORD20261205');
  lookup(order);
  // lookup(UserId('U001')); // 编译错误：类型不匹配
  print(order.isValid);
}
```

## 异步：Future、Stream 与事件循环

`Future` 是「将来会有一个值」，`Stream` 是「将来会有很多个值」。`async/await` 只是语法糖，底层仍然是注册回调。

```dart title="lib/services/api_client.dart"
class ApiException implements Exception {
  const ApiException(this.statusCode, this.message);

  final int statusCode;
  final String message;

  @override
  String toString() => 'ApiException($statusCode): $message';
}

class ApiClient {
  Future<Map<String, Object?>> fetchJson(String path) async {
    await Future<void>.delayed(const Duration(milliseconds: 80));
    if (path.isEmpty) {
      throw const ApiException(400, 'path 不能为空');
    }
    return {'path': path, 'ok': true};
  }

  Future<List<Map<String, Object?>>> fetchAll() async {
    final results = await Future.wait([
      fetchJson('/me'),
      fetchJson('/orders'),
      fetchJson('/cart'),
    ]);
    return results;
  }
}
```

`Future.wait` 并发执行多个 Future，任一个失败整体失败；要「部分成功了也能用」，用 `Future.wait(..., eagerError: false)` 配合 `catchError` 单独兜底。

这里有个容易忽略的点：`Future.wait` 的默认类型是 `List<T>`，如果三个请求返回的结构不一样，要用 `Future.wait<Object?>` 或者分别 `await`，否则类型推断会打架。另外，`Future.wait` **不会取消**已经发出的请求，其中一个失败时另外两个仍在跑。

```dart title="lib/services/streams.dart"
Stream<int> countdown(int from) async* {
  for (var i = from; i > 0; i--) {
    await Future<void>.delayed(const Duration(milliseconds: 100));
    yield i;
  }
}

Future<void> useStreams() async {
  final ticks = <int>[];
  await for (final tick in countdown(3)) {
    ticks.add(tick);
  }
  print(ticks);
}
```

`:async*` 函数返回 `Stream`，用 `yield` 往外推值。`await for` 会依次等待每一个值；如果 Stream 永远不会结束（比如实时日志），它就一直挂着，记得配合 `StreamSubscription.cancel()` 或 `takeWhile`。

'fire and forget' 这类不等待的调用，用 `unawaited()` 包一层，明确告诉分析器和读者「故意不等」，避免误以为忘了 await。

```dart title="lib/services/bg_tasks.dart"
import 'dart:async';

Future<void> warmUp() async {
  await Future<void>.delayed(const Duration(milliseconds: 10));
}

void onAppStart(bool enabled) {
  unawaited(warmUp()); // 不阻塞启动流程
  if (enabled) {
    warmUp().catchError((Object e) => print('warmUp 失败：$e'));
  }
}
```

::: tip async/await 的错误处理
`try/catch` 能抓住 `await` 抛出的异常。只在 `catchError` 里处理的话，返回值类型会从 `Future<void>` 变成 `Future<Null>`，类型对不上就编译报错。所以推荐 `try { await ... } on ApiException catch (e) { ... }`。
:::

## 三个命令

日常开发只要记住三条命令，它们分别对应「查错、排版、验证」。

```bash
# 静态分析：类型错误、lint、未使用的变量、废弃 API
dart analyze

# 格式化：统一 80 列风格，CI 里用 --set-exit-if-changed 拦截
dart format --set-exit-if-changed .

# 跑单元测试，可以加 --coverage 生成覆盖率
dart test
```

`dart analyze` 在 CI 里应该零警告；`dart format` 和 IDE 的保存时格式化用同一份配置，团队协作时能省掉大量无意义的 diff。

还有两条 Flutter 项目会用到、但名字里带 `flutter` 的命令：`flutter pub get` 装依赖、`flutter test` 跑 Widget 测试。它们的参数与 `dart` 版基本一致，`flutter test --coverage` 同样能出覆盖率。把上面三条放进 CI 的前置检查，能在合并前挡掉绝大多数低级错误。

::: note 迁移组件库
Flutter 3.50 起，内置的 `package:flutter/material.dart` 与 `package:flutter/cupertino.dart` 已正式废弃，改用独立的 `package:material_ui` 和 `package:cupertino_ui`。本章示例刻意不引入组件库，所以不受影响；动手 `flutter create` 新项目时记得看一眼模板用的哪个包，已有项目可以跑 `dart fix --apply --code=migrate_design_widgets` 自动改 import。
:::

## 小结

- Dart 用 JIT 做热重载、AOT 做发布，并发靠 isolate 而不是共享内存线程。
- `var`/`final`/`const`/`late` 四者的区别本质是「何时确定值」；`const` Widget 能直接跳过重建。
- 空安全是编译期检查，`!` 是承诺不是修复，`required` 只要求传参不保证非空。
- 构造函数有普通、命名、`const`、工厂四种写法，`initializer list` 负责赋值前的校验与转换。
- `sealed class` + `switch` 让状态穷尽检查成为编译错误，是替代字符串状态的最佳方案。
- records 按值比较、可解构，配合模式匹配写出来的分支代码极短。
- extension 和 extension type 一个加行为、一个加约束，后者零运行时开销。
- `Future.wait` 并发、`await for` 消费 Stream、`unawaited` 明确「故意不等」，错误统一用 `try/catch`。
