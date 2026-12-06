接口测试的性价比最高：比单元测试更能证明「契约没坏」，比端到端测试快得多、稳得多。重构一次路由、换一次 ORM，只要接口测试还在，你就敢合。

这一章的目标是：任何一次改动之后，一条命令能在十几秒内告诉你「哪些接口坏了」。

## 测试分层

| 层次 | 测什么 | 工具 | 成本 | 什么时候跑 |
| --- | --- | --- | --- | --- |
| 单元 | 纯函数、校验逻辑、工具类 | pytest | 最低 | 每次保存 |
| 接口 | 路由、状态码、鉴权、序列化、依赖装配 | `TestClient` / `httpx.ASGITransport` | 中 | 每次提交 |
| 端到端 | 真实浏览器、真实网络、外部服务 | Playwright、真实环境 | 最高 | 发布前 |

接口测试用 `TestClient` 直接调用 ASGI 应用，不经过网络和服务器进程，所以启动快、没有端口冲突。它测的是「路由器 + 依赖 + Pydantic + 你的处理函数」这一整条链路，恰好是改代码最容易弄坏的部分。

## TestClient 与 lifespan

```python title="tests/test_health.py"
from fastapi.testclient import TestClient

from app.main import app

client = TestClient(app)

def test_health() -> None:
    resp = client.get("/health")
    assert resp.status_code == 200
    assert resp.json() == {"status": "ok"}
```

`TestClient` 底层是 httpx，同步接口，内部起一个线程跑 ASGI。不带 `with` 时它不会执行 lifespan，所以在 lifespan 里建的连接池、缓存的 `app.state` 全是缺的。要用这些，必须用上下文管理器：

```python title="tests/conftest.py（同步冒烟）"
from collections.abc import Iterator

import pytest
from fastapi.testclient import TestClient

from app.main import app

@pytest.fixture(scope="session")
def sync_client() -> Iterator[TestClient]:
    with TestClient(app) as c:
        yield c
```

`scope="session"` 让 lifespan 只跑一次；测试会改 `app.state` 或者需要干净数据库时改成 `function` 级。命名成 `sync_client` 是为了和后面异步测试的 `client` 区分——同一个 `conftest.py` 里两个同名夹具，后定义的会悄悄覆盖前面的。

## 覆盖依赖

测试里最常用的手段是替换依赖：不想连真数据库、不想生成真 token，就把依赖换掉。键是**原始函数对象**，值是替代实现。

```python title="tests/conftest.py（覆盖当前用户）"
from collections.abc import Iterator

import pytest

from app.deps import get_current_user
from app.main import app
from app.models import User

async def override_current_user() -> User:
    return User(id=1, email="tester@example.com", name="tester")

@pytest.fixture
def as_tester() -> Iterator[None]:
    app.dependency_overrides[get_current_user] = override_current_user
    yield
    app.dependency_overrides.pop(get_current_user, None)
```

这样测业务接口时不用先注册、登录、拿 token，直接绕过认证。

::: key 覆盖只作用于 Depends
替换发生在依赖解析那一步：`Depends(get_current_user)` 会被换掉，而你在路由里手写的 `await get_current_user(...)` 不会。团队里约定「认证一律走 Depends」，覆盖才可靠。
:::

覆盖用完必须清掉，否则会污染同一进程里的后续用例。夹具里用 `pop` 精确清理；`clear()` 会把别的覆盖一起清掉，只适合放在会话级的 teardown 里。

## 测试数据库

接口测试要不要连数据库，取决于你在测什么。测序列化、权限、参数校验，用假依赖就够；测查询、事务、约束，必须用真数据库。

SQLite 内存库最省事：不用起服务，每个用例建表删表，几毫秒一次。

