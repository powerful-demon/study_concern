using System.Text.Json;
using HongJiInn.Desktop.Data;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace HongJiInn.Desktop.Views;

/// <summary>
/// 题目详情（PB-1~PB-3 的展示部分）：题面、输入/输出格式、样例、来源、4 级提示（PB-6，逐级解锁），
/// 「在实验室做题」把 problemId 带给实验室，判题后进结果页。
/// </summary>
public sealed partial class ProblemPage : Page
{
    public string SmokeSummary { get; private set; } = "(未加载)";

    public bool SmokeOk { get; private set; }

    /// <summary>W10 冒烟：已解锁的提示级数（4 级全部解锁后为 4）。</summary>
    public int HintsRevealed => _revealedHints;

    /// <summary>W10 冒烟：改编题的原题链接是否渲染成功（原创题恒为 true）。</summary>
    public bool OriginLinkOk { get; private set; } = true;

    private string _problemId = string.Empty;
    private Database.ProblemDetail? _problem;
    private List<Database.ProblemHintInfo> _hints = [];
    private int _revealedHints;
    private List<string> _languages = [];
    private string _selectedLang = "c";

    /// <summary>冒烟：本题可选语言（"c,python" 这种顺序）。</summary>
    public string LanguageSummary => string.Join(",", _languages);

