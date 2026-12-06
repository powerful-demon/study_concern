## 分支与循环的 Python 味

`if`/`elif` 前面没有括号，条件后面必须冒号，缩进就是语法。三元表达式 `a if cond else b` 是唯一的内联条件写法，嵌套三元就该拆开。

`for` 只遍历可迭代对象，没有 C 风格的 `for (int i = 0; ...)`；需要索引时用 `enumerate`，需要同时遍历多个序列时用 `zip`。`while` 用于「条件未知、循环次数不固定」的场景，超过三层的 `while` 嵌套基本可以判定设计有问题。

Python 独有的是循环的 `else` 子句：只有循环自然结束（没有被 `break`）时才执行。它和 try 的 `else` 同源，最适合「查找时提前退出」的写法。

```python title="loops.py"
numbers = [3, 7, 2, 9, 4]

target = 8
for n in numbers:
    if n == target:
        print("found", n)
        break
else:
    print("not found")          # 没有 break 时才执行

i = 0
while i < len(numbers):
    if numbers[i] % 2 == 0:
        i += 1
        continue                # 跳过后面的代码，继续下一轮
    print("odd", numbers[i])
    i += 1

label = "even" if target % 2 == 0 else "odd"
print(label)
```

坑在这里：`for-else` 里的 `else` 经常被误读成「循环为空时执行」，实际是「没有 break 时执行」。团队里有人不认识这个语法时，显式用标志变量更容易读。

## match 语句与模式匹配

`match` 在 3.10 引入，是结构化的模式匹配，不是 C 的 `switch`。它的关键能力是**解构**：把对象拆成部件并同时绑定变量。匹配按顺序尝试，第一个匹配的分支执行；`case _` 是兜底。

模式支持：字面量、`|` 或模式、类模式 `Point(x=0, y=y)`、序列模式 `[first, *rest]`、映射模式 `{"type": "error", "msg": msg}`、守卫 `if` 条件。注意 `case SOME_CONST:` 里的名字如果不是点号属性访问，会被当作**捕获变量**而不是常量比较。

```python title="patterns.py"
from dataclasses import dataclass

@dataclass
class Point:
    x: int
    y: int

def describe(value: object) -> str:
    match value:
        case Point(x=0, y=0):
            return "原点"
        case Point(x=0, y=y):
            return f"在 y 轴上，y={y}"
        case Point(x=x, y=y) if x == y:
            return f"对角线上，坐标 {x}"
        case Point():
            return "普通的点"
        case [first, *rest] if rest:
            return f"第一个是 {first}，后面还有 {len(rest)} 个"
        case {"kind": "error", "msg": msg}:
            return f"错误：{msg}"
        case 1 | 2 | 3:
            return "小数字"
        case _:
            return "其他"

print(describe(Point(0, 0)))
print(describe(Point(2, 2)))
print(describe([1, 2, 3]))
```

捕获变量在模式里一旦绑定就会覆盖同名变量，这与守卫条件的执行顺序有关，守卫在绑定之后求值。`match` 不做类型转换，`case 1` 不会匹配 `"1"`，也不匹配 `True`（因为 `True == 1` 但模式匹配用的是更严格的等价判断）。

## 函数参数体系

参数分五类，顺序固定：位置参数、默认参数、`*args`、仅限关键字参数（`*` 之后）、`**kwargs`。`/` 之前的是仅限位置参数（3.8+），`*` 之后的是仅限关键字参数。

可变默认值是最经典的坑：默认值在函数**定义时**只求值一次，之后所有调用共享同一个对象。正确做法是用 `None` 作哨兵，在函数体内新建。同理，`def f(x, acc=[])` 会跨调用累积数据。

```python title="params.py"
def log(msg: str, level: str = "INFO",
        *, timestamp: bool = True, **extra: object) -> None:
    prefix = f"[{level}]" if timestamp else f"[{level} ]"
    print(prefix, msg, extra if extra else "")

log("started")
log("bad", level="WARN", timestamp=False, user="amy")

# 可变默认值的错误写法与正确写法
def append_bad(item: object, bucket: list = []) -> list:
    bucket.append(item)       # 每次调用共享同一个列表
    return bucket

def append_good(item: object, bucket: list | None = None) -> list:
    if bucket is None:
        bucket = []
    bucket.append(item)
    return bucket

print(append_bad(1), append_bad(2))     # [1, 2] [1, 2]
print(append_good(1), append_good(2))   # [1] [2]
```

组合顺序示例：`def f(a, b, /, c, d=1, *args, e, f, **kw)`。`/` 之前不可用关键字传参，`*` 之后必须用关键字传参。`*args` 是 tuple，`**kw` 是 dict。

