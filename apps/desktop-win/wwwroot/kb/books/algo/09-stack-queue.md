## 栈与队列的接口

栈后进先出（LIFO），队列先进先出（FIFO）。Python 里用 `list` 当栈、`collections.deque` 当队列。

```python title="stack_queue_basic.py"
from collections import deque

stack = []                 # 栈：list 尾部入、尾部出
stack.append(1)
stack.append(2)
top = stack.pop()          # 2

queue = deque()            # 队列：尾部入、头部出
queue.append(1)
queue.append(2)
front = queue.popleft()    # 1

slow = [1, 2, 3, 4]
slow.pop(0)                # 删除头部，后面元素整体左移
print(top, front, len(queue))   # 2 1 1
```

`list.append` 与 `list.pop` 在尾部均摊 O(1)；`list.pop(0)` 删头部时后面元素整体左移，单次 O(n)，反复用是 O(n²)；`deque` 两端增删 O(1)，下标访问中间元素 O(n)。

::: tip 用对容器
栈用 `list`，队列用 `deque`。不要用 `list.pop(0)` 或 `list.insert(0, x)` 模拟队列。
:::

## 数组与链表两种实现

数组实现用连续内存，缓存友好，但扩容要搬元素。链表实现每节点单独分配、改指针即可，代价是额外指针。栈的链表实现用链表头当栈顶，push/pop 都是 O(1)；队列必须同时维护头尾指针，否则入队走到末尾是 O(n)。

```python title="linked_queue.py"
class Node:
    def __init__(self, val, next_node=None):
        self.val = val
        self.next = next_node


class LinkedQueue:
    def __init__(self):
        self.head = self.tail = None    # 队头出，队尾进

    def push(self, val):
        node = Node(val)
        if self.tail is None:
            self.head = self.tail = node
        else:
            self.tail.next = node
            self.tail = node

    def pop(self):
        if self.head is None:
            raise IndexError("empty queue")
        node = self.head
        self.head = node.next
        if self.head is None:
            self.tail = None
        return node.val
```

## 用两个栈实现队列

队列要头部出，栈只能看同一端。`in_stack` 管入，`out_stack` 管出：`out_stack` 空时把 `in_stack` 逐个倒过去。

```python title="two_stacks_queue.py"
class MyQueue:  # 两个栈模拟队列
    def __init__(self):
        self.in_stack = []
        self.out_stack = []

    def push(self, x):
        self.in_stack.append(x)

    def _move(self):
        if not self.out_stack:
            while self.in_stack:
                self.out_stack.append(self.in_stack.pop())

    def pop(self):
        self._move()
        return self.out_stack.pop()

    def peek(self):
        self._move()
        return self.out_stack[-1]

    def empty(self):
        return not self.in_stack and not self.out_stack
```

只在 `out_stack` 为空时倒栈。每个元素最多进 `in_stack` 一次、倒一次、出一次，均摊 O(1)，空间 O(n)。

## 用两个队列实现栈

队列只能头出，要让最后进的先出去，就在入队时调整顺序：主队列 `q1` 的队头始终是栈顶。新元素进 `q2`，再把 `q1` 全部搬到 `q2` 尾部，最后交换两个队列。

```python title="two_queues_stack.py"
from collections import deque


class MyStack:
    def __init__(self):
        self.q1 = deque()     # 主队列，队头是栈顶
        self.q2 = deque()     # 辅助队列

    def push(self, x):
        self.q2.append(x)
        while self.q1:
            self.q2.append(self.q1.popleft())
        self.q1, self.q2 = self.q2, self.q1

    def pop(self):
        return self.q1.popleft()

    def top(self):
        return self.q1[0]

    def empty(self):
        return not self.q1
```

push 是 O(n)，pop 和 top 是 O(1)。

## 括号匹配与最小栈

括号匹配：左括号压栈，右括号看栈顶是否配对，是则弹出，否则失败；扫完栈必须为空。空串有效，栈空遇右括号失败。O(n) 时间，O(n) 空间。

```python title="valid_brackets.py"
def is_valid(s):
    pairs = {")": "(", "]": "[", "}": "{"}
    stack = []
    for ch in s:
        if ch in "([{":
            stack.append(ch)
        else:
            if not stack or stack[-1] != pairs[ch]:
                return False        # 栈空或类型不匹配
            stack.pop()
    return not stack                 # 结束时不能有剩余左括号
```

最小栈用辅助栈同步记录「到当前元素为止的最小值」：压栈时新值小于等于辅助栈顶就压入，弹栈时若弹出的值等于辅助栈顶就同步弹出。

