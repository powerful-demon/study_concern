同一个商品详情页，浏览器里标题、价格、库存都清清楚楚；`requests.get()` 拿回来的 HTML 打开一看，标签顺序变了，属性被重排，注释里还夹着一段干扰内容。换成正则硬抠，今天能跑，明天换一批页面就字段串位。问题常常不在网络层，而在解析这一环。

## 正则解析 HTML 的失效点

HTML 不是正则语言。标签可以任意嵌套，属性顺序不固定，同名标签出现在不同上下文里，压缩后的整页往往只有一行。用 `.*?` 跨结构匹配，只要页面多一个 `div`，边界就错位。

```python title="regex_trap.py"
import re

html = """
<div class="card"><h2>A 键盘</h2><p>缺货</p></div>
<div class="card"><h2>B 鼠标</h2><span>89</span></div>
"""

pattern = r"<h2>(.*?)</h2>.*?<span>(.*?)</span>"
for title, price in re.findall(pattern, html, re.S):
    print(title, "->", price)
```

输出是 `A 键盘 -> 89`。第一个卡片根本没有价格，非贪婪的 `.*?` 一路吃到下一个卡片的 `span`，两个字段被拼成一条。这类错误不抛异常，只会安静地把脏数据写进库，等到对账时才发现。正则并非不能用——目标明确、结构稳定的小片段，比如从一段 JS 里抠 `token` 值，它最省事；真正的问题在于拿它解析整棵 DOM 树。

::: warn 别用正则解析整页
整页 HTML 交给 DOM 解析器；正则留给「页面里恰好存在、但不是 HTML 结构」的字符串，例如内嵌脚本里的变量。
:::

## 四种解析器怎么选

BeautifulSoup 自己不做解析，它把活交给后端解析器。选谁，决定了速度、容错能力和生成的树长什么样；差别不只是快慢，还有「残缺标签怎么补」这件事。

| 解析器 | 安装方式 | 速度 | 容错 | 典型场景 |
| --- | --- | --- | --- | --- |
| `html.parser` | 标准库自带 | 慢 | 一般 | 不想装依赖、解析小片段 |
| `lxml` | `pip install lxml` | 快 | 强 | 绝大多数网页，默认首选 |
| `html5lib` | `pip install html5lib` | 最慢 | 最强 | 残缺页面、要贴近浏览器行为 |
| `lxml-xml` | 随 lxml 安装 | 快 | 严格 | 真 XML：RSS、Sitemap |

```python title="parser_compare.py"
from bs4 import BeautifulSoup

frag = "<p>一<p>二<div>三</div>"

for name in ("html.parser", "lxml", "html5lib"):
    soup = BeautifulSoup(frag, name)
    first = soup.find("p")
    print(name, first.parent.name, bool(first.find("p")))
```

`html.parser` 不会自动补 `</p>`，两个段落会嵌套；`lxml` 和 `html5lib` 会按 HTML5 的隐式结束规则把它们拍平。同一份选择器，在前者里 `p p` 能选中，在后者里选不中。换成解析器后选择器突然失灵，多半就是这个原因。

::: tip 默认选 lxml，除非有理由
`pip install lxml beautifulsoup4` 两条依赖就够。只有两种情况换：目标站极度残缺且必须复刻浏览器结构（用 `html5lib`），或者解析的是真 XML（用 `lxml-xml`，否则自闭合标签和命名空间会被拍坏）。
:::

## BeautifulSoup 的基本入口

```python title="bs4_basic.py"
from bs4 import BeautifulSoup

html = """
<ul id="list">
  <li class="item hot" data-id="101">键盘</li>
  <li class="item" data-id="102">鼠标</li>
</ul>
"""

soup = BeautifulSoup(html, "lxml")
first = soup.find("li")
all_li = soup.find_all("li")
hot = soup.select_one("li.hot")
print(first["data-id"], len(all_li), hot.get_text(strip=True))
```

四个方法里选哪个，取决于「要一个还是全部」以及「用标签树还是用选择器描述更短」。

