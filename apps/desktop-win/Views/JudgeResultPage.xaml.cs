using HongJiInn.Desktop.Judge;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace HongJiInn.Desktop.Views;

/// <summary>判题结果页导航参数：结果 + 本次代码（「再试一次」原样带回实验室）。</summary>
public sealed record JudgeResultRequest(JudgeResult Result, string Code);

/// <summary>
/// 判题结果页（PB-5）：通过/失败、首个失败用例、期望 vs 实际、耗时、运行环境。
/// 用例明细只列实际跑过的用例（遇到首个失败即停止），并显示题目总数。
/// </summary>
public sealed partial class JudgeResultPage : Page
{
    public string SmokeSummary { get; private set; } = "(未加载)";

    public bool SmokeOk { get; private set; }

    private JudgeResult? _result;
    private string _code = string.Empty;

    public JudgeResultPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateContentWidth();
    }

    private void UpdateContentWidth()
    {
        if (ActualWidth > 0) ContentColumn.Width = Math.Min(960, ActualWidth);
    }

    private static Brush R(string key) => (Brush)Application.Current.Resources[key];

    private static FontFamily Mono => (FontFamily)Application.Current.Resources["MonoFont"];

    private static TextBlock Text(string text, double size, string brushKey, bool mono = false, bool wrap = false)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = R(brushKey),
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (mono) block.FontFamily = Mono;
        return block;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is not JudgeResultRequest request)
        {
            ShowError("没有判题结果（请从实验室运行判题）");
            return;
        }

        _result = request.Result;
        _code = request.Code;
        Render();
    }

    private void Render()
    {
        var result = _result!;
        try
        {
            TitleText.Text = result.Passed ? "判题通过" : "判题未通过";
            SubText.Text = $"题目 {result.ProblemId} · 运行环境 {result.ModeLabel} · 用例 {result.TotalCases} 个";

            RenderStatus(result);
            SummaryPassed.Text = $"{result.PassedCount}/{result.TotalCases}";
            SummaryDuration.Text = $"{result.DurationMs} ms";
            SummaryMode.Text = result.ModeLabel;
            SummaryFailed.Text = result.FailedCase is int n ? $"#{n}" : "—";

            if (!string.IsNullOrWhiteSpace(result.Note))
            {
                NoteBlock.Visibility = Visibility.Visible;
                NoteText.Text = result.Note;
            }
            else
            {
                NoteBlock.Visibility = Visibility.Collapsed;
            }

            RenderFailure(result);
            RenderCompile(result);
            RenderCases(result);

            RetryButton.IsEnabled = !string.IsNullOrWhiteSpace(result.ProblemId);
            BackProblemButton.IsEnabled = !string.IsNullOrWhiteSpace(result.ProblemId);

            SmokeOk = result.TotalCases > 0
                      && (result.Cases.Count > 0 || result.CompileOutput.Length > 0)
                      && !string.IsNullOrWhiteSpace(StatusTitle.Text);
            SmokeSummary =
                $"{result.LogLine} 结果页={(SmokeOk ? "ok" : "FAIL")} 明细={result.Cases.Count} 行";
            Logging.Write("run.log", $"JudgeResultPage 加载完成: {SmokeSummary}");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            Logging.Write("run.log", $"JudgeResultPage 渲染失败: {ex}");
        }
    }

    private void RenderStatus(JudgeResult result)
    {
        var (title, chip, detail, brush) = result.Status switch
        {
            "passed" => ("通过", "PASSED", $"全部 {result.TotalCases} 个用例输出与期望一致，代码已记录。", "OkBrush"),
            "timeout" => ("超时", "TIMEOUT",
                $"第 {result.FailedCase} 个用例超过 5 s，已强制终止。检查是否有死循环或过大的输入。", "WarnBrush"),
            "error" => ("运行错误", "ERROR",
                result.CompileOutput.Length > 0
                    ? "编译失败，程序没有运行。先修掉编译错误，再看用例。"
                    : $"第 {result.FailedCase} 个用例运行时退出码非 0（崩溃 / 除零 / 越界等）。", "AccentBrush"),
            _ => ("未通过", "FAILED",
                $"第 {result.FailedCase} 个用例输出与期望不一致（共 {result.TotalCases} 个用例）。", "AccentBrush"),
        };

        StatusTitle.Text = title;
        StatusChipText.Text = chip;
        StatusDetail.Text = detail;
        StatusBanner.BorderBrush = R(brush);
        StatusChip.BorderBrush = R(brush);
        StatusChipText.Foreground = R(brush);
    }

    private void RenderFailure(JudgeResult result)
    {
        FailureHost.Children.Clear();
        var failure = result.FirstFailure;
        if (failure is null) return;

        FailureHost.Children.Add(Section($"首个失败用例 #{failure.Index}"
                                        + (failure.IsEdge ? " · 边界用例" : string.Empty)));

        var meta = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        meta.Children.Add(Text(failure.KindLabel, 11,
            failure.Passed ? "OkBrush" : failure.TimedOut ? "WarnBrush" : "AccentTextBrush", mono: true));
        meta.Children.Add(Text($"退出码 {failure.ExitCode}", 11, "MutedBrush", mono: true));
        meta.Children.Add(Text($"耗时 {failure.DurationMs} ms", 11, "MutedBrush", mono: true));
        FailureHost.Children.Add(meta);

        FailureHost.Children.Add(Block("输入", string.IsNullOrEmpty(failure.Input) ? "（空）" : failure.Input));
        FailureHost.Children.Add(Block("期望输出", string.IsNullOrEmpty(failure.Expected) ? "（空）" : failure.Expected));

        var actual = string.IsNullOrWhiteSpace(failure.Actual) ? "（无输出）" : Display(failure.Actual);
        var actualBlock = Block("实际输出", actual);
        actualBlock.BorderBrush = R(failure.Passed ? "LineBrush" : "AccentBrush");
        FailureHost.Children.Add(actualBlock);

        if (!string.IsNullOrWhiteSpace(failure.Stderr))
        {
            FailureHost.Children.Add(Block("stderr", Display(failure.Stderr)));
        }
    }

    /// <summary>结果页是给人看的：超长输出只显示前 4000 字，完整内容留在日志里。</summary>
    private static string Display(string text)
    {
        const int max = 4000;
        return text.Length <= max ? text : text[..max] + "\n…（已截断显示，完整输出见运行日志）";
    }

    private void RenderCompile(JudgeResult result)
    {
        CompileHost.Children.Clear();
        if (string.IsNullOrWhiteSpace(result.CompileOutput)) return;
        CompileHost.Children.Add(Section("编译器输出"));
        CompileHost.Children.Add(Block(string.Empty, null, Display(result.CompileOutput)));
    }

    private void RenderCases(JudgeResult result)
    {
        CasesHost.Children.Clear();
        if (result.Cases.Count == 0) return;

        CasesHost.Children.Add(Section("用例明细"));
        CasesHost.Children.Add(BuildCaseHeader());

        foreach (var item in result.Cases)
        {
            var row = new Grid { Padding = new Thickness(0, 9, 0, 9) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });

            var index = Text($"#{item.Index}", 11, "FaintBrush", mono: true);
            Grid.SetColumn(index, 0);
            row.Children.Add(index);

            var edge = Text(item.IsEdge ? "边界" : "常规", 11, item.IsEdge ? "AccentTextBrush" : "MutedBrush", mono: true);
            Grid.SetColumn(edge, 1);
            row.Children.Add(edge);

            var kind = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            kind.Children.Add(new FontIcon
            {
                Glyph = item.Passed ? "\uE73E" : "\uE711",
                FontSize = 11,
                Foreground = R(item.Passed ? "OkBrush" : item.TimedOut ? "WarnBrush" : "AccentTextBrush"),
                VerticalAlignment = VerticalAlignment.Center,
            });
            kind.Children.Add(Text(item.KindLabel, 11, item.Passed ? "TextBrush" : "MutedBrush"));
            Grid.SetColumn(kind, 2);
            row.Children.Add(kind);

            var ms = Text($"{item.DurationMs} ms", 11, "MutedBrush", mono: true);
            ms.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(ms, 3);
            row.Children.Add(ms);

            var exit = Text($"exit {item.ExitCode}", 11, item.Passed ? "FaintBrush" : "AccentTextBrush", mono: true);
            exit.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(exit, 4);
            row.Children.Add(exit);

            CasesHost.Children.Add(new Border
            {
                BorderBrush = R("LineBrush"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = row,
            });
        }

        if (result.Cases.Count < result.TotalCases)
        {
            CasesHost.Children.Add(Text(
                $"遇到首个失败后停止，只跑了 {result.Cases.Count}/{result.TotalCases} 个用例。",
                11, "FaintBrush", mono: true, wrap: true));
        }
    }

    private Grid BuildCaseHeader()
    {
        var header = new Grid { Padding = new Thickness(0, 0, 0, 8) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });

        var labels = new[] { "#", "类型", "结果", "耗时", "退出码" };
        for (var i = 0; i < labels.Length; i++)
        {
            var block = Text(labels[i], 10, "FaintBrush", mono: true);
            if (i >= 3) block.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(block, i);
            header.Children.Add(block);
        }

        return new Grid
        {
            Children =
            {
                header,
            },
        };
    }

    private TextBlock Section(string caption)
    {
        var block = Text(caption, 11, "MutedBrush", mono: true);
        block.Margin = new Thickness(0, 8, 0, 0);
        return block;
    }

    private Border Block(string label, string? text, string? overrideText = null)
    {
        var panel = new StackPanel { Spacing = 2 };
        if (!string.IsNullOrEmpty(label))
        {
            panel.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 10,
                FontFamily = Mono,
                Foreground = R("FaintBrush"),
            });
        }
        panel.Children.Add(new TextBlock
        {
            Text = string.IsNullOrEmpty(overrideText ?? text) ? "（空）" : (overrideText ?? text),
            FontSize = 12.5,
            FontFamily = Mono,
            Foreground = R("TextBrush"),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
        });

        return new Border
        {
            Background = R("SurfaceBrush"),
            BorderBrush = R("LineBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(12, 8, 12, 8),
            Child = panel,
        };
    }

    private void ShowError(string message)
    {
        SmokeOk = false;
        SmokeSummary = $"加载失败: {message}";
        TitleText.Text = "判题结果加载失败";
        StatusTitle.Text = "错误";
        StatusDetail.Text = message;
        StatusBanner.BorderBrush = R("AccentBrush");
        FailureHost.Children.Clear();
        CompileHost.Children.Clear();
        CasesHost.Children.Clear();
        NoteBlock.Visibility = Visibility.Collapsed;
        RetryButton.IsEnabled = false;
        BackProblemButton.IsEnabled = false;
    }

    private void RetryButton_Click(object sender, RoutedEventArgs e)
    {
        if (_result is null) return;
        Frame?.Navigate(typeof(LabPage), new LabRequest(ProblemId: _result.ProblemId, Code: _code));
    }

    private void BackProblemButton_Click(object sender, RoutedEventArgs e)
    {
        if (_result is null) return;
        Frame?.Navigate(typeof(ProblemPage), _result.ProblemId);
    }

    private void BackListButton_Click(object sender, RoutedEventArgs e) => Frame?.Navigate(typeof(ProblemsPage));
}