```python title="min_stack.py"
class MinStack:
    def __init__(self):
        self.data = []
        self.min_stack = []    # 栈顶始终是当前最小值

    def push(self, x):
        self.data.append(x)
        if not self.min_stack or x <= self.min_stack[-1]:
            self.min_stack.append(x)

    def pop(self):
        x = self.data.pop()
        if x == self.min_stack[-1]:
            self.min_stack.pop()
        return x

    def get_min(self):
        return self.min_stack[-1]
```

辅助栈用 `<=` 而不是 `<`：重复的最小值要各压一份，否则弹掉一个，最小值记录就没了。每个操作 O(1)，空间 O(n)。

## 表达式求值与有效字符串

逆波兰表达式：操作数入栈，遇运算符连弹两个数，先弹出的是右操作数，结果压回。除法截断按题目约定：Python 的 `int(a / b)` 向零截断，`//` 对负数是向下取整。最后剩一个元素。

```python title="eval_rpn.py"
def eval_rpn(tokens):
    stack = []
    ops = {
        "+": lambda a, b: a + b,
        "-": lambda a, b: a - b,
        "*": lambda a, b: a * b,
        "/": lambda a, b: int(a / b),   # 向零截断
    }
    for tok in tokens:
        if tok in ops:
            b = stack.pop()    # 先弹出右操作数
            a = stack.pop()
            stack.append(ops[tok](a, b))
        else:
            stack.append(int(tok))
    return stack[-1]
```

带通配符的有效字符串：`*` 可当左括号、右括号或空串。两个栈记左括号和星号的下标，右括号先配左括号、没有再配星号；扫完后剩余左括号必须能在右边找到星号。

```python title="valid_string.py"
def check_valid_string(s):
    left = []               # 左括号下标
    star = []               # 星号下标
    for i, ch in enumerate(s):
        if ch == "(":
            left.append(i)
        elif ch == "*":
            star.append(i)
        else:
            if left:
                left.pop()
            elif star:
                star.pop()
            else:
                return False
    while left and star:
        if left.pop() > star.pop():
            return False    # 星号必须在左括号右边
    return not left
```

## 单调栈：下一个更大元素（每日温度）

适用前提：数组静态，问每个位置左或右第一个更大、更小的元素或距离。栈存下标，对应值保持单调：新元素 i 到来时，把「第一个更大元素已出现」的栈顶弹出并当场写答案，再压入 i。每个下标进出一次，O(n) 时间、O(n) 空间。

```python title="daily_temperatures.py"
def daily_temperatures(temps):
    n = len(temps)
    ans = [0] * n
    stack = []        # 存下标，对应温度从栈底到栈顶非增
    for i, t in enumerate(temps):
        while stack and t > temps[stack[-1]]:
            j = stack.pop()
            ans[j] = i - j      # 弹出时结算
        stack.append(i)
    return ans
```

还留在栈里的位置没有更暖的日子，答案保持 0。`>` 是严格更高，改 `>=` 就是大于等于，相等的较早位置会在当前下标被结算。

::: key 进出栈时机与弹出时结算
单调栈循环只做两件事：新元素把能确定答案的栈顶弹出并写答案，再把新下标压入。最后留在栈里的元素，答案就是默认值。
:::

## 单调栈进阶：柱状图中最大矩形与接雨水

最大矩形：每根柱子为高，宽度由左右第一个更矮的柱子决定。单调递增栈存下标，当前柱更矮时弹栈顶 j，左边界是新栈顶下标加一（栈空则 0），右边界 i 减一。末尾补 0 哨兵保证全弹完。

```python title="largest_rectangle.py"
def largest_rectangle(heights):
    heights = heights + [0]          # 哨兵，保证全部弹出
    stack = []                       # 存下标，柱高单调递增
    best = 0
    for i, h in enumerate(heights):
        while stack and heights[stack[-1]] > h:
            j = stack.pop()
            left = stack[-1] + 1 if stack else 0
            best = max(best, heights[j] * (i - left))
        stack.append(i)
    return best
```

相等柱用 `>` 保留先来的并仍正确，改 `>=` 也行但语义变了。时间 O(n)，空间 O(n)。

接雨水：栈高度递减，遇到更高柱 i 先弹坑底 bottom，新栈顶 left 是左墙、i 是右墙。本层水量 = `(i-left-1) * (min(左墙,右墙)-坑底)`。栈空就没左墙，break。每柱进出一次，O(n)。

```python title="trap_rain.py"
def trap(height):
    stack = []           # 存下标，高度单调递减
    water = 0
    for i, h in enumerate(height):
        while stack and height[stack[-1]] < h:
            bottom = stack.pop()
            if not stack:
                break
            left = stack[-1]
            width = i - left - 1
            depth = min(height[left], h) - height[bottom]
            water += width * depth
        stack.append(i)
    return water
```

## 单调队列：滑动窗口最大值

