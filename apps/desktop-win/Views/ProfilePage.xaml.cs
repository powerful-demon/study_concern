using HongJiInn.Desktop.Data;
using HongJiInn.Desktop.Judge;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace HongJiInn.Desktop.Views;

/// <summary>
/// 我的（首版只放设置与关于）。W5 接 LB-7 环境体检：Docker CLI / 守护进程 / docker-users 组 / gcc:13 镜像 / 本机 gcc；
/// W6 加内容工作台入口（本机 Node 服务，127.0.0.1:8080/admin）。
/// </summary>
public sealed partial class ProfilePage : Page
{
    private bool _checking;

    public ProfilePage()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            LoadContentStats();
            await CheckEnvironmentAsync();
        };
    }

    private static Brush R(string key) => (Brush)Application.Current.Resources[key];

    private async Task CheckEnvironmentAsync()
    {
        if (_checking) return;
        _checking = true;
        RefreshEnvButton.IsEnabled = false;
        EnvSummary.Text = "检测中…";
        try
        {
            var report = await JudgeEnvironment.RefreshAsync();
            Render(report);
        }
        catch (Exception ex)
        {
            EnvSummary.Text = "检测失败";
            EnvNote.Text = $"环境体检失败：{ex.Message}";
            Logging.Write("run.log", $"ProfilePage 环境体检失败: {ex}");
        }
        finally
        {
            RefreshEnvButton.IsEnabled = true;
            _checking = false;
        }
    }

    private void Render(JudgeEnvironmentReport report)
    {
        EnvSummary.Text = report.Summary;
        EnvSummary.Foreground = R(report.Mode == "docker" ? "OkBrush" : "WarnBrush");

        EnvChecksHost.Children.Clear();
        foreach (var check in report.Checks)
        {
            var grid = new Grid { Padding = new Thickness(0, 9, 0, 9) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });

            var dot = new Microsoft.UI.Xaml.Shapes.Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = R(check.Ok ? "OkBrush" : "DangerBrush"),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(dot, 0);
            grid.Children.Add(dot);

            var name = new TextBlock
            {
                Text = check.Name,
                FontSize = 12,
                Foreground = R("TextBrush"),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(name, 1);
            grid.Children.Add(name);

            var detail = new TextBlock
            {
                Text = check.Detail,
                FontSize = 11,
                Foreground = R("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(detail, 2);
            grid.Children.Add(detail);

            var state = new TextBlock
            {
                Text = check.Ok ? "通过" : "未通过",
                FontSize = 11,
                FontFamily = (FontFamily)Application.Current.Resources["MonoFont"],
                Foreground = R(check.Ok ? "OkBrush" : "DangerBrush"),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(state, 3);
            grid.Children.Add(state);

            EnvChecksHost.Children.Add(new Border
            {
                BorderBrush = R("LineBrush"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = grid,
            });
        }

        EnvNote.Text = report.Mode switch
        {
            "docker" => "判题会走 Docker（容器参数按 LB-4 固定），本机 gcc 只作为降级备选。",
            "local" => $"Docker 当前不可用（{report.DockerStatus}），判题会显式降级本机 gcc，并在结果页写明原因。",
            _ => "Docker 与本机 gcc 都不可用：判题会直接报错，不会假装通过。",
        } + $"  检测时间 {report.CheckedAt:HH:mm:ss}。";
    }

    private async void RefreshEnvButton_Click(object sender, RoutedEventArgs e) => await CheckEnvironmentAsync();

    private void LoadContentStats()
    {
        try
        {
            var stats = Database.GetContentDraftStats();
            var approved = Database.GetApprovedLevelCount();
            ContentStatsText.Text =
                $"草稿 {stats.Pending} · 已通过 {stats.Approved} · 已退回 {stats.Rejected} · 已终审关卡 {approved}";
        }
        catch (Exception ex)
        {
            ContentStatsText.Text = $"草稿统计失败：{ex.Message}";
            Logging.Write("run.log", $"ProfilePage 草稿统计失败: {ex.Message}");
        }
    }

    private async void OpenAdminButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var opened = await Launcher.LaunchUriAsync(new Uri("http://127.0.0.1:8080/admin"));
            Logging.Write("run.log", $"打开内容工作台: {opened}");
            if (!opened) ContentStatsText.Text = "没能唤起浏览器；手动打开 http://127.0.0.1:8080/admin";
        }
        catch (Exception ex)
        {
            ContentStatsText.Text = $"打开工作台失败：{ex.Message}";
            Logging.Write("run.log", $"打开内容工作台失败: {ex.Message}");
        }
    }

    private async void CopyAdminCmdButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var package = new DataPackage();
            package.SetText(@"services\admin\start.cmd");
            Clipboard.SetContent(package);
            CopyAdminCmdButton.Content = "已复制";
            await Task.Delay(1200);
            CopyAdminCmdButton.Content = "复制启动命令";
        }
        catch (Exception ex)
        {
            ContentStatsText.Text = $"复制失败：{ex.Message}";
        }
    }
}
