写 Flutter 经常遇到「能跑但不对劲」的问题：布局溢出、状态不刷新、打包后卡顿、上架被拒。这一章先讲底层原生的调用方式，再给一份上架前的检查清单。

## 什么时候需要原生能力

Flutter 本身覆盖了 UI 与大部分通用能力，但下面这些通常需要原生：

| 场景 | 例子 |
| --- | --- |
| 平台独有 SDK | 支付、推送、地图、人脸识别 |
| 系统级功能 | 剪贴板、通知、后台任务、蓝牙 |
| 已有原生模块 | 公司内部 SDK、C++ 算法库 |
| 性能敏感的底层 | 音视频编解码、加密 |

Flutter 提供了四条通道，按「易用 → 高性能」排列：

| 方式 | 适用 | 特点 |
| --- | --- | --- |
| MethodChannel | 双向调用方法 | 最常见，异步，序列化开销 |
| EventChannel | 原生持续推事件 | 单向，适合流 |
| Pigeon | 类型安全的通道 | 生成代码，避免手写字符串 |
| FFI | 直接调用 C/C++ | 最快，无序列化开销 |
| 直接原生互操作（3.50 稳定） | 调用平台原生 API | 无需通道，调用 Dart 与原生直接交互 |

## MethodChannel

```dart title="lib/platform/battery.dart"
import 'package:flutter/services.dart';

class Battery {
  static const _channel = MethodChannel('app/battery');

  static Future<int> getLevel() async {
    final level = await _channel.invokeMethod<int>('getLevel');
    return level ?? -1;
  }

  static void watch() {
    _channel.setMethodCallHandler((call) async {
      if (call.method == 'onLow') {
        // 处理原生主动调用
      }
    });
  }
}
```

```text title="android/app/src/main/kotlin/.../BatteryPlugin.kt"
package com.example.my_app

import android.os.BatteryManager
import android.content.Context
import io.flutter.embedding.engine.plugins.FlutterPlugin
import io.flutter.plugin.common.MethodChannel

class BatteryPlugin : FlutterPlugin {
    private lateinit var channel: MethodChannel

    override fun onAttachedToEngine(binding: FlutterPlugin.FlutterPluginBinding) {
        channel = MethodChannel(binding.binaryMessenger, "app/battery")
        channel.setMethodCallHandler { call, result ->
            when (call.method) {
                "getLevel" -> {
                    val bm = binding.applicationContext
                        .getSystemService(Context.BATTERY_SERVICE) as BatteryManager
                    val level = bm.getIntProperty(
                        BatteryManager.BATTERY_PROPERTY_CAPACITY,
                    )
                    result.success(level)
                }
                else -> result.notImplemented()
            }
        }
    }

    override fun onDetachedFromEngine(binding: FlutterPlugin.FlutterPluginBinding) {
        channel.setMethodCallHandler(null)
    }
}
```

```dart title="在 Dart 侧注册插件"
import 'package:flutter/foundation.dart';

void main() {
  if (!kIsWeb) {
    // 注册原生插件（这里演示自定义插件）
  }
  runApp(const MyApp());
}
```

::: warn 通道只能传可序列化类型
`StandardMessageCodec` 支持 null、bool、num、String、Uint8List、List、Map。自定义对象要自己转成 Map，或者用 Pigeon 生成。
:::

## Pigeon：类型安全的通道

手写 MethodChannel 的字符串很容易拼错，Pigeon 用定义文件生成两端代码：

```dart title="pigeons/battery.dart（定义文件，不参与编译）"
import 'package:pigeon/pigeon.dart';

@ConfigurePigeon(PigeonOptions(
  dartOut: 'lib/platform/battery.g.dart',
  kotlinOut: 'android/app/src/main/kotlin/.../BatteryApi.g.kt',
  packageName: 'com.example.my_app',
))

class BatteryState {
  BatteryState(this.level);
  final int level;
}

@HostApi()
abstract class BatteryHostApi {
  @async
  int getLevel();
  BatteryState getState();
}
```

```bash title="生成代码"
dart run pigeon --input pigeons/battery.dart
```

生成的结果里，Dart 只看到类型安全的 `BatteryHostApi`，Kotlin 侧只需实现接口。**新插件建议优先用 Pigeon。**

## EventChannel：持续的流

```dart title="Dart 侧"
const _events = EventChannel('app/events');

Stream<Map<String, dynamic>> get events =>
    _events.receiveBroadcastStream().cast<Map<String, dynamic>>();
```

```dart title="在 StreamBuilder 里用"
StreamBuilder<Map<String, dynamic>>(
  stream: events,
  builder: (context, snapshot) {
    if (!snapshot.hasData) return const CircularProgressIndicator();
    return Text('${snapshot.data}');
  },
);
```

