## 完全二叉树与堆序性质

完全二叉树除最后一层外每层都满，最后一层节点靠左。按层序存进数组时中间没有空位，下标从 0 开始：父 `(i-1)/2`、左 `2i+1`、右 `2i+2`；从 1 开始时是 `i/2`、`2i`、`2i+1`。堆序性质指小根堆每个节点都不大于两个孩子（大根堆相反）。堆顶是最值，但数组整体并不有序。

```c title="heap_index.c"
#define LEFT(i) (2 * (i) + 1)
#define RIGHT(i) (2 * (i) + 2)

int is_min_heap(const int *heap, int n) {
    for (int i = 0; i < n; i++) {
        int l = LEFT(i), r = RIGHT(i);
        if (l < n && heap[i] > heap[l]) return 0;
        if (r < n && heap[i] > heap[r]) return 0;
    }
    return 1;
}
```

::: key 堆序只约束父子
堆只保证父子之间的大小关系，并不保证整体有序。取最值用堆顶，完整排序要反复弹出或直接排序。
:::

## 上浮与下沉

插入时把新元素放到数组末尾，与父节点比较，不满足堆序就交换并继续向上，叫上浮 sift-up，最多走 log n 层。弹出堆顶时把最后一个元素搬到堆顶、删掉末尾，再与较小的孩子交换并继续向下，叫下沉 sift-down。取堆顶 O(1)，插入和弹出都是 O(log n)。C 里把数组和长度分别传参，下沉的每一步都要先确认孩子下标小于长度。

```c title="heap_sift.c"
void sift_up(int *a, int i) {
    while (i > 0) {
        int p = (i - 1) / 2;
        if (a[p] <= a[i]) break;
        int t = a[p];
        a[p] = a[i];
        a[i] = t;
        i = p;
    }
}

void sift_down(int *a, int i, int n) {
    for (;;) {
        int small = i, l = 2 * i + 1, r = l + 1;
        if (l < n && a[l] < a[small]) small = l;
        if (r < n && a[r] < a[small]) small = r;
        if (small == i) return;
        int t = a[i];
        a[i] = a[small];
        a[small] = t;
        i = small;
    }
}
```

## 手写最小堆的接口

C 没有 `heapq` 和标准优先队列。堆封装成结构体：`int *data`、`size`、`cap`；扩容用 `realloc` 先接临时指针，失败返回 `false`；取顶前检查 `size == 0`，用输出参数带回堆顶。初始化写 `MinHeap h = {0};`，用完 `heap_free`。最大堆可把比较方向反过来，也可把数取负存进最小堆。

```c title="heap_ops.c"
#include <stdbool.h>
#include <stdlib.h>

typedef struct {
    int *data;
    int size, cap;
} MinHeap;

void heap_free(MinHeap *h) {
    free(h->data);
    h->data = NULL;
    h->size = h->cap = 0;
}

bool heap_push(MinHeap *h, int x) {
    if (h->size == h->cap) {
        int cap = h->cap ? h->cap * 2 : 8;
        int *p = realloc(h->data, (size_t)cap * sizeof *p);
        if (!p) return false;
        h->data = p;
        h->cap = cap;
    }
    int i = h->size++;
    while (i > 0) {
        int p = (i - 1) / 2;
        if (h->data[p] <= x) break;
        h->data[i] = h->data[p];
        i = p;
    }
    h->data[i] = x;
    return true;
}

bool heap_pop(MinHeap *h, int *out) {
    if (h->size == 0) return false;
    *out = h->data[0];
    int x = h->data[--h->size];
    int i = 0;
    while (2 * i + 1 < h->size) {
        int c = 2 * i + 1;
        if (c + 1 < h->size && h->data[c + 1] < h->data[c]) c++;
        if (h->data[c] >= x) break;
        h->data[i] = h->data[c];
        i = c;
    }
    if (h->size > 0) h->data[i] = x;
    return true;
}
```

C 没有元组比较，把优先级和序号放进结构体，自己写 `before` 比较函数；优先级相同用自增序号 tie-break，保证先进先出。下面用最小堆实现任务队列，数字越小越优先。

