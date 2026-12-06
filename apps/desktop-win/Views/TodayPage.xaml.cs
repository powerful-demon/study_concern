using Microsoft.UI.Xaml.Controls;
using HongJiInn.Desktop.Data;

namespace HongJiInn.Desktop.Views;

public sealed partial class TodayPage : Page
{
    private Database.TodayLevel? _level;

    public TodayPage()
    {
        InitializeComponent();
        Loaded += (_, _) => LoadData();
    }

    private void LoadData()
    {
        try
        {
            var level = Database.GetTodayLevel();
            _level = level;
            TodayTitle.Text = level?.Title ?? "暂无已发布关卡";
            TodayMeta.Text = level is null ? "W3 产出内容后这里会出现第一关" : $"{level.Chapter} · {level.Node}";
            StartButton.IsEnabled = level is not null;
            StartButton.Content = level is null ? "暂无关卡" : "开始学习";

            StreakText.Text = Database.GetStreakDays().ToString();
            DoneText.Text = Database.GetDoneLevelCount().ToString();

            var wrong = Database.GetRecentWrongProblems();
            WrongText.Text = wrong.Count == 0
                ? "暂无错题（W9 接入判题后会自动累积）"
                : string.Join(Environment.NewLine, wrong.Select(w => $"· {w.Title}（{w.LastResult}，{w.Attempts} 次）"));

            Logging.Write("run.log", $"TodayPage 加载完成: 推荐={level?.Node ?? "无"} 连续={StreakText.Text} 完成={DoneText.Text}");
        }
        catch (Exception ex)
        {
            TodayTitle.Text = "数据加载失败";
            TodayMeta.Text = ex.Message;
            Logging.Write("run.log", $"TodayPage 加载失败: {ex}");
        }
    }

    private void StartButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if (_level is null) return;
        if (Frame is { } frame) frame.Navigate(typeof(LevelPage), _level.Id);
    }
}