适用前提：滑动窗口内动态取最值。`deque` 存下标，求最大时让值从队头到队尾递减：入队前从队尾弹掉所有不大于它的元素（又旧又小，不可能再当最大），队头过期就弹出。每下标最多进出一次，O(n)。

```python title="sliding_window_max.py"
from collections import deque


def max_sliding_window(nums, k):
    dq = deque()          # 存下标，对应值单调递减
    ans = []
    for i, x in enumerate(nums):
        while dq and nums[dq[-1]] <= x:
            dq.pop()      # 新元素更大或相等，旧元素作废
        dq.append(i)
        if dq[0] <= i - k:
            dq.popleft()  # 队头已经滑出窗口
        if i >= k - 1:
            ans.append(nums[dq[0]])
    return ans
```

存下标不存值，才能判断过期。相等时用 `<=` 弹旧元素、队内下标最新；用 `<` 也对。要求 1 <= k <= n。

## 限制区间的最大值

受约束区间最值也用它。例：长度不超过 k 的非空连续子数组最大和。前缀和 `prefix` 下，`[i, j]` 的和是 `prefix[j] - prefix[i]`；固定 j，在 `i ∈ [j-k, j-1]` 找最小前缀和。

```python title="max_sum_at_most_k.py"
from collections import deque


def max_sum_at_most_k(nums, k):
    prefix = [0]
    for x in nums:
        prefix.append(prefix[-1] + x)
    dq = deque([0])          # 存前缀下标，前缀和递增
    best = float("-inf")
    for j in range(1, len(prefix)):
        while dq and dq[0] < j - k:
            dq.popleft()     # 左端点过早，移出窗口
        best = max(best, prefix[j] - prefix[dq[0]])
        while dq and prefix[dq[-1]] >= prefix[j]:
            dq.pop()         # 丢掉比当前前缀和更大的
        dq.append(j)
    return best
```

`best` 初始负无穷表示不允许空数组。k 要为正。O(n) 时间，O(n) 空间。

## 优先队列接口预览

普通队列按入队先后出队，优先队列每次弹出优先级最高（最小或最大）的元素。标准实现是二叉堆：取最值 O(1)，插入删除 O(log n)，建堆 O(n)。Python 的 `heapq` 只有函数，默认最小堆，最大堆存相反数。见第 11 章。

```python title="heapq_preview.py"
import heapq

heap = [5, 1, 3]
heapq.heapify(heap)             # 原地变最小堆，O(n)
heapq.heappush(heap, 2)         # 插入，O(log n)
smallest = heapq.heappop(heap)  # 弹出最小，1
# 普通队列按入队顺序出队；优先队列按优先级（这里是值）出队
```

`heapq` 只保证堆顶最值，其余位置无序。

## 结构对比与常见坑

| 结构 | 入 | 出 | 取最值 | 典型场景 |
| --- | --- | --- | --- | --- |
| `list` 栈 | O(1) | O(1) | 栈顶 O(1) | 括号、单调栈 |
| `deque` 队列 | O(1) | O(1) | 队头 O(1) | BFS、层序遍历 |
| 单调栈 | 均摊 O(1) | 均摊 O(1) | 依赖比较 | 下一个更大元素 |
| 单调队列 | 均摊 O(1) | 均摊 O(1) | 队头 O(1) | 滑动窗口最值 |

- **空结构弹出**：空栈、空队列直接 `pop` 或 `peek` 会抛异常，先判空；辅助栈也要和数据栈一起判空。
- **栈深度与递归深度**：单调栈最坏存 n 个下标，空间 O(n)；递归遍历的深度过大会撞 Python 的递归上限，要改迭代或调高。
- **相等元素的处理**：`>` 和 `>=` 决定严格还是非严格，也决定相等元素何时弹出；接雨水、最大矩形都要按题目定义选定一种。
- **单调队列存下标**：存值无法判断过期，存下标才能在 `dq[0] <= i - k` 时出队。

## 小结

- 栈后进先出、队列先进先出；`list` 做栈、`deque` 做队列，`list.pop(0)` 是 O(n)。
- 两个栈模拟队列均摊 O(1)；两个队列模拟栈入栈 O(n)。
- 括号匹配、最小栈、逆波兰求值和有效字符串题，都是栈的应用。
- 单调栈弹出时结算，每个下标最多进出一次，总时间 O(n)。
- 最大矩形、接雨水都用弹出的左右边界算贡献，差别在面积还是体积。
- 单调队列存下标、维持单调，队头过期即弹出，用于窗口最值。
- `heapq` 是最小堆，插入删除 O(log n)，与普通队列的区别是出队按优先级。
- 主要坑：空结构弹出、相等元素处理、栈深度与递归深度、忘记存下标。
