前 200 条请求一切正常，第 201 条返回的 `code` 变成 `10003`，`data` 为 `null`；再跑几分钟，响应直接变成一张验证码页面的 HTML。代码没改过，频率也没改过，变的只是对方的判断。

这类现象通常被笼统称为「被封」或「被风控」。要处理好它，先得分清三件事：对方在用什么手段识别、此刻是哪种拦截、以及自己有没有资格继续。

## 先看清验证码的类型

验证码不是一种东西，不同形态背后的判断逻辑完全不同。

| 类型 | 页面特征 | 交互方式 | 常见位置 |
| --- | --- | --- | --- |
| 字符图形码 | 4 到 6 位扭曲字符加干扰线 | 输入字符 | 登录、注册 |
| 算术验证码 | `3 + 7 = ?` 这类题面 | 输入结果 | 找回密码 |
| 点选验证码 | 提示语加一张多目标图 | 依次点击 | 登录、发帖 |
| 滑块验证 | 一张图加一个可拖缺口 | 一次拖拽 | 登录、搜索 |
| 旋转验证 | 一张倾斜的图 | 拖拽旋转 | 账号异常页 |
| 无感验证 | 无任何交互，直接放行或拒绝 | 无 | 高频接口 |

类型决定了处置成本。字符码有成熟的识别路径，滑块与点选的成本陡增，无感验证根本不给「解题」的机会——它只给结论。

::: tip 先判断是「验证」还是「拒绝」
把验证码页面的 HTML 存下来，看它是否带独立 URL、是否带 `Set-Cookie` 写标记位。带标记位的通常意味着后续请求会被持续拦截，单纯换个验证码没有意义。
:::

## 风控在观察哪些维度

风控系统由一组信号加一个评分构成，理解信号本身比对付页面更有用。

| 维度 | 站点能观察到什么 | 自查方式 |
| --- | --- | --- |
| IP 频率 | 同一 IP 的请求条数与间隔 | 按 IP 统计每分钟请求数 |
| UA 与指纹一致性 | UA 声称 Chrome，连接特征却不是 | 对比请求头与真实连接 |
| 行为节奏 | 间隔过于均匀，没有鼠标与滚动 | 看日志里间隔的方差 |
| 账号维度 | 同一 Cookie 的并发与活跃时段 | 按会话统计请求量 |
| 设备指纹 | canvas、字体、时区、屏幕尺寸 | 同一机器多次访问的结果 |
| TLS 指纹 | ClientHello 的扩展顺序与套件 | 与真实浏览器抓同一站对比 |

最后一项最容易被忽略。HTTP 层的头部可以随意伪造，但 TLS 握手阶段的参数组合由客户端库决定，`requests`、`curl`、Chrome 三者的握手特征互不相同。站点不需要抓包分析内容，只看握手就能把「非浏览器客户端」筛掉一批。

::: warn 不要试图伪造全部指纹
TLS 指纹、canvas 指纹、字体列表之间存在一致性约束，伪造一处就要伪造全部，任何一处矛盾反而更容易被标记。工作量与现实收益完全不成比例，多数情况下直接走官方接口更快。
:::

## 怎么确认自己被风控了

「没抓到数据」有十几种原因，先把现象分类，再决定动作。

- 状态码从 `200` 变 `403`、`429`，或响应头出现 `Retry-After`、`X-RateLimit-Remaining: 0`。
- 状态码仍是 `200`，但 `code` 从 `0` 变成非零，`data` 为空数组或 `null`。
- 响应从 JSON 变成 HTML，且内容是一张验证码页或「访问过于频繁」提示。
- 条数断崖：前几十页每页 20 条，突然变成 0 条，且翻页仍有响应。
- 验证码出现频率显著上升，同一 IP 每隔十几分钟就触发一次。

```json title="blocked_response.json"
{
  "code": 10003,
  "msg": "请求过于频繁",
  "data": null,
  "retry_after": 60
}
```

把判断写进代码，比事后翻日志靠记忆可靠得多。

```python title="detect_block.py"
import requests


def classify(resp):
    if resp.status_code in (403, 429):
        return "rate_limited"
    if "captcha" in resp.url or "验证" in resp.text:
        return "captcha"
    if not resp.text.strip():
        return "empty"
    try:
        data = resp.json()
    except ValueError:
        return "html"
    return "ok" if data.get("code") == 0 else "api_error"


r = requests.get("https://example.com/api/list", timeout=10)
print(classify(r), r.status_code)
```

连续几页的空结果往往比单次 `403` 更值得警惕：状态码没变，说明对方不想让你察觉，只是不再给数据。

```text title="crawl.log"
12:01:02 page=200 status=200 items=20
12:01:05 page=201 status=200 items=0
12:01:07 page=202 status=200 items=0
12:01:09 page=203 status=403 retry_after=60
```

## 合规边界：先证明你有权抓

