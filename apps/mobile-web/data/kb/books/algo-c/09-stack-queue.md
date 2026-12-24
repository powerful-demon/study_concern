## 数组栈：top 与容量

栈后进先出（LIFO），队列先进先出（FIFO）。C 里用数组手写栈最直接：`int top` 指向栈顶下标，初始化为 -1；判空看 `top < 0`，判满看 `top == STACK_CAP - 1`。下标允许 -1 所以用 `int`，元素个数与数组长度用 `size_t`；容量 `STACK_CAP` 是编译期常量，固定数组在大输入下会溢出，接口返回 `false` 让调用方处理。

```c title="stack_array.c"
#include <stdbool.h>
#include <stddef.h>

#define STACK_CAP 1024

typedef struct {
    int data[STACK_CAP];
    int top;                         /* 栈顶下标，-1 表示空栈 */
} Stack;

void stack_init(Stack *s) { s->top = -1; }
bool stack_empty(const Stack *s) { return s->top < 0; }

bool stack_push(Stack *s, int x)
{
    if (s->top == STACK_CAP - 1) return false;  /* 满栈，不能越界 */
    s->data[++s->top] = x;
    return true;
}

bool stack_pop(Stack *s, int *out)
{
    if (s->top < 0) return false;               /* 空栈 */
    *out = s->data[s->top--];
    return true;
}

bool stack_top(const Stack *s, int *out)
{
    if (s->top < 0) return false;
    *out = s->data[s->top];
    return true;
}
```

## 循环队列：front、rear 与 size

数组队列用两个下标配合 `size`：`front` 指向队头，`rear` 指向下一个空位，入队后 `rear = (rear + 1) % cap`，出队后 `front = (front + 1) % cap`。只用 `front == rear` 无法区分空和满，用 `size`（或留一个空槽）才可靠。

```c title="queue_ring.c"
#include <stdbool.h>
#include <stddef.h>

#define QUEUE_CAP 64

typedef struct {
    int data[QUEUE_CAP];
    size_t front, rear, size;        /* [front, rear)，用 size 区分空满 */
} Queue;

void queue_init(Queue *q)
{
    q->front = q->rear = q->size = 0;
}

bool queue_push(Queue *q, int x)
{
    if (q->size == QUEUE_CAP) return false;
    q->data[q->rear] = x;
    q->rear = (q->rear + 1) % QUEUE_CAP;
    q->size++;
    return true;
}

bool queue_pop(Queue *q, int *out)
{
    if (q->size == 0) return false;
    *out = q->data[q->front];
    q->front = (q->front + 1) % QUEUE_CAP;
    q->size--;
    return true;
}

bool queue_empty(const Queue *q) { return q->size == 0; }
```

数组实现用连续内存，缓存友好，但扩容要搬元素；链表实现每节点单独分配、改指针即可，代价是额外指针。栈的链表实现用链表头当栈顶，push / pop 都是 O(1)；队列必须同时维护头尾指针，否则入队走到末尾是 O(n)。

::: tip
栈用数组，队列用循环数组或双端链表，不要用「删头部后整体左移」的数组模拟队列，那是 O(n)；固定容量结构每次 push 都要判满。
:::

## 用两个栈实现队列

队列要头部出，栈只能看同一端。`in` 栈管入，`out` 栈管出；`out` 为空时把 `in` 逐个倒过去。每个元素最多进一次、倒一次、出一次，均摊 O(1)，空间 O(n)。只在 `out` 为空时倒，每次出队都倒会让元素反复搬运，均摊分析失效。

```c title="queue_two_stacks.c"
#include <stdbool.h>
#include <stddef.h>

#define TQ_CAP 64

typedef struct {
    int in[TQ_CAP], out[TQ_CAP];
    size_t ni, no;                   /* 两个栈的元素个数 */
} TwoStackQueue;

bool tsq_push(TwoStackQueue *q, int x)
{
    if (q->ni == TQ_CAP) return false;
    q->in[q->ni++] = x;
    return true;
}

static void pour(TwoStackQueue *q)
{
    if (q->no > 0) return;           /* out 不空就不倒 */
    while (q->ni > 0) q->out[q->no++] = q->in[--q->ni];
}

bool tsq_pop(TwoStackQueue *q, int *out)
{
    pour(q);
    if (q->no == 0) return false;
    *out = q->out[--q->no];
    return true;
}

bool tsq_empty(const TwoStackQueue *q)
{
    return q->ni == 0 && q->no == 0;
}
```

反过来用两个队列实现栈：主队列的队头始终是栈顶。新元素进辅助队列，再把主队列全部搬到辅助队列尾部并交换；push 是 O(n)，pop 和 top 是 O(1)。C 里用两个环形队列即可。

