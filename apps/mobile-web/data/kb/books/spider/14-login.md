脚本跑了一夜，早上翻日志发现后半段抓回来的全是登录页的 HTML，状态码还是 200。解析器照样能跑，字段照样能取到，只是取到的是「用户名」「密码」「忘记密码」三个词。这类问题不会报错，只会安静地把数据变脏。登录是爬虫里少有的「一次成功、长期失效」的环节，请求写法本身很简单，难的是把登录成功的那份凭证稳定地带到后续每一个请求上，并且在它失效时知道该重来。

## 三种登录形态

不同站点的登录入口，维护成本差得很远，值得一开始就判断清楚属于哪一类。

| 登录方式 | 维护成本 | 适用场景 |
| --- | --- | --- |
| 表单登录 | 低，要处理 CSRF 与验证码 | 自己注册的账号，接口相对稳定 |
| 扫码登录 | 中，人工扫一次可长期复用 | 只支持扫码的国内站点 |
| OAuth 第三方 | 高，涉及授权、刷新与回收 | 开放平台，有正式授权的接口 |

表单登录最常见，也最容易被写成「直接 POST 用户名和密码」。扫码登录的实质是「人工完成一次授权，把结果转成 Cookie 或 token」。OAuth 则需要走完整的授权码流程，多数时候官方文档里有现成的示例，照着做即可。

## 表单登录的完整流程

直接 POST 用户名和密码，十次里有八次会失败，缺的往往不是账号，而是页面上那个随机会话一起生成、提交时必须原样带回的隐藏字段。

正确的顺序是先 GET、再 POST：GET 登录页时拿到一个 Session，服务端在这个 Session 上绑定了一个 CSRF token；POST 时把同一个 token 带回去，服务端才认。

```text title="login-form.html"
<form action="/login" method="post">
  <input type="hidden" name="_csrf" value="a1b2c3">
  <input type="text" name="user">
  <input type="password" name="pass">
</form>
```

先用 `Session` 打开登录页，把表单里的隐藏字段全部收集起来。用哪个解析器都行，这里用 BeautifulSoup。

```python title="fetch_login_page.py"
import requests
from bs4 import BeautifulSoup

s = requests.Session()
s.headers.update({"User-Agent": "Mozilla/5.0 (compatible; demo)"})

LOGIN_URL = "https://example.com/login"
html = s.get(LOGIN_URL, timeout=10).text
soup = BeautifulSoup(html, "lxml")

action = soup.select_one("form")["action"]
payload = {
    f.get("name"): f.get("value", "")
    for f in soup.select("form input") if f.get("name")
}
print(action, payload)
```

注意 `action` 要取表单自己声明的地址，而不是浏览器地址栏里的那个，两者经常不一致。

```python title="submit_login.py"
payload.update({"user": "demo@example.com", "pass": "******"})
resp = s.post("https://example.com" + action, data=payload,
              allow_redirects=False, timeout=10)
print(resp.status_code, resp.headers.get("location"))
print(s.cookies.get_dict())
```

表单登录里有两个细节容易踩坑：一是 `allow_redirects=False`，先看清楚服务端跳到哪里，成功了再放行；二是 POST 之后不要新建 `Session`，Cookie 就存在这个对象里，换对象等于白登录。

## CSRF token 的识别与处理

CSRF token 一般放在三个位置：表单的隐藏字段、页面 `<meta>` 标签、以及一个单独的 Cookie。找到哪个就带哪个，找不到时优先看网络面板里那个真实的 POST 请求带了什么。

```python title="csrf_meta.py"
import re

meta = re.search(
    r'<meta name="csrf-token" content="([^"]+)"', html
)
token = meta.group(1) if meta else None

s.headers.update({
    "X-CSRF-Token": token,
    "Referer": LOGIN_URL,
})
```

有些站点把 token 放在 Cookie 里，提交时要求请求头与 Cookie 里的值一致，这种不需要额外解析，只要保持同一个 `Session` 就行。

::: tip token 必须同会话取
手动复制一个 token 写死在代码里，通常活不过几分钟。token 与 Session 绑定，必须在同一个会话里先取后用。
:::

## 验证码处在流程的哪个位置

验证码的识别方法属于另一个话题，登录流程里要关心的是它在顺序中的位置：先拿到带验证码的登录页，取图、识别、拼进表单，再提交。任何一次失败都要重新取图，不能拿旧图和旧 token 反复试。

```python title="captcha_flow.py"
def login_with_captcha(session, user, password, recognize):
    page = session.get(LOGIN_URL, timeout=10).text
    img = session.get(LOGIN_URL + "/captcha", timeout=10).content
    code = recognize(img)
    data = {"user": user, "pass": password, "code": code}
    resp = session.post(LOGIN_URL, data=data, timeout=10)
    return resp.json().get("code") == 0
```

