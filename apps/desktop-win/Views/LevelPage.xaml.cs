using System.Text.Json;
using HongJiInn.Desktop.Data;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI;

namespace HongJiInn.Desktop.Views;

/// <summary>
/// 关卡阅读器（PT-6/PT-7）：正文、可运行示例、底部「参考 N 个来源」折叠区。
/// 打开即记 reading；点「运行」进入实验室，跑通示例并与期望输出一致后由实验室标 done。
/// </summary>
public sealed partial class LevelPage : Page
{
    public string SmokeSummary { get; private set; } = "(未加载)";

    public bool SmokeOk { get; private set; }

    /// <summary>冒烟用：正文渲染统计（图片/表格/提示框是否真的渲染）。</summary>
    public MarkdownStats Markdown { get; private set; } = new();

    private string _levelId = string.Empty;
    private string? _prevId;
    private string? _nextId;
    private string? _nextTitle;
    private bool _readingOnly;
    private string _chapterId = string.Empty;
    private string _leadMd = string.Empty;
    private List<Database.LevelQuizInfo> _quiz = [];
    private readonly List<RadioButton[]> _quizOptions = [];
    private readonly List<TextBlock> _quizWhyBlocks = [];
    private bool _quizPassed;
    private Button? _markButton;

    /// <summary>冒烟：阅读关自测题数量（0 = 非阅读关或没有自测）。</summary>
    public int QuizCount => _quiz.Count;

    /// <summary>冒烟：本关关键词数量。</summary>
    public int KeywordCount { get; private set; }

    /// <summary>冒烟：是否为阅读型关卡（没有可运行示例，靠「标记已读」完成）。</summary>
    public bool IsReadingOnly => _readingOnly;