| 方法 | 返回 | 什么时候用 |
| --- | --- | --- |
| `find` | 单个 Tag，找不到为 `None` | 只要第一个匹配 |
| `find_all` | `ResultSet`（list 子类） | 列表、表格行 |
| `select_one` | 单个 Tag，找不到为 `None` | 选择器比嵌套路径更短 |
| `select` | `ResultSet` | 需要属性选择器或伪类 |

`select` 走的是 SoupSieve，支持大部分 CSS3。写选择器比一层层 `find` 好读，也更容易从 DevTools 里复制。

| 写法 | 含义 |
| --- | --- |
| `div.card` | class 含 `card` 的 `div` |
| `#main .item` | id 为 `main` 内部的 `.item` |
| `a[href^="https"]` | `href` 以 `https` 开头的链接 |
| `li:nth-of-type(2)` | 同级里第 2 个 `li` |
| `div > p` | `div` 的直接子元素 `p` |
| `h2 + p` | 紧跟在 `h2` 后面的 `p` |

一个常见误解：`select` 里 `.item` 匹配的是 class 列表中的任意一个，`li.item.hot` 表示同时具备两个 class，不是层级关系。层级必须写空格。

## 按属性、文本、正则、函数查找

`find` 的第一个参数是标签名，后面的关键字参数全部是属性过滤。属性值可以是字符串、正则、列表或函数。

```python title="bs4_filters.py"
import re
from bs4 import BeautifulSoup

html = ('<a href="/p/1">详情</a>'
        '<a href="https://x.com/p/2">外链</a>'
        '<h3>标题</h3>')
soup = BeautifulSoup(html, "lxml")

print(soup.find("a", attrs={"href": re.compile(r"^/p/")}))
print(soup.find("a", href=lambda v: v.startswith("https")))
print(soup.find(string=re.compile("详情")))
print([t.name for t in soup.find_all(["h2", "h3"])])
print(len(soup.find_all("a", limit=1)))
```

四件事值得记住：

- 属性值是正则时，`find` 做的是 `search`，不是全匹配。
- `string=` 匹配的是文本节点本身，返回的是 `NavigableString`，要取父元素得用 `.parent`。
- 传列表给标签名，等价于多个标签的并集，顺序按文档位置排。
- `limit` 在只需要第一条时能省掉整树遍历。

## 取文本：separator 与 strip

`.text` 和 `get_text()` 是同一个东西，但默认行为容易踩坑：所有子孙文本直接拼接，块级元素之间的换行被吃掉，「北京3」这种粘连就是这么来的。

```python title="bs4_text.py"
from bs4 import BeautifulSoup

html = "<p>  第一行 <b>加粗</b>\n 第二行 </p>"
p = BeautifulSoup(html, "lxml").p

print(repr(p.get_text()))
print(repr(p.get_text(strip=True)))
print(repr(p.get_text(separator=" ", strip=True)))
print(repr(p.get_text(separator="\n", strip=True)))
```

`strip=True` 只去掉每段文本的首尾空白，不会插入分隔符。需要保留词与词之间的边界时，显式传 `separator`，再按需 `split()` 或 `" ".join(...)` 归一。表格单元格、价格与单位分离的卡片，几乎都要用到它。

## 父子兄弟遍历

选择器解决不了的定位，靠遍历补。典型场景是「从某个 `td` 往上找到所属行，再取行内另一个格子」。

```python title="bs4_nav.py"
from bs4 import BeautifulSoup

html = """
<table>
  <tr><th>名称</th><th>价格</th></tr>
  <tr><td>键盘</td><td>299</td></tr>
  <tr><td>鼠标</td><td>89</td></tr>
</table>
"""
soup = BeautifulSoup(html, "lxml")
tr = soup.find_all("tr")[1]

print(tr.parent.name)
print([c.name for c in tr.children])
print(tr.find_parent("table").name)
print(repr(tr.next_sibling))
print(tr.find_next_sibling("tr").td.get_text(strip=True))
```

