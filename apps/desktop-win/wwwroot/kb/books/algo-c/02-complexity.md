## 为什么需要复杂度

### 一台机器上的两次运行

同一份数据，两种写法，耗时可能差几百倍。比如判断数组里有没有重复元素：

```c title="has_dup_slow.c"
#include <stdbool.h>

bool has_dup_slow(const int *a, int n) {
    for (int i = 0; i < n; i++) {
        for (int j = i + 1; j < n; j++) {
            if (a[i] == a[j]) {
                return true;
            }
        }
    }
    return false;
}
```

第一段在 10 万个元素时最坏比较约 50 亿次。换成先排序再相邻比较：

```c title="has_dup_sort.c"
#include <stdbool.h>
#include <stdlib.h>

int cmp_int(const void *pa, const void *pb) {
    const int *a = pa;
    const int *b = pb;
    return (*a > *b) - (*a < *b);
}

bool has_dup_sort(int *a, int n) {
    if (n < 2) {
        return false;
    }
    qsort(a, (size_t)n, sizeof(int), cmp_int);
    for (int i = 1; i < n; i++) {
        if (a[i] == a[i - 1]) {
            return true;
        }
    }
    return false;
}
```

排序写法是 `O(n log n)`，代价是修改了输入数组、额外空间来自 `qsort` 的递归栈。复杂度就是描述这种增长：它不管常数，只看输入变大时工作量怎么涨。

### 增长趋势比绝对耗时可靠

同一段代码在不同的机器、不同的编译器、不同的优化选项下，绝对耗时能差十倍以上，但「输入翻倍，工作量翻几倍」这件事基本稳定。所以分析算法时，只关心最高阶项，忽略常数系数和低阶项。

`3n² + 5n + 100` 记为 `O(n²)`，因为 n 很大时 `n²` 占绝对主导。这个简化不是偷懒，而是为了抓住主要矛盾：当 n 从 1000 涨到 10000，`n²` 部分涨了 100 倍，常数再小也救不回来。

## 大 O、Ω 与 Θ

### 三种记号

- `O(f(n))`：上界，表示「最坏不超过这个量级」。平时说得最多的是它。
- `Ω(f(n))`：下界，表示「至少需要这么多」。
- `Θ(f(n))`：紧确界，上下界同阶，表示「就是这一档」。

工程和面试里说「复杂度是 O(n log n)」，通常指的是最坏情况的上界；如果算法有最好、最坏、平均三种情况，要分开说。快速排序最坏 `O(n²)`、平均 `O(n log n)`，就是一个典型例子。

### 常见量级与增长曲线

按增长速度从慢到快排列：

| 量级 | 名称 | n = 10 | n = 100 | n = 1000 | 典型来源 |
| --- | --- | --- | --- | --- | --- |
| `O(1)` | 常数 | 1 | 1 | 1 | 数组下标、哈希查找 |
| `O(log n)` | 对数 | 3 | 7 | 10 | 二分、平衡树 |
| `O(n)` | 线性 | 10 | 100 | 1000 | 一次遍历 |
| `O(n log n)` | 线性对数 | 33 | 664 | 9966 | 排序、分治 |
| `O(n²)` | 平方 | 100 | 10^4 | 10^6 | 双重循环 |
| `O(n³)` | 立方 | 1000 | 10^6 | 10^9 | 三重循环、Floyd |
| `O(2^n)` | 指数 | 1024 | 1.3×10^30 | 不可行 | 子集枚举 |
| `O(n!)` | 阶乘 | 3.6×10^6 | 不可行 | 不可行 | 全排列 |

### 忽略常数与低阶项

下面三种写法都是 `O(n)`，但实际耗时可能差几倍：

```c title="same_order.c"
int sum_a(const int *a, int n) {
    int total = 0;
    for (int i = 0; i < n; i++) {
        total += a[i];
    }
    return total;
}

int sum_b(const int *a, int n) {
    int total = 0;
    for (int i = 0; i < n; i++) {
        total += a[i] * 2 - a[i];
    }
    return total;
}
```

复杂度相同不代表速度相同，常数在 n 不大时同样重要。编译器优化、缓存命中、分支预测都会影响常数，不要用 `O` 的相同去推断实际耗时相同。

## 怎么数循环

