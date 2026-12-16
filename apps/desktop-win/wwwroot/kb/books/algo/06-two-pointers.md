## 双指针的三种形态

双指针用两个下标在数组或字符串上移动，把两层循环的枚举压成一层。常见形态有四类：

| 形态 | 指针移动方式 | 一句话理解 | 典型题 |
| --- | --- | --- | --- |
| 对撞指针 | 一左一右，向中间靠拢 | 从两端排除候选 | 有序两数之和、三数之和、盛水、回文 |
| 快慢指针 | 同向，速度不同 | 快指针探路，慢指针写答案 | 原地删除、移动零、判环 |
| 同向双指针 | 同向，各按条件前进 | 归并、去重 | 合并有序数组、有序数组去重 |
| 滑动窗口 | 同向，右端扩张左端收缩 | 维护一段满足条件的区间 | 最长无重复、最小覆盖、定长子串 |

每个指针最多走 n 步，总时间 O(n)；没有额外计数结构时空间 O(1)。

::: key
能不能用双指针，先看「移动一个指针能否排除一批候选」。若每步只能排除一个、下一步又要重新计算，双指针就不成立，应换别的结构。
:::

## 对撞指针：从两端向中间收缩

适用前提：有序，或两端信息足以决定移动哪边。每步排除一个下标。

### 有序数组的两数之和

升序数组中，若 `nums[left] + nums[right] < target`，则当前 left 配任何更小的 right 都不行，丢弃 left；和过大则丢弃 right。时间 O(n)、空间 O(1)。

```python title="two_sum_sorted.py"
def two_sum_sorted(nums, target):
    """升序数组找两个数之和为 target，返回下标；无解返回 []。"""
    left, right = 0, len(nums) - 1
    while left < right:
        total = nums[left] + nums[right]
        if total == target:
            return [left, right]
        if total < target:
            left += 1        # 和太小，换更大的左端
        else:
            right -= 1       # 和太大，换更小的右端
    return []
```

边界坑：循环条件用 `left < right`，写成 `<=` 会重复使用同一元素。

### 三数之和

排序后固定 `nums[i]`，后缀用对撞指针求和。i 与上一个数相同时跳过，找到解后左右指针也跳过重复值。时间 O(n²)，额外空间 O(log n)。

```python title="three_sum.py"
def three_sum(nums):
    """返回所有和为 0 且互不重复的三元组。"""
    nums = sorted(nums)
    res = []
    for i in range(len(nums) - 2):
        if i > 0 and nums[i] == nums[i - 1]:
            continue                     # 第一个数去重
        left, right = i + 1, len(nums) - 1
        while left < right:
            total = nums[i] + nums[left] + nums[right]
            if total == 0:
                res.append([nums[i], nums[left], nums[right]])
                while left < right and nums[left] == nums[left + 1]:
                    left += 1            # 跳过重复的左端
                while left < right and nums[right] == nums[right - 1]:
                    right -= 1           # 跳过重复的右端
                left += 1
                right -= 1
            elif total < 0:
                left += 1
            else:
                right -= 1
    return res
```

::: warn
三处去重缺一不可，且找到一组解后必须同时移动两个指针。
:::

### 盛最多水的容器

面积是宽度乘以两侧中较矮的高度。移动较高一侧时宽度变小且高度仍受较矮侧限制，面积不会增大，所以每步只移动较矮一侧。时间 O(n)、空间 O(1)。

```python title="max_area.py"
def max_area(height):
    """隔板高度数组，求能接住的最大水量。"""
    left, right = 0, len(height) - 1
    best = 0
    while left < right:
        width = right - left
        best = max(best, width * min(height[left], height[right]))
        if height[left] < height[right]:
            left += 1        # 移动较矮的一侧才可能变大
        else:
            right -= 1
    return best
```

### 验证回文

跳过非字母数字字符，忽略大小写比较。跳过循环里也要带 `left < right`，否则指针会交叉越界；空串和单字符都是回文。时间 O(n)、空间 O(1)。

```python title="is_palindrome.py"
def is_palindrome(s):
    """只看字母和数字、忽略大小写，判断是否回文。"""
    left, right = 0, len(s) - 1
    while left < right:
        while left < right and not s[left].isalnum():
            left += 1
        while left < right and not s[right].isalnum():
            right -= 1
        if s[left].lower() != s[right].lower():
            return False
        left += 1
        right -= 1
    return True
```

## 快慢指针：原地修改与判环

适用前提：原地压缩数组，或判断链式结构是否成环。慢指针写，快指针读。

### 原地删除重复与移动零

升序去重时 slow 指向唯一前缀末尾，判断 `nums[fast] != nums[slow]`。移动零时 slow 指向下一个非零元素应放的位置，fast 遇到非零就交换。两题时间 O(n)、空间 O(1)。

