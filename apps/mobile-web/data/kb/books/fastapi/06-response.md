请求进来靠校验，响应出去靠契约。`response_model` 决定了「哪些字段能被客户端看到」，异常处理器决定了「出错时客户端看到什么」。这两件事没设计好，前端就得靠猜。

## 返回值与 response_model

最简单的写法是直接返回字典或模型，FastAPI 会序列化：

```python title="直接返回"
@router.get("/users/{user_id}")
async def get_user(user_id: int) -> UserOut:
    return user
```

把返回类型注解写成 `UserOut`，等价于 `response_model=UserOut`。但显式写 `response_model` 更灵活，能加 `response_model_exclude_none` 之类的参数：

```python title="显式 response_model"
@router.get("/users/{user_id}", response_model=UserOut)
async def get_user(user_id: int):
    return user
```

`response_model` 做了四件事：

1. **过滤字段**：模型里没声明的字段不会出现在响应里，哪怕函数返回的对象有；
2. **类型转换**：返回值按模型重新校验和序列化；
3. **生成文档**：OpenAPI 里的响应结构来自它；
4. **保护内部数据**：`password_hash`、`internal_note` 这类字段只要不在模型里，就永远不会泄露。

::: danger 这是最容易被忽视的安全边界
直接用 ORM 对象或 `dict` 返回，会把所有字段都吐出去。显式声明 `response_model`，并让它只包含对外字段，是最省事的安全习惯。
:::

## 排除字段

```python title="排除控制"
@router.get(
    "/users/{user_id}",
    response_model=UserOut,
    response_model_exclude_none=True,
    response_model_exclude_unset=True,
    response_model_exclude={"created_at"},
)
async def get_user(user_id: int):
    ...
```

- `exclude_none`：值为 `None` 的字段不输出，响应更干净，但前端要处理「字段可能不存在」；
- `exclude_unset`：只输出显式赋值过的字段；
- `exclude` / `include`：按字段名精确控制。

这三个参数会影响 OpenAPI 文档（字段标记为非必填），团队里要统一用哪几个。

## 状态码

```python title="设置状态码"
from fastapi import status

@router.post("", status_code=status.HTTP_201_CREATED, response_model=UserOut)
async def create_user(payload: UserCreate):
    ...
```

常用状态码：

| 场景 | 状态码 |
| --- | --- |
| 查询成功 | 200 |
| 创建成功 | 201 |
| 已接受、异步处理 | 202 |
| 删除成功、无返回体 | 204 |
| 参数校验失败 | 422 |
| 未登录 | 401 |
| 已登录但无权限 | 403 |
| 资源不存在 | 404 |
| 冲突（重复创建） | 409 |
| 请求体过大 | 413 |
| 服务端错误 | 500 |

删除接口返回 204 时，函数应该返回 `None`，并且不能有响应体：

```python title="204 No Content"
@router.delete("/{user_id}", status_code=status.HTTP_204_NO_CONTENT)
async def delete_user(user_id: int) -> None:
    ...
```

::: warn 204 不要带 body
HTTP 规范不允许 204 响应带实体内容。如果你返回了字典，一些客户端会直接报错。要返回被删除的资源信息，用 200。
:::

## Response 家族

需要精确控制响应时，直接构造 `Response` 对象：

```python title="常用 Response 类"
from fastapi.responses import (
    FileResponse,
    HTMLResponse,
    JSONResponse,
    PlainTextResponse,
    RedirectResponse,
    StreamingResponse,
)

@router.get("/json")
async def json_resp():
    return JSONResponse(
        content={"ok": True},
        status_code=200,
        headers={"X-Request-Id": "abc"},
    )

@router.get("/text")
async def text_resp():
    return PlainTextResponse("ok")

@router.get("/page")
async def page():
    return HTMLResponse("<h1>Hello</h1>")

@router.get("/old")
async def old():
    return RedirectResponse("/new", status_code=307)

@router.get("/download")
async def download():
    return FileResponse("reports/q4.pdf", filename="2026-Q4.pdf")
```