### 单层循环

循环次数直接决定量级。下面两段都是 `O(n)`：

```c title="single_loop.c"
int count_even(const int *a, int n) {
    int count = 0;
    for (int i = 0; i < n; i++) {
        if (a[i] % 2 == 0) {
            count++;
        }
    }
    return count;
}

int count_step(const int *a, int n) {
    int count = 0;
    (void)a;   /* 这个演示只用下标，不读取元素 */
    for (int i = 0; i < n; i += 2) {
        count++;
    }
    return count;
}
```

第二段步长为 2，循环 `n/2` 次，仍然是 `O(n)`，常数减半。

### 嵌套循环

两层独立循环是 `O(n²)`；如果内层依赖外层，要具体算：

```c title="nested_loop.c"
long long pairs(const int *a, int n) {
    long long total = 0;
    for (int i = 0; i < n; i++) {
        for (int j = i + 1; j < n; j++) {
            total += (long long)a[i] * a[j];
        }
    }
    return total;
}
```

内层执行次数是 `(n-1) + (n-2) + ... + 1 = n(n-1)/2`，仍是 `O(n²)`。结果用 `long long`，因为 10 万个元素的乘积和会超过 `int` 范围。

```c title="dependent_loop.c"
long long halves(int n) {
    long long total = 0;
    for (int i = 0; i < n; i++) {
        int j = 1;
        while (j < n) {
            total++;
            j *= 2;
        }
    }
    return total;
}
```

外层 n 次，内层从 1 倍增到 n 共 `log₂n` 次，总共 `O(n log n)`。看到「每次翻倍」或「每次减半」，就要想到对数。

### 循环边界不是 n 的情况

```c title="sqrt_loop.c"
int count_primes(int n) {
    int count = 0;
    for (int x = 2; x < n; x++) {
        int is_prime = 1;
        for (int d = 2; d * d <= x; d++) {
            if (x % d == 0) {
                is_prime = 0;
                break;
            }
        }
        if (is_prime) {
            count++;
        }
    }
    return count;
}
```

内层只试到 `√x`，单次判断是 `O(√x)`，总体约 `O(n√n)`。边界里的 `d * d <= x` 直接影响复杂度，读代码时要特别留意；`d * d` 不要写成 `d <= sqrt(x)`，浮点误差可能让循环多跑或少跑一次。

## 递归的复杂度

### 递归树

递归的复杂度等于「递归树上所有节点的总工作量」。以归并排序为例，每一层合并的总代价是 `O(n)`，树高 `O(log n)`，所以总复杂度 `O(n log n)`：

```c title="merge_sort.c"
#include <stdlib.h>
#include <string.h>

static void merge(int *a, int lo, int mid, int hi, int *tmp) {
    int i = lo;
    int j = mid + 1;
    int k = lo;
    while (i <= mid && j <= hi) {
        if (a[i] <= a[j]) {
            tmp[k++] = a[i++];
        } else {
            tmp[k++] = a[j++];
        }
    }
    while (i <= mid) {
        tmp[k++] = a[i++];
    }
    while (j <= hi) {
        tmp[k++] = a[j++];
    }
    for (int t = lo; t <= hi; t++) {
        a[t] = tmp[t];
    }
}

void merge_sort(int *a, int lo, int hi, int *tmp) {
    if (lo >= hi) {
        return;
    }
    int mid = lo + (hi - lo) / 2;
    merge_sort(a, lo, mid, tmp);
    merge_sort(a, mid + 1, hi, tmp);
    merge(a, lo, mid, hi, tmp);
}
```

调用方准备一个和原数组等长的 `tmp`，`merge_sort(a, 0, n - 1, tmp)`。临时数组要 `malloc`，用完 `free`。

### 主定理

对形如 `T(n) = a·T(n/b) + f(n)` 的递归，比较 `f(n)` 和 `n^(log_b a)`：

- `f(n)` 更小：`T(n) = Θ(n^(log_b a))`
- 两者同阶：`T(n) = Θ(n^(log_b a) · log n)`
- `f(n)` 更大且满足正则条件：`T(n) = Θ(f(n))`

归并排序是 `T(n) = 2T(n/2) + O(n)`，`log₂2 = 1`，与 `f(n)=O(n)` 同阶，得 `O(n log n)`。

