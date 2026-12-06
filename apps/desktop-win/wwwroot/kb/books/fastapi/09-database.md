数据库这一层最容易出事。不是不会写 `select`，而是会话没关、事务边界错了、在异步代码里顺手访问了一个没加载的关系，线上报 `MissingGreenlet`，本地却复现不出来。

动手前先定三件事：用哪个 ORM、会话在哪里开、事务在哪里提交。定完，剩下都是查询写法。

## SQLAlchemy 2.0 还是 SQLModel

SQLModel 就是 SQLAlchemy 加一层 Pydantic，底层共用同一套引擎、会话和迁移。区别在于你愿意为「少写几个类」付出多少边界模糊的代价。

| 维度 | SQLAlchemy 2.0 | SQLModel |
| --- | --- | --- |
| 定位 | 完整的 ORM 与 SQL 工具包 | 在 SQLAlchemy 之上包一层 Pydantic |
| 模型写法 | `DeclarativeBase` + `Mapped` | 一个类同时是 ORM 模型和 Pydantic 模型 |
| 与 FastAPI 集成 | 另写 Pydantic schema 做出入参 | 模型可直接当响应体，省一层转换 |
| 学习成本 | 高，会话、identity map、加载策略都要懂 | 低，CRUD 场景开箱即用 |
| 复杂查询 | CTE、窗口函数、`selectinload` 全都支持 | 能用，复杂处要落回 SQLAlchemy 写法 |
| 迁移 | Alembic 原生 | 同一套 Alembic，metadata 换成 `SQLModel.metadata` |
| 生态资料 | 极多，报错基本都能搜到 | 少，遇到问题常要翻译成 SQLAlchemy |
| 适合 | 长期维护的业务系统、复杂查询 | 原型、内部工具、CRUD 为主的服务 |

服务会长期迭代、查询会越来越复杂（多表 join、聚合、批量更新），选 SQLAlchemy 2.0。它概念多，但每个概念都能对应到一条 SQL，出问题能一路查到语句。

SQLModel 省掉「ORM 模型 + 入参 + 出参」三份类，一个类既能当 `response_model` 又能落库。代价是边界模糊：带 `password_hash` 的模型很容易顺手被序列化出去。原型和内部工具用它很舒服，核心业务表建议还是分开。

不管选哪个，模型之外再写一层 Pydantic schema 都值得：`XxxCreate` 接请求，`XxxOut` 出响应，中间用 `model_validate(obj, from_attributes=True)` 转换。多写十几行，换来 API 契约和表结构各自演进。

## 异步引擎

同步引擎配 `async def` 会阻塞事件循环：驱动等网络时，整个进程都在等。异步必须换驱动，URL 里的 `+driver` 就是干这个的。

| 数据库 | 异步驱动 | URL |
| --- | --- | --- |
| PostgreSQL | `asyncpg` | `postgresql+asyncpg://user:pass@host:5432/db` |
| MySQL | `asyncmy` | `mysql+asyncmy://user:pass@host:3306/db` |
| SQLite | `aiosqlite` | `sqlite+aiosqlite:///./app.db` |

```python title="app/db.py"
from collections.abc import AsyncIterator
from typing import Annotated

from fastapi import Depends
from sqlalchemy.ext.asyncio import AsyncSession, async_sessionmaker, create_async_engine

DATABASE_URL = "postgresql+asyncpg://app:secret@localhost:5432/app"

engine = create_async_engine(
    DATABASE_URL,
    pool_size=10,        # 常驻连接数
    max_overflow=20,     # 高峰临时连接，单进程上限 30
    pool_pre_ping=True,  # 取连接前探活，扛住中间件掐断空闲连接
    echo=False,          # 只有排查问题才开，它会打印每条 SQL
)

SessionLocal = async_sessionmaker(bind=engine, expire_on_commit=False, autoflush=False)

async def get_db() -> AsyncIterator[AsyncSession]:
    async with SessionLocal() as session:
        yield session

DbSession = Annotated[AsyncSession, Depends(get_db)]
```

`pool_size + max_overflow` 是单进程能持有的连接上限，不是全局的。开 4 个 worker 就是 120 个连接，要先确认数据库的 `max_connections` 接得住。`echo=True` 会打印每条 SQL 和参数，压测时能把日志写爆。SQLite 是单文件，连接池参数意义不大；测试用的内存库要单独配 `StaticPool`，第 12 章会写。

## 会话放在依赖里

一次请求一个 `AsyncSession`，用依赖注入拿。`async with` 负责 `close()`，异常退出时顺带回滚未提交的事务，所以**关闭不用你管**，要决定的是 commit 写在哪。两种写法：

