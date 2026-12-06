# apps/desktop-win · 红极客栈 Windows 桌面端

W1 骨架：可编译、可启动，左侧导航 5 个入口（今日 / 学习 / 实验室 / 题集 / 我的），各页是占位说明。

## 技术栈（依据 v0.7 与 M0 实测）

| 项 | 选择 | 原因 |
| --- | --- | --- |
| UI | WinUI 3 + .NET 8 + Windows App SDK **1.6** | 1.7 要求 .NET 9，与需求 D7 冲突（A2 实测） |
| 入口 | 自定义 `Program.Main` | 在 XAML 初始化前写日志，启动崩溃可定位（A2 踩坑） |
| 发布 | self-contained | 目标机器可能没装 .NET 运行时（A2 实测） |
| 复杂界面 | 后续用 WebView2 + Monaco（本地打包） | A2 已验证；CDN 不可达，必须本地 |

## 构建

双击 `build.cmd`，或在命令行：

```cmd
build.cmd
```

工具链在仓库根 `.tools\`（.NET SDK + 离线 NuGet 源），已 gitignore，不入库。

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
- [ ] W2：接入 SQLite、今日页真实数据

## 踩过的坑

- **NavigationViewItem 的 `Icon` 只接受 `Symbol` 枚举里的名字**：`Book`、`Code` 都不存在，XAML 会在运行时抛 `XamlParseException`，编译期不报错。合法例子：`Home`、`Library`、`Keyboard`、`List`、`Contact`。
- 所以每个页面写完都要跑一次 `smoke.cmd`，别只信编译通过。
