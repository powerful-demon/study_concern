## 递归是什么

### 从阶乘开始

阶乘的数学定义天然是递归的：`n! = n × (n - 1)!`，边界是 `0! = 1`。翻译成 C 函数：

```c title="factorial.c"
#include <stdio.h>

long long factorial(int n)
{
    if (n <= 1) {
        return 1;
    }
    return (long long)n * factorial(n - 1);
}

int main(void)
{
    printf("%lld\n", factorial(5)); /* 120 */
    return 0;
}
```

`factorial(5)` 返回 120。函数执行到 `factorial(n - 1)` 时暂停，等子问题返回后，再乘上 `n` 继续。每层调用在栈上压一帧，边界返回后逐层弹出，像一叠盘子。`long long` 只够算到 20!，21! 起就会溢出——C 的有符号整数溢出是未定义行为。

### 递归三要素

写递归只需要回答三个问题：

1. **终止条件**：什么时候不用再往下调用，直接返回。
2. **本层做什么**：这一层负责计算什么、把什么传给下一层。
3. **返回值怎么用**：下一层的结果回来后，本层如何组合出答案。

以「计算数组和」为例：

```c title="sum_recursive.c"
#include <stdio.h>

long long total(const int *a, int n, int i)
{
    if (i == n) {                    /* 终止条件 */
        return 0;
    }
    return a[i] + total(a, n, i + 1); /* 本层 + 下一层 */
}

int main(void)
{
    int a[] = {1, 2, 3, 4};
    int n = (int)(sizeof a / sizeof a[0]);
    printf("%lld\n", total(a, n, 0));
    return 0;
}
```

三要素缺一个就会写错：缺终止条件会无限递归，缺本层逻辑结果不对，返回值没接住则白算。注意 `sizeof a / sizeof a[0]` 只在 `a` 还是数组的当前位置有效；一旦传进函数，`a` 退化成指针，`sizeof a` 只是指针的大小。

::: note
递归不是「函数自己调用自己」这么简单，而是一种把大问题拆成同构小问题的建模方式。拆得对，代码只有几行；拆得不对，递归会变得比循环更难懂。
:::

## 调用栈与栈溢出

### 栈帧与回溯

每次函数调用都会在调用栈上压入一个栈帧，保存参数、局部变量和返回地址。递的过程是压栈，归的过程是弹栈。把打印放在递归调用之后，就能看到「归」的顺序：

```c title="trace.c"
#include <stdio.h>

void walk(int n)
{
    if (n == 0) {
        printf("到达边界\n");
        return;
    }
    printf("进入 %d\n", n);
    walk(n - 1);
    printf("离开 %d\n", n);
}

int main(void)
{
    walk(3);
    return 0;
}
```

输出顺序是 `进入 3 → 进入 2 → 进入 1 → 到达边界 → 离开 1 → 离开 2 → 离开 3`。写在递归调用之后的语句按「归」的顺序执行，回溯算法正是利用这一点：进入时做选择，回来时撤销选择。

### 递归深度与栈溢出

C 的调用栈大小有限，而且没有 Python 那样的 `RecursionError` 保护：常见 Linux 进程栈默认 8 MB，Windows 可执行文件默认 1 MB。递归过深会把栈写穿，表现为段错误或栈溢出崩溃，这是未定义行为，不能用条件判断捕获。

处理办法有三种：

- 改写成迭代，用显式栈模拟。
- 调大栈：Linux 用 `ulimit -s`，Windows 链接器有 `/STACK` 选项，线程用 `pthread_attr_setstacksize`。调大前先估算每帧字节数与递归深度。
- 减少每帧的局部变量：递归函数里的大数组、大结构体会让栈瞬间耗尽，改用 `malloc` 并检查 `NULL`。

::: danger
不要用无限递归或超大深度去「测试栈有多大」。C 的栈溢出是未定义行为，可能崩溃，也可能悄悄覆盖相邻数据；发布版与调试版的栈帧大小不同，本地不崩不代表线上安全。深递归优先改迭代或显式栈。
:::

### 递归转迭代：显式栈

