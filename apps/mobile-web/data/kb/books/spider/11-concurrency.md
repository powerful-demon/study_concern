1000 个页面，单线程跑完要 13 分钟；打开任务管理器看，CPU 几乎全程睡着。把每个请求拆开看：建立连接几十毫秒、等待首字节几百毫秒、传输几十毫秒、解析几毫秒。真正消耗算力的部分不到总时间的百分之五。

爬虫慢，几乎从不因为算不动，而是因为在等。并发就是对「等」做并行：等待网络时可以去做别的请求。

## 先量清楚瓶颈在哪

优化之前先分解耗时，否则容易把力气花在解析器上。

```python title="time_breakdown.py"
import time

import requests

urls = [f"https://example.com/item/{i}" for i in range(5)]
t0 = time.perf_counter()
for u in urls:
    requests.get(u, timeout=10)
print("总计", f"{time.perf_counter() - t0:.2f}s")
```

若总耗时 ≈ 单页耗时 × 页数，而解析只占其中极小一段，答案就是并发，而不是换解析库或加正则。

## 线程池：最快见效的一步

同步库配线程池，几乎不改原有代码就能把吞吐提上去。`as_completed` 让结果按完成顺序返回，避免一个慢请求拖住整批。

```python title="thread_pool.py"
from concurrent.futures import ThreadPoolExecutor, as_completed

import requests

URLS = [f"https://example.com/item/{i}" for i in range(200)]


def fetch(url: str) -> tuple[str, int]:
    r = requests.get(url, timeout=10)
    return url, len(r.text)


ok, failed = [], []
with ThreadPoolExecutor(max_workers=8) as pool:
    futures = {pool.submit(fetch, u): u for u in URLS}
    for fut in as_completed(futures):
        try:
            ok.append(fut.result())
        except Exception as exc:
            failed.append((futures[fut], repr(exc)))
print("成功", len(ok), "失败", len(failed))
```

三个细节：`submit` 比 `map` 好在能单独处理异常；`fut.result()` 必须放进 `try`，否则一个失败会让整批中断；`futures` 字典把 future 映射回 URL，出错时才知道是哪条链接。

::: warn Session 不是线程安全的
`requests.Session` 的文档写明它并非为多线程共享而设计，连接池与 Cookie 在并发下可能互相干扰，表现为随机丢 Cookie 或连接报错。一个线程一个 Session，用 `threading.local()` 管理。
:::

```python title="thread_local.py"
import threading

import requests

local = threading.local()


def get_session() -> requests.Session:
    if not hasattr(local, "session"):
        local.session = requests.Session()
        local.session.headers["User-Agent"] = "Mozilla/5.0"
    return local.session
```

## 进程池：只在 CPU 真的忙时才用

Python 有全局解释器锁，线程无法并行执行字节码。正则回溯、复杂 XPath、图片处理这类吃 CPU 的环节，放进线程池不会有任何提速，只会让调度变复杂。

```python title="process_pool.py"
from concurrent.futures import ProcessPoolExecutor

from bs4 import BeautifulSoup

PAGES = ["<div><h3>a</h3></div>", "<div><h3>b</h3></div>"]


def parse(html: str) -> str:
    return BeautifulSoup(html, "lxml").h3.get_text(strip=True)


with ProcessPoolExecutor(max_workers=4) as pool:
    print(list(pool.map(parse, PAGES)))
```

代价是序列化：任务与结果都要在进程间传递，传大对象时开销可能超过省下的计算时间。经验分界线——单页解析超过 50 毫秒才考虑进程池，否则纯属自找麻烦。

## asyncio 与 aiohttp

协程在单线程内切换，没有线程创建与切换成本，几千个并发连接是常规水平而非极限。

```python title="aio_basic.py"
import asyncio

import aiohttp

URLS = [f"https://example.com/item/{i}" for i in range(200)]
LIMIT = asyncio.Semaphore(16)


async def fetch(session, url: str) -> int:
    async with LIMIT:
        async with session.get(url) as resp:
            return len(await resp.text())


async def main() -> None:
    async with aiohttp.ClientSession() as session:
        tasks = [fetch(session, u) for u in URLS]
        sizes = await asyncio.gather(*tasks)
    print("完成", len(sizes), "总字节", sum(sizes))


asyncio.run(main())
```

