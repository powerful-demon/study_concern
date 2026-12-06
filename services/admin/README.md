# services/admin · 内容工作台（W6）

本机内容生产工作台：**只监听 `127.0.0.1:8080`**，浏览器打开 `/admin`，免登录。
按 v0.7 CB-1~CB-8 收窄版实现：人工粘贴来源 → 填 3 条要点 → 生成草稿 → 闸 1 真编译 → 人工核对 → 通过 / 退回 / 稍后。

W6 状态：**真实 DeepSeek 生成已跑通**。`c.var-02` 从粘贴 GNU C 手册来源到终审通过：
生成 3.5–4.0 s、闸 1 16/16、正文 575 字、来源 2 条，桌面端 `approved=1` 可见（沙箱测试库
`apps/desktop-win/.../publish/data/hongji.db`）。第一版因「开头没说清学完能做什么 / sources 没覆盖第 2 条 claim」
按「讲得太浅」退回，随后收紧了提示词。

W7（进行中）：`c.type-01`「整型的取值范围」已按同一流程终审通过（approved, version 2, 正文 336 字、
3 来源、2 claims、闸 1 16/16），桌面 smoke `approved=2`。过程：第 3 号草稿 834 字按「太长」退回；
第 4 号草稿闸 1 16/16，但把有符号溢出教成「回绕」并拿 `INT_MAX + 1` 出题，按「事实存疑」退回
（GNU `Signed-Overflow` 明确说有符号溢出是未定义行为）；第 5 号通过。提示词已加固：
正文不要重复 `runnable` 的完整程序，反例代码片段 ≤4 行，600 字上限包含代码块。

`c.type-02`「字符与字符串的区别」：来源 GNU 手册 Character Constants + String Constants，
生成 3.0 s、闸 1 16/16（真编译输出逐字一致）、正文 465 字、2 来源 2 claims、相似度 0.4%，
一次通过；桌面 smoke `approved=3`、`level-reader id=c.type-02 正文=465字 代码=421字 来源=2`。

`c.op-01`「算术运算与取模」：来源 GNU 手册 Division and Remainder + cppreference Arithmetic operators，
生成 3.9 s、闸 1 16/16、正文 462 字、2 来源 2 claims、相似度 0%；一次通过
（向零截断、`-16%3=-1`、`16%-3=1`、除零未定义、判偶 `n%2==0`）；桌面 smoke `approved=4`、
`level-reader id=c.op-01 正文=462字 代码=520字 来源=2`。

`c.op-02`…`c.pointer-01` 10 关（C 章收尾）：全部闸 1 16/16、终审 approved；正文 339–446 字、来源 2–4 条。
其中 6 份草稿被退回：`c.loop-01` 2 份（反例不会死循环、正文超长且 quiz 返回对象）、`c.array-02` 1 份
（示例从 stdin 读数据，闸 1 真运行时输出不一致）、`c.func-02` 2 份（claim 链接不可核对、两条来源重复
同一 URL）、`c.pointer-01` 1 份（来源链接拼成 `html-node`）。桌面 smoke `approved=14`、
`level-reader id=c.pointer-01 正文=400字 代码=384字 来源=2`、`SMOKE PASS`。

`algo.complexity-02`…`algo.hash-04` 14 关（算法章）：全部闸 1 16/16、终审 approved；正文 290–561 字、
来源各 2 条。来源用 man7 的 `queue(7)` / `hsearch(3)` / `memmove(3)` / `bsearch(3)`、kernel 环形缓冲区文档、
cppreference 容器页（`en.cppreference.com` 对脚本 403 时按 CB-12 手动填标题/摘要，不绕过）。7 份草稿退回：
`algo.array-03`（来源重复 + 反例其实会命中）、`algo.list-02`（来源重复）、`algo.list-03`（相遇点手算成 n3，
实际 n4）、`algo.queue-03`（示例依赖 stdin）、`algo.hash-03`（正文 604 字超长）、`algo.hash-04` 2 份
（h 计数错、越界注释错）。桌面 smoke `approved=28`、
`level-reader id=algo.hash-04 正文=536字 代码=356字 来源=2`、`SMOKE PASS`。

`c.var-01`、`algo.complexity-01` 补终审：两关都用 cppreference 页面（脚本抓取 403，按 CB-12 手动填标题/摘要）。
`c.var-01` 来源 Declarations + Initialization，正文 272 字；`algo.complexity-01` 来源 std::sort + std::vector，
正文 435 字。均闸 1 16/16、approved（version 2）。桌面 smoke `approved=30`（`approvedDrafts=30 rejected=16`）、
`level-reader id=algo.complexity-01 正文=435字 代码=740字 来源=2`、`SMOKE PASS`。至此 **30/30 关全部 approved**。

