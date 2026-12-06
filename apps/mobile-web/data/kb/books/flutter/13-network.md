后端的接口文档总是先于代码写完。真到联调时才发现：token 过期了整个 App 白屏、切到后台再切回来重复刷新、弱网下转圈转了一分钟、点两次提交发了两次订单。

网络层是工程里最容易「一次写对、半年后没人敢改」的地方。它需要一个明确的入口、一套统一的错误语义、以及一条「谁的请求谁负责取消」的规矩。

## http 与 dio 怎么选

| 维度 | `http` | `dio` |
| --- | --- | --- |
| 定位 | 官方轻量客户端，只做请求 | 全功能客户端，带拦截器与配置体系 |
| 拦截器 | 无，需自己封装 | `InterceptorsWrapper` 全链路拦截 |
| 超时 | 通过 `Client` 或 `Future.timeout` 设置 | `BaseOptions` 统一设置 |
| 取消 | 需自己维护 `Client` 生命周期 | `CancelToken` 一等公民 |
| 上传进度 | 需手动包装流 | `onSendProgress` 直接给 |
| 适用 | 少量接口、脚本、极简依赖 | 有鉴权、重试、日志需求的正式项目 |

项目接口一多，重复代码是线性增长的：每个请求都要自己拼头、自己判状态码、自己在 `finally` 里处理取消。选型不是风格问题，是「这些逻辑由框架提供还是由你维护」的问题。

**正式项目默认选 `dio`**。`http` 也能做，但拦截器、取消、进度这三件事几乎一定会自己重写一遍。

```dart title="lib/data/api_client.dart"
import 'package:dio/dio.dart';

class ApiClient {
  ApiClient(String baseUrl)
      : dio = Dio(
          BaseOptions(
            baseUrl: baseUrl,
            connectTimeout: const Duration(seconds: 8),
            sendTimeout: const Duration(seconds: 15),
            receiveTimeout: const Duration(seconds: 15),
            headers: {'Accept': 'application/json'},
            responseType: ResponseType.json,
          ),
        );

  final Dio dio;

  // 登录成功后统一注入，避免每个请求手动带
  void setToken(String? token) {
    dio.options.headers['Authorization'] =
        token == null ? null : 'Bearer $token';
  }
}
```

三个超时不是一回事：

- `connectTimeout`：TCP 握手 + TLS 的时间，设短一点（5–8 秒），连不上就该快速失败。
- `sendTimeout`：请求体发送时间，上传大文件要放宽。
- `receiveTimeout`：等待响应体数据的时间，大文件下载建议单独放宽，或改成流式处理。

## 拦截器：公共头、日志脱敏、错误码映射

`InterceptorsWrapper` 的 `onRequest`、`onResponse`、`onError` 组成了请求的必经之路。顺序很关键：**鉴权刷新必须放在最外层**，这样它才能重放被拒绝的请求，也才能看到所有错误。

```dart title="lib/data/auth_interceptor.dart"
import 'dart:async';

import 'package:dio/dio.dart';

class AuthInterceptor extends Interceptor {
  AuthInterceptor({
    required this.tokenStore,
    required this.refreshDio,
    required this.onSessionExpired,
  });

  final TokenStore tokenStore;
  // 专门用来刷新 token 的裸 Dio，不带本拦截器，防止递归
  final Dio refreshDio;
  final void Function() onSessionExpired;

  Future<String>? _refreshing;

  @override
  Future<void> onRequest(
    RequestOptions options,
    RequestInterceptorHandler handler,
  ) async {
    final token = await tokenStore.readAccess();
    if (token != null) {
      options.headers['Authorization'] = 'Bearer $token';
    }
    handler.next(options);
  }

  @override
  Future<void> onError(
    DioException err,
    ErrorInterceptorHandler handler,
  ) async {
    final response = err.response;
    final isExpired = response?.statusCode == 401;
    final retried = err.requestOptions.extra['retried'] == true;

    if (!isExpired || retried) return handler.next(err);

    final ok = await _refreshOnce();
    if (!ok) {
      onSessionExpired();
      return handler.next(err);
    }

    // 重放：带上新 token，并标记已重试过
    final options = err.requestOptions
      ..extra['retried'] = true
      ..headers['Authorization'] =
          'Bearer ${await tokenStore.readAccess()}';
    try {
      final res = await refreshDio.fetch<dynamic>(options);
      return handler.resolve(res);
    } on DioException catch (e) {
      return handler.next(e);
    }
  }

  // 并发 401 只刷新一次：后来的调用共享同一个 Future
  Future<bool> _refreshOnce() {
    return _refreshing ??= _doRefresh().whenComplete(() {
      _refreshing = null;
    });
  }

  Future<bool> _doRefresh() async {
    try {
      final refresh = await tokenStore.readRefresh();
      if (refresh == null) return false;
      final res = await refreshDio.post<Map<String, dynamic>>(
        '/auth/refresh',
        data: {'refresh_token': refresh},
      );
      final data = res.data!;
      await tokenStore.save(
        accessToken: data['access_token'] as String,
        refreshToken: data['refresh_token'] as String,
      );
      return true;
    } on Exception {
      await tokenStore.clear();
      return false;
    }
  }
}
```

