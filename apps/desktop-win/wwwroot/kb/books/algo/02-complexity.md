## 为什么需要复杂度

### 一台机器上的两次运行

同一份数据，两种写法，耗时可能差几百倍。比如判断数组里有没有重复元素：

```python title="has_dup_slow.py"
def has_dup_slow(nums):
    for i in range(len(nums)):
        for j in range(i + 1, len(nums)):
            if nums[i] == nums[j]:
                return True
    return False
```

```python title="has_dup_fast.py"
def has_dup_fast(nums):
    seen = set()
    for x in nums:
        if x in seen:
            return True
        seen.add(x)
    return False
```

第一段在 10 万个元素时最坏比较约 50 亿次，第二段只扫一遍。两段代码都对，差别在于「输入变大时，工作量怎么增长」。复杂度就是描述这个增长的尺子。

### 增长趋势比绝对耗时可靠

同一段代码在不同的机器、不同的语言、不同的编译器下，绝对耗时能差十倍以上，但「输入翻倍，工作量翻几倍」这件事基本稳定。所以分析算法时，只关心最高阶项，忽略常数系数和低阶项。

`3n² + 5n + 100` 记为 `O(n²)`，因为 n 很大时 `n²` 占绝对主导。这个简化不是偷懒，而是为了抓住主要矛盾：当 n 从 1000 涨到 10000，`n²` 部分涨了 100 倍，常数再小也救不回来。

## 大 O、Ω 与 Θ

### 三种记号

- `O(f(n))`：上界，表示「最坏不超过这个量级」。平时说得最多的是它。
- `Ω(f(n))`：下界，表示「至少需要这么多」。
- `Θ(f(n))`：紧确界，上下界同阶，表示「就是这一档」。

工程和面试里说「复杂度是 O(n log n)」，通常指的是最坏情况的上界；如果算法有最好、最坏、平均三种情况，要分开说。快速排序最坏 `O(n²)`、平均 `O(n log n)`，就是一个典型例子。

### 常见量级与增长曲线

按增长速度从慢到快排列：

| 量级 | 名称 | n = 10 | n = 100 | n = 1000 | 典型来源 |
| --- | --- | --- | --- | --- | --- |
| `O(1)` | 常数 | 1 | 1 | 1 | 数组下标、哈希查找 |
| `O(log n)` | 对数 | 3 | 7 | 10 | 二分、平衡树 |
| `O(n)` | 线性 | 10 | 100 | 1000 | 一次遍历 |
| `O(n log n)` | 线性对数 | 33 | 664 | 9966 | 排序、分治 |
| `O(n²)` | 平方 | 100 | 10^4 | 10^6 | 双重循环 |
| `O(n³)` | 立方 | 1000 | 10^6 | 10^9 | 三重循环、Floyd |
| `O(2^n)` | 指数 | 1024 | 1.3×10^30 | 不可行 | 子集枚举 |
| `O(n!)` | 阶乘 | 3.6×10^6 | 不可行 | 不可行 | 全排列 |

### 忽略常数与低阶项

下面三段代码都是 `O(n)`，但实际耗时可能差几倍：

```python title="same_order.py"
def sum_a(nums):
    total = 0
    for x in nums:
        total += x
    return total

def sum_b(nums):
    return sum(nums)

def sum_c(nums):
    total = 0
    for x in nums:
        total += x * 2 - x
    return total
```

`sum_b` 走的是 C 层循环，常数最小；`sum_c` 每个元素多做两次运算，常数更大。复杂度相同不代表速度相同，常数在 n 不大时同样重要。

## 怎么数循环

### 单层循环

循环次数直接决定量级。下面两段都是 `O(n)`：

```python title="single_loop.py"
def count_even(nums):
    count = 0
    for x in nums:
        if x % 2 == 0:
            count += 1
    return count

def count_even_step(nums):
    count = 0
    for i in range(0, len(nums), 2):
        count += 1
    return count
```

第二段步长为 2，循环 `n/2` 次，仍然是 `O(n)`，常数减半。

### 嵌套循环

两层独立循环是 `O(n²)`；如果内层依赖外层，要具体算：

```python title="nested_loop.py"
def pairs(nums):
    total = 0
    for i in range(len(nums)):
        for j in range(i + 1, len(nums)):
            total += nums[i] * nums[j]
    return total
```

