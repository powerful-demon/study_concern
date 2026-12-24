## 树状数组

### lowbit 与结构

树状数组（Fenwick Tree）用一个数组维护前缀信息。核心是 `lowbit(x) = x & -x`，它取到 x 的二进制最低位的 1 所代表的值。`tree[i]` 管理区间 `[i - lowbit(i) + 1, i]` 的和。

```python title="fenwick.py"
class Fenwick:
    def __init__(self, n):
        self.n = n
        self.tree = [0] * (n + 1)

    def add(self, i, delta):
        while i <= self.n:
            self.tree[i] += delta
            i += i & -i

    def prefix(self, i):
        total = 0
        while i > 0:
            total += self.tree[i]
            i -= i & -i
        return total

    def range_sum(self, l, r):
        return self.prefix(r) - self.prefix(l - 1)
```

下标从 1 开始。修改和查询都是 `O(log n)`，常数比线段树小，代码也短。

### 单点修改与区间查询

上面的实现就是「单点加、前缀和」。求区间和用两个前缀相减。适合：动态前缀和、逆序对计数、动态排名。

### 区间修改与单点查询

把树状数组维护在差分数组上：区间 `[l, r]` 加 v 变成 `add(l, v)` 和 `add(r+1, -v)`，单点查询就是前缀和。这样区间修改、单点查询都是 `O(log n)`。

::: note
树状数组能做的事线段树都能做，但树状数组常数更小、代码更短。能用树状数组就别上线段树。
:::

## 线段树

### 结构与建树

线段树把区间二分，每个节点存一个区间的统计值。数组实现时，节点 `i` 的左右孩子是 `2i` 和 `2i+1`：

```python title="segment_tree.py"
class SegTree:
    def __init__(self, nums):
        self.n = len(nums)
        self.tree = [0] * (4 * self.n)
        self.build(1, 0, self.n - 1, nums)

    def build(self, node, lo, hi, nums):
        if lo == hi:
            self.tree[node] = nums[lo]
            return
        mid = (lo + hi) // 2
        self.build(node * 2, lo, mid, nums)
        self.build(node * 2 + 1, mid + 1, hi, nums)
        self.tree[node] = self.tree[node * 2] + self.tree[node * 2 + 1]

    def query(self, node, lo, hi, l, r):
        if r < lo or hi < l:
            return 0
        if l <= lo and hi <= r:
            return self.tree[node]
        mid = (lo + hi) // 2
        return (self.query(node * 2, lo, mid, l, r)
                + self.query(node * 2 + 1, mid + 1, hi, l, r))
```

建树 `O(n)`，单次查询 `O(log n)`。

### 懒标记

区间修改如果每次都递归到叶子，复杂度会退化。懒标记（lazy）把「这个区间整体加了 v」记下来，等到需要访问子区间时再下推：

```python title="lazy_seg.py"
def apply(node, lo, hi, v, tree, lazy):
    tree[node] += v * (hi - lo + 1)
    lazy[node] += v

def push(node, lo, hi, tree, lazy):
    if lazy[node] == 0 or lo == hi:
        return
    mid = (lo + hi) // 2
    apply(node * 2, lo, mid, lazy[node], tree, lazy)
    apply(node * 2 + 1, mid + 1, hi, lazy[node], tree, lazy)
    lazy[node] = 0
```

修改和查询都带着懒标记下推，均摊 `O(log n)`。懒标记的难点在「标记怎么合并」和「下推时机」，写之前先把这两件事定义清楚。

### 离散化与动态开点

值域很大但实际出现的点不多时，先把所有坐标收集起来排序去重（离散化），再建线段树。如果连坐标数量都很大、但操作次数有限，可以用动态开点：只在实际访问到的节点上分配空间。

## ST 表与 RMQ

### 稀疏表

ST 表用于「静态数组、多次区间最值查询」。预处理 `st[k][i]` 表示从 i 开始长度为 `2^k` 的区间最值：

```python title="sparse_table.py"
import math

def build_st(nums):
    n = len(nums)
    k = n.bit_length()
    st = [[0] * n for _ in range(k)]
    st[0] = nums[:]
    for j in range(1, k):
        step = 1 << (j - 1)
        for i in range(n - (1 << j) + 1):
            st[j][i] = min(st[j - 1][i], st[j - 1][i + step])
    return st

def query(st, l, r):
    j = (r - l + 1).bit_length() - 1
    return min(st[j][l], st[j][r - (1 << j) + 1])
```

预处理 `O(n log n)`，查询 `O(1)`。

### 适用条件

ST 表不支持修改。数组一旦要动态更新，就得换线段树或树状数组。查询可重复贡献（最值、GCD）时才能用「两个重叠区间」拼出答案，区间和不行。

## 扫描线与计算几何入门

### 扫描线求矩形面积

把矩形拆成「左边进入」「右边离开」两条竖边，按 x 排序，用线段树维护当前被覆盖的 y 长度，累加面积：

