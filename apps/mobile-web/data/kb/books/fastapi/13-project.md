单文件 `main.py` 能撑住的规模比大多数人以为的大：三五十个接口、几百行业务逻辑，放一个文件里反而好找。真正让人难受的不是行数，而是**改动开始互相干扰**：两个人同时加接口必冲突，测一个业务函数要先起整个应用，同一份配置在三个地方各写一遍。

把 demo 变成可交付的服务，靠的不是更多框架特性，而是一组约定：目录、配置、日志、异常、响应格式、版本化。它们不改变业务逻辑，但决定半年后这个项目还能不能改。

## 单文件什么时候开始拖累你

出现下面任意两条，就该动手拆了：

- 文件超过 500 行，`git log main.py` 一屏放不下最近的改动；
- 两个以上的人在同一文件里加接口，合并冲突每周都发生；
- 想测一个业务函数，却要先构造 `TestClient`、准备数据库、伪造登录态；
- 同一份配置在三个文件里各有一份默认值。

拆的依据不是「层」这个字，而是**依赖方向**。HTTP 层可以依赖业务层，业务层不能反过来 import `Request`；业务层可以依赖数据层，数据层不该认识 Pydantic 的响应模型。方向单向，替换其中一层才不会牵动全身。

::: key 分层只有一个判据
依赖方向必须单向：`api → services → repositories → models`，`schemas` 在两头被引用。业务层里出现 `from fastapi import Request` 就是信号：这一层被 HTTP 污染了，将来换 CLI、换定时任务都要复制代码。
:::

## 一套能活过两年的目录结构

目录长什么样不重要，重要的是边界写在哪里。中小型服务用下面这套就够，再大只是往里加文件：

```text title="项目结构"
app/
  main.py                 # 只做组装：中间件、异常、路由
  api/
    deps.py               # 跨路由复用的依赖
    v1/
      __init__.py         # 聚合 v1 路由
      routers/*.py        # users.py、orders.py
  core/
    config.py             # Settings
    security.py           # 密码哈希、JWT
    exceptions.py         # AppError 与全局 handler
    logging.py
    middleware.py
  db/
    base.py               # DeclarativeBase
    session.py            # engine / sessionmaker
  models/                 # SQLAlchemy ORM
  schemas/                # Pydantic 请求与响应契约
  services/               # 业务规则、事务边界
  repositories/           # 查询与持久化
  ws/manager.py           # 第 15 章
  worker.py               # 队列入口，第 15 章
tests/
  conftest.py
  api/test_orders.py
alembic/versions/
pyproject.toml
```

| 层 | 只做 | 不要做 |
| --- | --- | --- |
| `routers` | 解析请求、鉴权、调用 service、组装响应 | 写 SQL、拼业务规则 |
| `services` | 业务规则、事务边界、编排多个 repository | import `Request` / 抛 `HTTPException` |
| `repositories` | 单表或单聚合的查询与写入 | 权限判断、发邮件、调外部接口 |
| `models` | ORM 映射与关系 | 直接当响应模型返回 |
| `schemas` | 请求与响应的契约 | 放 ORM 关系和懒加载 |
| `core` | 配置、日志、安全、异常 | 依赖具体业务模块 |

几条硬规矩比目录本身重要：一个 router 文件对应一个资源，超过 300 行按子资源拆；service 只收普通参数和 schema，不收 `Request`；repository 不自己 `commit()`，跨表事务放 service。`models` 和 `schemas` 分开也不是教条——ORM 对象带着会话状态、懒加载和 `password_hash` 这类字段，直接返回容易把不该给的东西漏出去。

::: note 目录结构不是 KPI
小项目可以只有 `main.py` + `routers/` + `models.py`。分层的目的是让改动局部化，不是为了凑齐目录。等某一层真的出现第二个实现，再拆。
:::

## 配置：把环境差异关进一个类

散落的 `os.getenv` 有三个问题：名字拼错不报错、类型永远是字符串、默认值各写各的。`pydantic-settings` 把三件事一起解决：字段名就是配置名，类型就是校验规则，默认值只有一处。

