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
| W5 判题服务 | ⏳ 下一步：容器参数固定、超时、输出截断、环境体检 |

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
│  ├─ desktop-win/          WinUI 3 桌面端（W4：深夜终端界面 + 学习/阅读器/实验室）
│  └─ mobile-android/       v2 才启用，先占位
├─ design/
│  └─ hongji-inn/           设计原型（HTML 5 屏 + 设计规范，不是运行时代码）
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
| 深夜终端界面（自定义标题栏 + 窄导航） | 近黑底 + 朱砂红唯一强调 + 等宽数字；设计原型在 `design/hongji-inn/` |
| self-contained 发布 | 目标机器可能没装 .NET 运行时（A2 实测 181 MB） |
| WebView2 + Monaco（本地打包） | 复杂界面放 Web，原生只做壳；CDN 不可达。受限环境 WebView2 起不来时显式降级本机编辑器 |
| 本机 Docker 判题 | 真隔离；参数固定，点击到输出 377 ms（A2） |
| 本机 gcc 降级 | Docker 管道/镜像不可用时明确提示后本机直跑（W4 实测 694 ms，输出与期望一致） |
| SQLite | 首版无服务端，避免过早引入 Postgres |
| DeepSeek（OpenAI 兼容） | 4.7 秒生成 1 关草稿（A3） |

## 硬约束（改代码前先看）

1. **本地服务只绑 `127.0.0.1`**：compose 写 `"127.0.0.1:8080:8080"`，禁止 `"8080:8080"`；
2. **判题容器参数固定**：`--network none`、`--user`、`--read-only`、`--memory 256m`（Java 512m）、`--cpus 1`、`--pids-limit 64`、5 s 超时、64 KB 截断；
3. **终审不可绕过**：无跳过、无批量通过、无后门；直接调发布接口必须 403；
4. **代码必须真跑**：AI 生成的示例代码要 gcc 编译 + 运行 + 输出比对（A3 实测字段检查会漏编译错误）；
5. **不删内容**：过期关卡/题目加 `retired` 与横幅，不物理删除。

## 下一步（W5）

- 判题服务化：30 题接入同一套容器参数、5 s 超时、64 KB 截断
- Docker 环境体检页：守护进程、`docker-users` 组、C 镜像是否就绪
- 结果页：首个失败用例、期望 vs 实际、耗时；0 误判验收
