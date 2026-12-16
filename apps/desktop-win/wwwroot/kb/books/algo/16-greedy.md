## 贪心算法

贪心每一步都选「当前看起来最好」的选项且不回退。要得到全局最优需要两个条件：贪心选择性质（第一步的最优选择能扩展成全局最优）和最优子结构（子问题最优解能组成原问题最优解）。与 DP 的区别：DP 枚举并保留多个子问题的解，贪心只保留一个，不记录历史状态。

| 对比 | 贪心 | 动态规划 |
| --- | --- | --- |
| 每步决策 | 直接选当前最优 | 比较所有转移 |
| 状态 | 通常只有当前量 | 需要定义状态与转移 |
| 正确性 | 需要证明 | 转移正确即可 |
| 复杂度 | 通常 `O(n log n)` | 通常更高 |
| 典型题 | 区间调度、Huffman | 背包、LIS |

## 交换论证：怎么写证明

证明贪心正确常用交换论证：取任意最优解，找到它与贪心解的第一个差异，用贪心的选择替换最优解里的选择，证明替换后仍最优（或不变差）；反复交换可把某个最优解变成贪心解。以「最多不重叠区间」为例：最优解第一个区间是 `[a, b]`，贪心选结束最早的 `[c, d]`，有 `d <= b`，把 `[a, b]` 换成 `[c, d]` 后后续区间仍不冲突，数量不变；若冲突，说明 `d >` 后续区间的开始，而 `d <= b`，它原本就会与 `[a, b]` 冲突，矛盾。

## 区间调度与会议室

区间调度按结束时间排序，每次选「开始时间不早于上一个结束时间」的区间；会议室 II 按开始时间排序，用小根堆维护会议室结束时间，堆大小就是最少会议室数；合并区间按开始时间排序，能接上就合并，否则新开一段。

```python title="interval_schedule.py"
def max_non_overlap(intervals):
    intervals.sort(key=lambda x: x[1])   # 按结束时间升序
    count, end = 0, float("-inf")
    for start, finish in intervals:
        if start >= end:                 # 不重叠，选它
            count += 1
            end = finish
    return count

print(max_non_overlap([(1, 3), (2, 4), (3, 5), (5, 7)]))  # 3
```

```python title="meeting_rooms.py"
import heapq

def min_rooms(intervals):
    intervals.sort(key=lambda x: x[0])
    rooms = []                           # 每间会议室的结束时间
    for start, end in intervals:
        if rooms and rooms[0] <= start:
            heapq.heappop(rooms)         # 最早的会议室空出来了
        heapq.heappush(rooms, end)
    return len(rooms)

print(min_rooms([(0, 30), (5, 10), (15, 20)]))  # 2
```

```python title="merge_intervals.py"
def merge(intervals):
    intervals.sort(key=lambda x: x[0])
    merged = []
    for start, end in intervals:
        if merged and start <= merged[-1][1]:
            merged[-1][1] = max(merged[-1][1], end)
        else:
            merged.append([start, end])
    return merged

print(merge([[1, 3], [2, 6], [8, 10], [15, 18]]))
# [[1, 6], [8, 10], [15, 18]]
```

## 跳跃游戏与加油站

跳跃游戏 I 维护「当前能到的最远下标」，遍历位置超过它就失败；跳跃游戏 II 在 `i == cur_end` 时计数加一，等价于 BFS 的层数。加油站：总油量小于总消耗一定无解；否则从 0 出发，油量中途为负就把起点挪到下一个站，因为这一段内任何起点都不行。

```python title="jump_game.py"
def can_jump(nums):
    reach = 0                        # 当前能到达的最远下标
    for i, x in enumerate(nums):
        if i > reach:                # 连 i 都到不了
            return False
        reach = max(reach, i + x)
    return True

def min_jumps(nums):
    jumps, cur_end, farthest = 0, 0, 0
    for i in range(len(nums) - 1):
        farthest = max(farthest, i + nums[i])
        if i == cur_end:             # 必须再跳一次
            jumps += 1
            cur_end = farthest
    return jumps

print(can_jump([2, 3, 1, 1, 4]), min_jumps([2, 3, 1, 1, 4]))  # True 2
```

