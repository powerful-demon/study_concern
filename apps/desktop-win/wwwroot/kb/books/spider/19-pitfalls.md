爬虫的 bug 有个共同特征：**程序不报错，数据就是不对**。抓到空、字段错位、重复入库、跑一夜只完成三分之一。这一章把这些问题和面试高频题一起列清。

## 编码与乱码

```python title="三种典型乱码"
import requests

resp = requests.get(url)

# 1. 服务器没声明编码，requests 默认猜 latin-1
print(resp.encoding)              # ISO-8859-1
resp.encoding = "utf-8"           # 手动纠正
print(resp.text[:100])

# 2. 声明的编码与实际不符
print(resp.headers.get("content-type"))   # 说 utf-8，实际 gbk
text = resp.content.decode("gbk", errors="replace")

# 3. 写文件没指定编码
with open("out.csv", "w", encoding="utf-8-sig") as f:
    f.write(text)
```

| 现象 | 原因 | 修法 |
| --- | --- | --- |
| `锟斤拷` | UTF-8 字节被当 GBK | 改 `resp.encoding` |
| `â€œ` | UTF-8 被当 latin-1 | `content.decode("utf-8")` |
| 全角问号 | `errors="replace"` 掩盖 | 确认真实编码 |
| Excel 打开乱码 | 缺 BOM | `encoding="utf-8-sig"` |
| 文件名乱码 | 响应头编码错 | 用 `urllib.parse.unquote` |

::: danger 别用 `errors="ignore"` 图省事
它会静默丢掉无法解码的字节，字段看起来正常但内容已经残缺。宁可先报错，定位到真实编码。
:::

## 请求头与 Cookie

```python title="最常见的 403 原因"
# 错：默认 UA 是 python-requests/2.x，一眼就认出来
requests.get(url)

# 对：带上完整头
requests.get(url, headers={
    "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64)",
    "Referer": "https://example.com/list",
    "Accept": "text/html,application/xhtml+xml",
})
```

```python title="Cookie 过期与失效"
resp = session.get(url, allow_redirects=False)

if resp.status_code in (301, 302):
    location = resp.headers.get("location", "")
    if "login" in location:
        print("登录态失效，需要重新登录")
        relogin()
```

| 问题 | 表现 | 修法 |
| --- | --- | --- |
| 缺 `UA` | 403 或返回简版页面 | 加浏览器 UA |
| 缺 `Referer` | 403（防盗链） | 补来源页 |
| Cookie 过期 | 302 跳登录 | 重登或刷新 |
| Cookie 串站 | 数据错乱 | 一站点一 Session |
| `HttpOnly` 拿不到 | JS 读不到 | 从响应头或浏览器导出 |

::: tip 用 `allow_redirects=False` 看跳转
默认会自动跟随重定向，302 跳登录页时你只会看到登录页的 200。关掉跟随，才能发现「其实是登录态失效」。
:::

## 解析失败

```python title="选择器返回空"
from bs4 import BeautifulSoup

soup = BeautifulSoup(html, "lxml")
items = soup.select("li.product")
print(len(items))          # 0

# 排查顺序：
# 1. 页面是不是动态渲染的（看 resp.text 里有没有数据）
print("product" in html)
# 2. 选择器是否写错（在 Console 里验证）
# 3. 是否被反爬返回了空壳页
print(len(html))
```

| 现象 | 原因 |
| --- | --- |
| `select` 返回空列表 | 选择器错 / 数据不在 HTML 里 |
| 抓到的是空壳页 | 前端渲染，数据在接口 |
| 字段错位 | 用了 `[0]` `[1]` 而不是结构化取值 |
| 只有第一页有数据 | 翻页参数没生效 |
| 中文变问号 | 编码问题 |

```python title="安全取值：找不到就返回 None"
def pick(node, selector, attr=None, default=None):
    el = node.select_one(selector)
    if el is None:
        return default
    return el.get(attr) if attr else el.get_text(strip=True)


title = pick(item, "h3.title")
price = pick(item, "span.price", default="0")
```

::: warn 不要用 `try/except` 包住整个解析
一处失败就整条丢掉，会导致「明明抓到了却少了一半数据」。按字段做安全取值，缺字段记默认值并打日志。
:::

## 重复抓取与数据脏

```python title="去重的三层"
# 1. 内存集合（单机、量小）
seen = set()

def once(url):
    if url in seen:
        return False
    seen.add(url)
    return True

# 2. 数据库唯一索引（推荐，重启不丢）
# CREATE UNIQUE INDEX uk_url ON products(url);

# 3. Redis 集合（分布式）
# sadd crawled "https://example.com/p/1"
```

| 问题 | 后果 | 修法 |
| --- | --- | --- |
| 只靠内存去重 | 重启后全量重抓 | 用数据库唯一索引 |
| URL 参数顺序不同 | 同一页抓两次 | 规范化 URL（排序参数） |
| 带 `utm_*` 参数 | 同一页多个 URL | 去掉跟踪参数 |
| 分页重叠 | 边界页重复 | 记录已抓 ID 而不是页码 |

