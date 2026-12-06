namespace HongJiInn.Desktop.Judge;

/// <summary>Node.js 运行时体检结果（W14）：解释器版本与核心模块是否可用。</summary>
public sealed record NodeRuntimeReport(
    bool Found,
    string Path,
    string Version,
    string Detail)
{
    public string ShortLabel => !Found
        ? "未找到 Node.js"
        : $"Node.js {Version} 就绪";

    public string Summary => !Found
        ? "内置 Node.js 缺失（安装包损坏或用了旧版本）"
        : $"{ShortLabel}（{Path}）";
}

/// <summary>
/// W14 内置 Node.js 运行时定位与体检。
///
/// 查找顺序：安装目录 node\node.exe（安装包随附）→ 环境变量 HONGJI_NODE → PATH 上的 node.exe。
/// 安装包把运行时放在 app 目录下 node\，与桌面端 exe 同级；开发构建由 build.cmd 复制。
/// </summary>
public static class NodeRuntime
{
    private static NodeRuntimeReport? _cached;
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static NodeRuntimeReport? Cached => _cached;

    public static string BundledNodePath =>
        Path.Combine(AppContext.BaseDirectory, "node", "node.exe");

    /// <summary>定位解释器；找不到返回 null。找不到时判题会显式报错，不会假装通过。</summary>
    public static string? FindNode()
    {
        var bundled = BundledNodePath;
        if (File.Exists(bundled)) return bundled;

        var fromEnv = Environment.GetEnvironmentVariable("HONGJI_NODE");
        if (!string.IsNullOrWhiteSpace(fromEnv) && File.Exists(fromEnv)) return fromEnv;

        return ProcessRunner.FindExecutable("node.exe");
    }

    public static async Task<NodeRuntimeReport> GetAsync()
    {
        if (_cached is not null) return _cached;
        return await RefreshAsync();
    }

    public static async Task<NodeRuntimeReport> RefreshAsync()
    {
        await Gate.WaitAsync();
        try
        {
            var report = await CheckAsync();
            _cached = report;
            Logging.Write("run.log",
                $"node-runtime: found={report.Found} version={report.Version} path={report.Path}");
            return report;
        }
        finally
        {
            Gate.Release();
        }
    }

    private static async Task<NodeRuntimeReport> CheckAsync()
    {
        var node = FindNode();
        if (node is null)
        {
            return new NodeRuntimeReport(false, string.Empty, string.Empty,
                "没有找到 node.exe（安装目录 node\\node.exe / HONGJI_NODE / PATH 都没有）");
        }

        var run = await ProcessRunner.RunAsync(
            node,
            new[] { "-e", "console.log(process.version)" },
            null, null, 8000, "node",
            new Dictionary<string, string> { ["NODE_NO_WARNINGS"] = "1", ["NO_COLOR"] = "1" });

        if (run.TimedOut || run.ExitCode != 0)
        {
            return new NodeRuntimeReport(false, node, string.Empty,
                $"node 探测失败：{FirstLine(run.Text, $"退出码 {run.ExitCode}")}");
        }

        var version = FirstLine(run.Stdout, "?");
        return new NodeRuntimeReport(true, node, version, $"Node.js {version}");
    }

    private static string FirstLine(string text, string fallback)
    {
        var line = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
        if (string.IsNullOrWhiteSpace(line)) return fallback;
        return line.Length > 180 ? line[..180] + "…" : line;
    }
}
