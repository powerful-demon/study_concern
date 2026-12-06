依赖注入（Dependency Injection）是 FastAPI 最被低估的部分。很多人只把它当成「拿数据库会话的工具」，实际上它解决的是三个更普遍的问题：

- **复用**：分页参数、当前用户、租户 ID，写一次到处用；
- **解耦**：路由只声明「我需要什么」，不关心「怎么创建」；
- **可测试**：测试时把真实依赖替换成假的，不用起数据库。

这一章从最简单的函数依赖讲到 `yield` 依赖的清理时机，最后给几个真实项目里反复出现的模式。

## 函数依赖

任何可调用对象都可以是依赖。先用 `Depends` 声明：

```python title="最简单的依赖"
from typing import Annotated
from fastapi import Depends, FastAPI

app = FastAPI()

def common_params(q: str | None = None, limit: int = 20) -> dict:
    return {"q": q, "limit": limit}

@app.get("/items")
async def list_items(params: Annotated[dict, Depends(common_params)]):
    return params
```

FastAPI 会：

1. 检查 `common_params` 的签名，发现 `q` 和 `limit` 是查询参数；
2. 从请求里解析它们，校验类型；
3. 调用函数，把返回值注入到 `params`；
4. 同一个请求内多次依赖同一个函数，默认只执行一次（缓存）。

`Annotated[dict, Depends(common_params)]` 是现在的推荐写法。老写法 `params: dict = Depends(common_params)` 仍然可用。

::: tip 为什么推荐 Annotated
`Annotated` 把「类型」和「注入来源」分开写，函数默认值仍然是默认值。配合 `mypy` / `pyright` 时，类型推导也更准确。FastAPI 官方文档从 0.95 起统一改成了这种写法。
:::

## 类依赖

需要多个相关参数时，用类更整齐：

```python title="类依赖"
from typing import Annotated
from fastapi import Depends, Query

class Pagination:
    def __init__(
        self,
        page: Annotated[int, Query(ge=1)] = 1,
        page_size: Annotated[int, Query(ge=1, le=100)] = 20,
    ):
        self.page = page
        self.page_size = page_size
        self.offset = (page - 1) * page_size

@app.get("/items")
async def list_items(p: Annotated[Pagination, Depends(Pagination)]):
    return {"offset": p.offset, "limit": p.page_size}
```

类依赖的好处是：参数校验写在 `__init__` 里，业务代码拿到的是一个已经算好 `offset` 的对象，而不是一堆零散变量。

## 子依赖

依赖可以依赖别的依赖，FastAPI 会自动解析整条链：

```python title="子依赖"
def get_settings() -> Settings:
    return Settings()

def get_db(settings: Annotated[Settings, Depends(get_settings)]) -> AsyncSession:
    ...

def get_repo(db: Annotated[AsyncSession, Depends(get_db)]) -> UserRepository:
    return UserRepository(db)

@app.get("/users")
async def list_users(repo: Annotated[UserRepository, Depends(get_repo)]):
    return await repo.list()
```

整条链在一次请求里只会构建一次。`get_settings` 被多个依赖引用时，不会重复执行。

### 关闭缓存

极少数场景需要每次调用都重新执行（比如依赖里带随机数或时间戳），用 `use_cache=False`：

```python title="关闭缓存"
@app.get("/nonce")
async def nonce(
    a: Annotated[str, Depends(gen_nonce)],
    b: Annotated[str, Depends(gen_nonce, use_cache=False)],
):
    return {"a": a, "b": b}
```

## yield 依赖：申请与释放

数据库会话、文件句柄、临时目录这类资源，需要在请求结束后清理。用 `yield` 代替 `return`：

```python title="yield 依赖"
from collections.abc import AsyncIterator
from fastapi import Depends

async def get_db() -> AsyncIterator[AsyncSession]:
    async with SessionLocal() as session:
        try:
            yield session
        except Exception:
            await session.rollback()
            raise
        finally:
            await session.close()
```

执行顺序取决于依赖的 `scope`。默认是 `scope="request"`：