```text title="sweep-line.txt"
事件：(x, y1, y2, type)
type = +1 表示进入，-1 表示离开
按 x 排序后依次处理：
  面积 += 当前覆盖长度 * (x - 上一个 x)
  更新 y 区间覆盖计数
```

这是「离线 + 数据结构」的典型组合。

### 向量与叉积

二维向量 `(x, y)` 的叉积 `a × b = ax*by - ay*bx`：

- 大于 0：b 在 a 的逆时针方向。
- 小于 0：b 在 a 的顺时针方向。
- 等于 0：共线。

叉积可以用来判断三点转向、线段相交、求多边形面积（鞋带公式）。

### 凸包

Andrew 算法：按 x 排序，先求下凸壳再求上凸壳，用叉积保证「左转」：

```python title="convex_hull.py"
def cross(o, a, b):
    return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

def convex_hull(points):
    pts = sorted(set(points))
    if len(pts) <= 1:
        return pts
    lower = []
    for p in pts:
        while len(lower) >= 2 and cross(lower[-2], lower[-1], p) <= 0:
            lower.pop()
        lower.append(p)
    upper = []
    for p in reversed(pts):
        while len(upper) >= 2 and cross(upper[-2], upper[-1], p) <= 0:
            upper.pop()
        upper.append(p)
    return lower[:-1] + upper[:-1]
```

复杂度 `O(n log n)`，主要花在排序上。

## 分块与莫队

### 分块

把数组切成大小约 `√n` 的块，整块打标记、零散元素暴力处理。单次区间操作 `O(√n)`，代码比线段树简单，适合「线段树写不动」的题。

### 莫队

莫队用于离线区间查询：把查询按左端点所在块排序，块内按右端点排序，通过移动 `[l, r]` 两个指针增量维护答案。总移动次数约 `O(n√n)`，适合「增加/删除一个元素容易、合并两个区间困难」的统计题。

::: warn
莫队依赖「答案可以增量更新」。如果删掉一个元素后无法快速恢复答案，就不适合莫队。
:::

## 图论进阶专题

### 强连通分量与缩点

有向图中，任意两点互相可达的极大点集叫强连通分量（SCC）。Tarjan 用一次 DFS，配合 `dfn`（访问时间）和 `low`（能回溯到的最早时间）求 SCC：

```python title="tarjan_scc.py"
def tarjan(n, graph):
    dfn = [0] * n
    low = [0] * n
    on_stack = [False] * n
    stack = []
    timer = 0
    comp = [-1] * n
    count = 0

    def dfs(u):
        nonlocal timer, count
        timer += 1
        dfn[u] = low[u] = timer
        stack.append(u)
        on_stack[u] = True
        for v in graph[u]:
            if dfn[v] == 0:
                dfs(v)
                low[u] = min(low[u], low[v])
            elif on_stack[v]:
                low[u] = min(low[u], dfn[v])
        if low[u] == dfn[u]:
            while True:
                v = stack.pop()
                on_stack[v] = False
                comp[v] = count
                if v == u:
                    break
            count += 1

    for u in range(n):
        if dfn[u] == 0:
            dfs(u)
    return comp, count
```

求出 SCC 后缩点，有向图就变成 DAG，可以接拓扑排序和 DP。这是「有向图 + 环」类问题的标准套路。

### 割点与桥

无向图中，删掉一个点会让连通分量增加，这个点是割点；删掉一条边会断开，这条边是桥。同样用 `dfn`/`low` 判断：`low[v] >= dfn[u]` 时 u 是割点，`low[v] > dfn[u]` 时边 `(u, v)` 是桥。注意根节点要单独判断（至少两个子树）。

### 二分图匹配

二分图的最大匹配可以用匈牙利算法：对左边每个点尝试找增广路，找到就把匹配数加一：

```python title="hungarian.py"
def hungarian(n, m, adj):
    match = [-1] * m

    def dfs(u, seen):
        for v in adj[u]:
            if seen[v]:
                continue
            seen[v] = True
            if match[v] == -1 or dfs(match[v], seen):
                match[v] = u
                return True
        return False

    result = 0
    for u in range(n):
        if dfs(u, [False] * m):
            result += 1
    return result
```

复杂度 `O(VE)`。二分图匹配能解决「任务分配」「课程安排」「棋盘覆盖」一类问题。

### 网络流与最大流

网络流把边看成有容量的管道，求从源点到汇点的最大流量。Dinic 的思路是「BFS 分层 + DFS 多路增广」：

```text title="dinic-flow.txt"
while BFS 能从源点到达汇点:
    在分层图上反复 DFS 找增广路
    每条增广路减去瓶颈容量，反向边加上
最大流 = 所有增广流量之和
```

最大流最小割定理：最大流等于最小割容量。很多「最少删多少」「最多能安排多少」的题可以建模成网络流，但代码量大，面试中出现频率不高。

### 欧拉路径

一笔画问题：每条边恰好走一次。存在欧拉路径的条件是「奇度顶点为 0 或 2 个」（无向图），或「至多一个点出度比入度大 1、一个点入度比出度大 1」（有向图）。求路径用 Hierholzer 算法：DFS 走到不能走，回溯时把点加入结果，最后反转。

