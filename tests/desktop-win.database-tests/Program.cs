using HongJiInn.Desktop;
using HongJiInn.Desktop.Data;
using Microsoft.Data.Sqlite;

namespace HongJiInn.Desktop.Tests;

/// <summary>
/// P0 回归：已归档（retired）关卡的 done 记录必须保留，但不能计入完成数。
/// 不带参数运行时用临时库自建场景；带一个参数时，还会复制并验证一份真实的 v0.11.3 旧库副本。
/// </summary>
internal static class Program
{
    private static int _passed;

    private static int Main(string[] args)
    {
        if (args.Length > 1)
        {
            Console.Error.WriteLine("Usage: DesktopDatabaseTests [path-to-v0.11.3-db-copy]");
            return 2;
        }

        var tempRoot = Path.Combine(Path.GetTempPath(), "hongji-database-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            RunSyntheticScenario(tempRoot);
            if (args.Length == 1)
                RunLegacyFixtureScenario(tempRoot, Path.GetFullPath(args[0]));

            Console.WriteLine($"ALL PASS ({_passed} assertions)");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("[FAIL] " + ex.Message);
            Console.Error.WriteLine(ex);
            return 1;
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { /* best-effort temp cleanup */ }
        }
    }

    private static void RunSyntheticScenario(string tempRoot)
    {
        Console.WriteLine("== Synthetic migration regression ==");
        var dbPath = Path.Combine(tempRoot, "synthetic-migrate.db");
        Environment.SetEnvironmentVariable("HONGJI_DB_PATH", dbPath);
        Database.Initialize();

        int activeBefore;
        int totalAfter;
        string a2;
        string retired;

        using (var conn = Database.Open())
        {
            var version = Scalar(conn, "SELECT value FROM setting WHERE user_id='local' AND key='seed_content_version'");
            Check(version == SeedContent.Version.ToString(), "fresh database is seeded at the current content version");
            Check(Int(conn, "SELECT COUNT(*) FROM progress_level WHERE user_id='local' AND status='done'") == 0,
                "fresh database has no done progress");

            activeBefore = Int(conn, "SELECT COUNT(*) FROM level WHERE status IN ('approved','published')");
            Check(activeBefore > 0, "fresh database has active levels");

            var a1 = RequireId(conn, "SELECT id FROM level WHERE status IN ('approved','published') ORDER BY id LIMIT 1 OFFSET 0", "active level A1");
            a2 = RequireId(conn, "SELECT id FROM level WHERE status IN ('approved','published') AND id <> $x ORDER BY id LIMIT 1 OFFSET 1", "active level A2", ("$x", a1));
            var a3 = RequireId(conn, "SELECT id FROM level WHERE status IN ('approved','published') AND id <> $x ORDER BY id LIMIT 1 OFFSET 2", "active level A3", ("$x", a1));
            retired = RequireId(conn, "SELECT id FROM level WHERE status='retired' ORDER BY id LIMIT 1", "retired level");

            var now = DateTime.UtcNow.ToString("O");
            InsertProgress(conn, Database.DefaultUserId, a1, "done", now);
            InsertProgress(conn, Database.DefaultUserId, a2, "done", now);
            InsertProgress(conn, Database.DefaultUserId, a3, "reading", null);
            InsertProgress(conn, Database.DefaultUserId, retired, "done", now);
            InsertProgress(conn, "another-user", a1, "done", now);

            Check(Int(conn, "SELECT COUNT(*) FROM progress_level WHERE status='done'") == 4,
                "fixture has 4 raw done rows: 2 active current-user, 1 retired, 1 other-user");

            // 把当前 v0.12 库伪装成刚跑完 v0.11.3 的库，在已有 retired done 的前提下重新走 8 -> 9 迁移。
            Exec(conn, "UPDATE setting SET value='8' WHERE user_id='local' AND key='seed_content_version'");
            Check(Int(conn, "SELECT CAST(value AS INTEGER) FROM setting WHERE user_id='local' AND key='seed_content_version'") == 8,
                "legacy content version 8 prepared");
        }

        Database.Initialize();

        using (var conn = Database.Open())
        {
            var version = Scalar(conn, "SELECT value FROM setting WHERE user_id='local' AND key='seed_content_version'");
            Check(version == SeedContent.Version.ToString(), "migration advanced seed_content_version to the current version");
            Check(Int(conn, "SELECT COUNT(*) FROM progress_level WHERE status='done'") == 4,
                "migration preserves all 4 raw done rows (including retired and other-user)");
            Check(Int(conn, "SELECT COUNT(*) FROM level WHERE status='retired'") > 0, "archived levels still exist after migration");
            Check(Scalar(conn, "SELECT status FROM level WHERE id=$id", ("$id", retired)) == "retired",
                "the archived level stays retired");
            Check(Database.GetLevelProgress(retired) == "done", "retired done history is still readable");
            Check(Database.GetDoneLevelCount() == 2,
                "GetDoneLevelCount counts only current-user done on active levels (excludes retired, reading and other-user)");

            // 迁移后把一个已完成关卡设为 published，确认 published 也属于现行口径。
            Exec(conn, "UPDATE level SET status='published' WHERE id=$id", ("$id", a2));
            Check(Scalar(conn, "SELECT status FROM level WHERE id=$id", ("$id", a2)) == "published", "published test level prepared");
            Check(Database.GetDoneLevelCount() == 2, "published active level is counted by GetDoneLevelCount");

            var chapters = Database.GetChaptersWithLevels();
            totalAfter = chapters.Sum(c => c.Levels.Count);
            var doneInList = chapters.Sum(c => c.Levels.Count(l => l.Progress == "done"));
            Check(totalAfter == activeBefore, "learning list still contains all current active levels after migration");
            Check(doneInList == 2, "learning list shows exactly the 2 active current-user done levels");
            Check(doneInList == Database.GetDoneLevelCount(), "learning list total and shared done counter agree");
        }

        var exportPath = Database.ExportMarkdown();
        Check(File.Exists(exportPath), "ExportMarkdown writes an export file");
        var markdown = File.ReadAllText(exportPath);
        Check(markdown.Contains($"- 关卡：完成 2 / {totalAfter}", StringComparison.Ordinal),
            "export overview reports 2 completed levels out of all active levels");
        var lines = markdown.Split('\n');
        Check(lines.Count(l => l.Contains("| ✓ 完成 |", StringComparison.Ordinal)) == 2,
            "export detail contains exactly 2 completed rows (no retired row)");
    }

