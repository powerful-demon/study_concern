`requests` 是 Python 爬虫使用率最高的库，API 简单到几乎不用学；但真正决定爬虫稳不稳的，是超时、重试、会话复用、流式下载这些「不那么显眼」的参数。这一章把它们讲透。

## 基本用法

```python title="GET 与参数"
import requests

resp = requests.get(
    "https://example.com/api/products",
    params={"page": 1, "size": 20, "q": "耳机"},
    headers={"User-Agent": "Mozilla/5.0"},
    timeout=10,
)

print(resp.status_code)
print(resp.url)                       # 编码后的真实 URL
print(resp.headers["content-type"])
data = resp.json()
```

| 参数 | 作用 |
| --- | --- |
| `params` | 拼到 URL 上的查询参数 |
| `headers` | 请求头字典 |
| `cookies` | Cookie 字典 |
| `timeout` | 超时（秒，或 `(连接, 读取)` 元组） |
| `proxies` | 代理字典 |
| `verify` | 是否校验证书 |
| `allow_redirects` | 是否跟随重定向 |
| `stream` | 是否流式读取响应体 |

::: warn `timeout` 一定要写
不写 `timeout` 时，请求可能无限等待，整个爬虫卡死。这是新手最常见的「程序跑着跑着不动了」的原因。
:::

## POST：表单与 JSON

```python title="三种提交方式"
# 1. 表单（application/x-www-form-urlencoded）
requests.post(url, data={"user": "a", "pass": "b"})

# 2. JSON（application/json）
requests.post(url, json={"ids": [1, 2, 3]})

# 3. multipart（文件上传）
with open("a.png", "rb") as f:
    requests.post(url, files={"file": ("a.png", f, "image/png")})
```

| 写法 | 发出的 Content-Type |
| --- | --- |
| `data=dict` | `application/x-www-form-urlencoded` |
| `data=str` | 你自己指定的头 |
| `json=dict` | `application/json` |
| `files=` | `multipart/form-data` |

::: note `data` 与 `json` 不能混用
同时传 `data` 和 `json` 时，`json` 会被忽略或行为不确定。按接口要求选一个。
:::

## 会话复用

```python title="Session 的三个好处"
import requests

session = requests.Session()
session.headers.update({
    "User-Agent": "Mozilla/5.0",
    "Accept-Language": "zh-CN,zh;q=0.9",
})

for page in range(1, 6):
    resp = session.get(f"https://example.com/list?page={page}", timeout=10)
    print(page, resp.status_code)
```

| 好处 | 说明 |
| --- | --- |
| Cookie 保持 | 登录后所有请求自动带 Cookie |
| 连接复用 | 省掉重复的 TCP + TLS 握手 |
| 统一配置 | 头、代理、超时只设一次 |

::: tip 一个站点一个 Session
不同站点的 Cookie 与头不要混在同一个 Session 里，容易串味。同时抓多个站点时，为每个站点建一个 Session。
:::

## 超时与重试

```python title="timeout 的两种写法"
# 单一超时：连接与读取共用
requests.get(url, timeout=10)

# 分别设置：连接 3 秒，读取 10 秒
requests.get(url, timeout=(3, 10))
```

```python title="用 urllib3 内置重试"
import requests
from requests.adapters import HTTPAdapter
from urllib3.util.retry import Retry

session = requests.Session()
retry = Retry(
    total=3,
    backoff_factor=0.5,
    status_forcelist=[429, 500, 502, 503, 504],
    allowed_methods=["GET", "HEAD"],
)
adapter = HTTPAdapter(max_retries=retry)
session.mount("https://", adapter)
session.mount("http://", adapter)
```

```python title="用 tenacity 做更灵活的重试"
from tenacity import (
    retry, stop_after_attempt, wait_exponential,
    retry_if_exception_type, retry_if_result,
)
import requests


@retry(
    retry=retry_if_exception_type(requests.RequestException),
    stop=stop_after_attempt(3),
    wait=wait_exponential(multiplier=1, min=1, max=10),
    reraise=True,
)
def get_page(url):
    resp = requests.get(url, timeout=10)
    if resp.status_code >= 500:
        raise requests.HTTPError(f"{resp.status_code}")
    return resp
```

| 方案 | 适合 |
| --- | --- |
| `urllib3` 的 `Retry` | 挂在 Session 上，全局生效 |
| `tenacity` | 逻辑复杂、需要自定义判断 |
| 手写 `for` 循环 | 简单场景，最容易看懂 |