### 记忆化之后

同一个递归，加缓存前后的复杂度可能差一个量级：

```c title="fib_naive.c"
long long fib(int n) {
    if (n < 2) {
        return n;
    }
    return fib(n - 1) + fib(n - 2);
}
```

未记忆化时递归树有 `2^n` 个节点，`O(2^n)`。加缓存后每个状态只算一次：

```c title="fib_memo.c"
#include <stdlib.h>
#include <string.h>

long long fib(int n, long long *memo) {
    if (n < 2) {
        return n;
    }
    if (memo[n] != -1) {
        return memo[n];
    }
    memo[n] = fib(n - 1, memo) + fib(n - 2, memo);
    return memo[n];
}

long long fib_start(int n) {
    long long *memo = malloc((size_t)(n + 1) * sizeof(long long));
    long long ans;
    if (memo == NULL) {
        return -1;
    }
    memset(memo, -1, (size_t)(n + 1) * sizeof(long long));
    ans = fib(n, memo);
    free(memo);
    return ans;
}
```

需要 `#include <stdlib.h>`。复杂度变成 `O(n)`，代价是 `O(n)` 的空间。记忆化的本质是用空间换掉重复计算。

## 均摊分析

### 动态数组扩容

C 没有 `list.append`，动态数组要自己维护 `len` 与 `cap`。容量不够时按倍数增长，并把旧元素复制过去：

```c title="realloc_growth.c"
#include <stdlib.h>
#include <string.h>

typedef struct {
    int *data;
    int len;
    int cap;
} Vec;

int vec_push(Vec *v, int x) {
    if (v->len == v->cap) {
        int new_cap = v->cap == 0 ? 4 : v->cap * 2;
        int *p = realloc(v->data, (size_t)new_cap * sizeof(int));
        if (p == NULL) {
            return 0;
        }
        v->data = p;
        v->cap = new_cap;
    }
    v->data[v->len++] = x;
    return 1;
}
```

单次扩容要把旧元素全部搬走，是 `O(n)`，但扩容不是每次都发生：n 次追加的总搬运量小于 `2n`，均摊到每次追加是 `O(1)`。说复杂度时要区分「单次最坏」和「均摊」。

### 单调栈的均摊

单调栈看起来有嵌套的 while，但每个元素最多进栈一次、出栈一次，总操作数是 `O(n)`：

```c title="mono_stack.c"
#include <stdlib.h>

int next_greater(const int *a, int n, int *res) {
    int *stk = malloc((size_t)n * sizeof(int));
    int top = 0;
    if (stk == NULL) {
        return 0;
    }
    for (int i = 0; i < n; i++) {
        res[i] = -1;
    }
    for (int i = 0; i < n; i++) {
        while (top > 0 && a[stk[top - 1]] < a[i]) {
            res[stk[--top]] = a[i];
        }
        stk[top++] = i;
    }
    free(stk);
    return 1;
}
```

判断这类代码不能只数循环层数，要看每个元素被处理的次数。

## 空间复杂度

### 额外空间与递归栈

空间复杂度只算「随输入规模增长的额外空间」，不计输入本身。递归的调用栈要单独算：深度为 n 的递归，哪怕函数体里没有数组，空间也是 `O(n)`。

```c title="space_examples.c"
#include <stdlib.h>

void reverse_in_place(int *a, int n) {
    int i = 0;
    int j = n - 1;
    while (i < j) {
        int t = a[i];
        a[i] = a[j];
        a[j] = t;
        i++;
        j--;
    }
}

int *reverse_copy(const int *a, int n) {
    int *out = malloc((size_t)n * sizeof(int));
    if (out == NULL) {
        return NULL;
    }
    for (int i = 0; i < n; i++) {
        out[i] = a[n - 1 - i];
    }
    return out;
}
```

### 常见空间量级

| 量级 | C 语言里的例子 |
| --- | --- |
| `O(1)` | 原地交换、几个计数器、指针 |
| `O(log n)` | 二分递归栈、平衡树高度 |
| `O(n)` | 哈希表、等长数组、深度为 n 的递归栈 |
| `O(n²)` | 二维 DP 表、邻接矩阵 |
| `O(2^n)` | 状压 DP 的状态数组 |

