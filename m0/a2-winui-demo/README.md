# A2 · WinUI 3 + Monaco + Docker 判题验证

M0 技术验证的第二项：证明「WinUI 3 窗口 → WebView2 嵌 Monaco → 点运行 → 本机 Docker 跑 Python → stdout 回界面」这条链路成立，且点击到输出 ≤ 8 秒。

## 结论（详见 `docs/需求文档-v0.6.md` 11.7）

| 项 | 结果 |
| --- | --- |
| 无 Visual Studio、纯 CLI 编译 WinUI 3 | ✅ 通过。官方 .NET 8 SDK 解压到 `.tools/dotnet`，`dotnet build` 首次 50 s |
| Windows App SDK 版本 | ⚠️ 1.7（2026-02）要求 .NET 9，与 D7 的 .NET 8 冲突；**降到 1.6.250602001** 后通过 |
| NuGet 还原 | ⚠️ 本机 .NET 的 TLS（schannel）在沙箱里不可用，连不上 nuget.org；改用 Node 预下载 nupkg + 本地文件夹源（`fetch-nuget.mjs`） |
| 窗口创建 | ✅ WinUI 窗口能创建，WebView2 初始化成功 |
| WebView2 渲染 Monaco | ✅ 用户本机实测通过：`CoreWebView2Initialized ok` + `NavigationCompleted success=True` |
| JS ↔ C# 双向通信 | ✅ 页面发起运行 → C# 执行 → 输出回传 → JS 回 ack，全链路通 |
| Docker 判题 | ✅ 用户本机实测通过：`mode=docker`，容器内 Python 3.12.16 正常执行 |
| 点击 → 输出 ≤ 8 s | ✅ **377 ms**（Docker 路径）；本机降级路径 253–306 ms |

用户本机实测的 `run.log` 关键行：

```
CoreWebView2Initialized ok
NavigationCompleted success=True
执行完成 mode=docker ms=377
输出首行=你好，红极客栈 / Python 3.12.16 / sum=333328333350000  (4 ms)
ACK from JS, ms=377
SELFTEST PASS
```

⚠️ **Docker 管道权限（重要，产品化必须处理）**：Windows 上 Docker 的命名管道拒绝低完整性令牌，普通方式启动的应用会报
`permission denied ... dockerDesktopLinuxEngine`。`selftest.cmd` 现在用
`Start-Process -Verb RunAs` 提权运行来绕过；正式产品应把「加入 docker-users 组」做成安装/环境体检的一次性步骤，
否则每次判题都会弹 UAC。详见 11.7 的 A2 记录。

## 补测方法（约 1 分钟）

在当前 AI 会话的沙箱里，Chromium 多进程和 Docker Desktop 都起不来，所以这两项只能由你在自己的桌面上补测：

1. 双击 `selftest.cmd`（用的是**自包含发布版**，不依赖机器上装没装 .NET）
2. 窗口出现后等 5–20 秒，它会自动跑一次示例并退出，然后打印 `run.log`
3. 日志同时复制到 `selftest-run.log`，把内容发回来即可

**如果还是闪退、没有 `run.log`**：

- 日志现在优先写到 `%LOCALAPPDATA%\HongJiInn\logs\`（品牌规范的数据目录），写不进去才回退到 `publish\out\`
- `selftest.cmd` 会自动改打 `startup.log`（程序入口 `Main` 里就开始写，能覆盖「XAML 初始化失败」这类早期崩溃）
- 如果连 `startup.log` 都没有，说明崩在 .NET 运行时加载之前，改运行 **`diag.cmd`**：
  它会记录进程退出码、stdout/stderr、两个日志，并把结果留在窗口里

> 注意：**不要直接双击 publish 目录里的 `HongJiInn.Demo.exe` 来交差**——那样没有自检逻辑，也不会自动退出。
> 程序入口已改为自定义 `Program.Main`（`DISABLE_XAML_GENERATED_MAIN`），就是为了让启动阶段的崩溃也能留日志。
> 所有 `.cmd` 已统一为 GBK + CRLF（cmd 只认这套，UTF-8/LF 会把中文行拆坏）。

判定标准：

- 出现 `ACK from JS, ms=...` 且 `SELFTEST PASS` → **Monaco + WebView2 + JS↔C# 双向通信通过**
- `ms` 就是「点击到输出」的实测毫秒数，≤ 8000 即达标
- 如果日志显示 `mode=docker` → Docker 判题链路也通了
- 如果 `mode=local` 且开头是 `[Docker 不可用]` → 说明 Docker 没起来，应用按需求 D2 降级了本机直跑，这本身也是有效的降级验证

> 注意：Windows 上要设置 `DOTNET_ROOT`，因为这台机器没装 .NET 运行时，SDK 只在工作区里。`selftest.cmd` 已经处理了。

## 文件说明

| 文件 | 用途 |
| --- | --- |
| `HongJiInn.Demo.csproj` | WinUI 3 工程（.NET 8 + WinAppSDK 1.6 + unpackaged + self-contained） |
| `MainWindow.xaml(.cs)` | 窗口 + WebView2 + 运行按钮的消息处理 + Docker 判题（含 5 s 超时、64 KB 截断、D2 降级） |
| `wwwroot/index.html` | Monaco 编辑器（本地打包）+ 输出面板 + 自检入口 |
| `build.cmd` / `selftest.cmd` / `run.cmd` | 编译 / 自检 / 交互运行 |
| `fetch-nuget.mjs` | 用 Node 的 TLS 下载 nupkg 到 `.tools/feed`，供离线还原 |
| `get-sdk.mjs` | 下载 .NET 8 SDK zip |
| `.tools/` | SDK、本地 NuGet 源、离线配置（不入库，重建用 `build.cmd` 的说明） |

## 判题参数（与需求 7.3 一致）

```
docker run --rm --network none --user 65534:65534 --read-only \
  --memory 256m --cpus 1 --pids-limit 64 \
  -v "<workDir>:/work" python:3.12-alpine python /work/main.py
```

超时 5 s、输出截断 64 KB；Docker 不可用时降级本机 `python` 直跑并在输出里明确标注（D2）。

## 这次踩到的坑（都已写进 11.7）

1. **WinAppSDK 1.7 要 .NET 9**：版本不是越新越好，要对着 `TargetFramework` 选。
2. **纯 CLI 编译 WinUI 3 可行**：不需要 Visual Studio，但要 `WindowsAppSDKSelfContained=true` + 正确的 `WindowsSdkPackageVersion`。
3. **`MSB3073 XamlCompiler.exe` 往往是上游 CSC 编译失败**，不是 XAML 本身的问题。
4. **webview2 的 `CoreWebView2` 在 `EnsureCoreWebView2Async` 后可能仍为 null**，要等 `CoreWebView2Initialized` 事件。
5. **不要显式引 `Microsoft.Web.WebView2`**：WinAppSDK 自带，重复引用会让投影打架。
6. **沙箱内 GUI 进程不能用 `Start-Process -RedirectStandardOutput` 启动**（管道不返回）；用 `cmd /c start` 或设置 `DOTNET_ROOT` 后直接运行。
