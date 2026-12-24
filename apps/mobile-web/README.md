# 红极客栈 · 手机版（apps/mobile-web）

**手机版 v0.13.0 / 内容包 v1.5.0 / 内容基线 v0.12.1**。这是离线优先的移动 Web / PWA，原生 HTML / CSS / JavaScript，零依赖；既能通过局域网在浏览器打开，也能由 [`apps/mobile-android-apk`](../mobile-android-apk/README.md) 打包成内置全部内容的 Android APK。

手机端只做**阅读、自测与进度记录**：学习路径、知识库、只读题集；不运行代码、不判题、不展示参考答案（手机上没有内置 Python / Node / 编译器）。完成实验与提交判题请回桌面端。

## 内容与能力（v1.5.0）

| 内容 | 数量 |
| --- | --- |
| 学习路径 | **16 章 / 316 关**（60 关可运行 + 256 关阅读） |
| 阅读关自测 | **768 道**单选题（每关 3 题；答对 2 题解锁「标记已读」） |
| 知识库 | **17 本 / 324 章**离线手册 |
| 只读题集 | **60 题**（算法题 35 / 解法题 25），**160 个语言变体**（C / Python / JavaScript），每题 4 级提示 |
| 课程插图 | 77 幅 PNG |
| 离线清单 | **721 个文件 / 14,033,134 字节（约 13.4 MiB）**，含外壳与索引 |

内容由桌面端 v0.12.1 的发布数据库、知识库 Markdown 与课程图导出；题目只导出题面、难度、标签、起手代码与逐级提示，**不导出参考代码、判题用例或答案**。

## 快速开始

Windows 上双击：

```cmd
apps\mobile-web\start.cmd
```

或手动启动（Node 20+，零依赖）：

```cmd
cd apps\mobile-web
node server.mjs --port 4173
```

终端会打印本机地址与局域网地址。电脑本机打开 `http://localhost:4173/`；手机连同一 Wi-Fi 后打开局域网地址可阅读、记进度。若要让 Service Worker / PWA 完整离线，需要安全上下文：`http://localhost` 或 HTTPS；局域网纯 HTTP 下浏览器不注册 Service Worker，这是浏览器限制，不是应用缺陷。需要不依赖服务器的完整离线时直接安装 APK。

## 界面与功能

采用与桌面端 v0.12 对齐的**极简白主题**：`#FAFAF9` 暖白底、纯白卡片、细灰线、墨色文字、`#2563EB` 晴空蓝唯一强调；代码块保留冷色等宽排版。顶部是上下文栏与阅读进度，底部四个 Tab（今日 / 学习 / 知识库 / 我的）固定；阅读页隐藏 Tab，只保留底部阅读操作。

- **今日**：问候与日期、连续天数、推荐继续的下一章、总进度、已完成 / 知识库已读 / 连续天数概览，以及桌面端同步来的最近错题（只读）。
- **学习**：16 章手风琴，每章显示关数 / 可运行 / 已完成；关卡列表区分可运行与阅读。关卡详情展示所属章、类型、预计时长、字数、导读、章节元信息与正文；正文由 `markdown.js` 渲染，支持标题、段落、表格（横向滚动）、代码块、提示框、图片、引用、列表与章节目录。
  - **阅读关自测闸门**：每关 3 道单选题，必须答完才能提交；**答对 2 题及以上通过**，显示每题对错、正确答案与解析。通过后才启用「标记已读」，未通过的强行点击也会被逻辑拦截。
  - **重做与最好成绩**：通过后可点「重做」；重做失败只更新本次成绩，不抹掉历史 `passed` 与 `bestCorrect`，仍可标记已读。重做初始状态、历史通过提示、失败/通过样式均有独立状态。
  - **可运行关**：展示只读起手代码 / 示例与「手机端只读」说明，不提供运行、提交或判题按钮；如检测到旧版套壳模式，仍保留原有「APK 内置离线」降级行为。
- **知识库**：17 本书 → 章节 → H2 小节三级折叠；按书名 / 章节 / 小节搜索、按分类筛选；阅读器提供「本章目录」跳转、代码块、表格与底部「标记已读」。
- **题集（只读）**：进入前说明不运行代码、不判题、不提供参考代码；可按题型（全部 / 算法题 / 解法题）与语言筛选。列表显示难度、题型、语言、标签、提示等级；详情支持 C / Python / JavaScript 变体切换，起手代码只读、4 级提示逐级展开，并明确提示练习与提交请回桌面端。
- **我的**：学习统计（自学关卡 / 知识库已读 / 连续天数）、学习入口进度、版本 v0.13.0、离线与安装状态、离线内容下载、关于页（阅读自测规则、内容来源与插图数）、清空学习进度（二次确认）、浅色全局界面。