`recognize` 是一个把图片字节换成字符串的函数，内部用什么方案不影响这里的编排。失败时整段重来一次即可，重试超过三次就停下来，等下一轮。

::: warn 重试要有上限
验证码错了就重试，很容易把「密码错误」也当成「验证码错误」，几分钟内触发风控。重试次数设成 3 次，并且每次都换新会话。
:::

## 登录成功后怎么保存

Cookie 存在 `Session` 对象里，进程一退出就没了。要复用，得把它导出成能落盘的结构。简单的做法是 `get_dict()`，只保留名字和值，适合那些 Cookie 不区分域名路径的站点。

```python title="save_cookies.py"
import json
from pathlib import Path

Path("cookies.json").write_text(
    json.dumps(s.cookies.get_dict(), ensure_ascii=False),
    encoding="utf-8",
)


def load_cookies(session, path="cookies.json"):
    row = json.loads(Path(path).read_text(encoding="utf-8"))
    session.cookies.update(row)
    return session

rows = [{"name": c.name, "value": c.value, "domain": c.domain,
         "path": c.path, "expires": c.expires} for c in s.cookies]
```

严格一点的做法是连 `domain`、`path`、`expires` 一起保存，适合有多个子域名的站点。恢复时用 `requests.cookies.cookiejar_from_dict` 或者逐条 `session.cookies.set(...)`。Cookie 是带域名的，`domain` 写错的表现是请求发出去了但依然是未登录状态。

## JWT 的结构、位置与过期

有些站点不用 Cookie，登录接口直接返回一个 `token` 字符串，长得像 `xxx.yyy.zzz`。这是 JWT，三段分别是头、载荷、签名，中间用点分隔。

载荷是 Base64Url 编码的 JSON，解出来就能看到 `exp`（过期时间戳）、`uid`、`scope` 等字段。爬虫不需要校验签名，只需要读出 `exp`，在过期之前提前换新。

```python title="parse_jwt_exp.py"
import base64
import json
import time


def decode_payload(token):
    part = token.split(".")[1]
    pad = "=" * (-len(part) % 4)
    raw = base64.urlsafe_b64decode(part + pad)
    return json.loads(raw)


def expires_in(token):
    exp = decode_payload(token).get("exp", 0)
    return exp - int(time.time())
```

解出来的载荷里，`exp` 是过期时间戳，`uid`、`scope` 是业务字段。JWT 放在请求头里，格式固定：`Authorization: Bearer <token>`。它和 Cookie 最大的区别是不需要服务端存储会话，所以服务端不给「续期」的余地，只能自己盯着 `exp`。判断方式就是 `expires_in(token) < 60`，留 60 秒余量给网络延迟与时钟误差，别等到刚好过期才换，那样会出现一批必然失败的请求。

| 维度 | Cookie 会话 | JWT |
| --- | --- | --- |
| 携带位置 | 请求头 `Cookie` | 请求头 `Authorization` |
| 过期判断 | 看 `expires` 或响应状态 | 解 `payload.exp` |
| 续期方式 | 重新登录换 Cookie | refresh token 换新 token |
| 抓取注意 | 域名、路径要对得上 | 不要手改签名部分 |

::: key 只读 exp，不要验签
解码载荷是为了知道还有多久过期，不是判断 token 真伪。签名由服务端校验，篡改载荷只会让请求被拒绝。
:::

## 扫码登录的轮询

扫码没有表单可提交，它本质是一个状态机：服务端生成二维码与一个票据，客户端拿着票据反复问「扫了没」。

```text title="qr-states.txt"
0 等待扫码   还没人扫，继续轮询
1 已扫码     手机上确认了，等授权
2 已授权     返回 token 或写入 Cookie
3 已失效     二维码过期，重新获取
```

```python title="qr_poll.py"
import time


QR_STATUS = "https://example.com/qr/status"


def poll_ticket(ticket, timeout=180):
    deadline = time.time() + timeout
    while time.time() < deadline:
        r = requests.get(QR_STATUS, params={"ticket": ticket},
                         timeout=10).json()
        if r.get("state") == 2:
            return r.get("token")
        if r.get("state") == 3:
            return None
        time.sleep(2)
    return None
```

轮询间隔不要低于 1 秒，二维码有效期通常两分钟左右。拿到 token 之后立刻把它写进 Cookie 池或配置，不要留在内存里等下次启动。

## Cookie 池的设计

只有一个账号时，把 Cookie 存文件就够了。需要同时跑多个账号，就得有一个池：每个账号一份会话，按健康度取用，失效的剔除并标记。

