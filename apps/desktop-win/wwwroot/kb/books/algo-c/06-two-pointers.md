## 双指针的三种形态

双指针用两个下标在数组或字符串上移动，把两层循环的枚举压成一层。常见形态有四类：

| 形态 | 指针移动方式 | 一句话理解 | 典型题 |
| --- | --- | --- | --- |
| 对撞指针 | 一左一右，向中间靠拢 | 从两端排除候选 | 有序两数之和、三数之和、盛水、回文 |
| 快慢指针 | 同向，速度不同 | 快指针探路，慢指针写答案 | 原地删除、移动零、判环 |
| 同向双指针 | 同向，各按条件前进 | 归并、去重 | 合并有序数组、有序数组去重 |
| 滑动窗口 | 同向，右端扩张左端收缩 | 维护一段满足条件的区间 | 最长无重复、最小覆盖、定长子串 |

每个指针最多走 n 步，总时间 O(n)；没有额外计数结构时空间 O(1)。

::: key
能不能用双指针，先看「移动一个指针能否排除一批候选」。若每步只能排除一个、下一步又要重新计算，双指针就不成立，应换别的结构。
:::

## 对撞指针：从两端向中间收缩

适用前提：有序，或两端信息足以决定移动哪边。每步排除一个下标。

### 有序数组的两数之和

升序数组中，若 `a[left] + a[right] < target`，则当前 left 配任何更小的 right 都不行，丢弃 left；和过大则丢弃 right。时间 O(n)。

```c title="two_sum_sorted.c"
int two_sum_sorted(const int *a, int n, int target, int *out)
{
    int left = 0, right = n - 1;
    while (left < right) {
        long long total = (long long)a[left] + a[right];
        if (total == target) {
            out[0] = left;
            out[1] = right;
            return 0;
        }
        if (total < target) {
            left++;                    /* 和太小，换更大的左端 */
        } else {
            right--;                   /* 和太大，换更小的右端 */
        }
    }
    return -1;
}
```

`out` 由调用者提供、至少两个 `int`；返回 0 表示找到，-1 表示无解。求和用 `long long`。循环条件用 `left < right`，写成 `<=` 会重复使用同一元素。

### 三数之和

排序后固定 `a[i]`，后缀用对撞指针求和。i 与上一个数相同时跳过，找到解后左右指针也跳过重复值。时间 O(n²)，额外空间 O(log n)。

```c title="three_sum.c"
#include <stdlib.h>

static int cmp_int(const void *p, const void *q)
{
    int x = *(const int *)p;
    int y = *(const int *)q;
    return (x > y) - (x < y);
}

int three_sum(int *a, int n, int out[][3], int capacity)
{
    qsort(a, (size_t)n, sizeof a[0], cmp_int);
    int count = 0;
    for (int i = 0; i < n - 2; i++) {
        if (i > 0 && a[i] == a[i - 1]) {
            continue;                  /* 第一个数去重 */
        }
        int left = i + 1, right = n - 1;
        while (left < right) {
            long long total = (long long)a[i] + a[left] + a[right];
            if (total == 0) {
                if (count < capacity) {
                    out[count][0] = a[i];
                    out[count][1] = a[left];
                    out[count][2] = a[right];
                    count++;
                }
                int lv = a[left], rv = a[right];
                while (left < right && a[left] == lv) left++;
                while (left < right && a[right] == rv) right--;
            } else if (total < 0) {
                left++;
            } else {
                right--;
            }
        }
    }
    return count;
}
```

::: warn
三处去重缺一不可，且找到一组解后必须同时移动两个指针。`qsort` 会原地改数组，传入前确认调用者不介意顺序被改。
:::

### 盛最多水的容器

面积是宽度乘以两侧中较矮的高度。移动较高一侧时面积不会增大，所以每步只移动较矮一侧。时间 O(n)、空间 O(1)。

```c title="max_area.c"
long long max_area(const int *height, int n)
{
    int left = 0, right = n - 1;
    long long best = 0;
    while (left < right) {
        int h = height[left] < height[right] ? height[left] : height[right];
        long long area = (long long)(right - left) * h;
        if (area > best) {
            best = area;
        }
        if (height[left] < height[right]) {
            left++;                    /* 移动较矮的一侧才可能变大 */
        } else {
            right--;
        }
    }
    return best;
}
```

### 验证回文

