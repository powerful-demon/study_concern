# packages/content · 内容

首版这里的「内容管线」已经从原型（`m0/a3-llm-level/`）落成可运行的工作台：
**`services/admin/`（W6，127.0.0.1:8080/admin）**。本目录保留契约与后续脚本位置。

## 首版管线（v0.7 CB-1~CB-8 收窄版）

```
人工粘贴 URL ─→ 抓标题/摘要 ─→ 填 3 条要点 ─→ 生成关卡草稿
      ─→ 闸 1：契约检查 + 真编译 + 真运行 + 输出逐字比对 + 相似度近似
      ─→ 闸 2：claims.verified_by / 来源 人工点开确认
      ─→ 闸 3：工作台 通过 / 退回 / 稍后
      ─→ 通过：level.status = approved（v0.7：客户端可见；无跳过/批量/直接发布）
```

实现见 [`services/admin/README.md`](../../services/admin/README.md)：

- 采集：`robots.txt` + 单域名 ≤1 req/s + UA `HongJiInn/0.1`，只存标题/摘要/站点；
- 生成：OpenAI 兼容协议（默认 DeepSeek），输出符合 6.6.5 契约；
- 闸 1：C 代码优先 Docker（LB-4 参数），不可用时显式降级本机 gcc；
- 终审：没有批量通过，退回必须用固定 6 标签。

## 为什么不做自动发现（A1 实测）

- 掘金标签页是 SPA，HTML 里没有文章列表；文章页也不带标签；
- 按标签枚举只能调非官方接口，官方公告明确禁止；
- 最新流里 C/算法内容只占 1–3%，靠它凑 30 关不现实。

所以首版**以 CB-12 人工粘贴为主入口**，采集器只做低量辅助（≤1 req/s、UA `HongJiInn/0.1`、不做定时任务）。

## 内容规模（v0.7）

- 30 关：C 15 + 算法 15（排布见 `docs/需求文档-v0.7.md` 4.5）
- 30 题：原创 18 + 改编 12（原创 ≥60%）

## 之后放什么

| 文件/目录 | 内容 |
| --- | --- |
| `levels/*.json` | 已发布的关卡（符合 `contracts/level.schema.json`） |
| `problems/*.json` | 题库（符合 `contracts/problem.schema.json`） |
| `scripts/` | 批量生成、质检、导入脚本（从 W6 工作台与 `m0/a3-llm-level` 迁移） |

> 首版**不做**多源聚合、全文相似度、定时采集；这些进 v1。
