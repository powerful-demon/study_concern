using System.Text;

namespace HongJiInn.Desktop.Judge;

/// <summary>
/// W14 JavaScript 执行器：实验室单次运行与判题逐用例执行共用，行为保持一致。
///
/// Node.js 是跨平台运行时，理论上可以进 Docker；但安装包已经内置了 node.exe（干净 Windows 免装 Node），
/// 本机执行比每次拉容器快一个量级，也与 Python 轨道一致：内置解释器 + 5 s 超时 + 64 KB 截断，
/// 结果里明确标注（不静默）。C 语言仍按 LB-4 走 Docker 优先。
/// </summary>
public static class NodeRunner
{
    public const string RuntimeNote =
        "内置 Node.js（本机执行，每用例 5 s 超时、输出截断 64 KB；JavaScript 暂不走 Docker 沙箱）";

    private static readonly Dictionary<string, string> NodeEnv = new()
    {
        ["NODE_NO_WARNINGS"] = "1",
        ["NO_COLOR"] = "1",
        // 第三方库装在 app\node\node_modules（build.cmd / 安装包复制），NODE_PATH 让判题目录里的 main.js 也能 require
        ["NODE_PATH"] = Path.Combine(AppContext.BaseDirectory, "node", "node_modules"),
    };

    /// <summary>TEMP/TMP 指向每次运行的 workDir\tmp：Node 的 os.tmpdir() 与 mkdtempSync 也继承它。</summary>
    private static IReadOnlyDictionary<string, string> EnvironmentFor(string workDir) =>
        ProcessRunner.CreateLocalRuntimeEnvironment(workDir, NodeEnv);

    /// <summary>在 workDir 里写 main.js，先做语法检查，再跑一次（stdin 可选）。</summary>
    public static async Task<RunResult> RunAsync(
        string code,
        string? stdin,
        string workDir,
        int timeoutMs = JudgeService.TimeoutMs)
    {
        Directory.CreateDirectory(workDir);
        var node = NodeRuntime.FindNode();
        if (node is null)
            return new RunResult(-1, string.Empty, "找不到 Node.js 运行时（安装目录 node\\node.exe 不存在）", "none")
            {
                Note = RuntimeNote,
            };

        var source = Path.Combine(workDir, "main.js");
        await File.WriteAllTextAsync(source, code, new UTF8Encoding(false));

        var compile = await CompileAsync(node, workDir, JudgeService.CompileTimeoutMs);
        if (compile is not null) return compile;

        var run = await ProcessRunner.RunAsync(
            node, new[] { "main.js" }, workDir, stdin, timeoutMs, "node", EnvironmentFor(workDir));
        run.Note = RuntimeNote;
        return run;
    }

    /// <summary>语法检查：node --check main.js；返回 null 表示通过，否则返回带输出的 error 结果。</summary>
    public static async Task<RunResult?> CompileAsync(string node, string workDir, int timeoutMs)
    {
        var compile = await ProcessRunner.RunAsync(
            node, new[] { "--check", "main.js" }, workDir, null, timeoutMs, "node", EnvironmentFor(workDir));
        if (compile.TimedOut)
        {
            return new RunResult(124,
                string.Empty,
                $"[语法检查超时 {timeoutMs / 1000} s]\n{compile.Stderr}".Trim(),
                "node")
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
                "node")
            {
                Note = RuntimeNote,
            };
        }

        return null;
    }

    /// <summary>判题逐用例：main.js 已写入，只跑一个用例。</summary>
    public static async Task<RunResult> RunCaseAsync(string node, string workDir, string? stdin)
    {
        var run = await ProcessRunner.RunAsync(
            node, new[] { "main.js" }, workDir, stdin, JudgeService.TimeoutMs, "node", EnvironmentFor(workDir));
        run.Note = RuntimeNote;
        return run;
    }
}