::: danger 只对「可重试的错误」重试
网络抖动、超时、`5xx`、`429` 值得重试；`400`、`401`、`403`、`404` 重试没有意义，只会浪费时间和加重对方负担。`POST` 默认不要自动重试，除非接口幂等。
:::

## 代理

```python title="三种代理写法"
# 1. 单请求
requests.get(url, proxies={
    "http": "http://127.0.0.1:7890",
    "https": "http://127.0.0.1:7890",
})

# 2. Session 级
session.proxies.update({"https": "http://user:pass@host:port"})

# 3. SOCKS5（需要装 requests[socks]）
requests.get(url, proxies={
    "http": "socks5://127.0.0.1:1080",
    "https": "socks5://127.0.0.1:1080",
})
```

::: note 只设 `https` 就够了吗
`proxies` 里的 `http` 与 `https` 是按「目标 URL 的协议」区分的，不是按代理本身的协议。抓 HTTPS 站点必须配 `https` 这一项。
:::

## 文件下载

```python title="小文件直接写"
resp = requests.get(url, timeout=30)
with open("a.jpg", "wb") as f:
    f.write(resp.content)
```

```python title="大文件流式下载"
with requests.get(url, stream=True, timeout=60) as resp:
    resp.raise_for_status()
    with open("big.zip", "wb") as f:
        for chunk in resp.iter_content(chunk_size=8192):
            if chunk:
                f.write(chunk)
```

```python title="带进度与断点续传"
import os

def download(url, path):
    headers = {}
    if os.path.exists(path):
        headers["Range"] = f"bytes={os.path.getsize(path)}-"

    with requests.get(url, headers=headers, stream=True,
                      timeout=60) as resp:
        mode = "ab" if resp.status_code == 206 else "wb"
        total = int(resp.headers.get("content-length", 0))
        done = 0
        with open(path, mode) as f:
            for chunk in resp.iter_content(65536):
                f.write(chunk)
                done += len(chunk)
                if total:
                    print(f"\r{done * 100 // total}%", end="")
```

::: warn `resp.content` 会把整个文件读进内存
下载大文件必须用 `stream=True` + `iter_content`。用 `resp.content` 下载 1GB 文件，很可能直接把内存打爆。
:::

## 上传文件

```python title="单文件与多文件"
with open("a.pdf", "rb") as f:
    requests.post(url, files={"file": f})

files = [
    ("files", ("a.txt", open("a.txt", "rb"))),
    ("files", ("b.txt", open("b.txt", "rb"))),
]
requests.post(url, files=files)
```

## 常用响应属性

```python title="响应对象速查"
resp.status_code          # 状态码
resp.ok                   # 200 <= code < 400
resp.headers              # 大小写不敏感的字典
resp.text                 # 解码后的文本
resp.content              # 原始字节
resp.json()               # 解析 JSON
resp.url                  # 最终 URL（含重定向）
resp.history              # 重定向链
resp.cookies              # 响应设置的 Cookie
resp.elapsed              # 耗时
resp.encoding             # 当前推断的编码
```

```python title="判断成功的正确写法"
resp = requests.get(url, timeout=10)

if not resp.ok:
    print("失败", resp.status_code, resp.text[:200])
else:
    data = resp.json()
```

::: tip `raise_for_status()` 比手写判断简洁
`resp.raise_for_status()` 在 4xx/5xx 时抛 `HTTPError`，配合 `try/except` 比逐处判断状态码干净。
:::

## 常见参数组合

| 需求 | 写法 |
| --- | --- |
| 抓 JSON 接口 | `resp.json()` |
| 只要响应头 | `requests.head(url)` |
| 不跟随重定向 | `allow_redirects=False` |
| 自定义超时 | `timeout=(3, 10)` |
| 关闭证书校验 | `verify=False`（慎用） |
| 指定编码 | `resp.encoding = "utf-8"` |
| 加代理 | `proxies={"https": ...}` |
| 流式下载 | `stream=True` + `iter_content` |

## 小结

- `timeout` 必须写，否则请求可能无限挂起。
- `data` 发表单、`json` 发 JSON、`files` 发文件，三者不要混用。
- 连续抓同一站点用 `Session`，Cookie、连接、头都能复用。
- 重试只针对超时、`5xx`、`429`；`4xx` 重试没有意义。
- `urllib3` 的 `Retry` 挂在 Session 上最省事，复杂逻辑用 `tenacity`。
- 代理的 `http`/`https` 键按目标协议区分，抓 HTTPS 要配 `https`。
- 大文件用 `stream=True` + `iter_content`，断点续传用 `Range` 头。
- `raise_for_status()` 配合 `try/except` 比逐处判断状态码更清晰。
