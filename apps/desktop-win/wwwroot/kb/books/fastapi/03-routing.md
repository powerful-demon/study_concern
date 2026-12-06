路由是 API 的门面。路径怎么起名、参数怎么约束、模块怎么拆，决定了这个 API 三年后还能不能改。

这一章覆盖三件事：路径参数和查询参数的完整用法、`APIRouter` 的拆分方式、以及一组关于 URL 设计的实际建议。

## 一个路由由什么组成

```python title="app/api/v1/routers/items.py"
from fastapi import APIRouter

router = APIRouter(prefix="/items", tags=["items"])

@router.get("/{item_id}")
async def get_item(item_id: int):
    return {"item_id": item_id}
```

装饰器里有四个信息：HTTP 方法（`get`）、路径（`/{item_id}`）、响应文档（由返回值推断）、以及路由名称（默认取函数名 `get_item`）。

同一个函数可以注册多个路径：

```python title="一个函数多个路径"
@router.get("/list")
@router.get("/")
async def list_items():
    return []
```

也可以一个路径多个方法，但更推荐分开写，因为不同方法的输入输出通常不一样：

```python title="一个路径多个方法"
@router.api_route("/ping", methods=["GET", "HEAD"])
async def ping():
    return {"pong": True}
```

## 路径参数

写在花括号里的部分会作为参数传进函数。**类型注解决定转换和校验**：

```python title="路径参数的类型"
@router.get("/orders/{order_id}")
async def get_order(order_id: int):
    # /orders/42   → order_id = 42
    # /orders/abc  → 422，detail 里说明 order_id 不是整数
    return {"order_id": order_id}
```

支持的类型包括 `int`、`float`、`bool`、`str`、`UUID`、`datetime`、`date`、`Enum`，以及它们的 `Optional` 形式。转换失败会返回 422，不会进到函数体。

### 用 Path 加约束

`Path` 用来给路径参数加数值范围、长度、正则等限制，同时补充文档描述：

```python title="给路径参数加约束"
from typing import Annotated
from fastapi import Path

@router.get("/orders/{order_id}")
async def get_order(
    order_id: Annotated[int, Path(ge=1, le=999_999, description="订单编号")],
):
    return {"order_id": order_id}
```

`ge` / `gt` / `le` / `lt` 管数值，`min_length` / `max_length` / `pattern` 管字符串。约束不满足时同样是 422。

::: tip 老写法还能用，但新写法更好
`order_id: int = Path(ge=1)` 依然有效。官方现在推荐 `Annotated[int, Path(ge=1)]`，原因是默认值归默认值、元数据归元数据，函数签名更干净，也更方便做类型检查。本手册统一用 `Annotated`。
:::

### 路径顺序很重要

路由是按注册顺序匹配的。下面这种写法，`/users/me` 永远匹配不到：

```python title="错误顺序"
@router.get("/users/{user_id}")
async def get_user(user_id: int): ...

@router.get("/users/me")          # 永远不会命中
async def get_me(): ...
```

因为 `/users/me` 会先被 `/users/{user_id}` 匹配，然后 `"me"` 转 `int` 失败，返回 422。正确做法是把**固定路径放在动态路径前面**：

```python title="正确顺序"
@router.get("/users/me")
async def get_me(): ...

@router.get("/users/{user_id}")
async def get_user(user_id: int): ...
```

### 匹配剩余路径

文件服务、代理这类场景需要匹配带斜杠的完整路径，用 `:path` 转换器：

```python title="path 转换器"
@router.get("/files/{file_path:path}")
async def read_file(file_path: str):
    return {"path": file_path}

# GET /files/reports/2026/q4.pdf → file_path = "reports/2026/q4.pdf"
```

## 查询参数

函数签名里**没有出现在路径中**的普通参数，会被当成查询参数：

```python title="查询参数"
@router.get("/items")
async def list_items(
    skip: int = 0,
    limit: int = 20,
    q: str | None = None,
    in_stock: bool = False,
):
    return {"skip": skip, "limit": limit, "q": q, "in_stock": in_stock}
```

几个行为需要记住：

- 有默认值的参数是可选的，没有默认值就是必填（缺失返回 422）；
- `bool` 接受 `true` / `false` / `1` / `0` / `on` / `off` / `yes` / `no`，不区分大小写；
- `str | None = None` 是可选的字符串，不传就是 `None`；
- 传给 `int` 参数的值不是数字时返回 422，不会静默变成 0。

### 用 Query 加约束和元数据

```python title="查询参数约束"
from typing import Annotated
from fastapi import Query

@router.get("/items")
async def list_items(
    q: Annotated[str | None, Query(min_length=1, max_length=50, description="搜索词")] = None,
    limit: Annotated[int, Query(ge=1, le=100)] = 20,
    tags: Annotated[list[str] | None, Query(description="可以重复传多个")] = None,
):
    return {"q": q, "limit": limit, "tags": tags}

# GET /items?limit=10&tags=book&tags=sale
```

注意 `list[str]` 的查询参数：同一个键重复出现会被收集成列表，写成 `tags=book,sale` 不会自动拆分。

### 别名与隐藏参数

前端习惯用驼峰、或者参数名和 Python 关键字冲突时，用 `alias`：

```python title="别名"
@router.get("/items")
async def list_items(
    item_query: Annotated[str | None, Query(alias="item-query")] = None,
):
    return {"q": item_query}

# 文档里显示 item-query，函数里用 item_query
```

内部调试参数不想出现在文档里：

```python title="隐藏参数"
@router.get("/items")
async def list_items(
    debug: Annotated[bool, Query(include_in_schema=False)] = False,
):
    return {"debug": debug}
```

## 路径参数和查询参数混用

