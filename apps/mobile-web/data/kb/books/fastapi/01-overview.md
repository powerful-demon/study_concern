FastAPI 在 2018 年底第一次发布，之后一直是 Python Web 框架里增长最快的那一个。它的卖点听起来有点「太美好」：写普通的 Python 类型注解，就能同时得到**参数校验、数据序列化、自动生成的交互式文档**，而且性能接近 Node.js 和 Go 的轻量框架。

这一章不写代码，先把几个问题讲清楚：FastAPI 到底站在什么之上、为什么快、自动文档从哪来、什么项目适合用它。后面 15 章都会建立在这些概念上。

## 它到底解决了什么问题

在 FastAPI 之前，写一个 Python JSON API 通常要做这些事：

- 用 Flask 或 Django 定义路由；
- 手动从 `request.json` 里取字段，逐个判断类型、是否必填、长度范围；
- 手动拼 `jsonify`，处理日期、枚举、嵌套对象的序列化；
- 再手写一份 Swagger 文档，或者用 flasgger 之类的插件，但文档和代码经常对不上；
- 参数校验失败时，自己设计一套错误响应格式。

这些工作重复、容易漏，而且和业务逻辑混在一起。FastAPI 的核心思路是**把「接口的契约」变成类型声明**：

```python title="用类型声明代替手写校验"
from pydantic import BaseModel, Field
from fastapi import FastAPI

app = FastAPI()

class UserIn(BaseModel):
    name: str = Field(min_length=1, max_length=50)
    age: int = Field(ge=0, le=150)

@app.post("/users")
async def create_user(user: UserIn) -> UserIn:
    return user
```

这段代码里，`UserIn` 同时承担了四个角色：请求体的结构定义、运行时校验规则、OpenAPI 文档里的 schema、以及响应的序列化格式。校验失败时 FastAPI 会自动返回 422 和结构化的错误详情，不需要写一行判断。

::: key 类型即契约
FastAPI 里最重要的心智模型是：**函数签名就是 API 契约**。路径、查询参数、请求体、响应结构、状态码、甚至文档描述，都能从签名和类型里读出来。签名写对了，校验、文档、序列化就都是免费的。
:::

## 它站在两个库的肩膀上

FastAPI 本身并不从零实现 HTTP 服务器和校验器，它把两件事分别交给了两个成熟项目：

| 组成 | 负责什么 | 你需要直接接触吗 |
| --- | --- | --- |
| **Starlette** | ASGI 应用、路由、中间件、请求/响应、WebSocket、后台任务 | 偶尔，比如 `Request`、`Response`、`BackgroundTasks` |
| **Pydantic** | 数据模型、类型校验、序列化、JSON Schema | 经常，模型定义是日常主力 |
| Uvicorn | ASGI 服务器，负责跑起来 | 部署时配置 |
| OpenAPI + Swagger UI / ReDoc | 文档页面 | 基本不用管，需要时定制 |

所以 FastAPI 更像一个**编排层**：把 Starlette 的 HTTP 能力和 Pydantic 的类型能力粘在一起，再根据函数签名自动完成参数解析、依赖注入和文档生成。

这也解释了两个常见现象：

- FastAPI 的 `Request`、`Response`、`WebSocket`、`BackgroundTasks` 其实都来自 Starlette，遇到问题去看 Starlette 文档往往更快；
- FastAPI 的模型能力上限就是 Pydantic 的上限，Pydantic v2 的新特性（比如 `model_validator`、`computed_field`、`TypeAdapter`）在 FastAPI 里都能直接用。

## 为什么它快

FastAPI 的性能来自三个层面，缺一不可：

1. **ASGI + 异步**：原生支持 `async def`，I/O 等待时不会占住线程。Starlette 的请求处理链路很薄，没有 Django 那套中间件和 ORM 的固定开销。
2. **Pydantic v2 的 Rust 核心**：校验和序列化的热点路径由 `pydantic-core`（Rust 编写）完成，比 v1 的纯 Python 实现快一个量级。
3. **按需解析**：只解析签名里声明的参数，不会把整个请求体无差别地反序列化。

在 TechEmpower 这类公开基准里，FastAPI 的 JSON 吞吐明显高于 Flask 和 Django，但低于 Go、Rust 的框架。**它不是「最快的」，而是在「开发效率」和「性能」之间取了一个很好的平衡点**。对绝大多数业务 API 来说，瓶颈通常在数据库和外部服务，而不是框架本身。

::: warn 别把「快」理解成「不用优化」
框架快不等于你的接口快。一个在 `async def` 里调用同步 `requests` 的接口，会把整个事件循环卡住，性能可能比 Flask 还差。这是第 11 章的重点。
:::

