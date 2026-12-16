## 完全二叉树与堆序性质

完全二叉树除最后一层外每层都满，最后一层的节点都靠左。它用数组按层序存放时中间没有空位，下标关系固定：0 开始，父节点 `(i-1)//2`，左孩子 `2i+1`，右孩子 `2i+2`；1 开始则是 `i//2`、`2i`、`2i+1`。堆序性质指小根堆里每个节点都不大于它的两个孩子（大根堆反过来）。堆顶是最值，但整个数组并不有序。

```python title="heap_index.py"
heap = [1, 3, 2, 7, 4, 5, 6]       # 一个合法的小根堆
n = len(heap)

for i in range(n):
    for child in (2 * i + 1, 2 * i + 2):
        if child < n:
            assert heap[i] <= heap[child]      # 堆序：父不大于子

print(heap[0], heap[(n - 2) // 2])      # 1 2
```

::: key 堆序只约束父子
堆只保证「每个父节点都不大于（或不小于）两个孩子」，并不保证整体有序。要取最值就用堆顶，要完整排序需要反复弹出或直接排序。
:::

## 上浮与下沉

插入时把新元素放到数组末尾，与父节点比较，不满足堆序就交换并继续向上，叫上浮 sift-up，最多走 log n 层。弹出堆顶时把最后一个元素搬到堆顶、删掉末尾，再与较小的孩子交换并继续向下，叫下沉 sift-down。取堆顶 O(1)，插入和弹出都是 O(log n)。

```python title="heap_manual.py"
def sift_up(a, i):      # 上浮：和父节点比较
    while i > 0:
        p = (i - 1) // 2
        if a[p] <= a[i]:
            break
        a[p], a[i] = a[i], a[p]
        i = p


def sift_down(a, i):    # 下沉：和较小孩子交换
    n = len(a)
    while True:
        small, l, r = i, 2 * i + 1, 2 * i + 2
        if l < n and a[l] < a[small]:
            small = l
        if r < n and a[r] < a[small]:
            small = r
        if small == i:
            return
        a[i], a[small] = a[small], a[i]
        i = small


def heap_push(a, x):
    a.append(x)
    sift_up(a, len(a) - 1)


def heap_pop(a):
    top, last = a[0], a.pop()
    if a:
        a[0] = last
        sift_down(a, 0)
    return top
```

## heapq 的接口

Python 的 `heapq` 只操作普通 list：`heapify` 原地线性建堆，`heappush` 和 `heappop` 是 O(log n)，`heap[0]` 查看堆顶 O(1)，`heapreplace` 是弹出堆顶再压入。`heapq` 是最小堆，最大堆把数存成负数，取出后再取负。

```python title="heapq_demo.py"
import heapq

h = [5, 1, 4]
heapq.heapify(h)                 # 原地建最小堆，O(n)
heapq.heappush(h, 2)
print(h[0], heapq.heappop(h))    # 1 1

max_h = [-3, -1, -2]             # 最大堆：所有数取负
heapq.heapify(max_h)
print(-heapq.heappop(max_h))     # 3

heapq.heapreplace(h, 9)          # 弹出堆顶再压入，一步完成
```

元组比较先比第一个字段，优先级相同就比第二个；任务本身不能比较或不想比较时，可以加一个自增序号当 tie-break。序号还顺带保证同优先级先进先出：

```python title="task_queue.py"
import heapq
import itertools

seq = itertools.count()
pq = []
for name, priority in [("低", 3), ("高", 1), ("中", 2), ("高", 1)]:
    heapq.heappush(pq, (priority, next(seq), name))

order = [heapq.heappop(pq)[2] for _ in range(len(pq))]
print(order)    # ['高', '高', '中', '低']
```

## 线性建堆为什么是 O(n)

线性建堆把数组直接看作完全二叉树，从最后一个非叶节点开始往前，对每个节点做一次 sift-down。它总代价是 O(n) 而不是 O(n log n)：树里一半的节点是叶子，完全不做事；四分之一节点最多下沉一层；八分之一最多两层。求和 `n/2*0 + n/4*1 + n/8*2 + ...` 收敛到 2n，深层的节点数按指数减少，把高度乘上去的总和仍然有界。