## 进度存储（schema v2）

- 浏览器 `localStorage`，键仍为 `hongji.mobile.v1`，数据结构升级为 `v: 2`。
- 新结构与旧版兼容：`levels`（`s: reading|done`）、`kb`、`days`，并新增 `quizzes`：

```json
{
  "v": 2,
  "levels": { "v9.algo-c.08": { "s": "done", "t": "2026-12-24T07:41:46.307Z" } },
  "kb": { "html/01-overview.md": { "s": "done", "t": "…" } },
  "quizzes": {
    "v9.algo-c.08": { "passed": true, "bestCorrect": 2, "lastCorrect": 0, "total": 3, "updatedAt": "…" }
  },
  "days": { "2026-12-24": "…" },
  "createdAt": "…",
  "updatedAt": "…"
}
```

- 读取旧的 `v: 1` 存档时自动补 `quizzes: {}` 并保留原 `levels` / `kb` 进度；破坏或未知结构会被安全归一化。
- 所有进度仅存本机、不跨设备同步、不上传；清除站点数据会丢失。「我的 › 清空学习进度」只清进度不删离线内容。
- 通过自测本身不会写已读；打开关卡记为 `reading`，只有通过自测后点「标记已读」才写 `done`。

## 离线与 PWA

- `manifest.webmanifest`：v1.5.0 浅蓝图标（180 / 192 / 512 / maskable-512）、`standalone`、竖屏、全部相对路径；`index.html` 的静态资源版本参数统一升到 `1.5.0`。
- `sw.js` 与 `app.js` 的缓存版本均为 **`hongji-mobile-v1.5.0`**：安装时缓存外壳、索引与离线清单；关卡正文、知识库 Markdown、课程图首次访问时缓存；导航网络优先、断网回退。
- **一次下载全部离线内容**：「我的 › 离线内容」显示已缓存数，点击后并发缓存 721 个文件（约 13.4 MiB / 界面显示约 14 MB），带进度与完成状态；随后断网也能打开未读章节。
- 需安全上下文（localhost / HTTPS）；APK 壳模式关闭 SW 与下载入口，内容全部内置。
- 更新前端资源时同时升 `sw.js` 的 `VERSION`、`app.js` 的 `OFFLINE_CACHE` 与 `index.html` 的 `?v=`。

## 数据导出来源与工具（已入库）

工具现在在 [`tools/mobile-build/`](../../tools/mobile-build) 中，可复现：

```cmd
python tools\mobile-build\export.py
python tools\mobile-build\verify-data.py
node tools\mobile-build\verify-renderer.cjs
node tools\mobile-build\e2e.cjs
```

- `export.py`：读取 `apps/desktop-win/bin/Release/net8.0-windows10.0.19041.0/win-x64/publish/data/hongji.db`、`apps/desktop-win/wwwroot/kb` 与 `wwwroot/course`；需要 Pillow 生成图标。导出会重写 `apps/mobile-web/data/`、`course/` 与 `icons/`，其中 `appVersion` 为 `0.13.0`、`desktopVersion` 为 `v0.12.1`。
- 数据产物：`data/meta.json`、`path.json`、`levels/<id>.json`（316 个，含正文、`lead`、`quizzes` 与 `chars` 字数）、`kb.json`、`kb/books/**/*.md`（324 章）、`problems.json`（60 题 / 160 变体）、`offline-manifest.json`（721 文件）；以及 `course/`、`icons/`。
- `verify-data.py`：只读校验结构、唯一性、计数、引用的关卡/书籍/题目、无参考代码泄露、离线清单 SHA/字节数等，共 **17,364 项通过**。
- `verify-renderer.cjs`：Markdown 渲染器 **25 项通过**。
- `e2e.cjs`：真实 Edge 无头浏览器 CDP 端到端回归，覆盖 106 条断言（见下）。需要本机有 Edge（可用 `EDGE_PATH` 指定路径）；截图和临时 profile 写到 `.dsh/mobile-build/`，不污染工作区。

## APK（已构建 v0.13.0）

由 [`apps/mobile-android-apk`](../mobile-android-apk/README.md) 构建，产物 `apps/mobile-android-apk/dist/HongJiInn-Mobile-v0.13.0.apk`：