## ASGI 是什么，和 WSGI 差在哪

WSGI 是 Python 早期的 Web 服务器网关接口，它是**同步**的：一个请求占一个线程，函数返回后请求结束。Django 和 Flask 传统上都跑在 WSGI 上。

ASGI 是它的异步后继者，核心区别是应用变成了一个可等待的协程，并且支持长连接：

| 维度 | WSGI | ASGI |
| --- | --- | --- |
| 调用方式 | `app(environ, start_response)` 同步调用 | `await app(scope, receive, send)` 协程 |
| 并发模型 | 多进程 / 多线程 | 单线程事件循环 + 协程，可配多进程 |
| 长连接 | 不支持 | 原生支持 WebSocket、SSE |
| 生命周期 | 无标准 | 有 `lifespan` 启动/关闭钩子 |
| 典型服务器 | Gunicorn、uWSGI | Uvicorn、Hypercorn |

FastAPI 的应用对象就是一个 ASGI app，所以它能被 Uvicorn 直接跑起来，也能挂到任何 ASGI 服务器或网关后面。

一个最小的 ASGI 应用长这样，理解它有助于理解 FastAPI 在做什么：

```python title="裸 ASGI 应用"
async def app(scope, receive, send):
    assert scope["type"] == "http"
    await send({
        "type": "http.response.start",
        "status": 200,
        "headers": [(b"content-type", b"application/json")],
    })
    await send({
        "type": "http.response.body",
        "body": b'{"hello": "world"}',
    })
```

FastAPI 帮你把这套底层协议、路由匹配、参数解析、异常处理全部包好了。

## 自动文档是怎么来的

启动应用后访问 `/docs` 会看到 Swagger UI，访问 `/redoc` 会看到 ReDoc。它们不是手写的，而是 FastAPI 根据路由和模型**实时生成**的 OpenAPI 3.1 文档。

流程大致是：

1. 扫描所有路由，读取函数签名和 Pydantic 模型；
2. 生成一份符合 OpenAPI 规范的 JSON，默认在 `/openapi.json`；
3. Swagger UI 和 ReDoc 读取这份 JSON 并渲染。

这意味着：

- 你改了参数类型，文档自动跟着变，不会出现「文档写的和代码不一致」；
- 前端可以直接拿 `/openapi.json` 生成 TypeScript 客户端；
- 测试可以直接在 `/docs` 里点「Try it out」发请求。

生产环境通常会把文档关掉或加保护：

```python title="按环境控制文档入口"
import os
from fastapi import FastAPI

app = FastAPI(
    title="Orders API",
    version="1.4.0",
    docs_url="/docs" if os.getenv("ENV") != "prod" else None,
    redoc_url=None,
    openapi_url="/openapi.json" if os.getenv("ENV") != "prod" else None,
)
```

## 生态版图

FastAPI 本身很克制，周边能力靠生态补齐。下面这些是实际项目里最常打交道的：

| 方向 | 常用库 | 说明 |
| --- | --- | --- |
| 服务器 | `uvicorn`、`hypercorn` | 开发用 Uvicorn 足够，生产常配 Gunicorn |
| 数据校验 | `pydantic`、`pydantic-settings` | 后者专门读环境变量和 `.env` |
| ORM | `sqlalchemy` 2.0、`sqlmodel` | SQLModel 是 FastAPI 作者写的，结合了 Pydantic 和 SQLAlchemy |
| 迁移 | `alembic` | 数据库版本管理的事实标准 |
| 认证 | `pyjwt`、`python-jose`、`passlib`/`pwdlib`、`authlib` | JWT 签发与校验、密码哈希、OAuth2 服务端 |
| 测试 | `pytest`、`httpx`、`pytest-asyncio` | `TestClient` 底层就是 httpx |
| 管理后台 | `sqladmin`、`fastapi-admin` | 快速生成 CRUD 界面 |
| 任务队列 | `celery`、`arq`、`dramatiq` | 重任务不要塞进请求里 |
| 可观测性 | `prometheus-fastapi-instrumentator`、`opentelemetry` | 指标与链路追踪 |

::: tip 选型建议
新项目直接用 `pip install "fastapi[standard]"`，它会把 Uvicorn、`fastapi-cli`、httpx、Jinja2、`python-multipart`、`email-validator` 一起装上，省掉后面「上传文件报错才发现少装包」的麻烦。
:::

## 版本与兼容性

截至 2026 年 12 月，FastAPI 的稳定版本是 **0.165.x**。几个需要记住的版本节点：