并发刷新是这段代码的核心难点。三个请求同时 401 时：

1. 如果每个都去调 `/auth/refresh`，refresh token 会被轮换三次，后两次必然失败，用户被踢出登录。
2. `_refreshing ??= _doRefresh()` 让第一个调用创建 Future，后来的调用直接拿到同一个；`whenComplete` 里清空，下次 401 又能重新刷新。
3. `extra['retried']` 防止「刷新成功但接口仍然 401」时无限循环。

日志拦截器同理，但必须脱敏：

```dart title="lib/data/log_interceptor.dart"
import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';

class LogInterceptorLite extends Interceptor {
  static const _secretKeys = {'authorization', 'password', 'token'};

  @override
  void onRequest(RequestOptions options, RequestInterceptorHandler h) {
    if (kReleaseMode) {
      h.next(options);
      return;
    }
    final headers = Map<String, dynamic>.from(options.headers)
      ..removeWhere((k, _) => _secretKeys.contains(k.toLowerCase()));
    debugPrint('[REQ] ${options.method} ${options.uri}');
    debugPrint('      headers=$headers');
    debugPrint('      body=${_masked(options.data)}');
    h.next(options);
  }

  Object? _masked(Object? data) {
    if (data is Map) {
      return data.map(
        (k, v) => MapEntry(
          k,
          _secretKeys.contains('$k'.toLowerCase()) ? '***' : v,
        ),
      );
    }
    return data;
  }
}
```

错误码映射放在最后一层，把 HTTP 状态码翻译成带文案的领域异常。UI 层只认这个异常，不认 `DioException`：

```dart title="lib/data/error_mapping.dart"
import 'package:dio/dio.dart';

class ApiException implements Exception {
  const ApiException(this.code, this.message);

  final String code;
  final String message;

  @override
  String toString() => 'ApiException($code): $message';
}

ApiException mapDioError(DioException e) {
  switch (e.type) {
    case DioExceptionType.connectionTimeout:
    case DioExceptionType.sendTimeout:
    case DioExceptionType.receiveTimeout:
      return const ApiException('timeout', '网络有点慢，请稍后重试');
    case DioExceptionType.connectionError:
      return const ApiException('offline', '网络未连接，请检查网络设置');
    case DioExceptionType.cancel:
      return const ApiException('canceled', '请求已取消');
    case DioExceptionType.badCertificate:
      return const ApiException('cert', '安全连接异常');
    case DioExceptionType.badResponse:
      return _mapStatus(e);
    case DioExceptionType.unknown:
      return ApiException('unknown', '${e.error ?? '未知错误'}');
  }
}

ApiException _mapStatus(DioException e) {
  final status = e.response?.statusCode ?? 0;
  final body = e.response?.data;
  final serverMsg = body is Map ? body['message'] as String? : null;
  if (status == 401) {
    return const ApiException('unauthorized', '登录已过期，请重新登录');
  }
  if (status == 403) {
    return const ApiException('forbidden', '没有权限执行该操作');
  }
  if (status == 404) {
    return const ApiException('notFound', '内容不存在或已被删除');
  }
  if (status >= 500) {
    return ApiException('server', serverMsg ?? '服务暂时不可用');
  }
  return ApiException('http$status', serverMsg ?? '请求失败');
}
```

## 取消请求

`CancelToken` 的用途只有一个：**用户已经不需要这个结果了**。页面销毁、换了搜索词、离开详情页，都是该取消的时机。

