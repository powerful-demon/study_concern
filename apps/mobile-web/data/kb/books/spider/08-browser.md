用 `requests` 请求某招聘站的职位列表页，`response.text` 里只有 `<div id="app"></div>` 和一串 `<script src>`；同一个地址在浏览器里打开，职位卡片排得整整齐齐。再换一个报表页，图表走 canvas，源码里连一个数字都搜不到。数据在页面加载之后才由 JS 生成，甚至从未以文本形式进入 DOM，解析库对此无解。

浏览器自动化把一台真实浏览器交给程序驱动：它渲染、执行 JS、接受点击输入，再把渲染完成的 DOM 交回来。

## 先判断是否值得上浏览器

标准只有一条：**不执行 JS 就拿不到目标数据，或者无法推进流程**。

| 页面现象 | 是否需要浏览器 | 原因 |
| --- | --- | --- |
| 源码只有空容器，数据由 XHR 填充 | 通常不需要 | 直接请求那个接口更快 |
| 数据由 canvas 或 WebGL 绘制 | 需要 | DOM 里没有任何文本可解析 |
| 提交前由 JS 算签名，算法在页面里 | 视情况 | 能还原就还原，还原贵再上 |
| 需要点击展开、拖拽、上传、截图 | 需要 | 交互本身就是流程 |
| 首屏即完整静态 HTML | 不需要 | requests 加解析器快一个量级 |

常见误判是把「页面有 JS」等同于「必须用浏览器」。多数 SPA 的数据来自某个返回 JSON 的接口，抓到接口比驱动浏览器快几十倍也稳几十倍。浏览器真正不可替代的只有三类：数据只存在于渲染结果里（canvas、图片化表格）、流程必须经过真实交互（登录、二次确认、验证码）、前端做了不可还原的本地计算。接口与签名的分析属于另一章，这里只处理「已经决定上浏览器」之后的事。

::: warn 浏览器不是万能钥匙
用浏览器抓一页的成本约等于用 requests 抓一百页。先估算目标页数乘单页耗时，超预算就说明方案选错了，回去找接口。
:::

## 安装与两种 API

安装分两步：装 Python 包，再装浏览器二进制。分开是设计，浏览器要独立下载并维护版本。

```bash title="install.sh"
pip install playwright
playwright install chromium
# Linux 缺系统库时补依赖
playwright install --with-deps chromium
```

同步 API 自带上下文管理器，退出时自动收尾。

```python title="first_page.py"
from playwright.sync_api import sync_playwright

with sync_playwright() as p:
    browser = p.chromium.launch(headless=True)
    page = browser.new_page()
    page.goto("https://example.com/", wait_until="load")
    print(page.locator("h1").inner_text())
    browser.close()
```

异步版本换一个入口，概念一一对应。

```python title="async_page.py"
import asyncio
from playwright.async_api import async_playwright


async def main() -> None:
    async with async_playwright() as p:
        browser = await p.chromium.launch()
        page = await browser.new_page()
        await page.goto("https://example.com/")
        print(await page.title())
        await browser.close()


asyncio.run(main())
```

同步 API 内部仍是异步实现，只是把 `await` 藏了起来。所以同一线程里不能既用同步 API 又调 `asyncio.run`，协程里也不要调同步 API，否则直接抛错：脚本式流程用同步，本来就在 `asyncio` 服务里用异步，不要混。

## goto 的等待策略

`wait_until` 决定「什么时候算加载完成」，它只是页面生命周期节点，不代表目标元素已经出现。

- `commit`：收到响应头就返回，几乎用不上。
- `domcontentloaded`：DOM 构建完成，图片子资源未好，SPA 首屏常用。
- `load`：默认值，`load` 事件触发，常规页面够用。
- `networkidle`：连续 500 毫秒无请求，看着最保险，实际最不可靠。

::: danger 不要依赖 networkidle
埋点、轮询、长连接、客服浮窗、A/B 脚本都会持续发请求，页面永远到不了「安静」状态，于是这里变成固定等满 30 秒超时。即便侥幸触发，也只能说明那一刻网络静了，不能说明数据已渲染。
:::

正确做法是 `domcontentloaded` 加显式条件：`wait_for_selector` 等元素挂上 DOM，`wait_for_function` 等一个 JS 条件成立，比如列表条数达到阈值、某个全局状态变成 ready。超时频繁时先确认是选择器写错还是网络慢，不要顺手把 `timeout` 加到 120 秒，那只会让失败来得更晚。

