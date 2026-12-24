using System.Text;

namespace HongJiInn.Desktop.Judge;

/// <summary>
/// 生成在 Linux 判题容器内执行的 sh 脚本。
/// 必须显式使用 LF：Windows 上 StringBuilder.AppendLine 产出 CRLF，/bin/sh 会把行尾 \r
/// 当成 token 的一部分，导致 if 块的 fi 无法识别（sh: Syntax error: EOF expecting "fi"）。
/// </summary>
internal static class DockerJudgeScript
{
    public static string Build(IEnumerable<int> testOrders)
    {
        var script = new StringBuilder();
        script.Append("mkdir -p /work/tmp\n");
        script.Append("export TMPDIR=/work/tmp\n");
        script.Append("timeout -k 1s 10s gcc -std=c11 -O2 -Wall -fdiagnostics-color=never /work/main.c -o /work/main 2>/work/compile.err\n");
        script.Append("echo $? > /work/compile.code\n");
        script.Append("if [ \"$(cat /work/compile.code)\" != \"0\" ]; then exit 0; fi\n");
        foreach (var n in testOrders)
        {
            script.Append("start=$(date +%s%N)\n");
            script.Append($"timeout -k 1s 5s /work/main < /work/tests/{n}.in > /work/tests/{n}.out 2> /work/tests/{n}.err\n");
            script.Append("rc=$?\n");
            script.Append("end=$(date +%s%N)\n");
            script.Append($"echo $rc > /work/tests/{n}.code\n");
            script.Append("echo $(( (end-start)/1000000 )) > /work/tests/" + $"{n}.ms\n");
        }

        return script.ToString();
    }
}
