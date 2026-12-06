Python 在后端最主流的用法是「API 服务 + 数据库 + 外部接口调用」。这一章讲这条链路上每个环节该用哪个库。

## 组件地图

| 环节 | 首选 | 备选 |
| --- | --- | --- |
| HTTP 客户端 | `httpx` | `requests`、`aiohttp` |
| Web 框架 | `fastapi` | `flask`、`django` |
| 数据校验 | `pydantic` v2 | 手写校验 |
| ORM | `sqlalchemy` 2.x | `sqlmodel`、`peewee` |
| HTML 解析 | `beautifulsoup4` + `lxml` | `selectolax` |
| 浏览器自动化 | `playwright` | `selenium` |
| 任务队列 | `celery` | `dramatiq`、`rq`、`arq` |

::: note 一条主线
FastAPI 把 pydantic 校验、类型注解、自动文档串成了一条流水线。选它意味着后面几乎所有数据都在 pydantic 模型里流动，因此**pydantic 是这个技术栈的核心，不是可选项**。
:::

## HTTP 客户端

```python title="httpx：同步与异步同一套 API"
import httpx

# 同步
with httpx.Client(base_url="https://api.example.com", timeout=10) as c:
    r = c.get("/users", params={"page": 1})
    r.raise_for_status()
    print(r.json())

# 异步
import asyncio

async def fetch_all(urls: list[str]) -> list[dict]:
    async with httpx.AsyncClient(timeout=10) as c:
        tasks = [c.get(u) for u in urls]
        resp = await asyncio.gather(*tasks)
    return [r.json() for r in resp]

print(len(asyncio.run(fetch_all(["https://httpbin.org/get"] * 3))))
```

| 库 | 异步 | HTTP/2 | 评价 |
| --- | --- | --- | --- |
| `requests` | 否 | 否 | 最经典，但已停止新功能开发 |
| `httpx` | 是 | 是 | requests 的现代替代，推荐 |
| `aiohttp` | 仅异步 | 否 | 老牌异步，API 略啰嗦 |

::: warn 一定要设 timeout
不设 timeout 的请求会一直挂着，线上表现为线程/连接池耗尽。httpx 默认 5 秒，但显式写上更清楚。
:::

## FastAPI

```python title="最小服务"
from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, EmailStr, Field

app = FastAPI(title="Orders")


class UserIn(BaseModel):
    name: str = Field(min_length=1, max_length=50)
    email: EmailStr


class UserOut(UserIn):
    id: int


DB: dict[int, UserOut] = {}


@app.post("/users", response_model=UserOut, status_code=201)
async def create_user(payload: UserIn) -> UserOut:
    uid = len(DB) + 1
    user = UserOut(id=uid, **payload.model_dump())
    DB[uid] = user
    return user


@app.get("/users/{uid}", response_model=UserOut)
async def get_user(uid: int) -> UserOut:
    if uid not in DB:
        raise HTTPException(404, "not found")
    return DB[uid]
```

启动与文档：

```bash title="运行"
uv add fastapi "uvicorn[standard]"
uv run uvicorn main:app --reload --port 8000
# 接口文档自动生成在 /docs（Swagger）和 /redoc
```

| 概念 | 作用 |
| --- | --- |
| `response_model` | 出参校验与字段裁剪 |
| `Depends` | 依赖注入（数据库会话、鉴权、分页） |
| `APIRouter` | 按模块拆分路由 |
| `BackgroundTasks` | 请求后执行轻量任务 |
| `lifespan` | 启动/关闭时建连、释放资源 |

```python title="依赖注入与 lifespan"
from contextlib import asynccontextmanager
from fastapi import Depends, FastAPI

@asynccontextmanager
async def lifespan(app: FastAPI):
    print("startup: 建立连接池")
    yield
    print("shutdown: 关闭连接池")

app = FastAPI(lifespan=lifespan)


def pagination(page: int = 1, size: int = 20) -> dict:
    return {"offset": (page - 1) * size, "limit": size}


@app.get("/items")
async def list_items(p: dict = Depends(pagination)) -> dict:
    return p
```

::: tip 别在 `async def` 里写同步阻塞
数据库驱动、文件读写、`requests.get` 都会阻塞事件循环。要么用异步驱动（`asyncpg`、`httpx`），要么把函数写成普通 `def`（FastAPI 会放到线程池里跑），要么 `await asyncio.to_thread(...)`。
:::

## pydantic v2

```python title="模型与校验"
from datetime import datetime
from typing import Annotated, Literal

from pydantic import BaseModel, Field, field_validator, ConfigDict


class Order(BaseModel):
    model_config = ConfigDict(str_strip_whitespace=True)

    id: int
    status: Literal["pending", "paid", "shipped"] = "pending"
    amount: Annotated[float, Field(gt=0)]
    created_at: datetime
    tags: list[str] = []

    @field_validator("tags")
    @classmethod
    def unique_tags(cls, v: list[str]) -> list[str]:
        return list(dict.fromkeys(v))


o = Order(id=1, amount=9.9, created_at="2024-05-01T10:00:00")
print(o.model_dump())
print(o.model_dump_json())
```

