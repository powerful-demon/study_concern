## 贪心的两个条件与 DP 对比

贪心每一步都选「当前看起来最好」的选项，而且不回头。要得到全局最优，需要两个条件：**贪心选择性质**（第一步的最优选择能扩展成全局最优解）与**最优子结构**（子问题的最优解能组成原问题的最优解）。与动态规划的区别：DP 比较所有转移、保留子问题的解；贪心只保留一个状态，不回退，通常更快，但必须证明。

| 对比 | 贪心 | 动态规划 |
| --- | --- | --- |
| 每步决策 | 直接选当前最优 | 比较所有转移 |
| 状态 | 通常只有当前量 | 需要定义状态与转移 |
| 正确性 | 需要证明 | 转移正确即可 |
| 复杂度 | 通常 `O(n log n)` | 通常更高 |
| 典型题 | 区间调度、Huffman | 背包、LIS |

## 交换论证：怎么写证明

证明贪心常用交换论证：取任意最优解，找到它与贪心解的第一个差异，用贪心的选择替换最优解里的选择，证明替换后仍最优（或不变差）；反复交换就能把某个最优解变成贪心解。以「最多不重叠区间」为例：最优解第一个区间是 `[a, b]`，贪心选结束最早的 `[c, d]`，有 `d <= b`；把 `[a, b]` 换成 `[c, d]` 后后续区间仍不冲突，数量不变；若冲突，说明 `d` 大于后续区间的开始，而 `d <= b`，它原本就会与 `[a, b]` 冲突，矛盾。

## 区间问题：调度、会议室与合并区间

区间用 `typedef struct { int start, end; } Interval;` 表示。`qsort` 的比较器接收 `const void *`，先转回结构体指针再比较；不要写 `return a->end - b->end`，差值可能溢出 `int`，用三路比较 `(x > y) - (x < y)` 最稳。区间调度按结束时间升序，每次选开始时间不早于上一个结束时间的区间。会议室 II 把开始、结束分别排序后双指针扫一遍，等价于用小根堆维护最早结束时间；合并区间按开始时间排序，能接上就合并。

```c title="interval_schedule.c"
#include <limits.h>
#include <stdio.h>
#include <stdlib.h>

typedef struct { int start, end; } Interval;

/* 按结束时间升序；三路比较，避免相减溢出 */
int cmp_end(const void *a, const void *b)
{
    const Interval *x = a, *y = b;
    if (x->end != y->end) return x->end < y->end ? -1 : 1;
    return (x->start > y->start) - (x->start < y->start);
}

int max_non_overlap(Interval *a, int n)
{
    qsort(a, (size_t)n, sizeof *a, cmp_end);
    int count = 0, last = INT_MIN;
    for (int i = 0; i < n; i++) {
        if (a[i].start >= last) {       /* 不重叠，选它 */
            count++;
            last = a[i].end;
        }
    }
    return count;
}
```

```c title="meeting_rooms.c"
#include <stdio.h>
#include <stdlib.h>

int cmp_int(const void *a, const void *b)
{
    int x = *(const int *)a, y = *(const int *)b;
    return (x > y) - (x < y);
}

/* 开始、结束分别排序再双指针扫：等价于小根堆 */
int min_rooms(const int (*iv)[2], int n)
{
    if (n == 0) return 0;
    int *starts = malloc((size_t)n * sizeof *starts);
    int *ends = malloc((size_t)n * sizeof *ends);
    if (!starts || !ends) { free(starts); free(ends); return -1; }
    for (int i = 0; i < n; i++) {
        starts[i] = iv[i][0];
        ends[i] = iv[i][1];
    }
    qsort(starts, (size_t)n, sizeof *starts, cmp_int);
    qsort(ends, (size_t)n, sizeof *ends, cmp_int);
    int rooms = 0, j = 0;
    for (int i = 0; i < n; i++) {
        if (starts[i] < ends[j]) rooms++;   /* 最早结束的还没空 */
        else j++;                           /* 空出一间，复用 */
    }
    free(starts);
    free(ends);
    return rooms;
}

int main(void)
{
    int a[][2] = {{0, 30}, {5, 10}, {15, 20}};
    printf("%d\n", min_rooms(a, 3));        /* 2 */
    return 0;
}
```

