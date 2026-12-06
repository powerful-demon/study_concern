这一章的目标很具体：装好环境、跑通第一个接口、看懂自动文档，最后把代码放进一个以后不用推倒重来的目录结构里。

## 安装

推荐用虚拟环境隔离依赖。Python 3.11 或 3.12 都可以，3.13 也已经支持。

```bash title="创建项目与虚拟环境"
mkdir fastapi-playground && cd fastapi-playground
python -m venv .venv

# Windows
.venv\Scripts\activate
# macOS / Linux
source .venv/bin/activate

pip install "fastapi[standard]"
```

`fastapi[standard]` 会一并安装：

| 包 | 作用 |
| --- | --- |
| `fastapi` | 框架本体 |
| `uvicorn` | ASGI 服务器 |
| `fastapi-cli` | 提供 `fastapi dev` / `fastapi run` 命令 |
| `httpx` | `TestClient` 的底层 |
| `jinja2` | 模板渲染 |
| `python-multipart` | 表单与文件上传 |
| `email-validator` | `EmailStr` 校验 |

如果你用 `uv`，等价写法是 `uv add "fastapi[standard]"`；用 Poetry 就是 `poetry add "fastapi[standard]"`。用什么工具不重要，**把版本锁进 `pyproject.toml` 或 `requirements.txt`** 才重要。

::: warn 不要只装 fastapi
只 `pip install fastapi` 不会装 Uvicorn，也不会装 `python-multipart`。后果是：启动时找不到命令，或者上传文件时运行时报错。除非你有意精简依赖，否则直接用 `fastapi[standard]`。
:::

## 第一个应用

新建 `main.py`：

```python title="main.py"
from fastapi import FastAPI

app = FastAPI()

@app.get("/")
async def read_root():
    return {"message": "Hello FastAPI"}

@app.get("/items/{item_id}")
async def read_item(item_id: int, q: str | None = None):
    return {"item_id": item_id, "q": q}
```

启动：

```bash title="开发模式"
fastapi dev main.py
```

看到 `Uvicorn running on http://127.0.0.1:8000` 就成功了。打开浏览器：

- <http://127.0.0.1:8000/> 返回 JSON；
- <http://127.0.0.1:8000/docs> 是 Swagger UI；
- <http://127.0.0.1:8000/redoc> 是 ReDoc。

`fastapi dev` 默认开启热重载、监听 `127.0.0.1:8000`，并且把日志级别调成适合开发的样子。不想用这个命令，等价的传统写法是：

```bash title="用 uvicorn 启动"
uvicorn main:app --reload --port 8000
```

`main:app` 的含义是「`main.py` 文件里的 `app` 对象」。如果文件在 `app/main.py`，就写成 `app.main:app`。

::: tip 为什么两个命令都要会
`fastapi dev` 在本地最省事，但很多团队的启动脚本、Dockerfile、进程管理器里写的是 `uvicorn`。部署章节会用到后者，先混个脸熟。
:::

## 请求是怎么走到函数里的

以 `/items/42?q=book` 为例，FastAPI 做了这些事：

1. 用路由表匹配到 `/items/{item_id}`；
2. 把 `"42"` 按注解 `int` 转成 `42`，转不了就返回 422；
3. 把查询串里的 `q` 取出来，没有就是 `None`；
4. 检查函数签名里还有没有别的东西要注入（`Depends`、`Header` 等）；
5. 调用函数，拿到返回值；
6. 按返回值类型或 `response_model` 序列化成 JSON；
7. 写回响应，同时把这次调用的信息记进 OpenAPI 文档。

第 2 步和第 3 步的细节在下一章展开，第 5 步的依赖注入在第 7 章。现在只要记住：**你在签名里写的东西，就是 FastAPI 的输入契约**。

## 看懂自动文档

访问 `/docs`，你会看到两个接口，点开 `GET /items/{item_id}` 有一个「Try it out」按钮，可以直接填参数发请求。

文档里的信息全部来自代码：

- 路径和 HTTP 方法来自装饰器；
- 参数名、类型、是否必填来自函数签名；
- 描述来自函数的 docstring；
- 响应结构来自返回类型注解或 `response_model`；
- 错误响应 422 是 FastAPI 自动补上的。

给接口加一点说明，文档会立刻变好看：

```python title="main.py"
from fastapi import FastAPI

app = FastAPI(
    title="Playground API",
    description="FastAPI 学习手册的示例服务",
    version="0.1.0",
)

@app.get(
    "/items/{item_id}",
    summary="读取单个条目",
    tags=["items"],
    response_description="条目的详细信息",
)
async def read_item(item_id: int, q: str | None = None):
    """按 ID 读取条目。

    - **item_id**：条目编号，必须大于 0
    - **q**：可选的搜索词
    """
    return {"item_id": item_id, "q": q}
```

`summary`、`tags`、`response_description` 这些参数不影响运行逻辑，只影响文档。项目变大以后，它们是团队协作的重要信息。

## 项目骨架

一开始一个 `main.py` 就够了。但当文件超过三五百行、开始有第二个人改、写测试要 import 一堆东西时，就该拆了。下面这个结构足够撑到中型服务：

```text title="推荐的项目结构"
fastapi-playground/
├── app/
│   ├── __init__.py
│   ├── main.py              # 创建 app、注册路由和中间件
│   ├── api/
│   │   ├── __init__.py
│   │   ├── deps.py          # 公共依赖：数据库会话、当前用户
│   │   └── v1/
│   │       ├── __init__.py
│   │       └── routers/
│   │           ├── items.py
│   │           └── users.py
│   ├── core/
│   │   ├── config.py        # 配置
│   │   └── security.py      # 密码、JWT
│   ├── db/
│   │   └── session.py       # 引擎与会话工厂
│   ├── models/              # SQLAlchemy 模型
│   ├── schemas/             # Pydantic 模型
│   └── services/            # 业务逻辑
├── tests/
├── .env
├── .gitignore
├── pyproject.toml
└── README.md
```