内层执行次数是 `(n-1) + (n-2) + ... + 1 = n(n-1)/2`，仍是 `O(n²)`。

```python title="dependent_loop.py"
def halves(n):
    total = 0
    for i in range(n):
        j = 1
        while j < n:
            total += 1
            j *= 2
    return total
```

外层 n 次，内层从 1 倍增到 n 共 `log₂n` 次，总共 `O(n log n)`。看到「每次翻倍」或「每次减半」，就要想到对数。

### 循环边界不是 n 的情况

```python title="sqrt_loop.py"
def count_primes(n):
    count = 0
    for x in range(2, n):
        is_prime = True
        d = 2
        while d * d <= x:
            if x % d == 0:
                is_prime = False
                break
            d += 1
        if is_prime:
            count += 1
    return count
```

内层只试到 `√x`，单次判断是 `O(√x)`，总体约 `O(n√n)`。边界里的 `d * d <= x` 直接影响复杂度，读代码时要特别留意。

## 递归的复杂度

### 递归树

递归的复杂度等于「递归树上所有节点的总工作量」。以归并排序为例，每一层合并的总代价是 `O(n)`，树高 `O(log n)`，所以总复杂度 `O(n log n)`。

```python title="merge_sort.py"
def merge_sort(nums):
    if len(nums) <= 1:
        return nums
    mid = len(nums) // 2
    left = merge_sort(nums[:mid])
    right = merge_sort(nums[mid:])
    return merge(left, right)

def merge(a, b):
    out = []
    i = j = 0
    while i < len(a) and j < len(b):
        if a[i] <= b[j]:
            out.append(a[i])
            i += 1
        else:
            out.append(b[j])
            j += 1
    out.extend(a[i:])
    out.extend(b[j:])
    return out
```

### 主定理

对形如 `T(n) = a·T(n/b) + f(n)` 的递归，比较 `f(n)` 和 `n^(log_b a)`：

- `f(n)` 更小：`T(n) = Θ(n^(log_b a))`
- 两者同阶：`T(n) = Θ(n^(log_b a) · log n)`
- `f(n)` 更大且满足正则条件：`T(n) = Θ(f(n))`

归并排序是 `T(n) = 2T(n/2) + O(n)`，`log₂2 = 1`，与 `f(n)=O(n)` 同阶，得 `O(n log n)`。

### 记忆化之后

同一个递归，加缓存前后的复杂度可能差一个量级：

```python title="fib_memo.py"
def fib(n):
    if n < 2:
        return n
    return fib(n - 1) + fib(n - 2)
```

未记忆化时递归树有 `2^n` 个节点，`O(2^n)`。加缓存后每个状态只算一次：

```python title="fib_memo2.py"
def fib(n, memo=None):
    if memo is None:
        memo = {}
    if n < 2:
        return n
    if n in memo:
        return memo[n]
    memo[n] = fib(n - 1, memo) + fib(n - 2, memo)
    return memo[n]
```

复杂度变成 `O(n)`，代价是 `O(n)` 的空间。记忆化的本质是用空间换掉重复计算。

## 均摊分析

### 动态数组扩容

Python 的 `list` 在容量不够时会扩容。单次扩容要把旧元素全部搬走，是 `O(n)`，但扩容不是每次都发生：

- 容量按倍数增长，n 次追加的总搬运量是 `n + n/2 + n/4 + ... < 2n`。
- 均摊到每次追加，代价是 `O(1)`。

所以 `list.append` 的均摊复杂度是 `O(1)`，最坏单次 `O(n)`。说复杂度时要区分「单次最坏」和「均摊」。

### 单调栈的均摊

单调栈看起来有嵌套的 while，但每个元素最多进栈一次、出栈一次，总操作数是 `O(n)`。判断这类代码不能只数循环层数，要看每个元素被处理的次数。

```python title="mono_stack.py"
def next_greater(nums):
    res = [-1] * len(nums)
    stack = []
    for i, x in enumerate(nums):
        while stack and nums[stack[-1]] < x:
            res[stack.pop()] = x
        stack.append(i)
    return res
```

## 空间复杂度

### 额外空间与递归栈

空间复杂度只算「随输入规模增长的额外空间」，不计输入本身。递归的调用栈要单独算：深度为 n 的递归，哪怕函数体里没有数组，空间也是 `O(n)`。

