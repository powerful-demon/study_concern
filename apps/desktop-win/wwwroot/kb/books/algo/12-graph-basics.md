## 图的术语

图由顶点集合 V 和边集合 E 组成。边有方向叫有向图，没有方向叫无向图。度是顶点连接的边数，有向图分入度和出度。路径是相邻顶点有边相连的顶点序列，起终点相同的路径叫环，无向图中互相可达的极大顶点集合叫连通分量。边数接近 V² 的是稠密图，远小于 V² 的是稀疏图。

| 术语 | 说明 |
| --- | --- |
| 有向图、无向图 | 边是否有方向 |
| 度 | 无向图数边，有向图分入度与出度 |
| 路径、环 | 相邻有边的顶点序列；起终点相同为环 |
| 连通分量 | 无向图里互相可达的极大顶点集合 |
| 稠密、稀疏 | E 接近 V² 还是远小于 V² |

无向图中所有顶点的度数之和等于 2E（每条边贡献两个度），有向图中所有出度之和等于所有入度之和。没有边的孤立点也是一个连通分量。

## 三种表示

邻接矩阵用 n×n 的 0/1 矩阵存边，查边 O(1)，但空间 O(n²)、遍历所有边要 O(n²)，适合稠密图。邻接表给每个顶点挂一个邻居列表，空间 O(n+m)、遍历所有边 O(n+m)，但不能 O(1) 查一条边。链式前向星用 head、to、next 三个数组，C++ 里常见，空间 O(n+m)，常数小。

| 表示 | 空间 | 查边 | 遍历所有边 | 适用 |
| --- | --- | --- | --- | --- |
| 邻接矩阵 | O(n²) | O(1) | O(n²) | 稠密图 |
| 邻接表 | O(n+m) | O(deg) | O(n+m) | 稀疏图 |
| 链式前向星 | O(n+m) | O(deg) | O(n+m) | C++ 常用 |

```python title="graph_repr.py"
n = 4
edges = [(0, 1), (0, 2), (1, 3)]

matrix = [[0] * n for _ in range(n)]    # 邻接矩阵
for u, v in edges:
    matrix[u][v] = matrix[v][u] = 1

adj = [[] for _ in range(n)]             # 邻接表
for u, v in edges:
    adj[u].append(v)
    adj[v].append(u)

print(matrix[0][1], adj[1])              # 1 [0, 3]
```

```cpp title="forward_star.cpp"
#include <iostream>
#include <vector>

struct Edge { int to, next; };

int main() {
    const int n = 4;
    std::vector<int> head(n, -1);   // 第一条出边下标，-1 为空
    std::vector<Edge> edges;
    auto add_edge = [&](int u, int v) {
        edges.push_back({v, head[u]});
        head[u] = static_cast<int>(edges.size()) - 1;
    };
    add_edge(0, 1); add_edge(0, 2); add_edge(1, 3);
    for (int e = head[0]; e != -1; e = edges[e].next)
        std::cout << edges[e].to << ' ';    // 2 1，逆序
    std::cout << '\n';
}
```

## 广度优先搜索

BFS 用队列：起点入队并标记，每次弹出队头，把它所有未访问的邻点入队。先访问的节点经过的边数最少，所以在无权图里 BFS 给出最短步数。要按层序处理时用 `for _ in range(len(q))` 固定当前层节点数。时间 O(V+E)，空间 O(V)。

```python title="bfs_distance.py"
from collections import deque


def bfs_distance(graph, start):
    dist = {start: 0}
    q = deque([start])
    while q:
        u = q.popleft()
        for v in graph[u]:
            if v not in dist:        # 第一次访问就是最短路
                dist[v] = dist[u] + 1
                q.append(v)
    return dist
```

## 多源 BFS：腐烂的橘子

多源 BFS 把所有源点同时放进初始队列，它们当第 0 层，之后一起向外扩散，每扩一层代表一分钟。不能对每个源点单独跑 BFS。腐烂的橘子题：值为 2 的格子全入队，每轮把四个方向上相邻的 1 变成 2，最后还有新鲜橘子就返回 -1，否则返回轮数。

```python title="rotting_oranges.py"
from collections import deque


def oranges_rotting(grid):
    rows, cols = len(grid), len(grid[0])
    q = deque()
    fresh = 0
    for r in range(rows):
        for c in range(cols):
            if grid[r][c] == 2:
                q.append((r, c))         # 所有腐烂橘子同时入队
            elif grid[r][c] == 1:
                fresh += 1
    if fresh == 0:
        return 0
    minutes = 0
    while q and fresh:
        minutes += 1
        for _ in range(len(q)):          # 这一分钟的一层
            r, c = q.popleft()
            for dr, dc in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nr, nc = r + dr, c + dc
                if 0 <= nr < rows and 0 <= nc < cols and grid[nr][nc] == 1:
                    grid[nr][nc] = 2     # 原地标记
                    fresh -= 1
                    q.append((nr, nc))
    return minutes if fresh == 0 else -1
```