- **9,010,626 字节（8.59 MB）**，SHA256 `11C0BA1885DAD499E766674F2B7C2FC135DEFFA2B2D09ECE5632F9B750C5B591`。
- 包名 `com.hongjiinn.app`，`versionName 0.13.0`、`versionCode 4`、minSdk 23 / targetSdk 34；v1/v2/v3 签名通过。
- 732 个内置 Web 资源（与 `apps/mobile-web` 逐字节对照，仅 `index.html` 额外注入 `window.__HJ_SHELL__ = true` 与 `shell.css`，另带壳样式 `shell.css`）；`resources.arsc` Stored + 4 字节对齐；全部 743 个 zip 条目无路径问题；含新数据 `meta.appVersion=0.13.0`、316/324/60/768/160 与离线清单 721。
- 本机未连接 Android 真机/模拟器，因此 APK 只做了静态与签名校验、未做真机首次安装/启动实测；Web 层全量能力由浏览器 E2E 验证。

## 验证记录（2026-12-24）

- `verify-data.py`：**OK: 17364 checks passed**（counts、316 关 / 768 题 / 160 变体 / 17 本 324 章 / 60 题 / 721 离线文件 / bytes 14,033,134）。
- `verify-renderer.cjs`：**25 项通过**。
- `node --check`：`app.js`、`sw.js`、`server.mjs`、`markdown.js`、`tools/mobile-build/e2e.cjs` 通过；`py_compile` 导出与校验脚本通过。
- `node tools\mobile-build\e2e.cjs`：**ALL PASS: 106 assertions**。覆盖：新内容数字、fresh store v2、旧 v1 迁移保留进度、阅读自测 0/3 失败/2/3 通过/重做失败保留最好成绩/持久化、已读标记、知识库搜索已读与真实课程图、只读题集筛选三语言变体与无运行提交控件、我的/关于/离线弹层、全量 721 文件缓存、断网打开未读章节、彻底重启浏览器后保留成绩与已读；两个会话均无未捕获异常、无 console 错误、无浏览器日志错误、无 4xx/5xx。
- 截图 15 张（`01-today` … `15-me-after-restart`）人工审查：今日、学习、自测初始/失败/通过/重做好成绩保留、知识库列表/阅读、题集解法题筛选/详情/变体、我的、离线弹层；未发现布局溢出或重叠。
- APK 静态验证：`aapt2 dump badging` 为 `versionCode='4' versionName='0.13.0'`；`apksigner verify --verbose --print-certs` v1/v2/v3 通过；`check-apk.mjs` 检查通过；独立 Python zip 对照 731 个非 index 资源全部字节一致、`index.html` 壳注入正确、`shell.css` 存在、CRC 正常。
- 已知验证边界：无 Android 真机/模拟器（`adb` 无可安装设备），未做真机安装/启动与 iOS Safari 实测；本机 Edge 的完整离线/重启行为已验证。

## 目录结构

```text
apps/mobile-web/
├─ index.html               入口（外壳、四 Tab、图标 sprite、状态声明）
├─ tokens.css               设计变量（极简白 v1.5.0：浅色表面、蓝 accent、字号、间距）
├─ app.css                  移动端样式（新浅色视觉、自测卡片/反馈、底部条、响应式）
├─ app.js                   路由、四个 Tab、阅读器、自测闸门与 v2 进度、PWA 注册
├─ markdown.js              Markdown 子集渲染器（对齐桌面 MarkdownLite）
├─ manifest.webmanifest     PWA manifest v1.5.0
├─ sw.js                    Service Worker（hongji-mobile-v1.5.0）
├─ server.mjs               零依赖静态服务器（打印局域网地址）
├─ start.cmd                Windows 入口
├─ data/                    316 关 / 324 章 / 60 题 / 索引 / 离线清单（提交）
├─ course/                  77 幅课程图（提交）
└─ icons/                   PWA 图标（提交）
```

## 已知限制

- 只读，不运行代码、不判题、无参考答案/提交控件；判题请用桌面端。
- 局域网 HTTP 下浏览器不提供 Service Worker / PWA 安装；通过 localhost/HTTPS 的 PWA 或内置全部资源的 APK 获得完整离线。
- 进度不跨设备同步；桌面端与手机端各自保存。
- 知识库首章 H2 目录只取 `##`；长表格在小屏横向滚动。
- 手机 APK 未做真机安装/启动实测（本机无 Android 设备/模拟器）；只完成签名、badging、dex、assets 内容与 zip 结构校验。
