## 为什么值得写注解

Python 的类型注解默认**不执行**，它只是一份元数据：给读代码的人看、给 IDE 做补全、给静态检查器做推断、给框架做运行时反射（pydantic、FastAPI 都靠这个）。这四点分别对应文档、体验、质量、生态，任何一条都足以让你在团队项目里认真对待注解。

关键认知：注解不能替代运行时校验。用户输入、JSON 解析出来的数据，注解管不了；要真正保证边界上的数据形状，得靠 `isinstance`、pydantic 或 `TypedDict` 加手写校验。

```python title="why_annotate.py"
def total(prices: list[float], tax: float = 0.0) -> float:
    return sum(prices) * (1 + tax)

# 标注是提示，不是强制
print(total([1, 2, 3]))
print(total(["1", "2"]))        # 运行时照样报错，只是原因不同
print(total.__annotations__)    # 3.14 起是延迟求值的注解
```

::: tip 注解也是文档
函数签名里的 `list[float]`、返回值的 `-> float`，比 docstring 里写「参数 prices 是浮点列表」更难过期。签名与实现放在同一处，改错时 IDE 会立刻提示。
:::

## 基础：变量、函数与 Optional

变量注解只影响检查器，不会创建对象；函数签名同理。可选类型过去写 `Optional[T]`，3.10+ 用 `T | None` 更短，两者等价。

`Any` 与 `object` 的区别必须讲清：`Any` 关掉检查器（任何操作都放行，并且返回也是 `Any`），`object` 是所有类型的最小公共父类型，访问任何非 `object` 方法都会被拒绝。`NoReturn` 与 3.11 的 `Never` 表示「函数永不返回」（抛异常或死循环），用于辅助控制流分析。

| 写法 | 含义 | 检查器行为 |
| --- | --- | --- |
| `int` | 具体类型 | 严格检查 |
| `int` 或 `None` | 可能为空 | 使用前必须收窄 |
| `Optional[int]` | 同上，旧写法 | 与上者等价 |
| `Any` | 任意类型 | 全部放行，并向四周传染 |
| `object` | 任意对象 | 只能调用 `object` 的方法 |
| `Never` / `NoReturn` | 永不返回 | 用于不可能到达的分支 |

```python title="basics_annot.py"
from typing import Any, Never, NoReturn

def greet(name: str, times: int = 1) -> str:
    return "; ".join(f"hi {name}" for _ in range(times))

def log_and_exit(msg: str) -> NoReturn:
    raise SystemExit(msg)

def consume(x: object) -> str:
    return repr(x)          # object 只能用 object 的方法

def passthrough(x: Any) -> Any:
    return x.method_that_might_exist()      # 检查器不报错

def fail(msg: str) -> Never:
    raise ValueError(msg)

greet("amy", 2)
print(consume(42), passthrough([1]))
```

::: warn Any 会传染
`Any` 进入一个变量后，后续基于它的运算、属性访问、嵌套容器都会静默变成 `Any`，检查器的保护一路失效。`Any` 只应在与无类型第三方库的边界上出现，并且尽量立刻用 `cast` 或校验收敛成具体类型。
:::

## 容器类型与抽象类型

内置容器已经支持 PEP 585 泛型写法：`list[int]`、`dict[str, float]`、`tuple[int, ...]`、`tuple[int, str]`（定长异构）、`set[int]`。3.9 之前的小写 `List`/`Dict` 来自 `typing`，新代码不必再用。

参数用抽象类型、返回用具体类型，这是接口设计的经验法则：参数声明 `Iterable[T]`/`Sequence[T]`/`Mapping[K, V]`，调用方传什么兼容类型都行；返回值声明 `list[T]`/`dict[K, V]`，调用方知道拿到的是什么。

| 抽象类型 | 来源 | 参数该用它的理由 |
| --- | --- | --- |
| `Iterable[T]` | `collections.abc` | 只遍历一次，接受生成器与容器 |
| `Sequence[T]` | `collections.abc` | 需要索引、`len`、切片 |
| `Mapping[K, V]` | `collections.abc` | 只读字典视图，不承诺可变 |
| `MutableMapping` | `collections.abc` | 明确要修改，比如写入缓存 |
| `Callable[[int, str], bool]` | `collections.abc` | 描述回调的完整签名 |
| `Hashable` | `collections.abc` | 作为 `dict` 键或 `set` 元素 |

```python title="containers_annot.py"
from collections.abc import Iterable, Mapping, Sequence

def average(nums: Iterable[float]) -> float:
    items = list(nums)
    return sum(items) / len(items) if items else 0.0

def head_all(rows: Sequence[Mapping[str, int]]) -> list[int]:
    return [r["id"] for r in rows]

print(average(x for x in [1.0, 2.0, 3.0]))
print(head_all([{"id": 1}, {"id": 2}]))
pair: tuple[int, str] = (1, "a")
nums: tuple[int, ...] = (1, 2, 3)
table: dict[str, list[int]] = {"a": [1]}
```

