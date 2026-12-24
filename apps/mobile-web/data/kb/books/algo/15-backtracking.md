## 回溯与剪枝

回溯是在决策树上做深度优先搜索：到达节点先判断是否到终点，再枚举所有选择，递归回来后恢复状态。递归三要素对应为：参数是当前状态，返回值决定是否继续，终止条件是路径到终点或选择列表为空。

```python title="backtrack_template.py"
def backtrack(start, nums, path, result):
    result.append(path[:])             # 到达一个节点，记录当前路径
    for i in range(start, len(nums)):  # 枚举选择列表
        path.append(nums[i])           # 做选择
        backtrack(i + 1, nums, path, result)
        path.pop()                     # 撤销选择，回到上一层

result = []
backtrack(0, [1, 2, 3], [], result)
print(len(result))                     # 8 个子集
```

## 子集、组合、排列

三者共用一棵决策树，差别在「下一层能选谁」：子集每个节点都是答案；组合用 `start` 控制只能往后选；排列用 `used` 标记用过的元素。有重复元素时先排序，再在同一层跳过重复（排列还要看前一个是否已用）。

```python title="subsets.py"
def subsets(nums):
    nums.sort()
    result = []
    def dfs(start, path):
        result.append(path[:])
        for i in range(start, len(nums)):
            if i > start and nums[i] == nums[i - 1]:
                continue               # 同层跳过重复
            path.append(nums[i])
            dfs(i + 1, path)
            path.pop()
    dfs(0, [])
    return result
```

```python title="combinations.py"
def combine(n, k):
    result = []
    def dfs(start, path):
        if len(path) == k:
            result.append(path[:])
            return
        for x in range(start, n + 1):
            if n - x + 1 < k - len(path):
                break                  # 剩余数字不够，剪枝
            path.append(x)
            dfs(x + 1, path)
            path.pop()
    dfs(1, [])
    return result
```

```python title="permutations.py"
def permute(nums):
    nums.sort()                        # 有重复元素先排序
    result, used = [], [False] * len(nums)
    def dfs(path):
        if len(path) == len(nums):
            result.append(path[:])
            return
        for i, x in enumerate(nums):
            if used[i]:
                continue
            if i > 0 and nums[i] == nums[i - 1] and not used[i - 1]:
                continue               # 同层重复元素只取一次
            used[i] = True; path.append(x)
            dfs(path)
            path.pop(); used[i] = False
    dfs([])
    return result
```

::: tip 去重口诀
先排序，再在同层判断「和前一个相等且前一个没被用」就跳过；排列里 `used[i-1]` 为假说明前一个还没进入当前分支。
:::

## 组合总和与去重

下一层从 `i` 开始表示可重复选，从 `i+1` 开始表示只用一次；去重在同层做：排序后 `i > start` 且与前一个相等就跳过。`remain` 每次减去所选值，为 0 时记录答案，`x > remain` 直接 break。

```python title="combination_sum.py"
def combination_sum(candidates, target, repeat=True):
    candidates = sorted(candidates)
    result, path = [], []
    def dfs(start, remain):
        if remain == 0:
            result.append(path[:])
            return
        for i in range(start, len(candidates)):
            x = candidates[i]
            if x > remain:
                break                  # 已排序，后面只会更大
            if not repeat and i > start and x == candidates[i - 1]:
                continue               # 同层去重
            path.append(x)
            dfs(i if repeat else i + 1, remain - x)
            path.pop()
    dfs(0, target)
    return result
```

## 括号生成与电话号码

括号生成只有两条剪枝：左括号少于 n 才能放左括号；右括号少于左括号才能放右括号。电话号码题是「第 i 层选第 i 个数字对应字母」的多叉树，答案长度固定，无额外剪枝，复杂度 `O(4^n n)`。

```python title="generate_parentheses.py"
def generate(n):
    result = []
    def dfs(path, left, right):
        if len(path) == 2 * n:
            result.append(path)
            return
        if left < n:                   # 还能放左括号
            dfs(path + "(", left + 1, right)
        if right < left:               # 右括号不能多于左括号
            dfs(path + ")", left, right + 1)
    dfs("", 0, 0)
    return result
```

## 分割回文串与复原 IP

分割问题把「切到哪里」当作选择：从 start 枚举 end，只有 `s[start:end+1]` 是回文时才递归，这是可行性剪枝。复原 IP 也是分割，段数固定为 4、每段 0..255、无前导零，不满足就 break 或 continue。

```python title="palindrome_partition.py"
def partition(s):
    result, path = [], []
    def is_pal(i, j):
        while i < j:
            if s[i] != s[j]:
                return False
            i, j = i + 1, j - 1
        return True
    def dfs(start):
        if start == len(s):
            result.append(path[:])
            return
        for end in range(start, len(s)):
            if is_pal(start, end):     # 只扩展回文前缀
                path.append(s[start:end + 1])
                dfs(end + 1)
                path.pop()
    dfs(0)
    return result
```

