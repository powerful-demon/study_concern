# apps/desktop-win · 红极客栈 Windows 桌面端

当前版本 v0.13.1（Docker 判题脚本修复，并在安装态实测 WebView2 实验室；内容基线同 W20 v0.12.1）：今日 / 学习 / 章节导读 / 阅读器 / 知识库 / 实验室 / 题集 / 判题结果 / 我的页面可用；
判题服务（W5）与内容工作台入口（W6）已接入；approved 关卡进入学习路径；
**学习路径 16 章 316 关**：C / Python / JavaScript 60 关可运行长课 + fstudy 13 个方向 256 关阅读课（新增 C++ / Python 爬虫 / 算法 / C 语言算法 4 章 80 关）；旧 60 短关 `retired` 保留、进度不动；
**v0.11 试用反馈迭代**：每章有手写导读（目标 / 关键词 / 代码骨架 / 读法 / 误区），每关有本关关键词与代码逐行说明；256 个阅读关各配 3 道自测（共 768 题，答对 2/3 才能标记已读）；实验室可切 C / Python / JavaScript；
**知识库**：17 本手册 / 324 章（fstudy 16 本 + 《红极客栈实战》8 章；新增 Python 爬虫 / C++ / 算法 / C 语言算法 4 本 80 章），左侧书目/章节与右侧 H2 小节均可折叠，内容随包离线；
题集 **60 题（算法 35 + 解法 25）**，50 道通用题补齐 **C / Python / JavaScript 三种变体（共 160 个变体）**，按 16 个专题分组；题目详情 4 级提示按当前语言切换，今日页错题可点进题目详情；
**安装包**（`installer/dist/HongJiInn-Setup-v0.13.1.exe`，191.2 MB；另附 `HongJiInn-Portable-v0.13.1.zip` 免安装绿色版，194.1 MB）内置 **Python 3.12 + requests/SQLAlchemy/Flask/pytest/bs4/rich 等**与 **Node.js 26 + express/lodash/zod/react/vue/typescript**，可静默安装、写入首启内容库、卸载保留数据；首启库含 316 关 / 60 题 / 768 自测 / 160 变体；
**v0.12 极简白主题**：对齐 fstudy `tokens.css`（`#FAFAF9` 底 / `#FFFFFF` 卡片 / `#E4E4E7` 细线 / `#18181B` 正文 / `#2563EB` 蓝 accent），`App.xaml` 切 `RequestedTheme=Light`，标题栏/导航/代码块/实验室 Monaco（`hongji-light`）全部浅色化；
「我的」页接通 Markdown 导出、本地统计开关、清空学习进度（内容保留）与模型配置状态。
Docker / WebView2 不可用时仍显式降级，界面写明原因；Docker gcc:13 不可用时实验室菜单直接列原因并切到本机 gcc（v0.11.3 修复：体检判定 Docker 不可用时实验室 C 运行直接走本机 gcc，不再把 `docker run` 的 `failed to connect to the docker API` 当运行结果返回；`smoke.cmd` 新增 `smoke lab-c-run` 探针）。

## 技术栈（依据 v0.7 与 M0 实测）

| 项 | 选择 | 原因 |
| --- | --- | --- |
| UI | WinUI 3 + .NET 8 + Windows App SDK **1.6** | 1.7 要求 .NET 9，与需求 D7 冲突（A2 实测） |
| 入口 | 自定义 `Program.Main` | 在 XAML 初始化前写日志，启动崩溃可定位（A2 踩坑） |
| 发布 | self-contained | 目标机器可能没装 .NET 运行时（A2 实测） |
| 复杂界面 | 后续用 WebView2 + Monaco（本地打包） | A2 已验证；CDN 不可达，必须本地 |

## 构建

首次构建前先组装内置运行时与 Node 第三方库（约 186.3 MB + 100.3 MB + 56.6 MB，只做一次）：

```cmd
installer\build-python-runtime.cmd
installer\build-node-runtime.cmd
installer\build-node-libs.cmd
```

然后双击 `build.cmd`，或在命令行：

```cmd
build.cmd
```

