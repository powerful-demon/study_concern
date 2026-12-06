这一章是查漏补缺用的。前半部分是真实项目里反复出现的坑，中间是面试常问的问题，最后一页是速查表。

## 20 个高频坑

### 异步相关

**1. 在 `async def` 里调用同步阻塞库。** `requests`、`time.sleep`、同步 ORM、`open()` 读大文件，都会卡住整个事件循环。要么换异步库（`httpx`、`asyncio.sleep`、`aiofiles`），要么把函数改成普通 `def` 让 FastAPI 丢进线程池。

**2. 以为 `async def` 一定更快。** 如果函数体里没有 `await`，它和同步函数没区别，还多了一层协程开销。CPU 密集任务用 `def` 或丢给进程池。

**3. 忘记 `await`。** `result = await client.get(...)` 写成 `result = client.get(...)`，拿到的是协程对象，后面取值时报 `AttributeError`，而且会有「coroutine was never awaited」警告。

**4. 在异步代码里用 `session.query()`。** SQLAlchemy 2.0 的 `Session` 是同步的，异步要用 `AsyncSession` + `select()`。混用会报 `MissingGreenlet`。

### 依赖与生命周期

**5. 在依赖里做重活。** 每个请求都会执行依赖。加载模型、全表统计、调用外部服务，应该放 `lifespan` 或缓存。

**6. `yield` 依赖里吞掉异常。** `except Exception: pass` 会让 500 变成 200，日志里也看不到。正确做法是回滚后重新 `raise`。

**7. 直接调用依赖函数。** `get_db()` 而不是 `Depends(get_db)`，会导致依赖缓存失效、测试覆盖失效、资源不释放。

**8. 用全局变量存请求数据。** 多线程 / 多协程下会串数据。请求级状态放 `request.state`，或者用依赖返回值传递。

### 请求与响应

**9. 用 `dict` 接收请求体。** 失去校验、文档和类型提示。至少定义一个 Pydantic 模型。

**10. 响应模型和 ORM 模型是同一个。** 容易把 `password_hash`、`is_deleted` 泄露出去。输入、输出模型必须分开。

**11. 路由顺序写反。** `/users/{id}` 放在 `/users/me` 前面，`me` 永远匹配不到。

**12. 可变默认值。** `def f(items: list = [])` 在 Pydantic 里表现为 `items: list = []`，多个实例会共享同一个列表。用 `Field(default_factory=list)`。

**13. 把 422 当成 500。** 参数校验失败是客户端问题，不要在前端提示「服务器错误」。统一错误格式后，前端要能区分 4xx 和 5xx。

**14. 尾斜杠导致 307。** `/items` 和 `/items/` 是两个 URL。POST 遇到 307 重定向，部分客户端会丢 body。团队内统一带或不带。

### 数据库与性能

**15. 连接池耗尽。** 依赖里拿了 session 但没释放、长事务、在请求里做批量导入，都会占满连接池。给池设置 `pool_size` 和 `pool_timeout`，慢查询要治。

**16. N+1 查询。** 列表接口里每个对象再查一次关联表。用 `selectinload` / `joinedload` 预加载，或者一次查询聚合。

**17. 大文件读进内存。** `await file.read()` 读 2GB 文件会直接 OOM。用分块读写或 `StreamingResponse`。

### 安全与运维

**18. 日志里打印 token / 密码。** 结构化日志对敏感字段脱敏，`Authorization`、`password`、`cookie` 一律不记录原文。

**19. 多 worker 下用进程内状态。** 内存缓存、限流计数、WebSocket 连接表，在多个 worker 之间不共享。要么粘性会话，要么用 Redis。

**20. 测试共享应用状态。** 测试之间复用同一个数据库或全局缓存，导致顺序依赖。每个用例独立事务或独立库。

::: tip 怎么避免这些坑
不是靠记，是靠工具：类型检查抓第 3、9 条，ruff 抓第 12 条，集成测试抓第 11、15 条，压测抓第 1、2 条，代码评审抓第 10、18 条。把检查放进 CI，比背清单有效。
:::

## 面试题

### 基础与原理

**Q：FastAPI 和 Flask、Django 的区别是什么？**

FastAPI 基于 Starlette（ASGI）和 Pydantic，核心是「类型即契约」：类型注解同时驱动校验、序列化和 OpenAPI 文档。Flask 更自由但需要自己拼装这些能力；Django 是全家桶，自带 ORM、Admin、模板，适合全栈应用。FastAPI 定位在 API 优先的服务。

**Q：FastAPI 为什么快？**

