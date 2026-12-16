## 排序在解决什么问题

### 为什么排序这么重要

排序是很多算法的前置步骤：二分查找要有序，双指针去重要有序，区间调度按结束时间排序才能贪心，Kruskal 要先按边权排序。

### 比较排序的下界

只通过「比较两个元素」来排序的算法，最坏情况至少需要 `Ω(n log n)` 次比较。`n` 个元素有 `n!` 种排列，决策树高度至少 `log2(n!) ≈ n log n`。归并、快排、堆排已经到顶，想更快只能利用元素本身的性质，比如整数范围有限时用计数排序。

## 平方级排序

### 冒泡排序

相邻两个元素比较，逆序就交换。每一轮把当前最大值「冒」到末尾：

```c title="bubble_sort.c"
#include <stdbool.h>

void bubble_sort(int *a, int n)
{
    for (int i = 0; i < n - 1; i++) {
        bool swapped = false;
        for (int j = 0; j < n - 1 - i; j++) {
            if (a[j] > a[j + 1]) {
                int t = a[j];
                a[j] = a[j + 1];
                a[j + 1] = t;
                swapped = true;
            }
        }
        if (!swapped) {               /* 已经有序，提前结束 */
            break;
        }
    }
}
```

最好情况（已有序）`O(n)`，最坏和平均 `O(n²)`，空间 `O(1)`，稳定。`swapped` 标记是唯一值得保留的优化。

### 选择排序

每一轮从未排序区间里选出最小值，放到已排序区间的末尾：

```c title="selection_sort.c"
void selection_sort(int *a, int n)
{
    for (int i = 0; i < n - 1; i++) {
        int k = i;
        for (int j = i + 1; j < n; j++) {
            if (a[j] < a[k]) {
                k = j;
            }
        }
        int t = a[i];
        a[i] = a[k];
        a[k] = t;
    }
}
```

无论输入如何都是 `O(n²)` 次比较，交换次数最多 `n - 1` 次。不稳定：交换会把相同元素的相对顺序打乱。

### 插入排序

把当前元素插入到前面已排序部分的正确位置，像整理扑克牌：

```c title="insertion_sort.c"
void insertion_sort(int *a, int n)
{
    for (int i = 1; i < n; i++) {
        int cur = a[i];
        int j = i - 1;
        while (j >= 0 && a[j] > cur) {
            a[j + 1] = a[j];
            j--;
        }
        a[j + 1] = cur;
    }
}
```

最好 `O(n)`，最坏 `O(n²)`，稳定，常数小。小数组上插入排序往往比快排更快，标准库常在子数组长度小于阈值时切换成插入排序。

### 希尔排序

插入排序的改进版：先按较大间隔分组做插入排序，再逐步缩小间隔，最后做一次普通插入排序：

```c title="shell_sort.c"
void shell_sort(int *a, int n)
{
    for (int gap = n / 2; gap > 0; gap /= 2) {
        for (int i = gap; i < n; i++) {
            int cur = a[i];
            int j = i;
            while (j >= gap && a[j - gap] > cur) {
                a[j] = a[j - gap];
                j -= gap;
            }
            a[j] = cur;
        }
    }
}
```

间隔折半最坏 `O(n²)`，Knuth 序列 `1, 4, 13, 40, ...` 约 `O(n^1.5)`。希尔排序不稳定，实际性能介于插入排序和快速排序之间。

## 归并排序

### 分治与合并

归并排序把数组从中间切开，分别排序，再合并两个有序数组。C 实现要在递归外准备一块长度为 `n` 的临时数组：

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
        return 0;
    }
    sort_range(a, tmp, 0, n - 1);
    free(tmp);
    return 1;
}
```

时间稳定 `O(n log n)`，额外空间 `O(n)`。合并时用 `<=`，相等时左边先出，因此稳定。`tmp` 由 `merge_sort` 申请并在返回前 `free`；`malloc` 失败时返回 0，原数组保持不变。

### 稳定性与多关键字

归并排序稳定，这是它相对快排、堆排最大的优势。多关键字排序常利用这一点：先按次要关键字排序，再按主要关键字稳定排序，最终就是「主要关键字优先、次要关键字其次」。也可以直接写一个多关键字比较器交给 `qsort`，见后文。

### 链表归并排序

链表不能随机访问，但归并排序只需顺序遍历。用快慢指针找中点，切断后递归排序，再合并两个有序链表：

```c title="list_merge_sort.c"
#include <stddef.h>

