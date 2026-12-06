红极客栈（HongJi Inn）是一个给大一学生用的 Windows 桌面学习工具：把「今天学什么」变成「今天跑通了什么」。单人自用、不推广，首版不做服务端。

## 一句话定位

不是又一个视频课播放器，而是**本地可运行的学习工作台**：读长课、跑示例、做题、判题、记录进度，全部在这台机器上完成。

## 当前版本能力

| 页面 | 能力 |
| --- | --- |
| 今日 | 今日推荐（按章/关顺序取第一关未完成）、连续天数、最近错题 |
| 学习 | 3 章 60 关长课目录、进度、筛选，进入阅读器 |
| 学习 / 关卡 | 长文 Markdown（表格、提示框、漫画/图解）、可运行示例、来源 |
| 实验室 | WebView2 + Monaco（受限环境降级本机编辑器），运行示例或题目 |
| 题集 | 60 题、16 个专题、4 级提示、改编题原题链接 |
| 判题结果 | 通过/失败、首个失败用例、期望 vs 实际、运行环境与用例明细 |
| 我的 | Markdown 导出、统计开关、清空进度、环境体检、内容工作台入口 |

::: note 当前基线
v0.8 / W15：3 章 60 关长课 + 77 幅原创漫画/图解；题集仍是 60 题 / 300 用例 / 240 提示；安装包 v0.8.0（186.5 MB）。
:::

## 仓库结构

```text
study_concer/
├─ apps/desktop-win/       WinUI 3 桌面端 + installer 安装包
├─ services/admin/         本机内容工作台（Node + SQLite，127.0.0.1:8080）
├─ packages/               contracts / content / judge（规则与原型）
├─ docs/                   需求、领域模型、课程、验收清单
├─ design/hongji-inn/      设计原型（HTML，不是运行时代码）
└─ .tools/                 .NET SDK + 离线 NuGet 源（gitignored）
```

桌面端的关键目录：

- `Data/`：建表、种子、迁移（`Database.cs`、`SeedCourseContent.cs`、`SeedProblems*.cs`）；
- `Views/`：今日/学习/阅读器/实验室/题集/我的/知识库；
- `Judge/`：C 容器与本机降级、Python/Node 运行器、自检；
- `wwwroot/`：Monaco、课程图片 `course/`、知识库书稿 `kb/`；
- `installer/`：安装器源码、运行时组装脚本、安装包构建。

## v0.7 → v0.8 的关键变化

- 学习路径从「4 章 60 短关」改为「3 章 60 关长课」（C / Python / JavaScript 各 20 关）；
- 旧 60 短关标记 `retired`：不删、进度保留，但不再出现在学习路径；
- 每关 1 个可运行动手实验 + 2 条官方来源 + 1 幅漫画，17 关另有概念图解；
- 阅读器新增表格、提示框、图片、有序/嵌套列表；
- 安装包内置 Python/Node 第三方库（requests/SQLAlchemy/Flask/pytest/bs4/rich、express/lodash/zod/react/vue/typescript）。

## 硬约束

1. 本地服务只绑 `127.0.0.1`；
2. 判题容器参数固定（`--network none`、`--read-only`、5 秒超时、64 KB 截断）；
3. 终审不可绕过，不批量通过；
4. 代码必须真跑，不能只做字段检查；
5. 不删内容：过期关卡/题目加 `retired`，不物理删除。
