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
/// 不引第三方库：正文 ≤600 字（PT-6），离线优先。
/// </summary>
internal static class MarkdownLite
{
    private static readonly FontFamily Mono = new("Consolas");

    private static Brush R(string key) => (Brush)Application.Current.Resources[key];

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

            if (text.StartsWith("### ", StringComparison.Ordinal)) host.Children.Add(Heading(text[4..], 14));
            else if (text.StartsWith("## ", StringComparison.Ordinal)) host.Children.Add(Heading(text[3..], 16));
            else if (text.StartsWith("# ", StringComparison.Ordinal)) host.Children.Add(Heading(text[2..], 20));
            else if (text.StartsWith("- ", StringComparison.Ordinal) || text.StartsWith("* ", StringComparison.Ordinal)) host.Children.Add(Bullet(text[2..]));
            else if (text.StartsWith("> ", StringComparison.Ordinal)) host.Children.Add(Quote(text[2..]));
            else host.Children.Add(Paragraph(text));
        }

        if (inCode && codeLines.Count > 0) host.Children.Add(CodeBlock(codeLines, codeLang));
    }

    private static TextBlock Heading(string text, double fontSize)
    {
        var block = new TextBlock
        {
            FontSize = fontSize,
            FontWeight = FontWeights.SemiBold,
            Foreground = R("TextStrongBrush"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 10, 0, 0),
        };
        AddInlines(block, text);
        return block;
    }

    private static TextBlock Paragraph(string text, double opacity = 1)
    {
        var block = new TextBlock
        {
            FontSize = 16,
            LineHeight = 28,
            Foreground = R("TextBrush"),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            Opacity = opacity,
        };
        AddInlines(block, text);
        return block;
    }

    private static TextBlock Bullet(string text)
    {
        var block = new TextBlock
        {
            FontSize = 16,
            LineHeight = 28,
            Foreground = R("TextBrush"),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            Margin = new Thickness(8, 0, 0, 0),
        };
        block.Inlines.Add(new Run { Text = "•  ", Foreground = R("AccentBrush") });
        AddInlines(block, text);
        return block;
    }

    private static UIElement Quote(string text)
    {
        var border = new Border
        {
            BorderBrush = R("LineStrongBrush"),
            BorderThickness = new Thickness(2, 0, 0, 0),
            Padding = new Thickness(12, 0, 0, 0),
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

    private static UIElement CodeBlock(List<string> lines, string lang)
    {
        var panel = new StackPanel { Spacing = 6, Margin = new Thickness(0, 4, 0, 8) };

        if (!string.IsNullOrWhiteSpace(lang))
        {
            panel.Children.Add(new TextBlock
            {
                Text = lang.ToUpperInvariant(),
                FontSize = 11,
                Foreground = R("MutedBrush"),
                FontFamily = Mono,
            });
        }

        var code = new TextBlock
        {
            Text = TrimBlankEdges(lines),
            FontFamily = Mono,
            FontSize = 12.5,
            LineHeight = 22,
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
    private static void AddInlines(TextBlock block, string text)
    {
        var plain = new System.Text.StringBuilder();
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
                        FontSize = 14,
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
                        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
                        {
                            FlushPlain();
                            var link = new Hyperlink { NavigateUri = uri, Foreground = R("AccentTextBrush") };
                            link.Inlines.Add(new Run { Text = label });
                            block.Inlines.Add(link);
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