```c title="heap_task.c"
typedef struct {
    int priority;
    long seq;
    const char *name;
} Task;

typedef struct {
    Task heap[32];
    int size;
} TaskPQ;

static int before(Task a, Task b) {
    if (a.priority != b.priority)
        return a.priority < b.priority;
    return a.seq < b.seq;
}

void pq_push(TaskPQ *pq, Task t) {
    int i = pq->size++;
    while (i > 0) {
        int p = (i - 1) / 2;
        if (!before(t, pq->heap[p])) break;
        pq->heap[i] = pq->heap[p];
        i = p;
    }
    pq->heap[i] = t;
}

Task pq_pop(TaskPQ *pq) {
    Task top = pq->heap[0];
    Task last = pq->heap[--pq->size];
    int i = 0;
    while (2 * i + 1 < pq->size) {
        int c = 2 * i + 1;
        if (c + 1 < pq->size && before(pq->heap[c + 1], pq->heap[c]))
            c++;
        if (!before(pq->heap[c], last)) break;
        pq->heap[i] = pq->heap[c];
        i = c;
    }
    if (pq->size > 0) pq->heap[i] = last;
    return top;
}
```

## 线性建堆为什么是 O(n)

线性建堆把数组看作完全二叉树，从最后一个非叶节点往前做 sift-down。总代价是 O(n)：一半节点是叶子不做事；四分之一最多下沉一层；八分之一最多两层；`n/2*0 + n/4*1 + n/8*2 + ...` 收敛到 2n。

```c title="heap_build.c"
static void sift_down(int *a, int i, int n) {
    for (;;) {
        int small = i, l = 2 * i + 1, r = l + 1;
        if (l < n && a[l] < a[small]) small = l;
        if (r < n && a[r] < a[small]) small = r;
        if (small == i) return;
        int t = a[i];
        a[i] = a[small];
        a[small] = t;
        i = small;
    }
}

void build_heap(int *a, int n) {
    for (int i = n / 2 - 1; i >= 0; i--)
        sift_down(a, i, n);
}
```

逐个 `heap_push` 是 O(n log n)；原数组 `build_heap` 才是 O(n)。两者都是合法堆，常数不同。

## 堆排序

堆排序：先线性建大根堆；重复 n-1 次，把堆顶（最大值）与当前末尾交换，堆大小减一，再对新堆顶 sift-down。它原地、O(1) 额外空间、O(n log n)（建堆 O(n) 加 n 次 O(log n)），不稳定：交换会打乱相等元素顺序。

```c title="heap_sort.c"
static void sift_down_max(int *a, int i, int n) {
    for (;;) {
        int big = i, l = 2 * i + 1, r = l + 1;
        if (l < n && a[l] > a[big]) big = l;
        if (r < n && a[r] > a[big]) big = r;
        if (big == i) return;
        int t = a[i];
        a[i] = a[big];
        a[big] = t;
        i = big;
    }
}

void heap_sort(int *a, int n) {
    for (int i = n / 2 - 1; i >= 0; i--)
        sift_down_max(a, i, n);
    for (int end = n - 1; end > 0; end--) {
        int t = a[0];
        a[0] = a[end];
        a[end] = t;
        sift_down_max(a, 0, end);
    }
}
```

## TopK：最小堆与快速选择

求前 k 大用大小 k 的小根堆：堆没满直接入，满了与堆顶比较，大于堆顶才替换。时间 O(n log k)、空间 O(k)，适合数据流。排序后取前 k 是 O(n log n)、额外空间 O(n)；快速选择随机选枢轴划分，只进入答案一侧，平均 O(n)、最坏 O(n²)、空间 O(1)，但会改数组、不能用于流。

```c title="topk_heap.c"
#include <stdlib.h>

static void sift_down(int *a, int i, int n) {
    for (;;) {
        int small = i, l = 2 * i + 1, r = l + 1;
        if (l < n && a[l] < a[small]) small = l;
        if (r < n && a[r] < a[small]) small = r;
        if (small == i) return;
        int t = a[i];
        a[i] = a[small];
        a[small] = t;
        i = small;
    }
}

int top_k_largest(const int *nums, int n, int k, int *out) {
    if (k <= 0 || k > n) return 0;
    int *h = malloc((size_t)k * sizeof *h);
    if (!h) return 0;
    for (int i = 0; i < k; i++) h[i] = nums[i];
    for (int i = k / 2 - 1; i >= 0; i--)
        sift_down(h, i, k);
    for (int i = k; i < n; i++) {
        if (nums[i] > h[0]) {
            h[0] = nums[i];
            sift_down(h, 0, k);
        }
    }
    for (int i = 0; i < k; i++) out[i] = h[i];
    free(h);
    return k;
}
```

