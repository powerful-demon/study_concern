这一章是查漏补缺用的：requests 参数、解析选择器对照、Scrapy 命令、代理与并发配置、合规清单。写代码时直接对照。

## requests 速查

| 需求 | 写法 |
| --- | --- |
| GET 带参数 | `requests.get(url, params={"a": 1})` |
| POST 表单 | `requests.post(url, data={...})` |
| POST JSON | `requests.post(url, json={...})` |
| 上传文件 | `requests.post(url, files={"f": open(p, "rb")})` |
| 超时 | `timeout=(3, 10)` |
| 代理 | `proxies={"https": "http://ip:port"}` |
| 不跟随重定向 | `allow_redirects=False` |
| 流式下载 | `stream=True` + `iter_content` |
| 关闭证书校验 | `verify=False`（慎用） |
| 指定编码 | `resp.encoding = "utf-8"` |

```python title="一份可复用的会话模板"
import requests
from requests.adapters import HTTPAdapter
from urllib3.util.retry import Retry

def make_session(ua: str, retries: int = 3) -> requests.Session:
    s = requests.Session()
    s.headers.update({
        "User-Agent": ua,
        "Accept": "text/html,application/xhtml+xml",
        "Accept-Language": "zh-CN,zh;q=0.9",
    })
    retry = Retry(
        total=retries,
        backoff_factor=0.5,
        status_forcelist=[429, 500, 502, 503, 504],
        allowed_methods=["GET", "HEAD"],
    )
    adapter = HTTPAdapter(max_retries=retry, pool_maxsize=32)
    s.mount("https://", adapter)
    s.mount("http://", adapter)
    return s
```

::: tip 把会话配置抽成一个函数
每个爬虫都要设头、重试、连接池。抽成 `make_session()` 之后，新项目直接复用，不用每次重写。
:::

## 解析选择器对照

| 目标 | CSS（bs4 `select`） | XPath |
| --- | --- | --- |
| 按标签 | `li` | `//li` |
| 按类名 | `.product` | `//*[@class="product"]` |
| 按 id | `#main` | `//*[@id="main"]` |
| 后代 | `div p` | `//div//p` |
| 直接子元素 | `div > p` | `//div/p` |
| 属性存在 | `a[href]` | `//a[@href]` |
| 属性值 | `a[href="/x"]` | `//a[@href="/x"]` |
| 包含文本 | — | `//a[contains(text(),"下一页")]` |
| 第 n 个 | `li:nth-child(2)` | `//li[2]` |
| 最后一个 | `li:last-child` | `//li[last()]` |
| 多个条件 | `.a.b` | `//*[contains(@class,"a") and contains(@class,"b")]` |
| 取文本 | `.get_text(strip=True)` | `//li/text()` |
| 取属性 | `.get("href")` | `//a/@href` |

```python title="同一份数据的两种取法"
from bs4 import BeautifulSoup
from lxml import etree

soup = BeautifulSoup(html, "lxml")
for li in soup.select("ul.list > li"):
    title = li.select_one("h3").get_text(strip=True)
    href = li.select_one("a")["href"]
    print(title, href)

tree = etree.HTML(html)
for li in tree.xpath('//ul[@class="list"]/li'):
    title = li.xpath("./h3/text()")[0]
    href = li.xpath("./a/@href")[0]
    print(title, href)
```

::: note CSS 与 XPath 怎么选
CSS 选择器短、好读，覆盖 90% 场景；XPath 能表达「包含某段文字」「第 n 个之后的兄弟」「向上找祖先」这类 CSS 做不到的事。日常用 CSS，遇到复杂条件换 XPath。
:::

## 常用正则

| 目标 | 表达式 |
| --- | --- |
| 数字 | `\d+` |
| 小数 | `\d+\.\d+` |
| 中文 | `[\u4e00-\u9fa5]+` |
| 邮箱 | `[\w.+-]+@[\w-]+\.[\w.]+` |
| URL | `https?://[^\s"']+` |
| 价格 | `¥?\s*(\d+(?:\.\d{2})?)` |
| 日期 | `\d{4}-\d{2}-\d{2}` |
| 内嵌 JSON | `window\.__DATA__\s*=\s*(\{.*?\});` |

```python title="命名分组与 findall"
import re

text = "价格 ¥199.00，原价 ¥299.00"
pattern = re.compile(r"¥(?P<price>\d+(?:\.\d{2})?)")

for m in pattern.finditer(text):
    print(m.group("price"))

# 一次性拿所有匹配
print(re.findall(r"\d+(?:\.\d{2})?", text))
```

## Scrapy 速查

```bash title="常用命令"
scrapy startproject myspider       # 建项目
cd myspider
scrapy genspider book example.com  # 生成爬虫
scrapy crawl book                  # 运行
scrapy crawl book -o out.jsonl     # 导出
scrapy shell "https://example.com" # 交互调试
scrapy list                        # 列出爬虫
scrapy check                       # 契约检查
```

```text title="目录结构"
myspider/
├── scrapy.cfg
└── myspider/
    ├── items.py          # 字段定义
    ├── pipelines.py      # 清洗与入库
    ├── middlewares.py    # 请求/响应中间件
    ├── settings.py       # 全局配置
    └── spiders/
        └── book.py       # 爬虫逻辑
```

