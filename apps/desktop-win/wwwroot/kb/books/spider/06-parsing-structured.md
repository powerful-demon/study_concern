榜单页的排名、价格、评分在浏览器里一目了然，`soup.find_all("li")` 却只抓到一片空白。打开源码才发现：列表项是脚本渲染出来的，真实数据全在一段 `<script>` 里；价格字段倒是出现了，只不过写成「券后 ¥1,299.00 起」这样的拼接字符串；还有几个字段藏在 `window.__INITIAL_STATE__` 里。

DOM 选择器只能拿到「页面上有的结构」，拿不到「脚本里的数据」。要覆盖完整，得同时掌握三件工具：XPath 定位、正则抽取、JSON 解析。

## XPath 的三层：路径、谓词、轴

XPath 把文档当树，表达式从某个节点出发，沿着路径走，途中用谓词筛，必要时换轴拐弯。三层各管一件事，混着用就容易写出一长串自己都读不懂的表达式。

| 表达式 | 取到什么 |
| --- | --- |
| `//div` | 文档任意位置的 `div` |
| `/html/body/div` | 从根逐级，必须完全匹配 |
| `//div[@id="main"]` | `id` 为 `main` 的 `div` |
| `//a/@href` | 所有 `a` 的 `href` 属性值 |
| `//h2/text()` | `h2` 的直接文本节点 |
| `//li[2]` | 每个父节点下第 2 个 `li` |

`//` 是「后代任意层」，`/` 是「直接子级」。写 `//div/h2` 要求 `h2` 是 `div` 的直接子元素，中间隔一层就选不中；写成 `//div//h2` 才跨层。这个差别在嵌套结构里特别容易写错。

```python title="xpath_basic.py"
from lxml import etree

html = """
<div id="main">
  <h2>榜单</h2>
  <ul><li><a href="/1">一</a></li><li><a href="/2">二</a></li></ul>
</div>
"""
tree = etree.HTML(html)
print(tree.xpath("//div[@id='main']/h2/text()"))
print(tree.xpath("//a/@href"))
print(tree.xpath("//li[1]/a/text()"))
print(tree.xpath("(//li)[2]/a/text()"))
```

前三条按直觉工作，第四条才是关键：`//li[1]` 在每个 `ul` 里各取一个，`(//li)[1]` 才是全文第一个。

::: warn `//div[1]` 不是「第一个 div」
位置谓词作用在「每个父节点的子集」上。`//div[1]` 返回的是每个父节点下的第一个 `div`，可能是几十个。要全文第一个，写成 `(//div)[1]`。
:::

## 位置谓词与倒序

`[n]` 从 1 开始计数，`last()` 指当前节点集的最后一个，`position()` 在谓词里参与运算。

```python title="xpath_predicate.py"
from lxml import etree

html = "<ul>" + "".join(
    f"<li>{i}</li>" for i in range(1, 6)) + "</ul>"
tree = etree.HTML(html)

print(tree.xpath("//li[last()]/text()"))
print(tree.xpath("//li[last()-1]/text()"))
print(tree.xpath("//li[position()<=2]/text()"))
print(tree.xpath("//li[position() mod 2 = 1]/text()"))
print(tree.xpath("//li[3]/following-sibling::li/text()"))
```

「倒数第二」必须写 `[last()-1]`，不能写 `[-2]`。取第 3 条之后的所有兄弟，用 `following-sibling` 轴一次到位，比先取列表再切片更稳——切片依赖的顺序假设，页面一改就失效。

## 轴：往上、往旁边

表格里最典型的定位是「已知某个格子的内容，取同一行另一个格子」。这时选择器从上往下写不出来，得从已知节点往旁边或往上走。

```python title="xpath_axis.py"
from lxml import etree

html = """
<table>
  <tr><th>名称</th><th>价格</th></tr>
  <tr><td>键盘</td><td>299</td></tr>
</table>
"""
tree = etree.HTML(html)
price = tree.xpath("//td[text()='299']")[0]

print(price.xpath("preceding-sibling::td/text()"))
print(price.xpath("parent::tr/td[1]/text()"))
print([e.tag for e in price.xpath("ancestor::table")])
print(price.xpath("../td[1]/text()"))
```

`..` 是 `parent::node()` 的简写，只能上一步；`ancestor` 能一次跨多层。在元素上调 `.xpath()` 时，路径是相对于该元素的，但 `//` 仍然从文档根开始——要写相对路径必须用 `.//`，这个点很多人会漏。

## 字符串函数

