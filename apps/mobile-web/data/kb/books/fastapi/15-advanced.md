HTTP 的请求-响应模型是 FastAPI 的默认姿势，但有些需求天生不合：服务端主动推送、边算边发、把已经存在的大文件吐出去。它们考验的不是路由怎么写，而是对连接生命周期的控制。

这一章把「不属于普通请求」的能力过一遍：WebSocket、SSE、流式响应、模板、挂载子应用、GraphQL 和后台任务。每一项都先说清什么时候该用，再给能跑的代码。

## WebSocket：从握手到房间

WebSocket 先用一个 HTTP 请求完成握手（`Upgrade: websocket`），之后在同一条 TCP 连接上双向发帧。FastAPI 用 `@router.websocket` 声明，函数收到的是 `WebSocket` 对象，不是 `Request`。`accept()` 之前不能发消息；客户端断开时 `receive_*` 抛 `WebSocketDisconnect`，必须捕获，否则日志里全是异常堆栈。

```python title="app/api/v1/routers/ws.py"
import asyncio
import json
import logging

from fastapi import APIRouter, WebSocket, WebSocketDisconnect, status

from app.core.security import decode_token
from app.ws.manager import manager

router = APIRouter()
logger = logging.getLogger("app.ws")


@router.websocket("/ws/orders")
async def order_feed(websocket: WebSocket) -> None:
    token = websocket.query_params.get("token")
    user_id = decode_token(token) if token else None
    if user_id is None:
        await websocket.close(code=status.WS_1008_POLICY_VIOLATION)
        return

    room = f"user:{user_id}"
    await manager.connect(websocket, room)
    try:
        while True:
            raw = await asyncio.wait_for(websocket.receive_text(), timeout=60)
            message = json.loads(raw)
            if message.get("type") == "ping":
                await websocket.send_json({"type": "pong"})
    except TimeoutError:
        await websocket.close(code=status.WS_1001_GOING_AWAY)
    except WebSocketDisconnect:
        logger.info("ws_disconnect", extra={"user_id": user_id})
    finally:
        await manager.disconnect(websocket, room)
```

浏览器的 `WebSocket` 构造函数不能自定义请求头，所以鉴权只有两条路：把 token 放 query（会进访问日志），或连上后第一帧发 `{"type": "auth", "token": ...}`，服务端在超时前校验、失败就 `close(4401)`。对安全敏感的接口用后者。

连接管理要自己写，核心是「房间 → 连接集合」的映射：

```python title="app/ws/manager.py"
import asyncio
from collections import defaultdict

from fastapi import WebSocket


class ConnectionManager:
    def __init__(self) -> None:
        self._rooms: dict[str, set[WebSocket]] = defaultdict(set)
        self._lock = asyncio.Lock()

    async def connect(self, ws: WebSocket, room: str) -> None:
        await ws.accept()
        async with self._lock:
            self._rooms[room].add(ws)

    async def disconnect(self, ws: WebSocket, room: str) -> None:
        async with self._lock:
            self._rooms[room].discard(ws)
            if not self._rooms[room]:
                self._rooms.pop(room, None)

    async def broadcast(self, room: str, payload: dict) -> None:
        async with self._lock:
            targets = list(self._rooms.get(room, ()))
        results = await asyncio.gather(
            *(ws.send_json(payload) for ws in targets),
            return_exceptions=True,
        )
        for ws, result in zip(targets, results, strict=True):
            if isinstance(result, Exception):
                await self.disconnect(ws, room)


manager = ConnectionManager()
```

广播时先把目标列表复制出来再发，别在持锁期间做网络 I/O，否则一个慢客户端会卡住所有连接。发送失败就当作断开处理，不要让死连接越积越多。

| 维度 | WebSocket | SSE | 轮询 |
| --- | --- | --- | --- |
| 方向 | 双向 | 服务端 → 客户端 | 客户端拉 |
| 协议 | HTTP Upgrade 后独立帧 | 普通 HTTP 长连接 | 普通 HTTP |
| 代理与防火墙 | 需要支持 Upgrade | 基本都能过 | 无要求 |
| 断线重连 | 自己写 | `EventSource` 内置 | 无需 |
| 适合 | 聊天、协作、实时指令 | 通知、进度、日志流 | 低频、简单状态 |

