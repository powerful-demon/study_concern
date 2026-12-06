FastAPI 的校验、序列化、文档三件事，背后都是 Pydantic。你可以不会写依赖注入，但不能不会写 Pydantic 模型——日常代码里一半的时间在和它打交道。

这一章按使用频率组织：先写模型，再加约束和校验，再处理嵌套、继承和序列化，最后看错误长什么样。全部基于 Pydantic v2。

## 一个模型长什么样

```python title="app/schemas/user.py"
from pydantic import BaseModel

class User(BaseModel):
    id: int
    name: str
    email: str
    is_active: bool = True
```

用起来：

```python title="创建与校验"
user = User(id=1, name="Ada", email="ada@example.com")
print(user.model_dump())
# {'id': 1, 'name': 'Ada', 'email': 'ada@example.com', 'is_active': True}

user = User(id="1", name="Ada", email="ada@example.com")
print(user.id)   # 1，字符串被转成了 int
```

Pydantic 的核心行为是**宽松输入、严格输出**：

- 能无损转换就转换（`"1"` → `1`，`"2026-01-01"` → `date`）；
- 转换不了就抛 `ValidationError`，不会悄悄放过；
- 校验通过后的对象，字段类型一定是注解声明的类型。

::: warn 转换不是万能的
`int` 会接受字符串 `"42"`，但 `"42abc"` 不行；`bool` 对 `"yes"` 的接受取决于版本，最稳妥的是传真正的 `true` / `false`。不要依赖「Pydantic 会帮我修」来设计接口。
:::

## 字段约束

基本约束用 `Field`：

```python title="Field 约束"
from datetime import datetime
from pydantic import BaseModel, Field

class Product(BaseModel):
    name: str = Field(min_length=1, max_length=120)
    description: str | None = Field(default=None, max_length=2000)
    price: float = Field(gt=0, le=1_000_000)
    stock: int = Field(default=0, ge=0)
    sku: str = Field(pattern=r"^[A-Z0-9]{6,12}$")
    created_at: datetime = Field(default_factory=datetime.utcnow)
```

常用参数：

| 参数 | 适用类型 | 说明 |
| --- | --- | --- |
| `min_length` / `max_length` | 字符串、列表 | 长度范围 |
| `pattern` | 字符串 | 正则，注意是「匹配」不是「全文匹配」 |
| `ge` / `gt` / `le` / `lt` | 数值 | 大小范围 |
| `multiple_of` | 数值 | 倍数约束 |
| `default` / `default_factory` | 任意 | 默认值，可变对象必须用工厂 |
| `alias` | 任意 | 外部字段名 |
| `description` / `title` / `examples` | 任意 | 只影响文档和 JSON Schema |
| `exclude` | 任意 | 序列化时排除 |

`Annotated` 写法把约束从默认值里拆出来，推荐：

```python title="Annotated + Field"
from typing import Annotated
from pydantic import BaseModel, Field

Name = Annotated[str, Field(min_length=1, max_length=50)]

class Tag(BaseModel):
    name: Name
```

这样同一个 `Name` 可以在多个模型里复用，约束只维护一份。

### 常用特殊类型

```python title="特殊类型"
from datetime import date, datetime
from decimal import Decimal
from typing import Literal
from uuid import UUID

from pydantic import BaseModel, EmailStr, HttpUrl

class Account(BaseModel):
    id: UUID
    email: EmailStr                 # 需要 email-validator
    homepage: HttpUrl | None = None # 需要 pydantic[email] 或手动装
    balance: Decimal                # 金额用 Decimal，不要用 float
    role: Literal["admin", "editor", "viewer"] = "viewer"
    birthday: date | None = None
    last_login: datetime | None = None
```

::: danger 金额不要用 float
`float` 是二进制浮点，`0.1 + 0.2 != 0.3`。金额、税率、积分一律用 `Decimal`，数据库对应 `NUMERIC` / `DECIMAL`，序列化成字符串传给前端。
:::

## 嵌套模型与列表

模型可以嵌套，也可以是列表：

```python title="嵌套"
class Address(BaseModel):
    province: str
    city: str
    detail: str

class OrderItem(BaseModel):
    sku: str
    quantity: int = Field(gt=0)

class Order(BaseModel):
    id: UUID
    address: Address
    items: list[OrderItem]
    note: str | None = None

order = Order(
    id="0b6b5f4e-0f0a-4b3e-9a2e-8f0f7c1d2a3b",
    address={"province": "浙江", "city": "杭州", "detail": "文三路 100 号"},
    items=[{"sku": "A-001", "quantity": 2}],
)
print(order.address.city)      # 杭州
print(order.items[0].quantity) # 2
```

字典会被自动转成对应模型，不需要手动 `Address(**data)`。嵌套错误也会带上具体路径，比如 `items.0.quantity`。

## 校验器

字段级校验用 `field_validator`：