```dart title="lib/ui/search_page.dart"
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';

class SearchPage extends StatefulWidget {
  const SearchPage({super.key, required this.dio});

  final Dio dio;

  @override
  State<SearchPage> createState() => _SearchPageState();
}

class _SearchPageState extends State<SearchPage> {
  CancelToken? _token;
  List<String> _results = const [];

  Future<void> _search(String keyword) async {
    // 新搜索开始前，取消上一次
    _token?.cancel('superseded by new search');
    final token = _token = CancelToken();

    try {
      final res = await widget.dio.get<List<dynamic>>(
        '/search',
        queryParameters: {'q': keyword},
        cancelToken: token,
      );
      if (!mounted) return;
      setState(
        () => _results =
            res.data!.map((e) => '$e').toList(growable: false),
      );
    } on DioException catch (e) {
      if (CancelToken.isCancel(e)) return; // 主动取消，静默忽略
      if (!mounted) return;
      ScaffoldMessenger.of(context)
          .showSnackBar(SnackBar(content: Text('$e')));
    }
  }

  @override
  void dispose() {
    _token?.cancel('page disposed');
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: TextField(
          decoration: const InputDecoration(hintText: '搜索'),
          onSubmitted: _search,
        ),
      ),
      body: ListView.builder(
        itemCount: _results.length,
        itemBuilder: (context, i) => ListTile(title: Text(_results[i])),
      ),
    );
  }
}
```

坑在这里：取消时抛出的 `DioException` 类型是 `DioExceptionType.cancel`，用 `CancelToken.isCancel` 判断后直接 return，**不要当成普通错误弹提示**。否则用户每换一次搜索词就闪一次错误。

## 上传与下载

`FormData` 用于 `multipart/form-data`，图片和文件都走它。`MultipartFile.fromFile` 按流读取文件，签名里的 `filename` 建议显式传，服务端按它存文件名。

```dart title="lib/data/upload.dart"
import 'dart:io';

import 'package:dio/dio.dart';

class UploadService {
  UploadService(this._dio);

  final Dio _dio;

  Future<String> uploadAvatar(
    File file,
    CancelToken token,
    void Function(double) onProgress,
  ) async {
    final form = FormData();
    form.files.add(
      MapEntry(
        'avatar',
        await MultipartFile.fromFile(file.path, filename: 'avatar.jpg'),
      ),
    );
    form.fields.add(const MapEntry('purpose', 'profile'));

    final res = await _dio.post<Map<String, dynamic>>(
      '/upload',
      data: form,
      cancelToken: token,
      onSendProgress: (sent, total) {
        if (total > 0) onProgress(sent / total);
      },
    );
    return res.data!['url'] as String;
  }
}
```

上传有两个容易忽略的限制：

- `MultipartFile.fromFile` 按流读取，不占内存；`MultipartFile.fromBytes` 会把整个文件读进内存，大文件千万别用。
- 用户点了「取消上传」，要同时 `cancelToken.cancel()` 并关闭进度条；请求体里的流会被 dio 关闭，不用自己再收尾。

下载大文件同理，**用 `download()` 落盘**，别用 `get()` 拿 `List<int>`：

```dart title="lib/data/download.dart"
import 'package:dio/dio.dart';
import 'package:path_provider/path_provider.dart';

Future<String> downloadFile(
  Dio dio,
  String url,
  CancelToken token,
  void Function(int received, int total) onProgress,
) async {
  final dir = await getApplicationDocumentsDirectory();
  final name = url.split('/').last;
  final path = '${dir.path}/downloads/$name';

  await dio.download(
    url,
    path,
    cancelToken: token,
    // 中断时删掉半个文件，避免被当成本地完整副本
    deleteOnError: true,
    onReceiveProgress: onProgress,
    options: Options(
      receiveTimeout: const Duration(minutes: 2),
      followRedirects: true,
    ),
  );
  return path;
}
```

`deleteOnError: true` 保证中断时不会留下半个文件被当成下载完成。要做真正的断点续传，还需要服务端支持 `Range` 请求头：客户端读本地文件大小，放进 `Options(headers: {'Range': 'bytes=$existing-'})`，服务端返回 `206 Partial Content`。

## 重试策略与幂等性

网络抖动会重试，但**不是所有请求都能重试**。判据是幂等性：

| 方法 | 幂等 | 重试建议 |
| --- | --- | --- |
| GET | 是 | 安全重试，最多 2–3 次 |
| PUT | 是 | 可重试，结果一致 |
| DELETE | 是 | 可重试，404 视为成功 |
| POST | 否 | 默认不重试，除非带幂等键 |

写操作带一个客户端生成的 `Idempotency-Key`，服务端按 key 去重，就可以安全重试——这是把 POST 变成幂等的标准做法。

