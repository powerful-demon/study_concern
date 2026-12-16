## 字符串的存储与 C 字符串

C 的字符串是 `char` 数组，以 `'\0'` 结尾；`strlen` 数到结束符是 `O(n)`，循环里反复调用会变成 `O(n²)`。数组名作参数时退化成指针，`sizeof` 得到的是指针大小；`char a[8] = "abc"` 的剩余字节自动为 0。`snprintf` 的返回值可能大于缓冲区；`strcpy` 不查边界。重叠区域用 `memmove`，不要用 `memcpy`。

::: note
**先算长度再写缓冲区。**`snprintf(buf, sizeof buf, ...)` 的返回值可能不小于 `sizeof buf`，说明被截断。`strlen` 是 `O(n)`，不要放在循环条件里重复调用。
:::

```c title="string_basics.c"
#include <stdio.h>
#include <string.h>

int main(void) {
    const char *s = "algorithm";
    char buf[16], o[16] = "abcdef";
    int n = snprintf(buf, sizeof buf, "%s-%d", "algo", 7);
    memmove(o + 2, o, 4);                       /* 重叠区域必须 memmove */
    printf("%zu %s %d %s\n", strlen(s), buf, n, o);
    return 0;
}
```

## 字符串哈希：把子串变成整数

把字符串看作 `BASE` 进制数，前缀哈希 `h[i+1] = h[i] * BASE + s[i]`，`p[i] = BASE^i`。子串 `s[l:r]` 的哈希是 `h[r] - h[l] * p[r-l]`。预处理 `O(n)`、查询 `O(1)`。C 里用 `unsigned long long` 的无符号溢出当模 `2^64`；`BASE` 取大于字符集的随机奇数。冲突用双哈希。

::: warn
**哈希相等不等于字符串相等。**冲突概率低也会发生，构造数据可能故意碰撞；正式评测优先双哈希或原文校验。
:::

```c title="rolling_hash.c"
#include <stdio.h>
#include <string.h>

typedef unsigned long long u64;
#define BASE 131ULL

void build_hash(const char *s, u64 *h, u64 *p) {
    int n = (int)strlen(s);
    h[0] = 0; p[0] = 1;
    for (int i = 0; i < n; i++) {
        h[i + 1] = h[i] * BASE + (unsigned char)s[i];
        p[i + 1] = p[i] * BASE;
    }
}
u64 sub_hash(const u64 *h, const u64 *p, int l, int r) {
    return h[r] - h[l] * p[r - l];     /* 无符号溢出 = 模 2^64 */
}
```

## 最长重复子串：哈希 + 二分

要求同一子串至少出现两次。长度有单调性：长度 `L` 能重复，更短也一定能重复。二分长度，每次把长度为 `L` 的子串哈希排序，相邻相等就说明重复。每轮 `O(n log n)`，总 `O(n log² n)`；用哈希表可到 `O(n log n)`。无重复、空串和单字符都返回 0。

```c title="longest_duplicate.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

typedef unsigned long long u64;
#define BASE 1000003ULL
int cmp_u64(const void *a, const void *b) {
    u64 x = *(const u64 *)a, y = *(const u64 *)b;
    return (x > y) - (x < y);
}
int has_dup(int n, const u64 *h, const u64 *p, int L) {
    int cnt = n - L + 1;
    u64 *a = malloc((size_t)cnt * sizeof *a);
    if (!a) return -1;
    for (int i = 0; i < cnt; i++) a[i] = h[i + L] - h[i] * p[L];
    qsort(a, (size_t)cnt, sizeof *a, cmp_u64);
    int dup = 0;
    for (int i = 1; i < cnt; i++) if (a[i] == a[i - 1]) dup = 1;
    free(a); return dup;
}
int longest_dup(const char *s) {
    int n = (int)strlen(s);
    if (n < 2) return 0;
    u64 *h = malloc((size_t)(n + 1) * sizeof *h);
    u64 *p = malloc((size_t)(n + 1) * sizeof *p);
    if (!h || !p) { free(h); free(p); return -1; }
    h[0] = 0; p[0] = 1;
    for (int i = 0; i < n; i++) {
        h[i + 1] = h[i] * BASE + (unsigned char)s[i];
        p[i + 1] = p[i] * BASE;
    }
    int lo = 0, hi = n - 1;
    while (lo < hi) {
        int mid = lo + (hi - lo + 1) / 2;
        if (has_dup(n, h, p, mid) > 0) lo = mid;
        else hi = mid - 1;
    }
    free(h); free(p); return lo;
}
```

## KMP 与前缀函数

