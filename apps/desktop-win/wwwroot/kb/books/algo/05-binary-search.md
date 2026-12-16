## 二分的前提：单调性与可判定性

在 100 万条有序记录里找一个值，顺序扫描最坏要 100 万次，二分只要约 20 次。二分每轮排除一半候选，代价是每一步都要有可靠判据。

设候选区间为 `[lo, hi]`，取 `mid`，用谓词 `P(mid)` 判断答案在 mid 哪侧。只要 `P` 单调（形如「假、假、真、真」或「真、真、假、假」），每轮就能排除一半。**整体有序只是单调最常见的来源，并非必要条件。** 旋转数组 `[4, 5, 6, 7, 0, 1, 2]` 找最小值，比较 `nums[mid]` 与 `nums[right]` 即可确定在哪半边；峰值数组比较 `nums[mid]` 与 `nums[mid + 1]`，上坡则峰值在右侧。两者都只依赖「一次比较能确定答案在哪侧」；无序数组查值没有这种关系，二分不成立。

| 场景 | 单调判据 | 每轮排除 |
| --- | --- | --- |
| 有序数组查目标 | `nums[mid] < target` | 左半或右半 |
| 旋转数组最小值 | `nums[mid] > nums[right]` | 左半或右半 |
| 二分答案（min 型） | `check(mid)` 为真 | 大于 mid 的右半段 |
| 二分答案（max 型） | `check(mid)` 为真 | 小于 mid 的左半段 |

::: key
二分的前提只有两条：区间能按 mid 折半，判定随 mid 单调。判定最好 O(1)；若判定要 O(n)，总复杂度 O(n log n)，未必比直接扫一遍快。
:::

## 三种区间写法与死循环

三种写法都正确，错误几乎都来自区间语义与更新语句不配套：

| 写法 | 初始区间 | 循环条件 | 收缩方式 | 用途 |
| --- | --- | --- | --- | --- |
| 左闭右闭 | `left = 0, right = n - 1` | `left <= right` | `left = mid + 1` 或 `right = mid - 1` | 查目标值 |
| 左闭右开 | `left = 0, right = n` | `left < right` | `left = mid + 1` 或 `right = mid` | lower_bound |
| 开区间 | `left = -1, right = n` | `left + 1 < right` | `left = mid` 或 `right = mid` | 找边界 |

闭区间写法最直观，mid 命中直接返回：

```python title="binary_search_closed.py"
def binary_search_closed(nums, target):
    """有序数组查 target，返回下标，找不到返回 -1。"""
    left, right = 0, len(nums) - 1
    while left <= right:              # 区间 [left, right] 非空
        mid = (left + right) // 2
        if nums[mid] == target:
            return mid
        if nums[mid] < target:
            left = mid + 1            # mid 已排除
        else:
            right = mid - 1           # mid 已排除
    return -1
```

半开区间把右端点当哨兵，循环结束时 `left` 是第一个大于等于 target 的位置：

```python title="binary_search_half_open.py"
def binary_search_half_open(nums, target):
    """有序数组查 target，返回下标，找不到返回 -1。"""
    left, right = 0, len(nums)        # 搜索区间 [left, right)
    while left < right:
        mid = left + (right - left) // 2
        if nums[mid] < target:
            left = mid + 1            # mid 及其左侧都排除
        else:
            right = mid               # mid 可能是答案，保留
    if left < len(nums) and nums[left] == target:
        return left
    return -1
```

死循环与漏解有四个根源：

- **mid 不前进**：闭区间里写 `left = mid`，当 `right = left + 1` 时 `mid = left`，区间不缩小；应改 `left = mid + 1` 或用上取整。
- **循环条件不匹配**：`while left < right` 配闭区间会漏最后一个元素；`while left <= right` 配半开区间可能访问 `nums[n]`。
- **多收缩一步**：半开区间找 lower_bound 时写 `right = mid - 1`，会丢掉候选 mid。
- **整数溢出**：C++、Java 中 `(left + right) // 2` 可能溢出，改成 `left + (right - left) // 2`；Python 无此问题。

::: warn
拿 `left = 0, right = 1` 和空数组各手跑一遍，确认每轮至少一个端点改变、mid 要么被排除要么留在缩小的区间里。开区间语义更绕，初学优先用闭区间或半开区间。
:::

## lower_bound 与 upper_bound

定义（下标从 0 开始，数组升序）：

- lower_bound(x)：第一个满足 `nums[i] >= x` 的下标；全部小于 x 时返回 n。
- upper_bound(x)：第一个满足 `nums[i] > x` 的下标；全部小于等于 x 时返回 n。

以 `[1, 2, 2, 2, 5, 7]` 为例，`lower_bound(2) = 1`，`upper_bound(2) = 4`，相减得到 2 的个数 3；x 不存在时两者相等，正好是插入位置。

