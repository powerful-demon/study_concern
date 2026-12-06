这一章是查漏补缺用的。前半部分是真实项目里反复出现的问题，中间是面试常问的问题，最后一页是速查表。

## 20 个高频坑

### 语言基础

**1. 可变默认参数。** `def add(item, items=[])` 的默认列表在所有调用间共享。用 `None` 作哨兵再新建。

**2. 浅拷贝以为深拷贝。** `b = a[:]` 或 `dict(a)` 只复制第一层，嵌套的列表仍共享。需要深拷贝用 `copy.deepcopy`。

**3. 用 `is` 比较值。** `is` 比较的是身份，字符串和整数有小对象缓存，小范围看起来对、大范围就错。值比较用 `==`，只有 `None` 用 `is`。

**4. 默认参数在定义时求值。** `def f(x, t=datetime.now())` 的时间是导入时的，不是调用时的。改用 `None` 哨兵。

**5. 循环里修改列表。** `for x in lst: lst.remove(x)` 会跳元素。遍历副本 `for x in lst[:]`，或构造新列表。

### 常见语义

**6. 闭包延迟绑定。** 循环里创建 lambda 都捕获了同一个变量，调用时全是最后的值。用默认参数绑定 `lambda i=i: i`。

**7. `x += y` 对列表是原地修改。** 元组里放列表时 `t[0] += [1]` 会抛异常但列表已被改，这是真实的坑。

**8. 整数缓存陷阱。** `a = 256; b = 256; a is b` 为真，`257` 开始就不一定。不要依赖这个行为。

**9. 字符串拼接用 `+`。** 循环里 `s += piece` 在旧版本是 O(n²)，用 `"".join(parts)`。

**10. 可变对象作字典 key。** 列表不能作 key（不可哈希），要转元组。

### 异常与资源

**11. 裸 `except:`。** 连 `KeyboardInterrupt`、`SystemExit` 都吞掉，排查困难。至少 `except Exception:`。

**12. 异常处理粗暴。** `except Exception as e: raise` 会丢失上下文，裸 `except:` 更糟。用 `raise ... from e` 保留原始信息。

**13. 忘记关闭文件。** 不用 `with` 打开文件，异常时句柄泄漏。一律用 `with`。

**14. `finally` 里 `return`。** 会吞掉异常并覆盖返回值，行为极难推理。

### 并发与性能

**15. 用多线程加速 CPU 计算。** GIL 下没有收益。用多进程或换成 C 扩展。

**16. 在 `async def` 里调用阻塞代码。** 整个事件循环被卡住。用异步库或 `asyncio.to_thread`。

**17. 在循环里查数据库。** N+1 查询。批量查询或预加载（ORM 的 `selectinload`）。

**18. 用 `list` 做成员判断。** `if x in big_list` 是 O(n)，百万级数据用 `set` 或 `dict`。

### 工程

**19. 用 `pip install` 污染全局环境。** 不同项目依赖互相覆盖。每个项目一个虚拟环境（venv/uv）。

**20. 把密钥写进代码。** 提交到 Git 后泄露。用环境变量或 `.env`（并加入 `.gitignore`）。

::: tip 怎么避免这些坑
靠工具：ruff 能抓一部分、mypy 抓类型问题、pytest 抓行为问题、`-W error` 让警告变错误。把检查放进 CI，比背清单有效。
:::

## 面试题

### 基础

**Q：Python 是解释型语言吗？**

Python 代码先编译成字节码，再由 CPython 的虚拟机解释执行；严格说是「编译 + 解释」的混合模式，PyPy 等实现还会做 JIT。

**Q：列表与元组的区别？**

列表可变、开销略大，不能作字典 key；元组不可变、开销更小，可以作为字典 key 或集合元素，也常用来表示固定结构。

**Q：`==` 和 `is` 的区别？**

`==` 比较值（可以自定义 `__eq__`），`is` 比较对象身份（内存地址）。判断 `None` 用 `is None`。

**Q：深拷贝与浅拷贝？**

浅拷贝只复制第一层容器，内部对象仍共享引用；深拷贝递归复制所有层级。用 `copy.copy` / `copy.deepcopy`。

**Q：Python 的参数传递是值传递还是引用传递？**

都不是，叫「对象引用传递」：函数拿到的是对象的引用，修改可变对象会影响外部，重新赋值只改本地名字。

**Q：`*args` 和 `**kwargs` 是什么？**

`*args` 收集多余的位置参数为元组，`**kwargs` 收集多余的关键字参数为字典。调用时也可以用 `*` / `**` 展开。

### 面向对象与类型

**Q：`@staticmethod`、`@classmethod`、普通方法的区别？**

普通方法第一个参数是实例 `self`；`classmethod` 第一个参数是类 `cls`，常用于工厂方法；`staticmethod` 不接收隐式参数，就是一个挂在类命名空间里的普通函数。

**Q：什么是魔术方法？举例。**

以双下划线包裹的方法，让对象支持 Python 的语法：`__init__`、`__str__`、`__eq__`、`__len__`、`__iter__`、`__call__`、`__enter__` 等。