先不用把所有目录建全。原则是：**按职责分，不按技术分层堆空文件夹**。只有 `items` 一个资源时，`app/api/v1/routers/items.py` 加 `app/schemas/item.py` 就够，其他目录等需要时再建。

对应的 `app/main.py` 大致是这样：

```python title="app/main.py"
from fastapi import FastAPI

from app.api.v1.routers import items

app = FastAPI(title="Playground API", version="0.1.0")
app.include_router(items.router, prefix="/api/v1")

@app.get("/healthz", tags=["ops"])
async def healthz():
    return {"status": "ok"}
```

```python title="app/api/v1/routers/items.py"
from fastapi import APIRouter

router = APIRouter(prefix="/items", tags=["items"])

@router.get("")
async def list_items():
    return []

@router.get("/{item_id}")
async def get_item(item_id: int):
    return {"item_id": item_id}
```

`include_router` 的 `prefix` 和 `APIRouter` 自己的 `prefix` 会拼在一起，最终路径是 `/api/v1/items`。关于 `APIRouter` 的完整用法在第 3 章。

## 配置放在环境变量里

不要把数据库密码写进代码。最小的做法是用 `pydantic-settings`：

```bash title="安装"
pip install pydantic-settings
```

```python title="app/core/config.py"
from functools import lru_cache

from pydantic_settings import BaseSettings, SettingsConfigDict

class Settings(BaseSettings):
    model_config = SettingsConfigDict(env_file=".env", extra="ignore")

    app_name: str = "Playground API"
    debug: bool = False
    database_url: str = "sqlite+aiosqlite:///./dev.db"
    secret_key: str = "change-me"

@lru_cache
def get_settings() -> Settings:
    return Settings()
```

```ini title=".env"
DEBUG=true
DATABASE_URL=postgresql+asyncpg://postgres:postgres@localhost:5432/playground
SECRET_KEY=dev-only-not-for-production
```

`get_settings()` 加了 `lru_cache`，整个进程只解析一次。需要的地方用 `Depends(get_settings)` 注入，测试时可以直接覆盖。配置的完整做法在第 13 章。

::: danger .env 不要提交
把 `.env` 写进 `.gitignore`，仓库里只保留 `.env.example`。密钥一旦进了 Git 历史，就算删掉也还能翻出来，必须轮换。
:::

## 开发工具链

不用一次配齐，但这几样建议第一天就装上：

| 工具 | 用途 | 命令 |
| --- | --- | --- |
| `ruff` | lint + 格式化，替代 flake8/black/isort | `ruff check . --fix` |
| `mypy` 或 `pyright` | 类型检查 | `mypy app` |
| `pytest` | 测试 | `pytest -q` |
| `pre-commit` | 提交前自动跑上面几项 | `pre-commit install` |

`pyproject.toml` 里加一段就够用：

```ini title="pyproject.toml"
[tool.ruff]
line-length = 100
target-version = "py311"

[tool.ruff.lint]
select = ["E", "F", "I", "UP", "B"]

[tool.pytest.ini_options]
testpaths = ["tests"]
```

类型检查对 FastAPI 项目价值很高：Pydantic 模型、依赖返回值、ORM 对象之间的类型错误，跑一遍 `mypy` 往往比运行时报错更早发现。

## 开发模式与生产模式

| 场景 | 命令 | 特点 |
| --- | --- | --- |
| 本地开发 | `fastapi dev main.py` | 热重载、详细日志、只监听本机 |
| 本地调试他人访问 | `fastapi dev main.py --host 0.0.0.0` | 手机或同事可以访问 |
| 生产 | `fastapi run main.py` 或 `uvicorn` | 不开重载、多 worker |
| 容器内 | `uvicorn app.main:app --host 0.0.0.0` | 由容器编排决定副本数 |

**永远不要在公网环境开 `--reload`。** 重载依赖文件监听，既浪费资源，也会在文件变动时短暂中断服务。

## 启动失败的常见原因

- `Error: Could not import module "main"`：当前目录不对，或者文件名不是 `main.py`；
- `Address already in use`：8000 端口被占用，换 `--port 8001`，或找出占用进程；
- 访问 `/docs` 是空白：检查 `docs_url` 是否被设成 `None`，或反向代理把路径吞了；
- 修改代码不生效：没用 `--reload`，或者改的不是被导入的那个文件；
- `ModuleNotFoundError: No module named 'app'`：在项目根目录启动，或把根目录加进 `PYTHONPATH`。

::: tip 一个容易忽略的细节
`uvicorn main:app` 里的 `app` 是**变量名**，不是文件名。你完全可以把 `FastAPI()` 实例叫 `api`，然后写 `uvicorn main:api`。
:::

## 小结

- 用 `pip install "fastapi[standard]"` 一次装齐运行、测试、表单所需依赖；
- 最小应用三行：创建 `app`、加装饰器、返回字典；
- `fastapi dev` 负责开发，`uvicorn` / `fastapi run` 负责生产；
- `/docs`、`/redoc`、`/openapi.json` 都是从代码实时生成的，不是手写文件；
- 项目结构按职责拆，先小后大，不要一上来堆空目录；
- 配置走环境变量，用 `pydantic-settings` + `lru_cache`；
- 第一天就装 ruff、pytest，类型检查能省下很多调试时间。

下一章进入路由与参数，这是每天写得最多的部分。
