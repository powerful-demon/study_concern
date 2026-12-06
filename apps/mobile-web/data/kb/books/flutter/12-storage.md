用户退出应用再打开，购物车里还有什么？token 存哪才不会被别的 App 拿走？列表页每次进去都要等两秒转圈，数据能不能先读本地、再悄悄刷新？本地存储的选型错了，后面每一处都要还技术债。

先给结论：按「数据形态 + 安全要求 + 查询复杂度」三个维度选方案，别按「哪个熟悉」选。

## 选型总表

| 方案 | 存什么 | 特点 | 不适合 |
| --- | --- | --- | --- |
| `shared_preferences` | 开关、上次登录的账号、少量配置 | 键值 API，数据量小，读写同步到内存 | 大对象、敏感数据 |
| `flutter_secure_storage` | token、refresh token、密钥片段 | 走 iOS Keychain / Android Keystore，系统级加密 | 大量数据、高频读写 |
| 文件（`path_provider`） | JSON、日志、用户下载的图片 | 完全可控，适合导出导入 | 需要随机查询的结构化数据 |
| `sqflite` / `drift` | 业务数据、需要条件查询和分页 | SQLite，事务、索引、迁移齐全 | 简单键值 |
| `hive` / `isar` | 本地集合、离线缓存 | NoSQL、免 SQL、对象直存 | 复杂关联查询 |
| `flutter_cache_manager` | 网络图片、接口响应 | 自带过期策略与磁盘上限 | 业务数据的强一致 |

关于演进：`hive` 的官方维护节奏已经放缓，新项目更推荐 `drift` 或 `sqflite`；`isar` 同时有 v3 和 v4 两个版本分支，文档和 issue 分散，选它之前先确认版本与平台支持。**新项目做本地数据库，`drift` 是默认答案**：编译期 SQL 检查、类型安全、迁移工具链完整。

::: key 安全与容量是两条独立的线
键值存储先问「能不能被别的进程读到」，再问「能存多少」。token 进 Keychain / Keystore，业务数据进文件或数据库，配置进 prefs，三条线各走各的，不要混。
:::

## 键值：shared_preferences

```dart title="lib/data/prefs_service.dart"
import 'package:shared_preferences/shared_preferences.dart';

class PrefsService {
  PrefsService(this._prefs);

  final SharedPreferences _prefs;

  static const _kTheme = 'settings.theme_mode';
  static const _kLastUser = 'auth.last_user_id';

  // 在 main() 里先初始化，避免 UI 首帧读不到值
  static Future<PrefsService> open() async {
    final prefs = await SharedPreferences.getInstance();
    return PrefsService(prefs);
  }

  String get themeMode => _prefs.getString(_kTheme) ?? 'system';
  String? get lastUserId => _prefs.getString(_kLastUser);

  Future<void> setThemeMode(String value) =>
      _prefs.setString(_kTheme, value);

  Future<void> clearUserScopedData() async {
    await _prefs.remove(_kLastUser);
  }
}
```

旧 API（`SharedPreferences.getInstance()`）会把整份数据在启动时同步加载进内存，读写都是同步的。数据变大后这既是性能负担，也很难在一个 isolate 里用。

较新的 `SharedPreferencesAsync` 与 `SharedPreferencesWithCache` 改为按需读取，并且可以在 isolate 里安全使用：

```dart title="lib/data/prefs_async.dart"
import 'package:shared_preferences/shared_preferences.dart';

class PrefsAsync {
  final _async = SharedPreferencesAsync();

  Future<String> themeMode() async =>
      await _async.getString('settings.theme_mode') ?? 'system';

  Future<void> setThemeMode(String value) =>
      _async.setString('settings.theme_mode', value);

  // 需要频繁同步读的时候，用带缓存版本
  Future<SharedPreferencesWithCache> cached() async {
    return SharedPreferencesWithCache.create(
      cacheOptions: const SharedPreferencesWithCacheOptions(
        allowList: {'settings.theme_mode'},
      ),
    );
  }
}
```