### C 语言的内存估算

- `int` 通常 4 字节，`long long` 通常 8 字节，`double` 8 字节，指针 8 字节（64 位）。
- 256 MB 大约能放 6400 万个 `int`，或者 3200 万个 `long long`。
- 二维数组 `int dp[1000][1000]` 约 4 MB；`dp[5000][5000]` 约 100 MB，放栈上会崩，必须用 `static` 或 `malloc`。
- 用 `malloc` 分配二维数组时，可以开连续的一维数组再手动算下标，避免指针数组的碎片和释放麻烦。

## 用数据范围反推算法

### 一秒能做什么

经验值：C 每秒约 `10^8` 次简单操作，Python 约 `10^7` 次。这个数字受实现方式影响很大，只用来做数量级判断。

### 常见 n 与可接受复杂度对照

| n 的范围 | 可接受复杂度 | 常见算法 |
| --- | --- | --- |
| `n ≤ 10` | `O(n!)`、`O(2^n)` | 全排列、暴力枚举 |
| `n ≤ 20` | `O(2^n)`、`O(n·2^n)` | 状压 DP、子集枚举 |
| `n ≤ 100` | `O(n³)` | Floyd、区间 DP |
| `n ≤ 1000` | `O(n²)` | 双重循环、LCS |
| `n ≤ 10^5` | `O(n log n)` | 排序、二分、堆 |
| `n ≤ 10^6` | `O(n)` | 一次遍历、前缀和 |
| `n > 10^7` | `O(log n)`、`O(1)` | 数学公式、哈希 |

这张表反过来用最有效：拿到题目先看数据范围，直接排除掉不可能过的复杂度，再在剩下的算法里选。

## 常数与剪枝的现实影响

### 常数从哪来

- 编译器与优化级别：`-O2` 与 `-O0` 差距巨大。
- 数据结构：哈希表的常数比数组大，但比链表小。
- 函数调用与递归：C 的函数调用开销比 Python 小，但递归仍然有压栈开销。
- 内存访问：缓存不友好的访问模式（链表、随机跳转）会显著变慢。

### 复杂度对但过不了

`O(n log n)` 的实现，在 `n = 10^6` 时可能只要 0.1 秒，但常数大的写法（比如每次比较都调用函数、重复 `strlen`）可能慢好几倍。工程里遇到这种情况，优先考虑：

1. 减少不必要的内存分配与拷贝。
2. 把热点函数内联或改成迭代。
3. 检查缓存友好性：按行遍历二维数组，不要按列跳着走。
4. 重新审视算法本身，看看能不能降一个量级。

::: warn
不要用「复杂度一样」安慰自己。常数、缓存、编译器优化都会影响实际耗时，能过和不能过之间往往就差这些细节。
:::

## 常见误区

- **只看循环层数**：两层循环不一定是 `O(n²)`，内层边界依赖外层时要具体算。
- **把均摊当最坏**：动态数组扩容均摊 `O(1)`，但单次可能 `O(n)`；实时系统里要按最坏算。
- **忽略递归栈空间**：深度递归的 `O(n)` 空间常被漏算，导致内存超限。
- **忘记 int 溢出**：`mid = (lo + hi) / 2` 在 `lo`、`hi` 接近 `INT_MAX` 时会溢出，应写 `lo + (hi - lo) / 2`。
- **栈上开大数组**：`int dp[5000][5000]` 直接栈溢出，要改用 `static` 或 `malloc`。

## 小结

- 复杂度描述增长趋势，只保留最高阶项，忽略常数与低阶项。
- `O` 是上界，`Ω` 是下界，`Θ` 是紧确界；有最好/最坏/平均之分时要分开说。
- 数循环看次数与边界；看到「翻倍」「减半」就想到对数。
- 递归复杂度看递归树的总工作量，主定理用来处理 `T(n)=aT(n/b)+f(n)`。
- 记忆化把指数级递归降到状态数级别，代价是额外空间；C 里用数组加初始化标记。
- 均摊分析看总代价平摊到每次操作，动态数组扩容是典型例子。
- 空间要算额外空间和递归栈；C 里大数组放 `static` 或堆上。
- 用数据范围反推可接受复杂度，是最实用的估算技巧；别忘了 `int` 溢出与内存上限。