```python title="app/core/config.py"
from functools import lru_cache
from typing import Literal

from pydantic import BaseModel, Field, SecretStr
from pydantic_settings import BaseSettings, SettingsConfigDict


class DatabaseSettings(BaseModel):
    url: str = "postgresql+asyncpg://postgres:postgres@localhost:5432/app"
    pool_size: int = 10


class Settings(BaseSettings):
    model_config = SettingsConfigDict(
        env_file=".env",
        env_prefix="APP_",
        env_nested_delimiter="__",
    )

    env: Literal["dev", "staging", "prod"] = "dev"
    debug: bool = False
    secret_key: SecretStr
    cors_origins: list[str] = Field(default_factory=list)
    database: DatabaseSettings = Field(default_factory=DatabaseSettings)
    sentry_dsn: SecretStr | None = None

    @property
    def is_prod(self) -> bool:
        return self.env == "prod"


@lru_cache
def get_settings() -> Settings:
    return Settings()
```

嵌套配置靠双下划线：`APP_DATABASE__URL` 覆盖 `database.url`。`SecretStr` 在日志和 `repr()` 里只显示 `**********`，要真值必须显式 `.get_secret_value()`，这样「不小心把配置打出来」不会变成事故。`@lru_cache` 保证整个进程只解析一次，测试里用 `get_settings.cache_clear()` 或覆盖依赖。连接池参数不要在用的地方才读，`app/db/session.py` 在模块加载时用 `Settings` 构造一次 `engine`。

::: warn 密钥不进仓库
`.env` 必须写进 `.gitignore`，仓库里只留 `.env.example`。CI 用平台的 secret 注入环境变量，镜像里不 `COPY .env`。已经提交过的密钥当作泄露处理：立刻轮换，而不是从 Git 历史里删掉就完事。
:::

## 日志：先让每行日志能串起来

线上排查问题，日志要同时满足三件事：机器能解析、同一次请求的日志能串起来（request ID）、第三方库走同一条出口。标准库的 `logging` 全都能做，不需要新依赖。

```python title="app/core/logging.py"
import json
import logging
from contextvars import ContextVar

request_id_ctx: ContextVar[str] = ContextVar("request_id", default="-")
BASE_KEYS = set(logging.makeLogRecord({}).__dict__)  # 标准字段，其余当作附加字段


class JsonFormatter(logging.Formatter):
    def format(self, record: logging.LogRecord) -> str:
        payload = {
            "ts": self.formatTime(record, "%Y-%m-%dT%H:%M:%S%z"),
            "level": record.levelname,
            "logger": record.name,
            "msg": record.getMessage(),
            "request_id": request_id_ctx.get(),
        }
        for key, value in record.__dict__.items():
            if key not in BASE_KEYS and key not in ("message", "asctime"):
                payload[key] = value
        if record.exc_info:
            payload["exc"] = self.formatException(record.exc_info)
        return json.dumps(payload, ensure_ascii=False, default=str)


LOGGING_CONFIG = {
    "version": 1,
    "disable_existing_loggers": False,
    "formatters": {"json": {"()": "app.core.logging.JsonFormatter"}},
    "handlers": {"stdout": {
        "class": "logging.StreamHandler",
        "formatter": "json",
        "stream": "ext://sys.stdout",
    }},
    "loggers": {
        "app": {"handlers": ["stdout"], "level": "INFO", "propagate": False},
        "uvicorn": {"handlers": ["stdout"], "level": "INFO", "propagate": False},
        "uvicorn.access": {"handlers": [], "level": "WARNING", "propagate": False},
    },
    "root": {"handlers": ["stdout"], "level": "WARNING"},
}
```

关键是 `"disable_existing_loggers": False`：Uvicorn 在导入应用之前就配好了 logger，导入时再跑 `dictConfig` 不能把它们静默关掉。把 `uvicorn` 指向同一个 handler，启动、关闭、worker 异常也会变成 JSON；`uvicorn.access` 的 handler 清空，访问日志改由中间件记录，才能带上 request ID 和耗时。

```python title="app/core/middleware.py"
import logging
import time
import uuid
from collections.abc import Awaitable, Callable

from starlette.requests import Request
from starlette.responses import Response

from app.core.logging import request_id_ctx

logger = logging.getLogger("app.access")


async def request_context(
    request: Request,
    call_next: Callable[[Request], Awaitable[Response]],
) -> Response:
    rid = request.headers.get("X-Request-ID") or uuid.uuid4().hex[:16]
    token = request_id_ctx.set(rid)
    started = time.perf_counter()
    try:
        response = await call_next(request)
        logger.info("request", extra={
            "method": request.method,
            "path": request.url.path,
            "status": response.status_code,
            "duration_ms": round((time.perf_counter() - started) * 1000, 1),
        })
        response.headers["X-Request-ID"] = rid
        return response
    finally:
        request_id_ctx.reset(token)
```

