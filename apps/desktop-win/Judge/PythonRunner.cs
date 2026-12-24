using System.Text;

namespace HongJiInn.Desktop.Judge;

/// <summary>
/// W13 Python 执行器：实验室单次运行与判题逐用例执行共用，行为保持一致。
///
/// 为什么 Python 不走 Docker：判题镜像 gcc:13 是 Linux，而本机 pandas / pandas 依赖的
/// numpy / pydantic-core 是 Windows cp312 的二进制扩展，挂进 Linux 容器无法加载；
/// 安装包内置的就是 Windows 运行时，所以 Python 一律走「内置解释器 + 5 s 超时 + 64 KB 截断」，
/// 结果里明确标注（不静默）。C 语言仍按 LB-4 走 Docker 优先。
/// </summary>
public static class PythonRunner
{
    public const string RuntimeNote =
        "内置 Python（本机执行，每用例 5 s 超时、输出截断 64 KB；Python 暂不走 Docker 沙箱）";

    private static readonly Dictionary<string, string> PythonEnv = new()
    {
        ["PYTHONIOENCODING"] = "utf-8",
        ["PYTHONWARNINGS"] = "ignore",
        ["PYTHONDONTWRITEBYTECODE"] = "1",
    };

    /// <summary>内置 Python 的 tempfile 等模块同样使用独立的 workDir\tmp，不依赖继承的 TEMP/TMP。</summary>
    private static IReadOnlyDictionary<string, string> EnvironmentFor(string workDir) =>
        ProcessRunner.CreateLocalRuntimeEnvironment(workDir, PythonEnv);

    /// <summary>在 workDir 里写 main.py，先做语法检查，再跑一次（stdin 可选）。</summary>
    public static async Task<RunResult> RunAsync(
        string code,
        string? stdin,
        string workDir,
        int timeoutMs = JudgeService.TimeoutMs)
    {
        Directory.CreateDirectory(workDir);
        var python = PythonRuntime.FindPython();
        if (python is null)
            return new RunResult(-1, string.Empty, "找不到 Python 运行时（安装目录 python\\python.exe 不存在）", "none")
            {
                Note = RuntimeNote,
            };

        var source = Path.Combine(workDir, "main.py");
        await File.WriteAllTextAsync(source, code, new UTF8Encoding(false));

        var compile = await CompileAsync(python, workDir, timeoutMs: JudgeService.CompileTimeoutMs);
        if (compile is not null) return compile;

        await WarmupAsync(python, workDir, code);
        var run = await ProcessRunner.RunAsync(
            python, new[] { "-B", "main.py" }, workDir, stdin, timeoutMs, "python", EnvironmentFor(workDir));
        run.Note = RuntimeNote;
        return run;
    }

    /// <summary>
    /// 按需预热 pandas / FastAPI：Windows 上第一次 import pandas 可能要 2–4 s，
    /// 不预热会让「每个用例 5 s 超时」把一次正常判题误判成 timeout。
    /// 预热不计入用户代码的运行时间，只在判题/运行前做一次。
    /// </summary>
    public static async Task WarmupAsync(string python, string workDir, string code)
    {
        var modules = new List<string>();
        if (code.Contains("pandas", StringComparison.Ordinal)) modules.Add("pandas");
        if (code.Contains("fastapi", StringComparison.Ordinal) || code.Contains("pydantic", StringComparison.Ordinal))
        {
            modules.Add("fastapi");
            modules.Add("httpx");
        }
        if (modules.Count == 0) return;

        var script = "import " + string.Join(", ", modules);
        await ProcessRunner.RunAsync(
            python, new[] { "-B", "-W", "ignore", "-c", script }, workDir, null, 15000, "python", EnvironmentFor(workDir));
    }

    /// <summary>语法/导入阶段检查；返回 null 表示通过，否则返回带输出的 error 结果。</summary>
    public static async Task<RunResult?> CompileAsync(string python, string workDir, int timeoutMs)
    {
        const string compileScript =
            "import py_compile; py_compile.compile('main.py', doraise=True)";
        var compile = await ProcessRunner.RunAsync(
            python, new[] { "-B", "-c", compileScript }, workDir, null, timeoutMs, "python", EnvironmentFor(workDir));
        if (compile.TimedOut)
        {
            return new RunResult(124,
                string.Empty,
                $"[编译检查超时 {timeoutMs / 1000} s]\n{compile.Stderr}".Trim(),
                "python")
            {
                TimedOut = true,
                Note = RuntimeNote,
            };
        }

        if (compile.ExitCode != 0)
        {
            var output = string.IsNullOrWhiteSpace(compile.Stderr) ? compile.Text : compile.Stderr;
            return new RunResult(compile.ExitCode,
                compile.Stdout,
                RunResult.Truncate(output),
                "python")
            {
                Note = RuntimeNote,
            };
        }

        return null;
    }

    /// <summary>判题逐用例：main.py 已写入，只跑一个用例。</summary>
    public static async Task<RunResult> RunCaseAsync(string python, string workDir, string? stdin)
    {
        var run = await ProcessRunner.RunAsync(
            python, new[] { "-B", "main.py" }, workDir, stdin, JudgeService.TimeoutMs, "python", EnvironmentFor(workDir));
        run.Note = RuntimeNote;
        return run;
    }
}
