## 哈希表如何做到平均 O(1)

哈希表把键交给散列函数得到整数，对桶数取模定位桶，再在桶内按 `==` 找键。冲突不可避免。平均 O(1) 依赖两点：散列均匀，负载因子（元素数 / 桶数）不超过阈值；最坏情况下所有键撞进同一个桶，查找退化成 O(n)。

| 操作 | 平均 | 最坏 |
| --- | --- | --- |
| 查找、插入、删除 | O(1) | O(n) |
| 扩容 rehash | 均摊 O(1) | 单次 O(n) |

均摊：桶数翻倍时旧键全部重新散列，单次 O(n)；但容量每次翻倍，连续 n 次插入的扩容总代价 O(n)，摊到每次 O(1)。

## 冲突处理与扩容

| 策略 | 做法 | 优点 | 缺点 |
| --- | --- | --- | --- |
| 链地址法 | 每个桶挂链表或树 | 删除简单，负载因子可大于 1 | 指针开销，缓存不友好 |
| 开放寻址 | 按探测序列找空位 | 连续内存，缓存友好 | 负载因子必须小于 1，删除要留墓碑 |

链地址法在每个桶里存冲突的键值对，链过长可转红黑树。开放寻址按探测序列找空位，删除时不能直接清空槽位，否则会截断后续键的探测路径，需要墓碑或后移。C++ 的 `std::unordered_map` 通常用链地址法，Python 的 dict 用开放寻址；Python dict 约三分之二满时扩容，C++ 的 `max_load_factor` 默认 1.0。预知数量时提前 `reserve`，避免反复 rehash。

## Python 的 dict 与 set

- **键必须可哈希**：str、int、float、可哈希元素的 tuple、frozenset 可作键；list、dict、set 作键会抛 `TypeError`。
- **哈希与相等一致**：`a == b` 时必须有 `hash(a) == hash(b)`。重写 `__eq__` 不重写 `__hash__` 时，Python 会把 `__hash__` 置为 None；作键的字段应当只读。
- **插入顺序与最坏情况**：Python 3.7 起 dict 保证插入顺序，更新已有键不改变位置；set 不保证顺序。dict 平均 O(1)、最坏 O(n)，字符串哈希带进程级随机种子。
- **常用接口**：`d[k]` 缺键抛 KeyError，`d.get(k, default)` 给默认值，`k in d` 判断存在；遍历时修改 dict 会抛 `RuntimeError`。

```python title="python_dict_demo.py"
info = {"name": "Ada", "age": 36}
info["age"] = 37                  # 覆盖已有键，顺序不变
for key, value in info.items():
    print(key, value)             # 按插入顺序输出

print(info.get("city", "未知"))    # 缺省值，不抛异常
try:
    {[1, 2]: "bad"}
except TypeError as err:
    print("列表不可哈希:", err)

points = {(0, 0), (1, 2)}
print((0, 0) in points)           # True，元组可哈希
```

::: warn
自定义对象作键时，`__hash__` 与 `__eq__` 要同时实现，哈希不能依赖可变字段。放进 dict 后再改参与哈希的字段，相当于把键挪到另一个桶，原键再也查不到。
:::

## C++：unordered_map 与 map

| 维度 | `std::map` | `std::unordered_map` |
| --- | --- | --- |
| 底层结构 | 红黑树 | 哈希桶 |
| 查找、插入、删除 | O(log n) | 平均 O(1)，最坏 O(n) |
| 是否有序 | 按键升序 | 无顺序保证 |
| 范围查询 | `lower_bound` 支持 | 不支持 |
| 迭代器失效 | 仅被删元素 | rehash 后全部失效 |
| 元素地址 | 稳定 | rehash 不影响引用和指针 |
| 自定义键 | `operator<` 或比较器 | `std::hash` 特化加 `operator==` |

`unordered_map` rehash 后迭代器全部失效，但元素引用和指针仍有效；`erase` 只让被删元素的迭代器失效。需要有序遍历或范围查询用 `map`，只求快用 `unordered_map`。查询用 `find`、`count` 或 `at`，别用 `operator[]`（缺键会插入默认值）；键不可修改，改键要删旧插新。

```cpp title="map_compare.cpp"
#include <iostream>
#include <map>
#include <string>
#include <unordered_map>

int main() {
    std::map<std::string, int> tree;
    std::unordered_map<std::string, int> hashed;
    for (const char* k : {"pear", "apple", "fig"}) {
        tree[k] = (int)tree.size() + 1;
        hashed[k] = (int)hashed.size() + 1;
    }
    // map 按键升序遍历：apple fig pear
    for (const auto& [k, v] : tree) std::cout << k << ' ';
    std::cout << '\n' << hashed.size() << ' '
              << hashed.count("fig") << '\n';
    hashed.reserve(64);                 // 预留桶，减少 rehash
    hashed.max_load_factor(0.7f);
    return 0;
}
```

## 计数类题目

