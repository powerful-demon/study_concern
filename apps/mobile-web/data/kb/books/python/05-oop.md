## 类与实例：三个容易混淆的概念

`class` 语句执行时创建一个类对象，类自己也是一个对象，属于 `type` 的实例。实例由 `__new__` 分配、由 `__init__` 初始化。绝大多数时候只写 `__init__`；需要控制不可变类型子类（如 `tuple` 子类）或单例时，才实现 `__new__`。

`self` 没有魔法，它就是普通的第一参数，名字可以随便改，但没人这么干。实例方法在类字典里是**普通函数**，通过实例访问时才被绑定成方法对象（bound method），这一步正是 descriptor 协议在起作用。

方法分三类：实例方法接收 `self`，类方法 `@classmethod` 接收 `cls`，静态方法 `@staticmethod` 什么都不接收。`__slots__` 声明后实例不再有 `__dict__`，每个属性的存储开销从字典降为定长槽位，内存显著降低，代价是不能动态加属性、不能和带 `__dict__` 的父类混用。

```python title="basics_class.py"
class Point:
    __slots__ = ("x", "y")
    dims = 2                     # 类属性，所有实例共享

    def __init__(self, x: float, y: float) -> None:
        self.x = x
        self.y = y

    def __repr__(self) -> str:
        return f"Point({self.x!r}, {self.y!r})"

p = Point(1.0, 2.0)
print(p, p.dims)
print(type(p) is Point, isinstance(p, Point))
print(p.__slots__)

try:
    p.z = 3                      # 没有 __dict__，也不会走 slots
except AttributeError as exc:
    print("AttributeError:", exc)
```

坑在这里：`__slots__` 只限制实例属性，类属性仍然可以任意添加；如果子类不声明 `__slots__`，子类实例又会有 `__dict__`，父类的省内存效果只对父类实例生效。

## 属性机制：property 与描述符

`@property` 让方法在访问时求值，`@x.setter` 让赋值走校验逻辑。属性访问是 Python 里最常被低估的机制：方法、属性、类方法在类字典里都只是「实现了 `__get__` 的对象」，这就是 descriptor（描述符）协议。

描述符规则：类属性中定义了 `__get__`/`__set__`/`__delete__` 的对象，在实例属性访问时优先介入。只实现 `__get__` 的称非数据描述符（non-data descriptor），函数就是这种；同时实现 `__set__` 的称数据描述符，优先级高于实例字典。下面用描述符实现「只允许正数」的字段校验。

```python title="descriptor.py"
from typing import Any

class Positive:
    def __set_name__(self, owner: type, name: str) -> None:
        self.name = name

    def __get__(self, obj: Any, objtype: type | None = None) -> Any:
        if obj is None:
            return self
        return obj.__dict__[self.name]

    def __set__(self, obj: Any, value: float) -> None:
        if value <= 0:
            raise ValueError(f"{self.name} must be positive")
        obj.__dict__[self.name] = value

    def __delete__(self, obj: Any) -> None:
        del obj.__dict__[self.name]

class Order:
    price = Positive()
    quantity = Positive()

    def __init__(self, price: float, quantity: int) -> None:
        self.price = price
        self.quantity = quantity

o = Order(9.9, 3)
print(o.price, o.quantity)
try:
    o.price = -1
except ValueError as exc:
    print("ValueError:", exc)
```

`__getattr__` 与 `__getattribute__` 的区别是面试高频：`__getattribute__` 对**每一次**属性访问都被调用，默认实现会查实例字典、数据描述符、类字典；`__getattr__` 只在前者抛出 `AttributeError` 之后作为兜底被调用。日常扩展用 `__getattr__`，改 `__getattribute__` 极易造成无限递归。

```python title="getattr_hook.py"
class Config:
    def __init__(self, **values: object) -> None:
        self._data = values

    def __getattr__(self, name: str) -> object:
        try:
            return self._data[name]
        except KeyError:
            raise AttributeError(name) from None

cfg = Config(host="localhost", port=8000)
print(cfg.host, cfg.port)
print(getattr(cfg, "debug", False))
```

