手写的采集脚本长到四百行时，问题开始集中爆发：重试逻辑散在十几个 `try` 里，并发和限速互相打架，去重靠一个全局 `set` 一重启就清空，某次跑到一半被杀，第二天不知道从哪继续。这些需求本身不复杂，复杂的是它们要在同一个循环里共存。

Scrapy 把「调度、去重、重试、并发、限速、管道」拆成独立部件，每个部件有固定的接口。代价是要接受它的运行方式和目录约定。

## 什么时候该上框架

框架不是默认选项。几十个页面、跑一次就结束的任务，`requests` 加一个循环最省事；引框架反而要额外理解中间件顺序、信号、设置优先级。

| 场景 | 手写 requests | Scrapy |
| --- | --- | --- |
| 几十个页面，一次性抓取 | 合适 | 偏重 |
| 需要重试、限速、并发 | 要自己实现 | 内置 |
| 需要调度队列与优先级 | 很难写好 | 内置 |
| 强依赖浏览器渲染 | 配合 Playwright | 要装插件 |
| 团队协作、长期维护 | 结构松散 | 结构统一 |

判断标准很实际：当「采集逻辑」和「工程逻辑」开始互相污染——改一个选择器要顺手改重试，调一次并发会影响去重——就该上框架了。

## 项目结构

```bash title="创建项目"
scrapy startproject books
cd books
scrapy genspider book books.toscrape.com
```

生成的结构固定，每个文件职责单一：

```text title="目录结构"
books/
    scrapy.cfg          部署配置，指定 settings 模块
    books/
        __init__.py
        items.py        字段定义
        middlewares.py  下载器与 Spider 中间件
        pipelines.py    落库与清洗
        settings.py     全局配置
        spiders/
            __init__.py
            book.py     具体爬虫
```

`scrapy.cfg` 里的 `[settings]` 段决定 `scrapy crawl` 读哪份配置，多环境部署时靠它切 `default`。`spiders/` 下的每个文件是一个独立爬虫，`name` 属性必须全局唯一，`scrapy crawl` 用的就是这个名字。

## Spider：start_urls 与 parse

```python title="spiders/book.py"
import scrapy


class BookSpider(scrapy.Spider):
    name = "book"
    allowed_domains = ["books.toscrape.com"]
    start_urls = ["https://books.toscrape.com/"]

    def parse(self, response):
        for card in response.css("article.product_pod"):
            yield {
                "title": card.css("h3 a::attr(title)").get(),
                "price": card.css(".price_color::text").get(),
            }
        nxt = response.css("li.next a::attr(href)").get()
        if nxt:
            yield response.follow(nxt, callback=self.parse)
```

`parse` 是默认回调，Scrapy 拿到 `start_urls` 的响应后自动调用它。方法里 `yield` 出去的两种东西含义不同：`dict` 或 `Item` 进入管道，`Request` 回到调度器排队。翻页就是 `yield response.follow(...)`——它比手写 `urljoin` 可靠，会自动处理相对路径、`<base>` 标签和编码。

`response.follow` 与 `Request(url, ...)` 的差别值得记：前者接受选择器结果、相对 URL、甚至整个 `<a>` 元素，后者只接受绝对 URL。

::: warn 忘了 yield 是最常见的「没输出」
`parse` 里写成 `return {"title": ...}` 不会报错，也不会有任何数据。只有 `yield` 或 `return` 一个可迭代对象才会进管道。调试时先确认回调真的被调用，再确认里面有 `yield`。
:::

## Item 与 Field

`dict` 能跑，但字段名拼错没人管。`Item` 声明字段后，拼错键名会直接抛 `KeyError`，还能在管道里统一做类型声明。

```python title="items.py"
import scrapy


class BookItem(scrapy.Item):
    title = scrapy.Field()
    price = scrapy.Field()
    url = scrapy.Field()
    crawled_at = scrapy.Field()
    stock = scrapy.Field()
```

`Item` 本质是带字段白名单的 `dict`，`Field()` 不存值，只做元数据占位——可以给 `Field(serializer=float)` 这类提示，但 Scrapy 不会自动转换类型，转换仍要写在管道里。

用 `Item` 还有一个隐性收益：`Feed Exports` 导出 CSV 时，列顺序按字段声明顺序排，不会因为某条记录缺字段而错列。

## Pipeline：写库的正确位置

管道是同步的、按优先级串行执行的。适合做清洗、校验、去重、落库；不适合做网络请求。

```python title="pipelines.py"
import sqlite3


class SqlitePipeline:
    def __init__(self):
        self.conn = None
        self.buf = []

    def open_spider(self, spider):
        self.conn = sqlite3.connect(spider.settings.get("DB_PATH"))
        self.conn.execute(
            "CREATE TABLE IF NOT EXISTS book ("
            "url TEXT PRIMARY KEY, title TEXT, price REAL)"
        )

    def process_item(self, item, spider):
        self.buf.append((item["url"], item["title"], item["price"]))
        if len(self.buf) >= 100:
            self.flush()
        return item

    def flush(self):
        self.conn.executemany(
            "INSERT OR REPLACE INTO book VALUES (?, ?, ?)", self.buf)
        self.conn.commit()
        self.buf.clear()

    def close_spider(self, spider):
        self.flush()
        self.conn.close()
```