递归转迭代的通用做法，是用一个栈保存「还没处理完的状态」。以二叉树前序遍历为例，先压右孩子再压左孩子，弹出时才是「根 → 左 → 右」：

```c title="preorder_iter.c"
#include <stdio.h>

typedef struct Node {
    int value;
    struct Node *left;
    struct Node *right;
} Node;

void preorder(const Node *root)
{
    const Node *stack[64];
    int top = 0;
    if (root) {
        stack[top++] = root;
    }
    while (top > 0) {
        const Node *node = stack[--top];
        printf("%d ", node->value);
        if (node->right) stack[top++] = node->right;
        if (node->left) stack[top++] = node->left;
    }
}

int main(void)
{
    Node n4 = {4, NULL, NULL}, n5 = {5, NULL, NULL};
    Node n2 = {2, &n4, NULL}, n3 = {3, NULL, &n5};
    Node n1 = {1, &n2, &n3};
    preorder(&n1);                    /* 1 2 4 3 5 */
    putchar('\n');
    return 0;
}
```

固定数组 `stack[64]` 只适合深度有限的演示；工程里按节点数 `malloc` 并检查 `NULL`，用完 `free`。需要后序遍历或有状态的递归，可把帧定义成结构体，保存节点指针与阶段编号，循环按阶段推进。C 没有生成器，用回调函数加 `void *` 上下文也能逐项产出。

## 递归树与重叠子问题

### 递归树

把递归调用画成树，每个节点是一次调用，子节点是它发起的调用：

```text title="fib-tree.txt"
fib(5)
├── fib(4)
│   ├── fib(3)
│   │   ├── fib(2)
│   │   └── fib(1)
│   └── fib(2)
└── fib(3)
    ├── fib(2)
    └── fib(1)
```

`fib(3)` 被算了两次，`fib(2)` 被算了三次。节点数随 n 指数增长，这就是朴素递归是 `O(2^n)` 的原因。

### 记忆化

把算过的结果存进数组，下次直接取。`memo[]` 用 -1 表示「还没算」，进入函数前先把整个数组填成 -1：

```c title="fib_memo.c"
#include <stdio.h>

long long memo[100];

long long fib(int n)
{
    if (n < 2) {
        return n;
    }
    if (memo[n] != -1) {              /* 已经算过，直接取 */
        return memo[n];
    }
    memo[n] = fib(n - 1) + fib(n - 2);
    return memo[n];
}

int main(void)
{
    for (int i = 0; i < 100; i++) {
        memo[i] = -1;                 /* -1 表示未计算 */
    }
    printf("%lld\n", fib(50));        /* 12586269025 */
    return 0;
}
```

`memo` 放在文件作用域（静态存储区），默认初值是 0，所以必须显式填成 -1。另一种约定是把「未计算」记成 0，但只有合法答案永远不会是 0 时才能这么用。数组大小 100 只够到 `fib(99)` 以下。

::: tip
记忆化的键要能唯一确定一个子问题。只缓存 `n` 不够时，就缓存 `(i, j)` 或 `(i, mask)` 这样的组合状态，数组维度要和状态参数对齐。合法答案可能等于哨兵值时，另开一个 `seen[]` 标记数组。
:::

状态由行、列两个参数确定时，就要开二维的 `memo[r][c]`：

```c title="grid_paths.c"
#include <stdio.h>

long long memo[51][51];

long long paths(int r, int c)
{
    if (r == 0 || c == 0) {
        return 1;
    }
    if (memo[r][c] != -1) {
        return memo[r][c];
    }
    memo[r][c] = paths(r - 1, c) + paths(r, c - 1);
    return memo[r][c];
}

int main(void)
{
    for (int i = 0; i <= 50; i++) {
        for (int j = 0; j <= 50; j++) {
            memo[i][j] = -1;
        }
    }
    printf("%lld\n", paths(20, 20)); /* 137846528820 */
    return 0;
}
```

## 分治

### 分治三步

分治是递归的一种结构化用法：