```python title="goto_wait.py"
from playwright.sync_api import sync_playwright

with sync_playwright() as p:
    browser = p.chromium.launch()
    page = browser.new_page()
    page.goto("https://example.com/list",
              wait_until="domcontentloaded", timeout=30_000)
    page.wait_for_selector("table tbody tr", timeout=15_000)
    page.wait_for_function(
        "() => document.querySelectorAll('tbody tr').length >= 10",
        timeout=15_000,
    )
    rows = page.locator("table tbody tr")
    print("行数", rows.count())
    browser.close()
```

## 定位器：先语义，后结构

定位器按「人怎么找元素」排序：角色、标签、占位符、文本，最后才是 CSS 和 XPath。语义定位器不绑定 DOM 结构，前端改一次 class 或包一层 div，它们照样工作。

| 定位方式 | 示例 | 稳定性 | 适用场景 |
| --- | --- | --- | --- |
| `get_by_role` | `role="button", name="登录"` | 最高 | 标准控件 |
| `get_by_label` | `get_by_label("邮箱")` | 高 | 绑定 label 的输入框 |
| `get_by_placeholder` | `placeholder("请输入密码")` | 中高 | 无 label 的表单 |
| `get_by_text` | `get_by_text("下一页")` | 中 | 文案稳定的链接 |
| `locator("css=...")` | `css=.card h3` | 低 | 语义缺失时兜底 |
| `locator("xpath=...")` | `xpath=//tr[2]/td` | 最低 | 必须按位置取元素 |

```python title="locators.py"
from playwright.sync_api import expect, sync_playwright

with sync_playwright() as p:
    browser = p.chromium.launch()
    page = browser.new_page()
    page.goto("https://example.com/login")
    page.get_by_label("用户名").fill("demo")
    page.get_by_placeholder("请输入密码").fill("secret")
    page.get_by_role("button", name="登录").click()
    page.get_by_text("忘记密码", exact=True).click()
    page.locator("css=form#login input[name=email]").fill("a@b.c")
    expect(page.locator(".welcome")).to_have_text("demo")
    browser.close()
```

`exact=True` 值得记住：不加它时 `get_by_text("登录")` 会匹配到「登录后查看更多」。CSS 里 `#id` 和 `[name=]` 比 `div:nth-child` 稳得多，前者表达属性，后者表达这一版 DOM 的偶然顺序。

动作自带可操作性检查：元素没出现就等，被遮挡就等，动画没结束就等，默认 30 秒。`expect` 是另一套机制，把断言轮询到通过或超时；而 `count()`、`inner_text()` 这类直接读取不会等。判断「某一刻的状态」用 `expect`，判断「取一个值」才用普通读取，顺序写反就会拿到空结果。

## 执行 JS 并取回结果

有些数据页面自己的 JS 变量里就有，有些计算在前端做更省事，`page.evaluate` 是这条通道。返回值必须能序列化成 JSON：基本类型、数组、普通对象可以，DOM 节点、函数、`Date` 对象不行。参数作为第二个位置参数传入，不要在 JS 字符串里拼 JSON，拼接会引入转义问题。

```python title="evaluate_demo.py"
from playwright.sync_api import sync_playwright

JS = """() => Array.from(document.querySelectorAll('.item'))
     .map(el => el.querySelector('h3').innerText)"""

with sync_playwright() as p:
    browser = p.chromium.launch()
    page = browser.new_page()
    page.goto("https://example.com/products")
    rows = page.evaluate(JS)
    print(len(rows), rows[:2])
    browser.close()
```

## iframe、弹窗、下载、上传

iframe 最容易卡住：主页面里 `locator(".card")` 永远找不到元素，因为元素在另一棵文档树里。`frame_locator` 把外层定位和内层定位串起来，跨文档的等待与重试依然有效。原生 `alert` 与 `confirm` 不是 DOM 元素，点不到，必须用事件处理器接管；默认行为是不处理，页面会一直挂着，这也是脚本莫名卡死的常见原因。

