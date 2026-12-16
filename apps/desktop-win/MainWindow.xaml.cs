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
        _nav["kb"] = (NavKnowledgeIndicator, NavKnowledgeIcon, NavKnowledgeButton);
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

        // 无头冒烟测试：导航页 + 学习路径 + 知识库 + 关卡阅读器，记录结果后退出（供构建后自动验证）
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
            "kb" => typeof(KnowledgePage),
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
        else if (page == typeof(KnowledgePage)) SetContext("知识库", "kb");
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
            titleBar.ButtonForegroundColor = Color.FromArgb(0xFF, 0x18, 0x18, 0x1B);
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(0xFF, 0x8A, 0x8A, 0x94);
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(0xFF, 0xE4, 0xE4, 0xE7);
            titleBar.ButtonHoverForegroundColor = Color.FromArgb(0xFF, 0x18, 0x18, 0x1B);
            titleBar.ButtonPressedBackgroundColor = Color.FromArgb(0xFF, 0xD3, 0xD3, 0xD8);
            titleBar.ButtonPressedForegroundColor = Color.FromArgb(0xFF, 0x18, 0x18, 0x1B);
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

        foreach (var tag in new[] { "today", "learn", "kb", "lab", "problems", "profile" })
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

                // 知识库：17 本手册 / 324 章，书与小节大标题可折叠
                if (page is KnowledgePage kb)
                {
                    kb.RunSmokeChecks();
                    Logging.Write("run.log", $"smoke kb {kb.SmokeSummary}");
                    if (!kb.SmokeOk) failed++;
                }

                // 题集页：W9 验证 30 题 + 每题 ≥5 用例 + 4 级提示 + 改编标注真的从 SQLite 读出来了
                if (page is ProblemsPage problems)
                {
                    Logging.Write("run.log", $"smoke problems-page {problems.SmokeSummary}");
                    if (!problems.SmokeOk) failed++;
                }

                // W12 设置页：真导出一次 Markdown，确认统计开关可读
                if (page is ProfilePage profile)
                {
                    profile.RunSmokeChecks();
                    Logging.Write("run.log", $"smoke profile {profile.SmokeSummary}");
                    if (!profile.SmokeOk) failed++;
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

        // v0.9 阅读型关卡：打开 fstudy HTML 第 1 关，确认无运行示例、正文可读、可标记已读
        try
        {
            ContentFrame.Navigate(typeof(LevelPage), "v9.html.01");
            await Task.Delay(500);
            if (ContentFrame.Content is LevelPage reading && reading.SmokeOk && reading.IsReadingOnly
                && reading.QuizCount >= 3 && reading.KeywordCount > 0)
            {
                Logging.Write("run.log", $"smoke reading-level {reading.SmokeSummary}");
                Logging.Write("run.log",
                    $"smoke reading-quiz quiz={reading.QuizCount} keywords={reading.KeywordCount} mode=reading");
            }
            else
            {
                failed++;
                var detail = (ContentFrame.Content as LevelPage)?.SmokeSummary ?? "(null)";
                Logging.Write("run.log", $"smoke reading-level FAILED: {detail}");
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke reading-level FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        // v0.12 新增阅读方向：C++ 第 1 关（章节导读 / 关键词 / 3 道自测都要有）
        try
        {
            ContentFrame.Navigate(typeof(LevelPage), "v9.cpp.01");
            await Task.Delay(500);
            if (ContentFrame.Content is LevelPage readingNew && readingNew.SmokeOk && readingNew.IsReadingOnly
                && readingNew.QuizCount >= 3 && readingNew.KeywordCount > 0)
            {
                Logging.Write("run.log", $"smoke reading-level-new {readingNew.SmokeSummary}");
                Logging.Write("run.log",
                    $"smoke reading-new-quiz quiz={readingNew.QuizCount} keywords={readingNew.KeywordCount} mode=reading");
            }
            else
            {
                failed++;
                var detail = (ContentFrame.Content as LevelPage)?.SmokeSummary ?? "(null)";
                Logging.Write("run.log", $"smoke reading-level-new FAILED: {detail}");
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke reading-level-new FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        // v0.11 章节导读：关键词表 / 代码骨架 / 读法 / 常见误区
        try
        {
            ContentFrame.Navigate(typeof(ChapterPage), "c");
            await Task.Delay(400);
            if (ContentFrame.Content is ChapterPage chapterPage && chapterPage.SmokeOk)
            {
                Logging.Write("run.log", $"smoke chapter-guide {chapterPage.SmokeSummary}");
            }
            else
            {
                failed++;
                Logging.Write("run.log",
                    $"smoke chapter-guide FAILED: {(ContentFrame.Content as ChapterPage)?.SmokeSummary ?? "(null)"}");
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke chapter-guide FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        // v0.12 新增章节导读：C 语言算法（关键词表 / 代码骨架 / 读法 / 常见误区）
        try
        {
            ContentFrame.Navigate(typeof(ChapterPage), "v9.algo-c");
            await Task.Delay(400);
            if (ContentFrame.Content is ChapterPage chapterPageNew && chapterPageNew.SmokeOk)
            {
                Logging.Write("run.log", $"smoke chapter-guide-new {chapterPageNew.SmokeSummary}");
            }
            else
            {
                failed++;
                Logging.Write("run.log",
                    $"smoke chapter-guide-new FAILED: {(ContentFrame.Content as ChapterPage)?.SmokeSummary ?? "(null)"}");
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke chapter-guide-new FAILED: {ex.GetType().Name}: {ex.Message}");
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
                for (var i = 0; i < 96; i++)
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

        // v0.11.3：实验室 C 运行必须真的跑通（Docker 守护进程未启动时降级本机 gcc）。
        // 旧实现只认 cannot connect / error during connect，不认 Docker Desktop 的
        // failed to connect to the docker API，且没按环境体检结果跳过 Docker，C 运行会直接报错。
        try
        {
            ContentFrame.Navigate(typeof(LabPage), null);
            LabPage? cLab = null;
            for (var i = 0; i < 48; i++)
            {
                await Task.Delay(250);
                if (ContentFrame.Content is LabPage lab && lab.ReadyForInput)
                {
                    cLab = lab;
                    break;
                }
            }
            if (cLab is null)
            {
                failed++;
                Logging.Write("run.log", "smoke lab-c-run FAILED: WebView2 / 本机编辑器均未就绪");
            }
            else
            {
                var run = await cLab.RunForSmokeAsync();
                var stdout = (run.Stdout ?? string.Empty).Trim();
                var ok = run.ExitCode == 0 && stdout == "5050" && (run.Mode == "docker" || run.Mode == "local");
                var note = (run.Note ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
                if (note.Length > 100) note = note[..100] + "…";
                var outShort = stdout.Length > 40 ? stdout[..40] : stdout;
                Logging.Write("run.log",
                    $"smoke lab-c-run mode={run.Mode} exit={run.ExitCode} out={outShort} ok={ok} note={note}");
                if (ok)
                {
                    Logging.Write("run.log", $"smoke lab-c-run-ok mode={run.Mode} exit=0 out=5050");
                }
                else
                {
                    failed++;
                    Logging.Write("run.log",
                        $"smoke lab-c-run FAILED: mode={run.Mode} exit={run.ExitCode} out={outShort}");
                }
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke lab-c-run FAILED: {ex.GetType().Name}: {ex.Message}");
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

        // W13 Python 判题自检（15 题）+ 15 关可运行示例自检
        try
        {
            var pythonJudge = await JudgeSelfTest.RunAsync("python");
            Logging.Write("run.log", $"smoke python judge 自检: {pythonJudge.Summary}");
            if (!pythonJudge.Ok) failed++;

            var pythonLevels = await PythonLevelSelfTest.RunAsync();
            Logging.Write("run.log", $"smoke python levels 自检: {pythonLevels.Summary}");
            if (!pythonLevels.Ok) failed++;
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke python FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        // W14 JavaScript 判题自检（15 题）+ 15 关可运行示例自检
        try
        {
            var jsJudge = await JudgeSelfTest.RunAsync("javascript");
            Logging.Write("run.log", $"smoke js judge 自检: {jsJudge.Summary}");
            if (!jsJudge.Ok) failed++;

            var jsLevels = await NodeLevelSelfTest.RunAsync();
            Logging.Write("run.log", $"smoke js levels 自检: {jsLevels.Summary}");
            if (!jsLevels.Ok) failed++;
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke js FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        // v0.11 语言变体自检：每种语言抽一个非原语言变体，验证应用侧变体存储与判题接线
        try
        {
            var variantJudge = await JudgeSelfTest.RunVariantsAsync();
            Logging.Write("run.log", $"smoke variant 自检: {variantJudge.Summary}");
            if (!variantJudge.Ok) failed++;
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke variant FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        // v0.8：60 个长课「动手实验」真跑 + 长文/表格/提示框/漫画渲染检查
        try
        {
            var courseLevels = await CourseLevelSelfTest.RunAsync();
            Logging.Write("run.log", $"smoke course 自检: {courseLevels.Summary}");
            if (!courseLevels.Ok) failed++;

            var probe = Data.SeedCourseContent.Chapters.First(c => c.Key == "c/05-pointer");
            ContentFrame.Navigate(typeof(LevelPage), Data.SeedCourseContent.LevelId(probe));
            await Task.Delay(600);
            var coursePage = ContentFrame.Content as LevelPage;
            if (coursePage is null)
            {
                failed++;
                Logging.Write("run.log", "smoke course-page FAILED: 没有加载到长课阅读页");
            }
            else
            {
                for (var i = 0; i < 30; i++)
                {
                    var stats = coursePage.Markdown;
                    if (stats.Images > 0 && stats.ImagesLoaded + stats.ImagesFailed >= stats.Images) break;
                    await Task.Delay(150);
                }
                var md = coursePage.Markdown;
                if (!coursePage.SmokeOk || md.Images == 0 || md.ImagesFailed != 0
                    || md.ImagesLoaded != md.Images || md.Tables == 0 || md.Callouts == 0)
                {
                    failed++;
                    Logging.Write("run.log",
                        $"smoke course-page FAILED: ok={coursePage.SmokeOk} blocks={md.Blocks} images={md.ImagesLoaded}/{md.Images} " +
                        $"failed={md.ImagesFailed} tables={md.Tables} callouts={md.Callouts}");
                }
                else
                {
                    Logging.Write("run.log", $"smoke course-page {coursePage.SmokeSummary}");
                    Logging.Write("run.log",
                        $"course-page blocks={md.Blocks} tables={md.Tables} callouts={md.Callouts} " +
                        $"images={md.ImagesLoaded}/{md.Images} failed={md.ImagesFailed}");
                }
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke course FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        // W10 错题入口：用自检里真实判失败的错解，按实验室判题同一写入路径落一条 submission，
        // 再重建今日页，验证「最近错题」有条目、且每条都绑定了点击跳转（PT-3 / PB-7）。
        try
        {
            var existingWrong = Data.Database.GetRecentWrongProblems();
            if (existingWrong.Count == 0 && judge?.SampleFailureResult is { } wrongResult
                && !string.IsNullOrWhiteSpace(judge.SampleFailureCode))
            {
                var submissionId = Data.Database.SaveSubmission(
                    wrongResult.ProblemId, "c", judge.SampleFailureCode, wrongResult.Status,
                    wrongResult.FailedCase, wrongResult.DurationMs);
                Data.Database.RecordProblemAttempt(wrongResult.ProblemId, wrongResult.Status);
                Logging.Write("run.log",
                    $"smoke wrong-seed submission={submissionId} problem={wrongResult.ProblemId} " +
                    $"status={wrongResult.Status} failedCase={wrongResult.FailedCase?.ToString() ?? "-"}");
            }

            NavigateTo("today");
            await Task.Delay(350);
            if (ContentFrame.Content is TodayPage wrongPage)
            {
                var wrong = Data.Database.GetRecentWrongProblems();
                if (wrong.Count == 0 || wrongPage.WrongClickable != wrong.Count)
                {
                    failed++;
                    Logging.Write("run.log",
                        $"smoke wrong-list FAILED: count={wrong.Count} clickable={wrongPage.WrongClickable}");
                }
                else
                {
                    Logging.Write("run.log",
                        $"smoke wrong-list {wrongPage.WrongSummary} first={wrong[0].Id} " +
                        $"last={wrong[0].LastResult} attempts={wrong[0].Attempts}");
                    Logging.Write("run.log",
                        $"wrong-list nonempty=1 clickable={wrongPage.WrongClickable} first={wrong[0].Id}");
                }
            }
            else
            {
                failed++;
                Logging.Write("run.log", "smoke wrong-list FAILED: 今日页没有加载");
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke wrong-list FAILED: {ex.GetType().Name}: {ex.Message}");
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

                    // W10：4 级提示逐级解锁，冒烟把 4 级全部解锁并校验渲染数
                    problemPage.RevealAllHints();
                    if (problemPage.HintsRevealed != 4)
                    {
                        failed++;
                        Logging.Write("run.log",
                            $"smoke problem-hints FAILED: revealed={problemPage.HintsRevealed}/4");
                    }
                    else
                    {
                        Logging.Write("run.log",
                            $"smoke problem-hints hints=4 revealed={problemPage.HintsRevealed} " +
                            $"problem={firstProblem.Id}");
                    }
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

            // W10 改编题详情页：PB-3 的「改编自 …」+ 原题外链必须渲染出来
            try
            {
                var adapted = Data.Database.GetProblems()
                    .FirstOrDefault(p => p.SourceType == "adapted");
                if (adapted is null)
                {
                    failed++;
                    Logging.Write("run.log", "smoke problem-adapted FAILED: 题库里没有改编题");
                }
                else
                {
                    ContentFrame.Navigate(typeof(ProblemPage), adapted.Id);
                    await Task.Delay(350);
                    if (ContentFrame.Content is ProblemPage adaptedPage
                        && adaptedPage.SmokeOk && adaptedPage.OriginLinkOk)
                    {
                        Logging.Write("run.log",
                            $"smoke problem-adapted id={adapted.Id} origin=ok {adaptedPage.SmokeSummary}");
                    }
                    else
                    {
                        failed++;
                        Logging.Write("run.log",
                            $"smoke problem-adapted FAILED: id={adapted.Id} " +
                            $"origin={(ContentFrame.Content as ProblemPage)?.OriginLinkOk}");
                    }
                }
            }
            catch (Exception ex)
            {
                failed++;
                Logging.Write("run.log", $"smoke problem-adapted FAILED: {ex.GetType().Name}: {ex.Message}");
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

        // W13：Python 题目详情（语言标签 + 5 用例 + 4 级提示）
        try
        {
            var pyProblem = Data.Database.GetProblems().FirstOrDefault(p => p.Lang == "python");
            if (pyProblem is null)
            {
                failed++;
                Logging.Write("run.log", "smoke python-problem-page FAILED: 题库里没有 Python 题");
            }
            else
            {
                ContentFrame.Navigate(typeof(ProblemPage), pyProblem.Id);
                await Task.Delay(350);
                if (ContentFrame.Content is ProblemPage pyPage && pyPage.SmokeOk
                    && pyPage.SmokeSummary.Contains("当前=python", StringComparison.Ordinal))
                {
                    Logging.Write("run.log", $"smoke python-problem-page {pyPage.SmokeSummary}");
                }
                else
                {
                    failed++;
                    Logging.Write("run.log",
                        $"smoke python-problem-page FAILED: " +
                        $"{(ContentFrame.Content as ProblemPage)?.SmokeSummary ?? "(null)"}");
                }
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke python-problem-page FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        // W13：Python 关卡进入实验室时按 python 语言加载（编辑器模式/运行环境标签）
        try
        {
            var pyLevelId = Data.SeedCourseContent.LevelId(
                Data.SeedCourseContent.Chapters.First(c => c.Lang == "python"));
            ContentFrame.Navigate(typeof(LabPage), pyLevelId);
            var ready = false;
            for (var i = 0; i < 48; i++)
            {
                await Task.Delay(250);
                if (ContentFrame.Content is LabPage lab && lab.ReadyForInput)
                {
                    ready = true;
                    Logging.Write("run.log", $"smoke python-lab {lab.SmokeSummary}");
                    if (!lab.SmokeSummary.Contains("lang=python", StringComparison.Ordinal)) failed++;
                    var switched = await lab.SwitchLanguageForSmokeAsync("c");
                    if (switched)
                    {
                        Logging.Write("run.log", $"smoke lab-lang-switch {lab.SmokeSummary}");
                        Logging.Write("run.log", "smoke lab-lang-switch-ok from=python to=c");
                    }
                    else
                    {
                        failed++;
                        Logging.Write("run.log", "smoke lab-lang-switch FAILED: 没切到 c");
                    }
                    break;
                }
            }
            if (!ready)
            {
                failed++;
                Logging.Write("run.log", "smoke python-lab FAILED: WebView2 / 本机编辑器均未就绪");
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke python-lab FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        // W14：JavaScript 题目详情（语言标签 + 5 用例 + 4 级提示）
        try
        {
            var jsProblem = Data.Database.GetProblems().FirstOrDefault(p => p.Lang == "javascript");
            if (jsProblem is null)
            {
                failed++;
                Logging.Write("run.log", "smoke js-problem-page FAILED: 题库里没有 JavaScript 题");
            }
            else
            {
                ContentFrame.Navigate(typeof(ProblemPage), jsProblem.Id);
                await Task.Delay(350);
                if (ContentFrame.Content is ProblemPage jsPage && jsPage.SmokeOk
                    && jsPage.SmokeSummary.Contains("当前=javascript", StringComparison.Ordinal))
                {
                    Logging.Write("run.log", $"smoke js-problem-page {jsPage.SmokeSummary}");
                }
                else
                {
                    failed++;
                    Logging.Write("run.log",
                        $"smoke js-problem-page FAILED: " +
                        $"{(ContentFrame.Content as ProblemPage)?.SmokeSummary ?? "(null)"}");
                }
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke js-problem-page FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        // v0.11 同题多语言：切到另一种语言，起手代码 + 4 级提示跟着换
        try
        {
            var tri = Data.Database.GetProblems().FirstOrDefault(p => p.Languages.Length >= 3);
            if (tri is null)
            {
                failed++;
                Logging.Write("run.log", "smoke problem-multilang FAILED: 没有三语言题");
            }
            else
            {
                ContentFrame.Navigate(typeof(ProblemPage), tri.Id);
                await Task.Delay(350);
                var target = tri.Languages.FirstOrDefault(l =>
                                 !string.Equals(l, tri.Lang, StringComparison.OrdinalIgnoreCase))
                             ?? tri.Languages[0];
                if (ContentFrame.Content is ProblemPage multi && multi.SmokeOk
                    && multi.SwitchLanguageForSmoke(target))
                {
                    Logging.Write("run.log",
                        $"smoke problem-multilang id={tri.Id} langs={string.Join("/", tri.Languages)} switched={target}");
                    Logging.Write("run.log",
                        $"smoke problem-multilang-ok langs={tri.Languages.Length} target={target}");
                }
                else
                {
                    failed++;
                    Logging.Write("run.log",
                        $"smoke problem-multilang FAILED: {(ContentFrame.Content as ProblemPage)?.SmokeSummary ?? "(null)"}");
                }
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke problem-multilang FAILED: {ex.GetType().Name}: {ex.Message}");
        }

        // W14：JavaScript 关卡进入实验室时按 javascript 语言加载（编辑器模式/运行环境标签）
        try
        {
            var jsLevelId = Data.SeedCourseContent.LevelId(
                Data.SeedCourseContent.Chapters.First(c => c.Lang == "javascript"));
            ContentFrame.Navigate(typeof(LabPage), jsLevelId);
            var ready = false;
            for (var i = 0; i < 48; i++)
            {
                await Task.Delay(250);
                if (ContentFrame.Content is LabPage lab && lab.ReadyForInput)
                {
                    ready = true;
                    Logging.Write("run.log", $"smoke js-lab {lab.SmokeSummary}");
                    if (!lab.SmokeSummary.Contains("lang=javascript", StringComparison.Ordinal)) failed++;
                    break;
                }
            }
            if (!ready)
            {
                failed++;
                Logging.Write("run.log", "smoke js-lab FAILED: WebView2 / 本机编辑器均未就绪");
            }
        }
        catch (Exception ex)
        {
            failed++;
            Logging.Write("run.log", $"smoke js-lab FAILED: {ex.GetType().Name}: {ex.Message}");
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
