# installer · 红极客栈 v0.7 安装包（W11）

一个**单文件 exe 安装程序**：用 Windows 自带 .NET Framework 4.8 编译，目标机器不需要预装 .NET 8 / SDK / Node；双击后按控制台向导安装到当前用户目录。

当前产物（2026-12-06 构建）：`HongJiInn-Setup-v0.7.0.exe`，67.7 MB，
SHA256 `728A6CD7AE15C5019471070A887C47AC123F86E60567AF279EDB4AE2453A06AA`。

## 产物

```cmd
apps\desktop-win\installer\build-setup.cmd
:: → apps\desktop-win\installer\dist\HongJiInn-Setup-v0.7.0.exe
:: → apps\desktop-win\installer\dist\SHA256SUMS.txt
```

安装包内嵌：
- 桌面端 self-contained 发布产物（WinUI 3 + .NET 8 运行时，约 208 MB 解压后）；
- 首启内容库 `seed\hongji.db`：30 关全部 `approved` + 30 题（150 用例 / 120 提示），已清掉进度、提交与内容工作台历史；
- `uninstall.cmd` / `uninstall.ps1`。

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

- 仓库根 `.tools\dotnet`（.NET SDK，和 `apps\desktop-win\build.cmd` 相同；只用于发布桌面端）；
- Node.js 22.5+（`make-seed-db.mjs` 用 `node:sqlite` 清库）；
- 能写出 `apps\desktop-win\bin\...\publish\data\hongji.db` 的桌面端发布（W9 测试库，SHA256 见根 README）；
- Windows 自带 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（编译安装器壳，**不需要** .NET 8 SDK 打包）；
- Windows PowerShell 5.1（构建脚本用 `powershell.exe` 执行，UTF-8 BOM 保存；不要用 PowerShell 7 改存）。

`-SkipPublish` 可复用已有 publish 目录，只重打安装包。

## 已验证 / 未验证

- 已在本沙箱验证（最终包）：
  - 静默安装到临时目录：577 个文件 + 首启库 `levels=30 / problems=30 / drafts=0 / progress=0`；
  - 安装后的 exe 跑 `HONGJI_SMOKE=1`：`problems-page count=30 … groups=13`、`judge-selftest total=30 ref=30 wrong=30 misjudged=0`、`smoke content approved=30`、`SMOKE PASS`；
  - `uninstall.cmd` 退出码 0，程序目录删除、`hongji.db` 保留（延迟 2 秒删除，避免删掉正在执行的批处理）；
  - 详细记录见 `docs/验收清单-14天.md`。
- **未验证**：干净 Windows（没有 .NET / Node / SDK）上的双击安装、SmartScreen 提示（安装包未签名）、WebView2 Evergreen 运行时缺失时的降级体验、`docker-users` 的 UAC 加组；这些需要在一台干净机器上按验收清单执行。
- 安装包没有代码签名：Windows SmartScreen 可能提示「未知发布者」，选择「仍要运行」即可（自用工具）。
- 本沙箱无法启动自解压 GUI 安装包（7z SFX / IExpress 都会挂起），所以安装器壳选型为 .NET Framework 控制台 exe；这也是它能在沙箱里端到端验证的原因。
