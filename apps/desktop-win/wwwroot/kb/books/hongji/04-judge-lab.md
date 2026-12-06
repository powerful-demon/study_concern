判题与实验室是红极客栈的核心闭环：读一关 → 跑示例 → 完成；做题 → 判题 → 结果页 → 错题回看。这一章记录三种语言的执行链路与降级规则。

## C：Docker 优先，本机 gcc 兜底

判题容器参数固定：

```text
--network none --user 65534:65534 --read-only --memory 256m --cpus 1 --pids-limit 64
```

- 一个容器里编译一次，再按用例顺序 `timeout 5s` 跑；
- 单用例 5 秒超时，stdout/stderr 各截断 64 KB；
- `--read-only` 下把 `TMPDIR` 指到可写的 `/work`；
- Docker 守护进程 / docker-users 权限 / 镜像 / 容器写挂载任一不可用：结果页写明原因，**显式降级本机 gcc**，不静默。

## Python：内置解释器

- 查找顺序：`<app>\python\python.exe` → `HONGJI_PYTHON` → `PATH` 的 `python.exe`（跳过商店占位符）；
- 写 `main.py` → `py_compile` 语法检查 → 逐用例 `python -B main.py`；
- 5 秒超时、64 KB 截断，结果页 `Mode=python`，显示「内置 Python」；
- pandas / FastAPI 首次 import 在 Windows 上可能 2–4 秒，判题前按需预热，避免把 import 时间算进第一个用例的超时。

## JavaScript：内置 Node.js

- 查找顺序：`<app>\node\node.exe` → `HONGJI_NODE` → `PATH`；
- 写 `main.js` → `node --check` 语法检查 → 逐用例 `node main.js`；
- 5 秒超时、64 KB 截断，`Mode=node`，显示「内置 Node.js」；
- 第三方库通过 `NODE_PATH=<app>\node\node_modules` 解析；`node --check` 按 CommonJS 解析，示例不用顶层 await / import。

::: note 为什么 Python/JS 不进 Docker
判题镜像是 Linux，pandas / numpy / pydantic-core 是 Windows cp312 二进制扩展，挂进容器无法加载；Node 已内置自包含 node.exe，本机执行比每次拉容器快一个量级。C 仍优先 Docker。
:::

## 实验室与 Monaco

- `wwwroot/lab.html` + 本地 Monaco（13.4 MB，不走 CDN）；
- 左侧题目/期望输出，顶部工具条，中间 WebView2，Ctrl+Enter 运行；
- 阅读器「运行」带 levelId 进实验室，输出与期望一致 → `MarkLevelDone`；
- 题目模式复用同一消息桥，按钮变「判题」，结果进判题结果页。

**WebView2 在受限环境会失败**：`CoreWebView2Initialized` 报 `0x8000FFFF`（进程低完整性/用户数据目录不可写等）。失败后立即降级本机编辑器，并在界面上写明原因；这是预期降级，不是回归。冒烟只要求「web 或 native 任一可用」。

## 冒烟断言

`smoke.cmd` 会检查：

- `judge-selftest total=30 ref=30 wrong=30 misjudged=0`
- `python-selftest total=15 ref=15 wrong=15 misjudged=0 mode=python`
- `js-selftest total=15 ref=15 wrong=15 misjudged=0 mode=node`
- `course-levels total=60 passed=60 failed=0 c=20 py=20 js=20`
- `python-levels` / `node-levels` 各 15/15
- `SMOKE PASS`

判题自检还会覆盖编译错误、5 秒超时、64 KB 截断三项机制检查。
