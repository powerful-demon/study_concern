# 红极客栈（HongJi Inn）

一个帮大一学生把「今天学什么」变成「今天跑通了什么」的桌面学习工具。

> 单人自用、不推广。论文分级推送是长期钩子，首版不做。

## 当前状态

| 阶段 | 状态 |
| --- | --- |
| 需求 | **v0.7 · 12 周 MVP 已定稿**（v0.6 冻结版保留） |
| M0 技术验证 | ✅ 完成：掘金可得性 / WinUI 3 判题 / AI 生成关卡（记录在 v0.6 的 11.7） |
| W1 仓库骨架 | ✅ 完成（commit `b473e34`） |
| W2 桌面壳 + 今日页 | ✅ 完成：SQLite + 30 关种子 + 今日页真实数据 |
| W3 学习路径 + 关卡阅读器 | ✅ 完成：30 关分组列表 + 正文/示例/来源折叠（W3 时 2 关演示内容，现由 W7 全部产出） |
| W3.5 界面重做 | ✅ 完成：深夜终端设计系统 + 5 屏原型（`design/hongji-inn/`）+ WinUI 原生落地 |
| W4 实验室接入 | ✅ 完成：WebView2 + 本地 Monaco + 本机运行/降级 + 阅读器→完成闭环（沙箱里 WebView2 受限，详见桌面端 README） |
| W5 判题服务 | ✅ 完成：LB-4 固定容器参数 + 5 s 超时 + 64 KB 截断 + 环境体检；5 道样例题正解 5/5、错解 5/5、0 误判（沙箱 Docker 权限不足，走本机 gcc 显式降级） |
| W6 内容管线 v1 | ✅ 完成：本机工作台（`127.0.0.1:8080/admin`）+ 粘贴抓取 + DeepSeek 生成 + 闸 1 真编译 + 三动作终审；自检 41/41；真实生成 `c.var-02`（4 s、16/16）已终审并进入学习路径 |
| W7–W8 产出 30 关 | ✅ 内容完成：**30/30 关全部 `approved`**（闸 1 16/16 + 人工终审），`smoke approved=30`；下一步 W9–W12（30 题、判题、提示、安装包） |
| W9 题库 30 题 | ✅ 完成：**原创 18 + 改编 12**，150 个用例（52 个边界）、每题 4 级提示、改编题标注原题链接；判题自检 **正解 30/30 · 错解 30/30 · 误判 0**，`smoke problems-page count=30`、`SMOKE PASS` |
| W10 提示 / 专题 / 错题入口 | ✅ 完成：题集按 **13 个专题**分组；题目详情 **4 级提示逐级解锁**；今日页最近错题可点进题目详情；改编题详情显示原题外链；`smoke problem-hints hints=4 revealed=4`、`wrong-list nonempty=1 clickable=1`、`origin=ok`、`SMOKE PASS` |
| W11 安装包 | ✅ 完成：单文件安装器（.NET Framework 4.8 壳，Win10/11 自带）；W14 重打为 v0.7.0（154.7 MB），**最终包见 W17：v0.9.1（189.4 MB，含知识库与阅读型学习路径）**；安装/卸载/首启冒烟全通过，构建脚本 `installer\build-setup.cmd`，14 天验收清单见 `docs/验收清单-14天.md` |
| W12 设置页 / 打磨 | ✅ 完成：「我的」页接通 **Markdown 导出**（概览/关卡/题目/最近提交/14 天使用）、**本地统计开关**（关闭后不写每日统计）、**清空学习进度**（内容保留）、模型配置状态（只显示环境变量是否配置，不保存密钥）；冒烟 `profile-smoke export=ok stats-toggle=True`、`SMOKE PASS`；14 天真实使用验收待按清单执行 |
| W13 Python 轨道 | ✅ 完成：**内置 Python 3.12.10 + pandas 3.1.0 + FastAPI 0.165.0**（安装包随附，干净 Windows 免装 Python）；**Python 章 15 关 + Python 15 题**（75 用例、30 条官方来源、4 级提示），题集/学习路径扩到 **45 题 / 45 关 / 3 章**（W14 再扩到 60/60/4）；判题 `python-selftest total=15 ref=15 wrong=15 misjudged=0`、`python-levels total=15 passed=15`、`SMOKE PASS` |
| W14 JavaScript 轨道 | ✅ 完成：**内置 Node.js v26.11.1**（安装包随附，干净 Windows 免装 Node）；**JavaScript 章 15 关 + JavaScript 15 题**（75 用例、30 条 MDN/Node 官方来源、4 级提示），题集/学习路径扩到 **60 题 / 60 关 / 4 章**；判题 `js-selftest total=15 ref=15 wrong=15 misjudged=0 mode=node`、`node-levels total=15 passed=15`、`problems-page count=60 c=30 py=15 js=15`、`SMOKE PASS`（W15 已把学习路径重建为 3 章 60 关长课，见下行） |
| W15 v0.8 课程重建 | ✅ 完成：学习路径重建为 **3 章 / 60 关长课**（C / Python / JavaScript 各 20 关，正文 **53.4 万字**；每关含导读、可运行动手实验、2 条官方来源、1 幅漫画，17 关另有概念图解，共 **77 幅原创 PNG**）；旧 60 短关标记 `retired`（不删、进度保留）；阅读器新增表格 / 提示框 / 图片 / 有序与嵌套列表；内置 **Python 第三方库**（requests / SQLAlchemy / Flask / pytest / bs4 / rich）与 **Node 第三方库**（express / lodash / zod / react / vue / typescript）；安装包 **v0.8.0（186.5 MB，SHA256 `F5D5750C…`）**，干净首启 60 关长课 / 60 题 / 300 用例 / 240 提示 / 0 进度，装后冒烟 `course-levels 60/60`、`course-page images=2/2`、`SMOKE PASS`；详见 [v0.8 课程重建](docs/v0.8-课程重建.md) |
| W16 知识库 | ✅ 完成：应用内新增「知识库」页，导入 fstudy 的 **12 本技术手册 + 1 本《红极客栈实战》**，共 **13 本 / 244 章 / 2.79 MB**；左侧书目与章节、右侧正文的 **H2 小节均为可折叠大标题**（第一本书/第一小节默认展开，内容按需渲染）；第 13 本是新写的 8 章项目实战（课程、安装包、判题、迁移、排错、验收）；随安装包离线分发，冒烟 `books=13 chapters=244 collapsed=True`、`SMOKE PASS`；安装包 **v0.9.0（187.9 MB，SHA256 `80A65A88…`）**；详见 [知识库](docs/知识库.md) |
| W17 学习路径扩展 | ✅ 完成：fstudy 其余 9 个方向接入学习路径——HTML / Node.js / React / Vue / Next.js / FastAPI / Docker / Linux / Flutter 各一章，共 **176 关阅读型关卡**；学习页从 **3 章 / 60 关** 扩到 **12 章 / 236 关**（60 关可运行 + 176 关阅读），阅读关读完点「标记已读」完成；`SeedContent.Version=7`，迁移日志 `阅读章节 9 / 阅读关 176`；冒烟 `learn-page 12章/236关`、`reading-level mode=reading`、`SMOKE PASS`；详见 [学习路径扩展](docs/学习路径-v0.9.md) |
| W18 手机客户端 | ✅ 完成：新增 **离线优先的手机端** `apps/mobile-web/`（原生 HTML/CSS/JS，无构建步骤、零依赖、不部署公网）：今日 / 学习 / 知识库 / 我的 四 Tab，12 章 236 关 + 13 本 244 章 + 60 题只读；沿用深夜终端设计，390×844，阅读器支持表格 / 提示框 / 图片；进度存 localStorage；PWA manifest + SW 按需缓存，「我的 › 离线内容」可一键下载 **561 个文件 / 约 10.8 MB**；`start.cmd` 起本机静态服务器并打印手机局域网地址；数据校验 8912 项、渲染器自测 25 项通过；另交付 **APK（WebView 壳，7.1 MB，debug 签名，无需服务器 / HTTPS）**，源码与无 Gradle 构建脚本见 [`apps/mobile-android-apk/`](apps/mobile-android-apk/README.md)；不做判题（手机无运行时），详见 [手机客户端](docs/手机客户端.md) |
| W19 v0.11 试用反馈迭代 | ✅ 完成：按 7 天试用反馈改四件事——**① 章节导读 + 本关关键词 + 代码逐行说明**（12 章手写导读、约 200 词词表、阅读器代码块可展开逐行讲解）；**② 实验室语言菜单**（C / Python / JavaScript，显示真实运行时；C 的 Docker 镜像不可用时明确写出原因并走本机 gcc）；**③ 176 个阅读关补导读 + 528 道自测**（答对 2/3 才可标记已读，和知识库原文区分）；**④ 题库统一为算法 35 / 解法 25**，50 道通用题补齐三语言变体共 **160 个变体**（起手代码 / 4 级提示 / 判题运行时随语言切换）；100 个新增变体全量复验 100/100 PASS，旧库迁移保留 60 个 retired 关，冒烟 `SMOKE PASS`；详见 [v0.11 试用反馈迭代](docs/v0.11-试用反馈迭代.md) |
| W20 v0.12 知识库同步 + 4 条新学习路径 + 极简白主题 | ✅ 完成：**① 知识库同步 fstudy 16 本手册 + 《红极客栈实战》= 17 本 / 324 章 / 3.88 MB**（新增 Python 爬虫 / C++ / 算法 / C 语言算法 4 本共 80 章，原 12 本逐文件无变化）；**② 新增 4 条阅读型学习路径**（`v9.cpp` / `v9.spider` / `v9.algo` / `v9.algo-c`，各 20 关共 80 关），按前面同样口径补齐章节导读（16 篇）、本关导读 + 3 道自测（256 篇 / 768 题）、关键词词表（新增 4 类 83 词）、C++ 逐行说明与迁移（`SeedContent.Version=9`），学习路径共 **16 章 / 316 关**；**③ 前端改极简白主题**（对齐 fstudy `tokens.css`：`#FAFAF9` 底 / `#FFFFFF` 卡片 / `#E4E4E7` 细线 / `#18181B` 正文 / `#2563EB` 蓝 accent；标题栏、导航、代码块、实验室 Monaco 全部浅色化）；旧 v0.11.3 库副本迁移进度 27 行与统计 8 行原样保留；冒烟 `SMOKE PASS`；产物 `HongJiInn-Setup-v0.12.0.exe`（191.2 MB，SHA256 `623A71CD…`）与 `HongJiInn-Portable-v0.12.0.zip`（194.1 MB，SHA256 `C22E8E4D…`）；详见 [v0.12 知识库同步与极简白](docs/v0.12-知识库同步与极简白.md) |