typedef struct ListNode {
    int val;
    struct ListNode *next;
} ListNode;

ListNode *merge_list(ListNode *a, ListNode *b)
{
    ListNode dummy = {0, NULL};
    ListNode *tail = &dummy;
    while (a && b) {
        if (a->val <= b->val) {
            tail->next = a;
            a = a->next;
        } else {
            tail->next = b;
            b = b->next;
        }
        tail = tail->next;
    }
    tail->next = a ? a : b;
    return dummy.next;
}

ListNode *sort_list(ListNode *head)
{
    if (!head || !head->next) {
        return head;
    }
    ListNode *slow = head, *fast = head->next;
    while (fast && fast->next) {
        slow = slow->next;
        fast = fast->next->next;
    }
    ListNode *mid = slow->next;
    slow->next = NULL;
    return merge_list(sort_list(head), sort_list(mid));
}
```

递归深度 `O(log n)`，不需要额外数组。节点由调用者持有，排序只改链接关系，不分配也不释放节点。

## 快速排序

### 分区、随机基准与三路分区

快排选一个基准，把数组分成「小于基准」「等于基准」「大于基准」三部分，再递归处理两边。Lomuto 分区实现简单，但相等元素多时会退化；三路分区把等于基准的元素聚在中间，遇到大量重复值也快。随机选基准能避免有序输入导致分区极不均衡：

```c title="quick_sort.c"
#include <stdio.h>
#include <stdlib.h>

static void swap(int *a, int *b)
{
    int t = *a;
    *a = *b;
    *b = t;
}

static void sort_range(int *a, int lo, int hi)
{
    while (lo < hi) {
        int r = lo + rand() % (hi - lo + 1);
        swap(&a[r], &a[hi]);
        int pivot = a[hi];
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
        if (lt - lo < hi - gt) {      /* 先递归较短的一侧 */
            sort_range(a, lo, lt - 1);
            lo = gt + 1;
        } else {
            sort_range(a, gt + 1, hi);
            hi = lt - 1;
        }
    }
}

void quick_sort(int *a, int n)
{
    if (n > 1) {
        sort_range(a, 0, n - 1);
    }
}

int main(void)
{
    int a[] = {4, 2, 4, 1, 7, 2, 9};
    int n = (int)(sizeof a / sizeof a[0]);
    quick_sort(a, n);
    for (int i = 0; i < n; i++) printf("%d ", a[i]);
    putchar('\n');
    return 0;
}
```

### 最坏情况

每次基准都是最大或最小值时，分区后一边为空，递归深度 `n`，复杂度退化为 `O(n²)`。三数取中、小区间改插入排序也是常见优化。只递归较短的一侧，可把递归栈深度压到 `O(log n)`。

::: warn
快排的最坏复杂度是 `O(n²)`，不要在任何场合都声称快排是 `O(n log n)`。对实时系统或对抗性输入，优先用归并或堆排。
:::

## 堆排序

### 建堆与下沉

把数组看成一棵完全二叉树，从最后一个非叶子节点开始下沉，线性时间建堆：

```c title="heap_sort.c"
static void sift_down(int *a, int i, int size)
{
    while (1) {
        int largest = i;
        int left = 2 * i + 1;
        int right = 2 * i + 2;
        if (left < size && a[left] > a[largest]) {
            largest = left;
        }
        if (right < size && a[right] > a[largest]) {
            largest = right;
        }
        if (largest == i) {
            return;
        }
        int t = a[i];
        a[i] = a[largest];
        a[largest] = t;
        i = largest;
    }
}

void heap_sort(int *a, int n)
{
    for (int i = n / 2 - 1; i >= 0; i--) {
        sift_down(a, i, n);
    }
    for (int end = n - 1; end > 0; end--) {
        int t = a[0];
        a[0] = a[end];
        a[end] = t;
        sift_down(a, 0, end);
    }
}
```

建堆 `O(n)`，每次取堆顶后下沉 `O(log n)`，共 `n` 次，总 `O(n log n)`，原地 `O(1)` 额外空间，不稳定。最坏也 `O(n log n)` 且空间小，适合内存受限的场景；缺点是常数大、缓存不友好。

## 非比较排序

### 计数排序

元素是范围不大的非负整数时，统计每个值出现次数，再按值顺序输出：

```c title="counting_sort.c"
#include <stddef.h>
#include <stdlib.h>

