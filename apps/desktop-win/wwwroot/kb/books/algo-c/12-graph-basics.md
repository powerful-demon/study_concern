## 图的术语

图由顶点集合 V 和边集合 E 组成。边有方向叫有向图，没有方向叫无向图。度是顶点连接的边数，有向图分入度和出度。路径是相邻顶点有边相连的顶点序列，起终点相同的路径叫环，无向图中互相可达的极大顶点集合叫连通分量。边数接近 V² 的是稠密图，远小于 V² 的是稀疏图。

无向图中所有顶点的度数之和等于 2E（每条边贡献两个度），有向图中所有出度之和等于所有入度之和。没有边的孤立点也是一个连通分量。

## 三种表示

邻接矩阵用 n×n 的 0/1 矩阵存边，查边 O(1)，空间与遍历都是 O(n²)，适合稠密图；C 里用二维数组或 `malloc(n*n*sizeof(int))`。邻接表给每个顶点挂一个邻居链表，空间与遍历 O(n+m)，但不能 O(1) 查边。链式前向星用 head、to、nxt 三个数组，空间 O(n+m)、常数小。

| 表示 | 空间 | 查边 | 遍历所有边 | 适用 |
| --- | --- | --- | --- | --- |
| 邻接矩阵 | O(n²) | O(1) | O(n²) | 稠密图 |
| 邻接表 | O(n+m) | O(deg) | O(n+m) | 稀疏图 |
| 链式前向星 | O(n+m) | O(deg) | O(n+m) | C 常用 |

邻接表的边节点由 `malloc` 分配，释放时先存 `next` 再 `free`；头插法让遍历顺序与输入相反。

```c title="graph_adjlist.c"
#include <stdbool.h>
#include <stdlib.h>

typedef struct AdjNode {
    int to;
    struct AdjNode *next;
} AdjNode;

typedef struct {
    AdjNode **head;
    int n;
} Graph;

bool graph_init(Graph *g, int n) {
    g->head = calloc((size_t)n, sizeof *g->head);
    g->n = g->head ? n : 0;
    return g->head != NULL;
}

bool graph_add(Graph *g, int u, int v) {
    AdjNode *node = malloc(sizeof *node);
    if (!node) return false;
    node->to = v;
    node->next = g->head[u];
    g->head[u] = node;
    return true;
}

void graph_free(Graph *g) {
    for (int i = 0; i < g->n; i++) {
        AdjNode *cur = g->head[i];
        while (cur) {
            AdjNode *next = cur->next;
            free(cur);
            cur = next;
        }
    }
    free(g->head);
    g->head = NULL;
    g->n = 0;
}
```

链式前向星不为每条边单独 `malloc`：三个数组一次分配。`head[u]` 存首条出边下标，-1 表示没有；`to[edge]` 是终点，`nxt[edge]` 是下一条同起点的边。数组由调用方分配：head 长 n，to 与 nxt 长按边数上限（无向图 2m）。

```c title="graph_star.c"
void star_init(int *head, int n) {
    for (int i = 0; i < n; i++) head[i] = -1;
}

void star_add(int *head, int *to, int *nxt, int *edge, int u, int v) {
    to[*edge] = v;
    nxt[*edge] = head[u];
    head[u] = (*edge)++;
}
```

::: note 前向星的 head 哨兵
`head[u] == -1` 表示没有出边，遍历写成 `for (int e = head[u]; e != -1; e = nxt[e])`。不要把 0 当空，0 是第一条边的合法下标。
:::

## 广度优先搜索

BFS 用队列：起点入队并标记，每次弹出队头，把它的未访问邻点入队。先访问的节点经过边数最少，所以无权图里 BFS 给出最短步数。C 里队列用 `malloc` 的数组和 head、tail 两个下标；按层处理就记下每轮 `tail - head`。时间 O(V+E)，空间 O(V)。函数返回访问到的顶点数。

```c title="bfs_distance.c"
#include <stdlib.h>

int bfs(const int *head, const int *to, const int *nxt, int n,
        int s, int *dist) {
    int *q = malloc((size_t)n * sizeof *q);
    if (!q) return -1;
    for (int i = 0; i < n; i++) dist[i] = -1;
    int h = 0, t = 0;
    dist[s] = 0;
    q[t++] = s;
    while (h < t) {
        int u = q[h++];
        for (int e = head[u]; e != -1; e = nxt[e]) {
            int v = to[e];
            if (dist[v] == -1) {
                dist[v] = dist[u] + 1;
                q[t++] = v;
            }
        }
    }
    free(q);
    return t;
}
```

