using HongJiInn.Desktop.Data;
using HongJiInn.Desktop.Judge;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Diagnostics;
using System.IO;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace HongJiInn.Desktop.Views;

/// <summary>
/// 我的（首版只放设置与关于）。W5 接 LB-7 环境体检：Docker CLI / 守护进程 / docker-users 组 / gcc:13 镜像 / 本机 gcc；
/// W6 加内容工作台入口（本机 Node 服务，127.0.0.1:8080/admin）；
/// W12 接通本地统计开关、Markdown 导出、清空学习进度与模型配置状态（不保存密钥）。
/// </summary>
public sealed partial class ProfilePage : Page
{
    private bool _checking;
    private bool _loadingSettings;
    private string? _lastExportPath;

    /// <summary>W12 冒烟：导出 Markdown 与统计开关是否可用。</summary>
    public string SmokeSummary { get; private set; } = "(未运行)";

    public bool SmokeOk { get; private set; }

    public ProfilePage()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            LoadContentStats();
            LoadSettings();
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
            "docker" => "C 判题走 Docker（容器参数按 LB-4 固定），本机 gcc 只作为降级备选。",
            "local" => $"Docker 当前不可用（{report.DockerStatus}），C 判题会显式降级本机 gcc，并在结果页写明原因。",
            _ => "Docker 与本机 gcc 都不可用：C 判题会直接报错，不会假装通过。",
        } + (report.PythonFound && report.PythonPackages
            ? "  Python 走安装包内置解释器（pandas / FastAPI 已就绪）。"
            : "  Python 运行时未就绪：Python 关卡与题目会显式报错。")
          + (report.NodeFound
            ? "  JavaScript 走安装包内置 Node.js。"
            : "  Node.js 运行时未就绪：JavaScript 关卡与题目会显式报错。")
          + $"  检测时间 {report.CheckedAt:HH:mm:ss}。";
    }

    private async void RefreshEnvButton_Click(object sender, RoutedEventArgs e) => await CheckEnvironmentAsync();

    private void LoadSettings()
    {
        _loadingSettings = true;
        try
        {
            var stats = Database.GetStatsEnabled();
            StatsToggle.IsOn = stats;
            StatsStatus.Text = stats
                ? "本地统计：开（连续天数 / 每周节奏 / 每日完成数）"
                : "本地统计：关（不写连续天数 / 每周节奏 / 每日完成数）";

            var configured = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY"));
            ModelKeyStatus.Text = configured ? "环境变量已配置" : "未配置 · 见 start.cmd";
            ModelKeyStatus.Foreground = R(configured ? "OkBrush" : "MutedBrush");
        }
        catch (Exception ex)
        {
            StatsStatus.Text = $"设置读取失败：{ex.Message}";
            Logging.Write("run.log", $"ProfilePage 设置读取失败: {ex}");
        }
        finally
        {
            _loadingSettings = false;
        }
    }

    private void StatsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings) return;
        try
        {
            Database.SetStatsEnabled(StatsToggle.IsOn);
            StatsStatus.Text = StatsToggle.IsOn
                ? "本地统计：开（连续天数 / 每周节奏 / 每日完成数）"
                : "本地统计：关（不写连续天数 / 每周节奏 / 每日完成数）";
        }
        catch (Exception ex)
        {
            StatsStatus.Text = $"统计开关保存失败：{ex.Message}";
            Logging.Write("run.log", $"ProfilePage 统计开关失败: {ex}");
        }
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _lastExportPath = Database.ExportMarkdown();
            var size = new FileInfo(_lastExportPath).Length;
            ExportStatus.Text = $"已导出：{_lastExportPath}（{size / 1024.0:F1} KB）";
            OpenExportButton.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            ExportStatus.Text = $"导出失败：{ex.Message}";
            Logging.Write("run.log", $"ProfilePage 导出失败: {ex}");
        }
    }

    private void OpenExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastExportPath)) return;
        var dir = Path.GetDirectoryName(_lastExportPath);
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return;
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ExportStatus.Text = $"打开目录失败：{ex.Message}";
        }
    }

    private async void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            Title = "清空学习进度？",
            Content = "会删除关卡进度、做题记录、提交历史与本地统计；60 关内容与 60 题题库保留。此操作不可撤销。",
            PrimaryButtonText = "清空",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        try
        {
            var (levels, problems, submissions, days) = Database.ClearLearningProgress();
            ClearStatus.Text =
                $"已清空：关卡 {levels} · 题目 {problems} · 提交 {submissions} · 统计天数 {days}（内容保留）";
            MainWindow.Instance?.RefreshStatusCounts();
            LoadContentStats();
        }
        catch (Exception ex)
        {
            ClearStatus.Text = $"清空失败：{ex.Message}";
            Logging.Write("run.log", $"ProfilePage 清空进度失败: {ex}");
        }
    }

    /// <summary>W12 冒烟：真导出一次 Markdown，并验证统计开关读/写/恢复。</summary>
    public void RunSmokeChecks()
    {
        try
        {
            // 统计开关：关 → 读回 false → 开 → 读回 true（冒烟结束前恢复默认）
            var before = Database.GetStatsEnabled();
            Database.SetStatsEnabled(false);
            var off = Database.GetStatsEnabled();
            Database.SetStatsEnabled(true);
            var on = Database.GetStatsEnabled();
            var toggleOk = !off && on;
            if (before != on) toggleOk = false;

            // 可选（HONGJI_SMOKE_CLEAR=1）：清空学习进度，验证内容保留；默认不动
            var clearLog = string.Empty;
            if (Environment.GetEnvironmentVariable("HONGJI_SMOKE_CLEAR") == "1")
            {
                var (levels, problems, submissions, days) = Database.ClearLearningProgress();
                clearLog = $" clear=ok levels={levels} problems={problems} submissions={submissions} days={days}";
                Logging.Write("run.log",
                    $"profile-smoke clear=ok levels={levels} problems={problems} submissions={submissions} days={days}");
            }

            _lastExportPath = Database.ExportMarkdown();
            var size = new FileInfo(_lastExportPath).Length;
            SmokeOk = size > 200 && toggleOk;
            SmokeSummary =
                $"export={(size > 200 ? "ok" : "FAIL")} {size}字 stats-toggle={toggleOk}{clearLog} file={_lastExportPath}";
            Logging.Write("run.log",
                $"profile-smoke export={(size > 200 ? "ok" : "FAIL")} chars={size} stats-toggle={toggleOk}{clearLog} file={_lastExportPath}");
            ExportStatus.Text = $"已导出：{_lastExportPath}（{size / 1024.0:F1} KB）";
            OpenExportButton.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            SmokeOk = false;
            SmokeSummary = $"导出失败：{ex.Message}";
            Logging.Write("run.log", $"profile-smoke FAILED: {ex}");
        }
    }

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