前缀函数 `pi[i]` 是 `s[0..i]` 的最长真前缀且同时为后缀的长度，`pi[0] = 0`。从 `j = pi[i-1]` 出发，不匹配就沿 `j = pi[j-1]` 回退。匹配文本时维护已匹配长度 `j`；到模式长度就记录起点并令 `j = pi[j-1]` 允许重叠。总时间 `O(n + m)`、空间 `O(m)`。`p = n - pi[n-1]` 是最短周期；`n % p == 0` 时 `s` 由长度为 `p` 的子串重复而成。

::: key
**KMP 的下标约定要统一。**这里 `pi` 是 0 起始数组，`pi[i]` 描述 `s[:i+1]`；有些教材的 `next[]` 从 1 开始且 `next[1] = 0`，两者相差一位，混用时边界会多匹配或少匹配一次。
:::

```c title="kmp.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

void prefix_function(const char *s, int *pi) {
    int n = (int)strlen(s);
    pi[0] = 0;
    for (int i = 1; i < n; i++) {
        int j = pi[i - 1];
        while (j > 0 && s[i] != s[j]) j = pi[j - 1];
        if (s[i] == s[j]) j++;
        pi[i] = j;
    }
}
int find_all(const char *text, const char *pat, int *pos) {
    int n = (int)strlen(text), m = (int)strlen(pat);
    if (m == 0) return -1;                 /* 约定：空模式不计 */
    int *pi = malloc((size_t)m * sizeof *pi);
    if (!pi) return -1;
    prefix_function(pat, pi);
    int cnt = 0, j = 0;
    for (int i = 0; i < n; i++) {
        while (j > 0 && text[i] != pat[j]) j = pi[j - 1];
        if (text[i] == pat[j]) j++;
        if (j == m) { pos[cnt++] = i - m + 1; j = pi[j - 1]; }
    }
    free(pi); return cnt;
}
int repeated_period(const char *s) {
    int n = (int)strlen(s);
    if (n == 0) return 0;
    int *pi = malloc((size_t)n * sizeof *pi);
    if (!pi) return -1;
    prefix_function(s, pi);
    int p = n - pi[n - 1];
    free(pi);
    return p < n && n % p == 0 ? p : 0;
}
```

## Z 函数：与 KMP 的取舍

`z[i]` 是 `s` 与 `s[i:]` 的最长公共前缀长度，`z[0] = 0`。维护最靠右的匹配区间 `[l, r)`：`i < r` 时取 `min(r - i, z[i - l])` 再向后扩展。每个位置最多扩展常数次，时间 `O(n)`、空间 `O(n)`。匹配模式构造 `pattern + "#" + text`，`z` 等于模式长度处就是一次匹配。Z 直接给出每个位置的 LCP、代码更短；KMP 在周期与失配转移上更顺手。

| 对比项 | KMP | Z 函数 |
| --- | --- | --- |
| 核心数组 | `pi[i]`：前缀同时是后缀的长度 | `z[i]`：与后缀的 LCP |
| 典型用途 | 模式匹配、周期、失配转移 | 所有位置 LCP、一次匹配多位置 |
| 时间复杂度 | `O(n + m)` | `O(n + m)` |

```c title="z_function.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

void z_function(const char *s, int *z) {
    int n = (int)strlen(s);
    z[0] = 0; int l = 0, r = 0;
    for (int i = 1; i < n; i++) {
        if (i < r) {
            int k = z[i - l];
            z[i] = r - i < k ? r - i : k;
        }
        while (i + z[i] < n && s[z[i]] == s[i + z[i]]) z[i]++;
        if (i + z[i] > r) { l = i; r = i + z[i]; }
    }
}
int z_search(const char *text, const char *pat) {
    int n = (int)strlen(text), m = (int)strlen(pat);
    if (m == 0) return 0;
    size_t sz = (size_t)(m + 1 + n);
    char *t = malloc(sz + 1);
    if (!t) return -1;
    memcpy(t, pat, (size_t)m);
    t[m] = '#';
    memcpy(t + m + 1, text, (size_t)n + 1);
    int *z = malloc(sz * sizeof *z);
    if (!z) { free(t); return -1; }
    z_function(t, z);
    int ans = -1;
    for (int i = m + 1; i < (int)sz; i++)
        if (z[i] == m) { ans = i - m - 1; break; }
    free(z); free(t); return ans;
}
```

## Trie：按前缀组织的树

Trie 的每个节点代表一个前缀，边是字符；节点记录 `end`和 `through`（经过该前缀的单词数）。插入、查询、前缀计数都是 `O(L)`。C 用节点数组：孩子是 `next[26]` 下标，-1 表示没有；`malloc` 一块节点池，使用前把 next 全部置 -1，用完 `free`。空串落在根，重复插入累加计数。字典序第 k 小：当前节点 `end` 排在最前（短词比长词小），再按字符从小到大用 `through` 跳过整棵子树。

