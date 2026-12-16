一台机器连跑三天，速度会从每分钟一百多条掉到四十条左右，日志里 403 的比例从零涨到三成，而 CPU 始终没超过四分之一。这时候优化解析函数已经没有意义，瓶颈在另外两个看不见的地方：所有请求都从同一个出口 IP 发出，以及单位时间只能做这么多请求。把一台机器换成十台，速度不一定涨十倍；把一台机器拆成十个进程、十个出口，才有机会。

规模上去之后，工作量的性质会变。原来的问题是「怎么把一个页面抓下来」，现在的问题变成「怎么让十台机器不重复抓同一个页面、某一台挂掉任务不丢、同一批数据被跑两次不写出两份脏记录」。这些没法靠加线程解决，需要一层共享的调度与去重。

## 先量瓶颈，再决定拆不拆

看到变慢就加机器是最贵的一种排查方式。先花十分钟采样四个数：CPU、内存、出站带宽、每分钟成功请求数。四个数里只有一个是短板，加机器只对其中一种有效。

```python title="bottleneck.py"
import time
import psutil


def sample(sec=5):
    before = psutil.net_io_counters()
    cpu = psutil.cpu_percent(interval=sec)
    mem = psutil.virtual_memory()
    after = psutil.net_io_counters()
    up = after.bytes_sent - before.bytes_sent
    down = after.bytes_recv - before.bytes_recv
    print(f"CPU {cpu:.1f}%  内存 {mem.percent:.1f}%")
    print(f"出站 {up / sec / 1024:.0f} KB/s")
    print(f"入站 {down / sec / 1024:.0f} KB/s")


if __name__ == "__main__":
    sample()
```

| 现象 | 真正的根因 | 该怎么处理 |
| --- | --- | --- |
| CPU 长期 90% 以上 | 解析或正则太耗 | 换 lxml、拆进程、解析挪给独立 worker |
| 出站带宽打满 | 页面大、带图片 | 只要 HTML、关图片、加带宽 |
| 403 与 429 上升 | 出口 IP 被限流 | 降速、换出口，加机器会更快被封 |
| 内存持续上涨 | 去重集合与缓存不释放 | 指纹落 Redis、给缓存设上限 |

::: note 403 不是性能问题
成功率下滑时先看状态码分布。CPU 空闲而 403 上升，说明对方在按 IP 计数，此时把并发从 8 加到 32 只会让封禁来得更快。
:::

## 三种切分方式

分布式不是只有一种拆法。选哪一种，取决于任务本身的形状。

### 按 URL 切

所有 worker 抢同一个队列，谁空谁取。负载最均匀，扩缩容只要多起一个进程。代价是必须有一个全局共享的去重集合，否则两台机器会同时抓同一个页面。

### 按站点切

一台机器只负责一个或几个域名。好处是 Cookie、代理、限速都能按站点独立配置，某个站点被封不影响其他站点。代价是站点之间的工作量天然不均，需要人工分配机器。

### 按优先级切

队列里的任务带分数，热点数据、时效性强的数据先出队。适合「先入库再补全」的场景，例如先抓列表页拿到标题，详情页慢慢补。代价是低优先级任务可能长期饿死，需要设置最大等待时间。

三种规模的成本结构不同，「多台机器各跑各的」不算分布式，共享队列才算。

| 形态 | 状态放在哪 | 扩容方式 | 适用 |
| --- | --- | --- | --- |
| 单机 | 进程内存 | 加线程、加进程 | 日抓十万级以内 |
| 多机 | 每台各自独立 | 手工按站点分配 | 各站点互不相关 |
| 分布式 | Redis 等共享存储 | 加 worker | 百万级以上、任务同构 |

## scrapy-redis 的四个组件

Scrapy 默认把待抓队列和去重集合放在进程内存里，所以两个 `scrapy crawl` 进程互相不知道对方抓了什么。scrapy-redis 做的事很单一：把这两样东西挪到 Redis，让多台机器看见同一份队列。

