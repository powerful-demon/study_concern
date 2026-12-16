打开一个商品详情页，屏幕上写着「共 42 条评价」，把页面源码存下来搜 `42`，一条也搜不到。列表页更直接：滚动条的每一屏都是新内容，HTML 里却始终只有两三个骨架屏占位符。数据确实传到了浏览器，只是没走「服务端拼 HTML」这条路。

要拿到它，就得从网络层理解这个页面：请求了哪些接口、参数怎么来的、哪些值每次都要重算。这套手艺通常叫接口分析，往深里走涉及对前端 JS 的阅读，也就是常说的逆向。

## 先判断页面是怎么渲染的

判断错了，后面全是无用功。四种检查方式按成本从低到高排列。

| 检查方式 | 典型结果 | 结论 |
| --- | --- | --- |
| 右键查看网页源代码 | 商品名、价格都在 | 服务端渲染，直接解析 HTML |
| 源码与 Elements 面板对比 | 源码空壳，Elements 有内容 | 前端渲染，去找请求接口 |
| `curl` 或 requests 直取 | 只有 `<div id="app">` | 前端渲染，且无内嵌数据 |
| 源码里有大段 script | `__NEXT_DATA__`、`window.__STATE__` | 数据已内嵌，直接抽 JSON |

区分「查看源代码」和「Elements」是最关键的一步：前者是服务器返回的原始字节，后者是 JS 执行后的实时 DOM。两者不一致，就说明数据是后到的。

```python title="render_check.py"
import requests

html = requests.get("https://example.com/feed", timeout=10).text
print("字节数", len(html))
print("含目标文案", "共 42 条" in html)
print("含空容器", '<div id="app">' in html)
print("含内嵌 JSON", "__NEXT_DATA__" in html)
```

## Network 面板的过滤技巧

列表里有几百条请求，肉眼找接口效率极低。按顺序用这几招，通常半分钟能定位。

- 点 `Fetch/XHR` 过滤，直接排掉文档、图片、字体。
- 在 filter 输入框里填域名关键字，比如 `api`，只看接口域。
- 勾上 `Preserve log` 与 `Disable cache`，避免跳转清空记录、缓存掩盖真实请求。
- 看 `Initiator` 列，能直接跳到发起该请求的 JS 代码位置。
- 右键 `Copy as cURL`，得到一条可复现的完整命令。

```bash title="copy_as_curl.sh"
curl 'https://api.example.com/v1/feed?page=1&size=20' \
  -H 'accept: application/json' \
  -H 'referer: https://example.com/feed' \
  -H 'x-sign: 9f2c1a8e7b' \
  --compressed
```

把这条命令先原样跑通，确认能拿到数据，再翻译成代码。`Copy as cURL (bash)` 保留的头部顺序和编码方式都是浏览器当时的样子，直接照搬最省事。

```python title="replay.py"
import requests

url = "https://api.example.com/v1/feed"
params = {"page": 1, "size": 20}
headers = {
    "accept": "application/json",
    "referer": "https://example.com/feed",
    "x-sign": "9f2c1a8e7b",
}
resp = requests.get(url, params=params, headers=headers, timeout=10)
print(resp.status_code, resp.json()["data"][:2])
```

::: tip 三条快速定位法
一、按响应大小排序，列表接口通常几十 KB，一眼就能看到。二、搜响应内容里的一个特征字段名（比如 `"author"`），比搜 URL 准。三、翻到第二页再点一次，Network 里只会多出一条新请求，那就是分页接口。
:::

## 数据不在 HTML 里时的三条路

按性价比排序，绝大多数情况停在第一条就够了。

1. **找接口**：数据总得从某处来，Network 里那个返回 JSON 的请求就是源头。
2. **找内嵌 JSON**：源码里可能已经有整份数据，等着被前端读走，不必再发请求。
3. **上浏览器**：前两条都走不通，才考虑驱动浏览器渲染后取 DOM。

第二条常被忽略。Next.js、Nuxt、Vue 服务端注入都会把初始状态序列化进 HTML，格式稳定，取出来就是一个完整对象。

