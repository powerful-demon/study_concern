# 红极客栈 · 手机版（apps/mobile-web）

现阶段手机客户端：**离线优先的移动 Web / PWA**，原生 HTML / CSS / JavaScript，无构建步骤、无第三方依赖、不部署公网。
只做阅读与进度：学习路径、知识库、题集只读；**不运行代码、不判题**（手机上没有内置 Python / Node 运行时）。

内容随客户端打包，和桌面端同源：

| 内容 | 数量 |
| --- | --- |
| 学习路径 | 12 章 / 236 关（60 关可运行 + 176 关阅读） |
| 知识库 | 13 本 / 244 章 |
| 题集 | 60 题（题面 + 逐级提示，只读） |
| 课程插图 | 77 幅 PNG |
| 离线数据 | 561 个文件 / 约 10.8 MB（`data/offline-manifest.json`） |

## 快速开始

Windows 上双击：

```cmd
apps\mobile-web\start.cmd
```

命令行会打印两个地址：

- `http://localhost:4173/`：电脑本机打开；
- `http://192.168.x.x:4173/`：手机连同一个 Wi-Fi 后打开。

也可以在命令行手动启动（Node 20+，零依赖）：

```cmd
cd apps\mobile-web
node server.mjs --port 4173
```

停止：在窗口里按 `Ctrl+C`。

### 手机使用与安装

1. 电脑运行 `start.cmd`，手机连同一 Wi-Fi，打开命令行里的**局域网地址**；
2. 用浏览器菜单「添加到主屏幕」，会生成一个图标；进度保存在手机浏览器 localStorage；
3. **安全上下文限制**：浏览器只在 `https://` 或 `http://localhost` 下允许注册 Service Worker / 完整 PWA 安装。
   手机访问 `http://192.168.x.x` 属于非安全上下文，**能正常阅读和记进度，但不会启用离线缓存、也不能安装成独立 PWA**。
   这是浏览器限制，不是应用缺陷。现阶段不提供 HTTPS / 公网部署；需要真机完整离线时，可在 Android Chrome 的
   `chrome://flags/#unsafely-treat-insecure-origin-as-secure` 里把该局域网地址加入白名单（开发选项，自行权衡），
   或在电脑本机 `http://localhost:4173` 验证 PWA 行为。
4. 直接双击 `index.html`（`file://`）能看到界面，但浏览器禁止本地页面用 `fetch` 读数据，会停在「离线数据没有载入」提示页；
   请用 `start.cmd`。

## 功能

底部四个 Tab，390×844 单列，沿用桌面端「深夜终端」设计：近黑三档表面、朱砂红唯一强调、等宽数字、1px 细分隔线。

- **今日**：第一关未完成时推荐继续；连续天数 / 已完成 / 知识库已读；最近错题（桌面端判题记录，只读）；总进度条。
- **学习**：12 章手风琴；每章显示关数 / 可运行数 / 已完成数；展开后按关列出，可运行关带「可运行」标记；
  点开关卡进入阅读器，正文支持标题、段落、**表格**、代码块、`::: note/key/tip/warn/danger` 提示框、图片、引用、有序/无序与嵌套列表。
  - 阅读关：底部「标记已读」，再点取消；打开关卡会自动记为「阅读中」。
  - 可运行关：显示「手机端暂不支持运行」说明，并可展开只读示例代码与预期输出；完成请回桌面端。
- **知识库**：13 本书 → 章节 → H2 小节三级折叠；支持按书名/章节/小节搜索、按分类筛选；
  章节阅读器顶部有「本章目录」，可跳到任一小节；底部标记本章已读。
- **我的**：完成 / 阅读中 / 知识库已读 / 连续天数；题集入口；离线与安装说明；清空学习进度（二次确认）；关于与版本信息。
- **题集（只读）**：按 C / Python / JavaScript 筛选，按难度排序；题目详情显示题面、难度、专题与逐级提示；不提供运行与提交。

## 进度存储

- 位置：浏览器 `localStorage`，键 `hongji.mobile.v1`。
- 结构：

```json
{
  "v": 1,
  "levels": { "v8.c.01": { "s": "done", "t": "2026-12-06T…" } },
  "kb": { "html/01-overview.md": { "s": "done", "t": "…" } },
  "days": { "2026-12-06": "…" },
  "createdAt": "…",
  "updatedAt": "…"
}
```

