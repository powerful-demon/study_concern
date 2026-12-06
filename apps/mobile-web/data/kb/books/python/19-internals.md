写 Python 久了会遇到一类问题：为什么这个属性这么慢、为什么元类能改类、为什么 `import` 有副作用。答案在解释器内部。这一章挑最实用的部分讲。

## 从源码到执行

```text title="执行链路"
source.py
  │ 编译
  ▼
code object（字节码 + 常量 + 变量表）
  │ 虚拟机逐条执行
  ▼
结果
```

CPython 的执行分三步：**词法/语法分析**生成 AST，**编译**成 code object，**CEval 循环**解释执行字节码。`import` 时会生成 `.pyc` 缓存字节码，避免每次重新编译。

```python title="看字节码"
import dis

def add(a: int, b: int) -> int:
    return a + b

dis.dis(add)
print(add.__code__.co_code)
print(add.__code__.co_consts)     # 常量池
print(add.__code__.co_names)      # 全局名字
```

```text title="输出（节选）"
  2           0 RESUME                   0
              2 LOAD_FAST                0 (a)
              4 LOAD_FAST                1 (b)
              6 BINARY_OP                0 (+)
             10 RETURN_VALUE
```

| 指令 | 含义 |
| --- | --- |
| `LOAD_FAST` | 读局部变量（最快，数组下标） |
| `LOAD_GLOBAL` | 读全局变量（字典查找） |
| `LOAD_ATTR` | 读属性（走 `__getattribute__`） |
| `LOAD_DEREF` | 读闭包变量 |
| `CALL` | 函数调用 |
| `BINARY_OP` | 3.11+ 合并后的算术运算 |

::: key 为什么局部变量快
局部变量存在数组里，按下标取；全局变量要查字典，属性还要经过描述符协议。所以把热点循环里反复用的全局名/属性赋给局部变量，能明显提速。
:::

```python title="局部变量优化的实证"
import time

data = list(range(10_000_000))
LIMIT = 5_000_000


def slow() -> int:
    return sum(x for x in data if x < LIMIT)


def fast() -> int:
    d, lim = data, LIMIT          # 提升为局部变量
    return sum(x for x in d if x < lim)
```

## `.pyc` 与编译缓存

字节码缓存在 `__pycache__/module.cpython-314.pyc`，文件头部记录了魔数、源码 mtime 与大小。源码改动后 mtime 变化，缓存失效并重新编译。

```bash title="清理与观察"
python -c "import mymod; print(mymod.__cached__)"
find . -name "__pycache__" -type d -exec rm -rf {} +
python -X importtime -c "import json"   # 看导入耗时
```

::: note 魔数不匹配会重新编译
不同 Python 版本的字节码不兼容，`.pyc` 头部魔数不同就会自动失效重编，所以升级解释器后第一次启动会慢一点。
:::

## 对象内存布局

每个 Python 对象都有引用计数和类型指针。

```python title="观察对象开销"
import sys

print(sys.getsizeof(0))        # 28
print(sys.getsizeof(1))        # 28
print(sys.getsizeof(10**30))   # 40，大整数多一档
print(sys.getsizeof("a"))      # 50
print(sys.getsizeof([]))       # 56，空列表
print(sys.getsizeof([1, 2]))   # 72，多出的指针
print(sys.getsizeof(object())) # 16
```

| 结构 | 大致开销 |
| --- | --- |
| `int`（小） | 28 字节 |
| `float` | 24 字节 |
| `str`（空） | 49 字节起 |
| `list` | 56 字节 + 每元素 8 字节指针 |
| `dict` | 64 字节 + 每项约 100 字节 |
| `tuple` | 40 + 8n |

::: tip `__slots__` 省内存
普通实例用 `__dict__` 存属性，开销很大。定义 `__slots__` 后实例改用固定偏移，单个实例能省几十字节，适合百万级对象。
:::

## 小整数缓存与字符串驻留

```python title="身份复用"
a = 256
b = 256
print(a is b)                 # True，缓存在 -5..256

x = 257
y = 257
print(x is y)                 # 交互式常为 False

s1 = "hello"
s2 = "hello"
print(s1 is s2)               # True，编译期驻留

s3 = "".join(["hel", "lo"])
print(s3 is s1)               # 通常 False

import sys
print(sys.intern("hello") is s1)   # True
```

驻留规则：标识符样的短字符串、编译期常量会被复用；运行时拼出来的字符串不会。`sys.intern` 可手动驻留，用于大量重复字符串（如解析日志的字段名）省内存。

## 引用计数与分代 GC

```python title="观察引用数"
import gc, sys

obj = []
print(sys.getrefcount(obj))    # 参数本身也计数，所以是 2

print(gc.get_threshold())      # (700, 10, 10)
gc.disable()

class Node:
    def __init__(self):
        self.ref = None

a, b = Node(), Node()
a.ref = b
b.ref = a
del a, b
print(gc.collect())            # 回收被循环引用的对象数
```

