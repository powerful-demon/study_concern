using System.Diagnostics;
using System.Text;
using System.Text.Json;
using HongJiInn.Desktop.Data;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Web.WebView2.Core;

namespace HongJiInn.Desktop.Views;

/// <summary>
/// 实验室（W4）：WebView2 + 本地 Monaco + 运行。
/// 「运行」优先本机 Docker（参数按 LB-4），Docker 不可用时明确标注并降级本机 gcc（LB-5，不静默）。
/// 从阅读器进入时带着 levelId，输出与 level.runnable.expected_output 一致就把该关置为 done（PT-8）。
/// </summary>
public sealed partial class LabPage : Page
{
    private const string DefaultCode = """
        #include <stdio.h>

        int main(void) {
            int n = 100;
            int sum = 0;
            for (int i = 1; i <= n; i++) {
                sum += i;
            }
            printf("%d\n", sum);
            return 0;
        }
        """;

    private const string DefaultExpected = "5050";

    private readonly string _workDir = Path.Combine(AppContext.BaseDirectory, "work");
    private readonly string _wwwRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");

    private Database.LevelDetail? _level;
    private string _code = DefaultCode;
    private string _expected = DefaultExpected;
    private bool _webReady;
    private bool _webInitStarted;
    private bool _nativeFallback;
    private bool _running;
    private string? _lastDockerNote;

    public bool WebReady => _webReady;

    /// <summary>WebView2 或本机编辑器至少有一个可用。</summary>
    public bool ReadyForInput => _webReady || _nativeFallback;

    public string SmokeSummary { get; private set; } = "(未加载)";

    public LabPage()
    {
        InitializeComponent();
        // 用 WebView2 自己的 Loaded（A2 验证过），Page.Loaded 时 CoreWebView2 可能还没法创建
        Web.Loaded += async (_, _) => await InitWebAsync();
    }

    private static Brush R(string key) => (Brush)Application.Current.Resources[key];

    private static FontFamily Mono => (FontFamily)Application.Current.Resources["MonoFont"];

    private static TextBlock Text(string text, double size, string brushKey, bool mono = false, bool wrap = false)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            Foreground = R(brushKey),
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (mono) block.FontFamily = Mono;
        return block;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        var levelId = e.Parameter as string;
        if (!string.IsNullOrWhiteSpace(levelId))
        {
            _level = Database.GetLevelDetail(levelId);
            if (_level is not null)
            {
                var runnable = Runnable.Parse(_level.RunnableJson);
                _code = string.IsNullOrWhiteSpace(runnable.Code) ? DefaultCode : runnable.Code;
                _expected = runnable.ExpectedOutput;
            }
        }