```text title="scope='request'（默认）"
客户端请求
  → 依赖前半段（创建 session）
  → 路径函数
  → 生成响应、发送给客户端
  → 依赖后半段（commit / rollback / close）
  → 后台任务
```

也就是说，**默认情况下 `yield` 之后的代码在响应发出之后才执行**。这带来两个实际影响：

1. 不能在 `yield` 之后修改响应体；
2. 在依赖里 commit，如果 commit 失败，客户端已经收到 201 了。

FastAPI 0.121 起可以改用 `scope="function"`，让退出代码在路径函数返回、响应序列化之后、**响应发出之前**执行：

```python title="scope='function'"
@router.post("/orders")
async def create_order(
    payload: OrderCreate,
    db: Annotated[AsyncSession, Depends(get_db, scope="function")],
):
    ...
```

这时 commit 失败还能返回 500，客户端不会误以为成功。代价是它不覆盖流式响应和后台任务的生命周期——需要在这些阶段继续用依赖产出的对象时，仍然要用默认的 `request` scope。

::: warn 异常会传进 yield 依赖
如果路径函数抛了异常，这个异常会进入依赖的 `yield` 处，所以你可以在依赖里 `except` 并做回滚。但如果你在依赖里把异常吞掉，FastAPI 就不知道出错了。正确做法是回滚后 `raise`。
:::

::: warn 异常会传进 yield 依赖
如果路径函数抛了异常，这个异常会进入依赖的 `yield` 处，所以你可以在依赖里 `except` 并做回滚。但如果你在依赖里把异常吞掉，FastAPI 就不知道出错了。正确做法是回滚后 `raise`。
:::

### 事务由谁提交

两种常见做法，各有取舍：

```python title="写法 A：路由里提交"
async def get_db():
    async with SessionLocal() as session:
        yield session

@router.post("/users")
async def create_user(payload: UserCreate, db: Annotated[AsyncSession, Depends(get_db)]):
    user = User(**payload.model_dump())
    db.add(user)
    await db.commit()
    await db.refresh(user)
    return user
```

```python title="写法 B：依赖里统一提交"
async def get_db():
    async with SessionLocal() as session:
        try:
            yield session
            await session.commit()
        except Exception:
            await session.rollback()
            raise

@router.post("/users")
async def create_user(payload: UserCreate, db: Annotated[AsyncSession, Depends(get_db)]):
    user = User(**payload.model_dump())
    db.add(user)
    await db.flush()      # 拿到自增 ID，但不提交
    return user
```

写法 B 的好处是事务边界统一、路由不用关心提交；坏处是「一个请求一个事务」，如果中间要调用外部服务，长事务会占着连接。写法 A 更灵活，但容易漏提交。团队选一种，写进规范。

## 全局依赖

给整个应用或整个路由组加依赖，常用于登录校验、限流、审计：

```python title="应用级"
app = FastAPI(dependencies=[Depends(verify_api_key)])

@app.get("/items")
async def list_items(): ...
```

```python title="路由组级"
admin_router = APIRouter(
    prefix="/admin",
    dependencies=[Depends(require_admin)],
)
```

```python title="单个路由级"
@router.get("/secret", dependencies=[Depends(require_admin)])
async def secret():
    return {"ok": True}
```

三者的区别：应用级对所有路由生效；路由组级只对该 `APIRouter` 生效；单路由级只对一个接口生效。依赖的返回值会被丢弃，只是用来「执行副作用或做校验」。

## 依赖里读请求参数

依赖本身也可以声明查询参数、Header、Cookie，甚至请求体：

```python title="依赖里的参数"
from fastapi import Header

async def tenant_id(x_tenant_id: Annotated[str, Header()]) -> str:
    if not x_tenant_id:
        raise HTTPException(status_code=400, detail="缺少 X-Tenant-Id")
    return x_tenant_id

@router.get("/projects")
async def list_projects(tenant: Annotated[str, Depends(tenant_id)]):
    return {"tenant": tenant}
```