三个钩子的分工：`open_spider` 建连接和表，`process_item` 处理单条，`close_spider` 收尾。连接必须在这里建而不是 `__init__`，因为 `__init__` 在爬虫启动前就执行，那时 `spider.settings` 还拿不到。

`process_item` 必须 `return item`，否则后续管道收不到数据——这是第二个高频「没输出」的原因。要丢弃某条记录，抛 `DropItem` 而不是返回 `None`。

缓冲区攒批是性能关键，但 `close_spider` 才提交意味着进程被强杀时整批丢失。折中做法是按条数或时间双阈值提交，并把「已写入」的水位也持久化。

## Downloader Middleware：改 UA、加代理、加延迟

下载器中间件夹在引擎和下载器之间，`process_request` 改请求，`process_response` 看响应。改 UA、加代理、随机延迟都在这一层。

```python title="middlewares.py"
import random
import time


class RotateUAMiddleware:
    def __init__(self, agents, max_delay):
        self.agents = agents
        self.max_delay = max_delay

    @classmethod
    def from_crawler(cls, crawler):
        return cls(
            crawler.settings.getlist("USER_AGENTS"),
            crawler.settings.getfloat("MAX_DELAY", 0.5),
        )

    def process_request(self, request, spider):
        request.headers["User-Agent"] = random.choice(self.agents)
        time.sleep(random.uniform(0, self.max_delay))
        return None

    def process_response(self, request, response, spider):
        if response.status == 403:
            spider.logger.warning("403 on %s", request.url)
        return response
```

`process_request` 返回 `None` 表示继续往下走；返回 `Request` 会重新调度；返回 `Response` 则直接短路，不再发请求。`from_crawler` 是标准入口，它拿得到全局配置，不要在 `__init__` 里读 `settings`。

`time.sleep` 在中间件里会阻塞整个下载器线程池中的一个槽位。小延迟无所谓，要做精细限速用 `AUTOTHROTTLE` 或 `DOWNLOAD_DELAY`，让 Scrapy 自己排。

代理只需在 `process_request` 里写一行：

```python title="middlewares.py"
class ProxyMiddleware:
    def process_request(self, request, spider):
        request.meta["proxy"] = "http://127.0.0.1:7890"
```

`request.meta` 是请求级上下文字典，`proxy` 是 Scrapy 认识的保留键。真实代理池要在 `from_crawler` 里初始化客户端，并在 `process_exception` 里处理代理失效重试——这部分与代理池的构建放在第 15 章。

## Spider Middleware：少见但有用

Spider 中间件夹在引擎和 Spider 之间，处理的是「已经解析出来的响应和 Item」，适合做全局过滤、补字段、统计。

```python title="middlewares.py"
class DropEmptyMiddleware:
    def process_spider_output(self, response, result, spider):
        for obj in result:
            if isinstance(obj, dict) and not obj.get("title"):
                spider.logger.debug("丢弃空标题: %s", response.url)
                continue
            yield obj
```

`process_spider_output` 必须 `yield`，不能 `return` 一个列表——它返回的是生成器，Scrapy 边产边消费。这个钩子用得不多，但「统一丢弃无效记录」比在每个爬虫里写一遍判断要干净。

## settings.py 的关键项

```python title="settings.py"
BOT_NAME = "books"
SPIDER_MODULES = ["books.spiders"]

ROBOTSTXT_OBEY = True
DOWNLOAD_DELAY = 1.0
CONCURRENT_REQUESTS = 8
CONCURRENT_REQUESTS_PER_DOMAIN = 4
RETRY_TIMES = 2
AUTOTHROTTLE_ENABLED = True
AUTOTHROTTLE_TARGET_CONCURRENCY = 2.0
DEFAULT_REQUEST_HEADERS = {"Accept-Language": "zh-CN,zh;q=0.9"}
ITEM_PIPELINES = {"books.pipelines.SqlitePipeline": 300}
DOWNLOADER_MIDDLEWARES = {
    "books.middlewares.RotateUAMiddleware": 400,
}
USER_AGENTS = ["Mozilla/5.0 (Windows NT 10.0; Win64; x64)"]
DB_PATH = "books.db"
```

