## 单链表的节点与哑节点

单链表节点只有值和后继指针，`NULL` 表示空指针。C 里节点用 `malloc` 分配、用 `free` 释放；建节点和销毁整条链写成辅助函数，后文都复用同一套定义。

```c title="list_node.c"
#include <stddef.h>
#include <stdlib.h>

typedef struct Node {
    int val;
    struct Node *next;
} Node;

Node *new_node(int val)
{
    Node *n = malloc(sizeof *n);
    if (!n) return NULL;
    n->val = val;
    n->next = NULL;
    return n;
}

void free_list(Node *head)
{
    while (head) {
        Node *next = head->next;
        free(head);
        head = next;
    }
}
```

**哑节点**是放在真实头节点前的占位节点，值没有意义，`next` 指向真实头。有了它，头节点和其他节点一样有前驱：删除、插入、合并、反转不用特判头节点，函数统一返回 `dummy.next`。

| 操作 | 不用哑节点 | 用哑节点 |
| --- | --- | --- |
| 删除头节点 | 单独更新 head | 交给前驱统一处理 |
| 合并、反转的入口 | 额外记录新头 | 直接返回 `dummy.next` |
| 空链表 | 先判空 | 自然得到 `NULL` |

::: key
哑节点让「头节点可能被删或被换」的问题消失，代价只是一个临时节点。写完链表函数先检查：返回的是不是 `dummy.next`。
:::

## 反转链表：迭代与递归

迭代反转用 `prev` 和 `cur`：每轮先保存 `nxt = cur->next`，再改 `cur->next = prev`，最后两个指针一起前进。时间 O(n)、空间 O(1)。递归反转假设后缀已反转，返回新头 `rest`；让 `head->next->next = head`，再把 `head->next` 置空。时间 O(n)，递归栈空间 O(n)。

```c title="reverse_list.c"
#include <stddef.h>

typedef struct Node {
    int val;
    struct Node *next;
} Node;

Node *reverse_list(Node *head)
{
    Node *prev = NULL;
    while (head) {
        Node *next = head->next;
        head->next = prev;
        prev = head;
        head = next;
    }
    return prev;
}

Node *reverse_rec(Node *head)
{
    if (!head || !head->next) return head;
    Node *rest = reverse_rec(head->next);
    head->next->next = head;
    head->next = NULL;
    return rest;
}
```

::: warn
改指针前先保存 `next` 是链表题的铁律。忘记保存，后继节点就丢了；忘记把新尾节点的 `next` 置空，链表会成环并死循环。递归深度受线程栈限制，长链表优先用迭代版。
:::

## 区间反转与 K 个一组反转

区间反转用栈上的哑节点，`pre` 走到第 `left - 1` 个节点，`start = pre->next` 是区间原来的第一个节点；反转区间内 `right - left + 1` 个节点后，`pre->next` 接反转后的头，`start->next` 接后面的 `cur`。`left = 1`、`right = n`、`left == right` 都不用特判。

```c title="reverse_between.c"
#include <stddef.h>

typedef struct Node {
    int val;
    struct Node *next;
} Node;

Node *reverse_between(Node *head, int left, int right)
{
    Node dummy = {0, head};
    Node *pre = &dummy;
    for (int i = 0; i < left - 1; i++) pre = pre->next;
    Node *start = pre->next;
    Node *prev = NULL, *cur = start;
    for (int i = 0; i < right - left + 1; i++) {
        Node *next = cur->next;
        cur->next = prev;
        prev = cur;
        cur = next;
    }
    pre->next = prev;
    start->next = cur;
    return dummy.next;
}
```

K 个一组的关键是「先数够 k 个再动手」：从 `group_prev` 往后走 k 步，遇到 `NULL` 说明最后一组不足 k 个，直接返回；否则记下 `group_next`，反转这一组，把 `group_prev->next` 指向新组头，原来的组头变成组尾并作为下一组的 `group_prev`。每个节点只被反转一次，时间 O(n)、空间 O(1)；`k <= 1` 时无需改动。

