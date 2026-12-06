Dart 是单线程的：一个 isolate 里同一时刻只有一段代码在跑，靠事件循环调度。这既是 Flutter 的流畅基础，也是「一卡全卡」的根源——**任何一段耗时的同步代码，都会让界面冻结**。

## 事件循环

```text title="一个 isolate 内部"
回调队列（事件）  ←  定时器、IO 完成、平台消息、Future 完成
微任务队列（microtask）←  Future 的 then、scheduleMicrotask

事件循环：
  1. 执行当前同步代码
  2. 清空微任务队列
  3. 取一个事件执行
  4. 回到第 2 步
```

关键规则：

- **同步代码永远优先**，所以一个 `for (var i = 0; i < 1e9; i++)` 会让整个 UI 冻结；
- **微任务优先于下一个事件**，`Future.value().then(...)` 会在当前事件结束后立刻执行；
- 每一次 `await` 都让出控制权，UI 才有机会刷新。

```dart title="事件循环顺序"
void main() {
  print('1 同步');
  Future(() => print('3 事件'));
  Future.microtask(() => print('2 微任务'));
  Future.delayed(Duration.zero, () => print('4 定时器'));
  print('0 同步');
}

// 输出：0 同步、1 同步、2 微任务、3 事件、4 定时器
```

## Future 与 Stream

| | `Future` | `Stream` |
| --- | --- | --- |
| 产出 | 单个结果 | 多个结果，随时间推送 |
| 典型 | 一次网络请求 | 搜索建议、WebSocket、轮询 |
| 取用 | `await` | `await for` 或 `listen` |

```dart title="Future 与 Stream"
Future<List<Order>> loadOrders() async {
  final res = await api.get('/orders');
  return (res.data as List).map(Order.fromJson).toList();
}

Stream<int> countdown() async* {
  for (var i = 3; i > 0; i--) {
    await Future.delayed(const Duration(seconds: 1));
    yield i;
  }
}

Future<void> watch() async {
  await for (final n in countdown()) {
    debugPrint('倒计时 $n');
  }
}
```

并发多个请求时用 `Future.wait`，但要注意它「一个失败全部失败」的行为：

```dart title="并发与部分失败"
final results = await Future.wait([a(), b(), c()]);   // 任一失败会抛错

final settled = await Future.wait([
  a().then<Object>((v) => v, onError: (e) => e),
  b().then<Object>((v) => v, onError: (e) => e),
]);   // 全部等待，失败也返回错误对象
```

## 取消与超时

Dart 的 `Future` 本身没有取消机制。要取消，通常用 `CancelableOperation`、`dio` 的 `CancelToken`，或者外部标志位：

```dart title="超时"
final data = await fetch().timeout(const Duration(seconds: 8));
```

```dart title="页面销毁时取消请求"
class _SearchState extends State<SearchPage> {
  CancelToken? _token;

  Future<void> _search(String q) async {
    _token?.cancel();
    _token = CancelToken();
    try {
      final r = await dio.get(
        '/search',
        queryParameters: {'q': q},
        cancelToken: _token,
      );
      setState(() => _result = r.data);
    } on DioException catch (e) {
      if (CancelToken.isCancel(e)) return;   // 主动取消不提示错误
    }
  }

  @override
  void dispose() {
    _token?.cancel();
    super.dispose();
  }
}
```

## Isolate：真正的并行

isolate 是**独立的内存堆与事件循环**，互相不能共享对象，只能通过消息通信。这是 Dart 唯一能利用多核的方式。

| | Future / async | Isolate |
| --- | --- | --- |
| 并发 | 协作式，同一线程 | 真并行，多核 |
| 共享内存 | 共享 | 不共享，传消息 |
| 开销 | 很小 | 创建有成本（数十毫秒） |
| 适合 | IO 等待 | CPU 密集计算 |

```dart title="用 compute 处理一次重计算"
import 'package:flutter/foundation.dart';

List<int> heavySort(List<int> input) {
  final list = [...input];
  list.sort();
  return list;
}

Future<void> run() async {
  final sorted = await compute(heavySort, List.generate(200000, (i) => 200000 - i));
  debugPrint(sorted.first.toString());
}
```

`compute` 是最简单的用法：一次性把参数传给新 isolate，返回结果。它**适合单次大计算**，不适合频繁调用（每次创建都有开销）。

需要长期存在的 isolate，用 `Isolate.spawn` + `ReceivePort` / `SendPort`：

```dart title="常驻 isolate"
import 'dart:isolate';

Future<void> worker(SendPort reply) async {
  final port = ReceivePort();
  reply.send(port.sendPort);

  await for (final msg in port) {
    final n = msg as int;
    reply.send(n * n);   // 处理完回传
  }
}

Future<void> main() async {
  final reply = ReceivePort();
  await Isolate.spawn(worker, reply.sendPort);
  final workerPort = await reply.first as SendPort;

  final result = ReceivePort();
  reply.listen((m) => print('结果：$m'));
  workerPort.send(21);
}
```

::: warn isolate 能传什么
只能传**可序列化**的消息：基本类型、List、Map、`TransferableTypedData`，以及部分闭包。传 `BuildContext`、`Widget`、数据库连接都不行。最新 Dart 支持把 `TypedData` 零拷贝转移，适合大缓冲区。
:::

## 在 Flutter 里怎么选

| 任务 | 方案 |
| --- | --- |
| 网络请求 | `async/await`（IO 等待，不占 CPU） |
| 读小文件 | `async/await` |
| 解析大 JSON（几 MB） | isolate（`compute`） |
| 图片压缩、加解密 | isolate |
| 数据库复杂查询 | isolate（或数据库自身的线程） |
| 排序十万条数据 | isolate |
| 每帧都跑的计算 | 换算法，不要放 isolate |

**判断标准**：这个操作是否「消耗 CPU 且耗时超过 1 帧（约 16ms）」。是的话就该挪到 isolate。

## 不要在 build 里启动异步任务

```dart title="错误"
Widget build(BuildContext context) {
  loadData();       // 每次重建都会触发一次请求
  return ...;
}

// 正确：放到 initState 或状态管理的初始化里
@override
void initState() {
  super.initState();
  _load();
}
```

同理，`FutureBuilder` 的 `future` 参数不要在 `build` 里直接 `fetch()`，否则每次重建都会重新请求。应该把 future 存在 State 或 provider 里。

## 并发常见错误

| 错误 | 后果 | 正确做法 |
| --- | --- | --- |
| 循环里 `await` | 串行，慢 | `Future.wait` 并发 |
| 忘记 `await` | 错误被吞、时序错乱 | 用 `unawaited()` 显式忽略 |
| 在 isolate 里改 UI 状态 | 不生效 | 通过消息回传结果再 `setState` |
| 在 `build` 里触发请求 | 重复请求 | 放 `initState`/provider |
| 大 JSON 在主 isolate 解析 | 首屏卡顿 | `compute` |

## 小结

- Dart 单线程 + 事件循环，同步代码会冻结整个 UI；
- 微任务优先于事件，`await` 是让出控制权的点；
- `Future` 一次性结果，`Stream` 是随时间推送的多个结果；
- 取消要靠 `CancelToken` 或外部队列，`Future` 本身不可取消；
- 真正的并行只有 isolate，CPU 密集任务应该 `compute`；
- 别在 `build` 里启动异步或创建 Future；
- 并发用 `Future.wait`，超时用 `timeout`。

下一章讲路由与导航。
