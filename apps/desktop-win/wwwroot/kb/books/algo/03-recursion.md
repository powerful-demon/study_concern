## 递归是什么

### 从阶乘开始

阶乘的数学定义天然是递归的：`n! = n × (n-1)!`，边界是 `0! = 1`。翻译成代码：

```python title="factorial.py"
def factorial(n):
    if n <= 1:
        return 1
    return n * factorial(n - 1)

print(factorial(5))   # 120
```

函数在执行到 `factorial(n - 1)` 时暂停，等子问题返回后，再乘上 `n` 继续。整个调用过程像一叠盘子：每层压上去，到边界后从最上面一层层取下。

### 递归三要素

写递归只需要回答三个问题：

1. **终止条件**：什么时候不用再往下调用，直接返回。
2. **本层做什么**：这一层负责计算什么、把什么传给下一层。
3. **返回值怎么用**：下一层的结果回来后，本层如何组合出答案。

以「计算数组和」为例：

```python title="sum_recursive.py"
def total(nums, i=0):
    if i == len(nums):        # 终止条件
        return 0
    return nums[i] + total(nums, i + 1)  # 本层 + 下一层
```

三要素缺一个，递归就会写错：缺终止条件会无限递归，缺本层逻辑结果不对，返回值没接住则白算。

::: note
递归不是「函数自己调用自己」这么简单，而是一种把大问题拆成同构小问题的建模方式。拆得对，代码只有几行；拆得不对，递归会变得比循环更难懂。
:::

## 调用栈与执行顺序

### 栈帧与回溯

每次函数调用都会在调用栈上压入一个栈帧，保存参数、局部变量和返回地址。递的过程是压栈，归的过程是弹栈。理解这一点，才能理解「递归返回后继续执行」的行为：

```python title="trace.py"
def walk(n):
    if n == 0:
        print("到达边界")
        return
    print(f"进入 {n}")
    walk(n - 1)
    print(f"离开 {n}")

walk(3)
```

输出顺序是 `进入 3 → 进入 2 → 进入 1 → 到达边界 → 离开 1 → 离开 2 → 离开 3`。`print(f"离开 {n}")` 写在递归调用之后，所以它按「归」的顺序执行。回溯算法正是利用这一点：进入时做选择，回来时撤销选择。

### 递归深度与栈溢出

调用栈的深度有限。Python 默认递归上限约 1000，超过就抛 `RecursionError`：

```python title="limit.py"
import sys

print(sys.getrecursionlimit())   # 1000

def down(n):
    if n == 0:
        return 0
    return down(n - 1)

down(1500)   # RecursionError: maximum recursion depth exceeded
```

处理办法有三种：

- 改写成迭代，用显式栈模拟。
- 调大 `sys.setrecursionlimit`，同时确认系统栈够用。
- 把递归改成尾递归形式（Python 不优化尾递归，作用有限）。

### 递归转迭代

递归转迭代的通用做法是用一个栈保存「还没处理完的状态」。以二叉树前序遍历为例：

```python title="preorder_iter.py"
def preorder(root):
    if root is None:
        return []
    out = []
    stack = [root]
    while stack:
        node = stack.pop()
        out.append(node.val)
        if node.right:
            stack.append(node.right)
        if node.left:
            stack.append(node.left)
    return out
```

先压右孩子再压左孩子，弹出时才是「根 → 左 → 右」。递归转迭代的关键，是把「函数调用栈」显式建出来。

## 递归树与重叠子问题

### 递归树

把递归调用画成树，每个节点是一次调用，子节点是它发起的调用。斐波那契的递归树长这样：

```text title="fib-tree.txt"
fib(5)
├── fib(4)
│   ├── fib(3)
│   │   ├── fib(2)
│   │   └── fib(1)
│   └── fib(2)
└── fib(3)
    ├── fib(2)
    └── fib(1)
```

可以看到 `fib(3)` 被算了两次，`fib(2)` 被算了三次。节点数随 n 指数增长，这就是为什么朴素递归是 `O(2^n)`。

### 记忆化

把算过的结果存起来，下次直接取：

```python title="memo_fib.py"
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

递归树被「剪」成一棵链，每个状态只算一次，复杂度降到 `O(n)`。记忆化搜索是动态规划的递归写法，适合状态转移直观、但递推顺序不好想的题。

::: tip
记忆化的键要能唯一确定一个子问题。只缓存 `n` 不够时，就缓存 `(i, j, k)` 这样的元组；键选错，缓存会给出错误答案。
:::

## 分治

### 分治三步

分治是递归的一种结构化用法：

1. **分解**：把问题拆成若干规模更小的同类子问题。
2. **解决**：递归求解子问题，规模足够小时直接返回。
3. **合并**：把子问题的解组合成原问题的解。

归并排序、快速排序、二分查找、大整数乘法、最近点对，都是分治。

### 归并排序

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

分解是「从中间切开」，合并是「两个有序数组合并」。每层合并的总代价是 `O(n)`，树高 `O(log n)`，总复杂度 `O(n log n)`，额外空间 `O(n)`。

### 快速选择

在无序数组里找第 k 小的元素，不需要完整排序。借用快排的分区，每次只递归进入包含目标的那一半：

```python title="quickselect.py"
import random

