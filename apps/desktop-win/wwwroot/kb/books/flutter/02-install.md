装 Flutter 不只是装一个 SDK：它要同时管 Android、iOS、桌面、Web 好几条工具链。`flutter doctor` 会告诉你还缺什么，这一章讲怎么把它变绿。

## 安装 Flutter SDK

```bash title="下载并解压 SDK"
# macOS / Linux / WSL
cd ~/development
git clone -b stable https://github.com/flutter/flutter.git
export PATH="$PATH:$HOME/development/flutter/bin"

# 或者用官方压缩包（Windows 推荐）
# 下载 flutter_windows_x64.zip 解压到 C:\src\flutter
# 把 C:\src\flutter\bin 加入 PATH
```

验证：

```bash title="检查安装"
flutter --version
flutter doctor -v
```

`flutter doctor` 的检查项：

| 检查项 | 说明 | 不是必须 |
| --- | --- | --- |
| Flutter（SDK 版本） | 必须通过 | 否 |
| Android toolchain | 要 Android SDK + JDK | 不做 Android 可跳过 |
| Xcode | 仅 macOS，做 iOS 必须 | 非 macOS 主机 |
| Chrome | 跑 Web 要有 | 不做 Web 可跳过 |
| Android Studio / VS Code | IDE 与模拟器 | 强烈建议 |
| Connected device | 有可用设备 | 否 |
| Network resources | 下载依赖是否可达 | 国内网络可能要配镜像 |

::: tip 国内网络配置
SDK 下载和 pub 依赖经常超时。可以设置环境变量指向镜像，例如 `PUB_HOSTED_URL` 与 `FLUTTER_STORAGE_BASE_URL`，具体地址以官方文档为准；JetBrains/VS Code 的 Flutter 插件也要能从镜像拉取依赖。
:::

## 各平台的工具链

### Android

```bash title="接受协议并创建模拟器"
flutter doctor --android-licenses
flutter emulators --list
flutter emulators --launch Pixel_8
```

需要：

- **Android SDK**（`ANDROID_HOME` 或 `ANDROID_SDK_ROOT` 指向它）；
- **JDK**（新版 Flutter 要求较新的 JDK，与 Android Gradle 插件版本要匹配）；
- 一根能连 adb 的 USB 线或模拟器。

### iOS（仅 macOS）

```bash title="Xcode 与 CocoaPods"
sudo xcode-select --switch /Applications/Xcode.app/Contents/Developer
sudo xcodebuild -runFirstLaunch
sudo gem install cocoapods
```

真机调试需要 Apple 开发者账号（免费账号可以跑测试包，上架需要付费账号）。

### 桌面与 Web

```bash title="开启桌面支持"
flutter config --enable-windows-desktop
flutter config --enable-macos-desktop
flutter config --enable-linux-desktop
flutter config --enable-web
```

Linux 桌面还需要 `clang`、`cmake`、`ninja-build`、`pkg-config`、`libgtk-3-dev`（Ubuntu 上一条 apt 命令即可）。

## 创建第一个项目

```bash title="创建项目"
flutter create my_app
cd my_app
flutter run
```

`flutter create` 的参数：

| 参数 | 作用 |
| --- | --- |
| `--org com.example` | 包名前缀，会写进 Android/iOS 配置 |
| `--project-name` | 项目名（小写下划线） |
| `--platforms android,ios,web` | 只生成指定平台 |
| `--template app` | app / package / plugin 三种模板 |
| `-e`（`--empty`） | 生成极简入口，去掉计数器 demo |

创建出来的项目结构：

```text title="项目目录"
my_app/
├── lib/
│   ├── main.dart          # 入口
│   └── ...
├── test/
│   └── widget_test.dart
├── android/               # Android 原生工程
├── ios/                   # iOS 原生工程
├── web/                   # Web 入口
├── windows/ macos/ linux/ # 桌面工程（按需生成）
├── pubspec.yaml           # 依赖与资源声明
├── analysis_options.yaml  # 静态检查配置
└── .dart_tool/            # 构建缓存（不要提交）
```

