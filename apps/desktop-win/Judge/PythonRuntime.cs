namespace HongJiInn.Desktop.Judge;

/// <summary>Python 运行时体检结果（W13）：解释器版本与 pandas / FastAPI / httpx 是否可导入。</summary>
public sealed record PythonRuntimeReport(
    bool Found,
    string Path,
    string Version,
    bool Pandas,
    bool FastApi,
    bool Httpx,
    string Detail)
{
    public bool PackagesReady => Pandas && FastApi && Httpx;

    public string ShortLabel => !Found
        ? "未找到 Python"
        : PackagesReady
            ? $"Python {Version} · pandas/FastAPI 就绪"
            : $"Python {Version} · 缺包";

    public string Summary => !Found
        ? "内置 Python 缺失（安装包损坏或用了旧版本）"
        : $"{ShortLabel}（{Path}）";
}

/// <summary>
/// W13 内置 Python 运行时定位与体检。
///
/// 查找顺序：安装目录 _python\python.exe（安装包随附）→ 环境变量 HONGJI_PYTHON → PATH 上的 python.exe。
/// 安装包把运行时放在 app 目录下 python\，与桌面端 exe 同级；开发构建由 build.cmd 复制。
/// </summary>
public static class PythonRuntime
{
    private static PythonRuntimeReport? _cached;
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static PythonRuntimeReport? Cached => _cached;

    public static string BundledPythonPath =>
        Path.Combine(AppContext.BaseDirectory, "python", "python.exe");

    /// <summary>定位解释器；找不到返回 null。找不到时判题会显式报错，不会假装通过。</summary>
    public static string? FindPython()
    {
        var bundled = BundledPythonPath;
        if (File.Exists(bundled)) return bundled;

        var fromEnv = Environment.GetEnvironmentVariable("HONGJI_PYTHON");
        if (!string.IsNullOrWhiteSpace(fromEnv) && File.Exists(fromEnv)) return fromEnv;

        var onPath = ProcessRunner.FindExecutable("python.exe");
        // 微软商店的 python.exe 只是占位符，运行会弹商店；不作为可用运行时
        if (onPath is not null && !onPath.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase))
            return onPath;

        return null;
    }

    public static async Task<PythonRuntimeReport> GetAsync()
    {
        if (_cached is not null) return _cached;
        return await RefreshAsync();
    }

    public static async Task<PythonRuntimeReport> RefreshAsync()
    {
        await Gate.WaitAsync();
        try
        {
            var report = await CheckAsync();
            _cached = report;
            Logging.Write("run.log",
                $"python-runtime: found={report.Found} version={report.Version} " +
                $"pandas={report.Pandas} fastapi={report.FastApi} httpx={report.Httpx} " +
                $"path={report.Path}");
            return report;
        }
        finally
        {
            Gate.Release();
        }
    }

    private static async Task<PythonRuntimeReport> CheckAsync()
    {
        var python = FindPython();
        if (python is null)
        {
            return new PythonRuntimeReport(false, string.Empty, string.Empty, false, false, false,
                "没有找到 python.exe（安装目录 python\\python.exe / HONGJI_PYTHON / PATH 都没有）");
        }

        const string probe = """
            import sys
            from importlib.util import find_spec
            print(sys.version.split()[0])
            for name in ("pandas", "fastapi", "httpx"):
                print("1" if find_spec(name) else "0")
            """;

        var run = await ProcessRunner.RunAsync(
            python,
            new[] { "-B", "-W", "ignore", "-c", probe },
            null, null, 8000, "python",
            new Dictionary<string, string> { ["PYTHONIOENCODING"] = "utf-8", ["PYTHONWARNINGS"] = "ignore" });

        if (run.TimedOut || run.ExitCode != 0)
        {
            return new PythonRuntimeReport(false, python, string.Empty, false, false, false,
                $"python 探测失败：{FirstLine(run.Text, $"退出码 {run.ExitCode}")}");
        }

        var lines = run.Stdout.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim()).ToArray();
        var version = lines.Length > 0 ? lines[0] : "?";
        bool Has(int index) => lines.Length > index && lines[index] == "1";

        var pandas = Has(1);
        var fastapi = Has(2);
        var httpx = Has(3);
        var detail = $"Python {version} · pandas={pandas} fastapi={fastapi} httpx={httpx}";
        return new PythonRuntimeReport(true, python, version, pandas, fastapi, httpx, detail);
    }

    private static string FirstLine(string text, string fallback)
    {
        var line = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
        if (string.IsNullOrWhiteSpace(line)) return fallback;
        return line.Length > 180 ? line[..180] + "…" : line;
    }
}