```c title="merge_intervals.c"
#include <stdio.h>
#include <stdlib.h>

typedef struct { int start, end; } Interval;

int cmp_start(const void *a, const void *b)
{
    const Interval *x = a, *y = b;
    if (x->start != y->start) return x->start < y->start ? -1 : 1;
    return (x->end > y->end) - (x->end < y->end);
}

/* 原地合并：结果段放在 a[0..k]，返回段数 */
int merge_intervals(Interval *a, int n)
{
    if (n == 0) return 0;
    qsort(a, (size_t)n, sizeof *a, cmp_start);
    int k = 0;
    for (int i = 1; i < n; i++) {
        if (a[i].start <= a[k].end) {
            if (a[i].end > a[k].end) a[k].end = a[i].end;
        } else {
            a[++k] = a[i];
        }
    }
    return k + 1;
}
```

## 跳跃游戏与加油站

跳跃游戏 I 维护「当前能到达的最远下标」，遍历位置超过它就失败。跳跃游戏 II 在 `i == cur_end` 时计数加一，等价于 BFS 的层数。加油站：总油量小于总消耗一定无解；否则从 0 出发，油量中途为负就把起点挪到下一个站——这一段内任何起点都走不通。

```c title="jump_game.c"
#include <stdbool.h>
#include <stdio.h>

bool can_jump(const int *nums, int n)
{
    int reach = 0;                     /* 当前能到达的最远下标 */
    for (int i = 0; i < n; i++) {
        if (i > reach) return false;   /* 连 i 都到不了 */
        if (i + nums[i] > reach) reach = i + nums[i];
    }
    return true;
}

int min_jumps(const int *nums, int n)
{
    int jumps = 0, cur_end = 0, farthest = 0;
    for (int i = 0; i < n - 1; i++) {  /* 最后一格不用再跳 */
        if (i + nums[i] > farthest) farthest = i + nums[i];
        if (i == cur_end) {            /* 必须再跳一次 */
            jumps++;
            cur_end = farthest;
        }
    }
    return jumps;
}

int main(void)
{
    int a[] = {2, 3, 1, 1, 4};
    printf("%d %d\n", can_jump(a, 5), min_jumps(a, 5)); /* 1 2 */
    return 0;
}
```

```c title="gas_station.c"
#include <stdio.h>

int can_complete_circuit(const int *gas, const int *cost, int n)
{
    if (n <= 0) return -1;
    int start = 0;
    long long tank = 0, total = 0;     /* 累加用 long long 防溢出 */
    for (int i = 0; i < n; i++) {
        long long d = (long long)gas[i] - cost[i];
        tank += d;
        total += d;
        if (tank < 0) {                /* 从 start 到 i 走不通 */
            start = i + 1;             /* 起点只能往后挪 */
            tank = 0;
        }
    }
    return total >= 0 ? start : -1;
}

int main(void)
{
    int gas[] = {1, 2, 3, 4, 5}, cost[] = {3, 4, 5, 1, 2};
    printf("%d\n", can_complete_circuit(gas, cost, 5)); /* 3 */
    return 0;
}
```

## 分发糖果与摆动序列

分发糖果要满足「分高的比相邻多」：左右各扫一遍，取两次结果的最大值。摆动序列的长度只与相邻差值的正负有关，连续上升或下降只算一次，用 `up`、`down` 交替更新即可。

```c title="candy.c"
#include <stdio.h>
#include <stdlib.h>

long long candy(const int *ratings, int n)
{
    if (n <= 0) return 0;
    int *left = malloc((size_t)n * sizeof *left);
    int *right = malloc((size_t)n * sizeof *right);
    if (!left || !right) { free(left); free(right); return -1; }
    for (int i = 0; i < n; i++) left[i] = right[i] = 1;
    for (int i = 1; i < n; i++)          /* 右比左大 */
        if (ratings[i] > ratings[i - 1]) left[i] = left[i - 1] + 1;
    for (int i = n - 2; i >= 0; i--)      /* 左比右大 */
        if (ratings[i] > ratings[i + 1]) right[i] = right[i + 1] + 1;
    long long sum = 0;
    for (int i = 0; i < n; i++)
        sum += left[i] > right[i] ? left[i] : right[i];
    free(left);
    free(right);
    return sum;
}

int main(void)
{
    int r[] = {1, 0, 2};
    printf("%lld\n", candy(r, 3));         /* 5 */
    return 0;
}
```

