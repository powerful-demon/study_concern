using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace HongJiInn.Desktop.Views;

/// <summary>
/// 极简 Markdown 渲染：只覆盖关卡正文会用到的子集——
/// 标题、段落、无序列表、引用、粗体、行内代码、围栏代码块、链接。
///
/// 不引第三方 Markdown 库：首版要离线、正文 ≤600 字（PT-6），这点需求不值得多一个依赖。
/// 正文颜色不写死，靠 Opacity 适配深/浅色主题。
/// </summary>
internal static class MarkdownLite
{
    private static readonly FontFamily Mono = new("Consolas");

    public static void RenderInto(Panel host, string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            host.Children.Add(Paragraph("（本关暂无正文）", 0.6));
            return;
        }

        var lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var inCode = false;
        var codeLang = string.Empty;
        var codeLines = new List<string>();

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();

            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                if (inCode)
                {
                    host.Children.Add(CodeBlock(codeLines, codeLang));
                    codeLines.Clear();
                    inCode = false;
                }
                else
                {
                    inCode = true;
                    codeLang = line.Trim().Substring(3).Trim();
                }
                continue;
            }

            if (inCode)
            {
                codeLines.Add(raw);
                continue;
            }

            var text = line.Trim();
            if (text.Length == 0) continue;

            if (text.StartsWith("### ", StringComparison.Ordinal)) host.Children.Add(Heading(text[4..], 15));
            else if (text.StartsWith("## ", StringComparison.Ordinal)) host.Children.Add(Heading(text[3..], 17));
            else if (text.StartsWith("# ", StringComparison.Ordinal)) host.Children.Add(Heading(text[2..], 21));
            else if (text.StartsWith("- ", StringComparison.Ordinal) || text.StartsWith("* ", StringComparison.Ordinal)) host.Children.Add(Bullet(text[2..]));
            else if (text.StartsWith("> ", StringComparison.Ordinal)) host.Children.Add(Quote(text[2..]));
            else host.Children.Add(Paragraph(text));
        }

        // 正文末尾没收围栏时也把代码渲染出来，别把内容吞掉
        if (inCode && codeLines.Count > 0) host.Children.Add(CodeBlock(codeLines, codeLang));
    }

    private static TextBlock Heading(string text, double fontSize)
    {
        var tb = new TextBlock
        {
            FontSize = fontSize,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0),
        };
        AddInlines(tb, text);
        return tb;
    }

    private static TextBlock Paragraph(string text, double opacity = 1)
    {
        var tb = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            LineHeight = 24,
            Opacity = opacity,
        };
        AddInlines(tb, text);
        return tb;
    }

    private static TextBlock Bullet(string text)
    {
        var tb = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            LineHeight = 24,
            Margin = new Thickness(8, 0, 0, 0),
        };
        tb.Inlines.Add(new Run { Text = "•  " });
        AddInlines(tb, text);
        return tb;
    }

    private static UIElement Quote(string text)
    {
        var border = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 0x80, 0x80, 0x80)),
            BorderThickness = new Thickness(3, 0, 0, 0),
            Padding = new Thickness(12, 0, 0, 0),
        };
        var tb = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontStyle = Windows.UI.Text.FontStyle.Italic,
            Opacity = 0.85,
            IsTextSelectionEnabled = true,
            LineHeight = 24,
        };
        AddInlines(tb, text);
        border.Child = tb;
        return border;
    }

    private static UIElement CodeBlock(List<string> lines, string lang)
    {
        var panel = new StackPanel { Spacing = 6 };

        if (!string.IsNullOrWhiteSpace(lang))
        {
            panel.Children.Add(new TextBlock
            {
                Text = lang.ToUpperInvariant(),
                FontSize = 11,
                Opacity = 0.5,
                FontFamily = Mono,
            });
        }

        var code = new TextBlock
        {
            Text = TrimBlankEdges(lines),
            FontFamily = Mono,
            FontSize = 13,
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
            Background = new SolidColorBrush(Color.FromArgb(0x1F, 0x80, 0x80, 0x80)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x33, 0x80, 0x80, 0x80)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14, 10, 14, 10),
            Child = scroll,
        });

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

    /// <summary>解析 **粗体**、`行内代码`、[文字](链接) 三种行内标记。</summary>
    private static void AddInlines(TextBlock tb, string text)
    {
        var plain = new System.Text.StringBuilder();
        var i = 0;

        void FlushPlain()
        {
            if (plain.Length == 0) return;
            tb.Inlines.Add(new Run { Text = plain.ToString() });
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
                    tb.Inlines.Add(new Bold { Inlines = { new Run { Text = text[(i + 2)..end] } } });
                    i = end + 2;
                    continue;
                }
            }

            if (text[i] == '`')
            {
                var end = text.IndexOf('`', i + 1);
                if (end > i + 1)
                {
                    FlushPlain();
                    tb.Inlines.Add(new Run { Text = text[(i + 1)..end], FontFamily = Mono });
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
                        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
                        {
                            FlushPlain();
                            var link = new Hyperlink { NavigateUri = uri };
                            link.Inlines.Add(new Run { Text = label });
                            tb.Inlines.Add(link);
                            i = closeParen + 1;
                            continue;
                        }
                    }
                }
            }

            plain.Append(text[i]);
            i++;
        }

        FlushPlain();
    }
}
