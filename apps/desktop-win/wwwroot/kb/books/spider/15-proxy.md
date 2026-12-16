抓某个电商站的商品列表，前两千个请求一切正常，之后 403 稳定出现，间隔拉长也没用，换个出口 IP 立刻又能跑两千个。这说明对方数的不是请求总量，而是「同一个 IP 在单位时间里来了多少次」。

一旦确认了这个维度，加线程、加机器都没用，因为同一台机器上所有请求的出口 IP 是同一个。要么降低频率，要么换出口。

## 限流发生在出口 IP 上

服务端看到的只有出口 IP。机房里的机器出来是一个固定公网地址，家里的宽带是运营商动态分配的一个地址，公司网络则是一整个 NAT 共享地址。所以「被限流」这件事，本质上是被某个出口地址的用量统计命中。

理解这一点，后面的取舍都变得直白：同机房十台机器共用一条出口，等于一台机器；换成十台各自带独立 IP 的小机器，才是真的十个出口。

## 代理的类型

代理首先按协议分，再按匿名度分，最后按来源分。协议决定客户端能不能用，来源决定成本与稳定性。

| 类型 | 成本 | 典型用途 |
| --- | --- | --- |
| 数据中心 HTTP/HTTPS | 低，按 IP 或按量 | 量大、风控较松的站点 |
| 住宅代理 | 高，按流量计费 | 风控严格、需要真实家宽 |
| 移动代理 | 最高 | 移动端页面、4G 出口 |
| SOCKS5 | 与上面叠加 | 需要全流量转发或 UDP |

匿名度只影响对方能不能从请求头里看出「这是代理」。透明代理会带 `X-Forwarded-For`，匿名代理只改 IP，高匿代理什么都不透露。做数据采集时用高匿是基本要求，否则等于主动暴露。

## 代理从哪里来

三条路：自己买机器搭、从服务商买 IP 列表、买隧道代理。

自建最简单也最可控，一台小机器装个 `squid` 或 `tinyproxy` 就能当出口，缺点是 IP 数量受限于你买了多少台机器，而且机房 IP 的纯净度不高。

买 IP 列表是按条付费，服务商给一个接口，返回 `ip:port` 与过期时间，自己负责校验与淘汰。

```json title="proxy-api.json"
{
  "code": 0,
  "data": [
    {"ip": "10.1.1.1", "port": 8080, "expire": 300},
    {"ip": "10.1.1.2", "port": 8080, "expire": 300}
  ]
}
```

隧道代理是第三种：服务商给一个固定入口 `host:port`，每次请求它自动分配出口 IP。客户端完全不用管采集、校验、淘汰，只维护一个地址。

::: note 为什么隧道代理比免费池稳
免费代理是「别人不要的机器」，随时掉线、随时被目标站点拉黑，还要自己写校验与打分。隧道代理把 IP 池、健康检查、轮换都放在服务端，客户端只要一个地址加认证，稳定性差了一个量级。
:::

## requests 与 httpx 的三种写法

`requests` 里设置代理有三个位置，作用范围依次变大。

```python title="proxies_three_ways.py"
import os
import requests

PROXY = "http://user:pass@10.1.1.1:8080"

requests.get("https://example.com", proxies={"https": PROXY})

s = requests.Session()
s.proxies.update({"http": PROXY, "https": PROXY})

os.environ["HTTPS_PROXY"] = PROXY
```

注意字典的键要和目标协议对得上：抓 `https` 站点用 `https` 键，抓 `http` 站点用 `http` 键，两个都写最省心。写错的表现是请求成功但走了直连，代理根本没生效。

`httpx` 的参数名是单数的 `proxy`，同步与异步用法一致。

```python title="httpx_proxy.py"
import httpx

with httpx.Client(proxy="http://10.1.1.1:8080", timeout=10) as c:
    print(c.get("https://example.com").status_code)
```

环境变量那一种最省事，也最容易出事：它会作用于整个进程，包括不想走代理的那些请求。