跳过非字母数字字符，忽略大小写比较。跳过循环里也要带 `left < right`；空串和单字符都是回文。时间 O(n)、空间 O(1)。

```c title="is_palindrome.c"
#include <ctype.h>
#include <string.h>

int is_palindrome(const char *s)
{
    size_t left = 0;
    size_t right = strlen(s);
    while (left < right) {
        right--;
        while (left < right && !isalnum((unsigned char)s[left])) {
            left++;
        }
        while (left < right && !isalnum((unsigned char)s[right])) {
            right--;
        }
        if (tolower((unsigned char)s[left]) !=
            tolower((unsigned char)s[right])) {
            return 0;
        }
        left++;
    }
    return 1;
}
```

`isalnum`、`tolower` 的实参要先转 `(unsigned char)`：`char` 可能带符号，负数传入是未定义行为。

## 快慢指针：原地修改与判环

适用前提：原地压缩数组，或判断链式结构是否成环。慢指针写，快指针读。

### 原地删除重复与移动零

升序去重时 slow 指向唯一前缀末尾，判断 `a[fast] != a[slow]`。移动零时 slow 指向下一个非零元素应放的位置，fast 遇到非零就交换。两题时间 O(n)、空间 O(1)。

```c title="inplace_fast_slow.c"
int remove_duplicates(int *a, int n)
{
    if (n == 0) {
        return 0;
    }
    int slow = 0;                      /* slow 指向唯一前缀的末尾 */
    for (int fast = 1; fast < n; fast++) {
        if (a[fast] != a[slow]) {
            slow++;
            a[slow] = a[fast];
        }
    }
    return slow + 1;
}

void move_zeroes(int *a, int n)
{
    int slow = 0;                      /* 下一个非零元素应放的位置 */
    for (int fast = 0; fast < n; fast++) {
        if (a[fast] != 0) {
            int t = a[slow];
            a[slow] = a[fast];
            a[fast] = t;
            slow++;
        }
    }
}
```

返回的是新长度，尾部残留不用管；空数组去重提前返回 0；移动零若只赋值不交换，最后要补零。

### 判断环（Floyd）

慢指针一步、快指针两步。有环时快指针每轮多走一步，必在环内追上；无环时先到 NULL。循环条件 `while (fast && fast->next)` 同时防了空表和尾节点越界。时间 O(n)、空间 O(1)。

```c title="has_cycle.c"
#include <stddef.h>

typedef struct ListNode {
    int val;
    struct ListNode *next;
} ListNode;

int has_cycle(const ListNode *head)
{
    const ListNode *slow = head;
    const ListNode *fast = head;
    while (fast && fast->next) {
        slow = slow->next;
        fast = fast->next->next;
        if (slow == fast) {
            return 1;
        }
    }
    return 0;
}
```

单节点自环第一轮就相遇；空链表不进入循环。找环入口见第 8 章。

## 同向双指针：去重与合并

有序数组去重就是上文的 `remove_duplicates`，换视角即同向双指针。若每个值最多保留 k 次，把比较对象换成 `a[slow - k]`，slow 从 k 起步。

### 合并两个有序数组

`a` 前 m 个有效、总长 m + n。从前往后写会覆盖未处理元素，从后往前写不会；`b` 用完时 `a` 剩余部分本来就在正确位置。时间 O(m + n)、空间 O(1)。

```c title="merge_sorted.c"
void merge_sorted(int *a, int m, const int *b, int n)
{
    int i = m - 1, j = n - 1, k = m + n - 1;
    while (j >= 0) {
        if (i >= 0 && a[i] > b[j]) {
            a[k] = a[i];
            i--;
        } else {
            a[k] = b[j];
            j--;
        }
        k--;
    }
}
```

调用者必须保证 `a` 有 `m + n` 个 `int` 的空间；相等时取 `b[j]` 写入尾部，`a` 的元素留在前面，顺序稳定。

## 定长滑动窗口

窗口固定为 k，每轮加入右端、移除离开窗口的旧元素，每个元素进出各一次，总时间 O(n)。

### 窗口内最大值：单调队列预告

维护存下标的双端队列，对应值从大到小。新值进来时从队尾弹出所有不大于它的下标；队首滑出窗口就弹出；队首即窗口最大值。每个下标进出各一次，时间 O(n)、空间 O(k)。

