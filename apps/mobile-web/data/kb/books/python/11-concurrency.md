「Python 慢」和「Python 只能单核」是流传最广的两句话，它们都与一个东西有关：**GIL**。理解 GIL 才能选对并发模型；了解 3.14 的自由线程构建，才知道这条边界正在怎么移动。

## GIL 是什么

GIL（Global Interpreter Lock，全局解释器锁）是 CPython 解释器的一把锁：**同一时刻只有一个线程在执行 Python 字节码**。

这带来两个后果：

- CPU 密集的多线程**不会变快**，只会多出切换开销；
- I/O 密集的多线程**依然有收益**，因为线程在等待 I/O 时会释放 GIL。

```python title="验证 CPU 密集的多线程没有收益"
import threading
import time


def burn(n: int) -> int:
    total = 0
    for i in range(n):
        total += i * i
    return total


def run_serial(n: int, times: int) -> float:
    start = time.perf_counter()
    for _ in range(times):
        burn(n)
    return time.perf_counter() - start


def run_threads(n: int, times: int) -> float:
    start = time.perf_counter()
    threads = [
        threading.Thread(target=burn, args=(n,))
        for _ in range(times)
    ]
    for t in threads:
        t.start()
    for t in threads:
        t.join()
    return time.perf_counter() - start


if __name__ == "__main__":
    n = 5_000_000
    print(f"serial  {run_serial(n, 4):.2f}s")
    print(f"threads {run_threads(n, 4):.2f}s")   # 与 serial 接近
```

## 四种并发方式怎么选

| 场景 | 方式 | 原因 |
| --- | --- | --- |
| 等网络、等磁盘（I/O 密集） | `threading` 或 `asyncio` | 等待时释放 GIL |
| 大量并发连接 | `asyncio` | 单线程事件循环，开销极小 |
| 纯 CPU 计算 | `multiprocessing` | 每个进程独立解释器与 GIL |
| 少量前台任务、简单脚本 | 线程池 | 简单，无需改造成异步 |
| 需要大量进程间通信 | 多进程 + 共享内存或队列 | 进程隔离，通信有成本 |

::: key 一句话
**GIL 管的只是「同一进程里同时执行字节码的线程数」。** 用多进程绕开它，用异步 IO 在单线程里并发等待，都是在同一个限制下的正确解法。
:::

## 线程与锁

```python title="threading：共享状态要加锁"
import threading

counter = 0
lock = threading.Lock()


def worker(n: int) -> None:
    global counter
    for _ in range(n):
        with lock:
            counter += 1


if __name__ == "__main__":
    threads = [threading.Thread(target=worker, args=(100_000,))
               for _ in range(4)]
    for t in threads:
        t.start()
    for t in threads:
        t.join()
    print(counter)   # 400000
```

不加锁时 `counter += 1` 不是原子的，结果会小于 400000。常见同步原语：

| 原语 | 用途 |
| --- | --- |
| `Lock` | 互斥 |
| `RLock` | 可重入，同线程可重复获取 |
| `Semaphore` | 限制并发数 |
| `Event` | 线程间通知 |
| `Condition` | 条件等待 |
| `queue.Queue` | 线程安全队列，线程池首选 |

## 线程池与进程池

```python title="concurrent.futures：最省心的并发封装"
from concurrent.futures import ProcessPoolExecutor, ThreadPoolExecutor

import requests


def fetch(url: str) -> int:
    return len(requests.get(url, timeout=10).content)


def cpu_task(n: int) -> int:
    return sum(i * i for i in range(n))


if __name__ == "__main__":
    urls = [f"https://httpbin.org/delay/1?i={i}" for i in range(8)]

    with ThreadPoolExecutor(max_workers=8) as pool:
        sizes = list(pool.map(fetch, urls))     # I/O 密集

    with ProcessPoolExecutor() as pool:
        results = list(pool.map(cpu_task, [2_000_000] * 4))  # CPU 密集

    print(sizes, results)
```

`Executor` 的 `submit` 返回 `Future`，可以用 `as_completed` 按完成顺序处理，或者 `map` 按输入顺序拿结果。