新项目直接用 `SharedPreferencesAsync`。老项目升级时注意：两套 API 底层存储格式不同，不能直接混用，迁移要么一次性读旧值写新值，要么保留旧 API 直到下次大版本。

::: warn 别把 prefs 当数据库
超过几十 KB 的 JSON 对象、列表、图片 base64，都不该进 prefs。每写一次都会整份回写，iOS 上还有 UserDefaults 的体积与性能限制。业务数据老老实实进文件或 SQLite。
:::

## 安全存储：token 的正确位置

`flutter_secure_storage` 在 iOS 上写 Keychain，在 Android 上写 Keystore 加密后的文件。它在不同平台的行为差异不小，以下几点必须处理：

```dart title="lib/data/token_store.dart"
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

class TokenStore {
  static const _accessKey = 'auth.access_token';
  static const _refreshKey = 'auth.refresh_token';

  final _storage = const FlutterSecureStorage(
    aOptions: AndroidOptions(encryptedSharedPreferences: true),
    iOptions: IOSOptions(
      accessibility: KeychainAccessibility.first_unlock_this_device,
    ),
  );

  Future<void> save({
    required String accessToken,
    required String refreshToken,
  }) async {
    await _storage.write(key: _accessKey, value: accessToken);
    await _storage.write(key: _refreshKey, value: refreshToken);
  }

  Future<String?> readAccess() => _storage.read(key: _accessKey);

  Future<void> clear() async {
    await _storage.delete(key: _accessKey);
    await _storage.delete(key: _refreshKey);
  }
}
```

- `AndroidOptions(encryptedSharedPreferences: true)` 走 AndroidX Security 的加密实现，比裸的选项更稳妥。
- `IOSOptions(accessibility: ...)` 决定 Keychain 条目在锁屏后是否可读。选 `first_unlock_this_device` 才能保证后台刷新 token 可用，同时不被备份到别的设备。
- 部分 Android 设备在恢复出厂或系统升级后密钥失效，读取会抛异常。`read()` 包在 `try/catch` 里，失败就当「没有登录」处理。

绝不能这么做：

- 把 token 写进 `shared_preferences`：明文或仅 base64，root 设备或备份提取即可拿到。
- 把 token 打进 `--dart-define` 或硬编码在源码里：反编译就能看到。
- 用 cookie 模拟登录状态又忘了清理：退出登录必须把本地所有与身份相关的数据一起清掉。

::: danger 登录态的三件事
① token 只进 secure storage；② 退出登录时同时清除 token、prefs 里的用户信息、数据库里按用户缓存的数据；③ 401 刷新失败要整体跳登录页，而不是只清 token 留下半截状态。
:::

## 文件：读写 JSON 与原子写入

`path_provider` 提供各平台的沙盒目录。选目录：

| API | 位置 | 会随卸载 / 备份 |
| --- | --- | --- |
| `getApplicationDocumentsDirectory()` | 用户文档目录 | 卸载清除，iOS 参与 iCloud 备份 |
| `getApplicationSupportDirectory()` | 应用内部支持目录 | 卸载清除，适配置、数据库 |
| `getTemporaryDirectory()` | 临时目录 | 系统可随时清理 |
| `getApplicationCacheDirectory()` | 缓存目录 | 系统可清理，适合图片缓存 |

「先写临时文件再 `rename`」是保证 JSON 文件不会写一半的关键。直接覆盖原文件，写到中途崩溃或被杀进程，文件就损坏了。