```python title="embedded_json.py"
import json
import re

import requests

html = requests.get("https://example.com/item/1", timeout=10).text
m = re.search(r'id="__NEXT_DATA__"[^>]*>(.*?)</script>', html, re.S)
data = json.loads(m.group(1))
print(list(data["props"]["pageProps"].keys()))
```

这类 JSON 一般是「首屏那几十条」，翻页仍然要打接口。所以正确的组合是：内嵌 JSON 拿首屏，接口接力拿后续，浏览器只在最后兜底。

## 参数分析：分清哪些值会变

抓到一个接口，把参数逐项分类，才知道哪些能照抄、哪些必须现算。

| 参数形态 | 例子 | 是否需要每次重算 |
| --- | --- | --- |
| 固定值 | `appid=web`、`lang=zh` | 否，照抄即可 |
| 时间戳 | `ts=1700000000000` | 是，取当前毫秒 |
| 随机数 | `nonce=8f3a1c` | 是，每次新值 |
| 分页游标 | `cursor=eyJpZCI6MX0` | 是，来自上一页响应 |
| 签名 | `sign=9f2c1a8e7b` | 是，参与字段一变就变 |

判断某个参数是否参与签名，最有效的办法是**逐个删改试探**：把签名参数留空、改成固定值、把时间戳换成昨天，观察返回是否从 `200` 变成 `403` 或 `{"code":-1}`。

```python title="param_probe.py"
import requests

URL = "https://api.example.com/v1/list"
BASE = {"page": 1, "size": 10, "ts": "1700000000000",
        "sign": "a1b2c3d4"}


def probe(**patch):
    params = {**BASE, **patch}
    r = requests.get(URL, params=params, timeout=10)
    return r.status_code, r.text[:60]


print("原样", probe())
print("删签名", probe(sign=""))
print("改签名", probe(sign="0000"))
print("删时间戳", probe(ts=""))
```

结果会告诉你三件事：哪些参数必不可少、哪些只是摆设、哪些改动后错误信息最详细。错误信息越详细，说明校验越靠前，也越容易反推规则。

::: warn 别把「加个头就能过」当成规律
换个 IP、换个 UA 就放行，说明校验的是环境而不是算法；这类「绕过」随时会失效，而且通常伴随明确的反爬声明。真正稳定的路径是拿到可解释的签名规则，或者干脆改用官方接口。
:::

## 分页参数与无限滚动

分页有三种主流形态，识别方式看参数名和响应结构。

- `page` 加 `size`：页码制，最直白，可以直接跳到任意页。
- `offset` 加 `limit`：偏移量制，本质同页码制，只是换算方式不同。
- `cursor` 或 `last_id`：游标制，必须按顺序翻，返回值里带一个「下一页凭证」。

游标制不能凭自己的猜测构造，只能一路跟着响应走；终止条件也不是总页数，而是「返回空数组」或「游标为空」。

```python title="cursor_paging.py"
import requests

URL = "https://api.example.com/v1/feed"
cursor, seen = "", set()
while True:
    r = requests.get(URL, params={"cursor": cursor},
                     timeout=10).json()
    rows = r["data"]
    if not rows:
        break
    for row in rows:
        if row["id"] in seen:  # 防御重复页
            continue
        seen.add(row["id"])
    cursor = r.get("next_cursor") or ""
    if not cursor:
        break
print("去重后条数", len(seen))
```

防御重复页是游标制必须写的一行：接口在边界处偶尔会重复返回最后一页，没有这一行就会死循环。

## Referer 与 Origin 的校验

很多接口会检查请求来自哪个页面。缺 `Referer` 返回 `403`，`Origin` 不匹配直接拒绝，这类校验的成本极低而效果好。

```python title="headers_demo.py"
import requests

headers = {
    "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64)",
    "Referer": "https://example.com/detail/1",
    "Origin": "https://example.com",
}
r = requests.get("https://api.example.com/v1/detail/1",
                 headers=headers, timeout=10)
print(r.status_code, r.text[:60])
```

注意 `Origin` 只在跨域请求和 POST 上才有意义，GET 一般不带；`Referer` 则要与实际打开页面的地址一致，写成首页通常也能过，但写成不存在的路径很快会被拦。

