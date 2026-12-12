using System.Text;
using HongJiInn.Desktop.Data;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;

namespace HongJiInn.Desktop.Views;

/// <summary>一次正文渲染的统计，冒烟用它确认长文/表格/提示框/图片真的渲染出来了。</summary>
public sealed class MarkdownStats
{
    public int Blocks { get; set; }
    public int Images { get; set; }
    public int ImagesLoaded { get; set; }
    public int ImagesFailed { get; set; }
    public int Tables { get; set; }
    public int Callouts { get; set; }

    public void Add(MarkdownStats other)
    {
        Blocks += other.Blocks;
        Images += other.Images;
        ImagesLoaded += other.ImagesLoaded;
        ImagesFailed += other.ImagesFailed;
        Tables += other.Tables;
        Callouts += other.Callouts;
    }
}

/// <summary>
/// 极简 Markdown 渲染：覆盖 v0.8 课程正文用到的子集——
/// 标题、段落、有序/无序列表（含缩进）、引用、粗体、行内代码、链接、围栏代码块、
/// 表格、::: 提示框、本地图片。不引第三方库：离线优先，图片从 wwwroot 读。
/// </summary>
internal static class MarkdownLite
{
    private static readonly FontFamily Mono = new("Consolas");

    private static Brush R(string key) => (Brush)Application.Current.Resources[key];

    public static MarkdownStats RenderInto(
        Panel host,
        string markdown,
        string wwwRoot,
        Action<string, bool>? imageResult = null,
        bool annotateCode = false)
    {
        var stats = new MarkdownStats();
        if (string.IsNullOrWhiteSpace(markdown))
        {
            host.Children.Add(Paragraph("（本关暂无正文）", 0.6));
            stats.Blocks++;
            return stats;
        }

        var lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var i = 0;
        while (i < lines.Length)
        {
            var raw = lines[i].TrimEnd();
            var text = raw.Trim();

            if (text.Length == 0) { i++; continue; }

            // 围栏代码块
            if (text.StartsWith("```", StringComparison.Ordinal))
            {
                var info = text.Length > 3 ? text[3..].Trim() : string.Empty;
                var codeLines = new List<string>();
                i++;
                while (i < lines.Length && !lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal))
                {
                    codeLines.Add(lines[i]);
                    i++;
                }
                i++; // 跳过闭合围栏
                host.Children.Add(CodeBlock(codeLines, info, annotateCode));
                stats.Blocks++;
                continue;
            }

            // ::: 提示框
            if (text.StartsWith(":::", StringComparison.Ordinal))
            {
                var header = text[3..].Trim();
                var body = new List<string>();
                i++;
                while (i < lines.Length && lines[i].Trim() != ":::")
                {
                    body.Add(lines[i]);
                    i++;
                }
                i++; // 跳过 :::
                host.Children.Add(Callout(header, body));
                stats.Callouts++;
                stats.Blocks++;
                continue;
            }

            // 图片（独占一行）
            if (text.StartsWith("![", StringComparison.Ordinal) && TryParseImage(text, out var alt, out var src, out var caption))
            {
                host.Children.Add(ImageBlock(alt, src, caption, wwwRoot, imageResult, stats));
                stats.Blocks++;
                i++;
                continue;
            }

            // 表格：当前行是表头，下一行是分隔线
            if (text.StartsWith("|", StringComparison.Ordinal) && IsTableSeparator(NextNonEmpty(lines, i + 1)))
            {
                var tableLines = new List<string>();
                while (i < lines.Length && lines[i].TrimStart().StartsWith("|", StringComparison.Ordinal))
                {
                    tableLines.Add(lines[i].Trim());
                    i++;
                }
                host.Children.Add(Table(tableLines));
                stats.Tables++;
                stats.Blocks++;
                continue;
            }

            if (text.StartsWith("### ", StringComparison.Ordinal)) { host.Children.Add(Heading(text[4..], 15.5, 12)); stats.Blocks++; i++; continue; }
            if (text.StartsWith("#### ", StringComparison.Ordinal)) { host.Children.Add(Heading(text[5..], 14.5, 10)); stats.Blocks++; i++; continue; }
            if (text.StartsWith("## ", StringComparison.Ordinal)) { host.Children.Add(Heading(text[3..], 18, 16)); stats.Blocks++; i++; continue; }
            if (text.StartsWith("# ", StringComparison.Ordinal)) { host.Children.Add(Heading(text[2..], 21, 18)); stats.Blocks++; i++; continue; }

            if (text == "---" || text == "***")
            {
                host.Children.Add(new Border
                {
                    Height = 1,
                    Background = R("LineBrush"),
                    Margin = new Thickness(0, 10, 0, 10),
                });
                stats.Blocks++;
                i++;
                continue;
            }

            // 引用：合并连续 > 行
            if (text.StartsWith(">", StringComparison.Ordinal))
            {
                var quote = new List<string>();
                while (i < lines.Length && lines[i].TrimStart().StartsWith(">", StringComparison.Ordinal))
                {
                    quote.Add(lines[i].TrimStart()[1..].TrimStart());
                    i++;
                }
                host.Children.Add(Quote(string.Join(" ", quote)));
                stats.Blocks++;
                continue;
            }

            // 列表（含缩进 / 有序）
            var indent = CountIndent(raw);
            if (IsBullet(text) || IsOrdered(text))
            {
                host.Children.Add(ListItem(text, indent));
                stats.Blocks++;
                i++;
                continue;
            }

            // 普通段落：合并连续普通行
            var paragraph = new StringBuilder(text);
            i++;
            while (i < lines.Length)
            {
                var next = lines[i].Trim();
                if (next.Length == 0
                    || next.StartsWith("```", StringComparison.Ordinal)
                    || next.StartsWith(":::", StringComparison.Ordinal)
                    || next.StartsWith("#", StringComparison.Ordinal)
                    || next.StartsWith(">", StringComparison.Ordinal)
                    || next.StartsWith("|", StringComparison.Ordinal)
                    || next.StartsWith("![", StringComparison.Ordinal)
                    || IsBullet(next) || IsOrdered(next)
                    || next == "---" || next == "***")
                {
                    break;
                }
                paragraph.Append(' ').Append(next);
                i++;
            }
            host.Children.Add(Paragraph(paragraph.ToString()));
            stats.Blocks++;
        }

