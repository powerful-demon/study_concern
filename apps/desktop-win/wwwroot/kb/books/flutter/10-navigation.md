从「点一下打开新页面」到「深链接直接进入订单详情」，导航决定了 App 的骨架。Flutter 有两套导航 API：命令式的 Navigator 1.0 和声明式的 Router API（Navigator 2.0），第三方推荐 `go_router`。

## Navigator 1.0：push 与 pop

```dart title="最基础的页面跳转"
Navigator.of(context).push(
  MaterialPageRoute(builder: (_) => const DetailPage(id: '42')),
);

Navigator.of(context).pop();
```

`Navigator` 维护一个**路由栈**，`push` 入栈、`pop` 出栈。这个模型直观，但有几个局限：

- 路由与 UI 状态分离，**深链接、Web URL 难对应**；
- 页面之间传数据要靠构造参数，返回结果靠 `pop(result)`；
- 系统返回键、浏览器后退难以统一处理。

## Router API（Navigator 2.0）

Router API 是声明式的：用一份「路由配置 + 当前状态」推导出路由栈。

```dart title="MaterialApp.router"
MaterialApp.router(
  routerConfig: router,
  theme: lightTheme,
);
```

它把「路由是状态」这件事显式化，代价是手写较繁琐。**所以实际项目几乎都直接用 `go_router`**，它就是 Router API 的易用封装。

## go_router 基础

```yaml title="pubspec.yaml"
dependencies:
  go_router: ^16.0.0
```

```dart title="lib/router.dart"
import 'package:go_router/go_router.dart';

final router = GoRouter(
  initialLocation: '/',
  routes: [
    GoRoute(
      path: '/',
      builder: (context, state) => const HomePage(),
    ),
    GoRoute(
      path: '/orders',
      builder: (context, state) => const OrderListPage(),
      routes: [
        GoRoute(
          path: ':id',
          builder: (context, state) => OrderDetailPage(
            id: state.pathParameters['id']!,
          ),
        ),
      ],
    ),
    GoRoute(
      path: '/login',
      builder: (context, state) => const LoginPage(),
    ),
  ],
);
```

```dart title="跳转与传参"
context.push('/orders/42');                       // 入栈
context.go('/orders/42');                         // 替换整个栈
context.replace('/orders/42');                    // 替换当前页
context.pushNamed('orderDetail', pathParameters: {'id': '42'});

// query 参数
context.push('/orders/42?tab=logs');
final tab = GoRouterState.of(context).uri.queryParameters['tab'];
```

| 方法 | 栈行为 | 典型场景 |
| --- | --- | --- |
| `go` | 替换整个路由栈 | 底栏切换、深链接 |
| `push` | 压入新栈帧 | 详情页 |
| `replace` | 替换当前栈帧 | 登录后跳首页 |
| `pop` | 出栈 | 返回 |

## 带 Shell 的底部导航

底部标签栏是常见结构，`StatefulShellRoute` 能让每个 tab 保持自己的导航栈：

```dart title="底部导航的 Router 结构"
final router = GoRouter(
  initialLocation: '/home',
  routes: [
    StatefulShellRoute.indexedStack(
      builder: (context, state, navigationShell) {
        return ScaffoldWithNav(
          navigationShell: navigationShell,
        );
      },
      branches: [
        StatefulShellBranch(routes: [
          GoRoute(path: '/home', builder: (_, _) => const HomePage()),
        ]),
        StatefulShellBranch(routes: [
          GoRoute(path: '/orders', builder: (_, _) => const OrderListPage()),
        ]),
        StatefulShellBranch(routes: [
          GoRoute(path: '/me', builder: (_, _) => const MePage()),
        ]),
      ],
    ),
  ],
);
```