/* a 的元素都在 [0, max_val]；成功返回 1，分配失败返回 0。 */
int counting_sort(const int *a, int n, int max_val, int *out)
{
    int *count = calloc((size_t)max_val + 1, sizeof *count);
    if (!count) {
        return 0;
    }
    for (int i = 0; i < n; i++) {
        count[a[i]]++;
    }
    int k = 0;
    for (int v = 0; v <= max_val; v++) {
        for (int c = 0; c < count[v]; c++) {
            out[k++] = v;
        }
    }
    free(count);
    return 1;
}
```

时间 `O(n + k)`，空间 `O(k)`。`k` 远大于 `n` 时浪费空间。`calloc` 的计数数组用 `size_t` 算大小，`max_val + 1` 先转 `size_t` 防溢出。

### 桶排序

把元素按区间分到若干个桶里，桶内再排序，最后按桶顺序拼接。适合数据均匀分布、浮点数排序。复杂度取决于桶内排序，平均 `O(n)`。

### 基数排序

从最低位到最高位，依次对每一位做稳定排序，通常用计数排序完成每一位：

```c title="radix_sort.c"
#include <stdlib.h>

/* 非负整数基数排序：a 原地排序，成功返回 1。 */
int radix_sort(int *a, int n)
{
    if (n <= 1) {
        return 1;
    }
    int *tmp = malloc((size_t)n * sizeof *tmp);
    if (!tmp) {
        return 0;
    }
    int max = a[0];
    for (int i = 1; i < n; i++) {
        if (a[i] > max) {
            max = a[i];
        }
    }
    for (int exp = 1; max / exp > 0; exp *= 10) {
        int bucket[10] = {0};
        for (int i = 0; i < n; i++) {
            bucket[(a[i] / exp) % 10]++;
        }
        for (int d = 1; d < 10; d++) {
            bucket[d] += bucket[d - 1];
        }
        for (int i = n - 1; i >= 0; i--) {
            int d = (a[i] / exp) % 10;
            tmp[--bucket[d]] = a[i];  /* 从后往前走，保证稳定 */
        }
        for (int i = 0; i < n; i++) {
            a[i] = tmp[i];
        }
        if (exp > max / 10) {
            break;                    /* 防 exp *= 10 溢出 */
        }
    }
    free(tmp);
    return 1;
}
```

时间 `O(d·(n + 10))`，`d` 是最大位数，稳定。只适合非负整数；有负数要先整体平移或分正负两趟。

## 稳定性与比较次数

### 稳定性对照表

| 算法 | 平均时间 | 最坏时间 | 额外空间 | 稳定 |
| --- | --- | --- | --- | --- |
| 冒泡 | `O(n²)` | `O(n²)` | `O(1)` | 是 |
| 选择 | `O(n²)` | `O(n²)` | `O(1)` | 否 |
| 插入 | `O(n²)` | `O(n²)` | `O(1)` | 是 |
| 希尔 | `O(n^1.3~2)` | `O(n²)` | `O(1)` | 否 |
| 归并 | `O(n log n)` | `O(n log n)` | `O(n)` | 是 |
| 快速 | `O(n log n)` | `O(n²)` | `O(log n)` 栈 | 否 |
| 堆 | `O(n log n)` | `O(n log n)` | `O(1)` | 否 |
| 计数 | `O(n + k)` | `O(n + k)` | `O(k)` | 是 |
| 基数 | `O(d(n + 10))` | 同左 | `O(n + 10)` | 是 |

比较次数：冒泡最坏 `n(n-1)/2`；选择固定 `n(n-1)/2`；插入最好 `n-1`、最坏 `n(n-1)/2`；归并每层约 `n` 次、总 `O(n log n)`；堆排建堆 `O(n)`、排序 `O(n log n)`。

### 什么时候需要稳定

- 多关键字排序：先排次要关键字，再稳定排主要关键字。
- 保持原始顺序有意义：按时间排序的日志、按插入顺序展示的记录。
- 分页与去重：顺序变化会影响用户看到的结果。

## 用 qsort 排序

`<stdlib.h>` 的 `qsort` 是标准库的通用排序：`void qsort(void *base, size_t n, size_t size, int (*cmp)(const void *, const void *));`。它不保证稳定，也不规定最坏复杂度。

### 升序与降序

```c title="qsort_basic.c"
#include <stdlib.h>

