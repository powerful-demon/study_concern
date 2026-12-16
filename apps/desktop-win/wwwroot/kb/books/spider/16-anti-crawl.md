抓取被拦下的那一刻，很多人的第一反应是「上代理、上浏览器、加并发」，结果越对抗越糟。这一章讲清楚站点在防什么、怎么判断自己被拦了，以及正确的处置顺序。

## 站点在防什么

| 维度 | 手段 | 表现 |
| --- | --- | --- |
| 频率 | 同 IP / 同账号限流 | `429`、空数据、跳验证页 |
| 身份 | `User-Agent`、`Referer` 校验 | `403`、返回错误页 |
| 会话 | Cookie / token 校验 | `302` 跳登录 |
| 参数 | 签名、时间戳、一次性 token | 参数错、返回 `400` |
| 行为 | 访问路径异常、速度恒定 | 触发风控、封号 |
| 指纹 | TLS 指纹、浏览器指纹 | 直接拒绝连接 |
| 内容 | 蜜罐链接、隐藏字段 | 抓到陷阱后被封 |

::: key 反爬不是「一道墙」，而是一组信号
大多数站点不会因为一次可疑请求就封你，而是累积信号：频率、头的一致性、访问路径、时段。理解这一点，就知道「降速」往往比「换代理」更有效。
:::

## 先判断：真的被拦了吗

```python title="三种典型信号"
import requests

resp = requests.get(url, headers={"User-Agent": "Mozilla/5.0"},
                    timeout=10)

# 信号一：状态码异常
print(resp.status_code)          # 403 / 429 / 503

# 信号二：状态码正常但内容不对
print(len(resp.text))            # 比平时短很多
print("验证" in resp.text)        # 出现验证码页面
print("登录" in resp.text[:500])

# 信号三：JSON 接口返回业务错误码
print(resp.json().get("code"))   # 401 / 10001 之类
```

| 现象 | 更可能是 |
| --- | --- |
| 稳定 403 | 请求头不全（`UA` / `Referer`） |
| 偶发 429 | 频率超了 |
| 全部 200 但内容为空 | 参数错、缺签名、Cookie 失效 |
| 第一次正常，之后全失败 | 被限流或封 IP |
| 只有某几个 URL 失败 | 页面本身 404 或结构变了 |

::: warn 不要一上来就怀疑被封
「抓不到」的原因里，请求头缺失、参数写错、Cookie 过期占了绝大多数。先按第 03、04 章的清单逐项排除，再考虑反爬。
:::

## 识别常见反爬手段

```python title="逐项试探：删掉某个头看是否失败"
import requests

base = {
    "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64)",
    "Referer": "https://example.com/list",
    "Accept": "text/html,application/xhtml+xml",
}

for key in ["User-Agent", "Referer", "Accept"]:
    headers = {k: v for k, v in base.items() if k != key}
    resp = requests.get(url, headers=headers, timeout=10)
    print(f"去掉 {key}: {resp.status_code} {len(resp.text)}")
```

| 手段 | 怎么确认 |
| --- | --- |
| `UA` 校验 | 换成 `python-requests` 就失败 |
| `Referer` 校验 | 去掉后 403 |
| 签名校验 | 改动任意参数就报错 |
| 时间戳有效期 | 隔一段时间重放旧请求失败 |
| 一次性 token | 同一 token 第二次请求失败 |
| 蜜罐链接 | 页面上有 `display:none` 的链接，点了就被标记 |

```python title="找蜜罐链接"
from bs4 import BeautifulSoup

soup = BeautifulSoup(html, "lxml")
for a in soup.select("a"):
    style = a.get("style", "")
    if "display:none" in style or "visibility:hidden" in style:
        print("疑似蜜罐:", a.get("href"))
```

::: danger 蜜罐是「抓得越全，死得越快」的典型
页面里隐藏的链接、只有爬虫会访问的路径、`robots.txt` 里 `Disallow` 的地址，都可能被用作识别标记。抓取时只走你真正需要的路径，不要盲目遍历所有链接。
:::

## 正确的处置顺序

```text title="按成本从低到高"
① 检查请求头是否完整（UA / Referer / Accept）
② 检查 Cookie / token 是否有效
③ 降速：加延时、降并发
④ 换时段：避开高峰
⑤ 找官方接口 / 开放平台
⑥ 停止：明确禁止自动化时不再尝试
```

