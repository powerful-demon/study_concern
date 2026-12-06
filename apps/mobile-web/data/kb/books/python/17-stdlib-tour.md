这一章按「什么时候用什么」组织标准库。不求列表全，只求遇到问题时能想起该翻哪个模块。

## 一切从这里开始

| 模块 | 什么时候用 |
| --- | --- |
| `sys` | 解释器信息、`argv`、`exit`、`path` |
| `os` | 环境变量、进程、文件系统底层操作 |
| `pathlib` | 一切路径操作，**优先于 `os.path`** |
| `shutil` | 复制/移动/删除目录树、磁盘空间 |
| `glob` | 按模式找文件 |
| `tempfile` | 临时文件与目录 |

```python title="pathlib 常见操作"
from pathlib import Path

root = Path("data")
for p in root.rglob("*.csv"):        # 递归匹配
    print(p.name, p.stat().st_size)

out = root / "out" / "report.txt"    # 用 / 拼路径
out.parent.mkdir(parents=True, exist_ok=True)
out.write_text("hello", encoding="utf-8")
print(out.read_text(encoding="utf-8"))
print(out.with_suffix(".json"))      # data/out/report.json
print(Path.cwd(), Path.home())
```

::: key pathlib 为什么更好
`Path` 是对象而非字符串，拼接、取父目录、改后缀、读写、递归都内置；跨平台自动处理分隔符，也不会像 `os.path.join` 那样被绝对路径静默覆盖。
:::

## 数据结构

```python title="collections"
from collections import Counter, defaultdict, deque, namedtuple

words = "the quick brown the fox the".split()
print(Counter(words).most_common(2))     # [('the', 3), ('quick', 1)]

buckets = defaultdict(list)
for name in ["ann", "bob", "alex"]:
    buckets[name[0]].append(name)
print(dict(buckets))                      # {'a': ['ann', 'alex'], ...}

dq = deque([1, 2, 3], maxlen=3)
dq.appendleft(0)                          # 自动丢弃最右元素
print(list(dq))                           # [0, 1, 2]

Point = namedtuple("Point", "x y")
print(Point(1, 2).x)
```

| 类型 | 解决什么 |
| --- | --- |
| `Counter` | 计数、Top N |
| `defaultdict` | 免去判断 key 是否存在 |
| `deque` | 两端 O(1) 进出的队列 |
| `namedtuple` | 轻量不可变记录（需要默认值用 `dataclass`） |
| `OrderedDict` | 需要 `move_to_end` 时 |
| `ChainMap` | 多级配置合并查找 |

## 迭代工具

```python title="itertools 与 functools"
import itertools as it
from functools import lru_cache, partial, reduce

print(list(it.islice(it.count(10), 3)))         # [10, 11, 12]
print(list(it.chain([1, 2], [3])))              # [1, 2, 3]
print(list(it.pairwise([1, 2, 3])))             # [(1, 2), (2, 3)]
print(list(it.batched(range(7), 3)))            # [(0,1,2),(3,4,5),(6,)]

rows = [("a", 1), ("a", 2), ("b", 9)]
for key, group in it.groupby(rows, key=lambda r: r[0]):
    print(key, list(group))                     # 需先按 key 排序

@lru_cache(maxsize=None)
def fib(n: int) -> int:
    return n if n < 2 else fib(n - 1) + fib(n - 2)

add10 = partial(lambda a, b: a + b, 10)
print(add10(5), reduce(lambda a, b: a * b, [1, 2, 3, 4]))
```

::: warn groupby 只分组相邻元素
`itertools.groupby` 不会像 SQL 那样全局聚合，输入没按 key 排好序就会得到多个同名分组。先 `sorted(..., key=...)`。
:::

## 文本与格式

| 模块 | 用途 |
| --- | --- |
| `re` | 正则匹配、替换、命名分组 |
| `string` | `Template` 安全替换、字符集常量 |
| `textwrap` | 折行、缩短、缩进 |
| `difflib` | 文本差异对比 |
| `unicodedata` | 字符规范化、判断字符类别 |

```python title="re 的实用写法"
import re

log = "2024-05-01 12:00:03 ERROR user=ann code=500"
m = re.search(r"(?P<level>\w+) user=(?P<user>\w+)", log)
if m:
    print(m["level"], m["user"])          # ERROR ann

pattern = re.compile(r"\d+")              # 循环里先编译
print(pattern.sub("#", "a1b22"))          # a#b#
```

## 时间

```python title="datetime 与 zoneinfo"
from datetime import datetime, timedelta, timezone
from zoneinfo import ZoneInfo

now = datetime.now(ZoneInfo("Asia/Shanghai"))
print(now.isoformat(timespec="seconds"))

utc = now.astimezone(timezone.utc)
print((utc + timedelta(hours=8)).date())

# 解析 ISO 字符串
print(datetime.fromisoformat("2024-05-01T12:00:00+08:00"))
```

::: tip 时间处理的铁律
**存储和传输一律用 UTC 带时区的时间**，只在展示时转本地时区；不要用 `datetime.utcnow()`（返回 naive 时间，3.12 起已弃用），用 `datetime.now(timezone.utc)`。
:::

## 序列化与文件格式