## 多源 BFS：腐烂的橘子

多源 BFS 把所有源点同时放进队列当第 0 层，一起向外扩散，每扩一层代表一分钟；不能对每个源点单独 BFS。腐烂的橘子：值为 2 的格子全入队，每轮把四个方向相邻的 1 变成 2，最后还有新鲜橘子返回 -1，否则返回轮数。二维网格展平成一维数组，队列存格子下标。

```c title="oranges_rot.c"
#include <stdlib.h>

int oranges_rotting(int *grid, int rows, int cols) {
    int total = rows * cols;
    int *q = malloc((size_t)total * sizeof *q);
    if (!q) return -1;
    static const int dr[4] = {1, -1, 0, 0};
    static const int dc[4] = {0, 0, 1, -1};
    int h = 0, t = 0, fresh = 0, minutes = 0;
    for (int i = 0; i < total; i++) {
        if (grid[i] == 2) q[t++] = i;
        else if (grid[i] == 1) fresh++;
    }
    while (h < t && fresh > 0) {
        int level = t - h;
        minutes++;
        for (int k = 0; k < level; k++) {
            int idx = q[h++];
            int r = idx / cols, c = idx % cols;
            for (int d = 0; d < 4; d++) {
                int nr = r + dr[d], nc = c + dc[d];
                if (nr < 0 || nr >= rows || nc < 0 || nc >= cols)
                    continue;
                int next = nr * cols + nc;
                if (grid[next] == 1) {
                    grid[next] = 2;
                    fresh--;
                    q[t++] = next;
                }
            }
        }
    }
    free(q);
    return fresh == 0 ? minutes : -1;
}
```

## 深度优先搜索

DFS 递归版：访问 u 后对未访问邻点递归；迭代版用显式栈，入栈时就标记，否则同一点会被多个邻点重复压栈。DFS 可求连通分量、环检测、拓扑排序，一次遍历 O(V+E) 时间、O(V) 空间。前向星的遍历都写成 `for (int e = head[u]; e != -1; e = nxt[e])`。

```c title="dfs_components.c"
#include <stdlib.h>

static void dfs(int u, const int *head, const int *to, const int *nxt,
                int *visited) {
    visited[u] = 1;
    for (int e = head[u]; e != -1; e = nxt[e]) {
        int v = to[e];
        if (!visited[v]) dfs(v, head, to, nxt, visited);
    }
}

int count_components(int n, const int *head, const int *to,
                     const int *nxt) {
    int *visited = calloc((size_t)n, sizeof *visited);
    if (!visited) return -1;
    int count = 0;
    for (int s = 0; s < n; s++) {
        if (!visited[s]) {
            count++;
            dfs(s, head, to, nxt, visited);
        }
    }
    free(visited);
    return count;
}
```

```c title="dfs_iterative.c"
#include <stdlib.h>

int dfs_iter(int n, const int *head, const int *to, const int *nxt,
             int start, int *order) {
    int *seen = calloc((size_t)n, sizeof *seen);
    int *stack = malloc((size_t)n * sizeof *stack);
    if (!seen || !stack) {
        free(seen);
        free(stack);
        return 0;
    }
    int top = 0, k = 0;
    seen[start] = 1;
    stack[top++] = start;
    while (top > 0) {
        int u = stack[--top];
        order[k++] = u;
        for (int e = head[u]; e != -1; e = nxt[e]) {
            int v = to[e];
            if (!seen[v]) {
                seen[v] = 1;
                stack[top++] = v;
            }
        }
    }
    free(seen);
    free(stack);
    return k;
}
```

::: tip BFS 与 DFS 只差取谁
两者都遍历图一遍，O(V+E)。BFS 用队列按层走，适合无权图最短路；DFS 用栈或递归往深走，适合连通性、拓扑顺序和回溯。换容器就换了遍历顺序。
:::

## 网格搜索与原地标记

网格图把每个格子当顶点，只与上下左右相邻。方向数组 `dr[4] = {1, -1, 0, 0}`、`dc[4] = {0, 0, 1, -1}`，走一步检查 `0 <= nr < rows` 与 `0 <= nc < cols`。访问过的格子改成 0 或 `#`，用输入本身当 visited。岛屿数量就是每遇到一个 `1`，计数并 DFS 把整块沉成 `0`。