```python title="build_heap_linear.py"
def sift_down(a, i, n):
    while True:
        small, l, r = i, 2 * i + 1, 2 * i + 2
        if l < n and a[l] < a[small]:
            small = l
        if r < n and a[r] < a[small]:
            small = r
        if small == i:
            return
        a[i], a[small] = a[small], a[i]
        i = small


def build_heap(a):
    n = len(a)
    for i in range(n // 2 - 1, -1, -1):
        sift_down(a, i, n)        # 从最后一个非叶节点倒着下沉
    return a


print(build_heap([5, 3, 8, 1, 9, 2, 7]))   # [1, 3, 2, 5, 9, 8, 7]
```

把 n 个元素逐个 `heappush` 是 O(n log n)；先把数组放好再 `heapify` 才是 O(n)。两者的结果都是合法堆，但复杂度和常数不同。

## 堆排序

堆排序：先线性建一个大根堆；重复 n-1 次，把堆顶（最大值）与当前末尾交换，堆大小减一，再对新堆顶 sift-down。它是原地 O(1) 额外空间、时间 O(n log n)（建堆 O(n) 加 n 次 O(log n)），而且不稳定：交换会把相等元素的相对顺序打乱。

```python title="heap_sort.py"
def heap_sort(nums):
    n = len(nums)

    def sift_down(i, end):
        while True:
            big, l, r = i, 2 * i + 1, 2 * i + 2
            if l < end and nums[l] > nums[big]:
                big = l
            if r < end and nums[r] > nums[big]:
                big = r
            if big == i:
                return
            nums[i], nums[big] = nums[big], nums[i]
            i = big

    for i in range(n // 2 - 1, -1, -1):   # 原地建大根堆
        sift_down(i, n)
    for end in range(n - 1, 0, -1):
        nums[0], nums[end] = nums[end], nums[0]
        sift_down(0, end)
    return nums


print(heap_sort([4, 6, 2, 8, 1]))    # [1, 2, 4, 6, 8]
```

## TopK：最小堆与快速选择

求前 k 大用大小 k 的最小堆：遍历数组，堆没满直接入，满了就与堆顶比较，大于堆顶才替换。时间 O(n log k)，空间 O(k)，天然适合数据流。快速选择是另一个思路：随机选枢轴做一次划分，只递归进入答案所在的一侧，平均 O(n)，最坏 O(n²)，额外空间 O(1)，但会改动数组且不能用于流。

```python title="top_k_heap.py"
import heapq


def top_k_largest(nums, k):
    if k <= 0:
        return []
    heap = []                     # 维护当前最大的 k 个
    for x in nums:
        if len(heap) < k:
            heapq.heappush(heap, x)
        elif x > heap[0]:
            heapq.heapreplace(heap, x)
    return sorted(heap, reverse=True)
```

```python title="quickselect.py"
import random


def quickselect(nums, k):
    # 返回升序第 k 小（k 从 1 开始）的元素
    target = k - 1
    left, right = 0, len(nums) - 1
    while left <= right:
        p = random.randint(left, right)
        nums[p], nums[right] = nums[right], nums[p]
        pivot = nums[right]
        store = left
        for i in range(left, right):
            if nums[i] < pivot:
                nums[store], nums[i] = nums[i], nums[store]
                store += 1
        nums[store], nums[right] = nums[right], nums[store]
        if store == target:
            return nums[store]
        if store < target:
            left = store + 1
        else:
            right = store - 1
    raise ValueError("k out of range")
```

| 方法 | 时间 | 额外空间 | 适用场景 |
| --- | --- | --- | --- |
| 排序后取前 k | O(n log n) | O(n) | 一次性、图省事 |
| 大小 k 的最小堆 | O(n log k) | O(k) | 数据流、k 很小 |
| 快速选择 | 平均 O(n)，最坏 O(n²) | O(1) | 一次性、可改数组 |

::: tip 堆和快速选择怎么选
数据一个个来、随时要回答，就用堆；数组都在手里、只要能算最终答案，用快速选择更快。要求稳定或对最坏情况敏感，回到排序。
:::

## 多路归并

合并 K 个有序序列用堆做多路归并：堆里放每一路的当前元素，每次弹出全局最小接到结果后面，再压入该路的下一项。总时间 O(N log K)（N 是总元素数），空间 O(K)。链表版的三元组里第二项是路号，用来做 tie-break，因为节点对象无法比较。