## 题型地图

### 按数据范围选

| 数据范围 | 优先考虑 |
| --- | --- |
| `n ≤ 20` | 状压 DP、枚举子集、回溯 |
| `n ≤ 100` | Floyd、区间 DP、三重循环 |
| `n ≤ 1000` | 二维 DP、双重循环 |
| `n ≤ 10^5` | 排序、二分、堆、并查集、树状数组 |
| `n ≤ 10^6` | 线性扫描、前缀和、双指针 |
| 值域很小 | 计数排序、桶、直接数组 |
| 多次区间查询、无修改 | 前缀和、ST 表 |
| 多次区间查询、有修改 | 树状数组、线段树 |

### 按问法选

- 「是否存在」：哈希、二分、双指针。
- 「有多少种」：DP、组合数学、容斥。
- 「最短/最少」：BFS、Dijkstra、DP。
- 「最大/最小」：二分答案、贪心、DP、堆。
- 「第 k 小」：堆、快速选择、二分。
- 「最早完成」：拓扑排序、贪心。
- 「连通/分组」：并查集、DFS。
- 「区间统计」：前缀和、树状数组、线段树。

## 复杂度速查

### 常见操作

| 操作 | 数组 | 链表 | 哈希 | 堆 | 平衡树 |
| --- | --- | --- | --- | --- | --- |
| 随机访问 | `O(1)` | `O(n)` | — | — | — |
| 头部插入 | `O(n)` | `O(1)` | `O(1)` | — | `O(log n)` |
| 查找 | `O(n)` | `O(n)` | 平均 `O(1)` | `O(n)` | `O(log n)` |
| 取最值 | `O(n)` | `O(n)` | — | `O(1)` | `O(log n)` |
| 有序遍历 | `O(n log n)` | `O(n log n)` | — | — | `O(n)` |

### 常见算法

| 算法 | 时间 | 空间 |
| --- | --- | --- |
| 归并排序 | `O(n log n)` | `O(n)` |
| 快速排序 | 平均 `O(n log n)` | `O(log n)` |
| 堆排序 | `O(n log n)` | `O(1)` |
| 二分查找 | `O(log n)` | `O(1)` |
| BFS / DFS | `O(V + E)` | `O(V)` |
| Dijkstra（堆） | `O((V+E) log V)` | `O(V)` |
| Bellman-Ford | `O(VE)` | `O(V)` |
| Floyd | `O(V³)` | `O(V²)` |
| 并查集 | 近似 `O(1)` 每次 | `O(n)` |
| 01 背包 | `O(nW)` | `O(W)` |
| LCS | `O(nm)` | `O(nm)` |

## 面试与调试清单

### 面试流程

1. **复述题意**：输入、输出、边界、数据范围，确认没理解错。
2. **说暴力解**：先给出能跑的方案和复杂度，再谈优化。
3. **选结构**：根据操作和范围选数据结构，说清为什么。
4. **写代码**：先写主逻辑，再补边界；变量名要能读懂。
5. **手动跑样例**：用一个小例子走一遍，检查下标和循环边界。
6. **说复杂度**：时间、空间都要说，最好能指出瓶颈在哪。

### 调试清单

- 空输入、单元素、全相同元素。
- 下标从 0 还是 1 开始，循环是开区间还是闭区间。
- 整数溢出（C++ 对照）、Python 的负数取模。
- 递归深度、是否重复访问、是否恢复现场。
- 哈希键是否可哈希，是否用了可变对象。
- 排序是否稳定，比较器是否满足严格弱序。
- 结果是否需要取模，取模是否在每一步都做。

## 常见误区

- **上来就写高级结构**：数据范围小的时候，暴力更省时间也更不容易错。
- **忽略离散化**：值域 10^9 但只有 10^5 个点，直接开数组会爆内存。
- **线段树懒标记下推时机错**：查询和修改前都要下推，漏一处结果就错。
- **ST 表用于带修改的题**：ST 表是静态结构，改一个点就要重建。
- **莫队用于无法增量更新的统计**：删除操作不可逆时，莫队不成立。

## 小结

- 树状数组用 lowbit 维护前缀信息，单点修改和前缀查询都是 `O(log n)`，常数小。
- 线段树能处理区间修改与查询，懒标记把区间操作降到 `O(log n)`，难点在标记合并与下推。
- ST 表适合静态区间最值，预处理 `O(n log n)`、查询 `O(1)`，不支持修改。
- 扫描线把二维面积问题转成一维区间覆盖，配合线段树使用。
- 凸包用叉积判转向，Andrew 算法排序后两遍扫描即可。
- 分块用 `O(√n)` 的单次代价换取简单实现，莫队适合可增量更新的离线区间查询。
- 题型地图按数据范围和问法两条线定位算法，比凭感觉试要快。
- 面试先复述题意、给暴力解、再说优化；调试从空输入和边界开始。