| 机制 | 触发条件 | 负责什么 |
| --- | --- | --- |
| 引用计数 | 计数归零立即 | 绝大多数对象 |
| 分代 GC | 分配次数超过阈值 | 循环引用 |
| `gc.collect()` | 手动 | 立即清理 |

三代结构：新对象进第 0 代，熬过一次回收就晋升。第 0 代回收最频繁，第 2 代最慢也最少。含 `__del__` 的对象在 3.4 之前无法被循环回收，现在已修复。

::: warn 别在热点路径禁用 GC
`gc.disable()` 能减少卡顿，但循环引用会持续泄漏。真要禁用，得自己保证不产生循环引用，并在合适时机手动 `gc.collect()`。
:::

## 描述符协议

属性访问的底层机制。类属性实现了 `__get__` / `__set__` / `__delete__` 就成为描述符。

```python title="自定义描述符"
class Validated:
    def __set_name__(self, owner, name):
        self.name = "_" + name

    def __get__(self, obj, objtype=None):
        if obj is None:
            return self
        return getattr(obj, self.name)

    def __set__(self, obj, value):
        if value < 0:
            raise ValueError(f"{self.name} 必须非负")
        setattr(obj, self.name, value)


class Product:
    price = Validated()

    def __init__(self, price: float):
        self.price = price


p = Product(9.9)
print(p.price)          # 9.9
p.price = -1            # ValueError
```

| 类型 | 实现 | 例子 |
| --- | --- | --- |
| 数据描述符 | 有 `__set__` | `property`、`Validated` |
| 非数据描述符 | 只有 `__get__` | 函数、`classmethod` |
| 查找优先级 | 数据描述符 > 实例 `__dict__` > 非数据描述符 > `__getattr__` | — |

::: note 方法是怎么绑定的
函数是**非数据**描述符，`obj.method` 时 `__get__` 返回一个绑定了 `self` 的 `method` 对象。这就是「方法会自动带 self」的机制。
:::

## 属性查找与 `__dict__`

```python title="查找链条"
class Meta(type):
    def __call__(cls, *args, **kwargs):
        print("实例化被拦截:", cls.__name__)
        return super().__call__(*args, **kwargs)


class User(metaclass=Meta):
    kind = "person"

    def __init__(self, name: str):
        self.name = name


u = User("ann")
print(u.__dict__)        # {'name': 'ann'}
print(User.__dict__.keys())
print(type(User))        # <class 'Meta'>，类的类型是元类
```

::: warn 元类要克制
元类在导入期执行「魔法」，调试成本高。需要生成方法、校验字段时优先用 `__init_subclass__`、`__set_name__` 或装饰器，这些比元类好理解得多。
:::

## MRO 与 super

```python title="菱形继承"
class A:
    def hi(self) -> str:
        return "A"


class B(A):
    def hi(self) -> str:
        return "B->" + super().hi()


class C(A):
    def hi(self) -> str:
        return "C->" + super().hi()


class D(B, C):
    def hi(self) -> str:
        return "D->" + super().hi()


print(D().hi())                 # D->B->C->A
print([c.__name__ for c in D.__mro__])   # ['D', 'B', 'C', 'A', 'object']
```

C3 线性化保证：子类在父类前、声明顺序在前的优先、单调。`super()` 走的是 MRO 里的下一个类而不是父类，所以协作式继承里每一层都写 `super()` 才能真正串起来。

## 3.14 的运行时变化

| 变化 | 影响 |
| --- | --- |
| free-threaded 构建正式支持（PEP 779） | 无 GIL 的多线程可用，但单线程略慢 |
| 实验性 JIT（PEP 744 后续） | 官方构建可启用，收益仍在观察 |
| 注解延迟求值（PEP 649） | 注解在执行到定义时才求值，`from __future__ import annotations` 不再必要 |
| 新的交互式 shell | 支持语法高亮、多行编辑 |

```python title="检查运行时能力"
import sys

print(sys.version)
print(sys.implementation.name)
print(getattr(sys, "_is_gil_enabled", lambda: True)())
print(sys.flags.optimize)      # -O 时为 1
```

## 小结

- 执行链是「编译成 code object → 虚拟机执行字节码」，`.pyc` 只是缓存。
- `LOAD_FAST` 比 `LOAD_GLOBAL` 快得多，热点循环把全局名提到局部。
- `__slots__` 能省下海量小对象的内存。
- 小整数缓存与字符串驻留只影响身份，值和身份永远不要混用。
- 引用计数负责绝大多数回收，分代 GC 只处理循环引用。
- 描述符是属性访问的底层协议，函数本身也是描述符。
- 元类优先能用 `__init_subclass__` 就别用。
- 3.14 的 free-threaded 构建和延迟注解会逐步改变性能与写法习惯。