## 文档

| 文档 | 说明 |
| --- | --- |
| [需求文档 v0.7](docs/需求文档-v0.7.md) | **历史需求**：12 周、3 模块、30 关 30 题（W13 / W14 扩到 60 关 60 题；W15 起学习路径改为 3 章 60 关长课，原「正文 ≤600 字」只适用于旧短关，规格差异见 v0.8 文档） |
| [需求文档 v0.6](docs/需求文档-v0.6.md) | 冻结版全量需求（104 条），v0.7 未提到的按它执行 |
| [产品分析](docs/产品分析-理想与可行性.md) | 工期重估、三种失败模式、12 周切片依据 |
| [领域模型](docs/领域模型.md) | SQLite 表结构、状态机、与 v0.6 的差异 |
| [M0 实测记录](docs/需求文档-v0.6.md) | 见 v0.6 第 11.7 节（5 条） |
| [14 天验收清单](docs/验收清单-14天.md) | v0.8 验收：安装、长课阅读、内置库、每日使用记录、每周检查点、已知边界 |
| [v0.8 课程重建](docs/v0.8-课程重建.md) | **当前课程口径**：60 长课清单、77 幅图、内置第三方库、v0.7 规格差异、安装包验收证据 |
| [知识库](docs/知识库.md) | **v0.12**：17 本 / 324 章（fstudy 16 本 + 红极客栈实战）、书目/章节/小节折叠、数据格式、扩写与打包方法 |
| [学习路径扩展](docs/学习路径-v0.9.md) | **v0.12**：16 章 / 316 关（60 可运行 + 256 阅读，新增 4 方向 80 关）、阅读型关卡与迁移 |
| [v0.12 知识库同步与极简白](docs/v0.12-知识库同步与极简白.md) | **当前口径（v0.12）**：知识库同步、4 条新学习路径（导读/自测/关键词/逐行说明/迁移）、极简白主题 token、产物与验收 |
| [手机客户端](docs/手机客户端.md) | **v0.10 阶段**：离线 PWA 的形态取舍、四 Tab、数据管线、PWA/离线、APK 壳、验证记录与已知限制 |
| [v0.11 试用反馈迭代](docs/v0.11-试用反馈迭代.md) | **当前口径（v0.11）**：四条反馈的改法、章节导读 / 关键词 / 逐行说明、实验室语言切换、阅读自测、题库算法/解法与三语言变体、验收与已知边界 |
| [手机 APK 壳](apps/mobile-android-apk/README.md) | WebView 壳 + 内置 PWA 资源的无 Gradle 构建、签名、安装与更新说明 |
| [Python 轨道 15 关 15 题](docs/Python-15关15题.md) | **历史**（W13 短关）：v0.8 已重建为 20 关长课 |
| [JavaScript 轨道 15 关 15 题](docs/JavaScript-15关15题.md) | **历史**（W14 短关）：v0.8 已重建为 20 关长课 |