`JSONResponse` 默认用标准库 `json`，遇到 `datetime`、`Decimal` 会报错。要么先 `jsonable_encoder`，要么用 `ORJSONResponse`：

```python title="ORJSONResponse"
from fastapi.responses import ORJSONResponse

@router.get("/fast", response_class=ORJSONResponse)
async def fast():
    return {"items": list(range(10000))}
```

`ORJSONResponse` 需要 `pip install orjson`，速度快，原生支持 `datetime`、`UUID`、`Decimal`。

## 自定义响应头与 Cookie

```python title="设置 Header 和 Cookie"
from fastapi import Response

@router.post("/login")
async def login(response: Response):
    response.set_cookie(
        "session_id",
        "abc123",
        httponly=True,
        secure=True,
        samesite="lax",
        max_age=3600,
    )
    response.headers["X-Token-Expires"] = "3600"
    return {"ok": True}
```

注入的 `Response` 对象会在返回时被合并进最终响应。注意 `httponly=True` 防止 XSS 读取，`secure=True` 只在 HTTPS 下发送，`samesite` 防 CSRF。

## HTTPException

业务里最常见的错误返回方式：

```python title="抛出 HTTPException"
from fastapi import HTTPException, status

@router.get("/users/{user_id}")
async def get_user(user_id: int):
    user = await repo.get(user_id)
    if user is None:
        raise HTTPException(
            status_code=status.HTTP_404_NOT_FOUND,
            detail="用户不存在",
            headers={"X-Error-Code": "USER_NOT_FOUND"},
        )
    return user
```

响应体是：

```json title="404 响应"
{ "detail": "用户不存在" }
```

`detail` 可以是字符串、字典、列表，FastAPI 会原样序列化。不要在里面放堆栈或 SQL，那是给攻击者的情报。

## 自定义异常与全局处理器

项目大了以后，业务代码不应该到处 `raise HTTPException`。更清晰的做法是定义自己的异常层级：

```python title="app/core/exceptions.py"
class AppError(Exception):
    status_code = 500
    code = "INTERNAL_ERROR"
    message = "服务器内部错误"

    def __init__(self, message: str | None = None, *, details=None):
        self.message = message or self.message
        self.details = details

class NotFoundError(AppError):
    status_code = 404
    code = "NOT_FOUND"
    message = "资源不存在"

class ConflictError(AppError):
    status_code = 409
    code = "CONFLICT"
    message = "资源冲突"

class PermissionDeniedError(AppError):
    status_code = 403
    code = "FORBIDDEN"
    message = "没有权限执行该操作"
```

注册处理器：

```python title="app/main.py"
from fastapi import Request
from fastapi.responses import JSONResponse

@app.exception_handler(AppError)
async def app_error_handler(request: Request, exc: AppError):
    return JSONResponse(
        status_code=exc.status_code,
        content={
            "code": exc.code,
            "message": exc.message,
            "details": exc.details,
            "request_id": getattr(request.state, "request_id", None),
        },
    )
```

业务代码变成：

```python title="业务代码"
user = await repo.get(user_id)
if user is None:
    raise NotFoundError(f"用户 {user_id} 不存在")
```

好处是：错误码集中管理、响应格式统一、可以顺手带上 `request_id` 方便排查。

## 定制 422 校验错误

FastAPI 默认的 422 结构对前端不算友好（`detail` 是数组，`msg` 是英文）。可以整体替换：

```python title="统一校验错误"
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse

@app.exception_handler(RequestValidationError)
async def validation_handler(request: Request, exc: RequestValidationError):
    errors = []
    for err in exc.errors():
        errors.append({
            "field": ".".join(str(p) for p in err["loc"] if p != "body"),
            "message": err["msg"],
            "type": err["type"],
        })
    return JSONResponse(
        status_code=422,
        content={
            "code": "VALIDATION_ERROR",
            "message": "请求参数校验失败",
            "details": errors,
        },
    )
```

