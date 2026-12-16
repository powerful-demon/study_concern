using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Text;
using HongJiInn.Desktop.Knowledge;

namespace HongJiInn.Desktop.Views;

/// <summary>
/// 知识库：左侧书目/章节两级折叠，右侧章节正文；正文按 H2 拆成可折叠小节。
/// 内容来自 wwwroot/kb（由 .dsh/kb-build/build_kb.py 从 fstudy 手册生成）。
/// </summary>
public sealed partial class KnowledgePage : Page
{
    private sealed class KbSection
    {
        public string Title = "";
        public string Body = "";
    }

    private sealed class SectionSlot
    {
        public Expander Expander = null!;
        public StackPanel Content = null!;
        public string Markdown = "";
        public bool Rendered;
    }

    private readonly Dictionary<string, Button> _chapterButtons = new();
    private readonly Dictionary<string, Expander> _bookExpanders = new();
    private readonly List<SectionSlot> _sectionSlots = new();
    private KbIndex? _index;
    private KbBook? _currentBook;
    private KbChapter? _currentChapter;
    private int _renderedBlocks;
    private bool _initialized;

    public bool SmokeOk { get; private set; }
    public string SmokeSummary { get; private set; } = "";

    public KnowledgePage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        SizeChanged += (_, _) => UpdateContentWidth();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_initialized) return;
        _initialized = true;
        Initialize();
    }

    private void Initialize()
    {
        try
        {
            _index = KnowledgeStore.Load();
            var chapters = _index.Books.Sum(b => b.Chapters.Count);
            KbEyebrow.Text = $"KNOWLEDGE BASE · {_index.Books.Count} BOOKS";
            KbSummary.Text = $"{_index.Books.Count} 本手册 · {chapters} 章 · 全部离线可读。点书名展开章节，点小节标题折叠/展开。";
            BuildBooks();
            if (_index.Books.Count > 0 && _index.Books[0].Chapters.Count > 0)
            {
                LoadChapter(_index.Books[0], _index.Books[0].Chapters[0]);
            }
            Logging.Write("run.log", $"知识库加载完成: books={_index.Books.Count} chapters={chapters}");
        }
        catch (Exception ex)
        {
            SmokeOk = false;
            KbSummary.Text = "知识库加载失败：" + ex.Message;
            DetailHost.Children.Clear();
            DetailHost.Children.Add(Paragraph("知识库加载失败：" + ex.Message, 14, "DangerBrush"));
            Logging.Write("run.log", $"知识库加载失败: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private void BuildBooks()
    {
        if (_index is null) return;
        BooksHost.Children.Clear();
        BooksHost.Children.Add(HeaderLabel("书架", 0, 14));
        string? lastCategory = null;
        var first = true;
        foreach (var book in _index.Books)
        {
            if (book.CategoryTitle != lastCategory)
            {
                lastCategory = book.CategoryTitle;
                BooksHost.Children.Add(HeaderLabel(book.CategoryTitle, 10, string.Equals(book.Category, "app", StringComparison.Ordinal) ? 10 : 14));
            }

            var expander = new Expander
            {
                IsExpanded = first,
                Tag = book.Id,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            expander.Header = BookHeader(book);
            expander.Content = BookChapters(book);
            BooksHost.Children.Add(expander);
            _bookExpanders[book.Id] = expander;
            first = false;
        }
    }

    private UIElement BookHeader(KbBook book)
    {
        var grid = new Grid { Padding = new Thickness(2, 6, 6, 6) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var mark = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(5),
            Background = R("Surface2Brush"),
            Child = new TextBlock
            {
                Text = book.Mark,
                FontFamily = (FontFamily)Application.Current.Resources["MonoFont"],
                FontSize = 12,
                Foreground = R("AccentTextBrush"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        grid.Children.Add(mark);

        var titles = new StackPanel { Spacing = 2, Margin = new Thickness(10, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(new TextBlock
        {
            Text = book.Title,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = R("TextStrongBrush"),
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        titles.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(book.Version) ? book.Subtitle : book.Version + " · " + book.Subtitle,
            FontSize = 10.5,
            Foreground = R("MutedBrush"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        });
        Grid.SetColumn(titles, 1);
        grid.Children.Add(titles);

        var count = new TextBlock
        {
            Text = book.Chapters.Count + " 章",
            FontFamily = (FontFamily)Application.Current.Resources["MonoFont"],
            FontSize = 10.5,
            Foreground = R("MutedBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(count, 2);
        grid.Children.Add(count);
        return grid;
    }

    private UIElement BookChapters(KbBook book)
    {
        var host = new StackPanel { Spacing = 1, Padding = new Thickness(8, 2, 2, 8) };
        var inserted = new HashSet<string>();
        foreach (var group in book.Groups)
        {
            host.Children.Add(HeaderLabel(group.Name, 10, 6));
            foreach (var id in group.Ids)
            {
                var chapter = book.Chapters.FirstOrDefault(c => c.Id == id);
                if (chapter is null) continue;
                host.Children.Add(ChapterButton(book, chapter));
                inserted.Add(chapter.Id);
            }
        }
        foreach (var chapter in book.Chapters.Where(c => !inserted.Contains(c.Id)))
        {
            host.Children.Add(ChapterButton(book, chapter));
        }
        return host;
    }

    private Button ChapterButton(KbBook book, KbChapter chapter)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var number = new TextBlock
        {
            Text = chapter.Id,
            FontFamily = (FontFamily)Application.Current.Resources["MonoFont"],
            FontSize = 10.5,
            Foreground = R("FaintBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        grid.Children.Add(number);
        var title = new TextBlock
        {
            Text = chapter.Title,
            FontSize = 12.5,
            Foreground = R("TextBrush"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(title, 1);
        grid.Children.Add(title);

        var button = new Button
        {
            Content = grid,
            Style = (Style)Application.Current.Resources["LevelRowButtonStyle"],
            Height = 34,
            Padding = new Thickness(8, 0, 8, 0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Tag = book.Id + "|" + chapter.Id,
        };
        AutomationProperties.SetName(button, $"{book.Title} 第 {chapter.Id} 章 {chapter.Title}");
        button.Click += (_, _) => LoadChapter(book, chapter);
        _chapterButtons[book.Id + "|" + chapter.Id] = button;
        return button;
    }

    private void LoadChapter(KbBook book, KbChapter chapter)
    {
        try
        {
            var markdown = KnowledgeStore.ReadChapter(book, chapter);
            _currentBook = book;
            _currentChapter = chapter;
            _sectionSlots.Clear();
            _renderedBlocks = 0;
            SelectChapterButton(book, chapter);

            BreadcrumbText.Text = $"{book.CategoryTitle} / {book.Title} / 第 {chapter.Id} 章";
            DetailHost.Children.Clear();
            DetailHost.Children.Add(ChapterHeader(book, chapter, markdown.Length));

            var (intro, sections) = SplitSections(markdown);
            if (!string.IsNullOrWhiteSpace(intro))
            {
                var introHost = new StackPanel { Spacing = 8 };
                MarkdownLite.RenderInto(introHost, intro, Path.Combine(AppContext.BaseDirectory, "wwwroot"));
                DetailHost.Children.Add(introHost);
            }

            if (sections.Count == 0)
            {
                DetailHost.Children.Add(new TextBlock
                {
                    Text = "（本章没有可分节的小标题）",
                    FontSize = 12,
                    Foreground = R("MutedBrush"),
                });
            }

            for (var i = 0; i < sections.Count; i++)
            {
                var section = sections[i];
                var content = new StackPanel { Spacing = 6, Padding = new Thickness(0, 2, 0, 8) };
                var header = SectionHeader(i + 1, section.Title);
                var expander = new Expander
                {
                        Header = header,
                    Content = content,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                };
                var slot = new SectionSlot
                {
                    Expander = expander,
                    Content = content,
                    Markdown = section.Body,
                };
                expander.Expanding += (_, _) => EnsureRendered(slot);
                _sectionSlots.Add(slot);
                DetailHost.Children.Add(expander);

                if (i == 0)
                {
                    expander.IsExpanded = true;
                    EnsureRendered(slot);
                }
            }

            ExpandAllButton.IsEnabled = _sectionSlots.Count > 0;
            CollapseAllButton.IsEnabled = _sectionSlots.Count > 0;
            UpdateContentWidth();
            BreadcrumbText.Text = $"{book.CategoryTitle} / {book.Title} / 第 {chapter.Id} 章";
            Logging.Write("run.log",
                $"知识库章节: book={book.Id} chapter={chapter.Id} 正文={markdown.Length}字 小节={sections.Count}");
            DispatcherQueue.TryEnqueue(() => DetailScroll.ChangeView(null, 0, null, true));
        }
        catch (Exception ex)
        {
            Logging.Write("run.log", $"知识库章节失败: {book.Id}/{chapter.Id} {ex.GetType().Name}: {ex.Message}");
            DetailHost.Children.Clear();
            DetailHost.Children.Add(Paragraph("章节加载失败：" + ex.Message, 14, "DangerBrush"));
        }
    }

    private UIElement ChapterHeader(KbBook book, KbChapter chapter, int charCount)
    {
        var panel = new StackPanel { Spacing = 9, Margin = new Thickness(0, 4, 0, 10) };
        panel.Children.Add(new TextBlock
        {
            Text = $"{book.CategoryTitle.ToUpperInvariant()} · {book.Title} · 第 {chapter.Id} 章",
            Style = (Style)Application.Current.Resources["EyebrowTextStyle"],
        });
        panel.Children.Add(new TextBlock
        {
            Text = chapter.Title,
            FontSize = 28,
            FontWeight = FontWeights.Bold,
            Foreground = R("TextStrongBrush"),
            TextWrapping = TextWrapping.Wrap,
        });
        if (!string.IsNullOrWhiteSpace(chapter.Desc))
        {
            panel.Children.Add(new TextBlock
            {
                Text = chapter.Desc,
                FontSize = 14,
                LineHeight = 23,
                Foreground = R("TextBrush"),
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 780,
                HorizontalAlignment = HorizontalAlignment.Left,
            });
        }

        var meta = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (!string.IsNullOrWhiteSpace(chapter.Level)) meta.Children.Add(Chip(chapter.Level));
        if (chapter.Minutes > 0) meta.Children.Add(Chip(chapter.Minutes + " 分钟"));
        meta.Children.Add(Chip($"{charCount:N0} 字"));
        meta.Children.Add(Chip($"{chapter.Tags.Count} 个标签"));
        panel.Children.Add(meta);
        panel.Children.Add(new Border
        {
            Height = 1,
            Background = R("LineBrush"),
            Margin = new Thickness(0, 8, 0, 0),
        });
        return panel;
    }

    private UIElement SectionHeader(int number, string title)
    {
        var grid = new Grid { Padding = new Thickness(2, 4, 2, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var numberBlock = new TextBlock
        {
            Text = number.ToString("00"),
            FontFamily = (FontFamily)Application.Current.Resources["MonoFont"],
            FontSize = 10.5,
            Foreground = R("AccentTextBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        grid.Children.Add(numberBlock);
        var titleBlock = new TextBlock
        {
            Text = title,
            FontSize = 16.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = R("TextStrongBrush"),
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(titleBlock, 1);
        grid.Children.Add(titleBlock);
        return grid;
    }

    private void EnsureRendered(SectionSlot slot)
    {
        if (slot.Rendered) return;
        slot.Rendered = true;
        var stats = MarkdownLite.RenderInto(slot.Content, slot.Markdown, Path.Combine(AppContext.BaseDirectory, "wwwroot"));
        _renderedBlocks += stats.Blocks;
    }

    private void ExpandAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var slot in _sectionSlots)
        {
            slot.Expander.IsExpanded = true;
            EnsureRendered(slot);
        }
    }

    private void CollapseAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var slot in _sectionSlots)
        {
            slot.Expander.IsExpanded = false;
        }
    }

    private void SelectChapterButton(KbBook book, KbChapter chapter)
    {
        foreach (var button in _chapterButtons.Values)
        {
            button.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        }
        var key = book.Id + "|" + chapter.Id;
        if (_chapterButtons.TryGetValue(key, out var selected))
        {
            selected.Background = R("AccentSoftBrush");
        }
    }

    private void UpdateContentWidth()
    {
        var width = Math.Max(420, Math.Min(920, ActualWidth - 360 - 96));
        DetailHost.Width = width;
    }

    private static TextBlock HeaderLabel(string text, double top, double bottom) => new()
    {
        Text = text,
        Style = (Style)Application.Current.Resources["EyebrowTextStyle"],
        Margin = new Thickness(8, top, 0, bottom),
    };

    private static TextBlock Paragraph(string text, double size, string brush) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = R(brush),
        TextWrapping = TextWrapping.Wrap,
        MaxWidth = 760,
    };

    private UIElement Chip(string text)
    {
        return new Border
        {
            Background = R("Surface2Brush"),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(8, 3, 8, 3),
            Child = new TextBlock
            {
                Text = text,
                FontSize = 10.5,
                Foreground = R("MutedBrush"),
            },
        };
    }

    private static Brush R(string key) => (Brush)Application.Current.Resources[key];

    /// <summary>
    /// 把章节按 H2 标题切成若干小节：返回正文开头（第一个 H2 之前）和小节列表。
    /// 代码块里的 `##` 不参与切分。
    /// </summary>
    private static (string Intro, List<KbSection> Sections) SplitSections(string markdown)
    {
        var intro = new StringBuilder();
        var sections = new List<KbSection>();
        KbSection? current = null;
        var inFence = false;
        foreach (var raw in markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                inFence = !inFence;
            }

            if (!inFence && line.StartsWith("## ", StringComparison.Ordinal))
            {
                if (current is not null) sections.Add(current);
                current = new KbSection
                {
                    Title = line[3..].Trim(),
                };
                continue;
            }

            if (current is null) intro.AppendLine(line);
            else current.Body += line + "\n";
        }
        if (current is not null) sections.Add(current);
        return (intro.ToString().Trim(), sections);
    }

    /// <summary>冒烟：检查书目/章节/小节渲染与折叠，并返回一行 ASCII 摘要。</summary>
    public void RunSmokeChecks()
    {
        if (!_initialized) Initialize();
        var books = _index?.Books.Count ?? 0;
        var chapters = _index?.Books.Sum(b => b.Chapters.Count) ?? 0;
        if (_currentChapter is null && _index is not null && _index.Books.Count > 0 && _index.Books[0].Chapters.Count > 0)
        {
            LoadChapter(_index.Books[0], _index.Books[0].Chapters[0]);
        }

        var collapsed = false;
        if (_sectionSlots.Count > 0)
        {
            var first = _sectionSlots[0];
            first.Expander.IsExpanded = false;
            collapsed = !first.Expander.IsExpanded;
            first.Expander.IsExpanded = true;
            EnsureRendered(first);
        }

        var bookCollapsed = false;
        if (_index is not null && _index.Books.Count > 0 && _bookExpanders.TryGetValue(_index.Books[0].Id, out var bookExpander))
        {
            bookExpander.IsExpanded = false;
            bookCollapsed = !bookExpander.IsExpanded;
            bookExpander.IsExpanded = true;
        }

        SmokeOk = books == 17 && chapters >= 320 && _sectionSlots.Count > 0
                  && _renderedBlocks > 0 && collapsed && bookCollapsed
                  && _currentBook is not null && _currentChapter is not null;
        SmokeSummary =
            $"books={books} chapters={chapters} sections={_sectionSlots.Count} blocks={_renderedBlocks} " +
            $"collapsed={collapsed} bookCollapsed={bookCollapsed} " +
            $"book={_currentBook?.Id ?? "-"} chapter={_currentChapter?.Id ?? "-"}";
    }
}
