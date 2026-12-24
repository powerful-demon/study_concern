## 哈希表如何做到平均 O(1)

哈希表把键交给散列函数得到整数，对桶数取模定位桶，再用 `strcmp` 或 `==` 找键。平均 O(1) 靠散列均匀和负载因子受控；最坏时所有键撞进同一个桶，查找退化成 O(n)。

| 操作 | 平均 | 最坏 |
| --- | --- | --- |
| 查找、插入、删除 | O(1) | O(n) |
| 扩容 rehash | 均摊 O(1) | 单次 O(n) |

桶数翻倍时旧键全部重散列，单次 O(n)；容量按倍数增长，连续 n 次插入的扩容总代价为 O(n)，摊到每次 O(1)。C 没有内置字典，哈希表要手写。

## 散列函数与冲突处理

| 策略 | 做法 | 优点 | 缺点 |
| --- | --- | --- | --- |
| 链地址法 | 每个桶挂一条链表 | 删除简单，负载因子可大于 1 | 指针开销，缓存不友好 |
| 开放寻址 | 按探测序列找空位 | 连续内存，缓存友好 | 负载因子必须小于 1，删除要留墓碑 |

字符串键常用 FNV-1a：逐字节异或后乘一个奇数。散列值只决定桶号，相等判断靠 `strcmp`。

```c title="hash_fnv1a.c"
#include <stddef.h>
#include <stdint.h>

uint64_t hash_str(const char *s)
{
    uint64_t h = 1469598103934665603ULL;
    while (*s) {
        h ^= (unsigned char)*s++;
        h *= 1099511628211ULL;
    }
    return h;
}
```

## 手写链地址哈希表（字符串键）

表自己拷贝 key：`strcmp` 比内容而不是比指针；插入时复制调用者的字符串，销毁时先释放 key 再释放节点。C11 没有 `strdup`，用 `malloc` 加 `memcpy` 写；`StrMap m = {0};` 即可使用。删除时沿桶链找到节点，用二级指针摘链，再释放 key 与节点。

```c title="strmap.c：字符串键链地址哈希表"
#include <stddef.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>

#define NB 64

typedef struct Entry {
    char *key;                       /* 表拷贝的键，由表释放 */
    int value;
    struct Entry *next;
} Entry;

typedef struct {
    Entry *bucket[NB];
} StrMap;

static uint64_t hash_str(const char *s)
{
    uint64_t h = 1469598103934665603ULL;
    while (*s) {
        h ^= (unsigned char)*s++;
        h *= 1099511628211ULL;
    }
    return h;
}

static char *dup_str(const char *s)   /* C11 没有 strdup */
{
    size_t n = strlen(s) + 1;
    char *p = malloc(n);
    if (p) memcpy(p, s, n);
    return p;
}

int map_put(StrMap *m, const char *key, int value)
{
    size_t i = (size_t)(hash_str(key) % NB);
    Entry *e = m->bucket[i];
    while (e && strcmp(e->key, key) != 0) e = e->next;
    if (e) { e->value = value; return 1; }
    e = malloc(sizeof *e);
    if (!e) return 0;
    e->key = dup_str(key);
    if (!e->key) { free(e); return 0; }
    e->value = value;
    e->next = m->bucket[i];
    m->bucket[i] = e;
    return 1;
}

int map_get(const StrMap *m, const char *key, int *out)
{
    size_t i = (size_t)(hash_str(key) % NB);
    for (const Entry *e = m->bucket[i]; e; e = e->next) {
        if (strcmp(e->key, key) == 0) { *out = e->value; return 1; }
    }
    return 0;
}

void map_free(StrMap *m)
{
    for (size_t i = 0; i < NB; i++) {
        Entry *e = m->bucket[i];
        while (e) {
            Entry *next = e->next;
            free(e->key);
            free(e);
            e = next;
        }
        m->bucket[i] = NULL;
    }
}
```

::: warn
表里存的是 `char *`。若直接保存调用者栈上的指针，函数返回后键就失效；比较时用 `==` 只比地址，永远找不到内容相同的键。所有键都由表拷贝一份，释放也归表。
:::

## 手写开放寻址哈希表（整数键）

开放寻址把槽位放在连续数组里，冲突就看下一格（线性探测）。删除不能直接清空，否则会截断后续键的探测路径，必须写墓碑 `DELETED`，查找遇到 `EMPTY` 才停。`used` 统计已用槽加墓碑，超过容量 70% 就扩容，扩容顺手丢掉墓碑。