它只替换了四个部件，其余下载、解析、中间件全部沿用 Scrapy。

```text title="scrapy-redis-flow.txt"
1 放种子    lpush book:start_urls https://a.com/list
2 取种子    Scheduler 用 blpop 阻塞等待新种子
3 去重      SADD 指纹到 book:dupefilter，返回 1 才入队
4 入队      ZADD book:requests，score = -priority
5 出队      worker 取 score 最小的请求下载
6 产出      RedisPipeline 把 item 写进 book:items
7 消费      独立进程 blpop book:items 落库
```

- `Scheduler`：取代内存队列，从 Redis 里取 Request、把新 Request 写回 Redis。
- `Duplication Filter`：默认是 `RFPDupeFilter`，把 Request 的指纹 `SADD` 进一个 set，返回 0 表示抓过，直接丢弃。
- `RedisPipeline`：把 Item 序列化后 `RPUSH` 进一个 list，落库速率和抓取速率彻底解耦。
- `Spider`：`RedisSpider` 与 `RedisCrawlSpider`，启动时不读 `start_urls`，而是阻塞等 `redis_key` 里出现种子。

::: key 一句话记住
Scheduler 管「接下来抓什么」，DupeFilter 管「什么已经抓过」，Pipeline 管「抓完的东西放哪」，Spider 管「怎么等活干」。
:::

## Redis 里的 key 设计

跑起来之后，Redis 里就四个 key，名字前缀是 spider 的名字。排查问题时直接 `redis-cli` 看，比翻日志快。

| key | 类型 | 作用 |
| --- | --- | --- |
| `book:start_urls` | list | 种子队列，worker 阻塞等待新种子 |
| `book:requests` | zset | 待抓请求，score 越小越先出队 |
| `book:dupefilter` | set | 已抓请求指纹，全局去重 |
| `book:items` | list | 结果缓冲，等落库进程消费 |

```bash title="inspect-keys.sh"
redis-cli -h 10.0.0.5 -a "$REDIS_PASS" LLEN book:start_urls
redis-cli -h 10.0.0.5 -a "$REDIS_PASS" ZCARD book:requests
redis-cli -h 10.0.0.5 -a "$REDIS_PASS" SCARD book:dupefilter
```

`ZCARD` 长期不降，说明生产速度大于消费速度，worker 不够或者卡在某个慢站点；`SCARD` 只涨不降是正常的，它就是历史记录。

## 最小可跑的配置

改三处 settings、换一个基类，一个 Scrapy 项目就变成分布式。`REDIS_URL` 建议带上密码和独立库号，避免和别的业务混用一个库。

```python title="settings.py"
SCHEDULER = "scrapy_redis.scheduler.Scheduler"
DUPEFILTER_CLASS = "scrapy_redis.dupefilter.RFPDupeFilter"
SCHEDULER_PERSIST = True
SCHEDULER_QUEUE_CLASS = "scrapy_redis.queue.PriorityQueue"
REDIS_URL = "redis://:secret@10.0.0.5:6379/0"
ITEM_PIPELINES = {
    "scrapy_redis.pipelines.RedisPipeline": 300,
}
```

`SCHEDULER_PERSIST = True` 这一项别漏。它为真时，进程退出不会清空 `requests` 与 `dupefilter`，第二天接着跑；为假时每次重启都从头开始。

```python title="spiders/books.py"
from scrapy.linkextractors import LinkExtractor
from scrapy.spiders import Rule
from scrapy_redis.spiders import RedisCrawlSpider


class BookSpider(RedisCrawlSpider):
    name = "book"
    redis_key = "book:start_urls"
    rules = (
        Rule(LinkExtractor(allow=r"/book/\d+"),
             callback="parse_book"),
        Rule(LinkExtractor(allow=r"/list\?page=\d+")),
    )

    def parse_book(self, response):
        yield {
            "id": response.url.rstrip("/").split("/")[-1],
            "name": response.css("h1::text").get(),
            "price": response.css(".price::text").get(),
            "url": response.url,
        }
```