```c title="reverse_k_group.c"
#include <stddef.h>

typedef struct Node {
    int val;
    struct Node *next;
} Node;

Node *reverse_k_group(Node *head, int k)
{
    if (k <= 1) return head;
    Node dummy = {0, head};
    Node *group_prev = &dummy;
    for (;;) {
        Node *kth = group_prev;
        for (int i = 0; i < k && kth; i++) kth = kth->next;
        if (!kth) return dummy.next;
        Node *group_next = kth->next;
        Node *prev = group_next, *cur = group_prev->next;
        while (cur != group_next) {
            Node *next = cur->next;
            cur->next = prev;
            prev = cur;
            cur = next;
        }
        Node *old_head = group_prev->next;
        group_prev->next = kth;
        group_prev = old_head;
    }
}
```

## 合并有序链表

两两合并用哑节点加 `tail`，比较两个头，较小者接到 `tail` 后面，最后 `tail->next = a ? a : b;` 把剩余段整体挂上。时间 O(m + n)、空间 O(1)；递归版本更短，但栈空间 O(m + n)。

```c title="merge_two_lists.c"
#include <stddef.h>

typedef struct Node {
    int val;
    struct Node *next;
} Node;

Node *merge_two(Node *a, Node *b)
{
    Node dummy = {0, NULL}, *tail = &dummy;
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
```

合并 K 个链表不要一条一条地接：逐个合并的代价是 O(N·k)。两两合并每轮让链表数量减半，每个节点参与约 log k 轮合并，总时间 O(N log k)。用数组保存当前所有链表，每轮两两合并后放回；最小堆同样 O(N log k)，留到第 11 章。

```c title="merge_k_lists.c"
#include <stddef.h>

typedef struct Node {
    int val;
    struct Node *next;
} Node;

static Node *merge_two(Node *a, Node *b)
{
    Node dummy = {0, NULL}, *tail = &dummy;
    while (a && b) {
        if (a->val <= b->val) { tail->next = a; a = a->next; }
        else { tail->next = b; b = b->next; }
        tail = tail->next;
    }
    tail->next = a ? a : b;
    return dummy.next;
}

Node *merge_k(Node **lists, size_t k)
{
    if (k == 0) return NULL;
    while (k > 1) {
        size_t n = 0;
        for (size_t i = 0; i < k; i += 2) {
            lists[n++] = i + 1 < k ? merge_two(lists[i], lists[i + 1])
                                   : lists[i];
        }
        k = n;
    }
    return lists[0];
}
```

| 方法 | 时间复杂度 | 额外空间 | 说明 |
| --- | --- | --- | --- |
| 逐个合并 | O(N·k) | O(1) | k 大时退化为平方级 |
| 两两 / 分治合并 | O(N log k) | O(k) | 本章采用 |
| 最小堆 | O(N log k) | O(k) | 第 11 章展开 |
| 收集后排序 | O(N log N) | O(N) | 没利用每条链表有序性 |

## 快慢指针：中点、判环与环入口

找中点：慢指针一步、快指针两步。`while (fast && fast->next)` 让偶数个节点时返回后一个中点；想返回前一个，把条件换成 `while (fast->next && fast->next->next)`。Floyd 判环：第一次相遇后把慢指针放回头节点，两个指针都每次走一步，再次相遇的位置就是入口。设头到入口为 a、入口到相遇点为 b、环长为 c，由 2(a + b) - (a + b) 是 c 的倍数得 a 与 c - b 同余。时间 O(n)、空间 O(1)，返回 `NULL` 表示无环。

```c title="middle_cycle.c"
#include <stddef.h>

typedef struct Node {
    int val;
    struct Node *next;
} Node;

Node *middle_node(Node *head)
{
    Node *slow = head, *fast = head;
    while (fast && fast->next) {
        slow = slow->next;
        fast = fast->next->next;
    }
    return slow;
}

Node *detect_cycle(Node *head)
{
    Node *slow = head, *fast = head;
    while (fast && fast->next) {
        slow = slow->next;
        fast = fast->next->next;
        if (slow == fast) {
            slow = head;
            while (slow != fast) {
                slow = slow->next;
                fast = fast->next;
            }
            return slow;
        }
    }
    return NULL;
}
```

## 删除节点与重排链表

