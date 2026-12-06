using System.Diagnostics;
using HongJiInn.Desktop.Data;

namespace HongJiInn.Desktop.Judge;

public sealed class NodeLevelSelfTestReport
{
    public bool Ok { get; set; }
    public string Summary { get; set; } = "(未运行)";
    public List<string> Failures { get; } = [];
}

/// <summary>
/// W14：JavaScript 章 15 关的「可运行示例」自检——每段示例都真跑、与 expected_output 逐字比对。
/// 关卡文案与种子数据同源（SeedJavaScriptContent），不需要打开页面即可验收。
/// </summary>
public static class NodeLevelSelfTest
{
    public static async Task<NodeLevelSelfTestReport> RunAsync()
    {
        var report = new NodeLevelSelfTestReport();
        var sw = Stopwatch.StartNew();
        var levels = SeedJavaScriptContent.Levels;
        var passed = 0;
        var workDir = Path.Combine(AppContext.BaseDirectory, "work", "node-levels");
        try
        {
            Directory.CreateDirectory(workDir);
            foreach (var level in levels)
            {
                var run = await NodeRunner.RunAsync(level.Code, null, workDir, JudgeService.TimeoutMs);
                var ok = !run.TimedOut && run.ExitCode == 0
                         && Normalize(run.Stdout) == Normalize(level.ExpectedOutput);
                if (ok) passed++;
                else report.Failures.Add($"{level.Id}: exit={run.ExitCode} 期望={Shorten(level.ExpectedOutput)} 实际={Shorten(run.Stdout)}");
                Logging.Write("run.log",
                    $"node-level {level.Id} ok={ok} exit={run.ExitCode} mode={run.Mode} " +
                    $"输出={Shorten(run.Stdout)}");
            }
        }
        finally
        {
            try { Directory.Delete(workDir, true); } catch { /* 清理失败不影响验收 */ }
        }

        report.Ok = passed == levels.Length && report.Failures.Count == 0;
        report.Summary = $"Node 关卡示例 {passed}/{levels.Length} · ms={sw.ElapsedMilliseconds}"
                         + (report.Failures.Count > 0 ? $" · 失败: {string.Join("; ", report.Failures)}" : string.Empty);
        Logging.Write("run.log", $"smoke node-levels {report.Summary}");
        Logging.Write("run.log",
            $"node-levels total={levels.Length} passed={passed} failed={levels.Length - passed} mode=node");
        return report;
    }

    private static string Normalize(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd();

    private static string Shorten(string text)
    {
        var oneLine = text.Replace("\r\n", "\\n").Replace("\n", "\\n");
        return oneLine.Length <= 80 ? oneLine : oneLine[..80] + "…";
    }
}
