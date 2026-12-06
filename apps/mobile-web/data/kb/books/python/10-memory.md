`a is b` 对两个 `257` 返回 `False`，同一个函数用默认参数 `items=[]` 调用两次，第二次拿到的是第一次留下的元素。这些「玄学」都来自同一套机制：一切值都是对象，变量只是名字，而名字与对象的绑定决定了它活多久。

## 一切皆对象

`id()` 给出对象在本次运行中的唯一标识（CPython 里就是内存地址），`type()` 给出类型，两者在对象生命周期内不变。变量只是名字，赋值是把名字绑定到对象上，不复制对象。

```python title="object_model.py"
a = [1, 2, 3]
b = a
print(a is b, id(a) == id(b))

a.append(4)
print(b)

x = 10
y = x
print(id(x) == id(y))
y = y + 1
print(id(y) != id(x), x, y)
```

`y = y + 1` 不是修改整数，而是算出新整数 `11` 并让 `y` 指向它，`x` 仍指向 `10`。**可变对象原地改，不可变对象只能重新绑定**，这是后面所有坑的源头。

| 容器或类型 | 可变性 | 原地修改 | 哈希可用 | 作为字典键 |
| --- | --- | --- | --- | --- |
| `int`、`float`、`str`、`bytes` | 不可变 | 否 | 是 | 可以 |
| `tuple` | 不可变 | 否 | 元素可哈希才可用 | 可以 |
| `frozenset` | 不可变 | 否 | 是 | 可以 |
| `list`、`dict`、`set` | 可变 | 是 | 否 | 不可以 |
| `bytearray` | 可变 | 是 | 否 | 不可以 |

`isinstance(obj, cls)` 沿继承链判断，`type(obj) is cls` 要求精确匹配。判断「是不是某类东西」用前者，只有确实需要排除子类时才用后者。

## 引用计数：为什么「立即回收」

CPython 用混合策略：**引用计数（reference counting）** 为主，辅以**分代 GC** 收拾循环引用。名字、容器元素、属性或参数指向对象时计数加一，解除则减一，降到 `0` 立刻释放。这就是「局部变量离开作用域，文件对象马上关闭」的原因：不是 GC 定时运行，而是计数在那一刻归零。

```python title="refcount.py"
import sys
obj = object()
print(sys.getrefcount(obj))
aliases = [obj, obj]
print(sys.getrefcount(obj))
del aliases
print(sys.getrefcount(obj))
```

`sys.getrefcount` 的参数本身也是临时引用，所以结果永远比你以为的多 1。这是一个诊断工具，不是可以依赖的常量。

::: warn 引用计数的代价
引用计数让内存回收变成「随时可能发生的写操作」，在多线程里需要原子操作，在循环引用上失效。真正只靠引用计数的实现会泄漏环，所以 CPython 才需要额外的分代 GC。自由线程构建（3.13+ 的实验性 no-GIL 解释器）为此改用了偏向式引用计数，细节见第 11 章。
:::

## 循环引用与分代 GC

两个对象互相持有，计数永远到不了 0，这就是循环引用，分代 GC 专门扫这种不可达的环：

```python title="cyclic_gc.py"
import gc


class Node:
    def __init__(self, name: str) -> None:
        self.name = name
        self.peer = None

a, b = Node("a"), Node("b")
a.peer, b.peer = b, a
print(gc.is_tracked(a), gc.get_threshold())
del a, b
print("collected:", gc.collect())
```

**分代**的意思是：新对象在第 0 代，熬过一次回收就晋升到第 1 代，再到第 2 代。GC 只频繁扫年轻代，因为活得越久的对象越大概率继续活。默认阈值 `(700, 10, 10)` 表示第 0 代分配增长 700 次触发一次第 0 代回收，第 0 代回收 10 次触发一次第 1 代，依此类推。

- `gc.collect()`：立即全量回收，压测前清场、内存测试取基线时用。
- `gc.disable()`：关掉自动分代回收，适合「启动时建好大量长期对象、之后不再产生环」的服务，避免随机暂停；但必须确认没有泄漏。
- `gc.freeze()`：把现有对象移入永久代不再扫描，常用于预分叉服务器在 fork 前调用。
- `gc.set_debug(gc.DEBUG_SAVEALL)`：把垃圾留在 `gc.garbage`，排查「这个环为什么没被收」。
- `gc.get_referrers(obj)`：列出谁在引用这个对象，找「谁把它留住了」时最直接。

## 小整数缓存与字符串驻留

CPython 预建了 `-5` 到 `256` 的整数对象，并合并编译期能确定的相同字符串常量（驻留，interning）。所以有些 `is` 成立，有些失败：

