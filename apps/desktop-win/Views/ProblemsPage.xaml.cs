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
/// 题集列表（W14 起为正式 60 题）：从 SQLite 读已发布题目，显示难度/专题/进度/用例数，点击进题目详情。
/// 冒烟断言 60 题、原创 48 / 改编 12、每题 ≥5 用例、4 级提示齐全、改编题有原题链接。
/// </summary>
public sealed partial class ProblemsPage : Page
{
    public string SmokeSummary { get; private set; } = "(未加载)";

    public bool SmokeOk { get; private set; }

    private string _filter = "all";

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
            var all = Database.GetProblems();
            var stats = Database.GetProblemStats();
            var algorithm = all.Count(p => p.Kind == SeedProblems.KindAlgorithm);
            var solution = all.Count - algorithm;
            var triLanguage = all.Count(p => p.Languages.Length >= 3);
            var variantTotal = all.Sum(p => p.Languages.Length);

            StatsHost.Children.Clear();
            StatsHost.Children.Add(Stat("题量", all.Count.ToString(), "题"));
            StatsHost.Children.Add(Stat("已解决", stats.Solved.ToString(), $"/ {all.Count}"));
            StatsHost.Children.Add(Stat("算法 / 解法", $"{algorithm} / {solution}", "题"));
            StatsHost.Children.Add(Stat("用例", stats.CaseCount.ToString(), $"含边界 {stats.EdgeCaseCount}"));

            BannerTitle.Text = $"题库 · {all.Count} 题（算法 {algorithm} + 解法 {solution}；{variantTotal} 个语言变体）";
            BannerText.Text =
                "同一套题，只按「算法题 / 解法题」分类。通用题在实验室里可以切换 C / Python / JavaScript，" +
                "起手代码、4 级提示和判题都会跟着换；FastAPI / pandas 这类框架题只有 Python 版本，" +
                "指针交换这类语法题只有 C 版本。切换编译器不是换一道题：题面、用例、期望输出都不变。";

            UpdateFilterVisuals(algorithm, solution, all.Count);
            FilterNote.Text = _filter switch
            {
                "algorithm" => $"显示 {algorithm} 道算法题",
                "solution" => $"显示 {solution} 道解法题",
                _ => $"算法 {algorithm} · 解法 {solution}",
            };

            var visible = _filter == "all"
                ? all
                : all.Where(p => string.Equals(p.Kind, _filter, StringComparison.Ordinal)).ToList();

            ListHost.Children.Clear();
            if (visible.Count == 0)
            {
                ListHost.Children.Add(Text("这个分类下还没有题目。", 13, "MutedBrush"));
                ListMeta.Text = "0 题";
                SmokeOk = false;
                SmokeSummary = "没有题目";
                return;
            }

            var grouped = GroupByTopic(visible);
            var index = 0;
            foreach (var group in grouped)
            {
                ListHost.Children.Add(TopicHeader(group.Topic, group.Items.Count));
                foreach (var problem in group.Items)
                {
                    index++;
                    ListHost.Children.Add(new Border
                    {
                        BorderBrush = R("LineBrush"),
                        BorderThickness = new Thickness(0, 0, 0, 1),
                        Child = BuildRow(problem, index),
                    });
                }
            }

            var allHaveCases = all.All(p => p.CaseCount >= 5);
            var hintsOk = all.All(p => Database.GetProblemHints(p.Id, p.Lang).Count >= 4);
            var adaptedOk = all
                .Where(p => p.SourceType == "adapted")
                .All(p => !string.IsNullOrWhiteSpace(p.OriginUrl)
                          && p.OriginUrl.StartsWith("https://", StringComparison.Ordinal)
                          && Uri.TryCreate(p.OriginUrl, UriKind.Absolute, out _));
            ListMeta.Text = $"{visible.Count} 题 · {grouped.Count} 个专题 · 共 {stats.CaseCount} 个用例";
            SmokeOk = all.Count >= 60 && allHaveCases && hintsOk && adaptedOk
                      && algorithm > 0 && solution > 0 && triLanguage >= 50;
            SmokeSummary =
                $"{all.Count}题 {grouped.Count}专题 已解={stats.Solved}/{all.Count} 原创={stats.Original} 改编={stats.Adapted} " +
                $"算法={algorithm} 解法={solution} 三语言={triLanguage} 语言变体={variantTotal} 用例={stats.CaseCount} 边界={stats.EdgeCaseCount} " +
                $"每题用例>=5={allHaveCases} 提示4级={hintsOk} 改编标注={adaptedOk}";
            Logging.Write("run.log", $"ProblemsPage 加载完成: {SmokeSummary}");
            // 冒烟断言用的 ASCII 行（smoke.cmd 只认 ASCII）
            Logging.Write("run.log",
                $"problems-page count={all.Count} original={stats.Original} adapted={stats.Adapted} " +
                $"cases={stats.CaseCount} edges={stats.EdgeCaseCount} hints4={hintsOk} origin={adaptedOk} " +
                $"groups={grouped.Count} grouped=True algo={algorithm} solution={solution} " +
                $"tri={triLanguage} variants={variantTotal}");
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