## 目录结构

```
study_concer/
├─ apps/
│  ├─ desktop-win/          WinUI 3 桌面端（W11：今日/学习/实验室/题集/判题结果/我的 + installer 安装包）
│  ├─ mobile-web/           手机端离线 PWA（W18：今日/学习/知识库/我的 + start.cmd 静态服务器）
│  ├─ mobile-android-apk/   手机 APK 壳（W18：WebView + 内置 resources，无 Gradle 构建）
│  └─ mobile-android/       v2 原生客户端才启用，先占位
├─ design/
│  └─ hongji-inn/           设计原型（HTML 5 屏 + 设计规范，不是运行时代码）
├─ services/
│  ├─ api/                  v2 才启用，先占位（首版无服务端）
│  └─ admin/                W6 本机内容工作台（Node + SQLite，127.0.0.1:8080/admin）
├─ packages/
│  ├─ contracts/            关卡/题目 JSON Schema
│  ├─ content/              内容管线（原型在 m0/a3-llm-level）
│  └─ judge/                判题参数、镜像、语言配置
├─ infra/                   compose 占位与端口约定
├─ docs/                    需求、分析、领域模型
├─ m0/                      M0 技术验证的可运行原型（A1 采集 / A2 WinUI / A3 生成）
└─ .tools/                  .NET SDK + 离线 NuGet 源（gitignore，不入库）
```