## 加密参数的分析思路

签名或加密参数的规则一定存在于前端代码里。找它的过程有固定套路，按顺序试。

1. **全局搜索参数名**：在 Sources 面板里搜 `sign`、`x-sign`、`_signature`，注意排除打包库里同名的无关变量。
2. **打 XHR 断点**：在 Sources 的 `XHR/fetch Breakpoints` 里加 URL 关键字，请求发出前会停下，此时能看调用栈和当时的变量。
3. **对 `JSON.stringify` 下断点**：请求体是 JSON 时，断在序列化的那一刻，能拿到完整的原始对象。
4. **跟调用栈**：从断点处往上翻，找到「参数从哪来」的那一层，那里就是签名入口。

```text title="call_stack.txt"
sign          app.7f3c.js:2:18422
buildQuery    app.7f3c.js:2:19011
fetchFeed     app.7f3c.js:3:4412
```

栈里最上面那一帧通常只是哈希函数，真正的「拼接规则」在下面一两层。断点命中的瞬间，把入参在 Console 里打印出来，比读代码快得多。

```javascript title="sign_demo.js"
const crypto = require("crypto");

function sign(params, secret) {
  const keys = Object.keys(params).sort();
  const raw = keys.map((k) => `${k}=${params[k]}`).join("&");
  return crypto.createHash("md5").update(raw + secret).digest("hex");
}
console.log(sign({ page: 1, size: 20 }, "s3cr3t"));
```

这是最常见的形态：取所有参数、按字典序排序、拼成 `k=v&k=v`、末尾追加固定密钥、再做一次哈希。识别出这个结构后，用 Python 实现只需十来行。

## JS 调试的基本动作

- `Sources` 里找到目标文件，点 `{}` 格式化压缩代码，断点才下得准。
- 行号处点一下加断点；想临时拦截，直接在代码里插一句 `debugger`。
- `Scope` 面板看当前作用域变量，`Watch` 里加表达式持续观察。
- 断点命中后在 `Console` 里直接调用页面函数，输入参数拿返回值，这就是最快的验证手段。
- 条件断点用于循环里只停一次，避免在几千次迭代里反复点击。

```javascript title="probe_in_console.js"
// 断点命中后，在 Console 里逐项确认
copy(params);            // 拿到完整入参对象
Object.keys(params);     // 哪些键参与计算
params.page = 2;         // 改一个值，看签名是否跟着变
sign(params, secret);    // 直接调用页面函数
```

`copy()` 是 DevTools 提供的控制台函数，把对象写入剪贴板，省掉手动展开层级。

::: danger 合规红线
只在自有系统或已获授权范围内分析前端逻辑。把第三方站点的签名算法完整还原并封装成工具对外分发，属于明确的越界行为；遇到商业风控产品时更应停止，改走官方开放平台。
:::

## 常见混淆形态的识别

前端代码被工具处理过之后，可读性会断崖式下降，但结构特征仍然清晰。

| 形态 | 识别特征 | 阅读方法 |
| --- | --- | --- |
| webpack 打包 | 大量 `__webpack_require__` 调用 | 找模块边界，从入口函数往下走 |
| 字符串数组 | 长数组加索引访问 `_0x3a1f[0]` | 先把数组整个打印出来对照 |
| 控制流平坦化 | 一个 `while` 套 `switch` 分发状态 | 把每个 `case` 还原成顺序语句 |
| 变量名替换 | 全是 `a`、`b`、`_0x4f2` | 靠调用栈与返回值反推含义 |

```javascript title="obfuscated.js"
const _0x3a1f = ["page", "size", "ts"];
function _0x5c2d(a, b) {
  return a[_0x3a1f[0]] + "|" + a[_0x3a1f[1]] + "|" + b;
}
console.log(_0x5c2d({ page: 1, size: 20 }, "s3cr3t"));
```

这类代码不需要重命名所有变量。把字符串数组打印出来，对照索引读两遍，规则自然浮出来；剩下真正需要读的往往只有十几行。

## 什么时候在 Node 里跑 JS

