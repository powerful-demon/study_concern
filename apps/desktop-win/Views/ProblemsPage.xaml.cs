using System.Text.Json;
using HongJiInn.Desktop.Data;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace HongJiInn.Desktop.Views;

/// <summary>
/// 题集列表（W9 起为正式 30 题）：从 SQLite 读已发布题目，显示难度/专题/进度/用例数，点击进题目详情。
/// 冒烟断言 30 题、原创 18 / 改编 12、每题 ≥5 用例、4 级提示齐全、改编题有原题链接。
/// </summary>
public sealed partial class ProblemsPage : Page
{
    public string SmokeSummary { get; private set; } = "(未加载)";

    public bool SmokeOk { get; private set; }

    public ProblemsPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateContentWidth();
        LoadProblems();
    }

    private void UpdateContentWidth()
    {
        if (ActualWidth > 0) ContentColumn.Width = Math.Min(1120, ActualWidth);
    }

    private static Brush R(string key) => (Brush)Application.Current.Resources[key];

    private static FontFamily Mono => (FontFamily)Application.Current.Resources["MonoFont"];

    private static TextBlock Text(string text, double size, string brushKey, bool mono = false)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = R(brushKey),
            TextWrapping = TextWrapping.NoWrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (mono) block.FontFamily = Mono;
        return block;
    }

    private void LoadProblems()
    {
        try
        {
            var problems = Database.GetProblems();
            var stats = Database.GetProblemStats();

            StatsHost.Children.Clear();
            StatsHost.Children.Add(Stat("题量", stats.Total.ToString(), "题"));
            StatsHost.Children.Add(Stat("已解决", stats.Solved.ToString(), $"/ {stats.Total}"));
            StatsHost.Children.Add(Stat("原创 / 改编", $"{stats.Original} / {stats.Adapted}", "题"));
            StatsHost.Children.Add(Stat("用例", stats.CaseCount.ToString(), $"含边界 {stats.EdgeCaseCount}"));

            BannerTitle.Text = $"W9 题库 · 30 题（原创 18 + 改编 12）";
            BannerText.Text =
                "判题走 LB-4 固定容器参数（--network none / --user / --read-only / --memory 256m / --cpus 1 / --pids-limit 64），" +
                "单用例 5 s 超时、输出截断 64 KB。Docker 权限/镜像/守护进程不可用时明确提示并降级本机 gcc，不静默。";

            ListHost.Children.Clear();
            if (problems.Count == 0)
            {
                ListHost.Children.Add(Text("数据库里还没有已发布题目。", 13, "MutedBrush"));
                ListMeta.Text = "0 题";
                SmokeOk = false;
                SmokeSummary = "没有题目";
                return;
            }

            for (var i = 0; i < problems.Count; i++)
            {
                ListHost.Children.Add(new Border
                {
                    BorderBrush = R("LineBrush"),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Child = BuildRow(problems[i], i + 1),
                });
            }

            var allHaveCases = problems.All(p => p.CaseCount >= 5);
            var hintsOk = problems.All(p => Database.GetProblemHints(p.Id).Count >= 4);
            var adaptedOk = problems
                .Where(p => p.SourceType == "adapted")
                .All(p => !string.IsNullOrWhiteSpace(p.OriginUrl)
                          && p.OriginUrl.StartsWith("https://", StringComparison.Ordinal)
                          && Uri.TryCreate(p.OriginUrl, UriKind.Absolute, out _));
            ListMeta.Text = $"{problems.Count} 题 · 共 {stats.CaseCount} 个用例";
            SmokeOk = problems.Count >= 30 && allHaveCases && hintsOk && adaptedOk
                      && stats.Original == 18 && stats.Adapted == 12;
            SmokeSummary =
                $"{problems.Count}题 已解={stats.Solved}/{stats.Total} 原创={stats.Original} 改编={stats.Adapted} " +
                $"用例={stats.CaseCount} 边界={stats.EdgeCaseCount} 每题用例>=5={allHaveCases} " +
                $"提示4级={hintsOk} 改编标注={adaptedOk}";
            Logging.Write("run.log", $"ProblemsPage 加载完成: {SmokeSummary}");
            // W9 冒烟断言用的 ASCII 行（smoke.cmd 只认 ASCII）
            Logging.Write("run.log",
                $"problems-page count={problems.Count} original={stats.Original} adapted={stats.Adapted} " +
                $"cases={stats.CaseCount} edges={stats.EdgeCaseCount} hints4={hintsOk} origin={adaptedOk}");
        }
        catch (Exception ex)
        {
            SmokeOk = false;
            SmokeSummary = $"加载失败: {ex.Message}";
            ListHost.Children.Clear();
            var error = Text(ex.Message, 13, "MutedBrush");
            error.TextWrapping = TextWrapping.Wrap;
            ListHost.Children.Add(error);
            Logging.Write("run.log", $"ProblemsPage 加载失败: {ex}");
        }
    }

    private UIElement Stat(string label, string value, string suffix)
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 11,
            Foreground = R("MutedBrush"),
        });

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        row.Children.Add(new TextBlock
        {
            Text = value,
            FontFamily = Mono,
            FontSize = 26,
            Foreground = R("TextStrongBrush"),
        });
        row.Children.Add(new TextBlock
        {
            Text = suffix,
            FontSize = 12,
            Foreground = R("MutedBrush"),
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 3),
        });
        panel.Children.Add(row);
        return panel;
    }

    private Button BuildRow(Database.ProblemListItem problem, int index)
    {
        var solved = problem.Progress == "solved";
        var attempted = problem.Progress == "attempted";

        var grid = new Grid { Padding = new Thickness(0, 0, 12, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });

        var marker = new Rectangle
        {
            Width = 2,
            Fill = attempted ? R("WarnBrush") : solved ? R("OkBrush") : new SolidColorBrush(Colors.Transparent),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        Grid.SetColumn(marker, 0);
        grid.Children.Add(marker);

        var indexText = Text(index.ToString("00"), 11, "FaintBrush", mono: true);
        indexText.HorizontalAlignment = HorizontalAlignment.Right;
        indexText.Margin = new Thickness(0, 0, 8, 0);
        Grid.SetColumn(indexText, 1);
        grid.Children.Add(indexText);

        var titlePanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var title = Text(problem.Title, 14, "TextBrush");
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        titlePanel.Children.Add(title);
        Grid.SetColumn(titlePanel, 2);
        grid.Children.Add(titlePanel);

        var difficulty = Text(DifficultyLabel(problem.Difficulty), 11,
            problem.Difficulty == "hard" ? "AccentTextBrush" : "MutedBrush", mono: true);
        Grid.SetColumn(difficulty, 3);
        grid.Children.Add(difficulty);

        var topics = Text(TopicsLabel(problem.TopicsJson), 11, "FaintBrush", mono: true);
        topics.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(topics, 4);
        grid.Children.Add(topics);

        var state = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        state.Children.Add(new Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = solved ? R("OkBrush") : attempted ? R("WarnBrush") : new SolidColorBrush(Color.FromArgb(0xFF, 0x3A, 0x40, 0x48)),
            VerticalAlignment = VerticalAlignment.Center,
        });
        state.Children.Add(Text(
            solved ? $"已解决 · {problem.CaseCount} 用例" : attempted ? $"尝试过 · {problem.CaseCount} 用例" : $"未开始 · {problem.CaseCount} 用例",
            11, "MutedBrush", mono: true));
        Grid.SetColumn(state, 5);
        grid.Children.Add(state);

        var chevron = new FontIcon
        {
            Glyph = "\uE76C",
            FontSize = 12,
            Foreground = R("FaintBrush"),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(chevron, 6);
        grid.Children.Add(chevron);

        var button = new Button
        {
            Style = (Style)Application.Current.Resources["LevelRowButtonStyle"],
            Content = grid,
            Background = attempted ? R("Surface2Brush") : new SolidColorBrush(Colors.Transparent),
            Tag = problem.Id,
        };
        AutomationProperties.SetAutomationId(button, $"problem-{problem.Id}");
        button.Click += (_, _) => Frame?.Navigate(typeof(ProblemPage), problem.Id);
        return button;
    }

    private static string DifficultyLabel(string difficulty) => difficulty switch
    {
        "easy" => "简单",
        "medium" => "中等",
        "hard" => "困难",
        _ => difficulty,
    };

    private static string TopicsLabel(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                return string.Join(" / ", doc.RootElement.EnumerateArray()
                    .Where(e => e.ValueKind == JsonValueKind.String)
                    .Select(e => e.GetString()));
            }
        }
        catch { /* 非法 JSON 原样显示 */ }
        return json;
    }
}
