代码写完只是开始，能装到用户手机上才算交付。这一章讲打包、签名、体积优化、CI 流水线与上架前的检查。

## 构建命令

```bash title="Android"
flutter build apk --release
flutter build appbundle --release        # 上架 Google Play 用 AAB
flutter build apk --split-per-abi        # 按 CPU 架构拆分，减小下载体
```

```bash title="iOS"
flutter build ios --release --no-codesign
flutter build ipa --export-method app-store
```

```bash title="桌面与 Web"
flutter build windows --release
flutter build macos --release
flutter build linux --release
flutter build web --release
```

APK 与 AAB 的区别：

| 格式 | 用途 | 说明 |
| --- | --- | --- |
| APK | 直接安装、分发给测试 | 体积较大 |
| AAB | Google Play 上架 | Play 按设备生成最优 APK |
| iOS IPA | App Store / TestFlight | 需要签名与描述文件 |

## Android 签名

```bash title="生成 keystore"
keytool -genkeypair -v -keystore upload-keystore.jks \
  -keyalg RSA -keysize 2048 -validity 10000 \
  -alias upload
```

```text title="android/key.properties（不要提交仓库）"
storePassword=你的密码
keyPassword=你的密码
keyAlias=upload
storeFile=../upload-keystore.jks
```

```text title="android/app/build.gradle.kts"
val keystoreProperties = java.util.Properties().apply {
    val f = rootProject.file("key.properties")
    if (f.exists()) f.inputStream().use { load(it) }
}

android {
    signingConfigs {
        create("release") {
            storeFile = file(keystoreProperties["storeFile"] as String)
            storePassword = keystoreProperties["storePassword"] as String
            keyAlias = keystoreProperties["keyAlias"] as String
            keyPassword = keystoreProperties["keyPassword"] as String
        }
    }
    buildTypes {
        release {
            signingConfig = signingConfigs.getByName("release")
        }
    }
}
```

::: danger 签名文件丢了就再也上不了架
Android 的签名证书与 App 包名绑定。keystore 丢失后无法在同一包名下发布更新，只能换包名重新上架。把 keystore 与密码存进密码管理器和备份系统。
:::

## iOS 签名

- 需要一个 Apple 开发者账号；
- Xcode 里选择 Team，配置 Bundle Identifier；
- 开发调试用 Development 证书，上架用 Distribution 证书与 App Store 描述文件；
- `flutter build ipa` 会自动归档并导出，也可以 `flutter build ios` 后在 Xcode 里 Archive。

## 体积优化

```bash title="查看包体构成"
flutter build appbundle --analyze-size
flutter build apk --analyze-size
```

| 手段 | 效果 |
| --- | --- |
| `--split-per-abi` | 每个 APK 只含一种架构 |
| `--tree-shake-icons` | 只保留用到的图标 |
| 图片压缩 | 换成 WebP，限制分辨率 |
| 减少依赖 | 每个包都会增加体积 |
| 延迟加载 | 重页面拆包加载 |
| Android 保留规则 | 排除被反射引用的无用类 |

```bash title="混淆与符号表"
flutter build appbundle --release \
  --obfuscate \
  --split-debug-info=build/symbols
```

每次发布都要**归档 `build/symbols`**，否则线上崩溃无法还原堆栈。

## 版本管理

```yaml title="pubspec.yaml"
version: 1.4.0+14
```

| 部分 | 含义 | 规则 |
| --- | --- | --- |
| `1.4.0` | 用户可见版本 | 遵循语义化版本 |
| `+14` | build number | **每次发布必须递增**，可用 CI 的构建号 |

Android 用 `versionCode`，iOS 用 `CFBundleVersion`，Flutter 的 `+14` 会同时写进去。

## CI 流水线

```yaml title=".github/workflows/release.yml"
name: release

on:
  push:
    tags: ["v*"]

jobs:
  build-android:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-java@v4
        with:
          distribution: temurin
          java-version: "21"
      - uses: subosito/flutter-action@v2
        with:
          channel: stable
      - run: flutter pub get
      - run: flutter analyze
      - run: flutter test
      - run: |
          flutter build appbundle --release \
            --obfuscate \
            --split-debug-info=build/symbols
      - uses: actions/upload-artifact@v4
        with:
          name: appbundle
          path: build/app/outputs/bundle/release/app-release.aab
      - uses: actions/upload-artifact@v4
        with:
          name: symbols
          path: build/symbols
```

要点：

- 签名信息用仓库 Secret 注入，**不要提交 keystore 密码**；
- 每次构建都归档 AAB 与符号表；
- 标签触发的发布流程要能回滚。

## 上架检查清单

| 检查项 | 说明 |
| --- | --- |
| 包名与签名 | 上架不可更改，确认正确 |
| 版本号 | 每次递增 |
| 图标与截图 | 各商店要求的尺寸 |
| 隐私政策 | 收集了哪些数据、如何使用 |
| 权限说明 | 每个敏感权限都要写用途 |
| 账号删除 | 政策要求提供注销入口 |
| 崩溃率 | 上架前在测试渠道跑一轮 |
| 网络容错 | 弱网、无网、超时的提示 |
| 深色模式 | 所有页面都能看 |
| 首屏时间 | 冷启动体验 |

## 热更新的边界

| 平台 | 能否热更新 |
| --- | --- |
| Android | 受限，Google Play 政策允许有限动态下发，但禁止从商店外下载可执行代码 |
| iOS | 明确禁止动态下发可执行代码 |
| 桌面 | 相对宽松，可做自动更新 |

**结论：不要设计依赖热更新下发新功能的架构。** 应急修复通常走商店的加急审核，或者用「服务端开关」控制功能可见性——这是合规且有效的替代方案。

::: warn 服务端开关 ≠ 热更新
用配置开关控制功能显隐是允许的；下载并执行新 Dart 代码则违反商店政策，有下架风险。
:::

## 发布节奏

| 环境 | 用途 | 渠道 |
| --- | --- | --- |
| dev | 日常开发 | 本地调试包 |
| beta | 内部测试 | TestFlight / Play 内部测试 |
| release | 正式用户 | App Store / Google Play |

灰度发布：先给 5%–10% 用户，观察崩溃率与关键指标，再全量。Android 可以按地区或渠道分组。

## 小结

- Android 上架用 AAB，分发测试用 APK，签名文件必须备份；
- iOS 需要开发者账号与正确证书，`flutter build ipa` 自动归档；
- 体积优化从拆分架构、树摇图标、图片压缩、减少依赖入手；
- 混淆必须同时保存符号表，否则崩溃无法定位；
- `version: x.y.z+build` 中 build 每次递增；
- CI 负责构建、测试、打包与归档，密钥用 Secret 注入；
- 不要依赖热更新，用服务端开关与加急审核替代。

下一章讲桌面与 Web 端。
