## 排序在解决什么问题

### 为什么排序这么重要

排序是很多算法的前置步骤：二分查找要求有序，双指针去重要求有序，区间调度按结束时间排序后才能贪心，Kruskal 要先按边权排序。排序本身也是分治、堆、比较器设计的综合练习。

### 比较排序的下界

只通过「比较两个元素」来排序的算法，最坏情况至少需要 `Ω(n log n)` 次比较。原因是 n 个元素有 `n!` 种排列，每次比较最多把可能性减半，决策树高度至少 `log₂(n!) ≈ n log n`。

这意味着：归并、快排、堆排已经到顶了，想更快只能利用「元素本身的性质」，比如整数范围有限时用计数排序。

## 平方级排序

### 冒泡排序

相邻两个元素比较，逆序就交换。每一轮把当前最大值「冒」到末尾：

```python title="bubble_sort.py"
def bubble_sort(nums):
    n = len(nums)
    for i in range(n - 1):
        swapped = False
        for j in range(n - 1 - i):
            if nums[j] > nums[j + 1]:
                nums[j], nums[j + 1] = nums[j + 1], nums[j]
                swapped = True
        if not swapped:      # 已经有序，提前结束
            break
    return nums
```

最好情况（已有序）`O(n)`，最坏和平均 `O(n²)`，空间 `O(1)`，稳定。`swapped` 标记是唯一值得保留的优化。

### 选择排序

每一轮从未排序区间里选出最小值，放到已排序区间的末尾：

```python title="selection_sort.py"
def selection_sort(nums):
    n = len(nums)
    for i in range(n - 1):
        k = i
        for j in range(i + 1, n):
            if nums[j] < nums[k]:
                k = j
        nums[i], nums[k] = nums[k], nums[i]
    return nums
```

无论输入如何都是 `O(n²)` 次比较，交换次数最多 `n-1` 次。不稳定：交换会把相同元素的相对顺序打乱。

### 插入排序

把当前元素插入到前面已排序部分的正确位置，像整理扑克牌：

```python title="insertion_sort.py"
def insertion_sort(nums):
    for i in range(1, len(nums)):
        cur = nums[i]
        j = i - 1
        while j >= 0 and nums[j] > cur:
            nums[j + 1] = nums[j]
            j -= 1
        nums[j + 1] = cur
    return nums
```

最好 `O(n)`，最坏 `O(n²)`，稳定，常数小。**小数组上插入排序往往比快排更快**，所以很多标准库在子数组长度小于阈值时切换成插入排序。

### 希尔排序

插入排序的改进版：先按较大间隔分组做插入排序，再逐步缩小间隔，最后做一次普通插入排序。间隔序列影响复杂度，常用的有 `n/2` 折半和 Knuth 序列 `1, 4, 13, 40...`：

```python title="shell_sort.py"
def shell_sort(nums):
    n = len(nums)
    gap = n // 2
    while gap > 0:
        for i in range(gap, n):
            cur = nums[i]
            j = i
            while j >= gap and nums[j - gap] > cur:
                nums[j] = nums[j - gap]
                j -= gap
            nums[j] = cur
        gap //= 2
    return nums
```

复杂度依赖间隔序列，折半最坏 `O(n²)`，Knuth 序列约 `O(n^1.5)`。不稳定，实际性能介于插入和快排之间。

## 归并排序

### 分治与合并

归并排序把数组从中间切开，分别排序，再合并两个有序数组：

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
        if a[i] <= b[j]:        # 取等号保证稳定
            out.append(a[i])
            i += 1
        else:
            out.append(b[j])
            j += 1
    out.extend(a[i:])
    out.extend(b[j:])
    return out
```

时间稳定 `O(n log n)`，空间 `O(n)`。`<=` 保证相等时左边的先出，因此稳定。

### 稳定性

归并排序是稳定的，这是它相对快排、堆排的最大优势。多关键字排序时经常利用这一点：先按次要关键字排序，再按主要关键字稳定排序，最终结果就是「主要关键字优先、次要关键字其次」。

### 链表归并排序

链表不能随机访问，但归并排序只需要顺序遍历，非常适合链表：

```python title="sort_list.py"
def sort_list(head):
    if head is None or head.next is None:
        return head
    slow, fast = head, head.next
    while fast and fast.next:
        slow = slow.next
        fast = fast.next.next
    mid = slow.next
    slow.next = None
    return merge_list(sort_list(head), sort_list(mid))