```python title="restore_ip.py"
def restore_ip(s):
    result = []
    def dfs(start, parts):
        if len(parts) == 4:
            if start == len(s):
                result.append(".".join(parts))
            return
        for i in range(start, min(start + 3, len(s))):
            seg = s[start:i + 1]
            if seg[0] == "0" and len(seg) > 1:
                break                  # 不能有前导零
            if int(seg) > 255:
                break
            parts.append(seg)
            dfs(i + 1, parts)
            parts.pop()
    dfs(0, [])
    return result
```

## N 皇后与数独

N 皇后按行递归，一行一个皇后，用三个集合判冲突：列 `col`、主对角线 `row - col`、副对角线 `row + col`；放子前查、放子后加、返回后移除。数独先记录所有空格，递归填第一个空格，用行、列、宫三个集合检查，九个候选都不行就回溯。

```python title="n_queens.py"
def solve_n_queens(n):
    cols, diag1, diag2 = set(), set(), set()
    board = ["." * n for _ in range(n)]
    result = []
    def dfs(row):
        if row == n:
            result.append(board[:])
            return
        for col in range(n):
            if col in cols or row - col in diag1 or row + col in diag2:
                continue
            cols.add(col)
            diag1.add(row - col)
            diag2.add(row + col)
            board[row] = "." * col + "Q" + "." * (n - col - 1)
            dfs(row + 1)
            cols.remove(col)
            diag1.remove(row - col)
            diag2.remove(row + col)
    dfs(0)
    return result
```

```python title="sudoku.py"
def solve_sudoku(board):
    rows = [set() for _ in range(9)]
    cols = [set() for _ in range(9)]
    boxes = [set() for _ in range(9)]
    empty = []
    for r in range(9):
        for c in range(9):
            v = board[r][c]
            if v == ".":
                empty.append((r, c))
            else:
                rows[r].add(v); cols[c].add(v)
                boxes[r // 3 * 3 + c // 3].add(v)
    def dfs(k):
        if k == len(empty):
            return True
        r, c = empty[k]
        b = r // 3 * 3 + c // 3
        for d in "123456789":
            if d in rows[r] or d in cols[c] or d in boxes[b]:
                continue
            board[r][c] = d
            rows[r].add(d); cols[c].add(d)
            boxes[b].add(d)
            if dfs(k + 1):
                return True
            board[r][c] = "."
            rows[r].remove(d); cols[c].remove(d)
            boxes[b].remove(d)
        return False
    return dfs(0)
```

## 剪枝的四种武器

- 可行性剪枝：当前选择已经违反约束（重复、越界、非回文），不再往下走。
- 最优性剪枝：当前代价加上下界已不优于已知答案就停；分支定界常配合排序。
- 排序后提前 break：候选有序后，一旦 `x > remain` 或预算不足，后面的都不必再看。
- 记忆化：同一状态被重复到达时查表返回，把指数搜索压成多项式，见单词拆分。

```python title="word_break_memo.py"
from functools import lru_cache

def word_break(s, words):
    word_set = set(words)
    @lru_cache(maxsize=None)
    def dfs(i):
        if i == len(s):
            return True
        for j in range(i + 1, len(s) + 1):
            if s[i:j] in word_set and dfs(j):
                return True
        return False
    return dfs(0)
```

## 迭代加深与搜索顺序

迭代加深从深度上限 1 开始逐次放宽，每次做限定深度的 DFS，找到答案就停。它兼顾 DFS 的低空间和 BFS 的最短步数，代价是浅层被重复搜索，总访问量仍是 `O(b^d)`，只多一个常数级因子。搜索顺序同样重要：数独先填候选最少的空格，组合按值升序排列，都能让剪枝更早生效。

## 常见坑与复杂度

| 模板 | 时间复杂度 | 空间 |
| --- | --- | --- |
| 子集 | `O(n 2^n)` | `O(n)` |
| 组合 | `O(C(n, k) k)` | `O(k)` |
| 排列 | `O(n! n)` | `O(n)` |
| N 皇后 | `O(n!)` | `O(n)` |

- **结果去重**：重复元素必须排序并在同层跳过，`continue` 放在递归之前。
- **浅拷贝**：`result.append(path)` 存的是引用，回溯后会被清空，必须写 `path[:]` 或 `list(path)`。
- **状态没恢复**：加入集合、标记 `used`、改 `board` 后，递归回来都要恢复，否则后续分支被污染。
- **剪枝过头**：`break` 只适用于候选有序的场景；无序时用 `break` 会漏解，应写 `continue`。

::: warn 先写对再剪枝
剪枝写错会静默漏解，比超时更难查。先用小数据对拍，确认暴力版与剪枝版一致再优化。
:::

## 小结

- 回溯 = 决策树 + 做选择 + 递归 + 撤销选择，模板固定为路径、选择列表、结束条件。
- 子集每层记录答案，组合用 `start` 去重，排列用 `used`。
- 重复元素先排序，再在同层跳过相等元素；排列用 `used[i-1]` 判断。
- 括号生成用左右计数剪枝，数独与 N 皇后用集合判冲突。
- 剪枝分四类：可行性、最优性、有序后 break、状态记忆化。
- 剪枝前先写对版本，剪枝后用小数据对拍；`break` 只在有序时用。
- 迭代加深省空间，搜索顺序优先试候选少的。