```python title="frame_dialog.py"
from playwright.sync_api import sync_playwright

with sync_playwright() as p:
    browser = p.chromium.launch()
    page = browser.new_page()
    page.on("dialog", lambda d: d.accept())
    page.goto("https://example.com/editor")
    frame = page.frame_locator("#editor-frame")
    frame.get_by_role("textbox").fill("hello")
    page.get_by_role("button", name="删除").click()
    browser.close()
```

下载与上传要提前监听而不是事后索取：下载由浏览器发起，脚本只能先挂好监听器再触发，时序颠倒就会丢事件。

```python title="download_upload.py"
from playwright.sync_api import sync_playwright

with sync_playwright() as p:
    browser = p.chromium.launch()
    page = browser.new_page()
    page.goto("https://example.com/reports")
    page.set_input_files("input[type=file]", "report.csv")
    with page.expect_download() as info:
        page.get_by_role("button", name="导出").click()
    info.value.save_as("report.zip")
    browser.close()
```

## context、多页面与 Cookie 注入

`browser` 是进程，`context` 是隔离会话（独立 Cookie、缓存、localStorage），`page` 是标签页。一个 `browser` 可开多个 `context`，一个 `context` 可开多个 `page`，同 `context` 的页面共享登录态。

```python title="context_cookies.py"
from playwright.sync_api import sync_playwright

with sync_playwright() as p:
    browser = p.chromium.launch()
    context = browser.new_context(locale="zh-CN")
    context.add_cookies([{
        "name": "sessionid",
        "value": "abc123",
        "domain": ".example.com",
    }])
    page = context.new_page()
    page.goto("https://example.com/me")
    context.new_page().goto("https://example.com/orders")
    context.storage_state(path="state.json")
    browser.close()
```

`storage_state` 把 Cookie 与 localStorage 一并存盘，下次 `new_context(storage_state="state.json")` 就能复用登录态，省掉反复登录的时间与风险。注入 Cookie 时 `domain` 要以点开头才能匹配子域。

## 请求拦截与截图

页面真正需要的往往只有主文档和那个数据接口，图片、字体、视频、统计脚本占了绝大部分流量与时间。

```python title="route_block.py"
from playwright.sync_api import sync_playwright

NOISE = {"image", "font", "media"}
MOCK = '{"code": 0, "rows": []}'

with sync_playwright() as p:
    browser = p.chromium.launch()
    context = browser.new_context()

    def handle(route):
        if route.request.resource_type in NOISE:
            route.abort()
        elif "/api/check" in route.request.url:
            route.fulfill(status=200, body=MOCK)
        else:
            route.continue_()

    context.route("**/*", handle)
    context.new_page().goto("https://example.com/")
    browser.close()
```

`document`、`script`、`xhr`、`fetch` 必须放行，`image`、`font`、`media` 基本可全掐。`fulfill` 还能做离线测试：返回固定 JSON，前端逻辑在没有后端的环境里也能跑通。

截图用于留证和排查「选到了但没显示」：`page.screenshot(full_page=True)` 存整页，`locator.screenshot()` 存单个元素，`page.pdf()` 只在无头 Chromium 下可用。整页截图随页面高度线性变长，几千像素的瀑布流容易超浏览器单图上限，遇到时先滚动分屏再逐段截。

## headless 与合规边界

`headless=True` 没有窗口，启动快、内存低，是服务器上的默认选择；`headless=False` 有真实窗口，便于调试，也让某些依赖可见性的页面正常工作。新版 Chromium 的 `--headless=new` 与有头模式渲染路径已基本一致，早年「无头必被识别」的结论不再成立。

需要守住的原则只有三条，都与技术对抗无关：行为更像真人，有停顿、有滚动、有合理停留；规模匹配权限，并发与频率控制在站点能承受、你也获得许可的范围内；身份保持一致，UA、时区、语言、视口在同一会话内不要自相矛盾。

::: danger 合规红线
只在自有系统或已获授权的目标上做自动化。绕过检测、伪造指纹、模拟人类轨迹会直接触碰服务条款乃至法律，收益与风险完全不成比例。遇到明确的反爬声明，正确动作是停下并改走官方接口。
:::

## Selenium 的对应写法

Selenium 更老、生态更广，基于浏览器厂商的原生驱动协议。同样的任务代码更长，但大量企业环境与既有脚本仍在使用。