def quickselect(nums, k):
    if len(nums) == 1:
        return nums[0]
    pivot = random.choice(nums)
    left = [x for x in nums if x < pivot]
    mid = [x for x in nums if x == pivot]
    right = [x for x in nums if x > pivot]
    if k <= len(left):
        return quickselect(left, k)
    if k <= len(left) + len(mid):
        return pivot
    return quickselect(right, k - len(left) - len(mid))
```

平均复杂度 `O(n)`，最坏 `O(n²)`（每次分区极不均衡）。随机选基准能显著降低最坏情况出现的概率。

### 二分查找也是分治

二分每次把搜索区间缩小一半，只在其中一半继续，复杂度 `O(log n)`。它没有「合并」步骤，是分治的退化形式，但同样依赖「子问题与原问题同构」这个性质。

## 递推与自底向上

### 从递归到递推

递归是自顶向下：从 `f(n)` 出发，一路问到 `f(0)`。递推是自底向上：从 `f(0)` 开始，一步步算到 `f(n)`。两者可以互相转换：

```python title="fib_iter.py"
def fib(n):
    if n < 2:
        return n
    a, b = 0, 1
    for _ in range(2, n + 1):
        a, b = b, a + b
    return b
```

没有递归栈，空间 `O(1)`，也不会栈溢出。

### 斐波那契的四种写法

| 写法 | 时间 | 空间 | 特点 |
| --- | --- | --- | --- |
| 朴素递归 | `O(2^n)` | `O(n)` | 直观但重复计算 |
| 记忆化递归 | `O(n)` | `O(n)` | 自顶向下，状态直观 |
| 递推 | `O(n)` | `O(n)` 或 `O(1)` | 自底向上，无栈溢出 |
| 矩阵快速幂 | `O(log n)` | `O(1)` | 数学优化，适合超大 n |

### 遍历顺序

递推必须保证「用到的状态已经算过」。一维 DP 通常从小到大；二维 DP 可能按行、按列或按对角线；背包问题里 01 背包要倒序、完全背包要正序。顺序错了，结果就错了，这也是动态规划最容易踩的坑之一。

::: warn
递归改递推时，先确认依赖关系。`dp[i]` 依赖 `dp[i-1]` 就正序，依赖 `dp[i+1]` 就倒序；二维依赖左上角就按行优先。
:::

## 主定理与复杂度

### 三种情况

对 `T(n) = a·T(n/b) + f(n)`，令 `c = log_b a`：

- `f(n) = O(n^(c-ε))`：`T(n) = Θ(n^c)`
- `f(n) = Θ(n^c)`：`T(n) = Θ(n^c log n)`
- `f(n) = Ω(n^(c+ε))` 且满足正则条件：`T(n) = Θ(f(n))`

### 常见分治复杂度

| 算法 | 递归式 | 复杂度 |
| --- | --- | --- |
| 二分查找 | `T(n) = T(n/2) + O(1)` | `O(log n)` |
| 归并排序 | `T(n) = 2T(n/2) + O(n)` | `O(n log n)` |
| 快速排序（平均） | `T(n) = 2T(n/2) + O(n)` | `O(n log n)` |
| 快速选择（平均） | `T(n) = T(n/2) + O(n)` | `O(n)` |
| 二叉树遍历 | `T(n) = 2T(n/2) + O(1)` | `O(n)` |
| 大整数乘法（Karatsuba） | `T(n) = 3T(n/2) + O(n)` | `O(n^1.585)` |

## 递归的工程细节

### Python 的递归限制

Python 没有尾递归优化，递归深度受解释器栈限制。深搜、深递归的树、很长的链表，都容易触发 `RecursionError`。工程里优先写迭代；竞赛里可以调大限制，但要确认内存够用。

### 尾递归

尾递归指递归调用是函数的最后一个动作，理论上可以复用栈帧。Python 不支持这种优化，所以「写成尾递归」并不会减少栈深度。需要时改写成循环。

### 生成器递归

用 `yield` 可以惰性产生结果，适合遍历很大的树或组合空间：

```python title="walk_gen.py"
def walk(node):
    if node is None:
        return
    yield node.val
    yield from walk(node.left)
    yield from walk(node.right)
```

`yield from` 把子生成器的结果逐个转发，调用方用 `for x in walk(root)` 逐项消费，不需要一次性建出整个列表。

## 常见误区

- **忘了终止条件**：无限递归，最终栈溢出。
- **递归里修改共享状态**：多个分支互相污染，回溯时没恢复现场。
- **重复计算**：该记忆化没记忆化，指数级复杂度。
- **递归深度过大**：树退化成链、图的深搜，都会撞上限。
- **切片造成额外开销**：`nums[:mid]` 每次复制 `O(n)`，递归里频繁切片会让常数变大。

## 小结

- 递归三要素：终止条件、本层逻辑、返回值组合，缺一不可。
- 递是压栈、归是弹栈；写在递归调用之后的代码按「归」的顺序执行。
- 递归深度受栈限制，Python 默认约 1000，深递归要改迭代或调大限制。
- 递归树能直观看出重复计算，记忆化把指数级降到状态数级别。
- 分治三步：分解、解决、合并；归并排序与快速选择是典型代表。
- 递推是自底向上的递归，必须保证依赖的状态已经算过。
- 主定理用来估算分治复杂度，常见结果是 `O(log n)`、`O(n)`、`O(n log n)`。
- 递归转迭代的核心是显式维护一个栈，保存未完成的状态。