```c title="window_max.c"
#include <stdlib.h>

int window_max(const int *a, int n, int k, int *out)
{
    if (k <= 0 || k > n) {
        return 0;
    }
    int *dq = malloc((size_t)n * sizeof *dq);   /* 存下标 */
    if (!dq) {
        return -1;
    }
    int head = 0, tail = 0, count = 0;
    for (int i = 0; i < n; i++) {
        while (head < tail && a[dq[tail - 1]] <= a[i]) {
            tail--;                    /* 新值更大，旧下标不再需要 */
        }
        dq[tail++] = i;
        if (dq[head] <= i - k) {
            head++;                    /* 队首滑出窗口 */
        }
        if (i >= k - 1) {
            out[count++] = a[dq[head]];
        }
    }
    free(dq);
    return count;
}
```

队首出窗条件是 `dq[head] <= i - k`，到 `i >= k - 1` 才开始记答案；k 大于 n 时返回 0。

### 字符串的异位词

窗口固定为 `strlen(p)`，用 26 个字母计数数组维护并比较，时间 O(26n) 即 O(n)、空间 O(1)。

```c title="find_anagrams.c"
#include <string.h>

int find_anagrams(const char *s, const char *p, int *out, int cap)
{
    int n = (int)strlen(s);
    int m = (int)strlen(p);
    if (m == 0 || m > n) {
        return 0;
    }
    int need[26] = {0}, window[26] = {0};
    for (int i = 0; i < m; i++) {
        need[p[i] - 'a']++;
    }
    int count = 0;
    for (int i = 0; i < n; i++) {
        window[s[i] - 'a']++;
        if (i >= m) {
            window[s[i - m] - 'a']--;
        }
        if (i >= m - 1 && memcmp(need, window, sizeof need) == 0) {
            if (count < cap) {
                out[count] = i - m + 1;
            }
            count++;
        }
    }
    return count;
}
```

默认只含小写字母，字符集更大时改用 `need[256]` 加差异计数；`p` 比 `s` 长时返回空列表；移除的是 `i - m` 处的字符。

## 变长滑动窗口：扩张与收缩

变长窗口的模板只有骨架，收缩条件因题而异：

```text title="variable_window.txt"
left = 0
统计 = 空
for right 从 0 到 n - 1:
    把 a[right] 加入统计
    while 窗口需要收缩:
        收缩前用当前窗口更新答案（最短类）
        把 a[left] 移出统计
        left += 1
    收缩后用当前窗口更新答案（最长类）
```

最短类（最小覆盖、长度最小子数组）在满足条件时先记录再收缩；最长类（最长无重复）在合法时记录，等下一轮扩张。

### 最长无重复子串

用 `last[256]` 记录字符上次出现的位置，比窗口内计数更快。加入新字符后，若它上次出现在窗口内，直接把 left 跳到该位置之后。时间 O(n)、空间 O(k)。

```c title="longest_unique.c"
#include <string.h>

int longest_unique(const char *s)
{
    int last[256];
    for (int i = 0; i < 256; i++) {
        last[i] = -1;                  /* 记录字符上次出现的位置 */
    }
    int n = (int)strlen(s);
    int left = 0, best = 0;
    for (int right = 0; right < n; right++) {
        unsigned char c = (unsigned char)s[right];
        if (last[c] >= left) {
            left = last[c] + 1;        /* 跳过重复字符上次的位置 */
        }
        last[c] = right;
        if (right - left + 1 > best) {
            best = right - left + 1;
        }
    }
    return best;
}
```

### 最小覆盖子串

`need[256]` 记录每个字符还差几个，`missing` 记录总缺口（重复按次数计）。`need[ch]` 可变成负数，表示窗口里多出的字符。`missing == 0` 时先更新最短答案，再移左端并加回其需求。

```c title="min_window.c"
#include <string.h>

int min_window(const char *s, const char *t, char *out, size_t cap)
{
    if (s[0] == '\0' || t[0] == '\0') {
        return 0;
    }
    int need[256] = {0};
    int missing = 0;
    for (const char *p = t; *p; p++) {
        need[(unsigned char)*p]++;
        missing++;
    }
    int n = (int)strlen(s);
    int left = 0, best_len = n + 1, best_start = 0;
    for (int right = 0; right < n; right++) {
        unsigned char c = (unsigned char)s[right];
        if (need[c] > 0) {
            missing--;
        }
        need[c]--;
        while (missing == 0) {
            if (right - left + 1 < best_len) {
                best_len = right - left + 1;
                best_start = left;
            }
            unsigned char lc = (unsigned char)s[left];
            need[lc]++;
            if (need[lc] > 0) {
                missing++;
            }
            left++;
        }
    }
    if (best_len > n) {
        return 0;
    }
    if ((size_t)best_len + 1 > cap) {
        return -1;
    }
    memcpy(out, s + best_start, (size_t)best_len);
    out[best_len] = '\0';
    return best_len;
}
```

