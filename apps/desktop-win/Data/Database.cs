using Microsoft.Data.Sqlite;
using System.Text;
using System.Text.Json;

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
        EnsureProblemLangColumn(conn);
        EnsureProblemKindColumn(conn);
        EnsureLevelLeadColumn(conn);
        EnsureProgressQuizColumns(conn);
        EnsureLevelQuizWhyColumn(conn);
        Seed(conn);
        MigrateContent(conn);
        MigrateProblems(conn);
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
        // 测试 / 多库场景显式指定；smoke 与 W6 内容管线自检用得到
        var overridePath = Environment.GetEnvironmentVariable("HONGJI_DB_PATH");
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            var full = Path.GetFullPath(overridePath);
            var dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            return full;
        }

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
            WHERE l.status IN ('approved', 'published') AND (p.status IS NULL OR p.status != 'done')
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
            JOIN level l ON l.chapter_id = c.id AND l.status IN ('approved', 'published')
            LEFT JOIN progress_level p ON p.level_id = l.id AND p.user_id = $u
            ORDER BY c.sort_order, c.id, l.sort_order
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

    public sealed record LevelDetail(
        string Id, string Node, string Title, string ChapterTitle, string BodyMd, string RunnableJson, string LeadMd,
        string ChapterId)
    {
        /// <summary>W3 之前种下的占位正文；阅读器据此显示「开发占位」横幅。</summary>
        public bool IsPlaceholder => BodyMd.Contains("开发占位", StringComparison.Ordinal);
    }

    public sealed record LevelQuizInfo(int Order, string Question, List<string> Options, int Answer, string Why);

    public static LevelDetail? GetLevelDetail(string levelId)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT l.id, l.node, l.title, c.title, l.body_md, l.runnable_json, l.lead_md, c.id
            FROM level l
            JOIN chapter c ON c.id = l.chapter_id
            WHERE l.id = $id AND l.status IN ('approved', 'published')
            """;
        cmd.Parameters.AddWithValue("$id", levelId);
        using var r = cmd.ExecuteReader();
        return r.Read()
            ? new LevelDetail(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3),
                r.GetString(4), r.GetString(5), r.GetString(6), r.GetString(7))
            : null;
    }

    /// <summary>v0.11 阅读自测题；没有自测的关卡返回空列表。</summary>
    public static List<LevelQuizInfo> GetLevelQuiz(string levelId)
    {
        var list = new List<LevelQuizInfo>();
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT sort_order, question, options_json, answer, why
            FROM level_quiz
            WHERE level_id = $id
            ORDER BY sort_order, id
            """;
        cmd.Parameters.AddWithValue("$id", levelId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            List<string> options;
            try { options = JsonSerializer.Deserialize<List<string>>(r.GetString(2)) ?? []; }
            catch { options = []; }
            list.Add(new LevelQuizInfo(r.GetInt32(0), r.GetString(1), options, r.GetInt32(3), r.GetString(4)));
        }
        return list;
    }

    /// <summary>自测成绩：分数（-1 = 未测）与是否通过（≥2/3）。</summary>
    public static (int Score, bool Passed) GetLevelQuizState(string levelId)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT quiz_score, quiz_passed FROM progress_level WHERE user_id = $u AND level_id = $id";
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        cmd.Parameters.AddWithValue("$id", levelId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return (-1, false);
        return (r.GetInt32(0), r.GetInt32(1) != 0);
    }

    /// <summary>记一次自测成绩；分数更高才覆盖，避免重读后分数变低。</summary>
    public static void MarkLevelQuiz(string levelId, int score, int total)
    {
        var passed = total > 0 && score * 3 >= total * 2;
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO progress_level (user_id, level_id, status, completed_at, quiz_score, quiz_passed)
            VALUES ($u, $id, 'reading', NULL, $score, $passed)
            ON CONFLICT(user_id, level_id) DO UPDATE SET
              quiz_score = CASE WHEN $score > progress_level.quiz_score THEN $score ELSE progress_level.quiz_score END,
              quiz_passed = CASE WHEN $passed = 1 OR progress_level.quiz_passed = 1 THEN 1 ELSE 0 END
            """;
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        cmd.Parameters.AddWithValue("$id", levelId);
        cmd.Parameters.AddWithValue("$score", score);
        cmd.Parameters.AddWithValue("$passed", passed ? 1 : 0);
        cmd.ExecuteNonQuery();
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

        if (!alreadyDone && GetStatsEnabled(conn))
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
            WHERE l.status IN ('approved', 'published')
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

    /// <summary>
    /// 已完成关卡数。口径与学习页、导出明细一致：只统计现行（approved / published）关卡；
    /// 已归档（retired）旧关的 done 记录仍保留在 progress_level 中，但不计入完成数。
    /// </summary>
    public static int GetDoneLevelCount()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT COUNT(*)
            FROM progress_level p
            JOIN level l ON l.id = p.level_id
            WHERE p.user_id = $u
              AND p.status = 'done'
              AND l.status IN ('approved', 'published')
            """;
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public sealed record WrongProblem(string Id, string Title, string LastResult, int Attempts);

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

    /// <summary>
    /// 最近错题（PT-3 / PB-7）：最近 5 道失败/报错/超时的题，按题去重、按最近一次提交排序。
    /// 返回题目 id 供今日页点击直达题目详情。
    /// </summary>
    public static List<WrongProblem> GetRecentWrongProblems(int limit = 5)
    {
        var list = new List<WrongProblem>();
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT pr.id, pr.title,
                   (SELECT s2.status FROM submission s2
                    WHERE s2.user_id = $u AND s2.problem_id = s.problem_id
                      AND s2.status IN ('failed','error','timeout')
                    ORDER BY s2.created_at DESC, s2.id DESC LIMIT 1) AS last_status,
                   COUNT(*) AS attempts,
                   MAX(s.created_at) AS last_at
            FROM submission s
            JOIN problem pr ON pr.id = s.problem_id
            WHERE s.user_id = $u AND s.status IN ('failed','error','timeout')
            GROUP BY s.problem_id, pr.id, pr.title
            ORDER BY last_at DESC
            LIMIT $n
            """;
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        cmd.Parameters.AddWithValue("$n", limit);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new WrongProblem(
                r.GetString(0), r.GetString(1),
                r.IsDBNull(2) ? "failed" : r.GetString(2), r.GetInt32(3)));
        }
        return list;
    }

    // ===== 题集（W5 判题） =====

    public sealed record ProblemListItem(
        string Id, string Title, string Difficulty, string TopicsJson, string Progress, int CaseCount,
        string SourceType, string? OriginUrl, string Lang, string Kind, string[] Languages);

    public sealed record ProblemDetail(
        string Id, string Title, string Difficulty, string TopicsJson, string StatementMd,
        string InputFormat, string OutputFormat, string StarterJson, string SourceType,
        string? OriginUrl, string? OriginNote, string Progress, string Lang, string Kind);

    public sealed record ProblemVariantInfo(
        string Lang, string StarterCode, string ReferenceCode, string WrongCode, string[] Hints);

    public sealed record ProblemTestInfo(int Order, string Input, string Expected, bool IsEdge);

    public sealed record ProblemHintInfo(int Level, string Text);

    public sealed record ProblemStats(
        int Total, int Solved, int Original, int Adapted, int Easy, int Medium, int Hard,
        int CaseCount, int EdgeCaseCount);

    /// <summary>题集列表：只读已发布题目，附当前进度、用例数、分类与可用语言。</summary>
    public static List<ProblemListItem> GetProblems()
    {
        var list = new List<ProblemListItem>();
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT p.id, p.title, p.difficulty, p.topics_json,
                   COALESCE(pp.status, 'new') AS progress,
                   (SELECT COUNT(*) FROM problem_test t WHERE t.problem_id = p.id) AS cases,
                   p.source_type, p.origin_url, p.lang, p.kind,
                   (SELECT group_concat(pv.lang) FROM problem_variant pv WHERE pv.problem_id = p.id) AS langs
            FROM problem p
            LEFT JOIN progress_problem pp ON pp.problem_id = p.id AND pp.user_id = $u
            WHERE p.status = 'published'
            ORDER BY p.rowid
            """;
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new ProblemListItem(
                r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetInt32(5),
                r.GetString(6), r.IsDBNull(7) ? null : r.GetString(7), r.GetString(8), r.GetString(9),
                NormalizeLanguages(r.IsDBNull(10) ? string.Empty : r.GetString(10))));
        }
        return list;
    }

    /// <summary>v0.11：可用语言按 C / Python / JavaScript 固定顺序展示。</summary>
    public static string[] NormalizeLanguages(string commaSeparated)
    {
        var set = commaSeparated.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ordered = new List<string>();
        foreach (var lang in new[] { "c", "python", "javascript" })
        {
            if (set.Contains(lang)) ordered.Add(lang);
        }
        return ordered.ToArray();
    }

    public static List<string> GetProblemLanguages(string problemId)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT group_concat(lang) FROM problem_variant WHERE problem_id = $id
            """;
        cmd.Parameters.AddWithValue("$id", problemId);
        var raw = cmd.ExecuteScalar()?.ToString() ?? string.Empty;
        return NormalizeLanguages(raw).ToList();
    }

    public static ProblemVariantInfo? GetProblemVariant(string problemId, string lang)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT lang, starter_code, reference_code, wrong_code, hints_json
            FROM problem_variant
            WHERE problem_id = $id AND lower(lang) = lower($lang)
            """;
        cmd.Parameters.AddWithValue("$id", problemId);
        cmd.Parameters.AddWithValue("$lang", lang);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        string[] hints;
        try { hints = JsonSerializer.Deserialize<string[]>(r.GetString(4)) ?? []; }
        catch { hints = []; }
        return new ProblemVariantInfo(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), hints);
    }

    public static ProblemDetail? GetProblemDetail(string problemId, string? lang = null)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT p.id, p.title, p.difficulty, p.topics_json, p.statement_md,
                   p.input_format, p.output_format, p.starter_json, p.source_type,
                   p.origin_url, p.origin_note, COALESCE(pp.status, 'new') AS progress, p.lang, p.kind
            FROM problem p
            LEFT JOIN progress_problem pp ON pp.problem_id = p.id AND pp.user_id = $u
            WHERE p.id = $id AND p.status = 'published'
            """;
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        cmd.Parameters.AddWithValue("$id", problemId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;

        var id = r.GetString(0);
        var title = r.GetString(1);
        var difficulty = r.GetString(2);
        var topics = r.GetString(3);
        var statement = r.GetString(4);
        var inputFormat = r.GetString(5);
        var outputFormat = r.GetString(6);
        var nativeStarter = r.GetString(7);
        var sourceType = r.GetString(8);
        var originUrl = r.IsDBNull(9) ? null : r.GetString(9);
        var originNote = r.IsDBNull(10) ? null : r.GetString(10);
        var progress = r.GetString(11);
        var nativeLang = r.GetString(12);
        var kind = r.GetString(13);
        r.Close();

        var starterJson = nativeStarter;
        var effectiveLang = nativeLang;
        if (!string.IsNullOrWhiteSpace(lang) && !string.Equals(lang, nativeLang, StringComparison.OrdinalIgnoreCase))
        {
            var variant = GetProblemVariant(problemId, lang);
            if (variant is not null)
            {
                effectiveLang = variant.Lang;
                starterJson = JsonSerializer.Serialize(new { lang = variant.Lang, code = variant.StarterCode });
            }
        }

        return new ProblemDetail(
            id, title, difficulty, topics, statement, inputFormat, outputFormat, starterJson, sourceType,
            originUrl, originNote, progress, effectiveLang, kind);
    }

    public static List<ProblemTestInfo> GetProblemTests(string problemId)
    {
        var list = new List<ProblemTestInfo>();
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT sort_order, input, expected, is_edge
            FROM problem_test
            WHERE problem_id = $id
            ORDER BY sort_order, id
            """;
        cmd.Parameters.AddWithValue("$id", problemId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new ProblemTestInfo(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetInt32(3) != 0));
        }
        return list;
    }

    /// <summary>v0.11：按语言取提示；有变体时用变体的 4 级提示，否则回落到原语言的 problem_hint。</summary>
    public static List<ProblemHintInfo> GetProblemHints(string problemId, string? lang = null)
    {
        var list = new List<ProblemHintInfo>();
        if (!string.IsNullOrWhiteSpace(lang))
        {
            var variant = GetProblemVariant(problemId, lang);
            if (variant is not null && variant.Hints.Length > 0)
            {
                for (var i = 0; i < variant.Hints.Length; i++)
                    list.Add(new ProblemHintInfo(i + 1, variant.Hints[i]));
                return list;
            }
        }

        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT level, text FROM problem_hint WHERE problem_id = $id ORDER BY level";
        cmd.Parameters.AddWithValue("$id", problemId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new ProblemHintInfo(r.GetInt32(0), r.GetString(1)));
        return list;
    }

    public static ProblemStats GetProblemStats()
    {
        using var conn = Open();

        int Scalar(string sql)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            cmd.Parameters.AddWithValue("$u", DefaultUserId);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        int ScalarNoUser(string sql)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        return new ProblemStats(
            Total: ScalarNoUser("SELECT COUNT(*) FROM problem WHERE status = 'published'"),
            Solved: Scalar("""
                SELECT COUNT(*) FROM progress_problem pp
                JOIN problem p ON p.id = pp.problem_id
                WHERE pp.user_id = $u AND pp.status = 'solved' AND p.status = 'published'
                """),
            Original: ScalarNoUser("SELECT COUNT(*) FROM problem WHERE status = 'published' AND source_type = 'original'"),
            Adapted: ScalarNoUser("SELECT COUNT(*) FROM problem WHERE status = 'published' AND source_type = 'adapted'"),
            Easy: ScalarNoUser("SELECT COUNT(*) FROM problem WHERE status = 'published' AND difficulty = 'easy'"),
            Medium: ScalarNoUser("SELECT COUNT(*) FROM problem WHERE status = 'published' AND difficulty = 'medium'"),
            Hard: ScalarNoUser("SELECT COUNT(*) FROM problem WHERE status = 'published' AND difficulty = 'hard'"),
            CaseCount: ScalarNoUser("""
                SELECT COUNT(*) FROM problem_test t
                JOIN problem p ON p.id = t.problem_id WHERE p.status = 'published'
                """),
            EdgeCaseCount: ScalarNoUser("""
                SELECT COUNT(*) FROM problem_test t
                JOIN problem p ON p.id = t.problem_id
                WHERE p.status = 'published' AND t.is_edge = 1
                """));
    }

    public static string GetProblemProgress(string problemId)
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT status FROM progress_problem WHERE user_id = $u AND problem_id = $id";
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        cmd.Parameters.AddWithValue("$id", problemId);
        return cmd.ExecuteScalar()?.ToString() ?? "new";
    }

    /// <summary>写一次提交记录（结果页关掉后，「最近错题」还查得到）。</summary>
    public static long SaveSubmission(
        string problemId, string lang, string code, string status, int? failedCase, long durationMs)
    {
        using var conn = Open();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                INSERT INTO submission (user_id, problem_id, lang, code, status, failed_case, duration_ms, created_at)
                VALUES ($u, $p, $l, $c, $s, $f, $d, $now)
                """;
            cmd.Parameters.AddWithValue("$u", DefaultUserId);
            cmd.Parameters.AddWithValue("$p", problemId);
            cmd.Parameters.AddWithValue("$l", lang);
            cmd.Parameters.AddWithValue("$c", code);
            cmd.Parameters.AddWithValue("$s", status);
            cmd.Parameters.AddWithValue("$f", (object?)failedCase ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$d", durationMs);
            cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
            cmd.ExecuteNonQuery();
        }

        using var idCmd = conn.CreateCommand();
        idCmd.CommandText = "SELECT last_insert_rowid()";
        return Convert.ToInt64(idCmd.ExecuteScalar());
    }

    /// <summary>记录一次做题尝试；首次通过时 daily_usage.problems_done +1（PB-7）。</summary>
    public static void RecordProblemAttempt(string problemId, string resultStatus)
    {
        var wasSolved = GetProblemProgress(problemId) == "solved";
        var passed = resultStatus == "passed";
        var status = passed ? "solved" : "attempted";
        var now = DateTime.UtcNow.ToString("O");

        using var conn = Open();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                INSERT INTO progress_problem (user_id, problem_id, status, attempts, last_result, last_at)
                VALUES ($u, $p, $status, 1, $res, $now)
                ON CONFLICT(user_id, problem_id) DO UPDATE SET
                  attempts = progress_problem.attempts + 1,
                  last_result = $res,
                  last_at = $now,
                  status = CASE WHEN progress_problem.status = 'solved' THEN 'solved' ELSE $status END
                """;
            cmd.Parameters.AddWithValue("$u", DefaultUserId);
            cmd.Parameters.AddWithValue("$p", problemId);
            cmd.Parameters.AddWithValue("$status", status);
            cmd.Parameters.AddWithValue("$res", resultStatus);
            cmd.Parameters.AddWithValue("$now", now);
            cmd.ExecuteNonQuery();
        }

        if (passed && !wasSolved && GetStatsEnabled(conn))
        {
            using var bump = conn.CreateCommand();
            bump.CommandText = """
                UPDATE daily_usage SET problems_done = problems_done + 1
                WHERE user_id = $u AND day = $day
                """;
            bump.Parameters.AddWithValue("$u", DefaultUserId);
            bump.Parameters.AddWithValue("$day", DateTime.Now.ToString("yyyy-MM-dd"));
            bump.ExecuteNonQuery();
        }
    }

    /// <summary>已解决题目数（状态栏 / 题集统计）。</summary>
    public static int GetSolvedProblemCount()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT COUNT(*) FROM progress_problem pp
            JOIN problem p ON p.id = pp.problem_id
            WHERE pp.user_id = $u AND pp.status = 'solved' AND p.status = 'published'
            """;
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public static int GetProblemCount()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM problem WHERE status = 'published'";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    // ===== 设置 / 数据导出（W12） =====

    /// <summary>本地学习统计开关（AC-11：默认只存本地、不上传）。关闭后不再写 daily_usage。</summary>
    public static bool GetStatsEnabled()
    {
        using var conn = Open();
        return GetStatsEnabled(conn);
    }

    private static bool GetStatsEnabled(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT value FROM setting WHERE user_id = $u AND key = 'stats_enabled'";
        cmd.Parameters.AddWithValue("$u", DefaultUserId);
        var raw = cmd.ExecuteScalar()?.ToString();
        return raw != "0";
    }

    public static void SetStatsEnabled(bool enabled)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        SetSetting(conn, tx, "stats_enabled", enabled ? "1" : "0");
        tx.Commit();
        Logging.Write("run.log", $"学习统计开关: {(enabled ? "开" : "关")}");
    }

    /// <summary>
    /// 导出学习数据（AC-6 收窄：只做 Markdown）：概览、关卡进度、题目进度、最近提交、最近 14 天使用。
    /// 文件写到数据库同目录的 export\ 下，返回完整路径。
    /// </summary>
    public static string ExportMarkdown()
    {
        var sb = new StringBuilder();
        var now = DateTime.Now;
        var done = GetDoneLevelCount();
        var solved = GetSolvedProblemCount();
        var totalLevels = GetChaptersWithLevels().Sum(c => c.Levels.Count);
        var totalProblems = GetProblemCount();
        sb.AppendLine("# 红极客栈 · 学习记录");
        sb.AppendLine();
        sb.AppendLine($"> 导出时间：{now:yyyy-MM-dd HH:mm}（本机自用，数据不离开这台电脑）");
        sb.AppendLine();
        sb.AppendLine("## 概览");
        sb.AppendLine();
        sb.AppendLine($"- 关卡：完成 {done} / {totalLevels}");
        sb.AppendLine($"- 题目：通过 {solved} / {totalProblems}");
        sb.AppendLine($"- 连续学习：{GetStreakDays()} 天");
        sb.AppendLine();

        sb.AppendLine("## 关卡进度");
        sb.AppendLine();
        sb.AppendLine("| 章节 | 关卡 | 状态 | 完成时间 |");
        sb.AppendLine("| --- | --- | --- | --- |");
        using (var conn = Open())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT c.title, l.title, COALESCE(p.status, 'new'), p.completed_at
                FROM level l
                JOIN chapter c ON c.id = l.chapter_id
                LEFT JOIN progress_level p ON p.level_id = l.id AND p.user_id = $u
                WHERE l.status IN ('approved', 'published')
                ORDER BY c.sort_order, l.sort_order
                """;
            cmd.Parameters.AddWithValue("$u", DefaultUserId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var status = r.GetString(2) switch
                {
                    "done" => "✓ 完成",
                    "reading" => "◐ 进行中",
                    _ => "○ 未开始",
                };
                var completed = r.IsDBNull(3) ? "-" : FormatLocal(r.GetString(3));
                sb.AppendLine($"| {Escape(r.GetString(0))} | {Escape(r.GetString(1))} | {status} | {completed} |");
            }
        }
        sb.AppendLine();

        sb.AppendLine("## 题目进度");
        sb.AppendLine();
        sb.AppendLine("| 题目 | 状态 | 尝试次数 | 最近一次 |");
        sb.AppendLine("| --- | --- | --- | --- |");
        using (var conn = Open())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT p.title, COALESCE(pp.status, 'new'), COALESCE(pp.attempts, 0), pp.last_at
                FROM problem p
                LEFT JOIN progress_problem pp ON pp.problem_id = p.id AND pp.user_id = $u
                WHERE p.status = 'published'
                ORDER BY p.rowid
                """;
            cmd.Parameters.AddWithValue("$u", DefaultUserId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var status = r.GetString(1) switch
                {
                    "solved" => "✓ 已解决",
                    "attempted" => "◐ 尝试过",
                    _ => "○ 未开始",
                };
                var last = r.IsDBNull(3) ? "-" : FormatLocal(r.GetString(3));
                sb.AppendLine($"| {Escape(r.GetString(0))} | {status} | {r.GetInt32(2)} | {last} |");
            }
        }
        sb.AppendLine();

        sb.AppendLine("## 最近提交");
        sb.AppendLine();
        sb.AppendLine("| 时间 | 题目 | 结果 | 首个失败用例 | 耗时 |");
        sb.AppendLine("| --- | --- | --- | --- | --- |");
        using (var conn = Open())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT s.created_at, p.title, s.status, s.failed_case, s.duration_ms
                FROM submission s
                JOIN problem p ON p.id = s.problem_id
                WHERE s.user_id = $u
                ORDER BY s.id DESC
                LIMIT 20
                """;
            cmd.Parameters.AddWithValue("$u", DefaultUserId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var failed = r.IsDBNull(3) ? "-" : $"#{r.GetInt32(3)}";
                sb.AppendLine($"| {FormatLocal(r.GetString(0))} | {Escape(r.GetString(1))} | {r.GetString(2)} | {failed} | {r.GetInt64(4)} ms |");
            }
        }
        sb.AppendLine();

        sb.AppendLine("## 最近 14 天使用");
        sb.AppendLine();
        sb.AppendLine("| 日期 | 学习秒数 | 完成关卡 | 完成题目 |");
        sb.AppendLine("| --- | --- | --- | --- |");
        using (var conn = Open())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT day, active_sec, levels_done, problems_done
                FROM daily_usage
                WHERE user_id = $u
                ORDER BY day DESC
                LIMIT 14
                """;
            cmd.Parameters.AddWithValue("$u", DefaultUserId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                sb.AppendLine($"| {r.GetString(0)} | {r.GetInt32(1)} | {r.GetInt32(2)} | {r.GetInt32(3)} |");
            }
        }

        var dir = Path.Combine(Path.GetDirectoryName(DbPath) ?? AppContext.BaseDirectory, "export");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"hongji-{now:yyyyMMdd-HHmmss}.md");
        File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
        Logging.Write("run.log", $"学习数据已导出: {file} ({sb.Length} 字符)");
        return file;
    }

    /// <summary>清空学习进度（AC 设置页「清空数据」）：只删进度/提交/统计，不删关卡与题库内容。</summary>
    public static (int Levels, int Problems, int Submissions, int Days) ClearLearningProgress()
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();

        int Delete(string sql)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            cmd.Parameters.AddWithValue("$u", DefaultUserId);
            return cmd.ExecuteNonQuery();
        }

        var levels = Delete("DELETE FROM progress_level WHERE user_id = $u");
        var problems = Delete("DELETE FROM progress_problem WHERE user_id = $u");
        var submissions = Delete("DELETE FROM submission WHERE user_id = $u");
        var days = Delete("DELETE FROM daily_usage WHERE user_id = $u");
        tx.Commit();
        Logging.Write("run.log",
            $"清空学习进度: levels={levels} problems={problems} submissions={submissions} days={days}");
        return (levels, problems, submissions, days);
    }

    private static string FormatLocal(string iso)
    {
        return DateTime.TryParse(iso, out var parsed) ? parsed.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : iso;
    }

    private static string Escape(string text) => text.Replace("|", "\\|");

    // ===== 内容工作台（W6） =====

    public sealed record ContentDraftStats(int Pending, int Approved, int Rejected);

    /// <summary>W6 工作台的草稿数：只读展示，写入由 127.0.0.1 的 Node 工作台负责。</summary>
    public static ContentDraftStats GetContentDraftStats()
    {
        using var conn = Open();

        int Count(string status)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM content_draft WHERE status = $s";
            cmd.Parameters.AddWithValue("$s", status);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        return new ContentDraftStats(Count("draft"), Count("approved"), Count("rejected"));
    }

    /// <summary>已通过人工终审的关卡数（v0.7：approved 客户端可见）。</summary>
    public static int GetApprovedLevelCount()
    {
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM level WHERE status = 'approved'";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static void TouchDailyUsage(SqliteConnection conn)
    {
        if (!GetStatsEnabled(conn)) return;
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

        var levels = new List<(string Id, string Node, string Title, string Status)>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT id, node, title, status FROM level";
            using var r = cmd.ExecuteReader();
            while (r.Read()) levels.Add((r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3)));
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
        var approvedSkipped = 0;
        foreach (var (id, node, title, status) in levels)
        {
            // 已终审 / 已发布 / 已归档的关卡是正式内容，种子升级不能把正文覆盖回占位。
            // （v0.11 修正：之前只跳过 approved，会把 retired 的旧短关正文冲成占位。）
            if (status is "approved" or "published" or "retired")
            {
                approvedSkipped++;
                continue;
            }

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

        // W13：Python 章（15 关）随内容版本 4 插入。已存在的关不覆盖（只看 id，幂等）。
        Exec("INSERT OR IGNORE INTO chapter (id, title, sort_order) VALUES ($id, $title, $sort)",
            ("$id", SeedPythonContent.ChapterId),
            ("$title", SeedPythonContent.ChapterTitle),
            ("$sort", SeedPythonContent.ChapterSort));

        var pythonInserted = 0;
        for (var i = 0; i < SeedPythonContent.Levels.Length; i++)
        {
            var level = SeedPythonContent.Levels[i];
            var exists = false;
            using (var check = conn.CreateCommand())
            {
                check.Transaction = tx;
                check.CommandText = "SELECT COUNT(*) FROM level WHERE id = $id";
                check.Parameters.AddWithValue("$id", level.Id);
                exists = Convert.ToInt64(check.ExecuteScalar()) > 0;
            }
            if (exists) continue;

            Exec("""
                INSERT INTO level (id, chapter_id, node, title, body_md, runnable_json, card_front, card_back,
                                   status, safety, version, published_at, created_at, updated_at, sort_order)
                VALUES ($id, $chapter, $node, $title, $body, $runnable, $front, $back,
                        'approved', 0, 1, $now, $now, $now, $order)
                """,
                ("$id", level.Id),
                ("$chapter", SeedPythonContent.ChapterId),
                ("$node", level.Node),
                ("$title", level.Title),
                ("$body", level.BodyMd),
                ("$runnable", SeedPythonContent.RunnableJson(level.Code, level.ExpectedOutput)),
                ("$front", level.Title),
                ("$back", level.CardBack),
                ("$now", now),
                ("$order", i + 1));

            for (var s = 0; s < level.Sources.Length; s++)
            {
                var source = level.Sources[s];
                Exec("""
                    INSERT INTO level_source (level_id, url, title, used_for, sort_order)
                    VALUES ($id, $url, $title, $used, $order)
                    """,
                    ("$id", level.Id), ("$url", source.Url), ("$title", source.Title),
                    ("$used", source.UsedFor), ("$order", s + 1));
            }
            pythonInserted++;
        }

        // W14：JavaScript 章（15 关）随内容版本 5 插入。已存在的关不覆盖（只看 id，幂等）。
        Exec("INSERT OR IGNORE INTO chapter (id, title, sort_order) VALUES ($id, $title, $sort)",
            ("$id", SeedJavaScriptContent.ChapterId),
            ("$title", SeedJavaScriptContent.ChapterTitle),
            ("$sort", SeedJavaScriptContent.ChapterSort));

        var jsInserted = 0;
        for (var i = 0; i < SeedJavaScriptContent.Levels.Length; i++)
        {
            var level = SeedJavaScriptContent.Levels[i];
            var exists = false;
            using (var check = conn.CreateCommand())
            {
                check.Transaction = tx;
                check.CommandText = "SELECT COUNT(*) FROM level WHERE id = $id";
                check.Parameters.AddWithValue("$id", level.Id);
                exists = Convert.ToInt64(check.ExecuteScalar()) > 0;
            }
            if (exists) continue;

            Exec("""
                INSERT INTO level (id, chapter_id, node, title, body_md, runnable_json, card_front, card_back,
                                   status, safety, version, published_at, created_at, updated_at, sort_order)
                VALUES ($id, $chapter, $node, $title, $body, $runnable, $front, $back,
                        'approved', 0, 1, $now, $now, $now, $order)
                """,
                ("$id", level.Id),
                ("$chapter", SeedJavaScriptContent.ChapterId),
                ("$node", level.Node),
                ("$title", level.Title),
                ("$body", level.BodyMd),
                ("$runnable", SeedJavaScriptContent.RunnableJson(level.Code, level.ExpectedOutput)),
                ("$front", level.Title),
                ("$back", level.CardBack),
                ("$now", now),
                ("$order", i + 1));

            for (var s = 0; s < level.Sources.Length; s++)
            {
                var source = level.Sources[s];
                Exec("""
                    INSERT INTO level_source (level_id, url, title, used_for, sort_order)
                    VALUES ($id, $url, $title, $used, $order)
                    """,
                    ("$id", level.Id), ("$url", source.Url), ("$title", source.Title),
                    ("$used", source.UsedFor), ("$order", s + 1));
            }
            jsInserted++;
        }

        // v0.8：三语言 × 20 章长课。旧短关标记 retired（不删内容、保留做题进度），新关用 v8.* id 幂等插入。
        var retired = 0;
        using (var retire = conn.CreateCommand())
        {
            retire.Transaction = tx;
            retire.CommandText = """
                UPDATE level
                SET status = 'retired', updated_at = $now
                WHERE chapter_id IN ('c', 'algo', 'py', 'js')
                  AND status IN ('approved', 'published')
                  AND id NOT LIKE 'v8.%'
                """;
            retire.Parameters.AddWithValue("$now", now);
            retired = retire.ExecuteNonQuery();
        }

        var courseInserted = 0;
        foreach (var chapter in SeedCourseContent.Chapters)
        {
            var id = SeedCourseContent.LevelId(chapter);
            var title = $"第{chapter.Index:00}章 {chapter.Title}";
            Exec("""
                INSERT INTO level (id, chapter_id, node, title, body_md, runnable_json, card_front, card_back,
                                   status, safety, version, published_at, created_at, updated_at, sort_order)
                VALUES ($id, $chapter, $node, $title, $body, $runnable, $front, $back,
                        'approved', 0, 1, $now, $now, $now, $order)
                ON CONFLICT(id) DO UPDATE SET
                  chapter_id = excluded.chapter_id,
                  node = excluded.node,
                  title = excluded.title,
                  body_md = excluded.body_md,
                  runnable_json = excluded.runnable_json,
                  card_front = excluded.card_front,
                  card_back = excluded.card_back,
                  status = 'approved',
                  updated_at = excluded.updated_at,
                  sort_order = excluded.sort_order
                """,
                ("$id", id),
                ("$chapter", chapter.ChapterId),
                ("$node", id),
                ("$title", title),
                ("$body", chapter.BodyMd),
                ("$runnable", SeedCourseContent.RunnableJson(chapter)),
                ("$front", chapter.Title),
                ("$back", chapter.Summary),
                ("$now", now),
                ("$order", chapter.Index));

            Exec("DELETE FROM level_source WHERE level_id = $id", ("$id", id));
            for (var s = 0; s < chapter.Sources.Length; s++)
            {
                var source = chapter.Sources[s];
                Exec("""
                    INSERT INTO level_source (level_id, url, title, used_for, sort_order)
                    VALUES ($id, $url, $title, $used, $order)
                    """,
                    ("$id", id), ("$url", source.Url), ("$title", source.Title),
                    ("$used", source.UsedFor), ("$order", s + 1));
            }
            courseInserted++;
        }

        // v0.9：fstudy 其余 9 个方向作为「阅读型关卡」接入学习路径（无 runnable_json）。
        // 章节 sort_order 4..12；关卡 id v9.<book>.<nn>；阅读后由 LevelPage 的「标记已读」完成。
        // v0.11：每关补导读 lead_md + 3 道自测（level_quiz），和知识库原文区分开。
        var readingChapters = 0;
        var readingLevels = 0;
        var readingQuizzes = 0;
        Exec("DELETE FROM level_quiz");
        foreach (var chapter in SeedReadingContent.Chapters)
        {
            Exec("""
                INSERT INTO chapter (id, title, sort_order) VALUES ($id, $title, $sort)
                ON CONFLICT(id) DO UPDATE SET title = excluded.title, sort_order = excluded.sort_order
                """,
                ("$id", chapter.Id), ("$title", chapter.Title), ("$sort", chapter.SortOrder));
            readingChapters++;
            foreach (var level in chapter.Levels)
            {
                var guide = SeedReadingGuides.Find(level.Id);
                Exec("""
                    INSERT INTO level (id, chapter_id, node, title, body_md, runnable_json, card_front, card_back,
                                       status, safety, version, published_at, created_at, updated_at, sort_order, lead_md)
                    VALUES ($id, $chapter, $node, $title, $body, '', $front, $back,
                            'approved', 0, 1, $now, $now, $now, $order, $lead)
                    ON CONFLICT(id) DO UPDATE SET
                      chapter_id = excluded.chapter_id,
                      node = excluded.node,
                      title = excluded.title,
                      body_md = excluded.body_md,
                      runnable_json = '',
                      card_front = excluded.card_front,
                      card_back = excluded.card_back,
                      status = 'approved',
                      updated_at = excluded.updated_at,
                      sort_order = excluded.sort_order,
                      lead_md = excluded.lead_md
                    """,
                    ("$id", level.Id), ("$chapter", chapter.Id), ("$node", level.Id),
                    ("$title", level.Title), ("$body", level.BodyMd),
                    ("$front", level.Title), ("$back", level.Summary),
                    ("$lead", guide?.LeadMd ?? string.Empty),
                    ("$now", now), ("$order", level.Index));
                readingLevels++;

                Exec("DELETE FROM level_quiz WHERE level_id = $id", ("$id", level.Id));
                if (guide is not null)
                {
                    for (var q = 0; q < guide.Quizzes.Length; q++)
                    {
                        var quiz = guide.Quizzes[q];
                        Exec("""
                            INSERT INTO level_quiz (level_id, question, options_json, answer, why, sort_order)
                            VALUES ($id, $question, $options, $answer, $why, $order)
                            """,
                            ("$id", level.Id), ("$question", quiz.Question),
                            ("$options", JsonSerializer.Serialize(quiz.Options)),
                            ("$answer", quiz.Answer), ("$why", quiz.Why), ("$order", q + 1));
                        readingQuizzes++;
                    }
                }
            }
        }

        SetSetting(conn, tx, "seed_content_version", SeedContent.Version.ToString());
        tx.Commit();
        Logging.Write("run.log",
            $"种子内容已升级到 v{SeedContent.Version}: 演示关 {demoCount} / 占位 {levels.Count - demoCount - approvedSkipped} / " +
            $"跳过已发布 {approvedSkipped} / 新增 Python 关 {pythonInserted} / 新增 JavaScript 关 {jsInserted} / " +
            $"归档旧短关 {retired} / 写入长课 {courseInserted} / " +
            $"阅读章节 {readingChapters} / 阅读关 {readingLevels} / 自测 {readingQuizzes}");
    }

    /// <summary>
    /// 题库迁移（W5 起）：按 setting.seed_problem_version 判断是否需要写入/刷新。
    /// 只刷新题目、用例、提示；submission 与 progress_problem 不动（做题记录不能丢）。
    /// W9 起一次写入 30 题（原创 18 + 改编 12），并补 source_type/origin_url/origin_note；
    /// W13 追加 Python 15 题、W14 追加 JavaScript 15 题，现共 60 题。
    /// </summary>
    private static void MigrateProblems(SqliteConnection conn)
    {
        var current = GetSettingInt(conn, "seed_problem_version");
        if (current >= SeedProblems.Version) return;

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

        var testCount = 0;
        var variantCount = 0;
        foreach (var sample in SeedProblems.Samples)
        {
            Exec("""
                INSERT INTO problem (id, title, difficulty, topics_json, statement_md, input_format, output_format,
                                     starter_json, source_type, origin_url, origin_note, status, created_at, updated_at, lang, kind)
                VALUES ($id, $title, $difficulty, $topics, $statement, $input, $output,
                        $starter, $sourceType, $originUrl, $originNote, 'published', $now, $now, $lang, $kind)
                ON CONFLICT(id) DO UPDATE SET
                  title = excluded.title,
                  difficulty = excluded.difficulty,
                  topics_json = excluded.topics_json,
                  statement_md = excluded.statement_md,
                  input_format = excluded.input_format,
                  output_format = excluded.output_format,
                  starter_json = excluded.starter_json,
                  source_type = excluded.source_type,
                  origin_url = excluded.origin_url,
                  origin_note = excluded.origin_note,
                  status = 'published',
                  updated_at = excluded.updated_at,
                  lang = excluded.lang,
                  kind = excluded.kind
                """,
                ("$id", sample.Id), ("$title", sample.Title), ("$difficulty", sample.Difficulty),
                ("$topics", SeedProblems.TopicsJson(sample)), ("$statement", sample.StatementMd),
                ("$input", sample.InputFormat), ("$output", sample.OutputFormat),
                ("$starter", SeedProblems.StarterJson(sample)),
                ("$sourceType", sample.SourceType),
                ("$originUrl", (object?)sample.OriginUrl ?? DBNull.Value),
                ("$originNote", (object?)sample.OriginNote ?? DBNull.Value),
                ("$lang", sample.Lang),
                ("$kind", SeedProblems.KindOf(sample.Id)),
                ("$now", now));

            Exec("DELETE FROM problem_test WHERE problem_id = $id", ("$id", sample.Id));
            for (var i = 0; i < sample.Tests.Length; i++)
            {
                var test = sample.Tests[i];
                Exec("""
                    INSERT INTO problem_test (problem_id, input, expected, is_edge, sort_order)
                    VALUES ($id, $input, $expected, $edge, $order)
                    """,
                    ("$id", sample.Id), ("$input", test.Input), ("$expected", test.Expected),
                    ("$edge", test.IsEdge ? 1 : 0), ("$order", i + 1));
                testCount++;
            }

            Exec("DELETE FROM problem_hint WHERE problem_id = $id", ("$id", sample.Id));
            for (var i = 0; i < sample.Hints.Length && i < 4; i++)
            {
                Exec("""
                    INSERT INTO problem_hint (problem_id, level, text)
                    VALUES ($id, $level, $text)
                    """,
                    ("$id", sample.Id), ("$level", i + 1), ("$text", sample.Hints[i]));
            }

            // v0.11：三种语言各一份起手/参考/错解；原语言来自 Sample，其余来自 SeedProblemVariants。
            Exec("DELETE FROM problem_variant WHERE problem_id = $id", ("$id", sample.Id));
            Exec("""
                INSERT INTO problem_variant (problem_id, lang, starter_code, reference_code, wrong_code, hints_json)
                VALUES ($id, $lang, $starter, $reference, $wrong, $hints)
                """,
                ("$id", sample.Id), ("$lang", sample.Lang),
                ("$starter", sample.StarterCode), ("$reference", sample.ReferenceCode),
                ("$wrong", sample.WrongCode), ("$hints", JsonSerializer.Serialize(sample.Hints)));
            variantCount++;

            foreach (var variant in SeedProblems.Variants.Where(v =>
                         string.Equals(v.ProblemId, sample.Id, StringComparison.Ordinal)))
            {
                Exec("""
                    INSERT INTO problem_variant (problem_id, lang, starter_code, reference_code, wrong_code, hints_json)
                    VALUES ($id, $lang, $starter, $reference, $wrong, $hints)
                    """,
                    ("$id", sample.Id), ("$lang", variant.Lang),
                    ("$starter", variant.StarterCode), ("$reference", variant.ReferenceCode),
                    ("$wrong", variant.WrongCode), ("$hints", JsonSerializer.Serialize(variant.Hints)));
                variantCount++;
            }
        }

        SetSetting(conn, tx, "seed_problem_version", SeedProblems.Version.ToString());
        tx.Commit();
        var original = SeedProblems.Samples.Count(s => s.SourceType == "original");
        var adapted = SeedProblems.Samples.Count(s => s.SourceType == "adapted");
        Logging.Write("run.log",
            $"题库已写入 v{SeedProblems.Version}: {SeedProblems.Samples.Length} 题 / {testCount} 用例 / {variantCount} 个语言变体" +
            $"（原创 {original} / 改编 {adapted}）");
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

    /// <summary>W13：老库补 problem.lang 列（新库建表时已包含）。</summary>
    private static void EnsureProblemLangColumn(SqliteConnection conn)
    {
        if (ColumnExists(conn, "problem", "lang")) return;
        using var alter = conn.CreateCommand();
        alter.CommandText = "ALTER TABLE problem ADD COLUMN lang TEXT NOT NULL DEFAULT 'c'";
        alter.ExecuteNonQuery();
        Logging.Write("run.log", "problem 表已补 lang 列（W13 Python 题库）");
    }

    /// <summary>v0.11：题目标记算法题 / 解法题。</summary>
    private static void EnsureProblemKindColumn(SqliteConnection conn)
    {
        if (ColumnExists(conn, "problem", "kind")) return;
        using var alter = conn.CreateCommand();
        alter.CommandText = "ALTER TABLE problem ADD COLUMN kind TEXT NOT NULL DEFAULT 'algorithm'";
        alter.ExecuteNonQuery();
        Logging.Write("run.log", "problem 表已补 kind 列（v0.11 算法/解法分类）");
    }

    /// <summary>v0.11：阅读型关卡的导读正文。</summary>
    private static void EnsureLevelLeadColumn(SqliteConnection conn)
    {
        if (ColumnExists(conn, "level", "lead_md")) return;
        using var alter = conn.CreateCommand();
        alter.CommandText = "ALTER TABLE level ADD COLUMN lead_md TEXT NOT NULL DEFAULT ''";
        alter.ExecuteNonQuery();
        Logging.Write("run.log", "level 表已补 lead_md 列（v0.11 阅读导读）");
    }

    /// <summary>v0.11：阅读自测成绩（-1 = 未测，≥2/3 视为通过）。</summary>
    private static void EnsureProgressQuizColumns(SqliteConnection conn)
    {
        if (!ColumnExists(conn, "progress_level", "quiz_score"))
        {
            using var alter = conn.CreateCommand();
            alter.CommandText = "ALTER TABLE progress_level ADD COLUMN quiz_score INTEGER NOT NULL DEFAULT -1";
            alter.ExecuteNonQuery();
            Logging.Write("run.log", "progress_level 表已补 quiz_score 列（v0.11 阅读自测）");
        }
        if (!ColumnExists(conn, "progress_level", "quiz_passed"))
        {
            using var alter = conn.CreateCommand();
            alter.CommandText = "ALTER TABLE progress_level ADD COLUMN quiz_passed INTEGER NOT NULL DEFAULT 0";
            alter.ExecuteNonQuery();
            Logging.Write("run.log", "progress_level 表已补 quiz_passed 列（v0.11 阅读自测）");
        }
    }

    /// <summary>v0.11：自测题答案解释。</summary>
    private static void EnsureLevelQuizWhyColumn(SqliteConnection conn)
    {
        if (ColumnExists(conn, "level_quiz", "why")) return;
        using var alter = conn.CreateCommand();
        alter.CommandText = "ALTER TABLE level_quiz ADD COLUMN why TEXT NOT NULL DEFAULT ''";
        alter.ExecuteNonQuery();
        Logging.Write("run.log", "level_quiz 表已补 why 列（v0.11 自测解析）");
    }

    private static bool ColumnExists(SqliteConnection conn, string table, string column)
    {
        using var info = conn.CreateCommand();
        info.CommandText = $"PRAGMA table_info({table})";
        using var r = info.ExecuteReader();
        while (r.Read())
        {
            if (string.Equals(r.GetString(1), column, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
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
          sort_order INTEGER NOT NULL DEFAULT 0,
          lead_md TEXT NOT NULL DEFAULT ''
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
          why TEXT NOT NULL DEFAULT '',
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
          updated_at TEXT NOT NULL,
          lang TEXT NOT NULL DEFAULT 'c',
          kind TEXT NOT NULL DEFAULT 'algorithm'
        );

        CREATE TABLE IF NOT EXISTS problem_variant (
          problem_id TEXT NOT NULL REFERENCES problem(id),
          lang TEXT NOT NULL,
          starter_code TEXT NOT NULL,
          reference_code TEXT NOT NULL,
          wrong_code TEXT NOT NULL,
          hints_json TEXT NOT NULL,
          PRIMARY KEY (problem_id, lang)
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
          quiz_score INTEGER NOT NULL DEFAULT -1,
          quiz_passed INTEGER NOT NULL DEFAULT 0,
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

        CREATE TABLE IF NOT EXISTS content_draft (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          target_level_id TEXT NOT NULL REFERENCES level(id),
          status TEXT NOT NULL DEFAULT 'draft',
          provider TEXT NOT NULL DEFAULT '',
          model TEXT NOT NULL DEFAULT '',
          payload_json TEXT NOT NULL,
          gate_json TEXT NOT NULL,
          similarity REAL NOT NULL DEFAULT 0,
          created_at TEXT NOT NULL,
          updated_at TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS idx_content_draft_status ON content_draft(status, updated_at DESC);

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