| 模块 | 内容 |
| --- | --- |
| `json` | JSON 读写 |
| `csv` | 表格读写 |
| `configparser` | ini 文件 |
| `tomllib` | 读 TOML（3.11+，只读） |
| `pickle` | Python 对象序列化（**不要解析不可信数据**） |
| `sqlite3` | 内置数据库 |
| `zipfile` / `tarfile` | 压缩包 |
| `struct` | 二进制打包 |

```python title="json 与 csv"
import csv, json
from pathlib import Path

data = {"users": [{"name": "ann", "age": 30}]}
Path("out.json").write_text(
    json.dumps(data, ensure_ascii=False, indent=2), encoding="utf-8"
)

with open("out.csv", "w", newline="", encoding="utf-8") as f:
    writer = csv.DictWriter(f, fieldnames=["name", "age"])
    writer.writeheader()
    writer.writerows(data["users"])

with open("out.csv", newline="", encoding="utf-8") as f:
    print(list(csv.DictReader(f)))
```

::: danger pickle 是代码执行入口
`pickle.loads` 可以执行任意代码。只反序列化自己刚生成的数据；跨系统传输用 JSON / MessagePack / Protobuf。
:::

## 系统与进程

```python title="subprocess"
import subprocess

result = subprocess.run(
    ["git", "rev-parse", "--short", "HEAD"],
    capture_output=True, text=True, check=True,
)
print(result.stdout.strip())

# 流式读输出
proc = subprocess.Popen(
    ["ping", "-n", "2", "127.0.0.1"],
    stdout=subprocess.PIPE, text=True,
)
for line in proc.stdout:
    print(line, end="")
```

| 模块 | 用途 |
| --- | --- |
| `subprocess` | 调用外部命令 |
| `argparse` | 命令行参数解析 |
| `shlex` | 安全地拆分/拼接命令行字符串 |
| `platform` | 平台信息 |
| `signal` | 信号处理 |
| `atexit` | 退出前清理 |

::: note 什么时候不用 subprocess
需要复杂交互、伪终端或大量管道时，`pexpect` 或 `plumbum` 更好用；只是拿一次输出就 `subprocess.run(..., check=True)`。
:::

## 并发

| 模块 | 场景 |
| --- | --- |
| `threading` | I/O 密集、需要共享状态 |
| `queue` | 线程间安全传数据 |
| `multiprocessing` | CPU 密集、绕过 GIL |
| `concurrent.futures` | 线程/进程池的统一接口 |
| `asyncio` | 高并发 I/O、网络服务 |

```python title="线程池与异步"
from concurrent.futures import ThreadPoolExecutor
import asyncio


def fetch(url: str) -> str:
    return f"done:{url}"


with ThreadPoolExecutor(max_workers=4) as pool:
    print(list(pool.map(fetch, ["a", "b", "c"])))


async def main() -> None:
    async def work(i: int) -> int:
        await asyncio.sleep(0.1)
        return i

    async with asyncio.TaskGroup() as tg:
        tasks = [tg.create_task(work(i)) for i in range(3)]
    print([t.result() for t in tasks])


asyncio.run(main())
```

## 其它常用

| 模块 | 用途 |
| --- | --- |
| `functools` | `cache` / `partial` / `reduce` / `singledispatch` |
| `operator` | `itemgetter` / `attrgetter` 作排序 key |
| `contextlib` | `contextmanager` / `suppress` / `ExitStack` |
| `dataclasses` | 数据类与 `field` / `asdict` |
| `enum` | 枚举 |
| `typing` | 类型注解 |
| `abc` | 抽象基类 |
| `uuid` | UUID |
| `hashlib` / `hmac` / `secrets` | 摘要与安全随机 |
| `base64` | 编码转换 |
| `random` | 随机数（**不要用于安全场景**） |
| `statistics` | 基础统计 |
| `decimal` | 精确十进制运算（金额） |
| `fractions` | 分数 |
| `heapq` / `bisect` | 堆、有序插入 |
| `copy` | 浅/深拷贝 |
| `pprint` | 美化打印 |
| `traceback` | 异常栈处理 |
| `unittest.mock` | 打桩 |
| `logging` | 日志 |
| `warnings` | 废弃警告 |
| `webbrowser` / `urllib.parse` | URL 处理 |

```python title="contextlib 与 itertools 之外的常用小工具"
import heapq
from contextlib import contextmanager, suppress
from operator import itemgetter

print(heapq.nlargest(2, [5, 1, 9, 3]))          # [9, 5]

people = [{"n": "b", "a": 2}, {"n": "a", "a": 3}]
print(sorted(people, key=itemgetter("a")))      # 比 lambda 快

with suppress(FileNotFoundError):
    open("may-not-exist.txt").close()


@contextmanager
def tag(name: str):
    print(f"<{name}>")
    yield
    print(f"</{name}>")


with tag("div"):
    print("body")
```

## 小结

- 路径操作统一用 `pathlib`，递归、读写、拼接都比 `os.path` 清楚。
- `Counter`、`defaultdict`、`deque` 能消灭一大半手写样板代码。
- `itertools.groupby` 要求先排序，`itertools.batched`（3.12+）能直接分块。
- 时间一律 UTC + 时区，不要用 `utcnow()`。
- `pickle` 只处理自己生成的数据，跨系统传输用 JSON。
- 调外部命令用 `subprocess.run(..., check=True)`，不要拼字符串。
- 线程池、进程池、`asyncio` 按 I/O 与 CPU 的性质选，别混着用。
- 抽空把标准库模块列表翻一遍，很多「第三方包」其实标准库早就有。
