`async def` 不是「更快的 def」，它只是一张「允许并发的许可证」。真正决定快慢的，是事件循环有没有被堵住、等待有没有被并行起来。

同一台机器上，一个在 `async def` 里调 `requests` 的接口，可能比 Flask 还慢：它没有阻塞线程，但阻塞了整个事件循环。

## 事件循环到底在做什么

一句话：一个线程，跑一个循环，协程在 `await` 处让出控制权，循环转去执行下一个就绪任务。

关键在于「让出」这件事必须真的发生。`asyncio.sleep(1)` 会让出，`time.sleep(1)` 不会；`httpx.AsyncClient.get()` 会让出，`requests.get()` 不会。前者在等 I/O 时把线程交还给循环，后者让整个进程停在那一行。

同一个 `time.sleep(3)`，放进 `async def` 和放进 `def`，结果完全不同：

```python title="两种写法，差别在谁被堵"
import time

from fastapi import FastAPI

app = FastAPI()

@app.get("/slow-async")
async def slow_async() -> dict[str, str]:
    time.sleep(3)  # 这 3 秒里整个进程处理不了任何请求
    return {"ok": "true"}

@app.get("/slow-def")
def slow_def() -> dict[str, str]:
    time.sleep(3)  # 交给线程池，循环继续服务其他请求
    return {"ok": "true"}
```

::: key 一句话判断
你的函数在等 I/O 时，线程有没有被占着？占着就是阻塞，别放进 `async def`。
:::

## FastAPI 的调度规则

FastAPI 按函数是不是协程来决定在哪跑，这条规则决定了你该写哪种 `def`。

| 处理函数 | 在哪执行 | 后果 |
| --- | --- | --- |
| `async def` | 事件循环线程 | 任何阻塞调用都会卡住整个进程 |
| 普通 `def` | anyio 线程池（默认 40 线程） | 阻塞不卡循环，但线程用尽后请求开始排队 |
| `def` 依赖、同步的后台任务 | 同一个线程池 | 与 `def` 路由共享这 40 个名额 |

一个 5 行的 `def` 接口里调 `requests.get()`，FastAPI 会把它丢进线程池，事件循环该干嘛干嘛——这是很多人不知道的「安全网」，也是 `def` 在 FastAPI 里并不丢人的原因。

线程池上限是 anyio 的默认值 40，可以用 `anyio.to_thread.current_default_thread_limiter().total_tokens` 读出来。调大只是把排队推后：一台机器 8 核，几十个线程已经在做无谓的上下文切换了；真正的解法是换异步库或者加进程。

多进程是另一层：`fastapi run --workers 4` 起 4 个进程，每个进程 1 个事件循环、40 个线程。CPU 密集的服务靠加进程，不靠加协程。

## 什么时候写 async def

判断标准只有一条：**这个函数里有没有同步阻塞调用**。

- I/O 密集、依赖库支持异步（`httpx.AsyncClient`、`asyncpg`、`redis.asyncio`）→ `async def`，并且把并发真的开起来。
- 只有同步库（`requests`、`pymysql`、`boto3`）→ 写普通 `def`，让 FastAPI 丢进线程池。
- CPU 密集（图像处理、加解密、大 JSON 转换）→ 别放线程池，GIL 下不划算；丢给任务队列或进程池。

规则很硬：一个 `async def` 里只要有一处同步阻塞，整条链路就废了。要么换库，要么把那一处挪出去。

## 阻塞调用的三种处理

1. 换异步库：`requests` → `httpx.AsyncClient`，`psycopg2` → `asyncpg`，`redis` → `redis.asyncio`。这是最干净的，代价是生态和文档要重新看一遍。
2. 原地丢线程池：不想换库时，把阻塞调用包一层，至少别卡事件循环。
3. 丢任务队列：耗时几秒以上、要重试、要横向扩容的，根本不该在请求里做。

```python title="app/api/report.py"
from anyio import to_thread
from fastapi import APIRouter
from fastapi.concurrency import run_in_threadpool

router = APIRouter()

@router.get("/report")
async def build_report() -> dict[str, str]:
    # run_in_threadpool 底层就是 anyio.to_thread.run_sync
    pdf_path = await run_in_threadpool(render_pdf, limit=1000)
    text = await to_thread.run_sync(extract_text, pdf_path)
    return {"pdf": pdf_path, "text": text}
```