注意 `__getattr__` 里必须抛 `AttributeError`，不能抛 `KeyError`，否则 `hasattr` 与 `getattr(..., default)` 都会失效。

## 魔术方法：让对象说 Python

魔术方法（magic method，也称 dunder method，双下划线方法）让自定义类接入语言内建语义。下面是最常用的一批。`__repr__` 面向开发者，应尽量返回可重建对象的表达式；`__str__` 面向用户，缺省时回退到 `__repr__`。

定义了 `__eq__` 而不定义 `__hash__`，类会变成不可哈希（`__hash__` 被设为 `None`）；因为值相等但哈希不同的对象会破坏字典和集合。可变对象应当不可哈希，这正是 `list` 与 `tuple` 的分野。

```python title="dunders.py"
from functools import total_ordering

@total_ordering
class Money:
    def __init__(self, cents: int) -> None:
        self.cents = cents

    def __repr__(self) -> str:
        return f"Money({self.cents})"

    def __str__(self) -> str:
        return f"${self.cents / 100:.2f}"

    def __eq__(self, other: object) -> bool:
        if not isinstance(other, Money):
            return NotImplemented
        return self.cents == other.cents

    def __hash__(self) -> int:
        return hash((Money, self.cents))

    def __lt__(self, other: "Money") -> bool:
        if not isinstance(other, Money):
            return NotImplemented
        return self.cents < other.cents

    def __add__(self, other: "Money") -> "Money":
        return Money(self.cents + other.cents)

a, b = Money(150), Money(1250)
print(a, repr(b), a == Money(150), a < b)
print(a + b)
print({a: "cheap", b: "pricey"}[a])
```

`__eq__` 对无法比较的类型应返回 `NotImplemented` 而不是 `False`，这样 Python 会尝试反射比较，也能让 `1 == "1"` 得到正确的 `False`。`@total_ordering` 在只定义了 `__eq__` 和 `__lt__` 时自动补出 `__le__`、`__gt__`、`__ge__`。

| 魔术方法 | 触发场景 | 关键点 |
| --- | --- | --- |
| `__repr__`/`__str__` | `repr()`/`print()` | `str` 缺省回退到 `repr` |
| `__eq__` | `==` | 返回 `NotImplemented` 交给对方 |
| `__hash__` | 放入 `dict`/`set` | 定义 `__eq__` 后默认不可哈希 |
| `__lt__` | `<` 排序 | 配 `total_ordering` 或全部比较方法 |
| `__len__` | `len()` | 返回值必须是非负 `int` |
| `__getitem__` | `obj[i]` | 可支持切片，也可让对象可迭代 |
| `__iter__` | `for` | 返回迭代器，第 08 章展开 |
| `__contains__` | `in` | 不定义时退化为 `__iter__` |
| `__call__` | `obj()` | 让实例像函数一样可调用 |
| `__enter__`/`__exit__` | `with` | 返回 `False` 则异常继续传播 |
| `__init_subclass__` | 子类定义时 | 类装饰器的轻量替代 |

```python title="container_protocol.py"
class Playlist:
    def __init__(self, songs: list[str]) -> None:
        self._songs = songs

    def __len__(self) -> int:
        return len(self._songs)

    def __getitem__(self, index: int) -> str:
        return self._songs[index]

    def __iter__(self):
        return iter(self._songs)

    def __contains__(self, song: object) -> bool:
        return song in self._songs

    def __call__(self, times: int) -> None:
        for _ in range(times):
            print(" -> ".join(self._songs))

pl = Playlist(["intro", "verse", "chorus"])
print(len(pl), pl[0], pl[-1])
print("chorus" in pl, list(pl))
pl(2)
```

`__enter__`/`__exit__` 的细节（例如 `__exit__` 返回 `True` 会吞掉异常）在异常与上下文管理器一章细讲。

## 继承与 MRO

