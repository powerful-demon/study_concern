## 最小生成树与并查集

最小生成树（MST）在连通带权图里选 `V-1` 条边，使所有点连通且总权重最小；主角是并查集和两种贪心算法。

| 问题 | 工具 | 复杂度 |
| --- | --- | --- |
| 判断连通、合并集合 | 并查集 | 均摊 `O(α(n))` |
| 无向图最小生成树 | Kruskal | `O(E log E)` |
| 稠密图最小生成树 | Prim（朴素） | `O(V^2)` |
| 稀疏图最小生成树 | Prim + 堆 | `O((V+E) log V)` |

## 并查集：只关心连通性

`parent[x]` 指向父节点，根指向自己。`find` 沿父链到根，`union` 把两个根相连。不加优化树高可退化到 `n`。路径压缩在查找时把沿途节点挂到根，按秩或按大小合并总把矮树挂到高树下，树高不超过 `log n`。两者合用均摊 `O(α(n))`，反阿克曼函数，实际近乎常数。

```python title="dsu.py"
class DSU:
    def __init__(self, n):
        self.parent = list(range(n))
        self.size = [1] * n
        self.count = n                # 连通分量数

    def find(self, x):
        while self.parent[x] != x:
            self.parent[x] = self.parent[self.parent[x]]
            x = self.parent[x]
        return x

    def union(self, a, b):
        ra, rb = self.find(a), self.find(b)
        if ra == rb:
            return False
        if self.size[ra] < self.size[rb]:
            ra, rb = rb, ra
        self.parent[rb] = ra
        self.size[ra] += self.size[rb]
        self.count -= 1
        return True
```

::: tip 模板只写一遍
`parent`、`size`、`find`、`union` 四个部件背下来，后面所有并查集题目都是在这个骨架上加东西。
:::

## 并查集的常见应用

典型题有两类：问无向图的连通分量数（朋友圈）；给 `a==b`、`a!=b` 的等式判断赋值是否存在。做法都是先合并相等约束，再用不等约束找矛盾；等式题必须两遍扫描，反过来做会误判。

```python title="friend_circles.py"
def count_circles(graph):
    n = len(graph)
    parent = list(range(n))

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    circles = n
    for i in range(n):
        for j in graph[i]:
            ri, rj = find(i), find(j)
            if ri != rj:
                parent[ri] = rj
                circles -= 1
    return circles
```

```python title="equations.py"
def check_equations(equations):
    parent = {}

    def find(x):
        parent.setdefault(x, x)
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    for eq in equations:               # 第一遍只处理相等
        parent[find(eq[0])] = find(eq[3])
    for eq in equations:               # 第二遍检查不等
        if eq[1] == "!" and find(eq[0]) == find(eq[3]):
            return False
    return True
```

## 带权并查集：维护到根的偏移

带权并查集额外记录每个点到父节点的关系量 `rel[x]`。`find` 返回后把 `rel[x]` 累加到根：加法模型（食物链，模 3）用 `(rel[x] + rel[p]) % 3`，乘法模型（除法求值）用 `weight[x] *= weight[p]`。合并时由约束算出两根之间的关系再挂接。

```python title="food_chain.py"
# 关系编码：0 同类，1 x 吃 parent，2 parent 吃 x
def solve(n, statements):
    parent = list(range(n + 1))
    rel = [0] * (n + 1)                # x 相对 parent[x]

    def find(x):
        if parent[x] != x:
            p = parent[x]
            parent[x] = find(p)
            rel[x] = (rel[x] + rel[p]) % 3
        return parent[x]

    fake = 0
    for kind, x, y in statements:
        if x > n or y > n:
            fake += 1
            continue
        rx, ry = find(x), find(y)
        want = 0 if kind == 1 else 1    # 要求同类或 x 吃 y
        if rx == ry:
            if (rel[x] - rel[y]) % 3 != want:
                fake += 1
        else:
            parent[rx] = ry
            rel[rx] = (rel[y] - rel[x] + want) % 3
    return fake
```

```python title="ratio_dsu.py"
def evaluate(equations, values, queries):
    parent, weight = {}, {}           # weight[x] = value[x]/value[parent]

    def find(x):
        parent.setdefault(x, x)
        weight.setdefault(x, 1.0)
        if parent[x] != x:
            p = parent[x]
            parent[x] = find(p)
            weight[x] *= weight[p]
        return parent[x]

    for (a, b), v in zip(equations, values):
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[ra] = rb
            weight[ra] = v * weight[b] / weight[a]
    result = []
    for a, b in queries:
        ra, rb = find(a), find(b)
        result.append(weight[a] / weight[b] if ra == rb else -1.0)
    return result
```

::: warn 带权并查集的更新顺序
`find` 里必须先用旧父节点 `p` 递归，再用更新后的 `rel[p]` 累加 `rel[x]`；先改 `parent[x]` 再算关系，结果全错。
:::

## 最小生成树：割性质与 Kruskal

割性质：把点集分成 S 和 V-S，横跨这个割的最小边一定属于某棵 MST。Kruskal 按权重排序所有边，依次尝试加入，两端已连通就跳过（否则成环），选够 `V-1` 条边为止。排序是瓶颈，复杂度 `O(E log E)`，适合稀疏图；判断成环靠并查集。