::: warn 原地标记要赶在递归前
在 sink 开头就把 grid[r][c] 改成 0，再去递归邻居。若先递归再标记，两个相邻格子会互相反复进入，栈溢出。
:::

```c title="num_islands.c"
static const int dr[4] = {1, -1, 0, 0};
static const int dc[4] = {0, 0, 1, -1};

static void sink(char **grid, int rows, int cols, int r, int c) {
    if (r < 0 || r >= rows || c < 0 || c >= cols || grid[r][c] != '1')
        return;
    grid[r][c] = '0';
    for (int d = 0; d < 4; d++)
        sink(grid, rows, cols, r + dr[d], c + dc[d]);
}

int num_islands(char **grid, int rows, int cols) {
    int count = 0;
    for (int r = 0; r < rows; r++)
        for (int c = 0; c < cols; c++)
            if (grid[r][c] == '1') {
                count++;
                sink(grid, rows, cols, r, c);
            }
    return count;
}
```

被围绕的区域：先把四条边上的 `O` 做 flood 标成 `#`；再扫全盘，剩下的 `O` 改成 `X`，`#` 还原成 `O`。

```c title="surrounded_regions.c"
static void flood(char **b, int rows, int cols, int r, int c) {
    if (r < 0 || r >= rows || c < 0 || c >= cols || b[r][c] != 'O')
        return;
    b[r][c] = '#';
    flood(b, rows, cols, r + 1, c);
    flood(b, rows, cols, r - 1, c);
    flood(b, rows, cols, r, c + 1);
    flood(b, rows, cols, r, c - 1);
}

void solve(char **board, int rows, int cols) {
    for (int r = 0; r < rows; r++) {
        flood(board, rows, cols, r, 0);
        flood(board, rows, cols, r, cols - 1);
    }
    for (int c = 0; c < cols; c++) {
        flood(board, rows, cols, 0, c);
        flood(board, rows, cols, rows - 1, c);
    }
    for (int r = 0; r < rows; r++)
        for (int c = 0; c < cols; c++) {
            if (board[r][c] == 'O') board[r][c] = 'X';
            else if (board[r][c] == '#') board[r][c] = 'O';
        }
}
```

## 拓扑排序：Kahn

拓扑排序把有向无环图的顶点排成一列，使每条边的起点都在终点之前。Kahn 算法：统计入度，入度 0 的点进队列；出队一个点就把它指向的后继入度减 1，减到 0 入队。出队个数等于顶点数则成功，否则有环。时间 O(V+E)，空间 O(V)。`order` 中的有效元素个数就是返回值。

```c title="topo_kahn.c"
#include <stdlib.h>

int topo_kahn(int n, int m, const int *head, const int *to,
              const int *nxt, int *order) {
    int *indeg = calloc((size_t)n, sizeof *indeg);
    int *q = malloc((size_t)n * sizeof *q);
    if (!indeg || !q) {
        free(indeg);
        free(q);
        return -1;
    }
    for (int e = 0; e < m; e++) indeg[to[e]]++;
    int h = 0, t = 0, k = 0;
    for (int i = 0; i < n; i++)
        if (indeg[i] == 0) q[t++] = i;
    while (h < t) {
        int u = q[h++];
        order[k++] = u;
        for (int e = head[u]; e != -1; e = nxt[e]) {
            int v = to[e];
            if (--indeg[v] == 0) q[t++] = v;
        }
    }
    free(indeg);
    free(q);
    return k;
}
```

## 拓扑排序：DFS 后序

另一种做法用 DFS：状态 0 未访问、1 在栈上、2 已完成。遇到状态 1 的邻点说明有环，返回失败；节点完成时加入结果，最后整体反转得到拓扑序。时间 O(V+E)，空间 O(V)。下面用 `unsigned char` 存状态；返回 0 表示有环，-1 表示分配失败，否则返回顶点数。图很深时递归会爆栈，优先选 Kahn。