| 参数形式 | 位置 | 传参方式 | 典型用途 |
| --- | --- | --- | --- |
| `a` | 最前 | 位置或关键字 | 普通参数 |
| `a, /` | `/` 之前 | 只能位置 | 名字是别名、或想防关键字冲突 |
| `d=1` | `/` 之后 | 可省略 | 有合理默认值的可选参数 |
| `*args` | 中段 | 收集多余位置参数 | 装饰器透传 |
| `*, e` | `*` 之后 | 只能关键字 | 布尔开关，避免误传 |
| `**kw` | 最后 | 收集多余关键字 | 转发配置、透传 |

调用时 `*` 与 `**` 反向用于展开：`f(*seq)` 把序列按位置传，`f(**mapping)` 按键传。这也解释了为什么想「透传参数」时写 `def wrapper(*args, **kw)`。

```python title="call_syntax.py"
def point(x: float, y: float, *, label: str = "") -> str:
    text = f"({x:.1f}, {y:.1f})"
    return f"{label}{text}"

coords = (1.234, 5.678)
opts = {"label": "P"}

print(point(*coords))
print(point(*coords, **opts))
print(point(x=0, y=0))
```

::: danger 默认值求值时机
`def f(x, cache={})` 的 `{}` 在模块导入时就创建，生命周期与函数对象相同。测试里常常因为前一个用例污染了默认值而出现「单独跑通过、一起跑失败」的诡异问题。
:::

## 返回值与函数即对象

Python 没有 `void`，没有 `return` 的函数返回 `None`。返回多个值时用 tuple 打包，调用处解包即可。注解里返回 `None` 时显式写 `-> None`，比省略更清楚。

函数是对象：可以赋值给变量、放进列表、作为参数传递、在函数里定义并返回。`functools.partial`、装饰器、策略表都建立在这个性质上。

```python title="functions_are_objects.py"
from collections.abc import Callable

def add(a: int, b: int) -> int:
    return a + b

def sub(a: int, b: int) -> int:
    return a - b

def div(a: int, b: int) -> float:
    return a / b

ops: dict[str, Callable[[int, int], float]] = {
    "+": add, "-": sub, "/": div,
}
print(ops["+"](2, 3))

def make_adder(n: int) -> Callable[[int], int]:
    def adder(x: int) -> int:
        return x + n
    return adder

add5 = make_adder(5)
print(add5(10))
```

## 作用域：LEGB 与闭包

名字查找顺序是 LEGB：Local → Enclosing（外层函数）→ Global（模块）→ Builtins。赋值语句在函数体任何位置出现，该名字在**整个函数**内都是局部变量，这就是 `UnboundLocalError` 的来源。

`global` 声明修改模块级变量，`nonlocal` 声明修改外层函数变量。闭包捕获的是变量本身而不是值，循环里创建的多个函数共享同一个循环变量，这就是**延迟绑定**问题；解决办法是用默认参数固定当前值，或者把函数定义在另一个函数里。

```python title="scope.py"
count = 0

def bump() -> None:
    global count
    count += 1

def make_counter() -> "Callable[[], int]":
    total = 0
    def step() -> int:
        nonlocal total
        total += 1
        return total
    return step

counter_a = make_counter()
print(counter_a(), counter_a())     # 1 2，每个闭包独立

fs = [lambda: i for i in range(3)]
print([f() for f in fs])            # [2, 2, 2] 延迟绑定

fs = [lambda i=i: i for i in range(3)]
print([f() for f in fs])            # [0, 1, 2] 用默认参数固定
```

闭包可以通过 `__closure__` 检查捕获了哪些变量：`counter_a.__closure__[0].cell_contents` 就是当前的 `total`。这些单元只读观察，真正修改要走 `nonlocal`。

```python title="closure_cells.py"
def make_counter() -> "Callable[[], int]":
    total = 0
    def step() -> int:
        nonlocal total
        total += 1
        return total
    return step

c = make_counter()
c()
print(c.__closure__)                       # 一个 cell 的 tuple
print(c.__closure__[0].cell_contents)      # 1
print(c.__code__.co_freevars)              # ('total',)
print(c.__code__.co_varnames)
```

## 装饰器

装饰器本质是 `f = deco(f)`：接收函数、返回新函数（或别的可调用对象）。`functools.wraps` 保留原函数的 `__name__`、`__doc__`、`__wrapped__`，否则调试与自省会全乱。

带参数的装饰器是「三层结构」：最外层接收装饰器参数，返回真正的装饰器。`functools.lru_cache`、Flask 的 `@app.route("/")`、pytest 的 `@pytest.mark.parametrize(...)` 都是这种形态。

