写一个 `utils.py`，`import` 它之后控制台多打印了一行日志；换个目录运行，`ImportError` 又冒了出来。两个现象背后是同一件事：`import` 是一条语句，执行时会真的运行被导入文件里的代码，而「找到哪个文件」取决于 `sys.path` 谁在最前。

## import 做了什么

`import foo` 的执行顺序可以拆成四步：

1. 查 `sys.modules`，命中就直接绑定已有模块对象，不再执行文件。
2. 未命中则交给 `sys.meta_path` 上的 finder（查找器）定位，默认先查内置与冻结模块，再遍历 `sys.path`。
3. 为模块创建对象、登记进 `sys.modules`，然后从头执行它的顶层语句。
4. 执行完把名字绑定到当前作用域；包登记的是 `__init__`。

```python title="inspect_import.py"
import sys

print("before:", "json" in sys.modules)
import json

print("after:", "json" in sys.modules)
print(json.__name__, json.__file__)
import json as again   # 只拿到缓存对象，不重新执行文件
print(again is json)
```

坑在这里：模块在第 3 步末就登记了，**顶层语句还在执行中**，循环导入拿到的因此是「半成品」。

### `__name__` 与 `__main__`

每个模块对象都有 `__name__`。`python foo.py` 直接运行时，被运行的文件得到特殊名字 `"__main__"` 而非文件名，于是同一份文件被运行和被导入时行为可以不同。这正是 `__main__` 守卫要解决的问题：

```python title="report.py"
def summarize(rows: list[int]) -> dict[str, int]:
    return {"count": len(rows), "total": sum(rows)}

if __name__ == "__main__":
    data = [3, 1, 4, 1, 5, 9, 2, 6]
    print(summarize(data))
```

`if __name__ == "__main__":` 就是「只有作为脚本直接执行时才跑这段」，不加守卫，导入就会顺带执行逻辑，即**导入副作用**。



::: warn 导入时只该做「定义」
模块顶层放常量、类与函数定义、以及必要的 import。不要读文件、连数据库、解析命令行参数、`input()`。需要副作用时封装成 `main()`，放进守卫里。
:::

## 包的形态与导入规则

包是带 `__init__.py` 的目录，把「模块」扩展成树：导入子模块会先执行父包的 `__init__`，再执行子模块本身。

```text title="package_layout.txt"
mybot/
├── __init__.py      # 包入口：导入时执行
├── cli.py           # python -m mybot.cli 的入口
├── core/
│   ├── __init__.py
│   └── engine.py
└── plugins/
    ├── __init__.py
    └── ping.py
```

| 形态 | 有 `__init__.py` | 典型用途 | 注意点 |
| --- | --- | --- | --- |
| 普通包 | 是 | 绝大多数项目与库 | `__init__` 会自动执行 |
| 命名空间包 | 否 | 插件、分片发布 | 拼错目录不报错，`__file__` 为 `None` |
| 单文件模块 | 不适用 | 小型工具、脚本 | 文件名即模块名 |
| zip 中的包 | 视内容而定 | 单文件分发 | 不能包含 C 扩展 |

### 绝对导入与相对导入

绝对导入从包的顶层写起；相对导入以当前模块所在包为基准，`.` 表示当前包，`..` 表示上一级：

```python title="mybot/core/engine.py"
from ..plugins import ping        # 上一级包的 plugins 子包
from . import helpers             # 同级模块

def run(name: str) -> str:
    return ping.reply(name) + helpers.suffix()
```

坑在这里：相对导入只在「模块属于某个包」时可用。直接 `python mybot/core/engine.py` 时它的 `__name__` 是 `__main__`，不属于任何包，`from . import` 直接 `ImportError`。改用 `python -m mybot.core.engine`。

### `__all__` 与 `from pkg import *`

`__all__` 是字符串列表，声明 `from 模块 import *` 导出的名字，也向 IDE 与检查器标记公开 API。没有它时，`import *` 导出所有不以下划线开头的名字，包的入口文件通常这样写：

```python title="mybot/__init__.py"
from .core.engine import run
from .plugins.ping import reply

__all__ = ["run", "reply"]
```

