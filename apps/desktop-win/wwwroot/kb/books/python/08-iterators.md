`for x in data` 这行代码每天写几十遍，但很少人问：`data` 到底是「一堆数据」还是「一个按需产出的机器」？这两者混用时会出现 bug——同一个生成器传给两个函数，第二个函数拿到的是空结果，而且不报错。区别在协议：**可迭代对象**（iterable）承诺「能造出迭代器」，**迭代器**（iterator）是「一次性的、带游标的取数器」。生成器只是实现迭代器协议最省事的一种写法。

## 两个协议，两类对象

`__iter__` 返回一个迭代器；`__next__` 返回下一个元素，取完时抛 `StopIteration`。迭代器本身也必须实现 `__iter__` 且返回 `self`，这样「迭代器也是可迭代对象」，`for` 才能统一处理。

| 对象 | `__iter__` | `__next__` | 可重复遍历 |
| --- | --- | --- | --- |
| 可迭代对象：`list`、`dict` | 有，返回新迭代器 | 没有 | 可以 |
| 迭代器：生成器、`iter(list)`、`zip` | 有，返回 `self` | 有 | 不可以 |
| 生成器函数：含 `yield` 的 `def` | 调用后得到迭代器 | 不适用 | 每次新建 |
| 生成器表达式：`(x * 2 for x in xs)` | 本身就是迭代器 | 不适用 | 不可以 |

```python title="protocol.py"
xs = [1, 2, 3]
it = iter(xs)

print(hasattr(xs, "__next__"), hasattr(it, "__next__"))
print(iter(it) is it, type(it).__name__)
print(next(it), next(it), next(it))
print(list(it))
```

坑在这里：列表是**容器**，`for` 每次调用 `__iter__` 新建游标，所以能反复遍历；迭代器自己就是游标，遍历完再 `list(it)` 得到 `[]`。参数标注成「可迭代对象」却传入迭代器，第二次消费就什么都拿不到。

## for 循环的展开

`for` 只是语法糖。展开后是显式的 `iter()` 加循环加异常捕获：

```python title="for_expand.py"
def show(items):
    it = iter(items)
    while True:
        try:
            item = next(it)
        except StopIteration:
            break
        print(item)

show([10, 20])
show(x * x for x in range(3))
```

这也解释了「循环里改列表会跳元素」：游标与长度错位了。要改就遍历副本 `for x in list(xs):`；`next(it, default)` 则省掉 `StopIteration`。

## 生成器函数

函数体里出现 `yield`，调用它时函数体不执行，而是返回一个生成器对象。每次 `next()` 恢复执行到下一个 `yield` 并暂停，**全部局部变量都被保留**。

```python title="gen_basic.py"
def countdown(n: int):
    print("start")
    while n > 0:
        yield n
        n -= 1
    print("done")

g = countdown(3)
print(type(g).__name__)
print(next(g), *g)
```

输出里 `start` 出现在第一次 `next` 时才打印，之后是 `3 2 1 done`——`done` 是在取到最后一个值之后的再一次 `next` 里执行的，触发 `StopIteration`。

### `send` / `throw` / `close`

生成器是暂停在执行中间的函数，所以可以双向通信。`send(v)` 把 `v` 作为当前 `yield` 表达式的值，并把生成器推进到下一个 `yield`：

```python title="gen_send.py"
def accumulator():
    total = 0
    while True:
        item = yield total
        if item is None:
            break
        total += item

acc = accumulator()
print(next(acc), acc.send(5), acc.send(7))
acc.close()
print("closed")
```

- `send(v)`：把值送回 `yield` 处，首次须先 `next()` 启动。
- `throw(exc)`：在暂停点抛出异常，不捕获则向上传播并结束生成器。
- `close()`：注入 `GeneratorExit` 释放资源；若内部捕获后继续 `yield`，抛 `RuntimeError`。

### `yield from` 委托

`yield from sub` 把控制权转交给子迭代器：子迭代器产出的值原样转发，其 `return` 值成为 `yield from` 表达式的值，`send`/`throw`/`close` 也一并转发。它让「分层的生成器」像函数调用一样自然：

```python title="gen_yield_from.py"
def inner(prefix: str):
    for i in range(2):
        yield f"{prefix}{i}"
    return "inner done"

def outer():
    result = yield from inner("x")
    yield result
    yield from range(2)

print(list(outer()))
```

## 生成器表达式与惰性求值

方括号是列表推导，圆括号是生成器表达式。前者立刻算完并占用内存，后者只产出一个迭代器，内存恒定：

```python title="lazy_memory.py"
import sys

expr = (x * x for x in range(1_000_000))
lst = [x * x for x in range(1_000_000)]
print(sys.getsizeof(expr), sys.getsizeof(lst))
print(sum(expr), sum(x * x for x in range(1000)))
```

传进 `sum`、`any`、`max` 这类聚合函数时直接写生成器表达式，不要先建列表。惰性的好处是省内存、能处理无限或超大序列、能提前短路；代价是「算到哪才知道错」、只能遍历一次、调试时看不到中间状态。

::: tip 只有终端消费时才用生成器
如果下游需要 `len()`、索引、多次遍历或排序，生成器反而添乱——要么先 `list()` 物化，要么干脆用推导式。选择标准是「消费一次还是消费多次」。
:::

## 三种典型用途

**逐行处理大文件。** 文件对象本身就是迭代器，按行惰性读取，内存占用与文件大小无关：