> 知识库书稿在 `apps/desktop-win/wwwroot/kb/`（17 本 / 324 章，随程序发布）；生成脚本在 `.dsh/kb-build/`（gitignored）。手机端导出脚本在 `.dsh/mobile-build/`（gitignored），产物提交在 `apps/mobile-web/data/`、`course/`、`icons/`。

## 快速开始

```cmd
cd apps\desktop-win
installer\build-python-runtime.cmd  :: 首次构建前组装内置 Python（约 186.3 MB，gitignored）
installer\build-node-runtime.cmd    :: 首次构建前组装内置 Node.js（约 100.3 MB，gitignored）
installer\build-node-libs.cmd       :: 首次构建前安装 Node 第三方库（约 56.6 MB，npm ci，gitignored）
build.cmd        :: 首次约 1–2 分钟（自包含发布 + 复制 python\ / node\ / node_modules\）
run.cmd          :: 启动
```

安装包（W20，v0.12.0，self-contained 单文件，Win10/11 自带 .NET Framework；内置 17 本知识库、Python + 常用第三方库、Node.js + express/vue/react 等，首启内容含 316 关 / 60 题 / 768 道阅读自测 / 160 个语言变体；另附免安装绿色版 zip）：

```cmd
:: 构建（需要 .tools 里的 .NET SDK + Node 22.5+）
apps\desktop-win\installer\build-setup.cmd
:: → apps\desktop-win\installer\dist\HongJiInn-Setup-v0.12.0.exe
:: 双击安装到 %LOCALAPPDATA%\HongJiInn\app，首启写入 316 关 / 60 题内容库（含内置运行时与 17 本知识库）
:: 191.2 MB（200,504,832 字节），SHA256 623A71CDA0A6FE5F58A65737889F212B7302A01E11F27C7196FEDB85B5AEE7B3
:: 免安装版：installer\dist\HongJiInn-Portable-v0.12.0.zip（194.1 MB / 203,503,952 字节，SHA256 C22E8E4D…；解压后双击「启动红极客栈.cmd」）
```