`out` 中是前 k 大元素，未排序；要降序可再调用 `qsort`。

```c title="quickselect.c"
#include <stdlib.h>

static void swap(int *a, int *b) {
    int t = *a;
    *a = *b;
    *b = t;
}

int quickselect(int *a, int n, int k) {
    if (k < 1 || k > n) return -1;
    int target = k - 1, left = 0, right = n - 1;
    while (left <= right) {
        int p = left + rand() % (right - left + 1);
        swap(&a[p], &a[right]);
        int pivot = a[right], store = left;
        for (int i = left; i < right; i++) {
            if (a[i] < pivot) {
                swap(&a[i], &a[store]);
                store++;
            }
        }
        swap(&a[store], &a[right]);
        if (store == target) return a[store];
        if (store < target) left = store + 1;
        else right = store - 1;
    }
    return -1;
}
```

::: tip 堆和快速选择怎么选
数据一个个来、随时要回答就用堆；数组都在手里、只求最终答案，快速选择更快。要稳定或担心最坏情况，回到排序。
:::

## 多路归并

合并 K 个有序序列用堆做多路归并：堆里放每路当前元素，弹出全局最小后压入该路下一项。时间 O(N log K)（N 为总元素数）、空间 O(K)。堆元素用结构体 `{val, list}`；链表版把 `lists[i]` 当当前节点，弹出后沿 `next` 前进，不新建节点。

```c title="merge_k.c"
#include <stdlib.h>

typedef struct ListNode {
    int val;
    struct ListNode *next;
} ListNode;

typedef struct {
    int val;
    int list;
} Item;

static int less(Item a, Item b) {
    return a.val < b.val;
}

static void push(Item *h, int *n, Item it) {
    int i = (*n)++;
    while (i > 0) {
        int p = (i - 1) / 2;
        if (!less(it, h[p])) break;
        h[i] = h[p];
        i = p;
    }
    h[i] = it;
}

static Item pop(Item *h, int *n) {
    Item top = h[0];
    Item last = h[--(*n)];
    int i = 0;
    while (2 * i + 1 < *n) {
        int c = 2 * i + 1;
        if (c + 1 < *n && less(h[c + 1], h[c])) c++;
        if (!less(h[c], last)) break;
        h[i] = h[c];
        i = c;
    }
    if (*n > 0) h[i] = last;
    return top;
}

int merge_k_arrays(const int **arrs, const int *lens, int k, int *out) {
    Item *h = malloc((size_t)k * sizeof *h);
    int *pos = calloc((size_t)k, sizeof *pos);
    if (!h || !pos) {
        free(h);
        free(pos);
        return 0;
    }
    int hn = 0, w = 0;
    for (int i = 0; i < k; i++)
        if (lens[i] > 0) push(h, &hn, (Item){arrs[i][0], i});
    while (hn > 0) {
        Item it = pop(h, &hn);
        out[w++] = it.val;
        int next = ++pos[it.list];
        if (next < lens[it.list])
            push(h, &hn, (Item){arrs[it.list][next], it.list});
    }
    free(h);
    free(pos);
    return w;
}

ListNode *merge_k_lists(ListNode **lists, int k) {
    Item *h = malloc((size_t)k * sizeof *h);
    if (!h) return NULL;
    int hn = 0;
    for (int i = 0; i < k; i++)
        if (lists[i]) push(h, &hn, (Item){lists[i]->val, i});
    ListNode dummy = {0, NULL};
    ListNode *tail = &dummy;
    while (hn > 0) {
        Item it = pop(h, &hn);
        ListNode *node = lists[it.list];
        tail->next = node;
        tail = node;
        lists[it.list] = node->next;
        if (lists[it.list])
            push(h, &hn, (Item){lists[it.list]->val, it.list});
    }
    free(h);
    return dummy.next;
}
```

## 双堆：数据流的中位数

数据流中位数用两个堆：`low` 存负数当最大堆放较小一半，`high` 是最小堆放较大一半。保持 `low` 最大值不大于 `high` 最小值，且 `low.size` 等于 `high.size` 或多 1。新数先入 `low`，把 `low` 顶弹出压入 `high`，再按大小差搬回。插入 O(log n)，读中位数 O(1)。堆初始化全零，结束 `free` 数组。