1. **分解**：把问题拆成若干规模更小的同类子问题。
2. **解决**：递归求解子问题，规模足够小时直接返回。
3. **合并**：把子问题的解组合成原问题的解。

归并排序、快速排序、快速选择、二分查找、最近点对，都是分治。

### 归并排序

```c title="merge_sort.c"
#include <stdio.h>
#include <stdlib.h>

static void merge(int *a, int *tmp, int lo, int mid, int hi)
{
    int i = lo, j = mid + 1, k = lo;
    while (i <= mid && j <= hi) {
        if (a[i] <= a[j]) {           /* 取等号保证稳定 */
            tmp[k++] = a[i++];
        } else {
            tmp[k++] = a[j++];
        }
    }
    while (i <= mid) tmp[k++] = a[i++];
    while (j <= hi) tmp[k++] = a[j++];
    for (i = lo; i <= hi; i++) {
        a[i] = tmp[i];
    }
}

static void sort_range(int *a, int *tmp, int lo, int hi)
{
    if (lo >= hi) {
        return;
    }
    int mid = lo + (hi - lo) / 2;
    sort_range(a, tmp, lo, mid);
    sort_range(a, tmp, mid + 1, hi);
    merge(a, tmp, lo, mid, hi);
}

int merge_sort(int *a, int n)
{
    if (n <= 1) {
        return 1;
    }
    int *tmp = malloc((size_t)n * sizeof *tmp);
    if (!tmp) {
        return 0;                     /* 分配失败，原数组不动 */
    }
    sort_range(a, tmp, 0, n - 1);
    free(tmp);
    return 1;
}

int main(void)
{
    int a[] = {5, 2, 9, 1, 5, 6};
    int n = (int)(sizeof a / sizeof a[0]);
    merge_sort(a, n);
    for (int i = 0; i < n; i++) printf("%d ", a[i]);
    putchar('\n');
    return 0;
}
```

分解是「从中间切开」，合并是「两个有序数组合并」。每层合并的总代价是 `O(n)`，树高 `O(log n)`，总复杂度 `O(n log n)`，额外空间 `O(n)`。临时数组只在最外层 `malloc` 一次、逐层复用，比每层都分配更省；`malloc` 返回 `NULL` 时返回失败，原数组保持不变。

### 快速选择

```c title="quickselect.c"
#include <stdio.h>
#include <stdlib.h>

static void swap(int *a, int *b)
{
    int t = *a;
    *a = *b;
    *b = t;
}

/* 三路分区：把 [lo, hi] 分成 < pivot、== pivot、> pivot，
   返回等于 pivot 的区间 [*eq_lo, *eq_hi]。 */
static void partition3(int *a, int lo, int hi, int pivot,
                       int *eq_lo, int *eq_hi)
{
    int lt = lo, i = lo, gt = hi;
    while (i <= gt) {
        if (a[i] < pivot) {
            swap(&a[lt++], &a[i++]);
        } else if (a[i] > pivot) {
            swap(&a[i], &a[gt--]);
        } else {
            i++;
        }
    }
    *eq_lo = lt;
    *eq_hi = gt;
}

int quickselect(int *a, int lo, int hi, int k)
{
    while (lo <= hi) {
        int pivot = a[lo + rand() % (hi - lo + 1)];
        int eq_lo, eq_hi;
        partition3(a, lo, hi, pivot, &eq_lo, &eq_hi);
        if (k < eq_lo) {
            hi = eq_lo - 1;
        } else if (k > eq_hi) {
            lo = eq_hi + 1;
        } else {
            return a[k];
        }
    }
    return -1;
}

int main(void)
{
    int a[] = {7, 3, 9, 1, 5};
    printf("%d\n", quickselect(a, 0, 4, 2)); /* 5，第 3 小 */
    return 0;
}
```

在无序数组里找第 `k` 小的元素，不需要完整排序。借用快排的分区，每次只递归进入包含目标的那一半，平均复杂度 `O(n)`，最坏 `O(n²)`。随机选基准能显著降低最坏情况出现的概率。

### 二分查找也是分治

二分每次把搜索区间缩小一半，只在其中一半继续，没有「合并」步骤，是分治的退化形式，但同样依赖「子问题与原问题同构」这个性质：