- **0.100 之前**：`Annotated` 还不是主流写法，很多老教程用 `param: str = Query(...)`，现在仍然可用，但官方推荐 `Annotated`；
- **0.100 之后**：全面转向 Pydantic v2，`BaseSettings` 从 Pydantic 核心移到了独立的 `pydantic-settings`；
- **0.111 之后**：提供 `fastapi dev` / `fastapi run` 命令，开发体验接近 `npm run dev`；
- **Pydantic v1 仍可通过 `pydantic.v1` 兼容层使用**，但新项目不要这么干。

Python 版本方面，官方要求 3.9+，实际建议 **3.11 或 3.12**：`asyncio.TaskGroup`、更好的异常信息、更快的解释器，对异步代码都有实际帮助。

::: warn 老教程的坑
中文社区里大量 FastAPI 文章写于 2021–2023 年，里面常见 `@app.on_event("startup")`、`pydantic.BaseSettings`、`orm_mode = True`、`from typing import Optional` 配 `= None` 这些写法。它们大多还能跑，但已经不是推荐写法。本手册统一用当前版本的写法，遇到老代码时知道对应关系即可。
:::

## 它适合什么，不适合什么

**适合：**

- 前后端分离的 JSON API、BFF 层；
- 微服务里的单个服务，尤其是需要清晰契约的团队协作；
- 机器学习模型服务化（ML serving），输入输出天然适合用 Pydantic 描述；
- 内部工具、数据接口、Webhook 接收端；
- 需要 WebSocket 或流式响应的场景。

**不太适合：**

- 以服务端渲染页面为主、需要完整 ORM 和 Admin 的 CMS 类项目——Django 更省事；
- 极致的低延迟场景——考虑 Go、Rust 或 FastAPI 前面的缓存层；
- 需要大量现成插件、且团队不熟悉类型注解的项目——迁移成本要算清楚。

::: note 和 Flask、Django 的关系
FastAPI 不是 Flask 的替代品，也不是 Django 的替代品。Flask 更自由、生态更杂；Django 更「全家桶」；FastAPI 的定位是**类型驱动的 API 框架**。三者可以共存，比如 Django 管后台、FastAPI 管对外 API。
:::

## 和 Flask、Django 的对比

| 维度 | FastAPI | Flask | Django |
| --- | --- | --- | --- |
| 类型校验 | 内置，基于 Pydantic | 需插件（pydantic、marshmallow） | Form / DRF Serializer |
| 自动文档 | 内置 OpenAPI | 需 flasgger 等 | 需 drf-spectacular |
| 异步支持 | 原生 ASGI | 2.x 起支持，但生态偏同步 | 3.x 起支持，ORM 仍以同步为主 |
| 学习曲线 | 需要懂类型注解和异步基础 | 最低 | 最高，概念多 |
| 适合规模 | 中小型 API 到大型微服务 | 小型服务、脚本 | 中大型全栈应用 |
| 自带能力 | 只做 API | 只做核心 | ORM、Admin、Auth、模板全带 |

如果你的项目是「给前端和移动端提供 JSON 接口」，FastAPI 的开发效率优势非常明显；如果要快速搭一个带后台管理的完整站点，Django 仍然更划算。

## 这本手册怎么读

全书 16 章，按依赖关系排的：

- **第 1–2 章**：建立概念，跑通第一个应用；
- **第 3–8 章**：日常写接口的 80%，参数、模型、响应、依赖、认证；
- **第 9–12 章**：工程能力，数据库、中间件、异步、测试；
- **第 13–14 章**：把项目做成可交付的服务；
- **第 15–16 章**：进阶特性和避坑速查。

每章末尾没有习题，但代码都能直接跑。建议边读边在本地建一个 `playground` 项目，把示例敲一遍——FastAPI 的很多细节（比如 `Annotated` 的位置、`yield` 依赖的执行时机）只看不写很难记住。

::: tip 需要的前置知识
读下去需要：Python 基础语法、类型注解（`list[str]`、`Optional`、`Literal`）、HTTP 基础（方法、状态码、Header）、一点点异步概念（`async`/`await`）。如果异步不熟，可以先跳到第 11 章补，再回来。
:::

## 小结

- FastAPI = Starlette（HTTP/ASGI）+ Pydantic（校验/序列化）+ 自动 OpenAPI 文档；
- 核心心智模型是「函数签名即契约」，类型写对了，校验、文档、序列化都是免费的；
- 它快在 ASGI 异步、Pydantic v2 的 Rust 核心和轻量请求链路，但快不代表不用优化；
- 适合 API 优先的项目，不适合以服务端渲染和全家桶为主的项目；
- 当前版本 0.165.x，统一使用 Pydantic v2 与 `Annotated` 写法。

下一章从安装开始，把第一个应用跑起来，并搭一个能一直用下去的项目骨架。
