using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.Web.WebView2.Core;

namespace HongJiInn.Demo;

/// <summary>
/// A2 最小验证：WinUI 3 窗口 + WebView2 嵌 Monaco，点「运行」后把 Python 代码交给本机 Docker 执行，
/// stdout/stderr 回传到网页。Docker 不可用时按需求 D2 降级本机直跑，并明确标注。
/// 只验证链路和耗时，不做界面设计。
///
/// 环境变量 HONGJI_SELFTEST=1 时进入自检：导航完成后由页面发起一次运行，
/// 收到 JS 的 ack 后写日志并退出。用于无人值守验证（CI/远程会话）。
/// </summary>
public sealed partial class MainWindow : Window
{
    private readonly string _workDir = Path.Combine(AppContext.BaseDirectory, "work");
    private readonly string _wwwRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
    private readonly bool _selftest = Environment.GetEnvironmentVariable("HONGJI_SELFTEST") == "1";
    private bool _acked;

    public static void Log(string message) => Logging.Write("run.log", message);

    public MainWindow()
    {
        Log("MainWindow ctor");
        InitializeComponent();
        Web.Loaded += async (_, _) => await InitAsync();
    }

    private async Task InitAsync()
    {
        try
        {
            Directory.CreateDirectory(_workDir);
            Log($"workDir ok: {_workDir}");
            Log($"wwwRoot exists: {Directory.Exists(_wwwRoot)} ({_wwwRoot})");
            Log($"Web control type: {Web.GetType().FullName} @ {Web.GetType().Assembly.GetName().Name}");
            Log("EnsureCoreWebView2Async start");
            Web.CoreWebView2Initialized += (_, e) =>
            {
                var ex = e.Exception;
                Log(ex is null
                    ? "CoreWebView2Initialized ok"
                    : $"CoreWebView2Initialized FAILED type={ex.GetType().FullName} hresult=0x{ex.HResult:X8} msg='{ex.Message}' full={ex}");
            };
            await Web.EnsureCoreWebView2Async();
            // WinUI 3 里 EnsureCoreWebView2Async 返回后 CoreWebView2 偶尔仍为 null，轮询等它落地
            for (var i = 0; i < 40 && Web.CoreWebView2 is null; i++) await Task.Delay(50);
            Log($"EnsureCoreWebView2Async ok, CoreWebView2 is null = {Web.CoreWebView2 is null}");
            if (Web.CoreWebView2 is null) throw new InvalidOperationException("CoreWebView2 初始化后仍为 null");
            Web.CoreWebView2.WebMessageReceived += OnWebMessage;
            Log("WebMessageReceived hooked");
            Web.CoreWebView2.NavigationCompleted += async (_, e) =>
            {
                Log($"NavigationCompleted success={e.IsSuccess} webError={e.WebErrorStatus}");
                if (_selftest && !e.IsSuccess)
                {
                    Log("SELFTEST FAIL: 页面导航失败");
                    Application.Current.Exit();
                    return;
                }
                if (_selftest && e.IsSuccess)
                {
                    await Task.Delay(1500); // 等 Monaco / 事件绑定完成
                    var r = await Web.CoreWebView2.ExecuteScriptAsync("window.__selftest ? window.__selftest() : 'no-fn'");
                    Log($"selftest invoke -> {r}");
                    if (r.Contains("no-fn")) { Log("SELFTEST FAIL: 页面里没有 __selftest"); Application.Current.Exit(); }
                }
            };
            Web.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "app.local", _wwwRoot, CoreWebView2HostResourceAccessKind.Allow);
            Log("navigate https://app.local/index.html");
            Web.CoreWebView2.Navigate("https://app.local/index.html");
            if (_selftest) _ = WatchdogAsync();
        }
        catch (Exception ex)
        {
            Log($"InitAsync FAILED: {ex.GetType().Name}: {ex.Message}");
            Log(ex.StackTrace ?? "(no stack)");
            if (_selftest) Application.Current.Exit();
        }
    }

    private async void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        string type;
        JsonElement root;
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            root = doc.RootElement.Clone();
            type = root.GetProperty("type").GetString() ?? string.Empty;
        }
        catch (Exception ex)
        {
            Log($"消息解析失败：{ex.Message}");
            return;
        }

        if (type == "ack")
        {
            _acked = true;
            Log($"ACK from JS, ms={root.GetProperty("ms").GetInt64()}");
            Log("SELFTEST PASS");
            if (_selftest) Application.Current.Exit();
            return;
        }

        if (type != "run") return;
        var code = root.GetProperty("code").GetString() ?? string.Empty;
        Log($"收到 run，代码 {code.Length} 字符");

        var sw = Stopwatch.StartNew();
        var (text, mode) = await RunAsync(code);
        sw.Stop();
        Log($"执行完成 mode={mode} ms={sw.ElapsedMilliseconds} 输出首行={(text.Length > 80 ? text[..80] : text).Replace('\n', ' ')}");
        Post(text, sw.ElapsedMilliseconds, mode);
    }

    private async Task WatchdogAsync()
    {
        await Task.Delay(20000);
        if (_acked) return;
        Log("SELFTEST TIMEOUT: 20 秒内没有收到页面 ack（WebView2 或页面脚本没跑起来）");
        DispatcherQueue.TryEnqueue(() => Application.Current.Exit());
    }

    private void Post(string text, long ms, string mode)
    {
        var payload = JsonSerializer.Serialize(new { type = "output", text, ms, mode });
        Web.CoreWebView2.PostWebMessageAsJson(payload);
    }

    private async Task<(string Text, string Mode)> RunAsync(string code)
    {
        var file = Path.Combine(_workDir, "main.py");
        await File.WriteAllTextAsync(file, code, new UTF8Encoding(false));

        // 1) 优先走 Docker，参数与需求 7.3 写死的沙箱参数一致
        var dockerArgs = string.Join(' ',
            "run --rm --network none",
            "--user 65534:65534 --read-only",
            "--memory 256m --cpus 1 --pids-limit 64",
            $"-v \"{_workDir}:/work\"",
            "python:3.12-alpine python /work/main.py");
        var docker = await TryRunAsync("docker", dockerArgs, 5000);
        if (docker.Ok) return (docker.Output, "docker");

        // 2) Docker 不可用 → 本机直跑降级（D2 的退路），只为验证「点击 → 输出」这条链路
        var local = await TryRunAsync("python", $"\"{file}\"", 5000);
        return ($"[Docker 不可用] {FirstLine(docker.Output)}\n[已降级本机直跑]\n\n{local.Output}", "local");
    }

    private static async Task<(bool Ok, string Output)> TryRunAsync(string exe, string args, int timeoutMs)
    {
        var psi = new ProcessStartInfo(exe, args)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        try
        {
            using var p = Process.Start(psi)!;
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();

            using var cts = new CancellationTokenSource(timeoutMs);
            try
            {
                await p.WaitForExitAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                try { p.Kill(entireProcessTree: true); } catch { /* 已退出 */ }
                return (false, $"[超时 {timeoutMs} ms]");
            }

            var text = $"{await stdout}\n{await stderr}".Trim();
            if (text.Length > 64 * 1024) text = text[..(64 * 1024)] + "\n[输出已截断 64KB]";
            return (p.ExitCode == 0, text);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static string FirstLine(string s)
    {
        var line = s.Split('\n').FirstOrDefault(l => !string.IsNullOrWhiteSpace(l)) ?? s;
        return line.Length > 160 ? line[..160] + "…" : line;
    }
}