```bash title="proxy-env.sh"
export HTTPS_PROXY="http://user:pass@10.1.1.1:8080"
export HTTP_PROXY="http://user:pass@10.1.1.1:8080"
python crawl.py
```

::: warn 环境变量会污染全局
设了 `HTTPS_PROXY` 之后，进程里所有 `requests` 调用都会走代理，包括健康检查、日志上报、调用内部接口。要么只给爬虫进程设，要么就老老实实用 `proxies` 参数。
:::

## 代理认证

带账号密码的代理，直接写进 URL 的 userinfo 部分，`requests` 会自动处理成认证头。

```python title="proxy_auth.py"
from urllib.parse import quote

user = "demo"
pwd = "p@ss word"
auth = f"{quote(user)}:{quote(pwd)}"
proxy = f"http://{auth}@10.1.1.1:8080"
print(proxy)
```

密码里有 `@`、`:`、`/` 这类字符必须转义，否则 URL 解析会把它们当分隔符，报错信息却只说「代理不可用」。遇到 407 先检查这一条，比怀疑代理失效更快。

## 代理池的最小实现

五个环节：采集、校验、存储、取用、淘汰。数据量不大时 `dict` 足够，重启要保留就换 Redis 的 hash。

```text title="pool-flow.txt"
采集  从 API 或页面拿到 ip:port 列表
校验  并发访问回显 IP 接口，比对出口
存储  dict 或 Redis，带延迟与分数
取用  按分数排序取最优，或随机分散
淘汰  失败扣分，分数归零移出
```

```python title="proxy_pool.py"
import time
from concurrent.futures import ThreadPoolExecutor

import requests

ECHO = "https://httpbin.org/ip"
TIMEOUT = 5


def check(proxy):
    start = time.time()
    try:
        r = requests.get(
            ECHO, proxies={"http": proxy, "https": proxy},
            timeout=TIMEOUT,
        )
        ip = r.json().get("origin", "")
        if r.status_code != 200 or not ip:
            return None
        cost = (time.time() - start) * 1000
        return {"proxy": proxy, "ip": ip,
                "latency": round(cost), "score": 100}
    except (requests.RequestException, ValueError):
        return None


def refresh(raw_list, workers=32):
    with ThreadPoolExecutor(workers) as pool:
        rows = list(pool.map(check, raw_list))
    return {r["proxy"]: r for r in rows if r}


def pick(pool):
    alive = [r for r in pool.values() if r["score"] > 0]
    if not alive:
        return None
    return max(alive, key=lambda r: r["score"])["proxy"]


def report(pool, proxy, ok):
    row = pool.get(proxy)
    if not row:
        return
    step = 5 if ok else -25
    row["score"] = min(100, row["score"] + step)
    if row["score"] <= 0:
        pool.pop(proxy, None)


if __name__ == "__main__":
    raw = ["http://1.2.3.4:8080", "http://5.6.7.8:3128"]
    pool = refresh(raw)
    print(len(pool), pick(pool))
```

校验用多线程，一个代理给 5 秒，30 个并发基本不占什么资源。生产环境把 `refresh` 放进一个循环，每十分钟跑一次，新代理用 `setdefault` 补进池子，别覆盖已有分数。

## 校验：怎么判断一个代理还能用

只看「能不能连上」不够，要看它是不是真的在替请求换出口。做法是访问一个回显客户端 IP 的接口，把返回的 IP 与代理声明的 IP 对比。

| 校验项 | 判定标准 | 说明 |
| --- | --- | --- |
| 出口 IP | 与代理声明的 IP 一致 | 不一致说明被二次转卖 |
| 延迟 | 小于 2000 ms | 太慢会拖垮整体吞吐 |
| 稳定性 | 连续三次成功 | 单次成功可能是偶然 |
| 并发 | 10 并发不掉线 | 便宜的代理常常一压就崩 |

::: tip 别用目标站点做校验
用目标站点校验代理，等于用最贵的流量做一次探测，还会额外制造一次可疑请求。找 `httpbin` 这类回显服务，或者自己部署一个返回 `request.remote_addr` 的接口。
:::

## 什么情况下换 IP