```python title="cookie_pool.py"
import random
import time


class CookiePool:
    def __init__(self, accounts):
        self.items = [
            {"name": a["name"], "cookies": a["cookies"],
             "ok": True, "fail": 0, "last": 0.0}
            for a in accounts
        ]

    def get(self):
        alive = [i for i in self.items if i["ok"]]
        if not alive:
            raise RuntimeError("没有可用账号")
        return random.choice(alive)

    def report(self, item, success):
        item["last"] = time.time()
        item["fail"] = 0 if success else item["fail"] + 1
        if item["fail"] >= 3:
            item["ok"] = False
```

池子的三个关键动作：取用时随机分散、失败时给对应账号记一笔、连续失败三次就标记为不可用。真正失效的账号要先重登一次再决定是否剔除，否则网络抖动会把好账号一起干掉。

## 登录态失效怎么发现

失效的情况有三种典型表现，只判断状态码不够。

| 信号 | 含义 | 处置 |
| --- | --- | --- |
| 302 跳到 `/login` | 会话已过期 | 重登一次再重试该请求 |
| 200 但页面含登录框 | 半登录或页面降级 | 判页面特征，别只看状态码 |
| JSON 里 `code` 为 401 | token 失效 | 刷新或换账号 |
| 403 且返回风控页 | 被限制而非过期 | 降速换 IP，不要重登 |

```python title="detect_login.py"
def is_logged_in(resp):
    if resp.status_code in (301, 302):
        return "login" not in resp.headers.get("location", "")
    if resp.url.rstrip("/").endswith("/login"):
        return False
    text = resp.text[:4000]
    return "请登录" not in text and "login-form" not in text
```

只检查第一屏文本是刻意的：整页扫描太慢，而登录页的入口通常就在页面顶部。真正的判断标准应该来自目标站点，先手工测一次未登录时的返回，把特征记下来。

::: note 200 不等于成功
登录态失效最典型的表现就是返回 200 加一个登录页。只根据状态码判断成败的脚本，会把登录页当数据存下来，而且很难在事后发现。
:::

## 自动重登的边界

发现失效就重登，听起来很自然，但重登本身是高风险动作：同一个账号短时间内反复登录，比持续抓取更容易触发风控。所以重登必须有限制。

```python title="relogin.py"
import time


class Limiter:
    def __init__(self, gap=600, limit=5, window=3600):
        self.gap, self.limit, self.window = gap, limit, window
        self.hits = []

    def allow(self):
        now = time.time()
        self.hits = [t for t in self.hits if now - t < self.window]
        if self.hits and now - self.hits[-1] < self.gap:
            return False
        if len(self.hits) >= self.limit:
            return False
        self.hits.append(now)
        return True
```

两道限制：两次重登之间至少隔十分钟，一小时内最多五次。超过限制就不再尝试，把账号标记为需要人工处理，同时发出告警。抓取可以停，账号被封才是真正的损失。

## 用 Playwright 导出一份登录态

有些站点的登录流程复杂到不值得逆向：滑块、短信、设备校验都齐了。这种情况下最省事的是用浏览器人工登录一次，把整个存储状态导出，之后用无头模式复用。

```python title="export_state.py"
from playwright.sync_api import sync_playwright

with sync_playwright() as p:
    browser = p.chromium.launch(headless=False)
    ctx = browser.new_context()
    page = ctx.new_page()
    page.goto("https://example.com/login")
    page.wait_for_url("**/home", timeout=300_000)
    ctx.storage_state(path="state.json")
    browser.close()
```

`storage_state` 里包含 Cookie 与 localStorage，重启浏览器时直接加载即可恢复登录态，写法是 `browser.new_context(storage_state="state.json")`。同一个文件也能喂给 `requests`：读出里面的 `cookies` 数组，转成 dict 塞进 `Session.cookies`，只是 localStorage 里的东西拿不到，遇到把 token 放在 localStorage 的站点，仍然要走浏览器。

::: ok 人工登录一次是合理成本
扫码、短信、滑块全都撞上的站点，逆向登录流程的投入远大于人工扫一次码。把这次授权存成 `storage_state`，配合定期刷新，通常能稳定用几周。
:::

## 小结

- 登录态问题的典型表现不是报错，而是返回 200 加一个登录页，判断成败要判内容而不是只判状态码。
- 表单登录必须走「先 GET 拿隐藏字段与 CSRF token，再 POST」的顺序，token 与 Session 绑定，不能跨会话复用。
- 验证码错一次就换新会话重新取图，重试上限三次，避免把密码错误误判成验证码错误。
- Cookie 导出建议连 `domain`、`path`、`expires` 一起存，只存名字和值在多个子域名下会失效。
- JWT 只解载荷读 `exp`，不校验签名，提前 60 秒换新，避免出现一批必然失败的请求。
- 扫码登录是状态机加轮询，拿到 token 后立刻落到池子里，别留在内存等下次启动。
- Cookie 池要随机取用、失败计数、连续三次失败才剔除，真正失效的账号先重登一次再决定。
- 自动重登要限频并设上限，超过上限就停抓发告警，账号被风控的代价远高于停几个小时。
