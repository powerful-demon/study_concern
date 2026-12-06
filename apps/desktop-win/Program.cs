using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace HongJiInn.Desktop;

/// <summary>
/// 自定义入口（csproj 里 DISABLE_XAML_GENERATED_MAIN）：
/// 在 XAML 初始化前就能写日志，启动阶段崩溃可定位（A2 踩过的坑）。
/// </summary>
public static class Program
{
    public static void Log(string message) => Logging.Write("startup.log", message);

    [STAThread]
    public static void Main(string[] args)
    {
        Log($"Main 进入；base={AppContext.BaseDirectory}");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log($"AppDomain 未处理异常: {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) => Log($"未观察的任务异常: {e.Exception}");

        try
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();
            Application.Start(_ =>
            {
                var ctx = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
                SynchronizationContext.SetSynchronizationContext(ctx);
                new App();
            });
            Log("Application.Start 正常返回");
        }
        catch (Exception ex)
        {
            Log($"FATAL: {ex.GetType().FullName}: {ex.Message}");
            Log(ex.ToString());
            throw;
        }
    }
}