```python title="gas_station.py"
def can_complete_circuit(gas, cost):
    start, tank, total = 0, 0, 0
    for i in range(len(gas)):
        tank += gas[i] - cost[i]
        total += gas[i] - cost[i]
        if tank < 0:                 # 从 start 到 i 走不通
            start = i + 1            # 起点只能往后挪
            tank = 0
    return start if total >= 0 else -1

print(can_complete_circuit([1, 2, 3, 4, 5], [3, 4, 5, 1, 2]))  # 3
```

## 分发糖果与摆动序列

分发糖果要满足「分高的比相邻多」，左右各扫一遍，取两次结果的最大值。摆动序列的长度只与相邻差值的正负有关，连续上升或下降只算一次，用 `up`、`down` 交替更新即可。

```python title="candy.py"
def candy(ratings):
    n = len(ratings)
    left = [1] * n
    for i in range(1, n):            # 从左到右，处理右比左大的
        if ratings[i] > ratings[i - 1]:
            left[i] = left[i - 1] + 1
    right = [1] * n
    for i in range(n - 2, -1, -1):   # 从右到左，处理左比右大的
        if ratings[i] > ratings[i + 1]:
            right[i] = right[i + 1] + 1
    return sum(max(a, b) for a, b in zip(left, right))

print(candy([1, 0, 2]))               # 5
```

```python title="wiggle.py"
def wiggle_max_length(nums):
    if len(nums) < 2:
        return len(nums)
    up = down = 1
    for i in range(1, len(nums)):
        if nums[i] > nums[i - 1]:
            up = down + 1            # 上升沿接在下降后面
        elif nums[i] < nums[i - 1]:
            down = up + 1
    return max(up, down)

print(wiggle_max_length([1, 7, 4, 9, 2, 5]))   # 6
```

## Huffman 编码与任务调度

Huffman 编码把字符权重放进小根堆，每次取最小的两个合并再放回，合并代价之和就是最优编码的总长度，复杂度 `O(n log n)`。任务调度带冷却时，每轮最多安排 `n+1` 个不同任务，用大根堆按剩余次数取任务，本轮结束后把冷却完的放回。

```python title="huffman.py"
import heapq

def huffman_cost(weights):
    heap = list(weights)
    heapq.heapify(heap)
    total = 0
    while len(heap) > 1:
        a = heapq.heappop(heap)
        b = heapq.heappop(heap)
        merged = a + b               # 取最小的两个合并
        total += merged              # 每次合并的代价累加
        heapq.heappush(heap, merged)
    return total

print(huffman_cost([5, 9, 12, 13, 16, 45]))  # 224
```

```python title="task_scheduler.py"
import heapq
from collections import Counter

def least_interval(tasks, n):
    heap = [-c for c in Counter(tasks).values()]
    heapq.heapify(heap)
    time = 0
    while heap:
        batch, used = [], 0
        for _ in range(n + 1):
            if heap:
                c = -heapq.heappop(heap)
                used += 1
                if c > 1:
                    batch.append(-(c - 1))
        for x in batch:
            heapq.heappush(heap, x)
        time += n + 1 if heap or batch else used
    return time

print(least_interval(["A", "A", "A", "B", "B", "B"], 2))  # 8
```

## 排序 + 贪心：气球与身高队列

用最少箭引爆气球和区间调度几乎一样，只是按区间右端点排序，判断「左端点大于当前箭的位置」。根据身高重建队列：先按身高降序、同身高按人数升序排序，再依次把每个人插到队列第 `k` 个位置，这样前面恰好有 `k` 个不矮于他的人。