```python title="inplace_fast_slow.py"
def remove_duplicates(nums):
    """升序数组原地去重，返回去重后的长度。"""
    if not nums:
        return 0
    slow = 0                      # slow 指向唯一前缀的末尾
    for fast in range(1, len(nums)):
        if nums[fast] != nums[slow]:
            slow += 1
            nums[slow] = nums[fast]
    return slow + 1


def move_zeroes(nums):
    """把 0 全部移到末尾，非零元素相对顺序不变。"""
    slow = 0                      # slow 指向下一个非零元素的位置
    for fast in range(len(nums)):
        if nums[fast] != 0:
            nums[slow], nums[fast] = nums[fast], nums[slow]
            slow += 1
```

返回的是新长度，尾部残留不用管；空数组去重提前返回 0；移动零若只赋值不交换，最后要补零。

### 判断环（Floyd）

慢指针一步、快指针两步。有环时快指针每轮多走一步，必在环内追上；无环时先到 None。循环条件 `while fast and fast.next` 同时防了空表和尾节点越界。时间 O(n)、空间 O(1)。

```python title="has_cycle.py"
class ListNode:
    def __init__(self, val=0, next=None):
        self.val = val
        self.next = next


def has_cycle(head):
    """Floyd 判圈：有环返回 True，无环返回 False。"""
    slow = fast = head
    while fast and fast.next:
        slow = slow.next
        fast = fast.next.next
        if slow is fast:
            return True
    return False
```

单节点自环第一轮就相遇；空链表不进入循环。找环入口见第 8 章。

## 同向双指针：去重与合并

有序数组去重就是上文的 `remove_duplicates`，换视角即同向双指针。若每个值最多保留 k 次，把比较对象换成 `nums[slow - k]`，slow 从 k 起步，并先处理 `len(nums) <= k`。

### 合并两个有序数组

`nums1` 前 m 个有效、总长 m + n。从前往后写会覆盖未处理元素，从后往前写不会；`nums2` 用完时 `nums1` 剩余部分本来就在正确位置。时间 O(m + n)、空间 O(1)。

```python title="merge_sorted.py"
def merge_sorted(nums1, m, nums2, n):
    """合并两个升序数组到 nums1，nums1 前 m 个有效、总长 m+n。"""
    i, j, k = m - 1, n - 1, m + n - 1
    while j >= 0:
        if i >= 0 and nums1[i] > nums2[j]:
            nums1[k] = nums1[i]
            i -= 1
        else:
            nums1[k] = nums2[j]
            j -= 1
        k -= 1
```

## 定长滑动窗口

窗口固定为 k，每轮加入右端、移除离开窗口的旧元素，每个元素进出各一次，总时间 O(n)。

### 窗口内最大值：单调队列预告

维护存下标的双端队列，对应值从大到小。新值进来时从队尾弹出所有不大于它的下标；队首滑出窗口就弹出；队首即窗口最大值。每个下标进出各一次，时间 O(n)、空间 O(k)。第 9 章细讲单调队列。

```python title="window_max.py"
from collections import deque


def window_max(nums, k):
    """返回每个长度为 k 的窗口中的最大值。"""
    dq = deque()                 # 存下标，对应值从大到小
    res = []
    for i, x in enumerate(nums):
        while dq and nums[dq[-1]] <= x:
            dq.pop()             # 新值更大，旧下标不再需要
        dq.append(i)
        if dq[0] <= i - k:
            dq.popleft()         # 队首滑出窗口
        if i >= k - 1:
            res.append(nums[dq[0]])
    return res
```

先弹队尾再弹队首，队首出窗条件是 `dq[0] <= i - k`，到 `i >= k - 1` 才开始记答案；k 大于 n 时返回空列表。

### 字符串的异位词

窗口固定为 `len(p)`，用 26 个字母计数数组维护并比较，时间 O(26n) 即 O(n)、空间 O(1)。

```python title="find_anagrams.py"
def find_anagrams(s, p):
    """找出 s 中所有是 p 的异位词的子串起始下标。"""
    if not p:
        return []
    need = [0] * 26
    for ch in p:
        need[ord(ch) - ord("a")] += 1
    window = [0] * 26
    res = []
    for i, ch in enumerate(s):
        window[ord(ch) - ord("a")] += 1
        if i >= len(p):
            out = ord(s[i - len(p)]) - ord("a")
            window[out] -= 1             # 窗口长度固定为 len(p)
        if window == need:
            res.append(i - len(p) + 1)
    return res
```

默认只含小写字母，字符集更大时改用 `Counter` 加差异计数；`p` 比 `s` 长时返回空列表；移除的是 `i - len(p)` 处的字符。

## 变长滑动窗口：扩张与收缩

变长窗口的模板只有骨架，收缩条件因题而异：

