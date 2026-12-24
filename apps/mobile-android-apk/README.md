# 红极客栈 · 手机版 APK（WebView 壳）

把 [`apps/mobile-web`](../mobile-web/README.md) 的离线 PWA 包进一个最小 Android WebView 壳，产出**无需服务器、断网可读**的 APK。

## 当前产物：v0.13.0（2026-12-24）

- 包名：`com.hongjiinn.app`；`versionName 0.13.0`、`versionCode 4`；minSdk 23 / targetSdk 34，compileSdk 34。
- 产物：`dist/HongJiInn-Mobile-v0.13.0.apk`（gitignored 构建产物；发布时上传到 GitHub Release）。
- **大小：9,010,626 字节（8.59 MB）**。
- **SHA256：`11C0BA1885DAD499E766674F2B7C2FC135DEFFA2B2D09ECE5632F9B750C5B591`**。
- 签名：本机 debug keystore，v1 + v2 + v3 全部通过；证书 SHA-256 `6b887bc0e3b3999d0d162df7f515d235d7073456fcd0480105d1c2b9da92843f`。
- 内置内容：手机版 v1.5.0（内容基线 v0.12.1）——16 章 / 316 关、17 本 / 324 章、60 题 / 160 语言变体、768 道阅读自测；「今日 / 学习 / 知识库 / 我的」极简白 UI；本地自测闸门与 v2 进度；课程插图 77 幅。离线清单 721 个文件 / 14,033,134 字节全部在包内。
- 静态结构：`apksigner verify` v1/v2/v3 通过；`aapt2 dump badging` 为 `versionCode='4' versionName='0.13.0'`、label「红极客栈」；`check-apk.mjs --require-aligned` 通过：**743 个 zip 条目 / 732 个 `assets/www` 文件 / dex 存在 / 0 个反斜杠路径 / CRC 全通过 / `resources.arsc` method=0（Stored）且 dataOffset=22268 四字节对齐**。
- 包内资源对照：除 `index.html` 注入 `window.__HJ_SHELL__ = true` 与 `shell.css` 链接外，731 个资源（含 `data/**`、`course/**`、`icons/**`、`tokens.css`、`app.css`、`app.js`、`markdown.js`）与 `apps/mobile-web` **逐字节一致**；`meta.json` 的 `appVersion` 为 `0.13.0`、`desktopVersion` 为 `v0.12.1`，计数 316/60/256/768/17/324/60/160/35/25/77；离线清单 721；`shell.css` 存在且 shell 标记正确。
- **未做真机安装/启动实测**：本机没有可用 Android 设备或模拟器；能力验证通过真实 Edge 对同源 Web 资产的 106 断言 E2E 完成，APK 侧完成签名、结构、资源一致性与 badging 静态验证。

## 壳能力

- 不引 AndroidX / Compose / Gradle / Capacitor；只用 Android 框架 API + SDK build-tools 构建。
- 资源全部在 `app/src/main/assets/www`，运行时由 `shouldInterceptRequest` 从资产读，不访问网络；页面按 `https://appassets.androidplatform.net/` 同源处理，`fetch`、`localStorage`、相对路径都正常。
- 只读：不运行代码、不判题；内容与 `apps/mobile-web` 同源同步。
- **壳模式差异**：不注册 Service Worker（内容已在 APK 内）；「我的」页显示 APK 内置离线；隐藏「添加到主屏」与「下载离线内容」入口，离线内容一栏显示「已内置」；`shell/shell.css` 把安全区 54/34px 改为 0，状态栏/导航栏由 Activity 占位；固定栏实色、关闭毛玻璃。
- 返回键先走 WebView 历史再退出；外链交给系统浏览器；应用只有 `INTERNET` 权限用于 WebView 虚拟 https 域名，实际不发起网络请求，文件/内容访问关闭。
- 保留旧版 WebView 兼容硬化：JS 垫片（Chrome 44–48）、CSS `@supports` 降级（Chrome 49–86）、原生层 WebView 创建失败说明 / Chrome < 49 更新提示 / API 26+ `onRenderProcessGone` / API 30+ `setDecorFitsSystemWindows(true)`；Chrome < 49 不支持 CSS 变量，只能提示更新 WebView。新浅色主题同样依赖 CSS 变量。

## 兼容性与安装

