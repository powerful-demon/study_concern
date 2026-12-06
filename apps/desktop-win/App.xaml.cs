using Microsoft.UI.Xaml;

namespace HongJiInn.Desktop;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        Program.Log("App 构造函数进入");
        InitializeComponent();
        UnhandledException += (_, e) => Program.Log($"App.UnhandledException: {e.Exception}");
        Program.Log("App InitializeComponent 完成");
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Program.Log("OnLaunched 进入");
        try
        {
            Data.Database.Initialize();
            Program.Log("数据库初始化完成");
        }
        catch (Exception ex)
        {
            Program.Log($"数据库初始化失败: {ex.GetType().Name}: {ex.Message}");
        }
        _window = new MainWindow();
        _window.Activate();
        Program.Log("OnLaunched 完成，窗口已激活");
    }
}