`build.cmd` 会把 `installer\python-runtime` 复制到 `publish\python`、`installer\node-runtime` 复制到 `publish\node`、`installer\node-libs\node_modules` 复制到 `publish\node\node_modules`；工具链在仓库根 `.tools\`（.NET SDK + 离线 NuGet 源），已 gitignore，不入库。

## 运行

- `build.cmd` 之后双击 `run.cmd`
- 或直接跑 `bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\HongJiInn.Desktop.exe`

## 日志

- 启动日志：`%LOCALAPPDATA%\HongJiInn\logs\startup.log`
- 运行日志：`%LOCALAPPDATA%\HongJiInn\logs\run.log`

写不进去时回退到程序目录 `out\`。

## W1 完成标准

- [x] `dotnet publish` 通过
- [x] 五个导航项能切换页面（`smoke.cmd` 实测 `SMOKE PASS`）
- [x] W2：接入 SQLite、今日页真实数据
- [x] W3：30 关学习路径 + 关卡阅读器（正文 / 可运行示例 / 来源折叠区）
- [x] W3.5：深夜终端界面（自定义标题栏 + 窄导航 + 5 页重排）
- [x] W4：实验室（Monaco 本地打包 + 运行 + 本机降级）、阅读器→完成闭环
- [x] W5：判题服务（容器参数 / 超时 / 截断 / 环境体检）、题集与结果页、5 道样例题 0 误判
- [x] W6：approved 关卡客户端可见（`status IN ('approved','published')`）、内容工作台入口、`HONGJI_DB_PATH` 测试覆盖

## W2：SQLite 与今日页

- 数据库：`%LOCALAPPDATA%\HongJiInn\hongji.db`（沙箱里写不进时回退到程序目录 `data\`）
- 表结构见 `docs/领域模型.md`；`Data/Database.cs` 负责建表 + 开发种子
- 种子：2 章（C / 算法）+ 30 关（15 + 15），状态 `published`，正文为占位（W3 替换）
- 今日页读三样真实数据：今日推荐（按章/关卡顺序取第一关未完成）、连续学习天数、最近错题
- 冒烟测试现在会等 800 ms，确保 `TodayPage.Loaded` 真正跑过数据层

> 连续天数当前为 0 是正常的：要等 W3/W9 产生「完成关卡 / 做题」记录才会累计。
> 最近错题为空也是正常的：W9 接入判题后才会有 `submission`。

## W3：学习路径与关卡阅读器

- 数据层（`Data/Database.cs`）新增：按章取已发布关卡（带 `progress_level` 状态）、关卡详情、来源列表、`MarkLevelReading`
- 学习页：2 章 / 30 关分组列表；状态 ✓ 已完成 / ◐ 进行中 / ○ 未开始；点行进入阅读器
- 阅读器（`Views/LevelPage.xaml`）：正文、可运行示例（语言标记 + 复制）、期望输出、底部「参考 N 个来源」折叠区
- 打开阅读器即写 `progress_level.status='reading'`；`done` 留到 W4 跑通示例才写（PT-8：读完正文 + 跑通示例）
- 正文 Markdown 用自写的 `Views/MarkdownLite.cs`（标题/段落/列表/引用/粗体/行内代码/围栏代码/链接），不引第三方包
- 来源为 0 时折叠区给出解释文案，不显示空白（PT-7）；`c.var-01` 有 2 条 cppreference 来源用于验证 N>0 的展示
- 今日页「开始学习」现在可点，直接进今日推荐那一关

**内容现状（重要）**：30 关全部是**真内容，0 个开发占位，且全部为 `approved`**。30 关均经 W6 内容工作台真实生成、闸 1 16/16、人工终审 `approved`（`c.var-01`、`algo.complexity-01` 已在 W7 收尾时补终审）。

**种子内容迁移**：`setting.seed_content_version` 记录内容版本（当前 2）。老库（W2 建的）启动时自动刷新正文/示例/来源，不需要删库；进度数据不受影响。

**冒烟测试新增两项**（`smoke.cmd` 会断言 `SMOKE PASS`，失败返回非 0）：
1. `smoke learn-page 2章/30关 完成=…` —— 验证学习页真的从 SQLite 读出了 30 关；
2. `smoke level-reader id=c.var-01 正文=309字 代码=245字 来源=2 进度=reading` —— 验证阅读器正文/示例/来源区真的加载了。

## W3.5：深夜终端界面

- 设计原型在仓库根 `design/hongji-inn/`：5 屏 HTML（今日/学习/阅读器/实验室/题集）+ `design-system.html`；只用于对照，不是运行时代码
- WinUI 落地：`Styles/Theme.xaml`（颜色/字号/间距/按钮模板）+ 自定义标题栏（`ExtendsContentIntoTitleBar` + `SetTitleBar`）+ 56 px 窄导航 + 24 px 状态栏
- 五个页面按原型重排：今日仪表盘、学习目录、阅读器双栏、实验室左右工作台、题集/我的占位也统一到深色
- 字体：界面用系统字；代码/数字用 Consolas。原型里的 JetBrains Mono 因网络限制没能下载 TTF，暂不打包（设计稿仍是 JetBrains）
- 按钮是自定义 ControlTemplate（`FlatButtonStyle` + 派生），悬停用白色叠层，主/次/静默只换底色

## W4：实验室（Monaco + 运行）

- `wwwroot/lab.html` + `wwwroot/monaco-editor/min`（13.4 MB，本地打包，不走 CDN），csproj 里 `Content Include="wwwroot\**"` 随发布复制
- `Views/LabPage.xaml`：左侧题目/期望输出、顶部工具条、中间 WebView2；消息走 `CoreWebView2.WebMessageReceived` / `PostWebMessageAsJson`，Ctrl+Enter 运行
- 运行：优先本机 Docker（`--network none --user --read-only --memory 256m --cpus 1 --pids-limit 64`、10 s 启动超时）；Docker 权限/镜像/守护进程不可用时**明确提示后降级本机 gcc**（LB-5，不静默），程序运行 5 s 超时、输出截断 64 KB
- 阅读器「运行」带着 levelId 进实验室；输出与 `runnable.expected_output` 一致 → `MarkLevelDone` + `daily_usage.levels_done +1`，回阅读器即「已完成」（PT-8 闭环）
- 实测（受限环境）：本机 gcc 编译 + 运行 694 ms，输出与期望一致，`c.var-01` 自动完成；Docker 因管道权限不可用（需 `docker-users` 或提权）
- **WebView2 在本次 DSH 沙箱里起不来**：`CoreWebView2Initialized` 报 `0x8000FFFF`，进程是 Low Mandatory Level；用同一沙箱重跑 A2 原始 demo 复现同样错误（A2 当年是在 High Mandatory Level 下通过的）。因此实验室做了**显式降级**：起不来就切本机编辑器并在界面上写明原因，Monaco 路径需在正常桌面（双击 `run.cmd`）验证
- 种子内容升到 v3（缩短占位正文首段，今日页推荐占位关时不至于显示一大段技术说明）

**冒烟测试新增**：`smoke lab-web level=… 编辑器=web|native …`。WebView2 或本机编辑器任一可用即通过；日志会写清用的是哪条链路。

## W5：判题服务（题集 / 结果页 / 环境体检）

- 判题核心 `Judge/JudgeService.cs`，参数按 LB-4 固定：
  `--network none --user 65534:65534 --read-only --memory 256m --cpus 1 --pids-limit 64`；
  单用例 5 s 超时、stdout / stderr 各截断 64 KB。
- Docker 路径：**一个容器**里编译一次，再按用例顺序 `timeout 5s` 跑（避免每个用例重启容器），宿主读回 `compile.code`、每个用例的 `out/err/code/ms`；`--read-only` 下把 `TMPDIR` 指到可写的 `/work`。
- Docker 不可用（守护进程 / docker-users 权限 / 镜像未拉 / 容器内写挂载失败 / 缺 timeout）→ 结果 `Note` 明说原因，再降级本机 gcc（LB-5，不静默）。
- 本机降级与实验室共用 `Judge/ProcessRunner.cs`（同一 `RunResult`、同一 5 s / 64 KB 规则），不会出现「实验室能跑、判题另有一套」。
- 环境体检 `Judge/JudgeEnvironment.cs`：Docker CLI、`docker info` 守护进程、`whoami /groups` 里的 `docker-users`、`gcc:13` 镜像、本机 gcc 逐项检查；启动后异步写状态栏，「我的」页有卡片和「重新检测」。
- 5 道样例题 `Data/SeedProblems.cs`（W9 起为 30 题题库的数据源）：自写题面、每题 5 个用例（含至少 1 个边界）、4 级提示、参考正解/错解。随库迁移写入 `problem` / `problem_test` / `problem_hint`（`setting.seed_problem_version`），已有库不删，Submission/Progress 不受影响。
- 页面链路：题集列表（真实数据）→ 题目详情（题面 / 输入输出格式 / 样例 / 来源）→ 实验室题目模式（复用 `LabPage` 消息桥，按钮变「判题」）→ 判题结果页（通过/失败、首个失败用例、期望 vs 实际、耗时、运行环境、用例明细；「再试一次」带原代码回实验室）。
- 判题后写 `submission` + `progress_problem`，首次通过 `daily_usage.problems_done+1`；今日页「最近错题」从 W5 起会有数据。
- 自检 `Judge/JudgeSelfTest.cs`（冒烟自动跑）：5 道题的正解全过、5 份错解全拦下、编译错误识别、5 s 超时、64 KB 截断，最后汇总「误判 0」。
- 实测（本沙箱）：单次判题 5 个用例约 0.5–0.7 s；自检 12 s（含 5 s 超时用例）；Docker 命名管道 `permission denied`，环境体检显示「Docker 权限不足 · 本机 gcc」。
- **Docker 路径**：v0.12.1 及更早版本未验证真实容器；**v0.13.1 已在本机 Docker Desktop / `gcc:13` 上完成真实判题回归**，见文末 v0.13.1 节。其他机器仍需 Docker 正常运行、已 `docker pull gcc:13`、账户在 `docker-users` 组（改组后重新登录）；Docker 不满足时会明确说明原因并降级本机 gcc。

**冒烟新增**：`smoke problems-page`、`smoke judge-env`、`smoke judge-selftest`、`smoke problem-page`、`smoke lab-judge`、`smoke judge-result passed/failed`；`smoke.cmd` 除 `SMOKE PASS` 外还会 `findstr` 断言这些判题日志存在。

## W6：内容工作台衔接（approved 可见）

- 客户端读取规则改为 `level.status IN ('approved','published')`：W6 工作台通过终审的关卡不用等 `published` 就能进学习路径（v0.7 §8：30 关以 `approved` 交付且客户端可见）。涉及 `GetTodayLevel` / `GetChaptersWithLevels` / `GetLevelDetail` / `GetAdjacentLevelIds`。
- `MigrateContent` 遇到 `status='approved'` 的关卡会跳过，种子内容升级不会把人工终审过的正文覆盖回占位；日志写「跳过已终审 N」。
- 数据库新增 `content_draft` 表（与 `services/admin` 共用同一 SQLite），工作台写草稿/闸 1 结果；桌面端只读取统计，不写入。
- 「我的」页新增「内容工作台（W6 · 开发用）」：显示 `127.0.0.1:8080/admin`、启动命令、草稿/已通过/已退回/已终审关卡计数，可打开浏览器或复制 `services\admin\start.cmd`。
- `HONGJI_DB_PATH` 环境变量可覆盖数据库路径（与工作台共用），用于：
  - W6 自检把正式库复制到 `.dsh/w6-selftest/hongji.db`，通过工作台审批一关；
  - 用 `set HONGJI_DB_PATH=...\hongji.db` 跑 `smoke.cmd`，验证 approved 关卡在学习路径/阅读器可见。
- 冒烟日志新增 `smoke content approved=… draft=… approvedDrafts=… rejected=…`；正式库为 0，W6 临时库为 1。
- **实测（W6 临时库）**：`smoke content approved=1`、`smoke level-reader id=c.var-02 正文=298字 代码=225字 来源=2`，`SMOKE PASS`。
- **实测（真实生成，正式测试库）**：用真实 DeepSeek key 生成 `c.var-02`（GNU C 手册 Scope 来源，生成 3.5–4.0 s，闸 1 16/16），终审后 `smoke content approved=1`、`smoke level-reader id=c.var-02 正文=575字 代码=536字 来源=2`，`SMOKE PASS`。第一版因开头目标不清 / 来源未覆盖 claim 被退回。
- 真实 AI 生成需要 `DEEPSEEK_API_KEY`；W6 已用真实 key 验证，mock 端点只用于无 key 自检。

## W7：内容产出（30 关全部 approved）

- 内容：**30 关全部 `approved`，0 个开发占位**。C 章 15 关 + 算法章 15 关均经工作台真实生成 + 闸 1（16/16，真编译真运行）+ 人工终审；其中 28 关为本轮生成，`c.var-01`、`algo.complexity-01` 为收尾补终审。正文 272–575 字、示例 190–1315 字符、来源 2–4 条、claims 1–3 条。
- 冒烟：`smoke content approved=30 draft=0 approvedDrafts=30 rejected=16`；`smoke level-reader id=algo.complexity-01 正文=435字 代码=740字 来源=2`。
- 新增冒烟入口：`HONGJI_SMOKE_LEVEL=<关卡 id>`（只在 `HONGJI_SMOKE=1` 时生效）让阅读器冒烟打开指定关卡，不必等它成为「今日推荐」：
  ```cmd
  set HONGJI_NOPAUSE=1
  set HONGJI_SMOKE_LEVEL=algo.complexity-01
  smoke.cmd
  ```
  实测日志：`smoke level-reader id=algo.complexity-01 正文=435字 代码=740字 来源=2 进度=reading`、`SMOKE PASS`。
- 沙箱限制照旧：WebView2 `0x8000FFFF` 降级本机编辑器、Docker 命名管道 permission denied 降级本机 gcc，均非回归；正常桌面仍需验证 Monaco / Docker 路径。

## W9：题库 30 题（原创 18 + 改编 12）

- 数据拆成 4 个文件（同一 `partial` 类）：
  - `Data/SeedProblems.cs`：记录类型、`Version = 2`、原有 5 道基础题、`Samples` 汇总与 `Find/TopicsJson/StarterJson` 帮助方法；
  - `Data/SeedProblemsC.cs`：C 进阶 8 题（闰年、字符统计、指针交换、严格第二大、数组循环右移、回文串、GCD/LCM、斐波那契取模）；
  - `Data/SeedProblemsAlgo.cs`：算法原创 5 题（哈希计数、约瑟夫环、后缀表达式、合并区间、链表中间节点）；
  - `Data/SeedProblemsAdapted.cs`：改编 12 题（v0.6 6.3 清单前 12 题），题面/用例全部自写，`source_type='adapted'` 且带 `origin_url/origin_note`。
- 每题 5 个用例（至少 1 个边界）、4 级提示、参考正解与至少 1 份错解；错解都能编译，但至少会被一个用例拦下（快速校验器 `.dsh/w9-verify` 先跑，冒烟里再走真判题链路）。
- 迁移：`seed_problem_version` 从 1 升到 2，`MigrateProblems` 只刷新题目/用例/提示与 source 字段，`submission`、`progress_problem` 原样保留（已做题记录不丢）。
- 题集页冒烟断言：30 题、原创 18 / 改编 12、每题 ≥5 用例、4 级提示齐全、改编题都有 https 原题链接；日志输出 ASCII 行 `problems-page count=30 original=18 adapted=12 cases=150 edges=52 hints4=True origin=True`。
- 判题自检（`JudgeSelfTest`）覆盖全部 30 题：正解 30/30、错解拦下 30/30、误判 0；另有编译错误 / 超时 / 截断三项机制检查。`smoke.cmd` 新增 3 条 ASCII 断言（30 题、提示/改编标注、30/30 自检），只认 `SMOKE PASS`。
- 实测（本沙箱，本机 gcc 降级）：`smoke judge-selftest 正解 30/30 · 错解拦下 30/30 · 误判 0 · mode=local ms=48044`；`smoke problems-page 30题 已解=0/30 原创=18 改编=12 用例=150 边界=52 每题用例>=5=True 提示4级=True 改编标注=True`；`SMOKE PASS`。
- 12 个改编题原题链接（leetcode.cn）已抽查可达（HTTP 200）；若以后原题下线，按 PB-3 在题目页标「原题已下线」。

## W10：4 级提示、专题分组、错题入口

- **题集按专题分组**：取 `topics_json` 的第一个专题，按固定顺序（数组 / 字符串 / 链表 / 栈 / 队列 / 哈希 / 双指针 / 排序 / 二分 / 数学 / 分支 / 循环 / 指针）分组展示，每组显示题数；30 题落在 13 个专题里，行号仍连续 01–30。
- **4 级提示逐级解锁（PB-6 收窄）**：题目详情新增提示区，先显示「解锁第 1 级提示（还剩 4 级）」，点一次露出一级；4 级全部解锁后按钮收起、显示「4 级提示已全部解锁」。状态是本次打开页面内状态，重开题目会重新锁上（首版不做账号级持久化）。
- **最近错题入口（PT-3 / PB-7）**：今日页「最近错题」改为按题去重、按最近一次提交排序的最近 5 道失败/报错/超时题，每行是按钮，点击直达题目详情；无错题时仍给「去题库 →」入口。`GetRecentWrongProblems` 现在返回 `problem_id`，SQL 用子查询取每道题最近一次失败状态，避免同一题因状态不同重复出现。
- **改编题详情（PB-3）**：题目页显示「改编题，原题链接：」+ 可点击的 leetcode.cn 链接 + 「改编自 …；题面、输入输出与用例均为自写」说明；`ProblemPage.OriginLinkOk` 供冒烟断言链接确实渲染出来。
- **冒烟新增**：
  - `smoke problems-page 30题 13专题 …` + ASCII 行 `problems-page … groups=13 grouped=True`；
  - `smoke problem-hints hints=4 revealed=4 problem=…`（冒烟把 4 级全部解锁并校验）；
  - `smoke problem-adapted id=two-sum origin=ok …`；
  - `smoke wrong-list 1 条（全部可点进题目详情） first=…` + ASCII 行 `wrong-list nonempty=1 clickable=1`。
- 错题入口验收方式：自检里 `sum-1-to-n` 的错解真实判失败后，冒烟按实验室判题**同一写入路径**（`SaveSubmission` + `RecordProblemAttempt`）落一条 submission，再重建今日页验证条目与可点性；只在当前库还没有错题时注入，重复跑 smoke 不会越积越多。
- **实测（本沙箱）**：`smoke problem-hints hints=4 revealed=4 problem=sum-1-to-n`、`smoke problem-adapted id=two-sum origin=ok`、`wrong-list nonempty=1 clickable=1 first=sum-1-to-n`、`SMOKE PASS`；`smoke.cmd` 新增 4 条 ASCII 断言（groups=13、problem-hints、origin=ok、wrong-list），缺一条都会失败。

## W11：安装包（单文件 self-contained）

- 安装器源码在 `installer/`：`src/HongJiInn.Setup.cs` 用 **Windows 自带 .NET Framework 4.8 `csc.exe`** 编译成单文件 exe，把 `payload.zip`（桌面端发布产物 + 首启内容库）作为嵌入资源；目标机器不需要预装 .NET 8 / SDK / Node（Win10/11 自带 Framework 4.8）。
- 构建：`installer\build-setup.cmd`（内部 `build-setup.ps1`，Windows PowerShell 5.1；`-SkipPublish` 可复用已有 publish）。产物 `installer\dist\HongJiInn-Setup-v0.7.0.exe` + `SHA256SUMS.txt`，`dist/`、`payload.zip`、`stage/` 已 gitignore。**W14 重打后为 154.7 MB（含内置 Python + Node.js，60 关/60 题），见 W14 段；W15 最终包为 v0.8.0（186.5 MB，60 长课 + 77 图 + 第三方库），见 W15 段。**
- 安装行为：默认 `%LOCALAPPDATA%\HongJiInn\app`；首启库写到 `%LOCALAPPDATA%\HongJiInn\hongji.db`（已存在则保留）；开始菜单/桌面快捷方式；`docker-users` 步骤（可选，UAC）；可传 `--silent --force --no-shortcut --no-launch --no-docker-prompt --dir --data-dir` 自动化。
- 首启内容库由 `make-seed-db.mjs` 从测试库生成：保留 chapter/level/source/quiz/problem/test/hint 与 setting，清掉 `content_draft`、`content_review`、`progress_*`、`submission`、`daily_usage`，`VACUUM` 后约 404 KB（W14 的 60 关/60 题）。
- 卸载：程序目录里的 `uninstall.cmd` / `uninstall.ps1`，只删程序与快捷方式，`hongji.db` 保留；程序目录延迟 2 秒删除，避免删掉正在执行的批处理。
- **本沙箱实测（W14 最终包）**：
  - 静默安装：5816 个文件 / 434.1 MB + 首启库 `levels=60 / problems=60 / tests=300 / hints=240 / drafts=0 / progress=0`；
  - 装后 exe 冒烟：`problems-page count=60 … groups=16 c=30 py=15 js=15`、`judge-selftest total=30 ref=30 wrong=30 misjudged=0`、`python-selftest total=15 … mode=python`、`js-selftest total=15 … mode=node`、`smoke content approved=60 draft=0 approvedDrafts=0`、`SMOKE PASS`；
  - 卸载：退出码 0、程序文件删除、数据保留（413,696 字节）；
  - SHA256 `95D9EABB9FBF991DD057AA53DA78EF8A3826F0300758653C031BFD7B14D13E3B`（W14 最终包；W11/W12 版为 `7E0C0DD2…`，W13 版为 `5762C1CD…`）。
- **未验证**：干净 Windows 双击安装（无 .NET/Node/SDK）、SmartScreen（未签名）、WebView2 Evergreen 缺失、`docker-users` UAC 加组。按 `docs/验收清单-14天.md` 在正常桌面验证。
- 沙箱限制：7z SFX 与 IExpress 生成的自解压包在 DSH 沙箱里一启动就挂起（同类 GUI 限制），所以安装器壳改用 .NET Framework 控制台 exe，才能端到端自动验收。

## W12：设置页（导出 / 统计开关 / 清空进度）

- **数据导出（AC-6 收窄：只做 Markdown）**：`Database.ExportMarkdown()` 把概览、60 关进度、60 题进度、最近 20 条提交、最近 14 天使用写成 Markdown，文件在数据库同目录 `export\hongji-YYYYMMDD-HHmmss.md`（UTF-8，无 BOM）；「我的」页「导出」按钮 + 「打开目录」按钮（`explorer.exe`）。
- **本地统计开关（AC-11：只存本地、不上传）**：`setting.stats_enabled`，默认开。关闭后 `TouchDailyUsage` 不再建当天记录，`MarkLevelDone` / `RecordProblemAttempt` 不再累加 `daily_usage`；关卡进度与做题记录仍写入。开关变化即时生效并写日志。
- **清空学习进度**：`Database.ClearLearningProgress()` 只删 `progress_level` / `progress_problem` / `submission` / `daily_usage`，60 关内容、题库、来源与 setting 全部保留；「我的」页用 ContentDialog 二次确认，完成后刷新状态栏与工作台统计。冒烟可用 `HONGJI_SMOKE_CLEAR=1` 验证清空后内容仍在。
- **模型配置状态**：只读显示当前进程是否存在 `DEEPSEEK_API_KEY`（「环境变量已配置」/「未配置」），不回显、不保存、不落盘；内容生成仍由 `services\admin` 工作台完成。
- **冒烟新增**：`profile-smoke export=ok chars=… stats-toggle=True file=…`；`smoke.cmd` 新增 `profile-smoke export=ok`、`stats-toggle=True` 两条 ASCII 断言。
- **实测（本沙箱）**：
  - 正常冒烟：`profile-smoke export=ok chars=8127 stats-toggle=True`、`SMOKE PASS`；
  - 清空验证（历史 W12 数据）：`profile-smoke clear=ok levels=30 problems=1 submissions=1 days=1`（seed 库里的 30 条阅读进度、1 条错题提交被清掉），随后 `smoke content approved=30`、`SMOKE PASS`，确认内容未受影响；
  - 清空后再跑正常冒烟：错题入口重新出现 1 条（`wrong-list nonempty=1 clickable=1`），`SMOKE PASS`，说明清空后系统可继续用。
- 安装包已用 W12 桌面端 + 清空后的首启库重打：67.7 MB、SHA256 `7E0C0DD2…`；装后冒烟含 `profile-smoke export=ok`，卸载退出码 0 且数据保留（W13 版为 117.0 MB / `5762C1CD…`，W14 最终版为 154.7 MB / `95D9EABB…`，见 W14 段）。
- **仍未做（如实记录）**：i18n 资源化（v0.7 §7.9 要求「文案走资源文件、中文首发」）、独立的启动失败错误页、安装包代码签名/图标。这些不影响单人自用验收，列入后续打磨。

## W13：Python 轨道（内置运行时 + 15 关 + 15 题）

- **内置 Python 运行时**：`installer\python-runtime\` = CPython 3.12.10 + pandas 3.1.0 + numpy 2.5.4 + FastAPI 0.165.0 + pydantic 2.14.4 + httpx 0.29.0，约 144.5 MB / 5236 文件（gitignored）。组装脚本 `installer\build-python-runtime.ps1`（默认从本机 CPython 与 `fastapi\.venv`、`pythonstudy\venv` 复制，可用环境变量覆盖来源），许可证收在 `licenses\`。**W15 已加入 requests / SQLAlchemy / Flask / pytest / bs4 / rich，运行时扩到 186.3 MB / 7,711 文件，见 W15 段。**
- **查找顺序**：`<app>\python\python.exe` → `HONGJI_PYTHON` → `PATH` 的 `python.exe`（跳过 Windows 商店占位符）。缺解释器时判题显式 `error`，不假装通过。
- **判题语言抽象**：`JudgeService.JudgeAsync(..., lang)` 支持 `c` / `python`；Python 走 `Judge\PythonRunner.cs`（写 `main.py` → `py_compile` 语法检查 → 逐用例 `python -B main.py`，5 s 超时、64 KB 截断）。结果 `Mode=python`，结果页显示「内置 Python」。
- **为什么 Python 不进 Docker**：判题镜像是 Linux，pandas / numpy / pydantic-core 是 Windows cp312 二进制扩展，挂进容器无法加载；C 判题仍按 LB-4 优先 Docker，Python 走「内置解释器 + 超时 + 截断」并在结果页明确标注。
- **首次 import 预热**：Windows 上第一次 `import pandas` 可能 2–4 s。判题在跑用例前按需 import pandas / fastapi 预热一次，避免把 import 时间算进首个用例的 5 s 超时（预热不计入用户代码耗时）；实验室单次运行同样先预热。
- **内容**：`Data\SeedPythonContent.cs`（15 关：基础 10 + pandas 3 + FastAPI 2，每关 2–3 条官方来源）、`Data\SeedProblemsPy.cs`（15 题，每题 5 用例 / 4 级提示 / 正解 + 错解）。数据库迁移：`seed_content_version=4` 插入 `py` 章，`seed_problem_version=3` 写入 15 题并补 `problem.lang` 列（老库不丢进度）。
- **界面**：学习页 3 章 45 关（W14 后为 4 章 60 关；**W15 起为 3 章 60 关长课，见 W15 段**）；题集 45 题 / 16 专题（W14 后为 60 题），行上标 C / Python；题目详情显示语言 chip；实验室按 level `runnable_json.lang` 或题目 `lang` 切换 Monaco 语言（C / Python）、标签与运行环境文案；「我的」页环境体检新增「内置 Python（pandas / FastAPI）」一行。
- **冒烟新增**（`smoke.cmd` 断言）：
  - `python-selftest total=15 ref=15 wrong=15 misjudged=0 ... mode=python`
  - `python-levels total=15 passed=15 failed=0 mode=python`
  - `problems-page count=45 original=33 adapted=12 ... groups=16 ... c=30 py=15`
  - `smoke python-problem-page`、`smoke python-lab`（语言标签加载）
- **实测（本沙箱）**：
  - C：`judge-selftest total=30 ref=30 wrong=30 misjudged=0 ms=51092`
  - Python：`python-selftest total=15 ref=15 wrong=15 misjudged=0 mode=python ms=44795`
  - Python 关卡示例：`python-levels total=15 passed=15 failed=0 ms=6890`
  - 题集：`45题 16专题 原创=33 改编=12 C=30 Python=15 用例=225 边界=80`、`SMOKE PASS`
- **安装包**：`installer\build-setup.cmd` 会把 `python-runtime` 复制进 `stage\python`；W13 版最终包 117.0 MB，首启库 45 关 / 45 题 / 225 用例 / 180 提示（W14 版 154.7 MB / 60 关 / 60 题，见 W14 段）。
- **未验证**：干净 Windows 双击安装、SmartScreen、Monaco / Docker 路径照旧需要正常桌面验收；Python 判题在本机执行（无 Docker 的 `--network none` / `--read-only`），单人自用可接受，见 `docs\Python-15关15题.md` 的已知边界。

## W14：JavaScript 轨道（内置 Node.js + 15 关 + 15 题）

- **内置 Node.js 运行时**：`installer\node-runtime\` = Node.js v26.11.1 的 `node.exe`（Windows 自包含单文件）+ MIT 许可证 + 清单，约 **100.3 MB / 3 文件**（gitignored）。组装脚本 `installer\build-node-runtime.ps1`（默认从 `D:\study_system\nodejs\node.exe` 复制，可用 `HONGJI_NODE_EXE` / `HONGJI_NODE_LICENSE` 覆盖来源），脚本会验证 `fs/path/http/crypto/assert`、私有字段、BigInt 与 `node --check`。
- **查找顺序**：`<app>\node\node.exe` → `HONGJI_NODE` → `PATH` 的 `node.exe`。缺解释器时判题显式 `error`，不假装通过。
- **判题语言抽象**：`JudgeService.JudgeAsync(..., lang)` 增加 `javascript`（兼容 `js`）；走 `Judge\NodeRunner.cs`（写 `main.js` → `node --check` 语法检查 → 逐用例 `node main.js`，5 s 超时、64 KB 截断）。结果 `Mode=node`，结果页显示「内置 Node.js」。
- **为什么 JavaScript 不进 Docker**：安装包已经内置 `node.exe`，本机执行比每次拉容器快一个量级（15 题自检约 18 s），与 Python 轨道一致；C 判题仍按 LB-4 优先 Docker。代价是没有容器隔离（见已知边界）。
- **内容**：`Data\SeedJavaScriptContent.cs`（15 关：语言核心 8 + 异步 2 + JSON/Node 4 + assert 1，每关 2 条 MDN / Node 官方来源）、`Data\SeedProblemsJs.cs`（15 题，每题 5 用例 / 4 级提示 / 正解 + 错解）。数据库迁移：`seed_content_version=5` 插入 `js` 章 15 关，`seed_problem_version=4` 写入 15 题并刷新 `problem.lang='javascript'`（老库不丢进度）。
- **界面**：学习页 4 章 60 关（**W15 起改为 3 章 60 关长课，见 W15 段**）；题集 60 题 / 16 专题（C 30 + Python 15 + JavaScript 15，原创 48 + 改编 12），行上标 JavaScript；题目详情显示 JavaScript chip；实验室按 level `runnable_json.lang` 或题目 `lang` 切换 Monaco 语言（C / Python / JavaScript）、`main.js` 标签与运行环境文案；「我的」页环境体检新增「内置 Node.js」一行。
- **冒烟新增**（`smoke.cmd` 断言）：
  - `js-selftest total=15 ref=15 wrong=15 misjudged=0 ... mode=node`
  - `node-levels total=15 passed=15 failed=0 mode=node`
  - `problems-page count=60 original=48 adapted=12 ... groups=16 ... c=30 py=15 js=15`
  - `smoke js-problem-page`、`smoke js-lab`（语言标签加载）
- **实测（本沙箱）**：
  - JavaScript：`js-selftest total=15 ref=15 wrong=15 misjudged=0 mode=node ms=18436`
  - Node 关卡示例：`node-levels total=15 passed=15 failed=0 mode=node ms=3028`
  - 题集：`60题 16专题 原创=48 改编=12 C=30 Python=15 JavaScript=15 用例=300 边界=107`、`SMOKE PASS`
- **安装包**：`installer\build-setup.cmd` 会把 `node-runtime` 复制进 `stage\node`；W14 最终包 **154.7 MB**（162,224,640 字节），首启库 60 关 / 60 题 / 300 用例 / 240 提示；装后冒烟 `js-selftest` 与 `node-levels` 全绿，卸载数据保留。**v0.8 最终包为 v0.8.0（186.5 MB，60 长课 + 77 图 + express 等第三方库），见 W15 段。**
- **未验证**：干净 Windows 双击安装、SmartScreen、Monaco 语言切换、Docker 路径照旧需要正常桌面验收；JavaScript 判题在本机执行（无 Docker 的 `--network none` / `--read-only`），单人自用可接受，见 `docs\JavaScript-15关15题.md` 的已知边界。

## W15：v0.8 课程重建（60 关长课 + 77 幅图 + 内置第三方库）

- **内容**：学习路径从「4 章 / 60 短关」重建为 **3 章 / 60 关长课**（C / Python / JavaScript 各 20 关），关 id 固定 `v8.c.01`…`v8.js.20`。正文共 **533,940 字符**（C 173,061 / Python 143,224 / JavaScript 217,655），每关含导读、正文、1 幅「客栈小剧场」漫画、2 条官方来源、1 个可运行动手实验、本关速查；17 关另带概念图解。旧 60 短关（c 15 + algo 15 + py 15 + js 15）标记 `retired`，**不删、进度/提交保留**，学习路径只显示 approved/published。
- **实验**：43 关从 fstudy 手册代码块自动提取（含 4 个 `override:path-free` 路径无关改写），17 关用 `fallbacks.py` 手写兜底；全部满足退出码 0、stdout 非空且 <4 KB、连跑两次一致、10 秒内结束。`Judge/CourseLevelSelfTest.cs` 真实运行 60 个实验，开发/安装后冒烟均 60/60。
- **图片**：60 幅 1000×830 漫画 + 17 幅 1000×560 概念图解，Pillow 脚本程序化生成（原创），共 4.54 MB，放在 `wwwroot/course/`；阅读器 `BitmapImage` 本地加载，不联网。
- **阅读器**：`Views/MarkdownLite.cs` 重写，新增表格、`::: key/tip/warn/danger/note/ok` 提示框、图片（相对 `wwwroot`）、有序/嵌套列表、引用、代码块标题、相对链接降级；返回渲染统计（块/表格/提示框/图片加载数）。签名改为 `RenderInto(host, markdown, wwwRoot, callback)`，`LevelPage` 显示「正文 N 字 / 预计 M 分钟」（350 字/分钟），`ProblemPage` 同步。
- **迁移**：`SeedContent.Version = 6`；`MigrateContent` 把旧 approved 短关置 `retired`（保留正文/来源/随堂题），并按 `v8.<lang>.<nn>` 幂等插入 60 个 approved 长课关 + 每关 2 条来源（共 120 条）。旧 `progress_level` / `submission` 不动；`setting.seed_content_version=6`。
- **内置 Python 库**：`installer\build-python-runtime.ps1` 新增 3b 段，从本机三个 venv 复制 requests 2.34.2 / urllib3 2.8.0 / certifi 2026.11.20 / charset-normalizer 3.5.2 / idna 3.20 / SQLAlchemy 2.1.9 / pytest 9.2.0 / rich 15.0.0 / Flask 3.1.3 / beautifulsoup4 4.15.0 及依赖，**连同 `.dist-info`**；运行时 186.3 MB / 7,711 文件，逐包导入校验通过。
- **内置 Node 库**：`installer\node-libs\`（package.json + lock，`npm ci`）安装 express 5.3.0 / lodash 4.18.1 / zod 4.6.7 / react 19.3.1 / react-dom 19.3.1 / vue 3.5.47 / @vue/server-renderer 3.5.47 / typescript 5.9.3，**56.6 MB / 3,284 文件**（gitignored），构建时复制到 `app\node\node_modules`；`Judge/NodeRunner.cs` 设 `NODE_PATH` 指向它。TypeScript 固定 5.9.3（TS 7 的 npm 包没有 `transpileModule`）。
- **冒烟新增**：`course-levels total=60 passed=60 failed=0 c=20 py=20 js=20`、`learn-page 3章/60关`、`course-page blocks=73 tables=3 callouts=3 images=2/2 failed=0`；`smoke.cmd` 增加对应 findstr 断言；lab 等待从 48 次提到 96 次，避免长文渲染后导航超时。
- **本沙箱实测**：
  - 开发冒烟：`course-levels … ms=20331`、`course-page blocks=73 tables=3 callouts=3 images=2/2 failed=0`、`SMOKE PASS`（22:03:53）；
  - 安装包：`HongJiInn-Setup-v0.8.0.exe` **186.5 MB（195,597,824 字节）**，SHA256 `F5D5750CFFE6617CE9B2A5B3D5DC87A18A346B6096F73E1937687711784AA417`；payload 11,632 文件；干净静默安装 11,632 文件 / 534 MB；首启库 1,253,376 字节（60 长课 + 60 题 + 300 用例 + 240 提示，drafts/progress 0）；
  - 安装后冒烟：`course-levels … ms=24423`、`course-page images=2/2`、`python-selftest 15/15 ms=119389`（冷缓存）、`js-selftest 15/15`、`python-levels` / `node-levels` 15/15、`SMOKE PASS`（21:59:43）；
  - 卸载：`uninstall.cmd` 退出码 0，程序目录删除，`hongji.db` 保留。
- **规格变更**：v0.7 的「正文 ≤600 字 / 3–5 分钟」被长课取代（3,987–22,590 字，阅读器估算 12–65 分钟）；这是有意的 v0.8 变更，v0.7 文档保留为历史，详见 `docs\v0.8-课程重建.md`。

## W16：知识库（13 本 / 244 章，大标题折叠）

- **入口**：左侧窄导航新增「知识库」（书本图标，tag `kb`），`Views/KnowledgePage.xaml(.cs)`；MainWindow 的导航、标题上下文与冒烟都接入。
- **内容**：fstudy 的 12 本技术手册（HTML / C / Python / JavaScript / Flutter / React / Vue / Next.js / Node.js / FastAPI / Linux / Docker，236 章）+ 新写的《红极客栈实战》（8 章），共 **244 章 / 209 万字符 / 2.79 MB**，全部离线。书稿在 `wwwroot/kb/books/<book>/*.md`，元数据在 `wwwroot/kb/index.json`。
- **两套折叠**：
  - 左侧 **书 → 章**：每本书一个 `Expander`，点书名展开/折叠 20 章，默认展开第一本；
  - 右侧 **H2 小节**：章节按 `##` 切成小节（跳过代码块内的 `##`），每节一个 `Expander`；默认展开第一节，其余首次展开才渲染（`MarkdownLite.RenderInto`），避免 2 万字的 JavaScript 章一次渲染卡顿；顶部有「全部展开 / 全部折叠」。
- **第 13 本**：《红极客栈实战》把项目自身知识整理成 8 章（全景与版本、v0.8 课程、安装包与运行时、判题与实验室、数据库迁移、内容工作台、故障排错、发布与验收），作为知识库的扩写内容。
- **生成**：`.dsh\kb-build\build_kb.py` 从 `D:\study_system\fstudy\docs` 复制 12 本书稿并生成索引；第 13 本作者稿在 `.dsh\kb-build\hongji`。重建命令：
  `apps\desktop-win\installer\python-runtime\python.exe .dsh\kb-build\build_kb.py`
- **冒烟**：导航到知识库后检查 13 本 / 244 章、第一本书与第一小节折叠/展开、首节渲染块数；日志行 `smoke kb books=13 chapters=244 sections=6 blocks=4 collapsed=True bookCollapsed=True`，`smoke.cmd` 新增两条 findstr 断言。
- **实测**：开发冒烟 `smoke kb … SMOKE PASS`；装后冒烟同样通过。知识库页首屏加载约 0.5 s（索引 123 KB，只渲染首节）。
- **安装包**：`HongJiInn-Setup-v0.9.1.exe` **189.4 MB（198,642,176 字节）**，SHA256 `9F7E481E5DABF2DF99002AC600FF54187BFC64E8D05899E937E6C6F65EE7A725`；payload 11,877 文件；干净安装 11,877 文件 / 541.5 MB，知识库 245 文件 / 2.79 MB；装后冒烟含 `smoke kb books=13 chapters=244 … collapsed=True bookCollapsed=True`。
- **未做**：全文搜索、最近阅读、折叠状态持久化；12 本手册目前无图片，纯 Markdown 渲染。详见 `docs\知识库.md`。

## W17：学习路径扩展到 12 章 / 236 关（9 个方向阅读课）

- **内容**：fstudy 其余 9 个方向（HTML / Node.js / React / Vue / Next.js / FastAPI / Docker / Linux / Flutter）各一章，共 **176 关阅读型关卡**；学习页从 3 章 / 60 关变为 **12 章 / 236 关**（60 关可运行 + 176 关阅读）。
- **数据**：`Data/SeedReadingContent.cs`（生成产物，约 2 MB，176 个 `Level`）；章节 id `v9.<book>`，关卡 id `v9.<book>.<nn>`；`SeedContent.Version=7`；`MigrateContent` 在 v8 长课之后 upsert 9 个 chapter + 176 个 level（`runnable_json=''`）。
- **阅读关**：`LevelPage` 检测到没有可运行代码时，隐藏代码块/期望输出，显示「阅读型关卡」横幅；底部出现 **「标记已读」** 按钮，点击写 `progress_level='done'` 并累加当日 `daily_usage.levels_done`；`SmokeSummary` 增加 `mode=reading|runnable`。
- **排序坑**：`GetChaptersWithLevels` 原来按 `c.sort_order, l.sort_order` 排序，新章节 sort_order 若与 `js`（4）撞车会把同一章拆成多组（12 章显示成 50 章）；已改成 `c.sort_order, c.id, l.sort_order`，新章节从 5 开始。
- **冒烟**：`smoke learn-page 12章/236关`、`smoke reading-level id=v9.html.01 … mode=reading`；`smoke.cmd` 新增 `learn-page 12` 与 `smoke reading-level` 断言。
- **实测**：开发冒烟 `reading-level` 首开 v9.html.01（正文 3292 字、36 块、3 表、3 提示框）、`course-levels 60/60`、`SMOKE PASS`；测试库 approved 236 关 / 13 个 chapter（algo 0 关）/ `seed_content_version=7`。
- **边界**：9 个方向没有可运行示例，完成靠用户点「标记已读」；正文直接来自 fstudy 原文，未做红极客栈长课改编；如要做「长课 + 实验」，需为 Node/FastAPI 补 runnable demo，Docker/Linux/Flutter 还要新运行时。详见 `docs\学习路径-v0.9.md`。

## W20：v0.12 知识库同步 / 4 条新学习路径 / 极简白主题

- **知识库同步**：fstudy/docs 现为 16 本技术手册 + 红极客栈实战 = **17 本 / 324 章 / 3.88 MB**（325 文件）。新增 `spider`、`cpp`、`algo`、`algo-c` 4 本（共 80 章）；原 12 本 `content/*.md` 逐文件哈希无差异。`build_kb.py` 的 `CATEGORIES` 对齐 fstudy 首页（新增「算法与计算机基础」组），`MARKS` 补 `Sp` / `C++` / `Al` / `C`；`KnowledgePage` 冒烟 `books=17 chapters=324`。
- **新增学习路径**：4 章（`v9.cpp` / `v9.spider` / `v9.algo` / `v9.algo-c`，sort_order 14–17，各 20 关），学习路径合计 **16 章 / 316 关**（60 可运行 + 256 阅读）。`SeedReadingContent.cs` 重新生成（Version=8，3.18 MB）；`SeedReadingGuides.cs` 256 篇导读 + 768 道自测（新增 80 篇 / 240 题，校验 bad=0）；`SeedChapterGuides.cs` 新增 4 篇手写章节导读（共 16 篇）；`KeywordGlossary.cs` 新增 4 类 83 词（cpp 20 / spider 18 / algo 21 / algo-c 24）；`CodeExplainer.cs` 新增 17 条 `cpp` 规则并归一化 `cpp`/`c++`；`LevelPage.CategoryOf` 映射 4 个新章节。
- **迁移**：`SeedContent.Version=9`；用户 v0.11.3 库副本迁移实测进度 27 行（7 done + 20 reading）、`daily_usage` 8 行与 `retired` 旧关原样保留；新增 80 关 / 240 题；`seed_content_version=9`。
- **极简白主题**：`Styles/Theme.xaml` 全量换浅色 token（Bg `#FAFAF9`、Surface `#FFFFFF`、Surface2 `#F4F4F2`、Line `#E4E4E7`、LineStrong `#D3D3D8`、Text `#18181B`、Muted `#63636B`、Accent `#2563EB`、AccentText `#1D4ED8`、AccentSoft `#EEF3FF`、Ok `#15803D`、Warn `#A45A06`、Danger `#B42318`）；新增 Code 主题画刷（`#15151A` 代码底 / `#1C1C23` 栏 / `#D9D9E0` 文字 / `#8FC1FF` 强调）；`App.xaml` `RequestedTheme="Light"`；`MainWindow` 标题栏按钮配色浅色；`LevelPage` 代码块改 Code 画刷；`LabPage` / `wwwroot/lab.html` Monaco 改 `hongji-light`（base vs）与浅色输出区；`MarkdownLite` 代码块与 `TodayPage` / `LearnPage` / `ProblemsPage` 硬编码深色全部清理。
- **冒烟**：`MainWindow` 新增 `reading-level-new`（`v9.cpp.01`，关键词=6 自测=3）与 `chapter-guide-new`（`v9.algo-c`，levels=20 keywords=8 route=3 primer=yes）；`smoke.cmd` 断言更新为 `learn-page 16`、`smoke kb books=17 chapters=324`、新增两条新内容探针；全量冒烟退出码 0（20:29:04–20:31:36，`SMOKE PASS`）。
- **产物**：`HongJiInn-Setup-v0.12.0.exe` 200,504,832 字节（191.2 MB），SHA256 `623A71CDA0A6FE5F58A65737889F212B7302A01E11F27C7196FEDB85B5AEE7B3`；`HongJiInn-Portable-v0.12.0.zip` 203,503,952 字节（194.1 MB），SHA256 `C22E8E4D58FFC110BC06D88E2C4229CD9AE9ADE65488210DC31F66609C20DB26`；payload 11,957 文件 / 绿色版 11,958 文件；静默安装、覆盖安装保留 DB、绿色版启动均实测通过；旧 v0.11.3 产物已从 dist 删除。详见 `docs\v0.12-知识库同步与极简白.md`。

## v0.12.1：完成数口径与本机运行时临时目录修复

- **完成数口径**：`Database.GetDoneLevelCount()` 只统计当前用户在现行 `approved / published` 关上的 `done`；学习页改为复用该函数，今日页、学习页、Markdown 导出口径一致。`retired` 旧关的历史完成记录保留但不计入，真实 v0.11.3 旧库副本迁移后为 6/316。
- **运行时环境**：`ProcessRunner.CreateLocalRuntimeEnvironment()` 为每次运行建立隔离的 `workDir\tmp` 并强制重定向 `TEMP / TMP / TMPDIR`，保留运行时自有环境；本机 gcc（`JudgeService` / `CourseLevelSelfTest` / `LabPage`）与内置 Node.js / Python（`NodeRunner` / `PythonRunner`）统一使用，不再继承父进程不可用的临时目录。
- **回归**：新增 `tests/desktop-win.database-tests`（合成迁移 19 条断言；连同真实旧库共 31 条）与 `tests/desktop-win.judge-tests`（9 条断言，含 gcc 负控与编译运行）。Release 编译 0 Warning / 0 Error，全量 GUI 冒烟 `SMOKE PASS`（222.5 s）。
- **产物**：`HongJiInn-Setup-v0.12.1.exe` 200,505,344 字节（191.2 MB），SHA256 `6F0384231F07C707ED88E01BC2422E37FE5E9A985DEBA9375731F791452FDE7B`；`HongJiInn-Portable-v0.12.1.zip` 203,504,732 字节（194.1 MB），SHA256 `04C1B81DFD7B26C0616E2706851FB68051FC3569302E2571E10BAFE2D24D4280`。Setup 已静默安装验证，安装后的 EXE / DLL 与通过冒烟的 publish 哈希一致；直接启动安装出的 EXE，在独立临时数据库上重跑全量 GUI 冒烟于 10:29:09 输出 `SMOKE PASS`（413.0 s，C/Python/JS 判题自测 30/15/15、长课 60/60、知识库 17/324）。详见 `docs/未完成事项分析-v0.12.md` 2.1、2.2。

## v0.13.1：Docker 判题真实路径修复与实验室实机验证

- **Docker 判题根因**：`JudgeService` 在 Windows 上用 `StringBuilder.AppendLine` 生成编译/运行脚本，再作为 `docker run … gcc:13 sh -c <script>` 的参数传入 Linux 容器；CRLF 的 `\r` 被 `/bin/sh` 当成分词内容，`if` 块的 `fi` 无法识别（日志 `Syntax error: end of file unexpected (expecting "fi")`），此前自检只覆盖本机 gcc 所以未暴露。新增 `DockerJudgeScript.Build` 用显式 LF 生成完整脚本（5 行前导 + 每个用例 6 行），并新增 LF-only、单结尾换行、`if/fi` 完整性和行数回归；真实 `gcc:13` 判题现实际走 `mode=docker`。Python / JavaScript 仍走内置本机运行时，不在 Docker 容器里。
- **WebView2 实机验证**：本版没有修改桌面 UI / WebView2 源码；在当前正常桌面会话（非 DSH 受限进程）直接运行 v0.13.1，安装态 GUI 冒烟日志确认 WebView2 初始化、Monaco 加载，真实窗口截图中实验室 C 编辑器、题面、期望输出与 `Docker gcc:13` 下拉可见。此前 v0.12.1 的“沙箱 0x8000FFFF”只属于受限执行环境，不是需要改产品的回归。
- **回归**：`tests/desktop-win.judge-tests` 13 条断言全部通过（原有 9 条本机 gcc 临时目录负控与编译运行，新增 4 条 Docker 脚本文本/换行/`if…fi`/边界样例断言）；该测试程序不连接 Docker。真实 Docker `gcc:13` 判题与超时/截断/编译错误/错解判别由安装出的 EXE 在独立数据库上跑全量 GUI 冒烟验证，结果见 `docs/v0.13.1-桌面判题修复与发布说明.md`。
- **产物**：`HongJiInn-Setup-v0.13.1.exe` 200,505,856 字节（191.2 MB），SHA256 `93B6BEE28BA2BCBED0CD663CA577DF9A06CFFDEC52F77A63C86438C5528E4947`；`HongJiInn-Portable-v0.13.1.zip` 203,505,078 字节（194.1 MB），SHA256 `19CFD52A480EEA955728AA85C37C777FF0DE8016C76317D540FF5A5AA09B7474`。安装后的 EXE / DLL 与通过冒烟的 publish 逐字节哈希一致。
- **版本范围**：本次只改桌面端，内容与 v0.12.1 相同；手机客户端仍是 v0.13.0，未混入本次发布。

## 踩过的坑

- **NavigationViewItem 的 `Icon` 只接受 `Symbol` 枚举里的名字**：`Book`、`Code` 都不存在，XAML 会在运行时抛 `XamlParseException`，编译期不报错。合法例子：`Home`、`Library`、`Keyboard`、`List`、`Contact`。
- 所以每个页面写完都要跑一次 `smoke.cmd`，别只信编译通过。
- **纵向 `ScrollViewer` 里的 `StackPanel` 会收缩到内容宽度**：行卡片看起来只占半屏、和标题不对齐。`ScrollViewer` 在滚动方向按无限宽测量，Grid 的星列也撑不开。做法是给内容栏显式设宽（`LearnPage.UpdateContentWidth()` / `LevelPage.UpdateContentWidth()`：`min(最大阅读宽, ActualWidth)`），并在 `SizeChanged` 时更新。
- **日志可能不在 `%LOCALAPPDATA%`**：受限环境写不进时 `Logging` 回退到 `publish\out\`。`smoke.cmd` 现在两处都查，只认带 `SMOKE PASS` 的那份日志。
- **NavigationView 再点已选中项不会触发 `SelectionChanged`**：从阅读器想点「学习」回列表，需要同时处理 `ItemInvoked`（已加）。
- **WebView2 在低完整性/受限进程里会 `0x8000FFFF`**：用户数据目录不可写只是其中一种原因；DSH 沙箱把进程降为 Low Mandatory Level 后，A2 原始 demo 也会失败。排查顺序：`CoreWebView2Initialized` 先记异常 → 用 `WEBVIEW2_USER_DATA_FOLDER` 指到可写目录 → 仍失败就显式降级，不要静默。正常桌面（Explorer 双击）下 WebView2 可用。
- **`TextBox` 没有 `LineHeight` 属性**：写了 XAML 编译会静默失败（只报 MSB3073，没有行号），删掉就好。
- **`CoreWebView2Environment.CreateAsync` 在 WinUI 投影里没有 2/3 参重载**：别照 Win32 SDK 的写法抄；用控件默认初始化或环境变量。
- **含 `wwwroot` 的 Content 会让 PRI 生成器报 qualifier/neutral resource 警告**：不影响运行，WebView2 是从磁盘读文件，不是走 PRI。
- **受限环境里 Docker 命名管道也会拒绝**：`docker` 命令直接 `permission denied`；实验室会明确显示「Docker 不可用 · 本机 gcc」，这是预期降级，不是 bug。W5 的「我的」页同样会显示「权限不足」而不是假装 Docker 就绪。
- **MSYS2 gcc 冷启动一次编译约 0.5 s**：判题 5 个用例 0.5–0.7 s 正常；冒烟自检要编译 11 次 + 一个 5 s 超时用例，约 12 s，属预期。
- **Docker 判题脚本依赖镜像里的 coreutils `timeout`**：`gcc:13` 是 Debian 基础镜像，自带；如果换了精简镜像导致 `timeout: not found`，服务会显式降级本机 gcc，不会把 shell 报错当成用户代码错误。
- **WebView2 初始化失败现在立即降级**：`CoreWebView2Initialized` 报错后不再空等 2 s 轮询；沙箱冒烟从 ~3 s 降到 ~0.4 s。
- **判题样例题迁移不会动做题记录**：`seed_problem_version` 只刷新题目/用例/提示；换题面版本时 `submission`、`progress_problem` 原样保留。
- **approved 不是 published**：v0.7 要求终审后 `approved` 就可见；客户端查询必须写成 `IN ('approved','published')`，只查 `published` 会让 W6 产出「审过了但看不到」。
- **种子升级不能覆盖已终审内容**：`MigrateContent` 遇到 `approved` 必须跳过，否则一次内容版本升级会把人工审过的关打回占位。
- **Node 的 `node:sqlite` 返回 BigInt**：`lastInsertRowid` 等要 `Number(...)` 再比较/JSON 序列化，否则 `JSON.stringify` 直接抛错。
- **沙箱里 Node 子进程管道受限**：工作台跑 gcc/docker 时统一用 fd 重定向到临时文件（与 A3 一致），不要用默认 `stdio: 'pipe'` 捕获大输出。
- **内容工作台改动要刷新浏览器**：静态文件没有热更新；改 `services/admin/public/*` 后按 Ctrl+F5。
- **相似度是近似值**：W6 只比对来源标题/摘要的 4-gram，不是全文相似度；首版按 CB-2 不落全文，正式库等 W7 内容量大后再换。
- **安装器脚本编码**：`build-setup.ps1` / `uninstall.ps1` 含中文，必须保存为 **UTF-8 with BOM**；Windows PowerShell 5.1 把无 BOM 的 UTF-8 当 ANSI 读，会出现「字符串没有结束符」之类的假语法错误（本次踩过）。
- **PS 5.1 的 ZipArchive 重载不全**：`ZipFile.CreateFromDirectory` 的 4 参重载和 `CreateEntry(string, CompressionLevel)` 在 in-box .NET Framework 里不可用，安装包构建改用逐文件 `CreateEntry(string)`（默认 Optimal 压缩），payload 67.7 MB（W13 含 Python 后 117.0 MB）。
- **WinUI 进程的 `%LOCALAPPDATA%` 是系统 Known Folder**：只改环境变量 `LOCALAPPDATA` 不会改变 `Environment.GetFolderPath(LocalApplicationData)`；沙箱里验证首启库要用 `HONGJI_DB_PATH` 指到安装器写出的 `hongji.db`，正常桌面则直接落到真实 `%LOCALAPPDATA%\HongJiInn`。
- **沙箱里 `Start-Process` 启动 GUI 会挂起**：冒烟/装后验证统一用 `cmd /c start "" /wait <exe>`（smoke.cmd 一直如此）；`Start-Process` 只用于控制台安装器。
- **`ProcessStartInfo.StandardInputEncoding` 不能用 `Encoding.UTF8`**：它带 BOM，写到子进程 stdin 会让 C 的 `scanf` 和 Python 的 `int(...)` 一起失败（表现是大量「正解被判 error」）。用 `new UTF8Encoding(false)`。
- **pandas 首次 import 在 Windows 上可能 2–4 s**：直接塞进 5 s 用例超时会误判 timeout；判题前按需预热 pandas / FastAPI 一次（`PythonRunner.WarmupAsync`）。
- **Python 不能用 Linux 判题镜像跑第三方包**：pandas / numpy / pydantic-core 的 Windows cp312 二进制扩展在 Linux 容器里加载不了；要么内置 Windows 解释器（当前方案），要么专门构建带包的 Linux 镜像。
- **FastAPI 的 TestClient 会打 deprecation warning**：判题与实验室都设 `PYTHONWARNINGS=ignore`，示例代码开头也 `warnings.filterwarnings("ignore")`，避免 warning 混进结果页的 stderr。
- **改 `installer\build-setup.ps1` 后必须补 UTF-8 BOM**：编辑工具存盘会去掉 BOM，Windows PowerShell 5.1 按 ANSI 读中文会报「字符串没有结束符」；可以先用 `UTF8Encoding($true)` 重写一次再构建。
- **Windows 版 `node.exe` 是自包含的**：Node 官方 Windows 包里真正需要的运行时就是 `node.exe` 一个文件（npm/corepack 可不带）；复制后要真跑一遍 `--version`、`--check` 与核心模块自检，别只信文件存在。安装包因此增加约 37 MB（压缩后）。
- **`node --check` 把 `main.js` 当 CommonJS**：顶层 `await` / `import` 会直接报语法错误；关卡示例与题目 starter 统一用 CommonJS，异步用 async 函数包裹。要支持 ESM 得另写 `main.mjs` 并改判题入口。
- **JavaScript 判题模式是 `node` 不是 `python`/`local`**：结果页 `ModeLabel`、实验室状态栏、冒烟断言都按 `Mode=node` 判断；新增语言时不要把 Python 的 `!= "python"` 判断复制过去，W14 已改成 `IsCDockerMode(mode)` 只让 C 轨道改 Docker 状态。
- **计数字符串有多处**：题集 banner、SmokeSummary、`smoke.cmd` 断言、学习页章数、清空进度文案都写死了数量；W14 全量改成 60 关 / 60 题 / 4 章 / c=30 py=15 js=15，改内容时一次 grep 干净。
- **`path` 的分隔符跟平台走**：关卡示例用 `path.posix.join` 或 `path.basename` 输出稳定文本，不直接打印 `path.join` 的结果，否则 Windows（`\`）与 Linux/macOS（`/`）的期望输出不一致。
- **Node 示例里临时文件用 `os.tmpdir()` + `mkdtempSync`**：不要写进程序目录（可能无权限）；`try/finally` 里 `rmSync(..., { recursive: true, force: true })` 清理。沙箱验证过 `fs` 与 `http` 监听 127.0.0.1 都可用。
- **JavaScript 内容作者稿在 `.dsh\js-content\`（gitignored）**：`levels.py` / `problems.py` / `verify.py` / `gen_cs.py`；改内容先跑 `verify.py`（15 关示例 + 75 用例真跑），再 `gen_cs.py` 生成两个 C# 种子文件。直接手改生成的 C# 会在下次生成时被覆盖。
- **v0.8 课程是生成产物**：`Data/SeedCourseContent.cs` 与 `wwwroot/course/**/*.png` 由 `.dsh\course-v8\build_course.py` / `make_art.py` 生成（gitignored 作者稿）；改课程先改作者稿再生成。改完必须把 `SeedContent.Version` 加 1（当前 6），或把测试库 `setting.seed_content_version` 改回 5，否则迁移不会刷新正文。
- **Python 包必须带 `.dist-info`**：`flask` import 时用 `importlib.metadata` 查版本，只复制 `flask/` 目录会在启动判题时报 `PackageNotFoundError`；`rich` 没有 `__version__`，校验用 `importlib.metadata.version('rich')`。
- **Node 第三方库要 `npm ci` 且体积不小**：`installer\node-libs\node_modules` 56.6 MB / 3,284 文件，gitignored；构建前跑 `build-node-libs.cmd`，否则安装包会缺 `app\node\node_modules`。判题/实验室靠 `NODE_PATH` 找到它；`node --check` 仍按 CommonJS，示例不能用顶层 await。
- **TypeScript 固定 5.9.3**：npm 上 TypeScript 7 的包没有 `transpileModule` API，升级会让 TS 示例直接失败；`node-libs/package.json` 锁定版本。
- **长课估算阅读时间按 350 字/分钟**：`LevelPage` 用 `max(3, ceil(字数 / 350))`；JavaScript 第 8/9/10/12 章 20k+ 字，显示 60+ 分钟，属预期，不是渲染错误。
- **首启库不是复制测试库**：`make-seed-db.mjs` 会清 `content_draft` / `content_review` / `progress_*` / `submission` / `daily_usage` 再 `VACUUM`；v0.8 首启库 1,253,376 字节，若明显变小/变大先查是不是把进度带进来了。
- **装包体积主要来自运行时**：v0.8 payload 11,632 文件 / 186.5 MB 压缩后；`python\node\node_modules` 都随包，解压后 534 MB。`robocopy` 复制慢是正常，别以为是卡死。
- **旧短关退役不是删除**：`MigrateContent` 只把旧 `approved` 关置 `retired`，正文/来源/随堂题和 `progress_level` / `submission` 都保留；学习路径查 `approved/published`，所以旧进度不会出现在新 60 关统计里，但也没有丢。
