## 内置类型：一张地图

Python 的类型不是「语法关键字」，而是普通对象：`int`、`str`、`list` 都是运行时可以拿来 `isinstance`、可以继承的类。类型本身分为可变（mutable）与不可变（immutable）两类，这条界线贯穿整本书——函数默认值、字典键、哈希、浅拷贝的坑全都源于它。

不可变类型有 `int`、`float`、`complex`、`bool`、`str`、`bytes`、`tuple`、`frozenset`；可变类型有 `list`、`dict`、`set`、`bytearray` 和大多数自定义类实例。对不可变对象「修改」只是重新绑定名字，这决定了后面切片的复制语义与 `+=` 的行为差异。

| 类型 | 可变 | 哈希 | 典型用途 |
| --- | --- | --- | --- |
| `int` | 否 | 是 | 任意精度整数，没有溢出 |
| `float` | 否 | 是 | IEEE 754 双精度，有精度损失 |
| `complex` | 否 | 是 | 科学计算，`1+2j` |
| `bool` | 否 | 是 | `int` 的子类，`True == 1` |
| `str` | 否 | 是 | Unicode 文本序列 |
| `bytes` | 否 | 是 | 原始字节，`b"..."` |
| `tuple` | 否 | 视元素而定 | 定长记录、字典键 |
| `frozenset` | 否 | 是 | 可哈希的集合，作 key |
| `list` | 是 | 否 | 有序可重复序列 |
| `dict` | 是 | 否 | 键值映射，3.7+ 保插入序 |
| `set` | 是 | 否 | 去重与集合运算 |

## 数字：int 与 float

`int` 是任意精度的大整数，`2**100` 会得到精确结果，不会像 C/Java 那样溢出回绕。代价是大数运算变慢，并且与 C 扩展交互时可能溢出 `Py_ssize_t`。

`float` 才是坑最多的地方。`0.1 + 0.2 == 0.3` 为 `False`，因为 0.1、0.2 在二进制里是无限循环小数，只能近似存储。需要精确十进制时用 `decimal.Decimal("0.1")`；需要精确分数时用 `fractions.Fraction(1, 3)`。

```python title="numbers.py"
from decimal import Decimal
from fractions import Fraction
import sys

print(2**100)                      # 大整数，精确
print(0.1 + 0.2)                   # 0.30000000000000004
print(0.1 + 0.2 == 0.3)            # False
print(Decimal("0.1") + Decimal("0.2"))
print(Decimal("0.1") + Decimal("0.2") == Decimal("0.3"))
print(Fraction(1, 3) + Fraction(2, 3))   # 1
print(sys.float_info.max)
print(isinstance(True, int))       # True，bool 是 int 子类
```

比较浮点数用 `math.isclose(a, b, rel_tol=1e-9)`，不要手写 `abs(a - b) < 1e-9` 就完事——量级不同时绝对误差完全不适用。另外 `/` 总是返回 `float`，`//` 是向下取整（`-7 // 2 == -4`），只有 `divmod` 同时给出商与余数。

## 字符串与 bytes

`str` 是 Unicode 码点序列，`bytes` 是 0–255 的字节序列。两者之间的转换必须显式调用 `encode`/`decode`，编码默认是 UTF-8，但读写文件、网络传输时永远显式写出 `encoding="utf-8"` 更省心。

坑在这里：`len("é")` 可能为 1 也可能为 2，取决于它在源码文件里是预组合字符还是 `e` 加组合符。需要用户可见的「字符」数时，用 `unicodedata.normalize("NFC", s)` 先归一化。

f-string 是默认选择。3.12 起 f-string 可以复用外层引号、可以写反斜杠，嵌套也合法，这让 `%` 与 `.format` 只在读旧代码时才出现。

