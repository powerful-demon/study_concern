「加个登录」是每个后端都绕不开的需求，也是最容易写出漏洞的地方。这一章从密码存储讲到 JWT、权限校验，最后列一遍常见的安全错误。

先分清两个概念：

- **认证（Authentication）**：你是谁。登录、校验 token 属于这一类；
- **授权（Authorization）**：你能做什么。角色、权限、scope 属于这一类。

FastAPI 官方推荐的方案是 **OAuth2 密码流 + JWT**，它同时兼顾了标准、简单和前后端分离。

## 密码不能明文存

任何情况下都不要存明文密码，也不要用 MD5 / SHA1 直接哈希。正确做法是用专门的密码哈希算法（bcrypt、argon2、scrypt），它们自带盐值且计算慢，能抵抗彩虹表和暴力破解。

FastAPI 文档现在推荐 `pwdlib`，它比 `passlib` 维护得更活跃：

```bash title="安装"
pip install "pwdlib[argon2]"
```

```python title="app/core/security.py"
from pwdlib import PasswordHash

password_hash = PasswordHash.recommended()

def hash_password(plain: str) -> str:
    return password_hash.hash(plain)

def verify_password(plain: str, hashed: str) -> bool:
    return password_hash.verify(plain, hashed)
```

`PasswordHash.recommended()` 当前默认用 Argon2。已有系统用 bcrypt 的话，`passlib` 也仍然能用，但新项目别再引入它。

::: danger 密码永远不进日志
登录失败时不要打印「用户 ada 密码是 xxx」。结构化日志里对 `password`、`token`、`authorization` 这类字段做脱敏，这是最低要求。
:::

## OAuth2 密码流

OAuth2 密码流（Resource Owner Password Credentials）的流程是：

1. 客户端把用户名密码 `POST` 到 `/token`，用表单格式；
2. 服务端校验，签发 access token；
3. 客户端之后每个请求带 `Authorization: Bearer <token>`；
4. 服务端解析 token，得到用户身份。

FastAPI 提供了 `OAuth2PasswordBearer` 来处理第 3 步：

```python title="app/api/deps.py"
from typing import Annotated
from fastapi import Depends
from fastapi.security import OAuth2PasswordBearer

oauth2_scheme = OAuth2PasswordBearer(tokenUrl="/api/v1/auth/token")

TokenDep = Annotated[str, Depends(oauth2_scheme)]
```

`tokenUrl` 是相对路径，Swagger UI 的「Authorize」按钮会用它去换 token。配好之后，`/docs` 右上角会出现授权入口。

### 登录接口

```python title="app/api/v1/routers/auth.py"
from typing import Annotated
from fastapi import APIRouter, Depends, HTTPException, status
from fastapi.security import OAuth2PasswordRequestForm

router = APIRouter(prefix="/auth", tags=["auth"])

@router.post("/token")
async def login(
    form: Annotated[OAuth2PasswordRequestForm, Depends()],
    db: Annotated[AsyncSession, Depends(get_db)],
):
    user = await db.scalar(select(User).where(User.email == form.username))
    if user is None or not verify_password(form.password, user.password_hash):
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="用户名或密码错误",
            headers={"WWW-Authenticate": "Bearer"},
        )
    if not user.is_active:
        raise HTTPException(status_code=403, detail="账号已禁用")

    token = create_access_token(subject=str(user.id))
    return {"access_token": token, "token_type": "bearer"}
```

`OAuth2PasswordRequestForm` 会自动解析表单里的 `username`、`password`、`scope`、`grant_type` 等字段，并且要求 `Content-Type: application/x-www-form-urlencoded`。这也是为什么登录接口不能用 JSON——除非你自己写一个。

::: note 为什么登录用表单
OAuth2 规范规定 token 端点使用表单编码。Swagger UI 的授权按钮也按这个规范发请求。如果你的前端坚持用 JSON，可以额外提供一个 `/auth/login-json` 接口，内部复用同一个校验函数。
:::

## JWT

JWT 是一个「签名过的 JSON」，分三段：header、payload、signature。**payload 只做了 Base64 编码，没有加密**，任何人都能解出来看，所以不要往里放密码、手机号之类的敏感信息。

