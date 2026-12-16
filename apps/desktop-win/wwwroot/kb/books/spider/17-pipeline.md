早上打开报表，昨夜入库的三万一千多条记录里 `price` 全是 NULL，任务状态显示成功。翻日志才发现，解析阶段取价格的节点没有匹配上，代码写了 `if node is None: continue`，于是整行被安静地跳过，计数照常累加。

这类问题有两个特征：程序没抛异常，监控也没告警。真正能兜住的，是管道中间的校验与事后的数据质量指标，而不是多写几个 `try`。

## 每一层只做一件事

把流程切成六层，每层有明确的输入输出，出错时才知道该从哪一层重跑，而不是整条链路重来。

```text title="pipeline-layers.txt"
采集  拿到 HTML 或 JSON，保留原始响应
解析  抽出字段，输出统一的 Item
清洗  去空白、转类型、统一单位与时间
入库  幂等写入，带唯一键
校验  非空、类型、范围、条数环比
通知  成功或失败都发一条，附统计
```

分层的价值在重跑成本：原始响应落盘之后，解析规则改了只需要重跑第二层，不必再请求一次目标站点。这也是建议保留原始 HTML 或 JSON 的原因，体积换的是可重放性。层与层之间用同一个字典结构，字段定下来就别随手改名，否则上一层加了字段、下一层读不到。

## 增量还是全量

三个问题决定跑增量还是全量：数据会不会变化、有没有稳定且单调的排序键、目标站点是否提供了更新时间。

数据会变、有发布时间排序，就跑增量，每次只抓上次之后的新数据。数据不变、没有排序键，只能全量，靠唯一键去重。数据会变但站点不提供更新时间，就只能周期性全量重刷，或者按列表页倒序只取前几页。

```python title="state.py"
import json
from pathlib import Path

STATE = Path("state.json")


def load():
    if STATE.exists():
        return json.loads(STATE.read_text(encoding="utf-8"))
    return {"page": 1, "since": None, "ids": []}


def save(state):
    STATE.write_text(
        json.dumps(state, ensure_ascii=False), encoding="utf-8"
    )
```

## 断点续爬的三种水位

水位的意思是「上次做到哪里」。三种常见记录方式，各有适用场景。

| 水位 | 存在哪 | 适合 | 风险 |
| --- | --- | --- | --- |
| 页码 | 状态文件或表 | 列表页页码稳定 | 新数据插入导致翻页错位 |
| 时间戳 | 状态文件或表 | 有发布时间且可排序 | 时区、边界重复 |
| ID 集合 | Redis set 或表 | 详情页无顺序 | 占内存，需要定期清理 |

时间戳水位最容易出边界问题：抓取时 `since` 边界那一秒的数据可能被重复抓一次，也可能因为服务端写入延迟漏掉。稳妥的写法是往回多取两分钟，用唯一键兜住重复。

页码水位不适合数据频繁插入的列表：第一页插进三条新数据，第二页的内容整体后移，按页码翻就会漏掉三条。遇到这种站点，用游标接口或者按 ID 倒序翻。

## 失败重试要分级

不是所有失败都值得重试。把失败分成三类，动作完全不同。

| 类型 | 例子 | 动作 |
| --- | --- | --- |
| 瞬时 | 超时、连接重置、503 | 指数退避重试三次 |
| 持续 | 404、页面结构变更取不到字段 | 进死信，不重试 |
| 需人介入 | 登录态失效、验证码 | 告警并暂停该账号 |

```python title="retry_policy.py"
import random


def backoff(attempt, base=2, cap=60):
    raw = min(cap, base ** attempt)
    return raw + random.uniform(0, raw * 0.2)


def classify(status):
    if status in (408, 429, 500, 502, 503, 504):
        return "transient"
    if status in (400, 401, 403, 404):
        return "permanent"
    return "unknown"
```

403 归到持续失败是刻意的：连续出现 403 说明频率或 IP 出了问题，重试只会更快触发风控，正确处理是降速或者换出口。

## 死信队列的意义

瞬时错误重试三次仍失败、持续错误解析不出字段，这些数据不能直接丢掉。死信队列保存的是「失败了但还想要」的记录，加上失败原因与所处阶段，方便复盘和重放。