这些参数会出现在 OpenAPI 文档里，前端能看到每个接口需要哪些 Header。

::: tip 依赖的参数会被合并
如果路径函数和依赖声明了同名的查询参数，FastAPI 会复用同一个值，不会冲突。这也是为什么分页依赖可以直接写 `page` / `page_size`。
:::

## 依赖覆盖：测试的利器

FastAPI 允许在运行时替换依赖，最典型的用途是测试：

```python title="测试里替换数据库"
from app.main import app
from app.api.deps import get_db

async def override_get_db():
    async with TestSessionLocal() as session:
        yield session

app.dependency_overrides[get_db] = override_get_db
```

也可以替换当前用户，跳过登录：

```python title="替换当前用户"
async def fake_current_user():
    return User(id=1, email="test@example.com", role="admin")

app.dependency_overrides[get_current_user] = fake_current_user
```

测试结束后记得清空：

```python title="清理"
app.dependency_overrides.clear()
```

::: warn 只覆盖 Depends 声明过的依赖
`app.dependency_overrides` 的 key 是依赖函数本身。如果代码里直接调用 `get_db()` 而不是通过 `Depends(get_db)`，覆盖不会生效。**永远通过 `Depends` 使用依赖**，不要手动调用。
:::

## 几个高频模式

### 当前用户

```python title="当前用户依赖"
async def get_current_user(
    token: Annotated[str, Depends(oauth2_scheme)],
    db: Annotated[AsyncSession, Depends(get_db)],
) -> User:
    payload = decode_token(token)
    user = await db.get(User, payload["sub"])
    if user is None or not user.is_active:
        raise HTTPException(status_code=401, detail="用户无效")
    return user

CurrentUser = Annotated[User, Depends(get_current_user)]
```

之后路由里写 `user: CurrentUser` 就行。具体实现放在第 8 章。

### 权限校验

```python title="权限依赖工厂"
def require_role(*roles: str):
    async def checker(user: CurrentUser) -> User:
        if user.role not in roles:
            raise HTTPException(status_code=403, detail="权限不足")
        return user
    return checker

@router.delete("/users/{user_id}", dependencies=[Depends(require_role("admin"))])
async def delete_user(user_id: int): ...
```

这是「依赖工厂」模式：外层函数接收配置，返回真正的依赖函数。

### 分页

```python title="分页依赖"
class PageParams:
    def __init__(
        self,
        page: Annotated[int, Query(ge=1)] = 1,
        page_size: Annotated[int, Query(ge=1, le=100)] = 20,
    ):
        self.page = page
        self.page_size = page_size

    @property
    def offset(self) -> int:
        return (self.page - 1) * self.page_size
```

## 几个坑

**在依赖里做重活。** 依赖会在每个请求执行，别在里面加载大模型、跑全表统计。需要预热的东西放 `lifespan`。

**依赖里捕获所有异常。** 会让 500 变成 200，排查时非常痛苦。

**同步依赖阻塞。** 普通 `def` 依赖会被丢进线程池执行，不会阻塞事件循环，但线程池有上限（默认 40）。大量同步依赖并发时会排队。

**依赖返回可变对象被修改。** 依赖缓存的是同一个对象实例，路由里修改它会影响同一请求内的其他使用者。需要隔离就复制一份。

**yield 依赖里 `return`。** 只能用 `yield` 一次，不能既 `yield` 又 `return`。

## 小结

- `Depends` 让路由只声明需求，不关心创建过程，便于复用和测试；
- 推荐 `Annotated[T, Depends(...)]` 写法；
- 类依赖适合把一组相关参数封装成一个对象；
- 依赖可以嵌套，默认按请求缓存，`use_cache=False` 可关闭；
- `yield` 依赖负责资源释放，异常会传进来，清理代码在响应之后执行；
- 全局依赖用于认证、限流、审计，返回值会被丢弃；
- 测试用 `dependency_overrides` 替换依赖，记得清理；
- 永远通过 `Depends` 使用依赖，不要直接调用函数。

下一章把依赖注入用到安全上：认证、JWT、权限。
