## 最小生成树与并查集

最小生成树（MST）在连通带权图里选 `V-1` 条边，使所有点连通且总权重最小。C 版里并查集就是数组，边排序交给 `qsort`。

| 问题 | 工具 | 复杂度 |
| --- | --- | --- |
| 判断连通、合并集合 | 并查集 | 均摊 `O(α(n))` |
| 无向图最小生成树 | Kruskal（排序 + 并查集） | `O(E log E)` |
| 稠密图最小生成树 | Prim（邻接矩阵数组实现） | `O(V^2)` |
| 稀疏图最小生成树 | Prim + 小顶堆 | `O((V+E) log V)` |

## 并查集：parent 数组

`parent[x]` 指向父节点，根指向自己。`find` 沿父链走到根，路径减半把 `parent[x]` 改成祖父；`unite` 按大小合并，总把矮树挂到高树下，树高不超过 `log n`。两者合用均摊 `O(α(n))`，近乎常数；`count` 记录连通分量数。

```c title="dsu.c"
#include <stdlib.h>

typedef struct {
    int *parent, *size;    /* parent[x] 指向父节点，size 只对根有意义 */
    int count;             /* 连通分量数 */
} DSU;

int dsu_init(DSU *d, int n)
{
    d->parent = malloc((size_t)n * sizeof *d->parent);
    d->size = malloc((size_t)n * sizeof *d->size);
    if (!d->parent || !d->size) {free(d->parent); free(d->size); return 0;}
    for (int i = 0; i < n; i++) { d->parent[i] = i; d->size[i] = 1; }
    d->count = n;
    return 1;
}
int dsu_find(DSU *d, int x)
{
    while (d->parent[x] != x) {
        d->parent[x] = d->parent[d->parent[x]];   /* 路径减半 */
        x = d->parent[x];
    }
    return x;
}
int dsu_unite(DSU *d, int a, int b)
{
    int ra = dsu_find(d, a), rb = dsu_find(d, b);
    if (ra == rb) return 0;
    if (d->size[ra] < d->size[rb]) { int t = ra; ra = rb; rb = t; }
    d->parent[rb] = ra;
    d->size[ra] += d->size[rb];
    d->count--;
    return 1;
}
void dsu_free(DSU *d)
{
    free(d->parent); free(d->size);
    d->parent = NULL; d->size = NULL;
}
```

::: tip
模板只写一遍：`parent`、`size`、`find`、`unite` 四个部件背下来，后续题目都在这个骨架上加东西。
:::

## 连通分量与朋友圈

无向图的连通分量数就是答案，每合并两个不同的根，分量数减一。下面是邻接矩阵版，C 里用 `unsigned char` 存 0/1；给边表则直接遍历边。

```c title="circles.c"
#include <stdlib.h>

/* 无向图邻接矩阵：g[i*n+j]=1 表示 i 与 j 是朋友 */
int count_circles(int n, const unsigned char *g)
{
    int *p = malloc((size_t)n * sizeof *p);
    if (!p) return -1;
    for (int i = 0; i < n; i++) p[i] = i;
    int count = n;
    for (int i = 0; i < n; i++)
        for (int j = i + 1; j < n; j++) {
            if (!g[(size_t)i * n + j]) continue;
            int a = i, b = j;
            while (p[a] != a) { p[a] = p[p[a]]; a = p[a]; }
            while (p[b] != b) { p[b] = p[p[b]]; b = p[b]; }
            if (a != b) { p[a] = b; count--; }
        }
    free(p);
    return count;
}
```

## 等式方程的可满足性

给若干 `a==b`、`a!=b`，判断能否赋值。两遍扫描：第一遍合并相等约束，第二遍检查不等约束，发现两端在同一集合就矛盾。反过来会误判，因为先看到 `a!=b` 时还不知道后面有 `a==b`。

```c title="equations.c"
#include <stdbool.h>

static int find(int *p, int x)
{
    while (p[x] != x) { p[x] = p[p[x]]; x = p[x]; }
    return x;
}

/* 每个方程形如 "a==b" 或 "a!=b"，a、b 为小写字母 */
bool check_equations(const char *const *eqs, int m)
{
    int parent[128];
    for (int i = 0; i < 128; i++) parent[i] = i;
    for (int i = 0; i < m; i++)
        if (eqs[i][1] == '=') {
            int a = find(parent, (unsigned char)eqs[i][0]);
            int b = find(parent, (unsigned char)eqs[i][3]);
            if (a != b) parent[a] = b;
        }
    for (int i = 0; i < m; i++)
        if (eqs[i][1] == '!') {
            int a = find(parent, (unsigned char)eqs[i][0]);
            int b = find(parent, (unsigned char)eqs[i][3]);
            if (a == b) return false;
        }
    return true;
}
```

