using System.Text.Json;
using HongJiInn.Desktop.Data;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;

namespace HongJiInn.Desktop.Views;

/// <summary>
/// 题目详情（PB-1~PB-3 的展示部分）：题面、输入/输出格式、样例、来源，
/// 「在实验室做题」把 problemId 带给实验室，判题后进结果页。
/// 4 级提示的逐级解锁放在 W9–W11，本页只显示提示条数，不提前做半套。
/// </summary>
public sealed partial class ProblemPage : Page
{
    public string SmokeSummary { get; private set; } = "(未加载)";

    public bool SmokeOk { get; private set; }

    private string _problemId = string.Empty;
    private Database.ProblemDetail? _problem;

    public ProblemPage()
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
        _problemId = e.Parameter as string ?? string.Empty;
        LoadProblem();
    }

    private void LoadProblem()
    {
        try
        {
            _problem = Database.GetProblemDetail(_problemId);
            if (_problem is null)
            {
                ShowError($"找不到题目 {_problemId}（可能未发布）");
                return;
            }

            EyebrowText.Text = $"PROBLEM · {_problem.Id}";
            TitleText.Text = _problem.Title;
            BuildMeta(_problem);

            StatementHost.Children.Clear();
            MarkdownLite.RenderInto(StatementHost, _problem.StatementMd);

            BuildFormats(_problem);
            var tests = Database.GetProblemTests(_problem.Id);
            BuildExamples(tests);
            BuildInfo(_problem, tests);
            BuildSource(_problem);
            BuildProgress(_problem.Progress);

            OpenLabButton.Content = _problem.Progress == "solved" ? "再做一次 →" : "在实验室做题 →";
            SmokeOk = !string.IsNullOrWhiteSpace(_problem.StatementMd) && tests.Count >= 5;
            SmokeSummary =
                $"id={_problem.Id} 题面={_problem.StatementMd.Length}字 用例={tests.Count} " +
                $"边界={tests.Count(t => t.IsEdge)} 提示={Database.GetProblemHints(_problem.Id).Count} 进度={_problem.Progress}";
            Logging.Write("run.log", $"ProblemPage 加载完成: {SmokeSummary}");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            Logging.Write("run.log", $"ProblemPage 加载失败: {ex}");
        }
    }

    private void BuildMeta(Database.ProblemDetail problem)
    {
        MetaHost.Children.Clear();
        MetaHost.Children.Add(Chip(DifficultyLabel(problem.Difficulty), "AccentTextBrush", "AccentBrush"));
        foreach (var topic in Topics(problem.TopicsJson)) MetaHost.Children.Add(Chip(topic, "MutedBrush", "LineStrongBrush"));
        MetaHost.Children.Add(Chip(problem.SourceType == "original" ? "原创" : "改编", "MutedBrush", "LineStrongBrush"));
    }

    private UIElement Chip(string text, string foreground, string border)
    {
        return new Border
        {
            BorderBrush = R(border),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(2),
            Padding = new Thickness(7, 2, 7, 2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = 11,
                FontFamily = Mono,
                Foreground = R(foreground),
            },
        };
    }

    private void BuildFormats(Database.ProblemDetail problem)
    {
        FormatHost.Children.Clear();
        FormatHost.Children.Add(Section("输入格式"));
        FormatHost.Children.Add(Block(problem.InputFormat));
        FormatHost.Children.Add(Section("输出格式"));
        FormatHost.Children.Add(Block(problem.OutputFormat));
    }

    private void BuildExamples(List<Database.ProblemTestInfo> tests)
    {
        ExamplesHost.Children.Clear();
        if (tests.Count == 0) return;

        var first = tests[0];
        ExamplesHost.Children.Add(Section("样例 1"));
        ExamplesHost.Children.Add(Block(string.IsNullOrEmpty(first.Input) ? "（空行）" : first.Input, "输入"));
        ExamplesHost.Children.Add(Block(first.Expected, "输出"));

        var extra = tests.Count > 1
            ? $"判题另有 {tests.Count - 1} 个用例（含 {tests.Count(t => t.IsEdge)} 个边界用例），运行时全部执行。"
            : $"判题共 {tests.Count} 个用例，运行时全部执行。";
        ExamplesHost.Children.Add(Text(extra, 11, "FaintBrush", mono: true, wrap: true));
    }

    private void BuildInfo(Database.ProblemDetail problem, List<Database.ProblemTestInfo> tests)
    {
        InfoHost.Children.Clear();
        var hintCount = Database.GetProblemHints(problem.Id).Count;
        InfoHost.Children.Add(Text(
            $"判题用例 {tests.Count} 个 · 边界 {tests.Count(t => t.IsEdge)} 个 · 提示 {hintCount} 级（W9 接入逐级解锁）",
            11, "MutedBrush", mono: true, wrap: true));
    }

    private void BuildSource(Database.ProblemDetail problem)
    {
        if (problem.SourceType == "adapted" && Uri.TryCreate(problem.OriginUrl, UriKind.Absolute, out var uri))
        {
            var panel = new StackPanel { Spacing = 4 };
            panel.Children.Add(new TextBlock
            {
                Text = "改编题，原题链接：",
                FontSize = 12,
                Foreground = R("MutedBrush"),
            });
            panel.Children.Add(new HyperlinkButton
            {
                Content = problem.OriginUrl,
                NavigateUri = uri,
                Padding = new Thickness(0),
                FontFamily = Mono,
                FontSize = 11,
                Foreground = R("AccentTextBrush"),
            });
            if (!string.IsNullOrWhiteSpace(problem.OriginNote))
                panel.Children.Add(Text(problem.OriginNote, 11, "MutedBrush", wrap: true));
            SourceBlock.Child = panel;
            return;
        }

        SourceText.Text = problem.SourceType == "original"
            ? "原创题：题面与用例均为自写，未复制任何原题文字。"
            : "改编题：原题链接待补。";
    }

    private void BuildProgress(string progress)
    {
        if (progress == "new")
        {
            ProgressBanner.Visibility = Visibility.Collapsed;
            return;
        }

        ProgressBanner.Visibility = Visibility.Visible;
        ProgressBanner.BorderBrush = R(progress == "solved" ? "OkBrush" : "WarnBrush");
        ProgressText.Text = progress == "solved"
            ? "已解决 · 判题通过，代码与提交记录已保存在本机。"
            : "尝试过 · 还没通过，最近一次结果可在题集里继续。";
    }

    private TextBlock Section(string caption)
    {
        var block = Text(caption, 11, "MutedBrush", mono: true);
        block.Margin = new Thickness(0, 8, 0, 0);
        return block;
    }

    private Border Block(string text, string? label = null)
    {
        var panel = new StackPanel { Spacing = 2 };
        if (label is not null)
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
            Text = string.IsNullOrEmpty(text) ? "（空）" : text,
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

    private static string DifficultyLabel(string difficulty) => difficulty switch
    {
        "easy" => "简单",
        "medium" => "中等",
        "hard" => "困难",
        _ => difficulty,
    };

    private static List<string> Topics(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                return doc.RootElement.EnumerateArray()
                    .Where(e => e.ValueKind == JsonValueKind.String)
                    .Select(e => e.GetString() ?? string.Empty)
                    .Where(s => s.Length > 0)
                    .ToList();
            }
        }
        catch { /* 非法 JSON 直接忽略 */ }
        return [];
    }

    private void ShowError(string message)
    {
        SmokeOk = false;
        SmokeSummary = $"加载失败: {message}";
        TitleText.Text = "题目加载失败";
        EyebrowText.Text = _problemId;
        StatementHost.Children.Clear();
        StatementHost.Children.Add(Text(message, 13, "MutedBrush", wrap: true));
        ExamplesHost.Children.Clear();
        FormatHost.Children.Clear();
        InfoHost.Children.Clear();
        ProgressBanner.Visibility = Visibility.Collapsed;
    }

    private void BackButton_Click(object sender, RoutedEventArgs e) => Frame?.Navigate(typeof(ProblemsPage));

    private void OpenLabButton_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_problemId))
            Frame?.Navigate(typeof(LabPage), new LabRequest(ProblemId: _problemId));
    }
}
