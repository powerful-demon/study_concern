C 没有标准容器，也没有泛型。链表、哈希表、动态数组这些结构都要自己写——这既是工作量，也是理解数据结构的绝佳机会。这一章给出一套「可复用、接口统一、内存所有权清晰」的实现。

## 先定三条约定

在写任何容器之前，先把约定写下来，后面所有代码都遵守：

| 约定 | 含义 |
| --- | --- |
| 谁分配谁释放 | 容器创建 `create`，销毁 `destroy`，`destroy` 释放容器持有的一切 |
| 失败返回错误码 | 不用「返回 NULL 且设置 errno」这种混合风格，统一 `int` 或 `bool` |
| 所有权显式说明 | 结构体里 `char *name` 是「容器拥有的」还是「借用的」，写在注释里 |

```c title="common.h：统一错误与所有权"
#ifndef COMMON_H
#define COMMON_H

#include <stdbool.h>

typedef enum {
    OK = 0,
    ERR_ALLOC = 1,
    ERR_EMPTY = 2,
    ERR_FULL = 3,
    ERR_INVALID = 4,
} status;

/* 所有权策略：容器拷贝传入的字符串，并负责释放 */
bool status_ok(status s);

#endif
```

## 单向链表

```c title="list.h"
#ifndef LIST_H
#define LIST_H

#include <stddef.h>

typedef struct ListNode {
    int value;
    struct ListNode *next;
} ListNode;

typedef struct {
    ListNode *head;
    size_t size;
} List;

void list_init(List *l);
bool list_push_front(List *l, int value);
bool list_push_back(List *l, int value);
bool list_remove(List *l, int value);
const ListNode *list_find(const List *l, int value);
void list_clear(List *l);
size_t list_size(const List *l);

#endif
```

```c title="list.c"
#include "list.h"

#include <stdlib.h>

static ListNode *new_node(int value)
{
    ListNode *n = malloc(sizeof *n);
    if (!n) return NULL;
    n->value = value;
    n->next = NULL;
    return n;
}

void list_init(List *l)
{
    l->head = NULL;
    l->size = 0;
}

bool list_push_front(List *l, int value)
{
    ListNode *n = new_node(value);
    if (!n) return false;
    n->next = l->head;
    l->head = n;
    l->size++;
    return true;
}

void list_clear(List *l)
{
    ListNode *cur = l->head;
    while (cur) {
        ListNode *next = cur->next;
        free(cur);
        cur = next;
    }
    l->head = NULL;
    l->size = 0;
}
```

要点：

- `sizeof *n` 比 `sizeof(ListNode)` 更抗改动；
- 释放时**先保存 next 再 free**，否则是悬垂指针；
- 头插是 O(1)，尾插要么维护 tail 指针，要么 O(n)。

## 动态数组（可增长）

```c title="vec.h"
#ifndef VEC_H
#define VEC_H

#include <stddef.h>

typedef struct {
    int *data;
    size_t len;
    size_t cap;
} IntVec;

void vec_init(IntVec *v);
void vec_free(IntVec *v);
bool vec_push(IntVec *v, int value);
int vec_get(const IntVec *v, size_t i, int *out);

#endif
```

```c title="vec.c"
#include "vec.h"

#include <stdlib.h>
#include <string.h>

void vec_init(IntVec *v)
{
    v->data = NULL;
    v->len = 0;
    v->cap = 0;
}

void vec_free(IntVec *v)
{
    free(v->data);
    v->data = NULL;
    v->len = v->cap = 0;
}

static bool vec_grow(IntVec *v)
{
    size_t cap = v->cap ? v->cap * 2 : 8;
    int *p = realloc(v->data, cap * sizeof *p);
    if (!p) return false;              /* realloc 失败时原指针仍有效 */
    v->data = p;
    v->cap = cap;
    return true;
}

bool vec_push(IntVec *v, int value)
{
    if (v->len == v->cap && !vec_grow(v)) return false;
    v->data[v->len++] = value;
    return true;
}
```

**`realloc` 的三种坑**：

```c title="错误的 realloc 写法"
v->data = realloc(v->data, n);   /* 失败时 v->data 变成 NULL，原内存泄漏 */
```

```c title="正确写法"
int *tmp = realloc(v->data, n);
if (!tmp) { /* 处理失败，v->data 仍然有效 */ return false; }
v->data = tmp;
```

## 栈与队列

栈用数组最简单；队列用**环形缓冲区**避免搬移：

```c title="ring.h：环形队列"
#ifndef RING_H
#define RING_H

#include <stddef.h>

typedef struct {
    int *buf;
    size_t cap;
    size_t head;
    size_t tail;
    size_t count;
} Ring;

void ring_init(Ring *r, size_t cap);
void ring_free(Ring *r);
bool ring_push(Ring *r, int value);
bool ring_pop(Ring *r, int *out);
bool ring_empty(const Ring *r);

#endif
```