手机端（W18，离线 PWA，零额外依赖，不部署公网）：

```cmd
cd apps\mobile-web
start.cmd        :: 本机 http://localhost:4173，同时打印手机可用的局域网地址
:: 手机连同一 Wi-Fi 打开局域网地址；进度存手机浏览器 localStorage
```

手机 APK（可选；需要 JDK 17 + Android SDK platform 34 / build-tools 34，放在 `.tools/android-build`）：

```cmd
cd apps\mobile-android-apk
build.cmd        :: 产物 dist\HongJiInn-Mobile-v0.10.2.apk，随安装包离线读取
```

内容工作台（W6，开发用，需要 Node.js 22.5+）：
```cmd
services\admin\start.cmd
:: 浏览器打开 http://127.0.0.1:8080/admin
:: 真实生成前设置 DEEPSEEK_API_KEY；自检：node services\admin\selftest.mjs
```

M0 的三个原型：

```cmd
m0\a2-winui-demo\selftest.cmd      :: WinUI 3 + Monaco + Docker 判题（需管理员，Docker 管道权限）
m0\a3-llm-level\                   :: AI 生成 1 关（需 DEEPSEEK_API_KEY）
m0\a1-juejin-collector\README.md   :: 掘金可得性结论与脚本
```

## 技术选择与原因

