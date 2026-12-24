## 最短路径

最短路径的变体虽多，动手前只需分清三件事：起点有几个、边权有没有负数、图里有没有负环。

| 场景 | 边权 | 算法 | 复杂度 |
| --- | --- | --- | --- |
| 单源最短路 | 非负 | Dijkstra + 堆 | `O((V+E) log V)` |
| 单源最短路 | 含负权、无负环 | Bellman-Ford | `O(VE)` |
| 单源最短路 | 只有 0 和 1 | 0-1 BFS | `O(V+E)` |
| 多源最短路 | 任意（无负环） | Floyd-Warshall | `O(n^3)` |
| 判负环 | 含负权 | Bellman-Ford 第 V 轮 | `O(VE)` |

统一约定：邻接表 `graph[u]` 存若干 `(v, w)`，无向边存两条有向边。

```python title="graph_repr.py"
graph = {                    # graph[u] = [(v, w), ...]
    "A": [("B", 4), ("C", 2)],
    "B": [("C", 1), ("D", 5)],
    "C": [("D", 3)],
}
# 无向边要同时加 (u, v, w) 和 (v, u, w)
```

## Dijkstra：贪心为什么正确

前提是所有边权非负。每轮从未确定的点里取 `dist` 最小的一个，认定它已经最短：另一条更短的路必须经过某个未确定的点，而那个点的距离不会更小，绕过去只会更长。堆优化把取最小交给优先队列，复杂度 `O((V+E) log V)`。弹出旧记录（`d > dist[u]`）要跳过；终点首次弹出即可返回。

```python title="dijkstra_heap.py"
import heapq

def dijkstra(graph, start):
    dist = {u: float("inf") for u in graph}
    dist[start] = 0
    heap = [(0, start)]
    while heap:
        d, u = heapq.heappop(heap)
        if d > dist[u]:          # 旧记录，跳过
            continue
        for v, w in graph[u]:
            if d + w < dist[v]:  # 松弛
                dist[v] = d + w
                heapq.heappush(heap, (d + w, v))
    return dist
```

负权边会推翻这个前提。看下面这个三点图：

```python title="dijkstra_negative.py"
# A->B=2, A->C=5, C->B=-4，正确答案 A->C->B = 1
graph = {"A": [("B", 2), ("C", 5)], "B": [], "C": [("B", -4)]}
dist = {u: float("inf") for u in graph}
dist["A"], done = 0, set()
for _ in graph:
    u = min(set(graph) - done, key=dist.get)   # 未定点中最近者
    done.add(u)                                # 认定已最短
    for v, w in graph[u]:
        if v not in done:
            dist[v] = min(dist[v], dist[u] + w)
print(dist["B"])               # 打印 2，正确结果是 1
```

::: warn Dijkstra 不能碰负权
A 出堆时先把 B 定为 2，之后即使发现 A->C->B 更短也不会回头。有负权边就改用 Bellman-Ford。
:::

## Bellman-Ford：逐轮松弛与负环

`dist[start] = 0`，每条边都试一遍松弛，重复 `V-1` 轮（一条最短路最多 `V-1` 条边）。第 V 轮还能松弛，说明存在从源点可达的负环，最短路没有定义。复杂度 `O(VE)`，空间 `O(V+E)`，一轮没有更新可提前结束。负环检测只对源点可达的环生效，想检测全图就加一个虚拟源点连向所有点。

```python title="bellman_ford.py"
def bellman_ford(n, edges, start):
    dist = [float("inf")] * n
    dist[start] = 0
    for _ in range(n - 1):          # 最多 n-1 轮
        changed = False
        for u, v, w in edges:
            if dist[u] + w < dist[v]:
                dist[v] = dist[u] + w
                changed = True
        if not changed:             # 提前收敛
            break
    for u, v, w in edges:           # 第 n 轮还能松弛 = 负环
        if dist[u] + w < dist[v]:
            return None
    return dist
```

