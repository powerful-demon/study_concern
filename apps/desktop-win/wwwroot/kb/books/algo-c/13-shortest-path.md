## 最短路径

动手前先分清三件事：起点有几个、边权有没有负数、图里有没有负环；再定存储：稀疏图用链式前向星，多源稠密图用邻接矩阵。

| 场景 | 边权 | 算法 | 复杂度 |
| --- | --- | --- | --- |
| 单源最短路 | 非负 | Dijkstra + 小顶堆 | `O((V+E) log V)` |
| 单源最短路 | 含负权、无负环 | Bellman-Ford | `O(VE)` |
| 单源最短路 | 只有 0 和 1 | 0-1 BFS | `O(V+E)` |
| 多源最短路 | 任意（无负环） | Floyd-Warshall | `O(n^3)` |
| 判负环 | 含负权 | Bellman-Ford 第 V 轮 | `O(VE)` |

## 邻接表：链式前向星

`head[u]` 存 u 的第一条边，`next` 串起同一出点的边；加边 O(1)，无向边加两次。边权用 `long long`，`INF` 取 `LLONG_MAX / 4`，相加也不溢出。

```c title="graph_adj.c"
#include <stddef.h>
#include <stdlib.h>

typedef struct { int to, next; long long w; } Edge;
typedef struct { Edge *e; int *head; int n, cap, cnt; } Graph;

int graph_init(Graph *g, int n, int cap)
{
    g->e = malloc((size_t)cap * sizeof *g->e);
    g->head = malloc((size_t)n * sizeof *g->head);
    if (!g->e || !g->head) { free(g->e); free(g->head); return 0; }
    g->n = n; g->cap = cap; g->cnt = 0;
    for (int i = 0; i < n; i++) g->head[i] = -1;
    return 1;
}
int add_edge(Graph *g, int u, int v, long long w)
{
    if (g->cnt == g->cap) return 0;
    int id = g->cnt++;
    g->e[id] = (Edge){v, g->head[u], w};
    g->head[u] = id;
    return 1;
}
void graph_free(Graph *g)
{
    free(g->e); free(g->head);
    g->e = NULL; g->head = NULL;
}
```

## Dijkstra：贪心为什么正确

每轮从未确定的点里取 `dist` 最小者，认定它已最短。堆优化用结构体数组做小顶堆，复杂度 `O((V+E) log V)`；弹出旧记录（`d > dist[u]`）要跳过。只求单终点时终点首次有效弹出即可返回，求全部距离或条数时不能提前结束。

```c title="dijkstra_heap.c"
#include <limits.h>
#include <stdlib.h>

#define INF (LLONG_MAX / 4)
typedef struct { int to, next; long long w; } Edge;
typedef struct { long long d; int v; } Item;

static void push(Item *hp, int *hn, long long d, int v)
{
    int i = (*hn)++;
    while (i > 0) {
        int p = (i - 1) / 2;
        if (hp[p].d <= d) break;
        hp[i] = hp[p];
        i = p;
    }
    hp[i] = (Item){d, v};
}
static int pop(Item *hp, int *hn, Item *out)
{
    if (*hn == 0) return 0;
    *out = hp[0];
    Item last = hp[--(*hn)];
    int i = 0;
    while (2 * i + 1 < *hn) {
        int c = 2 * i + 1;
        if (c + 1 < *hn && hp[c + 1].d < hp[c].d) c++;
        if (hp[c].d >= last.d) break;
        hp[i] = hp[c];
        i = c;
    }
    if (*hn > 0) hp[i] = last;
    return 1;
}
/* head/es 为链式前向星，m 为边数；返回 0 表示内存分配失败 */
int dijkstra(int n, const int *head, const Edge *es, int m, int s,
             long long *dist)
{
    Item *hp = malloc((size_t)(m + 1) * sizeof *hp);
    if (!hp) return 0;
    int hn = 0;
    for (int i = 0; i < n; i++) dist[i] = INF;
    dist[s] = 0;
    push(hp, &hn, 0, s);
    Item it;
    while (pop(hp, &hn, &it)) {
        if (it.d > dist[it.v]) continue;
        for (int id = head[it.v]; id != -1; id = es[id].next) {
            long long nd = it.d + es[id].w;
            if (nd < dist[es[id].to]) {
                dist[es[id].to] = nd;
                push(hp, &hn, nd, es[id].to);
            }
        }
    }
    free(hp);
    return 1;
}
```

