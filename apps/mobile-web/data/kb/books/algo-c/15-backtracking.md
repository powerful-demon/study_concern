## 回溯与剪枝

回溯是在决策树上做深度优先搜索：到达节点先判断是否到终点，再枚举所有选择，递归回来后恢复状态。递归三要素：参数是当前状态，返回值决定是否继续，终止条件是路径到终点或选择列表为空。C 里没有切片和动态列表，用全局数组加长度变量，手动做选择和撤销；结果用 `memcpy` 复制到二维数组。

```c title="backtrack_template.c"
#include <stdio.h>
#include <string.h>

#define MAXN 8
int nums[MAXN] = {1, 2, 3};
int n = 3, path[MAXN], path_len, ans_cnt;
int ans[128][MAXN], ans_len[128];

void dfs(int start)
{
    memcpy(ans[ans_cnt], path, (size_t)path_len * sizeof *path);
    ans_len[ans_cnt++] = path_len;        /* 每个节点都是答案 */
    for (int i = start; i < n; i++) {     /* 枚举选择列表 */
        path[path_len++] = nums[i];       /* 做选择 */
        dfs(i + 1);
        path_len--;                       /* 撤销选择 */
    }
}
int main(void)
{
    dfs(0);
    printf("%d %d\n", ans_cnt, ans_len[0]);   /* 8 0 */
    return 0;
}
```

::: warn
存答案必须拷贝。C 的二维数组每行会被后续分支覆盖，不能用指针指向 `path`；每次按当前长度 `memcpy`，并单独记录长度。递归回来忘了恢复长度或标记，是回溯题最常见的错。
:::

## 子集、组合与排列

三者共用一棵决策树，差别在「下一层能选谁」：子集每个节点都是答案；组合用 `start` 控制只能往后选；排列用 `used` 标记用过的元素。有重复元素时先排序，再在同一层跳过重复（排列还要看前一个是否已用）。

```c title="subsets.c"
#include <string.h>

#define MAXN 8
int nums[MAXN] = {1, 2, 2, 3};
int n = 4, path[MAXN], path_len, ans_cnt;
int ans[64][MAXN], ans_len[64];

void dfs(int start)
{
    memcpy(ans[ans_cnt], path, (size_t)path_len * sizeof *path);
    ans_len[ans_cnt++] = path_len;
    for (int i = start; i < n; i++) {
        if (i > start && nums[i] == nums[i - 1]) continue;
        path[path_len++] = nums[i];
        dfs(i + 1);
        path_len--;
    }
}
```

```c title="combinations.c"
#include <stdio.h>

#define MAXN 20
int n = 5, k = 3, path[MAXN], path_len, ans_cnt;

void dfs(int start)
{
    if (path_len == k) {
        for (int i = 0; i < path_len; i++)
            printf("%d%c", path[i], i + 1 == path_len ? '\n' : ' ');
        ans_cnt++;
        return;
    }
    for (int x = start; x <= n; x++) {
        if (n - x + 1 < k - path_len) break;   /* 剩余数字不够 */
        path[path_len++] = x;
        dfs(x + 1);
        path_len--;
    }
}
```

```c title="permutations.c"
#include <string.h>

#define MAXN 8
int nums[MAXN] = {1, 1, 2};
int n = 3, used[MAXN], path[MAXN], path_len;
int ans[16][MAXN], ans_cnt;

void dfs(void)
{
    if (path_len == n) {
        memcpy(ans[ans_cnt++], path, (size_t)n * sizeof *path);
        return;
    }
    for (int i = 0; i < n; i++) {
        if (used[i]) continue;
        if (i > 0 && nums[i] == nums[i - 1] && !used[i - 1]) continue;
        used[i] = 1;
        path[path_len++] = nums[i];
        dfs();
        path_len--;
        used[i] = 0;                 /* 恢复现场 */
    }
}
```

::: tip
去重口诀：先排序，再在同层判断「和前一个相等且前一个没被用」就跳过；排列里 `used[i-1]` 为假说明前一个还没进入当前分支。
:::

## 组合总和：可重复与不可重复

下一层从 `i` 开始表示可重复选，从 `i+1` 开始表示只用一次；去重在同层做：排序后 `i > start` 且与前一个相等就跳过。`remain` 每次减去所选值，为 0 时记录答案，`x > remain` 直接 break。

```c title="combination_sum.c"
#include <stdio.h>

#define MAXN 20
int cand[MAXN] = {2, 3, 5, 7};
int nc = 4, path[MAXN], path_len;

void dfs(int start, int remain, int repeat)
{
    if (remain == 0) {
        for (int i = 0; i < path_len; i++)
            printf("%d%c", path[i], i + 1 == path_len ? '\n' : ' ');
        return;
    }
    for (int i = start; i < nc; i++) {
        int x = cand[i];
        if (x > remain) break;                /* 已排序，后面只会更大 */
        if (!repeat && i > start && x == cand[i - 1]) continue;
        path[path_len++] = x;
        dfs(repeat ? i : i + 1, remain - x, repeat);
        path_len--;
    }
}
```

