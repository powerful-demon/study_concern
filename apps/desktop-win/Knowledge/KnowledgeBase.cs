using System.Text;
using System.Text.Json;

namespace HongJiInn.Desktop.Knowledge;

/// <summary>知识库书目索引：wwwroot/kb/index.json（由 .dsh/kb-build/build_kb.py 生成）。</summary>
internal sealed class KbIndex
{
    public string GeneratedAt { get; set; } = "";
    public List<KbBook> Books { get; set; } = new();
}

internal sealed class KbBook
{
    public string Id { get; set; } = "";
    public string Mark { get; set; } = "";
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Version { get; set; } = "";
    public string Updated { get; set; } = "";
    public string Category { get; set; } = "";
    public string CategoryTitle { get; set; } = "";
    public List<KbGroup> Groups { get; set; } = new();
    public List<KbChapter> Chapters { get; set; } = new();
}

internal sealed class KbGroup
{
    public string Name { get; set; } = "";
    public List<string> Ids { get; set; } = new();
}

internal sealed class KbChapter
{
    public string Id { get; set; } = "";
    public string File { get; set; } = "";
    public string Title { get; set; } = "";
    public string Desc { get; set; } = "";
    public string Level { get; set; } = "";
    public int Minutes { get; set; }
    public List<string> Tags { get; set; } = new();
}

internal static class KnowledgeStore
{
    private static KbIndex? _cached;

    public static string Root { get; } = Path.Combine(AppContext.BaseDirectory, "wwwroot", "kb");

    public static KbIndex Load()
    {
        if (_cached is not null) return _cached;
        var path = Path.Combine(Root, "index.json");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("找不到知识库索引（wwwroot/kb/index.json）", path);
        }

        var json = File.ReadAllText(path, Encoding.UTF8);
        var index = JsonSerializer.Deserialize<KbIndex>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        });
        if (index is null || index.Books.Count == 0)
        {
            throw new InvalidDataException("知识库索引为空");
        }
        _cached = index;
        return index;
    }

    public static string ReadChapter(KbBook book, KbChapter chapter)
    {
        var path = Path.Combine(Root, "books", book.Id, chapter.File);
        return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : "";
    }

    /// <summary>供冒烟使用：清理缓存，强制下次重新读盘。</summary>
    public static void ResetCache() => _cached = null;
}