| 配置项 | 作用 | 常见取值 |
| --- | --- | --- |
| `ROBOTSTXT_OBEY` | 是否遵守 robots.txt | 保持 `True` |
| `DOWNLOAD_DELAY` | 同域名请求间隔（秒） | `0.5` 到 `2` |
| `CONCURRENT_REQUESTS` | 全局并发请求数 | `8` 到 `16` |
| `AUTOTHROTTLE_ENABLED` | 按响应时间自动调速 | `True` |
| `RETRY_TIMES` | 失败重试次数 | `2` 到 `3` |
| `ITEM_PIPELINES` | 管道与优先级 | 数字小的先执行 |
| `DEFAULT_REQUEST_HEADERS` | 默认请求头 | 至少补 `Accept-Language` |

`ITEM_PIPELINES` 的值是优先级，0 到 1000，数字越小越先执行。清洗放前面（100），去重放中间（300），落库放最后（800）——顺序错了会导致「先入库再清洗」。

::: key 三个默认值要留意
`ROBOTSTXT_OBEY` 默认就是 `True`，站点禁止抓取时会一条都拿不到；`RETRY_TIMES` 默认 2；`DOWNLOAD_DELAY` 默认 0，等于不限速。上手第一个项目就要按目标站的实际承受能力改这三项。
:::

## CrawlSpider 与 Rule

规则化翻页不用手写 `parse` 里的翻页逻辑，`CrawlSpider` 按 `Rule` 自动跟进链接。

```python title="spiders/catalog.py"
from scrapy.linkextractors import LinkExtractor
from scrapy.spiders import CrawlSpider, Rule


class CatalogSpider(CrawlSpider):
    name = "catalog"
    allowed_domains = ["books.toscrape.com"]
    start_urls = ["https://books.toscrape.com/"]

    rules = (
        Rule(LinkExtractor(restrict_css="li.next a"),
             callback="parse_item", follow=True),
        Rule(LinkExtractor(restrict_css="h3 a"),
             callback="parse_item"),
    )

    def parse_item(self, response):
        yield {"title": response.css("h1::text").get()}
```

`LinkExtractor` 的 `restrict_css`、`restrict_xpaths`、`allow`、`deny` 决定跟进哪些链接，`follow` 决定是否继续从新页面抽链接。`callback` 是字符串方法名，不是函数对象。

最大的坑：`CrawlSpider` 已经占用了 `parse` 方法做规则调度，**不能再定义 `parse`**，否则规则失效且不报错。回调一律另起名字。

## scrapy shell 与导出

选择器写不对时不要反复改代码重跑，用 shell 交互验证：

```bash title="调试与导出"
scrapy shell "https://books.toscrape.com/"
# 进入后直接试选择器
response.css("h1::text").get()
response.xpath("//article//h3/a/@title").getall()
```

`response` 已带好编码、Cookie 和请求头，写对再搬进 `parse`。抓取结果直接导出：

```bash title="运行与导出"
scrapy crawl book -o books.jsonl
scrapy crawl book -o books.csv
scrapy crawl book -O books.csv
```

`-o` 是追加，`-O` 是覆盖，两个大小写差别经常导致「跑了两遍数据翻倍」。导出格式由扩展名推断，`.jsonl` 比 `.json` 更适合中途被杀后继续。

## 常见坑

| 现象 | 原因 |
| --- | --- |
| 一条数据都没有 | `allowed_domains` 把目标域名拦掉了 |
| 全部 403 或空响应 | `ROBOTSTXT_OBEY` 为 `True` 且 robots 禁止 |
| 回调不执行 | `parse` 里忘了 `yield`，或返回了 `dict` |
| 管道拿不到数据 | `process_item` 忘了 `return item` |
| 重跑数据翻倍 | 没做幂等，主键不是业务 ID |
| 内存持续上涨 | 管道里攒 `list` 不落地，或 `DONT_FILTER` 关了 |
| CrawlSpider 规则不生效 | 自定义了 `parse` 方法覆盖掉默认实现 |

最后一条最容易查半天：`CrawlSpider` 的 `parse` 是框架实现，覆盖后规则静默失效，日志里没有任何提示。

::: note 框架不改变合规要求
Scrapy 让「抓得更快」变得容易，但 `robots.txt`、服务条款、访问频率的约束一条都没少。默认 `ROBOTSTXT_OBEY=True` 是有意为之；调高并发前先确认对方站点能承受，并给自己留退避空间。
:::

## 小结

- 采集逻辑与工程逻辑开始互相污染时再上 Scrapy，小任务用 requests 更轻。
- `yield` 出去的 `dict` 进管道，`Request` 进调度器，翻页用 `response.follow`。
- `Item` 提供字段白名单，拼错键名立刻报错，导出时列顺序稳定。
- 管道里连接在 `open_spider` 建、`process_item` 必须 `return item`、`close_spider` 收尾。
- 下载器中间件的 `process_request` 返回 `None` 继续，返回 `Response` 短路。
- `ITEM_PIPELINES` 数字小的先执行，顺序按「清洗、去重、落库」排。
- `CrawlSpider` 不能再定义 `parse`，回调必须换名字。
- `-o` 追加、`-O` 覆盖，重跑前先确认幂等。