## asyncio：单线程高并发

```python title="asyncio：并发等待，不并发计算"
import asyncio

import httpx


async def fetch(client: httpx.AsyncClient, url: str) -> int:
    resp = await client.get(url, timeout=10)
    return len(resp.content)


async def main() -> None:
    async with httpx.AsyncClient() as client:
        urls = [f"https://httpbin.org/delay/1?i={i}" for i in range(20)]
        async with asyncio.TaskGroup() as tg:
            tasks = [tg.create_task(fetch(client, u)) for u in urls]
    print([t.result() for t in tasks])


if __name__ == "__main__":
    asyncio.run(main())
```

`asyncio` 的关键点：

| 概念 | 说明 |
| --- | --- |
| `async def` | 定义协程函数，调用它只得到协程对象 |
| `await` | 挂起当前协程，让事件循环去跑别的任务 |
| `asyncio.run(main())` | 创建事件循环并运行到结束 |
| `asyncio.gather` | 并发多个协程，按顺序返回结果 |
| `asyncio.TaskGroup`（3.11+） | 结构化并发，一个失败会取消其余 |
| `asyncio.timeout`（3.11+） | 给整组操作设超时 |
| `asyncio.to_thread` | 把阻塞函数丢到线程池 |

::: warn 在 async 函数里调用阻塞代码
`time.sleep()`、`requests.get()`、同步数据库驱动，在 `async def` 里会把整个事件循环卡住。必须换异步库，或者用 `asyncio.to_thread()`。
:::

```python title="超时、限制并发、取消"
import asyncio


async def limited(tasks: list, limit: int = 10) -> list:
    sem = asyncio.Semaphore(limit)

    async def run(coro):
        async with sem:
            return await coro

    async with asyncio.timeout(30):
        return await asyncio.gather(*(run(t) for t in tasks))
```

## 多进程与共享数据

```python title="multiprocessing：绕开 GIL"
from multiprocessing import Pool


def square(x: int) -> int:
    return x * x


if __name__ == "__main__":
    with Pool(processes=4) as p:
        print(p.map(square, range(10)))
```

多进程的代价：**进程间通信要序列化**，共享大对象最好用 `multiprocessing.shared_memory`、`Value`/`Array` 或 `Manager`，或者改用专门的数值库（NumPy 在 C 层并行）。

## 3.14 的自由线程构建

Python 3.13 引入实验性的 free-threaded 构建（PEP 703），**3.14 起正式支持（PEP 779）**：可以安装不带 GIL 的解释器，多线程真正并行执行字节码。

```bash title="安装与验证"
# 官方安装器或 uv 提供的 free-threaded 版本
uv python install 3.14t
python3.14t -c "import sys; print(sys._is_gil_enabled())"
# False 表示 GIL 已关闭
```

现状与注意事项：

| 项目 | 说明 |
| --- | --- |
| 单线程性能 | 约为普通构建的 90%–95% |
| 依赖兼容 | 许多 C 扩展尚未声明支持，导入时可能自动重新启用 GIL |
| 生态成熟度 | 在提升，但生产使用前要逐个验证依赖 |
| 适用 | 大量 Python 级线程并行、且依赖已兼容的场景 |

::: note 现在该怎么选
**绝大多数项目还不需要 free-threaded 构建**。I/O 密集用 asyncio 或线程池，CPU 密集用多进程；等依赖都跟上之后，再把「多线程真并行」作为可选优化评估。
:::

## 小结

- GIL 让同一进程同时只有一个线程执行字节码，CPU 密集多线程无收益；
- I/O 密集用线程或 asyncio，CPU 密集用多进程；
- 共享状态要加锁，线程间通信用 `queue`。
- `Executor` 是线程池与进程池的统一入口；
- asyncio 里不能放阻塞调用，用 `to_thread` 或异步库；
- 3.14 自由线程构建已正式支持，但生态兼容与性能取舍要评估后再用；
- 选并发模型先判断任务类型，再看是否需要共享内存。

下一章进入第三方生态：数据科学常用的包。