```c title="binary_search.c"
#include <stdio.h>

int binary_search(const int *a, int n, int target)
{
    int lo = 0, hi = n - 1;
    while (lo <= hi) {
        int mid = lo + (hi - lo) / 2; /* 防 lo + hi 溢出 */
        if (a[mid] == target) {
            return mid;
        }
        if (a[mid] < target) {
            lo = mid + 1;
        } else {
            hi = mid - 1;
        }
    }
    return -1;
}

int main(void)
{
    int a[] = {1, 3, 5, 7, 9};
    printf("%d %d\n", binary_search(a, 5, 7), binary_search(a, 5, 4));
    return 0;
}
```

## 递推与自底向上

### 从递归到递推

递归是自顶向下：从 `f(n)` 出发，一路问到 `f(0)`。递推是自底向上：从 `f(0)` 开始，一步步算到 `f(n)`：

```c title="fib_iter.c"
#include <stdio.h>

long long fib(int n)
{
    if (n < 2) {
        return n;
    }
    long long a = 0, b = 1;
    for (int i = 2; i <= n; i++) {
        long long t = a + b;
        a = b;
        b = t;
    }
    return b;
}

int main(void)
{
    printf("%lld\n", fib(50));        /* 12586269025 */
    return 0;
}
```

没有递归栈，空间 `O(1)`，也不会栈溢出。

### 斐波那契的四种写法

```c title="fib_four.c"
#include <stdio.h>

long long fib_rec(int n)
{
    if (n < 2) return n;
    return fib_rec(n - 1) + fib_rec(n - 2);
}

long long memo[100];
long long fib_memo(int n)
{
    if (n < 2) return n;
    if (memo[n] != -1) return memo[n];
    return memo[n] = fib_memo(n - 1) + fib_memo(n - 2);
}

long long fib_iter(int n)
{
    long long a = 0, b = 1;
    for (int i = 2; i <= n; i++) {
        long long t = a + b;
        a = b;
        b = t;
    }
    return n < 2 ? n : b;
}

typedef struct { long long m[2][2]; } Mat;

static Mat mul(Mat x, Mat y)
{
    Mat z = {{{0, 0}, {0, 0}}};
    for (int i = 0; i < 2; i++)
        for (int j = 0; j < 2; j++)
            for (int k = 0; k < 2; k++)
                z.m[i][j] += x.m[i][k] * y.m[k][j];
    return z;
}

long long fib_mat(int n)
{
    Mat r = {{{1, 0}, {0, 1}}}, b = {{{1, 1}, {1, 0}}};
    while (n > 0) {
        if (n & 1) r = mul(r, b);
        b = mul(b, b);
        n >>= 1;
    }
    return r.m[0][1];
}

int main(void)
{
    for (int i = 0; i < 100; i++) memo[i] = -1;
    int n = 30;
    printf("%lld %lld %lld %lld\n", fib_rec(n), fib_memo(n),
           fib_iter(n), fib_mat(n));
    return 0;
}
```

| 写法 | 时间 | 空间 | 特点 |
| --- | --- | --- | --- |
| 朴素递归 | `O(2^n)` | `O(n)` 栈 | 直观但重复计算 |
| 记忆化递归 | `O(n)` | `O(n)` | 自顶向下，状态直观 |
| 递推 | `O(n)` | `O(1)` | 自底向上，无栈溢出 |
| 矩阵快速幂 | `O(log n)` | `O(1)` | 数学优化，适合超大 n |

### 遍历顺序

递推必须保证「用到的状态已经算过」。一维 DP 通常从小到大；二维 DP 可能按行、按列或按对角线；01 背包要倒序枚举容量，完全背包要正序。顺序错了，结果就错了。

::: warn
递归改递推时先确认依赖方向：`dp[i]` 依赖 `dp[i - 1]` 就正序，依赖 `dp[i + 1]` 就倒序；二维依赖左上角一般按行优先。拿不准时先在纸上画依赖箭头，再决定循环方向。
:::