```c title="trie.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#define ALPHA 26
#define MAXNODE 1024
typedef struct { int next[ALPHA]; int end, through; } TrieNode;
static TrieNode tr[MAXNODE];
static int nodes;
int trie_new(void) {
    memset(&tr[nodes], 0, sizeof tr[nodes]);
    for (int i = 0; i < ALPHA; i++) tr[nodes].next[i] = -1;
    return nodes++;
}
void trie_insert(int root, const char *word) {
    int u = root; tr[u].through++;
    for (int i = 0; word[i]; i++) {
        int c = word[i] - 'a';
        if (tr[u].next[c] < 0) tr[u].next[c] = trie_new();
        u = tr[u].next[c]; tr[u].through++;
    }
    tr[u].end++;
}
int trie_walk(int root, const char *s) {
    int u = root;
    for (int i = 0; s[i]; i++) {
        u = tr[u].next[s[i] - 'a'];
        if (u < 0) return -1;
    }
    return u;
}
int count_prefix(int root, const char *prefix) {
    int u = trie_walk(root, prefix);
    return u < 0 ? 0 : tr[u].through;
}
int trie_kth(int root, int k, char *out, int cap) {
    if (k < 1 || k > tr[root].through) return 0;
    int u = root, len = 0;
    for (;;) {
        if (tr[u].end > 0) {
            if (k <= tr[u].end) { out[len] = '\0'; return 1; }
            k -= tr[u].end;
        }
        int c = 0;
        for (; c < ALPHA; c++) {
            int v = tr[u].next[c];
            if (v < 0) continue;
            if (k > tr[v].through) { k -= tr[v].through; continue; }
            break;
        }
        if (c == ALPHA || len + 1 >= cap) return 0;
        u = tr[u].next[c]; out[len++] = (char)('a' + c);
    }
}
```

## Trie 进阶：最大异或对

把每个数按二进制位从高到低插入二叉 Trie；查询时从高位优先走相反位，走不通才走同位，得到该数的最大异或值，对所有数取最大。时间 `O(n · B)`；`B` 取 30 覆盖非负 32 位 `int`。重复数和 0 都能处理；负数要按固定位宽转补码，或先转成非负。节点数组上界开到 `n * (B + 1)`。

```c title="max_xor.c"
#include <stdio.h>

#define MAXBIT 30
#define MAXNODE 32000
static int ch[MAXNODE][2];
static int cnt;
int xor_new(void) { ch[cnt][0] = ch[cnt][1] = -1; return cnt++; }
void xor_insert(int root, unsigned x) {
    int u = root;
    for (int b = MAXBIT; b >= 0; b--) {
        int bit = (x >> b) & 1U;
        if (ch[u][bit] < 0) ch[u][bit] = xor_new();
        u = ch[u][bit];
    }
}
unsigned max_xor(const unsigned *a, int n) {
    if (n == 0) return 0;
    cnt = 0; int root = xor_new();
    for (int i = 0; i < n; i++) xor_insert(root, a[i]);
    unsigned best = 0;
    for (int i = 0; i < n; i++) {
        int u = root; unsigned cur = 0;
        for (int b = MAXBIT; b >= 0; b--) {
            int bit = (a[i] >> b) & 1U, want = bit ^ 1;
            if (ch[u][want] >= 0) { cur |= 1U << b; u = ch[u][want]; }
            else u = ch[u][bit];
        }
        if (cur > best) best = cur;
    }
    return best;
}
```

## Manacher：线性求最长回文子串

在字符之间插入分隔符 `#`（两端放哨兵），奇偶回文统一成奇数长度处理。`p[i]` 是以 `i` 为中心的回文半径，也是原串中对应回文的长度。维护最靠右的回文区间，利用对称位置的 `p` 值先取下界再扩展；每个字符只被扩展常数次，`O(n)`。还原：起点 `(i - p[i]) / 2`、长度 `p[i]`。空串返回空串，单字符返回自身。

```c title="manacher.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

int longest_palindrome(const char *s, int *start) {
    int n = (int)strlen(s);
    if (n == 0) { *start = 0; return 0; }
    int len = 2 * n + 3;
    char *t = malloc((size_t)len + 1);
    int *p = calloc((size_t)len, sizeof *p);
    if (!t || !p) { free(t); free(p); return -1; }
    t[0] = '^'; t[1] = '#';
    for (int i = 0; i < n; i++) { t[2 * i + 2] = s[i]; t[2 * i + 3] = '#'; }
    t[len - 1] = '$'; t[len] = '\0';
    int center = 0, right = 0, best = 0;
    for (int i = 1; i < len - 1; i++) {
        if (i < right) {
            int lim = right - i, mir = p[2 * center - i];
            p[i] = mir < lim ? mir : lim;
        }
        while (t[i - p[i] - 1] == t[i + p[i] + 1]) p[i]++;
        if (i + p[i] > right) { center = i; right = i + p[i]; }
        if (p[i] > best) { best = p[i]; *start = (i - p[i]) / 2; }
    }
    free(t); free(p); return best;
}
```