```python title="URL 规范化"
from urllib.parse import urlsplit, urlunsplit, parse_qsl, urlencode

def normalize(url):
    parts = urlsplit(url)
    query = [
        (k, v) for k, v in parse_qsl(parts.query)
        if not k.startswith("utm_")
    ]
    query.sort()
    return urlunsplit((
        parts.scheme, parts.netloc, parts.path,
        urlencode(query), "",
    ))
```

## 内存与性能

```python title="内存爆掉的三个原因"
# 1. 一次性 gather 十万个任务
# 错：
#   await asyncio.gather(*[fetch(u) for u in urls])

# 对：分批
for i in range(0, len(urls), 100):
    await asyncio.gather(*[fetch(u) for u in urls[i:i + 100]])

# 2. 把整页 HTML 都存进列表
# 错：
#   pages.append(resp.text)
# 对：解析完只留字段

# 3. 大文件用 resp.content
# 对：stream=True + iter_content
```

| 现象 | 原因 | 修法 |
| --- | --- | --- |
| 内存持续上涨 | 结果全存内存 | 分批写盘 / 入库 |
| 进程被 OOM kill | 大文件一次读入 | `stream=True` |
| CPU 打满但速度不变 | 同步阻塞 | 换异步或线程池 |
| 越跑越慢 | 去重集合膨胀 | 用 Redis 或数据库 |

## 异步踩坑

```python title="四个高频错误"
import asyncio

# 1. 忘记 await
# resp = session.get(url)          # 返回 coroutine
resp = await session.get(url)

# 2. 在异步里调用同步库
# 错：requests.get() 阻塞事件循环
# 对：用 httpx.AsyncClient 或 asyncio.to_thread

# 3. 没有并发上限
sem = asyncio.Semaphore(10)

async def limited(fn, *a):
    async with sem:
        return await fn(*a)

# 4. 异常被吞
results = await asyncio.gather(*tasks, return_exceptions=True)
for r in results:
    if isinstance(r, Exception):
        print("失败", r)
```

::: danger `gather` 默认会「一错全崩」
`asyncio.gather` 里任一任务抛异常，整个 gather 会立刻抛出（其余任务被取消）。批量抓取要用 `return_exceptions=True`，才能收集到失败项并重跑。
:::

## 时间与时区

```python title="别用 naive 时间"
from datetime import datetime, timezone

# 错：不知道是哪个时区
now = datetime.now()

# 对：明确 UTC
now = datetime.now(timezone.utc)

# 解析带时区的字符串
dt = datetime.fromisoformat("2026-02-01T10:00:00+08:00")
print(dt.astimezone(timezone.utc))
```

| 问题 | 后果 |
| --- | --- |
| 用 `datetime.now()` 存库 | 跨时区数据错乱 |
| 不解析时区后缀 | 差 8 小时 |
| 时间戳单位搞错 | 差 1000 倍（秒 vs 毫秒） |

## 高频面试题

```text title="1. requests 与 urllib 的区别"
requests 是第三方库，API 更简洁
自动处理 Cookie、编码、重定向、连接复用
urllib 是标准库，无依赖但写法啰嗦
爬虫场景默认选 requests
```

```text title="2. Session 有什么好处"
保持 Cookie，登录后所有请求自动带上
复用 TCP 连接，省掉握手开销
统一配置头、代理、超时
```

```text title="3. 如何判断页面是动态渲染的"
看 resp.text 里有没有目标数据
有 → 服务端渲染，直接解析
没有 → 找接口或上浏览器
```

```text title="4. 遇到反爬怎么处理"
先查请求头是否完整
再查 Cookie / token 是否有效
降速、加延时、降并发
找官方接口
明确禁止则停止
```

```text title="5. 如何提高抓取速度"
IO 密集用异步（aiohttp / httpx）
连接复用（Session）
减少不必要的请求（只要接口不要整页）
合理并发 + 限速
```

```text title="6. 分布式爬虫的关键问题"
任务分发（谁抓哪个 URL）
去重（全局去重集合）
状态共享（进度、失败队列）
幂等（重复执行不产生脏数据）
```

```text title="7. 数据去重怎么做"
内存 set（单机小量）
数据库唯一索引（推荐）
Redis set（分布式）
布隆过滤器（海量、允许误判）
```

```text title="8. 如何处理登录"
表单登录：先 GET 拿 CSRF，再 POST
保存 Cookie 到 Session
JWT：从响应取 token，放 Authorization 头
失效检测：302 跳登录 / 特定错误码
```

## 小结

- 乱码先查 `resp.encoding` 与 `content-type`，必要时 `content.decode()` 手动指定。
- 403 优先怀疑缺 `User-Agent` / `Referer`，而不是被封锁。
- `allow_redirects=False` 能暴露「302 跳登录」这类隐性问题。
- 解析按字段做安全取值，不要用一个大 `try` 包住整条记录。
- 去重优先用数据库唯一索引，内存 set 重启就丢。
- URL 要规范化（去跟踪参数、排序 query），否则同一页会被抓多次。
- 大文件用 `stream=True`，批量任务要分批，否则内存会爆。
- `asyncio.gather` 要配 `return_exceptions=True`，否则一错全崩。