| 成员 | 返回 | 说明 |
| --- | --- | --- |
| `.parent` | 父 Tag | 只上一层 |
| `.parents` | 生成器 | 逐层向上到根 |
| `.children` | 生成器 | 直接子节点，含文本节点 |
| `.contents` | list | 同上，一次性生成 |
| `.next_sibling` | 节点 | 可能是换行或缩进文本 |
| `.find_next_sibling()` | Tag | 跳过文本，按条件找 |

`next_sibling` 是新手最容易翻车的地方：源码里标签之间的换行和缩进都会变成 `NavigableString`，所以它常常返回 `"\n  "` 而不是下一个元素。要元素就用 `find_next_sibling()`，或者先 `strip()` 再判断。

## attrs 与 get 的区别

两者都能拿属性，区别只在「属性不存在时怎么办」。

```python title="bs4_attrs.py"
from bs4 import BeautifulSoup

html = '<a href="/p/1" class="btn" data-id="7">详情</a>'
a = BeautifulSoup(html, "lxml").a

print(a["href"])
print(a.get("href"))
print(a.get("rel", []))
print(a.attrs)
print(a["class"])
print(type(a["class"]).__name__)
```

`a["x"]` 属性不存在时抛 `KeyError`，在批量循环里一个异常就能中断整轮。`a.get("x")` 返回 `None`，可给默认值，批量解析里应该默认用它。

另一个细节：`class`、`rel`、`headers` 这类 HTML 规范里定义为「空格分隔的多个值」的属性，BeautifulSoup 会解析成 list，不是字符串。拿它做字符串比较会失败，得先 `" ".join(a["class"])`。

改属性、替换内容同样直接，把解析出的子树重新序列化，是清洗 HTML 正文（去脚本、去广告位）最省事的做法：

```python title="bs4_modify.py"
from bs4 import BeautifulSoup

soup = BeautifulSoup('<div id="x">旧</div>', "lxml")
soup.div["class"] = ["box"]
soup.div.string = "新内容"
print(soup.div)
```

## 编码：先定位是哪一层错了

乱码只可能出在三个地方：服务器声明的编码不对、`requests` 猜错了、解码时用错了参数。逐个排查比盲目 `encode` 快得多。

```python title="encoding_fix.py"
import requests

resp = requests.get("https://example.com/list", timeout=10)
print(resp.encoding)            # 头里声明的，常是 ISO-8859-1
print(resp.apparent_encoding)   # 从字节内容猜的，通常更准

resp.encoding = resp.apparent_encoding
text = resp.text

raw = resp.content.decode("utf-8", errors="replace")
print(text[:20], len(raw))
```

`requests` 在没有 `charset` 的 `text/html` 上会退回 `ISO-8859-1`，这是 `resp.text` 出乱码的第一大原因。`apparent_encoding` 走 charset-normalizer，对中文页面通常正确，但它要遍历字节、有开销，量大的时候不如直接按站点固定编码。

::: key 三条解码原则
1. 能用 `resp.content` 就别用 `resp.text`，解码时机自己控制。
2. 已知站点编码（比如 GBK 老站）就写死，不要交给猜测。
3. 不确定时用 `errors="replace"`，坏字节变成 `替换符`，比整条记录丢失好排查。
:::

把 `bytes` 直接喂给 BeautifulSoup 也能省一步：它会先读 `<meta charset>` 再决定解码方式，最终用的编码可以从 `soup.original_encoding` 读到。如果这个值和页面实际编码不符，构造时显式传 `from_encoding="gb18030"` 覆盖。

## 顺手用上 lxml 的 XPath

BeautifulSoup 装了 `lxml` 之后，也能调 `soup.select` 之外的 XPath，但更常见的做法是直接用 lxml，少一层包装。

```python title="lxml_xpath.py"
from lxml import etree

html = '<ul><li><a href="/1">一</a></li><li><a href="/2">二</a></li></ul>'
tree = etree.HTML(html)

print(tree.xpath("//a/@href"))
print(tree.xpath("//li[2]/a/text()"))
print(tree.xpath("//li[last()]/a/@href"))
```