```python title="dead_letter.py"
import json
import time
from pathlib import Path

DEAD = Path("dead")
DEAD.mkdir(exist_ok=True)


def to_dead(item, reason, stage):
    row = {"ts": round(time.time(), 3), "reason": reason,
           "stage": stage, "item": item}
    path = DEAD / f"{time.strftime('%Y%m%d')}.jsonl"
    with path.open("a", encoding="utf-8") as fp:
        fp.write(json.dumps(row, ensure_ascii=False) + "\n")
```

数据量小写本地 JSONL，多个 worker 写就换成 Redis 的 list：`r.rpush("book:dead", json.dumps(row))`，消费端 `blpop`。死信要有落地页，还要有一个「重放」入口：修好解析规则之后，把这批记录重新跑一遍。

::: key 死信不是垃圾桶
死信队列要能回答三个问题：失败的这批有多少、按原因分哪几类、修完之后怎么重放。只写不读的死信，等于把问题推迟到三个月后。
:::

## 数据校验：入库前的最后一道闸

校验放在入库之前，规则要具体到字段，不能只写「数据是否有效」。

```python title="validate.py"
from decimal import Decimal, InvalidOperation


def validate(row):
    errors = []
    title = row.get("title") or ""
    if not title.strip():
        errors.append("title 为空")
    if len(title) > 200:
        errors.append("title 过长")
    try:
        price = Decimal(str(row.get("price")))
        if not (0 <= price <= 1_000_000):
            errors.append("price 超出范围")
    except InvalidOperation:
        errors.append("price 不是数字")
    return errors
```

四类规则覆盖大部分问题：非空、类型、范围、长度。再加一条「条数环比」，就能抓到整批失败的情况。

```sql title="qc-compare.sql"
SELECT DATE(created_at) AS day,
       COUNT(*) AS total,
       SUM(price IS NULL) AS null_price
FROM book
WHERE created_at >= CURDATE() - INTERVAL 3 DAY
GROUP BY DATE(created_at);
```

环比要双向看：数量骤降说明漏抓，骤增说明重复写入。设阈值时用比例而不是绝对值，日常波动不会误报。

::: warn 环比既看跌也看涨
只对「数量下降」做告警的监控，抓不住「重复写入导致数量翻倍」的问题。两个方向都设阈值，才有意义。
:::

## 数据质量指标

四类指标能覆盖大多数问题，都按「分子除以分母」的比值来定义，方便设置阈值。

- 成功率：成功请求数除以总请求数，反映限流与网络状况。
- 去重率：重复条数占总数的比例，反映重复抓取和唯一键是否生效。
- 字段完整率：非空字段数除以应有字段数，是最先能反映解析失效的指标。
- 更新延迟：最新一条数据的抓取时间与当前时间之差，反映任务是否卡住。

四类指标按天存一张表，出问题时能往前翻两周的趋势。指标不需要实时大屏，能回答「什么时候开始坏的」就够了。

## 日志规范

日志要能当查询用，就要结构化：一行一个 JSON，字段固定。

```json title="log-line.json"
{
  "ts": "2026-02-14T08:00:01+08:00",
  "task": "book-20260214",
  "stage": "fetch",
  "url": "https://a.com/book/1",
  "status": 200,
  "cost_ms": 412,
  "retry": 0,
  "span": "7f3a"
}
```

六个字段是最低要求：时间、任务、阶段、耗时、状态码、重试次数。再加一个关联 ID，同一条数据的多次重试、解析、入库日志都能串起来。

```python title="json_logger.py"
import json
import logging
import time


class JsonFormatter(logging.Formatter):
    def format(self, record):
        row = {
            "ts": time.strftime("%Y-%m-%dT%H:%M:%S"),
            "level": record.levelname,
            "msg": record.getMessage(),
            "task": getattr(record, "task", ""),
            "url": getattr(record, "url", ""),
            "try": getattr(record, "try_no", 0),
        }
        return json.dumps(row, ensure_ascii=False)


handler = logging.StreamHandler()
handler.setFormatter(JsonFormatter())
logging.getLogger().addHandler(handler)
```

不要把整个 HTML 写进日志，那会让日志体积膨胀几十倍，检索也变慢。需要回溯就落原始响应文件，日志里只记文件名或 ID。

## 指标与告警

两种做法都可行：自建 Prometheus 加 Grafana，或者最简版的「统计写入数据库，再定时查询」。