::: warn
Dijkstra 不能碰负权：A->B=2、A->C=5、C->B=-4 时，A 出堆后 B 定为 2，之后发现 A->C->B=1 也不会回头。改用 Bellman-Ford。
:::

## Bellman-Ford：逐轮松弛与负环

`dist[start] = 0`，把每条边都试一遍松弛，重复 `V-1` 轮（一条最短路最多 `V-1` 条边）。第 `V` 轮还能松弛，说明存在从源点可达的负环，最短路没有定义。复杂度 `O(VE)`，一轮没有更新可提前结束。负环检测只对源点可达的环生效，检测全图就加一个虚拟源点连向所有点。

```c title="bellman_ford.c"
#include <limits.h>
#include <stdbool.h>

#define INF (LLONG_MAX / 4)
typedef struct { int u, v; long long w; } Edge;

bool bellman_ford(int n, const Edge *es, int m, int s, long long *d)
{
    for (int i = 0; i < n; i++) d[i] = INF;
    d[s] = 0;
    for (int it = 0; it < n - 1; it++) {
        bool changed = false;
        for (int i = 0; i < m; i++) {
            if (d[es[i].u] == INF) continue;
            long long nd = d[es[i].u] + es[i].w;
            if (nd < d[es[i].v]) { d[es[i].v] = nd; changed = true; }
        }
        if (!changed) break;
    }
    for (int i = 0; i < m; i++)
        if (d[es[i].u] != INF &&
            d[es[i].u] + es[i].w < d[es[i].v]) return false;
    return true;
}
```

## SPFA：队列优化与它的名声

SPFA 是 Bellman-Ford 的队列实现：只有被松弛成功的点才入队，出队时再松弛邻居。平均很快，最坏 `O(VE)`，网格图就能把它卡满。判负环常用「入队次数达到 V」，只对源点可达的环生效；队列用环形数组模拟，每个点同一时刻只出现一次。

```c title="spfa.c"
#include <limits.h>
#include <stdbool.h>
#include <stdlib.h>

#define INF (LLONG_MAX / 4)
typedef struct { int to; long long w; int next; } Edge;

bool spfa(int n, const int *head, const Edge *es, int s, long long *d)
{
    int *q = malloc((size_t)(n + 1) * sizeof *q);
    int *cnt = calloc((size_t)n, sizeof *cnt);
    bool *inq = calloc((size_t)n, sizeof *inq);
    bool ok = q && cnt && inq;
    if (ok) {
        for (int i = 0; i < n; i++) d[i] = INF;
        d[s] = 0;
        int front = 0, rear = 0;
        q[rear++] = s;
        inq[s] = true;
        while (ok && front != rear) {
            int u = q[front++];
            if (front == n + 1) front = 0;
            inq[u] = false;
            for (int id = head[u]; id != -1; id = es[id].next) {
                int v = es[id].to;
                long long nd = d[u] + es[id].w;
                if (nd >= d[v]) continue;
                d[v] = nd;
                if (!inq[v]) {
                    q[rear++] = v;
                    if (rear == n + 1) rear = 0;
                    inq[v] = true;
                    if (++cnt[v] >= n) { ok = false; break; }
                }
            }
        }
    }
    free(q); free(cnt); free(inq);
    return ok;
}
```

::: note
没有负权一律 Dijkstra；有负权用 Bellman-Ford 或 SPFA，且必须带负环判断，否则可能死循环。工程里最坏不可控，不建议拿它赌数据。
:::

## Floyd-Warshall：k 在最外层

可以处理负权边，但不能有负环；点数几百最合适。`dist[i][j]` 表示 i 到 j 的最短路，`k` 必须在最外层，表示「只允许经过编号不超过 k 的点中转」。复杂度 `O(n^3)`，空间 `O(n^2)`；初始化 `dist[i][i] = 0`，重边取最小，用整数 `INF` 时内层要判断两端都可达。传递闭包把矩阵换成布尔、`min` 换成或，`k` 同样在最外层。