在 `create_app()` 里用 `app.add_middleware(BaseHTTPMiddleware, dispatch=request_context)` 注册。请求头带了 `X-Request-ID` 就沿用，没带就生成；网关、前端、后端共用这个值，查一次请求只要 grep 一个字符串。上线后先看两条日志：`request` 找慢请求，`unhandled` 找 500。

## 异常：别让 500 变成万能答案

第 6 章给过异常层级的骨架。放进项目里还缺三件事：handler 集中注册、404/405 这类框架异常统一格式、未捕获异常记堆栈但不把堆栈返回给客户端。

```python title="app/core/exceptions.py"
import logging
from typing import Any

from fastapi import FastAPI, Request, status
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse
from starlette.exceptions import HTTPException as StarletteHTTPException

logger = logging.getLogger("app.errors")


class AppError(Exception):
    code = "bad_request"
    status_code = status.HTTP_400_BAD_REQUEST

    def __init__(self, message: str, *, code: str | None = None, details: Any = None) -> None:
        super().__init__(message)
        self.message, self.details = message, details
        if code:
            self.code = code


class NotFoundError(AppError):
    code, status_code = "not_found", status.HTTP_404_NOT_FOUND


def body(code: str, message: str, details: Any = None) -> dict[str, Any]:
    return {"code": code, "message": message, "details": details}


def register_exception_handlers(app: FastAPI) -> None:
    @app.exception_handler(AppError)
    async def on_app_error(request: Request, exc: AppError) -> JSONResponse:
        logger.warning("app_error", extra={"code": exc.code, "path": request.url.path})
        return JSONResponse(
            content=body(exc.code, exc.message, exc.details),
            status_code=exc.status_code,
        )

    @app.exception_handler(RequestValidationError)
    async def on_validation(request: Request, exc: RequestValidationError) -> JSONResponse:
        details = [
            {"field": ".".join(str(p) for p in e["loc"]), "message": e["msg"]}
            for e in exc.errors()
        ]
        return JSONResponse(
            content=body("validation_error", "请求参数校验失败", details),
            status_code=422,
        )

    @app.exception_handler(StarletteHTTPException)
    async def on_http_error(request: Request, exc: StarletteHTTPException) -> JSONResponse:
        return JSONResponse(
            content=body("http_error", str(exc.detail)),
            status_code=exc.status_code,
            headers=exc.headers,
        )

    @app.exception_handler(Exception)
    async def on_unexpected(request: Request, exc: Exception) -> JSONResponse:
        logger.exception("unhandled", extra={"path": request.url.path})
        return JSONResponse(content=body("internal_error", "服务内部错误"), status_code=500)
```

错误码集中在一个模块里，前端才能写统一的提示映射。`details` 放结构化补充（哪个字段错了），`message` 给人看，`code` 给程序判断。最后一个 handler 只做三件事：记日志、返回 500、不泄露细节。

::: danger 吞异常比报错更可怕
`except Exception: pass`，或者把所有错误包成 200 + `{"code": 500}`，会让「参数写错」和「数据库挂了」在日志里长得一样。只捕获你真正能处理的异常，其余交给全局 handler 记堆栈。监控按 5xx 报警，别按业务码猜。
:::

## 响应格式：包不包一层

第 6 章讲过取舍，这里把它变成可复用的代码并给判断表。结论：**对外 API 不包，状态码本身就是语义；内部系统如果前端坚持统一包裹，再包，并且只包一层**。

| 方案 | 好处 | 代价 | 适合 |
| --- | --- | --- | --- |
| 直接返回资源 | 状态码、缓存、监控、网关都按 HTTP 语义工作 | 错误结构要单独约定 | 对外开放 API、SDK |
| 包 `{code, data, message}` | 前端一个拦截器处理所有响应 | 200 里可能藏错误，监控失真 | 内部系统、历史约定 |

真要包，泛型模型只写一次：

```python title="app/schemas/common.py"
from typing import Generic, TypeVar

from pydantic import BaseModel

T = TypeVar("T")


class ApiResponse(BaseModel, Generic[T]):
    code: str = "ok"
    message: str = "success"
    data: T | None = None


class Page(BaseModel, Generic[T]):
    items: list[T]
    total: int
    limit: int
    offset: int
```

用法是 `response_model=ApiResponse[UserOut]`，OpenAPI 会展开成完整 schema，生成客户端不丢类型。`Page` 与第 9 章的分页字段保持一致，前端一个表格组件能复用到所有列表接口。（Python 3.12+ 可以直接写 `class ApiResponse[T](BaseModel)`，不需要 `TypeVar`。）