`redis_key` 必须和启动时 `lpush` 的 key 一致，写错的表现是 worker 起来了但一条都不抓，日志里没有任何报错。

::: tip 队列类型选哪个
`PriorityQueue` 按 score 排序，适合有冷热之分的站点；`FifoQueue` 先进先出，排序开销更小；`LifoQueue` 是深度优先，只适合顺着链接一路往下钻的场景。
:::

## 多机部署

三件事决定了多机能不能稳定跑：Redis 只部署一份、worker 完全无状态、停机时不丢任务。

Redis 是唯一的共享状态，所以它必须能被所有 worker 访问，生产环境至少开 AOF 或者定时 `BGSAVE`，否则机器重启一次种子队列就没了。worker 端除了代码，不该有任何本地状态，去重靠 Redis、断点靠 Redis、日志靠 stdout，这样任何一台都能随时被替换。

优雅停机靠信号。编排工具停容器时先发 `SIGTERM`，worker 收到后设置停止标志，把手上这一条做完再退出，而不是被 `SIGKILL` 打断在半路。

```python title="worker_loop.py"
import signal
import time
from collections import deque

QUEUE = deque(["https://a.com/book/1", "https://a.com/book/2"])
stop = False


def on_term(signum, frame):
    global stop
    stop = True
    print("收到 SIGTERM，处理完当前任务再退")


signal.signal(signal.SIGTERM, on_term)

while not stop or QUEUE:
    if not QUEUE:
        time.sleep(0.2)
        continue
    url = QUEUE.popleft()
    time.sleep(0.1)
    print("done", url)
```

把 `deque` 换成 `redis.blpop("book:requests", timeout=5)`，逻辑完全一样。

```bash title="start-workers.sh"
export REDIS_URL="redis://:secret@10.0.0.5:6379/0"
for host in 10.0.0.11 10.0.0.12 10.0.0.13; do
  ssh crawler@$host "cd /srv/spider && \
    REDIS_URL='$REDIS_URL' nohup scrapy crawl book \
    >/data/log/book.log 2>&1 &"
done
```

::: warn Redis 是单点
去掉 Redis，整个集群立刻停摆。它不需要很强，但需要独立于爬虫机器，并且做持久化与监控。用云上的托管 Redis 是最省事的做法。
:::

## 调度：延迟、优先级与定时重跑

有些任务不能立刻抓：某本书刚被改过价格，五分钟后才有意义再读一次；某个页面返回 503，应该等二十分钟再试。这类需求用有序集合表达最自然，把到期时间戳当作 score。

```python title="delay_queue.py"
import time
import redis

r = redis.Redis(decode_responses=True)
KEY = "book:pending"


def push(url, delay=300):
    r.zadd(KEY, {url: time.time() + delay})


def pop_due(now=None):
    now = now or time.time()
    rows = r.zrangebyscore(KEY, 0, now, start=0, num=1)
    if not rows:
        return None
    if r.zrem(KEY, rows[0]):
        return rows[0]
    return None


push("https://a.com/book/9", delay=60)
push("https://a.com/book/8", delay=0)
print(pop_due())
```

优先级和延迟是两个维度，混在一个 zset 的 score 里会互相干扰。常见做法是拆成两三个 zset，取任务时先看高优先级的集合，空了再看低优先级的。定时重跑交给系统 `cron` 或者 APScheduler，只要能幂等地补一次种子就行。

## 失败重入与幂等

分布式环境里，同一个 URL 被执行两次是常态：worker 刚抓到一半被重启、Redis 连接超时导致入队成功但确认丢失、人工补跑。指望「绝不重复」是不现实的，能做的是让重复执行不产生副作用。

两步就够：给每条数据算一个稳定的唯一 ID，落库时用 upsert 而不是 insert。

```python title="item_id.py"
import hashlib


def make_id(url, name):
    raw = f"{url.strip()}|{name.strip()}".encode("utf-8")
    return hashlib.sha1(raw).hexdigest()[:16]
```

