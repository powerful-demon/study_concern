## 树状数组

### lowbit 与结构

树状数组（Fenwick Tree）用一个数组维护前缀信息。核心是 `lowbit(x) = x & -x`，它取到 x 的二进制最低位的 1 所代表的值。`tree[i]` 管理区间 `[i - lowbit(i) + 1, i]` 的和。C 语言里用一个结构体包住 `n` 和数组：

```c title="fenwick.c"
#include <stdlib.h>

typedef struct {
    int n;
    int *tree;
} Fenwick;

int fenwick_init(Fenwick *fw, int n) {
    fw->n = n;
    fw->tree = calloc((size_t)(n + 1), sizeof(int));
    return fw->tree != NULL;
}

void fenwick_add(Fenwick *fw, int i, int delta) {
    while (i <= fw->n) {
        fw->tree[i] += delta;
        i += i & -i;
    }
}

int fenwick_prefix(const Fenwick *fw, int i) {
    int total = 0;
    while (i > 0) {
        total += fw->tree[i];
        i -= i & -i;
    }
    return total;
}

int fenwick_range(const Fenwick *fw, int l, int r) {
    return fenwick_prefix(fw, r) - fenwick_prefix(fw, l - 1);
}

void fenwick_free(Fenwick *fw) {
    free(fw->tree);
    fw->tree = NULL;
}
```

下标从 1 开始。修改和查询都是 `O(log n)`，常数比线段树小，代码也短。调用方要记得 `fenwick_free`。

### 单点修改与区间查询

上面的实现就是「单点加、前缀和」。求区间和用两个前缀相减。适合：动态前缀和、逆序对计数、动态排名。

### 区间修改与单点查询

把树状数组维护在差分数组上：区间 `[l, r]` 加 v 变成 `add(l, v)` 和 `add(r+1, -v)`，单点查询就是前缀和。这样区间修改、单点查询都是 `O(log n)`。

::: note
树状数组能做的事线段树都能做，但树状数组常数更小、代码更短。能用树状数组就别上线段树。
:::

## 线段树

### 结构与建树

线段树把区间二分，每个节点存一个区间的统计值。数组实现时，节点 `i` 的左右孩子是 `2i` 和 `2i+1`。C 语言里用一个结构体管理数组，大小为 `4n + 4`：

```c title="segment_tree.c"
#include <stdlib.h>

typedef struct {
    int n;
    int *tree;
} SegTree;

static void build(int *tree, int node, int lo, int hi, const int *a) {
    if (lo == hi) {
        tree[node] = a[lo];
        return;
    }
    int mid = lo + (hi - lo) / 2;
    build(tree, node * 2, lo, mid, a);
    build(tree, node * 2 + 1, mid + 1, hi, a);
    tree[node] = tree[node * 2] + tree[node * 2 + 1];
}

SegTree *segtree_create(const int *a, int n) {
    SegTree *st = malloc(sizeof(SegTree));
    if (st == NULL) {
        return NULL;
    }
    st->n = n;
    st->tree = calloc((size_t)(4 * n + 4), sizeof(int));
    if (st->tree == NULL) {
        free(st);
        return NULL;
    }
    build(st->tree, 1, 0, n - 1, a);
    return st;
}

static int query(const int *tree, int node, int lo, int hi,
                 int l, int r) {
    if (r < lo || hi < l) {
        return 0;
    }
    if (l <= lo && hi <= r) {
        return tree[node];
    }
    int mid = lo + (hi - lo) / 2;
    return query(tree, node * 2, lo, mid, l, r)
         + query(tree, node * 2 + 1, mid + 1, hi, l, r);
}

int segtree_query(const SegTree *st, int l, int r) {
    return query(st->tree, 1, 0, st->n - 1, l, r);
}

void segtree_free(SegTree *st) {
    if (st != NULL) {
        free(st->tree);
        free(st);
    }
}
```

建树 `O(n)`，单次查询 `O(log n)`。`segtree_create` 失败返回 `NULL`，调用方要检查。

### 懒标记

区间修改如果每次都递归到叶子，复杂度会退化。懒标记（lazy）把「这个区间整体加了 v」记下来，等到需要访问子区间时再下推：

```c title="lazy_seg.c"
#include <stdlib.h>

void apply_lazy(int *tree, int *lazy, int node, int lo, int hi, int v) {
    tree[node] += v * (hi - lo + 1);
    lazy[node] += v;
}

void push_down(int *tree, int *lazy, int node, int lo, int hi) {
    int mid = lo + (hi - lo) / 2;
    if (lazy[node] == 0 || lo == hi) {
        return;
    }
    apply_lazy(tree, lazy, node * 2, lo, mid, lazy[node]);
    apply_lazy(tree, lazy, node * 2 + 1, mid + 1, hi, lazy[node]);
    lazy[node] = 0;
}
```

