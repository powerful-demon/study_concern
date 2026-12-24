脚本跑通那天，三万个商品落进 CSV，看起来一切正常。第二天打开文件，Excel 里标题全成了乱码；价格列有一半是「¥299.00 起」这种字符串，没法求和；时间字段出现五种写法；重跑一次，数据量直接翻倍。抓取本身没出错，出错的是「从字符串到可查询数据」这一段。

## 先定 schema，再写清洗代码

字段设计决定后面所有麻烦的大小。动手前把每个字段的类型、是否可空、唯一性写下来，比边抓边想省事得多。

| 字段 | 类型 | 约束与说明 |
| --- | --- | --- |
| `item_id` | 字符串 | 站点内唯一标识，主键 |
| `title` | 字符串 | 非空，去首尾空白 |
| `price` | 数值 | 可空，缺价时存 `NULL` 而不是 0 |
| `currency` | 枚举 | 与 `price` 同存，避免换算歧义 |
| `source_url` | 字符串 | 唯一索引，用于回溯与去重 |
| `fetched_at` | 时间戳 | UTC，采集时刻，不是发布时间 |
| `extra` | JSON | 站点特有字段，不污染主表 |

三个设计要点：主键选「站点自己的 ID」而不是自增序号，这样重跑不会产生新行；`price` 缺值存 `NULL`，存 0 会让统计全错；时间一律存 UTC，展示时再转本地时区。`source_url` 上加唯一索引，去重就有了数据库级的兜底。

```python title="schema.py"
from dataclasses import asdict, dataclass, field


@dataclass
class Item:
    item_id: str
    title: str
    price: float | None = None
    currency: str = "CNY"
    source_url: str = ""
    fetched_at: str = ""
    extra: dict = field(default_factory=dict)


item = Item(item_id="a1", title="键盘", price=299.0)
print(asdict(item)["title"])
```

`dataclass` 的好处是字段有默认值、序列化一行搞定，且拼错字段名时 IDE 和类型检查能提前报错。用裸 `dict` 拼接的写法，在字段增加到十几个后几乎必然出现 `KeyError`。

## 字符串与数值清洗

网页上的数字几乎都带装饰：货币符号、千分位、单位、范围符。清洗顺序应该是「先归一字符，再去非数字，最后转类型」。

```python title="clean_value.py"
import re
import unicodedata
from decimal import Decimal, InvalidOperation


def to_price(text):
    s = unicodedata.normalize("NFKC", text or "")
    s = re.sub(r"[^\d.]", "", s)
    if not s:
        return None
    try:
        return Decimal(s).quantize(Decimal("0.01"))
    except InvalidOperation:
        return None


for raw in ["¥1,299.00", "券后 89 元", "暂无报价", "299-399"]:
    print(repr(raw), "->", to_price(raw))
```

`NFKC` 先把全角数字、全角逗号转半角，正则才好写。金额用 `Decimal` 而不是 `float`：`0.1 + 0.2` 在浮点里是 `0.30000000000000004`，累加几千条就能对不上账。

`"299-399"` 这种区间会被压成 `299399`，这是规则本身的副作用。真实清洗里遇到区间，要么取最低价并单独记一个 `price_max`，要么直接判为无效——关键是**先想清楚再写规则**，而不是事后发现数字离谱再回头查。字符串侧的清洗顺序则固定为：`strip` → 压连续空白 → 去零宽字符 → 长度截断。零宽字符（`\u200b`、`\ufeff`）肉眼看不见，却能让两个看起来一样的「键盘」判不相等，去重时特别坑。

## 日期、布尔与枚举归一

```python title="clean_type.py"
from datetime import timezone
from dateutil import parser

TRUE_SET = {"1", "y", "yes", "true", "是", "有", "在售"}


def to_dt(text):
    try:
        dt = parser.parse(text, fuzzy=True)
    except ValueError:
        return None
    if dt.tzinfo is None:
        dt = dt.replace(tzinfo=timezone.utc)
    return dt.astimezone(timezone.utc).isoformat()


def to_bool(v):
    return str(v).strip().lower() in TRUE_SET


print(to_dt("2026/2/1 14:30"), to_bool("在售"))
```