```c title="wiggle.c"
#include <stdio.h>

int wiggle_max_length(const int *nums, int n)
{
    if (n < 2) return n;
    int up = 1, down = 1;
    for (int i = 1; i < n; i++) {
        if (nums[i] > nums[i - 1]) up = down + 1;      /* 上升沿 */
        else if (nums[i] < nums[i - 1]) down = up + 1; /* 下降沿 */
    }
    return up > down ? up : down;
}
```

## Huffman 编码与任务调度

Huffman 编码每次取最小的两个权重合并再放回，合并代价之和就是最优编码的总长度，复杂度 `O(n log n)`；小根堆或排序加合并队列都能实现。任务调度带冷却时，按出现次数降序排：设最大频次为 `maxc`、达到最大频次的种类数为 `num_max`，答案取 `(maxc - 1) * (n + 1) + num_max` 与任务总数的较大值；等价于每轮用堆取 `n + 1` 个不同任务模拟。

```c title="huffman.c"
#include <stdio.h>
#include <stdlib.h>

int cmp_ll(const void *a, const void *b)
{
    long long x = *(const long long *)a, y = *(const long long *)b;
    return (x > y) - (x < y);
}

/* 两个队列的写法：原权重排好序，合并结果队列也单调 */
long long pick(long long *w, int *i, int n, long long *m, int *j, int mm)
{
    if (*i < n && (*j >= mm || w[*i] <= m[*j])) return w[(*i)++];
    return m[(*j)++];
}

long long huffman_cost(long long *w, int n)
{
    if (n <= 1) return 0;
    qsort(w, (size_t)n, sizeof *w, cmp_ll);
    long long *m = malloc((size_t)n * sizeof *m);
    if (!m) return -1;
    int i = 0, j = 0;
    long long total = 0;
    for (int k = 0; k < n - 1; k++) {
        long long a = pick(w, &i, n, m, &j, k);
        long long b = pick(w, &i, n, m, &j, k);
        m[k] = a + b;
        total += m[k];                  /* 每次合并的代价累加 */
    }
    free(m);
    return total;
}
```

```c title="task_scheduler.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

int cmp_desc(const void *a, const void *b)
{
    int x = *(const int *)a, y = *(const int *)b;
    return (x < y) - (x > y);
}

int least_interval(const char *tasks, int n)
{
    int cnt[26] = {0};
    int len = (int)strlen(tasks);
    if (len == 0) return 0;
    for (int i = 0; i < len; i++) cnt[tasks[i] - 'A']++;
    qsort(cnt, 26, sizeof cnt[0], cmp_desc);
    int maxc = cnt[0], num_max = 0;
    while (num_max < 26 && cnt[num_max] == maxc) num_max++;
    int slots = (maxc - 1) * (n + 1) + num_max;
    return slots > len ? slots : len;
}
```

## 排序 + 贪心：气球与身高队列

用最少箭引爆气球和区间调度几乎一样，只是按区间右端点排序，判断「左端点大于当前箭的位置」。根据身高重建队列：先按身高降序、同身高按人数升序排序，再依次把每个人插到队列第 `k` 个位置，这样前面恰好有 `k` 个不矮于他的人。

```c title="min_arrows.c"
#include <stdio.h>
#include <stdlib.h>

typedef struct { int start, end; } Interval;

int cmp_end(const void *a, const void *b)
{
    const Interval *x = a, *y = b;
    if (x->end != y->end) return x->end < y->end ? -1 : 1;
    return (x->start > y->start) - (x->start < y->start);
}

int find_min_arrows(Interval *p, int n)
{
    qsort(p, (size_t)n, sizeof *p, cmp_end);
    int arrows = 0;
    long long pos = -(1LL << 60);      /* 上一支箭的位置 */
    for (int i = 0; i < n; i++) {
        if (p[i].start > pos) {        /* 这支箭射不到这个气球 */
            arrows++;
            pos = p[i].end;
        }
    }
    return arrows;
}

int main(void)
{
    Interval p[] = {{10, 16}, {2, 8}, {1, 6}, {7, 12}};
    printf("%d\n", find_min_arrows(p, 4)); /* 2 */
    return 0;
}
```