删除倒数第 n 个用哑节点和两个指针：快指针先走 n 步，然后快慢一起走，快指针到末尾时慢指针正好停在待删节点的前一个。时间 O(n)、空间 O(1)；`n` 等于链表长度时删的是真头节点，哑节点免去特判。删除节点要 `free`，先保存后继。删除指定值时命中只改 `cur->next`、不前进，连续多个目标值一次处理完；删除升序重复元素时比较 `cur->val` 与 `cur->next->val`。

```c title="delete_nodes.c：倒数第 n 个与指定值"
#include <stddef.h>
#include <stdlib.h>

typedef struct Node {
    int val;
    struct Node *next;
} Node;

Node *remove_nth_from_end(Node *head, int n)
{
    Node dummy = {0, head};
    Node *fast = &dummy, *slow = &dummy;
    for (int i = 0; i < n; i++) fast = fast->next;
    while (fast->next) {
        fast = fast->next;
        slow = slow->next;
    }
    Node *del = slow->next;
    slow->next = del->next;
    free(del);
    return dummy.next;
}

Node *remove_elements(Node *head, int val)
{
    Node dummy = {0, head}, *cur = &dummy;
    while (cur->next) {
        if (cur->next->val == val) {
            Node *del = cur->next;
            cur->next = del->next;
            free(del);
        } else {
            cur = cur->next;
        }
    }
    return dummy.next;
}

Node *delete_duplicates(Node *head)
{
    Node *cur = head;
    while (cur && cur->next) {
        if (cur->val == cur->next->val) {
            Node *dup = cur->next;
            cur->next = dup->next;
            free(dup);
        } else {
            cur = cur->next;
        }
    }
    return head;
}
```

重排链表分三步：快慢指针找中点、反转后半段、断开后交替合并两半。时间 O(n)、空间 O(1)。`slow->next` 必须置空，否则两半仍连着，遍历会成环。

```c title="reorder_list.c"
#include <stddef.h>

typedef struct Node {
    int val;
    struct Node *next;
} Node;

static Node *reverse(Node *head)
{
    Node *prev = NULL;
    while (head) {
        Node *next = head->next;
        head->next = prev;
        prev = head;
        head = next;
    }
    return prev;
}

void reorder_list(Node *head)
{
    if (!head || !head->next) return;
    Node *slow = head, *fast = head;
    while (fast->next && fast->next->next) {
        slow = slow->next;
        fast = fast->next->next;
    }
    Node *second = reverse(slow->next);
    slow->next = NULL;
    Node *first = head;
    while (second) {
        Node *fn = first->next, *sn = second->next;
        first->next = second;
        second->next = fn;
        first = fn;
        second = sn;
    }
}
```

## 相交链表与回文链表

两个指针从各自头部出发，走完自己那条就换到对方头部；总步数都是 m + n，有交点必相遇，无交点同时变成 `NULL`。时间 O(m + n)、空间 O(1)。

回文链表：中点 + 反转后半段 + 逐对比较。偶数节点用后一个中点；奇数节点中间元素不参与比较。时间 O(n)、空间 O(1)；修改了后半段指针，需要时比较完再反转回来。

```c title="intersection_palindrome.c"
#include <stdbool.h>
#include <stddef.h>

typedef struct Node {
    int val;
    struct Node *next;
} Node;

static Node *reverse(Node *head)
{
    Node *prev = NULL;
    while (head) {
        Node *next = head->next;
        head->next = prev;
        prev = head;
        head = next;
    }
    return prev;
}

Node *get_intersection_node(Node *head_a, Node *head_b)
{
    Node *a = head_a, *b = head_b;
    while (a != b) {
        a = a ? a->next : head_b;
        b = b ? b->next : head_a;
    }
    return a;
}

bool is_palindrome(Node *head)
{
    if (!head || !head->next) return true;
    Node *slow = head, *fast = head;
    while (fast->next && fast->next->next) {
        slow = slow->next;
        fast = fast->next->next;
    }
    Node *p1 = head, *p2 = reverse(slow->next);
    while (p2) {
        if (p1->val != p2->val) return false;
        p1 = p1->next;
        p2 = p2->next;
    }
    return true;
}
```

## 双向链表、LRU 与缓存局部性