- **Android 11+ 安装要求 `resources.arsc` 未压缩（Stored）且 4 字节对齐**。v0.10.1 及更早因 aapt2 输出被二次重打包压成 Deflate 而报「安装失败(-124)」。v0.10.2 起不再整包重打包：`tools/check-apk.mjs --fix-names` 在 ZIP 中原地把条目名的 `\` 改成 `/`（长度相同、不动压缩数据/偏移），再 `zipalign` / `apksigner`，并在 link 后、zipalign 后、签名后各校验一次。v0.13.0 已再次通过（method 0、dataOffset 22268 aligned）。
- **安装（手机）**：把 `HongJiInn-Mobile-v0.13.0.apk` 传到手机 → 文件管理器点开并允许「安装未知应用」→ 桌面出现「红极客栈」图标 → 打开即用，不需要电脑服务器，飞机模式也能读。
- **升级**：使用同一个 debug keystore 签名，`versionCode` 从 v0.10.2 的 3 提升到 v0.13.0 的 4，可覆盖安装并保留 WebView 应用数据（localStorage 进度会从 v1 自动迁移到 v2）；与已发布 v0.10.2 是同一签名证书。想彻底重来可在系统设置清除应用数据。
- **安装前核对**：文件大小必须为 9,010,626 字节；SHA256 必须为 `11C0BA1885DAD499E766674F2B7C2FC135DEFFA2B2D09ECE5632F9B750C5B591`；可用 `certutil -hashfile HongJiInn-Mobile-v0.13.0.apk SHA256`。不一致即传输不完整，请重传（不要在微信里直接点开 APK）。
- 若 HyperOS / Android 16 侧载被拦（提示「未经安全审核」「应用未安装」）：先核对上面的字节数/哈希；再检查手机管家「病毒扫描/安装监控」、隐私与安全「安全守护/纯净模式」、安装弹窗允许「安装未知应用/授权单次安装」；仍有问题可试 `adb install -r HongJiInn-Mobile-v0.13.0.apk`，或清理残留旧包、留足空间重启后再装。必要时另出 release 签名版本。

## 目录

```text
apps/mobile-android-apk/
├─ AndroidManifest.xml
├─ app/src/main/
│  ├─ java/com/hongjiinn/app/MainActivity.java   WebView 壳（静态实现 ShellClient/ShellClient26）
│  ├─ res/mipmap-*/ic_launcher.png               启动图标（朱砂印章「红」）
│  └─ assets/www/                                由 sync-assets 生成的 732 个资源（gitignored，构建时重建）
├─ shell/shell.css                                APK 内壳样式（安全区 / 固定栏）
├─ tools/sync-assets.mjs                          从 apps/mobile-web 同步并注入壳标记
├─ tools/check-apk.mjs                            构建期 APK 结构校验 / 原地改反斜杠
├─ build.ps1 / build.cmd                          无 Gradle 构建（build.ps1 必须保留 UTF-8 BOM）
└─ dist/                                          本地产物（gitignored）
```

## 依赖与工具链

- Windows 10/11，Node.js 20+（同步资源与校验脚本）。
- JDK 17+（`java` / `javac` / `keytool` / `jar`）；Android SDK：`platforms;android-34`、`build-tools;34.0.0`、`platform-tools`（可选）。
- 本仓库约定工具链放在 `.tools/android-build/`（已 gitignore）：`.tools/android-build/jdk`（本机 Microsoft OpenJDK 17.0.21.1，含 `bin/javac.exe`）与 `.tools/android-build/sdk`（本机 platform 34 + build-tools 34.0.0）。换机器需按 SDK `repository2-1.xml` 的 Windows 归档获取并校验，详见历史版本记录。

## 构建

```cmd
cd apps\mobile-android-apk
build.cmd
```

或：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

流程：`node tools\sync-assets.mjs` 同步（清空并重建 `assets/www`；复制 `index.html,tokens.css,app.css,app.js,markdown.js`，递归复制 `data,course,icons`，附 `shell.css` 并注入 `__HJ_SHELL__`，去掉 manifest 链接）→ `aapt2 compile/link` → `javac` → `d8` → 写 `classes.dex` → `check-apk --fix-names` → `zipalign` → `check-apk --require-aligned` → `apksigner` → `apksigner verify` / `aapt2 dump badging`。

**Windows PowerShell 坑**：`build.ps1` 含中文字符串，必须保存为 **UTF-8 with BOM**；若用会丢 BOM 的编辑器改动，Windows PowerShell 5.1 会按 ANSI 解析导致 `Unexpected token`。当前脚本已保留 BOM（首字节 `EF BB BF`）。

产物名由 `build.ps1` 的 `$outApk` 控制：当前 `dist\HongJiInn-Mobile-v0.13.0.apk`。APK 使用 `.tools/android-build/debug.keystore`（口令 `android`）签名；**后续更新继续用同一个 keystore，并递增 `AndroidManifest.xml` 的 versionCode**，否则无法覆盖安装。历史 `dist/` 里仍保留 v0.10.0 / v0.10.1 / v0.10.2 旧产物。

## 内容更新

1. 改 `apps/mobile-web` 的界面或运行 `python tools\mobile-build\export.py` 重新导出内容；
2. 提升 `AndroidManifest.xml` 的 `versionCode` / `versionName` 与 `build.ps1` 的 `$outApk` 文件名；
3. 重新运行 `build.cmd`（自动同步 assets、构建并校验）；
4. 用同一 keystore 重新签名；发布前对 APK 做 `apksigner verify`、badging 和资源逐字节对照；
5. 真机可用时覆盖安装，核对进度迁移与四 Tab / 自测 / 离线表现。

## 验证边界与已知限制

- 本机**没有 Android 设备 / 模拟器**（`adb` 无法连接设备），只做静态与签名验证、包内资源逐字节核对，未做真机首次安装/启动。首次真机安装后请重点看：启动图标与名称、四 Tab、关卡与知识库正文/图片、自测闸门/重做、已读标记、返回键、横竖屏、长按选择、外部链接、旧版进度升级保留。
- 旧版 WebView 兼容代码沿用 v0.10.2 的实现与静态/模拟验证，不是 Android 6 真机结论；极老内核仍可能有视觉差异（Chrome < 49 不支持 CSS 变量）。
- 无代码运行 / 判题；APK 与 Web 版共享同一份只读内容；手机端进度不上传、不跨设备同步。
- 若真机不兼容，请提供手机型号、Android 版本、Android System WebView 版本、具体现象与截图。

Web / PWA 版本仍由 `apps/mobile-web/start.cmd` 提供；APK 只是把同一套资源装进壳里，二者可并行存在。