## 带权并查集：维护到根的偏移

带权并查集记录每个点到父节点的关系量 `rel[x]`。`find` 返回后把 `rel[x]` 累加到根：加法模型（食物链，模 3）用 `(rel[x] + rel[p]) % 3`，乘法模型（除法求值）用 `weight[x] *= weight[p]`。合并时由约束算出两根之间的关系。

```c title="food_chain.c"
#include <stdlib.h>

/* 关系编码：0 同类，1 x 吃 parent，2 parent 吃 x */
int find(int *parent, int *rel, int x)
{
    if (parent[x] != x) {
        int p = parent[x];                 /* 先存旧父节点 */
        parent[x] = find(parent, rel, p);
        rel[x] = (rel[x] + rel[p]) % 3;
    }
    return parent[x];
}

int count_fake(int n, const int *kind, const int *x, const int *y,
               int m)
{
    int *parent = malloc((size_t)(n + 1) * sizeof *parent);
    int *rel = calloc((size_t)(n + 1), sizeof *rel);
    if (!parent || !rel) { free(parent); free(rel); return -1; }
    for (int i = 1; i <= n; i++) parent[i] = i;
    int fake = 0;
    for (int i = 0; i < m; i++) {
        if (x[i] < 1 || x[i] > n || y[i] < 1 || y[i] > n) {
            fake++;
            continue;
        }
        int rx = find(parent, rel, x[i]);
        int ry = find(parent, rel, y[i]);
        int want = (kind[i] == 1) ? 0 : 1;   /* 同类或 x 吃 y */
        if (rx == ry) {
            if ((rel[x[i]] - rel[y[i]] + 3) % 3 != want) fake++;
        } else {
            parent[rx] = ry;
            rel[rx] = (rel[y[i]] - rel[x[i]] + want + 3) % 3;
        }
    }
    free(parent);
    free(rel);
    return fake;
}
```

::: warn
带权 `find` 先保存旧父节点 `p`，递归回来再用更新后的 `rel[p]` 累加 `rel[x]`；先改 `parent[x]` 再算关系会全错。
:::

除法求值用同一骨架，关系量换成 `double`：`weight[x]` 表示 `value[x] / value[parent]`。变量名先用第 7 章的哈希表映射成整数下标；`ratio_add(a, b, v)` 即 `value[a] / value[b] = v`。

```c title="ratio_dsu.c"
#include <stdlib.h>

typedef struct {
    int *parent;
    double *weight;        /* weight[x] = value[x] / value[parent] */
} RatioDSU;

int ratio_init(RatioDSU *d, int n)
{
    d->parent = malloc((size_t)n * sizeof *d->parent);
    d->weight = malloc((size_t)n * sizeof *d->weight);
    if (!d->parent || !d->weight) {
        free(d->parent); free(d->weight); return 0;
    }
    for (int i = 0; i < n; i++) { d->parent[i] = i; d->weight[i] = 1.0; }
    return 1;
}
int ratio_find(RatioDSU *d, int x)
{
    if (d->parent[x] != x) {
        int p = d->parent[x];
        d->parent[x] = ratio_find(d, p);
        d->weight[x] *= d->weight[p];
    }
    return d->parent[x];
}
void ratio_add(RatioDSU *d, int a, int b, double v)
{
    int ra = ratio_find(d, a), rb = ratio_find(d, b);
    if (ra == rb) return;
    d->parent[ra] = rb;
    d->weight[ra] = v * d->weight[b] / d->weight[a];
}
double ratio_query(RatioDSU *d, int a, int b)
{
    int ra = ratio_find(d, a), rb = ratio_find(d, b);
    return ra == rb ? d->weight[a] / d->weight[b] : -1.0;
}
void ratio_free(RatioDSU *d)
{
    free(d->parent); free(d->weight);
    d->parent = NULL; d->weight = NULL;
}
```

