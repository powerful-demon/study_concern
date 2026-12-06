using Microsoft.UI.Xaml;

namespace HongJiInn.Demo;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        Program.Log("App 构造函数进入");
        InitializeComponent();
        Program.Log("App InitializeComponent 完成");
        UnhandledException += (_, e) => Program.Log($"App.UnhandledException: {e.Exception}");
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Program.Log("OnLaunched 进入");
        _window = new MainWindow();
        _window.Activate();
        Program.Log("OnLaunched 完成，窗口已激活");
    }
}
