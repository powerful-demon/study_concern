using System.Text;

namespace HongJiInn.Desktop;

/// <summary>
/// 统一日志落点：优先 %LOCALAPPDATA%\HongJiInn\logs（D10 数据目录），
/// 写不了时回退到程序目录下的 out\（受限沙箱里也能留痕）。
/// </summary>
public static class Logging
{
    public static readonly string Dir = ResolveDir();

    private static string ResolveDir()
    {
        var candidates = new List<string>();
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(local))
            candidates.Add(Path.Combine(local, "HongJiInn", "logs"));
        candidates.Add(Path.Combine(AppContext.BaseDirectory, "out"));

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
        return Path.Combine(AppContext.BaseDirectory, "out");
    }

    public static void Write(string fileName, string message)
    {
        try
        {
            File.AppendAllText(Path.Combine(Dir, fileName),
                $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}", new UTF8Encoding(false));
        }
        catch { /* 日志失败不阻塞主流程 */ }
    }
}