## SPFA：队列优化与它的名声

SPFA 是 Bellman-Ford 的队列实现：只有被松弛成功的点才入队，出队时再松弛邻居。平均很快，最坏 `O(VE)`，网格图就能把它卡满。判负环常用「入队次数达到 V」。竞赛里说「SPFA 已死」，指不要赌数据不卡它；工程里最坏不可控，同样不建议用。

```python title="spfa.py"
from collections import deque

def spfa(n, graph, start):
    dist = [float("inf")] * n
    in_queue = [False] * n
    count = [0] * n                  # 入队次数
    dist[start] = 0
    q = deque([start])
    in_queue[start] = True
    while q:
        u = q.popleft()
        in_queue[u] = False
        for v, w in graph[u]:
            if dist[u] + w < dist[v]:
                dist[v] = dist[u] + w
                count[v] += 1
                if count[v] >= n:    # 入队 n 次，有负环
                    return None
                if not in_queue[v]:
                    in_queue[v] = True
                    q.append(v)
    return dist
```

::: note SPFA 的适用口径
没有负权一律 Dijkstra；有负权就用 Bellman-Ford 或 SPFA。写 SPFA 必须带负环判断，否则可能死循环。
:::

## Floyd-Warshall：三重循环的顺序

可以处理负权边，但不能有负环；点数几百最合适。`dist[i][j]` 表示 i 到 j 的最短路，k 必须在最外层，表示「只允许经过编号不超过 k 的点中转」。复杂度 `O(n^3)`，空间 `O(n^2)`。初始化 `dist[i][i] = 0`，重边取最小；用整数 INF 时内层要判断两端都可达。传递闭包把矩阵换成布尔、`min` 换成或，`k` 同样在最外层。

```python title="floyd.py"
INF = float("inf")

def floyd(n, edges):
    dist = [[INF] * n for _ in range(n)]
    for i in range(n):
        dist[i][i] = 0
    for u, v, w in edges:
        dist[u][v] = min(dist[u][v], w)   # 重边取最小
    for k in range(n):                    # 中转点在最外层
        for i in range(n):
            if dist[i][k] == INF:
                continue
            for j in range(n):
                nd = dist[i][k] + dist[k][j]
                if nd < dist[i][j]:
                    dist[i][j] = nd
    return dist
```

## 0-1 BFS：边权只有 0 和 1

边权只有 0 和 1 时，双端队列可以在 `O(V+E)` 内求出最短路。关键在让队列里的距离保持非降：松弛成功的点，边权为 0 推到队首（距离不变），为 1 放到队尾（距离加一）。队列里允许重复点，别像普通 BFS 那样一入队就标记 visited，否则会错过更短的路。

```python title="zero_one_bfs.py"
from collections import deque

def zero_one_bfs(n, graph, start):
    dist = [float("inf")] * n
    dist[start] = 0
    dq = deque([start])
    while dq:
        u = dq.popleft()
        for v, w in graph[u]:
            nd = dist[u] + w
            if nd >= dist[v]:
                continue
            dist[v] = nd
            if w == 0:
                dq.appendleft(v)     # 0 权边进队首
            else:
                dq.append(v)         # 1 权边进队尾
    return dist
```

## A*：给 Dijkstra 一个方向

A* 按 `f(n) = g(n) + h(n)` 排序：`g` 是起点到 n 的已知代价，`h` 是到终点剩余代价的估计。只要 `h` 从不高估真实剩余距离（admissible，可采纳），终点首次弹出就是最优解；若还满足三角不等式，每个点只会被有效扩展一次。`h ≡ 0` 时退化成 Dijkstra。`h` 越准扩展越少；高估破坏最优性，过于保守则没有加速。