```c title="intmap.c：开放寻址与线性探测"
#include <stddef.h>
#include <stdlib.h>

enum { EMPTY, USED, DELETED };

typedef struct {
    int key, value;
    unsigned char state;
} Slot;

typedef struct {
    Slot *slot;
    size_t cap, used;                /* used 含墓碑 */
} IntMap;

static size_t slot_at(int key, size_t cap)
{
    return ((size_t)(unsigned int)key * 2654435761u) % cap;
}

static size_t locate(const IntMap *m, int key)
{
    size_t i = slot_at(key, m->cap);
    while (m->slot[i].state != EMPTY) {
        if (m->slot[i].state == USED && m->slot[i].key == key)
            return i;
        i = (i + 1) % m->cap;
    }
    return m->cap;                   /* 未找到 */
}

int imap_get(const IntMap *m, int key, int *out)
{
    if (m->cap == 0) return 0;
    size_t i = locate(m, key);
    if (i == m->cap) return 0;
    *out = m->slot[i].value;
    return 1;
}

static int imap_grow(IntMap *m)
{
    size_t n = m->cap ? m->cap * 2 : 16;
    IntMap t = {0};
    t.slot = calloc(n, sizeof *t.slot);
    if (!t.slot) return 0;
    t.cap = n;
    for (size_t i = 0; i < m->cap; i++) {
        if (m->slot[i].state != USED) continue;
        size_t j = slot_at(m->slot[i].key, n);
        while (t.slot[j].state == USED) j = (j + 1) % n;
        t.slot[j] = m->slot[i];
        t.used++;
    }
    free(m->slot);
    *m = t;
    return 1;
}

int imap_put(IntMap *m, int key, int value)
{
    if (m->cap == 0 || (m->used + 1) * 10 >= m->cap * 7) {
        if (!imap_grow(m)) return 0;
    }
    size_t i = slot_at(key, m->cap);
    while (m->slot[i].state != EMPTY) {
        if (m->slot[i].state == USED && m->slot[i].key == key) {
            m->slot[i].value = value;
            return 1;
        }
        i = (i + 1) % m->cap;
    }
    m->slot[i].key = key;
    m->slot[i].value = value;
    m->slot[i].state = USED;
    m->used++;
    return 1;
}

int imap_remove(IntMap *m, int key)
{
    if (m->cap == 0) return 0;
    size_t i = locate(m, key);
    if (i == m->cap) return 0;
    m->slot[i].state = DELETED;
    return 1;
}
```

## 集合与映射的接口设计

集合是值为空的映射。接口要区分「查询失败」与「值就是 0」：`map_get` 用出参写值，返回值表示是否命中；容器拷贝键并负责释放。桶数、元素数、下标用 `size_t`，键和值按业务类型决定。

| 接口 | 语义 | 失败约定 |
| --- | --- | --- |
| `init` / `free` | 建立与销毁 | `free` 释放所有键副本和节点 |
| `put` | 插入或覆盖已有键 | 返回 0/1，重复键只更新值 |
| `get` | 按键查询 | 出参写值，返回是否命中 |
| `remove` | 删除一个键 | 链地址摘链，开放寻址写墓碑 |

```c title="strset.h：集合的对外接口"
#ifndef STRSET_H
#define STRSET_H
#include <stdbool.h>
#include <stddef.h>
typedef struct StrSet StrSet;
StrSet *strset_new(size_t n_buckets);
void strset_free(StrSet *set);
bool strset_add(StrSet *set, const char *key);
bool strset_contains(const StrSet *set, const char *key);
bool strset_remove(StrSet *set, const char *key);
size_t strset_size(const StrSet *set);
#endif
```

## 计数类题目

字符频次用 `int cnt[256]`；`char` 可能带符号，下标先转 `(unsigned char)`。异位词用计数比较或排序键；多数元素可用哈希以元素为键计数，再找次数超过 n/2 的键，期望 O(n) 但多占空间；也可用 Boyer-Moore 投票：相同加一、不同减一，计数归零换候选，O(n) 时间、O(1) 额外空间；不保证时要再验次数。

```c title="count.c：频次、异位词与多数元素"
#include <stdbool.h>
#include <stddef.h>
#include <string.h>

int first_unique_char(const char *s)
{
    int cnt[256] = {0};
    for (const char *p = s; *p; p++) cnt[(unsigned char)*p]++;
    for (int i = 0; s[i]; i++)
        if (cnt[(unsigned char)s[i]] == 1) return i;
    return -1;
}

bool is_anagram(const char *a, const char *b)
{
    if (strlen(a) != strlen(b)) return false;
    int cnt[256] = {0};
    for (const char *p = a; *p; p++) cnt[(unsigned char)*p]++;
    for (const char *p = b; *p; p++)
        if (--cnt[(unsigned char)*p] < 0) return false;
    return true;
}

int majority_element(const int *nums, size_t n)
{
    int cand = nums[0];
    size_t count = 0;
    for (size_t i = 0; i < n; i++) {
        if (count == 0) { cand = nums[i]; count = 1; }
        else if (nums[i] == cand) count++;
        else count--;
    }
    return cand;
}
```