```python title="has_cycle.py"
def has_cycle(n, edges):
    parent = list(range(n))

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    for u, v in edges:
        ru, rv = find(u), find(v)
        if ru == rv:                   # 两端已连通，这条边成环
            return True
        parent[ru] = rv
    return False
```

```python title="kruskal.py"
def kruskal(n, edges):
    parent = list(range(n))

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    total, used = 0, []
    for u, v, w in sorted(edges, key=lambda e: e[2]):
        ru, rv = find(u), find(v)
        if ru == rv:
            continue
        parent[ru] = rv
        total += w
        used.append((u, v, w))
        if len(used) == n - 1:         # 选够 n-1 条即可停
            break
    if len(used) != n - 1:             # 图不连通
        return None
    return total, used
```

## Prim：按点扩展

Prim 从任意点开始，每次挑「已选点连向未选点」的最小边，把新点拉进树。朴素实现每轮扫所有点，`O(V^2)`，适合稠密图；优先队列维护最近边，`O((V+E) log V)`，适合稀疏图。

| 对比 | Kruskal | Prim |
| --- | --- | --- |
| 扩展对象 | 按边 | 按点 |
| 复杂度 | `O(E log E)` | `O((V+E) log V)` 或 `O(V^2)` |
| 适合图 | 稀疏图 | 稠密图（朴素） |
| 是否依赖排序 | 是 | 否 |
| 处理不连通图 | 得到最小生成森林 | 需换起点补全 |

```python title="prim.py"
import heapq

def prim(n, graph, start=0):
    dist = [float("inf")] * n           # 到当前生成树的最短边
    dist[start] = 0
    used = [False] * n
    total = 0
    heap = [(0, start)]
    while heap:
        w, u = heapq.heappop(heap)
        if used[u]:
            continue
        used[u] = True                  # 把 u 加入生成树
        total += w
        for v, nw in graph[u]:
            if not used[v] and nw < dist[v]:
                dist[v] = nw
                heapq.heappush(heap, (nw, v))
    return total if all(used) else None

graph = [[(1, 1), (2, 3)], [(2, 2), (3, 4)], [(3, 5)], []]
print(prim(4, graph))                   # 7
```

## 瓶颈生成树、唯一性与次小生成树

瓶颈生成树要求最大边权最小。MST 就是最小瓶颈生成树：MST 上两点间路径的最大边，等于所有路径里最小的「最大边」，把路径代价定义为最大边权跑 Dijkstra 变体即可求出。MST 唯一性：边权两两不同时唯一；有同权边时，若同权边在把更小权边缩成连通块后成环，就存在多棵 MST。次小生成树：先求 MST，枚举一条非树边加入并删掉环上最大边，取最小增量。

```python title="minimax.py"
import heapq

def minimax_path(graph, start):
    dist = {u: float("inf") for u in graph}
    dist[start] = 0
    heap = [(0, start)]
    while heap:
        d, u = heapq.heappop(heap)
        if d > dist[u]:
            continue
        for v, w in graph[u]:
            nd = max(d, w)              # 路径代价 = 最大边权
            if nd < dist[v]:
                dist[v] = nd
                heapq.heappush(heap, (nd, v))
    return dist
```

## 动态连通：只加边与离线反向

并查集只支持加边。只有加边和查询的题目直接用；遇到删边就离线反向：先建好最终状态保留的边，再从后往前把删掉的边加回去，每一步回答当时的连通块数。

```python title="offline_delete.py"
def components_online(n, edges, removed):
    deleted = set(removed)
    parent = list(range(n))

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    count = n
    def add(u, v):
        nonlocal count
        ru, rv = find(u), find(v)
        if ru != rv:
            parent[ru] = rv
            count -= 1

    for i, (u, v) in enumerate(edges):
        if i not in deleted:            # 最终状态保留的边
            add(u, v)
    res = [0] * (len(removed) + 1)
    res[len(removed)] = count
    for k in range(len(removed) - 1, -1, -1):   # 逆序加回被删的边
        add(*edges[removed[k]])
        res[k] = count
    return res
```

## 常见坑

- **递归 `find` 的深度**：第一次查询前树可能是一条长链，Python 递归默认约 1000 层，数据量大时改写成迭代。
- **带权更新的顺序**：`rel[x]` 必须用旧父节点算完，再改 `parent[x]`。
- **边排序的 tie-break**：Kruskal 只要求按权重升序；求唯一性或计数时不能打乱同权边，要按权重组处理。
- **图不连通**：MST 要求图连通，否则 Kruskal 选不满 `n-1` 条边，应返回最小生成森林或明确报不存在。

## 小结

- 并查集维护连通性：`parent`、路径压缩、按大小合并，均摊 `O(α(n))`。
- 等式方程题先处理全部相等约束，再检查不等约束是否矛盾。
- 带权并查集用 `rel[x]` 记录到父节点的偏移，合并时算根间关系。
- Kruskal 按边排序加并查集，`O(E log E)`，适合稀疏图。
- Prim 按点扩展，朴素 `O(V^2)` 适合稠密图，堆优化适合稀疏图。
- MST 是最小瓶颈生成树；同权边成环时 MST 不唯一；次小生成树可枚举替换。
- 常见坑：递归深度、带权更新顺序、图不连通。
