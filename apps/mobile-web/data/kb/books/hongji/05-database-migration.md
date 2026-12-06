所有学习数据都在一个 SQLite 文件里：默认 `%LOCALAPPDATA%\HongJiInn\hongji.db`，受限环境回退到程序目录 `data\`。`HONGJI_DB_PATH` 可覆盖路径（工作台/冒烟共用）。

## 关键表

| 表 | 用途 |
| --- | --- |
| `chapter` / `level` | 章节与关卡正文、可运行示例、状态 |
| `level_source` | 每关的来源（新 60 关每关 2 条） |
| `level_quiz` | 随堂题（旧关保留） |
| `problem` / `problem_test` / `problem_hint` | 题库、用例、4 级提示 |
| `progress_level` / `progress_problem` | 学习进度（按用户） |
| `submission` | 提交记录（判题） |
| `daily_usage` | 每日统计（可关） |
| `content_draft` / `content_review` | 内容工作台草稿/终审历史 |
| `setting` | 版本号与开关（`seed_content_version`、`stats_enabled` 等） |

## 内容版本与迁移

- `SeedContent.Version` 当前 **6**；`setting.seed_content_version` 记录已应用版本；
- 启动时 `MigrateContent`：
  - 旧 60 短关（c/algo/py/js）标 `retired`，**不删**正文/来源/随堂题；
  - 按 `v8.<c|py|js>.<01..20>` 幂等插入 60 个 approved 长课关 + 每关 2 条来源；
  - 旧 `progress_level` / `submission` 不动。
- 已终审（approved）的内容迁移会跳过，不覆盖人工审过的正文；
- 改 `SeedCourseContent` 后必须给 `SeedContent.Version` 加 1（或把测试库 `seed_content_version` 改回 5），否则不会刷新。

## 首启库怎么生成

`installer/make-seed-db.mjs` 从测试库复制一份，清掉使用痕迹：

- 保留：`chapter` / `level` / `level_source` / `level_quiz` / `problem` / `problem_test` / `problem_hint` / `setting`；
- 清空：`content_draft` / `content_review` / `progress_level` / `progress_problem` / `submission` / `daily_usage`；
- `VACUUM` 后约 1.25 MB（v0.8 的 60 长课 + 60 题）。

安装器只在 `hongji.db` 不存在时复制首启库；升级/卸载都不会删除学习数据。

## 做题记录

- 判题后写 `submission` + `progress_problem`；
- 首次通过当日 `daily_usage.problems_done + 1`；
- 今日页「最近错题」按题去重、按最近一次失败排序，最多 5 道；
- 清空学习进度只删 `progress_*` / `submission` / `daily_usage`，60 关与 60 题内容保留。

::: tip 备份
直接复制 `hongji.db` 即可。恢复时关掉应用再覆盖；不要只复制 `-wal` / `-shm` 文件。
:::

## 版本升级注意

- `seed_content_version` 与 `seed_problem_version` 各自独立；
- 题目迁移只刷新题目/用例/提示与来源字段，`submission`、`progress_problem` 保留；
- 旧关卡退役后其进度仍留在库里，但不再计入新 60 关统计；
- 测试库与正式库不要混用：冒烟默认写 `publish\data\hongji.db`，需要固定库时设 `HONGJI_DB_PATH`。