## 启动

需要 **Node.js 22.5+**（用内置 `node:sqlite`，不需要 `npm install`；本机实测 Node 26）。

```cmd
cd services\admin
start.cmd
```

或：

```cmd
set DEEPSEEK_API_KEY=sk-...
set HONGJI_ADMIN_PORT=8080
node services/admin/server.mjs
```

浏览器打开 <http://127.0.0.1:8080/admin>。

### 数据库在哪

按以下顺序找，找到第一个已存在的：

1. `HONGJI_DB_PATH` 环境变量（也支持桌面端用同一变量覆盖，便于自检）
2. `%LOCALAPPDATA%\HongJiInn\hongji.db`
3. `apps/desktop-win/bin/Release/.../win-x64/publish/data/hongji.db`（沙箱里桌面端回退到这里）
4. `apps/desktop-win/bin/Release/.../win-x64/data/hongji.db`

找不到会提示「先启动一次桌面端生成数据库」。工作台直接读写这个 SQLite 文件；写之前先关掉正在跑的桌面端不是必须的（SQLite 有 busy_timeout），但同时在两边操作时建议错开。

## 环境变量

| 变量 | 默认 | 说明 |
| --- | --- | --- |
| `DEEPSEEK_API_KEY` / `LLM_API_KEY` | 空 | 真实生成必需；不设置时生成接口明确返回 `NO_LLM_KEY`，**不会伪造内容** |
| `LLM_BASE_URL` | `https://api.deepseek.com/v1` | 任何 OpenAI 兼容端点（可换 Ollama 等） |
| `LLM_MODEL` | `deepseek-chat` | 模型名 |
| `HONGJI_ADMIN_PORT` | `8080` | 端口 |
| `HONGJI_DB_PATH` | 见上 | 指定数据库 |
| `HONGJI_LLM_FIXTURE` | 空 | **仅测试**：设为 `1` 时用 `fixtures/` 里的测试替身，界面明确标注「fixture（测试替身，非 AI 生成）」 |
| `HONGJI_ALLOW_FIXTURE` | 空 | 仅测试：允许请求指定 fixture 文件名（自检用） |
| `HONGJI_FETCH_FIXTURE` | 空 | 仅测试：抓取改用本地 fixture，不访问网络 |

## 一次完整流程（CB-12）

1. **粘贴来源**：填 https 链接 → 「抓取标题/摘要」。服务端先读 `robots.txt`，单域名 ≤1 req/s，UA `HongJiInn/0.1 (+personal study)`；只保存标题 / 摘要 / 站点，不落全文、不存原图。遇到 401/403/429（例如 cppreference 对脚本 403）会明确提示并允许手动填标题/摘要，不绕过。
2. **目标关卡 + 3 条要点**：目标必须是 30 关槽位之一；要点必须正好 3 条。
3. **生成草稿**：走 OpenAI 兼容接口，要求符合 6.6.5 契约（title / node / body_md / runnable / quiz / card / sources / claims），`node` 必须等于目标关卡 id。
4. **闸 1（服务端自动）**：16 项检查，包括：
   - 契约字段、node、标题、正文 ≤600 字、类比/反例/结论、禁用糊弄词；
   - 随堂题、复习卡、来源（≥2 条、https、至少 1 条官方文档）、claims 每条官方 `verified_by`（禁止 Wikipedia）；
   - 与来源标题/摘要的 4-gram 重合度 < 30%（近似相似度，不是全文比对）；
   - **真编译 + 真运行 + 输出与 `expected_output` 逐字一致**。优先 Docker（LB-4 固定参数）；Docker 权限/镜像/守护进程不可用时显式降级本机 gcc，结果里写明原因。
5. **人工终审**：逐条点开来源与 `verified_by` 并勾选，再勾 8 条终审清单；「通过终审」才启用。点「通过」后服务端会**再校验一遍**闸 1、claims、来源与 8 条清单。
6. **三个动作**：通过 / 退回（固定 6 标签：代码跑不通 / 讲得太浅 / 事实存疑 / 跑题 / 太长 / 其他）/ 稍后。没有「批量通过」「跳过终审」。

通过后的关卡 `status='approved'`，正文 / 可运行示例 / 来源 / 随堂题写入 `level`、`level_source`、`level_quiz`，`content_review` 记一条 approve；桌面端随后能看到（v0.7：approved 可见，W6 起 `Database` 查询 `status IN ('approved','published')`）。