修改和查询都带着懒标记下推，均摊 `O(log n)`。懒标记的难点在「标记怎么合并」和「下推时机」，写之前先把这两件事定义清楚。`lazy` 数组要和 `tree` 一样用 `calloc` 分配，大小 `4n + 4`。

### 离散化与动态开点

值域很大但实际出现的点不多时，先把所有坐标收集起来排序去重（离散化），再建线段树。C 语言里用 `qsort` 加去重，查询时用 `lower_bound` 映射回原值。如果连坐标数量都很大、但操作次数有限，可以用动态开点：只在实际访问到的节点上分配空间。

## ST 表与 RMQ

### 稀疏表

ST 表用于「静态数组、多次区间最值查询」。预处理 `st[j][i]` 表示从 i 开始长度为 `2^j` 的区间最值：

```c title="sparse_table.c"
#include <stdlib.h>
#include <string.h>

typedef struct {
    int n;
    int k;
    int **st;
} SparseTable;

SparseTable *st_create(const int *a, int n) {
    SparseTable *s = malloc(sizeof(SparseTable));
    if (s == NULL) {
        return NULL;
    }
    s->n = n;
    s->k = 1;
    while ((1 << s->k) <= n) {
        s->k++;
    }
    s->st = malloc((size_t)s->k * sizeof(int *));
    if (s->st == NULL) {
        free(s);
        return NULL;
    }
    for (int j = 0; j < s->k; j++) {
        s->st[j] = malloc((size_t)n * sizeof(int));
        if (s->st[j] == NULL) {
            while (j-- > 0) {
                free(s->st[j]);
            }
            free(s->st);
            free(s);
            return NULL;
        }
    }
    memcpy(s->st[0], a, (size_t)n * sizeof(int));
    for (int j = 1; j < s->k; j++) {
        int half = 1 << (j - 1);
        int span = 1 << j;
        for (int i = 0; i + span <= n; i++) {
            int x = s->st[j - 1][i];
            int y = s->st[j - 1][i + half];
            s->st[j][i] = x < y ? x : y;
        }
    }
    return s;
}

int st_query(const SparseTable *s, int l, int r) {
    int len = r - l + 1;
    int j = 0;
    while ((1 << (j + 1)) <= len) {
        j++;
    }
    int x = s->st[j][l];
    int y = s->st[j][r - (1 << j) + 1];
    return x < y ? x : y;
}

void st_free(SparseTable *s) {
    if (s == NULL) {
        return;
    }
    for (int j = 0; j < s->k; j++) {
        free(s->st[j]);
    }
    free(s->st);
    free(s);
}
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

这是「离线 + 数据结构」的典型组合。C 语言里事件用结构体数组 + `qsort`，y 坐标离散化后再建线段树。

### 向量与叉积

二维向量 `(x, y)` 的叉积 `a × b = ax*by - ay*bx`：

- 大于 0：b 在 a 的逆时针方向。
- 小于 0：b 在 a 的顺时针方向。
- 等于 0：共线。

叉积可以用 `long long` 避免溢出。它可以判断三点转向、线段相交、求多边形面积（鞋带公式）：

```c title="cross.c"
typedef struct {
    long long x;
    long long y;
} Vec;

long long cross(Vec a, Vec b) {
    return a.x * b.y - a.y * b.x;
}

long long cross3(Vec o, Vec a, Vec b) {
    Vec u = {a.x - o.x, a.y - o.y};
    Vec v = {b.x - o.x, b.y - o.y};
    return cross(u, v);
}
```

### 凸包

Andrew 算法：按 x 排序，先求下凸壳再求上凸壳，用叉积保证「左转」：

```c title="convex_hull.c"
#include <stdlib.h>

typedef struct {
    long long x;
    long long y;
} Point;

