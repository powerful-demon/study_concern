写爬虫最常见的浪费不是「不会写代码」，而是「在错误的环境里调试」。依赖装混了、编码猜错了、请求头和浏览器不一致，每一个都能耗掉半天。这一章把环境和调试手段一次配好。

## 虚拟环境与依赖

```bash title="每个爬虫项目一个环境"
mkdir my-spider && cd my-spider
python -m venv .venv
.venv\Scripts\activate        # Windows
source .venv/bin/activate     # macOS / Linux

pip install requests lxml beautifulsoup4
pip freeze > requirements.txt
```

```text title="常用库分组"
基础     requests  httpx  lxml  beautifulsoup4  selectolax
动态     playwright  selenium
框架     scrapy  scrapy-redis
存储     pymysql  pymongo  sqlalchemy  redis
工具     tenacity  python-dotenv  loguru  pydantic
```

| 场景 | 需要装什么 |
| --- | --- |
| 静态页 + 接口 | `requests` + `lxml` |
| 需要执行 JS | `playwright` + `playwright install chromium` |
| 中大型项目 | `scrapy` |
| 异步高并发 | `httpx` 或 `aiohttp` |
| 数据库 | 按目标库选驱动 |

::: warn 别把依赖装进全局环境
系统 Python 的 `site-packages` 一旦被污染，很难还原。项目一律用虚拟环境；用 `uv` 的话 `uv add` 会自动管理。
:::

## DevTools：爬虫的第一工具

打开浏览器按 F12，Network 面板就是答案所在。

| 面板 | 爬虫里用来干什么 |
| --- | --- |
| Network | 找真实接口、看请求头、看响应、复制 cURL |
| Elements | 确认选择器能不能命中、看 DOM 结构 |
| Console | 试选择器（`document.querySelectorAll`）、跑 JS |
| Sources | 断点跟加密参数、看压缩代码 |
| Application | 看 Cookie、localStorage、sessionStorage |

```javascript title="在 Console 里验证选择器"
// 先确认选择器能选中，再写进 Python
document.querySelectorAll("li.product").length;

// 取第一条的文本，确认取到的是想要的字段
document.querySelector("li.product .title").textContent;

// 看页面上有没有内嵌的初始化数据
Object.keys(window).filter((k) => k.startsWith("__"));
```

::: tip 选择器先在浏览器里验，再写进代码
`document.querySelectorAll("...")` 与 BeautifulSoup 的 `select("...")` 语法基本一致。在 Console 里返回 0 个元素，说明选择器本身就错了，不用去 Python 里排查。
:::

## 复制为 cURL

Network 面板里右键某个请求 → Copy → Copy as cURL，能拿到完整的请求（URL、方法、头、Cookie、body）。

```bash title="cURL 转成 Python"
# 方式一：用在线工具或编辑器插件转换
# 方式二：手动照着抄——更可靠，也更理解每一行
```

```python title="照着 cURL 抄成 requests"
import requests

headers = {
    "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64)",
    "Accept": "application/json, text/plain, */*",
    "Referer": "https://example.com/list",
    "X-Requested-With": "XMLHttpRequest",
}
cookies = {"sessionid": "abc123"}

resp = requests.get(
    "https://example.com/api/list",
    params={"page": 1, "size": 20},
    headers=headers,
    cookies=cookies,
    timeout=10,
)
print(resp.status_code, resp.headers.get("content-type"))
print(resp.text[:300])
```

::: note 抄请求头要抄全
少了 `Referer` 被拒、少了 `Accept` 返回不同格式、少了 `X-Requested-With` 拿不到 JSON——这类问题都是「浏览器能拿到、脚本拿不到」的典型原因。先用完整头跑通，再逐个删减找出真正必需的那几个。
:::

## 日志：别用 print

```python title="logging 基础配置"
import logging

logging.basicConfig(
    level=logging.INFO,
    format="%(asctime)s %(levelname)s %(message)s",
    datefmt="%H:%M:%S",
)
log = logging.getLogger("spider")

log.info("start %s", "https://example.com")
log.warning("retry %d/%d", 2, 3)
```

