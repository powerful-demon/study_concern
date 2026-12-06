using HongJiInn.Desktop.Data;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace HongJiInn.Desktop.Views;

public sealed partial class TodayPage : Page
{
    private static readonly string[] WeekdayLabels = { "一", "二", "三", "四", "五", "六", "日" };

    private Database.TodayLevel? _level;

    /// <summary>W10 冒烟：今日页最近错题入口是否可点（PT-3 / PB-7）。</summary>
    public string WrongSummary { get; private set; } = "(未加载)";

    /// <summary>W10 冒烟：最近错题里已绑定点击跳转的条数。</summary>
    public int WrongClickable { get; private set; }

    public TodayPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateContentWidth();
        Loaded += (_, _) => LoadData();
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
            TextWrapping = TextWrapping.Wrap,
        };
        if (mono) block.FontFamily = Mono;
        return block;
    }

    private void LoadData()
    {
        try
        {
            var now = DateTime.Now;
            var weekday = new[] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" }[(int)now.DayOfWeek];
            EyebrowText.Text = $"{now:yyyy.MM.dd} · {weekday}";

            _level = Database.GetTodayLevel();
            HeroTitle.Text = _level?.Title ?? "暂无已发布关卡";
            HeroMeta.Text = _level is null
                ? "等 W6 内容管线上线后，这里会出现第一关"
                : $"{_level.Chapter} · {_level.Node} · 预计 8 分钟";
            HeroDesc.Text = FirstParagraph(Database.GetLevelDetail(_level?.Id ?? string.Empty)?.BodyMd)
                            ?? "内容还没产出，先去学习路径看看已经发布的关卡。";
            StartButton.IsEnabled = _level is not null;

            var chapters = Database.GetChaptersWithLevels();
            var total = chapters.Sum(c => c.Levels.Count);
            var done = Database.GetDoneLevelCount();
            var week = Database.GetWeekLevelsDone();
            var weekDone = week.Sum();

            StatStreak.Text = Database.GetStreakDays().ToString();
            StatWeek.Text = weekDone.ToString();
            StatDone.Text = done.ToString();
            StatTotal.Text = $"/ {total}";
            ProgressText.Text = $"{done} / {total}";
            ProgressFill.Width = total == 0 ? 0 : 180.0 * done / total;
            StatProgressFill.Width = total == 0 ? 0 : 200.0 * done / total;

            BuildWeekBars(week);
            BuildWrongList();

            Logging.Write("run.log",
                $"TodayPage 加载完成: 推荐={_level?.Node ?? "无"} 连续={StatStreak.Text} 本周={weekDone} 完成={done}/{total}");
        }
        catch (Exception ex)
        {
            HeroTitle.Text = "数据加载失败";
            HeroMeta.Text = ex.Message;
            Logging.Write("run.log", $"TodayPage 加载失败: {ex}");
        }
    }

    private void BuildWeekBars(int[] week)
    {
        var monday = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7));
        WeekRange.Text = $"{monday:MM.dd} – {monday.AddDays(6):MM.dd}";
        var todayIndex = ((int)DateTime.Today.DayOfWeek + 6) % 7;
        var max = Math.Max(1, week.Max());

        WeekBarsHost.ColumnDefinitions.Clear();
        WeekBarsHost.Children.Clear();
        for (var i = 0; i < 7; i++)
            WeekBarsHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var lineBrush = R("LineBrush");
        var todayLine = new SolidColorBrush(Color.FromArgb(0x52, 0xC8, 0x40, 0x2F));
        var barBrush = new SolidColorBrush(Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF));

        for (var i = 0; i < 7; i++)
        {
            var isToday = i == todayIndex;
            var track = new Grid { Height = 84 };
            track.Children.Add(new Rectangle
            {
                Width = 1,
                HorizontalAlignment = HorizontalAlignment.Center,
                Fill = isToday ? todayLine : lineBrush,
            });

            var height = week[i] <= 0 ? 2 : Math.Max(4, 74.0 * week[i] / max);
            track.Children.Add(new Border
            {
                Width = 14,
                Height = height,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = isToday ? R("AccentBrush") : barBrush,
            });

            var label = Text(WeekdayLabels[i], 11, "MutedBrush", mono: true);
            label.HorizontalAlignment = HorizontalAlignment.Center;

            var stack = new StackPanel
            {
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
            };
            stack.Children.Add(track);
            stack.Children.Add(label);
            Grid.SetColumn(stack, i);
            WeekBarsHost.Children.Add(stack);
        }
    }

    private void BuildWrongList()
    {
        WrongHost.Children.Clear();
        var wrong = Database.GetRecentWrongProblems();
        WrongCount.Text = $"{wrong.Count} 条";

        if (wrong.Count == 0)
        {
            WrongHost.Children.Add(new FontIcon
            {
                Glyph = "\uE8A5",
                FontSize = 18,
                Foreground = R("FaintBrush"),
                HorizontalAlignment = HorizontalAlignment.Left,
            });
            WrongHost.Children.Add(Text("还没有错题记录", 14, "TextBrush"));
            WrongHost.Children.Add(Text("做题后自动出现在这里，按最近一次提交排序。", 12, "MutedBrush"));

            var link = new Button
            {
                Content = "去题库 →",
                Style = (Style)Application.Current.Resources["QuietButtonStyle"],
                Padding = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 4, 0, 0),
            };
            link.Click += (_, _) => Frame?.Navigate(typeof(ProblemsPage));
            WrongHost.Children.Add(link);
            WrongSummary = "0 条";
            WrongClickable = 0;
            Logging.Write("run.log", "wrong-list count=0 nonempty=0 clickable=0");
            return;
        }

        foreach (var problem in wrong)
        {
            var row = new Grid { Padding = new Thickness(0, 8, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });

            var title = Text(problem.Title, 13, "TextBrush");
            Grid.SetColumn(title, 0);
            row.Children.Add(title);

            var meta = Text($"{problem.LastResult} · {problem.Attempts} 次", 11, "MutedBrush", mono: true);
            meta.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(meta, 1);
            row.Children.Add(meta);

            var chevron = new FontIcon
            {
                Glyph = "\uE76C",
                FontSize = 11,
                Foreground = R("FaintBrush"),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(chevron, 2);
            row.Children.Add(chevron);

            var button = new Button
            {
                Style = (Style)Application.Current.Resources["LevelRowButtonStyle"],
                Content = row,
                Background = new SolidColorBrush(Colors.Transparent),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Tag = problem.Id,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(button, $"wrong-{problem.Id}");
            button.Click += (_, _) => Frame?.Navigate(typeof(ProblemPage), problem.Id);
            WrongHost.Children.Add(button);
        }

        WrongSummary = $"{wrong.Count} 条（全部可点进题目详情）";
        WrongClickable = wrong.Count;
        Logging.Write("run.log",
            $"wrong-list count={wrong.Count} nonempty={(wrong.Count > 0 ? 1 : 0)} clickable={WrongClickable}");
    }

    private static string? FirstParagraph(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return null;
        foreach (var raw in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith('-') || line.StartsWith("```")) continue;
            line = line.Replace("**", string.Empty).Replace("`", string.Empty);
            return line.Length > 140 ? line[..140] + "…" : line;
        }
        return null;
    }

    private void StartButton_Click(object sender, RoutedEventArgs e)
    {
        if (_level is null) return;
        Frame?.Navigate(typeof(LevelPage), _level.Id);
    }

    private void LearnButton_Click(object sender, RoutedEventArgs e) => Frame?.Navigate(typeof(LearnPage));
}