Python 支持多重继承，方法解析顺序由 C3 线性化算出的 MRO 决定。`Cls.__mro__` 可以直接看顺序。`super()` 不是「调用父类」，而是「在 MRO 里找下一个类」，所以多重继承下必须每个类都用 `super().__init__(...)` 协作，否则初始化链会断。

菱形继承的经典解法就是协作式 `super()`：每个 `__init__` 接收并转发 `**kwargs`，把关键字参数一路传到底。不这样做，就会出现「基类初始化了两次」或「某个基类根本没被初始化」的问题。

```python title="mro.py"
class Base:
    def __init__(self, **kwargs: object) -> None:
        super().__init__(**kwargs)
        print("Base init")

class A(Base):
    def __init__(self, **kwargs: object) -> None:
        super().__init__(**kwargs)
        print("A init")

class B(Base):
    def __init__(self, **kwargs: object) -> None:
        super().__init__(**kwargs)
        print("B init")

class C(A, B):
    def __init__(self, **kwargs: object) -> None:
        super().__init__(**kwargs)
        print("C init")

print([cls.__name__ for cls in C.__mro__])
c = C()
print(isinstance(c, Base), issubclass(C, B))
```

输出顺序是 `Base init`、`B init`、`A init`、`C init`，MRO 为 C → A → B → Base → object。`isinstance` 与 `issubclass` 都尊重 MRO 与 `__instancecheck__`，对抽象基类还能做结构化判断。

## 抽象基类与协议

`abc.ABC` 加 `@abstractmethod` 表示「子类必须实现」。含未实现抽象方法的子类无法实例化，这是约定成规的接口。`collections.abc` 提供现成的 ABC，比如 `Sequence`、`Mapping`，自定义容器只需实现少量方法再继承，其余方法由 mixin 补齐。

Protocol 是结构化子类型：不要求继承，只看有没有对应的方法。一句话记住它的存在，第 06 章会与类型注解联合讲解。

```python title="abc_demo.py"
from abc import ABC, abstractmethod
from collections.abc import Sequence

class Shape(ABC):
    @abstractmethod
    def area(self) -> float:
        ...

    def describe(self) -> str:
        return f"{type(self).__name__} 面积 {self.area():.2f}"

class Square(Shape):
    def __init__(self, side: float) -> None:
        self.side = side

    def area(self) -> float:
        return self.side ** 2

print(Square(3).describe())
try:
    Shape()
except TypeError as exc:
    print("TypeError:", exc)

def total_area(shapes: Sequence[Shape]) -> float:
    return sum(s.area() for s in shapes)

print(total_area([Square(2), Square(3)]))
```

### 抽象基类与 protocol

::: note Protocol 不是 ABC
ABC 按名义子类型（nominal subtyping）判断，必须显式继承；Protocol 按结构化子类型（structural subtyping）判断，只要方法对得上就算通过。两者在 `isinstance` 上的行为也不同，`runtime_checkable` 才能用于运行时检查。
:::

## dataclass：少写样板

手写 `__init__`、`__repr__`、`__eq__` 的类在业务代码里占比很高，`@dataclass` 自动生成这些方法。常用选项：`frozen=True` 让实例不可变并可哈希，`order=True` 生成比较方法，`slots=True`（3.10+）生成 `__slots__`，`kw_only=True` 让字段只能用关键字传入。

可变默认值在 dataclass 里会直接报错（`ValueError: mutable default`），必须写 `field(default_factory=list)`。`field()` 还支持 `init=False`、`repr=False`、`compare=False`，适合派生的内部状态。

```python title="dataclasses_demo.py"
from dataclasses import dataclass, field

@dataclass(frozen=True, slots=True)
class User:
    name: str
    age: int
    tags: list[str] = field(default_factory=list)

    def __post_init__(self) -> None:
        if self.age < 0:
            raise ValueError("age must be non-negative")

u = User("amy", 30, ["admin"])
print(u)
print(u == User("amy", 30, ["admin"]))
print(hash(User("amy", 30, ("admin",))))

try:
    u.name = "bob"
except Exception as exc:
    print(type(exc).__name__, exc)
```

