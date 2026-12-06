一段读 JSON 的代码报了 `KeyError`，另一段读网络请求的代码报了 `TimeoutError`，第三段逻辑判错却没报错。异常的价值不在于「让程序别崩」，而在于把「可预期的失败」与「真正的 bug」区分开，并让资源在失败时也被正确释放。理解层次怎么分、在哪里捕获、怎样保留原始原因、`with` 怎样保证收尾，调试时就不必靠猜。

## 异常层次

异常是对象，有继承树。捕获时按 MRO 匹配，先匹配到谁就由谁处理。简化后的主干：

```text title="exception_tree.txt"
BaseException
├── SystemExit            # sys.exit() 抛出，不是错误
├── KeyboardInterrupt     # Ctrl+C
├── GeneratorExit         # 生成器被 close()
└── Exception             # 业务异常的共同根
    ├── StopIteration
    ├── ArithmeticError
    │   └── ZeroDivisionError
    ├── LookupError
    │   ├── IndexError
    │   └── KeyError
    ├── OSError
    │   ├── FileNotFoundError
    │   ├── PermissionError
    │   └── TimeoutError
    ├── ValueError
    ├── TypeError
    ├── RuntimeError
    ├── AttributeError
    └── ImportError
        └── ModuleNotFoundError
```

`BaseException` 直下的三个成员用于「进程层面的退出信号」，它们不是程序逻辑错误。捕获 `BaseException` 会把 `KeyboardInterrupt` 一起吞掉，让 Ctrl+C 失效；正确的捕获粒度是 `Exception`，必要时再单独处理 `SystemExit`。

| 异常类型 | 典型来源 | 处理建议 |
| --- | --- | --- |
| `ValueError` | 值不合法，结构对 | 校验输入或转成业务异常 |
| `TypeError` | 类型或参数用法错 | 通常是 bug，不要静默捕获 |
| `KeyError` 与 `IndexError` | 查不存在的数据 | 用 `get`、`in` 或显式分支 |
| `OSError` 家族 | 文件、网络、权限 | 按子类分别处理 |
| `AttributeError` | 属性或方法不存在 | 检查拼写与协议 |

## try 的四个分支

`else` 只在 `try` 块**没有抛异常**时执行；`finally` 无论如何都执行。把「可能失败的语句」放进 `try`，把「依赖成功结果的后续逻辑」放进 `else`，可以避免误捕：

```python title="try_parts.py"
def parse_score(raw: str) -> int:
    try:
        score = int(raw)
    except (TypeError, ValueError) as exc:
        print("bad input:", exc)
        return 0
    else:
        return score * 2

for item in ["7", "x", None]:
    print(parse_score(item))
```

坑在这里：`return score * 2` 若也放进 `try`，一次整数转换之外的错误会被当成输入问题，诊断信息全丢。

### 多个 except 与 `as`

多个 `except` 从上到下匹配，**第一个匹配的生效**，所以子类要写在父类前面。多个类型用元组合并，`as e` 把异常对象绑定到局部名：

```python title="except_scope.py"
def load(value: object) -> str:
    try:
        return value.encode("utf-8").decode("ascii")
    except (AttributeError, UnicodeError) as e:
        return f"failed: {e}"
```

`e` 有一个反直觉的细节：`except` 块结束时，Python 会 `del e`。这是为了打破「异常对象 → traceback → 栈帧 → 局部变量 → 异常对象」的循环引用，避免内存泄漏。所以块外再引用 `e` 会 `NameError`，需要保留就先赋给另一个变量。

::: warn 不要裸写 except
`except:` 等价于捕获 `BaseException`，连 `KeyboardInterrupt` 与 `SystemExit` 都不放过。至少写 `except Exception`，并且尽量收窄到具体类型；捕获后必须记录或重抛，不要 `pass` 到底。
:::

## 异常链

当你在一个异常处理器里抛出另一个异常，Python 会保留两者关系：新异常是 `__context__`，提示「在处理这个异常时又出了错」。显式 `raise ... from exc` 则设置 `__cause__`，表示「我是由它引起的」，traceback 显示为「The above exception was the direct cause」。