| 用法 | 说明 |
| --- | --- |
| `model_validate` | 从 dict 校验构造 |
| `model_dump(exclude_none=True)` | 转 dict 并裁剪字段 |
| `field_validator` | 单字段校验 |
| `model_validator(mode="after")` | 跨字段校验 |
| `TypeAdapter` | 给非 BaseModel 类型做校验 |

::: warn pydantic v1 与 v2 的差别
`validator` → `field_validator`、`parse_obj` → `model_validate`、`Config` 类 → `model_config`。装包时注意有的库还在用 v1，`pydantic>=2` 会连带升级，需要跑一遍测试。
:::

## SQLAlchemy 2.x

```python title="模型与异步会话"
from datetime import datetime
from sqlalchemy import DateTime, String, func, select
from sqlalchemy.ext.asyncio import AsyncSession, create_async_engine
from sqlalchemy.orm import DeclarativeBase, Mapped, mapped_column


class Base(DeclarativeBase):
    pass


class User(Base):
    __tablename__ = "users"

    id: Mapped[int] = mapped_column(primary_key=True)
    name: Mapped[str] = mapped_column(String(50), index=True)
    email: Mapped[str] = mapped_column(String(120), unique=True)
    created_at: Mapped[datetime] = mapped_column(
        DateTime, server_default=func.now()
    )


engine = create_async_engine("sqlite+aiosqlite:///app.db")


async def get_user(session: AsyncSession, uid: int) -> User | None:
    stmt = select(User).where(User.id == uid)
    return (await session.execute(stmt)).scalar_one_or_none()
```

```python title="增删改"
from sqlalchemy import delete, update

async with AsyncSession(engine) as s:
    s.add(User(name="ann", email="ann@example.com"))
    await s.commit()

    await s.execute(
        update(User).where(User.name == "ann").values(name="ann2")
    )
    await s.execute(delete(User).where(User.id == 9))
    await s.commit()
```

::: key 避免 N+1 查询
访问关联对象时懒加载会一条一条查库。用 `selectinload(User.orders)` 或 `joinedload` 显式预加载，SQL 数量从 N+1 降到 2。
:::

## 爬虫：解析与自动化

```python title="requests + BeautifulSoup"
import httpx
from bs4 import BeautifulSoup

r = httpx.get("https://example.com/news", timeout=10,
              headers={"User-Agent": "Mozilla/5.0"})
r.raise_for_status()

soup = BeautifulSoup(r.text, "lxml")     # lxml 比 html.parser 快
for li in soup.select("ul.news > li"):
    title = li.get_text(strip=True)
    link = li.find("a")["href"] if li.find("a") else ""
    print(title, link)
```

```python title="Playwright：需要 JS 渲染时"
from playwright.sync_api import sync_playwright

with sync_playwright() as p:
    browser = p.chromium.launch(headless=True)
    page = browser.new_page()
    page.goto("https://example.com", wait_until="networkidle")
    page.fill("input[name=q]", "python")
    page.keyboard.press("Enter")
    page.wait_for_selector(".result")
    print(page.locator(".result").first.inner_text())
    browser.close()
```

| 场景 | 工具 |
| --- | --- |
| 静态 HTML | `httpx` + `bs4` / `lxml` |
| 有 JSON 接口 | 直接调接口，别解析 HTML |
| JS 渲染 | `playwright` |
| 大规模并发抓取 | `scrapy` |
| 反爬较强 | 浏览器自动化 + 代理池 |

::: warn 爬虫的边界
先看 `robots.txt` 与站点条款，控制频率、设置合理 UA，别把对方服务器打挂。生产环境要加退避重试与缓存，同一 URL 不要反复抓。
:::

## 任务队列

```python title="Celery"
from celery import Celery

app = Celery("tasks", broker="redis://localhost:6379/0")


@app.task(bind=True, max_retries=3)
def send_mail(self, to: str) -> str:
    try:
        return f"sent to {to}"
    except Exception as exc:
        raise self.retry(exc=exc, countdown=5)
```

```bash title="启动"
celery -A tasks worker -l info -c 4
celery -A tasks beat -l info            # 定时任务
```

::: note 什么时候真的需要队列
只是「发个通知、写个日志」用 FastAPI 的 `BackgroundTasks` 就够。需要重试、削峰、定时、跨服务分发时才上 Celery；用异步栈的话 `arq` 比 Celery 轻得多。
:::

## 小结

- 新项目 HTTP 客户端用 `httpx`，同步异步同一套 API，都别忘了设 timeout。
- FastAPI + pydantic v2 + SQLAlchemy 2.x 是目前最顺手的组合。
- `response_model` 天然做字段裁剪，避免把内部字段漏给前端。
- pydantic 校验失败要转成友好的 422，别把内部堆栈暴露出去。
- SQLAlchemy 用 `selectinload` 预加载，避免 N+1 查询。
- 爬虫优先找 API，其次解析 HTML，最后才用 Playwright 渲染。
- Celery 只在需要重试、削峰、定时的时候引入，轻量场景 `BackgroundTasks` 足够。
- 异步框架里绝不调用阻塞函数，否则整个事件循环都会被拖住。