## 同构字符串与异位词分组

同构要求一一对应，必须同时维护 `s -> t` 与 `t -> s` 两个映射，只查一个方向会把 `"ab"` 与 `"aa"` 误判。异位词分组把每个单词映射为排序串或 26 个计数，相同键归为一组；排序键每个单词 O(L log L)，计数键 O(L)，C 里用 `qsort` 给副本排序后作哈希键（比较器返回 `int`，字符按 `(unsigned char)` 比较，结构体可直接返回 `strcmp` 结果）。

```c title="is_isomorphic.c"
#include <stdbool.h>
#include <string.h>

bool is_isomorphic(const char *s, const char *t)
{
    if (strlen(s) != strlen(t)) return false;
    int st[256], ts[256];
    for (int i = 0; i < 256; i++) st[i] = ts[i] = -1;
    for (size_t i = 0; s[i]; i++) {
        unsigned char a = (unsigned char)s[i], b = (unsigned char)t[i];
        if ((st[a] != -1 && st[a] != b) || (ts[b] != -1 && ts[b] != a))
            return false;
        st[a] = b;
        ts[b] = a;
    }
    return true;
}
```

## 前缀和加哈希

连续子数组和是两个前缀和之差：`P[j] - P[i] = sum(nums[i:j])`。扫到前缀和 P 时只查之前出现过多少次 `P - k`；哈希把配对降到 O(1)，整体 O(n)。C 里用开放寻址表存「前缀和到出现次数」，容量取不小于 2(n+1) 的 2 的幂，负载不超过 0.5 不必扩容，`count == 0` 表示空槽；前缀和与答案用 `long long`。键存前缀和，值存次数还是最早下标，初始值填 `{0: 1}` 还是 `{0: -1}`，写反会差一整个数组。

```c title="subarray_sum.c"
#include <stddef.h>
#include <stdint.h>
#include <stdlib.h>

typedef struct { int64_t sum; int cnt; } Pair;

static size_t h64(int64_t x)
{
    uint64_t u = (uint64_t)x;
    u ^= u >> 33;
    u *= 0xff51afd7ed558ccdULL;
    u ^= u >> 33;
    return (size_t)u;
}

static int pair_count(Pair *t, size_t cap, int64_t sum, int add)
{
    size_t i = h64(sum) & (cap - 1);
    while (t[i].cnt && t[i].sum != sum) i = (i + 1) & (cap - 1);
    int old = t[i].cnt;
    if (old == 0) t[i].sum = sum;
    t[i].cnt += add;
    return old;
}

long long subarray_sum(const int *nums, size_t n, int k)
{
    size_t cap = 1;
    while (cap < 2 * (n + 1)) cap <<= 1;
    Pair *t = calloc(cap, sizeof *t);
    if (!t) return -1;
    pair_count(t, cap, 0, 1);
    int64_t pre = 0;
    long long ans = 0;
    for (size_t i = 0; i < n; i++) {
        pre += nums[i];
        ans += pair_count(t, cap, pre - k, 0);
        pair_count(t, cap, pre, 1);
    }
    free(t);
    return ans;
}
```

### 连续数组：0 和 1 数量相等

把 0 看成 -1、1 看成 1，问题变成「和为 0 的最长连续子数组」：记录每个前缀和最早出现的下标，再次遇到时更新长度。前缀和落在 [-n, n] 内，直接用长度 2n+1 的数组，比哈希更快；-2 表示没出现过。

```c title="find_max_length.c"
#include <stddef.h>
#include <stdlib.h>

int find_max_length(const int *nums, size_t n)
{
    size_t len = 2 * n + 1;
    int *first = malloc(len * sizeof *first);
    if (!first) return 0;
    for (size_t i = 0; i < len; i++) first[i] = -2;
    first[n] = -1;                       /* 前缀和 0 在下标 -1 */
    int sum = 0, best = 0;
    for (size_t i = 0; i < n; i++) {
        sum += nums[i] == 1 ? 1 : -1;
        int *pos = &first[sum + (int)n];
        if (*pos != -2) {
            int cur = (int)i - *pos;
            if (cur > best) best = cur;
        } else {
            *pos = (int)i;
        }
    }
    free(first);
    return best;
}
```