字符频次直接用 `Counter(s)`；其余计数题遍历一次写字典再筛选，时间 O(n)、空间 O(k)。

```python title="count_patterns.py"
from collections import Counter


def first_unique_char(s):
    """返回第一个只出现一次的字符下标，没有返回 -1。"""
    count = Counter(s)
    for i, ch in enumerate(s):
        if count[ch] == 1:
            return i
    return -1


def majority_element(nums):
    """出现次数超过一半的元素（题目保证存在）。"""
    return Counter(nums).most_common(1)[0][0]
```

`first_unique_char` 空串返回 -1。多数元素另有 O(1) 空间的摩尔投票法：候选与计数，相同加一、不同减一，计数归零换候选。

### 同构字符串与异位词分组

同构要求一一对应，必须同时维护 `s → t` 与 `t → s` 两个映射；只查一个方向会把 `"ab"` 与 `"aa"` 误判。

```python title="isomorphic_strings.py"
def is_isomorphic(s, t):
    """判断 s 与 t 是否同构：字符一一对应。"""
    if len(s) != len(t):
        return False
    s_to_t = {}
    t_to_s = {}
    for a, b in zip(s, t):
        if a in s_to_t and s_to_t[a] != b:
            return False
        if b in t_to_s and t_to_s[b] != a:
            return False
        s_to_t[a] = b
        t_to_s[b] = a
    return True
```

异位词分组把每个单词映射为排序串或 26 个计数元组，相同键归为一组。排序键每个单词 O(L log L)，计数键 O(L)；总时间 O(n·L log L)，空间 O(n·L)。

```python title="group_anagrams.py"
from collections import defaultdict


def group_anagrams(words):
    """把互为异位词的单词分到同一组。"""
    groups = defaultdict(list)
    for word in words:
        key = "".join(sorted(word))      # 排序后的字符串作键
        groups[key].append(word)
    return list(groups.values())
```

| 题目 | 键 | 值 | 复杂度 |
| --- | --- | --- | --- |
| 第一个只出现一次 | 字符 | 次数 | O(n) |
| 多数元素 | 元素 | 次数 | O(n) |
| 同构字符串 | 字符 | 映射字符 | O(n) |
| 异位词分组 | 排序串或计数元组 | 单词列表 | O(n·L log L) |

## 前缀和加哈希

连续子数组和是两个前缀和之差：`P[j] - P[i] = sum(nums[i:j])`。扫到前缀和 P 时，只需查之前出现过多少次 `P - k`。哈希把往前找配对降到 O(1)，整体 O(n)，不受元素正负影响。

```python title="subarray_sum.py"
from collections import defaultdict


def subarray_sum(nums, k):
    """统计和为 k 的连续子数组个数，元素可以是任意整数。"""
    prefix_count = defaultdict(int)
    prefix_count[0] = 1              # 空前缀，处理从头开始的子数组
    total = 0
    ans = 0
    for x in nums:
        total += x
        ans += prefix_count[total - k]
        prefix_count[total] += 1
    return ans
```

### 连续数组：0 和 1 数量相等

把 0 看成 -1、1 看成 1，问题变成「和为 0 的最长连续子数组」；记录每个前缀和最早出现的下标，再次遇到时更新长度。

```python title="find_max_length.py"
def find_max_length(nums):
    """求 0 和 1 数量相等的最长连续子数组长度。"""
    first = {0: -1}                  # 前缀和 -> 最早出现的下标
    total = 0
    best = 0
    for i, x in enumerate(nums):
        total += 1 if x == 1 else -1
        if total in first:
            best = max(best, i - first[total])
        else:
            first[total] = i
    return best
```

### 最长连续序列

把所有数放进集合。只从「前一个数不在集合里」的位置开始向后数，每个数最多被访问常数次，平均 O(n)。

```python title="longest_consecutive.py"
def longest_consecutive(nums):
    """元素可乱序，求最长连续序列长度，要求 O(n)。"""
    num_set = set(nums)
    best = 0
    for x in num_set:
        if x - 1 in num_set:
            continue                 # 只从连续段的起点开始数
        length = 1
        while x + length in num_set:
            length += 1
        best = max(best, length)
    return best
```

| 题目 | 键 | 值 | 初始化 | 目的 |
| --- | --- | --- | --- | --- |
| 和为 k 的子数组 | 前缀和 | 出现次数 | `{0: 1}` | 统计个数 |
| 0/1 等长最长子数组 | 前缀和 | 最早下标 | `{0: -1}` | 求最长长度 |
| 最长连续序列 | 元素本身 | 无（集合） | 空 | O(1) 查邻居 |

::: tip
前缀和加哈希的关键有三：键存前缀和，值存次数还是最早下标，初始值填 `{0: 1}` 还是 `{0: -1}`；写反会差一整个数组。
:::

## 设计题：LRU 与两个栈实现队列

### LRU 缓存