static long long cross(Point o, Point a, Point b) {
    return (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
}

static int cmp_point(const void *pa, const void *pb) {
    const Point *a = pa;
    const Point *b = pb;
    if (a->x != b->x) {
        return (a->x > b->x) - (a->x < b->x);
    }
    return (a->y > b->y) - (a->y < b->y);
}

int convex_hull(Point *pts, int n, Point *hull) {
    qsort(pts, (size_t)n, sizeof(Point), cmp_point);
    int m = 0;
    for (int i = 0; i < n; i++) {
        while (m >= 2 && cross(hull[m - 2], hull[m - 1], pts[i]) <= 0) {
            m--;
        }
        hull[m++] = pts[i];
    }
    int lower = m;
    for (int i = n - 2; i >= 0; i--) {
        while (m > lower &&
               cross(hull[m - 2], hull[m - 1], pts[i]) <= 0) {
            m--;
        }
        hull[m++] = pts[i];
    }
    if (n > 1) {
        m--;
    }
    return m;
}
```

复杂度 `O(n log n)`，主要花在排序上。输入有重复点时要先去重，否则会出现零长度边。

## 分块与莫队

### 分块

把数组切成大小约 `√n` 的块，整块打标记、零散元素暴力处理。单次区间操作 `O(√n)`，代码比线段树简单：

```c title="blocks.c"
#include <stdlib.h>

typedef struct {
    int n;
    int bs;
    int nb;
    int *a;
    int *sum;
} Blocks;

int blocks_init(Blocks *b, const int *a, int n) {
    b->n = n;
    b->bs = 1;
    while (b->bs * b->bs < n) {
        b->bs++;
    }
    b->nb = (n + b->bs - 1) / b->bs;
    b->a = malloc((size_t)n * sizeof(int));
    b->sum = calloc((size_t)b->nb, sizeof(int));
    if (b->a == NULL || b->sum == NULL) {
        free(b->a);
        free(b->sum);
        b->a = NULL;
        b->sum = NULL;
        return 0;
    }
    for (int i = 0; i < n; i++) {
        b->a[i] = a[i];
        b->sum[i / b->bs] += a[i];
    }
    return 1;
}

int blocks_query(const Blocks *b, int l, int r) {
    int total = 0;
    while (l <= r && l % b->bs != 0) {
        total += b->a[l++];
    }
    while (l <= r && (r + 1) % b->bs != 0) {
        total += b->a[r--];
    }
    while (l <= r) {
        total += b->sum[l / b->bs];
        l += b->bs;
    }
    return total;
}

void blocks_free(Blocks *b) {
    free(b->a);
    free(b->sum);
    b->a = NULL;
    b->sum = NULL;
}
```

`blocks_query` 的边界写法是「左右两边零散元素先处理，剩余整块直接加」。

### 莫队

莫队用于离线区间查询：把查询按左端点所在块排序，块内按右端点排序，通过移动 `[l, r]` 两个指针增量维护答案。总移动次数约 `O(n√n)`，适合「增加/删除一个元素容易、合并两个区间困难」的统计题。

::: warn
莫队依赖「答案可以增量更新」。如果删掉一个元素后无法快速恢复答案，就不适合莫队。
:::

## 图论进阶专题

### 强连通分量与缩点

有向图中，任意两点互相可达的极大点集叫强连通分量（SCC）。Tarjan 用一次 DFS，配合 `dfn`（访问时间）和 `low`（能回溯到的最早时间）求 SCC。C 语言里用链式前向星存图：

```c title="tarjan_scc.c"
#include <stdbool.h>
#include <string.h>

#define MAXN 1000
#define MAXM 5000

int head[MAXN];
int to[MAXM];
int nxt[MAXM];
int edge_cnt;

int dfn[MAXN];
int low[MAXN];
int stk[MAXN];
int comp[MAXN];
bool on_stack[MAXN];
int timer;
int top;
int comp_cnt;

void add_edge(int u, int v) {
    to[edge_cnt] = v;
    nxt[edge_cnt] = head[u];
    head[u] = edge_cnt++;
}

void tarjan(int u) {
    dfn[u] = low[u] = ++timer;
    stk[top++] = u;
    on_stack[u] = true;
    for (int e = head[u]; e != -1; e = nxt[e]) {
        int v = to[e];
        if (dfn[v] == 0) {
            tarjan(v);
            if (low[v] < low[u]) {
                low[u] = low[v];
            }
        } else if (on_stack[v] && dfn[v] < low[u]) {
            low[u] = dfn[v];
        }
    }
    if (low[u] == dfn[u]) {
        for (;;) {
            int v = stk[--top];
            on_stack[v] = false;
            comp[v] = comp_cnt;
            if (v == u) {
                break;
            }
        }
        comp_cnt++;
    }
}

void tarjan_init(int n) {
    memset(head, -1, (size_t)n * sizeof(int));
    memset(dfn, 0, (size_t)n * sizeof(int));
    memset(on_stack, 0, (size_t)n * sizeof(bool));
    edge_cnt = 0;
    timer = 0;
    top = 0;
    comp_cnt = 0;
}
```

求出 SCC 后缩点，有向图就变成 DAG，可以接拓扑排序和 DP。全局数组要记得在 `tarjan_init` 里清零，`head` 要初始化成 -1。

### 割点与桥

无向图中，删掉一个点会让连通分量增加，这个点是割点；删掉一条边会断开，这条边是桥。同样用 `dfn`/`low` 判断：`low[v] >= dfn[u]` 时 u 是割点，`low[v] > dfn[u]` 时边 `(u, v)` 是桥。注意根节点要单独判断（至少两个子树）。

### 二分图匹配

二分图的最大匹配可以用匈牙利算法：对左边每个点尝试找增广路，找到就把匹配数加一：

```c title="hungarian.c"
#include <stdbool.h>
#include <stdlib.h>

static bool augment(int u, const int *const *adj, const int *deg,
                    int *match, bool *seen) {
    for (int i = 0; i < deg[u]; i++) {
        int v = adj[u][i];
        if (seen[v]) {
            continue;
        }
        seen[v] = true;
        if (match[v] == -1 ||
            augment(match[v], adj, deg, match, seen)) {
            match[v] = u;
            return true;
        }
    }
    return false;
}

int max_matching(int n, int m, const int *const *adj, const int *deg) {
    int *match = malloc((size_t)m * sizeof(int));
    bool *seen = malloc((size_t)m * sizeof(bool));
    int result = 0;
    if (match == NULL || seen == NULL) {
        free(match);
        free(seen);
        return -1;
    }
    for (int v = 0; v < m; v++) {
        match[v] = -1;
    }
    for (int u = 0; u < n; u++) {
        for (int v = 0; v < m; v++) {
            seen[v] = false;
        }
        if (augment(u, adj, deg, match, seen)) {
            result++;
        }
    }
    free(match);
    free(seen);
    return result;
}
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

最大流最小割定理：最大流等于最小割容量。C 语言实现时边要成对存储，反向边的下标可以用 `i ^ 1` 取到。

### 欧拉路径

一笔画问题：每条边恰好走一次。存在欧拉路径的条件是「奇度顶点为 0 或 2 个」（无向图），或「至多一个点出度比入度大 1、一个点入度比出度大 1」（有向图）。求路径用 Hierholzer 算法：DFS 走到不能走，回溯时把点加入结果，最后反转。

## 题型地图

### 按数据范围选

| 数据范围 | 优先考虑 |
| --- | --- |
| `n ≤ 20` | 状压 DP、枚举子集、回溯 |
| `n ≤ 100` | Floyd、区间 DP、三重循环 |
| `n ≤ 1000` | 二维 DP、双重循环、`O(n²)` 邻接矩阵 |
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

### C 语言调试清单

- 空输入、单元素、全相同元素；数组长度为 0 时循环会不会越界。
- 下标从 0 还是 1 开始，循环是开区间还是闭区间。
- `int` 溢出：乘积、前缀和、中点计算；必要时用 `long long`。
- `malloc` 返回值、数组边界、`free` 次数；用 `-fsanitize=address` 跑一遍。
- 递归深度、是否重复访问、回溯是否恢复现场。
- 字符串结尾的 `'\0'`、缓冲区是否够大、`strcpy` / `sprintf` 是否溢出。
- 排序是否稳定，`qsort` 比较器是否满足严格弱序。
- 结果是否需要取模，取模是否在每一步都做；负数取模是否要加 MOD。

::: tip
每次提交前用 `gcc -std=c11 -Wall -Wextra -fsanitize=address,undefined` 编译跑一遍小数据，大部分越界、未初始化和泄漏会在本地暴露，而不是在评测机上报错。
:::

## 常见误区

- **上来就写高级结构**：数据范围小的时候，暴力更省时间也更不容易错。
- **忽略离散化**：值域 10^9 但只有 10^5 个点，直接开数组会爆内存。
- **线段树懒标记下推时机错**：查询和修改前都要下推，漏一处结果就错。
- **ST 表用于带修改的题**：ST 表是静态结构，改一个点就要重建。
- **全局数组不初始化**：链式前向星的 `head` 不置为 -1，遍历会读到垃圾地址。
- **莫队用于无法增量更新的统计**：删除操作不可逆时，莫队不成立。

## 小结

- 树状数组用 lowbit 维护前缀信息，单点修改和前缀查询都是 `O(log n)`，常数小。
- 线段树能处理区间修改与查询，懒标记把区间操作降到 `O(log n)`，难点在标记合并与下推。
- ST 表适合静态区间最值，预处理 `O(n log n)`、查询 `O(1)`，不支持修改。
- 扫描线把二维面积问题转成一维区间覆盖，配合线段树使用。
- 凸包用叉积判转向，Andrew 算法排序后两遍扫描即可。
- 分块用 `O(√n)` 的单次代价换取简单实现，莫队适合可增量更新的离线区间查询。
- Tarjan 用 `dfn`/`low` 求强连通分量，缩点后可接拓扑排序和 DP；匈牙利算法用于二分图最大匹配。
- 题型地图按数据范围和问法两条线定位算法；C 语言里还要盯紧溢出、越界、初始化与内存释放。