逻辑简单、结构清晰，重写成 Python 更好；逻辑复杂、涉及大量浏览器 API 或第三方库，硬啃不如让 Node 执行原脚本。前提是脚本来自自有系统或已获授权的环境。

```python title="run_node.py"
import json
import subprocess

payload = {"page": 1, "size": 20}
out = subprocess.run(
    ["node", "sign.js", json.dumps(payload)],
    capture_output=True, text=True, timeout=10,
)
if out.returncode != 0:
    raise RuntimeError(out.stderr)
print(out.stdout.strip())
```

`execjs` 或已停更的 `PyExecJS` 曾是这个场景的流行选择，但底层依赖本机的 JS 运行时，报错信息含糊、版本兼容问题多。直接 `subprocess` 调 `node` 更透明：进程隔离，超时可控，出错能看到完整 stderr。

::: note 调 JS 的三条纪律
脚本要写成命令行入口：从 `argv` 读入参数，往 stdout 打结果。绝不要在脚本里 `require` 浏览器专属对象（`window`、`document`、`navigator`），它们在 Node 里不存在，需要自己在脚本里垫一层。每次调用都设 `timeout`，进程卡死时不要拖垮整个任务。
:::

## 重写还是调 JS

两条路都能跑，长期看差别集中在两处：性能与抗变化能力。

| 维度 | 在 Python 重写 | 调用 Node 执行 |
| --- | --- | --- |
| 单次开销 | 微秒级，纯函数 | 毫秒级，含进程启动 |
| 吞吐 | 高，可并发几千次 | 低，进程池也要几十毫秒 |
| 抗变化 | 页面一改就失效 | 脚本一换就跟随 |
| 可维护性 | 需要读懂算法 | 只需约定入参与出参 |
| 部署依赖 | 只有 Python | 需要 Node 与目标脚本 |

经验分界线：签名逻辑在 30 行以内、只涉及哈希与字符串拼接，重写；涉及 `window`、`canvas`、第三方加密库、或每周都在变，走 Node。折中方案是把签名做成独立小服务，Python 侧只发 HTTP，省掉反复启动进程的开销。

## 请求重放的坑

把接口跑通不等于能长期跑通。会话级凭证常带时效，直接复用会得到一批看似成功的错误响应。

```python title="replay_guard.py"
import time

import requests

URL = "https://api.example.com/v1/order"


def fetch(ts: int, token: str) -> dict:
    if time.time() * 1000 - ts > 60_000:
        raise ValueError("时间戳过期，重新取")
    r = requests.get(URL, params={"ts": ts, "token": token},
                     timeout=10)
    if r.status_code in (401, 403):
        raise PermissionError("token 一次性，需重新获取")
    return r.json()
```

常见陷阱有四个：时间戳允许偏差可能只有 30 秒，脚本跑久了全部失效；`token` 是一次性的，重放第二次直接拒绝；参数参与签名的顺序与编码方式必须与前端完全一致，`+` 与 `%20` 的差别都会改变结果；签名通常只覆盖 URL 与表单体，不含请求头，多拼一个字段就会失败。

::: key 排错顺序
先原样重放 curl 命令，能通说明参数没问题；再去掉可疑头部逐个加回，定位必填项；最后才怀疑签名。顺序反了，会在算法上浪费一整天。
:::

## 小结

- 先分清服务端渲染与前端渲染：源码与 Elements 不一致，说明数据是后到的。
- Network 面板用 `Fetch/XHR` 过滤加域名关键字，`Copy as cURL` 是通往可复现请求的最短路径。
- 数据不在 HTML 里时，优先级是找接口、找内嵌 JSON、最后才上浏览器。
- 参数要分五类：固定值、时间戳、随机数、游标、签名，只有后四类需要现算。
- 用逐个删改试探法确认哪些参数参与校验，错误信息越详细，规则越容易反推。
- 游标分页只能跟着响应走，终止条件是空数据或空游标，并且必须防重复页。
- 签名逻辑短就重写成 Python，涉及浏览器 API 就交给 Node，折中是做成独立小服务。
- 重放前先验时间戳与 token 时效，顺序、编码、参与字段任何一处不同都会失败。
