using System.Diagnostics;
using System.Text;

namespace HongJiInn.Desktop.Judge;

/// <summary>
/// W5 判题服务。参数固定按 LB-4：
/// <c>--network none --user 65534:65534 --read-only --memory 256m --cpus 1 --pids-limit 64</c>，
/// 单用例超时 5 s、输出截断 64 KB。
///
/// Docker 不可用（守护进程/权限/镜像/容器内编译失败）时不静默：
/// 结果里带 <see cref="JudgeResult.Note"/> 说明原因，再降级本机 gcc（LB-5）。
/// 判题与实验室共用 <see cref="ProcessRunner"/> 和 <see cref="RunResult"/>，两条链路行为一致。
/// </summary>
public static class JudgeService
{
    public const int TimeoutMs = 5000;
    public const int CompileTimeoutMs = 10000;
    public const string DockerUser = "65534:65534";

    /// <summary>
    /// 判题入口；lang = c（默认，Docker 优先）、python（W13，内置解释器）或 javascript（W14，内置 Node.js）。
    /// tests 来自 problem_test，按 sort_order。
    /// </summary>
    public static async Task<JudgeResult> JudgeAsync(
        string problemId,
        string code,
        IReadOnlyList<JudgeTest> tests,
        string lang = "c",
        CancellationToken ct = default)
    {
        if (string.Equals(lang, "python", StringComparison.OrdinalIgnoreCase))
            return await JudgePythonAsync(problemId, code, tests, ct);
        if (string.Equals(lang, "javascript", StringComparison.OrdinalIgnoreCase)
            || string.Equals(lang, "js", StringComparison.OrdinalIgnoreCase))
            return await JudgeJavaScriptAsync(problemId, code, tests, ct);

        var sw = Stopwatch.StartNew();
        if (tests.Count == 0)
            return Error(problemId, "题目没有判题用例", sw.ElapsedMilliseconds, "none");

        var report = await JudgeEnvironment.GetAsync();
        var workDir = Path.Combine(
            AppContext.BaseDirectory, "work", "judge",
            $"{Sanitize(problemId)}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(workDir, "tests"));
        await File.WriteAllTextAsync(Path.Combine(workDir, "main.c"), code, new UTF8Encoding(false), ct);
        foreach (var test in tests)
        {
            await File.WriteAllTextAsync(
                Path.Combine(workDir, "tests", $"{test.Order}.in"), test.Input, new UTF8Encoding(false), ct);
        }

        try
        {
            if (report.Mode == "docker")
            {
                var (dockerResult, fallbackReason) = await TryDockerAsync(problemId, workDir, tests, sw);
                if (dockerResult is not null) return dockerResult;

                Logging.Write("run.log", $"judge docker 降级本机 gcc: {fallbackReason}");
                return await LocalAsync(problemId, workDir, tests, sw,
                    $"Docker 不可用（{fallbackReason}）· 已降级本机 gcc（LB-5，不静默）");
            }

            if (report.Mode == "local")
            {
                return await LocalAsync(problemId, workDir, tests, sw,
                    $"Docker 不可用（{report.DockerStatus}）· 已降级本机 gcc（LB-5，不静默）");
            }

            return Error(problemId, "Docker 与本机 gcc 都不可用", sw.ElapsedMilliseconds, "none");
        }
        finally
        {
            try { Directory.Delete(workDir, true); } catch { /* 清理失败不影响判题结果 */ }
        }
    }

    /// <summary>Docker 路径；返回 null 表示 Docker 本身不可用，交给本机降级（fallbackReason 必填）。</summary>
    private static async Task<(JudgeResult? Result, string? FallbackReason)> TryDockerAsync(
        string problemId,
        string workDir,
        IReadOnlyList<JudgeTest> tests,
        Stopwatch sw)
    {
        var dockerExe = JudgeEnvironment.FindDocker();
        if (dockerExe is null) return (null, "找不到 docker 命令");

        var script = new StringBuilder();
        script.AppendLine("mkdir -p /work/tmp");
        script.AppendLine("export TMPDIR=/work/tmp");
        script.AppendLine("timeout -k 1s 10s gcc -std=c11 -O2 -Wall -fdiagnostics-color=never /work/main.c -o /work/main 2>/work/compile.err");
        script.AppendLine("echo $? > /work/compile.code");
        script.AppendLine("if [ \"$(cat /work/compile.code)\" != \"0\" ]; then exit 0; fi");
        foreach (var test in tests)
        {
            var n = test.Order;
            script.AppendLine($"start=$(date +%s%N)");
            script.AppendLine($"timeout -k 1s 5s /work/main < /work/tests/{n}.in > /work/tests/{n}.out 2> /work/tests/{n}.err");
            script.AppendLine($"rc=$?");
            script.AppendLine($"end=$(date +%s%N)");
            script.AppendLine($"echo $rc > /work/tests/{n}.code");
            script.AppendLine($"echo $(( (end-start)/1000000 )) > /work/tests/{n}.ms");
        }

        var args = new List<string>
        {
            "run", "--rm", "--network", "none",
            "--user", DockerUser, "--read-only",
            "--memory", "256m", "--cpus", "1", "--pids-limit", "64",
            "-v", $"{workDir}:/work",
            JudgeEnvironment.DockerImage,
            "sh", "-c", script.ToString(),
        };

        // 容器内 5 s/用例 + 编译 10 s，再多给 10 s 余量；容器层超时只可能是 Docker 本身出问题
        var waitMs = 20000 + tests.Count * 6000;
        var run = await ProcessRunner.RunAsync(dockerExe, args, null, null, waitMs, "docker");
        var runText = run.Text;

        if (run.TimedOut)
            return (null, $"Docker 判题超时（{waitMs / 1000} s 未返回）");

        if (IsInfrastructureFailure(run.ExitCode, runText))
            return (null, FirstLine(runText, $"docker run 退出码 {run.ExitCode}"));

        var compileCodePath = Path.Combine(workDir, "compile.code");
        if (!File.Exists(compileCodePath))
            return (null, FirstLine(runText, "容器没有产出 compile.code（卷不可写或镜像异常）"));

        var compileCode = ReadText(compileCodePath).Trim();
        if (!int.TryParse(compileCode, out var compileExit) || compileExit != 0)
        {
            var compileErr = ReadText(Path.Combine(workDir, "compile.err"));
            if (compileErr.Contains("Permission denied", StringComparison.OrdinalIgnoreCase))
                return (null, "容器内无法写入挂载目录（Permission denied）");
            if (compileExit == 124)
            {
                return (new JudgeResult
                {
                    ProblemId = problemId,
                    Status = "error",
                    Cases = [],
                    TotalCases = tests.Count,
                    Mode = "docker",
                    DurationMs = sw.ElapsedMilliseconds,
                    CompileOutput = "[编译超时 10 s]\n" + RunResult.Truncate(compileErr),
                    Note = "编译超过 10 s 被终止：检查是否 include 了异常大的文件。",
                }, null);
            }

            var output = RunResult.Truncate(string.IsNullOrWhiteSpace(compileErr) ? runText : compileErr);
            return (new JudgeResult
            {
                ProblemId = problemId,
                Status = "error",
                Cases = [],
                TotalCases = tests.Count,
                Mode = "docker",
                DurationMs = sw.ElapsedMilliseconds,
                CompileOutput = output,
                Note = "编译失败：先修掉编译错误，再看用例。",
            }, null);
        }

        var cases = new List<JudgeCaseResult>();
        int? failedCase = null;
        var failureStatus = "failed";
        foreach (var test in tests)
        {
            var n = test.Order;
            var codePath = Path.Combine(workDir, "tests", $"{n}.code");
            if (!File.Exists(codePath))
                return (null, $"容器没有产出用例 {n} 的退出码");

            var rawCode = ReadText(codePath).Trim();
            var exit = int.TryParse(rawCode, out var parsed) ? parsed : -1;
            var stdout = RunResult.Truncate(ReadText(Path.Combine(workDir, "tests", $"{n}.out")));
            var stderr = RunResult.Truncate(ReadText(Path.Combine(workDir, "tests", $"{n}.err")));
            var msText = ReadText(Path.Combine(workDir, "tests", $"{n}.ms")).Trim();
            var ms = long.TryParse(msText, out var parsedMs) ? parsedMs : 0;
            if (stderr.Contains("timeout: not found", StringComparison.OrdinalIgnoreCase)
                || stderr.Contains("not found: timeout", StringComparison.OrdinalIgnoreCase))
                return (null, "镜像内没有 timeout 命令");

            var timedOut = exit == 124;
            var passed = exit == 0 && Normalize(stdout) == Normalize(test.Expected);
            cases.Add(new JudgeCaseResult(
                n, test.IsEdge, test.Input, test.Expected, stdout, stderr, exit, ms, timedOut, passed));

            if (!passed)
            {
                failedCase = n;
                failureStatus = timedOut ? "timeout" : exit != 0 ? "error" : "failed";
                break;
            }
        }

        return (new JudgeResult
        {
            ProblemId = problemId,
            Status = cases.All(c => c.Passed) ? "passed" : failureStatus,
            Cases = cases,
            TotalCases = tests.Count,
            FailedCase = failedCase,
            Mode = "docker",
            DurationMs = sw.ElapsedMilliseconds,
        }, null);
    }

    /// <summary>
    /// W13 Python 判题：内置解释器逐用例执行，语法/导入错误单独算 error（CompileOutput 带 traceback）。
    /// 不走 Docker（Linux 容器加载不了 Windows cp312 二进制包），结果 Note 里明确写清。
    /// </summary>
    private static async Task<JudgeResult> JudgePythonAsync(
        string problemId,
        string code,
        IReadOnlyList<JudgeTest> tests,
        CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        if (tests.Count == 0)
            return Error(problemId, "题目没有判题用例", sw.ElapsedMilliseconds, "none", PythonRunner.RuntimeNote, "python");

        var python = PythonRuntime.FindPython();
        if (python is null)
        {
            return Error(problemId,
                "找不到 Python 运行时：安装目录 python\\python.exe 不存在，也没有 HONGJI_PYTHON / PATH 可用解释器。",
                sw.ElapsedMilliseconds, "none", PythonRunner.RuntimeNote, "python");
        }

        var workDir = Path.Combine(
            AppContext.BaseDirectory, "work", "judge",
            $"py-{Sanitize(problemId)}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workDir);
        await File.WriteAllTextAsync(Path.Combine(workDir, "main.py"), code, new UTF8Encoding(false), ct);

        try
        {
            var compile = await PythonRunner.CompileAsync(python, workDir, CompileTimeoutMs);
            if (compile is not null)
            {                if (compile.TimedOut)
                {
                    return new JudgeResult
                    {
                        ProblemId = problemId,
                        Status = "error",
                        Cases = [],
                        TotalCases = tests.Count,
                        Mode = "python",
                        Lang = "python",
                        DurationMs = sw.ElapsedMilliseconds,
                        CompileOutput = string.IsNullOrWhiteSpace(compile.Text) ? compile.Stderr : compile.Text,
                        Note = PythonRunner.RuntimeNote + "\n语法/导入检查超过 10 s 被终止：检查是否在顶层 import 了极慢的库。",
                    };
                }

                return new JudgeResult
                {
                    ProblemId = problemId,
                    Status = "error",
                    Cases = [],
                    TotalCases = tests.Count,
                    Mode = "python",
                    Lang = "python",
                    DurationMs = sw.ElapsedMilliseconds,
                    CompileOutput = string.IsNullOrWhiteSpace(compile.Stderr) ? compile.Text : compile.Stderr,
                    Note = PythonRunner.RuntimeNote + "\n语法/导入检查失败：先修好错误，再看用例。",
                };
            }

            // 先按需预热 pandas / FastAPI，避免第一个用例把 import 时间算进 5 s 超时
            await PythonRunner.WarmupAsync(python, workDir, code);

            var cases = new List<JudgeCaseResult>();
            int? failedCase = null;
            var failureStatus = "failed";
            foreach (var test in tests)
            {
                var caseSw = Stopwatch.StartNew();
                var run = await PythonRunner.RunCaseAsync(python, workDir, test.Input);
                caseSw.Stop();

                var passed = !run.TimedOut && run.ExitCode == 0
                             && Normalize(run.Stdout) == Normalize(test.Expected);
                cases.Add(new JudgeCaseResult(
                    test.Order, test.IsEdge, test.Input, test.Expected,
                    run.Stdout, run.Stderr, run.TimedOut ? 124 : run.ExitCode,
                    caseSw.ElapsedMilliseconds, run.TimedOut, passed));

                if (!passed)
                {
                    failedCase = test.Order;
                    failureStatus = run.TimedOut ? "timeout" : run.ExitCode != 0 ? "error" : "failed";
                    break;
                }
            }

            return new JudgeResult
            {
                ProblemId = problemId,
                Status = cases.All(c => c.Passed) ? "passed" : failureStatus,
                Cases = cases,
                TotalCases = tests.Count,
                FailedCase = failedCase,
                Mode = "python",
                Lang = "python",
                DurationMs = sw.ElapsedMilliseconds,
                Note = PythonRunner.RuntimeNote,
            };
        }
        finally
        {
            try { Directory.Delete(workDir, true); } catch { /* 清理失败不影响判题结果 */ }
        }
    }

    /// <summary>
    /// W14 JavaScript 判题：内置 Node.js 逐用例执行，语法错误单独算 error（CompileOutput 带 node --check 输出）。
    /// 不走 Docker（安装包已内置 node.exe；与 Python 轨道一致，本机执行更快），结果 Note 里明确写清。
    /// </summary>
    private static async Task<JudgeResult> JudgeJavaScriptAsync(
        string problemId,
        string code,
        IReadOnlyList<JudgeTest> tests,
        CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        if (tests.Count == 0)
            return Error(problemId, "题目没有判题用例", sw.ElapsedMilliseconds, "none", NodeRunner.RuntimeNote, "javascript");

        var node = NodeRuntime.FindNode();
        if (node is null)
        {
            return Error(problemId,
                "找不到 Node.js 运行时：安装目录 node\\node.exe 不存在，也没有 HONGJI_NODE / PATH 可用解释器。",
                sw.ElapsedMilliseconds, "none", NodeRunner.RuntimeNote, "javascript");
        }

        var workDir = Path.Combine(
            AppContext.BaseDirectory, "work", "judge",
            $"js-{Sanitize(problemId)}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workDir);
        await File.WriteAllTextAsync(Path.Combine(workDir, "main.js"), code, new UTF8Encoding(false), ct);

        try
        {
            var compile = await NodeRunner.CompileAsync(node, workDir, CompileTimeoutMs);
            if (compile is not null)
            {
                if (compile.TimedOut)
                {
                    return new JudgeResult
                    {
                        ProblemId = problemId,
                        Status = "error",
                        Cases = [],
                        TotalCases = tests.Count,
                        Mode = "node",
                        Lang = "javascript",
                        DurationMs = sw.ElapsedMilliseconds,
                        CompileOutput = string.IsNullOrWhiteSpace(compile.Text) ? compile.Stderr : compile.Text,
                        Note = NodeRunner.RuntimeNote + "\n语法检查超过 10 s 被终止：检查是否在顶层执行了极慢的代码。",
                    };
                }

                return new JudgeResult
                {
                    ProblemId = problemId,
                    Status = "error",
                    Cases = [],
                    TotalCases = tests.Count,
                    Mode = "node",
                    Lang = "javascript",
                    DurationMs = sw.ElapsedMilliseconds,
                    CompileOutput = string.IsNullOrWhiteSpace(compile.Stderr) ? compile.Text : compile.Stderr,
                    Note = NodeRunner.RuntimeNote + "\n语法检查失败：先修好错误，再看用例。",
                };
            }

            var cases = new List<JudgeCaseResult>();
            int? failedCase = null;
            var failureStatus = "failed";
            foreach (var test in tests)
            {
                var caseSw = Stopwatch.StartNew();
                var run = await NodeRunner.RunCaseAsync(node, workDir, test.Input);
                caseSw.Stop();

                var passed = !run.TimedOut && run.ExitCode == 0
                             && Normalize(run.Stdout) == Normalize(test.Expected);
                cases.Add(new JudgeCaseResult(
                    test.Order, test.IsEdge, test.Input, test.Expected,
                    run.Stdout, run.Stderr, run.TimedOut ? 124 : run.ExitCode,
                    caseSw.ElapsedMilliseconds, run.TimedOut, passed));

                if (!passed)
                {
                    failedCase = test.Order;
                    failureStatus = run.TimedOut ? "timeout" : run.ExitCode != 0 ? "error" : "failed";
                    break;
                }
            }

            return new JudgeResult
            {
                ProblemId = problemId,
                Status = cases.All(c => c.Passed) ? "passed" : failureStatus,
                Cases = cases,
                TotalCases = tests.Count,
                FailedCase = failedCase,
                Mode = "node",
                Lang = "javascript",
                DurationMs = sw.ElapsedMilliseconds,
                Note = NodeRunner.RuntimeNote,
            };
        }
        finally
        {
            try { Directory.Delete(workDir, true); } catch { /* 清理失败不影响判题结果 */ }
        }
    }

    private static async Task<JudgeResult> LocalAsync(
        string problemId,
        string workDir,
        IReadOnlyList<JudgeTest> tests,
        Stopwatch sw,
        string note)
    {
        var gcc = ProcessRunner.FindGcc();
        if (gcc is null)
            return Error(problemId, "找不到本机 gcc", sw.ElapsedMilliseconds, "none", note);

        var compilerEnv = ProcessRunner.CreateLocalCompilerEnvironment(workDir);
        var compile = await ProcessRunner.RunAsync(
            gcc,
            new[] { "-std=c11", "-O2", "-Wall", "-fdiagnostics-color=never", "main.c", "-o", "main.exe" },
            workDir, null, CompileTimeoutMs, environment: compilerEnv);
        if (compile.TimedOut)
            return Error(problemId, $"编译超时（{CompileTimeoutMs / 1000} s）", sw.ElapsedMilliseconds, "local", note);
        if (compile.ExitCode != 0)
        {
            return new JudgeResult
            {
                ProblemId = problemId,
                Status = "error",
                Cases = [],
                TotalCases = tests.Count,
                Mode = "local",
                DurationMs = sw.ElapsedMilliseconds,
                CompileOutput = RunResult.Truncate(compile.Text),
                Note = note + "\n编译失败：先修掉编译错误，再看用例。",
            };
        }

        var exe = Path.Combine(workDir, "main.exe");
        var cases = new List<JudgeCaseResult>();
        int? failedCase = null;
        var failureStatus = "failed";
        foreach (var test in tests)
        {
            var caseSw = Stopwatch.StartNew();
            var run = await ProcessRunner.RunAsync(
                exe, Array.Empty<string>(), workDir, test.Input, TimeoutMs, environment: compilerEnv);
            caseSw.Stop();

            var passed = !run.TimedOut && run.ExitCode == 0
                         && Normalize(run.Stdout) == Normalize(test.Expected);
            cases.Add(new JudgeCaseResult(
                test.Order, test.IsEdge, test.Input, test.Expected,
                run.Stdout, run.Stderr, run.TimedOut ? 124 : run.ExitCode,
                caseSw.ElapsedMilliseconds, run.TimedOut, passed));

            if (!passed)
            {
                failedCase = test.Order;
                failureStatus = run.TimedOut ? "timeout" : run.ExitCode != 0 ? "error" : "failed";
                break;
            }
        }

        return new JudgeResult
        {
            ProblemId = problemId,
            Status = cases.All(c => c.Passed) ? "passed" : failureStatus,
            Cases = cases,
            TotalCases = tests.Count,
            FailedCase = failedCase,
            Mode = "local",
            DurationMs = sw.ElapsedMilliseconds,
            Note = note,
        };
    }

    private static JudgeResult Error(
        string problemId,
        string message,
        long durationMs,
        string mode,
        string? note = null,
        string lang = "c") => new()
    {
        ProblemId = problemId,
        Status = "error",
        Cases = [],
        TotalCases = 0,
        Mode = mode,
        Lang = lang,
        DurationMs = durationMs,
        Note = note is null ? message : $"{note}\n{message}",
        CompileOutput = string.Empty,
    };

    /// <summary>
    /// Docker 命令存在但基础设施不可用（守护进程未启动 / 权限不足 / 镜像缺失）的失败特征。
    /// 判题与实验室「运行」共用，避免两条链路各写一份标记表导致降级失效（v0.11.3）。
    /// </summary>
    public static bool IsInfrastructureFailure(int exitCode, string text)
    {
        if (exitCode is 125 or 126 or 127) return true;
        foreach (var marker in new[]
                 {
                     "permission denied while trying to connect",
                     "cannot connect to the docker daemon",
                     "error during connect",
                     "no such image",
                     "pull access denied",
                     "docker: error response from daemon",
                     "failed to connect",
                     "is not recognized as an internal or external command",
                     "无法将",
                 })
        {
            if (text.Contains(marker, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static string ReadText(string path) =>
        File.Exists(path) ? File.ReadAllText(path) : string.Empty;

    private static string Normalize(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd();

    private static string FirstLine(string text, string fallback)
    {
        var line = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
        if (string.IsNullOrWhiteSpace(line)) return fallback;
        return line.Length > 180 ? line[..180] + "…" : line;
    }

    private static string Sanitize(string id)
    {
        var chars = id.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_').ToArray();
        var safe = new string(chars);
        return safe.Length == 0 ? "problem" : safe;
    }
}
