using HongJiInn.Desktop.Judge;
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
        _ = RefreshJudgeEnvironmentAsync();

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
        else if (page == typeof(ProblemPage)) SetContext("题集 / 题目", "problems");
        else if (page == typeof(JudgeResultPage)) SetContext("题集 / 判题", "problems");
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

    /// <summary>状态栏统计：关卡数 + 题集题数（判题通过后刷新）。</summary>
    public void RefreshStatusCounts()
    {
        try
        {
            var levels = Data.Database.GetChaptersWithLevels().Sum(c => c.Levels.Count);
            var problems = Data.Database.GetProblemCount();
            FooterCounts.Text = $"{levels} 关 · {problems} 题";
        }
        catch (Exception ex)
        {
            Logging.Write("run.log", $"状态栏统计失败: {ex.Message}");
        }
    }

    /// <summary>启动与设置页刷新时调用：LB-7 体检结果如实写进状态栏。</summary>
    public async Task RefreshJudgeEnvironmentAsync()
    {
        try
        {
            var report = await JudgeEnvironment.RefreshAsync();
            SetDockerStatus(report.Mode == "docker", report.Summary);
            Logging.Write("run.log", $"状态栏判题环境: {report.Summary}");
        }
        catch (Exception ex)
        {
            SetDockerStatus(false, "Docker 检测失败");
            Logging.Write("run.log", $"环境体检失败: {ex.Message}");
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

                // 题集页：W9 验证 30 题 + 每题 ≥5 用例 + 4 级提示 + 改编标注真的从 SQLite 读出来了
                if (page is ProblemsPage problems)
                {
                    Logging.Write("run.log", $"smoke problems-page {problems.SmokeSummary}");
                    if (!problems.SmokeOk) failed++;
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
            var smokeLevelId = Environment.GetEnvironmentVariable("HONGJI_SMOKE_LEVEL");
            var today = Data.Database.GetTodayLevel();
            if (today is null && string.IsNullOrWhiteSpace(smokeLevelId))
            {
                failed++;
                Logging.Write("run.log", "smoke level-reader FAILED: 没有今日推荐关卡");
            }
            else
            {
                var levelId = string.IsNullOrWhiteSpace(smokeLevelId) ? today!.Id : smokeLevelId!;
                ContentFrame.Navigate(typeof(LevelPage), levelId);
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
                for (var i = 0; i < 48; i++)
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

        // W5 判题环境体检：Docker CLI / 守护进程 / docker-users / 镜像 / 本机 gcc 都如实记录
        try
        {
            var env = await JudgeEnvironment.RefreshAsync();
            SetDockerStatus(env.Mode == "docker", env.Summary);
            Logging.Write("run.log",
                $"smoke judge-env mode={env.Mode} dockerCli={env.DockerCli} daemon={env.DockerDaemon} " +
                $"users={env.DockerUsersGroup} image={env.DockerImage} gcc={env.LocalGcc} | {env.Summary}");
            if (env.Mode == "none")
            {
                failed++;
                Logging.Write("run.log", "smoke judge-env FAILED: Docker 与本机 gcc 都不可用");
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke judge-env FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        // W9 判题自检：30 题正解全过、30 份错解全拦下、超时 / 截断 / 编译错误机制可用
        JudgeSelfTestReport? judge = null;
        try
        {
            judge = await JudgeSelfTest.RunAsync();
            Logging.Write("run.log", $"smoke judge 自检: {judge.Summary}");
            if (!judge.Ok) failed++;
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke judge FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        // 题目详情页：题面 / 样例 / 用例 / 提示条数
        var firstProblem = Data.Database.GetProblems().FirstOrDefault();
        if (firstProblem is null)
        {
            failed++;
            Logging.Write("run.log", "smoke problem-page FAILED: 没有题目");
        }
        else
        {
            try
            {
                ContentFrame.Navigate(typeof(ProblemPage), firstProblem.Id);
                await Task.Delay(350);
                if (ContentFrame.Content is ProblemPage problemPage && problemPage.SmokeOk)
                {
                    Logging.Write("run.log", $"smoke problem-page {problemPage.SmokeSummary}");
                }
                else
                {
                    failed++;
                    Logging.Write("run.log",
                        $"smoke problem-page FAILED: {(ContentFrame.Content as ProblemPage)?.SmokeSummary ?? "(null)"}");
                }
            }
            catch (Exception ex)
            {
                failed++;
                Logging.Write("run.log", $"smoke problem-page FAILED: {ex.GetType().Name}: {ex.Message}");
            }

            // 实验室题目模式：WebView2 或本机编辑器就绪，且加载的是判题模式（不是关卡示例）
            try
            {
                ContentFrame.Navigate(typeof(LabPage), new LabRequest(ProblemId: firstProblem.Id));
                var ready = false;
                for (var i = 0; i < 48; i++)
                {
                    await Task.Delay(250);
                    if (ContentFrame.Content is LabPage lab && lab.ReadyForInput)
                    {
                        ready = true;
                        Logging.Write("run.log", $"smoke lab-judge {lab.SmokeSummary}");
                        if (!lab.SmokeSummary.Contains("模式=judge", StringComparison.Ordinal)) failed++;
                        break;
                    }
                }
                if (!ready)
                {
                    failed++;
                    Logging.Write("run.log", "smoke lab-judge FAILED: WebView2 / 本机编辑器均未就绪");
                }
            }
            catch (Exception ex)
            {
                failed++;
                Logging.Write("run.log", $"smoke lab-judge FAILED: {ex.GetType().Name}: {ex.Message}");
            }
        }

        // 判题结果页：正解（通过）与错解（失败）各渲染一次，验证 PB-5 的期望 vs 实际块
        async Task CheckResultPageAsync(JudgeResult? result, string code, string label)
        {
            if (result is null || string.IsNullOrWhiteSpace(code))
            {
                failed++;
                Logging.Write("run.log", $"smoke judge-result {label} FAILED: 没有可用的判题结果");
                return;
            }

            try
            {
                ContentFrame.Navigate(typeof(JudgeResultPage), new JudgeResultRequest(result, code));
                await Task.Delay(300);
                if (ContentFrame.Content is JudgeResultPage resultPage && resultPage.SmokeOk)
                {
                    Logging.Write("run.log", $"smoke judge-result {label} {resultPage.SmokeSummary}");
                }
                else
                {
                    failed++;
                    Logging.Write("run.log",
                        $"smoke judge-result {label} FAILED: " +
                        $"{(ContentFrame.Content as JudgeResultPage)?.SmokeSummary ?? "(null)"}");
                }
            }
            catch (Exception ex)
            {
                failed++;
                Logging.Write("run.log", $"smoke judge-result {label} FAILED: {ex.GetType().Name}: {ex.Message}");
            }
        }

        await CheckResultPageAsync(judge?.SampleResult, judge?.SampleCode ?? string.Empty, "passed");
        await CheckResultPageAsync(judge?.SampleFailureResult, judge?.SampleFailureCode ?? string.Empty, "failed");

        // W6 内容管线：approved 关卡应进入学习路径（普通库为 0，W6 临时库用于验证）
        try
        {
            var approved = Data.Database.GetApprovedLevelCount();
            var contentStats = Data.Database.GetContentDraftStats();
            Logging.Write("run.log",
                $"smoke content approved={approved} draft={contentStats.Pending} " +
                $"approvedDrafts={contentStats.Approved} rejected={contentStats.Rejected}");
        }
        catch (Exception ex)
        {
            Logging.Write("run.log", $"smoke content 统计失败: {ex.Message}");
        }

        Logging.Write("run.log", failed == 0 ? "SMOKE PASS" : $"SMOKE FAIL ({failed})");
        Application.Current.Exit();
    }
}
