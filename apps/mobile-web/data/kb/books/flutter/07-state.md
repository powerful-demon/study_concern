「选 Riverpod 还是 BLoC」是 Flutter 社区吵得最久的问题之一，但真正决定项目好坏的，往往不是选了哪个库，而是**状态放在了哪一层**。一个把服务端数据塞进 `setState`、又把全局主题放进 `ChangeNotifier` 的项目，换任何库都会烂。

本章先给状态分类，再逐个讲 `setState`、`provider`、Riverpod、BLoC 的适用边界，最后给选型与迁移路径。所有示例都可以在一个项目里共存，不需要二选一。

## 先分类：多数状态不需要状态管理库

状态管理的本质问题是三个：**这份数据属于谁、谁会改它、谁需要监听它**。按这三个问题把状态分四类，答案就清楚了。

| 类型 | 例子 | 生命周期 | 推荐方案 |
| --- | --- | --- | --- |
| 局部 UI 状态 | 开关是否展开、Tab 下标、输入框文字 | 与一个 Widget 同生共死 | `setState` |
| 跨页面共享状态 | 登录用户、购物车、已读列表 | 贯穿应用 | Riverpod / Provider / BLoC |
| 服务端数据状态 | 列表、详情、分页、加载与错误 | 随请求变化 | `AsyncNotifier`（或 BLoC + cubit） |
| 全局配置 | 主题模式、语言、调试开关 | 应用级 | `Notifier` + 本地持久化 |

前两类占了真实页面里 80% 以上的状态量。**一份只被一个页面用、活不过这个页面的数据，用 `setState` 就是最优解**，引入任何库都是纯成本和额外的心智负担。

判断标准可以很机械：如果这个数据只有当前 Widget 的 `build` 会读，且没有别的页面需要它，就留在这个 Widget 里。

## setState 的适用边界

`setState` 适合的典型场景：页面内的展开/收起、当前选中的 Tab、表单输入、一次简单请求后的局部加载态。

它什么时候开始失控？

1. 两个兄弟组件需要读同一份数据，只能靠父级往上提，越提越高，最终变成「顶层全知」的巨型 State。
2. 数据来源有多个页面，每个页面都各自请求一次、各自维护加载态，刷新时机不一致。
3. 需要单测的业务逻辑（分页、重试、缓存）写在 `_PageState` 里，测试只能起一个完整的 Widget。
4. 一个 `setState` 触发整页重建，而只想更新其中一个小角落。

坑在这里：第 4 条不是 `setState` 的错，而是粒度问题。`setState` 只能重建**自己所在的 State 子树**，无法精确到某个字段。如果页面本身很大，就要把会变的部分拆成独立的小 `StatefulWidget`，而不是急着换框架。

```dart title="lib/pages/search_field.dart"
import 'package:flutter/widgets.dart';

/// 典型的局部状态：只在这个 Widget 里活着，用 setState 最合适。
class SearchField extends StatefulWidget {
  const SearchField({super.key});

  @override
  State<SearchField> createState() => _SearchFieldState();
}

class _SearchFieldState extends State<SearchField> {
  String _keyword = '';

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        TextField(
          onChanged: (value) => setState(() => _keyword = value),
        ),
        Text('正在搜索：$_keyword'),
      ],
    );
  }
}
```

## 从 InheritedWidget 到 provider

上一章讲过 `InheritedWidget`：把数据挂在祖先上，后代通过 `dependOnInheritedWidgetOfExactType` 订阅。`provider` 就是把这套机制包装成好用 API 的库，核心是 `ChangeNotifier` + `InheritedProvider`。

`ChangeNotifier` 是 Flutter 自带的 `Listenable` 实现，调用 `notifyListeners()` 通知所有监听者。

```dart title="lib/cart/cart_model.dart"
import 'package:flutter/foundation.dart';

class CartLine {
  const CartLine({required this.sku, required this.qty});

  final String sku;
  final int qty;
}

class CartModel extends ChangeNotifier {
  final Map<String, int> _qtyBySku = {};

  int get totalCount =>
      _qtyBySku.values.fold(0, (sum, qty) => sum + qty);

  void add(String sku) {
    _qtyBySku.update(sku, (qty) => qty + 1, ifAbsent: () => 1);
    notifyListeners();
  }

  void remove(String sku) {
    _qtyBySku.remove(sku);
    notifyListeners();
  }
}
```

放置 Provider 是第一个容易出错的地方：`ChangeNotifierProvider` 必须放在**需要读取它的 Widget 之上**。放在 `Scaffold` 内部、而读取它的代码在 `Scaffold` 的参数里（比如 `appBar`），就会找不到 Provider。

