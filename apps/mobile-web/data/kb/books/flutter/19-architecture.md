三个人、六个月、二十万行 Dart 代码，在第七个月突然没人敢改 `user` 相关逻辑了。页面里直接调 HTTP，模型里混着 UI 文案，测试要靠真机跑——这就是「没有架构」的样子。架构不是画图，是让下一个人知道「这段代码该放哪、改哪里不会连带塌方」。

本章只谈能落地的东西：目录怎么分、依赖怎么注入、lint 怎么约束、多环境怎么切、CI 怎么兜底。挑一种规则坚持下去，比追最新范式更有用。

## 四层分层

把每段代码归到四个层次，边界用 import 方向锁死：**外层依赖内层，内层不知道外层存在**。

- **presentation**：页面、Widget、主题。只负责渲染和用户事件。
- **application**：状态管理、用例（use case）。把用户意图翻译成对仓库的调用。
- **domain**：实体、值对象、仓库接口。纯 Dart，不 import Flutter。
- **data**：远程数据源、本地数据源、仓库实现、DTO。

```text title="项目目录结构"
lib/
  main.dart
  app.dart
  core/
    error/
      failure.dart              # 统一错误类型
    network/
      api_client.dart
      auth_interceptor.dart
    di/
      providers.dart            # 全局 provider 注册
  features/
    auth/
      presentation/
        login_page.dart
        login_controller.dart
      application/
        auth_service.dart
      domain/
        account.dart
        auth_repository.dart
      data/
        auth_api.dart
        auth_repository_impl.dart
        token_store.dart
    order/
      presentation/
      application/
      domain/
      data/
  shared/
    widgets/
      async_value_view.dart
```

判定这段代码属于哪一层，用三个问题就够了：

1. 这段代码 import 了 `package:flutter/material.dart` 吗？是，就不在 domain 层。
2. 它知道 HTTP、JSON、数据库的细节吗？知道，就在 data 层。
3. 换个后端协议、换个页面，它还需要改吗？不需要，说明它在 domain 层，是对的。

方向违规的典型症状：`domain/order.dart` 里出现 `import 'package:dio/dio.dart'`，或者 `Order` 模型上带着一个 `BuildContext`。

## feature-first 还是 layer-first

| 维度 | feature-first（按模块） | layer-first（按层） |
| --- | --- | --- |
| 目录形态 | `features/auth/{presentation,data,domain}` | `presentation/`、`data/`、`domain/` 全局分 |
| 找代码 | 按业务找，一个功能的文件都在一处 | 按技术找，全项目的页面都在一个目录 |
| 模块边界 | 天然隔离，越界 import 显眼 | 边界容易糊，谁都能 import 谁 |
| 多人并行 | 按功能分工，冲突少 | 同一层改动容易撞车 |
| 团队扩张 | 新增模块就是新增目录 | 新模块要往六个地方加文件 |
| 公共代码归属 | 需要单独的 `core` / `shared` | 天然就有一层放公共件 |

**建议默认 feature-first**。超过三个业务模块、有两个人以上同时开发时，按层的目录很快会变成「所有页面互相 import」的泥潭。

layer-first 也不是一无是处：项目只有一个大模块、团队只有一个人、模块之间共享极多的时候，它反而更简单，少一层目录跳转。选它就要接受「东西越堆越散」。

::: tip 模块之间怎么通信
feature 之间不要互相 import 对方的页面。共享的数据放 `core` 或 `shared`，跨模块导航通过路由名 / `go_router` 路径，不直接拿对方的 Widget 类。
:::

## 依赖注入与测试替身

Riverpod 本身就是依赖注入容器。provider 覆盖（`overrideWith`）是它最值钱的能力之一：测试时把仓库换成假实现，业务代码一行不改。

```dart title="lib/core/di/providers.dart"
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../features/auth/data/auth_api.dart';
import '../../features/auth/data/auth_repository_impl.dart';
import '../../features/auth/domain/auth_repository.dart';
import '../network/api_client.dart';

final apiClientProvider = Provider<ApiClient>((ref) {
  return ApiClient(const String.fromEnvironment('API_BASE_URL'));
});

final authRepositoryProvider = Provider<AuthRepository>((ref) {
  // 只暴露接口，实现细节关在 data 层
  return AuthRepositoryImpl(
    api: AuthApi(ref.watch(apiClientProvider)),
  );
});
```