::: tip 别在生产代码里用 `import *`
它把来源藏起来，读者无法从名字反推模块，还会悄悄覆盖同名变量。只在交互式探索和包入口用，并始终配 `__all__`。
:::

## 导入的四个常见坑

**循环导入。** 调整结构：把共享部分下沉到低层模块（如 `mybot/types.py`），或把 import 挪进函数体延后执行。

**`sys.path` 与当前目录。** 脚本所在目录自动排在 `sys.path[0]`。「换个目录就找不到模块」几乎总是没走 `-m`，或没把项目根写进 `PYTHONPATH`。

**`python -m` 的意义。** `python -m pkg.mod` 先把项目根加入 `sys.path`，再从包的角度导入，相对导入正常。可以用 `importlib` 验证点分导入的行为：

**导入副作用。** 「导入即注册」的设计（装饰器在 import 时登记路由）必须保证文件确实被导入。

```python title="check_path.py"
import sys
from importlib import import_module

print(sys.path[0])
# 按点分路径导入子模块，拿到的是子模块而非顶层包
mod = import_module("json.decoder")
print(mod.__name__, mod.__package__)
```

## 标准库速查

下面按「数据加工、I/O、外部世界」三组过一遍，每项一句话加一个能直接跑的例子，完整全景见第 17 章。

`collections` 是专用容器：`Counter` 直接给出频次排名，`defaultdict(list)` 免写 `setdefault`，`deque(maxlen=N)` 是可限长队列。

```python title="lib_collections.py"
from collections import Counter, defaultdict, deque, namedtuple

words = "a b a c b a".split()
print(Counter(words).most_common(2))

groups = defaultdict(list)
for w in words:
    groups[w[0]].append(w)
print(dict(groups), deque([1, 2], maxlen=2))
point = namedtuple("Point", "x y")
print(point(1, 2)._replace(y=5))
```

`itertools` 是惰性迭代器工厂：`chain` 把多个序列串成一条流，`islice` 截取前 N 个且不复制，`product` 适合穷举参数组合。

```python title="lib_itertools.py"
from itertools import chain, groupby, islice, product

print(list(chain([1, 2], "ab")), list(islice(range(100), 3)))
print(list(product("ab", range(2))))
rows = [("r", 1), ("r", 2), ("s", 3)]
grp = groupby(rows, key=lambda r: r[0])
print([(k, [v for _, v in g]) for k, g in grp])
```

`functools` 处理函数：`lru_cache` 做记忆化，递归的 `fib(60)` 因此从指数级降到线性；`partial` 预绑定参数，`reduce` 折叠序列。

```python title="lib_functools.py"
from functools import lru_cache, partial, reduce

@lru_cache(maxsize=None)
def fib(n: int) -> int:
    return n if n < 2 else fib(n - 1) + fib(n - 2)

print(fib(60), partial(int, base=2)("1011"))
print(reduce(lambda a, b: a * b, [1, 2, 3, 4]))
```

`pathlib` 用 `/` 拼路径、跨平台分隔符由它处理；`json.dumps(..., ensure_ascii=False)` 能写出可读的中文。

```python title="lib_path_json.py"
import json
from pathlib import Path

folder = Path("data")
folder.mkdir(exist_ok=True)
p = folder / "config.json"
p.write_text(json.dumps({"owner": "dev"}), encoding="utf-8")
print(json.loads(p.read_text(encoding="utf-8"))["owner"], p.stem)
```

时间戳存 UTC，显示时才转本地。裸的 `datetime.now()` 假设了「本地时区」，跨时区必错；`zoneinfo` 读系统或 `tzdata` 包里的 IANA 时区库。

```python title="lib_time_zone.py"
from datetime import datetime, timezone
from zoneinfo import ZoneInfo

now = datetime.now(ZoneInfo("Asia/Shanghai"))
print(now.tzinfo, now.utcoffset(), now.astimezone(timezone.utc))
try:
    ZoneInfo("Mars/Olympus")
except Exception as exc:
    print("bad zone:", type(exc).__name__)
```

`re` 正则需要复用或出现在循环里时，先 `re.compile` 编成对象；`random.Random(seed)` 可避免污染全局状态；`statistics` 比手写累加少踩浮点坑。

