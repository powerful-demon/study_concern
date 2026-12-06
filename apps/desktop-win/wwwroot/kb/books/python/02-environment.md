装 Python 这件事比想象中麻烦：系统自带版本太旧、装了好几个版本不知道在用哪个、pip 装的东西互相冲突。这一章把环境和依赖管理一次讲清楚。

## 装解释器

### 通过 uv（推荐）

```bash title="uv 安装解释器"
# 先装 uv
pipx install uv        # 或者用官方安装脚本

uv python install 3.12
uv python install 3.14
uv python list         # 看已安装和可安装的版本
uv python pin 3.12     # 在当前目录写 .python-version
```

`uv` 自己下载独立的 CPython 构建（来自 python-build-standalone），不污染系统，也不需要管理员权限。同一台机器上并存多个版本毫无压力。

### 官方安装包

| 平台 | 方式 |
| --- | --- |
| Windows | python.org 下载安装包，勾选「Add python.exe to PATH」 |
| macOS | 官网安装包，或 `brew install python@3.12` |
| Debian/Ubuntu | `sudo apt install python3.12 python3.12-venv` |
| Fedora | `sudo dnf install python3.12` |

::: warn 不要用系统自带的 Python 装包
发行版自带 Python 是给系统工具用的，直接 `pip install` 会破坏系统工具（很多发行版已经用 PEP 668 拦住了）。项目一律用虚拟环境。
:::

## 确认用的是哪个

装了多个版本后，最常见的困惑是「我到底在跑哪一个」。

```bash title="排查环境"
python --version
python -c "import sys; print(sys.executable)"
python -c "import sys; print(sys.path)"
which python        # Windows: where python
uv run python -c "import sys; print(sys.executable)"
```

::: tip 最可靠的确认方式
`sys.executable` 打印的是**当前进程真正在用的解释器路径**，比 `which python` 可靠——脚本里、IDE 里、容器里，先看它。
:::

## 虚拟环境

虚拟环境让每个项目有独立的 `site-packages`。

```bash title="venv"
python -m venv .venv
.venv\Scripts\activate          # Windows
source .venv/bin/activate       # macOS / Linux
python -m pip install -U pip
```

用 uv 更省事，它会自动创建和同步：

```bash title="uv 项目流程"
uv init my-app
cd my-app
uv add requests                # 自动建 .venv，写 pyproject，更新 uv.lock
uv run python main.py          # 不需要 activate
uv sync                        # 从 lock 文件恢复环境
```

| 对比项 | `venv` + `pip` | `uv` |
| --- | --- | --- |
| 创建环境 | 手动 | `uv add` / `uv run` 自动 |
| 装依赖速度 | 慢 | 快一到两个数量级 |
| 锁文件 | 需另装 pip-tools | 内置 `uv.lock` |
| 装解释器 | 不支持 | `uv python install` |
| 激活 | 必须 | 不必须 |

## 依赖声明

### pyproject.toml

```toml title="pyproject.toml"
[project]
name = "my-app"
version = "0.1.0"
requires-python = ">=3.12"
dependencies = [
    "httpx>=0.27",
    "pydantic>=2.7,<3",
]

[dependency-groups]
dev = [
    "pytest>=8",
    "ruff",
    "mypy",
]
```

| 文件 | 作用 | 要不要提交 |
| --- | --- | --- |
| `pyproject.toml` | 直接依赖声明 | 提交 |
| `uv.lock` | 完整依赖树（含间接依赖） | 应用必须提交 |
| `requirements.txt` | 老式声明，无锁信息 | 迁移完就可以删 |
| `.python-version` | 解释器版本 | 提交 |

::: note 直接依赖 vs 间接依赖
`pyproject.toml` 里写的是**你想要什么**；`uv.lock` 记录的是**最终解析出的完整清单**（精确版本 + 哈希）。别人 `uv sync` 装出来的依赖树和你完全一致。
:::

## 版本约束的写法