用 `PyJWT`（`pip install pyjwt`）：

```python title="app/core/security.py"
from datetime import datetime, timedelta, timezone

import jwt

from app.core.config import get_settings

settings = get_settings()

ALGORITHM = "HS256"

def create_access_token(subject: str, minutes: int | None = None) -> str:
    expire = datetime.now(timezone.utc) + timedelta(
        minutes=minutes or settings.access_token_expire_minutes
    )
    payload = {
        "sub": subject,
        "exp": expire,
        "iat": datetime.now(timezone.utc),
        "type": "access",
    }
    return jwt.encode(payload, settings.secret_key, algorithm=ALGORITHM)

def decode_token(token: str) -> dict:
    return jwt.decode(token, settings.secret_key, algorithms=[ALGORITHM])
```

三个字段是标准含义：

| 字段 | 含义 |
| --- | --- |
| `sub` | subject，通常放用户 ID |
| `exp` | 过期时间，PyJWT 会自动校验 |
| `iat` | 签发时间 |

建议再加一个 `type`，区分 access token 和 refresh token，防止拿刷新令牌直接访问业务接口。

::: warn 密钥管理
`secret_key` 必须从环境变量读，长度至少 32 字节，且每个环境不同。HS256 是对称加密，密钥泄露等于任何人都能伪造 token。更严格的做法是用 RS256 / ES256 非对称密钥，公钥发给验证方。
:::

## 获取当前用户

把 token 解析和用户查询封装成一个依赖：

```python title="app/api/deps.py"
from typing import Annotated

import jwt
from fastapi import Depends, HTTPException, status

from app.core.security import decode_token

async def get_current_user(
    token: TokenDep,
    db: Annotated[AsyncSession, Depends(get_db)],
) -> User:
    credentials_error = HTTPException(
        status_code=status.HTTP_401_UNAUTHORIZED,
        detail="无效的身份凭证",
        headers={"WWW-Authenticate": "Bearer"},
    )
    try:
        payload = decode_token(token)
    except jwt.ExpiredSignatureError:
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="登录已过期",
            headers={"WWW-Authenticate": "Bearer"},
        ) from None
    except jwt.InvalidTokenError:
        raise credentials_error from None

    if payload.get("type") != "access":
        raise credentials_error

    user = await db.get(User, int(payload["sub"]))
    if user is None:
        raise credentials_error
    return user

CurrentUser = Annotated[User, Depends(get_current_user)]
```

路由里：

```python title="受保护的接口"
@router.get("/me", response_model=UserOut)
async def read_me(user: CurrentUser):
    return user
```

未登录时返回 401，并带上 `WWW-Authenticate: Bearer`，这是 HTTP 规范要求的。

## 权限与角色

最简单的做法是加一个角色检查依赖：

```python title="角色检查"
def require_roles(*roles: str):
    async def checker(user: CurrentUser) -> User:
        if user.role not in roles:
            raise HTTPException(status_code=403, detail="权限不足")
        return user
    return checker

@router.delete("/users/{user_id}")
async def delete_user(user_id: int, admin: Annotated[User, Depends(require_roles("admin"))]):
    ...
```

更细粒度的做法是用 OAuth2 的 scope。scope 是一组字符串，表示「这个 token 被授权了哪些能力」：

```python title="定义 scope"
oauth2_scheme = OAuth2PasswordBearer(
    tokenUrl="/api/v1/auth/token",
    scopes={
        "items:read": "读取条目",
        "items:write": "创建和修改条目",
        "admin": "管理权限",
    },
)
```

```python title="在路由上要求 scope"
from fastapi import Security
from fastapi.security import SecurityScopes

async def get_current_user(
    security_scopes: SecurityScopes,
    token: TokenDep,
    db: Annotated[AsyncSession, Depends(get_db)],
) -> User:
    payload = decode_token(token)
    token_scopes = set(payload.get("scopes", []))
    for scope in security_scopes.scopes:
        if scope not in token_scopes:
            raise HTTPException(
                status_code=403,
                detail=f"缺少权限：{scope}",
                headers={"WWW-Authenticate": f'Bearer scope="{security_scopes.scope_str}"'},
            )
    ...

@router.post("/items", dependencies=[Security(get_current_user, scopes=["items:write"])])
async def create_item(...): ...
```