## 版本化：破坏性变更怎么发

先明确什么算破坏性变更：删字段、改字段类型、改字段含义、把可选参数改成必填、改错误码、改默认排序。这些都不能原地改，线上总有旧客户端。

版本号放 URL 最省事：网关、日志、缓存、文档都能按前缀分流。放请求头（`Accept: application/vnd.api+json; version=2`）更「干净」，但排查时看不见，多数团队不值得。

```python title="app/api/v1/__init__.py"
from fastapi import APIRouter

from app.api.v1.routers import orders, users

api_router = APIRouter(prefix="/v1")
api_router.include_router(users.router, prefix="/users", tags=["用户"])
api_router.include_router(orders.router, prefix="/orders", tags=["订单"])
```

`main.py` 再 `app.include_router(api_router, prefix="/api")`，最终路径是 `/api/v1/orders`。发新版时复制一份 `v2/`，`v1` 只修安全漏洞；旧接口标 `deprecated=True`，文档写清移除版本：

```python title="app/api/v1/routers/orders.py"
from fastapi import APIRouter, status

from app.api.deps import OrderServiceDep
from app.schemas.order import OrderCreate, OrderOut

router = APIRouter()


@router.post(
    "",
    response_model=OrderOut,
    status_code=status.HTTP_201_CREATED,
    operation_id="orders_create",
    summary="创建订单",
    description="创建后进入待支付状态，30 分钟内未支付自动取消。",
    responses={409: {"description": "库存不足"}, 422: {"description": "参数校验失败"}},
)
async def create_order(payload: OrderCreate, service: OrderServiceDep) -> OrderOut:
    return await service.create(payload)


@router.get("/{order_id}/status", response_model=OrderOut, deprecated=True)
async def legacy_status(order_id: int, service: OrderServiceDep) -> OrderOut:
    return await service.get(order_id)
```

弃用要有节奏：先标记、再看旧版本的调用量、最后下线。没有监控就不知道谁还在调，标了半年也不敢删。

## OpenAPI：让文档替你说话

`/docs` 能看，不代表文档合格。对外 API 至少要补四类元数据：分组描述（`openapi_tags`）、接口的 `summary` 与 `description`、可能的错误响应（`responses`）、稳定的 `operation_id`。

```python title="app/core/openapi.py"
TAGS_METADATA = [
    {"name": "用户", "description": "注册、登录与资料维护"},
    {"name": "订单", "description": "下单、支付与查询"},
]

API_DESCRIPTION = """
## 认证
除登录接口外，都需要 `Authorization: Bearer <token>`。
"""
```

`operation_id` 要全局唯一，前端和 SDK 生成器靠它命名方法；默认值是「函数名 + 路径」，改函数名客户端就全变，所以值得手写。健康检查、指标、内部调试路由加 `include_in_schema=False`，别让它们出现在对外文档里。生产环境要关文档就 `docs_url=None` 且 `openapi_url=None`——只关页面，schema 还在。

## 分页、过滤、排序的约定

分页是接口契约里最容易各写各的部分。建议全项目统一参数名和响应字段，前端只写一次表格组件。

| 维度 | offset-limit | cursor（keyset） |
| --- | --- | --- |
| 实现成本 | 低，`LIMIT/OFFSET` 即可 | 中，要设计排序键与游标编码 |
| 深页性能 | 越翻越慢，要扫过前 N 行 | 稳定，走索引直接定位 |
| 数据一致性 | 期间插入或删除会漏行、重复 | 不受新数据影响 |
| 跳页 | 支持 | 不支持，只能上一页 / 下一页 |
| 适合 | 后台管理、导出、数据量小 | 信息流、时间线、大表 |

参数用依赖收口，URL 上只出现 `limit` 和 `offset`：

```python title="app/api/deps.py"
from typing import Annotated

from fastapi import Depends, Query
from pydantic import BaseModel, Field


class PageParams(BaseModel):
    limit: int = Field(20, ge=1, le=100)
    offset: int = Field(0, ge=0)


def pagination(
    limit: Annotated[int, Query(ge=1, le=100, description="每页条数")] = 20,
    offset: Annotated[int, Query(ge=0, description="跳过多少条")] = 0,
) -> PageParams:
    return PageParams(limit=limit, offset=offset)


PageDep = Annotated[PageParams, Depends(pagination)]
```

