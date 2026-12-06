中间件是「请求进来之后、路由之前」和「响应出去之前」的钩子。大多数人的第一个中间件都是为了加请求 ID 和耗时日志，然后在生产环境发现 CORS 不生效、SSE 卡住、日志里读不到 body。

这一章把三件事讲清楚：中间件按什么顺序执行、三种写法怎么选、lifespan 和后台任务各自该管什么。

## 洋葱模型

请求从最外层穿到路由，响应再原路返回。每一层都能在进入时做事、在返回时做事，所以顺序完全由「层」决定。

```text title="中间件栈的执行顺序"
请求 →
  ServerErrorMiddleware      ← 最外层，兜底 500
    CORSMiddleware
      RequestIDMiddleware    ← 你的中间件
        Router → 路由函数
      RequestIDMiddleware    ← 响应原路返回
    CORSMiddleware
  ServerErrorMiddleware
← 响应
```

注册顺序决定层序：**后 `add_middleware` 的在更外层**，请求先经过它，响应最后经过它。装饰器是自下而上应用的，所以写在最上面的那个反而最后注册、处在最外层。

一个常见的错误是「CORS 加得最早」。如果外层中间件直接返回了响应（比如 Host 校验失败、限流命中），请求压根不会经过里层的 CORS，浏览器只看到一条 CORS 报错，真正的 500 被盖住。想让 CORS 覆盖所有响应，就最后注册它。

::: key 顺序只有一个规则
越晚注册越靠外。想让某层看到所有响应（包括别的中间件短路返回的），就让它最后注册；反过来，想让它最先拿到请求，也是最后注册。
:::

## 三种写法

| 写法 | 底层 | 额外开销 | 能不能安全地读 body |
| --- | --- | --- | --- |
| `@app.middleware("http")` | `BaseHTTPMiddleware` | 每请求一层内存流和任务组 | 读了要自己重放，容易让下游读空 |
| 继承 `BaseHTTPMiddleware` | 同上 | 同上 | 同上 |
| 纯 ASGI 类 | 直接包 `send` | 几乎为零 | 缓存消息后重放即可 |

装饰器写法最省事，能直接拿到 `Request` 对象：

```python title="app/main.py（请求 ID 与耗时）"
import logging
import time
from uuid import uuid4

from fastapi import FastAPI, Request

logger = logging.getLogger("app.request")
app = FastAPI()

@app.middleware("http")
async def request_context(request: Request, call_next):
    request_id = request.headers.get("X-Request-ID") or uuid4().hex
    request.state.request_id = request_id
    started = time.perf_counter()
    response = await call_next(request)
    elapsed = (time.perf_counter() - started) * 1000
    response.headers["X-Request-ID"] = request_id
    response.headers["X-Process-Time"] = f"{elapsed:.1f}ms"
    logger.info(
        "%s %s %s %.1fms",
        request.method,
        request.url.path,
        response.status_code,
        elapsed,
    )
    return response
```

它的代价是 `BaseHTTPMiddleware` 会把响应体包成流再转发，多一次拷贝和一层任务调度。普通 JSON 接口感觉不到，但大文件下载、SSE 这类长响应会受影响：数据要经过中间那层内存流，取消和超时的传播也变得不那么直观。

装饰器本质上就是 `app.add_middleware(BaseHTTPMiddleware, dispatch=函数)`。要带配置（比如白名单、开关）时，继承 `BaseHTTPMiddleware` 写 `dispatch` 更合适，否则只能靠闭包传参。

在意这部分开销时，写成纯 ASGI 中间件。它只包 `send`，响应一个字节都不复制：

```python title="app/middleware/request_id.py"
from uuid import uuid4

from starlette.datastructures import MutableHeaders
from starlette.types import ASGIApp, Message, Receive, Scope, Send

class RequestIDMiddleware:
    def __init__(self, app: ASGIApp) -> None:
        self.app = app

    async def __call__(self, scope: Scope, receive: Receive, send: Send) -> None:
        if scope["type"] != "http":
            await self.app(scope, receive, send)
            return

        request_id = uuid4().hex
        scope.setdefault("state", {})["request_id"] = request_id

        async def send_with_id(message: Message) -> None:
            if message["type"] == "http.response.start":
                MutableHeaders(scope=message)["X-Request-ID"] = request_id
            await send(message)

        await self.app(scope, receive, send_with_id)
```