```dart title="lib/data/local_json_store.dart"
import 'dart:convert';
import 'dart:io';

import 'package:path_provider/path_provider.dart';

class LocalJsonStore<T> {
  LocalJsonStore({
    required this.fileName,
    required this.fromJson,
    required this.toJson,
  });

  final String fileName;
  final T Function(Map<String, dynamic> json) fromJson;
  final Map<String, dynamic> Function(T value) toJson;

  Future<File> _file() async {
    final dir = await getApplicationSupportDirectory();
    return File('${dir.path}/$fileName');
  }

  Future<T?> read() async {
    final file = await _file();
    if (!await file.exists()) return null;
    try {
      final text = await file.readAsString();
      return fromJson(jsonDecode(text) as Map<String, dynamic>);
    } on FormatException {
      return null; // 文件损坏，当作没有缓存
    }
  }

  Future<void> write(T value) async {
    final file = await _file();
    final tmp = File('${file.path}.tmp');
    // flush: true 保证内容真正落盘，再 rename
    await tmp.writeAsString(jsonEncode(toJson(value)), flush: true);
    await tmp.rename(file.path);
  }
}
```

临时文件写在目标文件旁边有讲究：`rename` 在同一文件系统内是原子的，跨分区移动不是。把 `.tmp` 放到 `getTemporaryDirectory()`，某些平台上会退化成「复制 + 删除」，原子性就没了。

## 数据库：sqflite 与 drift

`sqflite` 是底层直给的 SQLite 封装，`drift` 是建立在 SQLite 之上的类型安全 ORM + 代码生成。中小项目直接用 `drift`，老项目沿用 `sqflite` 也完全没问题。

```dart title="lib/data/note_db.dart"
import 'package:sqflite/sqflite.dart';

class NoteDb {
  static late Database _db;

  static Future<void> init() async {
    final path = await getDatabasesPath();
    _db = await openDatabase(
      '$path/notes.db',
      version: 1,
      onCreate: (db, version) async {
        await db.execute('''
          CREATE TABLE notes (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            title TEXT NOT NULL,
            body TEXT NOT NULL,
            updated_at INTEGER NOT NULL
          )
        ''');
        await db.execute(
          'CREATE INDEX idx_notes_updated ON notes (updated_at DESC)',
        );
      },
    );
  }

  static Future<int> insert(String title, String body) {
    return _db.insert('notes', {
      'title': title,
      'body': body,
      'updated_at': DateTime.now().millisecondsSinceEpoch,
    });
  }

  static Future<List<Map<String, Object?>>> page(int limit, int offset) {
    return _db.query(
      'notes',
      where: 'title LIKE ?',
      whereArgs: ['%'],
      orderBy: 'updated_at DESC',
      limit: limit,
      offset: offset,
    );
  }
}
```

`sqflite` 的所有操作都是异步的，但 **不支持在 isolate 里直接共用同一个 `Database` 实例**。数据量大、解析重的查询，用 `drift` 的 `NativeDatabase.createBackground()`，或者把解析放到 `compute()` 里。

`drift` 的写法是这样：

```dart title="lib/data/app_database.dart"
import 'package:drift/drift.dart';

part 'app_database.g.dart';

class Notes extends Table {
  IntColumn get id => integer().autoIncrement()();
  TextColumn get title => text().withLength(min: 1, max: 200)();
  TextColumn get body => text()();
  DateTimeColumn get updatedAt => dateTime()();
}

@DriftDatabase(tables: [Notes])
class AppDatabase extends _$AppDatabase {
  AppDatabase(super.e);

  @override
  int get schemaVersion => 2;

  @override
  MigrationStrategy get migration => MigrationStrategy(
        onCreate: (m) => m.createAll(),
        onUpgrade: (m, from, to) async {
          if (from < 2) {
            await m.addColumn(notes, notes.updatedAt);
          }
        },
      );

  Future<List<Note>> latest(int limit) => (select(notes)
        ..orderBy([(t) => OrderingTerm.desc(t.updatedAt)])
        ..limit(limit))
      .get();
}
```

要点：