```python title="降速的最简实现"
import random
import time

def polite_get(session, url):
    time.sleep(random.uniform(1.5, 3.5))     # 随机延时
    return session.get(url, timeout=10)
```

| 措施 | 适用 | 代价 |
| --- | --- | --- |
| 加延时 | 频率触发的限流 | 抓取变慢 |
| 降并发 | 并发过高被限 | 吞吐下降 |
| 补请求头 | 头校验 | 几乎为零 |
| 重登 / 刷新 token | 会话失效 | 需要登录逻辑 |
| 换代理 | IP 维度被封 | 成本与不稳定 |
| 找官方 API | 长期项目 | 需要申请 |

::: tip 「慢」是稳定性的一部分
把并发从 20 降到 5、每请求加 2 秒延时，看起来慢了四倍，但因为不再触发限流和重试，实际完成时间往往更快。稳定爬虫的默认姿态就是「慢而稳」。
:::

## 退避与限速

```python title="指数退避"
import time

def backoff(fn, retries=4):
    for i in range(retries):
        try:
            result = fn()
            if result is not None:
                return result
        except Exception as e:
            print("失败", e)
        wait = min(2 ** i, 60)
        print(f"退避 {wait}s")
        time.sleep(wait)
    return None
```

```python title="令牌桶限速"
import time


class RateLimiter:
    def __init__(self, rate=2.0):
        self.rate = rate           # 每秒允许的请求数
        self.tokens = rate
        self.last = time.monotonic()

    def acquire(self):
        now = time.monotonic()
        self.tokens = min(
            self.rate, self.tokens + (now - self.last) * self.rate
        )
        self.last = now
        if self.tokens < 1:
            time.sleep((1 - self.tokens) / self.rate)
            self.tokens = 0
        else:
            self.tokens -= 1
```

::: note 限速要看对方，不是看自己
「每秒 10 个请求」对你很轻松，对一个日活百万的站点可能毫无压力，对一个小博客就是攻击。判断依据应该是对方的承载能力，而不是你的机器性能。
:::

## 合规与法律边界

```text title="动手前必须确认的四件事"
① robots.txt 是否允许该路径
② 服务条款是否禁止自动化访问
③ 数据是否含个人信息 / 是否受著作权保护
④ 频率是否会影响对方正常服务
```

| 行为 | 风险 |
| --- | --- |
| 无视 robots 抓取禁止路径 | 违约，可能被追责 |
| 绕过登录 / 付费墙 | 侵犯他人权益 |
| 采集个人信息 | 违反《个人信息保护法》 |
| 高频请求导致服务不可用 | 可能构成破坏计算机信息系统 |
| 抓取后转卖数据 | 侵犯著作权 / 商业秘密 |

::: danger 这些不是「技术难度」问题，而是「能不能做」问题
遇到明确禁止自动化访问的站点，正确路径是：找官方开放平台 → 申请 API → 商务合作 → 放弃。升级对抗手段只会放大风险，不会解决合法性问题。
:::

## 一张决策表

| 情况 | 该做什么 |
| --- | --- |
| 缺头导致 403 | 补齐 `UA` / `Referer` |
| 频率导致 429 | 降速 + 退避 |
| Cookie 过期 | 重登或刷新 token |
| 参数有签名 | 分析签名逻辑（第 09 章） |
| 数据要执行 JS | 上浏览器（第 08 章） |
| 有验证码 | 降速 / 找官方接口（第 10 章） |
| 明确禁止自动化 | 停止，找官方渠道 |

## 小结

- 反爬是频率、身份、会话、参数、行为、指纹多维度信号的累积，不是单点拦截。
- 「抓不到」先排查请求头、参数、Cookie，再怀疑被封。
- 逐项删除请求头做试探，能快速定位站点在校验什么。
- 蜜罐链接与隐藏路径是识别爬虫的常见手段，只走需要的路径。
- 处置顺序：补头 → 修会话 → 降速 → 换时段 → 找官方接口 → 停止。
- 降速与退避往往比换代理更有效，也更便宜。
- 限速标准应该按对方承载能力判断，而不是按自己的机器性能。
- 遇到明确禁止自动化的站点，正确做法是找官方渠道，不是升级对抗。