```python title="min_arrows.py"
def find_min_arrows(points):
    points.sort(key=lambda p: p[1])   # 按右端点升序
    arrows, pos = 0, float("-inf")
    for start, end in points:
        if start > pos:              # 这支箭射不到这个气球
            arrows += 1
            pos = end
    return arrows

print(find_min_arrows([[10, 16], [2, 8], [1, 6], [7, 12]]))  # 2
```

```python title="reconstruct_queue.py"
def reconstruct_queue(people):
    # people[i] = [身高, 前面身高不低于他的人数]
    people.sort(key=lambda p: (-p[0], p[1]))   # 高的在前，k 小的在前
    queue = []
    for h, k in people:
        queue.insert(k, [h, k])      # 直接插到第 k 个位置
    return queue

print(reconstruct_queue([[7, 0], [4, 4], [7, 1], [5, 0], [6, 1], [5, 2]]))
# [[5, 0], [7, 0], [5, 2], [6, 1], [4, 4], [7, 1]]
```

## 什么时候不能贪心

贪心反例的关键在于「选当前最优会堵死后面更好的组合」。0/1 背包按单位重量价值排序贪心会出错：容量 10，物品 A 重 6 价值 12、B 重 5 价值 9、C 重 5 价值 9，贪心先拿 A 得 12，剩下 4 装不下别的；最优是拿 B 和 C，总价值 18。硬币找零同理：面值 `[1, 3, 4]`、额度 6，贪心拿 4+1+1 共 3 枚，最优是 3+3 共 2 枚。

```python title="greedy_counterexample.py"
def greedy_coins(coins, amount):
    used = 0
    for c in sorted(coins, reverse=True):
        used += amount // c
        amount %= c
    return used if amount == 0 else -1

def dp_coins(coins, amount):
    dp = [float("inf")] * (amount + 1)
    dp[0] = 0
    for a in range(1, amount + 1):
        for c in coins:
            if c <= a:
                dp[a] = min(dp[a], dp[a - c] + 1)
    return dp[amount]

print(greedy_coins([1, 3, 4], 6), dp_coins([1, 3, 4], 6))  # 3 2
```

::: warn 贪心前先找反例
构造两个小数据：一个让贪心失败，一个让贪心与暴力一致。找不到反例不代表证明成立，但找到反例能立刻省下证明。
:::

## 常见坑与判断清单

| 问题 | 排序键或数据结构 |
| --- | --- |
| 最多不重叠区间 | 结束时间升序 |
| 最少会议室 | 开始时间升序 + 小根堆 |
| 合并区间 | 开始时间升序 |
| 最少箭引爆气球 | 右端点升序 |
| 根据身高重建队列 | 身高降序、k 升序 |
| Huffman 合并 | 权重小根堆 |

- **排序键选错**：区间类问题最常见的是把开始时间当成结束时间排序；先写清判断条件再定键。
- **相等元素的处理**：结束时间相同时顺序任意；重建队列时同身高要按 `k` 升序。
- **边界区间**：端点能否相接按题意决定（`start >= end` 还是 `start > end`）。
- **贪心换不来最优**：0/1 背包、面值不规整的硬币找零别硬套，先想 DP 或搜索。
- **跳跃游戏 II 的计数时机**：在 `i == cur_end` 时加一，不要在每个位置都加。

::: key 判断能不能贪心
先找反例，再写交换论证；两样都拿不出来就退回动态规划或搜索。
:::

## 小结

- 贪心需要贪心选择性质和最优子结构，与 DP 的区别是不枚举、不回退。
- 交换论证是证明贪心的标准方法：找第一个差异，替换，保持最优。
- 区间类问题多按结束时间或开始时间排序，配合堆或指针。
- 跳跃游戏用最远下标，加油站判断总油量并把起点后移。
- 分发糖果左右各扫一遍；摆动序列只数相邻差值符号的变化。
- Huffman 用堆合并最小权重；任务调度用堆模拟每一轮冷却。
- 贪心失效的典型是 0/1 背包和面值不规整的硬币找零。
- 常见坑：排序键、相等元素、区间端点开闭、计数时机。
