# 红极客栈（HongJi Inn）

一个帮大一学生把「今天学什么」变成「今天跑通了什么」的桌面学习工具。

> 单人自用、不推广。论文分级推送是长期钩子，首版不做。

## 当前状态

| 阶段 | 状态 |
| --- | --- |
| 需求 | **v0.7 · 12 周 MVP 已定稿**（v0.6 冻结版保留） |
| M0 技术验证 | ✅ 完成：掘金可得性 / WinUI 3 判题 / AI 生成关卡（记录在 v0.6 的 11.7） |
| W1 仓库骨架 | ✅ 完成（commit `b473e34`） |
| W2 桌面壳 + 今日页 | ✅ 完成：SQLite + 30 关种子 + 今日页真实数据 |
| W3 学习路径 + 关卡阅读器 | ✅ 完成：30 关分组列表 + 正文/示例/来源折叠（2 关演示内容，其余待 W6–W8 产出） |
| W3.5 界面重做 | ✅ 完成：深夜终端设计系统 + 5 屏原型（`design/hongji-inn/`）+ WinUI 原生落地 |
| W4 实验室接入 | ✅ 完成：WebView2 + 本地 Monaco + 本机运行/降级 + 阅读器→完成闭环（沙箱里 WebView2 受限，详见桌面端 README） |
| W5 判题服务 | ✅ 完成：LB-4 固定容器参数 + 5 s 超时 + 64 KB 截断 + 环境体检；5 道样例题正解 5/5、错解 5/5、0 误判（沙箱 Docker 权限不足，走本机 gcc 显式降级） |
| W6 内容管线 v1 | ✅ 完成：本机工作台（`127.0.0.1:8080/admin`）+ 粘贴抓取 + DeepSeek 生成 + 闸 1 真编译 + 三动作终审；自检 41/41；真实生成 `c.var-02`（4 s、16/16）已终审并进入学习路径 |
| W7–W8 产出 30 关 | 🚧 进行中：`c.type-01`、`c.type-02`、`c.op-01` 已真实生成并终审（各闸 1 16/16，smoke approved=4）；剩余 26 关（C 12 + 算法 14，含原有 2 关真内容待复核） |

## 文档

| 文档 | 说明 |
| --- | --- |
| [需求文档 v0.7](docs/需求文档-v0.7.md) | **施工以这份为准**：12 周、3 模块、30 关 30 题 |
| [需求文档 v0.6](docs/需求文档-v0.6.md) | 冻结版全量需求（104 条），v0.7 未提到的按它执行 |
| [产品分析](docs/产品分析-理想与可行性.md) | 工期重估、三种失败模式、12 周切片依据 |
| [领域模型](docs/领域模型.md) | SQLite 表结构、状态机、与 v0.6 的差异 |
| [M0 实测记录](docs/需求文档-v0.6.md) | 见 v0.6 第 11.7 节（5 条） |

## 目录结构

```
study_concer/
├─ apps/
│  ├─ desktop-win/          WinUI 3 桌面端（W5：今日/学习/实验室/题集/判题结果/我的）
│  └─ mobile-android/       v2 才启用，先占位
├─ design/
│  └─ hongji-inn/           设计原型（HTML 5 屏 + 设计规范，不是运行时代码）
├─ services/
│  ├─ api/                  v2 才启用，先占位（首版无服务端）
│  └─ admin/                W6 本机内容工作台（Node + SQLite，127.0.0.1:8080/admin）
├─ packages/
│  ├─ contracts/            关卡/题目 JSON Schema
│  ├─ content/              内容管线（原型在 m0/a3-llm-level）
│  └─ judge/                判题参数、镜像、语言配置
├─ infra/                   compose 占位与端口约定
├─ docs/                    需求、分析、领域模型
├─ m0/                      M0 技术验证的可运行原型（A1 采集 / A2 WinUI / A3 生成）
└─ .tools/                  .NET SDK + 离线 NuGet 源（gitignore，不入库）
```

## 快速开始

```cmd
cd apps\desktop-win
build.cmd        :: 首次约 1 分钟（自包含发布）
run.cmd          :: 启动
```

内容工作台（W6，开发用，需要 Node.js 22.5+）：

```cmd
services\admin\start.cmd
:: 浏览器打开 http://127.0.0.1:8080/admin
:: 真实生成前设置 DEEPSEEK_API_KEY；自检：node services\admin\selftest.mjs
```

M0 的三个原型：