::: warn 线程池是共享的
`run_in_threadpool` 和所有 `def` 路由用的是同一个 anyio 线程池，默认 40 个名额。在线程池里再包一层线程池没有意义，只会更快把名额用完。
:::

## 并发

`await` 是串行等待：写两行 `await`，两件事就是先后完成的。要并发，得把协程交出去一起跑。

```python title="app/services/dashboard.py"
import asyncio

import httpx

async def fetch_json(client: httpx.AsyncClient, url: str) -> dict:
    resp = await client.get(url, timeout=2.0)
    resp.raise_for_status()
    return resp.json()

async def load_dashboard(client: httpx.AsyncClient, urls: list[str]) -> list[dict]:
    sem = asyncio.Semaphore(10)  # 同时最多 10 个下游请求

    async def limited(url: str) -> dict:
        async with sem:
            return await fetch_json(client, url)

    async with asyncio.timeout(5):  # 整体超时，3.11+
        return await asyncio.gather(*(limited(u) for u in urls))
```

三个细节：

- `gather` 默认在第一个异常时立刻抛出，但其余任务不会被取消，会在后台继续跑、结果被丢弃。需要收集全部结果时加 `return_exceptions=True`。
- `Semaphore` 是下游限流的基本功。不限的话，一个请求扇出 50 个调用，同时来 100 个请求就是 5000 个并发连接，先挂的是下游。
- `asyncio.timeout` 只在 3.11 之后有。超时会取消里面的任务，包括还在排队的那些。

并发数不是越大越好。下游限流、连接池、文件描述符、数据库连接数，任何一个先到顶，多开的协程只会变成排队和超时。压测的意义就是找这个顶在哪。

要「一个失败就取消其余」，用 `asyncio.TaskGroup`：

```python title="app/services/orders.py"
async def load_order_page(order_id: int, user_id: int) -> tuple[Order, User]:
    async with asyncio.TaskGroup() as tg:
        order = tg.create_task(load_order(order_id))
        user = tg.create_task(load_user(user_id))
    return order.result(), user.result()
```

`TaskGroup` 在退出 `async with` 时等所有任务结束；任一任务抛异常，其余会被取消，异常以 `ExceptionGroup` 抛出，用 `except*` 接。它比 `gather` 严谨，代价是要求 Python 3.11+。

## 连接池

并发能不能真的快，取决于连接有没有复用。每次新建一个 `httpx.AsyncClient` 就是新建一个连接池，一次 TCP + TLS 握手几十毫秒，比你查的那点数据还贵。

```python title="app/main.py（lifespan 里建客户端）"
from contextlib import asynccontextmanager

import httpx
from fastapi import FastAPI

@asynccontextmanager
async def lifespan(app: FastAPI):
    app.state.partner = httpx.AsyncClient(
        base_url="https://api.partner.example.com",
        timeout=httpx.Timeout(2.0, connect=0.5),
        limits=httpx.Limits(max_connections=100, max_keepalive_connections=20),
    )
    yield
    await app.state.partner.aclose()

app = FastAPI(lifespan=lifespan)
```

`max_connections` 是单进程上限，`max_keepalive_connections` 是其中保持复用的数量。客户端放 `app.state`，路由里取出来共用；别在模块级 new 一个全局客户端，测试里多个 app 实例会抢同一个连接池。数据库连接池见第 9 章，Redis 用 `redis.asyncio.ConnectionPool`，道理一样：池子跟着进程生命周期走。

## 缓存

读多写少的数据，缓存比优化查询有用得多。但要先记住一条：**缓存键必须带用户或租户维度**。

`order:{order_id}` 这种键，在有权限系统之后就是数据泄漏：A 用户请求 `/orders/42` 命中 B 用户刚写的缓存，直接看到别人的订单。正确写法是 `order:{user_id}:{order_id}`，或者干脆按用户分区。

::: danger 缓存击穿比缓存变慢更糟
一个热点键过期，所有并发请求同时回源，数据库一瞬间被打满。TTL 加随机抖动、回源加互斥（或单飞），能挡住大部分情况；只加缓存不管过期策略，等于把风险攒到每分钟一次。
:::

进程内缓存最简单：

```python title="app/cache.py"
import time
from typing import Any

class TTLCache:
    def __init__(self, ttl: float = 60.0, max_size: int = 1024) -> None:
        self.ttl = ttl
        self.max_size = max_size
        self._data: dict[str, tuple[float, Any]] = {}

    def get(self, key: str) -> Any | None:
        item = self._data.get(key)
        if item is None or item[0] < time.monotonic():
            self._data.pop(key, None)
            return None
        return item[1]

    def set(self, key: str, value: Any) -> None:
        if len(self._data) >= self.max_size:
            self._data.clear()  # 简易淘汰；要求高就换 LRU
        self._data[key] = (time.monotonic() + self.ttl, value)
```