```python title="strings.py"
name = "世界"
n = 3
print(f"{name} x {n}")            # 3.12+ 可以嵌套同种引号
print(f'{"a" + "b":>6}')          # 表达式里出现引号
print(f"{0.1:0.3f} {10_000:,} {255:#x}")
print(f"{'ok':*>10}")             # 填充对齐

# 仍需认识的老写法
print("%s-%05d" % (name, n))      # C 风格，只用于读旧码
print("{}: {}".format(name, n))
```

常用方法记住这组就够用大部分日常：`split`/`rsplit`、`join`（必须是 `str.join(iterable)`，反转惯用法很常见）、`strip`/`lstrip`/`rstrip`（参数是字符集合不是前缀）、`replace`、`find`/`rfind`（找不到返回 `-1`，`index` 才是抛异常）、`startswith`/`endswith`（可传元组）、`casefold`（比 `lower` 更适合做大小写无关比较）。

| 方法 | 返回 | 注意点 |
| --- | --- | --- |
| `s.split(sep=None)` | `list[str]` | 不传 sep 时按空白折叠并去首尾 |
| `sep.join(parts)` | `str` | parts 必须全是 `str`，不能有数字 |
| `s.strip(chars)` | `str` | chars 是字符集合，不是子串 |
| `s.removeprefix(p)` | `str` | 3.9+，语义比 `lstrip` 清楚 |
| `s.find(t)` | `int` | 找不到返回 `-1` |
| `s.count(t)` | `int` | 统计非重叠出现次数 |
| `s.casefold()` | `str` | 大小写无关比较优先用它 |
| `s.startswith(t)` | `bool` | t 可以是元组，一次匹配多个 |

`bytes` 不可变，所以 `b[0]` 得到的是 `int` 而不是 `b"x"`；需要逐字节修改时用 `bytearray`，它支持 `append`、切片赋值和原地 `+=`。拼接大量文本用 `"".join(parts)` 或 `io.StringIO`，不要循环 `s += piece`。

## 容器：list、tuple、dict、set

`list` 有顺序、可重复、可变；`tuple` 一旦建好就不能改动，因此可哈希（元素都可哈希时），能当字典键；`dict` 3.7 起保证插入顺序，`set` 无序，迭代顺序与哈希有关。

`dict` 取值有两个入口：`d[k]` 缺失时抛 `KeyError`，`d.get(k, default)` 缺失时返回默认值。计数、分组这类任务别手写 `if k in d`，用 `collections.Counter` 和 `collections.defaultdict`，后者按 key 首次访问时自动调用工厂函数。

```python title="containers.py"
from collections import Counter, defaultdict

counts = Counter("abracadabra")
print(counts.most_common(2))       # [('a', 5), ('b', 2)]

groups = defaultdict(list)
for word in ["apple", "avocado", "banana", "blueberry"]:
    groups[word[0]].append(word)
print(dict(groups))

users = {1: "alice", 2: "bob"}
print(users.get(3, "unknown"))
users.setdefault(3, "carol")       # 只在缺失时写入
print(users)

a = {1, 2, 3}
b = {2, 3, 4}
print(a | b, a & b, a - b, a ^ b)
print(a.issubset(a | b))
print(frozenset({1, 2}))           # 可哈希，能作 dict 的 key
```

坑在这里：`set()` 空集合必须写成 `set()`，`{}` 是空字典。`set` 元素必须可哈希，塞进去一个 `list` 会立刻抛 `TypeError: unhashable type`。集合运算虽然直观，但 `a | b` 会新建集合，处理大集合时注意内存。

| 操作 | `list` | `tuple` | `dict` | `set` |
| --- | --- | --- | --- | --- |
| 追加 | `append`/`extend` | 不支持 | `d[k] = v` | `add`/`update` |
| 删除 | `pop(i)`/`remove`/`del` | 不支持 | `pop(k)`/`del` | `discard`/`remove` |
| 查找 | `index` | `index` | `d[k]`/`get` | `in`（O(1)） |
| 判断包含 | `in`（O(n)） | `in`（O(n)） | `in`（O(1)） | `in`（O(1)） |
| 排序 | `list.sort()` 原地 | `sorted` 返回新 | 按 key 排序用 `sorted` | `sorted(s)` |

