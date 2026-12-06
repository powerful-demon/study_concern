using System.Text.Json;

namespace HongJiInn.Desktop.Data;

/// <summary>
/// W13 Python 章 15 关：正文、可运行示例与来源。
/// 示例都跑过并核对输出（见 docs/Python-15关15题.md 的验收命令）。
/// </summary>
public static class SeedPythonContent
{
    public const string ChapterId = "py";
    public const string ChapterTitle = "Python 语言";
    public const int ChapterSort = 3;

    public sealed record Source(string Url, string Title, string UsedFor);

    public sealed record Level(
        string Id, string Node, string Title, string BodyMd, string Code,
        string ExpectedOutput, string CardBack, Source[] Sources);

    public static readonly Level[] Levels =
    [
        new(
            Id: "py.basics-01",
            Node: "py.basics-01",
            Title: "变量、动态类型与 f-string",
            BodyMd: """
            **类比**：Python 的变量像客栈前台的一块名牌——名字贴在对象上，不限定房间类型；同一块名牌今天可以指向整数，明天指向字符串。
            
            **反例**：`a = 1` 之后写 `a + "1"` 会直接抛 `TypeError`。动态类型不等于自动转换：类型由值决定，运算符仍要求两边类型相容。
            
            **结论**：变量是对象的引用，`type(x)` 看真实类型；类型转换要显式写 `int()`、`str()`。f-string 用 `{表达式:.2f}` 控制格式。
            
            ## 本关要点
            - 变量不需要声明类型，赋值即绑定
            - `int()` / `float()` / `str()` 做显式转换，失败会抛异常
            - f-string 里可以写表达式和格式说明符
            
            跑一遍下面的例子，注意 `type(...).__name__` 输出的是什么。
            """,
            Code: """
            name = "阿客"
            age = 17
            price = 12.5
            print(f"{name} {age} 岁")
            print(type(price).__name__)
            print(f"总价 {price * 2:.1f}")
            """,
            ExpectedOutput: """
            阿客 17 岁
            float
            总价 25.0
            """,
            CardBack: "变量是对象的引用；类型转换要显式写，f-string 可内嵌表达式与格式说明符。",
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/introduction.html", "Python 教程：使用 Python 解释器（官方）", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/library/functions.html#type", "内置函数 type()（官方）", "事实核对"),
            ]),
        new(
            Id: "py.basics-02",
            Node: "py.basics-02",
            Title: "列表与切片",
            BodyMd: """
            **类比**：列表像一排带编号的储物格，从 0 开始编号；切片是「取格子的一段」，左闭右开。
            
            **反例**：`numbers[6]` 越界会抛 `IndexError`；但 `numbers[2:100]` 不会报错，只取到末尾——切片对越界是宽容的，下标不是。
            
            **结论**：`nums[start:stop:step]` 生成新列表，不改原列表；`append` 原地追加，`sorted` 返回新列表，`list.sort` 原地排序。
            
            ## 本关要点
            - 下标 0 起，负数从末尾数
            - 切片左闭右开，省略端点表示到头
            - 分清「原地修改」和「返回新对象」
            
            跑一遍下面的例子，注意切片结果和 `sorted` 之后的列表。
            """,
            Code: """
            numbers = [3, 1, 4, 1, 5, 9]
            print(numbers[1:4])
            numbers.append(2)
            numbers[0] = 0
            print(sorted(numbers))
            print(len(numbers), sum(numbers))
            """,
            ExpectedOutput: """
            [1, 4, 1]
            [0, 1, 1, 2, 4, 5, 9]
            7 22
            """,
            CardBack: "切片左闭右开且生成新列表；append/sort 原地改，sorted 返回新列表。",
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/introduction.html#lists", "Python 教程：列表（官方）", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/tutorial/datastructures.html", "Python 教程：数据结构（官方）", "事实核对"),
            ]),
        new(
            Id: "py.basics-03",
            Node: "py.basics-03",
            Title: "字典与集合",
            BodyMd: """
            **类比**：字典像客栈的房号簿——按钥匙（key）直接翻到客人；集合像一张只记「谁来住过」的名单，不重复、不按顺序。
            
            **反例**：直接写 `counts["x"] += 1`，键不存在时会 `KeyError`。要么先用 `get(key, 0)`，要么用 `collections.defaultdict`。
            
            **结论**：`dict` 查找平均 O(1)，`set` 用于去重与成员判断；要稳定输出先 `sorted`，别依赖集合的遍历顺序。
            
            ## 本关要点
            - `d.get(k, 默认值)` 不会因为缺键报错
            - `set` 自动去重，`in` 判断平均 O(1)
            - 打印集合前先 `sorted`，否则顺序不可依赖
            
            跑一遍下面的例子，数一数每个字母出现了几次。
            """,
            Code: """
            counts = {}
            for ch in "abracadabra":
                counts[ch] = counts.get(ch, 0) + 1
            print(sorted(counts.items()))
            print(sorted(set("hello")))
            """,
            ExpectedOutput: """
            [('a', 5), ('b', 2), ('c', 1), ('d', 1), ('r', 2)]
            ['e', 'h', 'l', 'o']
            """,
            CardBack: "字典按 key 直接查，缺键用 get；集合去重但顺序不可依赖，输出前先 sorted。",
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/datastructures.html#dictionaries", "Python 教程：字典（官方）", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/library/stdtypes.html#set-types-set-frozenset", "内置类型：集合（官方）", "事实核对"),
            ]),
        new(
            Id: "py.basics-04",
            Node: "py.basics-04",
            Title: "分支、循环与 range",
            BodyMd: """
            **类比**：`range` 像客栈的排班表：`range(1, 11)` 是 1 到 10 的班，右端点不进表；`range(3, 0, -1)` 是倒着排。
            
            **反例**：把 `range(1, 11)` 当成 1 到 11，循环会少一次；`continue` 只跳过本次，`break` 直接结束整个循环——两者别混。
            
            **结论**：循环变量由 `range` 产生；条件判断写清楚边界；需要「跳过」用 `continue`，需要「提前结束」用 `break`。
            
            ## 本关要点
            - `range(start, stop, step)` 左闭右开
            - `for ... else` 的 else 在没 break 时执行
            - 循环里改列表长度容易漏项，必要时先复制
            
            跑一遍下面的例子，算一算 total 最后是多少。
            """,
            Code: """
            total = 0
            for i in range(1, 11):
                if i % 2 == 0:
                    continue
                if i > 7:
                    break
                total += i
            print(total)
            for i in range(3, 0, -1):
                print(i, end=" ")
            print("go")
            """,
            ExpectedOutput: """
            16
            3 2 1 go
            """,
            CardBack: "range 左闭右开；continue 跳过本次、break 结束循环；end= 控制 print 不换行。",
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/controlflow.html#for-statements", "Python 教程：for 语句（官方）", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/library/stdlib.html#built-in-functions", "内置函数 range()（官方）", "事实核对"),
            ]),
        new(
            Id: "py.func-01",
            Node: "py.func-01",
            Title: "函数、默认参数与 *args",
            BodyMd: """
            **类比**：函数像客栈的一项固定服务：给定参数（客人要求），返回结果（做好的事）；默认参数是没提要求时的默认选项。
            
            **反例**：`def add(item, bucket=[])` 把可变对象当默认值，多次调用会共用同一个列表——默认值只在定义时求值一次。
            
            **结论**：位置参数、关键字参数、`*args` 收集多余位置参数、`**kwargs` 收集关键字参数；默认值用不可变对象。
            
            ## 本关要点
            - 函数用 `def` 定义，`return` 返回值（没有就是 None）
            - 默认参数只在定义时计算一次，别用 list/dict
            - `*args` 是元组，`**kwargs` 是字典
            
            跑一遍下面的例子，注意默认参数和关键字参数的效果。
            """,
            Code: """
            def greet(name, greeting="你好"):
                return f"{greeting}，{name}"
            
            def total(*nums, start=0):
                for n in nums:
                    start += n
                return start
            
            print(greet("小客"))
            print(greet("阿栈", greeting="早上好"))
            print(total(1, 2, 3, start=10))
            print(total(*[4, 5]))
            """,
            ExpectedOutput: """
            你好，小客
            早上好，阿栈
            16
            9
            """,
            CardBack: "默认值只在定义时求值，别用可变对象；*args 收集位置参数，**kwargs 收集关键字参数。",
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/controlflow.html#defining-functions", "Python 教程：定义函数（官方）", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/tutorial/controlflow.html#more-on-defining-functions", "默认参数与可变默认值（官方）", "事实核对"),
            ]),
        new(
            Id: "py.func-02",
            Node: "py.func-02",
            Title: "推导式与生成器",
            BodyMd: """
            **类比**：列表推导式像一条流水线：从来源取元素 → 过滤 → 加工 → 装进新列表；生成器是「按需生产」的流水线，不一次占满内存。
            
            **反例**：`[x * x for x in range(10**9)]` 会直接吃光内存；改成 `(x * x for ...)` 或 `yield` 才是惰性的。
            
            **结论**：推导式适合短小变换；数据量大用生成器；生成器只能遍历一次，需要重复用就转成 list。
            
            ## 本关要点
            - `[表达式 for x in 可迭代 if 条件]`
            - 集合/字典推导式用 `{}`，注意字典要写 `k: v`
            - `yield` 让函数变成生成器，调用时不立刻执行
            
            跑一遍下面的例子，看看生成器求和的结果。
            """,
            Code: """
            squares = [x * x for x in range(6)]
            evens = {x for x in range(10) if x % 2 == 0}
            
            def countdown(n):
                while n > 0:
                    yield n
                    n -= 1
            
            print(squares)
            print(sorted(evens))
            print(sum(countdown(4)))
            """,
            ExpectedOutput: """
            [0, 1, 4, 9, 16, 25]
            [0, 2, 4, 6, 8]
            10
            """,
            CardBack: "推导式生成新容器；yield 让函数变成惰性生成器，适合大数据量。",
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/datastructures.html#list-comprehensions", "Python 教程：列表推导式（官方）", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/tutorial/classes.html#generators", "Python 教程：生成器（官方）", "事实核对"),
            ]),
        new(
            Id: "py.oop-01",
            Node: "py.oop-01",
            Title: "类与 dataclass",
            BodyMd: """
            **类比**：类是客房模板，实例是按模板开出来的房间；`@dataclass` 是自动帮你写好「登记表」（`__init__` / `__repr__` / 比较）的模板。
            
            **反例**：手写 `__init__` 时忘了 `self`，或者把类属性当实例属性用，多个实例会共享同一份可变数据。
            
            **结论**：`@dataclass` 适合主要用来装数据的类；需要行为就加方法；实例属性在 `__init__` 里赋给 `self`。
            
            ## 本关要点
            - `class` 定义模板，`self` 指向当前实例
            - `@dataclass` 自动生成初始化与可读的打印
            - 类属性所有实例共享，可变默认值要小心
            
            跑一遍下面的例子，看 dataclass 打印出来的样子。
            """,
            Code: """
            from dataclasses import dataclass
            
            @dataclass
            class Guest:
                name: str
                nights: int = 1
            
                def bill(self, price=80):
                    return self.nights * price
            
            g = Guest("阿客", 3)
            print(g)
            print(g.bill())
            """,
            ExpectedOutput: """
            Guest(name='阿客', nights=3)
            240
            """,
            CardBack: "类是模板，实例才是数据；@dataclass 自动生成 __init__/__repr__，方法写在类里。",
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/classes.html", "Python 教程：类（官方）", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/library/dataclasses.html", "dataclasses 模块（官方）", "事实核对"),
            ]),
        new(
            Id: "py.io-01",
            Node: "py.io-01",
            Title: "异常处理与 JSON",
            BodyMd: """
            **类比**：`try/except` 像客栈的应急预案：正常流程走 `try`，出问题按类型走 `except`，收尾清理放 `finally`。
            
            **反例**：写一个裸 `except:` 把所有错误都吞掉，连拼写错误都发现不了。要捕获具体类型，比如 `json.JSONDecodeError`、`KeyError`。
            
            **结论**：只捕获预期内的异常；`else` 在没异常时执行；`finally` 无论成败都执行；JSON 用 `json.loads` 解析、`json.dumps` 序列化。
            
            ## 本关要点
            - `try / except 类型 as e / else / finally`
            - `json.loads` 把字符串解析成 dict/list
            - 缺键用 `dict.get` 或先判断，别硬猜
            
            跑一遍下面的例子，注意 else 和 finally 的输出。
            """,
            Code: """
            import json
            
            raw = '{"name": "阿客", "nights": 2}'
            try:
                guest = json.loads(raw)
                nights = guest["nights"]
            except (json.JSONDecodeError, KeyError) as exc:
                print("数据有误", type(exc).__name__)
            else:
                print(guest["name"], nights)
            finally:
                print("处理结束")
            """,
            ExpectedOutput: """
            阿客 2
            处理结束
            """,
            CardBack: "只捕获预期异常类型；else 在无异常时走，finally 一定执行；JSON 用 json.loads 解析。",
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/errors.html", "Python 教程：错误与异常（官方）", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/library/json.html", "json 模块（官方）", "事实核对"),
            ]),
        new(
            Id: "py.pkg-01",
            Node: "py.pkg-01",
            Title: "模块、包、pip 与虚拟环境",
            BodyMd: """
            **类比**：模块是一个 `.py` 文件，包是带 `__init__.py` 的文件夹，虚拟环境是给项目单独准备的「工具箱」，不和系统 Python 混用。
            
            **反例**：直接 `pip install` 到系统环境，A 项目要 pandas 2、B 项目要 pandas 3 时就会互相打架；正确做法是每个项目一个 venv。
            
            **结论**：`import` 先找标准库和当前目录，再找 site-packages；第三方包用 `pip install 包名` 装、`pip freeze > requirements.txt` 记录版本。
            
            ## 本关要点
            - `import 模块` / `from 包 import 名字`
            - 每个项目一个虚拟环境：`python -m venv .venv`
            - 依赖写进 `requirements.txt`，换机器可复现
            
            跑一遍下面的例子，确认标准库和第三方包都能被导入。
            """,
            Code: """
            import math
            import pandas as pd
            from collections import Counter
            
            print(math.gcd(84, 36))
            print(hasattr(pd, "DataFrame"))
            print(Counter("banana").most_common(2))
            """,
            ExpectedOutput: """
            12
            True
            [('a', 3), ('n', 2)]
            """,
            CardBack: "模块/包/venv 三层各管一件事；第三方包先 pip install，再 import。",
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/modules.html", "Python 教程：模块（官方）", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/tutorial/venv.html", "Python 教程：虚拟环境与包（官方）", "事实核对"),
            ]),
        new(
            Id: "py.stdlib-01",
            Node: "py.stdlib-01",
            Title: "常用标准库：collections 与 itertools",
            BodyMd: """
            **类比**：`collections` 和 `itertools` 是标准库里的「瑞士军刀」：Counter 数数、defaultdict 自动建默认值、combinations 生成组合。
            
            **反例**：用普通 dict 统计时每次都要写 `if key not in d: d[key] = ...`，漏一行就 KeyError；Counter 直接把统计这件事做完。
            
            **结论**：先看标准库有没有现成工具，再自己写循环；Counter 的 `most_common(n)` 返回按次数降序的列表，并列时按首次出现顺序。
            
            ## 本关要点
            - `Counter(可迭代).most_common(n)`
            - `defaultdict(list)` 让缺键自动得到空列表
            - `itertools.combinations(序列, r)` 返回 r 元组合
            
            跑一遍下面的例子，注意 dict(graph) 和 combinations 的输出。
            """,
            Code: """
            from collections import defaultdict
            from itertools import combinations
            
            graph = defaultdict(list)
            for a, b in [("A", "B"), ("A", "C"), ("B", "C")]:
                graph[a].append(b)
            print(dict(graph))
            print(list(combinations("ABC", 2)))
            """,
            ExpectedOutput: """
            {'A': ['B', 'C'], 'B': ['C']}
            [('A', 'B'), ('A', 'C'), ('B', 'C')]
            """,
            CardBack: "优先用标准库现成工具：Counter 计数、defaultdict 补默认值、itertools 处理组合。",
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/library/collections.html", "collections 模块（官方）", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/library/itertools.html#itertools.combinations", "itertools.combinations（官方）", "事实核对"),
            ]),
        new(
            Id: "py.pandas-01",
            Node: "py.pandas-01",
            Title: "pandas 入门：DataFrame 与 CSV",
            BodyMd: """
            **类比**：DataFrame 像一张带列名的 Excel 表：行有索引、列有名字；Series 是其中单独一列。CSV 是这张表的纯文本版。
            
            **反例**：把 `read_csv` 读进来的数字列当字符串用，`sum()` 会变成字符串拼接或报错；列里混了空值，整数列会变成 float。
            
            **结论**：读 CSV 先看 `shape` 和 `dtypes`；用列名选列（`df["sales"]`），别用位置猜；输出用 `to_dict("records")` 最稳。
            
            ## 本关要点
            - `pd.read_csv` 支持路径与 `io.StringIO`
            - `df.shape` 是 (行数, 列数)，`df.dtypes` 看类型
            - `df["列"]` 取一列，`df[["列"]]` 取子表
            
            跑一遍下面的例子，看看 shape、求和和记录输出。
            """,
            Code: "import io\nimport pandas as pd\n\ncsv = \"\"\"city,sales\n杭州,120\n苏州,90\n杭州,80\n\"\"\"\ndf = pd.read_csv(io.StringIO(csv))\nprint(df.shape)\nprint(df[\"sales\"].sum())\nprint(df.to_dict(\"records\"))",
            ExpectedOutput: """
            (3, 2)
            290
            [{'city': '杭州', 'sales': 120}, {'city': '苏州', 'sales': 90}, {'city': '杭州', 'sales': 80}]
            """,
            CardBack: "DataFrame 按列名取数；read_csv 可读字符串；to_dict('records') 输出稳定、适合核对。",
            Sources:
            [
                new("https://pandas.pydata.org/docs/user_guide/10min.html", "pandas 10 分钟入门（官方）", "讲法参考"),
                new("https://pandas.pydata.org/docs/reference/api/pandas.read_csv.html", "pandas.read_csv（官方）", "事实核对"),
            ]),
        new(
            Id: "py.pandas-02",
            Node: "py.pandas-02",
            Title: "pandas：筛选、排序与缺失值",
            BodyMd: """
            **类比**：筛选像给表格加条件（`df[df["score"] > 80]`），排序像重新排座位（`sort_values`），缺失值像空着的登记栏，要决定补什么。
            
            **反例**：`df.dropna()` 直接把缺数据的行删掉，样本少的时候会把有用信息一起扔掉；补均值前先想清楚这一列的量纲。
            
            **结论**：`fillna` 补缺失、`sort_values` 排序、`head(n)` 取前 n；链式调用从左到右读，必要时拆成几行更好调试。
            
            ## 本关要点
            - 布尔索引筛选：`df[df["score"] >= 90]`
            - `sort_values("列", ascending=False)`
            - `fillna(值)` / `dropna()` 按业务选
            
            跑一遍下面的例子，看看补均值后的前两名。
            """,
            Code: "import io\nimport pandas as pd\n\ncsv = \"\"\"name,score\nA,88\nB,\nC,95\nD,70\n\"\"\"\ndf = pd.read_csv(io.StringIO(csv))\ndf[\"score\"] = df[\"score\"].fillna(df[\"score\"].mean())\ntop = df.sort_values(\"score\", ascending=False).head(2)\nprint(top[\"name\"].tolist())\nprint(round(df[\"score\"].mean(), 1))",
            ExpectedOutput: """
            ['C', 'A']
            84.3
            """,
            CardBack: "筛选用布尔索引，排序用 sort_values，缺失值用 fillna 按业务决定；链式调用注意顺序。",
            Sources:
            [
                new("https://pandas.pydata.org/docs/user_guide/missing_data.html", "pandas：缺失数据处理（官方）", "讲法参考"),
                new("https://pandas.pydata.org/docs/reference/api/pandas.DataFrame.sort_values.html", "pandas.DataFrame.sort_values（官方）", "事实核对"),
            ]),
        new(
            Id: "py.pandas-03",
            Node: "py.pandas-03",
            Title: "pandas：groupby 分组聚合",
            BodyMd: """
            **类比**：`groupby` 像把表格按某个字段拆成几摞，再对每摞做同样的汇总（求和、计数、平均），最后拼回一张表。
            
            **反例**：`groupby` 之后直接打印，索引会变成分组键、列名多一层；忘记 `as_index=False` 时结果不好继续用。
            
            **结论**：`groupby("列")["指标"].sum()` 是最常用组合；`as_index=False` 保留普通列；聚合后常接 `sort_values` 看排名。
            
            ## 本关要点
            - `df.groupby("city")["sales"].sum()`
            - `as_index=False` 让分组键回到普通列
            - 多指标用 `agg({"sales": "sum", "item": "count"})`
            
            跑一遍下面的例子，看每个城市的销售合计。
            """,
            Code: "import io\nimport pandas as pd\n\ncsv = \"\"\"city,item,sales\n杭州,A,100\n杭州,B,60\n苏州,A,80\n苏州,A,20\n\"\"\"\ndf = pd.read_csv(io.StringIO(csv))\nresult = df.groupby(\"city\", as_index=False)[\"sales\"].sum().sort_values(\"sales\", ascending=False)\nprint(result.to_dict(\"records\"))",
            ExpectedOutput: "[{'city': '杭州', 'sales': 160}, {'city': '苏州', 'sales': 100}]",
            CardBack: "groupby 先拆再聚合；as_index=False 保留分组列；聚合结果常接排序与 to_dict 核对。",
            Sources:
            [
                new("https://pandas.pydata.org/docs/user_guide/groupby.html", "pandas：groupby 分组（官方）", "讲法参考"),
                new("https://pandas.pydata.org/docs/reference/api/pandas.DataFrame.groupby.html", "pandas.DataFrame.groupby（官方）", "事实核对"),
            ]),
        new(
            Id: "py.fastapi-01",
            Node: "py.fastapi-01",
            Title: "FastAPI：路由与查询参数",
            BodyMd: """
            **类比**：FastAPI 像客栈的接待台：路由是「几号窗口办什么业务」，查询参数是客人递进来的纸条，返回的 dict 会自动变成 JSON。
            
            **反例**：把 `@app.get("/hello")` 写成 `@app.get("hello")`（少了斜杠）或函数名重复，启动/请求时就会出问题；返回值不是可序列化对象会 500。
            
            **结论**：用 `TestClient` 不用起服务器就能测接口；查询参数写在函数签名里并标类型，FastAPI 自动转换和校验；返回 dict 即可。
            
            ## 本关要点
            - `@app.get("/路径")` 装饰器绑定路由
            - 函数参数默认值 = 查询参数默认值
            - `TestClient(app).get(...)` 在进程内发请求
            
            跑一遍下面的例子，看状态码和 JSON。
            """,
            Code: """
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI
            from fastapi.testclient import TestClient
            
            app = FastAPI()
            
            @app.get("/hello")
            def hello(name: str = "客官"):
                return {"message": f"你好，{name}"}
            
            client = TestClient(app)
            resp = client.get("/hello", params={"name": "阿客"})
            print(resp.status_code, resp.json())
            """,
            ExpectedOutput: "200 {'message': '你好，阿客'}",
            CardBack: "路由用装饰器绑定，查询参数来自函数签名；TestClient 在进程内测接口，不必起服务器。",
            Sources:
            [
                new("https://fastapi.tiangolo.com/zh/tutorial/first-steps/", "FastAPI 教程：第一步（官方中文）", "讲法参考"),
                new("https://fastapi.tiangolo.com/zh/tutorial/query-params/", "FastAPI 教程：查询参数（官方中文）", "事实核对"),
            ]),
        new(
            Id: "py.fastapi-02",
            Node: "py.fastapi-02",
            Title: "FastAPI：Pydantic 模型与校验",
            BodyMd: """
            **类比**：Pydantic 模型是请求体的「验票员」：字段类型、范围、必填都写在模型里，不合格的请求在进函数前就被 422 拦下。
            
            **反例**：把 `count: int` 写成 `count: str`，或者不写约束，`count=0`、`count=999` 都会通过，业务层再做判断就晚了。
            
            **结论**：用 `BaseModel` 描述请求体，`Field(gt=0, le=10)` 加范围；校验失败返回 422，成功返回 200；测试用 `client.post(..., json=...)`。
            
            ## 本关要点
            - `class 模型(BaseModel)` 定义字段与类型
            - `Field(gt=..., le=...)` 加数值约束
            - 校验失败是 422，不是 500
            
            跑一遍下面的例子，看合法与非法请求的状态码。
            """,
            Code: """
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI
            from fastapi.testclient import TestClient
            from pydantic import BaseModel, Field
            
            class Order(BaseModel):
                item: str
                count: int = Field(gt=0, le=10)
            
            app = FastAPI()
            
            @app.post("/orders")
            def create(order: Order):
                return {"item": order.item, "total": order.count * 10}
            
            client = TestClient(app)
            ok = client.post("/orders", json={"item": "茶", "count": 3})
            bad = client.post("/orders", json={"item": "茶", "count": 0})
            print(ok.status_code, ok.json())
            print(bad.status_code)
            """,
            ExpectedOutput: """
            200 {'item': '茶', 'total': 30}
            422
            """,
            CardBack: "请求体用 BaseModel 描述，Field 加约束；校验失败 422，成功 200，测试用 client.post(json=...)。",
            Sources:
            [
                new("https://fastapi.tiangolo.com/zh/tutorial/body/", "FastAPI 教程：请求体（官方中文）", "讲法参考"),
                new("https://docs.pydantic.dev/latest/concepts/fields/", "Pydantic：字段与约束（官方）", "事实核对"),
            ]),
    ];

    /// <summary>level.runnable_json 的形状：{lang, code, expected_output}（lang 固定 python）。</summary>
    public static string RunnableJson(string code, string expectedOutput) =>
        JsonSerializer.Serialize(new { lang = "python", code, expected_output = expectedOutput });
}
