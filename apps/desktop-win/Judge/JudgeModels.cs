namespace HongJiInn.Desktop.Judge;

/// <summary>判题用例（problem_test 一行）。Order 从 1 开始，供结果页显示「首个失败用例 #n」。</summary>
public sealed record JudgeTest(int Order, string Input, string Expected, bool IsEdge);

/// <summary>单个用例的运行结果。Passed 已包含「退出码 0 且输出与期望一致」。</summary>
public sealed record JudgeCaseResult(
    int Index,
    bool IsEdge,
    string Input,
    string Expected,
    string Actual,
    string Stderr,
    int ExitCode,
    long DurationMs,
    bool TimedOut,
    bool Passed)
{
    public string Kind => TimedOut ? "timeout" : ExitCode != 0 ? "error" : Passed ? "passed" : "failed";

    public string KindLabel => Kind switch
    {
        "passed" => "通过",
        "timeout" => "超时",
        "error" => "运行错误",
        _ => "输出不一致",
    };
}

/// <summary>
/// 一次判题的完整结果。Status 与 submission.status 一致：passed / failed / error / timeout。
/// Cases 只包含实际跑过的用例（遇到首个失败就停），TotalCases 是题目用例总数。
/// </summary>
public sealed class JudgeResult
{
    public required string ProblemId { get; init; }

    public required string Status { get; init; }

    public required List<JudgeCaseResult> Cases { get; init; }

    public required int TotalCases { get; init; }

    public int? FailedCase { get; init; }

    public long DurationMs { get; init; }

    /// <summary>docker / local / python / node / none。</summary>
    public required string Mode { get; init; }

    /// <summary>提交语言：c / python（W13）/ javascript（W14）。</summary>
    public string Lang { get; init; } = "c";

    /// <summary>Docker 不可用的原因 + 已降级说明；不静默（LB-5）。</summary>
    public string? Note { get; init; }

    public string CompileOutput { get; init; } = string.Empty;

    public int PassedCount => Cases.Count(c => c.Passed);

    public bool Passed => Status == "passed";

    public JudgeCaseResult? FirstFailure =>
        FailedCase is int n && n >= 1 && n <= Cases.Count
            ? Cases[n - 1]
            : Cases.FirstOrDefault(c => !c.Passed);

    public string StatusLabel => Status switch
    {
        "passed" => "通过",
        "failed" => "未通过",
        "timeout" => "超时",
        "error" => "运行错误",
        _ => Status,
    };

    public string ModeLabel => Mode switch
    {
        "docker" => "Docker",
        "local" => "本机 gcc",
        "python" => "内置 Python",
        "node" => "内置 Node.js",
        "none" => "无可用环境",
        _ => Mode,
    };

    /// <summary>写日志用的一行摘要（不含代码）。</summary>
    public string LogLine =>
        $"problem={ProblemId} lang={Lang} status={Status} 通过={PassedCount}/{TotalCases} failedCase={FailedCase?.ToString() ?? "-"} " +
        $"mode={Mode} ms={DurationMs} note={Note ?? "-"}";
}