```python title="field_validator"
from pydantic import BaseModel, field_validator

class Signup(BaseModel):
    username: str
    password: str
    password_confirm: str

    @field_validator("username")
    @classmethod
    def username_must_be_clean(cls, v: str) -> str:
        if not v.isalnum():
            raise ValueError("用户名只能包含字母和数字")
        return v.lower()

    @field_validator("password")
    @classmethod
    def password_strength(cls, v: str) -> str:
        if len(v) < 8:
            raise ValueError("密码至少 8 位")
        if v.isdigit():
            raise ValueError("密码不能全是数字")
        return v
```

模型级校验用 `model_validator`，适合处理字段之间的关系：

```python title="model_validator"
from typing import Self
from pydantic import BaseModel, model_validator

class Signup(BaseModel):
    password: str
    password_confirm: str

    @model_validator(mode="after")
    def passwords_match(self) -> Self:
        if self.password != self.password_confirm:
            raise ValueError("两次输入的密码不一致")
        return self
```

两种模式的差别：

- `mode="before"`：拿到的是原始输入（通常是 dict），可以做预处理；
- `mode="after"`：拿到的是已经校验过的模型实例，适合做跨字段一致性检查。

::: tip 校验器里抛什么
抛 `ValueError` 或 `AssertionError`，Pydantic 会包装成 `ValidationError`；在 FastAPI 里最终变成 422。不要在校验器里抛 `HTTPException`，那不是它的职责。
:::

## 计算字段

有些字段不入库、不由客户端传，但需要出现在响应里：

```python title="computed_field"
from pydantic import BaseModel, computed_field

class OrderItem(BaseModel):
    unit_price: Decimal
    quantity: int

    @computed_field
    @property
    def subtotal(self) -> Decimal:
        return self.unit_price * self.quantity
```

`subtotal` 会出现在 `model_dump()` 和 JSON Schema 里。它只读，传入会被忽略。

## 模型配置

Pydantic v2 用 `model_config` 取代了 v1 的内部 `Config` 类：

```python title="ConfigDict"
from pydantic import BaseModel, ConfigDict

class UserOut(BaseModel):
    model_config = ConfigDict(
        from_attributes=True,      # 允许从 ORM 对象/任意对象读取属性
        str_strip_whitespace=True, # 自动去掉字符串首尾空格
        extra="forbid",            # 多余字段直接报错
        frozen=True,               # 实例不可变
    )

    id: int
    name: str
```

几个高频配置：

| 配置 | 作用 | 什么时候用 |
| --- | --- | --- |
| `from_attributes=True` | 支持 `UserOut.model_validate(orm_obj)` | 响应模型映射 ORM 对象 |
| `extra="forbid"` | 出现未声明字段时报错 | 写操作，防止客户端夹带字段 |
| `extra="ignore"` | 忽略未声明字段 | 读外部数据，容忍字段增减 |
| `str_strip_whitespace=True` | 去首尾空格 | 表单类输入 |
| `populate_by_name=True` | 允许用字段名而不是别名赋值 | 同时支持两种字段名 |
| `frozen=True` | 不可变 | 配置、枚举类值对象 |

## 继承与三段式模型

真实项目里，同一个资源通常需要三个模型：创建、更新、输出。用继承可以少写很多重复：

```python title="Base / Create / Update / Out"
from datetime import datetime
from pydantic import BaseModel, ConfigDict, EmailStr, Field

class UserBase(BaseModel):
    email: EmailStr
    nickname: str = Field(min_length=1, max_length=30)

class UserCreate(UserBase):
    password: str = Field(min_length=8)

class UserUpdate(BaseModel):
    nickname: str | None = Field(default=None, min_length=1, max_length=30)
    avatar_url: str | None = None

class UserOut(UserBase):
    model_config = ConfigDict(from_attributes=True)

    id: int
    is_active: bool
    created_at: datetime
```

- `UserCreate` 只用于请求体，绝不包含 `id`、`is_active` 这类服务端字段；
- `UserUpdate` 全部可选，配合 `exclude_unset=True` 做局部更新；
- `UserOut` 只用于响应，永远不会把 `password_hash` 带出去。

::: key 输入模型和输出模型必须分开
这是 FastAPI 项目里最重要的一条纪律。用同一个模型同时接请求和发响应，早晚会把密码哈希、内部备注、软删除标记泄露给客户端。分成 `Create` / `Update` / `Out`，麻烦一次，安全很久。
:::

## 泛型模型

分页响应、统一响应格式这类结构，用泛型可以只写一次：

```python title="泛型分页"
from typing import Generic, TypeVar
from pydantic import BaseModel

T = TypeVar("T")

class Page(BaseModel, Generic[T]):
    items: list[T]
    total: int
    page: int
    page_size: int

class UserPage(Page[UserOut]):
    pass
```

```python title="在路由里使用"
@router.get("/users", response_model=Page[UserOut])
async def list_users(page: int = 1, page_size: int = 20):
    ...
```

FastAPI 能把 `Page[UserOut]` 正确渲染成 OpenAPI 里的嵌套结构。

## TypeAdapter：不建模型也能校验

有些场景只想校验一个列表或一个标量，不想为它专门建模型：

