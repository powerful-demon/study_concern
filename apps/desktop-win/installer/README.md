# installer · 红极客栈 v0.11.3 安装包（W11–W19）

一个**单文件 exe 安装程序**：用 Windows 自带 .NET Framework 4.8 编译，目标机器不需要预装 .NET 8 / SDK / Node / Python / npm。W13 起内置 **Python 3.12 + pandas + FastAPI**，W14 起再内置 **Node.js 26**，W15 起再内置两套第三方库（Python 的 requests / SQLAlchemy / Flask / pytest / bs4 / rich 等，Node 的 express / lodash / zod / react / vue / typescript），W16 起再内置 **13 本 / 244 章知识库**；W17 起学习路径扩到 **12 章 / 236 关**（60 关可运行 + 176 关阅读）。双击后按控制台向导安装到当前用户目录。

当前产物（2026-12-16 v0.11.3 构建）：`HongJiInn-Setup-v0.11.3.exe`，**189.8 MB（199,046,656 字节）**，
SHA256 `18F12355DE7996AC806954414E54B84BE7950D5B9056768BF3F9962A647E5ABF`；
另附 `HongJiInn-Portable-v0.11.3.zip` 免安装绿色版（192.3 MB / 201,668,732 字节，SHA256 `24692A0A…`，解压后双击「启动红极客栈.cmd」）。

## 产物

```cmd
apps\desktop-win\installer\build-python-runtime.cmd   :: 首次构建前：组装内置 Python（186.3 MB / 7,711 文件）
apps\desktop-win\installer\build-node-runtime.cmd     :: 首次构建前：组装内置 Node.js（100.3 MB / 3 文件）
apps\desktop-win\installer\build-node-libs.cmd        :: 首次构建前：npm ci 安装 Node 第三方库（56.6 MB / 3,284 文件）
apps\desktop-win\installer\build-setup.cmd            :: → dist\HongJiInn-Setup-v0.11.3.exe + SHA256SUMS.txt
```

安装包内嵌：