## 深度优先搜索

DFS 递归版：访问 u 后对每个未访问邻点递归。迭代版用显式栈；入栈时就标记，否则同一个点会被多个邻点重复压栈。DFS 可求连通分量、环检测、拓扑排序。遍历一次是 O(V+E) 时间、O(V) 空间。

```python title="dfs_components.py"
def count_components(n, graph):
    visited = [False] * n
    count = 0

    def dfs(u):
        visited[u] = True
        for v in graph[u]:
            if not visited[v]:
                dfs(v)

    for s in range(n):
        if not visited[s]:        # 孤立点也算一个分量
            count += 1
            dfs(s)
    return count
```

```python title="dfs_iterative.py"
def dfs_iterative(graph, start):
    seen = {start}
    stack = [start]
    order = []
    while stack:
        u = stack.pop()
        order.append(u)
        for v in graph[u]:
            if v not in seen:
                seen.add(v)        # 入栈时就标记，避免重复
                stack.append(v)
    return order
```

::: key BFS 与 DFS 只差取谁
两者都把图遍历一遍，O(V+E)。BFS 用队列（先进先出）按层走，适合无权图最短路；DFS 用栈或递归（后进先出）往深走，适合连通性、拓扑顺序和回溯。换容器就换了遍历顺序。
:::

## 网格搜索与原地标记

网格图把每个格子当顶点，只和上下左右四个方向相邻。方向数组写作 `((1,0), (-1,0), (0,1), (0,-1))`，走完一步要检查 `0 <= nr < rows and 0 <= nc < cols`。访问过的格子直接改成 0 或 `#`，用输入本身当 visited，省掉额外数组。岛屿数量就是每遇到一个 `1`，计数并 DFS 把整块沉成 `0`。

::: warn 原地标记要赶在递归前
在 `sink` 开头就把 `grid[r][c]` 改成 `0`，再去递归邻居。若先递归再标记，两个相邻格子会互相反复进入，直接栈溢出。
:::

```python title="num_islands.py"
def num_islands(grid):
    if not grid or not grid[0]:
        return 0
    rows, cols = len(grid), len(grid[0])
    count = 0
    dirs = ((1, 0), (-1, 0), (0, 1), (0, -1))

    def sink(r, c):
        grid[r][c] = "0"              # 原地改成水，代替 visited
        for dr, dc in dirs:
            nr, nc = r + dr, c + dc
            if 0 <= nr < rows and 0 <= nc < cols and grid[nr][nc] == "1":
                sink(nr, nc)

    for r in range(rows):
        for c in range(cols):
            if grid[r][c] == "1":
                count += 1
                sink(r, c)
    return count
```

被围绕的区域：边界上的 `O` 和外部连通，先把四条边上的 `O` 做 flood 标成 `#`，再扫全盘：剩下的 `O` 改成 `X`，`#` 还原成 `O`。从边界出发而不是从内部，才能分清谁被围住。

```python title="surrounded_regions.py"
def solve(board):
    if not board or not board[0]:
        return
    rows, cols = len(board), len(board[0])

    def mark(r, c):
        if 0 <= r < rows and 0 <= c < cols and board[r][c] == "O":
            board[r][c] = "#"          # 与边界连通的 O 先标记
            mark(r + 1, c)
            mark(r - 1, c)
            mark(r, c + 1)
            mark(r, c - 1)

    for r in range(rows):
        mark(r, 0)
        mark(r, cols - 1)
    for c in range(cols):
        mark(0, c)
        mark(rows - 1, c)
    for r in range(rows):
        for c in range(cols):
            if board[r][c] == "O":
                board[r][c] = "X"
            elif board[r][c] == "#":
                board[r][c] = "O"
```

## 拓扑排序：Kahn

拓扑排序（依赖顺序）把有向无环图的顶点排成一列，使每条边的起点都在终点之前。Kahn 算法：统计每个点的入度，所有入度 0 的点进队列；每次出队一个点就把它指向的后继入度减 1，减到 0 就入队。出队个数等于顶点数则成功，否则说明有向环。时间 O(V+E)，空间 O(V)。

