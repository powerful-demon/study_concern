JSON 请求体是最常见的形式，但不是唯一形式。登录表单、头像上传、分页游标放在 Header 里、多租户 ID 放在 Cookie 里——这些都得会。

这一章覆盖 `Body`、`Form`、`File`、`Header`、`Cookie`，以及需要直接操作原始请求时的写法。

## 请求体：单个模型

```python title="app/api/v1/routers/items.py"
from fastapi import APIRouter
from pydantic import BaseModel

router = APIRouter(prefix="/items", tags=["items"])

class ItemIn(BaseModel):
    name: str
    price: float
    tags: list[str] = []

@router.post("")
async def create_item(item: ItemIn):
    return {"name": item.name, "price": item.price}
```

请求体是 JSON 对象时，FastAPI 会自动反序列化并校验。**客户端必须发 `Content-Type: application/json`**，否则可能拿不到 body。

## 请求体：多个参数

一个接口需要接收多个顶层字段时，直接把它们都声明成模型参数：

```python title="多个 body 参数"
class ItemIn(BaseModel):
    name: str

class UserIn(BaseModel):
    username: str

@router.put("/{item_id}")
async def update_item(item_id: int, item: ItemIn, user: UserIn):
    ...
```

FastAPI 会把它们合并成一个对象：

```json title="请求体"
{
  "item": { "name": "book" },
  "user": { "username": "ada" }
}
```

想让某个单值也进 body，用 `Body`：

```python title="单值 body"
from typing import Annotated
from fastapi import Body

@router.put("/{item_id}")
async def update_item(
    item_id: int,
    item: ItemIn,
    importance: Annotated[int, Body(ge=1, le=5)] = 1,
):
    ...
```

```json title="请求体"
{
  "item": { "name": "book" },
  "importance": 3
}
```

只想传一个裸值、外面不包一层键，用 `embed=False`：

```python title="裸值 body"
@router.post("/raw")
async def raw(q: Annotated[str, Body(embed=True)]):
    ...
```

`embed=True` 表示「为这个参数包一层同名字段」，请求体是 `{"q": "..."}`；默认对单个 `Body` 参数就是 `embed=False`，直接发 `"..."` 也可以，但实际项目里更推荐用对象，扩展性更好。

::: tip 什么时候用 Body
只有当请求体不是「一个完整资源」时才用 `Body` 包单值。多数情况下，把字段放进 Pydantic 模型更清晰，文档也更好看。
:::

## 路径、查询、请求体混用

三者可以同时出现，FastAPI 按名字和类型区分：

```python title="混用"
@router.put("/{item_id}")
async def update_item(
    item_id: Annotated[int, Path(ge=1)],
    q: Annotated[str | None, Query(max_length=50)] = None,
    item: ItemIn = ...,
):
    ...
```

规则很简单：路径模板里有 → 路径参数；是 Pydantic 模型 / dict / list → 请求体；其余标量 → 查询参数。

## 表单

HTML 表单、OAuth2 密码流、文件上传都走 `multipart/form-data` 或 `application/x-www-form-urlencoded`。用 `Form` 声明：

```python title="表单登录"
from typing import Annotated
from fastapi import Form

@router.post("/login")
async def login(
    username: Annotated[str, Form()],
    password: Annotated[str, Form(min_length=8)],
    remember: Annotated[bool, Form()] = False,
):
    return {"username": username, "remember": remember}
```

客户端要发：

```bash title="curl 提交表单"
curl -X POST http://127.0.0.1:8000/login \
  -d "username=ada" \
  -d "password=secret123" \
  -d "remember=true"
```

::: warn 必须安装 python-multipart
没装这个包时，声明 `Form` 或 `File` 会直接启动失败，报错信息会提示你安装。`fastapi[standard]` 已经包含它。
:::

新版本支持直接用 Pydantic 模型接收表单：

```python title="表单模型"
class LoginForm(BaseModel):
    username: str
    password: str

@router.post("/login")
async def login(form: Annotated[LoginForm, Form()]):
    return {"username": form.username}
```

这样校验规则可以复用 Pydantic 的那一套，比一个个写 `Form()` 干净。

## 文件上传

两种写法，差别很大：

```python title="bytes vs UploadFile"
from fastapi import File, UploadFile

# 1. 小文件：整个读进内存
@router.post("/avatar-bytes")
async def upload_bytes(file: Annotated[bytes, File()]):
    return {"size": len(file)}

# 2. 推荐：流式，带文件名和类型
@router.post("/avatar")
async def upload_avatar(file: Annotated[UploadFile, File()]):
    content = await file.read()
    return {
        "filename": file.filename,
        "content_type": file.content_type,
        "size": len(content),
    }
```

`UploadFile` 的优势：

- 底层是 `SpooledTemporaryFile`，小文件放内存、大文件自动落盘，不会撑爆内存；
- 有 `filename`、`content_type`、`size`（Starlette 新版本提供）；
- 支持 `await file.read()`、`await file.seek(0)`、`await file.close()`；
- 可以直接交给 `shutil.copyfileobj` 边读边写。

```python title="保存上传文件"
import shutil
from pathlib import Path

UPLOAD_DIR = Path("uploads")
UPLOAD_DIR.mkdir(exist_ok=True)

@router.post("/files")
async def upload_file(file: Annotated[UploadFile, File()]):
    suffix = Path(file.filename or "").suffix.lower()
    if suffix not in {".png", ".jpg", ".jpeg", ".webp"}:
        raise HTTPException(status_code=400, detail="只支持图片")

    target = UPLOAD_DIR / f"{uuid4().hex}{suffix}"
    with target.open("wb") as out:
        shutil.copyfileobj(file.file, out)
    await file.close()
    return {"path": str(target)}
```

