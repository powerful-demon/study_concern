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

        // 无头冒烟测试：依次切到五个页面，记录结果后退出（供构建后自动验证）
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
                var page = ContentFrame.Content?.GetType().Name ?? "(null)";
                Logging.Write("run.log", $"smoke nav {item.Tag} -> {page}");
                if (page == "(null)") failed++;
            }
            catch (Exception ex)
            {
                failed++;
                Logging.Write("run.log", $"smoke nav {item.Tag} FAILED: {ex.GetType().Name}: {ex.Message}");
            }
        }
        Logging.Write("run.log", failed == 0 ? "SMOKE PASS" : $"SMOKE FAIL ({failed})");
        Application.Current.Exit();
    }

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item) return;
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
