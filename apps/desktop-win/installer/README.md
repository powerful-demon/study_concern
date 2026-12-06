# installer · 红极客栈 v0.7 安装包（W11 / W13 / W14）

一个**单文件 exe 安装程序**：用 Windows 自带 .NET Framework 4.8 编译，目标机器不需要预装 .NET 8 / SDK / Node / Python。W13 起内置 **Python 3.12 + pandas + FastAPI**，W14 起再内置 **Node.js 26**，干净 Windows 也能直接学 Python / JavaScript。双击后按控制台向导安装到当前用户目录。

当前产物（2026-12-06 最终构建）：`HongJiInn-Setup-v0.7.0.exe`，**154.7 MB（162,224,640 字节）**，
SHA256 `95D9EABB9FBF991DD057AA53DA78EF8A3826F0300758653C031BFD7B14D13E3B`。

## 产物

```cmd
apps\desktop-win\installer\build-python-runtime.cmd   :: 首次构建前：组装内置 Python（144.5 MB / 5236 文件）
apps\desktop-win\installer\build-node-runtime.cmd     :: 首次构建前：组装内置 Node.js（100.3 MB / 3 文件）
apps\desktop-win\installer\build-setup.cmd            :: → dist\HongJiInn-Setup-v0.7.0.exe + SHA256SUMS.txt
```

安装包内嵌：

- 桌面端 self-contained 发布产物（WinUI 3 + .NET 8 运行时）；
- **内置 Python 运行时** `python\`：CPython 3.12.10 + pandas 3.1.0 + numpy 2.5.4 + FastAPI 0.165.0 + pydantic 2.14.4 + httpx 0.29.0（5236 个文件，含许可证），供 Python 关卡示例与 Python 判题使用；
- **内置 Node.js 运行时** `node\`：Node.js v26.11.1 `node.exe`（3 个文件，含 MIT 许可证与 `NODE-RUNTIME.txt`），供 JavaScript 关卡示例与 JavaScript 判题使用；
- 首启内容库 `seed\hongji.db`：**60 关全部 `approved`（C 30 + Python 15 + JavaScript 15）+ 60 题（300 用例 / 240 提示）**，已清掉进度、提交与内容工作台历史；
- `uninstall.cmd` / `uninstall.ps1`。

解压后安装目录约 **434.1 MB / 5816 个文件**。

## 安装行为

1. 默认安装到 `%LOCALAPPDATA%\HongJiInn\app`（当前用户，无需管理员）；
2. 若 `%LOCALAPPDATA%\HongJiInn\hongji.db` 不存在，复制首启内容库；**已存在则保留，不覆盖学习数据**；
3. 创建开始菜单「红极客栈」文件夹 + 桌面快捷方式（COM 失败只警告，不阻断）；
4. 检测 `docker-users` 组，询问是否把当前用户加入（需要 UAC；v0.7 的安装向导要求）；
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

- **内置 Python 来源**（`build-python-runtime.cmd` 默认路径，可用环境变量覆盖）：
  - `HONGJI_PY_BASE`：完整 CPython 3.12 安装（默认 `D:\study_system`，需含 `python.exe` / `DLLs` / `Lib`）；
  - `HONGJI_PY_FASTAPI_VENV`：含 fastapi / pydantic / starlette / httpx 的 venv（默认 `D:\study_system\fastapi\.venv`）；
  - `HONGJI_PY_PANDAS_VENV`：含 pandas / numpy / dateutil / tzdata 的 venv（默认 `D:\study_system\pythonstudy\venv`）。
- **内置 Node.js 来源**（`build-node-runtime.cmd`，可用环境变量覆盖）：
  - `HONGJI_NODE_EXE`：node.exe 完整路径（默认 `D:\study_system\nodejs\node.exe`）；
  - `HONGJI_NODE_LICENSE`：Node.js LICENSE（默认取 node.exe 同目录的 `LICENSE`）。
  - Windows 版 node.exe 是自包含的，只需复制这一个可执行文件；脚本会验证 `fs/path/http/crypto/assert`、私有字段、BigInt 与 `node --check`。
- 仓库根 `.tools\dotnet`（.NET SDK，和 `apps\desktop-win\build.cmd` 相同；只用于发布桌面端）；
- Node.js 22.5+（`make-seed-db.mjs` 用 `node:sqlite` 清库）；
- 能写出 `apps\desktop-win\bin\...\publish\data\hongji.db` 的桌面端发布（会随冒烟迁移出 60 关 / 60 题）；
- Windows 自带 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（编译安装器壳，**不需要** .NET 8 SDK 打包）；
- Windows PowerShell 5.1（`build-setup.ps1` 含中文，必须 UTF-8 with BOM 保存；编辑后若丢失 BOM 会报「字符串没有结束符」）。

`-SkipPublish` 可复用已有 publish 目录，只重打安装包。

## 已验证 / 未验证

- 已在本沙箱验证（最终包 `95D9EABB…`）：
  - 静默安装到临时目录：**5816 个文件 / 434.1 MB** + 首启库 `levels=60 / problems=60 / tests=300 / hints=240 / lang: c 30 + python 15 + javascript 15 / drafts=0 / progress=0`；`app\python\python.exe` 可导入 `pandas 3.1.0 / fastapi 0.165.0 / httpx 0.29.0`；`app\node\node.exe --version` 输出 `v26.11.1`；
  - 安装后的 exe 跑 `HONGJI_SMOKE=1`（`HONGJI_DB_PATH` 指向首启库）：`problems-page count=60 original=48 adapted=12 … groups=16 … c=30 py=15 js=15`、`judge-selftest total=30 ref=30 wrong=30 misjudged=0`、`python-selftest total=15 ref=15 wrong=15 misjudged=0 mode=python`、`js-selftest total=15 ref=15 wrong=15 misjudged=0 mode=node`、`python-levels total=15 passed=15`、`node-levels total=15 passed=15`、`learn-page 4章/60关`、`smoke content approved=60 draft=0 approvedDrafts=0`、`SMOKE PASS`；
  - `uninstall.cmd` 退出码 0，程序文件删除、`hongji.db` 保留（413,696 字节；延迟 2 秒删除，避免删掉正在执行的批处理）；
  - 详细记录见 `docs/验收清单-14天.md`。
- **未验证**：干净 Windows（没有 .NET / Python / Node / SDK）上的双击安装、SmartScreen 提示（安装包未签名）、WebView2 Evergreen 运行时缺失时的降级体验、`docker-users` 的 UAC 加组、Monaco 语言切换（沙箱 WebView2 0x8000FFFF）；这些需要在一台干净机器上按验收清单执行。
- 安装包没有代码签名：Windows SmartScreen 可能提示「未知发布者」，选择「仍要运行」即可（自用工具）；Node.js 以 MIT 许可证随包分发，许可证在 `app\node\licenses\`。
- 本沙箱无法启动自解压 GUI 安装包（7z SFX / IExpress 都会挂起），所以安装器壳选型为 .NET Framework 控制台 exe；这也是它能在沙箱里端到端验证的原因。