LRU 的 `get` 和 `put` 都要 O(1)：哈希表存「键 → 节点」负责定位，双向链表维护顺序，头部最新、尾部最旧；头尾哨兵让插删不用特判空链表。容量满时淘汰尾部节点并同步从哈希表删键。

```python title="lru_cache.py"
class Node:
    def __init__(self, key=0, value=0):
        self.key = key
        self.value = value
        self.prev = None
        self.next = None


class LRUCache:
    """哈希表 + 双向链表：哈希定位节点，链表维护最近使用顺序。"""

    def __init__(self, capacity):
        self.capacity = capacity
        self.cache = {}
        self.head = Node()        # 头哨兵，head 之后是最新使用的
        self.tail = Node()        # 尾哨兵，tail 之前是最久未用的
        self.head.next = self.tail
        self.tail.prev = self.head

    def _remove(self, node):
        node.prev.next = node.next
        node.next.prev = node.prev

    def _add_front(self, node):
        node.prev = self.head
        node.next = self.head.next
        node.next.prev = node
        self.head.next = node

    def get(self, key):
        if key not in self.cache:
            return -1
        node = self.cache[key]
        self._remove(node)
        self._add_front(node)
        return node.value

    def put(self, key, value):
        if key in self.cache:
            node = self.cache[key]
            node.value = value
            self._remove(node)
            self._add_front(node)
            return
        if len(self.cache) == self.capacity:
            oldest = self.tail.prev
            self._remove(oldest)
            del self.cache[oldest.key]
        node = Node(key, value)
        self.cache[key] = node
        self._add_front(node)
```

坑：容量至少为 1；更新已有键也要刷新顺序；淘汰时同步删哈希表；`get` 命中也要移到头部。`OrderedDict` 可用更短的代码实现同样逻辑。

### 两个栈实现队列

进队压入 `in_stack`；出队时若 `out_stack` 为空，把 `in_stack` 全部倒入再弹出。每个元素最多搬一次，均摊 O(1)，空间 O(n)。

```python title="queue_with_two_stacks.py"
class MyQueue:
    def __init__(self):
        self.in_stack = []
        self.out_stack = []

    def _pour(self):
        if not self.out_stack:
            while self.in_stack:
                self.out_stack.append(self.in_stack.pop())

    def push(self, x):
        self.in_stack.append(x)

    def pop(self):
        self._pour()
        return self.out_stack.pop()

    def peek(self):
        self._pour()
        return self.out_stack[-1]

    def empty(self):
        return not (self.in_stack or self.out_stack)
```

`_pour` 只在 `out_stack` 为空时倒一次；每次出队都倒，元素会被反复搬运，均摊分析失效。

## 哈希的安全边界

- **碰撞攻击**：攻击者构造大量散列值相同的键，让查找退化成 O(n)。Python 字符串哈希带随机种子；自定义哈希和 C++ 的 `std::hash` 没有这层保护，不可信输入要用随机化哈希或加盐。
- **不可哈希的键**：list、dict、set 不能作键；元组可作键但元素必须可哈希；需要集合作键时用 frozenset。自定义类要同时实现 `__hash__` 与 `__eq__`，哈希只依赖不可变字段。
- **浮点键**：`0.1 + 0.2 != 0.3`，用计算结果当键会查不到；金额用整数分，小数用 `Decimal` 或 `Fraction`。`NaN` 与自身不相等，不能作键；`-0.0` 与 `0.0` 会被当成同一个键。
- **类型混淆**：`1`、`1.0`、`True` 彼此相等且哈希相同，放进同一个 dict 会互相覆盖；不同语义的键加类型前缀或分开存放。

```python title="float_keys.py"
from decimal import Decimal

print(0.1 + 0.2 == 0.3)                    # False
lookup = {0.1 + 0.2: "sum"}
print(lookup.get(0.3))                     # None
print(Decimal("0.1") + Decimal("0.2") == Decimal("0.3"))   # True
```

::: danger
哈希表的最坏 O(n) 不只是理论：碰撞攻击能把一次查询放大成线性扫描。键来自外部输入时，别用弱散列函数或把超大对象整体作键。
:::

## 小结

- 哈希表平均 O(1) 依赖均匀散列与受控负载因子，最坏退化为 O(n)。
- 链地址法删除简单但缓存不友好；开放寻址缓存友好但负载因子必须小于 1，删除要留墓碑。
- 桶数翻倍让插入均摊 O(1)，预知规模提前 `reserve` 减少 rehash。
- Python 的 dict 保证插入顺序，键必须可哈希且相等对象哈希一致；set 不保证顺序。
- C++ 的 `map` 有序且 O(log n)，`unordered_map` 平均 O(1) 但无序，rehash 会让迭代器失效。
- 计数、同构、异位词分组都能用一次遍历加哈希完成；同构需要双向映射。
- 前缀和加哈希用差值找历史前缀处理负数数组；初始值与存下标或存次数要配套。
- 自定义哈希要防碰撞攻击，浮点键和不可哈希对象不要直接塞进容器。