- 不上传、不跨设备同步；换浏览器或清站点数据会丢失，可在「我的 › 清空学习进度」重置（只清进度，不删内容）。
- 开启/关闭页面不计入「已完成」；打开一个关卡会记为 `reading`，点「标记已读」才变 `done`。

## 离线与 PWA

- `manifest.webmanifest`：名称、主题色、192/512/180 图标、`standalone`、竖屏；全部相对路径。
- `sw.js`（当前 `VERSION = hongji-mobile-v1.4.0`）：
  - 安装时预缓存外壳 + 4 个索引 + 离线清单；
  - 关卡正文、知识库 Markdown、课程图在**第一次访问时**缓存，之后缓存优先、断网可读；
  - 页面导航网络优先、断网回退入口页；
  - 新版本 `skipWaiting()` / `clients.claim()`，旧缓存自动清理。
- **一次下载全部离线内容**：「我的 › 离线内容」会显示已缓存文件数（如 `12 / 561`），点「下载全部离线内容」
  按 5 并发缓存 **561 个文件 / 约 10.8 MB**（236 关正文 + 244 章 Markdown + 77 幅图 + 索引），带进度条。
  这需要安全上下文（`localhost` 或 HTTPS）；局域网 HTTP 下只做按需浏览，不提供 Cache API。
- 更新前端资源后：改 `sw.js` 的 `VERSION` 与 `app.js` 里的 `OFFLINE_CACHE` 常量（两者必须一致），
  并把 `index.html` 里 `tokens.css / app.css / app.js / markdown.js` 的 `?v=` 版本号 +1，避免旧缓存。
- Service Worker 需要安全上下文：`http://localhost` 或 HTTPS。局域网 HTTP 不注册 SW（见上文「安全上下文限制」）。

## 数据来源与生成

内容**只读**来自桌面端发布包，不修改桌面端课程：

- 学习路径 / 关卡正文 / 可运行代码 / 题集 / 桌面端错题：`apps/desktop-win/bin/Release/.../publish/data/hongji.db`
  （只取 `level.status='approved'` 的 236 关；`retired` 短关不导出；空章 `algo` 不展示）；
- 知识库：`apps/desktop-win/wwwroot/kb/index.json` + `books/`（244 章 Markdown）；
- 课程图：`apps/desktop-win/wwwroot/course/`（77 幅 PNG）。

导出脚本在 `.dsh/mobile-build/`（gitignored，不入库），运行后生成：

```
apps/mobile-web/data/
  meta.json                 版本、计数、桌面端错题
  path.json                 12 章 / 236 关元数据
  levels/<id>.json          每关正文 + 可运行代码
  kb.json                   13 本 / 244 章 + H2 目录
  kb/books/<book>/*.md      知识库 Markdown 原文
  problems.json             60 题题面 + 提示（只读）
  offline-manifest.json     离线预缓存清单（561 文件）
apps/mobile-web/course/     77 幅课程图
apps/mobile-web/icons/      PWA 图标（朱砂印章「红」）
```

生成脚本（本机）：

```cmd
python .dsh\mobile-build\export.py
```

数据一致性校验：`python .dsh\mobile-build\verify-data.py`（8912 项）、渲染器自测：`node .dsh\mobile-build\verify-renderer.cjs`（25 项）。

## 目录结构

```
apps/mobile-web/
├─ index.html               入口（App 外壳、四 Tab、图标 sprite、状态声明）
├─ tokens.css               设计变量（颜色 / 字号 / 间距 / 安全区）
├─ app.css                  移动端样式（390×844，阅读器 / 折叠 / 表格 / 提示框）
├─ app.js                   路由、四个 Tab、阅读器、进度、PWA 注册
├─ markdown.js              Markdown 子集渲染器（对齐桌面 MarkdownLite）
├─ manifest.webmanifest     PWA manifest
├─ sw.js                    Service Worker（外壳 + 全量数据预缓存）
├─ server.mjs               零依赖静态服务器（0.0.0.0，打印局域网地址）
├─ start.cmd                Windows 入口（ASCII + CRLF，调 server.mjs）
├─ data/                    JSON / Markdown / 离线清单（提交）
├─ course/                  77 幅课程图（提交）
├─ icons/                   PWA 图标（提交）
└─ page-settings.json       设计工作台设备设置（390×844）
```

