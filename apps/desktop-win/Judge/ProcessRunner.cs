using System.Diagnostics;
using System.Text;

namespace HongJiInn.Desktop.Judge;

/// <summary>
/// 一次进程运行的结果（实验室「运行」与判题服务共用）。
/// Stdout 用于判题比对，Stderr 用于报错；Text 是两者拼接，供界面直接显示。
/// 输出按 LB-4 截断 64 KB，超时由调用方指定（判题 / 单次运行固定 5 s）。
/// </summary>
public sealed class RunResult
{
    public const int OutputLimit = 64 * 1024;

    public RunResult(int exitCode, string stdout, string stderr, string mode)
    {
        ExitCode = exitCode;
        Stdout = stdout;
        Stderr = stderr;
        Mode = mode;
    }

    public int ExitCode { get; }

    public string Stdout { get; }

    public string Stderr { get; }

    /// <summary>local / docker / none。</summary>
    public string Mode { get; set; }

    public bool TimedOut { get; init; }

    /// <summary>降级 / 基础设施原因，显示在结果前面（不静默）。</summary>
    public string? Note { get; set; }

    public string Text
    {
        get
        {
            var parts = new[] { Stdout, Stderr }.Where(p => !string.IsNullOrWhiteSpace(p)).ToArray();
            return parts.Length == 0 ? string.Empty : string.Join("\n", parts).Trim();
        }
    }

    public static string Truncate(string text)
    {
        if (text.Length <= OutputLimit) return text;
        return text[..OutputLimit] + "\n[输出已截断 64KB]";
    }
}

/// <summary>
/// 启动一个进程并收集 stdout/stderr（可选 stdin），带超时强杀。
/// 实验室和判题都用它，避免两条链路各写一份、行为不一致。
/// </summary>
public static class ProcessRunner
{
    public static async Task<RunResult> RunAsync(
        string exe,
        IEnumerable<string> args,
        string? workDir,
        string? stdin,
        int timeoutMs,
        string mode = "local",
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var psi = new ProcessStartInfo(exe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false),
            // 注意不能用 Encoding.UTF8：它会带 BOM，写到子进程 stdin 会把第一行弄坏
            StandardInputEncoding = new UTF8Encoding(false),
        };
        if (!string.IsNullOrWhiteSpace(workDir)) psi.WorkingDirectory = workDir;
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        if (environment is not null)
        {
            foreach (var (key, value) in environment) psi.Environment[key] = value;
        }

        try
        {
            using var process = Process.Start(psi);
            if (process is null) return new RunResult(-1, string.Empty, "进程启动失败：Process.Start 返回 null", mode);

            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();

            if (stdin is not null)
            {
                try
                {
                    await process.StandardInput.WriteAsync(stdin);
                    process.StandardInput.Close();
                }
                catch (IOException)
                {
                    // 程序提前退出、不再读 stdin 是常见情况，不影响退出码与输出
                }
            }
            else
            {
                try { process.StandardInput.Close(); } catch (IOException) { }
            }

            using var cts = new CancellationTokenSource(timeoutMs);
            try
            {
                await process.WaitForExitAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { /* 已退出 */ }
                var partialOut = await SafeResultAsync(stdoutTask);
                var partialErr = await SafeResultAsync(stderrTask);
                return new RunResult(124, RunResult.Truncate(partialOut),
                    RunResult.Truncate($"{partialErr}\n[超时 {timeoutMs} ms]".Trim()), mode)
                {
                    TimedOut = true,
                };
            }

            var stdout = await SafeResultAsync(stdoutTask);
            var stderr = await SafeResultAsync(stderrTask);
            return new RunResult(process.ExitCode, RunResult.Truncate(stdout), RunResult.Truncate(stderr), mode);
        }
        catch (Exception ex)
        {
            return new RunResult(-1, string.Empty, $"进程启动失败：{ex.Message}", mode);
        }
    }

    private static async Task<string> SafeResultAsync(Task<string> task)
    {
        try
        {
            return await task.WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// 给本机 gcc 一个随工作目录创建、调用进程确定可写的临时目录。
    /// 不依赖继承的 TEMP/TMP：部分 Windows 会话里父进程能写用户临时目录，
    /// 编译器子进程却会报 "Cannot create temporary file ...: Permission denied"。
    /// </summary>
    public static IReadOnlyDictionary<string, string> CreateLocalCompilerEnvironment(string workDir) =>
        CreateLocalRuntimeEnvironment(workDir);

    /// <summary>
    /// 本机运行时（gcc、内置 Node.js、内置 Python、编译出的本机程序）共用的子进程环境：
    /// 保留节点/解释器的原有设置，同时把 TEMP/TMP/TMPDIR 指向 workDir\tmp。
    /// Windows 的 Node os.tmpdir() 也会读 TEMP/TMP，权限异常时会 EPERM（例如 js.node-02 的 mkdtempSync）。
    /// </summary>
    public static IReadOnlyDictionary<string, string> CreateLocalRuntimeEnvironment(
        string workDir, IReadOnlyDictionary<string, string>? overrides = null)
    {
        var tempDir = Path.Combine(Path.GetFullPath(workDir), "tmp");
        Directory.CreateDirectory(tempDir);
        var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (overrides is not null)
        {
            foreach (var (key, value) in overrides) environment[key] = value;
        }
        environment["TEMP"] = tempDir;
        environment["TMP"] = tempDir;
        environment["TMPDIR"] = tempDir;
        return environment;
    }

    /// <summary>本机 gcc：优先 PATH，再找 MSYS2 / MinGW 常见安装位置。</summary>
    public static string? FindGcc() => FindExecutable(
        "gcc.exe",
        @"C:\msys64\ucrt64\bin\gcc.exe",
        @"C:\msys64\mingw64\bin\gcc.exe",
        @"C:\mingw64\bin\gcc.exe");

    /// <summary>在 PATH 与常见安装目录里找一个可执行文件；找不到返回 null。</summary>
    public static string? FindExecutable(string name, params string[] extraCandidates)
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in path.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim('"'), name);
                if (File.Exists(candidate)) return candidate;
            }
            catch { /* 非法 PATH 项，跳过 */ }
        }

        foreach (var candidate in extraCandidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate)) return candidate;
        }
        return null;
    }
}