双向链表节点多一个 `prev`；已知节点删除、头部插入、尾部删除都是 O(1)。LRU 用哈希表存「键到节点」负责定位（接口见第 7 章），双向链表维护顺序：`head` 侧最新、`tail` 侧最旧，头尾哨兵之间，`remove` 删任意节点，`add_front` 头插，`pop_back` 淘汰尾部。`get` 命中时先 `remove` 再 `add_front`；`put` 更新已有键也要刷新顺序，超容量时 `pop_back` 并同步从哈希表删键。

```c title="lru_list.c"
#include <stddef.h>

typedef struct DNode {
    int key, val;
    struct DNode *prev, *next;
} DNode;

typedef struct {
    DNode head, tail;                /* 两个哨兵 */
    size_t size;
} LruList;

void lru_list_init(LruList *l)
{
    l->head.prev = NULL;
    l->head.next = &l->tail;
    l->tail.prev = &l->head;
    l->tail.next = NULL;
    l->size = 0;
}

void lru_remove(LruList *l, DNode *node)
{
    node->prev->next = node->next;
    node->next->prev = node->prev;
    l->size--;
}

void lru_add_front(LruList *l, DNode *node)
{
    node->prev = &l->head;
    node->next = l->head.next;
    l->head.next->prev = node;
    l->head.next = node;
    l->size++;
}

DNode *lru_pop_back(LruList *l)
{
    if (l->size == 0) return NULL;
    DNode *node = l->tail.prev;
    lru_remove(l, node);
    return node;
}
```

坑：初始化时两个哨兵要互相指向；`add_front` 先设新节点的 `prev`、`next`，再改邻居指针；节点从链表摘下后要 `free`，别让哈希表留悬垂指针。

数组连续，随机访问 O(1) 且 CPU 预取友好；链表节点分散，遍历是指针追逐，缓存未命中常让实际速度慢一个数量级。

| 操作 | 数组（动态数组） | 单链表 |
| --- | --- | --- |
| 按下标访问 | O(1) | O(n) |
| 头部插入、删除 | O(n) | O(1) |
| 已知前驱后插入 | O(n) | O(1) |
| 查找某个值 | O(n) | O(n) |
| 内存布局 | 连续，缓存友好 | 分散，指针开销 |

## C 语言实现坑清单

- **空链表与单节点**：反转返回 `NULL` 或原节点；回文返回 `true`；快慢指针的循环条件不能丢掉 `fast->next` 的判空。
- **头节点被删或更换**：一律加哑节点，返回 `dummy.next`，不要返回 `&dummy`。
- **断链与成环**：改 `next` 前保存后继；区间反转把 `start->next` 接到后面；新尾节点的 `next` 要置 `NULL`；忘记前置空会让两半互指成环，遍历死循环。
- **删除与释放**：删除节点前先存后继，再 `free`；被摘下的节点必须释放，销毁整条链用 `free_list`；不要释放仍在链表里的节点。
- **递归深度**：递归反转、递归合并的栈空间是 O(n)，长链表会爆栈，迭代版更稳。
- **共享与修改**：合并、重排、删除会改动原链表；要保留就先复制节点，复制时逐个 `malloc`，失败要回滚已分配的节点。
- **`int` 与 `size_t`**：节点数、链表数量用 `size_t`；第 n 个、区间端点这类位置参数用 `int`；循环条件里不要让 `int` 与 `size_t` 直接比较。

::: danger
链表里最容易犯的内存错误是指向已释放节点的悬垂指针：节点从链表摘除后 `free` 了，哈希表或别的指针还指着它；合并、重排又直接复用原节点。共享同一条链时必须说清谁拥有、谁负责释放。
:::

## 小结

- 单链表节点只有值和后继指针，哑节点让头尾操作统一，返回 `dummy.next`。
- 反转链表迭代 O(1) 空间、递归 O(n) 栈空间；改指针前必须先保存后继。
- 区间反转和 K 组反转都靠哑节点、区间前驱和区间后面的 `cur` 接回。
- 两两合并 K 个有序链表是 O(N log k)，逐个合并在 k 大时退化成 O(N·k)。
- Floyd 判环后把慢指针放回头部再同步走一步，第二次相遇就是环入口。
- 删除倒数第 n 个、删除重复、移除指定值都依赖哑节点和「删完不前进」，删下的节点要 `free`。
- 双向链表配哈希表实现 LRU；数组缓存友好，链表节点分散，工程里不要只看 Big-O。