| 需求 | 手写 | bisect |
| --- | --- | --- |
| 第一个大于等于 x 的位置 | `lower_bound(a, x)` | `bisect_left(a, x)` |
| 第一个大于 x 的位置 | `upper_bound(a, x)` | `bisect_right(a, x)` |
| x 的出现次数 | `upper_bound - lower_bound` | `bisect_right - bisect_left` |

两个手写模板只差一个等号：

```python title="lower_bound.py"
def lower_bound(nums, target):
    """第一个 >= target 的下标；没有则返回 len(nums)。"""
    left, right = 0, len(nums)
    while left < right:
        mid = (left + right) // 2
        if nums[mid] < target:
            left = mid + 1
        else:
            right = mid
    return left


def upper_bound(nums, target):
    """第一个 > target 的下标；没有则返回 len(nums)。"""
    left, right = 0, len(nums)
    while left < right:
        mid = (left + right) // 2
        if nums[mid] <= target:
            left = mid + 1
        else:
            right = mid
    return left
```

`bisect` 的查询函数与手写模板一一对应；`insort` 要挪动后面的元素，代价是 O(n)：

```python title="bisect_demo.py"
import bisect

nums = [1, 2, 2, 2, 5, 7]
print(bisect.bisect_left(nums, 2))     # 1，第一个 2 的位置
print(bisect.bisect_right(nums, 2))    # 4，第一个大于 2 的位置
print(bisect.bisect_right(nums, 2) - bisect.bisect_left(nums, 2))
# 上一行输出 3，即 2 出现的次数
bisect.insort_left(nums, 4)            # 插入 4，保持有序
print(nums)                            # [1, 2, 2, 2, 4, 5, 7]
```

搜索插入位置就是 lower_bound；查找第一个和最后一个位置分别用 lower_bound 与 upper_bound 减一，不存在时返回 `[-1, -1]`。

## 经典变体：旋转数组与峰值

### 旋转数组的最小值

升序数组旋转一次后不再整体有序，但比较 `mid` 与右端点，总能确定最小值在哪一半：

```python title="find_min_rotated.py"
def find_min_rotated(nums):
    """旋转后的升序数组，元素互不相同，返回最小值。"""
    left, right = 0, len(nums) - 1
    while left < right:
        mid = (left + right) // 2
        if nums[mid] > nums[right]:
            left = mid + 1        # 最小值在右半边，mid 排除
        else:
            right = mid           # 最小值在 [left, mid] 内
    return nums[left]
```

复杂度 O(log n)。若数组含重复元素，`nums[mid] == nums[right]` 时无法判断最小值在哪边，只能 `right -= 1`，最坏退化为 O(n)。

### 峰值元素

峰值元素严格大于左右邻居，边界视为负无穷，题目通常保证相邻元素不相等。比较 `mid` 与 `mid + 1`：上坡则峰值一定在右侧，下坡则在 `mid` 或其左侧：

```python title="find_peak.py"
def find_peak(nums):
    """返回任意一个峰值下标；两端视为负无穷，相邻元素不相等。"""
    left, right = 0, len(nums) - 1
    while left < right:
        mid = (left + right) // 2
        if nums[mid] < nums[mid + 1]:
            left = mid + 1        # 上坡，峰值在右侧
        else:
            right = mid           # 下坡，峰值在 mid 或左侧
    return left
```

`mid + 1` 不越界依赖 `left < right`；若写成 `left <= right`，`mid` 可能取到末尾，访问 `nums[mid + 1]` 越界。

## 二分答案：把最优化变成判定

有些题求「最大值最小」「最小值最大」，构造最优解很难，但给定候选值 x，判断「能否做到」容易。二分答案就是确定答案区间、二分候选值，再用 `check(x)` 判断是否可行。前提是单调：min 型里 `check(x)` 为真则更大的 x 也为真；max 型里 `check(x)` 为真则更小的 x 也为真。`check` 不单调时，二分答案会给出错误结果。模板如下：

```text title="binary_answer_template.txt"
# min 型：求最小可行值，check 从假变真
left, right = 下界, 上界
while left < right:
    mid = (left + right) // 2
    if check(mid):
        right = mid               # mid 可行，答案不大于 mid
    else:
        left = mid + 1            # mid 不可行，答案更大
return left

# max 型：求最大可行值，check 从真变假
left, right = 下界, 上界
while left < right:
    mid = (left + right + 1) // 2   # 上取整，防止原地打转
    if check(mid):
        left = mid                # mid 可行，答案不小于 mid
    else:
        right = mid - 1
return left
```

### 最小化最大值

分割数组：把数组分成 k 段连续子数组，使各段和的最大值最小。给定上限 `limit`，判断能否分成不超过 k 段且每段和不超过 `limit`；贪心累加，超过就新开一段。答案范围 `[max(nums), sum(nums)]`，判定 O(n)，总复杂度 O(n log(sum - max))。

```python title="split_array.py"
def split_array(nums, k):
    """把 nums 分成 k 段连续子数组，使各段和的最大值最小。"""
    def feasible(limit):
        count, total = 1, 0
        for x in nums:
            if total + x > limit:
                count += 1            # 当前段装不下，新开一段
                total = x
            else:
                total += x
        return count <= k

    left, right = max(nums), sum(nums)
    while left < right:
        mid = (left + right) // 2
        if feasible(mid):
            right = mid
        else:
            left = mid + 1
    return left
```