三层原因：ASGI 异步 + 轻量请求链路；Pydantic v2 的校验核心用 Rust 实现；只解析签名里声明的参数。它不是最快的框架，但在开发效率和性能之间平衡得很好。

**Q：什么是 ASGI？和 WSGI 有什么区别？**

ASGI 是异步的 Python Web 服务器网关接口，应用是一个 `async` 可调用对象，支持 WebSocket、SSE 和 `lifespan`。WSGI 是同步的，一个请求占一个线程，不支持长连接。

**Q：`/docs` 和 `/openapi.json` 是什么关系？**

`/openapi.json` 是 FastAPI 根据路由和模型生成的 OpenAPI 3.1 描述文件；`/docs`（Swagger UI）和 `/redoc` 是读取这份文件渲染出来的页面。API 改了，文档自动跟着变。

### 请求与校验

**Q：路径参数、查询参数、请求体是怎么区分的？**

路径模板里出现的名字是路径参数；Pydantic 模型、dict、list 是请求体；其余标量是查询参数。可以用 `Path`、`Query`、`Body`、`Header`、`Cookie`、`Form`、`File` 显式指定。

**Q：`response_model` 有什么作用？**

过滤输出字段、按模型重新校验和序列化、生成文档、防止内部字段泄露。它和返回类型注解等价，但能附加 `exclude_none` 等参数。

**Q：422 和 400 有什么区别？**

400 是通用客户端错误；422 是「请求格式正确但语义校验失败」，FastAPI 用它表示参数校验错误。业务上也可以用 400 统一，但要在团队内约定。

**Q：怎么自定义校验错误？**

注册 `RequestValidationError` 的异常处理器，重新组织 `exc.errors()`，返回统一的 `{code, message, details}`。

### 依赖与安全

**Q：依赖注入的实现原理是什么？**

FastAPI 在启动时分析函数签名，构建依赖树；每个请求按拓扑顺序执行依赖，默认按请求缓存结果；`yield` 依赖在响应后执行清理。依赖可以嵌套，也可以通过 `dependency_overrides` 替换。

**Q：`yield` 依赖的清理代码什么时候执行？**

在路径函数返回、响应生成之后执行。异常会传进 `yield` 处，所以可以在依赖里回滚事务；清理代码不能修改已经生成的响应。

**Q：JWT 怎么做到「退出登录」？**

JWT 本身无状态，签发后无法单独作废。常见做法：短期 access token + 服务端存储的 refresh token；或者维护一个黑名单 / 版本号，校验时查 Redis。真正的注销要靠服务端状态。

**Q：怎么防止越权？**

每个涉及资源的接口都校验归属：`WHERE id = :id AND user_id = :current_user_id`。不要只校验「已登录」，要校验「这个资源属于当前用户」。

### 数据库与性能

**Q：同步 ORM 和异步 ORM 怎么选？**

已有同步代码多、团队不熟异步，就用同步 + 普通 `def` 路由，FastAPI 会丢进线程池。新项目、I/O 压力大，用 SQLAlchemy 2.0 的 `AsyncSession`，注意全程异步、预加载关联、不要在 async 里用同步 session。

**Q：怎么优化一个慢接口？**

先测量：日志里的耗时、APM、`py-spy`。常见原因依次是：数据库慢查询 / N+1、串行调用外部服务、在 async 里阻塞、序列化大对象。对症下药：加索引、预加载、并发调用、分页、缓存。

**Q：缓存怎么做？**

cache-aside：先查缓存，未命中查库并回写，设置合理 TTL。缓存键要带用户 / 租户维度，写操作要失效相关键。进程内缓存只适合单 worker 或允许不一致的数据。

### 工程与部署

**Q：多 worker 部署要注意什么？**

内存状态不共享（缓存、限流、WebSocket 连接），定时任务会重复执行，启动时每个 worker 都会跑一遍 `lifespan`。需要共享的状态放 Redis / 数据库，定时任务用分布式锁或独立进程。

**Q：生产环境用什么命令启动？**

`uvicorn app.main:app --host 0.0.0.0 --port 8000 --workers 4`，或者 `gunicorn -k uvicorn.workers.UvicornWorker`。不开 `--reload`，把 `--proxy-headers` 打开，worker 数按 CPU 和 I/O 比例调。

**Q：接口幂等怎么做？**

客户端传幂等键（`Idempotency-Key`），服务端用 Redis 记录「键 → 结果」，重复请求直接返回第一次的结果；或者用数据库唯一约束兜底。支付、创建订单这类接口必须做。

**Q：怎么做 API 版本化？**