```python title="chain.py"
class ConfigError(Exception):
    pass


def read_port(raw: str) -> int:
    try:
        return int(raw)
    except ValueError as exc:
        raise ConfigError(f"端口必须是整数: {raw!r}") from exc


try:
    read_port("80a")
except ConfigError as err:
    print(type(err.__cause__).__name__, err.__context__ is err.__cause__)
```

`raise X from None` 会压掉上下文，用于「底层细节对调用方无意义」时清理 traceback。在 `except` 块里写裸 `raise` 表示原样重抛，保留原 traceback，是「记录日志后再向上抛」的标准写法。注意 `raise` 只能出现在 `except`、`else` 或 `finally` 块里，否则会抛 `RuntimeError`。

```python title="reraise.py"
import logging


def risky(n: int) -> int:
    return 10 // n

try:
    risky(0)
except ZeroDivisionError:
    logging.exception("compute failed")
    raise
```

## 自定义异常

自定义异常要继承 `Exception`，命名以 `Error` 结尾，并携带足以定位问题的上下文。库的异常组织成包的公开 API，让调用方能精确捕获：

```python title="errors.py"
class AppError(Exception):
    """项目所有业务异常的基类。"""


class ValidationError(AppError):
    def __init__(self, field: str, reason: str) -> None:
        super().__init__(f"{field}: {reason}")
        self.field = field
        self.reason = reason

class NotFoundError(AppError):
    def __init__(self, resource: str, key: object) -> None:
        super().__init__(f"{resource} 不存在: {key!r}")
        self.resource = resource
        self.key = key
```

在包顶层 `__init__.py` 里 import 这些异常并写进 `__all__`，调用方就能 `from mypkg import NotFoundError`，而不必知道它们定义在哪个子模块。不要从 `BaseException` 继承，也不要让异常层次深过三层——捕获逻辑会变得难以推理。

## 什么时候不该用异常

异常不必避免，也不能当 `goto` 用。每次抛出与捕获都有开销——构造 traceback 比普通返回贵一个数量级，但 `try` 不抛异常时几乎免费；真正的问题是把正常分支写成异常，控制流难以阅读。

EAFP（Easier to Ask for Forgiveness than Permission，"先做，出错了再处理"）与 LBYL（Look Before You Leap，"先检查，再做"）的取舍：有竞态或检查代价高时用 EAFP，比如文件存在性检查——检查完到打开之间文件可能被删；检查本身廉价且失败代价高时用 LBYL，比如参数校验。

| 场景 | 推荐 | 理由 |
| --- | --- | --- |
| 字典取可能缺的键 | `d.get(k, default)` | 不抛异常，语义清楚 |
| 循环中的元素级失败 | `try` 包在循环体内 | 单个失败不影响整体 |
| 批量操作 | `try` 包在循环外 | 一次失败就整体回滚 |
| 文件存在后再打开 | 直接 `open` 并捕获 `OSError` | 避开检查与使用间的竞态 |
| 高频路径上的可预期分支 | `if` 判断 | 异常开销与可读性都不划算 |

::: tip 异常的边界放在哪里
函数内部用返回值或 `Optional` 表达「可能没有」；跨模块、跨层的失败用异常。在架构边界（HTTP handler、命令行入口、任务队列消费者）统一捕获，转换成用户可见的错误与日志，内部不重复捕获。
:::

## with 与上下文管理器

上下文管理器（context manager）用 `__enter__`/`__exit__` 把「获取资源—使用—释放」三段固定下来，保证释放代码在异常路径上也会执行：

```python title="manager_class.py"
import time


class Timer:
    def __init__(self, label: str) -> None:
        self.label = label

    def __enter__(self):
        self._t0 = time.perf_counter()
        return self

    def __exit__(self, exc_type, exc, tb) -> bool:
        cost = time.perf_counter() - self._t0
        print(f"{self.label}: {cost:.4f}s")
        return False

with Timer("loop"):
    sum(range(100_000))
```

`__exit__` 返回 `True` 表示「异常已处理，吞掉」，返回 `False`（或 `None`）则继续向上抛。绝大多数情况应返回 `False`；吞异常是极少数需要显式设计的行为。