    private static void RunLegacyFixtureScenario(string tempRoot, string sourcePath)
    {
        Console.WriteLine("== v0.11.3 real-fixture copy regression ==");
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("v0.11.3 fixture copy not found", sourcePath);

        var copyPath = Path.Combine(tempRoot, "legacy-v0113-copy.db");
        File.Copy(sourcePath, copyPath);

        using (var raw = new SqliteConnection("Data Source=" + copyPath + ";Mode=ReadOnly"))
        {
            raw.Open();
            Check(Int(raw, "SELECT CAST(value AS INTEGER) FROM setting WHERE user_id='local' AND key='seed_content_version'") == 8,
                "legacy fixture starts at seed_content_version 8");
            Check(Int(raw, "SELECT COUNT(*) FROM level WHERE status IN ('approved','published')") == 236,
                "legacy fixture starts with 236 active levels");
            Check(Int(raw, "SELECT COUNT(*) FROM progress_level WHERE user_id='local' AND status='done'") == 7,
                "legacy fixture starts with 7 raw done rows");
        }

        Environment.SetEnvironmentVariable("HONGJI_DB_PATH", copyPath);
        Database.Initialize();

        using (var conn = Database.Open())
        {
            Check(Int(conn, "SELECT CAST(value AS INTEGER) FROM setting WHERE user_id='local' AND key='seed_content_version'") == 9,
                "legacy fixture migrates to seed_content_version 9");
            Check(Int(conn, "SELECT COUNT(*) FROM level WHERE status IN ('approved','published')") == 316,
                "legacy fixture has 316 active levels after migration");
            Check(Int(conn, "SELECT COUNT(*) FROM progress_level WHERE user_id='local' AND status='done'") == 7,
                "legacy fixture keeps all 7 raw done rows after migration");
            Check(Int(conn, """
                SELECT COUNT(*) FROM progress_level p JOIN level l ON l.id=p.level_id
                WHERE p.user_id='local' AND p.status='done' AND l.status IN ('approved','published')
                """) == 6, "legacy fixture has 6 done rows on active levels and 1 on retired");
            Check(Database.GetDoneLevelCount() == 6, "GetDoneLevelCount returns 6 for migrated v0.11.3 fixture");
        }

        var chapters = Database.GetChaptersWithLevels();
        Check(chapters.Sum(c => c.Levels.Count) == 316, "legacy fixture learning list has 316 active levels");
        Check(chapters.Sum(c => c.Levels.Count(l => l.Progress == "done")) == 6,
            "legacy fixture learning list shows 6 completed levels");

        var markdown = File.ReadAllText(Database.ExportMarkdown());
        Check(markdown.Contains("- 关卡：完成 6 / 316", StringComparison.Ordinal),
            "legacy fixture export overview reports 6 / 316");
        Check(markdown.Split('\n').Count(l => l.Contains("| ✓ 完成 |", StringComparison.Ordinal)) == 6,
            "legacy fixture export detail contains exactly 6 completed rows");
    }

    private static string RequireId(SqliteConnection conn, string sql, string label, params (string Key, object Value)[] ps)
    {
        var value = Scalar(conn, sql, ps);
        if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException("fixture missing " + label);
        return value;
    }

    private static void InsertProgress(SqliteConnection conn, string userId, string levelId, string status, string? completedAt)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO progress_level (user_id, level_id, status, completed_at)
            VALUES ($u, $id, $s, $at)
            """;
        cmd.Parameters.AddWithValue("$u", userId);
        cmd.Parameters.AddWithValue("$id", levelId);
        cmd.Parameters.AddWithValue("$s", status);
        cmd.Parameters.AddWithValue("$at", (object?)completedAt ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    private static void Exec(SqliteConnection conn, string sql, params (string Key, object Value)[] ps)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (key, value) in ps) cmd.Parameters.AddWithValue(key, value);
        cmd.ExecuteNonQuery();
    }

    private static string Scalar(SqliteConnection conn, string sql, params (string Key, object Value)[] ps)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (key, value) in ps) cmd.Parameters.AddWithValue(key, value);
        return Convert.ToString(cmd.ExecuteScalar()) ?? string.Empty;
    }

    private static int Int(SqliteConnection conn, string sql, params (string Key, object Value)[] ps) =>
        Convert.ToInt32(Scalar(conn, sql, ps));

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        _passed++;
        Console.WriteLine("  [PASS] " + message);
    }
}