坑在这里：`list` 是可变的，在类型系统里是不变的（invariant），`list[int]` 不能被当成 `list[float]`；而 `Sequence`、`Iterable` 是只读的，可以协变。参数写 `Sequence[int]` 能接受更多调用方的类型，也更诚实地说明「我只读不写」。

## 泛型：TypeVar、Generic 与 PEP 695

旧写法用 `TypeVar` 声明类型变量，用 `Generic[T]` 声明泛型类。3.12 引入 PEP 695 新语法：`class Box[T]:` 与 `def first[T](...)`，类型参数作用域限定在类或函数内，不再需要全局 `TypeVar`，也不会与同名变量冲突。

新旧语法可以共存，新项目一律用 PEP 695；维护老库时读得懂旧写法即可。3.12+ 还支持类型参数上界 `T: SomeProtocol` 与默认值 `T = int`。

```python title="generics.py"
from typing import Generic, TypeVar

T = TypeVar("T")

class OldBox(Generic[T]):
    def __init__(self, item: T) -> None:
        self.item = item

    def get(self) -> T:
        return self.item

def old_first(items: list[T]) -> T:
    return items[0]

class Box[T]:
    def __init__(self, item: T) -> None:
        self.item = item

    def get(self) -> T:
        return self.item

    def map[U](self, fn) -> "Box[U]":
        return Box(fn(self.item))

def first[T](items: list[T]) -> T:
    return items[0]

print(OldBox(1).get(), old_first([2]))
print(Box("x").map(str.upper).get())
print(first([3]))
```

`map[U]` 展示了方法级类型参数：`U` 只在方法内有效，与类的 `T` 互相独立，这正是旧语法里必须额外声明一个 `TypeVar("U")` 的地方。

## Protocol：结构化子类型

`typing.Protocol` 让「看起来像」就算数：任何实现了 `area` 方法的对象都能传给要求 `HasArea` 的函数，不需要继承。这对接入第三方库、在测试里替换实现极为友好，也是「鸭子类型」的静态化表达。

`@runtime_checkable` 允许 `isinstance` 检查，但只检查方法是否存在，不检查签名；而且它不适用于带非方法成员的 Protocol。尽量避免在运行时依赖它。

```python title="protocols.py"
from typing import Protocol, runtime_checkable

@runtime_checkable
class HasArea(Protocol):
    def area(self) -> float: ...

class Circle:
    def __init__(self, r: float) -> None:
        self.r = r

    def area(self) -> float:
        return 3.14159 * self.r ** 2

class Square:
    def __init__(self, side: float) -> None:
        self.side = side

    def area(self) -> float:
        return self.side ** 2

def report(shape: HasArea) -> str:
    return f"面积 {shape.area():.2f}"

print(report(Circle(1)), report(Square(2)))
print(isinstance(Circle(1), HasArea))
```

坑在这里：实现类里的方法必须带完整标注，否则检查器判定不符合；`@runtime_checkable` 的 `isinstance` 只看名字，不看参数与返回值，可能给出假阳性。

## 其他常用构造

`Literal` 限定字面量集合；`TypedDict` 描述 JSON 形状的字典；`Final` 表示不可重新绑定；`ClassVar` 表示类级变量（不参与实例初始化）；`Self`（3.11+）表示返回当前类型的实例，适合链式方法与备选构造器；`Annotated[T, meta]` 给类型附加元数据，供框架读取而不影响类型本身。

```python title="typing_extras.py"
from typing import Annotated, ClassVar, Final, Literal, Self, TypedDict

Mode = Literal["r", "w", "a"]
MAX_RETRIES: Final = 3

class Movie(TypedDict):
    title: str
    year: int
    tags: list[str]

class Builder:
    count: ClassVar[int] = 0

    def __init__(self) -> None:
        Builder.count += 1

    def add(self) -> Self:
        return self

UserId = Annotated[int, "数据库主键"]

m: Movie = {"title": "Alien", "year": 1979, "tags": ["sci-fi"]}
mode: Mode = "r"
b = Builder().add()
print(m["title"], mode, Builder.count, b)
```

需要「语义化 ID」时，`NewType` 比 `Annotated` 更强：`UserId = NewType("UserId", int)` 在静态层面与 `int` 不可混用，运行时就是 `int`，零开销。需要运行时校验时用 pydantic 的 `Annotated[int, Field(gt=0)]`，注解与校验合二为一。

## 类型收窄

检查器不会自动相信你的判断，它需要证据：`isinstance` 分支、`None` 判空、`match` 的模式匹配、`assert`、`is not None` 的早返回，都是常见的收窄手段。