## Kruskal：边排序与并查集

割性质：把点集分成 S 和 V-S，横跨这个割的最小边一定属于某棵 MST。Kruskal 按权重排序所有边，依次尝试加入，两端已连通就跳过（否则成环），选够 `V-1` 条边为止。排序是瓶颈，复杂度 `O(E log E)`，适合稀疏图。`qsort` 比较器别写 `a->w - b->w`，`long long` 相减可能溢出。

```c title="kruskal.c"
#include <stdlib.h>

typedef struct { int u, v; long long w; } Edge;

static int cmp_edge(const void *a, const void *b)
{
    const Edge *x = a, *y = b;
    return (x->w > y->w) - (x->w < y->w);
}
static int find(int *p, int x)
{
    while (p[x] != x) { p[x] = p[p[x]]; x = p[x]; }
    return x;
}
/* 选不满 n-1 条边（图不连通）返回 -1；会原地排序 edges */
long long kruskal(int n, Edge *edges, int m)
{
    int *parent = malloc((size_t)n * sizeof *parent);
    int *size = malloc((size_t)n * sizeof *size);
    if (!parent || !size) { free(parent); free(size); return -1; }
    for (int i = 0; i < n; i++) { parent[i] = i; size[i] = 1; }
    qsort(edges, (size_t)m, sizeof *edges, cmp_edge);
    long long total = 0;
    int used = 0;
    for (int i = 0; i < m && used < n - 1; i++) {
        int a = find(parent, edges[i].u);
        int b = find(parent, edges[i].v);
        if (a == b) continue;
        if (size[a] < size[b]) { int t = a; a = b; b = t; }
        parent[b] = a;
        size[a] += size[b];
        total += edges[i].w;
        used++;
    }
    free(parent);
    free(size);
    return used == n - 1 ? total : -1;
}
```

## Prim：按点扩展

Prim 从任意点开始，每次挑「已选点连向未选点」的最小边，把新点拉进树。朴素实现每轮扫所有点，`O(V^2)`，适合稠密图；优先队列维护最近边，`O((V+E) log V)`，适合稀疏图。下面用邻接矩阵，`dist[v]` 为 v 到树的最短边。

```c title="prim.c"
#include <limits.h>
#include <stdlib.h>

#define INF (LLONG_MAX / 4)

/* 邻接矩阵 w，无边填 INF；返回 MST 权重，不连通返回 -1 */
long long prim(int n, const long long *w)
{
    if (n <= 0) return 0;
    long long *dist = malloc((size_t)n * sizeof *dist);
    char *used = calloc((size_t)n, sizeof *used);
    if (!dist || !used) { free(dist); free(used); return -1; }
    for (int i = 0; i < n; i++) dist[i] = INF;
    dist[0] = 0;
    long long total = 0;
    for (int it = 0; it < n; it++) {
        int u = -1;
        for (int i = 0; i < n; i++)
            if (!used[i] && (u < 0 || dist[i] < dist[u])) u = i;
        if (u < 0 || dist[u] == INF) { free(dist); free(used); return -1; }
        used[u] = 1;
        total += dist[u];
        for (int v = 0; v < n; v++) {
            long long ww = w[(size_t)u * n + v];
            if (!used[v] && ww < dist[v]) dist[v] = ww;
        }
    }
    free(dist);
    free(used);
    return total;
}
```

## 复杂度对比与适用图

| 对比 | Kruskal | Prim |
| --- | --- | --- |
| 扩展对象 | 按边 | 按点 |
| 复杂度 | `O(E log E)` | `O((V+E) log V)` 或 `O(V^2)` |
| 适合图 | 稀疏图 | 稠密图（朴素） |
| 是否依赖排序 | 是 | 否 |
| 处理不连通图 | 得到最小生成森林 | 需换起点补全 |

## 瓶颈生成树、唯一性与次小生成树

瓶颈生成树要求最大边权最小。MST 就是最小瓶颈生成树：MST 上两点间路径的最大边，等于所有路径里最小的「最大边」，把路径代价定义为最大边权跑 Dijkstra 变体即可求出。边权两两不同时 MST 唯一；有同权边时，把更小权边缩成连通块后，同权边若成环就有多棵 MST。次小生成树：枚举一条非树边加入并删掉环上最大边，取最小增量。

