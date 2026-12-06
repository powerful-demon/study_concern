# Python 轨道：15 关 + 15 题（W13）

> **历史文档（W13，v0.7 短关）**：v0.8 已将 Python 轨道重建为 **20 关长课**（`v8.py.01`–`v8.py.20`，正文 143,224 字符，2 条官方来源/关）。旧 `py.*` 15 关已标记 `retired`（不删、进度保留），不再出现在学习路径。当前课程口径见 [v0.8-课程重建.md](v0.8-课程重建.md)；本文仅存档 W13 的判题/运行时设计与旧关卡清单。
>
> v0.7 LB-1 原本就写明「只支持 C 与 Python 两种语言，首版 C 优先」。W13 把当时预留的 Python 轨道补齐：
> **Python 章 15 关 + Python 题库 15 题**，并随安装包内置解释器与第三方包，干净 Windows 也不需要预装 Python。

## 1. 交付范围

| 项 | 数量 | 状态 |
| --- | --- | --- |
| Python 关卡 | 15 | `approved`，每关正文 + 可运行示例 + 2–3 条官方来源 |
| Python 题目 | 15 | `published`，每题 5 个用例（含 ≥1 边界）、4 级提示、参考正解 + 错解 |
| 判题自检 | 15 正解 + 15 错解 | 正解 15/15、错解拦下 15/15、0 误判 |
| 关卡示例自检 | 15 | 15/15 与 `expected_output` 逐字一致 |
| 学习路径 / 题集 | 4 章 / 60 关、60 题 | C 30 + Python 15 + JavaScript 15（W14 追加）；题集 16 个专题 |

内容不重复 C 章：C 章讲语法与指针，Python 章从动态类型讲到工程化，再进入 **pandas** 与 **FastAPI** 两条真实工作流。

## 2. 内置运行时（安装包随附）