三点注意：`etree.HTML()` 对残缺 HTML 的容错很好，但遇到真 XML 要用 `etree.XML()`；`xpath()` 永远返回 list，取单值要么 `[0]` 要么用 `etree.tostring`；空结果是 `[]` 而不是 `None`，判断写法不同。轴、函数与谓词的完整体系放在第 06 章。

## 表格与列表的提取模式

真实页面的表格常带合并单元格、行内嵌套标签、表头在 `thead` 里。稳定写法是先定位行，再按位置取格子，最后按长度校验。

```python title="table_extract.py"
from bs4 import BeautifulSoup

html = """
<table>
 <thead><tr><th>城市</th><th>温度</th></tr></thead>
 <tbody>
  <tr><td>北京</td><td>3</td></tr>
  <tr><td>上海</td><td>11</td></tr>
 </tbody>
</table>
"""
soup = BeautifulSoup(html, "lxml")
rows = []
for tr in soup.select("tbody tr"):
    cells = [td.get_text(strip=True) for td in tr.find_all("td")]
    if len(cells) != 2:
        continue
    rows.append({"city": cells[0], "temp": int(cells[1])})
print(rows)
```

`len(cells)` 校验是整套写法的关键：合并单元格、广告行、空占位行都会让列数变化，与其猜位置，不如直接跳过。列表同理，把每个条目容器当一行，字段当列。

## 找不到元素时返回 None

链式调用 `soup.find("div").find("span").text` 是最常见的崩溃源。任何一环缺失就是 `AttributeError`，而爬虫面对的页面天然会缺字段。

```python title="safe_extract.py"
from bs4 import BeautifulSoup


def text_of(node, default=""):
    if node is None:
        return default
    return node.get_text(strip=True)


soup = BeautifulSoup("<div><span>299</span></div>", "lxml")
price = text_of(soup.select_one(".price"), "0")
title = text_of(soup.select_one(".title"), "未命名")
print(price, title)
```

把这层封装放在解析函数的最底层，上层逻辑就不需要关心 `None`。整条记录级的容错则是 `try/except` 包住单行解析，记日志、计数、继续下一条，而不是让整个任务挂掉。

::: note 抓取前先看规则
批量抓取前先读目标站的 `robots.txt` 与用户协议，确认允许的路径和频率；解析库再强也不改变抓取许可这件事。对公共数据保持低频、错峰、可退避的节奏，是长期能跑下去的前提。
:::

## 性能：先量再换

`BeautifulSoup` 慢在纯 Python 的对象包装，不在解析算法。单页几毫秒到几十毫秒，日抓万级页面完全够用；到百万级、且解析是瓶颈时再考虑换工具。

```python title="speed_note.py"
from selectolax.parser import HTMLParser

tree = HTMLParser("<ul><li class='item'>键盘</li></ul>")
print([n.text() for n in tree.css("li.item")])
```

`selectolax` 基于 Modest/Lexbor，速度通常是 BeautifulSoup 的数倍到十几倍，API 是 CSS 子集；`parsel` 提供与 Scrapy 完全一致的选择器接口，做「先脚本验证、再搬进框架」时最省心。三者都支持 CSS，选一个熟悉即可，不必在同一项目里混用。

## 小结

- HTML 不是正则文法，整页解析交给 DOM 解析器，正则只处理稳定的字符串片段。
- 解析器默认选 `lxml`：快、容错好；残缺页面用 `html5lib`，真 XML 用 `lxml-xml`。
- 换解析器会改变隐式闭合的结果，选择器失灵时先怀疑解析器差异。
- `find` 与 `select_one` 返回 `None`，`find_all` 与 `select` 返回列表，判断方式不同。
- 取文本优先 `get_text(separator=" ", strip=True)`，避免块级文本粘连。
- `next_sibling` 常是空白文本节点，要元素用 `find_next_sibling`。
- 属性访问用 `get()` 加默认值，`class` 这类多值属性返回的是 list。
- 乱码先查 `resp.encoding` 与 `apparent_encoding`，解码用 `errors="replace"` 兜底。