换 IP 有三种策略，代价依次上升。

每个请求换一个，最分散也最容易被识别为「同一个账号在多个城市同时活动」，登录态还会因为 IP 跳变而失效。

每个会话固定一个，适合需要登录的场景：Cookie 与 IP 绑定，跳变会触发风控。

失败才换，最贴近真实用户的行为，也是大多数场景的最佳选择：正常请求走当前 IP，遇到 403、429 或连续超时才切换，切换后给一段冷却时间。

```python title="rotate.py"
import itertools

import requests


def make_fetch(proxies):
    ring = itertools.cycle(proxies)

    def fetch(url):
        proxy = next(ring)
        try:
            r = requests.get(url, proxies={"https": proxy},
                             timeout=8)
            if r.status_code == 200:
                return r
        except requests.RequestException:
            pass
        return requests.get(url, timeout=8)

    return fetch
```

## 代理失效的常见表现

不同异常对应不同原因，处理动作也不该一样。

| 现象 | 原因 | 处置 |
| --- | --- | --- |
| `ProxyError` | 代理连不上或隧道断开 | 扣分，切下一个 |
| 407 | 认证失败或已欠费 | 检查认证串，别盲目重试 |
| 502 与 503 | 代理上游故障 | 短暂重试，标记降级 |
| 大量超时 | 代理带宽被打满 | 降并发，换更好的线路 |
| 200 但页面上有代理商广告 | 代理拦截并改写了响应 | 直接淘汰，别解析 |

```text title="proxy-error.txt"
requests.exceptions.ProxyError: Unable to connect to proxy
requests.exceptions.SSLError: certificate verify failed
407 Proxy Authentication Required
502 Bad Gateway
```

`ProxyError` 是连接层失败，`SSLError` 多半是代理做了中间人，407 是认证问题。三者的共同点是「重试同一个代理没有意义」，处理逻辑应该直接换。

## 隧道代理

隧道代理的用法就是把一个固定地址填进 `proxies`，服务端按请求分配出口。

```python title="tunnel.py"
import requests

PROXY = "http://user:pass@t.abc.com:8000"
r = requests.get(
    "https://httpbin.org/ip",
    proxies={"https": PROXY},
    timeout=10,
)
print(r.json())
```

多数服务商支持在用户名后加后缀来指定行为，例如 `user-session-abc` 表示本次会话固定出口，`user-region-us` 表示指定地区。后缀规则看服务商文档，不要自己猜。

隧道代理的成本按流量或按请求计费，做图片站、视频站之前先算清楚平均页面大小，否则账单会超出预期。

## 合规提醒

代理是解决「出口被限流」的技术手段，不是规避访问限制的工具。目标站点的服务条款明确禁止自动化访问，或者 robots.txt 里写明了不允许，换多少个 IP 都不改变违规的性质。代理只应该用在「允许访问、但需要分散压力的场景」，以及自己拥有授权的数据源上。

被限流时最稳妥的顺序是：先看 robots 与服务条款，再降速，最后才考虑换出口。频率控制、账号使用、代理采购这三件事，都要在合规的范围内做。

## 小结

- 限流统计的是出口 IP，同机房多台机器共用一个出口，等于没有扩容。
- 代理先按协议选（HTTP 与 SOCKS5），再按来源选（数据中心、住宅、移动），成本与纯净度成正比。
- 隧道代理把 IP 池与校验放在服务端，客户端只维护一个地址，比自建免费池稳定得多。
- `requests` 的 `proxies` 字典键要与目标协议对应，写错的表现是「请求成功但代理没生效」。
- 代理认证写进 URL 时，密码里的特殊字符必须 `quote`，407 先查这一条。
- 代理池只要五个环节：采集、校验、存储、取用、淘汰；校验看出口 IP、延迟、连续成功率与并发，别用目标站点做探测。
- 换 IP 的默认策略是「失败才换」，每请求都换会毁掉登录态，也会暴露行为。
- 代理用于分散压力，不用于绕过明确禁止的访问限制，被限流时先降速再谈换出口。