```c title="reconstruct_queue.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

typedef struct { int h, k; } Person;

int cmp_person(const void *a, const void *b)
{
    const Person *x = a, *y = b;
    if (x->h != y->h) return x->h > y->h ? -1 : 1; /* 身高降序 */
    return (x->k > y->k) - (x->k < y->k);          /* k 升序 */
}

void reconstruct(Person *p, int n, Person *q)
{
    qsort(p, (size_t)n, sizeof *p, cmp_person);
    for (int i = 0; i < n; i++) {
        if (p[i].k < i)
            memmove(&q[p[i].k + 1], &q[p[i].k],
                    (size_t)(i - p[i].k) * sizeof *q);
        q[p[i].k] = p[i];
    }
}
```

## 什么时候不能贪心

贪心反例的关键在于「选当前最优会堵死后面更好的组合」。0/1 背包按单位重量价值排序贪心会出错：容量 10，物品 A 重 6 价值 12、B 重 5 价值 9、C 重 5 价值 9，贪心先拿 A 得 12，剩下 4 装不下别的；最优是拿 B 和 C，总价值 18。硬币找零同理：面值 `[1, 3, 4]`、额度 6，贪心拿 4+1+1 共 3 枚，最优是 3+3 共 2 枚。

```c title="greedy_counterexample.c"
#include <limits.h>
#include <stdio.h>
#include <stdlib.h>

int cmp_desc(const void *a, const void *b)
{
    int x = *(const int *)a, y = *(const int *)b;
    return (x < y) - (x > y);
}

int greedy_coins(int *coins, int n, int amount)
{
    qsort(coins, (size_t)n, sizeof *coins, cmp_desc);
    int used = 0;
    for (int i = 0; i < n; i++) {
        used += amount / coins[i];
        amount %= coins[i];
    }
    return amount == 0 ? used : -1;
}

int dp_coins(const int *coins, int n, int amount)
{
    const int INF = INT_MAX / 4;
    int *dp = malloc((size_t)(amount + 1) * sizeof *dp);
    if (!dp) return -1;
    for (int a = 0; a <= amount; a++) dp[a] = INF;
    dp[0] = 0;
    for (int a = 1; a <= amount; a++)
        for (int i = 0; i < n; i++)
            if (coins[i] <= a && dp[a - coins[i]] + 1 < dp[a])
                dp[a] = dp[a - coins[i]] + 1;
    int ans = dp[amount] >= INF ? -1 : dp[amount];
    free(dp);
    return ans;
}

int main(void)
{
    int c[] = {1, 3, 4};
    printf("%d %d\n", greedy_coins(c, 3, 6), dp_coins(c, 3, 6));
    return 0; /* 3 2 */
}
```

::: warn
贪心前先找反例：构造两个小数据，一个让贪心失败，一个让贪心与暴力一致。找不到反例不代表证明成立，但找到反例能立刻省下证明。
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

- **qsort 比较器**：返回 `const void *` 转回结构体再比，用 `(x > y) - (x < y)` 的三路写法；`a->end - b->end` 遇到极端值会溢出，比较器还必须在整个数组上一致。
- **排序键选错**：区间类最常见的是把开始时间当成结束时间排序；先写清判断条件再定键。
- **相等元素的处理**：结束时间相同时顺序任意；重建队列时同身高要按 `k` 升序。
- **区间边界与 int**：端点能否相接按题意决定（`start >= end` 还是 `start > end`）；坐标和箭的位置用 `long long` 存，`INT_MIN` 当负无穷。
- **贪心换不来最优**：0/1 背包、面值不规整的硬币找零别硬套，先想 DP 或搜索。
- **跳跃游戏 II 的计数时机**：在 `i == cur_end` 时加一，不要在每个位置都加。

::: key
判断能不能贪心：先找反例，再写交换论证；两样都拿不出来就退回动态规划或搜索。
:::

## 小结

- 贪心需要贪心选择性质和最优子结构，与 DP 的区别是不枚举、不回退。
- 交换论证是证明贪心的标准方法：找第一个差异，替换，保持最优。
- 区间类问题多按结束时间或开始时间排序，配合堆或双指针。
- 跳跃游戏用最远下标，加油站判断总油量并把起点后移。
- 分发糖果左右各扫一遍；摆动序列只数相邻差值符号的变化。
- Huffman 用堆合并最小权重；任务调度用最大频次公式或堆模拟。
- 贪心失效的典型是 0/1 背包和面值不规整的硬币找零。
- 常见坑：qsort 比较器溢出、排序键、相等元素、区间端点与 int 边界。