写进 `scope["state"]` 的值，路由里用 `request.state.request_id` 就能读到。代价是要自己判断 `scope["type"]`：websocket 和 lifespan 必须原样放行，否则连启动都会失败。注册时用 `app.add_middleware(RequestIDMiddleware)`。

## 内置中间件

大部分横切需求不用自己写，Starlette 和 FastAPI 已经带了。

```python title="app/main.py（CORS 与压缩）"
from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware
from fastapi.middleware.gzip import GZipMiddleware
from starlette.middleware.httpsredirect import HTTPSRedirectMiddleware
from starlette.middleware.trustedhost import TrustedHostMiddleware

app = FastAPI()

app.add_middleware(
    CORSMiddleware,
    allow_origins=["https://app.example.com", "http://localhost:5173"],
    allow_credentials=True,
    allow_methods=["GET", "POST", "PATCH", "DELETE"],
    allow_headers=["Authorization", "Content-Type"],
    max_age=600,
)
app.add_middleware(GZipMiddleware, minimum_size=1024)
app.add_middleware(TrustedHostMiddleware, allowed_hosts=["api.example.com", "*.example.com"])
app.add_middleware(HTTPSRedirectMiddleware)  # 确认 TLS 在应用这一层终止时才能开
```

**CORS**：浏览器对跨域的「非简单请求」会先发一个 `OPTIONS` 预检，`CORSMiddleware` 直接回 204，不进入路由，所以路由里不用写 OPTIONS。`allow_credentials=True` 时 `allow_origins` 不能写 `["*"]`——CORS 规范禁止 `Access-Control-Allow-Origin: *` 和凭证同时使用，带 Cookie 的请求会被浏览器拒掉。要支持任意来源，用 `allow_origin_regex` 或者把域名列全。

**GZip**：只压 `minimum_size` 以上的响应。别对 `text/event-stream` 开，它要攒够字节才发，SSE 的心跳会被吞掉。

**TrustedHost**：校验 `Host` 头，挡 Host 注入和 DNS rebinding。K8s 的探针如果用 IP 访问，会被 400 拒掉，记得把探针来源加进 `allowed_hosts`。

**HTTPS 重定向**：`HTTPSRedirectMiddleware` 把 http 请求 307 到 https。坑在反向代理后面：TLS 在 Nginx 终止时应用看到的是 http，会无限重定向。Uvicorn 默认开启 `--proxy-headers`，但只信任 `127.0.0.1`；容器里 Nginx 是另一个地址，要设 `FORWARDED_ALLOW_IPS` 让它采信 `X-Forwarded-Proto`。

::: note 中间件只能在启动前注册
`app.add_middleware()` 一旦应用跑起来就会抛 `RuntimeError`。按环境开关的中间件，要在创建 app 的地方用配置判断，别放到请求处理里去加。
:::

## lifespan

启动时要建连接池、加载模型、预热缓存，关闭时要按相反顺序释放。这些逻辑放在 `lifespan` 里，用 `@asynccontextmanager` 写：

```python title="app/main.py（lifespan）"
import time
from contextlib import asynccontextmanager

from fastapi import FastAPI

from app.db import engine
from app.redis import redis

@asynccontextmanager
async def lifespan(app: FastAPI):
    # 启动：连接池、缓存、模型
    await redis.initialize()
    app.state.started_at = time.time()
    yield
    # 关闭：按依赖的反序释放
    await redis.close()
    await engine.dispose()

app = FastAPI(lifespan=lifespan)
```

`yield` 之前是启动逻辑，执行完才开始接流量；`yield` 之后是关闭逻辑，只在优雅退出时执行。启动阶段抛异常，进程直接起不来——「连不上数据库就别启动」正是想要的行为，比启动后每个请求都 500 好得多。

共享对象挂在 `app.state` 上，路由里用 `request.app.state.xxx` 取。不要用模块级全局变量：多 worker 时每个进程各有一份，测试里多个 app 实例还会互相污染。

老的 `@app.on_event("startup")` 已经废弃。问题不在语法，而在结构：多个 handler 之间的顺序没有保证，初始化和清理逻辑散在不同函数里，异常传播也不可控。`lifespan` 用一个上下文管理器把「开了什么、关什么」写在一起，配对的逻辑就在隔壁。