```python title="settings.py 关键项"
ROBOTSTXT_OBEY = True            # 遵守 robots
DOWNLOAD_DELAY = 1.5             # 每请求延时
CONCURRENT_REQUESTS = 8          # 全局并发
CONCURRENT_REQUESTS_PER_DOMAIN = 4
AUTOTHROTTLE_ENABLED = True      # 自适应限速
AUTOTHROTTLE_TARGET_CONCURRENCY = 2.0
RETRY_TIMES = 3
RETRY_HTTP_CODES = [429, 500, 502, 503, 504]
DEFAULT_REQUEST_HEADERS = {
    "User-Agent": "Mozilla/5.0",
    "Accept": "text/html,application/xhtml+xml",
}
ITEM_PIPELINES = {
    "myspider.pipelines.CleanPipeline": 300,
    "myspider.pipelines.DbPipeline": 400,
}
```

```python title="一个完整 Spider"
import scrapy


class BookSpider(scrapy.Spider):
    name = "book"
    allowed_domains = ["example.com"]
    start_urls = ["https://example.com/books?page=1"]

    def parse(self, response):
        for item in response.css("li.book"):
            yield {
                "title": item.css("h3::text").get(),
                "price": item.css("span.price::text").get(),
                "url": response.urljoin(item.css("a::attr(href)").get()),
            }

        next_page = response.css("a.next::attr(href)").get()
        if next_page:
            yield response.follow(next_page, self.parse)
```

::: warn `ROBOTSTXT_OBEY` 默认是 True
Scrapy 默认遵守 robots.txt，被禁止的路径会直接跳过，看起来像「什么都没抓到」。确认合规后再决定是否调整，不要无脑设成 False。
:::

## 并发配置对照

| 方案 | 并发写法 | 适用 |
| --- | --- | --- |
| 串行 | 无 | 调试、小量 |
| 线程池 | `ThreadPoolExecutor(max_workers=8)` | 中等量、代码简单 |
| 异步 | `Semaphore(10)` + `gather` | 大量、IO 密集 |
| Scrapy | `CONCURRENT_REQUESTS` | 长期项目 |
| 分布式 | 多 worker + Redis | 超大量 |

```python title="线程池模板"
from concurrent.futures import ThreadPoolExecutor, as_completed

def crawl(urls, workers=8):
    results, errors = [], []
    with ThreadPoolExecutor(max_workers=workers) as pool:
        futures = {pool.submit(fetch_one, u): u for u in urls}
        for fut in as_completed(futures):
            url = futures[fut]
            try:
                results.append(fut.result())
            except Exception as e:
                errors.append((url, str(e)))
    return results, errors
```

```python title="异步模板"
import asyncio
import httpx

async def fetch_all(urls, limit=10):
    sem = asyncio.Semaphore(limit)
    async with httpx.AsyncClient(timeout=10) as client:
        async def one(url):
            async with sem:
                resp = await client.get(url)
                return resp.text

        return await asyncio.gather(
            *[one(u) for u in urls], return_exceptions=True
        )
```

## 代理配置对照

| 场景 | 写法 |
| --- | --- |
| 单请求 | `proxies={"https": "http://ip:port"}` |
| Session | `session.proxies.update({...})` |
| 带认证 | `http://user:pass@ip:port` |
| SOCKS5 | `socks5://ip:port`（需 `requests[socks]`） |
| httpx | `httpx.Client(proxy="http://ip:port")` |
| Scrapy | 中间件里 `request.meta["proxy"]` |

## 合规检查清单

```text title="上线前逐条确认"
□ 读过目标站点的 robots.txt
□ 读过服务条款，确认允许自动化访问
□ 确认抓取的数据不含个人信息
□ 确认不绕过登录 / 付费墙
□ 设置了合理的 DOWNLOAD_DELAY
□ 并发数不超过对方承载能力
□ 有失败重试但不无限重试
□ 不采集隐藏链接 / 蜜罐路径
□ 数据仅用于已声明的用途
□ 有停止开关，异常时能立刻停
```

::: key 判断一个爬虫是否「合格」
看三件事：**频率是否克制**、**失败是否可恢复**、**数据是否可追溯**。分别对应限速、断点重试、来源记录（存 URL 与抓取时间）。这三条做到，项目基本不会出事。
:::

## 一页速记

```text title="最容易忘的点"
timeout 必须写                 否则无限挂起
UA 默认是 python-requests      一眼被识别
403 先补头再怀疑封禁             Referer 很关键
allow_redirects=False          才能看到 302 跳登录
resp.encoding 要手动纠正        乱码九成在这
大文件用 stream=True            否则内存爆
gather 要 return_exceptions    否则一错全崩
去重用数据库唯一索引             内存 set 重启就丢
URL 要规范化                    否则重复抓
限速按对方能力定                 不是按你的机器
robots 与条款先看               合规是前提
```

## 小结

- requests 的核心是 `timeout`、`Session`、`Retry`、`stream` 四个参数。
- CSS 选择器覆盖大部分场景，复杂条件用 XPath。
- 正则适合提取固定格式片段，别用来解析整个 HTML。
- Scrapy 的关键在 `settings.py` 的并发与限速，`ROBOTSTXT_OBEY` 默认是 True。
- 并发方案按规模选：线程池 → 异步 → Scrapy → 分布式。
- 代理配置注意「按目标协议区分」与「带认证的写法」。
- 合规清单要在上线前逐条确认，频率与数据性质是最容易出问题的两项。
- 合格爬虫的三条标准：频率克制、失败可恢复、数据可追溯。