        BuildBrief(levelId);
        Logging.Write("run.log", $"LabPage 加载: level={levelId ?? "(default)"} 代码={_code.Length} 字");
        if (_webReady) _ = ApplyLevelAsync();
    }

    private void BuildBrief(string? levelId)
    {
        BriefHost.Children.Clear();

        var eyebrow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        eyebrow.Children.Add(new Microsoft.UI.Xaml.Shapes.Rectangle
        {
            Width = 6,
            Height = 6,
            Fill = R("AccentBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        eyebrow.Children.Add(Text("实验 · C 语言", 11, "MutedBrush", mono: true));
        BriefHost.Children.Add(eyebrow);

        var title = Text(_level?.Title ?? "求 1 到 n 的和", 20, "TextStrongBrush", wrap: true);
        title.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        title.LineHeight = 26;
        BriefHost.Children.Add(title);

        BriefHost.Children.Add(Text(
            _level is null ? "示例 · 默认练习" : $"{_level.Node} · 预计 8 分钟",
            11, "MutedBrush", mono: true));

        BriefHost.Children.Add(Text(
            _level is null
                ? "用循环把 1 到 n 累加起来，输出最后的和。先让它跑通，再想有没有别的写法。"
                : "运行示例，确认输出与期望一致后，本关记为已完成。Docker 不可用时降级本机 gcc，会明确标注。",
            13, "TextBrush", wrap: true));

        var cap = Text("期望输出", 11, "MutedBrush", mono: true);
        cap.Margin = new Thickness(0, 8, 0, 0);
        BriefHost.Children.Add(cap);

        BriefHost.Children.Add(new Border
        {
            Background = R("SurfaceBrush"),
            BorderBrush = R("LineBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(12, 8, 12, 8),
            Child = Text(string.IsNullOrWhiteSpace(_expected) ? "（本关没有期望输出）" : _expected,
                12.5, "TextBrush", mono: true, wrap: true),
        });

        var hintCap = Text("运行与判题", 11, "MutedBrush", mono: true);
        hintCap.Margin = new Thickness(0, 8, 0, 0);
        BriefHost.Children.Add(hintCap);
        BriefHost.Children.Add(Text(
            "Ctrl+Enter 在本地沙箱里跑当前代码；输出与期望一致会自动完成本关。完整用例判题在 W5 接入。",
            12, "MutedBrush", wrap: true));

        if (_level is not null)
        {
            var reader = new Button
            {
                Content = "← 回到阅读器",
                Style = (Style)Application.Current.Resources["QuietButtonStyle"],
                Padding = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 4, 0, 0),
            };
            reader.Click += (_, _) => Frame?.Navigate(typeof(LevelPage), _level.Id);
            BriefHost.Children.Add(reader);
        }

        SmokeSummary = $"level={_level?.Id ?? "(default)"} 代码={_code.Length}字 期望={_expected.Length}字";
    }

    private async Task InitWebAsync()
    {
        if (_webInitStarted) return;
        _webInitStarted = true;

        try
        {
            Logging.Write("run.log", $"LabPage InitWeb: wwwroot exists={Directory.Exists(_wwwRoot)}");
            Web.CoreWebView2Initialized += (_, e) =>
            {
                var ex = e.Exception;
                Logging.Write("run.log", ex is null
                    ? "LabPage CoreWebView2Initialized ok"
                    : $"LabPage CoreWebView2Initialized FAILED type={ex.GetType().FullName} hresult=0x{ex.HResult:X8} msg={ex.Message}");
            };
            // 沙箱 / 受限环境里默认用户数据目录可能不可写，用 WebView2 官方的环境变量覆盖
            var userData = ResolveWebViewDataDir();
            Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", userData);
            Logging.Write("run.log", $"LabPage WebView2 user data: {userData}");
            await Web.EnsureCoreWebView2Async();
            for (var i = 0; i < 40 && Web.CoreWebView2 is null; i++) await Task.Delay(50);
            if (Web.CoreWebView2 is null) throw new InvalidOperationException("CoreWebView2 初始化后仍为 null");

            Web.CoreWebView2.WebMessageReceived += OnWebMessage;
            Web.CoreWebView2.NavigationCompleted += async (_, e) =>
            {
                Logging.Write("run.log", $"LabPage 导航完成 success={e.IsSuccess} webError={e.WebErrorStatus}");
                if (!e.IsSuccess)
                {
                    ShowWebFallback($"页面加载失败：{e.WebErrorStatus}");
                    return;
                }
                _webReady = true;
                await Task.Delay(800); // 等 Monaco 与 setLevel 定义就绪
                await ApplyLevelAsync();
                Logging.Write("run.log", $"LabPage 就绪: {SmokeSummary}");
            };

            Web.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "app.local", _wwwRoot, CoreWebView2HostResourceAccessKind.Allow);
            Web.CoreWebView2.Navigate("https://app.local/lab.html");
        }
        catch (Exception ex)
        {
            ShowWebFallback(ex.Message);
            Logging.Write("run.log", $"LabPage WebView2 初始化失败: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static string ResolveWebViewDataDir()
    {
        var candidates = new List<string>();
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(local)) candidates.Add(Path.Combine(local, "HongJiInn", "webview2"));
        candidates.Add(Path.Combine(AppContext.BaseDirectory, "webview2"));

        foreach (var dir in candidates)
        {
            try
            {
                Directory.CreateDirectory(dir);
                var probe = Path.Combine(dir, ".write-probe");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return dir;
            }
            catch { /* 试下一个 */ }
        }
        return Path.Combine(AppContext.BaseDirectory, "webview2");
    }

    private void ShowWebFallback(string message)
    {
        _nativeFallback = true;
        Web.Visibility = Visibility.Collapsed;
        NativeEditorHost.Visibility = Visibility.Visible;
        NativeEditor.Text = _code;
        NativeFallbackBanner.Text =
            "WebView2 不可用（当前受限环境）· 已降级本机编辑器；正常桌面环境会用 Monaco。";
        NativeOutputStatus.Text = "本机编辑器 · 未运行";
        ToolbarStatus.Text = "本机编辑器 · gcc";
        SmokeSummary = $"level={_level?.Id ?? "(default)"} 编辑器=native 代码={_code.Length}字";
        Logging.Write("run.log", $"LabPage 降级本机编辑器: {FirstLine(message)}");
    }

    private async Task ApplyLevelAsync()
    {
        if (!_webReady || Web.CoreWebView2 is null) return;
        try
        {
            var codeJson = JsonSerializer.Serialize(_code);
            var expectedJson = JsonSerializer.Serialize(_expected);
            await Web.ExecuteScriptAsync($"window.setLevel({codeJson}, {expectedJson});");
            ToolbarStatus.Text = _level is null
                ? "示例代码 · 运行试试"
                : $"{_level.Node} · 运行后核对输出";
        }
        catch (Exception ex)
        {
            Logging.Write("run.log", $"LabPage ApplyLevel 失败: {ex.Message}");
        }
    }

    private async void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement;
            var type = root.TryGetProperty("type", out var t) ? t.GetString() : null;

            if (type == "ready")
            {
                _webReady = true;
                await ApplyLevelAsync();
                Logging.Write("run.log", "LabPage JS ready");
                return;
            }

            if (type != "run" || _running) return;
            var code = root.TryGetProperty("code", out var c) ? c.GetString() ?? string.Empty : string.Empty;
            _running = true;
            try
            {
                await RunAsync(code);
            }
            finally
            {
                _running = false;
            }
        }
        catch (Exception ex)
        {
            Logging.Write("run.log", $"LabPage 消息处理失败: {ex}");
        }
    }

    private async Task RunAsync(string code)
    {
        var sw = Stopwatch.StartNew();
        var result = await ExecuteAsync(code);
        sw.Stop();

        var matched = result.ExitCode == 0
                      && _expected.Length > 0
                      && Normalize(result.Text) == Normalize(_expected);
        var display = (result.Note is null ? string.Empty : result.Note) + result.Text;

        if (Web.CoreWebView2 is not null)
        {
            var payload = JsonSerializer.Serialize(new
            {
                type = "output",
                text = display,
                ms = sw.ElapsedMilliseconds,
                mode = result.Mode,
                exitCode = result.ExitCode,
                matched,
                expected = _expected.Length > 0,
                isError = result.ExitCode != 0,
            });
            Web.CoreWebView2.PostWebMessageAsJson(payload);
        }

        var modeLabel = result.Mode == "docker" ? "Docker" : "本机 gcc";
        ToolbarStatus.Text = $"{modeLabel} · {sw.ElapsedMilliseconds} ms";

        if (_nativeFallback)
        {
            NativeOutputText.Text = display;
            NativeOutputText.Foreground = result.ExitCode == 0 ? R("TextBrush") : R("AccentTextBrush");
            NativeOutputStatus.Text = $"退出码 {result.ExitCode} · {sw.ElapsedMilliseconds} ms · {modeLabel}"
                                      + (matched ? " · 输出一致" : _expected.Length > 0 ? " · 与期望不一致" : string.Empty);
        }

        MainWindow.Instance?.SetDockerStatus(
            result.Mode == "docker",
            result.Mode == "docker" ? "Docker 就绪" : "Docker 不可用 · 本机 gcc");

        if (matched && _level is not null)
        {
            var firstDone = Database.MarkLevelDone(_level.Id);
            ToolbarStatus.Text += " · 已标记完成";
            Logging.Write("run.log",
                $"LabPage 关卡完成: {_level.Id} 首次={firstDone} 输出={FirstLine(result.Text)}");
        }

        Logging.Write("run.log",
            $"LabPage 运行: mode={result.Mode} exit={result.ExitCode} matched={matched} ms={sw.ElapsedMilliseconds} " +
            $"输出首行={FirstLine(result.Text)}");
    }

    private async Task<RunResult> ExecuteAsync(string code)
    {
        Directory.CreateDirectory(_workDir);
        var file = Path.Combine(_workDir, "main.c");
        await File.WriteAllTextAsync(file, code, new UTF8Encoding(false));

        _lastDockerNote = null;
        var docker = await TryDockerAsync();
        if (docker is not null) return docker;

        var local = await TryLocalAsync(file);
        local.Note = _lastDockerNote is null
            ? "[已降级本机 gcc]\n\n"
            : $"[Docker 不可用] {_lastDockerNote}\n[已降级本机 gcc]\n\n";
        return local;
    }

    /// <summary>Docker 可用时返回结果；Docker 本身不可用（权限/镜像/守护进程）返回 null 交给本机降级。</summary>
    private async Task<RunResult?> TryDockerAsync()
    {
        var psi = new ProcessStartInfo("docker")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var arg in new[]
                 {
                     "run", "--rm", "--network", "none",
                     "--user", "65534:65534", "--read-only",
                     "--memory", "256m", "--cpus", "1", "--pids-limit", "64",
                     "-v", $"{_workDir}:/work",
                     "gcc:13", "sh", "-c",
                     "gcc -std=c11 -O2 /work/main.c -o /work/main && /work/main",
                 })
        {
            psi.ArgumentList.Add(arg);
        }

        try
        {
            using var process = Process.Start(psi);
            if (process is null) return null;

            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();

            using var cts = new CancellationTokenSource(10000);
            try
            {
                await process.WaitForExitAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                _lastDockerNote = "Docker 运行超时 10 s";
                return null;
            }

            var text = $"{await stdoutTask}\n{await stderrTask}".Trim();
            if (text.Length > 64 * 1024) text = text[..(64 * 1024)] + "\n[输出已截断 64KB]";

            var infraFailure = process.ExitCode is 125 or 126 or 127
                               || text.Contains("permission denied", StringComparison.OrdinalIgnoreCase)
                               || text.Contains("cannot connect", StringComparison.OrdinalIgnoreCase)
                               || text.Contains("error during connect", StringComparison.OrdinalIgnoreCase)
                               || text.Contains("pull access denied", StringComparison.OrdinalIgnoreCase)
                               || text.Contains("No such image", StringComparison.OrdinalIgnoreCase)
                               || text.Contains("is not recognized", StringComparison.OrdinalIgnoreCase);
            if (infraFailure)
            {
                _lastDockerNote = FirstLine(text);
                return null;
            }

            return new RunResult(process.ExitCode, text, "docker");
        }
        catch (Exception ex)
        {
            _lastDockerNote = ex.Message;
            return null;
        }
    }

    private static async Task<RunResult> TryLocalAsync(string sourceFile)
    {
        var gcc = FindGcc();
        var workDir = Path.GetDirectoryName(sourceFile)!;
        var exe = Path.Combine(workDir, "main.exe");

        var compile = await RunProcessAsync(gcc, new[] { "-std=c11", "-O2", "-Wall", "main.c", "-o", "main.exe" }, workDir, 10000);
        compile.Mode = "local";
        if (compile.ExitCode != 0) return compile;

        var run = await RunProcessAsync(exe, Array.Empty<string>(), workDir, 5000);
        run.Mode = "local";
        return run;
    }

    private static string FindGcc()
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in path.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim('"'), "gcc.exe");
                if (File.Exists(candidate)) return candidate;
            }
            catch { /* 非法 PATH 项，跳过 */ }
        }

        foreach (var candidate in new[]
                 {
                     @"C:\msys64\ucrt64\bin\gcc.exe",
                     @"C:\msys64\mingw64\bin\gcc.exe",
                     @"C:\mingw64\bin\gcc.exe",
                 })
        {
            if (File.Exists(candidate)) return candidate;
        }
        return "gcc";
    }

    private static async Task<RunResult> RunProcessAsync(string exe, string[] args, string workDir, int timeoutMs)
    {
        var psi = new ProcessStartInfo(exe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workDir,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var arg in args) psi.ArgumentList.Add(arg);

        try
        {
            using var process = Process.Start(psi)!;
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();

            using var cts = new CancellationTokenSource(timeoutMs);
            try
            {
                await process.WaitForExitAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                return new RunResult(124, $"[超时 {timeoutMs} ms]\n", "local") { TimedOut = true };
            }

            var text = $"{await stdoutTask}\n{await stderrTask}".Trim();
            if (text.Length > 64 * 1024) text = text[..(64 * 1024)] + "\n[输出已截断 64KB]";
            return new RunResult(process.ExitCode, text, "local");
        }
        catch (Exception ex)
        {
            return new RunResult(-1, $"进程启动失败：{ex.Message}", "local");
        }
    }

    private static string Normalize(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd();

    private static string FirstLine(string s)
    {
        var line = s.Split('\n').FirstOrDefault(l => !string.IsNullOrWhiteSpace(l)) ?? s;
        return line.Length > 160 ? line[..160] + "…" : line;
    }

    private async void RunButton_Click(object sender, RoutedEventArgs e)
    {
        if (_webReady)
        {
            try
            {
                await Web.ExecuteScriptAsync("window.hongjiRun && window.hongjiRun()");
            }
            catch (Exception ex)
            {
                ToolbarStatus.Text = $"运行失败：{ex.Message}";
                Logging.Write("run.log", $"LabPage 点击运行失败: {ex.Message}");
            }
            return;
        }

        if (_nativeFallback)
        {
            if (_running) return;
            _running = true;
            try
            {
                await RunAsync(NativeEditor.Text);
            }
            finally
            {
                _running = false;
            }
            return;
        }

        ToolbarStatus.Text = "编辑器还没就绪";
    }

    private async void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        if (_webReady)
        {
            try
            {
                await Web.ExecuteScriptAsync("window.hongjiReset && window.hongjiReset()");
            }
            catch { /* 重置失败不阻塞 */ }
            return;
        }

        if (_nativeFallback)
        {
            NativeEditor.Text = _code;
            NativeOutputText.Text = "已重置为初始代码。";
            NativeOutputStatus.Text = "本机编辑器 · 未运行";
            ToolbarStatus.Text = "本机编辑器 · gcc";
        }
    }

    private sealed class RunResult(int exitCode, string text, string mode)
    {
        public int ExitCode { get; } = exitCode;
        public string Text { get; } = text;
        public string Mode { get; set; } = mode;
        public bool TimedOut { get; init; }
        public string? Note { get; set; }
    }

    private sealed record Runnable(string Lang, string Code, string ExpectedOutput)
    {
        public static Runnable Parse(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                string Get(string name) =>
                    root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
                        ? value.GetString() ?? string.Empty
                        : string.Empty;

                return new Runnable(Get("lang"), Get("code"), Get("expected_output"));
            }
            catch
            {
                return new Runnable("c", string.Empty, string.Empty);
            }
        }
    }
}