上传多个文件：

```python title="多文件上传"
@router.post("/files/batch")
async def upload_many(files: Annotated[list[UploadFile], File()]):
    return [{"name": f.filename, "type": f.content_type} for f in files]
```

### 上传大小限制

FastAPI / Starlette 默认不会替你限制上传大小，攻击者可以传一个 10GB 的文件把磁盘写满。三个层面都要考虑：

1. **应用层**：读取时累计字节数，超限就中断；
2. **反向代理**：Nginx 的 `client_max_body_size`；
3. **对象存储**：大文件不要经过应用服务器，让前端直传 S3 / OSS。

```python title="限制单个文件大小"
MAX_SIZE = 5 * 1024 * 1024

@router.post("/files/limited")
async def upload_limited(file: Annotated[UploadFile, File()]):
    size = 0
    while chunk := await file.read(1024 * 1024):
        size += len(chunk)
        if size > MAX_SIZE:
            raise HTTPException(status_code=413, detail="文件超过 5MB")
    return {"size": size}
```

::: danger 不要相信 filename
客户端传的 `filename` 可以包含 `../` 或空字节，直接拼路径会造成目录穿越。永远用服务端生成的文件名（UUID 或哈希），只保留经过白名单校验的扩展名。
:::

## Header

Header 参数用 `Header` 声明。注意两点：**参数名里的下划线会自动转成连字符**，以及 Header 名不区分大小写。

```python title="读取 Header"
from typing import Annotated
from fastapi import Header

@router.get("/whoami")
async def whoami(
    user_agent: Annotated[str | None, Header()] = None,
    x_request_id: Annotated[str | None, Header()] = None,
    accept_language: Annotated[list[str] | None, Header()] = None,
):
    return {
        "ua": user_agent,
        "request_id": x_request_id,
        "langs": accept_language,
    }
```

- `user_agent` 对应 `User-Agent`；
- `x_request_id` 对应 `X-Request-ID`；
- 同名的多个 Header 会被收集成列表。

不想做下划线转换时：

```python title="禁用下划线转换"
@router.get("/trace")
async def trace(x_trace_id: Annotated[str | None, Header(convert_underscores=False)] = None):
    ...
```

这时参数名必须和 Header 名完全一致（这里是 `x_trace_id`，实际很少这么用）。

## Cookie

```python title="读取 Cookie"
from typing import Annotated
from fastapi import Cookie

@router.get("/me")
async def me(
    session_id: Annotated[str | None, Cookie()] = None,
    theme: Annotated[str, Cookie()] = "light",
):
    return {"session_id": session_id, "theme": theme}
```

Cookie 参数名同样支持 `alias`。注意 Cookie 是客户端可读可改的，**不要把它当成可信的身份凭证**，除非它经过签名（比如 JWT 或服务端 session）。

## 直接拿 Request 对象

有些信息不适合用声明式参数拿，比如客户端 IP、完整的 URL、原始 body：

```python title="Request 对象"
from fastapi import Request

@router.get("/info")
async def info(request: Request):
    return {
        "method": request.method,
        "url": str(request.url),
        "client": request.client.host if request.client else None,
        "headers": dict(request.headers),
        "cookies": request.cookies,
        "query": dict(request.query_params),
    }
```

### 原始请求体

```python title="读取原始 body"
@router.post("/webhook")
async def webhook(request: Request):
    raw = await request.body()          # bytes，只能读一次
    signature = request.headers.get("x-signature")
    # 用 raw 验签，不要用解析后的 JSON，字段顺序会变
    return {"bytes": len(raw)}
```

::: warn body 只能读一次
`await request.body()` 之后，请求体已经被消费。如果后面还有依赖或中间件想再读，会拿到空内容。需要多处使用时，提前把 `raw` 存到 `request.state` 里。
:::

### 流式读取

处理超大请求体或需要边收边处理时，用 `request.stream()`：

```python title="流式读取"
@router.post("/stream")
async def stream(request: Request):
    total = 0
    async for chunk in request.stream():
        total += len(chunk)
    return {"bytes": total}
```

## 内容类型不匹配会怎样

如果接口声明了 Pydantic 模型，客户端却发了表单，FastAPI 通常返回 422（缺少 body），而不是 415。这会让排查变得有点绕，建议在文档或前端约定里写清楚每个接口的 `Content-Type`。

需要严格校验时，可以在依赖里检查：

```python title="检查 Content-Type"
from fastapi import Header, HTTPException

async def require_json(content_type: Annotated[str | None, Header()] = None):
    if not content_type or "application/json" not in content_type:
        raise HTTPException(status_code=415, detail="只接受 application/json")
```

## 小结

- 单个模型直接作为参数就是请求体，多个模型会自动合并成对象；
- `Body(embed=True)` 用于单值；实际项目优先用模型；
- 表单用 `Form`，必须装 `python-multipart`，也支持 Pydantic 模型；
- 文件用 `UploadFile`，流式处理，服务端生成文件名，限制大小；
- Header 参数名自动下划线转连字符，大小写不敏感；
- Cookie 不可信，除非经过签名；
- `Request` 适合拿 IP、原始 body、完整 URL，但 body 只能读一次。

下一章讲响应：怎么把数据安全、稳定地送出去。