```python title="两种提交位置（app/api/users.py / app/db.py）"
# A. 路由里提交：失败抛异常，客户端拿到 500
@router.post("", status_code=201)
async def create_user(payload: UserCreate, db: DbSession) -> UserOut:
    user = User(email=payload.email, name=payload.name)
    db.add(user)
    await db.commit()
    await db.refresh(user)   # 读回自增 id 与 server_default 时间戳
    return UserOut.model_validate(user)

# B. 依赖里统一提交：路由干净，但 commit 在响应发出之后
async def get_db() -> AsyncIterator[AsyncSession]:
    async with SessionLocal() as session:
        try:
            yield session
            await session.commit()
        except Exception:
            await session.rollback()
            raise
```

A 的边界清楚：commit 失败会抛异常，FastAPI 返回 500，客户端不会误以为写成功；需要数据库生成的字段时，紧接着 `refresh` 就能拿到。

B 有个坑：默认 `scope="request"` 下，`yield` 依赖的退出代码在**响应发出之后**才执行。commit 在那一刻失败，客户端已经收到 201 了。它适合日志、埋点这类「失败可接受」的写入，不适合订单、支付这类必须让调用方知道结果的写入。

要保留「提交失败就返回 500」，可以给依赖加 `scope="function"`（FastAPI 0.121+），退出代码会在响应发出之前执行：

```python title="scope='function'"
async def create_user(
    payload: UserCreate,
    db: Annotated[AsyncSession, Depends(get_db, scope="function")],
) -> UserOut:
    ...
```

代价是依赖的生命周期在响应发出时就结束了，流式响应和后台任务里不能再使用它产出的对象。

::: key 会话不是全局变量
`AsyncSession` 不是线程安全的，也不能跨请求共享。它缓存了已加载对象（identity map），还持有事务状态，共享它等于共享事务：一个请求的 rollback 会连带另一个请求。每请求一个，这是底线。
:::

## 声明模型

2.0 的模型是类型注解驱动：`Mapped[str]` 决定列类型和可空性，`mapped_column()` 放约束、索引、默认值。

```python title="app/models.py"
from datetime import datetime

from sqlalchemy import DateTime, ForeignKey, Index, String, func
from sqlalchemy.orm import DeclarativeBase, Mapped, mapped_column, relationship

class Base(DeclarativeBase):
    pass

class User(Base):
    __tablename__ = "users"

    id: Mapped[int] = mapped_column(primary_key=True)
    email: Mapped[str] = mapped_column(String(255), unique=True, index=True)
    name: Mapped[str] = mapped_column(String(50))
    created_at: Mapped[datetime] = mapped_column(
        DateTime(timezone=True), server_default=func.now()
    )

    orders: Mapped[list["Order"]] = relationship(
        back_populates="user", cascade="all, delete-orphan"
    )

class Order(Base):
    __tablename__ = "orders"
    __table_args__ = (Index("ix_orders_user_created", "user_id", "created_at"),)

    id: Mapped[int] = mapped_column(primary_key=True)
    order_no: Mapped[str] = mapped_column(String(32), unique=True, index=True)
    user_id: Mapped[int] = mapped_column(ForeignKey("users.id", ondelete="CASCADE"))
    amount: Mapped[int] = mapped_column(comment="金额，单位分")
    status: Mapped[str] = mapped_column(String(20), default="pending")
    created_at: Mapped[datetime] = mapped_column(
        DateTime(timezone=True), server_default=func.now()
    )

    user: Mapped["User"] = relationship(back_populates="orders")
```

几个细节值得单独说：

- `Mapped[str]` 生成 `NOT NULL`，`Mapped[str | None]` 生成可空列，类型和数据库约束不会走偏。
- `server_default=func.now()` 用数据库时间，多实例部署时比各机器自己的 `datetime.now()` 可靠；代价是插入后要 `refresh` 才读得到。
- 复合索引的顺序有意义：`(user_id, created_at)` 能同时支撑「按用户过滤」和「按时间排序」，反过来不行。
- `unique=True` 是数据库层的最后一道防线；应用层「先查再插」在并发下一定会漏。
- `cascade` 是 ORM 行为，`ondelete` 是数据库行为，两者含义不同：前者由 ORM 发 DELETE，后者由数据库自己删。

## 查询

2.0 的查询是「构造语句 → 执行 → 取结果」。`select()` 只是拼装，`await session.execute()` 才真正发 SQL。