```dart title="lib/data/retry_interceptor.dart"
import 'dart:math';

import 'package:dio/dio.dart';

class RetryInterceptor extends Interceptor {
  RetryInterceptor(this._dio, {this.maxRetries = 3});

  final Dio _dio;
  final int maxRetries;
  final _random = Random();

  bool _isRetryable(DioException e) {
    final options = e.requestOptions;
    final method = options.method.toUpperCase();
    final safeMethod = method == 'GET' || method == 'PUT';
    final hasKey = options.headers.containsKey('Idempotency-Key');
    if (!safeMethod && !hasKey) return false;

    switch (e.type) {
      case DioExceptionType.connectionTimeout:
      case DioExceptionType.receiveTimeout:
      case DioExceptionType.connectionError:
        return true;
      case DioExceptionType.badResponse:
        final s = e.response?.statusCode ?? 0;
        // 429 与 5xx 可能是暂时的
        return s == 429 || s >= 500;
      case DioExceptionType.cancel:
      case DioExceptionType.badCertificate:
      case DioExceptionType.sendTimeout:
      case DioExceptionType.unknown:
        return false;
    }
  }

  @override
  Future<void> onError(
    DioException err,
    ErrorInterceptorHandler handler,
  ) async {
    final attempt = (err.requestOptions.extra['retry'] as int?) ?? 0;
    if (attempt >= maxRetries || !_isRetryable(err)) {
      return handler.next(err);
    }

    // 指数退避 + 抖动，避免所有客户端同时重试
    final base = 400 * (1 << attempt);
    final jitter = _random.nextInt(200);
    await Future<void>.delayed(
      Duration(milliseconds: base + jitter),
    );

    try {
      final res = await _dio.fetch<dynamic>(
        err.requestOptions..extra['retry'] = attempt + 1,
      );
      handler.resolve(res);
    } on DioException catch (e) {
      handler.next(e);
    }
  }
}
```

为什么必须加抖动：一个机房的服务重启，所有客户端会在同一秒重试，把刚起来的服务再次打挂。`base + jitter` 把请求摊开在一个时间窗里。

## GraphQL 与 WebSocket

REST 为主的接口不需要为了流行而上 GraphQL。它的收益只有两个：前端能精确声明字段（省带宽、少接口变更），以及一次请求拿到多个关联资源。有 BFF 层、字段经常被前端追加的项目，`graphql_flutter` 更划算；接口简单、由后端主导字段的项目，REST 更省心。

实时场景用 `web_socket_channel`：聊天、协同编辑、订单状态推送。三点必须做：

```dart title="lib/data/live_feed.dart"
import 'dart:async';
import 'dart:convert';

import 'package:web_socket_channel/web_socket_channel.dart';

class LiveFeed {
  LiveFeed(this._url);

  final Uri _url;
  WebSocketChannel? _channel;
  StreamSubscription<dynamic>? _sub;
  Timer? _heartbeat;
  int _retry = 0;

  Stream<Map<String, dynamic>> connect() {
    final out = StreamController<Map<String, dynamic>>();
    _open(out);
    return out.stream;
  }

  void _open(StreamController<Map<String, dynamic>> out) {
    // 1. 握手阶段带 token：放查询参数或自定义头
    _channel = WebSocketChannel.connect(_url);
    _retry = 0;
    // 2. 心跳保活，避免中间设备断开空闲连接
    _heartbeat = Timer.periodic(const Duration(seconds: 20), (_) {
      _channel?.sink.add(jsonEncode({'type': 'ping'}));
    });

    _sub = _channel!.stream.listen(
      (data) {
        final map = jsonDecode(data as String) as Map<String, dynamic>;
        if (map['type'] != 'pong') out.add(map);
      },
      // 3. 断线指数退避重连
      onDone: () => _scheduleReconnect(out),
      onError: (_) => _scheduleReconnect(out),
      cancelOnError: true,
    );
  }

  void _scheduleReconnect(StreamController<Map<String, dynamic>> out) {
    _heartbeat?.cancel();
    if (out.isClosed) return;
    final delay = Duration(seconds: 1 << _retry.clamp(0, 5));
    _retry++;
    Timer(delay, () => _open(out));
  }

  Future<void> close() async {
    _heartbeat?.cancel();
    await _sub?.cancel();
    await _channel?.sink.close();
  }
}
```

断线后要做指数退避重连 + 心跳保活，否则移动网络切基站后连接看起来「活着」，实际收不到任何消息。连接被主动关闭时，`StreamController` 也要跟着 `close()`，否则重连定时器会一直跑。

::: note 一句话取舍
REST + JSON 是默认答案；GraphQL 换的是「字段级别的带宽」和「一次请求多资源」；WebSocket 换的是「服务端主动推」。三者可以共存于同一个项目，但网络层的错误映射、超时、取消、重试必须统一，否则同一个 App 里会出现三套错误提示风格。
:::

## 数据层分层：Repository + AsyncNotifier

UI 不该知道请求长什么样。标准切法是三层：