安装包在 `app\python\` 下带一个私有 CPython，桌面端优先使用它：

| 组件 | 版本 |
| --- | --- |
| Python | 3.12.10（Windows x64） |
| pandas | 3.1.0（含 numpy 2.5.4） |
| FastAPI | 0.165.0（含 starlette 1.10.0、pydantic 2.14.4、httpx 0.29.0） |

- 组装命令：`apps\desktop-win\installer\build-python-runtime.cmd`（默认从本机 CPython 与两个 venv 复制，可用 `HONGJI_PY_BASE` / `HONGJI_PY_FASTAPI_VENV` / `HONGJI_PY_PANDAS_VENV` 覆盖来源）。
- 产物 `apps\desktop-win\installer\python-runtime\` 约 **144.5 MB / 5236 个文件**（gitignored，不入库），许可证收在 `licenses\`。
- 查找顺序：`<app>\python\python.exe` → 环境变量 `HONGJI_PYTHON` → `PATH` 上的 `python.exe`（跳过 Windows 商店占位符）。
- 缺运行时不会假装通过：判题返回 `error`，结果页写明「找不到 Python 运行时」。

## 3. 判题与运行

- **真执行**：写 `main.py` → `py_compile` 语法检查（10 s）→ 每个用例 `python -B main.py`（5 s 超时、stdout/stderr 各截断 64 KB）。
- **预热**：Windows 上第一次 `import pandas` 可能要 2–4 s。判题在跑用例前按需 `import pandas` / `fastapi` 预热一次，避免把 import 时间算进首个用例的 5 s 超时（预热不计入用户代码耗时）。
- **不进 Docker**：判题镜像是 Linux，而 pandas / numpy / pydantic-core 是 Windows cp312 二进制扩展，挂进容器无法加载；所以 Python 走「内置解释器 + 超时 + 截断」，结果页与日志明确标注。C 判题仍按 LB-4 优先 Docker。
- **stdin/stdout 统一 UTF-8**：`ProcessRunner` 用无 BOM 的 UTF-8 写 stdin，中文题面/输入不会乱码（带 BOM 会把 C 的 `scanf` 和 Python 的 `int()` 同时弄坏）。
- 学习闭环不变：关卡示例输出与期望一致 → `progress_level.done`；题目判题 → `submission` + `progress_problem`；错题进今日页「最近错题」。

## 4. 15 关清单

| # | id | 标题 | 示例要点 |
| --- | --- | --- | --- |
| 1 | `py.basics-01` | 变量、动态类型与 f-string | `type()`、格式说明符 |
| 2 | `py.basics-02` | 列表与切片 | 切片左闭右开、`sorted` 新列表 |
| 3 | `py.basics-03` | 字典与集合 | `get` 计数、排序后输出集合 |
| 4 | `py.basics-04` | 分支、循环与 range | `continue` / `break`、倒序 range |
| 5 | `py.func-01` | 函数、默认参数与 *args | 默认值只求值一次、`*args` |
| 6 | `py.func-02` | 推导式与生成器 | 列表/集合推导式、`yield` |
| 7 | `py.oop-01` | 类与 dataclass | `@dataclass` 自动 `__repr__` |
| 8 | `py.io-01` | 异常处理与 JSON | `try/except/else/finally`、`json.loads` |
| 9 | `py.pkg-01` | 模块、包、pip 与虚拟环境 | 标准库 + pandas 导入、venv 概念 |
| 10 | `py.stdlib-01` | collections 与 itertools | `defaultdict`、`Counter`、`combinations` |
| 11 | `py.pandas-01` | pandas 入门：DataFrame 与 CSV | `read_csv`、`shape`、`to_dict("records")` |
| 12 | `py.pandas-02` | 筛选、排序与缺失值 | `fillna`、`sort_values`、`head` |
| 13 | `py.pandas-03` | groupby 分组聚合 | `groupby(..., as_index=False).sum()` |
| 14 | `py.fastapi-01` | 路由与查询参数 | `@app.get`、`TestClient` |
| 15 | `py.fastapi-02` | Pydantic 模型与校验 | `Field(gt=0, le=10)`、422 |

每关正文 ≤ 600 字，结构为「类比 / 反例 / 结论 + 本关要点」，来源全部为 Python 官方文档 / pandas 官方文档 / FastAPI 官方中文文档。

## 5. 15 题清单

| # | id | 标题 | 难度 | 专题 | 用例 |
| --- | --- | --- | --- | --- | --- |
| 1 | `py-word-frequency` | 词频统计 | easy | 字符串 / 哈希 | 5 |
| 2 | `py-two-sum` | 两数之和（下标） | medium | 数组 / 哈希 | 5 |
| 3 | `py-matrix-transpose` | 矩阵转置 | easy | 数组 / 矩阵 | 5 |
| 4 | `py-merge-intervals` | 合并区间 | medium | 数组 / 排序 | 5 |
| 5 | `py-json-group` | JSON 分组求和 | medium | JSON / 哈希 | 5 |
| 6 | `py-brackets` | 有效括号 | medium | 栈 / 字符串 | 5 |
| 7 | `py-pd-csv-total` | pandas：CSV 销售合计 | easy | pandas / CSV | 5 |
| 8 | `py-pd-filter-top` | pandas：筛选前两名 | easy | pandas / 排序 | 5 |
| 9 | `py-pd-groupby` | pandas：按城市汇总销售 | medium | pandas / 分组 | 5 |
| 10 | `py-pd-missing` | pandas：缺失值补均值 | medium | pandas / 缺失值 | 5 |
| 11 | `py-api-sum` | FastAPI：查询参数求和 | easy | FastAPI / Web | 5 |
| 12 | `py-api-orders` | FastAPI：订单模型与校验 | medium | FastAPI / Pydantic | 5 |
| 13 | `py-api-items` | FastAPI：路径参数与 404 | easy | FastAPI / 路径参数 | 5 |
| 14 | `py-api-tasks` | FastAPI：limit 校验 | medium | FastAPI / Web | 5 |
| 15 | `py-api-body-sum` | FastAPI：请求体求和 | easy | FastAPI / Pydantic | 5 |

- 全部原创（`source_type='original'`），题面与用例自写；每题至少 1 个边界用例。
- FastAPI 题不启动真实服务器：学生代码用 `TestClient` 在进程内发请求，stdin/stdout 判题完全离线。
- 错解都能正常运行（除语法/导入错误机制测试外），但至少会被一个用例拦下。

## 6. 验收命令

```cmd
:: 1) 首次构建前组装内置 Python（约 1–2 分钟，产物 144.5 MB）
apps\desktop-win\installer\build-python-runtime.cmd