```dart title="lib/app.dart"
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';

import 'cart/cart_model.dart';
import 'pages/cart_badge.dart';

class ShopApp extends StatelessWidget {
  const ShopApp({super.key});

  @override
  Widget build(BuildContext context) {
    return ChangeNotifierProvider(
      create: (_) => CartModel(),
      child: const MaterialApp(home: CartPage()),
    );
  }
}

class CartPage extends StatelessWidget {
  const CartPage({super.key});

  @override
  Widget build(BuildContext context) {
    return const Scaffold(body: Center(child: CartBadge()));
  }
}

Widget cartSummary(BuildContext context) {
  // select：只有 totalCount 变了才重建，其他字段变不影响
  final count = context.select<CartModel, int>((m) => m.totalCount);
  return Text('共 $count 件');
}
```

三种读取方式区别明确：

| 写法 | 是否订阅变化 | 何时用 |
| --- | --- | --- |
| `context.watch<T>()` | 是，整个对象变化就重建 | `build` 里要渲染数据 |
| `context.read<T>()` | 否，只取一次 | 事件回调里调用方法 |
| `context.select<T, R>()` | 是，只有 `R` 变化才重建 | 大对象里只关心一两个字段 |
| `Consumer<T>` | 是，只重建这个子树 | 想缩小重建范围，或需要控制 `child` |

`Consumer` 的价值在于重建范围：把会变的部分包进 `Consumer`，`child` 参数传进去的静态子树不会被重建。`context.watch` 写在哪个 Widget 的 `build` 里，就重建哪个 Widget，所以两者可以互相替代，取决于你想让重建发生在哪。

::: warn 不要在 build 里 read
`context.read` 拿到的对象 **不会订阅变化**。在 `build` 里 `read` 数据，数据变了界面不会刷新，这是 provider 最常见的问题，而且它不报错，只是「不更新」。
:::

::: note 组件库迁移
Flutter 3.50 起 `package:flutter/material.dart` 与 `package:flutter/cupertino.dart` 已废弃，官方拆出 `package:material_ui` 与 `package:cupertino_ui`。本章示例按惯例仍写 `material.dart`，新项目请参照第 06 章迁移，或直接跑 `dart fix --apply --code=migrate_design_widgets`。
:::

## Riverpod：推荐默认方案

Riverpod 是 `provider` 作者的第二代作品，解决了 `provider` 的三个痛点：找不到 Provider 的运行时错误、编译期拿不到类型安全、以及测试时要在 Widget 树里造环境。Riverpod 的 provider 是**全局变量**，不依赖 `BuildContext` 查找，因此可以在任何地方读、可以直接单测。

核心概念只有几个：

- `Provider`：只读的派生值或注入的依赖（如 Repository）。
- `StateProvider`：一个可变值的简单包装，适合少量、简单的状态。
- `Notifier` / `NotifierProvider`：同步的状态类，有方法可以改状态。
- `AsyncNotifier` / `AsyncNotifierProvider`：异步状态类，状态被包装成 `AsyncValue`。
- `ref.watch` 订阅、`ref.read` 读一次、`ref.listen` 监听副作用、`ref.invalidate` 让 provider 重新计算。

这些 API 都是 `flutter_riverpod` 3.x 的写法，与 2.x 基本兼容，主要差别是 3.x 回归了统一的 `Notifier` 基类和 `ref.listen` 的签名。

### 分层示例：Repository + AsyncNotifier + Widget

下面是一个完整的「商品列表」实现，三层职责清晰：Repository 负责取数，AsyncNotifier 负责状态与业务，Widget 只管渲染。

```dart title="lib/products/product.dart"
class Product {
  const Product({
    required this.id,
    required this.name,
    required this.price,
    required this.stock,
  });

  final String id;
  final String name;
  final double price;
  final int stock;
}
```

```dart title="lib/products/product_repository.dart"
import 'product.dart';

abstract class ProductRepository {
  Future<List<Product>> fetchAll();
  Future<List<Product>> search(String keyword);
}

class HttpProductRepository implements ProductRepository {
  @override
  Future<List<Product>> fetchAll() async {
    await Future<void>.delayed(const Duration(milliseconds: 300));
    return const [
      Product(id: 'p1', name: '机械键盘', price: 499, stock: 12),
      Product(id: 'p2', name: '静音鼠标', price: 129, stock: 0),
    ];
  }

  @override
  Future<List<Product>> search(String keyword) async {
    final all = await fetchAll();
    return all
        .where((p) => p.name.contains(keyword))
        .toList(growable: false);
  }
}
```