```python title="app/repositories/orders.py"
from collections.abc import Sequence

from sqlalchemy import func, select
from sqlalchemy.ext.asyncio import AsyncSession

from app.models import Order, User

class OrderRepository:
    def __init__(self, session: AsyncSession) -> None:
        self.session = session

    async def get(self, order_id: int) -> Order | None:
        # 按主键取，命中 identity map 时不发 SQL
        return await self.session.get(Order, order_id)

    async def list_by_user(
        self, user_id: int, *, limit: int = 20, offset: int = 0
    ) -> Sequence[Order]:
        stmt = (
            select(Order)
            .where(Order.user_id == user_id)
            .order_by(Order.created_at.desc(), Order.id.desc())
            .limit(limit)
            .offset(offset)
        )
        return (await self.session.scalars(stmt)).all()

    async def count_by_user(self, user_id: int) -> int:
        stmt = select(func.count()).select_from(Order).where(Order.user_id == user_id)
        return await self.session.scalar(stmt) or 0

    async def count_by_status(self) -> dict[str, int]:
        stmt = select(Order.status, func.count()).group_by(Order.status)
        return dict((await self.session.execute(stmt)).all())

    async def list_with_user(self, limit: int = 20) -> list[tuple[Order, User]]:
        stmt = select(Order, User).join(User, Order.user_id == User.id).limit(limit)
        rows = await self.session.execute(stmt)
        return [(order, user) for order, user in rows.all()]
```

取结果的几个 API 要分清：

- `scalars().all()` 取第一列，查整行实体时用它。
- `scalar_one_or_none()` 要求结果 0 或 1 行，多行会抛 `MultipleResultsFound`——这是特性，按唯一键查就该用它。
- `scalar()` 取第一行第一列，适合 `count`、`exists`。
- `execute()` 返回 `Row`，多列查询（比如 `select(Order, User)`）按位置解包成元组。
- 分页总数单独查一次 `count`，别用 `len(结果)`；`func.count(Order.id)` 只数非 NULL 的 `id`，`func.count()` 数行数，`LEFT JOIN` 时两者结果可能不同。

## Repository 模式

把查询收进一个类，路由只依赖类，不直接写 SQL。这不是为了架构好看，是为了三个具体的好处：

- 可测试：给一个 session 就能单测查询，不用起 HTTP。
- 可复用：后台任务、CLI、管理后台用同一套查询，不会出现「后台查得到、接口查不到」。
- 可修改：换索引、加过滤条件只改一处，路由不动。

```python title="app/api/orders.py"
from typing import Annotated

from fastapi import APIRouter, Query

from app.db import DbSession
from app.repositories.orders import OrderRepository
from app.schemas import OrderOut, Page

router = APIRouter(prefix="/orders", tags=["orders"])

@router.get("", response_model=Page[OrderOut])
async def list_orders(
    db: DbSession, user_id: int,
    limit: Annotated[int, Query(ge=1, le=100)] = 20,
    offset: Annotated[int, Query(ge=0)] = 0,
) -> Page[OrderOut]:
    repo = OrderRepository(db)
    items = await repo.list_by_user(user_id, limit=limit, offset=offset)
    total = await repo.count_by_user(user_id)
    return Page(
        items=[OrderOut.model_validate(i) for i in items],
        total=total,
        limit=limit,
        offset=offset,
    )
```

路由负责 HTTP：解析参数、鉴权、状态码；repository 负责 SQL；中间可以夹一层 service 负责业务规则。层数按项目大小定，但**路由里不出现 `select`** 这条线值得守。

## 事务边界

最省心的约定是「一个请求一个事务」：依赖里开会话，路由或 service 里提交。SQLAlchemy 默认在第一条语句时自动开始事务（autobegin），多数时候不用显式 `begin()`；需要把多个写操作绑在一起时，用 `async with session.begin():`，退出块时提交，块里抛异常则整体回滚。

```python title="app/services/orders.py"
from uuid import uuid4

from sqlalchemy.ext.asyncio import AsyncSession

from app.models import Order

async def create_orders(
    session: AsyncSession, user_id: int, amounts: list[int]
) -> list[Order]:
    async with session.begin():
        orders = [
            Order(user_id=user_id, order_no=uuid4().hex[:16], amount=a)
            for a in amounts
        ]
        session.add_all(orders)
        await session.flush()  # 拿到自增 id，事务还没提交
    return orders
```

`begin()` 不能嵌套：会话里已有活动事务时再调用会抛 `InvalidRequestError`。要局部回滚（批量导入时跳过坏数据、其余继续），用 `begin_nested()`，它是 SAVEPOINT。

```python title="app/services/import_orders.py"
from sqlalchemy.exc import IntegrityError
from sqlalchemy.ext.asyncio import AsyncSession

from app.models import Order

async def import_orders(
    session: AsyncSession, rows: list[dict[str, object]]
) -> tuple[int, int]:
    ok = failed = 0
    for row in rows:
        try:
            async with session.begin_nested():
                session.add(Order(**row))
                await session.flush()
            ok += 1
        except IntegrityError:
            failed += 1
    await session.commit()
    return ok, failed
```