```dart title="test/login_test.dart"
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:shop_app/core/di/providers.dart';
import 'package:shop_app/features/auth/domain/auth_repository.dart';

class FakeAuthRepository implements AuthRepository {
  int loginCalls = 0;

  @override
  Future<void> login(String email, String password) async {
    loginCalls++;
    if (password.length < 8) throw Exception('密码错误');
  }

  @override
  Future<void> logout() async {}
}

void main() {
  test('登录失败时不重复调用仓库', () async {
    final fake = FakeAuthRepository();
    final container = ProviderContainer(
      overrides: [authRepositoryProvider.overrideWithValue(fake)],
    );
    addTearDown(container.dispose);

    final repo = container.read(authRepositoryProvider);
    await expectLater(
      repo.login('a@b.com', '123'),
      throwsA(isA<Exception>()),
    );
    expect(fake.loginCalls, 1);
  });
}
```

覆盖的三种做法：

- `overrideWithValue(fake)`：最简单，直接替换实例。
- `overrideWith((ref) => FakeRepository())`：需要根据其他 provider 构造时用。
- 在 `ProviderScope(overrides: ...)` 里覆盖：Widget 测试时作用于整棵树。

GetIt 一句话：服务定位器（service locator）方式的轻量 DI，注册单例 / 工厂后通过 `getIt<T>()` 取用，适合不想引入 Riverpod 或迁移成本高的老项目；代价是依赖不显式、测试要手动 `reset`。

## 代码生成生态

| 包 | 生成什么 | 典型命令 |
| --- | --- | --- |
| `build_runner` | 驱动所有 builder | `dart run build_runner build` |
| `json_serializable` | `fromJson` / `toJson` | 同上 |
| `freezed` | 值相等、`copyWith`、`sealed` 联合类型 | 同上 |
| `riverpod_generator` | 由函数 / 类自动生成 provider | 同上 |
| `drift_dev` | 数据库表、查询、迁移校验 | 同上 |

生成代码要不要进仓库？判断标准是**构建环境是否可控**：

- **进仓库**：CI 不跑生成、发布走本地构建、团队里有 IDE 缓存差异、审查时想看到 API 变化。合并后 diff 大、冲突多。
- **不进仓库**（`.gitignore` 掉 `*.g.dart`、`*.freezed.dart`）：CI 统一生成、仓库瘦、diff 干净。代价是每次检出后都要 `build_runner build` 一次，否则 IDE 满屏报错。

**给大多数团队的建议：不进仓库，CI 里统一生成**。并在 CI 的 `analyze` 之前显式跑一次生成，避免「本地生成过、CI 没生成」的假绿。只有一个例外：临时的私人仓库，或者构建机网络受限拉不到生成依赖时，进仓库更省心。

::: warn 生成文件冲突别删了重来
`--delete-conflicting-outputs` 解决的是「生成器配置变了」的冲突。`*.g.dart` 被手工改过、出现奇怪重复定义时，先删掉对应生成文件再生成，不要直接改 `.g.dart` 里的内容——下次生成就覆盖了。
:::

## analysis_options.yaml

lint 是团队里最便宜的一致性工具。`flutter_lints` 提供官方推荐集，`custom_lint` 让第三方规则（如 `riverpod_lint`）也能接入。

```yaml title="analysis_options.yaml"
include: package:flutter_lints/flutter.yaml

analyzer:
  plugins:
    - custom_lint
  exclude:
    - "**/*.g.dart"
    - "**/*.freezed.dart"
    - "build/**"
  errors:
    invalid_annotation_target: ignore   # freezed 与 json_serializable 共用
    todo: ignore
  language:
    strict-casts: true
    strict-inference: true
    strict-raw-types: true

linter:
  rules:
    prefer_single_quotes: true
    prefer_const_constructors: true
    prefer_const_declarations: true
    avoid_print: true
    cancel_subscriptions: true
    close_sinks: true
    use_build_context_synchronously: true
    unawaited_futures: false
```

几处值得单独说明：

- `include` 是继承关系，项目的规则叠加在官方包之上。不要整段复制 `flutter_lints` 的规则再改，保持 `include` 更好升级。
- `strict-casts` / `strict-inference` / `strict-raw-types` 这三个分析器开关比大多数 lint 规则更有用，它们能让隐式 `dynamic` 暴露出来。
- `errors:` 里可以把某条规则从 `warning` 调成 `error`，让 CI 直接失败；也可以临时 `ignore` 掉和生成代码冲突的那一条。

`// ignore` 的边界：**只能在真的无法解决、且原因可写出来的位置用**，必须带原因。

```dart title="lib/features/auth/presentation/login_page.dart"
// framework 回调的参数由外部调用方传入，这里有意不读取
// ignore: avoid_unused_constructor_parameters
void _handleLogin(bool callback, String email) {
  debugPrint('$email -> $callback');
}
```