| 选择 | 为什么 |
| --- | --- |
| WinUI 3 + .NET 8 + Windows App SDK **1.6** | 1.7 要 .NET 9，与 D7 冲突（A2 实测） |
| 深夜终端界面（自定义标题栏 + 窄导航） | 近黑底 + 朱砂红唯一强调 + 等宽数字；设计原型在 `design/hongji-inn/` |
| self-contained 发布 | 目标机器可能没装 .NET 运行时（A2 实测 181 MB） |
| WebView2 + Monaco（本地打包） | 复杂界面放 Web，原生只做壳；CDN 不可达。受限环境 WebView2 起不来时显式降级本机编辑器 |
| 本机 Docker 判题 | 真隔离；参数固定，点击到输出 377 ms（A2） |
| 本机 gcc 降级 | Docker 管道/镜像不可用时明确提示后本机直跑（W4 实测 694 ms，输出与期望一致） |
| 内置 Python 3.12 + 数据分析/Web/测试常用包 | Python 例题与题目要真跑第三方包（pandas / FastAPI / requests / SQLAlchemy / Flask / pytest / bs4 / rich）；Linux 判题镜像加载不了 Windows cp312 扩展，随包带私有解释器（W13 / W15） |
| 内置 Node.js 26 + 自包含 node.exe + 第三方库 | JavaScript 例题与题目要真跑（express / lodash / zod / react / vue / typescript）；node.exe 单文件自包含，node_modules 随包带，比每次拉容器快一个量级（W14 / W15） |
| 长课 + 自写 Markdown 渲染 | 60 关长课 3k–22k 字，需要表格 / 提示框 / 图片 / 嵌套列表；`MarkdownLite` 自己渲染，PNG 本地打包，不联网（W15） |
| 章节导读 + 关键词词表（v0.11） | 导读写的是「读法」，自动摘要只会同义反复；12 章手写。关键词用约 200 词的词表在正文/代码里匹配，英文按单词边界，避免 `for` 命中 `format` |
| 题库语言变体（v0.11） | `problem_variant(problem_id, lang, starter/reference/wrong, hints_json)`：同一道题一套题面与用例，起手代码、4 级提示、判题运行时随语言切换；100 个新增变体先跑内容脚本 5/5 用例校验，再入库 |
| SQLite | 首版无服务端，避免过早引入 Postgres |
| 内容工作台：Node 自带 `node:sqlite` | 本机 Web 工作台不占桌面端工期；不用 `npm install`，只绑 127.0.0.1 |
| DeepSeek（OpenAI 兼容） | 4.7 秒生成 1 关草稿（A3）；W6 工作台已接入，无 key 时明确拒绝生成 |

## 硬约束（改代码前先看）

1. **本地服务只绑 `127.0.0.1`**：compose 写 `"127.0.0.1:8080:8080"`，禁止 `"8080:8080"`；
2. **判题容器参数固定**：`--network none`、`--user`、`--read-only`、`--memory 256m`（Java 512m）、`--cpus 1`、`--pids-limit 64`、5 s 超时、64 KB 截断；
3. **终审不可绕过**：无跳过、无批量通过、无后门；直接调发布接口必须 403；
4. **代码必须真跑**：AI 生成的示例代码要 gcc 编译 + 运行 + 输出比对（A3 实测字段检查会漏编译错误）；
5. **不删内容**：过期关卡/题目加 `retired` 与横幅，不物理删除。

## 下一步（最终验收）

