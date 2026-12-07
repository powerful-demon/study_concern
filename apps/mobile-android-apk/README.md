# 红极客栈 · 手机版 APK（WebView 壳）

把 [`apps/mobile-web`](../mobile-web/README.md) 的离线 PWA 原样包进一个最小 Android WebView 壳，产出**无需服务器、断网可读**的 APK。

- 包名：`com.hongjiinn.app`；版本：`0.10.1`（versionCode 2）；minSdk 23 / targetSdk 34。
- 兼容：Android System WebView **Chrome 49+**（页面用 CSS 变量）；49–86 有 Grid/flex gap/inset 的 CSS 降级，44–48 有 JS 垫片，低于 49 由原生层提示更新。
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
apps/mobile-android-apk/dist/HongJiInn-Mobile-v0.10.1.apk
```

APK 使用本机 debug keystore（`.tools/android-build/debug.keystore`，口令 `android`）签名，可直接侧载。
**更新必须继续使用同一个 keystore，并把 `AndroidManifest.xml` 的 versionCode 加 1**，否则无法覆盖安装；覆盖安装会保留 WebView 的应用数据（即阅读进度）。

## 安装（手机）

1. 把 APK 传到手机（USB / 网盘 / 局域网均可）；
2. 文件管理器点开，允许「安装未知应用」；
3. 安装后桌面出现「红极客栈」图标，打开即用，**不需要电脑开服务器，飞机模式也能读**；
4. 更新：安装新版 APK（同一签名），进度保留；想彻底重来可在系统设置里清除应用数据。

### 小米 HyperOS 3 / Android 16 侧载提示

Redmi K90（HyperOS 3.0.307.0 / Android 16）等新机默认开启「安全守护 / 安装监控」，
可能把侧载 APK 拦成「应用未安装」「未经安全审核」或「安装包解析失败」。这**不是 APK 与
Android 16 不兼容**：Android 16 的最低安装 targetSdk 是 24，本包是 34；v1/v2/v3 签名与
zipalign 均通过。按顺序排查：

1. 先核对文件：大小必须是 **7,456,442 字节**，SHA256 必须是
   `215DED2955742F8B0A7EF4D453F1915598A2C002AE0F33EE4EC5EA71710FC11F`；
   Windows 可运行 `certutil -hashfile HongJiInn-Mobile-v0.10.1.apk SHA256`。
   不一致就是传输不完整，换 USB / 网盘重传（不要在微信里直接点开 APK）。
2. 手机管家 → 右上角设置 → 病毒扫描 → 关闭「安装监控」。
3. 或：设置 → 应用设置 → 右上角「其他设置」→ 系统应用设置 → 安全服务 → 病毒扫描 →
   关闭「安装监控」。
4. 设置 → 隐私与安全 → 安全 → 安全守护 → 关闭或降低「增强防护」；
   设置 → 应用设置 → 纯净模式 → 关闭（若系统里有这一项）。
5. 安装弹窗里点右上角「设置」→ 允许「安装未知应用」/「授权单次安装」；
   用系统「文件管理」打开 APK。
6. 仍提示「应用未安装」：检查设置 → 应用管理里是否残留「红极客栈」（有则卸载）、
   保留至少 100 MB 空间、重启后再装；有电脑可尝试
   `adb install -r HongJiInn-Mobile-v0.10.1.apk`。

如果安装器有明确报错，请把原文或截图留下；必要时可另出 release 签名版本，避开
debug 签名在安全扫描里的误判。

## 壳模式与 Web 版的差异

- 不注册 Service Worker（WebView 里不需要，内容已在 APK 内）；「我的」页显示「APK 内置离线」。
- 隐藏「添加到主屏」与「下载离线内容」入口，离线内容一栏显示「已内置」。
- `shell/shell.css` 覆盖安全区（54/34 → 0），状态栏 / 导航栏由 Activity 占位；固定栏改用实色，关闭毛玻璃。
- 返回键先走 WebView 历史，再退出应用；外链（题解原题等）交给系统浏览器。
- 应用只有 `INTERNET` 权限，供 WebView 加载虚拟 https 域名；实际不发起网络请求。文件访问、内容访问均关闭。

## 兼容性（v0.10.1）

旧版 Android / System WebView 的兼容性硬化分三层：

1. **JS（Chrome 44–48）**：`app.js` 顶部补 `Array#find / findIndex / includes`、`String#includes`、
   `Element#closest`；启动时的 `new URLSearchParams(location.search)` 换成手写 `queryParam()`，
   否则 Android 6 初始 WebView（Chrome 44）会在启动阶段抛错停住。SVG `<use>` 同时写
   `href` 与 `xlink:href`，兼容 Chrome < 50。
2. **CSS（Chrome 49–86）**：`inset` 简写全部展开为 `top/right/bottom/left`（<87）；
   `@supports not (display: grid)` 给底栏 / 统计 / 相邻导航 / 弹层 / 图标居中加 flex 降级（<57）；
   `@supports not (gap: 1px)` 给主要 flex 行加 margin 间距（真正不支持 gap 的 49–65）；
   `100vh` 之后保留 `100dvh` 覆盖。Chrome 66–83 的 `@supports (gap)` 会因 Grid 支持而为真，
   这类内核只会少一点行内间距，不影响布局与点击。
3. **原生**：WebView 创建失败（被停用 / 厂商 ROM 缺 WebView）时显示深色原生说明，不闪退；
   UA 里 `Chrome/<49` 时提示更新 Android System WebView，并提供「仍然打开」；
   API 26+ 处理 `onRenderProcessGone`（渲染进程被回收时给重载入口）；API 30+ 显式
   `setDecorFitsSystemWindows(true)`，避免新系统 edge-to-edge 压住顶栏。

**边界**：Chrome < 49 不支持 CSS 变量，无法靠样式降级修好，只能提示更新 WebView 或提高
minSdk；本次仍保持 minSdk 23。没有真机 / 模拟器，以上均为静态与模拟验证。

## 验证边界

- 本机**没有 Android 设备 / 模拟器**，只能做静态校验：`apksigner verify`、`aapt2 dump badging`、检查 `assets/www` 文件数与内容、`d8` 产物。
- 首次安装后请重点看：桌面图标与名称、四 Tab 是否正常、关卡/知识库正文与图片、标记已读、返回键、横竖屏、长按选择、外部链接。
- 已在桌面 Chromium 里用「删除 `find` / `findIndex` / `includes` / `URLSearchParams`」的模拟页跑通首屏，
  但这不是 Android 6 WebView 真机；极老内核仍可能有视觉差异。
- 如果仍遇到不兼容：请提供手机型号、Android 版本、设置 → 应用 → Android System WebView 的版本、
  具体现象（白屏 / 闪退 / 排版错乱 / 安装失败）与截图。
- 无代码运行 / 判题；APK 与 Web 版共享同一份只读内容。

## 已构建产物（本机）

```text
apps/mobile-android-apk/dist/HongJiInn-Mobile-v0.10.1.apk
大小：7,456,442 字节（7.11 MB）
SHA256：215DED2955742F8B0A7EF4D453F1915598A2C002AE0F33EE4EC5EA71710FC11F
签名：debug keystore，v1 + v2 + v3 通过
证书 SHA-256：6b887bc0e3b3999d0d162df7f515d235d7073456fcd0480105d1c2b9da92843f
zip：583 个条目 / 572 个 assets / 0 个反斜杠路径
dex：含 MainActivity / ShellClient / ShellClient26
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
