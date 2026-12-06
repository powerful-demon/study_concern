using System.Diagnostics;
using HongJiInn.Desktop.Data;

namespace HongJiInn.Desktop.Judge;

public sealed class JudgeSelfTestReport
{
    public bool Ok { get; set; }
    public string Summary { get; set; } = "(未运行)";
    public List<string> Failures { get; } = [];

    /// <summary>第一道样例题的「正解通过」结果，冒烟时用来验证判题结果页渲染。</summary>
    public JudgeResult? SampleResult { get; set; }
    public string SampleCode { get; set; } = string.Empty;
    public string SampleProblemId { get; set; } = string.Empty;

    /// <summary>第一道样例题的「错解失败」结果，冒烟时验证失败块（期望 vs 实际）。</summary>
    public JudgeResult? SampleFailureResult { get; set; }
    public string SampleFailureCode { get; set; } = string.Empty;
}

/// <summary>
/// 判题自检（W9 起覆盖正式 30 题）：验证每道题的参考解全过、每份错解都被拦下、0 误判，
/// 以及超时 / 截断 / 编译错误三条机制。
/// 只用种子里的已知正解与已知错解，不引入外部依赖；正常桌面会自动走 Docker（若环境就绪）。
/// </summary>
public static class JudgeSelfTest
{
    private const string TimeoutCode = """
        #include <stdio.h>

        volatile int keep_running = 1;

        int main(void) {
            while (keep_running) {
                /* 死循环，用来验证 5 s 超时 */
            }
            return 0;
        }
        """;

    private const string LargeOutputCode = """
        #include <stdio.h>

        int main(void) {
            for (int i = 0; i < 200000; i++) putchar('x');
            putchar('\n');
            return 0;
        }
        """;

    private const string CompileErrorCode = """
        #include <stdio.h>

        int main(void) {
            return this_identifier_does_not_exist;
        }
        """;

    public static async Task<JudgeSelfTestReport> RunAsync()
    {
        var report = new JudgeSelfTestReport();
        var sw = Stopwatch.StartNew();
        var samples = SeedProblems.Samples;
        var referencePassed = 0;
        var wrongRejected = 0;
        var misjudged = 0;

        foreach (var sample in samples)
        {
            var tests = LoadTests(sample.Id);
            if (tests.Count == 0)
            {
                report.Failures.Add($"{sample.Id}: 数据库里没有用例");
                misjudged++;
                continue;
            }

            var reference = await JudgeService.JudgeAsync(sample.Id, sample.ReferenceCode, tests);
            if (reference.Passed)
            {
                referencePassed++;
                report.SampleResult ??= reference;
                if (string.IsNullOrEmpty(report.SampleCode))
                {
                    report.SampleCode = sample.ReferenceCode;
                    report.SampleProblemId = sample.Id;
                }
            }
            else
            {
                misjudged++;
                report.Failures.Add($"{sample.Id}: 正解被判 {reference.Status}（首个失败 #{reference.FailedCase}）");
            }

            var wrong = await JudgeService.JudgeAsync(sample.Id, sample.WrongCode, tests);
            if (wrong.Passed)
            {
                misjudged++;
                report.Failures.Add($"{sample.Id}: 错解被误判为通过");
            }
            else if (wrong.FailedCase is null)
            {
                misjudged++;
                report.Failures.Add($"{sample.Id}: 错解未定位到失败用例（status={wrong.Status}）");
            }
            else
            {
                wrongRejected++;
                if (report.SampleFailureResult is null)
                {
                    report.SampleFailureResult = wrong;
                    report.SampleFailureCode = sample.WrongCode;
                }
            }

            Logging.Write("run.log",
                $"judge-selftest {sample.Id} 正解={reference.Status}/{reference.PassedCount} " +
                $"错解={wrong.Status}#{wrong.FailedCase?.ToString() ?? "-"} mode={reference.Mode}");
        }

        // 超时：5 s 内必须被强杀并判 timeout
        var timeoutTests = LoadTests(samples[0].Id);
        var timeout = await JudgeService.JudgeAsync(samples[0].Id, TimeoutCode, timeoutTests);
        var timeoutOk = timeout.Status == "timeout" && timeout.FailedCase == 1;
        Logging.Write("run.log", $"judge-selftest 超时 status={timeout.Status} failedCase={timeout.FailedCase} ms={timeout.DurationMs}");
        if (!timeoutOk) report.Failures.Add($"超时机制异常：status={timeout.Status} failedCase={timeout.FailedCase}");

        // 截断：20 万字符输出必须截在 64 KB 并留下标记
        var large = await JudgeService.JudgeAsync(samples[0].Id, LargeOutputCode, LoadTests(samples[0].Id));
        var largeCase = large.FirstFailure;
        var truncateOk = largeCase is not null
                         && largeCase.Actual.Contains("[输出已截断 64KB]", StringComparison.Ordinal)
                         && largeCase.Actual.Length <= RunResult.OutputLimit + 32;
        Logging.Write("run.log",
            $"judge-selftest 截断 ok={truncateOk} actual长度={largeCase?.Actual.Length ?? 0}");
        if (!truncateOk) report.Failures.Add("输出截断 64KB 机制异常");

        // 编译错误：必须 status=error 且有编译器输出
        var compile = await JudgeService.JudgeAsync(samples[0].Id, CompileErrorCode, LoadTests(samples[0].Id));
        var compileOk = compile.Status == "error" && !string.IsNullOrWhiteSpace(compile.CompileOutput);
        Logging.Write("run.log", $"judge-selftest 编译错误 status={compile.Status} 输出长度={compile.CompileOutput.Length}");
        if (!compileOk) report.Failures.Add("编译错误未被识别");

        report.Ok = report.Failures.Count == 0 && referencePassed == samples.Length && wrongRejected == samples.Length
                    && timeoutOk && truncateOk && compileOk;
        report.Summary =
            $"正解 {referencePassed}/{samples.Length} · 错解拦下 {wrongRejected}/{samples.Length} · " +
            $"编译错误 {(compileOk ? 1 : 0)}/1 · 超时 {(timeoutOk ? 1 : 0)}/1 · 截断 {(truncateOk ? 1 : 0)}/1 · " +
            $"误判 {misjudged} · mode={report.SampleResult?.Mode ?? "?"} ms={sw.ElapsedMilliseconds}";
        if (report.Failures.Count > 0)
            report.Summary += $" · 失败: {string.Join("; ", report.Failures)}";

        Logging.Write("run.log", $"smoke judge-selftest {report.Summary}");
        // W9 冒烟断言用的 ASCII 行（smoke.cmd 只认 ASCII）
        Logging.Write("run.log",
            $"judge-selftest total={samples.Length} ref={referencePassed} wrong={wrongRejected} " +
            $"misjudged={misjudged} timeout={(timeoutOk ? 1 : 0)} truncate={(truncateOk ? 1 : 0)} " +
            $"compile={(compileOk ? 1 : 0)} mode={report.SampleResult?.Mode ?? "?"} ms={sw.ElapsedMilliseconds}");
        return report;
    }

    private static List<JudgeTest> LoadTests(string problemId) =>
        Database.GetProblemTests(problemId)
            .Select(t => new JudgeTest(t.Order, t.Input, t.Expected, t.IsEdge))
            .ToList();
}