    public LevelPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateContentWidth();
    }

    private void UpdateContentWidth()
    {
        if (ActualWidth > 0) ContentColumn.Width = Math.Min(1040, ActualWidth);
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
        _levelId = e.Parameter as string ?? string.Empty;
        LoadLevel();
    }

    private void LoadLevel()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_levelId))
            {
                ShowError("没有指定关卡 id");
                return;
            }

            var level = Database.GetLevelDetail(_levelId);
            if (level is null)
            {
                ShowError($"找不到关卡 {_levelId}（可能未发布）");
                return;
            }

            MetaText.Text = $"{level.ChapterTitle} · {level.Node.ToUpperInvariant()}";
            TitleText.Text = level.Title;
            var minutes = Math.Max(3, (int)Math.Ceiling(level.BodyMd.Length / 350.0));
            ArticleMeta.Text = $"正文 {level.BodyMd.Length} 字   /   预计 {minutes} 分钟";
            PlaceholderBanner.Visibility = level.IsPlaceholder ? Visibility.Visible : Visibility.Collapsed;

            _chapterId = level.ChapterId;
            _leadMd = level.LeadMd;
            ChapterGuideButton.Visibility = string.IsNullOrWhiteSpace(_chapterId)
                ? Visibility.Collapsed
                : Visibility.Visible;
            RenderLead();

            BodyHost.Children.Clear();
            Markdown = MarkdownLite.RenderInto(
                BodyHost, level.BodyMd, System.IO.Path.Combine(AppContext.BaseDirectory, "wwwroot"),
                annotateCode: true);

            var runnable = Runnable.Parse(level.RunnableJson);
            _readingOnly = string.IsNullOrWhiteSpace(runnable.Code);
            ReadingBanner.Visibility = _readingOnly ? Visibility.Visible : Visibility.Collapsed;
            CodeSampleBlock.Visibility = _readingOnly ? Visibility.Collapsed : Visibility.Visible;
            CodeLang.Text = runnable.Lang;
            CodeText.Text = runnable.Code;
            CodeGutter.Text = BuildGutter(runnable.Code);
            ExpectedText.Text = runnable.ExpectedOutput;
            ExpectedBlock.Visibility = _readingOnly || string.IsNullOrWhiteSpace(runnable.ExpectedOutput)
                ? Visibility.Collapsed
                : Visibility.Visible;

            RenderKeywords(level.BodyMd + "\n" + runnable.Code);
            BuildCodeExplain(runnable);
            BuildQuiz(level);

            var sources = Database.GetLevelSources(_levelId);
            ArticleMeta.Text += $"   /   来源 {sources.Count} 个";
            RenderSources(sources);

            Database.MarkLevelReading(_levelId);
            var progress = Database.GetLevelProgress(_levelId);

            var (prev, next) = Database.GetAdjacentLevelIds(_levelId);
            _prevId = prev;
            _nextId = next;
            _nextTitle = next is null ? null : Database.GetLevelDetail(next)?.Title;
            PrevButton.IsEnabled = prev is not null;
            NextButton.IsEnabled = next is not null;

            BuildCompletion(progress);
            BuildAside(level, sources.Count, progress, runnable);

            SmokeOk = level.BodyMd.Trim().Length > 0;
            SmokeSummary = $"id={_levelId} 正文={level.BodyMd.Length}字 代码={runnable.Code.Length}字 来源={sources.Count} " +
                           $"mode={(_readingOnly ? "reading" : "runnable")} " +
                           $"块={Markdown.Blocks} 图={Markdown.Images} 表={Markdown.Tables} 框={Markdown.Callouts} " +
                           $"关键词={KeywordCount} 自测={_quiz.Count} 进度={progress}";
            Logging.Write("run.log", $"LevelPage 加载完成: {SmokeSummary}");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            Logging.Write("run.log", $"LevelPage 加载失败: {ex}");
        }
    }

    /// <summary>v0.11：阅读型关卡开头的导读（Markdown），和知识库的纯原文区分开。</summary>
    private void RenderLead()
    {
        LeadHost.Children.Clear();
        if (string.IsNullOrWhiteSpace(_leadMd))
        {
            LeadHost.Visibility = Visibility.Collapsed;
            return;
        }

        LeadHost.Visibility = Visibility.Visible;
        LeadHost.Children.Add(SectionCaption("本关导读 · 先看这里"));
        MarkdownLite.RenderInto(LeadHost, _leadMd,
            System.IO.Path.Combine(AppContext.BaseDirectory, "wwwroot"));
    }

    /// <summary>v0.11：本关关键词。只列正文/示例代码里真的出现过的词，按出现次数排序。</summary>
    private void RenderKeywords(string text)
    {
        KeywordHost.Children.Clear();
        var guide = SeedChapterGuides.Find(_chapterId);
        var preferred = guide?.Keywords.Select(k => k.Term).ToList();
        var hits = KeywordGlossary.Detect(text, CategoryOf(_chapterId), 6, preferred);
        KeywordCount = hits.Count;
        if (hits.Count == 0)
        {
            KeywordHost.Visibility = Visibility.Collapsed;
            return;
        }

        KeywordHost.Visibility = Visibility.Visible;
        KeywordHost.Children.Add(SectionCaption("本关关键词 · 读之前先懂这几个词"));
        var intro = new TextBlock
        {
            Text = "每个词一句话；正文里遇到再回来看也来得及。点开代码块下的「逐行说明」还能按行看。",
            FontSize = 12,
            Foreground = R("MutedBrush"),
            TextWrapping = TextWrapping.Wrap,
        };
        KeywordHost.Children.Add(intro);

        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var i = 0; i < hits.Count; i++)
        {
            var (term, count) = hits[i];
            var card = new Border
            {
                Background = R("SurfaceBrush"),
                BorderBrush = R("LineBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(12, 8, 12, 8),
                Child = new StackPanel
                {
                    Spacing = 3,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = $"{term.Term}  ·  出现 {count} 次",
                            FontFamily = Mono,
                            FontSize = 11,
                            Foreground = R("AccentTextBrush"),
                        },
                        new TextBlock
                        {
                            Text = term.Meaning,
                            FontSize = 12,
                            Foreground = R("TextBrush"),
                            TextWrapping = TextWrapping.Wrap,
                            LineHeight = 20,
                        },
                    },
                },
            };
            Grid.SetRow(card, i / 2);
            Grid.SetColumn(card, i % 2);
            grid.Children.Add(card);
        }
        KeywordHost.Children.Add(grid);
    }

    /// <summary>v0.11：可运行示例的逐行说明（默认折叠）。</summary>
    private void BuildCodeExplain(Runnable runnable)
    {
        CodeExplainHost.Children.Clear();
        if (string.IsNullOrWhiteSpace(runnable.Code)) return;

        var notes = CodeExplainer.Explain(runnable.Code, runnable.Lang);
        if (notes.Count == 0) return;

        var panel = new StackPanel { Spacing = 10, Padding = new Thickness(0, 4, 0, 4) };
        foreach (var note in notes)
        {
            var row = new StackPanel { Spacing = 2 };
            var head = new TextBlock
            {
                FontFamily = Mono,
                FontSize = 11.5,
                Foreground = R("FaintBrush"),
                TextWrapping = TextWrapping.Wrap,
            };
            head.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = $"第 {note.Line} 行  " });
            head.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = note.Code, Foreground = R("MutedBrush") });
            row.Children.Add(head);
            row.Children.Add(new TextBlock
            {
                Text = note.Note,
                FontSize = 12.5,
                Foreground = R("TextBrush"),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 21,
            });
            panel.Children.Add(row);
        }

        CodeExplainHost.Children.Add(new Expander
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            IsExpanded = false,
            Header = new TextBlock
            {
                Text = $"逐行看懂这段代码（{notes.Count} 行）",
                FontSize = 12,
                Foreground = R("MutedBrush"),
            },
            Content = panel,
        });
    }

    /// <summary>v0.11：阅读关自测；答对 2/3 才允许标记完成。</summary>
    private void BuildQuiz(Database.LevelDetail level)
    {
        QuizBlock.Visibility = Visibility.Collapsed;
        QuizQuestionsHost.Children.Clear();
        _quizOptions.Clear();
        _quizWhyBlocks.Clear();
        _quiz = _readingOnly ? Database.GetLevelQuiz(level.Id) : [];
        if (_quiz.Count == 0)
        {
            _quizPassed = false;
            return;
        }

        var (score, passed) = Database.GetLevelQuizState(level.Id);
        _quizPassed = passed;
        QuizBlock.Visibility = Visibility.Visible;
        QuizStateText.Text = score < 0 ? "还没测过" : $"上次 {score}/{_quiz.Count}{(passed ? " · 已通过" : " · 未通过")}";

        for (var i = 0; i < _quiz.Count; i++)
        {
            var quiz = _quiz[i];
            var panel = new StackPanel { Spacing = 8 };

            panel.Children.Add(new TextBlock
            {
                Text = $"{i + 1}. {quiz.Question}",
                FontSize = 13.5,
                Foreground = R("TextStrongBrush"),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 22,
            });

            var options = new RadioButton[quiz.Options.Count];
            for (var o = 0; o < quiz.Options.Count; o++)
            {
                var radio = new RadioButton
                {
                    GroupName = $"quiz-{level.Id}-{i}",
                    Content = new TextBlock
                    {
                        Text = quiz.Options[o],
                        FontSize = 12.5,
                        Foreground = R("TextBrush"),
                        TextWrapping = TextWrapping.Wrap,
                        LineHeight = 20,
                    },
                    Margin = new Thickness(0, -2, 0, -2),
                };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(
                    radio, $"quiz-{i}-{o}");
                options[o] = radio;
                panel.Children.Add(radio);
            }
            _quizOptions.Add(options);

            var why = new TextBlock
            {
                Text = string.Empty,
                FontSize = 12,
                Foreground = R("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed,
                LineHeight = 20,
            };
            _quizWhyBlocks.Add(why);
            panel.Children.Add(why);

            QuizQuestionsHost.Children.Add(new Border
            {
                BorderBrush = R("LineBrush"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 0, 0, 12),
                Child = panel,
            });
        }

        QuizResultText.Text = passed
            ? "已通过：可以点下方「标记已读」完成；也可以改答案重做。"
            : "提交后才能看到解释；答对 2 道以上解锁「标记已读」。";
    }

    private void SubmitQuizButton_Click(object sender, RoutedEventArgs e) => SubmitQuiz();

    /// <summary>供冒烟调用：按给定答案提交（答案取每题正确选项）。</summary>
    public void SubmitCorrectQuizForSmoke()
    {
        for (var i = 0; i < _quizOptions.Count && i < _quiz.Count; i++)
        {
            var answer = _quiz[i].Answer;
            if (answer >= 0 && answer < _quizOptions[i].Length)
                _quizOptions[i][answer].IsChecked = true;
        }
        SubmitQuiz();
    }

    private void SubmitQuiz()
    {
        if (_quiz.Count == 0 || _quizOptions.Count != _quiz.Count) return;

        var unanswered = 0;
        var score = 0;
        for (var i = 0; i < _quiz.Count; i++)
        {
            var selected = Array.FindIndex(_quizOptions[i], r => r.IsChecked == true);
            if (selected < 0) { unanswered++; continue; }
            var correct = selected == _quiz[i].Answer;
            if (correct) score++;

            var why = _quizWhyBlocks[i];
            why.Visibility = Visibility.Visible;
            why.Text = (correct ? "✓ 答对了。" : $"✗ 正确答案是第 {_quiz[i].Answer + 1} 项。")
                       + " " + _quiz[i].Why;
            why.Foreground = correct ? R("OkBrush") : R("WarnBrush");
        }

        if (unanswered > 0)
        {
            QuizResultText.Text = $"还有 {unanswered} 题没选，先选完再提交。";
            QuizResultText.Foreground = R("WarnBrush");
            return;
        }

        var passed = score * 3 >= _quiz.Count * 2;
        Database.MarkLevelQuiz(_levelId, score, _quiz.Count);
        _quizPassed = passed;
        QuizStateText.Text = $"本次 {score}/{_quiz.Count}{(passed ? " · 通过" : " · 未通过")}";
        QuizResultText.Text = passed
            ? $"答对 {score}/{_quiz.Count}，通过。「标记已读」已解锁。"
            : $"答对 {score}/{_quiz.Count}，还差一点：把错题的解释看一遍，再读对应小节后重做。";
        QuizResultText.Foreground = passed ? R("OkBrush") : R("WarnBrush");

        var progress = Database.GetLevelProgress(_levelId);
        BuildCompletion(progress);
        Logging.Write("run.log", $"阅读自测: level={_levelId} score={score}/{_quiz.Count} passed={passed}");
    }

    private static string? CategoryOf(string chapterId) => chapterId switch
    {
        "c" => "c",
        "py" => "python",
        "js" => "javascript",
        "v9.html" => "html",
        "v9.nodejs" => "nodejs",
        "v9.react" => "react",
        "v9.vue" => "vue",
        "v9.nextjs" => "nextjs",
        "v9.fastapi" => "fastapi",
        "v9.docker" => "docker",
        "v9.linux" => "linux",
        "v9.flutter" => "flutter",
        "v9.cpp" => "cpp",
        "v9.spider" => "spider",
        "v9.algo" => "algo",
        "v9.algo-c" => "algo-c",
        _ => null,
    };

    private TextBlock SectionCaption(string text)
    {
        var block = Text(text, 11, "MutedBrush", mono: true);
        block.CharacterSpacing = 80;
        return block;
    }

    private static string BuildGutter(string code)
    {
        var count = Math.Max(1, code.TrimEnd().Split('\n').Length);
        return string.Join("\n", Enumerable.Range(1, count));
    }

    private static string ProgressLabel(string progress) => progress switch
    {
        "done" => "已完成",
        "reading" => "进行中 · 已读正文",
        _ => "未开始",
    };

    private void BuildCompletion(string progress)
    {
        CompletionHost.Children.Clear();
        var done = progress == "done";
        if (_readingOnly)
        {
            var quizOk = _quiz.Count == 0 || _quizPassed;
            CompletionHost.Children.Add(Step("读正文", true));
            CompletionHost.Children.Add(Step("自测", quizOk));
            CompletionHost.Children.Add(Step("标记已读", done));

            if (!done)
            {
                var mark = new Button
                {
                    Content = quizOk ? "标记已读" : "先完成自测",
                    Style = (Style)Application.Current.Resources["PrimaryButtonStyle"],
                    Height = 28,
                    Padding = new Thickness(12, 0, 12, 0),
                    Margin = new Thickness(8, 0, 0, 0),
                    IsEnabled = quizOk,
                };
                mark.Click += MarkReadingDone_Click;
                _markButton = mark;
                CompletionHost.Children.Add(mark);
                CompletionHost.Children.Add(new TextBlock
                {
                    Text = quizOk
                        ? "自测已通过，可以标记完成"
                        : "读完正文后做上方 3 道自测，答对 2 道以上才能标记完成",
                    FontSize = 12,
                    Foreground = R("MutedBrush"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 360,
                });
            }
            else
            {
                CompletionHost.Children.Add(new TextBlock
                {
                    Text = "本关已完成（阅读型）",
                    FontSize = 12,
                    Foreground = R("MutedBrush"),
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }
            return;
        }

        CompletionHost.Children.Add(Step("读正文", true));
        CompletionHost.Children.Add(Step("跑示例", done));
        CompletionHost.Children.Add(Step("完成", done));

        CompletionHost.Children.Add(new TextBlock
        {
            Text = done ? "本关已完成" : "读完正文 + 跑通示例后完成",
            FontSize = 12,
            Foreground = R("MutedBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
    }

    private void MarkReadingDone_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_readingOnly && _quiz.Count > 0 && !_quizPassed)
            {
                QuizResultText.Text = "先完成上面的自测（答对 2 道以上）再标记已读。";
                QuizResultText.Foreground = R("WarnBrush");
                return;
            }

            var newly = Database.MarkLevelDone(_levelId);
            var progress = Database.GetLevelProgress(_levelId);
            BuildCompletion(progress);
            Logging.Write("run.log", $"阅读关标记完成: id={_levelId} newly={newly} progress={progress}");
            if (sender is Button button) button.IsEnabled = false;
        }
        catch (Exception ex)
        {
            Logging.Write("run.log", $"阅读关标记完成失败: {_levelId} {ex.Message}");
        }
    }

    private void ChapterGuideButton_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_chapterId)) Frame?.Navigate(typeof(ChapterPage), _chapterId);
    }

    private UIElement Step(string label, bool done)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(new FontIcon
        {
            Glyph = done ? "\uE73E" : "\uE739",
            FontSize = 12,
            Foreground = done ? R("OkBrush") : R("FaintBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        panel.Children.Add(Text(label, 12, done ? "TextBrush" : "MutedBrush"));
        return panel;
    }

    private void RenderSources(List<Database.LevelSourceInfo> sources)
    {
        SourcesHeader.Text = $"参考 {sources.Count} 个来源";
        SourcesHost.Children.Clear();

        if (sources.Count == 0)
        {
            SourcesHost.Children.Add(Text(
                "本关还没有录入来源。正式内容在 W7–W8 终审时会补齐至少 2 条（讲法参考 + 事实核对），现在显示 0 是正常的。",
                12, "MutedBrush", wrap: true));
            return;
        }

        foreach (var source in sources)
        {
            var panel = new StackPanel { Spacing = 4, Padding = new Thickness(0, 12, 0, 12) };

            var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            titleRow.Children.Add(Text(source.Title, 12, "TextBrush", wrap: true));
            titleRow.Children.Add(new Border
            {
                BorderBrush = R("LineBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(4, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = source.UsedFor,
                    FontSize = 10,
                    FontFamily = Mono,
                    Foreground = R("MutedBrush"),
                },
            });
            panel.Children.Add(titleRow);

            if (Uri.TryCreate(source.Url, UriKind.Absolute, out var uri))
            {
                var link = new HyperlinkButton
                {
                    Content = source.Url,
                    NavigateUri = uri,
                    Padding = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    FontFamily = Mono,
                    FontSize = 11,
                    Foreground = R("AccentTextBrush"),
                };
                panel.Children.Add(link);
            }
            else
            {
                panel.Children.Add(Text(source.Url, 11, "MutedBrush", mono: true, wrap: true));
            }

            SourcesHost.Children.Add(new Border
            {
                BorderBrush = R("LineBrush"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = panel,
            });
        }
    }

    private void BuildAside(Database.LevelDetail level, int sourceCount, string progress, Runnable runnable)
    {
        AsideHost.Children.Clear();

        var cap = Text("本关进度", 11, "MutedBrush", mono: true);
        cap.CharacterSpacing = 120;
        AsideHost.Children.Add(cap);

        var status = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 12, 0, 8) };
        status.Children.Add(new Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = progress == "done" ? R("OkBrush") : progress == "reading" ? R("AccentBrush") : R("FaintBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        status.Children.Add(Text(ProgressLabel(progress), 12, "TextBrush"));
        AsideHost.Children.Add(status);

        AddKv("预计用时", "8 min");
        AddKv("正文字数", level.BodyMd.Length.ToString());
        AddKv("示例", string.IsNullOrWhiteSpace(runnable.Code) ? "—" : "1 个");
        AddKv("来源", $"{sourceCount} 条");

        var next = new StackPanel { Spacing = 6, Margin = new Thickness(0, 20, 0, 0) };
        var nextCap = Text("下一关", 11, "MutedBrush", mono: true);
        nextCap.CharacterSpacing = 80;
        next.Children.Add(nextCap);

        if (_nextId is not null)
        {
            var link = new Button
            {
                Content = _nextTitle ?? _nextId,
                Style = (Style)Application.Current.Resources["QuietButtonStyle"],
                Padding = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Left,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Tag = _nextId,
            };
            link.Click += (_, _) => Frame?.Navigate(typeof(LevelPage), link.Tag as string);
            next.Children.Add(link);
        }
        else
        {
            next.Children.Add(Text("已经是最后一关", 12, "MutedBrush"));
        }
        AsideHost.Children.Add(next);
    }

    private void AddKv(string key, string value)
    {
        var row = new Grid { Padding = new Thickness(0, 9, 0, 9) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var keyText = Text(key, 12, "MutedBrush");
        Grid.SetColumn(keyText, 0);
        row.Children.Add(keyText);

        var valueText = Text(value, 11, "TextBrush", mono: true);
        valueText.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(valueText, 1);
        row.Children.Add(valueText);

        AsideHost.Children.Add(new Border
        {
            BorderBrush = R("LineBrush"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = row,
        });
    }

    private void ShowError(string message)
    {
        SmokeOk = false;
        SmokeSummary = $"加载失败: {message}";

        TitleText.Text = "关卡加载失败";
        MetaText.Text = _levelId;
        ArticleMeta.Text = string.Empty;
        PlaceholderBanner.Visibility = Visibility.Collapsed;

        BodyHost.Children.Clear();
        BodyHost.Children.Add(Text(message, 13, "MutedBrush", wrap: true));

        SourcesHeader.Text = "参考 0 个来源";
        SourcesHost.Children.Clear();
        CompletionHost.Children.Clear();
        AsideHost.Children.Clear();
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (Frame is not null && Frame.CanGoBack) Frame.GoBack();
        else Frame?.Navigate(typeof(LearnPage));
    }

    private void PrevButton_Click(object sender, RoutedEventArgs e)
    {
        if (_prevId is not null) Frame?.Navigate(typeof(LevelPage), _prevId);
    }

    private void NextButton_Click(object sender, RoutedEventArgs e)
    {
        if (_nextId is not null) Frame?.Navigate(typeof(LevelPage), _nextId);
    }

    private void RunButton_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_levelId)) Frame?.Navigate(typeof(LabPage), _levelId);
    }

    private async void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var package = new DataPackage();
            package.SetText(CodeText.Text);
            Clipboard.SetContent(package);
            CopyButton.Content = new TextBlock { Text = "已复制", FontSize = 11, Foreground = R("OkBrush") };
            await Task.Delay(1200);
            CopyButton.Content = new FontIcon { Glyph = "\uE8C8", FontSize = 14, Foreground = R("MutedBrush") };
        }
        catch (Exception ex)
        {
            Logging.Write("run.log", $"LevelPage 复制失败: {ex.Message}");
        }
    }

    /// <summary>level.runnable_json 的形状：{lang, code, expected_output}（契约见 level.schema.json）。</summary>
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

                var lang = Get("lang").Trim().ToUpperInvariant();
                return new Runnable(lang.Length == 0 ? "C" : lang, Get("code"), Get("expected_output"));
            }
            catch
            {
                return new Runnable("C", json.Trim(), string.Empty);
            }
        }
    }
}
