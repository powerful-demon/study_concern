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
| W4 实验室接入 | ⏳ 下一步：Monaco + 运行 + 输出 |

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
│  ├─ desktop-win/          WinUI 3 桌面端（W3：今日/学习/阅读器已接 SQLite）
│  └─ mobile-android/       v2 才启用，先占位
├─ services/
│  └─ api/                  v2 才启用，先占位（首版无服务端）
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
| self-contained 发布 | 目标机器可能没装 .NET 运行时（A2 实测 181 MB） |
| WebView2 + Monaco（本地打包） | 复杂界面放 Web，原生只做壳；CDN 不可达 |
| 本机 Docker 判题 | 真隔离；参数固定，点击到输出 377 ms（A2） |
| SQLite | 首版无服务端，避免过早引入 Postgres |
| DeepSeek（OpenAI 兼容） | 4.7 秒生成 1 关草稿（A3） |

## 硬约束（改代码前先看）

1. **本地服务只绑 `127.0.0.1`**：compose 写 `"127.0.0.1:8080:8080"`，禁止 `"8080:8080"`；
2. **判题容器参数固定**：`--network none`、`--user`、`--read-only`、`--memory 256m`（Java 512m）、`--cpus 1`、`--pids-limit 64`、5 s 超时、64 KB 截断；
3. **终审不可绕过**：无跳过、无批量通过、无后门；直接调发布接口必须 403；
4. **代码必须真跑**：AI 生成的示例代码要 gcc 编译 + 运行 + 输出比对（A3 实测字段检查会漏编译错误）；
5. **不删内容**：过期关卡/题目加 `retired` 与横幅，不物理删除。

## 下一步（W4）

- 实验室接入 Monaco（复用 `m0/a2-winui-demo` 的本地 `wwwroot/monaco-editor/min`）
- 「运行」→ 本机 Docker 沙箱 → stdout/stderr 回显（参数按 LB-4）
- 阅读器里的「运行示例」接上判题通道，跑通后把 progress_level 置为 `done`