```c title="topo_dfs.c"
#include <stdlib.h>

static int visit(int u, const int *head, const int *to, const int *nxt,
                 unsigned char *state, int *order, int *k) {
    state[u] = 1;
    for (int e = head[u]; e != -1; e = nxt[e]) {
        int v = to[e];
        if (state[v] == 1) return 0;
        if (state[v] == 0 &&
            !visit(v, head, to, nxt, state, order, k))
            return 0;
    }
    state[u] = 2;
    order[(*k)++] = u;
    return 1;
}

int topo_dfs(int n, const int *head, const int *to, const int *nxt,
             int *order) {
    unsigned char *state = calloc((size_t)n, 1);
    if (!state) return -1;
    int k = 0;
    int ok = 1;
    for (int s = 0; s < n && ok; s++)
        if (state[s] == 0)
            ok = visit(s, head, to, nxt, state, order, &k);
    free(state);
    if (!ok) return 0;
    for (int i = 0, j = k - 1; i < j; i++, j--) {
        int tmp = order[i];
        order[i] = order[j];
        order[j] = tmp;
    }
    return k;
}
```

## 有向图环检测

有向图有环等价于拓扑排序失败。Kahn 的判据是出队顶点数小于 n：剩下入度不为 0 的点在环上或环的后继。DFS 的判据是遇到状态 1 的邻点（回边）。两种方法都要遍历全部顶点。

## 二分图判定

二分图是顶点能分成两组、每条边都跨组的图。染色法：对每个未染色点染 0，用 BFS 或 DFS 让邻居染相反颜色（`color[v] = color[u] ^ 1`）；碰到同色邻点就失败。必须对所有点循环，每个连通分量都要染到。时间 O(V+E)。

```c title="bipartite.c"
#include <stdbool.h>
#include <stdlib.h>

bool is_bipartite(int n, const int *head, const int *to,
                  const int *nxt) {
    int *color = malloc((size_t)n * sizeof *color);
    int *q = malloc((size_t)n * sizeof *q);
    if (!color || !q) {
        free(color);
        free(q);
        return false;
    }
    for (int i = 0; i < n; i++) color[i] = -1;
    for (int s = 0; s < n; s++) {
        if (color[s] != -1) continue;
        color[s] = 0;
        int h = 0, t = 0;
        q[t++] = s;
        while (h < t) {
            int u = q[h++];
            for (int e = head[u]; e != -1; e = nxt[e]) {
                int v = to[e];
                if (color[v] == -1) {
                    color[v] = color[u] ^ 1;
                    q[t++] = v;
                } else if (color[v] == color[u]) {
                    free(color);
                    free(q);
                    return false;
                }
            }
        }
    }
    free(color);
    free(q);
    return true;
}
```

## 并查集预告

并查集（Union-Find）维护动态连通关系：`find(x)` 返回集合代表，`union(a, b)` 合并两个集合。路径压缩加按秩合并后，均摊复杂度接近 O(1)。它适合「一边加边、一边问是否连通」的在线问题，比反复 BFS 快。第 14 章展开它和最小生成树；C 里用 `parent`、`rank` 两个数组即可实现。

## 常见坑

- **重复访问**：visited 要在入队、入栈时就标记，而不是出队时才标；否则同一节点会重复入队。
- **递归深度**：链状图深达 V，C 栈空间有限，深度上万可能溢出；改显式栈，或优先用 Kahn。
- **孤立点**：连通分量、二分图判定、拓扑排序都要循环全部顶点，不能只从一个起点出发。
- **下标体系**：题目常输入 1 到 n 的编号，数组按 0 到 n-1，转换时别漏减一，也别两套混用。
- **边的方向**：课程表的 `[a, b]` 表示先 b 后 a，建图写成 `b -> a`，写反会找不到起点。
- **带权最短路**：BFS 只适用于无权图，带权要用 Dijkstra（第 13 章）。
- **邻接表释放**：释放时先保存 `next` 再 `free(cur)`；前向星的数组也要一起释放。

## 小结

- 图分有向与无向，度分入度出度，还有路径、环、连通分量、稠密与稀疏的概念。
- 三表示：邻接矩阵 O(n²) 空间查边 O(1)，邻接表 O(n+m)，链式前向星是 head/to/nxt 数组。
- BFS 用队列按层走，无权图上第一次访问的距离就是最短步数；多源 BFS 所有源点同时入队。
- DFS 用递归或显式栈，能求连通分量；网格搜索用四方向、边界检查、原地标记当 visited。
- 拓扑排序用 Kahn（入度表 + 队列）或 DFS 后序，出队数少于顶点数说明有环。
- 二分图用染色法，每个连通分量都要染；并查集留在第 14 章。
- C 语言坑：邻接表逐个 free、前向星 head 用 -1 当空、显式栈与队列要检查 malloc。
