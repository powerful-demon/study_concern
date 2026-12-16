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
/// 学习路径（PT-5）：从 SQLite 读全部已发布关卡，按章分组，标注状态，点击进阅读器。
/// 行是代码里搭的：60 关长课数据量不大，不需要虚拟化。
/// </summary>
public sealed partial class LearnPage : Page
{
    public string SmokeSummary { get; private set; } = "(未加载)";

    public bool SmokeOk { get; private set; }

    private string _filter = "all";

    public LearnPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateContentWidth();
        LoadChapters();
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

    private void LoadChapters()
    {
        try
        {
            var chapters = Database.GetChaptersWithLevels();
            var total = chapters.Sum(c => c.Levels.Count);
            var done = chapters.Sum(c => c.Levels.Count(l => l.Progress == "done"));
            var reading = chapters.Sum(c => c.Levels.Count(l => l.Progress == "reading"));
            var todayId = Database.GetTodayLevel()?.Id;

            ProgressText.Text = $"{done} / {total}";
            ProgressFill.Width = total == 0 ? 0 : 180.0 * done / total;
            EyebrowText.Text = $"CURRICULUM · {chapters.Count} CHAPTERS";
            SubText.Text = $"C / Python / JavaScript 可运行长课 + fstudy 其余 {Math.Max(0, chapters.Count - 3)} 个方向阅读课，共 {total} 关。";
            UpdateFilterVisuals();

            ChaptersHost.Children.Clear();
            foreach (var chapter in chapters)
            {
                var visible = chapter.Levels
                    .Where(l => _filter == "all" || l.Progress != "done")
                    .ToList();
                ChaptersHost.Children.Add(BuildChapter(chapter, chapter.Levels.Count, visible, todayId));
            }

            SmokeOk = total >= 316 && chapters.Count >= 16;
            SmokeSummary = $"{chapters.Count}章/{total}关 完成={done}/{total} 进行中={reading}";
            Logging.Write("run.log", $"LearnPage 加载完成: {SmokeSummary}");
        }
        catch (Exception ex)
        {
            SmokeOk = false;
            SmokeSummary = $"加载失败: {ex.Message}";
            ChaptersHost.Children.Clear();
            var error = Text(ex.Message, 13, "MutedBrush");
            error.TextWrapping = TextWrapping.Wrap;
            ChaptersHost.Children.Add(error);
            Logging.Write("run.log", $"LearnPage 加载失败: {ex}");
        }
    }

    private void UpdateFilterVisuals()
    {
        var active = R("Surface2Brush");
        var transparent = new SolidColorBrush(Colors.Transparent);
        FilterAllButton.Background = _filter == "all" ? active : transparent;
        FilterUndoneButton.Background = _filter == "undone" ? active : transparent;
        FilterAllButton.Foreground = R(_filter == "all" ? "TextBrush" : "MutedBrush");
        FilterUndoneButton.Foreground = R(_filter == "undone" ? "TextBrush" : "MutedBrush");
    }

    private void Filter_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string filter } || filter == _filter) return;
        _filter = filter;
        LoadChapters();
    }

    private UIElement BuildChapter(Database.ChapterLevels chapter, int totalInChapter, List<Database.LevelListItem> levels, string? todayId)
    {
        var panel = new StackPanel { Spacing = 0 };

        var header = new Grid { Padding = new Thickness(0, 0, 0, 10) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var name = Text(chapter.Title, 16, "TextBrush");
        name.FontWeight = FontWeights.SemiBold;
        header.Children.Add(name);

        var count = Text($"{totalInChapter} 关", 11, "MutedBrush", mono: true);
        count.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(count, 1);
        header.Children.Add(count);

        var doneCount = levels.Count(l => l.Progress == "done");
        var meta = Text($"已完成 {doneCount} · {totalInChapter} 关", 11, "MutedBrush", mono: true);
        Grid.SetColumn(meta, 2);
        header.Children.Add(meta);

        var guide = new Button
        {
            Content = "本章导读 →",
            Style = (Style)Application.Current.Resources["QuietButtonStyle"],
            FontSize = 12,
            Padding = new Thickness(10, 0, 0, 0),
            Tag = chapter.Id,
        };
        guide.Click += (_, _) => Frame?.Navigate(typeof(ChapterPage), chapter.Id);
        AutomationProperties.SetAutomationId(guide, $"chapter-guide-{chapter.Id}");
        Grid.SetColumn(guide, 3);
        header.Children.Add(guide);

        panel.Children.Add(new Border
        {
            BorderBrush = R("LineStrongBrush"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = header,
        });

        if (levels.Count == 0)
        {
            var empty = Text("这一章都已经读完了。", 12, "MutedBrush");
            empty.Margin = new Thickness(0, 16, 0, 0);
            panel.Children.Add(empty);
            return panel;
        }

        foreach (var level in levels)
        {
            var row = new Border
            {
                BorderBrush = R("LineBrush"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = BuildRow(level, levels.IndexOf(level) + 1, todayId),
            };
            panel.Children.Add(row);
        }

        return panel;
    }

    private Button BuildRow(Database.LevelListItem level, int index, string? todayId)
    {
        var isReading = level.Progress == "reading";
        var isDone = level.Progress == "done";

        var grid = new Grid { Padding = new Thickness(0, 0, 12, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });

        var marker = new Rectangle
        {
            Width = 2,
            Fill = isReading ? R("AccentBrush") : new SolidColorBrush(Colors.Transparent),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        Grid.SetColumn(marker, 0);
        grid.Children.Add(marker);

        var indexText = Text(index.ToString("00"), 11, "FaintBrush", mono: true);
        indexText.HorizontalAlignment = HorizontalAlignment.Right;
        indexText.Margin = new Thickness(0, 0, 8, 0);
        Grid.SetColumn(indexText, 1);
        grid.Children.Add(indexText);

        var titlePanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        var title = Text(level.Title, 14, "TextBrush");
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        titlePanel.Children.Add(title);
        if (level.Id == todayId)
        {
            titlePanel.Children.Add(new Border
            {
                BorderBrush = R("AccentBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(4, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "今日",
                    FontSize = 10,
                    FontFamily = Mono,
                    Foreground = R("AccentTextBrush"),
                },
            });
        }
        Grid.SetColumn(titlePanel, 2);
        grid.Children.Add(titlePanel);

        var node = Text(level.Node, 11, "FaintBrush", mono: true);
        node.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(node, 3);
        grid.Children.Add(node);

        var state = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        state.Children.Add(new Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = isDone ? R("OkBrush") : isReading ? R("AccentBrush") : R("LineStrongBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        state.Children.Add(Text(isDone ? "已完成" : isReading ? "进行中" : "未开始", 11, "MutedBrush", mono: true));
        Grid.SetColumn(state, 4);
        grid.Children.Add(state);

        var chevron = new FontIcon
        {
            Glyph = "\uE76C",
            FontSize = 12,
            Foreground = R("FaintBrush"),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(chevron, 5);
        grid.Children.Add(chevron);

        var button = new Button
        {
            Style = (Style)Application.Current.Resources["LevelRowButtonStyle"],
            Content = grid,
            Background = isReading ? R("AccentSoftBrush") : new SolidColorBrush(Colors.Transparent),
            Tag = level.Id,
        };
        AutomationProperties.SetAutomationId(button, $"level-{level.Id}");
        button.Click += (_, _) => OpenLevel(level.Id);
        return button;
    }

    private void OpenLevel(string levelId) => Frame?.Navigate(typeof(LevelPage), levelId);
}