路由里用 `app.state` 就是普通的属性访问：

```python title="app/api/health.py"
import time

from fastapi import APIRouter, Request

router = APIRouter()

@router.get("/health")
async def health(request: Request) -> dict[str, float]:
    return {"uptime": time.time() - request.app.state.started_at}
```

## BackgroundTasks

发邮件、写审计日志、清缓存这类「响应不该等它」的操作用 `BackgroundTasks`：

```python title="app/api/users.py"
from fastapi import APIRouter, BackgroundTasks

router = APIRouter()

def send_welcome_email(to: str) -> None:
    # 同步函数会被丢进线程池；写成 async def 则直接在事件循环里跑
    mailer.send(to, "欢迎注册")

@router.post("/users", status_code=201)
async def create_user(payload: UserCreate, background: BackgroundTasks) -> UserOut:
    user = await create_user_in_db(payload)  # 业务代码，只保留关键调用
    background.add_task(send_welcome_email, user.email)
    return UserOut.model_validate(user)
```

任务是进程内的：响应发出后执行，不阻塞客户端，但也不可靠。异常不会影响已经发出的响应，也不会重试，日志里只会多一条 traceback；进程重启、OOM、发布新版本，没跑完的任务直接丢；多 worker 时任务落在哪个进程也不确定。

加进去的任务按顺序串行执行，都在响应发出之后。要并行就在任务里自己 `asyncio.gather`，但那时候已经离开了请求上下文；真正需要并行和重试的，还是交给队列。

所以边界很清楚：丢了能接受的事（发通知、刷缓存、写统计）用它；丢了要赔钱的事（扣库存、发券、调支付）必须用 Celery、arq、dramatiq 这类有持久化队列和重试的队列。

::: warn 后台任务里别用请求的会话
`yield` 依赖的会话在响应交付后就关闭了，后台任务里再用它只会拿到一个关闭的连接。要写库就在任务里自己开新会话，或者把参数（用户 ID、订单号）传过去重新查。
:::

## 什么时候不用中间件

中间件只适合「每个请求都要做、和具体接口无关」的事：请求 ID、访问日志、CORS、压缩、限流。它拿不到路由参数，也拿不到已解析的用户。

鉴权、租户隔离、按接口计的配额用依赖更合适：能拿到路径参数和请求体，能在路由签名里声明，也能在 OpenAPI 里体现。

判断标准一句话：**需要知道「哪个接口、哪个用户」的用依赖，只需要知道「有一个请求」的用中间件。**

## 中间件的坑

- **读了 body，下游读不到**：`await request.body()` 会消费掉 `receive` 流，`call_next` 之后路由再读就是空的。非读不可时，把消息缓存下来自己重放；能用 Header 传的元数据就别读 body。
- **流式响应被缓冲**：`BaseHTTPMiddleware` 和 `GZipMiddleware` 都会在中间攒数据，SSE 变成「连接成功但没有消息」。
- **中间件里抛 `HTTPException` 不会被接住**：`ExceptionMiddleware` 在更内层，`HTTPException` 的处理器看不到外层抛的异常，最终变成 500。要返回错误就直接构造 `JSONResponse`。
- **顺序写反**：CORS 加在里层，外层短路时响应就没有 CORS 头，浏览器报错掩盖真实状态码。规则是「越靠外越晚注册」。
- **在中间件里做重活**：查库、调外部接口都会给每个请求加延迟，包括健康检查和静态资源。

## 小结

- 请求自外向内、响应自内向外；后注册的中间件在更外层，`add_middleware` 的顺序要按这个规则想。
- 装饰器写法最方便，底层是 `BaseHTTPMiddleware`，有内存流开销；对性能敏感或要做流式响应时写纯 ASGI 中间件。
- CORS 的 `allow_credentials=True` 不能配 `allow_origins=["*"]`；预检请求由中间件直接处理，不进路由。
- `GZipMiddleware` 不要用在 SSE 上；`HTTPSRedirectMiddleware` 在反向代理后面要配合转发头。
- lifespan 用 `@asynccontextmanager`，初始化与释放写在 `yield` 两侧，共享对象放 `app.state`。
- `BackgroundTasks` 是进程内的尽力而为，异常不影响响应也不重试，重任务交给持久化队列。

下一章讨论另一类「看起来没问题、压测才暴露」的东西：异步和事件循环。