用 URL 与标题拼出指纹，同一个页面重复进来得到的 ID 完全相同。

```sql title="upsert_book.sql"
INSERT INTO book (id, name, price, url, updated_at)
VALUES (%s, %s, %s, %s, NOW())
ON DUPLICATE KEY UPDATE
  name = VALUES(name),
  price = VALUES(price),
  updated_at = VALUES(updated_at);
```

MySQL 用 `ON DUPLICATE KEY UPDATE`，PostgreSQL 用 `ON CONFLICT DO UPDATE`，MongoDB 用 `update_one(..., upsert=True)`。没有唯一键的时候，退一步至少让写入带 `updated_at` 并按时间取最新，也能挡住大部分脏数据。

::: danger 重复不致命，脏数据才致命
真正会出问题的是「重复执行导致计数翻倍、库存被减两次、金额被累加」。凡是带累加语义的写入，必须换成「以最新值为准」的覆盖语义。
:::

## 去重集合会一直涨

`dupefilter` 是一个 set，只增不减。一个指纹按 40 字节估算，一千万条约 400 MB，一个亿就要 4 GB 以上，还要算上 Redis 自身的开销。跑到中途内存打满，表现是写入报错、worker 全部卡住。

```bash title="clean-dupefilter.sh"
redis-cli -h 10.0.0.5 -a "$REDIS_PASS" SCARD book:dupefilter
redis-cli -h 10.0.0.5 -a "$REDIS_PASS" RENAME book:dupefilter \
  book:dupefilter:archive
```

三种处理思路：把去重集合按天分片（`book:dupefilter:20260214`），给 key 设 TTL 让过期自动回收；换用 Bloom Filter，一亿条只要一百多 MB，代价是有极小的误判率，可能漏抓；或者把去重下沉到数据库的唯一键上，Redis 只做短周期缓存。

## 不用 scrapy-redis 的方案

项目里没用 Scrapy，或者只抓几个接口，硬上 scrapy-redis 反而累赘。此时最轻的是 Celery：RabbitMQ 或 Redis 当 broker，任务就是「抓一个 URL」，worker 横向扩，重试与超时都由 Celery 管。

```python title="celery_app.py"
import requests
from celery import Celery

app = Celery("spider", broker="redis://10.0.0.5:6379/1")
app.conf.task_acks_late = True


def grab(url):
    return requests.get(url, timeout=5).text


@app.task(bind=True, max_retries=3, default_retry_delay=30)
def fetch(self, url):
    try:
        return grab(url)
    except TimeoutError as exc:
        raise self.retry(exc=exc)
```

`task_acks_late = True` 让任务在完成后才确认，worker 中途崩溃时消息会重新投递，代价是必须做幂等。

规模再大一个量级的消息吞吐，会把 broker 换成 Kafka 或 RabbitMQ 的持久化队列，消费位点由自己管理；再往上就是让调度器和执行器彻底分离，调度器只负责往队列里塞 URL，执行器只负责消费。这三条路没有优劣，取决于团队已经在维护什么。

## 小结

- 先量 CPU、内存、带宽、成功率四个数，再决定拆不拆，只有被 IP 限流这一类才真正需要多出口。
- 按 URL 切最省事，按站点切隔离最好，按优先级切适合冷热分明的数据，实际项目常混用前两种。
- scrapy-redis 只替换 Scheduler、DupeFilter、Pipeline、Spider 四处，下载与解析逻辑一行不用改。
- `SCHEDULER_PERSIST = True` 是不丢任务的前提，忘了它，每次重启都从零开始。
- worker 必须无状态，停机靠 `SIGTERM` 加停止标志，别让进程被强杀在写库一半的位置。
- 延迟队列用 zset 的到期时间实现，优先级用多个 zset 表达，两者不要挤在一个 score 里。
- 唯一 ID 加 upsert 是分布式下最便宜的安全网，重复抓取不可怕，累加语义的重复写入才可怕。
- 去重集合按天分片或者换 Bloom Filter，别等到 Redis 内存打满才发现它只增不减。