```c title="median_finder.c"
#include <stdbool.h>
#include <stdlib.h>

typedef struct {
    int *a;
    int size, cap;
} Heap;

static bool push(Heap *h, int x) {
    if (h->size == h->cap) {
        int cap = h->cap ? h->cap * 2 : 8;
        int *p = realloc(h->a, (size_t)cap * sizeof *p);
        if (!p) return false;
        h->a = p;
        h->cap = cap;
    }
    int i = h->size++;
    while (i > 0) {
        int p = (i - 1) / 2;
        if (h->a[p] <= x) break;
        h->a[i] = h->a[p];
        i = p;
    }
    h->a[i] = x;
    return true;
}

static bool pop(Heap *h, int *out) {
    if (h->size == 0) return false;
    *out = h->a[0];
    int x = h->a[--h->size];
    int i = 0;
    while (2 * i + 1 < h->size) {
        int c = 2 * i + 1;
        if (c + 1 < h->size && h->a[c + 1] < h->a[c]) c++;
        if (h->a[c] >= x) break;
        h->a[i] = h->a[c];
        i = c;
    }
    if (h->size > 0) h->a[i] = x;
    return true;
}

typedef struct {
    Heap low;      /* 存负数的最大堆 */
    Heap high;     /* 最小堆 */
} MedianFinder;

void mf_add(MedianFinder *mf, int x) {
    if (mf->low.size == 0 || x <= -mf->low.a[0])
        push(&mf->low, -x);
    else
        push(&mf->high, x);
    if (mf->low.size > mf->high.size + 1) {
        int v;
        pop(&mf->low, &v);
        push(&mf->high, -v);
    } else if (mf->high.size > mf->low.size) {
        int v;
        pop(&mf->high, &v);
        push(&mf->low, -v);
    }
}

double mf_median(const MedianFinder *mf) {
    if (mf->low.size > mf->high.size) return -mf->low.a[0];
    return (-(double)mf->low.a[0] + mf->high.a[0]) / 2.0;
}
```

## 优先队列在哪里出现

优先队列是许多算法的公共零件：Dijkstra 每次取距离最小的未确定节点（第 13 章）；任务调度按优先级取任务（第 16 章）；Huffman 编码每次合并频次最小的两个节点（第 16 章）。共同点是「动态集合里反复取最值」。

## 常见坑

- **数组越界**：`sift_down` 里先判 `l < n` 再访问 `a[l]`，右孩子用 `r < n` 单独判。
- **堆空时取顶**：`heap_pop` 开头检查 `size == 0` 并返回 `false`。
- **下标公式混用**：0 开始的父 `(i-1)/2`、左 `2i+1`、右 `2i+2`；1 开始是 `i/2`、`2i`、`2i+1`，不能混。
- **建堆写成逐个 push**：逐个插入 O(n log n)，原数组建堆 O(n)。
- **结构体比较**：C 没有元组，要自己写 `before`；优先级相同加自增序号 tie-break。
- **惰性删除**：堆不能改内部元素的键。Dijkstra 直接压入新值，弹出时用 `if (d > dist[u]) continue;` 跳过过期项。
- **最大堆取负**：用最小堆存负数时，比较和输出都要还原符号；`INT_MIN` 取负会溢出，改用 `long long`。

## 小结

- 完全二叉树用数组存，父 `(i-1)/2`，左 `2i+1`，右 `2i+2`；堆序只约束父子，堆顶是最值。
- sift-up 用于插入，sift-down 用于弹出；手写最小堆要管理 `data` 的分配、扩容与释放，并检查容量与空堆。
- 线性建堆从最后一个非叶节点倒着 sift-down，总代价 O(n)。
- 堆排序原地、不稳定、O(n log n)；TopK 用大小 k 的最小堆，或平均 O(n) 的快速选择。
- 多路归并用 `{值, 路号}` 的堆，O(N log K)；数据流中位数用一大一小两个堆。
- 优先队列是 Dijkstra、任务调度、Huffman 的公共零件。
- 常见坑：孩子下标越界、空堆取顶、下标公式混用、tie-break、惰性删除。