`dateutil.parser.parse` 能吃掉 `2026-02-01`、`2026/2/1`、`Feb 1, 2026` 等常见格式，`fuzzy=True` 还能从「发布时间：2026-02-01 14:30」这种带前缀的字符串里抠出时间。它猜不出的只有相对时间（「昨天」「3 小时前」），这类必须自己按抓取时刻推算，且一定要把「抓取时刻」和「发布时间」分开存——否则同一页面隔天再抓，发布时间会跟着漂移。布尔值则不要用 `bool("false")`，那返回 `True`；用显式的真值集合判断，集合之外的取值记 `None` 而不是 `False`，保留「没抓到」和「确实是假」的区别。

## CSV：newline 与 BOM

```python title="write_csv.py"
import csv

rows = [
    {"id": "a1", "title": "键盘", "price": 299},
    {"id": "a2", "title": "鼠标", "price": 89},
]

with open("items.csv", "w", newline="", encoding="utf-8-sig") as f:
    writer = csv.DictWriter(f, fieldnames=["id", "title", "price"])
    writer.writeheader()
    writer.writerows(rows)
```

两个参数缺一不可。`newline=""` 防止 Windows 上多出空行——`csv` 模块自己会写 `\r\n`，不关掉文本模式的换行转换就会变成 `\r\r\n`。`encoding="utf-8-sig"` 会写入 BOM，Excel 靠它识别 UTF-8；不带 BOM 的话，双击打开就是一堆乱码。

::: warn Excel 只认 BOM
`utf-8` 写出的 CSV 用 Excel 打开必然乱码，这不是编码错了，是 Excel 默认按本地编码解读。给下游用 Excel 看的文件一律 `utf-8-sig`；给程序读的用 `utf-8`，BOM 会污染第一个字段名。
:::

字段里含逗号、引号、换行时不要手写 `join(",")`，交给 `csv` 模块转义。需要给 Excel 写公式陷阱防护时，对以 `=`、`+`、`-`、`@` 开头的单元格前置单引号——这是 CSV 注入的常见防护点。

## JSON Lines：一行一条，追加友好

```python title="write_jsonl.py"
import json

rows = [{"id": "a1", "title": "键盘", "price": 299}]

with open("items.jsonl", "a", encoding="utf-8") as f:
    for row in rows:
        f.write(json.dumps(row, ensure_ascii=False) + "\n")
```

`ensure_ascii=False` 让中文原样写出，而不是 `\u952e\u76d8` 这种转义；文件体积小一半，肉眼也能查。JSON Lines 比一个大 JSON 数组更适合爬虫：可以追加写、可以逐行读、坏一行不影响其余行。读回来用 `json.loads` 逐行解析，遇到解析失败的行记下来继续，而不是整批重来。

## SQLite：单机首选

数据量在千万级以下、只需要单机访问时，SQLite 是最省事的选择：零部署、单文件、支持事务和索引。

```python title="sqlite_write.py"
import sqlite3

conn = sqlite3.connect("items.db")
conn.execute("""
CREATE TABLE IF NOT EXISTS item (
    item_id TEXT PRIMARY KEY,
    title TEXT NOT NULL,
    price REAL,
    source_url TEXT UNIQUE,
    fetched_at TEXT
)
""")
conn.execute("CREATE INDEX IF NOT EXISTS idx_url ON item(source_url)")
sql = ("INSERT OR REPLACE INTO item "
       "(item_id, title, price, source_url, fetched_at) "
       "VALUES (?, ?, ?, ?, ?)")
rows = [(f"a{i}", f"商品{i}", 100.0 + i, f"/p/{i}", "") for i in range(3)]
with conn:
    conn.executemany(sql, rows)
print(conn.execute("SELECT COUNT(*) FROM item").fetchone())
conn.close()
```

