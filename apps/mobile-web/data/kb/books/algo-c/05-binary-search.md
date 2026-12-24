## 二分的前提：单调性与可判定性

在 100 万条有序记录里找一个值，顺序扫描最坏要 100 万次，二分只要约 20 次。

设候选区间为 `[lo, hi]`，取 `mid`，用谓词 `P(mid)` 判断答案在 mid 哪侧。只要 `P` 单调（形如「假、假、真、真」或「真、真、假、假」），每轮就能排除一半。**整体有序只是单调最常见的来源，并非必要条件。** 旋转数组 `[4, 5, 6, 7, 0, 1, 2]` 找最小值，比较 `a[mid]` 与 `a[hi]` 即可确定在哪半边；峰值数组比较 `a[mid]` 与 `a[mid + 1]`，上坡则峰值在右侧。

| 场景 | 单调判据 | 每轮排除 |
| --- | --- | --- |
| 有序数组查目标 | `a[mid] < target` | 左半或右半 |
| 旋转数组最小值 | `a[mid] > a[hi]` | 左半或右半 |
| 二分答案（min 型） | `check(mid)` 为真 | 大于 mid 的右半段 |
| 二分答案（max 型） | `check(mid)` 为真 | 小于 mid 的左半段 |

::: key
二分的前提只有两条：区间能按 mid 折半，判定随 mid 单调。判定最好 O(1)；若判定要 O(n)，总复杂度 O(n log n)，未必比直接扫一遍快。
:::

## 三种区间写法与死循环

三种写法都正确，错误几乎都来自区间语义与更新语句不配套：

| 写法 | 初始区间 | 循环条件 | 收缩方式 | 用途 |
| --- | --- | --- | --- | --- |
| 左闭右闭 | `lo = 0, hi = n - 1` | `lo <= hi` | `lo = mid + 1` 或 `hi = mid - 1` | 查目标值 |
| 左闭右开 | `lo = 0, hi = n` | `lo < hi` | `lo = mid + 1` 或 `hi = mid` | lower_bound |
| 开区间 | `lo = -1, hi = n` | `lo + 1 < hi` | `lo = mid` 或 `hi = mid` | 找边界 |

闭区间写法最直观，mid 命中直接返回：

```c title="binary_search_closed.c"
#include <stdio.h>

int binary_search_closed(const int *a, int n, int target)
{
    int lo = 0, hi = n - 1;
    while (lo <= hi) {                 /* 区间 [lo, hi] 非空 */
        int mid = lo + (hi - lo) / 2;
        if (a[mid] == target) {
            return mid;
        }
        if (a[mid] < target) {
            lo = mid + 1;              /* mid 已排除 */
        } else {
            hi = mid - 1;              /* mid 已排除 */
        }
    }
    return -1;
}
```

开区间把 `lo`、`hi` 都当作取不到的哨兵，循环结束时 `hi` 是候选答案：

```c title="binary_search_open.c"
#include <stdio.h>

int binary_search_open(const int *a, int n, int target)
{
    int lo = -1, hi = n;               /* 答案只可能在 (lo, hi] */
    while (lo + 1 < hi) {
        int mid = lo + (hi - lo) / 2;
        if (a[mid] == target) {
            return mid;
        }
        if (a[mid] < target) {
            lo = mid;
        } else {
            hi = mid;
        }
    }
    return -1;
}
```

死循环与漏解有四个根源：

- **mid 不前进**：闭区间里写 `lo = mid`，当 `hi = lo + 1` 时 `mid = lo`，区间不缩小；应写 `lo = mid + 1` 或用上取整。
- **循环条件不匹配**：`while (lo < hi)` 配闭区间会漏最后一个元素；`while (lo <= hi)` 配半开区间可能访问 `a[n]`。
- **多收缩一步**：半开区间找 lower_bound 时写 `hi = mid - 1`，会丢掉候选 mid。
- **整数溢出**：`(lo + hi) / 2` 在 lo、hi 很大时会溢出；写成 `lo + (hi - lo) / 2`。

