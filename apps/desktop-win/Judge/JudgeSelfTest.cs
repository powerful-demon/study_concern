using System.Diagnostics;
using HongJiInn.Desktop.Data;

namespace HongJiInn.Desktop.Judge;

public sealed class JudgeSelfTestReport
{
    public bool Ok { get; set; }
    public string Summary { get; set; } = "(未运行)";
    public string Lang { get; set; } = "c";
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
/// 判题自检：C 覆盖 30 题、Python 覆盖 15 题（W13）、JavaScript 覆盖 15 题（W14）。验证每道题的参考解全过、
/// 每份错解都被拦下、0 误判，以及超时 / 截断 / 编译（语法）错误三条机制。
/// 只用种子里的已知正解与已知错解，不引入外部依赖。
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

    private const string PythonTimeoutCode = """
        while True:
            pass
        """;

    private const string PythonLargeOutputCode = """
        print("x" * 200000)
        """;

    private const string PythonCompileErrorCode = """
        def broken(:
            pass
        """;

    private const string JavaScriptTimeoutCode = """
        while (true) {
          // 死循环，用来验证 5 s 超时
        }
        """;

    private const string JavaScriptLargeOutputCode = """
        console.log("x".repeat(200000));
        """;

    private const string JavaScriptCompileErrorCode = """
        function broken( {
          return 1;
        }
        """;