`INSERT OR REPLACE` 的语义是「冲突时先删后插」，不是更新：行被删掉重建，未提供的列会变成默认值，`rowid` 也会变。只更新部分字段的场景应该用 `INSERT ... ON CONFLICT(...) DO UPDATE SET ...`，SQLite 3.24 起支持。批量写入必须用 `executemany` 并包在一个事务里，逐条 `execute` 加 `commit` 会让速度差几十倍。`with conn:` 就是事务上下文，正常结束自动 `commit`，异常自动 `rollback`。索引要建在**查询条件**上（这里是 `source_url`），不要见列就建——索引会拖慢写入，且占用空间。

::: tip 写入慢先看这三处
1. 每条都 `commit`：改成批量事务。
2. 没有 `PRAGMA journal_mode=WAL`：并发读写时 WAL 比默认模式快很多。
3. 建了一堆用不上的索引：写入放大，删掉不查的。
:::

## MySQL：并发写入的选择

多机同时写、数据量上亿、需要给业务方直接查询时，才轮到 MySQL。单机爬虫用 MySQL 属于过度设计。

```python title="mysql_upsert.py"
import pymysql

sql = """
INSERT INTO item (item_id, title, price, source_url)
VALUES (%s, %s, %s, %s)
ON DUPLICATE KEY UPDATE
    title = VALUES(title),
    price = VALUES(price)
"""
rows = [("a1", "键盘", 299.0, "/p/1")]
conn = pymysql.connect(host="127.0.0.1", user="root",
                       password="secret", database="spider",
                       charset="utf8mb4")
with conn.cursor() as cur:
    cur.executemany(sql, rows)
conn.commit()
conn.close()
```

`ON DUPLICATE KEY UPDATE` 依赖唯一索引（这里是 `item_id` 主键）判断冲突，没有唯一约束就永远是插入。`VALUES(col)` 写法在 MySQL 8.0.20 之后被标记为废弃，新版本改用 `INSERT ... AS new ... UPDATE title = new.title`，老版本不支持别名，选哪个取决于服务端版本。

连接池用 SQLAlchemy 管更省心，它同时提供连接复用和统一的事务接口：

```python title="sqlalchemy_engine.py"
from sqlalchemy import create_engine, text

engine = create_engine(
    "mysql+pymysql://root:secret@127.0.0.1/spider?charset=utf8mb4",
    pool_size=5, max_overflow=10, pool_recycle=1800,
)
with engine.begin() as conn:
    conn.execute(text("SELECT 1"))
print(engine.pool.status())
```

`pool_recycle` 必须小于 MySQL 的 `wait_timeout`（默认 8 小时），否则连接会被服务端悄悄断掉，客户端还当它活着，第一次使用就报 `Lost connection`。这是长跑爬虫最常见的数据库故障。

## MongoDB：字段不固定时

站点字段经常变、层级又深时，关系型表的 `ALTER TABLE` 会很痛苦，文档库更合适。

```python title="mongo_upsert.py"
from pymongo import MongoClient, UpdateOne

client = MongoClient("mongodb://127.0.0.1:27017")
col = client["spider"]["item"]
col.create_index("url", unique=True)
col.update_one({"url": "/p/1"}, {"$set": {"title": "键盘"}},
               upsert=True)
ops = [UpdateOne({"url": "/p/2"}, {"$set": {"title": "鼠标"}},
                 upsert=True)]
print(col.bulk_write(ops).upserted_count)
```

`upsert=True` 把「查不到就插入」合并成一次往返，天然幂等。批量场景用 `bulk_write` 而不是循环 `update_one`，前者一次网络往返完成上百条，差距是数量级的。唯一索引要显式建，MongoDB 默认不检查重复。

## 去重策略怎么选

| 方案 | 内存占用 | 跨进程 | 误判 | 适用规模 |
| --- | --- | --- | --- | --- |
| 内存 `set` | 高 | 否 | 无 | 单机十万级 |
| Redis `set` | 服务端 | 是 | 无 | 多机百万级 |
| 数据库唯一索引 | 低 | 是 | 无 | 需要持久化 |
| 布隆过滤器 | 极低 | 视实现 | 有假阳性 | 千万级以上 |