```python title="带请求上下文的结构化日志"
import logging
import time

log = logging.getLogger("spider")


def fetch(session, url):
    start = time.perf_counter()
    resp = session.get(url, timeout=10)
    cost = (time.perf_counter() - start) * 1000
    log.info(
        "GET %s -> %s %.0fms %dB",
        url,
        resp.status_code,
        cost,
        len(resp.content),
    )
    return resp
```

| 级别 | 用途 |
| --- | --- |
| `DEBUG` | 完整 URL、请求头、响应片段 |
| `INFO` | 每页进度、条数、耗时 |
| `WARNING` | 重试、空结果、字段缺失 |
| `ERROR` | 请求失败、入库失败 |

## 断点与交互式调试

```bash title="三种调试手段"
# 1. 内置断点（Python 3.7+）
python -m pdb spider.py

# 2. 代码里打断点
#    breakpoint()

# 3. IPython 增强（更友好）
pip install ipdb
#    import ipdb; ipdb.set_trace()
```

```python title="在断点处检查响应"
resp = session.get(url)
breakpoint()
# 进去之后可以：
#   resp.status_code
#   resp.headers
#   resp.text[:500]
#   resp.encoding
```

::: tip 保存失败的响应，比反复重跑有用
抓取失败时把 `resp.text` 存成文件（`debug_500.html`），离线慢慢分析。反复请求同一页既慢又可能加重对方负担。
:::

## 编码问题排查

乱码是爬虫最高频的问题之一，原因通常只有三种。

```python title="按顺序排查"
import requests

resp = requests.get(url)

# 1. 看服务器声明的编码
print(resp.encoding)                  # 可能来自响应头
print(resp.apparent_encoding)         # chardet 猜测

# 2. 看响应头里到底写了什么
print(resp.headers.get("content-type"))

# 3. 手动指定后解码
resp.encoding = "utf-8"
text = resp.text

# 或者完全绕开 requests 的猜测
text = resp.content.decode("utf-8", errors="replace")
```

| 现象 | 原因 | 修法 |
| --- | --- | --- |
| 中文变 `锟斤拷` | 用 GBK 解了 UTF-8 | 改 `resp.encoding` |
| 中文变 `â€œ` | UTF-8 被当 latin-1 | `resp.content.decode("utf-8")` |
| 部分字符是问号 | `errors="replace"` 掩盖了问题 | 先确认真实编码 |
| 写进 CSV 用 Excel 打开乱码 | 缺 BOM | 用 `utf-8-sig` |

::: danger 不要用 `errors="ignore"` 掩盖问题
`errors="ignore"` 会静默丢掉无法解码的字节，数据看起来正常但字段可能已经残缺。宁可先报错，定位到真实编码。
:::

## 常见报错对照

| 报错 | 原因 | 修法 |
| --- | --- | --- |
| `SSLError` | 证书问题 | 更新 certifi，不要随便关校验 |
| `ProxyError` | 代理不可用 | 换代理或直连 |
| `ConnectionResetError` | 被对方断开 | 降速、换 UA、加延时 |
| `Timeout` | 网络或对方慢 | 加 `timeout` 并重试 |
| `403 Forbidden` | 头不全或被拦 | 补 `Referer`、`User-Agent` |
| `JSONDecodeError` | 返回的不是 JSON | 打印 `resp.text` 看真实内容 |
| `UnicodeDecodeError` | 编码判断错 | 见上一节 |

::: warn `verify=False` 不是万能解
关掉证书校验会让请求暴露在中间人攻击下，也可能掩盖真正的证书配置问题。只有明确知道对方证书有问题、且在内网环境时才考虑。
:::

## 小结

- 每个爬虫项目一个虚拟环境，依赖写进 `requirements.txt`。
- DevTools 的 Network 面板是找接口、看请求头的第一工具。
- 选择器先在 Console 里验证，能选中再写进 Python。
- 从 cURL 抄请求时先抄全，再逐个删减找出必需的头。
- 用 `logging` 而不是 `print`，记录 URL、状态码、耗时、字节数。
- 抓取失败时把响应存成文件，比反复重跑更省时间。
- 乱码先查 `resp.encoding` 与 `content-type`，必要时用 `content.decode()` 手动指定。
- `errors="ignore"` 和 `verify=False` 都会掩盖真实问题，尽量不用。