def merge_list(a, b):
    dummy = tail = ListNode(0)
    while a and b:
        if a.val <= b.val:
            tail.next, a = a, a.next
        else:
            tail.next, b = b, b.next
        tail = tail.next
    tail.next = a or b
    return dummy.next
```

快慢指针找中点，切断后递归排序再合并。空间是递归栈 `O(log n)`，不需要额外数组。

## 快速排序

### 分区

快排选一个基准，把数组分成「小于基准」「等于基准」「大于基准」三部分，再递归处理两边：

```python title="quick_sort.py"
import random

def quick_sort(nums):
    if len(nums) <= 1:
        return nums
    pivot = random.choice(nums)
    left = [x for x in nums if x < pivot]
    mid = [x for x in nums if x == pivot]
    right = [x for x in nums if x > pivot]
    return quick_sort(left) + mid + quick_sort(right)
```

上面的写法清晰但不是原地排序，额外空间 `O(n)`。工程实现通常用原地分区：

```python title="partition.py"
def partition(nums, lo, hi):
    pivot = nums[hi]
    i = lo
    for j in range(lo, hi):
        if nums[j] < pivot:
            nums[i], nums[j] = nums[j], nums[i]
            i += 1
    nums[i], nums[hi] = nums[hi], nums[i]
    return i
