using Microsoft.Data.Sqlite;
using System.Text;

namespace HongJiInn.Desktop.Data;

/// <summary>
/// 本地 SQLite：建表 + 开发种子数据 + 今日使用记录。
/// 表结构见 docs/领域模型.md；首版单人自用，user_id 固定为 local。
/// </summary>
public static class Database
{
    public const string DefaultUserId = "local";

    public static string DbPath { get; private set; } = string.Empty;
    private static string _connectionString = string.Empty;

    public static void Initialize()
    {
        DbPath = ResolvePath();
        _connectionString = $"Data Source={DbPath};Cache=Shared";
        Logging.Write("run.log", $"SQLite: {DbPath}");

        using var conn = Open();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = Schema;
            cmd.ExecuteNonQuery();
        }
        Seed(conn);
        MigrateContent(conn);
        TouchDailyUsage(conn);
    }

    public static SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        pragma.ExecuteNonQuery();
        return conn;
    }

    private static string ResolvePath()
    {
        var candidates = new List<string>();
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(local)) candidates.Add(Path.Combine(local, "HongJiInn"));
        candidates.Add(Path.Combine(AppContext.BaseDirectory, "data"));

        foreach (var dir in candidates)
        {
            try
            {
                Directory.CreateDirectory(dir);
                var probe = Path.Combine(dir, ".write-probe");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return Path.Combine(dir, "hongji.db");
            }
            catch { /* 试下一个 */ }
        }
        return Path.Combine(AppContext.BaseDirectory, "hongji.db");
    }

    /// <summary>当前连续学习天数：从今天往前数，连续有使用记录的天数。</summary>
    public static int GetStreakDays()
    {
        using var conn = Open();
        var days = new HashSet<string>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT day FROM daily_usage WHERE user_id = $u AND (active_sec > 0 OR levels_done > 0)";
            cmd.Parameters.AddWithValue("$u", DefaultUserId);
            using var r = cmd.ExecuteReader();
            while (r.Read()) days.Add(r.GetString(0));
        }

        var streak = 0;
        for (var d = DateTime.Today; days.Contains(d.ToString("yyyy-MM-dd")); d = d.AddDays(-1)) streak++;
        return streak;
    }

    public sealed record TodayLevel(string Id, string Title, string Node, string Chapter);

    /// <summary>今日推荐：按章、按关卡顺序取第一关没做完的已发布关卡。</summary>
    public static TodayLevel? GetTodayLevel()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT l.id, l.title, l.node, c.title
            FROM level l
            JOIN chapter c ON c.id = l.chapter_id
            LEFT JOIN progress_level p ON p.level_id = l.id AND p.user_id = $u
            WHERE l.status = 'published' AND (p.status IS NULL OR p.status != 'done')
            ORDER BY c.sort_order, l.sort_order
            LIMIT 1
            """;
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? new TodayLevel(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3)) : null;
    }

    public sealed record LevelListItem(string Id, string Node, string Title, string Progress);

    public sealed record ChapterLevels(string Id, string Title, List<LevelListItem> Levels);

    /// <summary>学习路径用：按章分组取全部已发布关卡，附带当前用户的完成状态。</summary>
    public static List<ChapterLevels> GetChaptersWithLevels()
    {
        var chapters = new List<ChapterLevels>();
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT c.id, c.title, l.id, l.node, l.title, COALESCE(p.status, 'new') AS progress
            FROM chapter c
            JOIN level l ON l.chapter_id = c.id AND l.status = 'published'
            LEFT JOIN progress_level p ON p.level_id = l.id AND p.user_id = $u
            ORDER BY c.sort_order, l.sort_order
            """;
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var chapterId = r.GetString(0);
            var chapterTitle = r.GetString(1);
            if (chapters.Count == 0 || chapters[^1].Id != chapterId)
                chapters.Add(new ChapterLevels(chapterId, chapterTitle, new List<LevelListItem>()));

            chapters[^1].Levels.Add(new LevelListItem(r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5)));
        }
        return chapters;
    }

    public sealed record LevelDetail(string Id, string Node, string Title, string ChapterTitle, string BodyMd, string RunnableJson)
    {
        /// <summary>W3 之前种下的占位正文；阅读器据此显示「开发占位」横幅。</summary>
        public bool IsPlaceholder => BodyMd.Contains("开发占位", StringComparison.Ordinal);
    }

    public static LevelDetail? GetLevelDetail(string levelId)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT l.id, l.node, l.title, c.title, l.body_md, l.runnable_json
            FROM level l
            JOIN chapter c ON c.id = l.chapter_id
            WHERE l.id = $id AND l.status = 'published'
            """;
        cmd.Parameters.AddWithValue("$id", levelId);
        using var r = cmd.ExecuteReader();
        return r.Read()
            ? new LevelDetail(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5))
            : null;
    }

    public sealed record LevelSourceInfo(string Url, string Title, string UsedFor);

    /// <summary>关卡来源（阅读器底部折叠区，PT-7；目前只有演示关有数据）。</summary>
    public static List<LevelSourceInfo> GetLevelSources(string levelId)
    {
        var list = new List<LevelSourceInfo>();
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT url, title, used_for
            FROM level_source
            WHERE level_id = $id
            ORDER BY sort_order, id
            """;
        cmd.Parameters.AddWithValue("$id", levelId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new LevelSourceInfo(r.GetString(0), r.GetString(1), r.GetString(2)));
        return list;
    }

    /// <summary>当前进度的原始状态：new / reading / done。</summary>
    public static string GetLevelProgress(string levelId)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT status FROM progress_level WHERE user_id = $u AND level_id = $id";
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        cmd.Parameters.AddWithValue("$id", levelId);
        return cmd.ExecuteScalar()?.ToString() ?? "new";
    }

    /// <summary>打开阅读器即记为 reading；已经 done 的不回退（PT-8：done 要跑通示例）。</summary>
    public static void MarkLevelReading(string levelId)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO progress_level (user_id, level_id, status, completed_at)
            VALUES ($u, $id, 'reading', NULL)
            ON CONFLICT(user_id, level_id) DO UPDATE SET status =
              CASE WHEN progress_level.status = 'done' THEN 'done' ELSE 'reading' END
            """;
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        cmd.Parameters.AddWithValue("$id", levelId);
        cmd.ExecuteNonQuery();
    }

    /// <summary>跑通示例且输出与期望一致后，把关卡标为 done（只首次累加 daily_usage）。</summary>
    public static bool MarkLevelDone(string levelId)
    {
        var alreadyDone = GetLevelProgress(levelId) == "done";
        var now = DateTime.UtcNow.ToString("O");
        using var conn = Open();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                INSERT INTO progress_level (user_id, level_id, status, completed_at)
                VALUES ($u, $id, 'done', $now)
                ON CONFLICT(user_id, level_id) DO UPDATE SET status = 'done', completed_at = $now
                """;
            cmd.Parameters.AddWithValue("$u", DefaultUserId);
            cmd.Parameters.AddWithValue("$id", levelId);
            cmd.Parameters.AddWithValue("$now", now);
            cmd.ExecuteNonQuery();
        }

        if (!alreadyDone)
        {
            using var bump = conn.CreateCommand();
            bump.CommandText = """
                UPDATE daily_usage SET levels_done = levels_done + 1
                WHERE user_id = $u AND day = $day
                """;
            bump.Parameters.AddWithValue("$u", DefaultUserId);
            bump.Parameters.AddWithValue("$day", DateTime.Now.ToString("yyyy-MM-dd"));
            bump.ExecuteNonQuery();
        }
        return !alreadyDone;
    }

    /// <summary>按学习顺序取上一关 / 下一关（只算已发布关卡）。</summary>
    public static (string? Prev, string? Next) GetAdjacentLevelIds(string levelId)
    {
        var ids = new List<string>();
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT l.id
            FROM level l JOIN chapter c ON c.id = l.chapter_id
            WHERE l.status = 'published'
            ORDER BY c.sort_order, l.sort_order
            """;
        using (var r = cmd.ExecuteReader())
        {
            while (r.Read()) ids.Add(r.GetString(0));
        }

        var index = ids.IndexOf(levelId);
        if (index < 0) return (null, null);
        return (index > 0 ? ids[index - 1] : null, index < ids.Count - 1 ? ids[index + 1] : null);
    }

    /// <summary>已完成关卡数。</summary>
    public static int GetDoneLevelCount()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM progress_level WHERE user_id = $u AND status = 'done'";
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public sealed record WrongProblem(string Title, string LastResult, int Attempts);

    /// <summary>本周（周一到周日）每天完成的关卡数，今日页「本周节奏」用。</summary>
    public static int[] GetWeekLevelsDone()
    {
        var result = new int[7];
        var monday = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7));
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT day, levels_done FROM daily_usage
            WHERE user_id = $u AND day >= $start AND day <= $end
            """;
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        cmd.Parameters.AddWithValue("$start", monday.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$end", monday.AddDays(6).ToString("yyyy-MM-dd"));
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            if (!DateTime.TryParse(r.GetString(0), out var day)) continue;
            var index = (day.Date - monday).Days;
            if (index is >= 0 and < 7) result[index] = r.GetInt32(1);
        }
        return result;
    }

    /// <summary>最近错题：最近 5 次失败/报错的提交对应的题。</summary>
    public static List<WrongProblem> GetRecentWrongProblems(int limit = 5)
    {
        var list = new List<WrongProblem>();
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT pr.title, s.status, COUNT(*) AS attempts
            FROM submission s
            JOIN problem pr ON pr.id = s.problem_id
            WHERE s.user_id = $u AND s.status IN ('failed','error','timeout')
            GROUP BY s.problem_id, pr.title, s.status
            ORDER BY MAX(s.created_at) DESC
            LIMIT $n
            """;
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        cmd.Parameters.AddWithValue("$n", limit);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new WrongProblem(r.GetString(0), r.GetString(1), r.GetInt32(2)));
        return list;
    }

    private static void TouchDailyUsage(SqliteConnection conn)
    {
        var day = DateTime.Now.ToString("yyyy-MM-dd");
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO daily_usage (user_id, day, active_sec, levels_done, problems_done)
            VALUES ($u, $d, 0, 0, 0)
            ON CONFLICT(user_id, day) DO NOTHING
            """;
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        cmd.Parameters.AddWithValue("$d", day);
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// 种子内容版本迁移：按 setting.seed_content_version 判断是否需要升级。
    /// 这样 W2 已经建好的库不用删，直接刷新正文/示例/来源；进度数据不受影响。
    /// </summary>
    private static void MigrateContent(SqliteConnection conn)
    {
        var current = GetSettingInt(conn, "seed_content_version");
        if (current >= SeedContent.Version) return;

        var demos = SeedContent.Demos.ToDictionary(d => d.Id, StringComparer.Ordinal);

        var levels = new List<(string Id, string Node, string Title)>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT id, node, title FROM level";
            using var r = cmd.ExecuteReader();
            while (r.Read()) levels.Add((r.GetString(0), r.GetString(1), r.GetString(2)));
        }

        var now = DateTime.UtcNow.ToString("O");
        using var tx = conn.BeginTransaction();

        void Exec(string sql, params (string Key, object Value)[] ps)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            foreach (var (k, v) in ps) cmd.Parameters.AddWithValue(k, v);
            cmd.ExecuteNonQuery();
        }

        var demoCount = 0;
        foreach (var (id, node, title) in levels)
        {
            if (demos.TryGetValue(id, out var demo))
            {
                demoCount++;
                Exec("""
                    UPDATE level
                    SET body_md = $body, runnable_json = $runnable, card_back = $back, updated_at = $now
                    WHERE id = $id
                    """,
                    ("$body", demo.BodyMd),
                    ("$runnable", SeedContent.RunnableJson(demo.Code, demo.ExpectedOutput)),
                    ("$back", demo.CardBack),
                    ("$now", now),
                    ("$id", id));

                Exec("DELETE FROM level_source WHERE level_id = $id", ("$id", id));
                for (var i = 0; i < demo.Sources.Length; i++)
                {
                    var source = demo.Sources[i];
                    Exec("""
                        INSERT INTO level_source (level_id, url, title, used_for, sort_order)
                        VALUES ($id, $url, $title, $used, $order)
                        """,
                        ("$id", id), ("$url", source.Url), ("$title", source.Title),
                        ("$used", source.UsedFor), ("$order", i + 1));
                }
            }
            else
            {
                Exec("""
                    UPDATE level
                    SET body_md = $body, runnable_json = $runnable, card_back = $back, updated_at = $now
                    WHERE id = $id
                    """,
                    ("$body", SeedContent.PlaceholderBody(title, node)),
                    ("$runnable", SeedContent.RunnableJson(SeedContent.PlaceholderCode, SeedContent.PlaceholderExpected)),
                    ("$back", "待 W6 内容管线产出"),
                    ("$now", now),
                    ("$id", id));
            }
        }

        SetSetting(conn, tx, "seed_content_version", SeedContent.Version.ToString());
        tx.Commit();
        Logging.Write("run.log", $"种子内容已升级到 v{SeedContent.Version}: 演示关 {demoCount} / 占位 {levels.Count - demoCount}");
    }

    private static int GetSettingInt(SqliteConnection conn, string key)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT value FROM setting WHERE user_id = $u AND key = $k";
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        cmd.Parameters.AddWithValue("$k", key);
        var raw = cmd.ExecuteScalar()?.ToString();
        return int.TryParse(raw, out var value) ? value : 0;
    }

    private static void SetSetting(SqliteConnection conn, SqliteTransaction tx, string key, string value)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO setting (user_id, key, value) VALUES ($u, $k, $v)
            ON CONFLICT(user_id, key) DO UPDATE SET value = excluded.value
            """;
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        cmd.Parameters.AddWithValue("$k", key);
        cmd.Parameters.AddWithValue("$v", value);
        cmd.ExecuteNonQuery();
    }

    private static void Seed(SqliteConnection conn)
    {
        using var check = conn.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM chapter";
        if (Convert.ToInt64(check.ExecuteScalar()) > 0) return;

        using var tx = conn.BeginTransaction();

        void Exec(string sql, params (string Key, object Value)[] ps)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            foreach (var (k, v) in ps) cmd.Parameters.AddWithValue(k, v);
            cmd.ExecuteNonQuery();
        }

        Exec("INSERT INTO chapter (id, title, sort_order) VALUES ('c', 'C 语言', 1)");
        Exec("INSERT INTO chapter (id, title, sort_order) VALUES ('algo', '算法', 2)");

        var cLevels = new (string Node, string Title)[]
        {
            ("c.var-01", "变量的声明与赋值"),
            ("c.var-02", "变量的作用域与生命周期"),
            ("c.type-01", "整型的取值范围"),
            ("c.type-02", "字符与字符串的区别"),
            ("c.op-01", "算术运算与取模"),
            ("c.op-02", "优先级与短路求值"),
            ("c.branch-01", "if/else 的边界条件"),
            ("c.branch-02", "switch 与 fallthrough"),
            ("c.loop-01", "for 与 while 的取舍"),
            ("c.loop-02", "break、continue 与嵌套循环"),
            ("c.array-01", "一维数组与下标"),
            ("c.array-02", "数组越界与缓冲区"),
            ("c.func-01", "参数传递与返回值"),
            ("c.func-02", "递归与调用栈"),
            ("c.pointer-01", "指针是什么：变量的门牌号"),
        };
        var aLevels = new (string Node, string Title)[]
        {
            ("algo.complexity-01", "时间复杂度入门"),
            ("algo.complexity-02", "空间复杂度与常数"),
            ("algo.array-01", "数组的随机访问为什么是 O(1)"),
            ("algo.array-02", "数组的插入与删除"),
            ("algo.array-03", "双指针技巧"),
            ("algo.list-01", "链表节点与指针"),
            ("algo.list-02", "单链表反转"),
            ("algo.list-03", "快慢指针"),
            ("algo.queue-01", "队列与循环队列"),
            ("algo.queue-02", "栈与括号匹配"),
            ("algo.queue-03", "单调队列入门"),
            ("algo.hash-01", "哈希表是什么"),
            ("algo.hash-02", "冲突处理"),
            ("algo.hash-03", "两数之和"),
            ("algo.hash-04", "哈希计数"),
        };

        var now = DateTime.UtcNow.ToString("O");
        for (var i = 0; i < cLevels.Length; i++)
        {
            Exec("""
                INSERT INTO level (id, chapter_id, node, title, body_md, runnable_json, card_front, card_back,
                                   status, safety, version, published_at, created_at, updated_at, sort_order)
                VALUES ($id, 'c', $node, $title, $body, $runnable, $front, $back,
                        'published', 0, 1, $now, $now, $now, $order)
                """,
                ("$id", cLevels[i].Node), ("$node", cLevels[i].Node), ("$title", cLevels[i].Title),
                ("$body", "（开发占位正文，W3 用内容管线产出并替换）"),
                ("$runnable", """{"lang":"c","code":"#include <stdio.h>\nint main(void){printf(\"TODO\");return 0;}","expected_output":"TODO"}"""),
                ("$front", "这关学了什么？"), ("$back", "待 W3 填充"), ("$now", now), ("$order", i + 1));
        }
        for (var i = 0; i < aLevels.Length; i++)
        {
            Exec("""
                INSERT INTO level (id, chapter_id, node, title, body_md, runnable_json, card_front, card_back,
                                   status, safety, version, published_at, created_at, updated_at, sort_order)
                VALUES ($id, 'algo', $node, $title, $body, $runnable, $front, $back,
                        'published', 0, 1, $now, $now, $now, $order)
                """,
                ("$id", aLevels[i].Node), ("$node", aLevels[i].Node), ("$title", aLevels[i].Title),
                ("$body", "（开发占位正文，W3 用内容管线产出并替换）"),
                ("$runnable", """{"lang":"c","code":"#include <stdio.h>\nint main(void){printf(\"TODO\");return 0;}","expected_output":"TODO"}"""),
                ("$front", "这关学了什么？"), ("$back", "待 W3 填充"), ("$now", now), ("$order", i + 1));
        }

        tx.Commit();
        Logging.Write("run.log", "种子数据已写入：2 章 / 30 关");
    }

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS chapter (
          id TEXT PRIMARY KEY,
          title TEXT NOT NULL,
          sort_order INTEGER NOT NULL
        );

        CREATE TABLE IF NOT EXISTS level (
          id TEXT PRIMARY KEY,
          chapter_id TEXT NOT NULL REFERENCES chapter(id),
          node TEXT NOT NULL UNIQUE,
          title TEXT NOT NULL,
          body_md TEXT NOT NULL,
          runnable_json TEXT NOT NULL,
          card_front TEXT NOT NULL,
          card_back TEXT NOT NULL,
          status TEXT NOT NULL DEFAULT 'draft',
          safety INTEGER NOT NULL DEFAULT 0,
          version INTEGER NOT NULL DEFAULT 1,
          published_at TEXT,
          retired_at TEXT,
          created_at TEXT NOT NULL,
          updated_at TEXT NOT NULL,
          sort_order INTEGER NOT NULL DEFAULT 0
        );

        CREATE TABLE IF NOT EXISTS level_source (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          level_id TEXT NOT NULL REFERENCES level(id),
          url TEXT NOT NULL,
          title TEXT NOT NULL,
          used_for TEXT NOT NULL,
          sort_order INTEGER NOT NULL DEFAULT 0
        );

        CREATE TABLE IF NOT EXISTS level_quiz (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          level_id TEXT NOT NULL REFERENCES level(id),
          question TEXT NOT NULL,
          options_json TEXT NOT NULL,
          answer INTEGER NOT NULL,
          sort_order INTEGER NOT NULL DEFAULT 0
        );

        CREATE TABLE IF NOT EXISTS problem (
          id TEXT PRIMARY KEY,
          title TEXT NOT NULL,
          difficulty TEXT NOT NULL,
          topics_json TEXT NOT NULL,
          statement_md TEXT NOT NULL,
          input_format TEXT NOT NULL DEFAULT '',
          output_format TEXT NOT NULL DEFAULT '',
          starter_json TEXT NOT NULL,
          source_type TEXT NOT NULL,
          origin_url TEXT,
          origin_note TEXT,
          status TEXT NOT NULL DEFAULT 'draft',
          created_at TEXT NOT NULL,
          updated_at TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS problem_test (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          problem_id TEXT NOT NULL REFERENCES problem(id),
          input TEXT NOT NULL,
          expected TEXT NOT NULL,
          is_edge INTEGER NOT NULL DEFAULT 0,
          sort_order INTEGER NOT NULL DEFAULT 0
        );

        CREATE TABLE IF NOT EXISTS problem_hint (
          problem_id TEXT NOT NULL REFERENCES problem(id),
          level INTEGER NOT NULL,
          text TEXT NOT NULL,
          PRIMARY KEY (problem_id, level)
        );

        CREATE TABLE IF NOT EXISTS progress_level (
          user_id TEXT NOT NULL,
          level_id TEXT NOT NULL,
          status TEXT NOT NULL,
          completed_at TEXT,
          PRIMARY KEY (user_id, level_id)
        );

        CREATE TABLE IF NOT EXISTS progress_problem (
          user_id TEXT NOT NULL,
          problem_id TEXT NOT NULL,
          status TEXT NOT NULL,
          attempts INTEGER NOT NULL DEFAULT 0,
          last_result TEXT,
          last_at TEXT,
          PRIMARY KEY (user_id, problem_id)
        );

        CREATE TABLE IF NOT EXISTS submission (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          user_id TEXT NOT NULL,
          problem_id TEXT NOT NULL,
          lang TEXT NOT NULL,
          code TEXT NOT NULL,
          status TEXT NOT NULL,
          failed_case INTEGER,
          duration_ms INTEGER,
          created_at TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS content_review (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          target_type TEXT NOT NULL,
          target_id TEXT NOT NULL,
          action TEXT NOT NULL,
          reject_tag TEXT,
          reviewer TEXT NOT NULL,
          note TEXT,
          created_at TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS daily_usage (
          user_id TEXT NOT NULL,
          day TEXT NOT NULL,
          active_sec INTEGER NOT NULL DEFAULT 0,
          levels_done INTEGER NOT NULL DEFAULT 0,
          problems_done INTEGER NOT NULL DEFAULT 0,
          PRIMARY KEY (user_id, day)
        );

        CREATE TABLE IF NOT EXISTS setting (
          user_id TEXT NOT NULL,
          key TEXT NOT NULL,
          value TEXT NOT NULL,
          PRIMARY KEY (user_id, key)
        );
        """;
}
