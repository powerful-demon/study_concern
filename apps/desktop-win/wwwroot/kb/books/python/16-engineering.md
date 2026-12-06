一个 Python 项目在三个月后还能被别人接手，靠的不是代码写得巧，而是环境能复现、依赖能锁定、检查能自动跑。这一章讲怎么把这三件事做好。

## 从 uv 开始

`uv` 是目前最快、最省心的 Python 项目管理工具：一个二进制搞定安装解释器、创建虚拟环境、装依赖、锁版本、跑脚本。

```bash title="安装 uv"
# macOS / Linux
curl -LsSf https://astral.sh/uv/install.sh | sh
# Windows (PowerShell)
powershell -Command "irm https://astral.sh/uv/install.ps1 | iex"
# 或用 pipx
pipx install uv
```

```bash title="常用命令"
uv python install 3.14          # 安装解释器（不需要系统里已有 Python）
uv python pin 3.14             # 写进 .python-version
uv init my-app                 # 新建项目（生成 pyproject.toml）
uv venv                        # 创建 .venv
uv add httpx pydantic          # 加运行时依赖
uv add --dev pytest ruff mypy  # 加开发依赖
uv remove httpx                # 移除依赖
uv sync                        # 按 uv.lock 精确同步环境
uv run python main.py          # 在项目环境里执行
uv run pytest -q
uv lock --upgrade              # 升级依赖并重写锁文件
```

::: tip uv 的两个关键点
`uv run` 会自动创建/同步环境，不需要先手动 activate；`uv.lock` 必须提交到 Git，它保证了所有人装出完全一致的依赖树。
:::

## pyproject.toml

现代项目的唯一配置入口，取代了 `setup.py`、`setup.cfg`、`requirements.txt` 的分散配置。

```toml title="pyproject.toml"
[project]
name = "my-app"
version = "0.1.0"
description = "A small service"
readme = "README.md"
requires-python = ">=3.11"
dependencies = [
    "httpx>=0.27",
    "pydantic>=2.7,<3",
    "sqlalchemy>=2.0",
]

[project.optional-dependencies]
dev = ["pytest>=8", "pytest-cov", "ruff", "mypy"]

[project.scripts]
my-app = "my_app.cli:main"          # 安装后得到 my-app 命令

[build-system]
requires = ["hatchling"]
build-backend = "hatchling.build"

[tool.ruff]
line-length = 88
target-version = "py311"

[tool.ruff.lint]
select = ["E", "F", "I", "UP", "B", "SIM"]

[tool.mypy]
python_version = "3.11"
strict = true

[tool.pytest.ini_options]
testpaths = ["tests"]
addopts = "-q --strict-markers"
```

| 字段 | 作用 |
| --- | --- |
| `dependencies` | 运行时依赖，带版本约束 |
| `optional-dependencies` | 分组依赖，如 `dev`、`docs`、`gpu` |
| `project.scripts` | 暴露命令行入口 |
| `requires-python` | 声明支持的最低版本，工具据此检查语法 |
| `build-system` | 打包后端（hatchling / setuptools / poetry） |

::: note 版本约束写法
`>=1.2` 表示最低版本；`>=1.2,<2` 表示不跨大版本；`==1.2.3` 是精确锁定（只在应用里用，库不要这样写）。库应尽量放宽下界、不设上界，把锁定交给应用方的锁文件。
:::

## 虚拟环境

虚拟环境是一个独立目录，里面有自己的 `site-packages`，让不同项目的依赖互不干扰。

```bash title="venv 基础操作"
python -m venv .venv            # 创建
source .venv/bin/activate       # Linux/macOS 激活
.venv\Scripts\activate          # Windows 激活
deactivate                      # 退出
python -m pip install -r requirements.txt
```

::: warn 别把依赖装进全局环境
系统 Python 的 `site-packages` 一旦被污染，很难还原，还可能破坏系统自带的工具。任何项目都应该有自己的环境，这就是 PEP 668 在多数发行版上禁止全局 `pip install` 的原因。
:::

## 项目结构

```text title="目录布局"
my-app/
├── pyproject.toml
├── uv.lock
├── README.md
├── .python-version
├── src/
│   └── my_app/
│       ├── __init__.py
│       ├── cli.py
│       ├── config.py
│       ├── models.py
│       ├── services/
│       │   ├── __init__.py
│       │   └── orders.py
│       └── py.typed            # 声明本包带类型注解
├── tests/
│   ├── conftest.py
│   └── test_orders.py
└── deploy/
    └── Dockerfile
```

::: key src 布局的好处
源码放进 `src/`，可以避免「当前目录被当成可导入包」造成的假阳性——你没安装自己的包时，测试会因为导入失败而暴露，而不是从本地目录偷到一份旧代码。
:::