- **远程数据源** `RemoteUserDataSource`：只知道 URL 和 JSON。
- **本地数据源** `LocalUserDataSource`：只知道文件和序列化。
- **仓库** `UserRepository`：定义接口，组合远程和本地，决定缓存与合并策略。

接口放在 domain 层，UI 与状态层只依赖接口：

```dart title="lib/domain/user_repository.dart"
import 'user.dart';

abstract interface class UserRepository {
  Stream<User> watchUser(String id);
  Future<User> fetchUser(String id, {bool forceRefresh = false});
  Future<void> updateDisplayName(String id, String name);
}
```

实现放在 data 层，负责「先本地、再远程、写回本地」：

```dart title="lib/data/user_repository_impl.dart"
import '../domain/user.dart';
import '../domain/user_repository.dart';
import 'local_user_data_source.dart';
import 'remote_user_data_source.dart';

class UserRepositoryImpl implements UserRepository {
  UserRepositoryImpl({
    required RemoteUserDataSource remote,
    required LocalUserDataSource local,
  })  : _remote = remote,
        _local = local;

  final RemoteUserDataSource _remote;
  final LocalUserDataSource _local;

  @override
  Future<User> fetchUser(String id, {bool forceRefresh = false}) async {
    if (!forceRefresh) {
      final local = await _local.read(id);
      if (local != null) {
        // 后台静默刷新，失败不影响已有数据
        _remote.fetch(id).then(_local.write).ignore();
        return local;
      }
    }
    final fresh = await _remote.fetch(id);
    await _local.write(fresh);
    return fresh;
  }

  @override
  Future<void> updateDisplayName(String id, String name) async {
    // 写操作先打远程，成功后再以服务端返回为准更新本地
    final updated = await _remote.patchName(id, name);
    await _local.write(updated);
  }

  @override
  Stream<User> watchUser(String id) => _local.watch(id);
}
```

和 Riverpod 3.x 配合，用 `AsyncNotifier` 承载「加载中 / 成功 / 失败」，UI 只 `watch` 这个 provider，不写 `try/catch`：

```dart title="lib/application/user_notifier.dart"
import 'package:flutter_riverpod/flutter_riverpod.dart';

class UserNotifier extends AsyncNotifier<User> {
  UserNotifier(this.userId);

  final String userId;

  @override
  Future<User> build() =>
      ref.watch(userRepositoryProvider).fetchUser(userId);

  Future<void> refresh() async {
    state = const AsyncLoading<User>().copyWithPrevious(state);
    state = await AsyncValue.guard(
      () => ref
          .read(userRepositoryProvider)
          .fetchUser(userId, forceRefresh: true),
    );
  }

  Future<void> rename(String name) async {
    state = await AsyncValue.guard(() async {
      await ref.read(userRepositoryProvider).updateDisplayName(
            userId,
            name,
          );
      return ref.read(userRepositoryProvider).fetchUser(userId);
    });
  }
}

final userProvider =
    AsyncNotifierProvider.autoDispose.family<UserNotifier, User, String>(
  UserNotifier.new,
);
```

`AsyncValue.guard` 把异常包成 `AsyncError`，`copyWithPrevious` 让刷新时保留旧数据（页面不闪空）。这一层的作用就是**把网络的不确定性收拾成 UI 能直接渲染的三种状态**。

::: key provider 只依赖接口
`userRepositoryProvider` 提供的是 `UserRepository` 接口，测试时用 `overrideWith` 换成假实现，业务代码一行不改。这是分层带来的最大收益：网络层可以整体替换掉。
:::

## 小结

1. 有鉴权、取消、进度需求的正式项目用 `dio`；`http` 适合极简场景。
2. `connectTimeout` 管连接、`receiveTimeout` 管等待响应；超时短一点，弱网下快速失败好过长时间转圈。
3. 拦截器顺序决定稳定性：鉴权刷新放最外层，日志脱敏，错误码统一映射成 `ApiException`。
4. 401 刷新用「共享同一个 `Future`」保证并发只刷一次，靠 `extra['retried']` 防止无限重放。
5. 取消请求绑定页面生命周期，`CancelToken.isCancel(e)` 的异常要静默丢弃，不要弹提示。
6. 上传用 `FormData` + `onSendProgress`，下载用 `dio.download()` 落盘；大文件不要读进内存。
7. 重试只针对幂等方法：GET / PUT / DELETE 可重试，POST 带幂等键才可重试；退避必须加抖动。
8. 分三层：远程数据源、本地数据源、`UserRepository` 接口；`AsyncNotifier` 只依赖接口，把结果收敛成 `AsyncValue`。