四个必须照做的点：`ClientSession` 复用到底，每次请求新建会丢掉连接池；`Semaphore` 控制并发，不设上限时 `gather` 会一次性创建几千个连接；`gather` 默认在第一个异常处整体失败，要 `return_exceptions=True` 才不丢结果；读取响应体必须在 `async with` 块内完成，出了块就关闭了。

::: danger 不要一次性 gather 十万个 URL
`gather` 会把所有协程同时实例化并推进到第一次挂起，内存随任务数线性增长，十万个 URL 足以吃掉几个 G。做法是分批：每批几百到一千，批内并发，批间串行。
:::

```python title="batch.py"
import asyncio


async def run_batch(urls):
    tasks = [fetch(u) for u in urls]
    return await asyncio.gather(*tasks, return_exceptions=True)


async def main(urls, size=200):
    for i in range(0, len(urls), size):
        chunk = urls[i:i + size]
        results = await run_batch(chunk)
        bad = sum(isinstance(r, Exception) for r in results)
        print(i, len(chunk), "失败", bad)
```

## httpx 的双 API

`httpx` 同时提供同步与异步两套接口，签名几乎一致，切换成本极低。需要 HTTP/2 时也只差一个参数。

```python title="httpx_demo.py"
import asyncio

import httpx

resp = httpx.get("https://example.com/", timeout=10)
print(resp.status_code)


async def main() -> None:
    async with httpx.AsyncClient(http2=True) as client:
        r = await client.get("https://example.com/")
        print(r.status_code)


asyncio.run(main())
```

选择上有个实用判断：代码里已有大量 `requests` 的会话与代理配置，用线程池改写风险最小；新项目、要接入 `asyncio` 服务、或必须用 HTTP/2，直接上 `httpx` 或 `aiohttp`。

## 并发数与限速

并发数不是越高越好。它受三个约束：目标站点的承受能力、本机文件描述符与内存、以及被限速的临界点。前两个可以算，第三个只能测：从每秒 1 个开始阶梯提升，记录每一级的拦截率，取「拦截率开始上升」的前一档作为工作值。

| 目标类型 | 建议并发 | 依据 |
| --- | --- | --- |
| 小型个人站点 | 2 到 4 | 带宽与稳定性有限 |
| 普通商业站点 | 5 到 10 | 常规限流阈值 |
| 有官方 API | 按文档配额 | 文档写的上限就是上限 |
| 自家内网服务 | 20 以上 | 资源可控 |

要的是「稳定的每秒 N 个」，而不是「同时开 N 个」。前者是速率，后者是并发度，两者在高延迟下差别巨大。

```python title="limiter.py"
import asyncio

import aiohttp
from aiolimiter import AsyncLimiter

limiter = AsyncLimiter(5, 1)  # 每秒 5 个


async def fetch(session, url):
    async with limiter:
        async with session.get(url) as resp:
            return resp.status
```

`AsyncLimiter(5, 1)` 表示 1 秒内最多 5 次，是滑动窗口而非固定间隔，突发被削平后长期速率精确。没有这个库时可以手写：每次请求前 `await asyncio.sleep(max(0, next_at - now))`，然后 `next_at += 1 / qps`。

## 超时、重试与失败重跑

超时是必填项。不设超时时，一个卡住的连接能让整个批次挂到天荒地老。重试要分级，不是所有错误都值得重试。

| 错误类型 | 是否重试 | 策略 |
| --- | --- | --- |
| 连接超时 | 是 | 立即重试，最多 3 次 |
| 读超时 | 是 | 指数退避 |
| 429 或 503 | 是 | 按 `Retry-After` 等待 |
| 403 或 401 | 否 | 检查权限与凭证 |
| 404 | 否 | 记录并跳过 |
| JSON 解析失败 | 视情况 | 先保存原文再分析 |

```python title="retry_tenacity.py"
import requests
from tenacity import (retry, retry_if_exception_type,
                      stop_after_attempt, wait_exponential)


@retry(retry=retry_if_exception_type(requests.Timeout),
       wait=wait_exponential(multiplier=1, max=20),
       stop=stop_after_attempt(4), reraise=True)
def get(url: str) -> requests.Response:
    return requests.get(url, timeout=10)
```

重试次数乘以并发数，就是最坏情况下的瞬时压力。5 次重试配 20 并发，等于对同一个接口打出 100 次请求。失败的请求不能只打日志，要落盘，否则重跑时无从下手；重跑脚本读回这批 URL 用小并发重放，三轮仍失败的直接进死信队列。

