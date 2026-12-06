# apps/desktop-win · 红极客栈 Windows 桌面端

W3 进度：可编译、可启动，左侧导航 5 个入口（今日 / 学习 / 实验室 / 题集 / 我的）；
今日页读 SQLite 真实数据，学习页按章列 30 关，点进去是关卡阅读器。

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
- [x] W2：接入 SQLite、今日页真实数据
- [x] W3：30 关学习路径 + 关卡阅读器（正文 / 可运行示例 / 来源折叠区）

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

**内容现状（重要）**：只有 `c.var-01`、`algo.complexity-01` 两关是**真内容**（示例用 gcc 16.2 编译并核对输出）；其余 28 关正文/示例是明确标注的「开发占位」，正式内容按 v0.7 排期由 W6 内容管线产出、W7–W8 人工终审后替换。

**种子内容迁移**：`setting.seed_content_version` 记录内容版本（当前 2）。老库（W2 建的）启动时自动刷新正文/示例/来源，不需要删库；进度数据不受影响。

**冒烟测试新增两项**（`smoke.cmd` 会断言 `SMOKE PASS`，失败返回非 0）：
1. `smoke learn-page 2章/30关 完成=…` —— 验证学习页真的从 SQLite 读出了 30 关；
2. `smoke level-reader id=c.var-01 正文=309字 代码=245字 来源=2 进度=reading` —— 验证阅读器正文/示例/来源区真的加载了。

## 踩过的坑

- **NavigationViewItem 的 `Icon` 只接受 `Symbol` 枚举里的名字**：`Book`、`Code` 都不存在，XAML 会在运行时抛 `XamlParseException`，编译期不报错。合法例子：`Home`、`Library`、`Keyboard`、`List`、`Contact`。
- 所以每个页面写完都要跑一次 `smoke.cmd`，别只信编译通过。
- **纵向 `ScrollViewer` 里的 `StackPanel` 会收缩到内容宽度**：行卡片看起来只占半屏、和标题不对齐。`ScrollViewer` 在滚动方向按无限宽测量，Grid 的星列也撑不开。做法是给内容栏显式设宽（`LearnPage.UpdateContentWidth()` / `LevelPage.UpdateContentWidth()`：`min(最大阅读宽, ActualWidth)`），并在 `SizeChanged` 时更新。
- **日志可能不在 `%LOCALAPPDATA%`**：受限环境写不进时 `Logging` 回退到 `publish\out\`。`smoke.cmd` 现在两处都查，只认带 `SMOKE PASS` 的那份日志。
- **NavigationView 再点已选中项不会触发 `SelectionChanged`**：从阅读器想点「学习」回列表，需要同时处理 `ItemInvoked`（已加）。