它只对单进程有效：开 4 个 worker 就有 4 份缓存，写操作只清掉命中的那一个。适合配置、字典表这类「读多、写少、允许短时间不一致」的数据。

需要跨进程一致就用 Redis，标准套路是 cache-aside：

```python title="app/services/users.py"
from redis.asyncio import Redis
from sqlalchemy.ext.asyncio import AsyncSession

from app.repositories.users import UserRepository
from app.schemas import UserOut

class UserService:
    def __init__(self, session: AsyncSession, redis: Redis) -> None:
        self.repo = UserRepository(session)
        self.redis = redis

    async def get(self, user_id: int) -> UserOut | None:
        key = f"user:{user_id}"
        cached = await self.redis.get(key)
        if cached is not None:
            return UserOut.model_validate_json(cached)
        user = await self.repo.get(user_id)
        if user is None:
            return None
        out = UserOut.model_validate(user)
        await self.redis.set(key, out.model_dump_json(), ex=300)
        return out
```

三步：读缓存、miss 回源、写回。更新时**删缓存而不是改缓存**，删除失败也没关系，`ex=300` 是兜底。TTL 加一点随机抖动（比如 300 到 360 之间），能避免同一批键同时过期、请求一起打到数据库。

## 压测与观测

没有数字的优化都是猜。压测工具选一个够用的就行：

```bash title="三个常用的压测命令"
wrk -t4 -c100 -d30s http://localhost:8000/items
hey -z 30s -c 100 http://localhost:8000/items
locust -f locustfile.py --headless -u 200 -r 20
```

- `wrk` 和 `hey` 适合压无状态接口；`locust` 适合写带登录、带依赖的脚本。
- 看 P95 和 P99，不要看平均值。平均值会被大量快请求稀释，一个 2 秒的慢查询在 1000 个 10ms 的请求里几乎看不出来。
- 每轮记录 QPS、P95、错误率、CPU、数据库连接数，按并发数画曲线，找拐点。拐点之前是线性增长，之后就是排队。
- 定位卡顿用 `py-spy dump --pid 12345` 看当前调用栈、`py-spy top --pid 12345` 看热点；怀疑 GIL 争用时加 `--gil`。
- 单 worker 的进程先怀疑事件循环被堵，再怀疑机器不行。多开几个 worker 如果 QPS 近似线性上涨，基本可以确定是循环里有阻塞。

## 常见误区

- 在 `async def` 里用 `requests`、`time.sleep`、同步 ORM。表现是并发一上来所有接口一起变慢，CPU 却不高。
- 以为 `def` 就一定安全：线程池只有 40 个名额，一个慢接口就能把它们占满，其他接口全部排队。
- 以为 `async` 一定更快。低并发下协程调度还有额外开销，`async` 的收益来自「等待时能去干别的」。
- 用 `asyncio.create_task` 发出去就不管了，任务异常被静默丢弃，日志里什么都没有。要么保存引用并 `await`，要么交给 `TaskGroup`。
- 在请求里做重试 + 长超时。一个下游 30 秒的超时，乘以并发数就是线程池和连接池的双重耗尽。

## 小结

- 事件循环是单线程的，`await` 让出的前提是底层实现真的非阻塞；`time.sleep` 和 `requests` 不会让出。
- `async def` 直接在事件循环里跑，`def` 进 anyio 线程池（默认 40）；`async def` 里混进阻塞调用，堵住的是所有人。
- 函数里只要有一处同步阻塞，就别写 `async def`，除非把那处挪进 `run_in_threadpool`。
- 并发用 `asyncio.gather` 或 `TaskGroup`，扇出下游时用 `Semaphore` 限流，整体用 `asyncio.timeout` 兜超时。
- HTTP、数据库、Redis 的连接池都跟着进程生命周期建，放在 lifespan 里，别每个请求 new 一个。
- 缓存键带用户维度，进程内缓存只对单进程有效，跨进程用 Redis 的 cache-aside。
- 压测看 P95/P99 和拐点，定位卡顿用 `py-spy`，先确认事件循环没被堵。

下一章把这些接口都测起来：不写测试的工程能力，等于没有。