路径版本（`/api/v1`）最直观，网关也好路由；Header 版本对客户端更透明但调试麻烦。破坏性变更发新版本，旧版本标记 `deprecated=True`，给出迁移窗口。

## 速查表

### 参数声明

| 来源 | 声明方式 | 示例 |
| --- | --- | --- |
| 路径 | 花括号 + 类型 | `item_id: int` |
| 查询 | 普通参数 | `q: Optional[str] = None` |
| 请求体 | Pydantic 模型 | `item: ItemIn` |
| 表单 | `Form()` | `Annotated[str, Form()]` |
| 文件 | `File()` + `UploadFile` | `Annotated[UploadFile, File()]` |
| Header | `Header()` | `Annotated[str, Header()]` |
| Cookie | `Cookie()` | `Annotated[str, Cookie()]` |
| 依赖 | `Depends()` | `Annotated[User, Depends(get_current_user)]` |

### 常用装饰器与参数

| 写法 | 作用 |
| --- | --- |
| `@app.get/post/put/patch/delete` | 注册路由 |
| `@app.websocket("/ws")` | WebSocket |
| `app.include_router(r, prefix="/api/v1")` | 挂载路由组 |
| `APIRouter(prefix, tags, dependencies, responses)` | 路由组配置 |
| `response_model=UserOut` | 响应模型 |
| `status_code=201` | 成功状态码 |
| `responses={404: {...}}` | 额外响应文档 |
| `deprecated=True` | 标记弃用 |
| `include_in_schema=False` | 从文档隐藏 |

### Pydantic 速查

| 需求 | 写法 |
| --- | --- |
| 长度 / 范围 | `Field(min_length=1, ge=0, le=100)` |
| 正则 | `Field(pattern=r"^[a-z]+$")` |
| 默认列表 | `Field(default_factory=list)` |
| 别名 | `Field(alias="item-query")` |
| 字段校验 | `@field_validator("name")` + `@classmethod` |
| 跨字段校验 | `@model_validator(mode="after")` |
| 计算字段 | `@computed_field @property` |
| ORM 转换 | `ConfigDict(from_attributes=True)` |
| 禁止多余字段 | `ConfigDict(extra="forbid")` |
| 序列化 | `model_dump(exclude_unset=True)` |

### 状态码

| 码 | 含义 | 典型场景 |
| --- | --- | --- |
| 200 | OK | 查询、更新成功 |
| 201 | Created | 创建成功 |
| 202 | Accepted | 已受理、异步处理 |
| 204 | No Content | 删除成功 |
| 400 | Bad Request | 业务参数错误 |
| 401 | Unauthorized | 未登录 / token 无效 |
| 403 | Forbidden | 已登录但无权限 |
| 404 | Not Found | 资源不存在 |
| 409 | Conflict | 重复创建、状态冲突 |
| 413 | Payload Too Large | 上传过大 |
| 422 | Unprocessable Entity | 参数校验失败 |
| 429 | Too Many Requests | 限流 |
| 500 | Internal Server Error | 未捕获异常 |

### 命令

```bash title="常用命令"
# 开发
fastapi dev main.py
uvicorn app.main:app --reload

# 生产
fastapi run app/main.py
uvicorn app.main:app --host 0.0.0.0 --workers 4
gunicorn app.main:app -k uvicorn.workers.UvicornWorker -w 4

# 数据库迁移
alembic init migrations
alembic revision --autogenerate -m "add users"
alembic upgrade head
alembic downgrade -1

# 测试与检查
pytest -q
pytest --cov=app --cov-report=term-missing
ruff check . --fix
mypy app
```

### 依赖清单

```ini title="requirements.txt（最小可用）"
fastapi[standard]>=0.165
pydantic-settings>=2.6
sqlalchemy[asyncio]>=2.0
asyncpg>=0.30
alembic>=1.14
pyjwt>=2.10
pwdlib[argon2]>=0.3
```

测试环境再加：

```ini title="requirements-dev.txt"
pytest>=8.3
pytest-asyncio>=0.24
pytest-cov>=6.0
httpx>=0.28
ruff>=0.8
mypy>=1.13
```

## 写在最后

FastAPI 的知识点其实不多，难的是把「类型 → 校验 → 文档 → 测试」这条线贯通。如果你能独立完成下面这件事，这份手册的内容就算真正掌握了：

> 用 FastAPI 写一个带用户认证、数据库、分页、统一错误格式、接口测试和 Docker 部署的小服务，并且能说清每个设计选择的理由。

从第 1 章读到这里，你已经有了全部素材。剩下的就是动手。
