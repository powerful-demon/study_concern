using System.Text.Json;
using HongJiInn.Desktop.Data;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI;

namespace HongJiInn.Desktop.Views;

/// <summary>
/// 关卡阅读器（PT-6/PT-7）：正文、可运行示例、底部「参考 N 个来源」折叠区。
/// 打开即记 reading；点「运行」进入实验室，跑通示例并与期望输出一致后由实验室标 done。
/// </summary>
public sealed partial class LevelPage : Page
{
    public string SmokeSummary { get; private set; } = "(未加载)";

    public bool SmokeOk { get; private set; }

    /// <summary>冒烟用：正文渲染统计（图片/表格/提示框是否真的渲染）。</summary>
    public MarkdownStats Markdown { get; private set; } = new();

    private string _levelId = string.Empty;
    private string? _prevId;
    private string? _nextId;
    private string? _nextTitle;
    private bool _readingOnly;

    /// <summary>冒烟：是否为阅读型关卡（没有可运行示例，靠「标记已读」完成）。</summary>
    public bool IsReadingOnly => _readingOnly;

    public LevelPage()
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
        _levelId = e.Parameter as string ?? string.Empty;
        LoadLevel();
    }

    private void LoadLevel()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_levelId))
            {
                ShowError("没有指定关卡 id");
                return;
            }

            var level = Database.GetLevelDetail(_levelId);
            if (level is null)
            {
                ShowError($"找不到关卡 {_levelId}（可能未发布）");
                return;
            }

            MetaText.Text = $"{level.ChapterTitle} · {level.Node.ToUpperInvariant()}";
            TitleText.Text = level.Title;
            var minutes = Math.Max(3, (int)Math.Ceiling(level.BodyMd.Length / 350.0));
            ArticleMeta.Text = $"正文 {level.BodyMd.Length} 字   /   预计 {minutes} 分钟";
            PlaceholderBanner.Visibility = level.IsPlaceholder ? Visibility.Visible : Visibility.Collapsed;

            BodyHost.Children.Clear();
            Markdown = MarkdownLite.RenderInto(
                BodyHost, level.BodyMd, System.IO.Path.Combine(AppContext.BaseDirectory, "wwwroot"));

            var runnable = Runnable.Parse(level.RunnableJson);
            _readingOnly = string.IsNullOrWhiteSpace(runnable.Code);
            ReadingBanner.Visibility = _readingOnly ? Visibility.Visible : Visibility.Collapsed;
            CodeSampleBlock.Visibility = _readingOnly ? Visibility.Collapsed : Visibility.Visible;
            CodeLang.Text = runnable.Lang;
            CodeText.Text = runnable.Code;
            CodeGutter.Text = BuildGutter(runnable.Code);
            ExpectedText.Text = runnable.ExpectedOutput;
            ExpectedBlock.Visibility = _readingOnly || string.IsNullOrWhiteSpace(runnable.ExpectedOutput)
                ? Visibility.Collapsed
                : Visibility.Visible;

            var sources = Database.GetLevelSources(_levelId);
            ArticleMeta.Text += $"   /   来源 {sources.Count} 个";
            RenderSources(sources);

            Database.MarkLevelReading(_levelId);
            var progress = Database.GetLevelProgress(_levelId);

            var (prev, next) = Database.GetAdjacentLevelIds(_levelId);
            _prevId = prev;
            _nextId = next;
            _nextTitle = next is null ? null : Database.GetLevelDetail(next)?.Title;
            PrevButton.IsEnabled = prev is not null;
            NextButton.IsEnabled = next is not null;

            BuildCompletion(progress);
            BuildAside(level, sources.Count, progress, runnable);

            SmokeOk = level.BodyMd.Trim().Length > 0;
            SmokeSummary = $"id={_levelId} 正文={level.BodyMd.Length}字 代码={runnable.Code.Length}字 来源={sources.Count} " +
                           $"mode={(_readingOnly ? "reading" : "runnable")} " +
                           $"块={Markdown.Blocks} 图={Markdown.Images} 表={Markdown.Tables} 框={Markdown.Callouts} 进度={progress}";
            Logging.Write("run.log", $"LevelPage 加载完成: {SmokeSummary}");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            Logging.Write("run.log", $"LevelPage 加载失败: {ex}");
        }
    }

    private static string BuildGutter(string code)
    {
        var count = Math.Max(1, code.TrimEnd().Split('\n').Length);
        return string.Join("\n", Enumerable.Range(1, count));
    }

    private static string ProgressLabel(string progress) => progress switch
    {
        "done" => "已完成",
        "reading" => "进行中 · 已读正文",
        _ => "未开始",
    };

    private void BuildCompletion(string progress)
    {
        CompletionHost.Children.Clear();
        var done = progress == "done";
        if (_readingOnly)
        {
            CompletionHost.Children.Add(Step("读正文", true));
            CompletionHost.Children.Add(Step("标记已读", done));
            CompletionHost.Children.Add(Step("完成", done));

            if (!done)
            {
                var mark = new Button
                {
                    Content = "标记已读",
                    Style = (Style)Application.Current.Resources["PrimaryButtonStyle"],
                    Height = 28,
                    Padding = new Thickness(12, 0, 12, 0),
                    Margin = new Thickness(8, 0, 0, 0),
                };
                mark.Click += MarkReadingDone_Click;
                CompletionHost.Children.Add(mark);
                CompletionHost.Children.Add(new TextBlock
                {
                    Text = "阅读型关卡：读完正文后点「标记已读」完成",
                    FontSize = 12,
                    Foreground = R("MutedBrush"),
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }
            else
            {
                CompletionHost.Children.Add(new TextBlock
                {
                    Text = "本关已完成（阅读型）",
                    FontSize = 12,
                    Foreground = R("MutedBrush"),
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }
            return;
        }

        CompletionHost.Children.Add(Step("读正文", true));
        CompletionHost.Children.Add(Step("跑示例", done));
        CompletionHost.Children.Add(Step("完成", done));

        CompletionHost.Children.Add(new TextBlock
        {
            Text = done ? "本关已完成" : "读完正文 + 跑通示例后完成",
            FontSize = 12,
            Foreground = R("MutedBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
    }

    private void MarkReadingDone_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var newly = Database.MarkLevelDone(_levelId);
            var progress = Database.GetLevelProgress(_levelId);
            BuildCompletion(progress);
            Logging.Write("run.log", $"阅读关标记完成: id={_levelId} newly={newly} progress={progress}");
            if (sender is Button button) button.IsEnabled = false;
        }
        catch (Exception ex)
        {
            Logging.Write("run.log", $"阅读关标记完成失败: {_levelId} {ex.Message}");
        }
    }

    private UIElement Step(string label, bool done)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(new FontIcon
        {
            Glyph = done ? "\uE73E" : "\uE739",
            FontSize = 12,
            Foreground = done ? R("OkBrush") : R("FaintBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        panel.Children.Add(Text(label, 12, done ? "TextBrush" : "MutedBrush"));
        return panel;
    }

    private void RenderSources(List<Database.LevelSourceInfo> sources)
    {
        SourcesHeader.Text = $"参考 {sources.Count} 个来源";
        SourcesHost.Children.Clear();

        if (sources.Count == 0)
        {
            SourcesHost.Children.Add(Text(
                "本关还没有录入来源。正式内容在 W7–W8 终审时会补齐至少 2 条（讲法参考 + 事实核对），现在显示 0 是正常的。",
                12, "MutedBrush", wrap: true));
            return;
        }

        foreach (var source in sources)
        {
            var panel = new StackPanel { Spacing = 4, Padding = new Thickness(0, 12, 0, 12) };

            var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            titleRow.Children.Add(Text(source.Title, 12, "TextBrush", wrap: true));
            titleRow.Children.Add(new Border
            {
                BorderBrush = R("LineBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(4, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = source.UsedFor,
                    FontSize = 10,
                    FontFamily = Mono,
                    Foreground = R("MutedBrush"),
                },
            });
            panel.Children.Add(titleRow);

            if (Uri.TryCreate(source.Url, UriKind.Absolute, out var uri))
            {
                var link = new HyperlinkButton
                {
                    Content = source.Url,
                    NavigateUri = uri,
                    Padding = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    FontFamily = Mono,
                    FontSize = 11,
                    Foreground = R("AccentTextBrush"),
                };
                panel.Children.Add(link);
            }
            else
            {
                panel.Children.Add(Text(source.Url, 11, "MutedBrush", mono: true, wrap: true));
            }

            SourcesHost.Children.Add(new Border
            {
                BorderBrush = R("LineBrush"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = panel,
            });
        }
    }

    private void BuildAside(Database.LevelDetail level, int sourceCount, string progress, Runnable runnable)
    {
        AsideHost.Children.Clear();

        var cap = Text("本关进度", 11, "MutedBrush", mono: true);
        cap.CharacterSpacing = 120;
        AsideHost.Children.Add(cap);

        var status = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 12, 0, 8) };
        status.Children.Add(new Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = progress == "done" ? R("OkBrush") : progress == "reading" ? R("AccentBrush") : R("FaintBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        status.Children.Add(Text(ProgressLabel(progress), 12, "TextBrush"));
        AsideHost.Children.Add(status);

        AddKv("预计用时", "8 min");
        AddKv("正文字数", level.BodyMd.Length.ToString());
        AddKv("示例", string.IsNullOrWhiteSpace(runnable.Code) ? "—" : "1 个");
        AddKv("来源", $"{sourceCount} 条");

        var next = new StackPanel { Spacing = 6, Margin = new Thickness(0, 20, 0, 0) };
        var nextCap = Text("下一关", 11, "MutedBrush", mono: true);
        nextCap.CharacterSpacing = 80;
        next.Children.Add(nextCap);

        if (_nextId is not null)
        {
            var link = new Button
            {
                Content = _nextTitle ?? _nextId,
                Style = (Style)Application.Current.Resources["QuietButtonStyle"],
                Padding = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Left,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Tag = _nextId,
            };
            link.Click += (_, _) => Frame?.Navigate(typeof(LevelPage), link.Tag as string);
            next.Children.Add(link);
        }
        else
        {
            next.Children.Add(Text("已经是最后一关", 12, "MutedBrush"));
        }
        AsideHost.Children.Add(next);
    }

    private void AddKv(string key, string value)
    {
        var row = new Grid { Padding = new Thickness(0, 9, 0, 9) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var keyText = Text(key, 12, "MutedBrush");
        Grid.SetColumn(keyText, 0);
        row.Children.Add(keyText);

        var valueText = Text(value, 11, "TextBrush", mono: true);
        valueText.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(valueText, 1);
        row.Children.Add(valueText);

        AsideHost.Children.Add(new Border
        {
            BorderBrush = R("LineBrush"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = row,
        });
    }

    private void ShowError(string message)
    {
        SmokeOk = false;
        SmokeSummary = $"加载失败: {message}";

        TitleText.Text = "关卡加载失败";
        MetaText.Text = _levelId;
        ArticleMeta.Text = string.Empty;
        PlaceholderBanner.Visibility = Visibility.Collapsed;

        BodyHost.Children.Clear();
        BodyHost.Children.Add(Text(message, 13, "MutedBrush", wrap: true));

        SourcesHeader.Text = "参考 0 个来源";
        SourcesHost.Children.Clear();
        CompletionHost.Children.Clear();
        AsideHost.Children.Clear();
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (Frame is not null && Frame.CanGoBack) Frame.GoBack();
        else Frame?.Navigate(typeof(LearnPage));
    }

    private void PrevButton_Click(object sender, RoutedEventArgs e)
    {
        if (_prevId is not null) Frame?.Navigate(typeof(LevelPage), _prevId);
    }

    private void NextButton_Click(object sender, RoutedEventArgs e)
    {
        if (_nextId is not null) Frame?.Navigate(typeof(LevelPage), _nextId);
    }

    private void RunButton_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_levelId)) Frame?.Navigate(typeof(LabPage), _levelId);
    }

    private async void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var package = new DataPackage();
            package.SetText(CodeText.Text);
            Clipboard.SetContent(package);
            CopyButton.Content = new TextBlock { Text = "已复制", FontSize = 11, Foreground = R("OkBrush") };
            await Task.Delay(1200);
            CopyButton.Content = new FontIcon { Glyph = "\uE8C8", FontSize = 14, Foreground = R("MutedBrush") };
        }
        catch (Exception ex)
        {
            Logging.Write("run.log", $"LevelPage 复制失败: {ex.Message}");
        }
    }

    /// <summary>level.runnable_json 的形状：{lang, code, expected_output}（契约见 level.schema.json）。</summary>
    private sealed record Runnable(string Lang, string Code, string ExpectedOutput)
    {
        public static Runnable Parse(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                string Get(string name) =>
                    root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
                        ? value.GetString() ?? string.Empty
                        : string.Empty;

                var lang = Get("lang").Trim().ToUpperInvariant();
                return new Runnable(lang.Length == 0 ? "C" : lang, Get("code"), Get("expected_output"));
            }
            catch
            {
                return new Runnable("C", json.Trim(), string.Empty);
            }
        }
    }
}