两者可以出现在同一个函数里，FastAPI 根据名字是否在路径模板里来区分：

```python title="混用"
@router.get("/users/{user_id}/orders")
async def list_user_orders(
    user_id: int,
    status: str | None = None,
    limit: int = 20,
):
    return {"user_id": user_id, "status": status, "limit": limit}
```

如果查询参数名和路径参数名重复，FastAPI 会报错（启动时就能发现），这其实是好事。

## 用 APIRouter 拆分

单文件里堆几十个路由，很快就会失控。`APIRouter` 是一个「子应用」，负责一组路由：

```python title="app/api/v1/routers/users.py"
from fastapi import APIRouter, Depends, HTTPException, status

from app.api.deps import get_current_user

router = APIRouter(
    prefix="/users",
    tags=["users"],
    dependencies=[Depends(get_current_user)],
    responses={404: {"description": "用户不存在"}},
)

@router.get("")
async def list_users():
    return []

@router.get("/{user_id}")
async def get_user(user_id: int):
    raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail="用户不存在")
```

四个参数各管一件事：

| 参数 | 作用 |
| --- | --- |
| `prefix` | 给这组路由统一加前缀，注意不要以 `/` 结尾 |
| `tags` | 文档分组 |
| `dependencies` | 这组路由共用的依赖，比如登录校验 |
| `responses` | 这组路由共用的响应文档 |

在 `main.py` 里组装：

```python title="app/main.py"
from fastapi import FastAPI

from app.api.v1.routers import items, users

app = FastAPI(title="Playground API")
app.include_router(users.router, prefix="/api/v1")
app.include_router(items.router, prefix="/api/v1")
```

`include_router` 还可以再加一层 `prefix`、`tags`、`dependencies`、`responses`，适合做版本级或模块级的统一配置：

```python title="按版本组装"
api_v1 = APIRouter(prefix="/api/v1", dependencies=[Depends(rate_limit)])
api_v1.include_router(users.router)
api_v1.include_router(items.router)
app.include_router(api_v1)
```

::: warn 斜杠的坑
`APIRouter(prefix="/users")` 配 `@router.get("")` 得到 `/users`；配 `@router.get("/")` 得到 `/users/`。两者在浏览器里看着差不多，但对客户端是不同 URL。团队里要统一：要么都带尾斜杠，要么都不带。FastAPI 默认会做 307 重定向，但 POST 请求遇到重定向容易丢 body，别依赖它。
:::

## 路由名称与 URL 反转

每个路由都有一个 `name`，默认是函数名。它在两个地方有用：OpenAPI 的 `operationId`，以及反向生成 URL。

```python title="命名与反转"
@router.get("/items/{item_id}", name="read_item")
async def get_item(item_id: int): ...

# 在请求处理函数里
from fastapi import Request

@app.get("/links")
async def links(request: Request):
    return {"item_url": str(request.url_for("read_item", item_id=42))}
```

反向生成的好处是路径改了只改一处，邮件模板、重定向、返回体里的链接都不会失效。

## 状态码与方法

默认成功状态码是 200。创建资源应该用 201：

```python title="自定义状态码"
from fastapi import status

@router.post("", status_code=status.HTTP_201_CREATED)
async def create_item(payload: dict):
    return payload
```

| 方法 | 语义 | 幂等 | 典型状态码 |
| --- | --- | --- | --- |
| GET | 读取 | 是 | 200 / 304 / 404 |
| POST | 创建或执行动作 | 否 | 201 / 202 / 400 |
| PUT | 整体替换 | 是 | 200 / 204 / 404 |
| PATCH | 局部更新 | 不一定 | 200 / 204 |
| DELETE | 删除 | 是 | 204 / 404 |

不要用 GET 做有副作用的操作，也不要让 DELETE 返回一大堆数据——204 就够了。

## URL 设计的几条实际建议

**用名词复数，不要用动词。** `/items`、`/orders` 比 `/getItems`、`/createOrder` 好，HTTP 方法已经表达了动作。

**嵌套最多两层。** `/users/{user_id}/orders` 可以，`/users/{uid}/orders/{oid}/items/{iid}/tags` 就过了，考虑把深层资源提成顶层路径。

**确实需要动作时，用子资源或动词后缀。** 比如 `POST /orders/{id}/cancel`、`POST /payments/{id}/refund`。这不是 REST 纯粹主义，而是可读性优先。

**列表接口统一分页参数。** `skip` / `limit` 或 `page` / `page_size`，全项目只选一套，别这个接口一套那个接口另一套。

**版本号放在路径最前面。** `/api/v1/...` 最直观，也最好做网关路由。

**给每个资源想清楚唯一标识。** 自增 ID 会暴露业务量，对外可以用 UUID 或短码，但对内查询仍然用主键。

::: tip 一个检查清单
设计完一组路由，问自己四个问题：路径能不能一眼看出资源？同一个资源的不同操作是否用了正确的方法？错误状态码是否区分了 400/401/403/404/409？分页、排序、过滤参数是否统一？四个都能答上来，这组 API 就不会太差。
:::

## 小结

- 路径参数用花括号声明，类型注解负责转换与校验，失败返回 422；
- 固定路径必须写在动态路径之前，否则永远匹配不到；
- 查询参数是「不在路径里的普通参数」，用 `Query` 加约束、别名、文档；
- `APIRouter` 用 `prefix` + `tags` + `dependencies` 管一组路由，`include_router` 负责组装；
- 路由 `name` 用于 `url_for` 反向生成，改路径时不会漏改链接；
- 创建用 201、删除用 204、GET 不要有副作用；
- URL 用名词复数、嵌套不超过两层、分页参数全项目统一。

下一章进入 Pydantic。路由解决「请求打到哪」，Pydantic 解决「请求里装的是什么」。
