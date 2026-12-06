using System.Text.Json;
using HongJiInn.Desktop.Data;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI;

namespace HongJiInn.Desktop.Views;

/// <summary>
/// 关卡阅读器（PT-6/PT-7）：正文、可运行示例、底部「参考 N 个来源」折叠区。
/// 打开即把进度记为 reading；done 要等跑通示例（W4 实验室接入）才会写入，不在这里假装完成。
/// </summary>
public sealed partial class LevelPage : Page
{
    /// <summary>冒烟测试读取的加载结果，格式见 LoadLevel 末尾。</summary>
    public string SmokeSummary { get; private set; } = "(未加载)";

    public bool SmokeOk { get; private set; }

    private string _levelId = string.Empty;

    public LevelPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateContentWidth();
    }

    /// <summary>阅读栏宽：最多 820，窗口更窄时跟着缩。</summary>
    private void UpdateContentWidth()
    {
        if (ActualWidth <= 0) return;
        ContentColumn.Width = Math.Min(820, ActualWidth);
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

            MetaText.Text = $"{level.ChapterTitle} · {level.Node}";
            TitleText.Text = level.Title;
            PlaceholderBar.IsOpen = level.IsPlaceholder;

            BodyHost.Children.Clear();
            MarkdownLite.RenderInto(BodyHost, level.BodyMd);

            var runnable = Runnable.Parse(level.RunnableJson);
            CodeLang.Text = runnable.Lang;
            CodeText.Text = runnable.Code;
            ExpectedText.Text = runnable.ExpectedOutput;
            ExpectedHost.Visibility = string.IsNullOrWhiteSpace(runnable.ExpectedOutput)
                ? Visibility.Collapsed
                : Visibility.Visible;

            var sources = Database.GetLevelSources(_levelId);
            RenderSources(sources);

            Database.MarkLevelReading(_levelId);
            var progress = Database.GetLevelProgress(_levelId);
            StatusText.Text = $"当前进度：{ProgressLabel(progress)}　·　正文 {level.BodyMd.Length} 字　·　来源 {sources.Count} 个";

            SmokeOk = level.BodyMd.Trim().Length > 0 && runnable.Code.Trim().Length > 0;
            SmokeSummary = $"id={_levelId} 正文={level.BodyMd.Length}字 代码={runnable.Code.Length}字 来源={sources.Count} 进度={progress}";
            Logging.Write("run.log", $"LevelPage 加载完成: {SmokeSummary}");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            Logging.Write("run.log", $"LevelPage 加载失败: {ex}");
        }
    }

    private static string ProgressLabel(string progress) => progress switch
    {
        "done" => "已完成",
        "reading" => "进行中",
        _ => "未开始",
    };

    /// <summary>PT-7：底部折叠区显示「参考 N 个来源」，0 条时给出解释而不是空白。</summary>
    private void RenderSources(List<Database.LevelSourceInfo> sources)
    {
        SourcesHeader.Text = $"参考 {sources.Count} 个来源";
        SourcesHost.Children.Clear();

        if (sources.Count == 0)
        {
            SourcesHost.Children.Add(new TextBlock
            {
                Text = "本关还没有录入来源。正式内容在 W7–W8 终审时会补齐至少 2 条（讲法参考 + 事实核对），现在显示 0 是正常的。",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 13,
                Opacity = 0.65,
            });
            return;
        }

        foreach (var source in sources)
        {
            var panel = new StackPanel { Spacing = 4 };

            var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            titleRow.Children.Add(new TextBlock
            {
                Text = source.Title,
                FontSize = 14,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
            });
            titleRow.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0x1F, 0x80, 0x80, 0x80)),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 1, 6, 1),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = source.UsedFor, FontSize = 11, Opacity = 0.75 },
            });
            panel.Children.Add(titleRow);

            if (Uri.TryCreate(source.Url, UriKind.Absolute, out var uri))
            {
                panel.Children.Add(new HyperlinkButton
                {
                    Content = source.Url,
                    NavigateUri = uri,
                    FontSize = 12,
                    Padding = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                });
            }
            else
            {
                panel.Children.Add(new TextBlock
                {
                    Text = source.Url,
                    FontSize = 12,
                    Opacity = 0.6,
                    TextWrapping = TextWrapping.Wrap,
                });
            }

            SourcesHost.Children.Add(panel);
        }
    }

    private void ShowError(string message)
    {
        SmokeOk = false;
        SmokeSummary = $"加载失败: {message}";

        TitleText.Text = "关卡加载失败";
        MetaText.Text = _levelId;
        StatusText.Text = string.Empty;
        PlaceholderBar.IsOpen = false;

        BodyHost.Children.Clear();
        BodyHost.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });

        SourcesHeader.Text = "参考 0 个来源";
        SourcesHost.Children.Clear();
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (Frame is not null && Frame.CanGoBack) Frame.GoBack();
        else Frame?.Navigate(typeof(LearnPage));
    }

    private async void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var package = new DataPackage();
            package.SetText(CodeText.Text);
            Clipboard.SetContent(package);
            CopyButton.Content = "已复制";
            await Task.Delay(1200);
            CopyButton.Content = "复制代码";
        }
        catch (Exception ex)
        {
            CopyButton.Content = "复制失败";
            Logging.Write("run.log", $"LevelPage 复制失败: {ex.Message}");
            await Task.Delay(1500);
            CopyButton.Content = "复制代码";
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
                // 数据坏了也要把原文显示出来，别让阅读器整页挂掉
                return new Runnable("C", json.Trim(), string.Empty);
            }
        }
    }
}