int cmp_asc(const void *p, const void *q)
{
    int x = *(const int *)p;
    int y = *(const int *)q;
    return (x > y) - (x < y);
}

int cmp_desc(const void *p, const void *q)
{
    int x = *(const int *)p;
    int y = *(const int *)q;
    return (x < y) - (x > y);
}
```

### 结构体与多关键字

```c title="qsort_struct.c"
#include <string.h>

typedef struct {
    char name[20];
    int score;
    int age;
} Student;

/* 先按成绩降序，再按年龄升序，最后按姓名升序。 */
int cmp_student(const void *p, const void *q)
{
    const Student *a = p;
    const Student *b = q;
    if (a->score != b->score) {
        return (b->score > a->score) - (b->score < a->score);
    }
    if (a->age != b->age) {
        return (a->age > b->age) - (a->age < b->age);
    }
    return strcmp(a->name, b->name);
}
```

::: danger
`qsort` 的比较器必须返回 `int`：负数表示 a 在前，0 相等，正数表示 a 在后。不要写 `return x - y;`——`x = 2e9`、`y = -2e9` 时减法会溢出，这是未定义行为；用 `(x > y) - (x < y)` 这类关系运算。也不要用 `return a > b;` 的布尔写法，还要满足严格弱序。
:::

## 工程中怎么选

### 语言内置排序与 C 的选择

Python 的 `sorted` 用 Timsort（归并 + 插入，最好 `O(n)`、最坏 `O(n log n)`，稳定）；C++ 的 `std::sort` 是内省排序（最坏 `O(n log n)`，不稳定），`std::stable_sort` 稳定。C 只有 `qsort`，通用但比较有函数指针开销。业务数据优先 `qsort`；要稳定用归并，要最坏保证用堆排。

### 外部排序

数据大到内存放不下时，先分块读入、块内排序写回临时文件，再做多路归并。归并时用最小堆维护每个文件当前的元素，每次取最小的写出：

```text title="external_sort.txt"
读入数据，切成能放进内存的块
for 每个块:
    在内存中排序，写回临时文件
用最小堆维护每个临时文件的当前元素
while 还有文件没读完:
    弹出最小元素，写入输出文件
    从该文件补入下一个元素
```

数据库排序、MapReduce 的 shuffle 都是这个套路。C 实现时注意文件缓冲区大小、临时文件的所有权与清理、同时打开的 `FILE *` 数量上限。

::: key
没有特殊要求时先想标准库：`qsort` 够用就不要再手写。要稳定的 `O(n log n)` 选归并（准备 `O(n)` 临时数组），要对最坏情况有保证选堆排，数据放不下就用外部排序。
:::

## 常见误区

- **以为快排总是 O(n log n)**：最坏是 `O(n²)`，随机化和三路分区只降低概率。
- **忽略稳定性的代价**：稳定排序通常需要额外空间（归并的 `O(n)`），原地排序很难同时稳定。
- **业务代码自己写排序**：标准库经过大量优化，除非有特殊需求，否则直接用 `qsort`。
- **比较器不满足严格弱序**：`>=`、`return a - b` 都可能出问题，溢出时更是未定义行为。
- **对大量重复元素用二路快排**：退化成 `O(n²)`，应该用三路分区。
- **参数里的数组求长度**：`void sort(int a[])` 里 `sizeof a` 是指针大小，长度必须单独传。
- **无符号下标倒序**：`for (size_t i = n - 1; i >= 0; i--)` 永远下溢，改成有符号下标或 `for (size_t i = n; i-- > 0; )`。

## 小结

- 比较排序的下界是 `Ω(n log n)`，想更快只能利用元素性质做非比较排序。
- 冒泡、选择、插入都是 `O(n²)`；插入排序在小数组上常数小，常被用作优化。
- 归并排序稳定、最坏 `O(n log n)`，代价是 `O(n)` 额外空间，适合链表和多关键字排序。
- 快速排序平均最快，但最坏 `O(n²)`；随机基准、三路分区、小区间插排是标准优化。
- 堆排序最坏也能保证 `O(n log n)` 且原地，代价是常数大、不稳定。
- 计数、桶、基数排序在特定数据上能到线性，但受值域和数据类型限制。
- 稳定性在多关键字排序和保持原始顺序时有意义；`qsort` 不保证稳定。
- `qsort` 比较器返回 `int`、防溢出、满足严格弱序；工程优先标准库，数据过大用外部排序。