能引 `// ignore` 的场景其实很少：生成代码的误报、插件 API 的历史兼容、确实需要 `print` 的调试分支。凡是「为了过 CI」而加的 ignore，都应该开一张技术债单。`avoid_print` 这类规则不要全局关闭，用 `debugPrint` 或自己封装的 logger 代替。

## 多环境与构建配置

一套代码跑三套环境（dev / staging / prod），关键是配置在编译期注入，而不是写死在代码里。

```dart title="lib/core/config/app_config.dart"
class AppConfig {
  const AppConfig({
    required this.baseUrl,
    required this.apiKey,
    required this.env,
  });

  // 从编译期常量读取，const 构造才能被编译器优化
  factory AppConfig.fromEnvironment() => const AppConfig(
        baseUrl: String.fromEnvironment(
          'API_BASE_URL',
          defaultValue: 'https://api.dev.example.com',
        ),
        apiKey: String.fromEnvironment('API_KEY'),
        env: String.fromEnvironment('ENV', defaultValue: 'dev'),
      );

  final String baseUrl;
  final String apiKey;
  final String env;

  bool get isProd => env == 'prod';
}
```

```text title="config/prod.json"
{
  "API_BASE_URL": "https://api.example.com",
  "ENV": "prod"
}
```

`--dart-define-from-file` 读取 JSON 中的字符串键值，当作 `--dart-define` 逐条注入，所以 JSON 里的键名要和 `String.fromEnvironment('...')` 的键名完全一致。

```bash title="终端"
# 单个变量
flutter run --dart-define=ENV=staging
# 从 JSON 文件批量注入，JSON 的 key 就是 dart-define 的键
flutter build apk --release --dart-define-from-file=config/prod.json
flutter build ipa --release --dart-define-from-file=config/prod.json
```

注意几点：

- `String.fromEnvironment` 必须在 `const` 上下文中调用才有效；在普通变量里调用，值可能取不到。
- `--dart-define` 的值会进产物，可以被反编译看到。`API_KEY` 只是占位，真正的密钥不能这么传，服务端密钥要有自己的安全通道。
- 切换 baseUrl 只能用不同的构建命令重建，热重载不会生效——它编译期就确定了。
- 不同包名与图标：Android 用 product flavors、iOS 用 schemes + xcconfig 配置各自的 `applicationId` / `bundle identifier`，并按 flavor 指定图标资源。Flutter 的 `--flavor` 参数只是把这两侧的选择传下去。

::: key dev 包和 prod 包要能同时装在一台手机上
这是发现配置错误最快的方式。两个包名不同、图标不同、baseUrl 不同，测试和产品经理就不会拿 dev 包当正式版验收。
:::

## 包管理与版本约束

```yaml title="pubspec.yaml"
name: shop_app
description: 一个示例应用
publish_to: none
version: 1.4.0+41

environment:
  sdk: ^3.14.0
  flutter: ">=3.50.0"

dependencies:
  flutter:
    sdk: flutter
  dio: ^5.7.0
  flutter_riverpod: ^3.0.0
  go_router: ^17.0.0
  json_annotation: ^4.9.0

dev_dependencies:
  flutter_test:
    sdk: flutter
  flutter_lints: ^6.0.0
  build_runner: ^2.4.13
  json_serializable: ^6.9.0
```

- `^` 表示「兼容升级」：`^5.7.0` 允许到 `5.x` 的最新版，不允许 `6.0.0`。对语义化版本（semver）的库这套规则很好用。
- 精确版本 `5.7.0` 只在特殊情况下用：上游有已知 bug、或者版本严重不稳定。
- 新依赖先用 `flutter pub add dio`，让 pub 选一个兼容当前 SDK 的版本，再手工调整约束。
- `publish_to: none` 明确表示不发布到 pub.dev，避免误传。

`pubspec.lock` 要不要提交：

| 项目类型 | 是否提交 `pubspec.lock` | 原因 |
| --- | --- | --- |
| 应用（App） | 提交 | 保证所有人、CI 用完全相同的依赖版本 |
| 可发布的库 / 插件 | 不提交 | 使用方自己解析依赖，lock 会造成冲突 |
| 内部共享组件包 | 提交 | 团队内可复现构建优先 |

升级依赖：`flutter pub upgrade` 只升到约束范围内的版本；要跨大版本，用 `flutter pub upgrade --major-versions`，它会自动改写 `pubspec.yaml` 里的约束。升级后 **必须跑一遍 `flutter test` 和真机冒烟**，大版本变更的 breaking change 不会被类型系统全部拦住。Flutter SDK 本身与依赖强绑定，升级 SDK 之前看一遍 `flutter pub outdated` 的输出。