```dart title="lib/main.dart（精简入口）"
import 'package:flutter/material.dart';

void main() => runApp(const MyApp());

class MyApp extends StatelessWidget {
  const MyApp({super.key});

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'My App',
      theme: ThemeData(colorSchemeSeed: Colors.indigo),
      home: const Scaffold(
        body: Center(child: Text('Hello Flutter')),
      ),
    );
  }
}
```

## pubspec.yaml

```yaml title="pubspec.yaml"
name: my_app
description: 一个 Flutter 演示应用
publish_to: 'none'
version: 1.0.0+1

environment:
  sdk: ^3.14.0

dependencies:
  flutter:
    sdk: flutter
  cupertino_icons: ^1.0.8
  go_router: ^16.0.0
  flutter_riverpod: ^3.0.0

dev_dependencies:
  flutter_test:
    sdk: flutter
  flutter_lints: ^6.0.0
  build_runner: ^2.5.0
```

几个要点：

- `version: 1.0.0+1` 里的 `+1` 是 build number，上架必需；
- 依赖用 `^` 约束大版本，`pubspec.lock` **应用要提交**、库不提交；
- `assets` 字段声明图片、字体、配置模板，**每个文件都要列出来**（或者整个目录以 `/` 结尾）。

```yaml title="声明资源与字体"
flutter:
  uses-material-design: true
  assets:
    - assets/images/
    - assets/config/app.json
  fonts:
    - family: MySans
      fonts:
        - asset: assets/fonts/MySans-Regular.ttf
        - asset: assets/fonts/MySans-Bold.ttf
          weight: 700
```

## 常用命令

```bash title="日常命令"
flutter pub get                 # 拉依赖（改 pubspec 后必跑）
flutter run                     # 调试运行
flutter run -d chrome           # 指定设备
flutter run --profile           # 性能调试模式
flutter devices                 # 列出可用设备
flutter analyze                 # 静态检查
flutter test                    # 跑测试
flutter format lib              # 格式化（或 dart format）
flutter clean                   # 清构建缓存
flutter pub upgrade --major-versions   # 升大版本（谨慎）
flutter build apk --release     # 打 Android APK
```

::: warn debug 与 profile 差别巨大
`flutter run` 是 debug 模式（JIT、带调试信息，性能差好几倍）。**判断性能问题一定要用 `--profile`**，否则测出来的数字没有参考意义。release 模式还开启了 AOT 与摇树优化。
:::

## 调试体验

| 能力 | 用法 |
| --- | --- |
| 热重载 | 保存文件或按 `r`，保留当前状态 |
| 热重启 | 按 `R`，状态重置 |
| Widget 检查器 | `flutter run` 后按 `w`，或在 DevTools 里打开 |
| 性能面板 | DevTools 的 Performance 页，看每帧耗时 |
| 打印到终端 | console 输出会进运行终端 |
| 断点 | VS Code / Android Studio 原生断点 |

DevTools 在浏览器里打开，`flutter run` 时会打印地址；也可以用 `dart devtools` 手动启动。

## 常见问题

| 现象 | 原因与处理 |
| --- | --- |
| `flutter doctor` 报 Android license 未接受 | `flutter doctor --android-licenses` |
| `Waiting for another flutter command to release the startup lock` | 上次进程残留，删除 `bin/cache/lockfile` |
| iOS 构建报 Pods 失败 | `cd ios && pod install --repo-update`，或 `flutter clean` 后重来 |
| 依赖下载失败 | 检查网络与镜像，`flutter pub cache repair` |
| `Failed to load asset` | 资源没写进 `pubspec.yaml` 或路径大小写不对 |
| 模拟器启动后白屏 | 首次构建较慢，等一会儿；不行就 `flutter clean` |

## 小结

- 用 `flutter doctor -v` 逐项解决工具链问题；
- Android 需要 SDK + JDK，iOS 需要 macOS + Xcode + CocoaPods；
- `flutter create` 生成多平台工程，可用 `--platforms` 只保留需要的；
- `pubspec.yaml` 声明依赖与资源，应用要提交 `pubspec.lock`；
- 性能问题必须用 `--profile` 模式复现；
- 热重载 `r`、热重启 `R`、Widget 检查器 `w` 是日常三件套。

下一章把 Dart 语言里写 Flutter 真正需要的部分过一遍。