        return stats;
    }

    private static bool IsBullet(string text) =>
        text.StartsWith("- ", StringComparison.Ordinal) || text.StartsWith("* ", StringComparison.Ordinal) || text.StartsWith("+ ", StringComparison.Ordinal);

    private static bool IsOrdered(string text)
    {
        var dot = text.IndexOf(". ", StringComparison.Ordinal);
        if (dot <= 0 || dot > 4) return false;
        for (var k = 0; k < dot; k++) if (!char.IsDigit(text[k])) return false;
        return true;
    }

    private static int CountIndent(string raw)
    {
        var spaces = 0;
        while (spaces < raw.Length && raw[spaces] == ' ') spaces++;
        return spaces / 2;
    }

    private static string NextNonEmpty(string[] lines, int from)
    {
        for (var i = from; i < lines.Length; i++)
        {
            var t = lines[i].Trim();
            if (t.Length > 0) return t;
        }
        return string.Empty;
    }

    private static bool IsTableSeparator(string text)
    {
        if (!text.StartsWith("|", StringComparison.Ordinal) || !text.EndsWith("|", StringComparison.Ordinal)) return false;
        var cells = SplitRow(text);
        if (cells.Count == 0) return false;
        foreach (var cell in cells)
        {
            var c = cell.Trim();
            if (c.StartsWith(":", StringComparison.Ordinal)) c = c[1..];
            if (c.EndsWith(":", StringComparison.Ordinal)) c = c[..^1];
            if (c.Length < 3 || c.Any(ch => ch != '-')) return false;
        }
        return true;
    }

    private static List<string> SplitRow(string line)
    {
        var body = line.Trim();
        if (body.StartsWith("|", StringComparison.Ordinal)) body = body[1..];
        if (body.EndsWith("|", StringComparison.Ordinal)) body = body[..^1];
        return body.Split('|').Select(c => c.Trim()).ToList();
    }

    private static UIElement Table(List<string> rows)
    {
        var header = SplitRow(rows[0]);
        var data = rows.Skip(2).Select(SplitRow).ToList();
        var columns = Math.Max(header.Count, data.Count == 0 ? 0 : data.Max(r => r.Count));

        var grid = new Grid { MinWidth = 360, MaxWidth = 620, Background = R("SurfaceBrush") };
        for (var c = 0; c < columns; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var r = 0; r < data.Count; r++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        void AddCell(string text, int row, int col, bool isHeader)
        {
            var block = new TextBlock
            {
                FontSize = isHeader ? 12.5 : 12.5,
                LineHeight = 20,
                Foreground = R(isHeader ? "TextStrongBrush" : "TextBrush"),
                TextWrapping = TextWrapping.Wrap,
                IsTextSelectionEnabled = true,
            };
            AddInlines(block, text);
            if (isHeader) block.FontWeight = FontWeights.SemiBold;
            var border = new Border
            {
                BorderBrush = R("LineBrush"),
                BorderThickness = new Thickness(0, 0, 1, 1),
                Background = isHeader ? R("Surface2Brush") : new SolidColorBrush(Colors.Transparent),
                Padding = new Thickness(8, 5, 8, 5),
                Child = block,
            };
            Grid.SetRow(border, row);
            Grid.SetColumn(border, col);
            grid.Children.Add(border);
        }

        for (var c = 0; c < columns; c++) AddCell(c < header.Count ? header[c] : string.Empty, 0, c, true);
        for (var r = 0; r < data.Count; r++)
            for (var c = 0; c < columns; c++)
                AddCell(c < data[r].Count ? data[r][c] : string.Empty, r + 1, c, false);

        return new Border
        {
            BorderBrush = R("LineStrongBrush"),
            BorderThickness = new Thickness(1, 1, 0, 0),
            CornerRadius = new CornerRadius(4),
            Margin = new Thickness(0, 6, 0, 10),
            Child = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = grid,
                HorizontalAlignment = HorizontalAlignment.Left,
            },
        };
    }

    private static UIElement Callout(string header, List<string> body)
    {
        var type = "note";
        var title = header;
        var space = header.IndexOf(' ');
        if (space > 0)
        {
            type = header[..space].Trim().ToLowerInvariant();
            title = header[(space + 1)..].Trim();
        }
        else if (header.Length > 0)
        {
            type = header.Trim().ToLowerInvariant();
            title = string.Empty;
        }

        var (brushKey, defaultTitle) = type switch
        {
            "key" => ("AccentBrush", "关键"),
            "tip" => ("OkBrush", "提示"),
            "warn" => ("WarnBrush", "注意"),
            "danger" => ("AccentTextBrush", "危险"),
            "ok" => ("OkBrush", "结论"),
            _ => ("MutedBrush", "说明"),
        };
        if (string.IsNullOrWhiteSpace(title)) title = defaultTitle;

        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            FontFamily = Mono,
            Foreground = R(brushKey),
        });

        foreach (var line in body)
        {
            var t = line.Trim();
            if (t.Length == 0) continue;
            var block = new TextBlock
            {
                FontSize = 14,
                LineHeight = 24,
                Foreground = R("TextBrush"),
                TextWrapping = TextWrapping.Wrap,
                IsTextSelectionEnabled = true,
            };
            AddInlines(block, t.StartsWith("- ", StringComparison.Ordinal) ? "•  " + t[2..] : t);
            panel.Children.Add(block);
        }

        return new Border
        {
            BorderBrush = R(brushKey),
            BorderThickness = new Thickness(3, 0, 0, 0),
            Background = R("SurfaceBrush"),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(12, 8, 12, 9),
            Margin = new Thickness(0, 6, 0, 10),
            Child = panel,
        };
    }

    private static bool TryParseImage(string text, out string alt, out string src, out string caption)
    {
        alt = string.Empty;
        src = string.Empty;
        caption = string.Empty;
        var close = text.IndexOf(']', 2);
        if (close < 0 || close + 1 >= text.Length || text[close + 1] != '(') return false;
        var closeParen = text.LastIndexOf(')');
        if (closeParen <= close + 2) return false;
        alt = text[2..close].Trim();
        var target = text[(close + 2)..closeParen].Trim();
        var titleStart = target.IndexOf('"');
        if (titleStart > 0)
        {
            var titleEnd = target.LastIndexOf('"');
            if (titleEnd > titleStart) caption = target[(titleStart + 1)..titleEnd];
            target = target[..titleStart].Trim();
        }
        src = target.Trim('<', '>', ' ');
        return src.Length > 0;
    }

    private static UIElement ImageBlock(
        string alt,
        string src,
        string caption,
        string wwwRoot,
        Action<string, bool>? imageResult,
        MarkdownStats stats)
    {
        stats.Images++;
        var relative = src.Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(wwwRoot, relative));
        var shownCaption = string.IsNullOrWhiteSpace(caption) ? alt : caption;

        var panel = new StackPanel { Spacing = 6, Margin = new Thickness(0, 8, 0, 12) };
        if (!File.Exists(fullPath))
        {
            stats.ImagesFailed++;
            imageResult?.Invoke(src, false);
            panel.Children.Add(new TextBlock
            {
                Text = $"[图片缺失] {src}",
                FontSize = 12,
                FontFamily = Mono,
                Foreground = R("WarnBrush"),
            });
            return panel;
        }

        var bitmap = new BitmapImage { DecodePixelWidth = 1240 };
        bitmap.ImageOpened += (_, _) =>
        {
            stats.ImagesLoaded++;
            imageResult?.Invoke(src, true);
        };
        bitmap.ImageFailed += (_, _) =>
        {
            stats.ImagesFailed++;
            imageResult?.Invoke(src, false);
        };
        bitmap.UriSource = new Uri(fullPath);

        panel.Children.Add(new Border
        {
            BorderBrush = R("LineStrongBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Background = R("SurfaceBrush"),
            Child = new Image
            {
                Source = bitmap,
                Stretch = Stretch.Uniform,
                MaxWidth = 620,
                HorizontalAlignment = HorizontalAlignment.Left,
            },
        });
        if (!string.IsNullOrWhiteSpace(shownCaption))
        {
            panel.Children.Add(new TextBlock
            {
                Text = shownCaption,
                FontSize = 11,
                Foreground = R("MutedBrush"),
                FontFamily = Mono,
            });
        }
        return panel;
    }

    private static TextBlock Heading(string text, double fontSize, double topMargin)
    {
        var block = new TextBlock
        {
            FontSize = fontSize,
            FontWeight = FontWeights.SemiBold,
            Foreground = R("TextStrongBrush"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, topMargin, 0, 2),
        };
        AddInlines(block, text);
        return block;
    }

    private static TextBlock Paragraph(string text, double opacity = 1)
    {
        var block = new TextBlock
        {
            FontSize = 15.5,
            LineHeight = 27,
            Foreground = R("TextBrush"),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            Opacity = opacity,
        };
        AddInlines(block, text);
        return block;
    }

    private static TextBlock ListItem(string text, int indent)
    {
        string marker;
        string body;
        if (IsBullet(text))
        {
            marker = indent == 0 ? "•  " : "–  ";
            body = text[2..];
        }
        else
        {
            var dot = text.IndexOf(". ", StringComparison.Ordinal);
            marker = text[..(dot + 1)] + "  ";
            body = text[(dot + 2)..];
        }

        var block = new TextBlock
        {
            FontSize = 15.5,
            LineHeight = 27,
            Foreground = R("TextBrush"),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            Margin = new Thickness(8 + indent * 16, 0, 0, 0),
        };
        block.Inlines.Add(new Run { Text = marker, Foreground = R("AccentBrush"), FontFamily = Mono });
        AddInlines(block, body);
        return block;
    }

    private static UIElement Quote(string text)
    {
        var border = new Border
        {
            BorderBrush = R("LineStrongBrush"),
            BorderThickness = new Thickness(2, 0, 0, 0),
            Padding = new Thickness(12, 2, 0, 2),
            Margin = new Thickness(0, 4, 0, 8),
        };
        var block = new TextBlock
        {
            FontSize = 14,
            LineHeight = 24,
            Foreground = R("MutedBrush"),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            FontStyle = Windows.UI.Text.FontStyle.Italic,
        };
        AddInlines(block, text);
        border.Child = block;
        return border;
    }

    private static UIElement CodeBlock(List<string> lines, string info, bool annotateCode = false)
    {
        var panel = new StackPanel { Spacing = 6, Margin = new Thickness(0, 6, 0, 10) };

        var lang = info;
        var title = string.Empty;
        var space = info.IndexOf(' ');
        if (space > 0)
        {
            lang = info[..space];
            var rest = info[(space + 1)..];
            var q1 = rest.IndexOf('"');
            var q2 = rest.LastIndexOf('"');
            if (q1 >= 0 && q2 > q1) title = rest[(q1 + 1)..q2];
        }
        var label = (string.IsNullOrWhiteSpace(lang) ? "TEXT" : lang.ToUpperInvariant())
                    + (string.IsNullOrWhiteSpace(title) ? string.Empty : " · " + title);
        if (!string.IsNullOrWhiteSpace(lang) || !string.IsNullOrWhiteSpace(title))
        {
            panel.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 10.5,
                Foreground = R("MutedBrush"),
                FontFamily = Mono,
            });
        }

        var code = new TextBlock
        {
            Text = TrimBlankEdges(lines),
            FontFamily = Mono,
            FontSize = 12.5,
            LineHeight = 21,
            Foreground = new SolidColorBrush(Color.FromArgb(0xFF, 0xD7, 0xD3, 0xCC)),
            IsTextSelectionEnabled = true,
            TextWrapping = TextWrapping.NoWrap,
        };

        var scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollMode = ScrollMode.Disabled,
            Content = code,
        };

        panel.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0xFF, 0x08, 0x0A, 0x0D)),
            BorderBrush = R("LineStrongBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(14, 10, 14, 10),
            Child = scroll,
        });

        if (annotateCode && CodeExplainer.IsCodeLanguage(lang) && TrimBlankEdges(lines).Split('\n').Length >= 3)
        {
            var notes = CodeExplainer.Explain(TrimBlankEdges(lines), lang);
            if (notes.Count > 0)
            {
                var notePanel = new StackPanel { Spacing = 8, Padding = new Thickness(0, 4, 0, 4) };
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
                    head.Inlines.Add(new Run { Text = $"第 {note.Line} 行  " });
                    head.Inlines.Add(new Run { Text = note.Code, Foreground = R("MutedBrush") });
                    row.Children.Add(head);
                    row.Children.Add(new TextBlock
                    {
                        Text = note.Note,
                        FontSize = 12.5,
                        Foreground = R("TextBrush"),
                        TextWrapping = TextWrapping.Wrap,
                        LineHeight = 21,
                    });
                    notePanel.Children.Add(row);
                }

                panel.Children.Add(new Expander
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    IsExpanded = false,
                    Margin = new Thickness(0, 6, 0, 0),
                    Header = new TextBlock
                    {
                        Text = $"看不懂？逐行说明（{notes.Count} 行）",
                        FontSize = 12,
                        Foreground = R("MutedBrush"),
                    },
                    Content = notePanel,
                });
            }
        }

        return panel;
    }

    private static string TrimBlankEdges(List<string> lines)
    {
        var start = 0;
        var end = lines.Count;
        while (start < end && string.IsNullOrWhiteSpace(lines[start])) start++;
        while (end > start && string.IsNullOrWhiteSpace(lines[end - 1])) end--;
        return string.Join("\n", lines.Skip(start).Take(end - start));
    }

    /// <summary>解析 **粗体**、*斜体*、`行内代码`、[文字](链接) 四种行内标记。</summary>
    private static void AddInlines(TextBlock block, string text)
    {
        var plain = new StringBuilder();
        var i = 0;

        void FlushPlain()
        {
            if (plain.Length == 0) return;
            block.Inlines.Add(new Run { Text = plain.ToString() });
            plain.Clear();
        }

        while (i < text.Length)
        {
            if (i + 1 < text.Length && text[i] == '*' && text[i + 1] == '*')
            {
                var end = text.IndexOf("**", i + 2, StringComparison.Ordinal);
                if (end > i + 2)
                {
                    FlushPlain();
                    block.Inlines.Add(new Bold { Inlines = { new Run { Text = text[(i + 2)..end] } } });
                    i = end + 2;
                    continue;
                }
            }

            if (text[i] == '*' && i + 1 < text.Length && text[i + 1] != '*')
            {
                var end = text.IndexOf('*', i + 1);
                if (end > i + 1)
                {
                    FlushPlain();
                    block.Inlines.Add(new Italic { Inlines = { new Run { Text = text[(i + 1)..end] } } });
                    i = end + 1;
                    continue;
                }
            }

            if (text[i] == '`')
            {
                var end = text.IndexOf('`', i + 1);
                if (end > i + 1)
                {
                    FlushPlain();
                    block.Inlines.Add(new Run
                    {
                        Text = text[(i + 1)..end],
                        FontFamily = Mono,
                        FontSize = 13.5,
                        Foreground = R("TextStrongBrush"),
                    });
                    i = end + 1;
                    continue;
                }
            }

            if (text[i] == '[')
            {
                var close = text.IndexOf(']', i + 1);
                if (close > 0 && close + 1 < text.Length && text[close + 1] == '(')
                {
                    var closeParen = text.IndexOf(')', close + 2);
                    if (closeParen > close + 2)
                    {
                        var label = text[(i + 1)..close];
                        var url = text[(close + 2)..closeParen];
                        if (Uri.TryCreate(url, UriKind.Absolute, out var uri)
                            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                        {
                            FlushPlain();
                            var link = new Hyperlink { NavigateUri = uri, Foreground = R("AccentTextBrush") };
                            link.Inlines.Add(new Run { Text = label });
                            block.Inlines.Add(link);
                            i = closeParen + 1;
                            continue;
                        }

                        // 相对链接 / 锚点：只保留文字（本地没有对应页面）
                        FlushPlain();
                        block.Inlines.Add(new Run { Text = label });
                        i = closeParen + 1;
                        continue;
                    }
                }
            }

            plain.Append(text[i]);
            i++;
        }

        FlushPlain();
    }
}