## 日志

用标准库 `logging` 而不是 `print`：有级别、有结构、可输出到文件、可按模块过滤。

```python title="logging 配置"
import logging.config

LOGGING = {
    "version": 1,
    "disable_existing_loggers": False,
    "formatters": {
        "std": {
            "format": "%(asctime)s %(levelname)s "
                      "%(name)s %(message)s",
            "datefmt": "%Y-%m-%d %H:%M:%S",
        }
    },
    "handlers": {
        "console": {
            "class": "logging.StreamHandler",
            "formatter": "std",
        },
        "file": {
            "class": "logging.handlers.RotatingFileHandler",
            "filename": "app.log",
            "maxBytes": 10_000_000,
            "backupCount": 5,
            "formatter": "std",
        },
    },
    "root": {"level": "INFO", "handlers": ["console", "file"]},
}

logging.config.dictConfig(LOGGING)
log = logging.getLogger(__name__)
log.info("service started", extra={"port": 8000})
```

| 级别 | 用途 |
| --- | --- |
| `DEBUG` | 开发细节，线上关闭 |
| `INFO` | 关键流程节点 |
| `WARNING` | 可恢复的异常情况 |
| `ERROR` | 功能失败但进程还活着 |
| `CRITICAL` | 进程无法继续 |

::: warn 热点代码不要写 f-string 拼日志
`log.debug(f"{big}")` 即使级别不够也会先格式化。用 `log.debug("%s", big)`，参数只在需要输出时才求值。
:::

## 配置管理

配置和代码分离：敏感信息放环境变量，默认值写在代码里。

```python title="config.py"
from functools import lru_cache
from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    model_config = SettingsConfigDict(
        env_file=".env", env_prefix="APP_", extra="ignore"
    )

    debug: bool = False
    database_url: str = "sqlite:///local.db"
    redis_url: str = "redis://localhost:6379/0"
    workers: int = 4
    secret_key: str = ""


@lru_cache
def get_settings() -> Settings:
    return Settings()
```

```python title=".env（不要提交）"
APP_DEBUG=true
APP_DATABASE_URL=postgresql://user:pass@localhost/app
APP_SECRET_KEY=change-me
```

## Docker 部署

```dockerfile title="Dockerfile"
FROM python:3.14-slim AS base
ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1 \
    UV_COMPILE_BYTECODE=1

# uv 单独拷贝进来
COPY --from=ghcr.io/astral-sh/uv:latest /uv /bin/uv
WORKDIR /app

# 先只拷依赖描述，利用层缓存
COPY pyproject.toml uv.lock ./
RUN uv sync --frozen --no-dev --no-install-project

COPY src ./src
RUN uv sync --frozen --no-dev

CMD ["uv", "run", "--no-sync", "python", "-m", "my_app"]
```

```text title=".dockerignore"
.venv/
__pycache__/
*.pyc
.git/
tests/
.env
```

::: tip 镜像瘦身三招
用 `-slim` 基础镜像；先装依赖再拷源码，改代码不触发重装；多阶段构建，把 uv 和构建缓存留在 builder 阶段。
:::

## CI

```yaml title=".github/workflows/ci.yml"
name: CI
on: [push, pull_request]
jobs:
  test:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: astral-sh/setup-uv@v3
        with:
          enable-cache: true
      - run: uv python install
      - run: uv sync --frozen
      - run: uv run ruff check .
      - run: uv run ruff format --check .
      - run: uv run mypy src
      - run: uv run pytest --cov=my_app --cov-fail-under=80
```

## 发布到 PyPI

```bash title="打包与发布"
uv build                       # 生成 dist/*.whl 和 *.tar.gz
uv run twine check dist/*
uv publish                     # 需要 TWINE_USERNAME/__token__
```

::: note 库和应用的差别
**应用**（要部署的东西）锁死版本、`uv.lock` 入库；**库**（给别人 import 的东西）只声明宽松的版本范围，绝不锁依赖，且必须写 `py.typed` 携带类型信息。
:::

## 小结

- `uv` 一个工具覆盖解释器安装、环境、依赖、锁文件、执行，新项目优先用它。
- `pyproject.toml` 是唯一的配置入口，依赖、脚本入口、工具配置都放这里。
- `uv.lock` 必须提交；应用的依赖锁死，库只声明范围。
- 每个项目独立虚拟环境，绝不往全局 `site-packages` 装东西。
- 用 `src/` 布局，避免本地目录冒充已安装的包。
- 日志用 `logging` 的惰性格式化，热点路径不要拼 f-string。
- 配置用 `pydantic-settings` 从环境变量读，密钥不进代码、不进 Git。
- Docker 先拷依赖描述再拷源码，CI 里用 `--frozen` 保证可复现。