运输能力同理：每船载重上限为 `capacity`，贪心每天尽量多装，装不下就新开一天；`check` 判断所需天数是否不超过 `days`，边界 `[max(weights), sum(weights)]`。

### 最大化最小值

最小距离：在数轴上选 m 个点，使任意两点的最小距离尽量大。给定 `gap`，贪心从左到右选点，能放就放；能放下的点数至少 m 即可行。这是 max 型，mid 要上取整：

```python title="max_min_distance.py"
def max_min_distance(position, m):
    """在 position 中选 m 个点，使任意两点最小距离尽量大。"""
    position.sort()

    def can_place(gap):
        count, last = 1, position[0]
        for x in position[1:]:
            if x - last >= gap:
                count += 1
                last = x          # 能放就放，给后面留更多空间
        return count >= m

    left, right = 1, position[-1] - position[0]
    while left < right:
        mid = (left + right + 1) // 2      # 上取整
        if can_place(mid):
            left = mid
        else:
            right = mid - 1
    return left
```

安排任务同理：把任务分成连续 k 段，使各段和的最小值尽量大。`check(limit)` 贪心累加，每段和达到 `limit` 就切段，返回段数是否至少为 k；边界 `[0, sum(tasks) // k]`，用 max 型模板和上取整。

边界坑：上下界取错会丢失最优解；贪心依赖「选得越早，剩余越多」，发现反例要换判定方法；`check` 不要修改共享变量。

::: tip
看到「最大值最小」「最小值最大」「至少需要」「最多能选」，又能在 O(n) 内判断候选值行不行，优先考虑二分答案。写 `check` 前先用小例子确认：x 增大时，结果是否只从一个方向翻转。
:::

## 浮点二分与精度控制

实数轴上的二分同样维护包含答案的区间并不断折半，区别在停止条件：浮点数不能靠 `left <= right` 结束，否则可能因舍入永远差一点。两种策略：

- **固定迭代次数**：循环 100 次左右。区间每轮减半，100 轮后缩小到初始的 `2^-100`，远超 double 精度，不会死循环。
- **误差阈值 eps**：`while right - left > eps`，适合要求误差上限的场景；eps 不要小于 `1e-15`，否则接近浮点分辨率，循环可能空转。

求平方根示例：

```python title="sqrt_binary.py"
def sqrt_binary(x, eps=1e-9):
    """二分求平方根，x >= 0，区间长度降到 eps 以下停止。"""
    if x <= 0:
        return 0.0
    if x < 1:
        left, right = 0.0, 1.0
    else:
        left, right = 1.0, float(x)
    while right - left > eps:
        mid = (left + right) / 2
        if mid * mid < x:
            left = mid
        else:
            right = mid
    return (left + right) / 2
```

边界坑：x 为 0 或 1 时区间选择要正确；`mid * mid` 在大数上可能溢出成 inf，可收紧上界或改用除法；函数不单调时二分可能收敛到错误位置；浮点比较要留余量，如 `mid * mid <= x + 1e-12`。输出要求小数点后几位时，eps 应再小一到两个数量级。

## 排序成本与不该二分的场景

二分通常需要有序。输入无序时，先排序是 O(n log n)，之后每次查询 O(log n)：

- **查询次数**：只查一次时，排序加二分的 O(n log n) 不如线性扫描 O(n)；查询 k 次时总代价 O(n log n + k log n)，k 大才值得排序。
- **输入已经有序**：直接用；Python 的 `sorted()` 返回新列表，`sort()` 原地修改，别反复排序。
- **需要动态插入删除**：静态数组插入是 O(n)，二分省下的时间会被挪动元素抵消，改用平衡树、堆或哈希表。

| 场景 | 更合适的做法 | 原因 |
| --- | --- | --- |
| 已排序数组，多次查值 | 二分 / `bisect` | 每次 O(log n) |
| 无序数组，只查一次 | 线性扫描 | 排序的 O(n log n) 不划算 |
| 无单调判定 | 枚举、动态规划或哈希 | 二分前提不成立 |

## 小结

- 二分的核心是单调判定，不是「数组必须有序」；旋转数组和峰值数组也能用。
- 三种区间写法各有语义，更新语句必须与循环条件配套，否则死循环或漏解。
- lower_bound 找第一个大于等于 x 的位置，upper_bound 找第一个大于 x 的位置，相减得到频次。
- `bisect_left` 与 `bisect_right` 对应手写模板；`insort` 插入仍是 O(n)。
- 二分答案把最优化转成判定：min 型用 `left = mid + 1 / right = mid`，max 型用上取整 mid。
- 浮点二分用固定迭代次数或 eps 停止，eps 不能小于浮点精度，且要先确认函数单调。
- 排序成本要算进去：只查一次不必排序，动态结构不要用静态数组硬撑。
