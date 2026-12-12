using HongJiInn.Desktop.Data;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace HongJiInn.Desktop.Views;

/// <summary>
/// v0.11 章节导读页：每章开始前先讲「这一章解决什么问题、要先懂哪几个词、代码长什么样、
/// 按什么顺序读、最容易错在哪」，再列本章关卡。
/// 从学习路径的章标题或阅读器顶部的「本章导读」进入。
/// </summary>
public sealed partial class ChapterPage : Page
{
    public string SmokeSummary { get; private set; } = "(未加载)";

    public bool SmokeOk { get; private set; }

    private string _chapterId = string.Empty;
    private List<Database.ChapterLevels> _chapters = [];
    private int _chapterIndex = -1;

    public ChapterPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateContentWidth();
    }

    private void UpdateContentWidth()
    {
        if (ActualWidth > 0) ContentColumn.Width = Math.Min(1040, ActualWidth);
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
        _chapterId = e.Parameter as string ?? string.Empty;
        LoadChapter();
    }

    private void LoadChapter()
    {
        try
        {
            _chapters = Database.GetChaptersWithLevels();
            _chapterIndex = _chapters.FindIndex(c => string.Equals(c.Id, _chapterId, StringComparison.Ordinal));
            if (_chapterIndex < 0)
            {
                ShowError($"找不到章节 {_chapterId}");
                return;
            }

            var chapter = _chapters[_chapterIndex];
            var guide = SeedChapterGuides.Find(chapter.Id);
            var done = chapter.Levels.Count(l => l.Progress == "done");

            HeaderHost.Children.Clear();
            GoalHost.Children.Clear();
            KeywordsHost.Children.Clear();
            PrimerHost.Children.Clear();
            RouteHost.Children.Clear();
            PitfallsHost.Children.Clear();
            LevelsHost.Children.Clear();

            var eyebrow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            eyebrow.Children.Add(new Rectangle
            {
                Width = 6,
                Height = 6,
                Fill = R("AccentBrush"),
                VerticalAlignment = VerticalAlignment.Center,
            });
            eyebrow.Children.Add(Text(guide?.Eyebrow ?? $"CHAPTER · {chapter.Title}", 11, "MutedBrush", mono: true));
            HeaderHost.Children.Add(eyebrow);

            var title = Text(chapter.Title, 34, "TextStrongBrush", wrap: true);
            title.FontWeight = FontWeights.SemiBold;
            title.LineHeight = 40;
            HeaderHost.Children.Add(title);

            HeaderHost.Children.Add(Text(
                $"{chapter.Levels.Count} 关 · 已完成 {done} / {chapter.Levels.Count} · 章节导读",
                11, "MutedBrush", mono: true));

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 8, 0, 0) };
            var start = new Button
            {
                Content = done >= chapter.Levels.Count ? "重新读一遍 →" : "开始本章 →",
                Style = (Style)Application.Current.Resources["PrimaryButtonStyle"],
                Height = 30,
                Padding = new Thickness(14, 0, 14, 0),
            };
            AutomationProperties.SetAutomationId(start, "chapter-start");
            start.Click += (_, _) => OpenStartLevel(chapter);
            actions.Children.Add(start);
            var learn = new Button
            {
                Content = "回到学习路径",
                Style = (Style)Application.Current.Resources["QuietButtonStyle"],
                Height = 30,
            };
            learn.Click += (_, _) => Frame?.Navigate(typeof(LearnPage));
            actions.Children.Add(learn);
            HeaderHost.Children.Add(actions);

            if (guide is not null)
            {
                GoalHost.Children.Add(SectionTitle("这一章解决什么问题"));
                GoalHost.Children.Add(Text(guide.Goal, 14, "TextBrush", wrap: true)
                    .WithLineHeight(24));

                GoalHost.Children.Add(SectionTitle("学完这章，你应该能", new Thickness(0, 18, 0, 0)));
                foreach (var outcome in guide.Outcomes)
                    GoalHost.Children.Add(Bullet(outcome, "OkBrush"));
            }
            else
            {
                GoalHost.Children.Add(SectionTitle("这一章解决什么问题"));
                GoalHost.Children.Add(Text("这一章暂时没有导读数据，可以直接从下面的关卡开始。", 13, "MutedBrush", wrap: true));
            }

            if (guide is not null && guide.Keywords.Length > 0)
            {
                KeywordsHost.Children.Add(SectionTitle("先懂这几个词，再读代码"));
                KeywordsHost.Children.Add(Text(
                    "每个词只给一句话解释；正文里遇到时再回来看也来得及。",
                    12, "MutedBrush", wrap: true));
                foreach (var note in guide.Keywords)
                {
                    var term = KeywordGlossary.Find(note.Term);
                    if (term is null) continue;
                    KeywordsHost.Children.Add(KeywordCard(term, note.Here));
                }
            }

            if (guide is not null && !string.IsNullOrWhiteSpace(guide.PrimerMd))
            {
                PrimerHost.Children.Add(SectionTitle("这一章的代码长什么样"));
                MarkdownLite.RenderInto(PrimerHost, guide.PrimerMd,
                    System.IO.Path.Combine(AppContext.BaseDirectory, "wwwroot"),
                    annotateCode: true);
            }

            if (guide is not null)
            {
                RouteHost.Children.Add(SectionTitle("怎么读这一章"));
                for (var i = 0; i < guide.Route.Length; i++)
                    RouteHost.Children.Add(Numbered(i + 1, guide.Route[i]));

                PitfallsHost.Children.Add(SectionTitle("常见误区（先知道，读的时候留意）"));
                foreach (var pitfall in guide.Pitfalls)
                    PitfallsHost.Children.Add(Bullet(pitfall, "WarnBrush"));

                KbNoteBlock.Visibility = Visibility.Visible;
                KbNoteText.Text = guide.KbNote;
            }
            else
            {
                KbNoteBlock.Visibility = Visibility.Collapsed;
            }

            BuildLevels(chapter);

            PrevChapterButton.IsEnabled = _chapterIndex > 0;
            NextChapterButton.IsEnabled = _chapterIndex < _chapters.Count - 1;

            SmokeOk = chapter.Levels.Count > 0 && guide is not null;
            SmokeSummary = $"chapter={chapter.Id} levels={chapter.Levels.Count} keywords={guide?.Keywords.Length ?? 0} " +
                           $"route={guide?.Route.Length ?? 0} primer={(!string.IsNullOrWhiteSpace(guide?.PrimerMd) ? "yes" : "no")}";
            Logging.Write("run.log", $"ChapterPage 加载完成: {SmokeSummary}");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            Logging.Write("run.log", $"ChapterPage 加载失败: {ex}");
        }
    }

    private void BuildLevels(Database.ChapterLevels chapter)
    {
        LevelsHost.Children.Add(SectionTitle($"本章关卡（{chapter.Levels.Count}）"));

        for (var i = 0; i < chapter.Levels.Count; i++)
        {
            var level = chapter.Levels[i];
            var row = new Grid { Padding = new Thickness(0, 0, 12, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });

            var done = level.Progress == "done";
            var reading = level.Progress == "reading";
            row.Children.Add(new Rectangle
            {
                Width = 2,
                Fill = done ? R("OkBrush") : reading ? R("AccentBrush") : new SolidColorBrush(Colors.Transparent),
                HorizontalAlignment = HorizontalAlignment.Left,
            });

            var index = Text((i + 1).ToString("00"), 11, "FaintBrush", mono: true);
            index.HorizontalAlignment = HorizontalAlignment.Right;
            index.Margin = new Thickness(0, 0, 8, 0);
            Grid.SetColumn(index, 1);
            row.Children.Add(index);

            var title = Text(level.Title, 14, "TextBrush");
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            title.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(title, 2);
            row.Children.Add(title);

            var state = Text(done ? "已完成" : reading ? "进行中" : "未开始", 11,
                done ? "OkBrush" : reading ? "AccentTextBrush" : "MutedBrush", mono: true);
            state.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(state, 3);
            row.Children.Add(state);

            var chevron = new FontIcon
            {
                Glyph = "\uE76C",
                FontSize = 12,
                Foreground = R("FaintBrush"),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(chevron, 4);
            row.Children.Add(chevron);

            var button = new Button
            {
                Style = (Style)Application.Current.Resources["LevelRowButtonStyle"],
                Content = row,
                Background = reading ? R("AccentSoftBrush") : new SolidColorBrush(Colors.Transparent),
                Tag = level.Id,
            };
            AutomationProperties.SetAutomationId(button, $"chapter-level-{level.Id}");
            button.Click += (_, _) => Frame?.Navigate(typeof(LevelPage), level.Id);
            LevelsHost.Children.Add(new Border
            {
                BorderBrush = R("LineBrush"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = button,
            });
        }
    }

    private UIElement KeywordCard(KeywordGlossary.KeywordTerm term, string here)
    {
        var panel = new StackPanel { Spacing = 4 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        head.Children.Add(new Border
        {
            Background = R("Surface2Brush"),
            BorderBrush = R("LineBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(8, 2, 8, 2),
            Child = new TextBlock
            {
                Text = term.Term,
                FontFamily = Mono,
                FontSize = 12,
                Foreground = R("AccentTextBrush"),
            },
        });
        head.Children.Add(Text("一句话", 10, "FaintBrush", mono: true));
        panel.Children.Add(head);
        panel.Children.Add(Text(term.Meaning, 13, "TextBrush", wrap: true));
        panel.Children.Add(Text($"这一章里：{here}", 12, "MutedBrush", wrap: true));

        return new Border
        {
            Background = R("SurfaceBrush"),
            BorderBrush = R("LineBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(14, 10, 14, 10),
            Child = panel,
        };
    }

    private UIElement Bullet(string text, string iconBrush)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var icon = new FontIcon
        {
            Glyph = "\uE73E",
            FontSize = 11,
            Foreground = R(iconBrush),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 4, 0, 0),
        };
        row.Children.Add(icon);
        var body = Text(text, 13, "TextBrush", wrap: true);
        body.LineHeight = 22;
        Grid.SetColumn(body, 1);
        row.Children.Add(body);
        return row;
    }

    private UIElement Numbered(int index, string text)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var number = Text(index.ToString(), 12, "AccentTextBrush", mono: true);
        number.VerticalAlignment = VerticalAlignment.Top;
        number.Margin = new Thickness(0, 2, 0, 0);
        row.Children.Add(number);
        var body = Text(text, 13, "TextBrush", wrap: true);
        body.LineHeight = 22;
        Grid.SetColumn(body, 1);
        row.Children.Add(body);
        return row;
    }

    private TextBlock SectionTitle(string text, Thickness? margin = null)
    {
        var block = Text(text, 11, "MutedBrush", mono: true);
        block.CharacterSpacing = 80;
        block.Margin = margin ?? new Thickness(0, 0, 0, 2);
        return block;
    }

    private void OpenStartLevel(Database.ChapterLevels chapter)
    {
        var next = chapter.Levels.FirstOrDefault(l => l.Progress != "done") ?? chapter.Levels.FirstOrDefault();
        if (next is not null) Frame?.Navigate(typeof(LevelPage), next.Id);
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (Frame is not null && Frame.CanGoBack) Frame.GoBack();
        else Frame?.Navigate(typeof(LearnPage));
    }

    private void PrevChapterButton_Click(object sender, RoutedEventArgs e)
    {
        if (_chapterIndex > 0) Frame?.Navigate(typeof(ChapterPage), _chapters[_chapterIndex - 1].Id);
    }

    private void NextChapterButton_Click(object sender, RoutedEventArgs e)
    {
        if (_chapterIndex >= 0 && _chapterIndex < _chapters.Count - 1)
            Frame?.Navigate(typeof(ChapterPage), _chapters[_chapterIndex + 1].Id);
    }

    private void ShowError(string message)
    {
        SmokeOk = false;
        SmokeSummary = $"加载失败: {message}";
        HeaderHost.Children.Clear();
        GoalHost.Children.Clear();
        KeywordsHost.Children.Clear();
        PrimerHost.Children.Clear();
        RouteHost.Children.Clear();
        PitfallsHost.Children.Clear();
        LevelsHost.Children.Clear();
        KbNoteBlock.Visibility = Visibility.Collapsed;
        HeaderHost.Children.Add(Text("章节加载失败", 24, "TextStrongBrush", wrap: true));
        HeaderHost.Children.Add(Text(message, 13, "MutedBrush", wrap: true));
    }
}

internal static class TextBlockExtensions
{
    /// <summary>TextBlock.LineHeight 的可链式写法，省掉一行赋值。</summary>
    public static TextBlock WithLineHeight(this TextBlock block, double lineHeight)
    {
        block.LineHeight = lineHeight;
        return block;
    }
}