```python title="TypeAdapter"
from pydantic import TypeAdapter

Users = TypeAdapter(list[UserOut])
raw = [
    {
        "id": 1,
        "email": "a@b.com",
        "nickname": "a",
        "is_active": True,
        "created_at": "2026-01-01T00:00:00",
    }
]
users = Users.validate_python(raw)
```

`TypeAdapter` 也支持 `dump_python`、`json_schema`，在写通用工具函数时很有用。

## 序列化

```python title="model_dump 常用参数"
user = User(id=1, email="a@b.com", nickname="Ada")

user.model_dump()                          # dict
user.model_dump(mode="json")               # 值都转成 JSON 兼容类型
user.model_dump(exclude={"created_at"})    # 排除字段
user.model_dump(exclude_none=True)         # 去掉 None
user.model_dump(exclude_unset=True)        # 只保留显式传过的字段
user.model_dump_json(by_alias=True)        # 用别名输出
```

`exclude_unset=True` 是局部更新的关键：

```python title="PATCH 局部更新"
@router.patch("/users/{user_id}", response_model=UserOut)
async def update_user(user_id: int, payload: UserUpdate):
    data = payload.model_dump(exclude_unset=True)
    # data 里只有客户端真正传了的字段
    ...
```

## 校验错误长什么样

Pydantic 抛出的 `ValidationError` 有一组结构化信息：

```python title="捕获并查看错误"
from pydantic import ValidationError

try:
    User(id="abc", email="not-an-email", nickname="")
except ValidationError as exc:
    print(exc.errors())
```

每条错误包含：

```json title="单条错误结构"
{
  "type": "int_parsing",
  "loc": ["id"],
  "msg": "Input should be a valid integer, unable to parse string as an integer",
  "input": "abc"
}
```

FastAPI 把它包装成 422 响应：

```json title="422 响应体"
{
  "detail": [
    {
      "type": "int_parsing",
      "loc": ["body", "id"],
      "msg": "Input should be a valid integer, unable to parse string as an integer",
      "input": "abc"
    }
  ]
}
```

`loc` 的第一段告诉你错误位置：`body`、`query`、`path`、`header`、`cookie`。前端可以据此把错误定位到具体表单项。

::: tip 自定义错误消息
`msg` 默认是英文。要改成中文，可以在 `Field` 里传 `description`（只影响文档），或者写全局的 `RequestValidationError` 处理器统一翻译。具体做法在第 6 章。
:::

## JSON Schema 与文档

每个模型都能导出 JSON Schema，FastAPI 就是靠它生成 OpenAPI 文档的：

```python title="导出 Schema"
import json
print(json.dumps(UserOut.model_json_schema(), ensure_ascii=False, indent=2))
```

```json title="输出片段"
{
  "properties": {
    "email": { "format": "email", "title": "Email", "type": "string" },
    "nickname": { "maxLength": 30, "minLength": 1, "title": "Nickname", "type": "string" }
  },
  "required": ["email", "nickname", "id", "is_active", "created_at"],
  "title": "UserOut",
  "type": "object"
}
```

想给前端更友好的示例，用 `json_schema_extra`：

```python title="添加示例"
class UserCreate(UserBase):
    password: str = Field(
        min_length=8,
        json_schema_extra={"examples": ["Str0ngPass!"]},
    )
```

## 性能与几个坑

Pydantic v2 的核心用 Rust 重写，常规模型的校验比 v1 快 5–10 倍。但下面这些写法会拖慢它：

- 在模型里放 `Any`，等于放弃校验，后面还得手动判断；
- 校验器里做数据库查询或 HTTP 调用——校验应该是纯函数；
- 同一个大模型反复 `model_validate` 同一份数据；
- 用 `dict` 当请求体，然后在函数里手动 `Model(**body)`，白白多做一次解析。

几个高频错误：

| 现象 | 原因 | 解决 |
| --- | --- | --- |
| `Field required` | 字段没有默认值且请求里没传 | 给默认值，或确认客户端确实该传 |
| `Extra inputs are not permitted` | 模型配了 `extra="forbid"`，客户端多传了字段 | 去掉多余字段，或改配置 |
| `Input should be a valid dictionary` | 传了 JSON 字符串而不是对象 | 让客户端发对象，或自己先 `json.loads` |
| `from_attributes` 报错 | 用 `model_validate` 传 ORM 对象但没开配置 | `ConfigDict(from_attributes=True)` |
| 修改默认列表导致串数据 | 用了可变默认值 | 改用 `default_factory=list` |

## 小结

- Pydantic 模型同时是校验规则、序列化格式和文档 schema；
- 用 `Field` / `Annotated` 加约束，用 `field_validator` 做字段校验，`model_validator` 做跨字段校验；
- 嵌套模型会被自动转换，错误路径精确到字段；
- `ConfigDict(from_attributes=True)` 是 ORM 对象转响应的开关；
- 输入、更新、输出模型必须分开，避免泄露内部字段；
- 泛型模型适合分页和统一响应，`TypeAdapter` 适合零散结构；
- `exclude_unset=True` 是 PATCH 局部更新的正确姿势。

下一章处理请求体之外的东西：表单、文件、Header 和 Cookie。