### 最长连续序列

把所有数放进集合，只从「前一个数不在集合里」的位置向后数，每个数最多被访问常数次，平均 O(n)。C 里用开放寻址的整数集合，`INT_MIN` 作空槽标记，容量取不小于 2n 的 2 的幂。

```c title="longest_consecutive.c"
#include <limits.h>
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>
#include <stdlib.h>

static bool set_op(int *t, size_t cap, int x, bool ins)
{
    size_t i = (size_t)((uint32_t)x * 2654435761u) & (cap - 1);
    while (t[i] != INT_MIN && t[i] != x) i = (i + 1) & (cap - 1);
    if (t[i] == x) return true;
    if (ins) t[i] = x;
    return ins;
}

int longest_consecutive(const int *a, size_t n)
{
    size_t cap = 16;
    while (cap < 2 * n + 1) cap <<= 1;
    int *t = malloc(cap * sizeof *t);
    if (!t) return 0;
    for (size_t i = 0; i < cap; i++) t[i] = INT_MIN;
    for (size_t i = 0; i < n; i++) set_op(t, cap, a[i], true);
    int best = 0;
    for (size_t i = 0; i < n; i++) {
        if (set_op(t, cap, a[i] - 1, false)) continue;
        int len = 1;
        while (set_op(t, cap, a[i] + len, false)) len++;
        if (len > best) best = len;
    }
    free(t);
    return best;
}
```

## 设计题：LRU 缓存

LRU 的 `get` 与 `put` 都要 O(1)：哈希表存「键到节点指针」负责定位，双向链表维护顺序，头部最新、尾部最旧；容量满时淘汰尾部节点并同步删哈希键。哈希部分只暴露查找、插入、删除，节点自带 `hnext` 串起桶内冲突；双向链表的操作见第 8 章。

```c title="lru_hash.h：LRU 的哈希接口"
#ifndef LRU_HASH_H
#define LRU_HASH_H
#include <stdbool.h>
#include <stddef.h>
typedef struct LruNode LruNode;
typedef struct { LruNode **bucket; size_t n; size_t size; } LruHash;
LruNode *lru_hash_find(const LruHash *h, int key);
bool lru_hash_put(LruHash *h, int key, LruNode *node);
bool lru_hash_remove(LruHash *h, int key);
#endif
```

## 哈希的安全边界

- **碰撞攻击**：攻击者构造大量散列值相同的键，让查找退化成 O(n)。手写 FNV-1a 没有随机种子，键来自不可信输入时要用随机化或加盐的散列。
- **哈希质量**：只用 ASCII 码相加会让异位词散列相同（`"ab"` 与 `"ba"`）；逐字节混合能缓解，但 FNV 不是密码学哈希。
- **键类型**：浮点数别直接作键（`0.1 + 0.2 != 0.3`），金额用整数分；整数键先转 `unsigned` 再乘散列常数，`INT_MIN` 避开哨兵。

::: danger
哈希表的最坏 O(n) 不只是理论：碰撞攻击能把一次查询放大成线性扫描。键来自外部输入时，别用弱散列函数，也别把超大对象整体当键。
:::

## C 语言坑清单

- `strcmp` 比内容，返回 0 才相等；`==` 比的是地址。
- 键必须拷贝；先在哈希里摘掉，再 `free(key)` 和节点，`free` 后再查就是悬垂指针。
- `map_get` 用出参和返回值区分「值就是 0」与「键不存在」。
- `char` 可能带符号，作下标前转 `(unsigned char)`；桶数、长度用 `size_t`，键值用 `int`。
- 扩容后旧桶数组立刻 `free`；删除前保存后继；`malloc` / `calloc` 失败要检查。

## 小结

- 哈希表平均 O(1) 依赖均匀散列与受控负载因子，最坏退化为 O(n)。
- 链地址法删除简单但缓存不友好；开放寻址缓存友好但负载因子必须小于 1，删除要留墓碑。
- 桶数翻倍让插入均摊 O(1)，预知规模可以提前给足桶数，减少 rehash。
- C 没有内置字典：字符串键要自己拷贝、比较内容并释放副本，`strdup` 要自己写。
- 计数、同构、异位词分组都能用一次遍历加哈希完成；同构需要双向映射。
- 前缀和加哈希用差值找历史前缀；初始值与存下标或存次数要配套。
- LRU 用哈希定位节点、双向链表维护顺序；自定义哈希要防碰撞攻击。