```python title="astar_graph.py"
import heapq

def astar(graph, h, start, goal):
    g = {start: 0}
    heap = [(h[start], 0, start)]
    while heap:
        _, cost, u = heapq.heappop(heap)
        if u == goal:                    # 终点首次弹出即最短
            return cost
        if cost > g.get(u, float("inf")):
            continue
        for v, w in graph[u]:
            ng = cost + w
            if ng < g.get(v, float("inf")):
                g[v] = ng
                heapq.heappush(heap, (ng + h[v], ng, v))
    return -1

graph = {0: [(1, 2), (2, 4)], 1: [(3, 4)], 2: [(3, 1)], 3: []}
h = {0: 3, 1: 2, 2: 1, 3: 0}          # 曼哈顿距离，可采纳
print(astar(graph, h, 0, 3))          # 5
```

## 路径还原、最短路计数与分层图

路径还原用 `prev[v] = u` 记录松弛成功时的前驱，最后从终点沿 `prev` 回退再翻转。最短路计数在松弛时同步完成：`nd < dist[v]` 重置 `ways[v] = ways[u]`，`nd == dist[v]` 累加 `ways[v] += ways[u]`；它依赖按距离不减的处理顺序，有零权边时要分层。条数可能指数级，通常要求取模。

```python title="count_paths.py"
import heapq

def count_paths(graph, start, target):
    dist = {u: float("inf") for u in graph}
    ways = {u: 0 for u in graph}
    dist[start], ways[start] = 0, 1
    heap = [(0, start)]
    while heap:
        d, u = heapq.heappop(heap)
        if d > dist[u]:
            continue
        for v, w in graph[u]:
            if d + w < dist[v]:
                dist[v], ways[v] = d + w, ways[u]    # 更短，重置
                heapq.heappush(heap, (d + w, v))
            elif d + w == dist[v]:
                ways[v] += ways[u]                   # 一样短，累加
    return dist[target], ways[target]
```

分层图把额外状态变成图的维度。比如每条边可选免费或付费，就把节点拆成 `(u, used)`：付费边留在本层，免费边连向下一层，然后在新图上跑最短路。

```python title="layered_graph.py"
import heapq

def min_cost(graph, start, target, k):
    dist = {(start, 0): 0}                 # 状态：(点, 已用次数)
    heap = [(0, start, 0)]
    while heap:
        d, u, used = heapq.heappop(heap)
        if d > dist[(u, used)]:
            continue
        for v, w in graph[u]:
            moves = [(v, used, d + w)]      # 正常付费
            if used < k:
                moves.append((v, used + 1, d))   # 免费一次
            for nv, nu, nd in moves:
                if nd < dist.get((nv, nu), float("inf")):
                    dist[(nv, nu)] = nd
                    heapq.heappush(heap, (nd, nv, nu))
    return min(dist.get((target, u), float("inf"))
               for u in range(k + 1))
```

## 常见坑与算法选择

- **重边**：邻接表允许多条边，Dijkstra、Bellman-Ford 会自动处理；Floyd 初始化取 `min`。
- **自环**：非负自环无害；负自环就是负环，Bellman-Ford 能判出来。
- **INF 溢出**：Python 的 `float("inf")` 安全；C++ 用整数 INF 要判断 `dist[u] != INF`，别让 `INF + w` 变成负数。
- **提前返回**：只有「弹出时 `d == dist[u]` 且 `u` 是终点」才能返回；计数题不能提前结束。

## 小结

- 先分类：起点个数、边权符号、有无负环，三者决定算法。
- Dijkstra 依赖非负权，堆优化 `O((V+E) log V)`，旧记录要跳过。
- Bellman-Ford 松弛 `V-1` 轮，第 `V` 轮还能松弛即有负环。
- SPFA 是队列优化，最坏与 Bellman-Ford 同阶，别赌数据。
- Floyd-Warshall 的 `k` 必须在最外层，适合多源最短路与传递闭包。
- 边权只有 0 和 1 时用 0-1 BFS，复杂度 `O(V+E)`。
- A* 是带启发函数的 Dijkstra，`h` 可采纳才保证最优。
- 路径还原用 `prev`，计数在松弛时累加，多层状态建分层图。