指标体系里的 Counter 与 Gauge 各管一类：请求数、失败数用 Counter，队列积压、并发数用 Gauge。

```python title="exporter.py"
from prometheus_client import Counter, Gauge, start_http_server

REQ = Counter("spider_requests_total", "请求总数",
              ["site", "status"])
LAG = Gauge("spider_queue_lag", "队列积压")

start_http_server(9101)
REQ.labels(site="book", status="200").inc()
LAG.set(1203)
```

```yaml title="prometheus.yml"
scrape_configs:
  - job_name: spider
    static_configs:
      - targets: ["10.0.0.11:9101"]
```

Prometheus 每 30 秒拉一次 `/metrics`，Grafana 画图，Alertmanager 负责路由告警。没有这套组件时，用一张 `metrics` 表加一个每分钟跑的检查脚本，效果差别不大。

## 告警渠道

推送用 webhook 最省事，企业微信与钉钉都是 POST 一个 JSON。

```python title="alert_webhook.py"
import requests


def notify(text):
    url = "https://qyapi.weixin.qq.com/cgi-bin/webhook/send"
    params = {"key": "TOKEN"}
    body = {"msgtype": "text", "text": {"content": text}}
    resp = requests.post(url, params=params, json=body,
                         timeout=5)
    return resp.json()
```

邮件告警可以挂在日志系统上，`ERROR` 级别的日志直接发出去。

```python title="mail_handler.py"
import logging
from logging.handlers import SMTPHandler

handler = SMTPHandler(
    mailhost=("smtp.example.com", 587),
    fromaddr="bot@example.com",
    toaddrs=["ops@example.com"],
    subject="爬虫告警",
    credentials=("bot@example.com", "******"),
)
handler.setLevel(logging.ERROR)
logging.getLogger().addHandler(handler)
```

::: tip 告警要限流
同一个异常每分钟发一百条，等于没发。按「异常类型 + 任务」去重，一小时内同一条只发一次，恢复时补一条恢复通知。
:::

## 值班与止损

告警响起来之后，第一个决定是先降速还是先停。判断依据是异常的性质。

| 指标 | 阈值 | 处置动作 |
| --- | --- | --- |
| 成功率 | 连续 5 分钟低于 80% | 并发降到一半，观察十分钟 |
| ERROR 日志 | 每分钟超过 100 条 | 暂停任务，查根因 |
| 待抓队列 | 积压超过 50 万 | 加 worker 或降低入队速度 |
| 入库条数 | 比昨日同期少 50% | 查采集与入库链路，必要时停 |
| 磁盘使用率 | 超过 85% | 清日志，暂停写盘任务 |
| 单账号重登 | 一小时超过 5 次 | 暂停该账号并通知人处理 |

```python title="stoploss.py"
class Breaker:
    def __init__(self, limit=20, cooldown=600):
        self.limit = limit
        self.cooldown = cooldown
        self.fails = 0
        self.open_at = 0.0

    def record(self, ok, now):
        self.fails = 0 if ok else self.fails + 1
        if self.fails >= self.limit:
            self.open_at = now + self.cooldown
            self.fails = 0

    def closed(self, now):
        return now >= self.open_at
```

速率类异常先降速，正确性类异常先停。数据被写脏、字段整批为空、唯一键失效，这类问题继续跑只会扩大污染范围，必须停下来。限流、超时、队列积压属于速率问题，降速通常能自愈，停掉反而丢了进度。

## 小结

- 管道按采集、解析、清洗、入库、校验、通知六层切分，每层输入输出固定，出问题时才能只重跑一层。
- 是否增量取决于数据会不会变、有没有稳定排序键、站点是否提供更新时间，三者缺一只能全量。
- 页码水位怕插入、时间戳水位怕边界、ID 集合怕内存，选哪种取决于目标页面的排序方式。
- 失败分瞬时、持续、需人介入三类，只有瞬时错误值得重试，且必须用指数退避。
- 死信队列的价值在于可复盘与可重放，只写不读等于没有。
- 字段非空、类型、范围、条数环比是最小的校验集合，环比要同时看涨和跌。
- 日志一行一条 JSON，固定字段加关联 ID，别把整页 HTML 写进去；告警按异常类型去重并设冷却，指标按天存表。
- 速率类异常先降速，数据正确性异常先停下，降速能自愈，污染不会。