::: tip 拓扑排序优先用 Kahn
Kahn 用入度表加队列，天然能判有环，也不怕深递归；DFS 后序写起来短，但图很深时会撞递归上限。
:::

```python title="topo_kahn.py"
from collections import deque


def topo_sort(num_courses, prereqs):
    # prereqs 的 [a, b] 表示学 a 前必须先学 b，即边 b -> a
    graph = [[] for _ in range(num_courses)]
    indegree = [0] * num_courses
    for a, b in prereqs:
        graph[b].append(a)
        indegree[a] += 1
    q = deque(i for i in range(num_courses) if indegree[i] == 0)
    order = []
    while q:
        u = q.popleft()
        order.append(u)
        for v in graph[u]:
            indegree[v] -= 1
            if indegree[v] == 0:
                q.append(v)
    return order if len(order) == num_courses else []
```

## 拓扑排序：DFS 后序

另一种做法用 DFS：状态 0 未访问、1 在栈上、2 已完成。遇到状态 1 的邻点说明有环，立即返回失败；节点完成时加入结果，最后整体反转，得到的就是拓扑序。时间 O(V+E)，空间 O(V)。图很深时递归会爆栈，这时优先选 Kahn。

```python title="topo_dfs.py"
def topo_dfs(num_courses, prereqs):
    graph = [[] for _ in range(num_courses)]
    for a, b in prereqs:
        graph[b].append(a)
    state = [0] * num_courses      # 0 未访问，1 在栈上，2 已完成
    order = []

    def dfs(u):
        state[u] = 1
        for v in graph[u]:
            if state[v] == 1:
                return False       # 遇到栈上的点，有环
            if state[v] == 0 and not dfs(v):
                return False
        state[u] = 2
        order.append(u)            # 后序：先完成的后进
        return True

    for i in range(num_courses):
        if state[i] == 0 and not dfs(i):
            return []
    return order[::-1]
```

## 二分图判定

二分图是顶点能分成两组、每条边都跨组的图。染色法：对每个未染色点染 0，用 BFS 或 DFS 让邻居染相反的颜色（`color[v] = color[u] ^ 1`）；如果碰到同色邻点就失败。必须对所有点循环，图的每个连通分量都要染到，孤立点不算矛盾。时间 O(V+E)。

```python title="bipartite.py"
from collections import deque


def is_bipartite(graph):  # 颜色 0/1 交替染色
    color = {}
    for s in graph:
        if s in color:
            continue
        color[s] = 0
        q = deque([s])
        while q:
            u = q.popleft()
            for v in graph[u]:
                if v not in color:
                    color[v] = color[u] ^ 1
                    q.append(v)
                elif color[v] == color[u]:
                    return False
    return True
```

## 并查集预告

并查集（Union-Find）维护动态连通关系：`find(x)` 返回集合代表，`union(a, b)` 合并两个集合。路径压缩加按秩合并后，均摊复杂度接近 O(1)。它适合「一边加边、一边问是否连通」的在线问题，比反复 BFS 快得多。第 14 章会展开它和最小生成树的配合。

## 常见坑

- **重复访问**：visited 要在入队、入栈时就标记，而不是出队时才标；否则同一节点会重复入队。
- **递归深度**：链状图深达 V，Python 默认递归上限约 1000，改迭代或调大 `sys.setrecursionlimit`。
- **孤立点**：连通分量、二分图判定、拓扑排序都要循环全部顶点，不能只从一个起点出发。
- **下标体系**：题目常输入 1 到 n 的编号，数组按 0 到 n-1 很省事，转换时别漏掉减一。
- **边的方向**：课程表的 `[a, b]` 是「先 b 后 a」，建图要写成 `b -> a`，写反会找不到起点。
- **BFS 不能求带权最短路**：无权图才是步数；带权要 Dijkstra（第 13 章）。

## 小结

- 图分有向与无向，度分入度出度，还有路径、环、连通分量、稠密与稀疏的概念。
- 三表示：邻接矩阵 O(n²) 空间查边 O(1)，邻接表 O(n+m)，链式前向星是 C++ 常用写法。
- BFS 用队列，按层走，无权图上第一次访问的距离就是最短步数；多源 BFS 把所有源点同时入队。
- DFS 用递归或显式栈，能求连通分量；网格搜索用四方向、边界检查、原地标记当 visited。
- 拓扑排序用 Kahn（入度表 + 队列）或 DFS 后序，出队数少于顶点数说明有环。
- 二分图用染色法，每个连通分量都要染；并查集留在第 14 章。
- 常见坑：标记时机、递归深度、孤立点、1-indexed 与 0-indexed 混用、边方向写反。