```python title="selenium_basic.py"
from selenium import webdriver
from selenium.webdriver.common.by import By
from selenium.webdriver.support import expected_conditions as EC
from selenium.webdriver.support.ui import WebDriverWait

options = webdriver.ChromeOptions()
options.add_argument("--headless=new")

driver = webdriver.Chrome(options=options)
wait = WebDriverWait(driver, timeout=15)
try:
    driver.get("https://example.com/list")
    wait.until(EC.presence_of_element_located(
        (By.CSS_SELECTOR, ".card")))
    print(len(driver.find_elements(By.CSS_SELECTOR, ".card")))
finally:
    driver.quit()
```

Selenium 4.6 之后自带 Selenium Manager，按浏览器版本自动下载匹配驱动，`webdriver-manager` 只在离线或内网环境才需要。最大差异在等待模型：`find_element` 立即返回或立即抛异常，等待必须显式套 `WebDriverWait`；Playwright 的动作默认带重试，漏掉一处等待就是一处随机失败。

| 对比项 | Playwright | Selenium |
| --- | --- | --- |
| 等待模型 | 动作自动等待 | 需显式 `WebDriverWait` |
| 选择器 | 语义定位器加 CSS、XPath | CSS、XPath、id、name |
| 多标签与 iframe | `context` 内多 `page` | 切窗口句柄与 `switch_to` |
| 网络拦截 | 原生 `page.route` | 需 CDP 或代理 |
| 驱动管理 | 自带二进制 | Selenium Manager 匹配 |

## 性能成本与资源控制

浏览器是重型依赖，量级要和 requests 明确区分，否则容量规划会全盘错位。压成本按收益排序：复用 `browser` 而不是每任务重启；一个 `context` 承担同类任务；拦掉图片字体；控制并发。

| 方案 | 单实例内存 | 启动耗时 | 单机并发 | 适用场景 |
| --- | --- | --- | --- | --- |
| requests | 约 30 MB | 毫秒级 | 数百 | 接口可直接访问 |
| Playwright 无头 | 150 至 300 MB | 1 至 3 秒 | 4 至 8 | 数据靠 JS 渲染 |
| Playwright 有头 | 300 MB 以上 | 2 至 5 秒 | 1 至 2 | 调试、需窗口的页面 |
| Selenium 无头 | 200 MB 以上 | 2 至 5 秒 | 3 至 6 | 既有脚本与特定浏览器 |

```python title="launch_args.py"
from playwright.sync_api import sync_playwright

ARGS = [
    "--blink-settings=imagesEnabled=false",
    "--disable-dev-shm-usage",
    "--no-first-run",
]

with sync_playwright() as p:
    browser = p.chromium.launch(headless=True, args=ARGS)
    page = browser.new_page()
    page.goto("https://example.com/", wait_until="load")
    page.close()
    browser.close()
```

`--blink-settings=imagesEnabled=false` 就是关图开关，老版本写作 `--disable-images`，两者择一。`--disable-dev-shm-usage` 在容器里几乎是必选项：默认 `/dev/shm` 只有 64 MB，Chromium 渲染大页面就会崩，报错还极难看懂。每处理完一个页面就 `page.close()`，否则标签页只增不减，内存曲线一路向上。

::: tip 一批任务的标准骨架
一个 `browser` 全程复用；每 5 到 10 个页面换一个 `context`；页面用完立即 `close`；收尾放在 `try/finally`。按这个骨架写，跑一夜的脚本也能维持平稳的内存占用。
:::

## 小结

- 只有「不执行 JS 就拿不到数据」才需要浏览器，能直接打接口就不要启动浏览器。
- 安装是两步，服务器上还要 `--with-deps` 补系统库，否则一启动就缺库报错。
- `wait_until` 用 `domcontentloaded` 加显式条件，`networkidle` 在有轮询和埋点的页面上必然超时。
- 定位器优先级是 role、label、placeholder、text、css、xpath，语义越强越抗改版。
- 动作自带自动等待，断言用 `expect`，`count()` 这类读取不会等，顺序写反就拿到空结果。
- iframe 用 `frame_locator` 串起来，弹窗要挂 `dialog` 处理器，下载先 `expect_download` 再点击。
- 一个 `browser` 复用到底，`context` 隔离会话，`storage_state` 复用登录态，`page` 用完即关。
- 成本差一到两个量级，先估单页耗时再定方案，压成本优先复用浏览器与拦截资源。