```

这是 Lomuto 分区，简单但相等元素多时退化。Hoare 分区交换次数更少，工业实现更常用。

### 随机化与三路快排

- **随机选基准**：避免有序输入导致每次分区都极不均衡。
- **三路快排**：把数组分成 `< pivot`、`== pivot`、`> pivot` 三段，大量重复元素时性能大幅提升。
- **小区间插入排序**：长度小于 16 左右时切换，减少递归开销。

### 最坏情况

每次基准都是最大或最小值时，分区后一边为空，递归深度 `n`，复杂度退化为 `O(n²)`。随机化后最坏情况仍然存在，但概率极低。工程实现还会用「三数取中」进一步降低风险。

::: warn
快排的最坏复杂度是 `O(n²)`，不要在任何场合都声称快排是 `O(n log n)`。对实时系统或对抗性输入，优先用归并或堆排。
:::

## 堆排序

### 建堆

把数组看成一棵完全二叉树，从最后一个非叶子节点开始下沉，线性时间建堆：

```python title="heap_sort.py"
def heap_sort(nums):
    n = len(nums)

    def sift_down(i, size):
        while True:
            largest = i
            left = 2 * i + 1
            right = 2 * i + 2
            if left < size and nums[left] > nums[largest]:
                largest = left
            if right < size and nums[right] > nums[largest]:
                largest = right
            if largest == i:
                return
            nums[i], nums[largest] = nums[largest], nums[i]
            i = largest

    for i in range(n // 2 - 1, -1, -1):
        sift_down(i, n)
    for end in range(n - 1, 0, -1):
        nums[0], nums[end] = nums[end], nums[0]
        sift_down(0, end)
    return nums
```

建堆 `O(n)`，每次取堆顶后下沉 `O(log n)`，共 n 次，总 `O(n log n)`，原地 `O(1)` 额外空间，不稳定。

### 排序

堆排序的优点是「最坏也是 `O(n log n)`」且空间 `O(1)`，适合内存受限、对最坏情况有要求的场景。缺点是常数较大、缓存不友好，实际比快排慢。

## 非比较排序

### 计数排序

当元素是范围不大的整数时，统计每个值出现次数，再按值顺序输出：

```python title="counting_sort.py"
def counting_sort(nums, k):
    count = [0] * (k + 1)
    for x in nums:
        count[x] += 1
    out = []
    for v in range(k + 1):
        out.extend([v] * count[v])
    return out
```

时间 `O(n + k)`，空间 `O(k)`。`k` 远大于 n 时浪费空间，且只能排整数。

### 桶排序

把元素按区间分到若干个桶里，桶内再排序，最后按桶顺序拼接。适合数据均匀分布、浮点数排序。复杂度取决于桶内排序，平均 `O(n)`，最坏可能退化。

### 基数排序

从最低位到最高位，依次对每一位做稳定排序（通常用计数排序）：

```python title="radix_sort.py"
def radix_sort(nums):
    if not nums:
        return nums
    exp = 1
    top = max(nums)
    while top // exp > 0:
        buckets = [[] for _ in range(10)]
        for x in nums:
            buckets[(x // exp) % 10].append(x)
        nums = [x for bucket in buckets for x in bucket]
        exp *= 10
    return nums
```

时间 `O(d·(n + 10))`，d 是最大位数，稳定。适合位数不多、非负整数。

## 稳定性与比较次数

### 稳定性对照表

| 算法 | 平均时间 | 最坏时间 | 额外空间 | 稳定 |
| --- | --- | --- | --- | --- |
| 冒泡 | `O(n²)` | `O(n²)` | `O(1)` | 是 |
| 选择 | `O(n²)` | `O(n²)` | `O(1)` | 否 |
| 插入 | `O(n²)` | `O(n²)` | `O(1)` | 是 |
| 希尔 | `O(n^1.3~2)` | `O(n²)` | `O(1)` | 否 |
| 归并 | `O(n log n)` | `O(n log n)` | `O(n)` | 是 |
| 快速 | `O(n log n)` | `O(n²)` | `O(log n)` | 否 |
| 堆 | `O(n log n)` | `O(n log n)` | `O(1)` | 否 |
| 计数 | `O(n + k)` | `O(n + k)` | `O(k)` | 是 |
| 基数 | `O(d(n + 10))` | 同左 | `O(n + 10)` | 是 |

### 什么时候需要稳定

- 多关键字排序：先排次要关键字，再稳定排主要关键字。
- 保持原始顺序有意义：按时间排序的日志、按插入顺序展示的记录。
- 分页与去重：顺序变化会影响用户看到的结果。

## 工程中怎么选

### Python 的 Timsort

Python 的 `sorted` 和 `list.sort` 用 Timsort：归并排序与插入排序的混合，能识别输入中已有的升序、降序片段（run），最好情况 `O(n)`，最坏 `O(n log n)`，稳定。所以日常写业务代码直接用内置排序即可：

```python title="sort_key.py"
records = [("b", 2), ("a", 1), ("c", 2)]
records.sort(key=lambda r: (r[1], r[0]))
print(records)   # [('a', 1), ('b', 2), ('c', 2)]
```

`key` 只算一次，比 `cmp_to_key` 更高效；多关键字返回元组，前面的字段优先。

### C++ 的 introsort

`std::sort` 是内省排序：快排为主，递归过深时切堆排，小区间切插入排序。最坏 `O(n log n)`，不稳定。需要稳定排序时用 `std::stable_sort`。

### 外部排序

数据大到内存放不下时，先分块读入、块内排序写回临时文件，再做多路归并。归并时用最小堆维护每个文件当前的元素，每次取最小的写出。这是数据库和大数据处理里的常见套路。

## 常见误区

- **以为快排总是 O(n log n)**：最坏是 `O(n²)`，随机化和三路分区只是降低概率。
- **忽略稳定性的代价**：稳定排序通常需要额外空间，不能既要原地又要稳定。
- **自己写排序处理业务数据**：内置排序经过大量优化，除非有特殊需求，否则直接用它。
- **比较器不满足严格弱序**：`<=` 写进 C++ 比较器会导致未定义行为，Python 的 `key` 没有这个问题。
- **对大量重复元素用二路快排**：退化成 `O(n²)`，应该用三路分区。

## 小结

- 比较排序的下界是 `Ω(n log n)`，想更快只能利用元素性质做非比较排序。
- 冒泡、选择、插入都是 `O(n²)`；插入排序在小数组上常数小，常被用作优化。
- 归并排序稳定、最坏 `O(n log n)`，代价是 `O(n)` 额外空间，适合链表和多关键字排序。
- 快速排序平均最快，但最坏 `O(n²)`；随机基准、三路分区、小区间插排是标准优化。
- 堆排序最坏也能保证 `O(n log n)` 且原地，代价是常数大、不稳定。
- 计数、桶、基数排序在特定数据上能到线性，但受值域和数据类型限制。
- 稳定性在多关键字排序和保持原始顺序时有意义，选择算法时要先确认需求。
- 工程里优先用语言内置排序；数据过大时用分块加多路归并的外部排序。