::: warn
拿 `lo = 0, hi = 1` 和空数组各手跑一遍，确认每轮至少一个端点改变、mid 要么被排除要么留在缩小的区间里。开区间语义更绕，初学优先用闭区间或半开区间。
:::

## lower_bound 与 upper_bound

定义（下标从 0 开始，数组升序）：

- `lower_bound(x)`：第一个满足 `a[i] >= x` 的下标；全部小于 x 时返回 n。
- `upper_bound(x)`：第一个满足 `a[i] > x` 的下标；全部小于等于 x 时返回 n。

以 `[1, 2, 2, 2, 5, 7]` 为例，`lower_bound(2) = 1`，`upper_bound(2) = 4`，相减得到 2 的个数 3；x 不存在时两者相等，正好是插入位置。

两个手写模板只差一个等号，都采用左闭右开区间：

```c title="lower_upper.c"
#include <stdio.h>

int lower_bound(const int *a, int n, int x)
{
    int lo = 0, hi = n;                /* 搜索区间 [lo, hi) */
    while (lo < hi) {
        int mid = lo + (hi - lo) / 2;
        if (a[mid] < x) {
            lo = mid + 1;
        } else {
            hi = mid;                  /* mid 可能是答案 */
        }
    }
    return lo;
}

int upper_bound(const int *a, int n, int x)
{
    int lo = 0, hi = n;
    while (lo < hi) {
        int mid = lo + (hi - lo) / 2;
        if (a[mid] <= x) {
            lo = mid + 1;
        } else {
            hi = mid;
        }
    }
    return lo;
}

int main(void)
{
    int a[] = {1, 2, 2, 2, 5, 7};
    int l = lower_bound(a, 6, 2);
    int u = upper_bound(a, 6, 2);
    printf("%d %d %d\n", l, u, u - l);  /* 1 4 3 */
    return 0;
}
```

C 标准库的 `bsearch` 声明在 `<stdlib.h>`，返回指向匹配元素的 `void *`，找不到返回 `NULL`。它只保证「找到某一个相等元素」，不保证第一个，也不能给出插入位置；需要 lower_bound / upper_bound 语义时手写模板更合适。用 `bsearch` 时比较器同 `qsort`，返回值要转成 `const int *`。

搜索插入位置就是 lower_bound；查找第一个和最后一个位置分别用 lower_bound 与 upper_bound 减一，不存在时返回 `[-1, -1]`。

## 经典变体：旋转数组与峰值

### 旋转数组的最小值

升序数组旋转一次后不再整体有序，但比较 `mid` 与右端点，总能确定最小值在哪一半：

```c title="find_min_rotated.c"
#include <stdio.h>

int find_min_rotated(const int *a, int n)
{
    int lo = 0, hi = n - 1;
    while (lo < hi) {
        int mid = lo + (hi - lo) / 2;
        if (a[mid] > a[hi]) {
            lo = mid + 1;              /* 最小值在右半边，mid 排除 */
        } else {
            hi = mid;                  /* 最小值在 [lo, mid] 内 */
        }
    }
    return a[lo];
}
```

复杂度 O(log n)。若数组含重复元素，`a[mid] == a[hi]` 时无法判断，只能 `hi--`，最坏 O(n)。

### 峰值元素

峰值元素严格大于左右邻居，边界视为负无穷，题目通常保证相邻元素不相等。比较 `mid` 与 `mid + 1`：上坡则峰值一定在右侧，下坡则在 `mid` 或其左侧：

```c title="find_peak.c"
#include <stdio.h>

int find_peak(const int *a, int n)
{
    int lo = 0, hi = n - 1;
    while (lo < hi) {
        int mid = lo + (hi - lo) / 2;
        if (a[mid] < a[mid + 1]) {
            lo = mid + 1;              /* 上坡，峰值在右侧 */
        } else {
            hi = mid;                  /* 下坡，峰值在 mid 或左侧 */
        }
    }
    return lo;
}
```

