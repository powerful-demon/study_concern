爬虫的绝大部分「玄学问题」都能在 HTTP 层找到解释：为什么带了这个头就能过、为什么 Cookie 一过期就 302、为什么响应体是乱码。这一章把抓取真正依赖的协议细节讲清楚。

## 一次请求的完整结构

```text title="请求报文"
GET /products?page=2 HTTP/1.1
Host: example.com
User-Agent: Mozilla/5.0 (Windows NT 10.0; Win64; x64)
Accept: text/html,application/xhtml+xml
Accept-Encoding: gzip, deflate, br
Accept-Language: zh-CN,zh;q=0.9
Referer: https://example.com/list
Cookie: sessionid=abc123

（GET 请求通常没有请求体）
```

```text title="响应报文"
HTTP/1.1 200 OK
Content-Type: text/html; charset=utf-8
Content-Encoding: gzip
Content-Length: 12345
Set-Cookie: sessionid=xyz789; Path=/; HttpOnly
Cache-Control: no-cache

<!doctype html>
<html>...
```

```python title="用 Python 看这两段"
import requests

resp = requests.get("https://example.com/products", timeout=10)

print(resp.request.method, resp.request.url)
print(dict(resp.request.headers))
print("---")
print(resp.status_code)
print(dict(resp.headers))
print(len(resp.content), "bytes")
```

::: tip 打印 `resp.request` 能看到真实发出去的请求
requests 会把最终请求（含重定向后的地址、实际使用的头）挂在 `resp.request` 上。怀疑「参数没带上」「头没生效」时先看这里。
:::

## 方法语义

| 方法 | 语义 | 幂等 | 爬虫里的用途 |
| --- | --- | --- | --- |
| `GET` | 获取资源 | 是 | 抓列表、详情、接口 |
| `POST` | 提交数据 | 否 | 表单提交、搜索、登录 |
| `PUT` / `PATCH` | 更新资源 | 是 / 否 | 少见，一般不用 |
| `DELETE` | 删除资源 | 是 | 不用 |
| `HEAD` | 只要响应头 | 是 | 探测文件大小、是否存在 |
| `OPTIONS` | 查支持的方法 | 是 | CORS 预检，爬虫少见 |

```python title="GET 与 POST 的典型写法"
# 查询参数拼在 URL 上
requests.get(url, params={"q": "python", "page": 1})

# 表单提交（application/x-www-form-urlencoded）
requests.post(url, data={"username": "a", "password": "b"})

# JSON 提交（application/json）
requests.post(url, json={"ids": [1, 2, 3]})
```

::: warn 爬虫里别用 POST 去「获取」数据
有些站点用 POST 做查询接口，这是它们的自由。但从爬虫角度，POST 通常意味着「会改变状态」，重试时要格外小心——重复提交可能产生重复订单或触发风控。
:::

## 状态码

| 状态码 | 含义 | 爬虫该怎么做 |
| --- | --- | --- |
| `200` | 成功 | 正常解析 |
| `204` | 成功但无内容 | 通常不是数据页 |
| `301` / `302` | 重定向 | requests 默认跟随，注意登录跳转 |
| `304` | 未修改 | 配合缓存，可跳过 |
| `400` | 参数错 | 检查参数与编码 |
| `401` | 未认证 | 补 token / 重新登录 |
| `403` | 被拒绝 | 补头、降速、检查是否被封 |
| `404` | 不存在 | 记下来跳过 |
| `429` | 请求过多 | **必须降速并退避** |
| `500` / `502` / `503` | 服务端问题 | 退避重试 |
| `520`–`527` | CDN 层错误 | 换时间或降速 |

```python title="按状态码分流处理"
import time
import requests

def fetch(session, url, retries=3):
    for i in range(retries):
        resp = session.get(url, timeout=10)

        if resp.status_code == 200:
            return resp

        if resp.status_code in (429, 500, 502, 503):
            wait = 2 ** i
            print(f"{resp.status_code} 退避 {wait}s")
            time.sleep(wait)
            continue

        if resp.status_code in (401, 403):
            print("需要重新登录或被拦")
            return None

        if resp.status_code == 404:
            return None

    return None
```

::: danger 403 不一定是你被封了
403 最常见的三个原因：缺 `User-Agent`、缺 `Referer`、Cookie 失效。先补齐请求头再判断是不是被封——很多人一遇到 403 就上代理，其实是头没带对。
:::

## 请求头：哪些必须带

```python title="一份接近浏览器的请求头"
headers = {
    "User-Agent": (
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
        "AppleWebKit/537.36 (KHTML, like Gecko) "
        "Chrome/122.0.0.0 Safari/537.36"
    ),
    "Accept": "text/html,application/xhtml+xml,*/*;q=0.8",
    "Accept-Language": "zh-CN,zh;q=0.9,en;q=0.8",
    "Accept-Encoding": "gzip, deflate, br",
    "Referer": "https://example.com/",
    "Connection": "keep-alive",
}
```