```python title="cache_intern.py"
import sys

# 同一段源码里的字面量会共享缓存对象
print(256 is 256)
print(int("257") is 257)
print(sys.intern("hello") is "hel" + "lo")
print("hello" is "hel" + "lo")
print(int("257") == 257)
```

**不要依赖这个行为。** `is` 比较的是同一个对象，缓存与驻留是实现细节，跨版本、跨构建（如自由线程构建）、跨表达式都可能变化。判断值相等永远用 `==`；`is` 只用于 `None`、`True`、`False`、`Ellipsis`、`NotImplemented` 以及与哨兵对象比较。`sys.intern` 在解析大量重复字符串时能省内存、加速查找，因为等值字符串哈希后可直接按指针比较。

`sys.intern` 把大量重复字符串（如日志字段名）映射到同一对象，能省内存、加速查找。

::: tip 为什么要缓存小整数
计数、索引、枚举值这类小整数出现频率极高，缓存免去反复分配与回收。代价是永不释放，但对小整数来说那正是它该有的行为。
:::

## 可变与不可变的深意

### 函数默认参数

默认值在**函数定义时**求值一次，并挂在函数对象的 `__defaults__` 上，每次调用共享同一个对象。可变默认参数就是经典事故：

```python title="mutable_default.py"
def good(item: str, bucket: list[str] | None = None) -> list[str]:
    if bucket is None:
        bucket = []
    bucket.append(item)
    return bucket

def bad(item: str, bucket: list[str] = []) -> list[str]:
    bucket.append(item)
    return bucket

print(good("a"), good("b"))
print(bad("a"), bad("b"))
```

规范写法是默认 `None`，在函数体内新建。哨兵值优于 `None` 的场景（`None` 是合法输入）就用一个模块级单例：`_MISSING = object()`。

### 浅拷贝与深拷贝

`copy.copy` 复制容器本身，**元素仍是原来的引用**；`copy.deepcopy` 递归复制所有层级。嵌套结构上的差异是无数 bug 的来源：

```python title="copy_depth.py"
import copy

row = [[0, 0], [1, 1]]
shallow = copy.copy(row)
deep = copy.deepcopy(row)
shallow[0][0] = 99
deep[0][1] = 77
print(row, shallow, deep)
```

`row` 被 `shallow` 的改动波及了，因为 `shallow[0]` 与 `row[0]` 是同一个列表，`deep` 则完全独立。**切片与 `list()` 也都是浅拷贝**：`[r[:] for r in matrix]` 只复制第一层，`[[""] * 3] * 4` 的四行其实是同一条列表。

`deepcopy` 处理不可拷贝对象（文件、锁、连接）时，可在类上定义 `__deepcopy__(self, memo)`；它也慢，对大数据结构要谨慎，优先考虑不改原对象的不可变数据结构。

::: danger 默认参数的「可变」不只是 list
`def f(x, seen={})`、`def f(cb, cache={})`、`def f(t=datetime.now())` 都属于同一类错误：默认值在定义时求值一次。后者更隐蔽，时间戳永远停在模块导入那一刻。
:::

## `__slots__` 与内存测量

普通实例用 `__dict__` 存属性，字典本身的固定开销不小。`__slots__` 声明允许的属性名后，解释器改用固定槽位存储，省下整个字典，也禁止动态添加属性。

```python title="slots_demo.py"
import sys


class PointPlain:
    def __init__(self, x: float, y: float) -> None:
        self.x, self.y = x, y


class PointSlots:
    __slots__ = ("x", "y")

    def __init__(self, x: float, y: float) -> None:
        self.x, self.y = x, y

print(sys.getsizeof(PointPlain(1, 2)))
print(sys.getsizeof(PointSlots(1, 2)))
print(hasattr(PointPlain(1, 2), "__dict__"))
print(hasattr(PointSlots(1, 2), "__dict__"))
```

`sys.getsizeof` 只统计对象自身，**不含**它引用的对象，比较容器大小时帮助有限。要看「实际分配了多少」用 `tracemalloc`：

```python title="tracemalloc_demo.py"
import tracemalloc

tracemalloc.start()
snap1 = tracemalloc.take_snapshot()
rows = [{"id": i, "name": f"user-{i}"} for i in range(20_000)]
snap2 = tracemalloc.take_snapshot()
for stat in snap2.compare_to(snap1, "lineno")[:3]:
    print(stat)

current, peak = tracemalloc.get_traced_memory()
print(f"current={current // 1024} KiB peak={peak // 1024} KiB")
```

`__slots__` 的限制：不能与实例 `__dict__` 并存（除非显式加 `"__dict__"`），不支持多继承中的布局冲突，且不能让 `dataclass` 的默认值机制完全照旧——`@dataclass(slots=True)` 是推荐的写法。大量小对象（点、事件、树节点）才值得，几十个对象的类不必操心。