原生侧在 `onListen` 里开始推送、`onCancel` 里停止，适合传感器、定位这类持续数据。

## FFI：调用 C/C++

```dart title="lib/utils/crc.dart"
import 'dart:ffi';
import 'dart:io';

typedef _Crc32Native = Uint32 Function(Pointer<Uint8>, UintPtr);
typedef _Crc32 = int Function(Pointer<Uint8>, int);

final DynamicLibrary _lib = Platform.isAndroid
    ? DynamicLibrary.open('libcrc.so')
    : DynamicLibrary.process();

final _crc32 = _lib.lookupFunction<_Crc32Native, _Crc32>('crc32');
```

::: tip 3.50 的原生互操作
3.50 起 Flutter 支持**直接调用平台原生 API**，省去了通道的序列化与强制异步。对于需要频繁调用原生方法的场景（如音频采样、传感器），这是比 MethodChannel 更好的选择。FFI 依然适合 C/C++ 库。
:::

## 插件与 federated 插件

| 类型 | 说明 | 例子 |
| --- | --- | --- |
| 纯 Dart 插件 | 只用了 Dart 代码 | 多数工具类包 |
| 平台插件 | 每个平台实现各自原生代码 | camera、file_picker |
| Federated 插件 | 拆成接口包 + 平台实现包 | sqflite、path_provider |

自己写插件用 `flutter create --template=plugin --org com.example`，发布时注意 `example/` 目录会被一起打包展示。

**评估第三方插件**看三点：最近更新时间、是否支持你用的平台、issue 的响应速度。冷门插件自己 fork 维护的成本可能低于换方案。

## 权限

```yaml title="pubspec.yaml"
dependencies:
  permission_handler: ^12.0.0
```

```dart title="申请权限"
final status = await Permission.camera.request();
if (status.isGranted) {
  openCamera();
} else if (status.isPermanentlyDenied) {
  await openAppSettings();
}
```

Android 要在 `AndroidManifest.xml` 声明，iOS 要在 `Info.plist` 写 `NSCameraUsageDescription` 等说明，**不写说明会被审核拒绝**。

## 平台适配

| 差异 | 处理 |
| --- | --- |
| 字体 | 打包中文字体，`fontFamilyFallback` 兜底 |
| 返回手势 | iOS 侧滑返回、Android 返回键 |
| 安全区域 | `SafeArea` 处理刘海与手势条 |
| 状态栏样式 | `SystemChrome.setSystemUIOverlayStyle` |
| 深色模式 | 跟随系统并允许手动切换 |
| 键盘 | `resizeToAvoidBottomInset` 与 `MediaQuery.viewInsets` |

## 上架前的检查清单

| 检查项 | 说明 |
| --- | --- |
| 版本号 | `version: 1.2.0+12`，build number 每次必须递增 |
| 图标与启动图 | 各平台尺寸都要，用 `flutter_launcher_icons` 生成 |
| 包名 | 上架后不能改，创建项目时定好 |
| 签名 | Android 用 keystore 并妥善保存，iOS 用证书与描述文件 |
| 混淆 | `--obfuscate --split-debug-info=build/symbols` 并保存符号表 |
| 隐私说明 | 收集哪些数据、申请哪些权限必须写明 |
| 权限最小化 | 只申请用到的权限 |
| 网络错误 | 无网、超时、弱网都要有提示 |
| 深色模式 | 检查所有页面 |
| 无障碍 | 屏幕阅读器能读出主要内容 |
| 崩溃监控 | 接入 crash 上报（如 Sentry、Crashlytics） |
| 包体 | `flutter build appbundle --analyze-size` 检查 |

```bash title="混淆构建并保留符号表"
flutter build appbundle --release \
  --obfuscate \
  --split-debug-info=build/symbols
```

::: danger 别丢掉符号表
开了 `--obfuscate` 之后，崩溃堆栈里的函数名会变成 `a1`、`b2`。没有 `--split-debug-info` 产出的符号表，线上崩溃基本无法定位。每次发布都要归档符号表。
:::

## 小结

- 原生能力按需求选：MethodChannel 通用、Pigeon 类型安全、EventChannel 推流、FFI 高性能；
- 3.50 起支持直接原生互操作，减少通道开销；
- 权限要在原生工程声明并写用途说明；
- 平台差异集中在字体、手势、安全区、状态栏；
- 上架前逐项过检查清单，尤其是版本号、签名、隐私与符号表；
- 混淆构建必须同时保存符号表。

这样这本手册的 20 章就完整了。