- 桌面端 self-contained 发布产物（WinUI 3 + .NET 8 运行时）；
- **内置 Python 运行时** `python\`：CPython 3.12.10 + pandas 3.1.0 + numpy 2.5.4 + FastAPI 0.165.0 + pydantic 2.14.4 + httpx 0.29.0，以及 v0.8 新增的 requests 2.34.2 / SQLAlchemy 2.1.9 / Flask 3.1.3 / pytest 9.2.0 / beautifulsoup4 4.15.0 / rich 15.0.0 与依赖（**7,711 个文件，含许可证与 `.dist-info`**），供 Python 关卡示例与 Python 判题使用；
- **内置 Node.js 运行时** `node\`：Node.js v26.11.1 `node.exe`（3 个文件，含 MIT 许可证与 `NODE-RUNTIME.txt`）；
- **Node 第三方库** `node\node_modules`：express 5.3.0 / lodash 4.18.1 / zod 4.6.7 / react 19.3.1 / react-dom 19.3.1 / vue 3.5.47 / @vue/server-renderer 3.5.47 / typescript 5.9.3，**3,284 个文件 / 56.6 MB**；判题与实验室通过 `NODE_PATH` 指向它；
- **知识库** `wwwroot\kb\`：**13 本 / 244 章**（fstudy 12 本技术手册 + 《红极客栈实战》8 章），**245 个文件 / 2.79 MB**；`index.json` 是书目索引，章节是 Markdown，应用内可折叠浏览；
- 首启内容库 `seed\hongji.db`：**236 关全部 `approved`（12 章：60 关可运行长课 + 176 关阅读课）+ 60 题（300 用例 / 240 提示）+ 528 道阅读自测 + 160 个语言变体**，每关 2 条官方来源；旧 60 短关保留为 `retired`（不删、进度字段已清空），已清掉进度、提交与内容工作台历史；文件约 4.8 MB；
- 程序文件里的 `wwwroot\course\`：**77 幅原创 PNG**（60 幅漫画 + 17 幅概念图解，4.54 MB）；
- `uninstall.cmd` / `uninstall.ps1`。

解压后安装目录约 **11,877 个文件 / 541.5 MB**。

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
- 能写出 `apps\desktop-win\bin\...\publish\data\hongji.db` 的桌面端发布（会随冒烟迁移出 236 关 / 60 题 / 528 道阅读自测 / 160 个语言变体）；
- Windows 自带 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（编译安装器壳，**不需要** .NET 8 SDK 打包）；
- Windows PowerShell 5.1（`build-setup.ps1` 含中文，必须 UTF-8 with BOM 保存；编辑后若丢失 BOM 会报「字符串没有结束符」）。

`-SkipPublish` 可复用已有 publish 目录，只重打安装包。

## 已验证 / 未验证

- 已在本沙箱验证（最终包 v0.11.3 `18F12355…`）：
  - 静默安装到全新临时目录：退出码 0，**11,877 个文件 / 约 541 MB**；首启库 `levels=236 approved（12 章：60 可运行 + 176 阅读）/ 60 retired（旧短关）/ problems=60 / tests=300 / hints=240 / level_quiz=528 / problem_variant=160 / progress=0 / seed_content_version=8 / seed_problem_version=5`；安装后的 `HongJiInn.Desktop.dll` 与 publish 哈希一致；
  - 覆盖升级（先启动已安装的 app，再跑安装器）：退出码 0，自动关闭旧进程，11877 个文件解压完成，`hongji.db` 保留（应用未运行时覆盖前后哈希一致）；
  - 安装后的 exe 启动：`startup.log` 走到「OnLaunched 完成，窗口已激活」；
  - 免安装绿色版：解压 11,878 个文件，双击「启动红极客栈.cmd」后窗口标题「红极客栈」、Responding=True，`data\hongji.db` 就位，数据库里 `SQLite:` 指向解压目录 `data\hongji.db`；
  - 异常路径（不存在的 Z: 盘）：退出码 1，`setup.log` 记录 `FATAL`（`DirectoryNotFoundException`）并提示安装日志位置；
  - 实验室 C 运行冒烟（Docker CLI 在、守护进程未启动）：修复前 `smoke lab-c-run mode=docker exit=1` / `SMOKE FAIL (1)`；修复后 `smoke lab-c-run-ok mode=local exit=0 out=5050`、`SMOKE PASS`；
  - 详细记录见 `docs/v0.11-试用反馈迭代.md` 第六节 6.3。
- 历史包：v0.11.0 的「双击一闪就关」由 v0.11.1 修复；v0.11.1 的「默认目录访问被拒绝」由 v0.11.2 修复（自动换 `app-0.11.2` / `app-<时间戳>`）；v0.11.2 的「实验室 C 运行在 Docker 守护进程未启动时未降级本机 gcc」由 v0.11.3 修复；v0.9.1 / v0.9.0 / v0.8.0 / v0.7.0 仅作历史，不要当当前交付。
- **未验证**：干净 Windows（没有 .NET / Python / Node / npm / SDK）上的双击安装、SmartScreen 提示（安装包未签名）、WebView2 Evergreen 运行时缺失时的降级体验、`docker-users` 的 UAC 加组、Monaco 语言切换（沙箱 WebView2 0x8000FFFF）；这些需要在一台干净机器上按验收清单执行。
- 安装包没有代码签名：Windows SmartScreen 可能提示「未知发布者」，选择「仍要运行」即可（自用工具）；Node.js 以 MIT 许可证随包分发，许可证在 `app\node\licenses\`；Python 第三方库的许可证由 `build-python-runtime.ps1` 收集到 `python\licenses\`。
- 本沙箱无法启动自解压 GUI 安装包（7z SFX / IExpress 都会挂起），所以安装器壳选型为 .NET Framework 控制台 exe；这也是它能在沙箱里端到端验证的原因。