```python title="read_large.py"
from collections.abc import Iterable, Iterator
from pathlib import Path

def non_blank(lines: Iterable[str]) -> Iterator[str]:
    for line in lines:
        if line.strip():
            yield line.strip()

path = Path("access.log")
path.write_text("a 1\n\nb 2\n", encoding="utf-8")
with path.open(encoding="utf-8") as fh:
    print(list(non_blank(fh)))
```

**管道式处理。** 每个阶段都是生成器，数据像流过管道一样一枚一枚流转，阶段之间不缓冲整个集合：

```python title="pipeline.py"
from pathlib import Path

def read(path: Path):
    with path.open(encoding="utf-8") as fh:
        yield from fh

def parse(lines):
    for line in lines:
        name, _, score = line.partition(",")
        yield name.strip(), int(score)

def top(pairs, n: int):
    best = sorted(pairs, key=lambda p: -p[1])[:n]
    yield from best

path = Path("scores.csv")
path.write_text("ann, 91\nbob, 66\ncid, 77\n", encoding="utf-8")
print(list(top(parse(read(path)), 2)))
```

注意 `top` 里的 `sorted` 已经物化了一次——需要全局排序时惰性也就到头了。真正的惰性体现在 `read` 与 `parse` 逐行流动、从不整体驻留。

**无限序列。** `itertools.count` 是无限迭代器，配合 `islice`、`takewhile` 取到够为止：

```python title="infinite.py"
import itertools

squares = (i * i for i in itertools.count(1))
print(list(itertools.islice(squares, 5)))
print(list(itertools.takewhile(lambda x: x < 20, squares)))
# 上面一步就耗尽了：第二次得到空列表
```

`while True: yield ...` 让「无限」可以安全表达，何时停止由调用方决定。

## 自定义迭代类与生成器类

内置生成器无法直接保存业务状态或复用接口时，就手写类。最省事的写法是在 `__iter__` 里 `yield`，这样类是可迭代对象，每次遍历都得到新生成器：

```python title="range_like.py"
class CountUp:
    def __init__(self, stop: int) -> None:
        self.stop = stop

    def __iter__(self):
        yield from range(self.stop)

c = CountUp(4)
print(list(c), list(c))
```

要实现真正的迭代器（一次性），就同时写 `__next__` 并让 `__iter__` 返回 `self`：

```python title="iter_class.py"
class LineIter:
    def __init__(self, text: str) -> None:
        self._lines = iter(text.splitlines())

    def __iter__(self):
        return self

    def __next__(self) -> str:
        return next(self._lines).upper()

it = LineIter("ab\ncd")
print(next(it), next(it), list(it))
```

::: warn 迭代器类的状态坑
手动写的迭代器把游标挂在实例上，复用同一个实例第二次遍历会得到空结果。除非确实需要「一次性句柄」，否则优先 `__iter__` 里写生成器。
:::

## 协程雏形

生成器的暂停与恢复，正是协程（coroutine）的基础。Python 3.4 的 `@asyncio.coroutine` 配合 `yield from`，就是一个能「挂起等待」的生成器；3.5 之后换成 `async def` + `await`，语义更明确，事件循环仍然驱动协程的挂起与恢复。

```python title="gen_as_coro.py"
def co_routine():
    received = []
    while True:
        got = yield list(received)
        received.append(got)

c = co_routine()
next(c)
print(c.send("a"), c.send("b"))
```

这个模式——「调用方 send 数据、生成器处理并 yield 结果」——就是「生成器即协程」的最初形态。`await` 之于 `async def`，就像 `yield` 之于生成器：向调度器交出控制权。真正的并发模型、`TaskGroup` 与超时，见第 11 章。

## 生成器的常见坑

**只能遍历一次。** 最高频的 bug：函数返回生成器，调用方先 `sum()` 再 `list()`，第二次得到空。要么函数返回列表，要么文档写明「一次性迭代器」，调用方自己物化。

**生成器与 `return`。** `return value` 表示结束，值挂在 `StopIteration.value` 上；普通 `for` 看不到，`yield from` 能接住。

```python title="gen_return.py"
def guarded():
    yield 1
    return "finished"

g = guarded()
print(next(g))
try:
    next(g)
except StopIteration as exc:
    print("value:", exc.value)
```

**副作用时机。** 生成器体只在 `next()` 时执行，日志与计数器按消费节奏触发；另外耗尽后再 `next` 永远抛 `StopIteration`，`send` 未启动时抛 `TypeError`。

::: note 生成器与垃圾回收
一个被放弃的生成器对象在回收时会被 `close()`，在暂停点注入 `GeneratorExit`。所以 `with` 写在生成器里，资源会在停止消费时释放——但释放时机取决于引用计数与 GC，不能依赖「立刻」。
:::

## 小结

- 可迭代对象有 `__iter__`、能反复遍历；迭代器多一个 `__next__`、一次即尽，`iter(it) is it` 可判别。
- `for` 等价于 `iter()` 加循环 `next()` 再加捕获 `StopIteration`，遍历中改容器要遍历副本。
- 生成器函数调用时只造对象不执行，`next` 恢复运行到下一个 `yield`，局部状态全程保留。
- `send`/`throw`/`close` 提供双向通信，`yield from` 转发产出、返回值与控制信号。
- 生成器表达式惰性求值、内存恒定，适合单次消费；把它当管道中间层，数据就能一枚一枚流过。
- 典型场景：逐行读大文件、管道式处理、无限序列；多次遍历或排序则先物化。
- 手写迭代器类要把游标挂在实例上，除非确需一次性句柄，优先写生成器。
- 最大的坑是「只能遍历一次」，其次是副作用时机与 `StopIteration.value` 的取值。
- 暂停与恢复就是协程雏形，`async`/`await` 把它正式化为第 11 章的事件循环模型。
