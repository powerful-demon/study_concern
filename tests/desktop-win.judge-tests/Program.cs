using System.Text;
using HongJiInn.Desktop.Judge;

namespace HongJiInn.Desktop.Tests;

/// <summary>
/// 本机 gcc 回归：继承的 TEMP/TMP 不可用时，编译器必须改用工作目录内由应用创建的临时目录。
/// 负控先故意不传环境（应失败），再传生产 helper 返回的环境（应编译并运行成功）。
/// </summary>
internal static class Program
{
    private static int _passed;

    private static async Task<int> Main()
    {
        var gcc = ProcessRunner.FindGcc();
        if (gcc is null)
        {
            Console.Error.WriteLine("[FAIL] 找不到本机 gcc，无法验证本机编译降级路径");
            return 2;
        }

        var tempRoot = Path.Combine(Path.GetTempPath(), "hongji-judge-tests-" + Guid.NewGuid().ToString("N"));
        var workDir = Path.Combine(tempRoot, "work");
        Directory.CreateDirectory(workDir);
        var oldTemp = Environment.GetEnvironmentVariable("TEMP");
        var oldTmp = Environment.GetEnvironmentVariable("TMP");
        var oldTmpDir = Environment.GetEnvironmentVariable("TMPDIR");
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(workDir, "main.c"),
                "#include <stdio.h>\nint main(void) { printf(\"%d\\n\", 5050); return 0; }\n",
                new UTF8Encoding(false));
            var compilerArgs = new[] { "-std=c11", "-O2", "-Wall", "-fdiagnostics-color=never", "main.c", "-o", "main.exe" };

            // 负控：父进程 TEMP/TMP/TMPDIR 指向不存在的目录，且不传新环境，gcc 必须暴露失败。
            var unusableTemp = Path.Combine(tempRoot, "missing-temp");
            Environment.SetEnvironmentVariable("TEMP", unusableTemp);
            Environment.SetEnvironmentVariable("TMP", unusableTemp);
            Environment.SetEnvironmentVariable("TMPDIR", unusableTemp);
            var legacy = await ProcessRunner.RunAsync(gcc, compilerArgs, workDir, null, 10000);
            Check(legacy.ExitCode != 0 && !legacy.TimedOut,
                "negative control: gcc fails without a usable temp directory");

            var compilerEnv = ProcessRunner.CreateLocalCompilerEnvironment(workDir);
            var expectedTemp = Path.Combine(Path.GetFullPath(workDir), "tmp");
            Check(compilerEnv.TryGetValue("TEMP", out var temp) && temp == expectedTemp, "TEMP points into the work directory");
            Check(compilerEnv.TryGetValue("TMP", out var tmp) && tmp == expectedTemp, "TMP points into the work directory");
            Check(compilerEnv.TryGetValue("TMPDIR", out var tmpDir) && tmpDir == expectedTemp, "TMPDIR points into the work directory");
            Check(Directory.Exists(expectedTemp), "compiler temp directory is created");

            // Node/Python 等运行时设置必须保留，同时临时目录仍被重定向（不依赖父进程的 TEMP/TMP）。
            var runtimeEnv = ProcessRunner.CreateLocalRuntimeEnvironment(workDir, new Dictionary<string, string>
            {
                ["NODE_PATH"] = @"C:\example\node_modules",
                ["TEMP"] = unusableTemp,
            });
            Check(runtimeEnv.TryGetValue("NODE_PATH", out var nodePath) && nodePath == @"C:\example\node_modules",
                "runtime-specific environment variables are preserved");
            Check(runtimeEnv.TryGetValue("TEMP", out var runtimeTemp) && runtimeTemp == expectedTemp,
                "runtime overrides cannot reintroduce an unusable TEMP");

            var compile = await ProcessRunner.RunAsync(
                gcc, compilerArgs, workDir, null, 10000, environment: compilerEnv);
            Check(compile.ExitCode == 0 && !compile.TimedOut,
                $"gcc compiles with the work-directory temp environment; stderr={compile.Stderr}");

            var exe = Path.Combine(workDir, "main.exe");
            var run = await ProcessRunner.RunAsync(exe, Array.Empty<string>(), workDir, null, 5000);
            Check(run.ExitCode == 0 && !run.TimedOut && run.Stdout.Trim() == "5050",
                $"compiled program runs correctly; exit={run.ExitCode} stdout={run.Stdout} stderr={run.Stderr}");

            // Docker 判题脚本在 Windows 生成、在 Linux sh 里执行：回归锁死 LF 行尾与 if/fi 完整性。
            var dockerScript = DockerJudgeScript.Build(new[] { 1, 2, 3 });
            Check(!dockerScript.Contains('\r'), "docker judge script uses LF-only line endings");
            Check(dockerScript.EndsWith("\n") && !dockerScript.EndsWith("\n\n"),
                "docker judge script has one trailing LF");
            Check(dockerScript.Contains("if [ \"$(cat /work/compile.code)\" != \"0\" ]; then exit 0; fi\n"),
                "docker judge script keeps compile guard and fi intact");
            Check(dockerScript.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length == 23,
                "docker judge script has 5 preamble lines + 6 lines per test case");

            Console.WriteLine($"ALL PASS ({_passed} assertions)");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("[FAIL] " + ex.Message);
            return 1;
        }
        finally
        {
            Environment.SetEnvironmentVariable("TEMP", oldTemp);
            Environment.SetEnvironmentVariable("TMP", oldTmp);
            Environment.SetEnvironmentVariable("TMPDIR", oldTmpDir);
            try { Directory.Delete(tempRoot, recursive: true); } catch { /* best-effort temp cleanup */ }
        }
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        _passed++;
        Console.WriteLine("[PASS] " + name);
    }
}
