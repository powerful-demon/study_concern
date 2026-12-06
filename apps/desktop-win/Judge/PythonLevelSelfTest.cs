using System.Diagnostics;
using HongJiInn.Desktop.Data;

namespace HongJiInn.Desktop.Judge;

public sealed class PythonLevelSelfTestReport
{
    public bool Ok { get; set; }
    public string Summary { get; set; } = "(未运行)";
    public List<string> Failures { get; } = [];
}

/// <summary>
/// W13：Python 章 15 关的「可运行示例」自检——每段示例都真跑、与 expected_output 逐字比对。
/// 关卡文案与种子数据同源（SeedPythonContent），不需要打开页面即可验收。
/// </summary>
public static class PythonLevelSelfTest
{
    public static async Task<PythonLevelSelfTestReport> RunAsync()
    {
        var report = new PythonLevelSelfTestReport();
        var sw = Stopwatch.StartNew();
        var levels = SeedPythonContent.Levels;
        var passed = 0;
        var workDir = Path.Combine(AppContext.BaseDirectory, "work", "python-levels");
        try
        {
            Directory.CreateDirectory(workDir);
            foreach (var level in levels)
            {
                var run = await PythonRunner.RunAsync(level.Code, null, workDir, JudgeService.TimeoutMs);
                var ok = !run.TimedOut && run.ExitCode == 0
                         && Normalize(run.Stdout) == Normalize(level.ExpectedOutput);
                if (ok) passed++;
                else report.Failures.Add($"{level.Id}: exit={run.ExitCode} 期望={Shorten(level.ExpectedOutput)} 实际={Shorten(run.Stdout)}");
                Logging.Write("run.log",
                    $"python-level {level.Id} ok={ok} exit={run.ExitCode} mode={run.Mode} " +
                    $"输出={Shorten(run.Stdout)}");
            }
        }
        finally
        {
            try { Directory.Delete(workDir, true); } catch { /* 清理失败不影响验收 */ }
        }

        report.Ok = passed == levels.Length && report.Failures.Count == 0;
        report.Summary = $"Python 关卡示例 {passed}/{levels.Length} · ms={sw.ElapsedMilliseconds}"
                         + (report.Failures.Count > 0 ? $" · 失败: {string.Join("; ", report.Failures)}" : string.Empty);
        Logging.Write("run.log", $"smoke python-levels {report.Summary}");
        Logging.Write("run.log",
            $"python-levels total={levels.Length} passed={passed} failed={levels.Length - passed} mode=python");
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