`memory_profiler`（`pip install memory-profiler`）用 `@profile` 装饰器逐行报告内存增量，适合定位「哪一行在大对象潮里占了大头」。它靠定期采样进程的 RSS，对被 `gc.freeze()` 或 C 扩展分配的内存同样有效。

## 弱引用

弱引用（weak reference）不增加引用计数：它指向一个对象，但不阻止对象被回收；对象没了，弱引用自动失效（访问返回 `None` 或抛 `ReferenceError`，取决于用的是 `ref()` 还是 `proxy`）。

典型用途：缓存不阻止回收、观察者列表不造成泄漏、父子节点互相引用但不形成环。

```python title="weakref_demo.py"
import weakref

class Session:
    def __init__(self, sid: str) -> None:
        self.sid = sid

cache = weakref.WeakValueDictionary()
cache["abc"] = Session("abc")
print(cache["abc"].sid)
print(len(cache))
del cache["abc"]
print(len(cache))
```

`WeakValueDictionary` 让「只要还有人用就留着，没人用就自动清掉」的缓存成为一行代码；`WeakSet` 可做不阻止回收的登记表。

坑在这里：`int`、`str`、`tuple` 等不可变类型通常不支持弱引用，需要时得套一个包装类。`weakref.ref(obj)` 在对象被回收后返回 `None`，访问弱引用前必须判空。

## 性能观测

先测量再优化，只在真热点上动手：

- `timeit`：比较同一小段代码的多种写法，自动多次运行取最短/平均。
- `cProfile`：函数级累计耗时与调用次数，找出「谁吃掉了时间」，用 `pstats` 排序。
- `line_profiler`：`@profile` 装饰后逐行报告，定位函数内部那一行慢，第三方包，开销较大。

```python title="profile_demo.py"
import cProfile
import pstats
import timeit
stmt = "'-'.join(str(i) for i in range(50))"
print(timeit.timeit(stmt, number=2000))
print(timeit.repeat(stmt, number=2000, repeat=3))

def work() -> int:
    return sum(i * i for i in range(50_000))

cProfile.run("work()", "out.prof")
pstats.Stats("out.prof").sort_stats("tottime").print_stats(3)
```

| 工具 | 回答的问题 | 开销 | 输出 |
| --- | --- | --- | --- |
| `timeit` | 哪种写法更快 | 高（需多次重复） | 秒数 |
| `cProfile` | 哪个函数占大头 | 中 | 函数级调用树 |
| `line_profiler` | 函数里哪一行慢 | 高 | 逐行耗时 |
| `tracemalloc` | 内存涨在哪里 | 中 | 分配点统计 |

`tracemalloc` 解决内存问题，`timeit` 与 `cProfile` 解决 CPU 问题（`cProfile` 额外跟踪调用次数与子调用累计时间），`line_profiler` 在处理完 `cProfile` 的结论后再用。

`cProfile` 结果里 `tottime` 是函数自身耗时，`cumtime` 含被调用的子函数，`ncalls` 暴露「同一个函数被调了几万次」。

对 I/O 密集的代码，CPU 分析器只会告诉你「时间都在等待」——那时该看的是并发模型（第 11 章）。所有工具都基于采样或插桩，**被测代码要在真实规模上运行**，几十次迭代的微基准容易得出反直觉的结论。

::: note 关于 3.14 的解释器变化
3.14 的注解默认延迟求值（PEP 649），注解在对处访问时才被求值并缓存；自由线程构建与实验性 JIT 仍在演进。这些都不改变本章的语义——对象、引用、回收与拷贝规则由语言参考决定，不随实现优化而变。切换构建后若遇到 `is` 结果差异，正好说明它只是实现细节。
:::

## 小结

- 一切皆对象；`id` 标识身份、`type` 标识类型，赋值只绑名字。
- 可变对象原地改，不可变对象只能重新绑定，这是可变默认参数与浅拷贝问题的源头。
- CPython 以引用计数立即释放为主，分代 GC（默认阈值 `700/10/10`）收拾环。
- 小整数缓存与字符串驻留是实现细节，判断相等只用 `==`。
- 可变默认参数只在定义时求值一次，用 `None` 或哨兵值代替；切片与 `copy.copy` 只是浅拷贝。
- `__slots__` 省下实例字典、适合海量小对象；弱引用不阻止回收，缓存与观察者首选。
- 优化前先测量：`timeit` 比写法，`cProfile` 找热点，`line_profiler` 定位行。
- 解读 `cProfile` 先看 `tottime` 再看 `cumtime`，`ncalls` 异常大常是隐藏的循环开销。
- 弱引用只解决「不阻止回收」，不能代替显式的资源释放与 `with`。