`contains`、`starts-with`、`normalize-space` 三个函数覆盖了大部分模糊匹配需求，比在 Python 里先取全部再过滤省内存。

```python title="xpath_func.py"
from lxml import etree

html = """
<ul>
  <li class="item hot"><a href="/p/1"> 机械 键盘 </a></li>
  <li class="item"><a href="https://x.com/p/2">鼠标</a></li>
</ul>
"""
tree = etree.HTML(html)

print(tree.xpath("//li[contains(@class, 'hot')]/a/@href"))
print(tree.xpath("//a[starts-with(@href, '/p/')]/text()"))
print(tree.xpath("//a[normalize-space(text())='机械 键盘']/@href"))
print(tree.xpath("//li[@class='item']/a/text()"))
```

最后一条是 `@class` 的经典陷阱：属性等值比较是**整串**比较，`class="item hot"` 不等于 `"item"`，只能匹配到第二个 `li`。多 class 一律用 `contains(concat(' ', @class, ' '), ' item ')` 这种带空格补齐的写法，避免 `item` 误匹配 `item-hot`。
`normalize-space()` 则压掉首尾空白并把连续空白折成一个空格，正好治「文本里夹换行和缩进」的页面。

## 合并结果与顺序

多个不相关的节点集可以用 `|` 合并，结果按文档顺序排列，不是按表达式书写顺序。

```python title="xpath_merge.py"
from lxml import etree

html = "<div><h2>标题</h2><p>正文</p><span>脚注</span></div>"
tree = etree.HTML(html)

print(tree.xpath("//h2/text() | //p/text()"))
print(tree.xpath("//h2/text() | //span/text()"))
print(tree.xpath("//*[self::h2 or self::p]/text()"))
```

「按文档顺序」这件事在合并 `@href` 与 `text()` 时会造成麻烦：一个返回属性节点，一个返回文本节点，顺序靠的是它们在树里的位置。字段需要一一对应时不要合并，改成在同一个谓词里遍历元素，再分别取属性和文本。

## 三个环境的差异

同一套 XPath 语法，放进 lxml、parsel、Scrapy 三处的返回类型和取值方法都不同，跨环境复制代码时最容易在这里翻车。

| 环境 | 返回类型 | 取第一个 | 取全部 |
| --- | --- | --- | --- |
| `lxml` | `list` | `[0]` | 直接遍历 |
| `parsel` | `SelectorList` | `.get()` | `.getall()` |
| Scrapy `Response` | `SelectorList` | `.get()` | `.getall()` |

```python title="parsel_demo.py"
from parsel import Selector

sel = Selector(text='<a href="/1">一</a><a href="/2">二</a>')
print(sel.xpath("//a/@href").get())
print(sel.xpath("//a/@href").getall())
print(sel.css("a::attr(href)").getall())
print(sel.xpath("//a")[0].xpath(".//text()").get())
```

`.get()` 在无匹配时返回 `None`，`.getall()` 返回 `[]`，两者都不会抛异常，这一点比 lxml 的 `[0]` 安全——后者在空列表上直接 `IndexError`。Scrapy 里从 `response` 派生子选择器时，相对路径必须以 `.` 开头，`response.xpath("//a")` 与 `response.xpath(".//a")` 在嵌套结构里结果完全不同。

## 正则：最常用的五个动作

正则不必学全，`findall`、`search`、`sub`、`match`、`split` 五个动作能覆盖九成场景。

```python title="re_basics.py"
import re

html = '<a href="/p/1">详情</a> <a href="/p/22">详情</a>'

print(re.findall(r'href="([^"]+)"', html))
print(re.search(r"/p/(\d+)", html).group(1))
print(re.sub(r"\s+", " ", "a  b\tc").strip())
print(bool(re.match(r"^/p/\d+$", "/p/9")))
print(re.split(r"[,;，；]", "甲,乙；丙"))
```

写 `[^"]+` 而不是 `.+?`：前者遇到引号立刻停，不会回溯；后者在有大量引号的页面里可能触发灾难性回溯，几千字符就能卡住几秒。能用「排除某字符」表达的地方，就别用「任意字符加非贪婪」。

`findall` 的行为随分组数量变化，这点必须记牢：没有分组时返回完整匹配的列表，一个分组时返回该分组内容的列表，多个分组时返回元组列表。因此「想要整个匹配结果，就不要在模式里随便加括号」。

## 命名分组、贪婪与 flag