## 命名、目录与 PR 检查

命名规范几乎没有争议，难得是坚持：

- 文件：`snake_case.dart`，一个文件一个公开类。
- 类：`PascalCase`；变量与函数：`camelCase`；常量：`lowerCamelCase`（不是全大写）。
- 私有成员加 `_` 前缀；不要用 `getXxx` 命名 getter，直接用名词。
- 页面类后缀 `Page`，弹窗 `Sheet` / `Dialog`，状态类后缀 `Controller` / `Notifier`。
- 测试文件与被测文件同名加 `_test.dart`，放在 `test/` 下的镜像目录里。

PR 检查清单，每一条都能在本地一条命令跑完：

```bash title="本地 PR 前必跑"
dart format --set-exit-if-changed .
flutter analyze
flutter test --coverage
```

- `dart format --set-exit-if-changed` 在检测到未格式化时返回非零退出码，CI 和本地都适用。格式化结果不要讨论，交给工具。
- `flutter analyze` 零 warning 才算通过。把 warning 当告知，三周后就会变成几百条谁都不看的日志。
- `flutter test` 至少覆盖 domain 与 application 层；Widget 测试挑核心页面。
- 还可以加：生成代码是否最新、`pubspec.lock` 是否被意外改动、是否新增了未使用的依赖。

## CI：GitHub Actions 最小流水线

```yaml title=".github/workflows/ci.yml"
name: ci

on:
  pull_request:
  push:
    branches: [main]

jobs:
  analyze-test:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: subosito/flutter-action@v2
        with:
          flutter-version: 3.50.0
          channel: stable
          cache: true
      - run: flutter pub get
      - run: dart run build_runner build --delete-conflicting-outputs
      - run: dart format --set-exit-if-changed .
      - run: flutter analyze
      - run: flutter test --coverage

  build-apk:
    needs: analyze-test
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-java@v4
        with:
          distribution: temurin
          java-version: "17"
      - uses: subosito/flutter-action@v2
        with:
          flutter-version: 3.50.0
          channel: stable
          cache: true
      - run: flutter pub get
      - run: dart run build_runner build --delete-conflicting-outputs
      - run: |
          flutter build apk --release \
            --dart-define-from-file=config/prod.json
      - uses: actions/upload-artifact@v4
        with:
          name: app-release-apk
          path: build/app/outputs/flutter-apk/app-release.apk
```

设计这条流水线时有几个实际取舍：

- **固定 Flutter 版本**：`flutter-version: 3.50.0` 写死比 `channel: stable` 可复现。SDK 升级应当是一个显式的 PR，而不是某天 CI 突然变红。
- **先测后构建**：`build-apk` 依赖 `analyze-test`，测试不过就不浪费时间打安装包。
- **生成代码放在 CI 里跑**：对应「生成代码不进仓库」的选择；如果你选择进仓库，这里的步骤可以删掉，但要加一步校验生成结果没有 diff。
- **APK 只是产物验证**，正式发布走 AAB 或各平台的发布流程。密钥、签名配置通过 GitHub Secrets 注入，不要提交到仓库。
- iOS 构建需要 macOS runner，成本高，一般只在打发布包时跑，或放进单独的 nightly 流水线。

::: note 流水线只在三件事上提速
缓存（Flutter SDK、pub 缓存）、并行（分析测试与构建可以拆）、增量（只跑受影响的测试）。先让流水线正确，再考虑快。一个 15 分钟但可信的 CI，比 3 分钟但偶尔假绿的 CI 值钱。
:::

## 小结

1. 四层：presentation → application → domain → data，依赖方向单向；domain 层不 import Flutter，也不认识 HTTP。
2. 默认 feature-first，按业务模块分目录；layer-first 适合单模块、单人项目。
3. Riverpod 的 `overrideWith` 就是测试替身的标准做法；依赖暴露成接口，实现关在 data 层。
4. 代码生成用 `build_runner` 统一驱动；生成文件不进仓库、CI 里统一生成是大多数团队的最优解。
5. `analysis_options.yaml` 用 `include` 继承 `flutter_lints`，开启 strict 三件套，`// ignore` 必须写原因。
6. 多环境用 `--dart-define-from-file` + `String.fromEnvironment`（必须在 const 上下文中）；包名和图标用 flavor / scheme 区分。
7. `pubspec.lock`：应用提交、库不提交；跨大版本用 `flutter pub upgrade --major-versions`，升级后必须跑测试。
8. 门禁三件套 `dart format` / `flutter analyze` / `flutter test`，CI 里固定 SDK 版本，先测后构建。