## 括号匹配与最小栈

括号匹配：左括号压栈，右括号看栈顶是否配对，是则弹出，否则失败；扫完栈必须为空。空串有效，栈空遇右括号失败。通配符 `*` 可当左括号、右括号或空串：用两个下标栈记左括号和星号，右括号先配左括号、没有再配星号；扫完后剩余左括号必须能在右边找到星号。O(n) 时间与空间。

```c title="brackets.c：括号匹配与通配符"
#include <stdbool.h>
#include <stddef.h>
#include <string.h>

bool is_valid(const char *s)
{
    char stack[1024];
    size_t top = 0;
    for (; *s; s++) {
        char c = *s;
        if (c == '(' || c == '[' || c == '{') {
            if (top == sizeof stack) return false;
            stack[top++] = c;
        } else {
            char want = 0;
            if (c == ')') want = '(';
            else if (c == ']') want = '[';
            else if (c == '}') want = '{';
            if (want == 0 || top == 0 || stack[top - 1] != want)
                return false;
            top--;
        }
    }
    return top == 0;
}

bool check_valid_string(const char *s)
{
    size_t n = strlen(s), nl = 0, ns = 0;
    size_t left[1024], star[1024];
    if (n > 1024) return false;      /* 示例容量，实际按 n 分配 */
    for (size_t i = 0; i < n; i++) {
        if (s[i] == '(') left[nl++] = i;
        else if (s[i] == '*') star[ns++] = i;
        else if (nl > 0) nl--;
        else if (ns > 0) ns--;
        else return false;
    }
    while (nl > 0 && ns > 0)
        if (left[--nl] > star[--ns]) return false;
    return nl == 0;
}
```

最小栈用辅助栈同步记录「到当前元素为止的最小值」：压栈时新值小于等于辅助栈顶就压入，弹栈时若弹出的值等于辅助栈顶就同步弹出。辅助栈用 `<=` 而不是 `<`：重复的最小值要各压一份，否则弹掉一个，最小值记录就没了。每个操作 O(1)，空间 O(n)。

```c title="min_stack.c"
#include <stdbool.h>
#include <stddef.h>

#define MIN_CAP 512

typedef struct {
    int data[MIN_CAP], mins[MIN_CAP];
    size_t top, nmin;                /* 数据栈与辅助栈的元素个数 */
} MinStack;

bool min_push(MinStack *s, int x)
{
    if (s->top == MIN_CAP) return false;
    s->data[s->top++] = x;
    if (s->nmin == 0 || x <= s->mins[s->nmin - 1])
        s->mins[s->nmin++] = x;      /* 相等也压入 */
    return true;
}

bool min_pop(MinStack *s, int *out)
{
    if (s->top == 0) return false;
    *out = s->data[--s->top];
    if (*out == s->mins[s->nmin - 1]) s->nmin--;
    return true;
}

bool min_get(const MinStack *s, int *out)
{
    if (s->nmin == 0) return false;
    *out = s->mins[s->nmin - 1];
    return true;
}
```

## 逆波兰表达式

操作数入栈，遇运算符连弹两个数，先弹出的是右操作数，结果压回。除法按题目约定向零截断，C 的整数 `/` 对负数就是向零截断；除零和 `INT_MIN / -1` 是未定义行为，要按题意避免。最后栈里剩一个元素。

```c title="eval_rpn.c"
#include <stddef.h>
#include <stdlib.h>
#include <string.h>

int eval_rpn(const char *const tokens[], size_t n)
{
    int stack[256];
    size_t top = 0;
    for (size_t i = 0; i < n; i++) {
        const char *t = tokens[i];
        if (strcmp(t, "+") == 0 || strcmp(t, "-") == 0 ||
            strcmp(t, "*") == 0 || strcmp(t, "/") == 0) {
            int b = stack[--top], a = stack[--top];
            if (t[0] == '+') stack[top++] = a + b;
            else if (t[0] == '-') stack[top++] = a - b;
            else if (t[0] == '*') stack[top++] = a * b;
            else stack[top++] = a / b;      /* C11 向零截断 */
        } else {
            stack[top++] = (int)strtol(t, NULL, 10);
        }
    }
    return stack[top - 1];
}
```

## 单调栈：下一个更大元素（每日温度）

适用前提：数组静态，问每个位置左或右第一个更大、更小的元素或距离。栈存下标，对应的值保持单调：新元素 `i` 到来时，把「第一个更大元素已出现」的栈顶弹出并当场写答案，再压入 `i`。每个下标进出一次，O(n) 时间、O(n) 空间。还留在栈里的位置没有更暖的日子，答案保持 0。`>` 是严格更高，改 `>=` 就是大于等于。