```python title="re_groups.py"
import re

text = "价格 299.00 元，库存 12 件"
pat = re.compile(r"价格\s*(?P<price>\d+\.\d+)\s*元")
m = pat.search(text)
print(m.groupdict())
print(m.group("price"))

html = "<b>加粗</b><i>斜体</i>"
print(re.findall(r"<(\w+)>(.*?)</\1>", html))
print(re.findall(r"<(\w+)>(.*)</\1>", html))

s = "第一行\n第二行"
print(re.findall(r"^第.", s))
print(re.findall(r"^第.", s, re.M))
print(re.findall(r"<p>(.*?)</p>", "<p>a\nb</p>"))
print(re.findall(r"<p>(.*?)</p>", "<p>a\nb</p>", re.S))
print(re.findall(r"[\u4e00-\u9fff]{2,}", "价格 299 元 库存 12 件"))
print(re.escape("1+1=2"))
```

`(?P<name>...)` 让分组自带语义，`groupdict()` 直接拿到字典，比记 `group(3)` 可靠得多。`\1` 是反向引用，保证开闭标签同名，这是用正则处理「简单且自洽」的标签对时唯一站得住脚的写法。两个 `findall` 的差别就是贪婪与非贪婪：`.*` 一路吃到最后一个 `</b>`，把中间的 `<i>` 也吞了；`.*?` 在第一个 `</b>` 处收手。

`re.M` 让 `^` 和 `$` 匹配每行首尾，`re.S` 让 `.` 匹配换行。两个 flag 经常被搞混：前者管锚点，后者管点号。默认情况下 `.` 不匹配换行，所以跨行的 `<p>...</p>` 用不带 flag 的 `.*?` 只会得到空结果。中文字符范围写成 `[\u4e00-\u9fff]` 就够了；`\p{Han}` 更严谨，但 Python 的 `re` 不支持 Unicode 属性转义，要用得换 `regex` 库。需要把外部字符串拼进模式时，一律走 `re.escape`。

::: key 正则的两条纪律
1. 能用 `[^x]+` 就别用 `.+?`，回溯是性能杀手。
2. 匹配结果必须校验：`search` 可能返回 `None`，直接 `.group(1)` 就是 `AttributeError`。
:::

## 页面内嵌 JSON 的三种取法

现代页面的数据大多不在 DOM 里，而在脚本里。先找结构化标记，再找全局变量，最后才退回正则。`application/ld+json` 是最规范的一种，商品页、文章页、面包屑几乎都带：

```python title="json_ld.py"
import json
from bs4 import BeautifulSoup

html = """
<script type="application/ld+json">
{"@type": "Product", "name": "键盘", "offers": {"price": "299"}}
</script>
"""
soup = BeautifulSoup(html, "lxml")
tag = soup.find("script", type="application/ld+json")
data = json.loads(tag.string)
print(data["name"], data["offers"]["price"])
```

一个页面可能有多个 `ld+json` 块，`find_all` 之后逐个 `json.loads` 并判断 `@type`，比假设只有一个稳。也有的站点在这里放数组，解析前先看类型。

`window.__INITIAL_STATE__ = {...}` 这类全局变量没有结束标记，正则要么贪心吃过头，要么非贪婪提前截断。最稳的办法是找到 `{` 的位置，交给 `json` 解码器自己判断边界：

```python title="json_state.py"
import json
import re

text = 'window.__INITIAL_STATE__ = {"list": [{"id": 1}]};'
start = text.index("{", text.index("__INITIAL_STATE__"))
data, end = json.JSONDecoder().raw_decode(text, start)
print(data["list"][0]["id"], repr(text[end:]))

raw = 'var cfg = {"a": {"b": 1}, "c": 2};'
m = re.search(r"\{.*\}", raw, re.S)
print(json.loads(m.group()))
```

`raw_decode(s, idx)` 从指定下标开始解码，返回对象和结束位置，嵌套再深也不会错。下面的正则版只适用于「整段里只有一个 JSON 对象」的情况：`.*` 贪心能吃到最后一个 `}`，但如果同一段脚本里还有第二个对象，就会把两个拼在一起；换成 `.*?` 则会在第一个 `}` 处停下，遇到嵌套对象立刻抛 `JSONDecodeError`。

有些站点输出的不是严格 JSON：键不带引号、用单引号、末尾留逗号。这种用 `json5` 解析，不要手写正则去补：

```python title="json5_loose.py"
import json5

loose = "{name: '键盘', tags: ['a', 'b',],}"
data = json5.loads(loose)
print(data["name"], data["tags"])
```

