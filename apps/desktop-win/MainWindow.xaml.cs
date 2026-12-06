using HongJiInn.Desktop.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.UI;

namespace HongJiInn.Desktop;

public sealed partial class MainWindow : Window
{
    public static MainWindow? Instance { get; private set; }

    private readonly Dictionary<string, (Border Indicator, FontIcon Icon, Button Button)> _nav = new();

    public MainWindow()
    {
        Instance = this;
        Logging.Write("run.log", "MainWindow ctor");
        InitializeComponent();

        _nav["today"] = (NavTodayIndicator, NavTodayIcon, NavTodayButton);
        _nav["learn"] = (NavLearnIndicator, NavLearnIcon, NavLearnButton);
        _nav["lab"] = (NavLabIndicator, NavLabIcon, NavLabButton);
        _nav["problems"] = (NavProblemsIndicator, NavProblemsIcon, NavProblemsButton);
        _nav["profile"] = (NavProfileIndicator, NavProfileIcon, NavProfileButton);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarRegion);
        ApplyCaptionButtonColors();

        ContentFrame.Navigated += ContentFrame_Navigated;
        NavigateTo("today");
        RefreshStatusCounts();

        // 无头冒烟测试：五个导航页 + 学习路径 + 关卡阅读器，记录结果后退出（供构建后自动验证）
        if (Environment.GetEnvironmentVariable("HONGJI_SMOKE") == "1")
        {
            DispatcherQueue.TryEnqueue(RunSmokeTest);
        }
    }

    /// <summary>页面自己改标题栏文案 / 导航选中时调用（如阅读器、实验室）。</summary>
    public void SetContext(string pageLabel, string navTag)
    {
        PageLabel.Text = pageLabel;
        UpdateNav(navTag);
    }

    /// <summary>实验室跑完 Docker / 本机降级后回写状态栏。</summary>
    public void SetDockerStatus(bool ok, string text)
    {
        DockerDot.Fill = (Brush)Application.Current.Resources[ok ? "OkBrush" : "WarnBrush"];
        DockerText.Text = text;
    }

    public void NavigateTo(string tag)
    {
        var page = tag switch
        {
            "today" => typeof(TodayPage),
            "learn" => typeof(LearnPage),
            "lab" => typeof(LabPage),
            "problems" => typeof(ProblemsPage),
            "profile" => typeof(ProfilePage),
            _ => typeof(TodayPage),
        };

        if (ContentFrame.CurrentSourcePageType != page)
        {
            ContentFrame.Navigate(page);
            Logging.Write("run.log", $"导航到 {page.Name}");
        }
        else
        {
            UpdateNav(tag);
        }
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag }) NavigateTo(tag);
    }

    private void ContentFrame_Navigated(object sender, NavigationEventArgs e)
    {
        var page = e.SourcePageType;
        if (page == typeof(TodayPage)) SetContext("今日", "today");
        else if (page == typeof(LearnPage)) SetContext("学习", "learn");
        else if (page == typeof(LabPage)) SetContext("实验室", "lab");
        else if (page == typeof(ProblemsPage)) SetContext("题集", "problems");
        else if (page == typeof(ProfilePage)) SetContext("我的", "profile");
        else if (page == typeof(LevelPage)) SetContext("学习 / 关卡", "learn");
    }

    private void UpdateNav(string activeTag)
    {
        var textStrong = (Brush)Application.Current.Resources["TextStrongBrush"];
        var muted = (Brush)Application.Current.Resources["MutedBrush"];
        var surface2 = (Brush)Application.Current.Resources["Surface2Brush"];
        var transparent = new SolidColorBrush(Colors.Transparent);

        foreach (var (tag, item) in _nav)
        {
            var active = tag == activeTag;
            item.Indicator.Opacity = active ? 1 : 0;
            item.Icon.Foreground = active ? textStrong : muted;
            item.Button.Background = active ? surface2 : transparent;
        }
    }

    private void ApplyCaptionButtonColors()
    {
        try
        {
            var titleBar = AppWindow.TitleBar;
            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
            titleBar.ButtonForegroundColor = Color.FromArgb(0xFF, 0xE8, 0xE5, 0xDF);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(0xFF, 0x7C, 0x81, 0x8A);
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF);
            titleBar.ButtonHoverForegroundColor = Colors.White;
            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF);
            titleBar.ButtonPressedForegroundColor = Colors.White;
        }
        catch (Exception ex)
        {
            Logging.Write("run.log", $"标题栏配色失败（继续）: {ex.Message}");
        }
    }

    private void RefreshStatusCounts()
    {
        try
        {
            var levels = Data.Database.GetChaptersWithLevels().Sum(c => c.Levels.Count);
            FooterCounts.Text = $"{levels} 关 · 0 题";
        }
        catch (Exception ex)
        {
            Logging.Write("run.log", $"状态栏统计失败: {ex.Message}");
        }
    }

    private async void RunSmokeTest()
    {
        await Task.Delay(800); // 等首页 Loaded 完成，确保数据层被真正调用
        var failed = 0;

        foreach (var tag in new[] { "today", "learn", "lab", "problems", "profile" })
        {
            try
            {
                NavigateTo(tag);
                await Task.Delay(300); // 让页面构造/加载跑完
                var page = ContentFrame.Content;
                Logging.Write("run.log", $"smoke nav {tag} -> {page?.GetType().Name ?? "(null)"}");
                if (page is null) failed++;

                // 学习页：验证 30 关分组列表真的从 SQLite 读出来了
                if (page is LearnPage learn)
                {
                    Logging.Write("run.log", $"smoke learn-page {learn.SmokeSummary}");
                    if (!learn.SmokeOk) failed++;
                }
            }
            catch (Exception ex)
            {
                failed++;
                Logging.Write("run.log", $"smoke nav {tag} FAILED: {ex.GetType().Name}: {ex.Message}");
            }
        }

        // 关卡阅读器：用「今日推荐」那一关，验证正文 / 示例 / 来源区都真的加载了
        try
        {
            var today = Data.Database.GetTodayLevel();
            if (today is null)
            {
                failed++;
                Logging.Write("run.log", "smoke level-reader FAILED: 没有今日推荐关卡");
            }
            else
            {
                ContentFrame.Navigate(typeof(LevelPage), today.Id);
                await Task.Delay(400);

                if (ContentFrame.Content is LevelPage reader && reader.SmokeOk)
                {
                    Logging.Write("run.log", $"smoke level-reader {reader.SmokeSummary}");
                }
                else
                {
                    failed++;
                    var detail = (ContentFrame.Content as LevelPage)?.SmokeSummary ?? "(null)";
                    Logging.Write("run.log", $"smoke level-reader FAILED: {detail}");
                }
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke level-reader FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        // 实验室：W4 验证 WebView2 + 本地 Monaco 真的起来了
        try
        {
            var level = Data.Database.GetTodayLevel();
            if (level is null)
            {
                failed++;
                Logging.Write("run.log", "smoke lab FAILED: 没有可用的关卡");
            }
            else
            {
                ContentFrame.Navigate(typeof(LabPage), level.Id);
                var ready = false;
                for (var i = 0; i < 24; i++)
                {
                    await Task.Delay(250);
                    if (ContentFrame.Content is LabPage lab && lab.ReadyForInput)
                    {
                        ready = true;
                        Logging.Write("run.log", $"smoke lab-web {lab.SmokeSummary}");
                        break;
                    }
                }
                if (!ready)
                {
                    failed++;
                    Logging.Write("run.log", "smoke lab-web FAILED: WebView2 / 本机编辑器均未就绪");
                }
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke lab FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        Logging.Write("run.log", failed == 0 ? "SMOKE PASS" : $"SMOKE FAIL ({failed})");
        Application.Current.Exit();
    }
}