```python title="lib_re_math.py"
import math
import random
import re
import statistics

m = re.search(r"(?P<name>\w+)=(?P<val>\d+)", "size=42 ok")
print(m.group("name"), m.group("val"))
print(re.sub(r"\s+", " ", "  多个   空白 ").strip())
nums = [random.uniform(0, 10) for _ in range(1000)]
print(round(statistics.mean(nums), 3), round(math.hypot(3, 4), 3))
```

`tempfile` 建临时目录并在 `with` 退出时清理；`subprocess` 调外部命令要传列表而非字符串，并加 `check=True` 让非零返回码抛异常。

```python title="lib_os_process.py"
import os
import subprocess
import sys
import tempfile

print(os.name, sys.version_info[:2])
out = subprocess.run(
    [sys.executable, "-c", "print(1 + 1)"],
    capture_output=True, text=True, check=True,
)
print(out.stdout.strip())
with tempfile.TemporaryDirectory() as tmp:
    note = os.path.join(tmp, "note.txt")
    with open(note, "w", encoding="utf-8") as fh:
        fh.write("hi")
    print(sorted(os.listdir(tmp)))
```

`argparse` 把参数解析成对象并自动生成 `--help`；`shutil` 覆盖文件操作里最不想手写的那部分。

```python title="lib_shutil_argparse.py"
import argparse
import shutil
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument("src", type=Path)
args = parser.parse_args()
shutil.copytree(args.src, Path("copy"), dirs_exist_ok=True)
print(shutil.disk_usage(Path("copy")).free)
```

| 模块 | 一句话 | 记住一个函数 |
| --- | --- | --- |
| `collections` | 专用容器 | `Counter` 计数 |
| `itertools` | 迭代器工具 | `islice` 截断无限序列 |
| `functools` | 高阶函数工具 | `lru_cache` 缓存 |
| `pathlib` | 面向对象路径 | `Path.read_text` |
| `json` | 文本序列化 | `json.loads` |
| `datetime` 与 `zoneinfo` | 时间与时区 | `ZoneInfo` 命名时区 |
| `re` | 正则 | `re.compile` |
| `statistics` | 统计量 | `mean` 与 `median` |
| `subprocess` | 调外部进程 | `run(check=True)` |
| `tempfile` 与 `shutil` | 临时目录与文件操作 | `TemporaryDirectory` |
| `argparse` | 命令行参数解析 | `add_argument(type=Path)` |

## 依赖管理与选型原则

依赖写进 `pyproject.toml` 的 `[project]` 段，由 uv 或 pip 解析安装（见第 2 章）。纪律只有一条：标准库优先，第三方库要用得值。

```toml title="pyproject.toml"
[project]
name = "mybot"
version = "0.3.1"
requires-python = ">=3.12"
dependencies = ["httpx>=0.27", "pydantic>=2.7"]
```

选标准库：功能够用、零依赖是硬要求、不想为几行逻辑添维护负担。

选第三方库：标准库明确不覆盖（`numpy` 的数组运算、`httpx` 的高阶 HTTP 特性）、或生态兼容重要（`pytest` 之于 `unittest`）。看维护频率与依赖树大小，而不是 star 数。

::: note 一个模块只能有一个名字
同一文件既能 `import mybot.mod` 又能作为 `__main__` 运行，内存里就会出现两份模块对象，模块级全局状态（缓存、注册表、单例）互不相通。统一用 `python -m` 可避开绝大多数这类问题。
:::

## 小结

- `import` 先查 `sys.modules`，未命中才定位、登记、执行顶层代码、绑定名字；同一模块只执行一次。
- 直接运行的文件 `__name__` 是 `"__main__"`，用守卫把脚本行为与导入行为分开，顶层不做 I/O。
- 模块在执行完前就登记进 `sys.modules`，这是循环导入半成品的来源；优先重构依赖层次。
- 普通包有 `__init__.py`，命名空间包没有；相对导入只在包内可用，用 `python -m` 运行包内模块。
- `__all__` 声明公开 API；生产代码尽量显式导入，少用 `import *`。
- 标准库按「数据加工 / I/O / 外部世界」记高频模块，完整 API 按需查文档。
- 依赖写进 `pyproject.toml` 并锁定；标准库能解决就不要引入依赖。