## 括号生成与电话号码字母组合

括号生成只有两条剪枝：左括号少于 n 才能放左括号；右括号少于左括号才能放右括号。电话号码题是「第 i 层选第 i 个数字对应字母」的多叉树，答案长度固定，无额外剪枝，复杂度 `O(4^n n)`。

```c title="parentheses.c"
#include <stdio.h>
#include <string.h>

#define MAXN 16
int n = 3, ans_cnt;
char path[MAXN + 1], ans[64][MAXN + 1];

void dfs(int left, int right, int len)
{
    if (len == 2 * n) {
        path[len] = '\0';
        strcpy(ans[ans_cnt++], path);
        return;
    }
    if (left < n) {
        path[len] = '(';
        dfs(left + 1, right, len + 1);
    }
    if (right < left) {
        path[len] = ')';
        dfs(left, right + 1, len + 1);
    }
}
```

```c title="phone_letters.c"
#include <string.h>

const char *letters[10] = {
    "", "", "abc", "def", "ghi", "jkl",
    "mno", "pqrs", "tuv", "wxyz"
};
char out[8], ans[256][8];
int ans_cnt;

void dfs(const char *digits, int i)
{
    if (digits[i] == '\0') {
        out[i] = '\0';
        strcpy(ans[ans_cnt++], out);
        return;
    }
    const char *s = letters[digits[i] - '0'];
    for (int j = 0; s[j]; j++) {
        out[i] = s[j];
        dfs(digits, i + 1);
    }
}
```

## 分割回文串与复原 IP 地址

分割问题把「切到哪里」当作选择：从 start 枚举 end，只有 `s[start..end]` 是回文时才递归，这是可行性剪枝。复原 IP 也是分割，段数固定为 4、每段 0..255、无前导零，不满足就 break 或 continue。

```c title="palindrome_partition.c"
#include <stdio.h>
#include <string.h>

char s[] = "aab";
int n = (int)sizeof(s) - 1, depth;
char path[8][8];

int is_pal(int l, int r)
{
    while (l < r) {
        if (s[l] != s[r]) return 0;
        l++;
        r--;
    }
    return 1;
}
void dfs(int start)
{
    if (start == n) {
        for (int i = 0; i < depth; i++)
            printf("%s%c", path[i], i + 1 == depth ? '\n' : '|');
        return;
    }
    for (int end = start; end < n; end++) {
        if (!is_pal(start, end)) continue;
        int len = end - start + 1;
        memcpy(path[depth], s + start, (size_t)len);
        path[depth][len] = '\0';
        depth++;
        dfs(end + 1);
        depth--;
    }
}
```

```c title="restore_ip.c"
#include <stdio.h>
#include <string.h>

char s[] = "25525511135";
int n = (int)sizeof(s) - 1, parts;
char path[4][4];

void dfs(int start)
{
    if (parts == 4) {
        if (start == n)
            printf("%s.%s.%s.%s\n", path[0], path[1], path[2], path[3]);
        return;
    }
    if (n - start < 4 - parts || n - start > (4 - parts) * 3) return;
    int value = 0;
    for (int end = start; end < n && end < start + 3; end++) {
        value = value * 10 + (s[end] - '0');
        if (value > 255) break;
        if (end > start && s[start] == '0') break;
        int len = end - start + 1;
        memcpy(path[parts], s + start, (size_t)len);
        path[parts][len] = '\0';
        parts++;
        dfs(end + 1);
        parts--;
    }
}
```

## N 皇后：列与主副对角线

N 皇后按行递归，一行一个皇后，用三个数组判冲突：列 `col`、主对角线 `row - col`、副对角线 `row + col`；放子前查、放子后置位、返回后清零。主对角线下标整体加 n，避免负数。

```c title="n_queens.c"
#define MAXN 12
int n = 4, solutions;
int cols[MAXN], d1[2 * MAXN], d2[2 * MAXN];

void dfs(int row)
{
    if (row == n) {
        solutions++;
        return;
    }
    for (int col = 0; col < n; col++) {
        if (cols[col] || d1[row - col + n] || d2[row + col]) continue;
        cols[col] = d1[row - col + n] = d2[row + col] = 1;
        dfs(row + 1);
        cols[col] = d1[row - col + n] = d2[row + col] = 0;
    }
}
```

## 数独：行、列、宫标记

数独先记录所有空格，递归填第一个空格，用行、列、宫三个标记检查，九个候选都不行就回溯。C 里用 9 个 bit 的位掩码代替集合：行、列、宫各一个 `unsigned short`，用按位或、与、异或完成标记、判重和恢复。

