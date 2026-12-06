内容工作台是开发期的本机工具，不随安装包分发。它负责「采集 → 大模型生成草稿 → 闸 1 机器质检 → 人工终审」这条内容管线。

## 启动

```cmd
services\admin\start.cmd
:: 浏览器打开 http://127.0.0.1:8080/admin
```

- 只绑 `127.0.0.1`，不对外；
- Node.js 22.5+，用自带的 `node:sqlite`，不需要 `npm install`；
- 真实生成前设置 `DEEPSEEK_API_KEY`；没有 key 时会明确拒绝生成，不会假装成功。

## 管线

1. **粘贴来源**：文章/文档的标题、摘要、要点、链接；
2. **生成草稿**：DeepSeek（OpenAI 兼容）按关卡模板输出结构化 JSON；
3. **闸 1 机器质检**：代码真编译真运行、与来源相似度、链接可达、禁用词、正文长度、必须含可运行示例；
4. **人工终审**：通过 → `approved`（客户端可见） / 退回 → 记录原因和标签；
5. **发布**：`approved` 即可进入学习路径，不必等 `published`。

::: warn 终审不可绕过
没有「批量通过」「跳过终审」「隐藏后门」。绕过 UI 直接调发布接口必须返回 403。闸 1 失败最多自动重写 2 次，仍失败进人工。
:::

## 自检

```cmd
node services\admin\selftest.mjs
```

当前 **41/41** 通过（W6 SELFTEST PASS）。覆盖：草稿创建、闸 1 的 16 项检查、终审通过/退回、退回不改已通过关卡、无 key 拒绝、OpenAI 兼容客户端、Bearer 鉴权、JSON 模式、404 等。

## 界面入口

「我的」页有「内容工作台（W6 · 开发用）」卡片：

- 显示 `127.0.0.1:8080/admin`、启动命令；
- 显示草稿 / 已通过 / 已退回 / 已终审计数；
- 可打开浏览器或复制启动命令。

## 与桌面端共用数据库

工作台和桌面端读写同一个 SQLite 文件（默认 `%LOCALAPPDATA%\HongJiInn\hongji.db`）。用 `HONGJI_DB_PATH` 可以让自检/冒烟指向临时库：

```cmd
set HONGJI_DB_PATH=D:\study_system\study_concer\.dsh\w6-selftest\hongji.db
node services\admin\selftest.mjs
```

## 内容作者稿

v0.8 课程不是在工作台里逐关生成的，而是在 `.dsh\course-v8` 用脚本从 fstudy 手册改编：

- `build_course.py`：组装 60 关正文 + 来源 + 实验；
- `extract_demos.py`：从手册代码块提取并真跑实验；
- `fallbacks.py` / `overrides.py` / `metadata.py`：兜底实验、路径无关改写、来源与图解元数据；
- `make_art.py`：生成 60 漫画 + 17 图解。

改内容先改作者稿再重新生成 `SeedCourseContent.cs`，不要手改生成物。
