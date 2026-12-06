这一章收录红极客栈开发和验收中实际踩过的坑，按「现象 → 原因 → 处理」组织。多数是环境限制，不是回归。

## 启动与界面

**WebView2 初始化失败 `0x8000FFFF`**

- 现象：实验室空白，日志 `CoreWebView2Initialized FAILED`；
- 原因：DSH 沙箱把进程降为低完整性、用户数据目录不可写等；
- 处理：应用会立即降级本机编辑器并写明原因；正常桌面用 Explorer 双击运行即可用 Monaco。排查顺序：先记异常 → 设 `WEBVIEW2_USER_DATA_FOLDER` 到可写目录 → 仍失败才降级。

**NavigationViewItem 的 Icon 编译通过但运行时崩**

- `Book`、`Code` 等不是合法 `Symbol`；改用 `Home`、`Library`、`Keyboard`、`List` 等。

**XAML 编译报 MSB3073 没有行号**

- 常见是 `TextBox` 写了不存在的 `LineHeight`；删掉即可。

**ScrollViewer 里的 StackPanel 只占半屏**

- 滚动方向按无限宽测量，星列撑不开；给内容栏显式设宽（`min(最大阅读宽, ActualWidth)`），在 `SizeChanged` 更新。

## 判题与环境

**Docker 命名管道 permission denied**

- 沙箱/普通用户不在 `docker-users` 组；
- 判题显式降级本机 gcc，结果页写明「Docker 不可用（权限不足）· 已降级本机 gcc」；正常桌面加入组后重新登录即可走容器。

**Python import 失败 `PackageNotFoundError`**

- `flask` 等包 import 时用 `importlib.metadata` 查版本，只复制包目录、不带 `.dist-info` 会失败；
- `rich` 没有 `__version__`，校验用 `importlib.metadata.version('rich')`。

**pandas 首次 import 2–4 秒，首个用例超时**

- 判题前按需预热 pandas / FastAPI，预热不计入用户代码耗时。

**Node 库找不到**

- 第三方库在 `app\node\node_modules`，`NodeRunner` 通过 `NODE_PATH` 指定；缺 `build-node-libs.cmd` 一步，包内就没有。

**TypeScript 示例失败**

- npm 上的 TypeScript 7 没有 `transpileModule`；固定 5.9.3。

**`node --check` 把 main.js 当 CommonJS**

- 顶层 await / import 会报语法错误；示例统一 CommonJS，异步用 async 函数包裹。

## 安装包

**构建报「字符串没有结束符」**

- `build-setup.ps1` 含中文，编辑后 BOM 丢失；用 `UTF8Encoding($true)` 重写。

**PS 5.1 的 ZipArchive 重载不全**

- 用逐文件 `CreateEntry(string)`（默认 Optimal 压缩），不要用 `CreateFromDirectory` 4 参重载。

**装完启动的是旧内容**

- 测试库 `seed_content_version` 没升；改 `SeedContent.Version` 或把 setting 改回 5 再启动。

**安装包很大/解压慢**

- Python/Node 运行时与 node_modules 都随包；payload 11,632 文件、解压 534 MB，robocopy 慢是正常。

## 日志与数据

- 启动日志：`%LOCALAPPDATA%\HongJiInn\logs\startup.log`；
- 运行日志：`%LOCALAPPDATA%\HongJiInn\logs\run.log`；
- 写不进 `%LOCALAPPDATA%` 时回退到程序目录 `out\`；
- 冒烟只认含 `SMOKE PASS` 的那份日志；
- 不要用改 `LOCALAPPDATA` 环境变量的方式改数据库位置，用 `HONGJI_DB_PATH`。

::: tip 先看日志再看代码
`run.log` 会写数据库路径、Python/Node 版本、判题环境、每步导航和冒烟断言。多数「界面不动」都能在日志里直接定位。
:::