    public ProblemPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateContentWidth();
    }

    private void UpdateContentWidth()
    {
        if (ActualWidth > 0) ContentColumn.Width = Math.Min(960, ActualWidth);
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
        _problemId = e.Parameter as string ?? string.Empty;
        LoadProblem();
    }

    private void LoadProblem()
    {
        try
        {
            _languages = Database.GetProblemLanguages(_problemId);
            _problem = Database.GetProblemDetail(_problemId);
            if (_problem is null)
            {
                ShowError($"找不到题目 {_problemId}（可能未发布）");
                return;
            }

            _selectedLang = _languages.Contains(_problem.Lang) ? _problem.Lang
                : _languages.FirstOrDefault() ?? _problem.Lang;
            if (!string.Equals(_selectedLang, _problem.Lang, StringComparison.OrdinalIgnoreCase))
                _problem = Database.GetProblemDetail(_problemId, _selectedLang) ?? _problem;

            EyebrowText.Text = $"PROBLEM · {_problem.Id}";
            TitleText.Text = _problem.Title;
            BuildMeta(_problem);
            BuildLanguagePicker();

            StatementHost.Children.Clear();
            MarkdownLite.RenderInto(StatementHost, _problem.StatementMd, System.IO.Path.Combine(AppContext.BaseDirectory, "wwwroot"));

            BuildFormats(_problem);
            var tests = Database.GetProblemTests(_problem.Id);
            BuildExamples(tests);
            BuildInfo(_problem, tests);
            BuildHints(_problem.Id, _selectedLang);
            BuildSource(_problem);
            BuildProgress(_problem.Progress);

            OpenLabButton.Content = _problem.Progress == "solved" ? "再做一次 →" : "在实验室做题 →";
            SmokeOk = !string.IsNullOrWhiteSpace(_problem.StatementMd) && tests.Count >= 5 && _hints.Count == 4
                      && _languages.Count > 0;
            SmokeSummary =
                $"id={_problem.Id} 语言={string.Join("/", _languages)} 当前={_selectedLang} 题面={_problem.StatementMd.Length}字 " +
                $"用例={tests.Count} 边界={tests.Count(t => t.IsEdge)} 提示={_hints.Count} 进度={_problem.Progress}";
            Logging.Write("run.log", $"ProblemPage 加载完成: {SmokeSummary}");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            Logging.Write("run.log", $"ProblemPage 加载失败: {ex}");
        }
    }

    /// <summary>v0.11：语言切换条。切换后起手代码、提示、判题运行时都跟着换，题面不变。</summary>
    private void BuildLanguagePicker()
    {
        LanguageHost.Children.Clear();
        foreach (var lang in _languages)
        {
            var selected = string.Equals(lang, _selectedLang, StringComparison.OrdinalIgnoreCase);
            var label = lang switch
            {
                "python" => "Python",
                "javascript" => "JavaScript",
                _ => "C",
            };
            var button = new Button
            {
                Content = label,
                Style = (Style)Application.Current.Resources["GhostButtonStyle"],
                Height = 26,
                Padding = new Thickness(10, 0, 10, 0),
                Tag = lang,
                Background = selected ? R("Surface2Brush") : new SolidColorBrush(Colors.Transparent),
            };
            button.Foreground = R(selected ? "TextStrongBrush" : "MutedBrush");
            AutomationProperties.SetAutomationId(button, $"problem-lang-{lang}");
            button.Click += (_, _) => SwitchLanguage(lang);
            LanguageHost.Children.Add(button);
        }

        if (_languages.Count == 1)
        {
            LanguageHost.Children.Add(new TextBlock
            {
                Text = "本题只提供这一种语言",
                FontSize = 11,
                Foreground = R("FaintBrush"),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
    }

    private void SwitchLanguage(string lang)
    {
        if (string.Equals(lang, _selectedLang, StringComparison.OrdinalIgnoreCase)) return;        _selectedLang = lang;
        _problem = Database.GetProblemDetail(_problemId, lang) ?? _problem;
        if (_problem is null) return;

        BuildMeta(_problem);
        BuildLanguagePicker();
        BuildHints(_problemId, _selectedLang);
        OpenLabButton.Content = _problem.Progress == "solved" ? "再做一次 →" : "在实验室做题 →";
        Logging.Write("run.log", $"ProblemPage 切换语言: problem={_problemId} lang={lang}");
    }

    /// <summary>冒烟用：切到目标语言并刷新提示，返回是否成功。</summary>
    public bool SwitchLanguageForSmoke(string lang)
    {
        SwitchLanguage(lang);
        return string.Equals(_selectedLang, lang, StringComparison.OrdinalIgnoreCase)
               && _hints.Count == 4;
    }

    private void BuildMeta(Database.ProblemDetail problem)
    {
        MetaHost.Children.Clear();
        MetaHost.Children.Add(Chip(DifficultyLabel(problem.Difficulty), "AccentTextBrush", "AccentBrush"));
        foreach (var topic in Topics(problem.TopicsJson)) MetaHost.Children.Add(Chip(topic, "MutedBrush", "LineStrongBrush"));
        var isAlgorithm = problem.Kind == SeedProblems.KindAlgorithm;
        MetaHost.Children.Add(Chip(isAlgorithm ? "算法题" : "解法题",
            isAlgorithm ? "AccentTextBrush" : "OkBrush",
            isAlgorithm ? "AccentBrush" : "OkBrush"));
        MetaHost.Children.Add(Chip(problem.SourceType == "original" ? "原创" : "改编", "MutedBrush", "LineStrongBrush"));
    }

    private UIElement Chip(string text, string foreground, string border)
    {
        return new Border
        {
            BorderBrush = R(border),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(2),
            Padding = new Thickness(7, 2, 7, 2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = 11,
                FontFamily = Mono,
                Foreground = R(foreground),
            },
        };
    }

    private void BuildFormats(Database.ProblemDetail problem)
    {
        FormatHost.Children.Clear();
        FormatHost.Children.Add(Section("输入格式"));
        FormatHost.Children.Add(Block(problem.InputFormat));
        FormatHost.Children.Add(Section("输出格式"));
        FormatHost.Children.Add(Block(problem.OutputFormat));
    }

    private void BuildExamples(List<Database.ProblemTestInfo> tests)
    {
        ExamplesHost.Children.Clear();
        if (tests.Count == 0) return;

        var first = tests[0];
        ExamplesHost.Children.Add(Section("样例 1"));
        ExamplesHost.Children.Add(Block(string.IsNullOrEmpty(first.Input) ? "（空行）" : first.Input, "输入"));
        ExamplesHost.Children.Add(Block(first.Expected, "输出"));

        var extra = tests.Count > 1
            ? $"判题另有 {tests.Count - 1} 个用例（含 {tests.Count(t => t.IsEdge)} 个边界用例），运行时全部执行。"
            : $"判题共 {tests.Count} 个用例，运行时全部执行。";
        ExamplesHost.Children.Add(Text(extra, 11, "FaintBrush", mono: true, wrap: true));
    }

    private void BuildInfo(Database.ProblemDetail problem, List<Database.ProblemTestInfo> tests)
    {
        InfoHost.Children.Clear();
        InfoHost.Children.Add(Text(
            $"判题用例 {tests.Count} 个 · 边界 {tests.Count(t => t.IsEdge)} 个 · 提示 4 级（逐级解锁）",
            11, "MutedBrush", mono: true, wrap: true));
    }

    /// <summary>PB-6（收窄）：4 级提示逐级解锁，不做 AI 动态提示；v0.11 按当前语言取提示。</summary>
    private void BuildHints(string problemId, string lang)
    {
        _hints = Database.GetProblemHints(problemId, lang);
        _revealedHints = 0;
        RevealedHintHost.Children.Clear();
        HintSection.Visibility = _hints.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        UpdateHintUi();
        Logging.Write("run.log", $"ProblemPage 提示: problem={problemId} lang={lang} 共{_hints.Count}级");
    }

    private void UpdateHintUi()
    {
        var remaining = _hints.Count - _revealedHints;
        if (remaining <= 0)
        {
            UnlockHintButton.Visibility = Visibility.Collapsed;
            HintDoneText.Visibility = Visibility.Visible;
            HintDoneText.Text = $"{_hints.Count} 级提示已全部解锁";
            return;
        }

        UnlockHintButton.Visibility = Visibility.Visible;
        HintDoneText.Visibility = Visibility.Collapsed;
        UnlockHintButton.Content = $"解锁第 {_revealedHints + 1} 级提示（还剩 {remaining} 级）";
    }

    /// <summary>解锁下一级提示；供按钮点击与冒烟验收调用。</summary>
    public void RevealNextHint()
    {
        if (_revealedHints >= _hints.Count) return;
        var hint = _hints[_revealedHints];
        _revealedHints++;

        var panel = new StackPanel { Spacing = 3 };
        panel.Children.Add(Text($"第 {hint.Level} 级提示", 10, "FaintBrush", mono: true));
        panel.Children.Add(Text(hint.Text, 13, "TextBrush", wrap: true));

        RevealedHintHost.Children.Add(new Border
        {
            Background = R("SurfaceBrush"),
            BorderBrush = R("LineBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(12, 8, 12, 8),
            Child = panel,
        });
        UpdateHintUi();
        Logging.Write("run.log", $"ProblemPage 提示解锁: problem={_problemId} {_revealedHints}/{_hints.Count}");
    }

    /// <summary>冒烟用：一次解锁全部提示并校验 4 级都渲染出来。</summary>
    public void RevealAllHints()
    {
        while (_revealedHints < _hints.Count) RevealNextHint();
    }

    private void UnlockHintButton_Click(object sender, RoutedEventArgs e) => RevealNextHint();

    private void BuildSource(Database.ProblemDetail problem)
    {
        OriginLinkOk = true;
        if (problem.SourceType == "adapted" && Uri.TryCreate(problem.OriginUrl, UriKind.Absolute, out var uri))
        {
            var panel = new StackPanel { Spacing = 4 };
            panel.Children.Add(new TextBlock
            {
                Text = "改编题，原题链接：",
                FontSize = 12,
                Foreground = R("MutedBrush"),
            });
            panel.Children.Add(new HyperlinkButton
            {
                Content = problem.OriginUrl,
                NavigateUri = uri,
                Padding = new Thickness(0),
                FontFamily = Mono,
                FontSize = 11,
                Foreground = R("AccentTextBrush"),
            });
            if (!string.IsNullOrWhiteSpace(problem.OriginNote))
                panel.Children.Add(Text(problem.OriginNote, 11, "MutedBrush", wrap: true));
            SourceBlock.Child = panel;
            return;
        }

        SourceText.Text = problem.SourceType == "original"
            ? "原创题：题面与用例均为自写，未复制任何原题文字。"
            : "改编题：原题链接待补。";
        if (problem.SourceType == "adapted") OriginLinkOk = false;
    }

    private void BuildProgress(string progress)
    {
        if (progress == "new")
        {
            ProgressBanner.Visibility = Visibility.Collapsed;
            return;
        }

        ProgressBanner.Visibility = Visibility.Visible;
        ProgressBanner.BorderBrush = R(progress == "solved" ? "OkBrush" : "WarnBrush");
        ProgressText.Text = progress == "solved"
            ? "已解决 · 判题通过，代码与提交记录已保存在本机。"
            : "尝试过 · 还没通过，最近一次结果可在题集里继续。";
    }

    private TextBlock Section(string caption)
    {
        var block = Text(caption, 11, "MutedBrush", mono: true);
        block.Margin = new Thickness(0, 8, 0, 0);
        return block;
    }

    private Border Block(string text, string? label = null)
    {
        var panel = new StackPanel { Spacing = 2 };
        if (label is not null)
        {
            panel.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 10,
                FontFamily = Mono,
                Foreground = R("FaintBrush"),
            });
        }
        panel.Children.Add(new TextBlock
        {
            Text = string.IsNullOrEmpty(text) ? "（空）" : text,
            FontSize = 12.5,
            FontFamily = Mono,
            Foreground = R("TextBrush"),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
        });

        return new Border
        {
            Background = R("SurfaceBrush"),
            BorderBrush = R("LineBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(12, 8, 12, 8),
            Child = panel,
        };
    }

    private static string DifficultyLabel(string difficulty) => difficulty switch
    {
        "easy" => "简单",
        "medium" => "中等",
        "hard" => "困难",
        _ => difficulty,
    };

    private static List<string> Topics(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                return doc.RootElement.EnumerateArray()
                    .Where(e => e.ValueKind == JsonValueKind.String)
                    .Select(e => e.GetString() ?? string.Empty)
                    .Where(s => s.Length > 0)
                    .ToList();
            }
        }
        catch { /* 非法 JSON 直接忽略 */ }
        return [];
    }

    private void ShowError(string message)
    {
        SmokeOk = false;
        SmokeSummary = $"加载失败: {message}";
        TitleText.Text = "题目加载失败";
        EyebrowText.Text = _problemId;
        StatementHost.Children.Clear();
        StatementHost.Children.Add(Text(message, 13, "MutedBrush", wrap: true));
        ExamplesHost.Children.Clear();
        FormatHost.Children.Clear();
        InfoHost.Children.Clear();
        ProgressBanner.Visibility = Visibility.Collapsed;
    }

    private void BackButton_Click(object sender, RoutedEventArgs e) => Frame?.Navigate(typeof(ProblemsPage));

    private void OpenLabButton_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_problemId))
            Frame?.Navigate(typeof(LabPage), new LabRequest(ProblemId: _problemId, Lang: _selectedLang));
    }
}