```python title="merge_k_lists.py"
import heapq


class ListNode:
    def __init__(self, val=0, next=None):
        self.val = val
        self.next = next


def merge_k_lists(lists):        # 每路当前节点入堆
    heap = []
    for i, node in enumerate(lists):
        if node:
            heapq.heappush(heap, (node.val, i, node))
    dummy = tail = ListNode()
    while heap:
        _, i, node = heapq.heappop(heap)
        tail.next = node
        tail = node
        if node.next:
            heapq.heappush(heap, (node.next.val, i, node.next))
    return dummy.next
```

```python title="merge_k_arrays.py"
import heapq


def merge_k_arrays(arrays):      # 每路当前值入堆
    heap = []
    for i, arr in enumerate(arrays):
        if arr:
            heapq.heappush(heap, (arr[0], i, 0))
    res = []
    while heap:
        val, i, j = heapq.heappop(heap)
        res.append(val)
        if j + 1 < len(arrays[i]):
            heapq.heappush(heap, (arrays[i][j + 1], i, j + 1))
    return res


print(merge_k_arrays([[1, 4], [2, 3], [5]]))   # [1, 2, 3, 4, 5]
```

## 双堆：数据流的中位数

数据流中位数用两个堆：`low` 是大根堆（存负值），放较小的一半；`high` 是小根堆，放较大的一半。保持 `low` 的最大值不大于 `high` 的最小值，且 `len(low)` 等于 `len(high)` 或多 1。新数先入 `low`，把 `low` 顶弹出压入 `high`，再按两个堆的大小差搬回来。每次插入 O(log n)，读中位数 O(1)。

```python title="median_finder.py"
import heapq


class MedianFinder:
    def __init__(self):
        self.low = []      # 大根堆（存负值），较小的一半
        self.high = []     # 小根堆，较大的一半

    def add_num(self, num):
        heapq.heappush(self.low, -num)
        heapq.heappush(self.high, -heapq.heappop(self.low))
        if len(self.high) > len(self.low):
            heapq.heappush(self.low, -heapq.heappop(self.high))

    def find_median(self):
        if len(self.low) > len(self.high):
            return -self.low[0]
        return (-self.low[0] + self.high[0]) / 2
```

## 优先队列在哪里出现

优先队列是许多算法的公共零件：Dijkstra 每次从未确定的节点中取距离最小者（第 13 章）；任务调度按优先级取下一个任务（第 16 章）；Huffman 编码每次合并频次最小的两个节点（第 16 章）；本章的多路归并也用它。共同点是「动态集合里反复取最值」，这正是堆的强项。

## 常见坑

- **heapq 只能比较同类型**：整数和字符串比较会抛 TypeError；放进堆里的元素必须能两两比较。
- **元组比较的 tie-break**：`(优先级, 任务)` 在优先级相同时会比较任务对象，不可比较或会破坏先进先出；加一个自增序号当第二项。
- **惰性删除**：heapq 不能改堆内元素的键。做法是直接压入新值，弹出时用 `if d > dist[node]: continue` 跳过过期项（Dijkstra 常见写法，第 13 章）。
- **heappop 前不判空**：空堆弹开会抛 IndexError，循环前先判 `while heap:`。
- **下标关系错位**：0 开始的父是 `(i-1)//2`，1 开始是 `i//2`；别把两套公式混着用。
- **建堆写成逐个 heappush**：那是 O(n log n)；原数组建堆用 heapify 才是 O(n)。
- **最大堆忘记取负**：heapq 是最小堆，存 `-x` 后弹出再取负，0 没有影响。

## 小结

- 完全二叉树用数组存，父 `(i-1)//2`，左 `2i+1`，右 `2i+2`；堆序只约束父子，堆顶最值。
- sift-up 用于插入，sift-down 用于弹出，都是沿一条路径走 O(log n)。
- heapq 是最小堆，heappush、heappop 是 O(log n)；最大堆存负数。
- 线性建堆从最后一个非叶节点倒着 sift-down，总代价 O(n)。
- 堆排序原地、不稳定、O(n log n)；TopK 用大小 k 的最小堆，或平均 O(n) 的快速选择。
- 多路归并用 (值, 路号) 的堆，O(N log K)；数据流中位数用一大一小两个堆。
- 优先队列是 Dijkstra、任务调度、Huffman 的公共零件。
- 常见坑：同类型比较、元组 tie-break、惰性删除 `d > dist[node]`、下标混用。