- **v0.11 已落地的四件事先按 [v0.11 试用反馈迭代](docs/v0.11-试用反馈迭代.md) 复查**：章节导读 / 关键词 / 逐行说明、实验室语言切换、阅读自测、题库统一与三语言变体；桌面冒烟已覆盖 `reading-quiz`、`chapter-guide`、`problem-multilang`、`lab-lang-switch`、`variant-selftest`
- **v0.11 未做 / 待验**：手机端数据仍是 v0.10 导出（缺 `lead_md` / `level_quiz` / `problem.kind` / `problem_variant`）；安装包已重打为 **v0.11.3（189.8 MB）**，并附免安装绿色版；v0.11.0 的「双击一闪就关」、v0.11.1/v0.11.2 的安装目录访问被拒绝、v0.11.3 的实验室 C 运行在 Docker 守护进程未启动时未降级本机 gcc 均已修（见 [v0.11 文档](docs/v0.11-试用反馈迭代.md) 第六节）。Docker gcc:13 仍需本机 Docker，不可用时走本机 gcc 并在实验室写清原因
- 按 [14 天验收清单](docs/验收清单-14天.md) 在正常桌面做真实使用验收：Day 0 安装、每天 ≥1 小时记录、Day 7 / Day 14 检查点；重点验证干净 Windows 双击安装、长课阅读（表格 / 提示框 / 漫画 / 图解）、Monaco、Docker、SmartScreen、内置 Python（pandas / FastAPI / requests / SQLAlchemy / Flask / pytest / bs4 / rich）与内置 Node.js（express / lodash / zod / react / vue / typescript）在关卡与题目里真跑
- 已知性能数字（v0.8）：开发冒烟 60 关长课实验 `course-levels` 约 19 s，安装后约 21 s；C 30 题自检约 44 s；Python 15 题自检开发库约 45 s、安装后冷缓存约 139 s；JavaScript 15 题自检约 18 s；Python 关卡示例开发库约 7 s、安装后约 22 s；Node 关卡示例约 3 s（均属冒烟成本，不在用户路径上）
- v0.8 课程：[docs/v0.8-课程重建.md](docs/v0.8-课程重建.md)；3 章 60 关长课（`v8.c.01`–`v8.js.20`）、正文 53.4 万字、77 幅原创 PNG、旧 60 短关退役保留；内置库与迁移细节见该文档
- W13 / W14 的 [Python 15 关](docs/Python-15关15题.md) / [JavaScript 15 关](docs/JavaScript-15关15题.md) 文档为**历史**：对应关卡已 `retired`，当前学习路径以 v0.8 长课为准
- W12 设置页：导出写到 `%LOCALAPPDATA%\HongJiInn\export\hongji-*.md`；清空进度只删 `progress_*` / `submission` / `daily_usage`，60 关长课与 60 题内容保留；统计开关存 `setting.stats_enabled`
- 手机端（v0.10 阶段）：`apps/mobile-web/`，`start.cmd` 起本机静态服务器；12 章 236 关 + 13 本 244 章 + 60 题只读，进度存 localStorage；PWA 安装与离线缓存在 `localhost` / HTTPS 生效，局域网 HTTP 下可阅读但浏览器不注册 SW；另可 `apps/mobile-android-apk/build.cmd` 打包成 7.4 MB 的 WebView APK（v0.10.2，debug 签名，侧载即用，无需服务器/HTTPS；同一签名 + versionCode 递增可覆盖升级并保留进度；已修复 Android 11+ 的 `resources.arsc` -124 安装失败，并为旧版 System WebView 做 JS/CSS/原生三层兼容硬化，页面仍要求 Chrome 49+）；详见 [手机客户端](docs/手机客户端.md)
- v0.9.1 安装包产物：`apps\desktop-win\installer\dist\HongJiInn-Setup-v0.9.1.exe`（189.4 MB / 198,642,176 字节，SHA256 `9F7E481E…`，gitignored，`installer\build-setup.cmd` 可复现；首启库 12 章 236 关 / 60 题 / 300 用例 / 240 提示 / 0 进度 + 知识库 13 本 / 244 章；装后冒烟 `SMOKE PASS`）

## W9 题库（30 题）明细

- **原创 18**：基础 5（`sum-1-to-n`、`max-of-three`、`count-vowels`、`reverse-array`、`is-prime`）+ C 进阶 8（闰年、字符统计、指针交换、严格第二大、数组右移、回文串、GCD/LCM、斐波那契取模）+ 算法 5（哈希计数、约瑟夫环、后缀表达式、合并区间、链表中间节点）
- **改编 12**（v0.6 6.3 前 12 题，题面/用例全部自写，PB-2）：两数之和、盛最多水的容器、移动零、三数之和计数、反转链表、合并两个有序链表、环形链表、删除倒数第 N 个节点、有效括号、最长公共前缀、快速排序、二分查找；每题标注「改编自 LeetCode #n」+ 原题外链（PB-3）
- 每题 5 个用例（至少 1 个边界）、4 级提示、参考正解与至少 1 份错解；错解都能编译，但会被至少一个用例拦下
- W13 追加 Python 15 题、W14 追加 JavaScript 15 题，题库现共 **60 题**（原创 48 + 改编 12）；校验：`node services/admin/selftest.mjs` 仍 41/41；桌面冒烟 `judge-selftest total=30 ref=30 wrong=30 misjudged=0`、`problems-page count=60 original=48 adapted=12 c=30 py=15 js=15`、`SMOKE PASS`（Python 15 题见 [Python 轨道](docs/Python-15关15题.md)，JavaScript 15 题见 [JavaScript 轨道](docs/JavaScript-15关15题.md)）