```toml title="常见约束"
dependencies = [
    "requests",              # 任意版本（不建议）
    "httpx>=0.27",           # 最低版本
    "pydantic>=2.7,<3",      # 不跨大版本
    "numpy~=1.26.0",         # 兼容版本：>=1.26.0, <1.27
    "torch==2.4.1",          # 精确锁定（只在应用里用）
]
```

::: warn 库不要锁精确版本
如果你发布的是库，写死 `==` 会让下游无法共存。库应该放宽下界、不设上界（或只设大版本上界），把锁定留给应用方的锁文件。
:::

## 常用第三方包速览

这张表只列「装什么」，用法在后面的章节。

| 类别 | 包 |
| --- | --- |
| 环境与依赖 | `uv`、`pip-tools`、`poetry` |
| 代码质量 | `ruff`、`mypy`、`pyright` |
| 测试 | `pytest`、`pytest-cov`、`hypothesis` |
| HTTP 客户端 | `httpx`、`requests`、`aiohttp` |
| Web 框架 | `fastapi`、`flask`、`django` |
| 数据 | `numpy`、`pandas`、`polars`、`matplotlib` |
| 机器学习 | `scikit-learn`、`pytorch`、`xgboost` |
| CLI | `typer`、`rich`、`loguru` |
| 数据库 | `sqlalchemy`、`asyncpg`、`psycopg` |
| 校验 | `pydantic`、`pydantic-settings` |

## 代码检查与格式化

```bash title="ruff：格式化和 lint 一个工具全干"
uv add --dev ruff
uv run ruff check .            # 检查
uv run ruff check --fix .      # 自动修复
uv run ruff format .           # 格式化（替代 black）
uv run ruff format --check .   # CI 里用
```

```toml title="ruff 配置"
[tool.ruff]
line-length = 88
target-version = "py312"

[tool.ruff.lint]
select = ["E", "F", "I", "UP", "B", "SIM", "RUF"]
ignore = ["E501"]

[tool.ruff.format]
quote-style = "double"
```

| 工具 | 作用 | 现状 |
| --- | --- | --- |
| `ruff format` | 格式化 | 替代 black |
| `ruff check` | lint | 替代 flake8 + isort + 一堆插件 |
| `mypy` | 类型检查 | 成熟，严格模式能发现真问题 |
| `pyright` | 类型检查 | VS Code 内置，快 |
| `pre-commit` | 提交前钩子 | 把上面几个串起来 |

```yaml title=".pre-commit-config.yaml"
repos:
  - repo: https://github.com/astral-sh/ruff-pre-commit
    rev: v0.6.9
    hooks:
      - id: ruff
        args: [--fix]
      - id: ruff-format
  - repo: https://github.com/pre-commit/mirrors-mypy
    rev: v1.11.2
    hooks:
      - id: mypy
        additional_dependencies: [pydantic]
```

::: tip 类型检查从 `check_untyped_defs` 开始
已有项目直接开 `strict = true` 会报出上千条错误。先开 `check_untyped_defs = true` 和 `disallow_untyped_defs` 分模块推进，比一次性重构现实。
:::

## 从 requirements.txt 迁移

```bash title="迁移步骤"
# 1. 旧项目导入现有依赖
uv init --bare                 # 只生成 pyproject.toml
uv add -r requirements.txt
# 2. 检查 pyproject.toml 里的约束是否合理
# 3. 删除 requirements.txt，提交 uv.lock
uv sync
```

## 小结

- 用 `uv python install` 装解释器，不污染系统，多版本并存无需配置。
- `sys.executable` 是确认「到底在跑哪个解释器」最可靠的办法。
- 每个项目一个虚拟环境，绝不往系统 Python 装包。
- `pyproject.toml` 声明直接依赖，`uv.lock` 记录完整依赖树，两个都要提交。
- 库宽松声明版本范围，应用用锁文件锁定，不要在库里写 `==`。
- `ruff` 一个工具搞定格式化和 lint，配合 `pre-commit` 自动执行。
- 类型检查在存量项目上分模块推进，别一步到位开 strict。
- 老项目从 `requirements.txt` 用 `uv add -r` 平滑迁移。