```python title="decorators.py"
from functools import wraps

def retry(times: int = 3):
    def deco(fn):
        @wraps(fn)
        def wrapper(*args, **kwargs):
            for attempt in range(1, times + 1):
                try:
                    return fn(*args, **kwargs)
                except ValueError as exc:
                    if attempt == times:
                        raise
                    print("retry", attempt, exc)
        return wrapper
    return deco

calls = {"n": 0}

@retry(times=3)
def unstable() -> int:
    calls["n"] += 1
    if calls["n"] < 3:
        raise ValueError("暂时失败")
    return calls["n"]

print(unstable())
print(unstable.__name__)        # 仍然是 unstable，wraps 的功劳
```

类也能当装饰器：实现 `__call__` 即可，好处是可以把状态存在实例里，坏处是签名与自省不如函数直观。

```python title="class_decorator.py"
from functools import update_wrapper

class CountCalls:
    def __init__(self, fn):
        self.fn = fn
        self.count = 0
        update_wrapper(self, fn)

    def __call__(self, *args, **kwargs):
        self.count += 1
        return self.fn(*args, **kwargs)

@CountCalls
def ping() -> str:
    return "pong"

ping()
ping()
print(ping.count)       # 2
```

## 类内三个常用装饰器

`@staticmethod` 不自动传入任何参数，纯粹是命名空间归类的函数；`@classmethod` 第一个参数是类本身，常见于备选构造器（`from_dict`、`from_json`）；`@property` 把方法暴露为属性，第 05 章会深入 setter 与描述符。

```python title="method_kinds.py"
class Temperature:
    def __init__(self, celsius: float) -> None:
        self._celsius = celsius

    @classmethod
    def from_fahrenheit(cls, f: float) -> "Temperature":
        return cls((f - 32) * 5 / 9)

    @staticmethod
    def is_valid(c: float) -> bool:
        return c >= -273.15

    @property
    def fahrenheit(self) -> float:
        return self._celsius * 9 / 5 + 32

t = Temperature.from_fahrenheit(212)
print(t.fahrenheit)                 # 100.0
print(Temperature.is_valid(-300))
```

## 高阶函数与 functools

`partial` 固定部分参数，适合复用回调签名；`lru_cache` 记忆化递归与纯函数，参数必须可哈希；`reduce` 做累积运算，但绝大多数场景 `sum`、`math.prod` 或显式循环更清楚。

`lambda` 只适合单表达式、无语句的情形：作为 `key=` 的参数、回调、简单的工厂返回。需要多行、需要注解、需要在 traceback 里看到名字时，写 `def`。团队成员可能需要单独测试它——`def` 才有名字。

```python title="functools_demo.py"
from functools import lru_cache, partial, reduce
from operator import mul

def power(base: int, exp: int) -> int:
    return base ** exp

square = partial(power, exp=2)
cube = partial(power, exp=3)
print(square(7), cube(3))

@lru_cache(maxsize=None)
def fib(n: int) -> int:
    if n < 2:
        return n
    return fib(n - 1) + fib(n - 2)

print(fib(80))
print(fib.cache_info())

print(reduce(mul, range(1, 6)))     # 120，等价 math.prod
rows = [("amy", 90), ("bob", 85), ("cid", 95)]
print(max(rows, key=lambda r: r[1]))
print(sorted(rows, key=lambda r: (-r[1], r[0])))
```

::: note 递归不会自动加速
没有 `lru_cache` 的朴素递归斐波那契是 O(2^n)；加了缓存才是 O(n)。但 CPython 的递归深度默认约 1000，深度递归仍应改成迭代或显式栈。
:::

::: key 循环变量共享同一份
闭包里延迟绑定的根因是「捕获变量而非值」。任何在循环里创建 lambda、生成器、回调的代码，都要在创建时就固定当前值（默认参数或 `partial`）。
:::

## 小结

- `for-else` 在循环未被 `break` 时执行，适合「查找 + 提前退出」；`continue` 跳过本轮剩余代码。
- `match` 是结构化模式匹配，支持解构、`|` 或模式、守卫；裸名字是捕获变量，不是常量。
- 参数顺序固定为位置、默认、`*args`、仅限关键字、`**kwargs`；`/` 和 `*` 分别划定仅限位置与仅限关键字。
- 默认值在函数定义时求值一次，可变默认值必须换成 `None` 哨兵。
- 作用域是 LEGB，函数内任何赋值都会让名字在整个函数里成为局部变量。
- 闭包捕获变量本身，循环里创建函数要防止延迟绑定，用默认参数或 `partial` 固定值。
- 装饰器是 `f = deco(f)`，带参数的装饰器是三层结构，记得 `functools.wraps`。
- `partial`、`lru_cache`、`reduce` 各有适用面；`lambda` 只用在单表达式的小场景。