```text title="variable_window.txt"
left = 0
统计 = 空
for right in range(len(s)):
    把 s[right] 加入统计
    while 窗口需要收缩:
        收缩前用当前窗口更新答案（最短类）
        把 s[left] 移出统计
        left += 1
    收缩后用当前窗口更新答案（最长类）
```

最短类（最小覆盖、长度最小子数组）在满足条件时先记录再收缩；最长类（最长无重复）在合法时记录，等下一轮扩张。

### 最长无重复子串

维护窗口内字符计数。加入新字符后，若它出现次数大于 1，就从左侧不断移出字符直到它回到 1。此时窗口是以 right 结尾的最长合法窗口。时间 O(n)、空间 O(k)。

```python title="longest_unique.py"
def longest_unique_substring(s):
    """最长不含重复字符的子串长度。"""
    count = {}
    left = 0
    best = 0
    for right, ch in enumerate(s):
        count[ch] = count.get(ch, 0) + 1
        while count[ch] > 1:              # 新字符重复了，收缩左端
            count[s[left]] -= 1
            left += 1
        best = max(best, right - left + 1)
    return best
```

### 最小覆盖子串

`need` 记录 t 中每个字符还差几个，`missing` 记录一共还差几个（重复按次数计）。`need[ch]` 可变成负数，表示窗口里多出的字符。`missing == 0` 时先更新最短答案，再移动左端并把该字符的需求加回去。时间 O(n + m)、空间 O(k)。

```python title="min_window.py"
from collections import Counter


def min_window(s, t):
    """返回 s 中能覆盖 t 全部字符（含重复）的最短子串。"""
    if not t:
        return ""
    need = Counter(t)
    missing = len(t)                  # 还需要凑齐的字符个数
    left = 0
    start, best = 0, float("inf")
    for right, ch in enumerate(s):
        if need[ch] > 0:
            missing -= 1
        need[ch] -= 1
        while missing == 0:
            if right - left + 1 < best:
                start, best = left, right - left + 1
            need[s[left]] += 1
            if need[s[left]] > 0:
                missing += 1
            left += 1
    return "" if best == float("inf") else s[start:start + best]
```

`missing` 初值是 `len(t)` 而非字符种类数；`t` 为空或找不到时返回空串。

### 长度最小的子数组

元素均为正数时，窗口和随扩张增大、随收缩减小。和达到 target 时先更新长度，再把左端移出。时间 O(n)、空间 O(1)。

```python title="min_subarray.py"
def min_subarray(nums, target):
    """元素均为正数，返回和 >= target 的最短连续子数组长度。"""
    if target <= 0:
        return 0
    left = 0
    total = 0
    best = len(nums) + 1
    for right, x in enumerate(nums):
        total += x
        while total >= target:
            best = min(best, right - left + 1)
            total -= nums[left]
            left += 1
    return 0 if best == len(nums) + 1 else best
```

含负数时单调性失效，改用前缀和加哈希或二分；无解返回 0。

## 为什么收缩不会漏掉最优解

正确性来自单调性。对固定的 right：

- **最短类**：窗口满足条件时收缩，每次收缩前记录答案，所有候选都被检查；直到不再满足才停止，不会漏掉以 right 结尾的最优解。
- **最长类**：窗口不合法时才收缩，冲突元素把 left 推到合法位置；任何更长窗口都包含这个冲突，当前窗口已是该 right 下的最长合法窗口。

含负数时单调性被破坏：收缩反而可能让和上升，此时必须改前缀和加哈希。

::: key
窗口能滑动，靠的是扩张与收缩对约束的单调影响。写之前先确认：加入或移出元素时，判定条件是否只朝一个方向变化？
:::

## 边界与常见错误

- **空数组与空串**：两数之和返回 `[]`，回文返回 True，去重返回 0；窗口循环自然不执行。
- **单元素与全相同元素**：三数之和要处理 `[0, 0, 0]`；最长无重复遇到 `"aaaa"` 每轮收缩。
- **指针不前进**：对撞用 `left < right`；收缩循环里必须有 `left += 1`。
- **更新时机**：最短类在收缩前更新，最长类在收缩后更新；写反会漏掉最优窗口。
- **修改输入**：三数之和先 `sorted` 返回新列表；`merge_sorted` 要求 `nums1` 有足够空间；原地题返回长度而非新数组。

## 小结

- 双指针把 O(n²) 枚举压成 O(n)，前提是每步移动都能排除候选或维持单调判定。
- 对撞指针适用于有序或两端可判定的问题，每步丢掉一个下标。
- 三数之和排序后固定一个数再对撞，三处跳过重复值。
- 快慢指针可原地完成去重、移动零和判环，空间 O(1)。
- 同向双指针的合并必须从后往前写，避免覆盖未处理元素。
- 滑动窗口最短类在收缩前更新答案，最长类在收缩后更新。
- 窗口正确性依赖单调性，含负数或条件不单调时改用前缀和加哈希。