## 无后门（CB-7 / CB-8）

- `POST /api/publish`、`/api/drafts/:id/skip`、`/api/batch-approve` 一律 **403**；
- 只有 `/api/drafts/:id/approve` 能改 `level.status`，且必须同时满足：闸 1 通过 + 每条 claim 勾选 + 每条来源勾选 + 8 条清单全勾；
- 界面没有「跳过 / 批量 / 直接发布」入口。

## 自检

```cmd
node services/admin/selftest.mjs
```

- 不联网、不需要真 key；使用本地 fixture 与本地 mock OpenAI 端点；
- 复制正式库到 `.dsh/w6-selftest/hongji.db`，不写正式库；
- 覆盖 41 项：绑定 127.0.0.1、页面、闸 1 真编译、通过/退回/稍后、坏代码拦截、无 key 报错、OpenAI 兼容客户端（鉴权头 / JSON 模式 / 响应解析）、绕过测试等；
- 最后输出 `W6 SELFTEST PASS` 和临时库路径。用这个临时库跑桌面端冒烟，可验证 approved 关卡在学习路径 / 阅读器可见：

```cmd
set HONGJI_DB_PATH=D:\study_system\study_concer\.dsh\w6-selftest\hongji.db
apps\desktop-win\smoke.cmd
```

预期日志：`smoke content approved=1`、`smoke level-reader id=c.var-02 正文=298字 ... 来源=2`。

## 已知限制（W6 边界）

- **Docker 路径未在本沙箱实测**：命名管道权限不足；正常桌面需 Docker Desktop + `gcc:13` 镜像 + `docker-users` 组，闸 1 会显示 `Docker`，否则显示降级原因。
- 相似度只是与来源标题/摘要的 4-gram 近似，不是全文相似度（首版只存摘要，不落全文）；W7 内容量大后可换正式库。
- 只支持 C；一次生成 1 关；没有自动发现 / 定时采集（A1 结论）。
- 工作台是开发工具，不随桌面安装包分发；正式使用需本机 Node。
- 模型偶尔返回非法 JSON：W6 已加「只剥外层围栏 + 字符串感知花括号扫描 + 温度降一点重试一次」；自检覆盖 mock 路径，真实调用失败会明确报 `LLM_BAD_JSON`，不写脏草稿。
- 生成提示词要求「开头 3 句说清学什么/能做什么」「sources 覆盖所有 claims.verified_by」；第一版 `c.var-02` 草稿因这两点被退回，第二版通过。
- 正文 600 字上限包含代码块：提示词要求正文不要重复 `runnable` 的完整程序、反例片段最多 4 行；`c.type-01` 第一版就是因把完整程序贴进正文（834 字）被闸 1 拦下。
- 沙箱测试库在 `publish/data/`；正常桌面桌面端与工作台会各自解析到 `%LOCALAPPDATA%\HongJiInn\hongji.db`，在自己的环境跑工作台即可写同一库。

## 接口一览

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| GET | `/admin` | 工作台页面 |
| GET | `/api/health` | 环境（LLM / 闸 1 / DB / 统计） |
| GET | `/api/levels` | 30 关槽位 |
| GET | `/api/drafts` | 终审队列 |
| GET | `/api/drafts/:id` | 草稿详情 |
| POST | `/api/fetch` | 抓标题/摘要（robots + 限速） |
| POST | `/api/generate` | 生成 + 闸 1，落草稿 |
| POST | `/api/drafts/:id/approve` | 通过终审（硬校验） |
| POST | `/api/drafts/:id/reject` | 退回（6 标签） |
| POST | `/api/drafts/:id/later` | 稍后（不改状态） |
| POST | `/api/publish` 等 | **固定 403**（无后门） |

## 下一步（W11–W12）

W7 已按 30 关排布全部生成并终审（30/30 `approved`），自检 41/41 保持通过。
W9 的 30 题题库是独立数据源（`apps/desktop-win/Data/SeedProblems*.cs`），不走本工作台；
W10 已验收 4 级提示逐级解锁、题集专题分组与今日页错题入口；
W11 已产出 `HongJiInn-Setup-v0.7.0.exe`（单文件安装包，内嵌 30 关 + 30 题首启库）与 `docs/验收清单-14天.md`；
W12 已完成「我的」页 Markdown 导出、本地统计开关、清空学习进度（内容保留）与安装包重打；
下一步只剩按验收清单做 14 天真实使用，以及 i18n / 错误页 / 签名等可选打磨。
真实 AI 生成仍需在有 key 的正常桌面执行（key 只放进程环境变量，不写入任何文件/日志）。