```python title="tests/conftest.py（异步测试环境）"
from collections.abc import AsyncIterator

import pytest_asyncio
from httpx import ASGITransport, AsyncClient
from sqlalchemy.ext.asyncio import AsyncSession, async_sessionmaker, create_async_engine
from sqlalchemy.pool import StaticPool

from app.db import get_db
from app.main import app
from app.models import Base

@pytest_asyncio.fixture(autouse=True)
async def prepare_database() -> AsyncIterator[None]:
    engine = create_async_engine(
        "sqlite+aiosqlite://",
        connect_args={"check_same_thread": False},
        poolclass=StaticPool,  # 内存库必须共用同一个连接
    )
    session_factory = async_sessionmaker(engine, expire_on_commit=False)

    async def override_get_db() -> AsyncIterator[AsyncSession]:
        async with session_factory() as session:
            yield session

    app.dependency_overrides[get_db] = override_get_db
    async with engine.begin() as conn:
        await conn.run_sync(Base.metadata.create_all)
    yield
    app.dependency_overrides.pop(get_db, None)
    await engine.dispose()

@pytest_asyncio.fixture
async def client() -> AsyncIterator[AsyncClient]:
    transport = ASGITransport(app=app)
    async with AsyncClient(transport=transport, base_url="http://test") as c:
        yield c
```

`StaticPool` 是关键：内存库的生命周期跟连接走，默认连接池每换一个连接就是一张空库，建好的表会「消失」。`check_same_thread=False` 则是因为这个连接会被不同任务复用。

每个用例新建一个 engine、结束 `dispose()`，连接不会跨事件循环，也就不容易撞上 `attached to a different loop`。代价是每个用例多几毫秒建库时间，换来的是彻底隔离。

表结构也可以用 Alembic 建（`alembic upgrade head`），保证测试库和生产同构。两种都行，别用「生产手动建表、测试 `create_all`」这种分叉。

SQLite 和 PostgreSQL 的方言差异（`JSONB`、`ON CONFLICT`、并发行为、大小写）会在测试里藏住问题。对数据层没底时，用 `testcontainers` 在 CI 里起一个真的 PostgreSQL，跑完即销毁。

::: tip 每个用例一份干净数据
autouse 的 `prepare_database` 让每个用例建表、删表，慢一点但不会互相污染。数据量大时可以改成「开始事务、结束回滚」，但要求应用和测试共用同一个连接，配不好反而更难查。
:::

::: warn 不要混用同步和异步测试
在同步的 `TestClient` 里复用异步 engine，会看到 `attached to a different loop`：`TestClient` 在自己的线程里跑事件循环，而测试里的 engine 是在另一个循环里创建的。碰数据库的测试统一写成异步。
:::

## 异步测试

`httpx.ASGITransport` 让 `AsyncClient` 直接调 ASGI 应用，和测试在同一个事件循环里，上面那些跨循环问题就不存在了。配置只需要一行：

```ini title="pyproject.toml"
[tool.pytest.ini_options]
asyncio_mode = "auto"
testpaths = ["tests"]
addopts = "-q"
```

`asyncio_mode = "auto"` 之后，`async def test_xxx` 不需要再加 `@pytest.mark.asyncio`，异步夹具也直接用 `pytest_asyncio.fixture`。

注意 `ASGITransport` **不会触发 lifespan**。测试依赖启动时建立的连接池时，要么用 `asgi-lifespan` 的 `LifespanManager` 包一层，要么在夹具里自己建好需要的东西。

## 认证流程

认证是接口测试里最容易漏的部分，因为它跨了多个接口。一个测试把注册、登录、携带 token 访问串起来，能覆盖密码哈希、token 签发、依赖解析三处。

```python title="tests/test_auth.py"
from httpx import AsyncClient

async def test_register_login_me(client: AsyncClient) -> None:
    resp = await client.post(
        "/auth/register",
        json={"email": "a@example.com", "password": "s3cret-pass"},
    )
    assert resp.status_code == 201

    resp = await client.post(
        "/auth/login",
        data={"username": "a@example.com", "password": "s3cret-pass"},
    )
    assert resp.status_code == 200
    token = resp.json()["access_token"]

    resp = await client.get("/auth/me", headers={"Authorization": f"Bearer {token}"})
    assert resp.status_code == 200
    assert resp.json()["email"] == "a@example.com"
```

