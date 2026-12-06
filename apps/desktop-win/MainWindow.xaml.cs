using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using HongJiInn.Desktop.Views;

namespace HongJiInn.Desktop;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        Logging.Write("run.log", "MainWindow ctor");
        InitializeComponent();
        Nav.SelectedItem = Nav.MenuItems[0];

        // 无头冒烟测试：依次切到五个页面 + 学习路径 + 关卡阅读器，记录结果后退出（供构建后自动验证）
        if (Environment.GetEnvironmentVariable("HONGJI_SMOKE") == "1")
        {
            DispatcherQueue.TryEnqueue(RunSmokeTest);
        }
    }

    private async void RunSmokeTest()
    {
        await Task.Delay(800); // 等首页 Loaded 完成，确保数据层被真正调用
        var failed = 0;

        foreach (var item in Nav.MenuItems.OfType<NavigationViewItem>())
        {
            try
            {
                Nav.SelectedItem = item;
                await Task.Delay(250); // 让页面构造/加载跑完
                var page = ContentFrame.Content;
                Logging.Write("run.log", $"smoke nav {item.Tag} -> {page?.GetType().Name ?? "(null)"}");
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
                Logging.Write("run.log", $"smoke nav {item.Tag} FAILED: {ex.GetType().Name}: {ex.Message}");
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
                await Task.Delay(350);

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

        Logging.Write("run.log", failed == 0 ? "SMOKE PASS" : $"SMOKE FAIL ({failed})");
        Application.Current.Exit();
    }

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is NavigationViewItem item) NavigateTo(item);
    }

    /// <summary>
    /// 再点一次当前已选中的导航项也要能返回（例如从关卡阅读器点「学习」回列表）：
    /// 这种情况 SelectionChanged 不触发，得靠 ItemInvoked。
    /// </summary>
    private void Nav_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer is NavigationViewItem item) NavigateTo(item);
    }

    private void NavigateTo(NavigationViewItem item)
    {
        var page = item.Tag?.ToString() switch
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
    }
}