```dart title="lib/products/product_notifier.dart"
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'product.dart';
import 'product_repository.dart';

final productRepositoryProvider = Provider<ProductRepository>(
  (ref) => HttpProductRepository(),
);

final productListProvider =
    AsyncNotifierProvider<ProductListNotifier, List<Product>>(
  ProductListNotifier.new,
);

class ProductListNotifier extends AsyncNotifier<List<Product>> {
  String _keyword = '';

  @override
  Future<List<Product>> build() {
    final repository = ref.watch(productRepositoryProvider);
    return _keyword.isEmpty
        ? repository.fetchAll()
        : repository.search(_keyword);
  }

  Future<void> search(String keyword) async {
    _keyword = keyword;
    state = const AsyncValue.loading();
    state = await AsyncValue.guard(() async {
      final repository = ref.read(productRepositoryProvider);
      return repository.search(keyword);
    });
  }

  Future<void> refresh() async {
    state = const AsyncValue.loading();
    state = await AsyncValue.guard(() {
      return ref.read(productRepositoryProvider).fetchAll();
    });
  }
}
```

```dart title="lib/products/product_list_page.dart"
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'product_notifier.dart';

class ProductListPage extends ConsumerStatefulWidget {
  const ProductListPage({super.key});

  @override
  ConsumerState<ProductListPage> createState() => _ProductListPageState();
}

class _ProductListPageState extends ConsumerState<ProductListPage> {
  @override
  void initState() {
    super.initState();
    // 每次进入页面刷新一次，返回结果里只显示一次 snackbar
    WidgetsBinding.instance.addPostFrameCallback((_) {
      ref.invalidate(productListProvider);
    });
  }

  @override
  Widget build(BuildContext context) {
    final products = ref.watch(productListProvider);

    ref.listen(productListProvider, (previous, next) {
      if (next.hasError && !next.isLoading) {
        ScaffoldMessenger.of(context)
            .showSnackBar(const SnackBar(content: Text('加载失败')));
      }
    });

    return Scaffold(
      body: products.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (error, stack) => Center(child: Text('出错：$error')),
        data: (items) => RefreshIndicator(
          onRefresh: () =>
              ref.read(productListProvider.notifier).refresh(),
          child: ListView.builder(
            itemCount: items.length,
            itemBuilder: (context, index) => ListTile(
              title: Text(items[index].name),
              subtitle: Text('库存 ${items[index].stock}'),
            ),
          ),
        ),
      ),
    );
  }
}
```

几个关键点：

- `AsyncValue.guard` 自动把异常包成 `AsyncError`，不用手写 `try/catch`，状态永远是完整的三种之一。
- `ref.listen` 适合副作用（弹提示、跳转、写日志）；`ref.watch` 只用于渲染，不要在 `listener` 里再 `watch`。
- `ref.invalidate` 让 provider 重新执行 `build()`，页面因此得到新数据；`ref.refresh` 是「失效并立刻返回新值」的简写。
- `ConsumerStatefulWidget` 给 `State` 提供了 `ref`，也就让 `initState` 里能用 `ref.invalidate`。

::: tip 让 provider 自动回收
默认情况下 provider 一旦创建就一直缓存，页面离开也不释放。给 provider 加 `.autoDispose`（或用 `NotifierProvider.autoDispose`）可以让它在无人监听时销毁，避免列表页的旧数据越攒越多，也保证再次进入时拿到最新数据。
:::

## flutter_bloc：Event、State 与 Bloc

BLoC（Business Logic Component）的思想是把状态变化表达成事件流：UI 发 **Event**，Bloc 处理并产出 **State**，UI 订阅 State 渲染。它比 Riverpod 重，但强约束带来的可预测性在小团队协作中很有价值。