    private void UpdateFilterVisuals(int algorithm, int solution, int total)
    {
        var active = R("Surface2Brush");
        var transparent = new SolidColorBrush(Colors.Transparent);
        foreach (var (button, tag) in new[]
                 {
                     (FilterAllButton, "all"),
                     (FilterAlgorithmButton, "algorithm"),
                     (FilterSolutionButton, "solution"),
                 })
        {
            button.Background = _filter == tag ? active : transparent;
            button.Foreground = R(_filter == tag ? "TextStrongBrush" : "MutedBrush");
        }
    }

    private void Filter_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string filter } || filter == _filter) return;
        _filter = filter;
        LoadProblems();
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
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(126) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(136) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(132) });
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

        var isAlgorithm = problem.Kind == SeedProblems.KindAlgorithm;
        var kindText = Text(isAlgorithm ? "算法" : "解法", 10,
            isAlgorithm ? "AccentTextBrush" : "OkBrush", mono: true);
        kindText.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(kindText, 2);
        grid.Children.Add(kindText);

        var titlePanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var title = Text(problem.Title, 14, "TextBrush");
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        titlePanel.Children.Add(title);
        Grid.SetColumn(titlePanel, 3);
        grid.Children.Add(titlePanel);

        var languages = Text(LanguageLabel(problem.Languages), 10, "MutedBrush", mono: true);
        languages.TextTrimming = TextTrimming.CharacterEllipsis;
        languages.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(languages, 4);
        grid.Children.Add(languages);

        var difficulty = Text(DifficultyLabel(problem.Difficulty), 11,
            problem.Difficulty == "hard" ? "AccentTextBrush" : "MutedBrush", mono: true);
        Grid.SetColumn(difficulty, 5);
        grid.Children.Add(difficulty);

        var topics = Text(TopicsLabel(problem.TopicsJson), 11, "FaintBrush", mono: true);
        topics.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(topics, 6);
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
        Grid.SetColumn(state, 7);
        grid.Children.Add(state);

        var chevron = new FontIcon
        {
            Glyph = "\uE76C",
            FontSize = 12,
            Foreground = R("FaintBrush"),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(chevron, 8);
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

    private static string LanguageLabel(string[] languages)
    {
        if (languages.Length == 0) return "—";
        var names = languages.Select(l => l switch
        {
            "python" => "PY",
            "javascript" => "JS",
            _ => "C",
        });
        return string.Join(" · ", names);
    }

    /// <summary>专题展示顺序：先算法/C 专题，再 Python 的 JSON / pandas / FastAPI；未知专题排最后。</summary>
    private static readonly string[] TopicOrder =
    [
        "数组", "字符串", "链表", "栈", "队列", "哈希",
        "双指针", "排序", "二分", "数学", "分支", "循环", "指针",
        "JSON", "pandas", "FastAPI",
    ];

    private UIElement TopicHeader(string topic, int count)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 16, 0, 8),
        };
        row.Children.Add(Text(topic, 12, "MutedBrush", mono: true));
        row.Children.Add(Text($"{count} 题", 10, "FaintBrush", mono: true));
        return new Border
        {
            BorderBrush = R("LineBrush"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 0, 0, 6),
            Child = row,
        };
    }

    private static List<(string Topic, List<Database.ProblemListItem> Items)> GroupByTopic(
        List<Database.ProblemListItem> problems)
    {
        var map = new Dictionary<string, List<Database.ProblemListItem>>(StringComparer.Ordinal);
        foreach (var problem in problems)
        {
            var topic = TopicOf(problem.TopicsJson);
            if (!map.TryGetValue(topic, out var items))
            {
                items = [];
                map[topic] = items;
            }
            items.Add(problem);
        }

        return map
            .OrderBy(kv =>
            {
                var order = Array.IndexOf(TopicOrder, kv.Key);
                return order < 0 ? int.MaxValue : order;
            })
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => (kv.Key, kv.Value))
            .ToList();
    }

    private static string TopicOf(string topicsJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(topicsJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var element in doc.RootElement.EnumerateArray())
                {
                    if (element.ValueKind != JsonValueKind.String) continue;
                    var topic = element.GetString();
                    if (!string.IsNullOrWhiteSpace(topic)) return topic;
                }
            }
        }
        catch { /* 非法 JSON 归到「其他」 */ }
        return "其他";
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