## JSONPath：从嵌套字典里取值

层级深的对象用 `.get()` 链式取值会写成一长串，键缺失时还要逐层判断。JSONPath 用一行表达式代替。

```python title="jsonpath_demo.py"
from jsonpath_ng import parse

data = {"data": {"list": [{"id": 1, "price": 299},
                          {"id": 2, "price": 89}]}}
expr = parse("$.data.list[*].price")
print([m.value for m in expr.find(data)])
print(parse("$.data.list[1].id").find(data)[0].value)
```

`find()` 返回匹配上下文列表，取 `.value` 才是值；没有匹配时返回 `[]`，所以下标 `[0]` 前要判空。通配符 `[*]` 是最常用的写法，需要按条件过滤时改用 `jsonpath_ng.ext`，它支持 `[?(@.price > 100)]` 这类过滤表达式。

层级只有两三层时，手写 `data["data"]["list"]` 配合 `try/except KeyError` 反而更快更清楚。JSONPath 的价值在「路径要配置化」的场景：把路径写进配置文件，换站点不用改代码。

## 文本清洗：从脏字符串到字段

抓下来的文本几乎都要过一遍清洗：全角空格、`\xa0`、多余换行、货币符号、千分位、混在数字里的单位。

```python title="clean_text.py"
import re
import unicodedata


def clean(s):
    s = unicodedata.normalize("NFKC", s)
    s = re.sub(r"\s+", " ", s)
    return s.strip()


print(clean("　机 械\n键盘　"))
print(re.sub(r"[¥￥$,]", "", "¥1,299.00").strip())
print(re.sub(r"[^\d.]", "", "约 299.00 元"))
```

`NFKC` 归一化把全角字母数字、全角括号、`\u3000` 全角空格转成半角等价形式，一次解决大半乱象。注意它会连「①」「㈠」这类兼容字符一起改，正文类字段慎用。

| 清洗目标 | 写法 |
| --- | --- |
| 压掉多余空白 | `re.sub(r"\s+", " ", s)` |
| 全角转半角 | `unicodedata.normalize("NFKC", s)` |
| 去货币与千分位 | `re.sub(r"[¥￥$,]", "", s)` |
| 日期归一 | `dateutil.parser.parse(s).date()` |
| 布尔归一 | 映射表转 `True` 与 `False` |

日期尤其麻烦：`2026-02-01`、`2026/2/1`、`02月01日`、`昨天 14:30` 可能同时出现在一个页面里。前三种用 `dateutil.parser.parse` 能吃掉，最后一种必须自己按「今天」推算，算完一定要写回带时区的时间戳，否则跨时区汇总会错开一天。

## 字段缺失与默认值

`or` 和 `get(k, default)` 的语义完全不同，用错会把真实数据当成缺失值丢掉。

```python title="defaults.py"
d = {"count": 0, "tags": None}

print(d.get("count") or 99)
print(d.get("count", 99))
print(d.get("stock", 99))
print(d.get("tags") or [])
```

输出依次是 `99`、`0`、`99`、`[]`。第一行把真实的库存 0 覆盖成了 99，这是线上最隐蔽的数据错误之一：`0`、`""`、`[]`、`False` 都是假值。正确做法是先用 `get(k, default)` 处理缺失，再单独处理空字符串与 `None` 这类「存在但无效」的值。

::: note 抓取前先看规则
用正则和内嵌 JSON 拿数据，同样受目标站 `robots.txt` 与服务条款约束。接口返回的是公开数据也不等于允许批量留存，控制频率、标明来源、不绕过访问控制，是这类采集能长期进行的前提。
:::

## 小结

- `//` 是任意后代，`/` 是直接子级，跨层少写一个斜杠就会漏数据。
- `//div[1]` 取的是每个父节点下的第一个，全文第一个要写 `(//div)[1]`。
- `following-sibling`、`ancestor`、`parent` 解决「已知一格取同行」的定位问题。
- `contains` 匹配 class，`starts-with` 匹配前缀，`normalize-space` 处理夹空白的文本。
- lxml 返回 `list`，parsel 与 Scrapy 返回 `SelectorList`，取值用 `.get()` 与 `.getall()`。
- 正则优先用 `[^x]+` 而不是 `.+?`，匹配结果先判 `None` 再取分组。
- 内嵌 JSON 优先 `json.loads` 配合 `raw_decode`，宽松格式交给 `json5`。
- `or` 会吞掉 `0` 和空字符串，缺失值判断用 `get(k, default)`。