```dart title="导航壳"
class ScaffoldWithNav extends StatelessWidget {
  const ScaffoldWithNav({super.key, required this.navigationShell});

  final StatefulNavigationShell navigationShell;

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      body: navigationShell,
      bottomNavigationBar: NavigationBar(
        selectedIndex: navigationShell.currentIndex,
        onDestinationSelected: (i) => navigationShell.goBranch(
          i,
          initialLocation: i == navigationShell.currentIndex,
        ),
        destinations: const [
          NavigationDestination(icon: Icon(Icons.home), label: '首页'),
          NavigationDestination(icon: Icon(Icons.receipt), label: '订单'),
          NavigationDestination(icon: Icon(Icons.person), label: '我的'),
        ],
      ),
    );
  }
}
```

`goBranch` 的第二个参数 `initialLocation: true` 表示「再点一次当前 tab 回到该 tab 的根页面」，这是 iOS 用户的习惯。

## 重定向与登录态

`redirect` 是守卫登录态的标准做法：

```dart title="登录拦截"
final router = GoRouter(
  redirect: (context, state) {
    final loggedIn = authService.isLoggedIn;
    final isLogin = state.matchedLocation == '/login';

    if (!loggedIn && !isLogin) return '/login?from=${state.uri}';
    if (loggedIn && isLogin) return '/';
    return null;   // 不重定向
  },
  refreshListenable: authService,   // 登录状态变化时重新评估
  routes: [...],
);
```

`refreshListenable` 很关键：登录或退出后要触发重新计算，否则跳转不会发生。

::: warn redirect 是同步的
不要在 `redirect` 里 `await` 网络请求。需要异步判断登录态时，在启动时先把状态读进内存（比如从安全存储读 token），`redirect` 只做同步判断。
:::

## 错误页与深链接

```dart title="错误处理"
final router = GoRouter(
  errorBuilder: (context, state) => Scaffold(
    body: Center(
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const Text('页面不存在'),
          TextButton(
            onPressed: () => context.go('/'),
            child: const Text('返回首页'),
          ),
        ],
      ),
    ),
  ),
);
```

深链接需要平台配置：Android 的 `intent-filter`、iOS 的「Associated Domains」、Web 的 `index.html` base href。**配置完一定要用真机验证**，模拟器与浏览器行为可能不同。

## 返回结果

```dart title="页面间返回结果"
// 打开并等待结果
final result = await context.push<String>('/edit');

// 返回时携带结果
context.pop('保存成功');
```

`await` 之后的 `context` 使用前要检查 `mounted`：

```dart title="async gap 后的 context"
final ok = await context.push<bool>('/confirm');
if (!context.mounted) return;
if (ok == true) showSnack(context, '已确认');
```

## 导航相关的问题

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| 「Navigator 找不到」 | 用了 `Navigator.of` 但没在 `MaterialApp` 下 | 确认有 `MaterialApp`/`CupertinoApp` 包裹 |
| 底栏切 tab 后栈丢失 | 没用 `StatefulShellRoute` | 改用 shell 路由 |
| 深链接跳转失败 | 平台 intent-filter 或域名关联没配 | 检查原生配置并用真机测 |
| 登录后仍停留登录页 | 没有 `refreshListenable` | 监听登录状态触发刷新 |
| 返回键直接退出 | Android 返回键未处理 | 用 `PopScope` 拦截确认退出 |

```dart title="拦截返回"
PopScope(
  canPop: false,
  onPopInvokedWithResult: (didPop, result) async {
    if (didPop) return;
    final leave = await showDialog<bool>(
      context: context,
      builder: (_) => AlertDialog(
        title: const Text('退出编辑？'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('继续编辑'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('退出'),
          ),
        ],
      ),
    );
    if (leave == true && context.mounted) context.pop();
  },
  child: const EditPage(),
);
```

## 小结

- Navigator 1.0 是命令式的栈操作，简单但难对应 URL 与深链接；
- Router API 把路由变成声明式状态，`go_router` 是它的易用封装；
- `go` 替换整个栈、`push` 入栈、`replace` 替换当前、`pop` 出栈；
- 底部 tab 用 `StatefulShellRoute` 保留各自导航栈；
- 登录态用 `redirect` + `refreshListenable` 同步判断；
- async gap 之后用 `context` 要检查 `mounted`；
- 深链接要配原生工程，必须真机验证。

下一章讲表单、手势与动画。