```python title="space_examples.py"
def reverse_in_place(nums):
    # O(1) 额外空间：两个指针原地交换
    i, j = 0, len(nums) - 1
    while i < j:
        nums[i], nums[j] = nums[j], nums[i]
        i += 1
        j -= 1

def reverse_copy(nums):
    # O(n) 额外空间：新建一个等长数组
    out = []
    for i in range(len(nums) - 1, -1, -1):
        out.append(nums[i])
    return out
```

### 常见空间量级

| 量级 | 例子 |
| --- | --- |
| `O(1)` | 原地交换、几个计数器 |
| `O(log n)` | 二分递归栈、平衡树高度 |
| `O(n)` | 哈希表、等长数组、深度为 n 的递归栈 |
| `O(n²)` | 二维 DP 表、邻接矩阵 |
| `O(2^n)` | 状压 DP 的状态数组 |

## 用数据范围反推算法

### 一秒能做什么

经验值：C++ 每秒约 `10^8` 次简单操作，Python 约 `10^7` 次。这个数字受实现方式影响很大，只用来做数量级判断。

### 常见 n 与可接受复杂度对照

| n 的范围 | 可接受复杂度 | 常见算法 |
| --- | --- | --- |
| `n ≤ 10` | `O(n!)`、`O(2^n)` | 全排列、暴力枚举 |
| `n ≤ 20` | `O(2^n)`、`O(n·2^n)` | 状压 DP、子集枚举 |
| `n ≤ 100` | `O(n³)` | Floyd、区间 DP |
| `n ≤ 1000` | `O(n²)` | 双重循环、LCS |
| `n ≤ 10^5` | `O(n log n)` | 排序、二分、堆 |
| `n ≤ 10^6` | `O(n)` | 一次遍历、前缀和 |
| `n > 10^7` | `O(log n)`、`O(1)` | 数学公式、哈希 |

这张表反过来用最有效：拿到题目先看数据范围，直接排除掉不可能过的复杂度，再在剩下的算法里选。

## 常数与剪枝的现实影响

### 常数从哪来

- 语言与解释器：Python 的循环比 C 慢几十倍。
- 数据结构：哈希表的常数比数组大，但比链表小。
- 函数调用：递归调用有额外开销。
- 内存访问：缓存不友好的访问模式（链表、随机跳转）会显著变慢。

### 复杂度对但过不了

`O(n log n)` 的 Python 实现，在 `n = 10^6` 时可能要几秒，而同样复杂度的 C++ 只要零点几秒。工程里遇到这种情况，优先考虑：

1. 换更快的实现方式（内置函数、批量操作）。
2. 用 NumPy 等底层库。
3. 换语言或写扩展。
4. 重新审视算法本身，看看能不能降一个量级。

::: warn
不要用「复杂度一样」安慰自己。常数、缓存、解释器开销都会影响实际耗时，能过和不能过之间往往就差这些细节。
:::

## 常见误区

- **只看循环层数**：两层循环不一定是 `O(n²)`，内层边界依赖外层时要具体算。
- **把均摊当最坏**：`append` 均摊 `O(1)`，但单次可能 `O(n)`；实时系统里要按最坏算。
- **忽略递归栈空间**：深度递归的 `O(n)` 空间常被漏算，导致内存超限。
- **用平均情况掩盖最坏情况**：哈希表平均 `O(1)`，最坏 `O(n)`；快排最坏 `O(n²)`。
- **忘了常数**：同复杂度下，Python 与 C++ 能差一个数量级。

## 小结

- 复杂度描述增长趋势，只保留最高阶项，忽略常数与低阶项。
- `O` 是上界，`Ω` 是下界，`Θ` 是紧确界；有最好/最坏/平均之分时要分开说。
- 数循环看次数与边界；看到「翻倍」「减半」就想到对数。
- 递归复杂度看递归树的总工作量，主定理用来处理 `T(n)=aT(n/b)+f(n)`。
- 记忆化把指数级递归降到状态数级别，代价是额外空间。
- 均摊分析看总代价平摊到每次操作，动态数组扩容是典型例子。
- 空间要算额外空间和递归栈；二维 DP 是 `O(n²)`。
- 用数据范围反推可接受复杂度，是最实用的估算技巧。
