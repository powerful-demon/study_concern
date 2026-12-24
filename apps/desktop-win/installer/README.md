# installer · 红极客栈 v0.13.1 安装包（W11–W20）

一个**单文件 exe 安装程序**：用 Windows 自带 .NET Framework 4.8 编译，目标机器不需要预装 .NET 8 / SDK / Node / Python / npm。W13 起内置 **Python 3.12 + pandas + FastAPI**，W14 起再内置 **Node.js 26**，W15 起再内置两套第三方库（Python 的 requests / SQLAlchemy / Flask / pytest / bs4 / rich 等，Node 的 express / lodash / zod / react / vue / typescript），W16 起再内置知识库（W20 起 **17 本 / 324 章**）；W17 起学习路径扩到阅读课（W20 起 **16 章 / 316 关**：60 关可运行 + 256 关阅读）。双击后按控制台向导安装到当前用户目录。

当前产物（2026-12-24 v0.13.1 构建）：`HongJiInn-Setup-v0.13.1.exe`，**191.2 MB（200,505,856 字节）**，
SHA256 `93B6BEE28BA2BCBED0CD663CA577DF9A06CFFDEC52F77A63C86438C5528E4947`；
另附 `HongJiInn-Portable-v0.13.1.zip` 免安装绿色版（194.1 MB / 203,505,078 字节，SHA256 `19CFD52A480EEA955728AA85C37C777FF0DE8016C76317D540FF5A5AA09B7474`，解压后双击「启动红极客栈.cmd」）。

## 产物

```cmd
apps\desktop-win\installer\build-python-runtime.cmd   :: 首次构建前：组装内置 Python（186.3 MB / 7,711 文件）
apps\desktop-win\installer\build-node-runtime.cmd     :: 首次构建前：组装内置 Node.js（100.3 MB / 3 文件）
apps\desktop-win\installer\build-node-libs.cmd        :: 首次构建前：npm ci 安装 Node 第三方库（56.6 MB / 3,284 文件）
apps\desktop-win\installer\build-setup.cmd            :: → dist\HongJiInn-Setup-v0.13.1.exe + SHA256SUMS.txt
```

安装包内嵌：