:: 2) 构建桌面端（会把 python\ 复制进 publish）
apps\desktop-win\build.cmd

:: 3) 冒烟（C 30 题 + Python 15 题 + 15 个 Python 关卡示例）
set HONGJI_NOPAUSE=1
apps\desktop-win\smoke.cmd
```

冒烟必须看到：

```text
problems-page count=60 original=48 adapted=12 ... groups=16 ... c=30 py=15 js=15
judge-selftest total=30 ref=30 wrong=30 misjudged=0 ...
python-selftest total=15 ref=15 wrong=15 misjudged=0 ... mode=python
python-levels total=15 passed=15 failed=0 mode=python
js-selftest total=15 ref=15 wrong=15 misjudged=0 ... mode=node
node-levels total=15 passed=15 failed=0 mode=node
SMOKE PASS
```

单独验证内置运行时：

```cmd
apps\desktop-win\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\python\python.exe -c "import pandas, fastapi, httpx; print(pandas.__version__, fastapi.__version__)"
```

## 7. 已知边界（如实记录）

- **Python 在本机执行，不是容器隔离**：超时 5 s、输出截断 64 KB、语法检查都在，但没有 Docker 的 `--network none` / `--read-only`。适合单人自用；多用户场景需要换成带包预装的 Linux 镜像。
- **安装包变大**：内置 Python 让安装包从 ~68 MB 增到 117.0 MB；W14 再加内置 Node.js 后最终包为 **154.7 MB**（解压后 434.1 MB / 5816 文件；详见 `installer/README.md` 的 SHA256 与大小）。
- **W14 追加 JavaScript 轨道**：15 关 + 15 题，判题走内置 Node.js（`Mode=node`），见 [JavaScript 轨道](JavaScript-15关15题.md)。
- **首次 import 预热**：判题前会预热 pandas/FastAPI；单个示例在实验室里的首次运行仍可能多花 1–2 s（预热已包含在运行前）。
- **来源未联网核验**：官方文档链接按稳定 URL 录入；沙箱不能联网逐个 HEAD，正常桌面可点开确认。
- **内容工作台未扩展 Python**：W6 工作台仍只产出 C 关；Python 内容按 W13 种子直接交付（和 W9 题库同一模式）。

## 8. 文件位置

| 文件 | 内容 |
| --- | --- |
| `apps\desktop-win\Data\SeedPythonContent.cs` | 15 关正文/示例/来源 |
| `apps\desktop-win\Data\SeedProblemsPy.cs` | 15 题题面/用例/提示/正解/错解 |
| `apps\desktop-win\Judge\PythonRuntime.cs` | 解释器定位与体检 |
| `apps\desktop-win\Judge\PythonRunner.cs` | 语法检查、预热、单次运行 |
| `apps\desktop-win\Judge\JudgeService.cs` | Python 判题路径（`lang=python`） |
| `apps\desktop-win\Judge\PythonLevelSelfTest.cs` | 15 关示例自检 |
| `apps\desktop-win\Judge\JudgeSelfTest.cs` | C 30 题 / Python 15 题 / JavaScript 15 题判题自检 |
| `apps\desktop-win\installer\build-python-runtime.ps1` | 内置运行时组装脚本 |
| `apps\desktop-win\wwwroot\lab.html` | Monaco C / Python / JavaScript 三语言模式 |