```c title="daily_temperatures.c"
#include <stddef.h>
#include <stdlib.h>

int *daily_temperatures(const int *t, size_t n)
{
    int *ans = calloc(n, sizeof *ans);
    size_t *st = malloc((n + 1) * sizeof *st);
    if (!ans || !st) { free(ans); free(st); return NULL; }
    size_t top = 0;
    for (size_t i = 0; i < n; i++) {
        while (top > 0 && t[i] > t[st[top - 1]]) {
            size_t j = st[--top];
            ans[j] = (int)(i - j);
        }
        st[top++] = i;
    }
    free(st);
    return ans;                      /* 调用方负责 free */
}
```

::: key
单调栈循环只做两件事：新元素把能确定答案的栈顶弹出并写答案，再把新下标压入。最后留在栈里的元素，答案就是默认值。
:::

## 单调栈进阶：柱状图最大矩形与接雨水

最大矩形：每根柱子为高，宽度由左右第一个更矮的柱子决定。单调递增栈存下标，当前柱更矮时弹栈顶 `j`，左边界是新栈顶下标加一（栈空则 0），右边界是 `i` 减一。末尾补 0 哨兵保证全部弹出。相等柱用 `>` 保留先来的并仍正确，改 `>=` 也行但语义变了。

```c title="largest_rectangle.c"
#include <stddef.h>
#include <stdlib.h>

long long largest_rectangle(const int *h, size_t n)
{
    size_t *st = malloc((n + 1) * sizeof *st);
    if (!st) return 0;
    size_t top = 0;
    long long best = 0;
    for (size_t i = 0; i <= n; i++) {
        int cur = i == n ? 0 : h[i];     /* 末尾补 0 哨兵 */
        while (top > 0 && h[st[top - 1]] > cur) {
            int height = h[st[--top]];
            size_t left = top > 0 ? st[top - 1] + 1 : 0;
            long long area = (long long)height * (long long)(i - left);
            if (area > best) best = area;
        }
        st[top++] = i;
    }
    free(st);
    return best;
}
```

接雨水：栈高度递减，遇到更高柱 `i` 先弹坑底 `bottom`，新栈顶 `left` 是左墙、`i` 是右墙。本层水量 = `(i - left - 1) * (min(左墙, 右墙) - 坑底)`。栈空就没左墙，break。每柱进出一次，O(n)。

```c title="trap_rain.c"
#include <stddef.h>
#include <stdlib.h>

long long trap(const int *h, size_t n)
{
    size_t *st = malloc((n + 1) * sizeof *st);
    if (!st) return -1;
    size_t top = 0;
    long long water = 0;
    for (size_t i = 0; i < n; i++) {
        while (top > 0 && h[i] > h[st[top - 1]]) {
            size_t bottom = st[--top];
            if (top == 0) break;
            size_t left = st[top - 1];
            long long width = (long long)(i - left - 1);
            int wall = h[left] < h[i] ? h[left] : h[i];
            water += width * (wall - h[bottom]);
        }
        st[top++] = i;
    }
    free(st);
    return water;
}
```

## 单调队列：滑动窗口最大值

滑动窗口内动态取最值。用数组 `deque` 存下标，求最大时让对应的值从队头到队尾递减：入队前从队尾弹掉所有不大于它的元素（又旧又小，不可能再当最大），队头过期就弹出。每个下标最多进出一次，O(n)。存下标不存值，才能判断过期；相等时用 `<=` 弹旧元素、队内下标最新，用 `<` 也对。要求 `1 <= k <= n`。

```c title="sliding_window_max.c"
#include <stddef.h>
#include <stdlib.h>

int *max_sliding_window(const int *a, size_t n, size_t k, size_t *out_n)
{
    if (k == 0 || k > n) { *out_n = 0; return NULL; }
    *out_n = n - k + 1;
    int *ans = malloc(*out_n * sizeof *ans);
    size_t *dq = malloc((n + 1) * sizeof *dq);
    if (!ans || !dq) { free(ans); free(dq); return NULL; }
    size_t head = 0, tail = 0, m = 0;    /* dq 存下标，[head, tail) */
    for (size_t i = 0; i < n; i++) {
        while (tail > head && a[dq[tail - 1]] <= a[i]) tail--;
        dq[tail++] = i;
        if (dq[head] + k <= i) head++;
        if (i + 1 >= k) ans[m++] = a[dq[head]];
    }
    free(dq);
    return ans;
}
```