```python title="failures.py"
import json
from pathlib import Path

FAIL = Path("failures.jsonl")


def save_failure(url: str, err: str) -> None:
    with FAIL.open("a", encoding="utf-8") as f:
        f.write(json.dumps({"url": url, "err": err}) + "\n")


def load_failures() -> list[str]:
    text = FAIL.read_text(encoding="utf-8") if FAIL.exists() else ""
    rows = text.splitlines()
    return [json.loads(row)["url"] for row in rows]
```

## 队列与内存控制

生产速率与消费速率不一致时，用队列解耦。`asyncio.Queue` 带 `maxsize`，满了会反压生产者，天然形成背压控制。

```python title="queue_consumer.py"
import asyncio


async def worker(q: asyncio.Queue) -> None:
    while True:
        item = await q.get()
        try:
            await asyncio.sleep(0.1)  # 换成真实请求
        finally:
            q.task_done()


async def main() -> None:
    q: asyncio.Queue = asyncio.Queue(maxsize=100)
    workers = [asyncio.create_task(worker(q)) for _ in range(4)]
    for i in range(500):
        await q.put(i)
    await q.join()
    for w in workers:
        w.cancel()
```

`task_done()` 必须放在 `finally` 里，否则一次异常就让 `q.join()` 永远等下去，这是队列卡死最常见的原因。`maxsize` 不设时，生产者的速度只受内存限制。

## 取消与优雅退出

任务跑到一半被 Ctrl+C 或容器销毁，最怕数据半写、断点丢失。正确处理 `CancelledError` 是基本要求。

```python title="graceful.py"
import asyncio
import signal

STOP = asyncio.Event()


async def main() -> None:
    loop = asyncio.get_running_loop()
    loop.add_signal_handler(signal.SIGINT, STOP.set)
    task = asyncio.create_task(asyncio.sleep(3600))  # 换成真实任务
    await STOP.wait()
    task.cancel()
    try:
        await task
    except asyncio.CancelledError:
        print("已停止，进度已保存")


asyncio.run(main())
```

两个要点：`CancelledError` 在 3.8 之后继承自 `BaseException`，`except Exception` 抓不到，必须单独捕获；捕获后要么重新 `raise`，要么做完了收尾，绝不要静默吞掉。

::: note Windows 上的差异
`loop.add_signal_handler` 在 Windows 的默认事件循环里不受支持，会抛 `NotImplementedError`。跨平台写法是 `signal.signal(signal.SIGINT, handler)` 配合 `asyncio.Event`，或直接在 `except KeyboardInterrupt` 里收尾。
:::

## 三种模型怎么选

| 方案 | 代码复杂度 | 吞吐 | 调试难度 | 适用场景 |
| --- | --- | --- | --- | --- |
| 同步串行 | 最低 | 最低 | 最容易 | 几十到几百页 |
| 线程池 | 低 | 中高 | 中 | 现成 requests 代码 |
| 进程池 | 中 | 看核数 | 难 | 单页解析超过 50 毫秒 |
| asyncio | 高 | 最高 | 最难 | 数千连接、长时间运行 |

::: key 一条实用的取舍线
代码里已有成熟的同步逻辑，用线程池，改动最小；新项目且要长期跑，用 asyncio；解析吃掉一半以上时间，才把解析环节单独放进进程池。三种手段可以组合，但每加一层都多一份调试成本。
:::

## 小结

- 爬虫慢是因为在等，先量出等待与计算的占比，再决定优化方向。
- 线程池最快见效，`as_completed` 收集结果，异常必须逐条捕获。
- `requests.Session` 不能跨线程共享，一线程一 Session，用 `threading.local` 管理。
- 进程池只解决 CPU 密集，线程在 GIL 下没有并行收益，序列化开销要算进去。
- asyncio 配 `ClientSession` 与 `Semaphore`，复用会话、限制并发、别一次性 `gather` 十万个。
- 并发要的是稳定速率而不是瞬时并发度，用令牌桶或 `AsyncLimiter` 控速。
- 超时必填，重试分级并带指数退避，失败请求落盘再单独重跑。
- 队列设 `maxsize` 形成背压，`task_done()` 放 `finally`，退出时正确处理 `CancelledError`。