| 头 | 作用 | 缺了会怎样 |
| --- | --- | --- |
| `User-Agent` | 标识客户端 | 默认 `python-requests/x` 极易被拦 |
| `Accept` | 期望的响应类型 | 可能返回不同格式 |
| `Accept-Language` | 语言偏好 | 返回英文或地区不符的内容 |
| `Accept-Encoding` | 支持的压缩 | 少了浪费带宽，多了可能解不开 |
| `Referer` | 来源页 | 防盗链站点直接 403 |
| `Cookie` | 会话凭证 | 需要登录的页面跳转 |
| `X-Requested-With` | 标记 AJAX | 部分接口要求 |
| `Authorization` | Bearer token | 401 |

::: note `Accept-Encoding: br` 需要额外库
requests 内置支持 gzip 与 deflate，Brotli（`br`）需要装 `brotli` 或 `brotlicffi`。不装却声明支持 `br`，会拿到解不开的二进制。
:::

## Cookie 与 Session

```python title="手动管理 Cookie"
session = requests.Session()
session.cookies.set("sessionid", "abc123", domain="example.com")
resp = session.get(url)
```

```python title="从响应里拿 Cookie"
resp = requests.post(login_url, data=payload)
print(resp.cookies.get_dict())
print(session.cookies.get_dict())
```

```python title="把浏览器里的 Cookie 搬过来"
cookie_str = "a=1; b=2; sessionid=abc123"
cookies = dict(
    item.strip().split("=", 1)
    for item in cookie_str.split(";")
    if "=" in item
)
session.cookies.update(cookies)
```

| 属性 | 含义 |
| --- | --- |
| `Domain` | 生效域名 |
| `Path` | 生效路径 |
| `Expires` / `Max-Age` | 过期时间，会话 Cookie 关浏览器失效 |
| `Secure` | 只走 HTTPS |
| `HttpOnly` | JS 读不到，防 XSS 窃取 |
| `SameSite` | 跨站是否携带 |

::: tip `Session` 自动处理 Cookie 与连接复用
`requests.Session()` 会保持 Cookie、复用 TCP 连接（keep-alive）。连续抓同一站点时，用 Session 比每次 `requests.get` 快很多，也更像真实用户。
:::

## 编码与压缩

```python title="三种拿文本的方式"
# 1. 让 requests 猜（可能猜错）
text = resp.text

# 2. 手动指定
resp.encoding = "utf-8"
text = resp.text

# 3. 完全绕开，自己解码
text = resp.content.decode("utf-8", errors="replace")
```

```python title="处理 gzip / br 的正确姿势"
# requests 会自动解压 gzip / deflate
# 声明了 br 但没装 brotli 时，要么装库，要么别声明
headers = {"Accept-Encoding": "gzip, deflate"}
```

| 编码 | 常见场景 |
| --- | --- |
| `utf-8` | 绝大多数现代站点 |
| `gbk` / `gb2312` | 部分老站点、政府网站 |
| `iso-8859-1` | 服务器没声明时的默认猜测 |

::: warn `content-type` 里的 charset 经常是错的
有些服务器无论实际编码是什么都写 `charset=utf-8`。判断方法是：先按 `utf-8` 解，出现大量替换字符就试 `gbk`，或者用 `chardet` / `charset-normalizer` 探测。
:::

## HTTPS 与证书

```python title="证书相关"
# 正常请求（推荐）
requests.get(url, timeout=10)

# 指定 CA 证书
requests.get(url, verify="/path/to/ca.pem")

# 关闭校验（仅限明确知道原因时）
requests.get(url, verify=False)
```

::: danger `verify=False` 会关掉中间人防护
关掉校验意味着无法确认对方是不是真站点。只有在「内网自签证书且无法配置 CA」这类场景才用，并且要在代码里写清原因。
:::

## HTTP/2 与 HTTP/3

| 版本 | 特点 | 爬虫影响 |
| --- | --- | --- |
| HTTP/1.1 | 文本协议，一问一答 | requests 默认 |
| HTTP/2 | 二进制、多路复用、头部压缩 | 部分站点要求；`httpx` 支持 |
| HTTP/3 | 基于 QUIC/UDP | 少数站点，`aioquic` 等 |

```python title="用 httpx 走 HTTP/2"
import httpx

with httpx.Client(http2=True, timeout=10) as client:
    resp = client.get("https://example.com")
    print(resp.http_version)      # "HTTP/2"
```

::: note HTTP/2 通常是加分项
大部分站点 HTTP/1.1 也能抓。只有当站点明确要求、或者你需要更强的并发复用（多路复用）时，才需要考虑 HTTP/2。
:::

## 小结

- 请求由方法、URL、请求头、可选请求体组成；响应由状态码、响应头、响应体组成。
- `GET` 用于取数据，`POST` 用于提交；重试 POST 要格外小心。
- `429` 必须退避，`403` 先补请求头再怀疑被封。
- `User-Agent`、`Accept`、`Referer` 是最常导致「浏览器能开、脚本拿不到」的三个头。
- `Session` 自动处理 Cookie 与连接复用，连续抓取应优先使用。
- 乱码先看 `content-type` 与 `resp.encoding`，必要时用 `content.decode()` 手动指定。
- `Accept-Encoding` 声明了 `br` 就要装 `brotli`。
- `verify=False` 会关掉证书校验，除非明确知道原因，否则不要用。