## AC 自动机：多模式匹配的入口

AC 自动机就是「Trie 上的 KMP」：每个节点加失配指针 `fail`，指向「当前前缀的最长真后缀且也是某模式前缀」的节点。按 BFS 求 `fail`：`u` 经字符 `c` 走向 `v` 时，令 `v.fail = next[u.fail][c]`。查询时沿 `next` 走，失配沿 `fail` 跳，把 `fail` 节点的 `out` 合并到当前节点。适用于模式多、文本长的一次扫描；只查单个模式用 KMP。节点数 `O(总模式长度)`。

::: tip
**什么时候需要 AC 自动机。**模式有几百个、文本有几十万字且要统计出现次数时才值得写；只查单个模式用 KMP。
:::

```text title="ac_automaton_structure.txt"
Node：next[26] -> 节点编号，fail -> 失配指针，out -> 该节点结尾的模式数
建树：把每个模式插入 Trie，经过节点可累计计数
求 fail：BFS；u 的字符 c 边指向 v 时
  v.fail = next[u.fail][c]，并把 fail 的 out 合并到 v
匹配：沿 next 走，失配沿 fail 跳，命中累加 out
```

## 最小表示法与后缀数组

**最小表示法**求循环同构串中字典序最小者的起点：双指针 `i`、`j` 与已匹配长度 `k`，比较 `s[(i+k) % n]` 与 `s[(j+k) % n]`；较大一侧可一次跳过 `k+1` 个起点，时间 `O(n)`、空间 `O(1)`。**后缀数组**是所有后缀按字典序排序后的起始下标，配合 LCP 数组可解决重复子串、最长公共子串等问题。C 里用倍增法可在 `O(n log n)` 内排序。

```c title="min_representation.c"
#include <stdio.h>
#include <string.h>

int min_rep(const char *s) {
    int n = (int)strlen(s);
    if (n == 0) return 0;
    int i = 0, j = 1, k = 0;
    while (i < n && j < n && k < n) {
        char a = s[(i + k) % n], b = s[(j + k) % n];
        if (a == b) { k++; continue; }
        if (a > b) i = i + k + 1; else j = j + k + 1;
        if (i == j) i++;
        k = 0;
    }
    return i < j ? i : j;
}
```

## 常见坑与检查清单

- **空串与单字符**：每个函数先处理长度 0 和 1；空模式的匹配位置要有明确约定（这里包含末尾位置）。
- **哈希基数**：`BASE` 不用 0 或 1，要大于字符集且随机；双哈希或命中后校验原文；`unsigned long long` 的溢出是定义良好的。
- **KMP 下标**：0 起始的 `pi` 与 1 起始的 `next` 不能混用；完整匹配后要 `j = pi[j-1]` 继续找重叠匹配。
- **Z 函数**：约定 `z[0] = 0`；区间是 `[l, r)`；分隔符不能出现在原字符集中。
- **Trie 计数**：`through` 在根和进入子节点时都要累加；空串落在根；最大异或对注意位宽与负数。
- **Manacher**：哨兵保证扩展不越界；半径换算原串下标要除以 2；先处理空串。
- **AC 自动机**：把 `fail` 节点的 `out` 合并到当前节点，否则会漏后缀模式。
- **缓冲区**：`strcpy` 不检查边界；`memcpy` 的重叠区域用 `memmove`；`snprintf` 的返回值可能大于缓冲区。

## 小结

- C 字符串以 `'\0'` 结尾，`strlen` 是 `O(n)`；写缓冲前先算长度，重叠拷贝用 `memmove`。
- 滚动哈希把子串变成整数，子串公式 `h[r] - h[l] * p[r-l]`；冲突用双哈希或原文校验。
- 最长重复子串可用「二分长度 + 哈希集合」在 `O(n log n)` 内求解。
- KMP 的前缀函数同时解决模式匹配、最短周期与重复串判断，整体 `O(n + m)`。
- Z 函数给出每个后缀与全串的 LCP，和 KMP 同为线性，按「周期/失配」还是「LCP 查询」选型。
- Trie 适合前缀统计、字典序枚举与最大异或对；计数要沿路径累加。
- Manacher 用分隔符统一奇偶回文，在线性时间内求最长回文子串。
- AC 自动机是 Trie 加失配指针，适合一次扫描匹配大量模式。