**Q：`__new__` 和 `__init__` 的区别？**

`__new__` 创建实例（返回对象），`__init__` 初始化已创建的实例。不可变类型或单例/元类场景常改写 `__new__`。

**Q：`__getattr__` 与 `__getattribute__`？**

`__getattribute__` 对**所有**属性访问生效，容易写出死循环；`__getattr__` 只在常规查找失败时调用，是更安全的兜底方式。

**Q：什么是 MRO？**

方法解析顺序，Python 用 C3 线性化算法计算多重继承的查找顺序，可用 `Cls.__mro__` 查看。

**Q：描述符协议是什么？**

实现 `__get__`/`__set__`/`__delete__` 的类可控制属性的读写，`property`、`staticmethod`、`classmethod` 本质都是描述符。

### 迭代与函数

**Q：可迭代对象和迭代器的区别？**

可迭代对象实现 `__iter__` 并能返回迭代器；迭代器同时实现 `__iter__` 与 `__next__`，有状态且只能遍历一次。

**Q：生成器和列表推导式的区别？**

列表推导式立即计算并占用内存；生成器表达式惰性求值，适合大数据或无限序列，但只能遍历一次。

**Q：装饰器的原理？**

装饰器是接收函数、返回新函数的高阶函数，`@deco` 等价于 `f = deco(f)`，实现依赖闭包；要用 `functools.wraps` 保留原函数元信息。

**Q：闭包是什么？**

函数与其引用的外层作用域变量组成的整体，即使外层函数已返回，变量依然被保存。

### 并发与内存

**Q：GIL 是什么，影响是什么？**

CPython 的全局解释器锁，保证同一时刻只有一个线程执行字节码。CPU 密集多线程不能并行；I/O 密集时线程会在等待时释放 GIL，仍有收益。

**Q：如何绕过 GIL？**

多进程（每个进程独立 GIL）、使用释放 GIL 的 C 扩展（NumPy 等）、异步 IO、或使用 3.14 起的 free-threaded 构建。

**Q：Python 的垃圾回收机制？**

以引用计数为主，对象计数归零立即回收；另有分代垃圾回收处理循环引用。

**Q：循环引用怎么处理？**

分代 GC 会周期性检测并回收。可临时用 `gc.collect()`，或从设计上避免循环引用（如用 `weakref`）。

**Q：浅拷贝与深拷贝在真实项目里的典型坑？**

配置字典复制后修改嵌套值，影响全局配置。用深拷贝或不可变数据结构（`MappingProxyType`、冻结的 dataclass）。

## 速查表

### 内置函数

| 函数 | 用途 |
| --- | --- |
| `len` / `range` / `enumerate` / `zip` | 遍历 |
| `sorted` / `reversed` / `min` / `max` / `sum` | 聚合排序 |
| `any` / `all` | 条件聚合 |
| `map` / `filter` | 函数式（优先用推导式） |
| `isinstance` / `type` | 类型判断 |
| `id` / `hash` | 身份与哈希 |
| `open` / `print` / `input` | IO |
| `getattr` / `setattr` / `hasattr` | 动态属性 |
| `property` / `staticmethod` / `classmethod` | 装饰器 |

### 常用标准库

| 模块 | 用途 |
| --- | --- |
| `collections` | Counter / defaultdict / deque / namedtuple |
| `itertools` | chain / islice / groupby / product |
| `functools` | lru_cache / partial / reduce |
| `pathlib` | 路径操作 |
| `json` / `csv` | 序列化 |
| `datetime` / `zoneinfo` | 时间与时区 |
| `re` | 正则 |
| `subprocess` | 调用外部程序 |
| `threading` / `multiprocessing` / `asyncio` | 并发 |
| `typing` | 类型注解 |

### 依赖与工具

| 工具 | 用途 |
| --- | --- |
| `uv` | 安装 Python、创建环境、装依赖、锁版本 |
| `ruff` | 格式化 + lint |
| `mypy` / `pyright` | 类型检查 |
| `pytest` | 测试 |
| `loguru` / `rich` | 日志与终端美化 |
| `pydantic` | 数据校验 |
| `requests` / `httpx` | HTTP 客户端 |
| `FastAPI` / `Flask` | Web 框架 |
| `NumPy` / `pandas` / `Polars` | 数据处理 |

### 常用命令

```bash title="uv 与 pytest"
uv init my-app
uv add httpx pydantic
uv run python main.py
uv run pytest -q
uv sync
ruff check --fix .
ruff format .
```

## 写在最后

Python 的知识点看着多，其实围绕一条主线：**对象模型决定语义，GIL 与内存决定性能，生态决定能做什么**。

如果你能独立完成下面这件事，这本手册的内容就算真正掌握了：

> 用 Python 写一个带类型注解、单元测试、日志与配置管理的小服务，用 httpx 并发请求外部接口、用 pydantic 校验数据、用 pytest 覆盖关键路径，并部署成 Docker 镜像。

从第 1 章读到这里，你已经有了全部素材。剩下的就是动手。