受约束区间最值也用它。例：长度不超过 k 的非空连续子数组最大和。前缀和 `pre` 下，`[i, j]` 的和是 `pre[j] - pre[i]`；固定 j，在 `i ∈ [j-k, j-1]` 找最小前缀和。

```c title="max_sum_at_most_k.c"
#include <limits.h>
#include <stddef.h>
#include <stdlib.h>

long long max_sum_at_most_k(const int *a, size_t n, size_t k)
{
    if (k == 0) return LLONG_MIN;
    long long *pre = malloc((n + 1) * sizeof *pre);
    size_t *dq = malloc((n + 1) * sizeof *dq);
    if (!pre || !dq) { free(pre); free(dq); return LLONG_MIN; }
    pre[0] = 0;
    for (size_t i = 0; i < n; i++) pre[i + 1] = pre[i] + a[i];
    long long best = LLONG_MIN;
    size_t head = 0, tail = 0;
    dq[tail++] = 0;
    for (size_t j = 1; j <= n; j++) {
        while (head < tail && dq[head] + k < j) head++;
        long long cur = pre[j] - pre[dq[head]];
        if (cur > best) best = cur;
        while (head < tail && pre[dq[tail - 1]] >= pre[j]) tail--;
        dq[tail++] = j;
    }
    free(pre);
    free(dq);
    return best;
}
```

`best` 初始为 `LLONG_MIN` 表示不允许空数组；`k` 要为正，`k > n` 时窗口覆盖整个前缀。O(n) 时间，O(n) 空间。

## 优先队列接口预览

普通队列按入队先后出队，优先队列每次弹出优先级最高（最小或最大）的元素。标准实现是二叉堆：取最值 O(1)，插入删除 O(log n)，建堆 O(n)。C 没有标准堆，先约定接口，第 11 章手写实现。堆只保证堆顶最值，其余位置无序。

```c title="heap.h：优先队列接口预览"
#ifndef HEAP_H
#define HEAP_H
#include <stdbool.h>
#include <stddef.h>
typedef struct { int *data; size_t size, cap; } MinHeap;
void heap_init(MinHeap *h);
void heap_free(MinHeap *h);
bool heap_push(MinHeap *h, int x);
bool heap_pop(MinHeap *h, int *out);
#endif
```

## 结构对比与常见坑

| 结构 | 入 | 出 | 取最值 | 典型场景 |
| --- | --- | --- | --- | --- |
| 数组栈 | O(1) | O(1) | 栈顶 O(1) | 括号、单调栈 |
| 循环队列 | O(1) | O(1) | 队头 O(1) | BFS、层序遍历 |
| 单调栈 | 均摊 O(1) | 均摊 O(1) | 依赖比较 | 下一个更大元素 |
| 单调队列 | 均摊 O(1) | 均摊 O(1) | 队头 O(1) | 滑动窗口最值 |

- **空结构弹出**：空栈、空队列直接取顶或弹出会越界，先判空；辅助栈也要和数据栈一起判空。
- **固定数组容量**：栈最坏深度是 n，固定 `STACK_CAP` 会在长输入上溢出；要么按需 `realloc`，要么 push 返回 `false` 并检查。
- **相等元素的处理**：`>` 和 `>=` 决定严格还是非严格，也决定相等元素何时弹出；各题要按定义选定一种。
- **单调队列存下标**：存值无法判断过期，存下标才能在 `dq[head] + k <= i` 时出队。
- **int 与 size_t**：下标、长度用 `size_t`；`i - k` 可能下溢，写成 `dq[head] + k <= i` 更稳；比较时别把 int 和 size_t 混比。

::: danger
固定数组的栈和队列不会自动扩容：`push` 超出容量不检查就会写越界，破坏栈上的其他数据甚至返回地址。要么每次 `push` 判满并返回失败，要么用动态数组配合 `realloc`。
:::

## 小结

- 栈后进先出、队列先进先出；数组栈用 `size` 判空满，循环队列用 `front`、`rear` 配合 `size` 区分空满。
- 两个栈实现队列均摊 O(1)；两个队列实现栈 push O(n)、pop O(1)。
- 括号匹配、最小栈、逆波兰求值都靠栈；最小栈辅助栈用 `<=` 处理重复最小值。
- 单调栈弹出时结算，每个下标最多进出一次，总时间 O(n)。
- 最大矩形、接雨水都用弹出的左右边界算贡献，差别在面积还是水量。
- 单调队列存下标、维持单调，队头过期即弹出，用于窗口最值和受限区间最值。
- 优先队列用二叉堆实现，插入删除 O(log n)，第 11 章展开。
- 主要坑：空结构弹出、固定数组越界、相等元素处理、`i - k` 下溢与 `int` / `size_t` 混比。
