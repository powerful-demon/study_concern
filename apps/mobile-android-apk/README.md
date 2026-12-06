# 红极客栈 · 手机版 APK（WebView 壳）

把 [`apps/mobile-web`](../mobile-web/README.md) 的离线 PWA 原样包进一个最小 Android WebView 壳，产出**无需服务器、断网可读**的 APK。

- 包名：`com.hongjiinn.app`；版本：`0.10.0`（versionCode 1）；minSdk 23 / targetSdk 34。
- 不引 AndroidX / Compose / Gradle / Capacitor；只用 Android 框架 API + SDK build-tools 构建。
- 资源全部在 `app/src/main/assets/www`，运行时由 `shouldInterceptRequest` 从内存/资产读，不访问网络。
- 页面按 `https://appassets.androidplatform.net/` 同源处理，`fetch`、`localStorage`、相对路径都正常。
- 只读：不运行代码、不判题；内容与 `apps/mobile-web` 同源同步。

## 目录

```
apps/mobile-android-apk/
├─ AndroidManifest.xml
├─ app/src/main/
│  ├─ java/com/hongjiinn/app/MainActivity.java   WebView 壳
│  ├─ res/mipmap-*/ic_launcher.png               启动图标（朱砂印章「红」）
│  └─ assets/www/                                 构建时生成（gitignored）
├─ shell/shell.css                                APK 内壳样式（安全区 / 固定栏）
├─ tools/sync-assets.mjs                          从 apps/mobile-web 同步并注入壳标记
├─ build.ps1 / build.cmd                          无 Gradle 构建
└─ dist/                                          产物（gitignored）
```

## 依赖

- Windows 10/11，Node.js 20+（同步资源）
- JDK 17+（`java` / `javac` / `keytool` / `jar`）
- Android SDK：`platforms;android-34`、`build-tools;34.0.0`、`platform-tools`（可选）
- 本仓库约定工具链放在 `.tools/android-build/`（已被 gitignore，不入库）：
  - `.tools/android-build/jdk`：JDK 根目录（含 `bin/javac.exe`）
  - `.tools/android-build/sdk`：Android SDK 根目录

本机当前已装好：

```text
.tools/android-build/jdk     Microsoft OpenJDK 17.0.21.1
.tools/android-build/sdk     platform 34 + build-tools 34.0.0
```

### 工具链获取（本机实测路径）

- JDK：`https://aka.ms/download-jdk/microsoft-jdk-17-windows-x64.zip`（约 179 MB）→ 解压为 `.tools/android-build/jdk`
- cmdline-tools：`https://dl.google.com/android/repository/commandlinetools-win-11076708_latest.zip`（约 147 MB）→ `sdk/cmdline-tools/latest`
- platform 34：`https://dl.google.com/android/repository/platform-34-ext12_r01.zip`（约 61 MB）→ `sdk/platforms/android-34`
- build-tools 34：`https://dl.google.com/android/repository/build-tools_r34-windows.zip`（约 56 MB）→ `sdk/build-tools/34.0.0`
- platform-tools（可选，adb）：`https://dl.google.com/android/repository/platform-tools_r37.0.3-win.zip`

本机 `sdkmanager` 的 Java HTTPS 取不到清单，所以 SDK 包按 `repository2-1.xml` 里的 Windows 归档直接下载，并按官方 SHA-1 校验。
工具链都在 `.tools/`（gitignored），换机器需要重新获取。

## 构建

```cmd
cd apps\mobile-android-apk
build.cmd
```

或：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

流程：同步资源 → `aapt2 compile/link` → `javac` → `d8` → 写入 `classes.dex` → `zipalign` → `apksigner` → 静态校验。

产物：

```text
apps/mobile-android-apk/dist/HongJiInn-Mobile-v0.10.0.apk
```

APK 使用本机 debug keystore（`.tools/android-build/debug.keystore`，口令 `android`）签名，可直接侧载。
**更新必须继续使用同一个 keystore，并把 `AndroidManifest.xml` 的 versionCode 加 1**，否则无法覆盖安装；覆盖安装会保留 WebView 的应用数据（即阅读进度）。

## 安装（手机）

1. 把 APK 传到手机（USB / 网盘 / 局域网均可）；
2. 文件管理器点开，允许「安装未知应用」；
3. 安装后桌面出现「红极客栈」图标，打开即用，**不需要电脑开服务器，飞机模式也能读**；
4. 更新：安装新版 APK（同一签名），进度保留；想彻底重来可在系统设置里清除应用数据。

## 壳模式与 Web 版的差异

- 不注册 Service Worker（WebView 里不需要，内容已在 APK 内）；「我的」页显示「APK 内置离线」。
- 隐藏「添加到主屏」与「下载离线内容」入口，离线内容一栏显示「已内置」。
- `shell/shell.css` 覆盖安全区（54/34 → 0），状态栏 / 导航栏由 Activity 占位；固定栏改用实色，关闭毛玻璃。
- 返回键先走 WebView 历史，再退出应用；外链（题解原题等）交给系统浏览器。
- 应用只有 `INTERNET` 权限，供 WebView 加载虚拟 https 域名；实际不发起网络请求。文件访问、内容访问均关闭。

## 验证边界

- 本机**没有 Android 设备 / 模拟器**，只能做静态校验：`apksigner verify`、`aapt2 dump badging`、检查 `assets/www` 文件数与内容、`d8` 产物。
- 首次安装后请重点看：桌面图标与名称、四 Tab 是否正常、关卡/知识库正文与图片、标记已读、返回键、横竖屏、长按选择、外部链接。
- Android System WebView 版本会影响 CSS 支持；已加 `100vh` 兜底与实色固定栏，极老 WebView 仍可能出现视觉差异。
- 无代码运行 / 判题；APK 与 Web 版共享同一份只读内容。

## 已构建产物（本机）

```text
apps/mobile-android-apk/dist/HongJiInn-Mobile-v0.10.0.apk
大小：7,448,250 字节（7.10 MB）
SHA256：38D10988C576FE70986A680696DA58210966F4E8AF2BBF6A65E4E93AD43143CC
签名：debug keystore，v1 + v2 + v3 通过
证书 SHA-256：6b887bc0e3b3999d0d162df7f515d235d7073456fcd0480105d1c2b9da92843f
zip：583 个条目 / 572 个 assets / 0 个反斜杠路径
```

工具链：Microsoft OpenJDK 17.0.21.1；Android platform 34（`android.jar` 25.2 MB）+ build-tools 34.0.0；
SDK 包直接按 `repository2-1.xml` 的 Windows 归档下载并用 SHA-1 校验（本机 sdkmanager 的 Java HTTPS 不可用）。

**Windows 构建要点**：aapt2 会把 `-A` 资源写成 `assets\www\...`。构建脚本在签名前把 ZIP 条目名统一改成 `/`，
并让 `resources.arsc` 保持 NoCompression，然后 zipalign / 签名；否则 APK 里 `getAssets().open("www/...")` 会 404。

## 内容更新

1. 改 `apps/mobile-web` 的数据或界面；
2. 重新运行 `build.cmd`（会自动同步 assets）；
3. `AndroidManifest.xml` 里 `versionCode` +1、`versionName` 提升；
4. 用同一 keystore 重新签名并覆盖安装。

Web / PWA 版本仍由 `apps/mobile-web/start.cmd` 提供；APK 只是把同一套资源装进壳里，二者可并行存在。