    public static async Task<JudgeSelfTestReport> RunAsync(string lang = "c")
    {
        var langKey = string.Equals(lang, "python", StringComparison.OrdinalIgnoreCase) ? "python"
            : string.Equals(lang, "javascript", StringComparison.OrdinalIgnoreCase) ? "javascript"
            : "c";
        var isPython = langKey == "python";
        var isJavaScript = langKey == "javascript";
        var report = new JudgeSelfTestReport { Lang = langKey };
        var sw = Stopwatch.StartNew();
        var samples = SeedProblems.Samples.Where(s => string.Equals(s.Lang, langKey, StringComparison.OrdinalIgnoreCase)).ToArray();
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

            var reference = await JudgeService.JudgeAsync(sample.Id, sample.ReferenceCode, tests, lang);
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

            var wrong = await JudgeService.JudgeAsync(sample.Id, sample.WrongCode, tests, lang);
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
                $"judge-selftest {sample.Id} lang={lang} 正解={reference.Status}/{reference.PassedCount} " +
                $"错解={wrong.Status}#{wrong.FailedCase?.ToString() ?? "-"} mode={reference.Mode}");
        }

        var probe = samples[0];
        var timeoutCode = isPython ? PythonTimeoutCode : isJavaScript ? JavaScriptTimeoutCode : TimeoutCode;
        var largeCode = isPython ? PythonLargeOutputCode : isJavaScript ? JavaScriptLargeOutputCode : LargeOutputCode;
        var compileCode = isPython ? PythonCompileErrorCode : isJavaScript ? JavaScriptCompileErrorCode : CompileErrorCode;

        // 超时：5 s 内必须被强杀并判 timeout
        var timeout = await JudgeService.JudgeAsync(probe.Id, timeoutCode, LoadTests(probe.Id), lang);
        var timeoutOk = timeout.Status == "timeout" && timeout.FailedCase == 1;
        Logging.Write("run.log", $"judge-selftest 超时 lang={lang} status={timeout.Status} failedCase={timeout.FailedCase} ms={timeout.DurationMs}");
        if (!timeoutOk) report.Failures.Add($"超时机制异常：status={timeout.Status} failedCase={timeout.FailedCase}");

        // 截断：20 万字符输出必须截在 64 KB 并留下标记
        var large = await JudgeService.JudgeAsync(probe.Id, largeCode, LoadTests(probe.Id), lang);
        var largeCase = large.FirstFailure;
        var truncateOk = largeCase is not null
                         && largeCase.Actual.Contains("[输出已截断 64KB]", StringComparison.Ordinal)
                         && largeCase.Actual.Length <= RunResult.OutputLimit + 32;
        Logging.Write("run.log",
            $"judge-selftest 截断 lang={lang} ok={truncateOk} actual长度={largeCase?.Actual.Length ?? 0}");
        if (!truncateOk) report.Failures.Add("输出截断 64KB 机制异常");

        // 编译 / 语法错误：必须 status=error 且有输出
        var compile = await JudgeService.JudgeAsync(probe.Id, compileCode, LoadTests(probe.Id), lang);
        var compileOk = compile.Status == "error" && !string.IsNullOrWhiteSpace(compile.CompileOutput);
        Logging.Write("run.log", $"judge-selftest 编译错误 lang={lang} status={compile.Status} 输出长度={compile.CompileOutput.Length}");
        if (!compileOk) report.Failures.Add("编译/语法错误未被识别");

        report.Ok = report.Failures.Count == 0 && referencePassed == samples.Length && wrongRejected == samples.Length
                    && timeoutOk && truncateOk && compileOk;
        report.Summary =
            $"lang={lang} 正解 {referencePassed}/{samples.Length} · 错解拦下 {wrongRejected}/{samples.Length} · " +
            $"语法错误 {(compileOk ? 1 : 0)}/1 · 超时 {(timeoutOk ? 1 : 0)}/1 · 截断 {(truncateOk ? 1 : 0)}/1 · " +
            $"误判 {misjudged} · mode={report.SampleResult?.Mode ?? "?"} ms={sw.ElapsedMilliseconds}";
        if (report.Failures.Count > 0)
            report.Summary += $" · 失败: {string.Join("; ", report.Failures)}";

        Logging.Write("run.log", $"smoke judge-selftest {report.Summary}");
        // 冒烟断言用的 ASCII 行（smoke.cmd 只认 ASCII）
        var prefix = isPython ? "python-selftest" : isJavaScript ? "js-selftest" : "judge-selftest";
        Logging.Write("run.log",
            $"{prefix} total={samples.Length} ref={referencePassed} wrong={wrongRejected} " +
            $"misjudged={misjudged} timeout={(timeoutOk ? 1 : 0)} truncate={(truncateOk ? 1 : 0)} " +
            $"compile={(compileOk ? 1 : 0)} mode={report.SampleResult?.Mode ?? "?"} ms={sw.ElapsedMilliseconds}");
        return report;
    }

    private static List<JudgeTest> LoadTests(string problemId) =>
        Database.GetProblemTests(problemId)
            .Select(t => new JudgeTest(t.Order, t.Input, t.Expected, t.IsEdge))
            .ToList();

    /// <summary>
    /// v0.11 语言变体自检：每种语言抽一个「非原语言」变体，确认数据库里的变体代码真的能判题。
    /// 全量 100 个变体由内容脚本在构建时校验过；这里只验证应用侧的存储与运行时接线。
    /// </summary>
    public static async Task<JudgeSelfTestReport> RunVariantsAsync()
    {
        var picked = new[]
        {
            SeedProblems.Variants.FirstOrDefault(v => v.ProblemId == "js-binary-search" && v.Lang == "c"),
            SeedProblems.Variants.FirstOrDefault(v => v.ProblemId == "sum-1-to-n" && v.Lang == "python"),
            SeedProblems.Variants.FirstOrDefault(v => v.ProblemId == "py-two-sum" && v.Lang == "javascript"),
        }.Where(v => v is not null).Select(v => v!).ToArray();

        var report = new JudgeSelfTestReport { Lang = "mixed" };
        var sw = Stopwatch.StartNew();
        var passed = 0;
        var rejected = 0;
        var misjudged = 0;

        foreach (var variant in picked)
        {
            var tests = LoadTests(variant.ProblemId);
            if (tests.Count == 0)
            {
                misjudged++;
                report.Failures.Add($"{variant.ProblemId}/{variant.Lang}: 没有用例");
                continue;
            }

            var reference = await JudgeService.JudgeAsync(variant.ProblemId, variant.ReferenceCode, tests, variant.Lang);
            if (reference.Passed)
            {
                passed++;
                report.SampleResult ??= reference;
                report.SampleProblemId = variant.ProblemId;
            }
            else
            {
                misjudged++;
                report.Failures.Add($"{variant.ProblemId}/{variant.Lang}: 变体正解被判 {reference.Status}");
            }

            var wrong = await JudgeService.JudgeAsync(variant.ProblemId, variant.WrongCode, tests, variant.Lang);
            if (wrong.Passed || wrong.FailedCase is null)
            {
                misjudged++;
                report.Failures.Add($"{variant.ProblemId}/{variant.Lang}: 变体错解未被拦下");
            }
            else
            {
                rejected++;
            }

            Logging.Write("run.log",
                $"variant-selftest {variant.ProblemId}/{variant.Lang} 正解={reference.Status} 错解={wrong.Status}#{wrong.FailedCase}");
        }

        report.Ok = report.Failures.Count == 0 && passed == picked.Length && rejected == picked.Length;
        report.Summary =
            $"变体 {passed}/{picked.Length} · 错解拦下 {rejected}/{picked.Length} · 误判 {misjudged} · ms={sw.ElapsedMilliseconds}";
        Logging.Write("run.log", $"smoke variant-selftest {report.Summary}");
        Logging.Write("run.log",
            $"variant-selftest total={picked.Length} ref={passed} wrong={rejected} misjudged={misjudged} " +
            $"ms={sw.ElapsedMilliseconds}");
        return report;
    }
}