- 建表靠 `Table` 类 + `build_runner` 生成 `app_database.g.dart`，`part` 指令别漏。
- `schemaVersion` 每次改表结构都要加一；`onUpgrade` 里按版本号分段执行迁移，永远不要改已经发布过的迁移分支。
- 正式项目用 `drift_dev` 的 schema 导出与迁移测试，把每个版本的 schema 都存下来做回归。

::: tip 迁移先在真机上演练
发版前用旧版本数据库文件跑一遍新版本，确认 `onUpgrade` 不崩、数据不丢。降级不支持，`onDowngrade` 默认抛异常是正确行为，别为了「看起来能开」把它改成删除重建。
:::

## JSON 序列化：手写还是生成

两种方式对比：

| 维度 | 手写 `fromJson` | `json_serializable` |
| --- | --- | --- |
| 样板代码 | 每个类都要写 | 注释 + 生成 |
| 类型错误 | 运行时才暴露，容易漏字段 | 生成时能发现，字段对不齐编译失败 |
| 嵌套、默认值 | 手写判断，容易写漏 | `defaultValue`、`@JsonKey` 直接声明 |
| 循环依赖 | 不需要处理 | 需要 `build_runner` 增量生成 |
| 引入成本 | 零 | 三个 dev 依赖 + 一次生成 |

字段少、结构稳定的模型手写就够了：

```dart title="lib/domain/user.dart"
class User {
  const User({
    required this.id,
    required this.name,
    this.avatarUrl,
  });

  final String id;
  final String name;
  final String? avatarUrl;

  factory User.fromJson(Map<String, dynamic> json) => User(
        id: json['id'] as String,
        name: json['name'] as String? ?? '匿名用户',
        avatarUrl: json['avatar_url'] as String?,
      );

  Map<String, dynamic> toJson() => {
        'id': id,
        'name': name,
        'avatar_url': avatarUrl,
      };
}
```

字段多、有嵌套和继承时，生成代码更划算：

```dart title="lib/data/models/user_profile.dart"
import 'package:json_annotation/json_annotation.dart';

import '../../domain/user.dart';

part 'user_profile.g.dart';

@JsonSerializable(fieldRename: FieldRename.snake, explicitToJson: true)
class UserProfile {
  const UserProfile({
    required this.user,
    required this.followerCount,
    this.bio = '',
  });

  final User user;
  final int followerCount;
  final String bio;

  factory UserProfile.fromJson(Map<String, dynamic> json) =>
      _$UserProfileFromJson(json);

  Map<String, dynamic> toJson() => _$UserProfileToJson(this);
}
```

命令固定三件事：加依赖、跑生成、生成完再格式化。

```bash title="终端"
# 1. 加开发依赖（版本以 pub.dev 最新稳定版为准）
flutter pub add json_annotation
flutter pub add --dev build_runner json_serializable

# 2. 一次性生成
dart run build_runner build --delete-conflicting-outputs

# 3. 开发时持续监听
dart run build_runner watch --delete-conflicting-outputs
```

- `--delete-conflicting-outputs` 基本每次都要带，否则改了注释里的配置会提示冲突并要求手动删除。
- JSON 字段命名不统一时，`@JsonKey(name: '...')` 单个覆盖；需要序列化 `DateTime`，加 `@JsonKey(fromJson: ...)` 或全局 `JsonSerializableGenerator` 配置。
- `fieldRename: FieldRename.snake` 处理 `snake_case` 的后端字段，比自己一个个写 `@JsonKey` 省事。

`freezed` 在此基础上再做一层：`copyWith`、值相等（`==` / `hashCode`）、`toString`、以及 `JsonSerializable` 集成和 `union` 类型（`sealed class` 写法）都是生成出来的，配合状态管理里的 `AsyncValue` 很好用。代价是更多生成依赖、更慢的构建。

## 缓存与离线优先