```c title="floyd.c"
#include <limits.h>
#include <stddef.h>

#define INF (LLONG_MAX / 4)

/* d 为 n*n 矩阵：d[i][i]=0，无边填 INF，重边取小 */
void floyd(int n, long long *d)
{
    for (int k = 0; k < n; k++)
        for (int i = 0; i < n; i++) {
            long long ik = d[(size_t)i * n + k];
            if (ik == INF) continue;
            long long *ri = &d[(size_t)i * n];
            for (int j = 0; j < n; j++) {
                long long kj = d[(size_t)k * n + j];
                if (kj != INF && ik + kj < ri[j]) ri[j] = ik + kj;
            }
        }
}
```

## 0-1 BFS：数组模拟双端队列

边权只有 0 和 1 时，双端队列可以在 `O(V+E)` 内求出最短路。关键在让队列里的距离保持非降：松弛成功的点，边权为 0 推到队首，为 1 放到队尾。每个点至多入队两次；别像普通 BFS 那样一入队就标记 visited，否则会错过更短的路。

```c title="zero_one_bfs.c"
#include <limits.h>
#include <stdlib.h>

#define INF (LLONG_MAX / 4)
typedef struct { int to; long long w; int next; } Edge;

/* 每个点至多入队两次，两侧各留 2n 空间 */
int zero_one_bfs(int n, const int *head, const Edge *es, int s,
                 long long *d)
{
    int cap = 4 * n + 5;
    int *dq = malloc((size_t)cap * sizeof *dq);
    if (!dq) return 0;
    for (int i = 0; i < n; i++) d[i] = INF;
    int l = 2 * n + 2, r = l;
    d[s] = 0;
    dq[l] = s;
    while (l <= r) {
        int u = dq[l++];
        for (int id = head[u]; id != -1; id = es[id].next) {
            int v = es[id].to;
            long long nd = d[u] + es[id].w;
            if (nd >= d[v]) continue;
            d[v] = nd;
            if (es[id].w == 0) dq[--l] = v;   /* 0 权进队首 */
            else dq[++r] = v;                 /* 1 权进队尾 */
        }
    }
    free(dq);
    return 1;
}
```

## A*：给 Dijkstra 一个方向

A* 按 `f(n) = g(n) + h(n)` 排序：`g` 是起点到 n 的已知代价，`h` 是到终点剩余代价的估计。只要 `h` 从不高估真实剩余距离（admissible，可采纳）且 `h(终点) = 0`，终点首次弹出就是最优解；若还满足三角不等式（一致），每个点只被有效扩展一次。`h` 恒为 0 时退化成 Dijkstra；高估会破坏最优性。

```c title="astar.c"
#include <limits.h>
#include <stddef.h>

#define INF (LLONG_MAX / 4)
#define MAXN 64

/* 邻接矩阵版，n <= MAXN；h 可采纳且 h[t] = 0 */
long long astar(int n, const long long *w, const long long *h,
                int s, int t)
{
    long long g[MAXN];
    char open[MAXN] = {0};
    for (int i = 0; i < n; i++) g[i] = INF;
    g[s] = 0;
    open[s] = 1;
    for (;;) {
        int u = -1;
        for (int i = 0; i < n; i++)
            if (open[i] && (u < 0 || g[i] + h[i] < g[u] + h[u])) u = i;
        if (u < 0) return -1;
        if (u == t) return g[u];
        open[u] = 0;
        for (int v = 0; v < n; v++) {
            long long ww = w[(size_t)u * n + v];
            if (ww != INF && g[u] + ww < g[v]) {
                g[v] = g[u] + ww;
                open[v] = 1;               /* 允许重新打开 */
            }
        }
    }
}
```

## 路径还原与最短路计数

路径还原用 `prev[v] = u` 记录前驱，最后从终点沿 `prev` 回退到起点，再用数组翻转。最短路计数在松弛时同步完成：`nd < dist[v]` 时重置 `ways[v] = ways[u]`，`nd == dist[v]` 时累加 `ways[v] += ways[u]`；它依赖按距离不减的处理顺序，有零权边时要分层，条数会指数增长，通常要求取模。下面用邻接矩阵正权图同时演示，`prev[s]` 为 `-1`。