## 切片：不越界的「复制」

切片语法是 `a[start:stop:step]`，左闭右开，索引越界不会报错：`a[100:]` 返回 `[]`，而 `a[100]` 抛 `IndexError`。`step` 为负时方向反转，此时 `start`/`stop` 的含义也随之反向，这是最容易写错的地方。

`a[:]` 与 `a.copy()` 都是浅拷贝（shallow copy），内层对象仍然共享；深拷贝要 `copy.deepcopy`。切片赋值可以改变列表长度，甚至清空列表，这是少数几个「原地修改」且能改变长度的语法。

```python title="slicing.py"
a = [0, 1, 2, 3, 4, 5]
print(a[-1], a[-2:])          # 5 [4, 5]
print(a[::-1])                # 反转
print(a[1:5:2])               # [1, 3]
print(a[100:])                # [] 不越界
print(a[::2])

a[1:3] = ["x", "y", "z"]      # 切片赋值改变长度
print(a)
a[:] = []                     # 原地清空，其他引用也看到为空
print(a)

s = "hello"
print(s[::-1])                # 字符串也能切片
```

坑在这里：`a[::-1]` 反转返回新对象，`list.reverse()` 才是原地；对 `str` 的切片同样创建新字符串，循环里反复切片大文本会有性能问题，这与后面讲的生成器有关。

## 推导式：一个表达式建一个容器

列表推导式 `[expr for x in it if cond]`、字典推导式 `{k: v for ...}`、集合推导式 `{expr for ...}`、生成器表达式 `(expr for ...)` 四种形态语法几乎一致。生成器表达式不立即求值、不占内存，这里只提一句，第 08 章会系统讲惰性求值与迭代协议。

推导式可以有多个 `for` 子句形成嵌套，但超过两层或者需要复杂条件时，写成普通循环反而更快读懂。可读性边界很简单：一眼看不出结果的，就别用推导式。

```python title="comprehensions.py"
words = ["Alpha", "beta", "gamma", "delta"]
print([w.upper() for w in words if len(w) > 4])
print({w: len(w) for w in words})
print({len(w) for w in words})

pairs = [(x, y) for x in range(3) for y in range(3) if x < y]
print(pairs)

matrix = [[1, 2], [3, 4]]
print([[v * 2 for v in row] for row in matrix])
print(list(v * 2 for v in [1, 2, 3]))
print(sum(v * v for v in range(10)))
```

注意 `[(v * 2) for v in ...]` 里嵌套推导的顺序：外层 `for` 写在前，与写两层 `for` 循环的顺序一致。在 Python 3 里推导式有自己的作用域，循环变量不会泄漏到外部。

## 解包与常用内置函数

多重赋值、`*rest`、`**` 合并字典、`zip`、`enumerate`、`sorted(key=...)` 构成了 Python 代码里最高频的「胶水」语法。要点是：`*` 在赋值时只能出现一次，在函数返回多值时本质是返回 tuple。

`sorted` 与 `min`/`max` 都接受 `key=`，`key` 只被调用一次，比手动 `cmp` 高效；多级排序用返回 tuple 的 key，`sorted(items, key=lambda p: (p.age, p.name))` 会按键元组逐级比较。

```python title="unpacking.py"
from operator import attrgetter
from dataclasses import dataclass

first, second, *rest = range(6)
print(first, second, rest)

point = (3, 4)
x, y = point
print(x, y)

base = {"a": 1, "b": 2}
merged = {**base, "c": 3, "b": 99}
print(merged)

names = ["amy", "bob"]
scores = [90, 85]
for i, (name, score) in enumerate(zip(names, scores), start=1):
    print(i, name, score)

names = ["amy", "bob", "cid"]
print(sorted(names, key=len))
print(list(zip(names, [3, 3, 3], strict=True)))
```