::: warn 多 worker 下连接表是假的「全局」
`ConnectionManager` 只活在当前进程。起 4 个 worker，客户端连到哪个进程只有那个进程知道；在 A 进程广播，B 进程上的连接收不到。要么用粘性会话把同一用户固定到一个 worker（不推荐），要么把消息发到 Redis，每个进程订阅后各自广播。第 14 章讲过，进程内存状态在多 worker 下都不可信。
:::

Redis 广播的骨架只有十几行：业务侧 `publish`，每个进程启动一个订阅任务。

```python title="app/ws/fanout.py"
import asyncio
import json

import redis.asyncio as redis

from app.core.config import get_settings
from app.ws.manager import manager

client = redis.from_url(get_settings().redis.url, decode_responses=True)


async def publish(room: str, payload: dict) -> None:
    message = json.dumps({"room": room, "payload": payload}, ensure_ascii=False)
    await client.publish("ws:orders", message)


async def fanout() -> None:
    pubsub = client.pubsub()
    await pubsub.subscribe("ws:orders")
    async for message in pubsub.listen():
        if message["type"] == "message":
            body = json.loads(message["data"])
            await manager.broadcast(body["room"], body["payload"])
```

订阅任务放 `lifespan` 里 `asyncio.create_task(fanout())`，关闭时 `cancel()` 并等它退出。一个进程只需要一条订阅连接，不要每个 WebSocket 都 `psubscribe`。

## SSE：单向推送更省事

SSE 就是一条永远不结束的 `text/event-stream` 响应。服务端按固定格式写文本，浏览器用 `EventSource` 读，自动重连，还能带 `Last-Event-ID`。它没有 WebSocket 的握手和帧，天然走 HTTP，代理和防火墙基本不拦。

```text title="SSE 的线上格式"
id: 1728
event: order.paid
data: {"order_id": "A1024", "amount": 199}

```

每个事件以空行结束；`data` 可以多行，`retry:` 控制重连间隔，`:` 开头的是注释（常用来做心跳）。

```python title="app/api/v1/routers/stream.py"
import asyncio
import json
from collections.abc import AsyncIterator

from fastapi import APIRouter, Request
from fastapi.responses import StreamingResponse

router = APIRouter()


async def order_events(request: Request, order_id: str, last_id: int) -> AsyncIterator[str]:
    while not await request.is_disconnected():
        events = await fetch_events(order_id, after=last_id)  # 业务查询
        for event in events:
            last_id = event.id
            data = json.dumps(event.payload, ensure_ascii=False)
            yield f"id: {event.id}\nevent: {event.type}\ndata: {data}\n\n"
        if not events:
            yield ": keep-alive\n\n"
        await asyncio.sleep(1)


@router.get("/orders/{order_id}/events")
async def stream_order(order_id: str, request: Request) -> StreamingResponse:
    last_id = int(request.headers.get("last-event-id", 0))
    return StreamingResponse(
        order_events(request, order_id, last_id),
        media_type="text/event-stream",
        headers={"Cache-Control": "no-cache", "X-Accel-Buffering": "no"},
    )
```

::: note 代理会缓冲你的流
Nginx 默认会攒够缓冲区再发，SSE 就变成了「每秒一条的批量消息」。加 `X-Accel-Buffering: no`，或在 Nginx 里 `proxy_buffering off`。Gzip 中间件也会缓冲压缩输出，事件流接口应该绕开它。
:::

前端只有几行：`const es = new EventSource("/api/v1/orders/A1024/events")`，然后监听 `message` 和自定义事件名。浏览器会自动重连，服务端只要读 `Last-Event-ID` 从断点续传。

单向推送优先选 SSE：实现简单、过代理容易、不用处理心跳和重连。需要客户端也发消息（协作编辑、游戏指令）才上 WebSocket。

## 流式响应与大文件

`StreamingResponse` 接收任何可迭代对象或异步生成器。关键区别：同步生成器会在线程池里跑，里面的阻塞查询不会卡事件循环；异步生成器里一旦有阻塞调用，整个循环都被拖住。

