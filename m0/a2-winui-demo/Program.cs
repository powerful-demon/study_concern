using System.Text;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace HongJiInn.Demo;

/// <summary>
/// 自己接管入口点（csproj 里用 DISABLE_XAML_GENERATED_MAIN 关掉自动生成的 Main）。
/// 目的：在 XAML 初始化之前就建立日志，哪怕启动阶段崩了，也能留下 startup.log。
/// </summary>
public static class Program
{
    public static void Log(string message) => Logging.Write("startup.log", message);

    /// <summary>把当前令牌的身份与完整性级别写进日志，用于判断 Docker 管道权限问题。</summary>
    private static void LogIdentity()
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("whoami", "/groups")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var p = System.Diagnostics.Process.Start(psi)!;
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(2000);
            Log("whoami /groups:\n" + output.Trim());
        }
        catch (Exception ex)
        {
            Log($"whoami 失败: {ex.Message}");
        }
    }

    [STAThread]
    public static void Main(string[] args)
    {
        Log($"Main 进入；base={AppContext.BaseDirectory}；参数={string.Join(' ', args)}");
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log($"AppDomain 未处理异常: {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) =>
            Log($"未观察的任务异常: {e.Exception}");

        try
        {
            Log("InitializeComWrappers 开始");
            LogIdentity();
            WinRT.ComWrappersSupport.InitializeComWrappers();
            Log("Application.Start 开始");
            Application.Start(p =>
            {
                Log("Application.Start 回调进入");
                var ctx = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
                SynchronizationContext.SetSynchronizationContext(ctx);
                new App();
                Log("App 实例已创建");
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