```dart title="lib/bloc/cart_bloc.dart"
import 'package:flutter_bloc/flutter_bloc.dart';

// ---- Event ----
sealed class CartEvent {
  const CartEvent();
}

final class CartItemAdded extends CartEvent {
  const CartItemAdded(this.sku);

  final String sku;
}

final class CartItemRemoved extends CartEvent {
  const CartItemRemoved(this.sku);

  final String sku;
}

// ---- State ----
class CartState {
  const CartState({
    this.items = const {},
    this.status = CartStatus.loaded,
  });

  final Map<String, int> items;
  final CartStatus status;

  int get totalCount => items.values.fold(0, (sum, qty) => sum + qty);

  CartState copyWith({
    Map<String, int>? items,
    CartStatus? status,
  }) {
    return CartState(
      items: items ?? this.items,
      status: status ?? this.status,
    );
  }
}

enum CartStatus { loading, loaded }

// ---- Bloc ----
class CartBloc extends Bloc<CartEvent, CartState> {
  CartBloc() : super(const CartState()) {
    on<CartItemAdded>(_onAdded);
    on<CartItemRemoved>(_onRemoved);
  }

  void _onAdded(CartItemAdded event, Emitter<CartState> emit) {
    final next = Map<String, int>.from(state.items);
    next.update(event.sku, (qty) => qty + 1, ifAbsent: () => 1);
    emit(state.copyWith(items: next));
  }

  void _onRemoved(CartItemRemoved event, Emitter<CartState> emit) {
    final next = Map<String, int>.from(state.items)..remove(event.sku);
    emit(state.copyWith(items: next));
  }
}
```

`on<Event>` 把处理函数注册到事件处理器上，`emit` 产出新 State。`BlocBuilder` 负责重建，`BlocListener` 负责副作用，两者可以组合成 `BlocConsumer`。

```dart title="lib/bloc/cart_button.dart"
import 'package:flutter/material.dart';
import 'package:flutter_bloc/flutter_bloc.dart';

import 'cart_bloc.dart';

class CartButton extends StatelessWidget {
  const CartButton({super.key, required this.sku});

  final String sku;

  @override
  Widget build(BuildContext context) {
    return BlocBuilder<CartBloc, CartState>(
      buildWhen: (prev, next) => prev.items != next.items,
      builder: (context, state) {
        final qty = state.items[sku] ?? 0;
        return TextButton(
          onPressed: () => context
              .read<CartBloc>()
              .add(CartItemAdded(sku)),
          child: Text(qty == 0 ? '加入购物车' : '已加 $qty 件'),
        );
      },
    );
  }
}
```

顶层注册 Bloc 用 `MultiBlocProvider`（只有一个时用 `BlocProvider` 即可），放在 `MaterialApp` 之上，全应用都能 `context.read<CartBloc>()`：

```dart title="lib/main.dart"
import 'package:flutter/material.dart';
import 'package:flutter_bloc/flutter_bloc.dart';

import 'bloc/cart_bloc.dart';
import 'pages/cart_page.dart';

void main() => runApp(const BlocApp());

class BlocApp extends StatelessWidget {
  const BlocApp({super.key});

  @override
  Widget build(BuildContext context) {
    return BlocProvider(
      create: (_) => CartBloc(),
      child: const MaterialApp(home: CartPage()),
    );
  }
}
```

`BlocProvider` 在 Widget 卸载时会自动调用 `bloc.close()`，不需要手动 `dispose`；这一点和 Riverpod 的 `.autoDispose`、provider 的 `ChangeNotifierProvider` 是一致的思路。

BLoC 的优势：

- 事件与状态的流转是显式的，新人能顺着 event 列表读懂全部业务分支。
- 状态是 `print` 得出来的纯数据，配合 `BlocObserver` 可以统一记录、复现。
- Bloc 的单元测试是纯 Dart 的 `emit` 断言，不涉及 Widget。

代价也很实在：每个功能要写 Event 类、State 类、`copyWith`、Bloc 本体、providers 注册，样板代码比 Riverpod 多 2 到 3 倍。功能颗粒度小、UI 状态多的场景会觉得笨重。

## 对比与打分

| 方案 | 一句话定位 | 团队规模 | 测试性 | 学习成本 | 样板代码 |
| --- | --- | --- | --- | --- | --- |
| `setState` | 单 Widget 内部状态，零依赖 | 1–3 人 | 只能做 Widget 测试 | 极低 | 无 |
| `provider` | `InheritedWidget` 的易用封装，成熟稳妥 | 1–10 人 | 中，依赖 Widget 树 | 低 | 少 |
| Riverpod | 类型安全、可组合、易测试，官方推荐方向 | 2–20 人 | 高，纯 Dart 可测 | 中 | 少到中 |
| BLoC | 事件驱动、强约束、可追溯 | 5 人以上大型团队 | 高，纯 Dart 可测 | 中高 | 中到多 |
| GetX | 全家桶式框架，路由/状态/依赖一把抓 | 视团队而定 | 低，隐藏依赖多 | 低 | 极少 |

评分（5 分制，越高越友好）：