```python title="narrowing.py"
from typing import assert_type

def render(value: int | str | list[str] | None) -> str:
    if value is None:
        return ""
    if isinstance(value, str):
        return value
    if isinstance(value, list):
        return ", ".join(value)
    return str(value)

def tokens(data: dict[str, object]) -> str:
    match data:
        case {"cmd": str(cmd), "args": list(args)}:
            return cmd + " " + " ".join(map(str, args))
        case {"cmd": str(cmd)}:
            return cmd
        case _:
            return "unknown"

assert_type(render(1), str)
print(render([1, 2]))
print(tokens({"cmd": "ls", "args": ["-l"]}))
```

`render([1, 2])` 在运行时并不做校验，`", ".join([1, 2])` 会抛 `TypeError`——注解只是给检查器的承诺，兑现承诺是调用方的责任。

`assert` 与收窄的关系要分清：`assert x is not None` 对检查器有效，但 `python -O` 会移除断言，运行时校验不能依赖它。生产环境要么写显式 `if ... raise`，要么用专门的校验库。

## 工具链与注解求值

静态检查器主流是 mypy 与 pyright（VS Code 的 Pylance 以内核形式集成它）。两者对标准库与常见框架的覆盖都很好，差异主要在严格模式的检查项与推断细节：mypy 更可配置、生态更老，pyright 更快、默认更严格。配置集中写在 `pyproject.toml` 里。

对库作者来说，`py.typed` 标记（PEP 561）让检查器知道「这个包自带类型信息」；没有它，检查器会直接忽略包内的注解，调用方拿到的全是 `Any`。

```toml title="pyproject.toml"
[tool.mypy]
python_version = "3.14"
strict = true
warn_unused_ignores = true

[[tool.mypy.overrides]]
module = ["legacy_lib.*"]
ignore_missing_imports = true

[tool.pyright]
pythonVersion = "3.14"
typeCheckingMode = "strict"
reportMissingTypeStubs = true
```

注解求值的历史值得记住：3.7 引入 `from __future__ import annotations`，让所有注解变成字符串延迟求值；后来考虑把它设为默认（PEP 563），但运行时反射受了冲击，方案搁置。最终在 **3.14 落地的是 PEP 649/749**：注解默认不再在定义时立即求值，而是在访问 `__annotations__` 时才惰性计算。

这个变化带来三个实际好处：模块导入更快；自引用和前向引用不必加引号；`__annotations__` 仍然返回真实对象而不是字符串，`typing.get_type_hints` 与 `inspect.get_annotations` 的行为更一致。

```python title="annotations_3_14.py"
import inspect
from typing import get_type_hints

class Node:
    def __init__(self, next: Node | None = None) -> None:
        self.next = next

print(Node.__init__.__annotations__)     # 3.14 起惰性求值
print(inspect.get_annotations(Node.__init__))
print(get_type_hints(Node.__init__))
```

::: note 跨版本兼容
要让同一份代码在 3.13 及更早版本上也能跑，有两种写法：自引用保留字符串引号，或者在文件顶部加 `from __future__ import annotations`。3.14 的延迟求值语义与之兼容，但能拿到真实类型对象。
:::

## 常见错误与建议

过度注解与不注解一样有害：所有局部变量都写类型、`Any` 到处填、为通过检查写一堆 `# type: ignore`。注解的真正价值在模块边界：公开函数签名、数据类字段、Protocol 与 TypedDict 定义，这些写对，内部实现交给检查器推断。

另一个常见误区是在运行时用标注做校验：拿 `__annotations__` 加手写 `isinstance` 递归检查，很快会撞上泛型、`Literal`、前向引用、`Annotated` 等边界。需要运行时校验就用 pydantic，它在注解之上提供了一套成熟的校验引擎。

::: danger 不要用类型注解做业务逻辑
框架靠 `__annotations__` 做路由或依赖注入是合理的（FastAPI 就是这样），但业务代码里「因为注解写了 `int`，值就一定是 `int`」这个假设不成立。运行时的真相永远以实际对象为准。
:::

## 小结

- 注解默认不执行，服务于文档、补全、静态检查与框架反射；运行时校验要另做。
- `Optional[T]` 与 `T | None` 等价；`Any` 关闭检查并会传染，`object` 只放行 `object` 的方法。
- 参数写抽象类型（`Iterable`/`Sequence`/`Mapping`），返回写具体类型（`list`/`dict`）。
- 泛型新代码用 PEP 695（`class Box[T]`、`def first[T]`），老代码的 `TypeVar` + `Generic` 要能读懂。
- Protocol 用结构化子类型替代继承，`runtime_checkable` 只检查成员是否存在。
- `Literal`、`TypedDict`、`Final`、`ClassVar`、`Self`、`Annotated` 覆盖了大部分日常场景。
- 收窄靠 `isinstance`、`match`、显式早返回与 `assert`；`assert` 会在 `-O` 下被移除。
- mypy 与 pyright 配到严格模式，库要带 `py.typed`；3.14 起注解默认延迟求值，自引用不必再引号。