内存 `set` 只适合单进程短任务：一百万个 URL 大约占几十到上百 MB，进程一退就丢。Redis 的 `SADD` 返回 1 表示新元素、0 表示已存在，天然适合做去重闸门，且多机共享。

```python title="dedup_redis.py"
import redis

r = redis.Redis(host="127.0.0.1", port=6379, db=0)
url = "https://example.com/p/1"
if r.sadd("seen:url", url) == 1:
    print("首次出现，继续抓")
else:
    print("已抓过，跳过")
print(r.scard("seen:url"))
```

布隆过滤器用固定位数表示集合，代价是「可能误判为已存在」，永远不会漏判。千万级以上、能接受少量漏抓时，它是唯一实用的选择：

```python title="dedup_bloom.py"
from pybloom_live import BloomFilter

bf = BloomFilter(capacity=1_000_000, error_rate=0.001)
for url in ["/p/1", "/p/2", "/p/1"]:
    print(url, "可能重复" if url in bf else "新增")
    bf.add(url)
```

实际项目里常组合使用：布隆过滤器做第一道快速拦截，数据库唯一索引做最终兜底。前者省掉绝大多数重复请求，后者保证不会真的写进两条。

## 增量与断点

全量重跑只适合数据量小或站点频繁改版的场景。正常做法是记录「上次抓到哪里」，下次从水位继续。

```python title="incremental.py"
import json
from pathlib import Path

STATE = Path("state.json")
if STATE.exists():
    state = json.loads(STATE.read_text(encoding="utf-8"))
else:
    state = {"last_id": 0, "page": 1}

state["page"] += 1
STATE.write_text(json.dumps(state), encoding="utf-8")
print(state)
```

水位字段有三种常见选择：自增 ID（最可靠，但要站点真的单调递增）、时间戳（依赖站点时间可信，且会漏掉回溯修改的旧数据）、`Last-Modified` 响应头（只对单页有效，列表页拿不到）。ID 水位优先，时间戳作为兜底，两者都不可靠时退回「按页记进度 + 定期全量」。

断点续爬则要写「已完成页」而不是「当前页」：先写状态再请求下一页，进程被杀时最多重抓一页；反过来则可能跳过一整页且无人察觉。

## 写库异常与重试

```python title="retry_write.py"
import logging
import time

log = logging.getLogger("db")


def with_retry(fn, attempts=3, base=1.0):
    for i in range(attempts):
        try:
            return fn()
        except Exception as exc:
            if i == attempts - 1:
                raise
            log.warning("重试 %s: %s", i + 1, exc)
            time.sleep(base * 2 ** i)


print(with_retry(lambda: 1 / 1))
```

重试要区分错误类型：连接超时、死锁、连接被重置值得重试；主键冲突、字段超长、编码错误重试多少次都一样，只会浪费时间和日志。指数退避（1s、2s、4s）比固定间隔更稳，再加一点随机抖动，避免多台机器同时重连把数据库打垮。

::: note 数据留存也要守规矩
抓取端遵守 `robots.txt` 与用户协议，落库端同样受服务条款和个人信息保护规则约束。只留业务真正需要的字段，给原始页面和抓取时间留可追溯记录，为数据设置保留期限——「先存下来再说」是最容易出事的做法。
:::

## 小结

- 先定 schema 再写清洗：主键用站点 ID，缺值存 `NULL`，时间统一存 UTC。
- 数值先 `NFKC` 归一再去非数字，金额用 `Decimal`，不要用 `float` 累加。
- 日期用 `dateutil.parser.parse` 兜底，相对时间按抓取时刻换算，两种时间分开存。
- CSV 必须 `newline=""` 加 `utf-8-sig`，否则 Windows 多空行、Excel 乱码。
- JSON Lines 加 `ensure_ascii=False`，可追加、可逐行读、坏一行不毁整批。
- SQLite 用 `executemany` 加事务批量写，索引建在查询条件上。
- 去重按规模选：内存 `set`、Redis `set`、唯一索引、布隆过滤器，常组合使用。
- 增量靠 ID 水位，断点记「已完成页」，写库重试只对可恢复错误生效。