```c title="ring.c（核心）"
#include "ring.h"

#include <stdlib.h>

void ring_init(Ring *r, size_t cap)
{
    r->buf = malloc(cap * sizeof *r->buf);
    r->cap = r->buf ? cap : 0;
    r->head = r->tail = r->count = 0;
}

bool ring_push(Ring *r, int value)
{
    if (r->count == r->cap) return false;   /* 满 */
    r->buf[r->tail] = value;
    r->tail = (r->tail + 1) % r->cap;
    r->count++;
    return true;
}

bool ring_pop(Ring *r, int *out)
{
    if (r->count == 0) return false;
    *out = r->buf[r->head];
    r->head = (r->head + 1) % r->cap;
    r->count--;
    return true;
}
```

环形队列的关键：**用 `count` 而不是 `head == tail` 判断满/空**，否则无法区分。

## 哈希表（链地址法）

```c title="ht.h"
#ifndef HT_H
#define HT_H

#include <stddef.h>
#include <stdint.h>

typedef struct HtEntry {
    char *key;              /* 表持有的副本 */
    int value;
    struct HtEntry *next;
} HtEntry;

typedef struct {
    HtEntry **buckets;
    size_t n_buckets;
    size_t size;
} HashTable;

void ht_init(HashTable *ht);
void ht_free(HashTable *ht);
bool ht_put(HashTable *ht, const char *key, int value);
bool ht_get(const HashTable *ht, const char *key, int *out);
bool ht_remove(HashTable *ht, const char *key);

#endif
```

```c title="ht.c（哈希与查找）"
#include "ht.h"

#include <stdlib.h>
#include <string.h>

static uint64_t fnv1a(const char *s)
{
    uint64_t h = 1469598103934665603ULL;
    for (; *s; ++s) {
        h ^= (unsigned char)*s;
        h *= 1099511628211ULL;
    }
    return h;
}

bool ht_put(HashTable *ht, const char *key, int value)
{
    size_t idx = (size_t)(fnv1a(key) % ht->n_buckets);
    for (HtEntry *e = ht->buckets[idx]; e; e = e->next) {
        if (strcmp(e->key, key) == 0) {
            e->value = value;          /* 已存在：更新 */
            return true;
        }
    }
    HtEntry *e = malloc(sizeof *e);
    if (!e) return false;
    e->key = strdup(key);              /* C23 起 strdup 进入标准 */
    if (!e->key) { free(e); return false; }
    e->value = value;
    e->next = ht->buckets[idx];
    ht->buckets[idx] = e;
    ht->size++;
    return true;
}
```

| 设计点 | 选择 | 说明 |
| --- | --- | --- |
| 哈希函数 | FNV-1a | 简单、分布尚可，适合字符串键 |
| 冲突处理 | 链地址法 | 实现简单，删除方便 |
| 扩容 | 负载因子 > 0.75 时翻倍 | 不做扩容会退化成链表 |
| key 所有权 | 拷贝一份 | 避免调用者传临时字符串 |

## 二叉搜索树

```c title="bst.c（插入与中序）"
#include <stdlib.h>

typedef struct BstNode {
    int value;
    struct BstNode *left;
    struct BstNode *right;
} BstNode;

static BstNode *insert(BstNode *root, int value)
{
    if (!root) {
        BstNode *n = malloc(sizeof *n);
        if (n) { n->value = value; n->left = n->right = NULL; }
        return n;
    }
    if (value < root->value) root->left = insert(root->left, value);
    else if (value > root->value) root->right = insert(root->right, value);
    return root;
}

static void inorder(const BstNode *n, void (*visit)(int))
{
    if (!n) return;
    inorder(n->left, visit);
    visit(n->value);
    inorder(n->right, visit);
}
```

注意：递归实现的 BST 是**非平衡的**，有序输入会退化成链表（O(n)）。生产里用红黑树、AVL 或跳表，标准库没有，可以看 `sys/tree.h`（BSD）或第三方库。

## 选型速查

| 需求 | 结构 | 复杂度 |
| --- | --- | --- |
| 频繁头尾增删 | 链表 | 插删 O(1) |
| 随机访问、追加 | 动态数组 | 访问 O(1) |
| 先进先出 | 环形队列 | O(1) |
| 键值查找 | 哈希表 | 平均 O(1) |
| 有序遍历、范围查询 | 平衡树 | O(log n) |
| 优先级 | 二叉堆 | 插入/弹出 O(log n) |

::: tip 单头文件库能省很多事
`uthash`（哈希表）、`stb_ds`（动态数组 + 哈希 + 排序）都是单头文件，直接 `#include` 就能用，接口也做了宏泛型。自己写适合学习，生产里用成熟库更稳（见第 11 章）。
:::

## 小结

- 动手写容器前先定好错误码与所有权约定；
- 链表释放时先存 next 再 free；
- 动态数组扩容时 `realloc` 先存临时指针；
- 环形队列用 `count` 区分满和空；
- 哈希表要处理扩容，key 需要拷贝；
- 非平衡 BST 会退化，生产用平衡树或成熟库；
- 按访问模式选结构，不要什么都用链表。

下一章讲宏的高级技巧与泛型：`_Generic`、`typeof`、语句表达式与 `container_of`。