`mid + 1` 不越界依赖 `lo < hi`；若写成 `lo <= hi`，`mid` 可能取到末尾，访问 `a[mid + 1]` 越界。

## 二分答案：把最优化变成判定

有些题求「最大值最小」「最小值最大」，构造最优解很难，但给定候选值 x，判断「能否做到」容易。二分答案就是确定答案区间、二分候选值，再用 `check(x)` 判断是否可行。前提是单调：min 型里 `check(x)` 为真则更大的 x 也为真；max 型里 `check(x)` 为真则更小的 x 也为真。`check` 不单调时，二分答案会给出错误结果。模板如下：

```text title="binary_answer_template.txt"
# min 型：求最小可行值，check 从假变真
lo, hi = 下界, 上界
while lo < hi:
    mid = (lo + hi) // 2
    if check(mid): hi = mid        # mid 可行，答案不大于 mid
    else: lo = mid + 1             # mid 不可行，答案更大
return lo

# max 型：求最大可行值，check 从真变假
lo, hi = 下界, 上界
while lo < hi:
    mid = (lo + hi + 1) // 2       # 上取整，防止原地打转
    if check(mid): lo = mid        # mid 可行，答案不小于 mid
    else: hi = mid - 1
return lo
```

### 最小化最大值

分割数组：把数组分成 k 段连续子数组，使各段和的最大值最小。给定上限 `limit`，判断能否分成不超过 k 段且每段和不超过 `limit`：贪心累加，超过就新开一段。答案范围 `[max(a), sum(a)]`，判定 O(n)，复杂度 O(n log(sum - max))。

```c title="split_array.c"
#include <stdio.h>

int can_split(const int *a, int n, int k, long long limit)
{
    int count = 1;
    long long sum = 0;
    for (int i = 0; i < n; i++) {
        if (a[i] > limit) {
            return 0;                  /* 单个元素都放不下 */
        }
        if (sum + a[i] > limit) {
            count++;                   /* 当前段装不下，新开一段 */
            sum = a[i];
        } else {
            sum += a[i];
        }
    }
    return count <= k;
}

long long split_array(const int *a, int n, int k)
{
    long long lo = a[0], hi = 0;
    for (int i = 0; i < n; i++) {
        if (a[i] > lo) lo = a[i];
        hi += a[i];
    }
    while (lo < hi) {
        long long mid = lo + (hi - lo) / 2;
        if (can_split(a, n, k, mid)) {
            hi = mid;
        } else {
            lo = mid + 1;
        }
    }
    return lo;
}

int main(void)
{
    int a[] = {7, 2, 5, 10, 8};
    printf("%lld\n", split_array(a, 5, 2)); /* 18 */
    return 0;
}
```

运输能力同理：每船载重上限为 `capacity`，贪心每天尽量多装，装不下就新开一天；`check` 判断所需天数是否不超过 `days`，边界 `[max(w), sum(w)]`：

```c title="ship_capacity.c"
#include <stdio.h>

static int days_needed(const int *w, int n, long long cap)
{
    int days = 1;
    long long load = 0;
    for (int i = 0; i < n; i++) {
        if (load + w[i] > cap) {
            days++;
            load = w[i];
        } else {
            load += w[i];
        }
    }
    return days;
}

long long ship_capacity(const int *w, int n, int days)
{
    long long lo = 0, hi = 0;
    for (int i = 0; i < n; i++) {
        if (w[i] > lo) lo = w[i];
        hi += w[i];
    }
    while (lo < hi) {
        long long mid = lo + (hi - lo) / 2;
        if (days_needed(w, n, mid) <= days) {
            hi = mid;
        } else {
            lo = mid + 1;
        }
    }
    return lo;
}

int main(void)
{
    int w[] = {1, 2, 3, 4, 5, 6, 7, 8, 9, 10};
    printf("%lld\n", ship_capacity(w, 10, 5)); /* 15 */
    return 0;
}
```