`zip(..., strict=True)` 是 3.10+ 的新参数，长度不一致时直接抛 `ValueError`，比静默截断安全得多。解包还能在 `for` 头里直接用：`for key, value in d.items()`。

## 真值判断、== 与 is

任何对象都能用在布尔上下文里。假值集合是：`False`、`None`、`0`、`0.0`、`0j`、`""`、`[]`、`()`、`{}`、`set()`，以及定义了 `__bool__` 返回 `False` 或 `__len__` 返回 `0` 的对象。其余都是真值。

坑在这里：`==` 比较值，`is` 比较身份（同一个对象）。判断 `None` 必须用 `is None`，因为 `None` 是单例；判断 `0` 不能用 `if not x`，因为空列表也是假值。小整数与短字符串有缓存，导致 `a is b` 偶尔为 `True`，这完全是实现细节，不能依赖。

```python title="truthiness.py"
from typing import Any

values: list[Any] = [0, 0.0, "", [], {}, set(), None, False]
for v in values:
    assert not v, repr(v)

print(10 // 3, 10 % 3, divmod(10, 3))
print(round(2.5), round(3.5))          # 银行家舍入：都是偶数
print(round(2.675, 2))                  # 2.67，二进制表示造成
print(abs(-7), len([1, 2]), max(1, 2, 3))
print(any([False, True]), all([True, 1, ""]))
print(list(map(str, [1, 2])), list(filter(None, [0, 1, 2])))
print(list(reversed([1, 2, 3])), list(range(2, 10, 3)))
```

`round` 用的是银行家舍入（round half to even），不是四舍五入；`round(2.5)` 得 2。金额计算不要碰 `round`，用 `Decimal` 的 `quantize`。

## 标准输入输出

`print` 的 `sep`、`end`、`file`、`flush` 四个参数几乎覆盖所有调试与日志场景；`input` 永远返回 `str`，读数字必须自己转换，读文件或管道时要知道它是按行返回的。

```python title="io_demo.py"
import sys

name = input("你的名字：")      # 交互运行时才会阻塞
value = input("一个整数：")

print("你好", name, sep=" | ")
print(f"翻倍：{int(value) * 2}")
print("进度", end="\r", flush=True)

lines = sys.stdin.read().splitlines()
print(f"标准输入里还剩 {len(lines)} 行")
```

::: tip 性能小习惯
字典与集合的成员判断是 O(1)，列表是 O(n)。在循环里反复 `in list` 是最常见的隐性性能问题，把列表换成 `set` 通常就够了。
:::

::: warn 浅拷贝不是复制
`b = a[:]`、`b = a.copy()`、`b = list(a)` 都只复制最外层。嵌套列表要逐个复制内层，或者直接用 `copy.deepcopy`，否则改 `b[0]` 会影响 `a[0]`。
:::

## 小结

- 不可变类型可哈希、可作字典键；可变类型不能，`list`、`dict`、`set` 都不可哈希。
- `int` 任意精度，`float` 是 IEEE 754 近似值；金额与精确十进制用 `Decimal`，比较浮点用 `math.isclose`。
- `str` 与 `bytes` 必须显式 `encode`/`decode`；3.12+ 的 f-string 可以嵌套引号和反斜杠。
- `dict` 3.7+ 保插入序，取值优先 `get`/`setdefault`，计数与分组用 `Counter`、`defaultdict`。
- 切片不越界、左闭右开、`step` 为负反转方向；切片是浅拷贝。
- 推导式四种形态语法一致，嵌套超过两层或逻辑绕就改回循环；生成器表达式留给第 08 章。
- `*rest`、`**merged`、`zip(..., strict=True)`、`key=` 是最高频的胶水语法。
- 假值集合记住 `0`、`""`、`[]`、`{}`、`None`；判空用 `not x`，判 `None` 用 `is None`。