`Security` 是 `Depends` 的变体，多了 `scopes` 参数，并且能把要求的 scope 传给 `SecurityScopes`。签发 token 时把用户拥有的 scope 写进 payload。

## API Key

对内服务、第三方集成常用固定 API Key，比 JWT 简单：

```python title="API Key"
from fastapi.security import APIKeyHeader

api_key_header = APIKeyHeader(name="X-API-Key", auto_error=False)

async def verify_api_key(key: Annotated[str | None, Depends(api_key_header)]):
    if key is None:
        raise HTTPException(status_code=401, detail="缺少 API Key")
    if not secrets.compare_digest(key, settings.api_key):
        raise HTTPException(status_code=401, detail="API Key 无效")
```

`secrets.compare_digest` 做的是常数时间比较，避免通过响应时间猜出密钥。

API Key 适合服务间调用，不适合直接放在浏览器里——它无法精细过期，泄露后只能整体轮换。

## 刷新令牌

access token 有效期建议 15–30 分钟，refresh token 7–30 天。刷新流程：

```text title="刷新流程"
登录 → 返回 access_token + refresh_token
access 过期 → 用 refresh_token 调 /auth/refresh
refresh 有效 → 返回新的 access_token（可选轮换 refresh）
refresh 过期或已撤销 → 要求重新登录
```

refresh token 应该存服务端（数据库或 Redis），支持撤销。JWT 本身无状态，签发后无法单独作废，这是它的固有代价。

## 常见安全漏洞

| 漏洞 | 表现 | 防护 |
| --- | --- | --- |
| 密钥硬编码 | `SECRET_KEY = "secret"` 提交进仓库 | 环境变量 + 密钥管理服务 |
| 算法混淆 | 接受 `alg: none` 或 HS/RS 混用 | `jwt.decode(..., algorithms=["HS256"])` 固定算法 |
| token 永不过期 | `exp` 设成一年 | access 15–30 分钟，配合 refresh |
| 越权访问 | 只校验登录，不校验资源归属 | 每个资源都查 `owner_id == current_user.id` |
| 用户名枚举 | 用户不存在和密码错误返回不同提示 | 统一返回「用户名或密码错误」 |
| 时序攻击 | 用 `==` 比较密钥 | `secrets.compare_digest` |
| 日志泄露 | 把 Authorization 头打进日志 | 日志脱敏 |
| CORS 过宽 | `allow_origins=["*"]` 且允许凭证 | 白名单 + 明确 origin |
| 明文传输 | HTTP 上发 token | 全站 HTTPS，Cookie 加 `Secure` |

::: danger 越权是最高频的漏洞
「用户 A 能通过改 URL 里的 ID 看到用户 B 的订单」——这类问题比 JWT 配置错误常见得多。每个涉及资源的接口，都要显式检查 `resource.user_id == current_user.id`，或者用租户 ID 做查询条件。
:::

## 前端把 token 放哪

- **内存 / 闭包**：最安全，刷新页面丢失，需要配合 refresh token；
- **`localStorage`**：简单，但 XSS 能直接读走；
- **`HttpOnly` Cookie**：XSS 读不到，但要处理 CSRF（`SameSite=Lax` + CSRF token）。

没有完美方案。前后端分离的 SPA 常用「access token 放内存 + refresh token 放 HttpOnly Cookie」的组合。

## 小结

- 密码用 Argon2 / bcrypt 哈希，`pwdlib` 是当前推荐库；
- OAuth2 密码流：表单登录换 token，之后带 `Authorization: Bearer`；
- JWT 的 payload 是明文，只放 `sub`、`exp`、`scope` 这类非敏感信息；
- `get_current_user` 依赖统一处理 token 解析、过期、用户查询；
- 角色用依赖检查，细粒度权限用 OAuth2 scope；
- API Key 适合服务间调用，比较时用 `secrets.compare_digest`；
- 越权、密钥硬编码、token 不过期是最常见的三个坑。

到这里，单个请求的处理链路已经完整：路由 → 参数 → 校验 → 依赖 → 业务 → 响应。接下来进入数据层。
