新手写的 Python 大多能跑，但一上量、一并发、一进生产就出事。这一章把最常见的表现、原因和改法列清楚。

## 可变默认参数

```python title="错误示范"
def add_item(item, items=[]):
    items.append(item)
    return items


print(add_item("a"))   # ['a']
print(add_item("b"))   # ['a', 'b']，不是 ['b']
```

默认参数只在函数定义时求值一次，列表被所有调用共享。正确写法：

```python title="正确写法"
def add_item(item, items=None):
    if items is None:
        items = []
    items.append(item)
    return items
```

::: warn 同样的坑还有别的形式
`def f(x, cache={})`、`def f(x, log=logging.getLogger())`、`def f(x, t=datetime.now())` 都是定义时求值。前者共享状态，后两者拿到的是导入时刻的固定值。
:::

## 浅拷贝不是深拷贝

```python title="浅拷贝"
import copy

a = [[1, 2], [3, 4]]
b = a[:]          # 或 list(a)、copy.copy(a)
b[0].append(99)
print(a[0])       # [1, 2, 99] 内层仍共享

c = copy.deepcopy(a)
c[0].append(7)
print(a[0])       # [1, 2, 99] 互不影响
```

| 操作 | 层级 |
| --- | --- |
| `b = a` | 不复制，同一个对象 |
| `a[:]` / `list(a)` / `dict(a)` / `copy.copy` | 只复制第一层 |
| `copy.deepcopy(a)` | 递归复制所有层级 |

## 闭包延迟绑定

```python title="lambda 陷阱"
funcs = [lambda: i for i in range(3)]
print([f() for f in funcs])    # [2, 2, 2]

funcs = [lambda i=i: i for i in range(3)]
print([f() for f in funcs])    # [0, 1, 2]
```

闭包捕获的是变量而非值，调用时才去查当前值，循环结束时 `i` 都是 2。用默认参数或用 `functools.partial` 提前绑定。

## 遍历时修改容器

```python title="边遍历边删"
nums = [1, 2, 3, 4, 5]
for n in nums:
    if n % 2:
        nums.remove(n)
print(nums)                   # [2, 4] 看着对？换个数据就错

nums = [1, 2, 3]
for n in nums:
    if n == 1:
        nums.append(9)        # 可能无限循环
```

删除用推导式重建，或遍历副本：

```python title="正确做法"
nums = [n for n in nums if n % 2 == 0]
for n in nums[:]:
    if n % 2:
        nums.remove(n)
```

## `is` 与 `==`

```python title="身份 vs 值"
a = 256
b = 256
print(a is b)          # True 小整数缓存

c = 257
d = 257
print(c is d)          # 交互式里可能 False

x = "hello"
y = "hello"
print(x is y)          # 依赖驻留，不要依赖

print([] == [])        # True
print([] is [])        # False
```

判断 `None`、`True`、`False`、哨兵对象用 `is`；其余一律 `==`。

## 整数与小对象缓存

CPython 缓存 -5 到 256 的整数、单字符字符串、`None`/`True`/`False`。这解释了 `a is b` 的诡异结果，也意味着**不能把 `is` 当值比较**，更不能依赖缓存范围写逻辑。

## 字符串拼接

```python title="循环拼接"
# 慢：每轮新建字符串
s = ""
for part in parts:
    s += part

# 快：一次性合并
s = "".join(parts)
```

::: tip 什么情况 `+` 没事
两个字符串拼一次是 O(n)，完全没问题；只有**循环里**累加才是 O(n²)。CPython 对纯 `+=` 有优化，但一旦有其他引用介入就可能失效，不如直接写 `join`。
:::

## 可变对象作字典 key

```python title="不可哈希"
d = {}
d[[1, 2]] = "x"          # TypeError: unhashable type: 'list'
d[(1, 2)] = "x"          # 可以：元组不可变
```

自定义类默认按 `id` 哈希，想要按值哈希要同时实现 `__hash__` 与 `__eq__`；`@dataclass(frozen=True)` 自动生成。

## 除零与浮点比较

```python title="数值问题"
print(0.1 + 0.2 == 0.3)              # False
print(abs((0.1 + 0.2) - 0.3) < 1e-9)  # True
print(round(2.675, 2))               # 2.67，二进制表示所致

from decimal import Decimal
print(Decimal("0.1") + Decimal("0.2"))  # 0.3
```

金额用 `Decimal`，浮点比较用 `math.isclose`。

## 异常处理

```python title="几个反模式"
# 1. 裸 except 吞掉一切
try:
    risky()
except:                      # 连 Ctrl+C 都吃
    pass

# 2. 捕获过宽
try:
    data = json.loads(text)
except Exception:            # 编程错误也被掩盖
    data = {}

# 3. 丢上下文
try:
    load()
except ValueError:
    raise RuntimeError("失败")   # 原始栈信息丢失，用 from e
```

正确的形式：

```python title="规范写法"
try:
    data = json.loads(text)
except json.JSONDecodeError as e:
    log.warning("bad payload: %s", e)
    raise ConfigError("配置解析失败") from e
```

## 资源与文件

```python title="文件与编码"
# 没有 with，异常时句柄泄漏
f = open("a.txt")
data = f.read()
f.close()

# 正确
with open("a.txt", encoding="utf-8") as f:
    data = f.read()
```

::: warn 永远显式 `encoding="utf-8"`
不写 `encoding` 会使用平台默认编码，Windows 上是 GBK，Linux 上是 UTF-8，同一份代码在两台机器上行为不同。
:::

## 导入相关

| 现象 | 原因 |
| --- | --- |
| 脚本跑得通，`import` 就报错 | 用文件名当模块，相对导入失效 |
| 同名模块遮蔽标准库 | 文件叫 `json.py`、`random.py` |
| 改了代码不生效 | `__pycache__` 或已加载的旧模块 |
| 循环导入 | A 导入 B，B 导入 A |

```python title="脚本入口"
def main() -> None:
    ...


if __name__ == "__main__":   # 只有直接运行才执行
    main()
```

## 性能相关

```python title="常见慢法"
# 1. list 做成员判断：O(n)
if x in big_list: ...

# 2. 循环里拼接/查库
for row in rows:
    user = db.query_one(row["uid"])   # N+1

# 3. 重复计算属性
for _ in range(1000):
    value = obj.heavy_property

# 4. 该用内置却手写循环
total = sum(x for x in data)          # 比手写 for 快
```

::: note 先测量再优化
用 `timeit`、`cProfile`、`pyinstrument` 找到真正的热点。凭直觉优化，十有八九优化的是不重要的 3%。速度优化永远先看算法复杂度，再看常数。
:::

## 小结

- 默认参数用 `None` 哨兵，绝不用可变对象。
- 浅拷贝只复制一层，嵌套结构要 `deepcopy` 或改用不可变数据。
- 闭包捕获变量而非值，循环里用默认参数绑定。
- 遍历容器时不要增删，重建或遍历副本。
- 值比较用 `==`，只有 `None`/`True`/`False`/哨兵用 `is`。
- 循环里用 `"".join`，不要 `+=` 累加字符串。
- 文件一律用 `with`，并显式指定 UTF-8 编码。
- `except Exception` 起步，保留 `from e`，热点代码先测量再优化。