### 最大化最小值

最小距离：在数轴上选 m 个点，使任意两点的最小距离尽量大。给定 `gap`，贪心从左到右选点，能放就放；能放下的点数至少 m 即可行。这是 max 型，mid 要上取整：

```c title="max_min_distance.c"
#include <stdio.h>
#include <stdlib.h>

static int cmp_int(const void *p, const void *q)
{
    int x = *(const int *)p;
    int y = *(const int *)q;
    return (x > y) - (x < y);
}

static int can_place(const int *pos, int n, int m, int gap)
{
    int count = 1;
    int last = pos[0];
    for (int i = 1; i < n; i++) {
        if (pos[i] - last >= gap) {
            count++;
            last = pos[i];
        }
    }
    return count >= m;
}

int max_min_distance(int *pos, int n, int m)
{
    qsort(pos, (size_t)n, sizeof pos[0], cmp_int);
    int lo = 1, hi = pos[n - 1] - pos[0];
    while (lo < hi) {
        int mid = lo + (hi - lo + 1) / 2; /* 上取整 */
        if (can_place(pos, n, m, mid)) {
            lo = mid;
        } else {
            hi = mid - 1;
        }
    }
    return lo;
}

int main(void)
{
    int pos[] = {1, 2, 3, 4, 7};
    printf("%d\n", max_min_distance(pos, 5, 3)); /* 3 */
    return 0;
}
```

安排任务同理：把任务分成连续 k 段，使各段和的最小值尽量大。`check(limit)` 贪心累加，每段和达到 `limit` 就切段，返回段数是否至少为 k；边界 `[0, sum(tasks) / k]`，用 max 型模板和上取整。

边界坑：上下界取错会丢失最优解；贪心依赖「选得越早，剩余越多」，发现反例要换判定方法；`check` 不要修改共享变量。

::: tip
看到「最大值最小」「最小值最大」「至少需要」「最多能选」，又能在 O(n) 内判断候选值行不行，优先考虑二分答案。写 `check` 前先用小例子确认：x 增大时，结果是否只从一个方向翻转。
:::

## 浮点二分与精度控制

实数轴上的二分同样维护包含答案的区间并不断折半，区别在停止条件：浮点数不能靠 `lo <= hi` 结束，否则可能因舍入永远差一点。两种策略：

- **固定迭代次数**：循环 100 次左右。区间每轮减半，100 轮后缩小到初始的 `2^-100`，远超 double 精度，不会死循环。
- **误差阈值 eps**：`while (hi - lo > eps)`，适合要求误差上限的场景；eps 不要小于 `1e-15`，否则接近浮点分辨率，循环可能空转。

```c title="sqrt_binary.c"
#include <stdio.h>

double sqrt_binary(double x, double eps)
{
    if (x <= 0.0) {
        return 0.0;
    }
    double lo = (x < 1.0) ? 0.0 : 1.0;
    double hi = (x < 1.0) ? 1.0 : x;
    while (hi - lo > eps) {
        double mid = (lo + hi) / 2.0;
        if (mid * mid < x) {
            lo = mid;
        } else {
            hi = mid;
        }
    }
    return (lo + hi) / 2.0;
}

int main(void)
{
    printf("%.9f\n", sqrt_binary(2.0, 1e-9)); /* 1.414213562 */
    return 0;
}
```

边界情况：x 为 0 或 1 时区间要正确；`mid * mid` 在大数上可能溢出成 inf，可收紧上界或改除法；浮点比较要留余量，如 `mid * mid <= x + 1e-12`。

## C 语言实现细节：mid 与下标

`mid = lo + (hi - lo) / 2` 是 C 数组二分的标准写法。`(lo + hi) / 2` 在 lo、hi 都接近 `INT_MAX` 时是有符号溢出，属于未定义行为。数组下标非负且 `n <= INT_MAX` 时，`hi - lo` 不会超过 `n - 1`，先减后加是安全的。

