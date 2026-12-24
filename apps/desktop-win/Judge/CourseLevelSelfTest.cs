using System.Diagnostics;
using HongJiInn.Desktop.Data;

namespace HongJiInn.Desktop.Judge;

public sealed class CourseLevelSelfTestReport
{
    public bool Ok { get; set; }
    public string Summary { get; set; } = "(未运行)";
    public int C { get; set; }
    public int Python { get; set; }
    public int JavaScript { get; set; }
    public List<string> Failures { get; } = [];
}

/// <summary>
/// v0.8 长课自检：把 60 章的「动手实验」用真实运行时各跑一遍，与 DemoExpected 逐字比对。
/// C 用本机 gcc 编译（与判题降级链路一致），Python 用内置解释器，JavaScript 用内置 Node.js。
/// 这只在开发冒烟里跑，不进入用户路径。
/// </summary>
public static class CourseLevelSelfTest
{
    public static async Task<CourseLevelSelfTestReport> RunAsync()
    {
        var report = new CourseLevelSelfTestReport();
        var sw = Stopwatch.StartNew();
        var workRoot = Path.Combine(AppContext.BaseDirectory, "work", "course-levels");
        try
        {
            Directory.CreateDirectory(workRoot);
            foreach (var chapter in SeedCourseContent.Chapters)
            {
                var caseDir = Path.Combine(workRoot, chapter.Prefix + chapter.Index.ToString("00"));
                Directory.CreateDirectory(caseDir);
                var ok = false;
                var actual = string.Empty;
                var mode = "?";
                var ms = 0L;
                try
                {
                    if (chapter.Lang == "c")
                    {
                        (ok, actual, ms) = await RunCAsync(chapter, caseDir);
                        mode = "local";
                    }
                    else if (chapter.Lang == "python")
                    {
                        var run = await PythonRunner.RunAsync(chapter.DemoCode, null, caseDir, 15000);
                        actual = run.Stdout;
                        ok = !run.TimedOut && run.ExitCode == 0
                             && Normalize(actual) == Normalize(chapter.DemoExpected);
                        mode = "python";
                        ms = 0;
                    }
                    else
                    {
                        var run = await NodeRunner.RunAsync(chapter.DemoCode, null, caseDir, 10000);
                        actual = run.Stdout;
                        ok = !run.TimedOut && run.ExitCode == 0
                             && Normalize(actual) == Normalize(chapter.DemoExpected);
                        mode = "node";
                        ms = 0;
                    }
                }
                catch (Exception ex)
                {
                    actual = ex.Message;
                }

                if (chapter.Lang == "c") report.C += ok ? 1 : 0;
                else if (chapter.Lang == "python") report.Python += ok ? 1 : 0;
                else report.JavaScript += ok ? 1 : 0;

                if (!ok)
                {
                    report.Failures.Add($"{chapter.Key}: 期望={Shorten(chapter.DemoExpected)} 实际={Shorten(actual)}");
                }
                Logging.Write("run.log",
                    $"course-level {chapter.Key} lang={chapter.Lang} ok={ok} mode={mode} " +
                    $"期望={Shorten(chapter.DemoExpected)} 实际={Shorten(actual)}");
                try { Directory.Delete(caseDir, true); } catch { /* 清理失败不影响验收 */ }
            }
        }
        finally
        {
            try { Directory.Delete(workRoot, true); } catch { /* 清理失败不影响验收 */ }
        }

        var total = SeedCourseContent.Chapters.Length;
        var passed = report.C + report.Python + report.JavaScript;
        report.Ok = passed == total && report.Failures.Count == 0;
        report.Summary = $"长课实验 {passed}/{total}（C {report.C}/20 · Python {report.Python}/20 · JavaScript {report.JavaScript}/20）· ms={sw.ElapsedMilliseconds}"
                         + (report.Failures.Count > 0 ? $" · 失败: {string.Join("; ", report.Failures.Take(8))}" : string.Empty);
        Logging.Write("run.log", $"smoke course-levels {report.Summary}");
        Logging.Write("run.log",
            $"course-levels total={total} passed={passed} failed={total - passed} " +
            $"c={report.C} py={report.Python} js={report.JavaScript} ms={sw.ElapsedMilliseconds}");
        return report;
    }

    private static async Task<(bool Ok, string Output, long Ms)> RunCAsync(SeedCourseContent.Chapter chapter, string dir)
    {
        var gcc = ProcessRunner.FindGcc();
        if (gcc is null) return (false, "找不到本机 gcc", 0);
        var src = Path.Combine(dir, "main.c");
        await File.WriteAllTextAsync(src, chapter.DemoCode + "\n", new System.Text.UTF8Encoding(false));
        var exe = Path.Combine(dir, "main.exe");
        var sw = Stopwatch.StartNew();
        var compilerEnv = ProcessRunner.CreateLocalCompilerEnvironment(dir);
        var compile = await ProcessRunner.RunAsync(
            gcc, new[] { "-std=c2x", "-O0", "-w", "main.c", "-o", "main.exe", "-lm" },
            dir, null, 20000, environment: compilerEnv);
        if (compile.ExitCode != 0)
        {
            var fallback = await ProcessRunner.RunAsync(
                gcc, new[] { "-std=c11", "-O0", "-w", "main.c", "-o", "main.exe", "-lm" },
                dir, null, 20000, environment: compilerEnv);
            if (fallback.ExitCode != 0)
                return (false, fallback.Text, sw.ElapsedMilliseconds);
        }

        var run = await ProcessRunner.RunAsync(exe, Array.Empty<string>(), dir, null, 10000, environment: compilerEnv);
        sw.Stop();
        var ok = !run.TimedOut && run.ExitCode == 0 && Normalize(run.Stdout) == Normalize(chapter.DemoExpected);
        return (ok, run.Stdout, sw.ElapsedMilliseconds);
    }

    private static string Normalize(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd();

    private static string Shorten(string text)
    {
        var oneLine = text.Replace("\r\n", "\\n").Replace("\n", "\\n");
        return oneLine.Length <= 100 ? oneLine : oneLine[..100] + "…";
    }
}