```python title="app/api/v1/routers/exports.py"
from collections.abc import Iterator
from pathlib import Path

from fastapi import APIRouter, HTTPException
from fastapi.responses import FileResponse, StreamingResponse

router = APIRouter()
EXPORT_DIR = Path("/var/lib/orders/exports").resolve()


def iter_csv() -> Iterator[str]:
    yield "id,amount,status,created_at\n"
    for row in query_order_rows():  # 游标分批，别一次性载入
        yield f"{row.id},{row.amount},{row.status},{row.created_at.isoformat()}\n"


@router.get("/orders.csv")
def download_csv() -> StreamingResponse:
    return StreamingResponse(
        iter_csv(),
        media_type="text/csv",
        headers={"Content-Disposition": 'attachment; filename="orders.csv"'},
    )


@router.get("/files/{name}")
async def download_file(name: str) -> FileResponse:
    path = (EXPORT_DIR / name).resolve()
    if not path.is_relative_to(EXPORT_DIR) or not path.is_file():
        raise HTTPException(status_code=404, detail="文件不存在")
    return FileResponse(path, filename=path.name)
```

`FileResponse` 会处理 `Content-Length`、`Last-Modified`、`ETag` 和 Range 请求，断点续传、视频拖动都靠它；`StreamingResponse` 不处理 Range，要自己解析 `Range` 头并返回 206。用 `StreamingResponse` 吐文件时，路径拼接必须 `resolve()` 后校验前缀，否则 `../` 能读到任意文件。文件名带中文时 `filename=` 会自动生成 RFC 5987 的 `filename*`，浏览器下载不会乱码。

::: tip 大文件别让 Python 扛带宽
超过几百 MB 的下载，用 Nginx 的 `X-Accel-Redirect` 或对象存储的签名 URL，让文件从边缘节点走。应用只做鉴权和 302，带宽和并发都省下来了。
:::

## 模板与静态文件

FastAPI 不是不能做服务端渲染，只是多数 API 项目不需要。适合用模板的场景很具体：后台管理页、发票和报表、邮件预览、需要 SEO 的落地页。这些页面要么不需要前端工程化，要么由后端直接产出更省事。

```python title="app/main.py（模板与静态文件片段）"
from fastapi import FastAPI, Request
from fastapi.responses import HTMLResponse
from fastapi.staticfiles import StaticFiles
from fastapi.templating import Jinja2Templates

app = FastAPI()
templates = Jinja2Templates(directory="app/templates")
app.mount("/static", StaticFiles(directory="app/static"), name="static")


@app.get("/orders/{order_id}", response_class=HTMLResponse, include_in_schema=False)
async def order_page(request: Request, order_id: str) -> HTMLResponse:
    order = await order_service.get(order_id)
    return templates.TemplateResponse(
        request=request,
        name="order_detail.html",
        context={"order": order},
    )
```

`TemplateResponse` 的新签名要求 `request` 作为关键字传入，旧的位置参数写法已经弃用，混用会在日志里刷警告。模板里用 `url_for('static', path='/app.css')` 生成静态资源地址，`Jinja2Templates` 默认开启 HTML 转义，别用 `|safe` 把用户输入放出去。

## 挂载子应用

`app.mount()` 可以把任意 ASGI 应用挂到某个前缀下：另一个 FastAPI、管理后台、`StaticFiles`，甚至一个 WSGI 包装后的老应用。挂载点之后的路径会被剥掉再交给子应用。

```python title="app/main.py（挂载片段）"
from fastapi import FastAPI

admin_app = FastAPI(title="Admin", docs_url="/docs", openapi_url="/openapi.json")


@admin_app.get("/stats")
async def stats() -> dict[str, int]:
    return {"orders": 1024}


app.mount("/admin", admin_app)
```

子应用自己的路由里写 `/stats`，最终访问是 `/admin/stats`，别在子应用里再写一遍 `/admin`。挂载的子应用有独立的文档（`/admin/docs`）和异常处理链，父应用的 `exception_handler` 兜不住它的异常——要么在子应用里也注册一遍，要么确保子应用自己处理干净。

## GraphQL