::: danger 合规红线
关于验证码识别与风控判断的内容，只适用于自有系统、内部测试环境或已获得书面授权的目标。对第三方站点破解验证码、绕过风控、伪造指纹，属于违反服务条款的行为，情节严重的涉及法律责任。任何情况下都优先使用官方开放接口。
:::

三条底线在任何技术讨论之前：

1. **官方接口优先**：有开放平台就用开放平台，有付费 API 就用付费 API，用钱换时间与合法性。
2. **遵守 robots 与条款**：`Disallow` 的路径不抓，条款明确禁止自动化的服务不抓。
3. **控制频率**：把单个 IP 的请求压到对方能承受的量级，宁慢勿快。

```python title="check_robots.py"
from urllib.robotparser import RobotFileParser

rp = RobotFileParser("https://example.com/robots.txt")
rp.read()
for path in ("/", "/api/", "/search"):
    print(path, rp.can_fetch("MyBot", path))
print("crawl-delay", rp.crawl_delay("MyBot"))
```

`crawl_delay` 返回 `None` 不是「随便抓」的意思，只是对方没在 robots 里写延迟。真实的限速要求通常写在服务条款或接口文档里。

## 遇到验证码时的正当处置顺序

先把顺序摆正，再谈手段。多数人第一步就走错了——看到验证码就去研究识别，而正确顺序是先在源头解决问题。

| 顺序 | 动作 | 触发条件 | 收益 |
| --- | --- | --- | --- |
| 1 | 立即降速，拉长间隔 | 出现任意拦截信号 | 最快的止损，多数站点吃这一套 |
| 2 | 换时段、换策略 | 降速后仍反复出现 | 避开高峰与集中检测窗口 |
| 3 | 申请官方接口或 API | 长期需要该数据 | 一次性解决，最省总成本 |
| 4 | 人工介入处理少量必要请求 | 数据量小但必须有 | 兜底，成本可控 |
| 5 | 停止采集 | 对方明确拒绝 | 唯一无法律风险的选项 |

落地到代码，就是一个会自我调节的节流器：被拦就慢下来，恢复就一点点提速，永远不要瞬间打满。

```python title="adaptive_rate.py"
import random
import time

MAX_QPS, MIN_QPS = 6.0, 0.3


class Pacer:
    def __init__(self, qps: float = 2.0) -> None:
        self.qps = qps

    def wait(self) -> None:
        time.sleep(1 / self.qps + random.uniform(0, 0.2))

    def on_block(self) -> None:
        self.qps = max(MIN_QPS, self.qps * 0.7)

    def on_ok(self) -> None:
        self.qps = min(MAX_QPS, self.qps + 0.2)
```

`wait()` 里那点随机抖动不是玄学：间隔完全均匀本身就是一个强特征，加入 jitter 后节奏更像人工操作。降速按比例乘、提速按固定步长加，是为了「慢得快、快得慢」。

```yaml title="crawl.yaml"
rate:
  qps: 2.0
  min_qps: 0.3
  max_qps: 6.0
  jitter_ms: 200
policy:
  on_captcha: stop
  on_403: slowdown
  on_empty: verify
```

把策略写成配置而不是散落在代码里，出问题时才能快速切换。

如果项目用的是 Scrapy，限速有现成开关，不必自己写节流器：`DOWNLOAD_DELAY` 控制间隔，`RANDOMIZE_DOWNLOAD_DELAY` 在 0.5 到 1.5 倍之间随机，`AUTOTHROTTLE` 会按响应延迟自动调速。

```python title="settings.py"
DOWNLOAD_DELAY = 3.0
RANDOMIZE_DOWNLOAD_DELAY = True
CONCURRENT_REQUESTS_PER_DOMAIN = 2
AUTOTHROTTLE_ENABLED = True
AUTOTHROTTLE_TARGET_CONCURRENCY = 1.0
```

换时段也是有效的低成本手段。多数站点的检测阈值是按时段动态调整的：白天宽松、夜里收紧，或者相反。把任务从「连续跑满 24 小时」改成「每天固定两小时」，往往比任何技巧都有效。

## 图形码识别：仅限自有系统

::: tip 场景限定
下面两段代码只用于自有系统的质量检测、内部测试环境，或已获授权并明确允许自动化的场景。把它指向别人的登录页属于越界。
:::

字符型图形码的识别已经高度工程化。`ddddocr` 内置了针对这类图片的模型，装上就能跑，不需要自己训练。

```bash title="ocr_install.sh"
pip install ddddocr pillow
# pytesseract 还需要系统装 tesseract-ocr
sudo apt install tesseract-ocr
```

```python title="ddddocr_demo.py"
import ddddocr

ocr = ddddocr.DdddOcr(show_ad=False)
with open("code.png", "rb") as f:
    print(ocr.classification(f.read()))
```

识别率取决于图片质量。带干扰线、粘连字符、极低对比度的图，模型也会错。这时要么提高输入质量，要么接受失败重试。