缓存分两层：**内存缓存**（进程内，关掉就没了）和**磁盘缓存**（下次启动还在）。图片和接口响应可以用 `flutter_cache_manager`，它自带磁盘上限、过期时间、`stale-while-revalidate`。

```dart title="lib/data/cached_avatar.dart"
import 'package:flutter/material.dart';
import 'package:flutter_cache_manager/flutter_cache_manager.dart';

class AvatarCache {
  static final manager = CacheManager(
    Config(
      'avatarCache',
      stalePeriod: const Duration(days: 7),
      maxNrOfCacheObjects: 200,
    ),
  );

  static Future<FileInfo?> fetch(String url) async {
    // 缓存命中直接返回，未命中才走网络并落盘
    return manager.getSingleFile(url).then(
          (file) => FileInfo(url, file),
          onError: (_) => null,
        );
  }
}

class CachedAvatar extends StatelessWidget {
  const CachedAvatar({super.key, required this.url});

  final String url;

  @override
  Widget build(BuildContext context) {
    return FutureBuilder<FileInfo?>(
      future: AvatarCache.fetch(url),
      builder: (context, snapshot) {
        final path = snapshot.data?.file.path;
        if (path == null) {
          return const CircleAvatar(child: Icon(Icons.person));
        }
        return CircleAvatar(backgroundImage: FileImage(File(path)));
      },
    );
  }
}
```

业务数据做离线优先，流程固定为：**读本地 → 立即渲染 → 同时请求远程 → 成功后写本地并刷新 UI**。关键是「远程失败不能让页面变空」。

```dart title="lib/data/offline_first.dart"
class OfflineFirst<T> {
  OfflineFirst({required this.remote, required this.local});

  final Future<T> Function() remote;
  final Future<T?> Function() local;
  final Future<void> Function(T) save;

  Future<(T value, bool fromCache)> load() async {
    final cached = await local();
    if (cached != null) return (cached, true);
    final fresh = await remote();
    await save(fresh);
    return (fresh, false);
  }

  Future<T> refresh() async {
    final fresh = await remote().timeout(const Duration(seconds: 10));
    await save(fresh);
    return fresh;
  }
}
```

- 超时一定要设。没有超时的请求在弱网下会挂到系统 TCP 超时，UI 看起来像卡死。
- 写本地失败不要影响主流程：缓存是优化，不是数据源。
- 用户在离线状态下产生的变更（改标题、加收藏）要么拦截提示，要么进「待同步队列」，别默默丢掉。

::: note 缓存失效策略
接口缓存按 `ETag` / `Last-Modified` 做条件请求最省事；没有的话就给每条缓存打上写入时间戳和「所属用户 id」，切换账号时按用户清掉，否则会把 A 的数据展示给 B。
:::

## 小结

1. 选型看三点：数据形态、安全要求、查询复杂度。token 进 `flutter_secure_storage`，业务数据进数据库或文件，配置进 `shared_preferences`。
2. `shared_preferences` 适合小键值；新代码用 `SharedPreferencesAsync`，它按需读取、能在 isolate 里安全使用。
3. Android 用加密选项、iOS 选 `first_unlock_this_device`；secure storage 读取失败按「未登录」处理；退出登录要清干净。
4. 文件写 JSON 用「临时文件 + `flush` + 同目录 `rename`」，保证不会写出半截文件。
5. `sqflite` 直给 SQL，`drift` 类型安全、迁移和后台 isolate 支持更好；改表必须加 `schemaVersion` 并写 `onUpgrade`。
6. 字段少手写 `fromJson`，字段多、嵌套深用 `json_serializable`，`build_runner` 带 `--delete-conflicting-outputs`，`freezed` 补上值相等和 `copyWith`。
7. `hive` / `isar` 可用但要先看维护状态；新项目优先 `drift` 或 `sqflite`。
8. 离线优先 = 先读本地立即渲染 + 后台刷新 + 写回本地；远程失败不能把页面变空，请求必须有超时。