登录接口用的是 `OAuth2PasswordRequestForm`，所以传 `data=` 走表单，不是 `json=`。这个细节错了会拿到 422，报错信息只说缺 `username`，不告诉你格式用错了。

其他接口需要 token 时，抽成夹具复用：

```python title="tests/conftest.py（登录夹具）"
@pytest_asyncio.fixture
async def auth_headers(client: AsyncClient) -> dict[str, str]:
    payload = {"email": "user@example.com", "password": "s3cret-pass"}
    await client.post("/auth/register", json=payload)
    resp = await client.post(
        "/auth/login", data={"username": payload["email"], "password": payload["password"]}
    )
    return {"Authorization": f"Bearer {resp.json()['access_token']}"}
```

## 参数化边界值

一个接口的校验逻辑，值得用参数化把所有边界打一遍：最小合法值、最小值减一、缺失字段、非法枚举。

```python title="tests/test_orders.py"
import pytest
from httpx import AsyncClient

@pytest.mark.parametrize(
    ("payload", "status", "error_type"),
    [
        ({"amount": 1}, 201, None),
        ({"amount": 0}, 422, "greater_than"),
        ({"amount": -1}, 422, "greater_than"),
        ({"status": "unknown"}, 422, "literal_error"),
    ],
)
async def test_create_order(
    client: AsyncClient,
    auth_headers: dict[str, str],
    payload: dict,
    status: int,
    error_type: str | None,
) -> None:
    resp = await client.post("/orders", json=payload, headers=auth_headers)
    assert resp.status_code == status
    if error_type is None:
        assert resp.json()["amount"] == payload["amount"]
    else:
        assert resp.json()["detail"][0]["type"] == error_type
```

断言错误结构时，用 Pydantic v2 的 `type` 字段（`greater_than`、`literal_error`、`missing`）比断言中文 `msg` 稳，后者会随版本和语言环境变。这也顺带把错误响应的结构固定成了契约。

## 覆盖率与 CI

```bash title="跑覆盖率"
pip install pytest pytest-asyncio pytest-cov
pytest --cov=app --cov-report=term-missing --cov-fail-under=80
```

`--cov-fail-under` 让覆盖率低于阈值时直接失败，比「大家有空看一下」靠谱。`term-missing` 会列出没覆盖到的行号，补测试时按着它点。

```yaml title=".github/workflows/test.yml"
name: test
on: [push, pull_request]
jobs:
  test:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-python@v5
        with:
          python-version: "3.12"
      - run: pip install -r requirements-dev.txt
      - run: pytest --cov=app --cov-report=xml --cov-fail-under=80
```

覆盖率不是目标，是探针：它告诉你哪些分支根本没被执行过。80% 是个合理的起步线，剩下的 20% 通常是异常分支和兼容代码，硬凑没有意义。

## 小结

- 分层测试：单元测逻辑，接口测契约，端到端测关键路径；接口测试是日常最该守住的一层。
- `TestClient(app)` 直接调 ASGI 应用；要触发 lifespan 就用 `with TestClient(app) as client`。
- 依赖覆盖的键是原函数对象，测试结束要清掉，否则污染后续用例。
- SQLite 内存库配 `StaticPool` 才能让多个会话看到同一张表；建表删表用异步 fixture。
- 碰数据库的测试统一用 `AsyncClient` + `ASGITransport`，避免和 `TestClient` 的事件循环打架；`asyncio_mode = "auto"` 省掉每个用例的标记。
- 认证测试串起注册、登录、带 token 访问三件事；登录走表单，不是 JSON。
- 参数化覆盖边界值，断言状态码和 Pydantic 的 `type` 字段，把错误结构也当契约。
- `pytest --cov=app --cov-fail-under=80` 放进 CI，覆盖率才有约束力。

到这儿，一个能跑、能测、能维护的 FastAPI 服务已经成型。下一章把它整理成可交付的工程结构。