GraphQL 适合「多端要不同字段组合」或「一个入口聚合多个服务」的场景。它把字段选择权交给客户端，代价是缓存、限流、权限都更难做，N+1 也从客户端搬到了服务端。REST 够用时不必换。

```python title="app/graphql/schema.py"
import strawberry
from strawberry.fastapi import GraphQLRouter
from strawberry.types import Info

from app.services.user_service import UserService


@strawberry.type
class User:
    id: int
    name: str
    email: str


@strawberry.type
class Query:
    @strawberry.field
    async def user(self, info: Info, user_id: int) -> User | None:
        service: UserService = info.context["user_service"]
        return await service.get(user_id)


schema = strawberry.Schema(query=Query)
graphql_app = GraphQLRouter(schema)

# app/main.py: app.include_router(graphql_app, prefix="/graphql")
```

`GraphQLRouter` 本身就是 `APIRouter`，用 `include_router` 挂载即可，`/graphql` 会得到 GraphiQL 页面。service 通过 `GraphQLRouter(schema, context_getter=...)` 注入，别在 resolver 里直接 import 全局单例。每个字段一个 resolver，列表字段里再查关联表就是 N+1；用 `strawberry.dataloader.DataLoader` 按请求把 id 批量合并成一次 `IN` 查询，和 REST 里手动批量查询是同一个思路。

## 后台任务队列

`BackgroundTasks` 只适合「毫秒到秒级、失败可以不管」的事：发通知、写审计日志。满足下面任意一条，就必须把任务移出请求进程：耗时超过几秒、需要重试和失败告警、需要定时或延迟执行、需要独立扩缩容。

| 维度 | Celery | ARQ |
| --- | --- | --- |
| 依赖 | 重，broker 可用 RabbitMQ / Redis | 轻，只要 Redis |
| 异步支持 | 以同步为主，async 支持一般 | 原生 asyncio |
| 定时任务 | beat | cron 表达式 |
| 生态 | 大，监控、重试、限流成熟 | 小，够用 |
| 适合 | 多语言栈、复杂编排 | FastAPI + Redis 的小团队 |

```python title="app/worker.py"
from arq import create_pool
from arq.connections import RedisSettings

from app.core.config import get_settings

REDIS = RedisSettings.from_dsn(get_settings().redis.url)


async def send_welcome_email(ctx: dict, user_id: int) -> None:
    await email_client.send(user_id, template="welcome")  # 业务代码


class WorkerSettings:
    functions = [send_welcome_email]
    redis_settings = REDIS
    max_jobs = 10
    job_timeout = 120


async def enqueue_welcome(user_id: int) -> None:
    pool = await create_pool(REDIS)  # 生产中在 lifespan 建一次，放进 app.state
    await pool.enqueue_job("send_welcome_email", user_id)
```

worker 用 `arq app.worker.WorkerSettings` 启动。任务必须幂等：至少一次投递意味着重试会重复执行，发邮件、扣库存、调支付都要带唯一键或状态判断。队列里只传 ID 和必要参数，别把整个 ORM 对象或文件塞进去。web 进程和 worker 共享代码但独立部署，worker 扩缩容不应该影响接口的响应时间。

## 小结

- WebSocket 要显式 `accept`、捕获 `WebSocketDisconnect`，并用心跳和超时清理死连接；
- 连接管理器只活在单进程，多 worker 下必须用 Redis pub/sub 做跨进程广播；
- SSE 走普通 HTTP、自动重连、过代理容易，单向推送优先选它，注意关掉代理和 gzip 的缓冲；
- `StreamingResponse` 适合边算边发，`FileResponse` 负责 Range 和断点续传，文件路径必须校验；
- 模板只用在后台、报表、邮件这类页面，`TemplateResponse` 用 `request=` 关键字的新签名；
- `app.mount()` 挂子应用时前缀会被剥掉，子应用有自己的文档和异常链；
- GraphQL 用 Strawberry 的 `GraphQLRouter` 挂载，注意 resolver 的 N+1；
- 超过秒级、需要重试或定时的任务，离开请求进程，交给 Celery 或 ARQ，并保证幂等。

到这里，FastAPI 的能力面基本铺完了。最后一章把常见的坑、面试题和速查表收在一起，用来查漏补缺。