单条失败只回滚到 SAVEPOINT，外层事务还在，循环能继续，会话也仍然可用。直接 `rollback()` 会把整个事务丢掉。

::: danger 事务里不要做网络调用
`pool_size=10`、`max_overflow=20`，单进程上限 30 个连接。一个事务里调了 3 秒的下游接口，并发 30 就能把池占满，第 31 个请求开始排队，超过 `pool_timeout`（默认 30 秒）直接报错。压测时表现为「QPS 上不去、错误率突然升高、数据库却很闲」。
:::

## Alembic 迁移

Alembic 和模型共用同一份 metadata，迁移文件就是「两次模型定义之间的 diff」。初始化用异步模板：`pip install alembic`，然后 `alembic init -t async alembic`，生成的 `env.py` 里大部分已经写好，要改的是「URL 从哪来」和「metadata 指向哪」：

```python title="alembic/env.py"
import asyncio
import os

from alembic import context
from sqlalchemy import pool
from sqlalchemy.engine import Connection
from sqlalchemy.ext.asyncio import async_engine_from_config

from app.models import Base  # 所有模型都要在这里被导入

config = context.config
config.set_main_option("sqlalchemy.url", os.environ["DATABASE_URL"])
target_metadata = Base.metadata

def do_run_migrations(connection: Connection) -> None:
    context.configure(connection=connection, target_metadata=target_metadata, compare_type=True)
    with context.begin_transaction():
        context.run_migrations()

async def run_async_migrations() -> None:
    engine = async_engine_from_config(
        config.get_section(config.config_ini_section, {}),
        poolclass=pool.NullPool,
    )
    async with engine.connect() as connection:
        await connection.run_sync(do_run_migrations)
    await engine.dispose()

asyncio.run(run_async_migrations())
```

`alembic.ini` 里的 `sqlalchemy.url` 留空或注释掉，密码不进仓库。`target_metadata` 必须能看到所有模型，漏掉一个模块，`autogenerate` 就会以为表被删了，生成一串 `drop_table`。

```bash title="日常迁移命令"
alembic revision --autogenerate -m "add orders table"
alembic upgrade head
alembic downgrade -1
```

::: warn autogenerate 不是万能的
它只检测加表、加列、加索引这类结构差异。重命名会被识别成「删一列、加一列」，`compare_type=True` 对类型变更也不总准。每次生成后必须读一遍 diff，确认没有意外的 `drop_column`——这个错上线后不可逆。
:::

## 常见坑

- **异步里懒加载**：访问 `order.user` 时 SQLAlchemy 会同步发 SQL，在 async 里直接抛 `MissingGreenlet`。查询时用 `selectinload(Order.user)` 预加载，或把关系设成 `lazy="selectin"`；想让漏加载立刻暴露，设 `lazy="raise"`。
- **`expire_on_commit` 默认是 `True`**：commit 后所有属性过期，再访问要重新查，异步下同样是 `MissingGreenlet`。用 `async_sessionmaker(expire_on_commit=False)` 关掉，代价是 commit 后读到的是提交前的快照。
- **N+1**：循环里访问关系或逐条查库。一次 `selectinload` 或 `join` 就能解决；日志里一条 SQL 后面跟着 N 条一样的，就是它。
- **连接池耗尽**：见上面的 danger。另一个隐形原因是忘了关会话，用 `async with` 就不会。
- **同步驱动混用**：`postgresql://` 或 `psycopg2` 配 `create_async_engine` 会报找不到异步驱动。URL 必须带 `+asyncpg`、`+asyncmy` 或 `+aiosqlite`。
- **长事务**：一个 30 秒的事务会锁行、挡 DDL、拖住 autovacuum。写事务超过几百毫秒就值得看一眼。

## 小结

- SQLAlchemy 2.0 适合长期维护、查询复杂的服务；SQLModel 省类，但别让一个模型同时承担落库和 API 契约。
- 异步必须用异步驱动，URL 带 `+asyncpg`、`+asyncmy`、`+aiosqlite`；连接池上限要乘以 worker 数一起算。
- 会话由依赖提供，每请求一个；关闭交给 `async with`，commit 的位置要统一。
- 依赖里 commit 在响应之后执行，写操作要么在路由或 service 里提交，要么接受「失败也返回成功」的代价。
- 查询走 `select()`，分页单独查 `count`，取结果时分清 `scalar_one_or_none` 和 `scalar` 的语义。
- 事务用 `begin()` 包起来，局部回滚用 `begin_nested()`，事务里不做网络调用。
- Alembic 用 `-t async` 模板，URL 从环境变量注入，每次 autogenerate 的 diff 必须人工读。

数据层稳了，下一步是把请求前后的公共逻辑收进中间件——那是第 10 章。