- 桌面端 self-contained 发布产物（WinUI 3 + .NET 8 运行时）；
- **内置 Python 运行时** `python\`：CPython 3.12.10 + pandas 3.1.0 + numpy 2.5.4 + FastAPI 0.165.0 + pydantic 2.14.4 + httpx 0.29.0，以及 v0.8 新增的 requests 2.34.2 / SQLAlchemy 2.1.9 / Flask 3.1.3 / pytest 9.2.0 / beautifulsoup4 4.15.0 / rich 15.0.0 与依赖（**7,711 个文件，含许可证与 `.dist-info`**），供 Python 关卡示例与 Python 判题使用；
- **内置 Node.js 运行时** `node\`：Node.js v26.11.1 `node.exe`（3 个文件，含 MIT 许可证与 `NODE-RUNTIME.txt`）；
- **Node 第三方库** `node\node_modules`：express 5.3.0 / lodash 4.18.1 / zod 4.6.7 / react 19.3.1 / react-dom 19.3.1 / vue 3.5.47 / @vue/server-renderer 3.5.47 / typescript 5.9.3，**3,284 个文件 / 56.6 MB**；判题与实验室通过 `NODE_PATH` 指向它；
- **知识库** `wwwroot\kb\`：**17 本 / 324 章**（fstudy 16 本技术手册 + 《红极客栈实战》8 章；新增 Python 爬虫 / C++ / 算法 / C 语言算法 4 本 80 章），**325 个文件 / 3.88 MB**；`index.json` 是书目索引，章节是 Markdown，应用内可折叠浏览；
- 首启内容库 `seed\hongji.db`：**316 关全部 `approved`（16 章：60 关可运行长课 + 256 关阅读课）+ 60 题（300 用例 / 240 提示）+ 768 道阅读自测（256 关 × 3）+ 160 个语言变体**，每关 2 条官方来源；旧 60 短关保留为 `retired`（不删、进度字段已清空），已清掉进度、提交与内容工作台历史；文件 6,168,576 字节（约 6.17 MB）；
- 程序文件里的 `wwwroot\course\`：**77 幅原创 PNG**（60 幅漫画 + 17 幅概念图解，4.54 MB）；
- `uninstall.cmd` / `uninstall.ps1`。

解压后安装目录约 **11,957 个文件 / 547.6 MB**。

## 安装行为

1. 默认安装到 `%LOCALAPPDATA%\HongJiInn\app`（当前用户，无需管理员）；
2. 若 `%LOCALAPPDATA%\HongJiInn\hongji.db` 不存在，复制首启内容库；**已存在则保留，不覆盖学习数据**；
3. 创建开始菜单「红极客栈」文件夹 + 桌面快捷方式（COM 失败只警告，不阻断）；
4. 检测 `docker-users` 组，询问是否把当前用户加入（需要 UAC；可选，跳过则 C 判题降级本机 gcc）；
5. 启动红极客栈。

命令行参数（自动化/自检用）：

| 参数 | 说明 |
| --- | --- |
| `--silent` | 不交互（已安装时必须配 `--force`） |
| `--force` | 覆盖已安装的程序文件（数据仍保留） |
| `--dir <path>` | 自定义程序目录 |
| `--data-dir <path>` | 自定义数据目录（`hongji.db` 所在） |
| `--no-shortcut` | 不创建快捷方式 |
| `--no-launch` | 安装后不启动 |
| `--no-docker-prompt` | 跳过 docker-users 步骤 |

卸载：运行程序目录里的 `uninstall.cmd`（或开始菜单「卸载红极客栈」）。只删程序与快捷方式，`hongji.db` 保留。

## 构建依赖

- **内置 Python 来源**（`build-python-runtime.cmd`，可用环境变量覆盖）：
  - `HONGJI_PY_BASE`：完整 CPython 3.12 安装（默认 `D:\study_system`，需含 `python.exe` / `DLLs` / `Lib`）；
  - `HONGJI_PY_FASTAPI_VENV`：含 fastapi / pydantic / starlette / httpx 的 venv（默认 `D:\study_system\fastapi\.venv`）；
  - `HONGJI_PY_PANDAS_VENV`：含 pandas / numpy / dateutil / tzdata 的 venv（默认 `D:\study_system\pythonstudy\venv`）；
  - v0.8 的 3b 段固定从 `D:\study_system\fstudy\.venv\Lib\site-packages` 复制 requests / SQLAlchemy / Flask / pytest / bs4 / rich 等（如路径不同需改脚本），并同时复制 `*-dist-info`；缺包会直接报错。
- **内置 Node.js 来源**（`build-node-runtime.cmd`，可用环境变量覆盖）：
  - `HONGJI_NODE_EXE`：node.exe 完整路径（默认 `D:\study_system\nodejs\node.exe`）；
  - `HONGJI_NODE_LICENSE`：Node.js LICENSE（默认取 node.exe 同目录的 `LICENSE`）。
  - Windows 版 node.exe 是自包含的，只需复制这一个可执行文件；脚本会验证 `fs/path/http/crypto/assert`、私有字段、BigInt 与 `node --check`。
- **Node 第三方库**（`build-node-libs.cmd`）：在 `installer\node-libs` 执行 `npm ci`（需要 registry 或本地缓存），产物 `node_modules` 已 gitignore；TypeScript 固定 5.9.3。
- **知识库**：`wwwroot\kb` 是提交进仓库的生成产物（由 `.dsh\kb-build\build_kb.py` 从 `D:\study_system\fstudy\docs` 生成）；构建前不需要额外步骤，`dotnet publish` 会随 `wwwroot\**` 复制。
- 仓库根 `.tools\dotnet`（.NET SDK，和 `apps\desktop-win\build.cmd` 相同；只用于发布桌面端）；
- Node.js 22.5+（`make-seed-db.mjs` 用 `node:sqlite` 清库）；
- 能写出 `apps\desktop-win\bin\...\publish\data\hongji.db` 的桌面端发布（会随启动迁移出 316 关 / 60 题 / 768 道阅读自测 / 160 个语言变体）；
- Windows 自带 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（编译安装器壳，**不需要** .NET 8 SDK 打包）；
- Windows PowerShell 5.1（`build-setup.ps1` 含中文，必须 UTF-8 with BOM 保存；编辑后若丢失 BOM 会报「字符串没有结束符」）。

`-SkipPublish` 可复用已有 publish 目录，只重打安装包。

## 已验证 / 未验证

- 已在当前 Windows 环境验证（**v0.13.1**，2026-12-24）：安装器壳版本为 `0.13.1`；Release 自包含发布成功，`payload: 191.2 MB / 11,957 files`，单文件 Setup 200,505,856 字节；Portable 由同一 publish 组装：stage 11,958 文件 / 580,388,812 字节，ZIP 203,505,078 字节；两条 SHA256 与 `dist\SHA256SUMS.txt` 一致。静默安装到独立目录写入 11,957 个程序文件，安装后的 EXE / DLL SHA256 与通过真实 Docker `gcc:13` 判题回归的 publish 一致（DLL `A01BF61174067304F548805CCFD2B82DE80184796C6EB13D6D5B4A757B13E1A2`）。真实 Docker 安装态 GUI 冒烟及本版修复详见 `docs/v0.13.1-桌面判题修复与发布说明.md`；本版**已打通 Docker 容器 C 判题与真实 WebView2 渲染**。
- 历史验证（v0.12.1，2026-12-24）：
  - 修复回归：数据库回归合成迁移场景 19 条断言、连同真实 v0.11.3 旧库副本共 31 条断言通过（真实旧库副本只操作临时副本，done 7 行保留，完成数由有偏差的计数统一为 6/316）；新增判题环境回归 9 条断言通过，覆盖“继承不可用临时目录时 gcc 失败、传入隔离临时目录后编译运行成功、运行时变量保留与旧 TEMP override 被拒绝”。
  - Release 重新编译成功，0 Warning / 0 Error；同次 publish 的完整 GUI 冒烟返回 0、`SMOKE PASS`（222.5 s）：知识库 17 本/324 章、学习页 16 章/316 关及完成数 0/316、题库页 60 题、C/Python/JS 判题自测分别 30/15/15 全通过且错解均被拦住，Python 关卡示例 15/15、Node 关卡示例 15/15（含曾受不可用临时目录影响的 `js.node-02`）、变体 3/3、长课 60/60。冒烟日志显示 Docker daemon 未运行后明确降级本机 gcc，因此本次验证的是本机路径。
  - 本版 Setup 用 `-SkipPublish` 重新编译安装器壳，并把上述已通过冒烟的 publish 与新 `hongji.db` 打进单文件 exe：payload 191.2 MB / 11,957 文件；csc 编译成功并覆盖更新 `dist\HongJiInn-Setup-v0.12.1.exe`。本版 Portable 从同一 publish 重建：11954 个 publish 文件 + seed/data/启动脚本/说明 = stage 11958 文件、580,388,156 字节，tar 打包成功并覆盖更新 `dist\HongJiInn-Portable-v0.12.1.zip`。
  - 静默安装到全新临时程序目录与独立数据目录（`--silent --force --dir ... --data-dir ... --no-shortcut --no-launch --no-docker-prompt`）：退出码 0、耗时 15.7 s；写入 11,957 个文件，在数据目录生成首启 `hongji.db`（6,168,576 字节）。安装后的 `HongJiInn.Desktop.exe` SHA256 `CA5AF4FB94B3F20E7DCD51AF82EEC8DBDF13DC243A7463A88B5A6C7B43861434`、`HongJiInn.Desktop.dll` SHA256 `7D91E59192E0A743173712A758C0EF3E8B2E016F5B00467ACB4E58651F7A1025`，均与已通过全量冒烟的 publish 一致。
  - 安装后全量冒烟：直接启动上述安装目录中的 `HongJiInn.Desktop.exe`，使用独立临时数据库副本 `installed-smoke.db`，10:22:16.181–10:29:09.171（413.0 s）后正常退出，`app\out\run.log` 最终为 `SMOKE PASS`。学习页 `16章/316关 完成=0/316`、知识库 17/324、C/Python/JS 判题自测 30/15/15、Python/Node 关卡示例 15/15（含 `js.node-02`）、变体 3/3、长课 60/60、内容 `approved=316` 均通过。Docker daemon 未运行，走本机 gcc 降级路径。
  - 当前产物 SHA256 与 `dist\SHA256SUMS.txt` 一致：Setup `6F0384231F07C707ED88E01BC2422E37FE5E9A985DEBA9375731F791452FDE7B`（200,505,344 字节），Portable `04C1B81DFD7B26C0616E2706851FB68051FC3569302E2571E10BAFE2D24D4280`（203,504,732 字节）。详细修复与验证见 `docs/未完成事项分析-v0.12.md` 2.1、2.2。
- 历史验证（v0.12.0，2026-12-16，最终包 SHA256 `623A71CD…`）：
  - 静默安装到全新临时目录：退出码 0，写入 **11,957 个文件**（app 11,957 文件 / 547.6 MB，知识库 17 本）；首启库 `levels=316 approved（16 章：60 可运行 + 256 阅读）/ 60 retired（旧短关）/ problems=60 / tests=300 / hints=240 / level_quiz=768 / lead_md=256 / problem_variant=160 / progress=0 / submission=0 / daily_usage=0 / seed_content_version=9 / seed_problem_version=5`；安装后的 `HongJiInn.Desktop.dll` 与 publish 哈希一致；
  - 覆盖安装（同一目录再次 `--force`，学习库已存在）：退出码 0，11,957 个文件写入，输出「检测到已有学习数据，保留」，`hongji.db` 前后 SHA256 一致；
  - 免安装绿色版：解压 11,958 个文件，双击「启动红极客栈.cmd」后窗口标题「红极客栈」、Responding=True，`data\hongji.db` 就位（clean seed 316/768/256、0 进度、seed 版本 9/5）；
  - 老库迁移（用户 v0.11.3 真库副本）：`seed_content_version 8→9`，`approved 236→316`、`level_quiz 528→768`、`lead_md 176→256`；`progress_level` 27 行（7 done + 20 reading）与 `daily_usage` 8 行原样保留；
  - 异常路径（不存在的 Z: 盘）：安装器逻辑沿用 v0.11.2，`--dir Z:\bad\app` 返回 1 并写 `setup.log` `FATAL`（`DirectoryNotFoundException`）；
  - 全量冒烟（fresh DB 副本）：退出码 0，`SMOKE PASS`；`smoke kb books=17 chapters=324`、`learn-page 16章/316关`、`reading-level-new v9.cpp.01 关键词=6 自测=3`、`chapter-guide-new v9.algo-c`、`content approved=316`、判题自测 C 30/30 / Python 15/15 / JS 15/15 / 变体 3/3、长课 60/60；
  - 详细记录见 `docs/v0.12-知识库同步与极简白.md` 与 `docs/v0.11-试用反馈迭代.md` 第六节 6.3。
- 历史包：v0.11.0 的「双击一闪就关」由 v0.11.1 修复；v0.11.1 的「默认目录访问被拒绝」由 v0.11.2 修复（自动换 `app-0.11.2` / `app-<时间戳>`）；v0.11.2 的「实验室 C 运行在 Docker 守护进程未启动时未降级本机 gcc」由 v0.11.3 修复；v0.12.0 同步 17 本知识库、新增 4 条学习路径 80 关并改为极简白主题；v0.12.1 修复 retired 关完成记录误计数，以及本机 gcc / 内置 Node.js / 内置 Python 继承不可用临时目录导致的执行失败；v0.9.1 / v0.9.0 / v0.8.0 / v0.7.0 仅作历史，不要当当前交付。
- **未验证**：干净 Windows（没有 .NET / Python / Node / npm / SDK）上的双击安装、SmartScreen 提示（安装包未签名）、WebView2 Evergreen 运行时缺失时的降级体验、`docker-users` 的 UAC 加组、Monaco 语言切换；这些需要在干净机器上按验收清单执行。真实 Docker `gcc:13` 容器 C 判题与真实 WebView2 实验室渲染已在 v0.13.1 当前机器的隔离安装目录中验证。
- 安装包没有代码签名：Windows SmartScreen 可能提示「未知发布者」，选择「仍要运行」即可（自用工具）；Node.js 以 MIT 许可证随包分发，许可证在 `app\node\licenses\`；Python 第三方库的许可证由 `build-python-runtime.ps1` 收集到 `python\licenses\`。
- 本沙箱无法启动自解压 GUI 安装包（7z SFX / IExpress 都会挂起），所以安装器壳选型为 .NET Framework 控制台 exe；这也是它能在沙箱里端到端验证的原因。
