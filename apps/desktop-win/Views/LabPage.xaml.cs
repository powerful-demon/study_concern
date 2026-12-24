using System.Diagnostics;
using System.Text;
using System.Text.Json;
using HongJiInn.Desktop.Data;
using HongJiInn.Desktop.Judge;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Web.WebView2.Core;

namespace HongJiInn.Desktop.Views;

/// <summary>实验室导航参数：关卡 / 题目 / 可选初始代码与语言（判题结果页「再试一次」、题目页选语言用）。</summary>
public sealed record LabRequest(
    string? LevelId = null, string? ProblemId = null, string? Code = null, string? Lang = null);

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
    private Database.ProblemDetail? _problem;
    private string _code = DefaultCode;
    private string _expected = DefaultExpected;
    private string _lang = "c";
    private string _nativeLang = "c";
    private string _originalLevelLang = "c";
    private List<string> _languages = [];
    private JudgeEnvironmentReport? _env;
    private bool _webReady;
    private bool _webInitStarted;
    private bool _webInitFailed;
    private bool _nativeFallback;
    private bool _running;
    private string? _lastDockerNote;

    public bool WebReady => _webReady;

    /// <summary>WebView2 或本机编辑器至少有一个可用。</summary>
    public bool ReadyForInput => _webReady || _nativeFallback;

    /// <summary>冒烟用：切换编译器，返回是否切到目标语言。</summary>
    public async Task<bool> SwitchLanguageForSmokeAsync(string lang)
    {
        await SwitchLanguageAsync(lang);
        return string.Equals(_lang, lang, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>v0.11.3 冒烟用：走与「运行」按钮相同的 C 执行链路，返回真实结果。</summary>
    public Task<RunResult> RunForSmokeAsync() => ExecuteAsync(_code);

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

        string? levelId = null;
        string? problemId = null;
        string? presetCode = null;
        string? presetLang = null;
        if (e.Parameter is LabRequest request)
        {
            levelId = request.LevelId;
            problemId = request.ProblemId;
            presetCode = request.Code;
            presetLang = request.Lang;
        }
        else
        {
            levelId = e.Parameter as string;
        }

        if (!string.IsNullOrWhiteSpace(problemId))
        {
            _problem = Database.GetProblemDetail(problemId);
            if (_problem is not null)
            {
                _nativeLang = NormalizeLang(_problem.Lang);
                _languages = Database.GetProblemLanguages(problemId);
                if (_languages.Count == 0) _languages.Add(_nativeLang);
                var want = NormalizeLang(presetLang ?? _nativeLang);
                _lang = _languages.Contains(want) ? want : _languages.First();
                _problem = Database.GetProblemDetail(problemId, _lang) ?? _problem;
                var starter = ParseStarter(_problem.StarterJson);
                _code = string.IsNullOrWhiteSpace(presetCode) ? starter : presetCode!;
                var tests = Database.GetProblemTests(_problem.Id);
                _expected = tests.FirstOrDefault()?.Expected ?? string.Empty;
                Logging.Write("run.log",
                    $"LabPage 题目判题模式: problem={_problem.Id} lang={_lang} 可选={string.Join("/", _languages)} " +
                    $"用例={tests.Count} 代码={_code.Length}字");
            }
            else
            {
                Logging.Write("run.log", $"LabPage 找不到题目: {problemId}");
            }
        }
        else if (!string.IsNullOrWhiteSpace(levelId))
        {
            _level = Database.GetLevelDetail(levelId);
            if (_level is not null)
            {
                var runnable = Runnable.Parse(_level.RunnableJson);
                _originalLevelLang = NormalizeLang(runnable.Lang);
                _languages = ["c", "python", "javascript"];
                var want = NormalizeLang(presetLang ?? _originalLevelLang);
                _lang = _languages.Contains(want) ? want : _originalLevelLang;
                _code = _lang == _originalLevelLang
                    ? (string.IsNullOrWhiteSpace(runnable.Code) ? DefaultCode : runnable.Code)
                    : LabTemplates.ForLevel(_level, _lang, _originalLevelLang);
                _expected = runnable.ExpectedOutput;
            }
        }
        else
        {
            _languages = ["c", "python", "javascript"];
            _lang = NormalizeLang(presetLang ?? "c");
            _code = string.IsNullOrWhiteSpace(presetCode) ? LabTemplates.Scratch(_lang) : presetCode!;
        }

        BuildBrief(levelId ?? problemId);
        BuildLangMenu();
        _ = RefreshRuntimeAsync();
        Logging.Write("run.log",
            $"LabPage 加载: level={levelId ?? "(default)"} problem={problemId ?? "-"} lang={_lang} 代码={_code.Length} 字");
        if (_webReady) _ = ApplyLevelAsync();
    }

    /// <summary>v0.11：读取一次判题环境，工具栏如实显示 C 走 Docker 还是本机 gcc。</summary>
    private async Task RefreshRuntimeAsync()
    {
        try
        {
            _env = await JudgeEnvironment.GetAsync();
            BuildLangMenu();
        }
        catch (Exception ex)
        {
            Logging.Write("run.log", $"LabPage 环境检测失败: {ex.Message}");
        }
    }

    private static string NormalizeLang(string? lang) =>
        string.Equals(lang, "python", StringComparison.OrdinalIgnoreCase) ? "python"
        : string.Equals(lang, "javascript", StringComparison.OrdinalIgnoreCase)
          || string.Equals(lang, "js", StringComparison.OrdinalIgnoreCase) ? "javascript"
        : "c";

    private static string LangName(string lang) => lang switch
    {
        "python" => "Python",
        "javascript" => "JavaScript",
        _ => "C 语言",
    };

    private static string LangShort(string lang) => lang switch
    {
        "python" => "Python",
        "javascript" => "JavaScript",
        _ => "C",
    };

    /// <summary>v0.11：语言切换菜单。题目只列本题真实有的语言变体；关卡/空白练习三种都可用。</summary>
    private void BuildLangMenu()
    {
        if (LangMenu is null) return;

        LangMenu.Items.Clear();
        var available = _problem is not null
            ? _languages
            : new List<string> { "c", "python", "javascript" };

        foreach (var lang in available)
        {
            var item = new MenuFlyoutItem
            {
                Text = $"{LangShort(lang)} · {RuntimeName(lang)}",
                Tag = lang,
            };
            if (string.Equals(lang, _lang, StringComparison.OrdinalIgnoreCase))
                item.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            item.Click += async (_, _) => await SwitchLanguageAsync(lang);
            LangMenu.Items.Add(item);
        }

        if (_problem is not null && available.Count < 3)
        {
            LangMenu.Items.Add(new MenuFlyoutSeparator());
            LangMenu.Items.Add(new MenuFlyoutItem
            {
                Text = "本题只有这些语言版本",
                IsEnabled = false,
            });
        }

        // v0.11：Docker 镜像编译器不可用时明确写出来，并说明现在走的是本机 gcc。
        if (_env is not null && _env.Mode != "docker" && available.Contains("c"))
        {
            LangMenu.Items.Add(new MenuFlyoutSeparator());
            LangMenu.Items.Add(new MenuFlyoutItem
            {
                Text = $"Docker {JudgeEnvironment.DockerImage} 不可用 · {_env.DockerStatus}",
                IsEnabled = false,
            });
            LangMenu.Items.Add(new MenuFlyoutItem
            {
                Text = _env.LocalGcc ? "C 走本机 gcc（已就绪）" : "C 本机 gcc 也未找到",
                IsEnabled = false,
            });
        }

        LangLabel.Text = LangShort(_lang);
        LangRuntimeLabel.Text = "· " + RuntimeName(_lang);
        LangMenu.Items.Add(new MenuFlyoutSeparator());
        var refresh = new MenuFlyoutItem { Text = "重新检测编译器 / 运行时…" };
        refresh.Click += async (_, _) =>
        {
            _env = await JudgeEnvironment.RefreshAsync();
            BuildLangMenu();
            Logging.Write("run.log", $"LabPage 重新检测编译器: mode={_env.Mode} gcc={_env.LocalGcc} python={_env.PythonFound} node={_env.NodeFound}");
        };
        LangMenu.Items.Add(refresh);
        ToolTipService.SetToolTip(LangButton,
            _env is null
                ? "正在检测编译器与运行时…"
                : $"C：{(_env.Mode == "docker" ? "Docker " + JudgeEnvironment.DockerImage : _env.LocalGcc ? "本机 gcc" : "不可用")}\n" +
                  $"Docker：{_env.DockerStatus}\n" +
                  $"Python：{_env.PythonVersion}\n" +
                  $"Node.js：{_env.NodeVersion}");
        ToolbarStatus.Text = _problem is not null
            ? $"判题 · {LangShort(_lang)} · {RuntimeName(_lang)} · 每用例 5 s · 64 KB 截断"
            : _level is null
                ? $"{LangShort(_lang)} · {RuntimeName(_lang)} · 5 s 超时"
                : $"{_level.Node} · {LangShort(_lang)} · {RuntimeName(_lang)}";
    }

    private string RuntimeName(string lang) => lang switch
    {
        "python" => "内置 Python 3.12",
        "javascript" => "内置 Node.js 26",
        _ => _env?.Mode == "docker" ? "Docker gcc:13" : "本机 gcc",
    };

    /// <summary>v0.11：切换编译器。题目换变体起手代码与提示；关卡换「同题异语言」模板，期望输出不变。</summary>
    private async Task SwitchLanguageAsync(string lang)
    {
        if (string.Equals(lang, _lang, StringComparison.OrdinalIgnoreCase)) return;

        if (_problem is not null)
        {
            if (!_languages.Contains(lang)) return;
            _lang = lang;
            _problem = Database.GetProblemDetail(_problem.Id, lang) ?? _problem;
            _code = ParseStarter(_problem.StarterJson);
            var tests = Database.GetProblemTests(_problem.Id);
            _expected = tests.FirstOrDefault()?.Expected ?? _expected;
            RunLabel.Text = "判题";
            BuildProblemBrief();
        }
        else
        {
            if (!new[] { "c", "python", "javascript" }.Contains(lang)) return;
            _lang = lang;
            _code = _level is not null
                ? LabTemplates.ForLevel(_level, lang, _originalLevelLang)
                : LabTemplates.Scratch(lang);
            RunLabel.Text = "运行";
            BuildBrief(_level?.Id);
        }

        BuildLangMenu();
        if (_nativeFallback)
        {
            NativeEditor.Text = _code;
            NativeOutputText.Text = $"已切换到 {LangShort(lang)} 起手代码；运行后看输出。";
            NativeOutputStatus.Text = $"本机编辑器 · {LangShort(lang)}";
        }
        if (_webReady) await ApplyLevelAsync();
        Logging.Write("run.log", $"LabPage 切换语言: lang={_lang} 模式={(_problem is not null ? "judge" : "run")} 代码={_code.Length}字");
    }

    private void BuildBrief(string? id)
    {
        BriefHost.Children.Clear();
        if (_problem is not null)
        {
            RunLabel.Text = "判题";
            BuildProblemBrief();
            return;
        }

        RunLabel.Text = "运行";
        var eyebrow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        eyebrow.Children.Add(new Microsoft.UI.Xaml.Shapes.Rectangle
        {
            Width = 6,
            Height = 6,
            Fill = R("AccentBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        eyebrow.Children.Add(Text($"实验 · {LangName(_lang)}", 11, "MutedBrush", mono: true));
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
                : _lang != _originalLevelLang
                    ? $"本关原示例是 {LangName(_originalLevelLang)}；现在切到 {LangName(_lang)}。" +
                      $"用 {LangName(_lang)} 复现同样的输出即可完成本关。原示例可以回阅读器看，也可以直接照着自己的思路写。"
                    : _lang == "python"
                        ? "运行示例，确认输出与期望一致后，本关记为已完成。Python 走安装包内置的解释器，结果会写明运行环境。"
                        : _lang == "javascript"
                            ? "运行示例，确认输出与期望一致后，本关记为已完成。JavaScript 走安装包内置的 Node.js，结果会写明运行环境。"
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
            _lang == "python"
                ? "Ctrl+Enter 在安装包内置的 Python 里跑当前代码（每用例 5 s 超时、输出截断 64 KB）；输出与期望一致会自动完成本关。"
                : _lang == "javascript"
                    ? "Ctrl+Enter 在安装包内置的 Node.js 里跑当前代码（每用例 5 s 超时、输出截断 64 KB）；输出与期望一致会自动完成本关。"
                    : "Ctrl+Enter 在本地沙箱里跑当前代码；输出与期望一致会自动完成本关。完整用例判题在题集里（W5）。",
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

        SmokeSummary = $"level={_level?.Id ?? "(default)"} lang={_lang} 原语言={_originalLevelLang} 代码={_code.Length}字 期望={_expected.Length}字";
    }

    /// <summary>题集题目模式：左边显示题面摘要与示例，运行按钮变成「跑全部用例判题」。</summary>
    private void BuildProblemBrief()
    {
        var problem = _problem!;
        var tests = Database.GetProblemTests(problem.Id);

        var eyebrow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        eyebrow.Children.Add(new Microsoft.UI.Xaml.Shapes.Rectangle
        {
            Width = 6,
            Height = 6,
            Fill = R("AccentBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        eyebrow.Children.Add(Text("题集 · 判题", 11, "MutedBrush", mono: true));
        BriefHost.Children.Add(eyebrow);

        var title = Text(problem.Title, 20, "TextStrongBrush", wrap: true);
        title.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        title.LineHeight = 26;
        BriefHost.Children.Add(title);

        BriefHost.Children.Add(Text(
            $"{DifficultyLabel(problem.Difficulty)} · {TopicsLabel(problem.TopicsJson)} · {tests.Count} 个用例 · {LangName(_lang)}",
            11, "MutedBrush", mono: true, wrap: true));

        BriefHost.Children.Add(Text(
            _languages.Count > 1
                ? $"同一道题可用 {string.Join(" / ", _languages.Select(LangShort))} 做题；左上角切换编译器后，" +
                  "起手代码、4 级提示和判题运行时会跟着换，题面与用例不变。"
                : "本题只有一种语言版本（框架/语法专用题）。",
            12, "MutedBrush", wrap: true));

        BriefHost.Children.Add(Text(PlainExcerpt(problem.StatementMd, 260), 13, "TextBrush", wrap: true));

        var inputCap = Text("输入格式", 11, "MutedBrush", mono: true);
        inputCap.Margin = new Thickness(0, 6, 0, 0);
        BriefHost.Children.Add(inputCap);
        BriefHost.Children.Add(Text(problem.InputFormat, 12.5, "TextBrush", wrap: true));

        var outputCap = Text("输出格式", 11, "MutedBrush", mono: true);
        outputCap.Margin = new Thickness(0, 6, 0, 0);
        BriefHost.Children.Add(outputCap);
        BriefHost.Children.Add(Text(problem.OutputFormat, 12.5, "TextBrush", wrap: true));

        if (tests.Count > 0)
        {
            var exampleCap = Text("样例 1", 11, "MutedBrush", mono: true);
            exampleCap.Margin = new Thickness(0, 10, 0, 0);
            BriefHost.Children.Add(exampleCap);
            BriefHost.Children.Add(ExampleBlock("输入", string.IsNullOrEmpty(tests[0].Input) ? "（空行）" : tests[0].Input));
            BriefHost.Children.Add(ExampleBlock("输出", tests[0].Expected));
        }

        var ruleCap = Text("判题规则", 11, "MutedBrush", mono: true);
        ruleCap.Margin = new Thickness(0, 10, 0, 0);
        BriefHost.Children.Add(ruleCap);
        BriefHost.Children.Add(Text(
            _lang == "python"
                ? "Ctrl+Enter 用安装包内置的 Python 跑全部用例（每个 5 s 超时，输出截断 64 KB）；" +
                  "通过/失败、首个失败用例与耗时在结果页显示。"
                : _lang == "javascript"
                    ? "Ctrl+Enter 用安装包内置的 Node.js 跑全部用例（每个 5 s 超时，输出截断 64 KB）；" +
                      "通过/失败、首个失败用例与耗时在结果页显示。"
                    : "Ctrl+Enter 运行全部用例（每个 5 s 超时，输出截断 64 KB）。Docker 不可用时显式降级本机 gcc；" +
                      "通过/失败、首个失败用例与耗时在结果页显示。",
            12, "MutedBrush", wrap: true));

        var back = new Button
        {
            Content = "← 回到题目",
            Style = (Style)Application.Current.Resources["QuietButtonStyle"],
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 4, 0, 0),
        };
        back.Click += (_, _) => Frame?.Navigate(typeof(ProblemPage), problem.Id);
        BriefHost.Children.Add(back);

        SmokeSummary =
            $"problem={problem.Id} 模式=judge lang={_lang} 可选={string.Join("/", _languages)} 用例={tests.Count} 代码={_code.Length}字";
    }

    private Border ExampleBlock(string label, string value) => new()
    {
        Background = R("SurfaceBrush"),
        BorderBrush = R("LineBrush"),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(3),
        Padding = new Thickness(10, 6, 10, 6),
        Child = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock
                {
                    Text = label,
                    FontSize = 10,
                    FontFamily = Mono,
                    Foreground = R("FaintBrush"),
                },
                new TextBlock
                {
                    Text = value,
                    FontSize = 12,
                    FontFamily = Mono,
                    Foreground = R("TextBrush"),
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = true,
                },
            },
        },
    };

    private static string DifficultyLabel(string difficulty) => difficulty switch
    {
        "easy" => "简单",
        "medium" => "中等",
        "hard" => "困难",
        _ => difficulty,
    };

    private static string TopicsLabel(string topicsJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(topicsJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
                return string.Join(" / ", doc.RootElement.EnumerateArray()
                    .Where(e => e.ValueKind == JsonValueKind.String)
                    .Select(e => e.GetString()));
        }
        catch { /* 不是合法 JSON 就原样显示 */ }
        return topicsJson;
    }

    /// <summary>题面摘要：去掉 Markdown 标记、压成一段，避免 300px 侧栏出现一堆 ##。</summary>
    private static string PlainExcerpt(string markdown, int max)
    {
        var text = System.Text.RegularExpressions.Regex.Replace(
            markdown.Replace("\r\n", "\n"), "[#>*`]", string.Empty);
        text = string.Join(" ", text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));
        return text.Length <= max ? text : text[..max] + "…";
    }

    private static string ParseStarter(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String)
            {
                var text = code.GetString();
                if (!string.IsNullOrWhiteSpace(text)) return text;
            }
        }
        catch { /* 契约异常时退回默认示例 */ }
        return DefaultCode;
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
                if (ex is not null) _webInitFailed = true;
                Logging.Write("run.log", ex is null
                    ? "LabPage CoreWebView2Initialized ok"
                    : $"LabPage CoreWebView2Initialized FAILED type={ex.GetType().FullName} hresult=0x{ex.HResult:X8} msg={ex.Message}");
            };
            // 沙箱 / 受限环境里默认用户数据目录可能不可写，用 WebView2 官方的环境变量覆盖
            var userData = ResolveWebViewDataDir();
            Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", userData);
            Logging.Write("run.log", $"LabPage WebView2 user data: {userData}");
            await Web.EnsureCoreWebView2Async();
            // 初始化失败时不要再白等 2 秒：CoreWebView2Initialized 已经把异常记下来了
            for (var i = 0; i < 40 && Web.CoreWebView2 is null && !_webInitFailed; i++) await Task.Delay(50);
            if (_webInitFailed) throw new InvalidOperationException("WebView2 初始化失败（CoreWebView2Initialized 报错）");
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
        ToolbarStatus.Text = $"本机编辑器 · {RuntimeShortLabel(_lang)}";
        SmokeSummary = _problem is not null
            ? $"problem={_problem.Id} 模式=judge lang={_lang} 编辑器=native 代码={_code.Length}字"
            : $"level={_level?.Id ?? "(default)"} lang={_lang} 编辑器=native 代码={_code.Length}字";
        Logging.Write("run.log", $"LabPage 降级本机编辑器: {FirstLine(message)}");
    }

    private async Task ApplyLevelAsync()
    {
        if (!_webReady || Web.CoreWebView2 is null) return;
        try
        {
            var codeJson = JsonSerializer.Serialize(_code);
            var expectedJson = JsonSerializer.Serialize(_expected);
            var titleJson = JsonSerializer.Serialize(_problem?.Title ?? _level?.Title ?? "红极客栈 · 实验室");
            var langJson = JsonSerializer.Serialize(_lang);
            await Web.ExecuteScriptAsync($"window.setLevel({codeJson}, {expectedJson}, {titleJson}, {langJson});");
            ToolbarStatus.Text = _problem is not null
                ? $"判题 · {LangName(_lang)} · 每用例 5 s · 64 KB 截断"
                : _level is null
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
        if (_problem is not null)
        {
            await JudgeProblemAsync(code);
            return;
        }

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

        var modeLabel = result.Mode switch
        {
            "docker" => "Docker",
            "python" => "内置 Python",
            "node" => "内置 Node.js",
            _ => "本机 gcc",
        };
        ToolbarStatus.Text = $"{modeLabel} · {sw.ElapsedMilliseconds} ms";

        if (_nativeFallback)
        {
            NativeOutputText.Text = display;
            NativeOutputText.Foreground = result.ExitCode == 0 ? R("TextBrush") : R("AccentTextBrush");
            NativeOutputStatus.Text = $"退出码 {result.ExitCode} · {sw.ElapsedMilliseconds} ms · {modeLabel}"
                                      + (matched ? " · 输出一致" : _expected.Length > 0 ? " · 与期望不一致" : string.Empty);
        }

        if (IsCDockerMode(result.Mode))
        {
            MainWindow.Instance?.SetDockerStatus(
                result.Mode == "docker",
                result.Mode == "docker" ? "Docker 就绪" : "Docker 不可用 · 本机 gcc");
        }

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

    /// <summary>
    /// 题集模式：把代码交给 W5 判题服务跑全部用例，记录 submission / progress，再进结果页。
    /// 这里不把结果塞回 WebView，而是直接导航到判题结果页（PB-5）。
    /// </summary>
    private async Task JudgeProblemAsync(string code)
    {
        var problem = _problem!;
        var tests = Database.GetProblemTests(problem.Id);
        if (tests.Count == 0)
        {
            ToolbarStatus.Text = "题目没有判题用例";
            Logging.Write("run.log", $"LabPage 判题失败: problem={problem.Id} 没有用例");
            return;
        }

        ToolbarStatus.Text = $"判题中 · {tests.Count} 个用例…";
        if (_nativeFallback) NativeOutputStatus.Text = "判题中…";

        JudgeResult result;
        try
        {
            result = await JudgeService.JudgeAsync(
                problem.Id, code, tests.Select(t => new JudgeTest(t.Order, t.Input, t.Expected, t.IsEdge)).ToList(),
                lang: _lang);
        }
        catch (Exception ex)
        {
            Logging.Write("run.log", $"LabPage 判题异常: {ex}");
            ToolbarStatus.Text = $"判题异常：{ex.Message}";
            if (_nativeFallback)
            {
                NativeOutputText.Text = $"判题异常：{ex.Message}";
                NativeOutputStatus.Text = "判题失败";
            }
            return;
        }

        Logging.Write("run.log", $"LabPage 判题: {result.LogLine} 代码={code.Length}字");
        try
        {
            var submissionId = Database.SaveSubmission(
                problem.Id, _lang, code, result.Status, result.FailedCase, result.DurationMs);
            Database.RecordProblemAttempt(problem.Id, result.Status);
            Logging.Write("run.log",
                $"LabPage 提交已记录: id={submissionId} problem={problem.Id} status={result.Status} " +
                $"failedCase={result.FailedCase?.ToString() ?? "-"} ms={result.DurationMs}");
        }
        catch (Exception ex)
        {
            Logging.Write("run.log", $"LabPage 提交记录失败: {ex.Message}");
        }

        if (IsCDockerMode(result.Mode))
        {
            MainWindow.Instance?.SetDockerStatus(
                result.Mode == "docker",
                result.Mode == "docker" ? "Docker 就绪" : "Docker 不可用 · 本机 gcc");
        }
        MainWindow.Instance?.RefreshStatusCounts();

        if (_nativeFallback)
        {
            NativeOutputText.Text =
                $"{result.StatusLabel} · 通过 {result.PassedCount}/{result.TotalCases}\n" +
                $"模式 {result.ModeLabel} · 耗时 {result.DurationMs} ms\n" +
                (result.FailedCase is int n ? $"首个失败用例 #{n}\n" : string.Empty) +
                (result.Note ?? string.Empty);
            NativeOutputStatus.Text = $"{result.StatusLabel} · {result.DurationMs} ms";
        }

        Frame?.Navigate(typeof(JudgeResultPage), new JudgeResultRequest(result, code));
    }

    private async Task<RunResult> ExecuteAsync(string code)
    {
        if (_lang == "python")
        {
            var pythonDir = Path.Combine(_workDir, "run-python");
            return await PythonRunner.RunAsync(code, null, pythonDir, JudgeService.TimeoutMs);
        }

        if (_lang == "javascript")
        {
            var nodeDir = Path.Combine(_workDir, "run-node");
            return await NodeRunner.RunAsync(code, null, nodeDir, JudgeService.TimeoutMs);
        }

        Directory.CreateDirectory(_workDir);
        var file = Path.Combine(_workDir, "main.c");
        await File.WriteAllTextAsync(file, code, new UTF8Encoding(false));

        _lastDockerNote = null;
        var env = await JudgeEnvironment.GetAsync();
        _env = env;
        if (env.Mode == "docker")
        {
            var docker = await TryDockerAsync();
            if (docker is not null) return docker;
        }
        else
        {
            // v0.11.3：环境体检已判定 Docker 不可用（守护进程未启动 / 缺镜像 / 权限不足）时
            // 直接降级本机 gcc，不再先跑一次必然失败的 docker run。
            _lastDockerNote = env.DockerStatus;
        }

        var local = await TryLocalAsync(file);
        local.Note = _lastDockerNote is null
            ? "[已降级本机 gcc]\n\n"
            : $"[Docker 不可用] {_lastDockerNote}\n[已降级本机 gcc]\n\n";
        return local;
    }

    /// <summary>
    /// 单次运行（实验室）：Docker 可用时返回结果；Docker 本身不可用返回 null 交给本机降级。
    /// 基础设施失败判据与判题服务共用 JudgeService.IsInfrastructureFailure（v0.11.3）。
    /// </summary>
    private async Task<RunResult?> TryDockerAsync()
    {
        var dockerExe = JudgeEnvironment.FindDocker();
        if (dockerExe is null)
        {
            _lastDockerNote = "找不到 docker 命令";
            return null;
        }

        var args = new[]
        {
            "run", "--rm", "--network", "none",
            "--user", "65534:65534", "--read-only",
            "--memory", "256m", "--cpus", "1", "--pids-limit", "64",
            "-v", $"{_workDir}:/work",
            JudgeEnvironment.DockerImage, "sh", "-c",
            "mkdir -p /work/tmp && export TMPDIR=/work/tmp && " +
            "gcc -std=c11 -O2 /work/main.c -o /work/main && /work/main",
        };

        var run = await ProcessRunner.RunAsync(dockerExe, args, null, null, 10000, "docker");
        if (run.TimedOut)
        {
            _lastDockerNote = "Docker 运行超时 10 s";
            return null;
        }

        var text = run.Text;
        if (JudgeService.IsInfrastructureFailure(run.ExitCode, text))
        {
            _lastDockerNote = FirstLine(text);
            return null;
        }

        return run;
    }

    private static async Task<RunResult> TryLocalAsync(string sourceFile)
    {
        var gcc = ProcessRunner.FindGcc() ?? "gcc";
        var workDir = Path.GetDirectoryName(sourceFile)!;
        var exe = Path.Combine(workDir, "main.exe");
        var compilerEnv = ProcessRunner.CreateLocalCompilerEnvironment(workDir);

        var compile = await ProcessRunner.RunAsync(
            gcc, new[] { "-std=c11", "-O2", "-Wall", "main.c", "-o", "main.exe" },
            workDir, null, 10000, environment: compilerEnv);
        compile.Mode = "local";
        if (compile.ExitCode != 0) return compile;

        var run = await ProcessRunner.RunAsync(exe, Array.Empty<string>(), workDir, null, 5000, environment: compilerEnv);
        run.Mode = "local";
        return run;
    }

    private static string Normalize(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd();

    /// <summary>只有 C 轨道用 Docker / 本机 gcc；Python 与 JavaScript 走安装包内置运行时。</summary>
    private static bool IsCDockerMode(string mode) => mode is "docker" or "local";

    private static string RuntimeShortLabel(string lang) => lang switch
    {
        "python" => "Python",
        "javascript" => "Node.js",
        _ => "gcc",
    };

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
            ToolbarStatus.Text = $"本机编辑器 · {RuntimeShortLabel(_lang)}";
        }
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