::: tip 错误格式要一次定好
`code` / `message` / `details` 这三个字段，前后端约定好就不要再改。前端可以据此写统一的错误提示组件，不用每个接口单独处理。字段名用 `field`、`message` 比原生的 `loc`、`msg` 更好读。
:::

## 统一成功响应格式

很多团队喜欢把成功响应也包一层：

```json title="包一层的响应"
{
  "code": "OK",
  "data": { "id": 1, "name": "Ada" },
  "request_id": "abc"
}
```

有两种实现方式。第一种是每个接口手动包，缺点是重复、容易漏。第二种是泛型响应模型：

```python title="泛型响应"
from typing import Generic, TypeVar
from pydantic import BaseModel

T = TypeVar("T")

class ApiResponse(BaseModel, Generic[T]):
    code: str = "OK"
    data: T
    request_id: str | None = None

@router.get("/users/{user_id}", response_model=ApiResponse[UserOut])
async def get_user(user_id: int):
    user = await repo.get(user_id)
    return ApiResponse(data=user)
```

要不要包这一层，取决于团队习惯。包了的好处是错误和成功结构对称；坏处是和 HTTP 语义重复（HTTP 已经有状态码），而且前端要多剥一层。**新项目建议不包，直接用 HTTP 状态码 + 资源本身**；老项目或对接方有要求时再包。

## 分页响应

分页是响应设计里最容易各写各的。推荐统一成 offset 分页：

```python title="分页模型"
class PageMeta(BaseModel):
    total: int
    page: int
    page_size: int
    pages: int

class UserPage(BaseModel):
    items: list[UserOut]
    meta: PageMeta
```

```python title="分页参数依赖"
from typing import Annotated
from fastapi import Query

class Pagination(BaseModel):
    page: int = 1
    page_size: int = 20

async def pagination(
    page: Annotated[int, Query(ge=1)] = 1,
    page_size: Annotated[int, Query(ge=1, le=100)] = 20,
) -> Pagination:
    return Pagination(page=page, page_size=page_size)

@router.get("/users", response_model=UserPage)
async def list_users(p: Annotated[Pagination, Depends(pagination)]):
    ...
```

数据量大、翻页深时，`OFFSET 100000` 会越来越慢，这时改用游标分页（cursor），返回 `next_cursor` 而不是页码。第 13 章会给完整的取舍。

## 流式与大文件响应

```python title="流式响应"
from collections.abc import AsyncIterator
from fastapi.responses import StreamingResponse

async def generate():
    for i in range(10):
        yield f"chunk {i}\n".encode()

@router.get("/stream")
async def stream():
    return StreamingResponse(generate(), media_type="text/plain")
```

```python title="下载文件"
from fastapi.responses import FileResponse

@router.get("/report/{name}")
async def download_report(name: str):
    path = REPORTS_DIR / name
    if not path.is_file():
        raise NotFoundError("报表不存在")
    return FileResponse(
        path,
        media_type="application/octet-stream",
        filename=name,
    )
```

`FileResponse` 会自动处理 `Content-Length`、`Last-Modified` 和 Range 请求（断点续传）。大文件不要先 `read()` 到内存再返回。

## 小结

- `response_model` 是输出的安全边界，只暴露声明过的字段；
- 输入模型和输出模型分开，`password_hash` 永远不要出现在响应模型里；
- 201 用于创建、204 用于删除且不能带 body；
- 需要精确控制时用 `JSONResponse` / `FileResponse` / `StreamingResponse`；
- 业务异常自建层级，用全局 handler 统一 `code` / `message` / `details`；
- 422 的默认结构可以整体替换成前端友好的格式；
- 分页参数和响应结构一次定好，全项目复用。

到这里，「一个请求怎么进来、怎么出去」已经闭环了。下一章讲依赖注入——它决定了这些代码怎么组织、怎么复用、怎么测试。