```cmd
m0\a2-winui-demo\selftest.cmd      :: WinUI 3 + Monaco + Docker 判题（需管理员，Docker 管道权限）
m0\a3-llm-level\                   :: AI 生成 1 关（需 DEEPSEEK_API_KEY）
m0\a1-juejin-collector\README.md   :: 掘金可得性结论与脚本
```

## 技术选择与原因

| 选择 | 为什么 |
| --- | --- |
| WinUI 3 + .NET 8 + Windows App SDK **1.6** | 1.7 要 .NET 9，与 D7 冲突（A2 实测） |
| 深夜终端界面（自定义标题栏 + 窄导航） | 近黑底 + 朱砂红唯一强调 + 等宽数字；设计原型在 `design/hongji-inn/` |
| self-contained 发布 | 目标机器可能没装 .NET 运行时（A2 实测 181 MB） |
| WebView2 + Monaco（本地打包） | 复杂界面放 Web，原生只做壳；CDN 不可达。受限环境 WebView2 起不来时显式降级本机编辑器 |
| 本机 Docker 判题 | 真隔离；参数固定，点击到输出 377 ms（A2） |
| 本机 gcc 降级 | Docker 管道/镜像不可用时明确提示后本机直跑（W4 实测 694 ms，输出与期望一致） |
| SQLite | 首版无服务端，避免过早引入 Postgres |
| 内容工作台：Node 自带 `node:sqlite` | 本机 Web 工作台不占桌面端工期；不用 `npm install`，只绑 127.0.0.1 |
| DeepSeek（OpenAI 兼容） | 4.7 秒生成 1 关草稿（A3）；W6 工作台已接入，无 key 时明确拒绝生成 |

## 硬约束（改代码前先看）

1. **本地服务只绑 `127.0.0.1`**：compose 写 `"127.0.0.1:8080:8080"`，禁止 `"8080:8080"`；
2. **判题容器参数固定**：`--network none`、`--user`、`--read-only`、`--memory 256m`（Java 512m）、`--cpus 1`、`--pids-limit 64`、5 s 超时、64 KB 截断；
3. **终审不可绕过**：无跳过、无批量通过、无后门；直接调发布接口必须 403；
4. **代码必须真跑**：AI 生成的示例代码要 gcc 编译 + 运行 + 输出比对（A3 实测字段检查会漏编译错误）；
5. **不删内容**：过期关卡/题目加 `retired` 与横幅，不物理删除。

## 下一步（W7–W8）

- 用 W6 工作台按 30 关排布逐关生成：C 15（变量/类型/运算符/分支/循环/数组/函数/指针）+ 算法 15（复杂度/数组/链表/队列/哈希）
- 每关都要过闸 1（真编译 + 真运行）与人工终审（来源 + claims + 8 条清单），状态 `approved`
- W6 已用真实 `DEEPSEEK_API_KEY` 产出并终审 `c.var-02`（GNU C 手册来源，生成约 4 s，闸 1 16/16）
- W7 已产出 `c.type-01`「整型的取值范围」：来源 GNU C 手册 Integer Types + Signed Overflow、cppreference limits；生成 3.1 s、闸 1 16/16、正文 336 字、3 来源 2 claims；前两版分别按「太长」（834 字）和「事实存疑」（把有符号溢出教成回绕）退回
- W7 已产出 `c.type-02`「字符与字符串的区别」：来源 GNU C 手册 Character Constants + String Constants；生成 3.0 s、闸 1 16/16、正文 465 字、2 来源 2 claims；一次通过（`'A'` 是 int 65、`"A"` 是 `{'A','\0'}`、`strlen=1`/`sizeof=2`）
- W7 已产出 `c.op-01`「算术运算与取模」：来源 GNU C 手册 Division and Remainder + cppreference Arithmetic operators；生成 3.9 s、闸 1 16/16、正文 462 字、2 来源 2 claims；一次通过（向零截断、`-16%3=-1`、`16%-3=1`、除零 UB、判偶用 `n%2==0`）
- 提示词已加固：正文不得重复完整可运行程序，反例代码片段 ≤4 行（600 字上限含代码）
- 剩余 26 关按同一流程继续：生成 → 闸 1 16/16 → 人工核对来源/claims/8 条清单 → approve → `smoke.cmd`（可用 `HONGJI_SMOKE_LEVEL=<关卡 id>` 指定阅读器验证哪一关）
- 无 key 时只能跑 fixture 自检，不伪造内容