路由里只做参数拼接，查询交给 service 和 repository：

```python title="app/api/v1/routers/orders.py（列表接口，接上文 import）"
from typing import Annotated, Literal

from fastapi import Query

from app.api.deps import PageDep
from app.schemas.common import Page


@router.get("", response_model=Page[OrderOut], operation_id="orders_list")
async def list_orders(
    params: PageDep,
    service: OrderServiceDep,
    status_filter: Annotated[Literal["pending", "paid"] | None, Query(alias="status")] = None,
    sort: Annotated[Literal["created_at", "-created_at", "amount"], Query()] = "-created_at",
) -> Page[OrderOut]:
    items, total = await service.list(
        offset=params.offset,
        limit=params.limit,
        status=status_filter,
        sort=sort,
    )
    return Page[OrderOut](items=items, total=total, limit=params.limit, offset=params.offset)
```

排序字段必须是白名单。`sort` 用 `Literal` 约束后，service 再映射成 SQLAlchemy 的列对象，绝不能把用户输入拼进 `ORDER BY`。游标分页把 `(created_at, id)` 编码成 base64，查询用 `WHERE (created_at, id) < (:created_at, :id)`；它不能跳页，只用在真正需要的大表上。过滤参数别设计成万能 `q`，每加一个条件就加一个显式参数，索引才对得上。

## main.py 只做组装

到这里，`main.py` 只剩「把零件接起来」：

```python title="app/main.py"
import logging.config
from collections.abc import AsyncIterator
from contextlib import asynccontextmanager

from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware
from fastapi.middleware.gzip import GZipMiddleware
from starlette.middleware.base import BaseHTTPMiddleware

from app.api.v1 import api_router
from app.core.config import get_settings
from app.core.exceptions import register_exception_handlers
from app.core.logging import LOGGING_CONFIG
from app.core.middleware import request_context
from app.core.openapi import API_DESCRIPTION, TAGS_METADATA
from app.db.session import engine

logging.config.dictConfig(LOGGING_CONFIG)
logger = logging.getLogger("app")
settings = get_settings()


@asynccontextmanager
async def lifespan(app: FastAPI) -> AsyncIterator[None]:
    logger.info("startup", extra={"env": settings.env})
    yield
    await engine.dispose()


def create_app() -> FastAPI:
    app = FastAPI(
        title="Orders API",
        version="1.4.0",
        description=API_DESCRIPTION,
        openapi_tags=TAGS_METADATA,
        lifespan=lifespan,
        docs_url=None if settings.is_prod else "/docs",
    )
    app.add_middleware(BaseHTTPMiddleware, dispatch=request_context)
    app.add_middleware(GZipMiddleware, minimum_size=1024)
    app.add_middleware(CORSMiddleware, allow_origins=settings.cors_origins,
                       allow_credentials=True, allow_methods=["*"], allow_headers=["*"])
    register_exception_handlers(app)
    app.include_router(api_router, prefix="/api")
    return app


app = create_app()
```

中间件顺序是反的：**后 `add_middleware` 的先执行**。`request_context` 先加，最靠内；`CORSMiddleware` 最后加，最靠外，连 500 响应也会带 CORS 头，否则前端只能看到 `CORS error`，真正的错误被藏起来。

`create_app()` 工厂值得保留：测试里可以换配置、覆盖依赖，不必重新 import 模块。`lifespan` 只放进程级资源（连接池、HTTP 客户端、队列连接），不要放迁移和一次性数据修复——多 worker 下它们会被执行多次。

## 小结

- 单文件撑不住的信号是改动互相干扰，不是行数；
- 依赖方向单向：router 不写 SQL，service 不认识 `Request`，repository 不提交事务；
- 配置只从 `Settings` 读，嵌套用 `__`，密钥用 `SecretStr`，`.env` 不进仓库；
- 日志要 JSON、带 `request_id`，并接管 Uvicorn 的 logger，别让两套格式混着输出；
- 业务异常继承 `AppError`，校验错误统一成 `{code, message, details}`，500 只留给真 bug；
- 版本前缀进 URL，破坏性变更发新版本，旧路由标 `deprecated=True` 并观察调用量；
- `operation_id`、`responses`、`tags` 是对外契约的一部分，不是装饰；
- `main.py` 只做组装，中间件顺序和 lifespan 在这里一次写对。

工程结构定下来，下一步是让它在服务器上稳定运行：进程怎么开、镜像怎么打、健康检查查什么。