另一条路是传统 OCR 加预处理。它不依赖现成模型，对规整字体效果好，但对扭曲变形无能为力。

```python title="preprocess.py"
import pytesseract
from PIL import Image, ImageFilter

img = Image.open("code.png").convert("L")
img = img.resize((img.width * 2, img.height * 2))
img = img.point(lambda x: 0 if x < 140 else 255, "1")
img = img.filter(ImageFilter.MedianFilter(3))
print(pytesseract.image_to_string(img, config="--psm 7"))
```

四步分别是灰度、放大、二值化、中值去噪。阈值 `140` 不是通用值，要看直方图选；`--psm 7` 表示单行文本，字符码基本都适用。预处理的效果通常比换 OCR 引擎更明显。

需要明确一点：识别一个字符码不等于能突破风控。对方看到的是「这个会话的验证码通过率 100%、平均耗时 0.8 秒」，这组统计本身就异常。

## 滑块为什么不建议自动破解

滑块验证看起来是个几何题：找到缺口位置，拖动到那里。但真正被判定的是过程，不是结果。

- 轨迹形态：真人先快后慢、有小幅回退、有轻微上下抖动；程序往往匀速直线。
- 时间分布：拖动用时、按下到松手的间隔、松手前的停顿，都是有统计分布的。
- 设备事件：真机拖拽带 `touchstart` / `touchmove` / `touchend` 的完整序列，坐标精度也不均匀。
- 结果校验：提交的轨迹数据会与最终位置一起送服务端，事后复核。

更现实的阻力来自对抗升级：一次成功会促使对方加强检测，而轨迹仿真没有终点——越仿真越复杂，投入产出越来越差。加上前面提到的法律与服务条款风险，收益曲线直接为负。

::: warn 承认结论比硬刚更划算
滑块出现在「登录、搜索、高频接口」这些位置，说明对方明确不希望被自动化。此时正确动作是找官方接口、降低需求范围，或者接受无法采集这部分数据。
:::

## 无感验证与风控 SDK 的含义

页面里没有任何验证码，接口却开始返回空数据——这通常意味着对方的判定在客户端持续进行，验证码只是最终展示形式。

识别这类系统有几个信号：页面引入了体积不小、域名陌生的 SDK 脚本；请求里带了由 SDK 生成的短时效 token；同一账号换设备后行为立刻变化；页面在后台持续上报鼠标、滚动、可见性事件。

这层机制的存在本身就是一个明确表态：站点已经划定了边界。此时继续对抗，等于在一个专门为此设计的系统上和一支专业团队比投入。

```python title="official_api.py"
import requests

URL = "https://api.example.com/open/v1/items"
headers = {"Authorization": "Bearer YOUR_TOKEN"}
r = requests.get(URL, params={"page": 1, "per_page": 50},
                 headers=headers, timeout=15)
r.raise_for_status()
print(r.json()["items"][0]["name"])
```

大量站点的公开数据其实有官方通道：开放平台、RSS、数据导出功能、付费 API。这些通道的稳定性、字段完整性、合法性与自己解析页面完全不在一个层级。

## 少量必需数据的人工兜底

确有少量数据必须拿到，又找不到官方通道，剩下的合法选项是人工介入。做法是把卡住的请求攒起来，交给人工处理，而不是让程序去猜。

```python title="human_queue.py"
import json
from pathlib import Path

URL = "https://example.com/detail/1"
Path("pending").mkdir(exist_ok=True)
with open("pending/todo.jsonl", "a", encoding="utf-8") as f:
    row = {"url": URL, "reason": "captcha"}
    f.write(json.dumps(row, ensure_ascii=False) + "\n")
```

人工处理一条的成本是分钟级，所以这条路只在「条数少、价值高」时成立。如果待办队列一天涨几千条，说明需求本身已经超出合理范围。

```python title="monitor.py"
import time
from collections import Counter

STATS = Counter()


def record(kind: str) -> None:
    STATS[kind] += 1
    if sum(STATS.values()) % 50 == 0:
        print(time.strftime("%H:%M"), dict(STATS))
```

把拦截类型打成计数，能在第一时间看出「偶发」与「系统性」的区别。偶发降速即可，系统性拦截就必须停下来改方案。

## 小结

- 先分清验证码类型与拦截级别，字符码、滑块、无感验证的处置成本差着数量级。
- 风控看的是频率、一致性、节奏、账号、设备与 TLS 指纹，伪造单一维度反而暴露。
- 「没数据」要分类：状态码、业务码、响应类型、条数断崖，四种信号含义不同。
- 出现拦截先降速再谈其他，按比例降、按步长升，并加入随机抖动。
- 合规优先级是官方接口、robots 与条款、频率控制，三者任一不满足就停。
- 图形码识别只用于自有系统或已获授权场景，且识别率不等于能过风控。
- 滑块被判的是轨迹与时间分布，仿真没有终点，投入产出为负。
- 无感验证与风控 SDK 是站点的明确表态，此时最优解是换通道或缩小需求。