```c title="sudoku.c"
char board[9][10] = {
    "53..7....", "6..195...", ".98....6.",
    "8...6...3", "4..8.3..1", "7...2...6",
    ".6....28.", "...419..5", "....8..79"
};
unsigned short row[9], col[9], box[9];

int dfs(void)
{
    int r = -1, c = -1;
    for (int i = 0; i < 9 && r < 0; i++)
        for (int j = 0; j < 9; j++)
            if (board[i][j] == '.') { r = i; c = j; break; }
    if (r < 0) return 1;                    /* 没有空格，解完 */
    int b = r / 3 * 3 + c / 3;
    unsigned short mask = (unsigned short)(row[r] | col[c] | box[b]);
    for (int d = 1; d <= 9; d++) {
        unsigned short bit = (unsigned short)(1u << d);
        if (mask & bit) continue;
        board[r][c] = (char)('0' + d);
        row[r] |= bit; col[c] |= bit; box[b] |= bit;
        if (dfs()) return 1;
        row[r] ^= bit; col[c] ^= bit; box[b] ^= bit;
        board[r][c] = '.';
    }
    return 0;
}
int solve(void)
{
    for (int r = 0; r < 9; r++)
        for (int c = 0; c < 9; c++) {
            char ch = board[r][c];
            if (ch == '.') continue;
            unsigned short bit = (unsigned short)(1u << (ch - '0'));
            row[r] |= bit; col[c] |= bit;
            box[r / 3 * 3 + c / 3] |= bit;
        }
    return dfs();
}
```

## 剪枝的四种武器

- 可行性剪枝：当前选择已经违反约束（重复、越界、非回文），不再往下走。
- 最优性剪枝：当前代价加上下界已不优于已知答案就停；分支定界常配合排序。
- 排序后提前 break：候选有序后，一旦 `x > remain` 或预算不足，后面的都不必再看。
- 记忆化：同一状态被重复到达时查表返回，把指数搜索压成多项式，见单词拆分。

```c title="word_break_memo.c"
#include <string.h>

char s[] = "applepenapple";
const char *words[] = {"apple", "pen"};
int nw = 2, n = (int)sizeof(s) - 1, memo[14];

int dfs(int i)
{
    if (i == n) return 1;
    if (memo[i] != -1) return memo[i];      /* 记忆化查表 */
    for (int w = 0; w < nw; w++) {
        int len = (int)strlen(words[w]);
        if (i + len <= n && strncmp(s + i, words[w], (size_t)len) == 0
            && dfs(i + len))
            return memo[i] = 1;
    }
    return memo[i] = 0;
}
int word_break(void)
{
    for (int i = 0; i <= n; i++) memo[i] = -1;
    return dfs(0);
}
```

## 迭代加深与搜索顺序

迭代加深从深度上限 1 开始逐次放宽，每次做限定深度的 DFS，找到答案就停。它兼顾 DFS 的低空间和 BFS 的最短步数，代价是浅层被重复搜索，总访问量仍是 `O(b^d)`，只多一个常数级因子。搜索顺序同样重要：数独先填候选最少的空格，组合按值升序排列，都能让剪枝更早生效。

```c title="iterative_deepening.c"
#define MAXD 8
int target = 3, limit;

/* 示例：从 1 出发，每步可以 +1 或 *2，求到 target 的最少步数 */
int dfs(int x, int depth)
{
    if (x == target) return 1;
    if (depth == limit || x > target) return 0;
    return dfs(x + 1, depth + 1) || dfs(x * 2, depth + 1);
}
int id_dfs(void)
{
    for (limit = 0; limit <= MAXD; limit++)
        if (dfs(1, 0)) return limit;
    return -1;
}
```

## 常见 C 语言坑与复杂度

| 模板 | 时间复杂度 | 空间 |
| --- | --- | --- |
| 子集 | `O(n 2^n)` | `O(n)` |
| 组合 | `O(C(n, k) k)` | `O(k)` |
| 排列 | `O(n! n)` | `O(n)` |
| N 皇后 | `O(n!)` | `O(n)` |

- **结果去重**：重复元素必须排序并在同层跳过，`continue` 放在递归之前。
- **结果拷贝**：C 的二维数组每行会复用，存答案必须 `memcpy` 当前长度并另存长度，不能存指向 `path` 的指针。
- **状态没恢复**：标记 `used`、修改 `board`、累加深度后，递归回来都要恢复，否则后续分支被污染。
- **剪枝过头**：`break` 只适用于候选有序的场景；无序时用 `break` 会漏解，应写 `continue`。
- **静态缓冲区**：`strcpy` 到全局固定数组前确认容量，越界会踩坏相邻的全局变量。

::: warn
先写对再剪枝。剪枝写错会静默漏解，比超时更难查。先用小数据对拍，确认暴力版与剪枝版一致再优化；递归返回值决定是否继续时，别漏掉失败分支的现场恢复。
:::

## 小结

- 回溯 = 决策树 + 做选择 + 递归 + 撤销选择，C 里用全局数组与长度变量。
- 子集每层记录答案，组合用 `start` 去重，排列用 `used`。
- 重复元素先排序，再在同层跳过相等元素；排列用 `used[i-1]` 判断。
- 括号生成用左右计数剪枝，数独与 N 皇后用标记数组判冲突。
- 剪枝分四类：可行性、最优性、有序后 break、状态记忆化。
- 剪枝前先写对版本，剪枝后用小数据对拍；`break` 只在有序时用。
- 迭代加深省空间，搜索顺序优先试候选少的。