`missing` 初值是 `strlen(t)` 而非字符种类数；`t` 为空或找不到时返回 0。`out` 由调用者提供、容量至少 `best_len + 1`，函数只写不分配。

### 长度最小的子数组

元素均为正数时，窗口和随扩张增大、随收缩减小。和达到 target 时先更新长度，再把左端移出。时间 O(n)、空间 O(1)。

```c title="min_subarray.c"
int min_subarray(const int *a, int n, long long target)
{
    if (target <= 0) {
        return 0;
    }
    int left = 0, best = n + 1;
    long long total = 0;
    for (int right = 0; right < n; right++) {
        total += a[right];
        while (total >= target) {
            if (right - left + 1 < best) {
                best = right - left + 1;
            }
            total -= a[left];
            left++;
        }
    }
    return best == n + 1 ? 0 : best;
}
```

含负数时单调性失效，改用前缀和加哈希或二分；无解返回 0。

## 为什么收缩不会漏掉最优解

正确性来自单调性。对固定的 right：

- **最短类**：窗口满足条件时收缩，每次收缩前记录答案，所有候选都被检查；直到不再满足才停止，不会漏掉以 right 结尾的最优解。
- **最长类**：窗口不合法时才收缩，冲突元素把 left 推到合法位置；任何更长窗口都包含这个冲突，当前窗口已是该 right 下的最长合法窗口。

含负数时单调性被破坏：收缩反而可能让和上升，此时必须改前缀和加哈希。

::: key
窗口能滑动，靠的是扩张与收缩对约束的单调影响。写之前先确认：加入或移出元素时，判定条件是否只朝一个方向变化？
:::

## C 语言字符串与边界细节

`strlen` 的代价是 O(n)，写在循环条件里会把总复杂度变成 O(n²)：每轮都重新扫描。先存 `int n = (int)strlen(s)` 再循环，或同时接收指针与长度。

空串和单字符要能自然通过：回文返回 1，窗口循环不执行；`int right = n - 1` 在 `n == 0` 时是 -1，不会下溢，而 `size_t` 的 `n - 1` 会变成 `SIZE_MAX`。`last[256]`、`need[256]` 的下标要用 `unsigned char`。

::: danger
`char` 可能是有符号的：`char c = s[i]; last[c]` 在 c 为负时越界，`isalnum(c)` 是未定义行为。字符数组下标和 ctype 调用都先写 `(unsigned char)`。返回指向局部数组的指针是悬垂指针；写进调用者缓冲区，或 `malloc` 后由调用者 `free`。
:::

## 常见误区

- **空数组与空串**：两数之和返回 -1，回文返回 1，去重返回 0；窗口循环自然不执行。
- **单元素与全相同元素**：三数之和要处理 `[0, 0, 0]`；最长无重复遇到 `"aaaa"` 每轮收缩。
- **指针不前进**：对撞用 `left < right`；收缩循环里必须有 `left += 1`。
- **更新时机**：最短类在收缩前更新，最长类在收缩后更新；写反会漏掉最优窗口。
- **修改输入**：三数之和会先 `qsort` 原数组；`merge_sorted` 要求 `a` 有足够空间；原地题返回长度而非新数组。
- **`strlen` 写在循环条件里**：每次都重扫一遍，复杂度变 O(n²)。

## 小结

- 双指针把 O(n²) 枚举压成 O(n)，前提是每步移动都能排除候选或维持单调判定。
- 对撞指针适用于有序或两端可判定的问题，每步丢掉一个下标。
- 三数之和排序后固定一个数再对撞，三处跳过重复值。
- 快慢指针可原地完成去重、移动零和判环，空间 O(1)。
- 同向双指针的合并必须从后往前写，避免覆盖未处理元素。
- 滑动窗口最短类在收缩前更新答案，最长类在收缩后更新。
- 窗口正确性依赖单调性，含负数或条件不单调时改用前缀和加哈希。
- C 的字符串要先取 `strlen`；字符判类与下标都要 `(unsigned char)`。