```c title="mid_safe.c"
#include <stdio.h>

int main(void)
{
    int lo = 2000000000, hi = 2100000000;
    int mid = lo + (hi - lo) / 2;   /* 先减后加，不溢出 */
    printf("%d\n", mid);            /* 2050000000 */
    return 0;
}
```

`size_t` 是无符号的：`size_t hi = n - 1` 在 `n == 0` 时下溢成 `SIZE_MAX`，循环永远停不下来。二分下标要么统一用 `int`，要么像下面这样用左闭右开并守卫：

```c title="index_safe.c"
#include <stddef.h>

long find_first_ge(const int *a, size_t n, int x)
{
    size_t lo = 0, hi = n;           /* 左闭右开，n == 0 也成立 */
    while (lo < hi) {
        size_t mid = lo + (hi - lo) / 2;
        if (a[mid] < x) {
            lo = mid + 1;
        } else {
            hi = mid;
        }
    }
    return (long)lo;                  /* 等于 n 表示没有 */
}
```

另外，数组作为参数传入函数会退化成指针：`int a[]` 与 `int *a` 等价，`sizeof a / sizeof a[0]` 在函数里算出的不是元素个数，长度必须另外传。`lower_bound` 返回 `n` 时不能再读 `a[n]`，先判 `pos < n`。

## 排序成本与不该二分的场景

二分通常需要有序。输入无序时，先排序是 O(n log n)，之后每次查询 O(log n)：

- **查询次数**：只查一次时，排序加二分的 O(n log n) 不如线性扫描 O(n)；查询 k 次时总代价 O(n log n + k log n)，k 大才值得排序。
- **输入已经有序**：直接用；C 的 `qsort` 会原地修改数组，重复调用前要想清楚。
- **需要动态插入删除**：静态数组插入是 O(n)，二分省下的时间会被挪动元素抵消，改用平衡树、堆或哈希表。

| 场景 | 更合适的做法 | 原因 |
| --- | --- | --- |
| 已排序数组，多次查值 | 二分 | 每次 O(log n) |
| 无序数组，只查一次 | 线性扫描 | 排序的 O(n log n) 不划算 |
| 无单调判定 | 枚举、动态规划或哈希 | 二分前提不成立 |

## 常见误区

- **把「有序」当作二分的全部**：真正的条件是单调判定，旋转数组、峰值数组都能二分。
- **区间语义与更新不配套**：闭区间写 `lo = mid` 会死循环，半开区间写 `hi = mid - 1` 会漏解。
- **max 型不取上取整**：`mid = (lo + hi) / 2` 会原地打转，要写 `(lo + hi + 1) / 2`。
- **`lo + hi` 溢出**：用 `lo + (hi - lo) / 2`，或者用 `long long` 算中点。
- **返回 n 还去解引用**：lower_bound 找不到时返回 `n`，必须判 `pos < n`。
- **`check` 有副作用**：改输入数组或全局变量，后面的判定就不可信。
- **浮点 eps 太小**：低于 `1e-15` 会在浮点分辨率附近空转。

## 小结

- 二分的核心是单调判定，不是「数组必须有序」；旋转数组和峰值数组也能用。
- 三种区间写法各有语义，更新语句必须与循环条件配套，否则死循环或漏解。
- lower_bound 找第一个大于等于 x 的位置，upper_bound 找第一个大于 x 的位置，相减得到频次。
- 二分答案把最优化转成判定：min 型用 `lo = mid + 1 / hi = mid`，max 型用上取整 mid。
- 浮点二分用固定迭代次数或 eps 停止，eps 不能小于浮点精度，且要先确认函数单调。
- 排序成本要算进去：只查一次不必排序，动态结构不要用静态数组硬撑。
- C 里用 `lo + (hi - lo) / 2` 防溢出，`size_t` 的 `n - 1` 在 n 为 0 时会下溢。