```c title="minimax.c"
#include <limits.h>
#include <stdlib.h>

#define INF (LLONG_MAX / 4)

/* 路径代价定义为最大边权，求 s 到各点的最小瓶颈值 */
int minimax(int n, const long long *w, int s, long long *d)
{
    char *done = calloc((size_t)n, sizeof *done);
    if (!done) return 0;
    for (int i = 0; i < n; i++) d[i] = INF;
    d[s] = 0;
    for (int it = 0; it < n; it++) {
        int u = -1;
        for (int i = 0; i < n; i++)
            if (!done[i] && (u < 0 || d[i] < d[u])) u = i;
        if (u < 0 || d[u] == INF) break;
        done[u] = 1;
        for (int v = 0; v < n; v++) {
            long long ww = w[(size_t)u * n + v];
            if (ww == INF) continue;
            long long nd = d[u] > ww ? d[u] : ww;
            if (nd < d[v]) d[v] = nd;
        }
    }
    free(done);
    return 1;
}
```

## 动态连通：只加边与离线反向删边

并查集只支持加边。只有加边和查询的题目直接用；遇到删边就离线反向：先建好最终状态保留的边，再从后往前把删掉的边加回去，每一步回答当时的连通块数。`removed` 存依次删除的边下标，返回值长度为 `k + 1`，由调用者 `free`。

```c title="offline.c"
#include <stdlib.h>

static int find(int *p, int x)
{
    while (p[x] != x) { p[x] = p[p[x]]; x = p[x]; }
    return x;
}
static int unite(int *p, int *sz, int a, int b)
{
    a = find(p, a);
    b = find(p, b);
    if (a == b) return 0;
    if (sz[a] < sz[b]) { int t = a; a = b; b = t; }
    p[b] = a;
    sz[a] += sz[b];
    return 1;
}
int *components_after(int n, const int *u, const int *v, int m,
                      const int *removed, int k)
{
    int *parent = malloc((size_t)n * sizeof *parent);
    int *size = malloc((size_t)n * sizeof *size);
    char *gone = calloc((size_t)m, sizeof *gone);
    int *res = malloc((size_t)(k + 1) * sizeof *res);
    if (!parent || !size || !gone || !res) {
        free(parent); free(size); free(gone); free(res);
        return NULL;
    }
    for (int i = 0; i < n; i++) { parent[i] = i; size[i] = 1; }
    for (int i = 0; i < k; i++) gone[removed[i]] = 1;
    int count = n;
    for (int i = 0; i < m; i++)
        if (!gone[i] && unite(parent, size, u[i], v[i])) count--;
    res[k] = count;
    for (int i = k - 1; i >= 0; i--) {
        int e = removed[i];
        if (unite(parent, size, u[e], v[e])) count--;
        res[i] = count;
    }
    free(parent);
    free(size);
    free(gone);
    return res;
}
```

## 常见 C 语言坑

- **递归 `find`**：第一次查询前树可能是一条长链，递归会栈溢出；正式代码用迭代 `find`，下面的递归版只适合小数据。
- **带权更新顺序**：`rel[x]` 必须用旧父节点算完再改 `parent[x]`。
- **`qsort` 比较器**：别用相减防止溢出；同权边顺序由 `qsort` 决定，求唯一性时按权重组处理。
- **图不连通**：Kruskal 选不满 `n-1` 条边要返回最小生成森林或报不存在；Prim 的 `dist` 为 `INF` 说明不连通。

```c title="find_rec.c"
/* 递归路径压缩：树很深时会栈溢出，正式代码用迭代 */
int find_rec(int *p, int x)
{
    if (p[x] != x) p[x] = find_rec(p, p[x]);
    return p[x];
}
```

## 小结

- 并查集维护连通性：`parent`、路径压缩、按大小合并，均摊 `O(α(n))`；等式方程先合并相等、再查不等。
- 带权并查集用 `rel[x]` 记到父节点的偏移，合并时算根间关系。
- Kruskal 按边排序加并查集，`O(E log E)`，适合稀疏图。
- Prim 按点扩展，朴素 `O(V^2)` 适合稠密图，堆优化适合稀疏图。
- MST 是最小瓶颈生成树；同权边成环时 MST 不唯一；次小生成树可枚举替换。
- 常见坑：递归深度、带权更新顺序、`qsort` 比较器与图不连通。