嵌套 `with` 按**由内向外**退出，像洋葱一样。资源数量在运行时才确定，或者退出顺序有依赖，用 `ExitStack`：

```python title="nested_with.py"
from contextlib import ExitStack

with ExitStack() as stack:
    a = stack.enter_context(open("a.txt", "w", encoding="utf-8"))
    b = stack.enter_context(open("b.txt", "w", encoding="utf-8"))
    stack.callback(print, "cleanup")
    a.write("1")
    b.write("2")
print("both closed")
```

### `contextlib` 的几个常用工具

用 `@contextmanager` 装饰一个生成器，`yield` 之前是 `__enter__`、之后是 `__exit__`。如果 `yield` 处抛了异常，异常会在生成器内被抛出，可用 `try/finally` 收尾：

```python title="cm_gen.py"
import logging
from contextlib import contextmanager, suppress


@contextmanager
def error_scope(label: str):
    try:
        yield
    except Exception as exc:
        logging.warning("%s failed: %s", label, exc)
        raise
    finally:
        print(f"[{label}] exit")

with error_scope("demo"):
    print("body")

with suppress(FileNotFoundError):
    open("missing.txt", encoding="utf-8")
```

`suppress` 用于「已知可以忽略的少数异常」，比自己写 `try/except: pass` 更能表达意图；但只应包住**单条**已知会失败的语句。`@contextmanager` 的生成器**只能 yield 一次**，第二次 `next()` 会抛 `RuntimeError`。

::: note `with` 与异常链
在 `__exit__` 里抛出新异常，会替换正在传播的异常，并记录为它的 `__context__`。收尾代码失败时，日志里会同时看到「body 失败」与「关闭失败」——这通常正是你需要的诊断信息。
:::

### 异常组与 `except*`

Python 3.11 引入异常组 `ExceptionGroup`，用来把多个并发失败一起抛出（`asyncio.TaskGroup` 就依赖它）。`except*` 按类型挑出匹配的子异常分别处理，不匹配的留在组里继续向上抛：

完整例子：

```python title="except_star.py"
def both() -> None:
    excs = [ValueError("v"), TypeError("t")]
    raise ExceptionGroup("批量失败", excs)

try:
    both()
except* ValueError as group:
    print("value:", len(group.exceptions))
except* TypeError:
    print("type handled")
```

普通 `except` 无法拆开异常组，所以并发任务的多重失败要用 `except*` 处理。

### 断言不是校验

`assert` 是给「不可能发生」的内部不变量用的调试工具：在 `python -O` 下整条语句会被移除。用它做输入校验，等于换一个优化开关程序就失去保护：

```python title="assert_vs_raise.py"
class InsufficientFunds(Exception):
    def __init__(self, balance: int, amount: int) -> None:
        super().__init__(f"余额 {balance} 不足以取出 {amount}")
        self.balance = balance
        self.amount = amount


def withdraw(balance: int, amount: int) -> int:
    if amount <= 0:
        raise ValueError("金额必须为正")
    if amount > balance:
        raise InsufficientFunds(balance, amount)
    return balance - amount
```

对外部来源的数据（请求参数、配置文件、命令行）用显式校验并抛 `ValueError`；`assert` 只留给内部不变量。

## 小结

- `Exception` 是业务异常的根，`SystemExit`、`KeyboardInterrupt`、`GeneratorExit` 不该被业务代码捕获。
- `else` 放依赖成功的后续逻辑，`finally` 保证释放，`except` 从上到下第一个匹配，子类写在前面。
- `except ... as e` 结束后 `e` 会被删除，要保留就另存变量；捕获后要么处理，要么记录并 `raise`。
- `raise ... from exc` 建立 `__cause__`，隐式链记录在 `__context__`，`from None` 剪掉嵌套。
- 自定义异常继承 `Exception`、携带上下文、作为包的公开 API，层次不超过三层。
- EAFP 与 LBYL 按检查代价与竞态风险取舍；异常用于失败，不用于高频的正常分支。
- `with` 保证异常路径上的释放；`suppress` 表达已知可忽略，`ExitStack` 处理运行时才知道的资源。
- `except*` 处理异常组；`assert` 只留给内部不变量，输入校验用显式异常。