```c title="count_paths.c"
#include <limits.h>
#include <stdbool.h>
#include <stddef.h>

#define INF (LLONG_MAX / 4)
#define MAXN 64

bool dijkstra_count(int n, const long long *w, int s, long long *d,
                    long long *ways, int *prev)
{
    bool done[MAXN] = {false};
    if (n > MAXN) return false;
    for (int i = 0; i < n; i++) { d[i] = INF; ways[i] = 0; prev[i] = -1; }
    d[s] = 0;
    ways[s] = 1;
    for (int it = 0; it < n; it++) {
        int u = -1;
        for (int i = 0; i < n; i++)
            if (!done[i] && (u < 0 || d[i] < d[u])) u = i;
        if (u < 0 || d[u] == INF) break;
        done[u] = true;
        for (int v = 0; v < n; v++) {
            long long ww = w[(size_t)u * n + v];
            if (done[v] || ww == INF) continue;
            long long nd = d[u] + ww;
            if (nd < d[v]) { d[v] = nd; ways[v] = ways[u]; prev[v] = u; }
            else if (nd == d[v]) ways[v] += ways[u];
        }
    }
    return true;
}
```

## 分层图：把状态加进点里

分层图把额外状态变成图的维度。比如每条边可免费 k 次，就把节点拆成 `(u, used)`：付费边留在本层，免费边连向下一层，在新图上跑最短路。C 里用一维数组 `dist[used * n + u]` 存，状态总数 `(k + 1) * n`。

```c title="layered_dijkstra.c"
#include <limits.h>
#include <stddef.h>

#define INF (LLONG_MAX / 4)
#define MAXS 512

long long layered(int n, const long long *w, int k, int s, int t)
{
    int states = (k + 1) * n;
    if (states > MAXS) return -1;
    long long d[MAXS];
    char done[MAXS] = {0};
    for (int i = 0; i < states; i++) d[i] = INF;
    d[s] = 0;
    for (int it = 0; it < states; it++) {
        int x = -1;
        for (int i = 0; i < states; i++)
            if (!done[i] && (x < 0 || d[i] < d[x])) x = i;
        if (x < 0 || d[x] == INF) break;
        done[x] = 1;
        int used = x / n, u = x % n;
        for (int v = 0; v < n; v++) {
            long long ww = w[(size_t)u * n + v];
            if (ww == INF) continue;
            int y = used * n + v;           /* 正常付费 */
            if (!done[y] && d[x] + ww < d[y]) d[y] = d[x] + ww;
            if (used < k) {                 /* 免费一次，进入下一层 */
                y += n;
                if (!done[y] && d[x] < d[y]) d[y] = d[x];
            }
        }
    }
    long long ans = INF;
    for (int used = 0; used <= k; used++)
        if (d[used * n + t] < ans) ans = d[used * n + t];
    return ans == INF ? -1 : ans;
}
```

## 常见 C 语言坑与选型

- **重边与自环**：链式前向星允许重边，Floyd 初始化取最小；负自环会被判成负环。
- **INF 溢出**：`INF` 取 `LLONG_MAX / 4`，松弛前先判 `dist[u] == INF`，别让 `INF + w` 溢出。
- **多组输入**：`head`、`dist`、`prev`、`ways` 等每组都要重置；`memset` 只适合清 0。
- **提前 return**：Dijkstra 只有终点有效弹出（`d == dist[t]`）才能提前返回；计数题不能提前结束。

```c title="reset_case.c"
#include <limits.h>
#include <stddef.h>
#include <string.h>

#define INF (LLONG_MAX / 4)

void reset_case(int n, long long *d, int *prev, char *vis)
{
    memset(vis, 0, (size_t)n);
    for (int i = 0; i < n; i++) { d[i] = INF; prev[i] = -1; }
}
```

## 小结

- 先分类：起点个数、边权符号、有无负环，三者决定算法。
- 链式前向星用 `head` 与 `next` 存邻接表，`long long` 存边权。
- Dijkstra 依赖非负权，堆优化 `O((V+E) log V)`，旧记录要跳过。
- Bellman-Ford 松弛 `V-1` 轮，第 `V` 轮还能松弛即有负环；SPFA 最坏同阶。
- Floyd-Warshall 的 `k` 在最外层，适合多源最短路与传递闭包。
- 0-1 BFS 用数组双端队列；A* 的 `h` 可采纳才保证最优。
- 路径还原用 `prev`，计数在松弛时累加，分层图把状态并入点。
