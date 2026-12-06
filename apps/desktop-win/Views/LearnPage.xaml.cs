using HongJiInn.Desktop.Data;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace HongJiInn.Desktop.Views;

/// <summary>
/// 学习路径（PT-5）：从 SQLite 读全部已发布关卡，按章（C / 算法）分组，标注完成状态，点击进阅读器。
/// 行是代码里搭的：30 关数据量很小，不需要虚拟化，也省掉一组 DataTemplate/绑定出错的机会。
/// </summary>
public sealed partial class LearnPage : Page
{
    private static readonly FontFamily Mono = new("Consolas");

    /// <summary>冒烟测试读取的加载结果。</summary>
    public string SmokeSummary { get; private set; } = "(未加载)";

    public bool SmokeOk { get; private set; }

    public LearnPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateContentWidth();

        // 在构造函数里同步加载：Frame.Navigate 之后数据已就绪，冒烟测试不用赌 Loaded 的时机
        LoadChapters();
    }

    /// <summary>学习路径内容栏：最多 880，窗口更窄时跟着缩。</summary>
    private void UpdateContentWidth()
    {
        if (ActualWidth <= 0) return;
        ContentColumn.Width = Math.Min(880, ActualWidth);
    }

    private void LoadChapters()
    {
        try
        {
            var chapters = Database.GetChaptersWithLevels();
            var total = chapters.Sum(c => c.Levels.Count);
            var done = chapters.Sum(c => c.Levels.Count(l => l.Progress == "done"));
            var reading = chapters.Sum(c => c.Levels.Count(l => l.Progress == "reading"));

            ProgressText.Text = total == 0
                ? "还没有已发布关卡（W6 内容管线产出后会出现在这里）"
                : $"已完成 {done} / {total} 关{(reading > 0 ? $"（进行中 {reading} 关）" : string.Empty)} · "
                  + string.Join(" · ", chapters.Select(c => $"{c.Title} {c.Levels.Count} 关"));

            ChaptersHost.Children.Clear();
            foreach (var chapter in chapters) ChaptersHost.Children.Add(BuildChapter(chapter));

            SmokeOk = total > 0 && chapters.Count >= 2;
            SmokeSummary = $"{chapters.Count}章/{total}关 完成={done}/{total} 进行中={reading}";
            Logging.Write("run.log", $"LearnPage 加载完成: {SmokeSummary}");
        }
        catch (Exception ex)
        {
            SmokeOk = false;
            SmokeSummary = $"加载失败: {ex.Message}";
            ProgressText.Text = "学习路径加载失败";
            ChaptersHost.Children.Clear();
            ChaptersHost.Children.Add(new TextBlock
            {
                Text = ex.Message,
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.7,
            });
            Logging.Write("run.log", $"LearnPage 加载失败: {ex}");
        }
    }

    private UIElement BuildChapter(Database.ChapterLevels chapter)
    {
        var panel = new StackPanel { Spacing = 10 };

        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        header.Children.Add(new TextBlock
        {
            Text = chapter.Title,
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
        });
        var done = chapter.Levels.Count(l => l.Progress == "done");
        header.Children.Add(new TextBlock
        {
            Text = $"{chapter.Levels.Count} 关 · 已完成 {done}",
            FontSize = 13,
            Opacity = 0.6,
            VerticalAlignment = VerticalAlignment.Center,
        });
        panel.Children.Add(header);

        var rows = new StackPanel { Spacing = 6 };
        for (var i = 0; i < chapter.Levels.Count; i++) rows.Children.Add(BuildRow(chapter.Levels[i], i + 1));
        panel.Children.Add(rows);

        return panel;
    }

    private Button BuildRow(Database.LevelListItem level, int index)
    {
        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });   // 序号
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });   // 状态
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });   // 标题
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });   // 箭头

        var indexText = new TextBlock
        {
            Text = index.ToString("00"),
            FontFamily = Mono,
            FontSize = 12,
            Opacity = 0.45,
            Width = 20,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(indexText, 0);
        grid.Children.Add(indexText);

        var (glyph, color, tip) = level.Progress switch
        {
            "done" => ("✓", Color.FromArgb(0xFF, 0x0F, 0x7B, 0x0F), "已完成"),
            "reading" => ("◐", Color.FromArgb(0xFF, 0xB2, 0x6A, 0x00), "进行中：读过正文，示例还没跑通"),
            _ => ("○", Color.FromArgb(0xFF, 0x8A, 0x8A, 0x8A), "未开始"),
        };
        var statusText = new TextBlock
        {
            Text = glyph,
            FontSize = 16,
            Foreground = new SolidColorBrush(color),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTipService.SetToolTip(statusText, tip);
        Grid.SetColumn(statusText, 1);
        grid.Children.Add(statusText);

        var titlePanel = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        titlePanel.Children.Add(new TextBlock { Text = level.Title, FontSize = 15, TextWrapping = TextWrapping.Wrap });
        titlePanel.Children.Add(new TextBlock { Text = level.Node, FontFamily = Mono, FontSize = 12, Opacity = 0.5 });
        Grid.SetColumn(titlePanel, 2);
        grid.Children.Add(titlePanel);

        var chevron = new TextBlock
        {
            Text = "›",
            FontSize = 18,
            Opacity = 0.4,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(chevron, 3);
        grid.Children.Add(chevron);

        var button = new Button
        {
            Content = grid,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(14, 10, 14, 10),
            CornerRadius = new CornerRadius(6),
        };
        // 稳定的自动化 id（纯 ASCII），方便 UI 自动化按关卡点进阅读器
        AutomationProperties.SetAutomationId(button, $"level-{level.Id}");
        button.Click += (_, _) => OpenLevel(level.Id);
        return button;
    }

    private void OpenLevel(string levelId)
    {
        if (Frame is { } frame) frame.Navigate(typeof(LevelPage), levelId);
    }
}