## APK（可选）

同一套资源可由 [`apps/mobile-android-apk`](../mobile-android-apk/README.md) 打包成离线 APK：

- **WebView 壳 + 全部资源内置**，不需要电脑服务器 / HTTPS，飞机模式可读；约 7.1 MB，debug 签名可侧载。
- 壳模式注入 `window.__HJ_SHELL__`：关闭 Service Worker 注册、PWA 安装和「下载离线内容」入口，「我的」页显示「APK 内置离线」；`shell.css` 把 iPhone 的 54/34px 安全区改为 0，状态栏由 Activity 处理。
- 旧版 System WebView：JS 补 `Array#find/findIndex/includes` 与手写 query parser，CSS 为 Grid / flex gap / inset 加 `@supports` 降级；Chrome < 49（不支持 CSS 变量）由 APK 原生层提示更新。
- v0.10.2 修复 Android 11+ 安装失败 -124：`resources.arsc` 必须 Stored 且 4 字节对齐，构建脚本改为原地改反斜杠并由 `tools/check-apk.mjs` 校验。
- 构建（需要 JDK 17 + Android SDK 34）：`cd apps\mobile-android-apk && build.cmd`，产物在 `dist\HongJiInn-Mobile-v0.10.2.apk`。

## 验证记录

- `node --check`：`app.js` / `markdown.js` / `sw.js` / `server.mjs` 全部通过。
- `verify-data.py`：**8912 项通过**（12 章 / 236 关、13 本 / 244 章、60 题、77 图、H2 锚点、离线清单 561 个文件）。
- `verify-renderer.cjs`：**25 项通过**（标题 / 提示框 / 表格 / 嵌套列表 / 图片 / 转义 / 代码块 / 引用 / 链接 / 有序列表）。
- 静态服务器冒烟：`/`、`/manifest.webmanifest`、`/data/*.json`、`/data/kb/...md`、`/course/*.png`、`/sw.js`、
  `/data/offline-manifest.json` 均 200，MIME 正确。
- `start.cmd` 在 4180 端口实测：控制台打印本机与局域网地址，`/` 与离线清单均 200。
- 离线下载与 SW 的真实离线行为需要安全上下文和交互操作；本会话的设计工具无头浏览器在收尾阶段无法启动
  （`spawn EPERM`），因此这一项只做了代码审查与静态服务器验证，**未在真机/无头浏览器里点完下载流程**；
  首次真机验证请按「快速开始」在 `localhost` 或 HTTPS 下打开「我的 › 离线内容」。
- 设计工作台 `check_design`（390×844）：今日 / 学习 / 知识库 / 我的 / 关卡阅读 / 知识库阅读 / 题集 / 题目详情 逐屏测量；
  修完安全区（54 / 34px）、字号阶梯（6 档）、触控区（≥44px）、折叠区隐藏、表格不换行、固定栏避让后，
  除「关卡阅读」中一条**粗体片段被误判为断行**（段落本身 3 行、可正常阅读，检查器只统计直接文本节点）外无问题。
- 未能完成的部分：设计工具的无头浏览器在收尾阶段多次 `Page.navigate timeout` / `spawn EPERM`，在可用轮次里完成了
  四个 Tab 与题集 / 题目详情的测量，读者页另用脱敏静态渲染页逐屏复核；真机 iOS / Android 的安装与断网测试
  需在有 HTTPS 的环境下补做。

## 已知限制

- 只读：不运行代码、不判题；可运行关在手机上只能看正文和示例。
- 局域网 HTTP 下浏览器不提供 Service Worker / PWA 安装（安全上下文限制），阅读与进度正常。
- 全量离线需要在「我的 › 离线内容」手动下载；不下载时只有读过的章节可离线。
- 进度不跨设备同步；桌面端与手机端进度各自独立。
- 知识库首章的 H2 目录来自 Markdown 的 `##` 标题；正文中的 `###` 不进入目录。
- 表格在小屏横向滚动查看（长单元格不换行），这是技术手册表格在手机上的折中。
- APK 壳没有在真机上点开验证（本机无 Android 设备/模拟器），只做了签名、badging、dex、assets 与 zip 路径静态校验；详见 APK README。