坑在这里：`frozen=True` 只阻止属性重新绑定，`tags` 这种可变字段仍然能 `append`，哈希也要求字段可哈希——把 `list` 放进 frozen dataclass 会让 `hash` 在运行时崩溃，列表字段更适合用 `tuple`。

## 枚举：别再用字符串常量

`enum.Enum` 的成员是单例，比较用 `is`。`IntEnum` 可以与整数比较、能作为整数使用；`StrEnum`（3.11+）成员本身就是 `str` 子类，能直接拼进 f-string 或传给接受字符串的接口，比 `Enum` 少一次 `.value`。`auto()` 自动编号。

```python title="enum_demo.py"
from enum import StrEnum, IntEnum, auto

class Role(StrEnum):
    ADMIN = "admin"
    USER = "user"

class Status(IntEnum):
    PENDING = auto()
    RUNNING = auto()
    DONE = auto()

print(Role.ADMIN, f"role={Role.ADMIN}")
print(Status.DONE == 3, list(Status))
print(Role.ADMIN.value, str(Role("user")))
```

枚举值在序列化、日志、API 契约里都比散落的字符串常量安全：拼错的属性名会立刻 `AttributeError`，而不是在运行到某条分支时才暴露。

## 组合优于继承与「神类」

继承用于「is-a」（子类型语义），组合用于「has-a」（功能复用）。一个类如果为了复用几行代码而继承，往往在两三层之后就开始互相纠缠：父类新增方法污染子类命名空间、方法覆盖顺序难追踪、改父类要考虑所有子类。

「神类」（god class）的典型症状：几百行、二十个方法、七个不同领域的状态、外部都要按顺序调用。拆解方式是按职责拆成小对象，用组合拼起来，每个小对象单独测试。

```python title="composition.py"
class Message:
    def __init__(self, text: str) -> None:
        self.text = text

class Repo:
    def __init__(self) -> None:
        self.items: list[Message] = []

    def save(self, msg: Message) -> None:
        self.items.append(msg)

class Mailer:
    def send(self, msg: Message) -> str:
        return f"sent: {msg.text}"

class Notifier:
    def __init__(self, repo: Repo, mailer: Mailer) -> None:
        self.repo = repo
        self.mailer = mailer

    def notify(self, text: str) -> str:
        msg = Message(text)
        self.repo.save(msg)
        return self.mailer.send(msg)

n = Notifier(Repo(), Mailer())
print(n.notify("hello"))
```

组合让依赖显式传入（依赖注入的雏形），测试里可以塞假的 `Mailer`，替换实现不影响调用方。

::: warn 别在 `__init__` 里做重活
构造函数里发网络请求、读文件、启动线程，会让测试必须 mock 这些副作用，也让异常栈更难追踪。把重活挪到显式的 `load()`/`connect()` 方法，构造只做赋值。
:::

::: tip 先问「是还是用」
设计类关系时问一句：这东西「是」另一个东西，还是「用」另一个东西？「是」用继承，「用」用组合。拿不准时默认用组合，改起来成本低得多。
:::

## 小结

- `__new__` 负责创建、`__init__` 负责初始化；`__slots__` 省内存但子类不声明就失效。
- `@property` 只是 descriptor 的一层糖；数据描述符优先于实例字典，非数据描述符次之。
- `__getattribute__` 每次访问都调用，`__getattr__` 只在找不到时兜底，后者必须抛 `AttributeError`。
- `__repr__` 面向开发者，`__str__` 面向用户；`__eq__` 与 `__hash__` 要一起考虑，可变对象不可哈希。
- MRO 由 C3 线性化决定；多重继承必须协作式 `super()`，否则初始化链断裂。
- ABC 按名义子类型约束，Protocol 按结构化子类型约束，后者与静态检查配合更好。
- dataclass 用 `field(default_factory=...)` 处理可变默认值，`frozen`、`slots`、`kw_only` 按需开启。
- 枚举比字符串常量安全；能组合就别继承，拒绝堆出「神类」。