| 维度 | setState | provider | Riverpod | BLoC | GetX |
| --- | --- | --- | --- | --- | --- |
| 团队规模适配 | 1 | 3 | 5 | 4 | 2 |
| 测试性 | 2 | 3 | 5 | 5 | 2 |
| 学习成本 | 5 | 4 | 3 | 2 | 4 |
| 样板代码 | 5 | 4 | 4 | 2 | 5 |
| 编译期安全 | 2 | 3 | 5 | 4 | 1 |

GetX 的争议集中在一点：它用全局变量和隐式依赖换来了极少的写法，这让「这个值是哪来的」很难搜到，也让单测和重构变难。它在小工具类项目里确实顺手，但在需要多人协作、长期维护的项目里，可维护性风险明显偏高。不建议在核心业务里用它作为首选。

## 选型建议与迁移路径

给一套可以照着走的决策：

1. 新项目、没有历史包袱：`flutter_riverpod` 3.x。单测便利、`AsyncValue` 天然处理加载与错误、对 `BuildContext` 无依赖。
2. 老项目已经在用 `provider`，且运行正常：**不要为了换框架而迁移**。把新页面按 Riverpod 写、老页面不动，逐步替换成本最低。
3. 团队规模在 5 人以上、业务规则多、需要严格追溯和审计：`flutter_bloc` 的显式事件流值得那份样板代码。
4. 一个人做小工具：`setState` + 一两个 `InheritedWidget` 足够，别上框架。

迁移 `provider` 到 Riverpod 的常见路径：

- 先把 `ChangeNotifier` 改成 `Notifier`，`notifyListeners()` 改成给 `state` 赋值。
- `context.watch<T>()` 改成 `ref.watch(tProvider)`，`context.read<T>()` 改成 `ref.read(tProvider.notifier)`。
- 把 `MultiProvider` 的顶层注册改成 `ProviderScope` 和 provider 声明。
- 每迁完一个模块，删掉对应的 `ChangeNotifierProvider`，最后清掉依赖。

## 常见错误

::: danger 在 build 里写 ref.read
在 `build` 里用 `ref.read` 读数据，数据变了界面不重建。`ref.read` 的正确位置是事件回调、`initState` 里的非渲染逻辑、以及 `Notifier` 内部。要在 `build` 里拿数据，永远用 `ref.watch`。
:::

- **Provider 放在 `Scaffold` 内部**：`Scaffold(appBar: AppBar(actions: [Consumer...]))` 在 `Scaffold` 的构造参数里就执行了，此时 `Scaffold` 还没挂载，它的子级不包含这些参数里的 Widget。Provider 要放在 `MaterialApp` 之上，或者至少放在 `Scaffold` 之上。
- **忘记 `dispose`**：`ChangeNotifier` 通过 `ChangeNotifierProvider` 创建时会自动释放；但用 `Provider(create: (_) => MyController())` 手动创建又持有 `TextEditingController`、`StreamSubscription` 的话，必须自己写 `ref.onDispose(...)`。
- **状态放错层级导致整棵树重建**：把高频变化的值（输入框文字、滚动位置）放到最顶层 Provider，页面里所有 `watch` 到它的 Widget 都会跟着重建。正确做法是按「谁需要就放在谁上面」的最近公共祖先原则放置。
- **在 `ref.listen` 里调 `setState`**：`ref.listen` 已经在 `build` 的回调里了，再 `setState` 会变成「重建中请求重建」。副作用要放到 `addPostFrameCallback` 或直接交给框架 API。
- **把 `AsyncValue` 直接当数据用**：`products.value` 可能是 `null`，`products.when` 才安全。用 `valueOrNull` 再接 `?? []` 要清楚这是不是想要的降级行为。

## 小结

- 状态先分类：局部 UI、跨页共享、服务端数据、全局配置；前两类大多数情况用 `setState` 就够。
- `setState` 的失控信号是「状态被迫往上提」「多页面各自维护同一份数据」「业务逻辑无法单测」。
- `provider` 是 `InheritedWidget` 的易用封装，`watch` 订阅、`read` 取值、`select` 细粒度重建。
- Riverpod 用全局 provider 摆脱 `BuildContext` 查找，`AsyncValue.guard` + `ref.invalidate` 覆盖了异步的绝大多数场景。
- BLoC 用 Event/State 的显式流转换取可追溯性，适合大团队和复杂业务，代价是样板代码。
- GetX 写法极简，但隐式依赖和全局状态牺牲了可维护性，不建议作为核心业务首选。
- 迁移原则是「新代码用新方案，老代码只在顺手时改」，一次全量迁移的收益通常抵不上风险。
- 最常见的三个坑：`build` 里 `ref.read`、Provider 放得比使用者低、状态层级放得过高导致整棵树重建。