## 主定理与复杂度

### 三种情况

对 `T(n) = a·T(n/b) + f(n)`，令 `c = log_b a`，比较 `f(n)` 与 `n^c` 的量级：

- `f(n) = O(n^(c-ε))`：`T(n) = Θ(n^c)`
- `f(n) = Θ(n^c)`：`T(n) = Θ(n^c log n)`
- `f(n) = Ω(n^(c+ε))` 且满足正则条件：`T(n) = Θ(f(n))`

### 常见分治复杂度

| 算法 | 递归式 | 复杂度 |
| --- | --- | --- |
| 二分查找 | `T(n) = T(n/2) + O(1)` | `O(log n)` |
| 归并排序 | `T(n) = 2T(n/2) + O(n)` | `O(n log n)` |
| 快速排序（平均） | `T(n) = 2T(n/2) + O(n)` | `O(n log n)` |
| 快速选择（平均） | `T(n) = T(n/2) + O(n)` | `O(n)` |
| 二叉树遍历 | `T(n) = 2T(n/2) + O(1)` | `O(n)` |
| Karatsuba 乘法 | `T(n) = 3T(n/2) + O(n)` | `O(n^1.585)` |

## 递归的工程细节

### 尾递归

尾递归指递归调用是函数的最后一个动作，理论上可以复用栈帧。C 标准不要求编译器做尾调用优化，`gcc -O2` 有时会做，换成 `-O0` 又变回普通递归。不要依赖尾递归省栈，需要确定不溢出时写成循环：

```c title="tail_fact.c"
#include <stdio.h>

long long fact_tail(int n, long long acc)
{
    if (n <= 1) {
        return acc;
    }
    return fact_tail(n - 1, acc * n);
}

int main(void)
{
    printf("%lld\n", fact_tail(20, 1)); /* 2432902008176640000 */
    return 0;
}
```

### 显式帧栈

复杂的递归转迭代要用帧结构体保存「节点 + 阶段」：阶段 0 刚进入、1 左子树已处理、2 右子树已处理。每次弹出帧按阶段压回后续帧，效果完全等价于递归的调用栈。这也是编译器生成栈帧的思路。

### 内存所有权

递归函数返回指针时，要说清楚指针指向传给它的数组、静态缓冲区，还是 `malloc` 出来的新内存。C 最常见的错误是返回局部数组的地址：函数返回后那片栈空间立即失效。递归里 `malloc` 的临时缓冲区，在失败分支和正常分支都要 `free`，否则越往深处越容易泄漏。

## 常见误区

- **忘了终止条件**：无限递归，最终栈溢出，C 没有异常可以兜底。
- **递归里修改共享状态**：多个分支互相污染，回溯时没恢复现场。
- **重复计算**：该记忆化没记忆化，指数级复杂度。
- **递归深度过大**：深链表、深 DFS、逐元素递归都会撞上栈限制。
- **数组退化与 `sizeof` 误用**：函数参数里的 `int a[]` 是指针，`sizeof a / sizeof a[0]` 不再等于元素个数。
- **整数溢出**：阶乘、斐波那契、累加都要估算上界，`long long` 也有边界。
- **返回局部变量的地址**：调用方拿到的是悬垂指针。

## 小结

- 递归三要素：终止条件、本层逻辑、返回值组合，缺一不可。
- 递是压栈、归是弹栈；写在递归调用之后的代码按「归」的顺序执行。
- C 没有递归深度保护，栈溢出是未定义行为；深递归要改迭代或显式栈。
- 递归树能看出重复计算，记忆化把指数级降到状态数量级，`memo` 用 -1 或 0 初始化、状态键覆盖全部参数。
- 分治三步是分解、解决、合并；归并排序 `O(n log n)` 且稳定，快速选择平均 `O(n)`。
- 递推是自底向上的递归，循环方向由依赖关系决定；斐波那契有四种写法。
- 主定理比较 `f(n)` 与 `n^(log_b a)`，可估算常见分治的复杂度。
- 尾递归在 C 不保证优化；递归转迭代用显式栈保存未完成的状态与阶段。
