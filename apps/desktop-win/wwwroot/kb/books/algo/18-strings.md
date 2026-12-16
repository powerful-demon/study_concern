## 字符串的存储与 Python 不可变性

Python 的 `str` 是 Unicode 码点序列，`len` 和按下标访问都是 `O(1)`。字符串**不可变**：`s[0] = "a"` 会抛 `TypeError`，所有看起来像修改的操作都返回新串。切片 `s[l:r]` 复制 `O(r-l)` 个字符，循环里反复 `s += ch` 最坏为 `O(n²)`；应把片段收进列表，最后用 `"".join(parts)` 一次拼接，`O(n)`。

`in` 和 `find` 由 C 实现，常见场景很快；不要替代需要线性保证的批量匹配。

::: note
**拼接优先用 join。**需要拼接的片段先 `append` 到列表，再用 `"".join(parts)`。切片和拼接都会复制字符；在长字符串上循环切片，复杂度很容易意外升高。
:::

```python title="string_basics.py"
parts = [ch.upper() for ch in "algorithm"]
joined = "".join(parts)              # 一次拼接，O(n)
s = "algorithm"
assert joined == "ALGORITHM" and s[:4] == "algo"   # 切片复制
# s[0] = "A" 会抛 TypeError：字符串不可变
```

## 字符串哈希：把子串变成整数

把字符串看作 `BASE` 进制数，定义前缀哈希 `h[i+1] = (h[i] * BASE + s[i]) mod MOD`，并预处理 `p[i] = BASE^i mod MOD`。子串 `s[l:r]` 的哈希为：

`(h[r] - h[l] * p[r-l]) % MOD`

预处理 `O(n)`、查询 `O(1)`。代价是可能冲突：比较大量子串时冲突概率约 `n² / MOD` 量级。**双哈希**用两组 `(BASE, MOD)` 同时比较，降到约 `1 / (MOD1 · MOD2)`，关键场合命中后再比对原文。

`BASE` 要大于字符集且随机，不用 0 或 1；`MOD` 常取大素数。Python 取模非负；C++ 注意乘法溢出与减法取模。

::: warn
**哈希相等不等于字符串相等。**冲突概率低也会发生，构造数据可能故意碰撞；正式评测优先双哈希或原文校验。
:::

```python title="rolling_hash.py"
MOD = 10 ** 9 + 7
BASE = 911382323                    # 大于字符集、随机选

def build_hash(s):
    h = [0] * (len(s) + 1)          # h[i]：前缀 s[:i] 的哈希
    p = [1] * (len(s) + 1)          # p[i] = BASE^i mod MOD
    for i, ch in enumerate(s):
        h[i + 1] = (h[i] * BASE + ord(ch)) % MOD
        p[i + 1] = p[i] * BASE % MOD
    return h, p

def sub_hash(h, p, l, r):
    return (h[r] - h[l] * p[r - l]) % MOD
```

## 最长重复子串：哈希 + 二分

要求同一子串至少出现两次。长度有单调性：长度 `L` 能重复，更短也一定能重复。二分长度，每次把长度为 `L` 的子串哈希放进集合，出现重复就可行。每轮 `O(n)`，总时间 `O(n log n)`、空间 `O(n)`。

边界：无重复返回 0，空串和单字符也返回 0；哈希冲突会误判，可双哈希或命中后比对原文。

```python title="longest_duplicate.py"
def longest_duplicate(s):
    n = len(s)
    B, M = 911382323, 10 ** 9 + 7
    h, p = [0] * (n + 1), [1] * (n + 1)
    for i, c in enumerate(s):
        h[i + 1] = (h[i] * B + ord(c)) % M
        p[i + 1] = p[i] * B % M

    def ok(L):
        seen = set()
        for i in range(n - L + 1):
            k = (h[i + L] - h[i] * p[L]) % M
            if k in seen:
                return True
            seen.add(k)
        return False

    lo, hi = 0, n - 1
    while lo < hi:
        mid = (lo + hi + 1) // 2
        if ok(mid):
            lo = mid
        else:
            hi = mid - 1
    return lo
```

## KMP 与前缀函数

前缀函数 `pi[i]` 是 `s[0..i]` 的最长真前缀且同时为后缀的长度，`pi[0] = 0`。从 `j = pi[i-1]` 出发，字符不匹配就沿 `j = pi[j-1]` 回退，直到匹配或 `j = 0`，再 `j += 1`。

匹配文本时维护已匹配长度 `j`：失配沿 `pi[j-1]` 回退；`j` 到达模式长度就记录起点，并令 `j = pi[j-1]` 允许重叠。总时间 `O(n + m)`、空间 `O(m)`；每次回退都抵消之前的增加，均摊线性。

::: key
**KMP 的下标约定要统一。**这里 `pi` 是 0 起始数组，`pi[i]` 描述 `s[:i+1]`；有些教材的 `next` 从 1 开始且 `next[1] = 0`，两者相差一位，混用时边界会多匹配或少匹配一次。
:::

```python title="kmp.py"
def prefix_function(s):
    # pi[i]：s[:i+1] 的最长真前缀，同时也是后缀的长度
    pi = [0] * len(s)
    for i in range(1, len(s)):
        j = pi[i - 1]
        while j and s[i] != s[j]:
            j = pi[j - 1]
        if s[i] == s[j]:
            j += 1
        pi[i] = j
    return pi

def find_all(text, pattern):
    # 返回所有匹配的起始下标；空模式返回每个位置
    if not pattern:
        return list(range(len(text) + 1))
    pi = prefix_function(pattern)
    res = []
    j = 0
    for i, ch in enumerate(text):
        while j and ch != pattern[j]:
            j = pi[j - 1]
        if ch == pattern[j]:
            j += 1
        if j == len(pattern):
            res.append(i - j + 1)
            j = pi[j - 1]             # 允许重叠匹配
    return res
```

## KMP 的两个用法：重复子串与最短循环节

设 `p = n - pi[n-1]`，它是 `s` 的最短周期（允许末尾不完整）。若 `n % p == 0` 且 `p < n`，则 `s` 由长度为 `p` 的子串重复 `n / p` 次构成，这是判断重复串的标准方法；否则不完整，如 `"abababa"` 的 `p = 2` 但不能整除。

模式匹配用 `find_all` 找全部出现位置（可重叠）。最长的重复子串用哈希二分或后缀数组，不必枚举所有子串。

```python title="kmp_period.py"
def prefix_function(s):
    pi = [0] * len(s)
    for i in range(1, len(s)):
        j = pi[i - 1]
        while j and s[i] != s[j]:
            j = pi[j - 1]
        if s[i] == s[j]:
            j += 1
        pi[i] = j
    return pi

def repeated_period(s):
    # 由某个子串完整重复构成时返回最小循环节，否则 0
    if not s:
        return 0
    p = len(s) - prefix_function(s)[-1]
    return p if p < len(s) and len(s) % p == 0 else 0
```

## Z 函数：与 KMP 的取舍

`z[i]` 是 `s` 与 `s[i:]` 的最长公共前缀（LCP）长度，`z[0] = 0`。线性求法维护最靠右的匹配区间 `[l, r)`：`i < r` 时先取 `min(r - i, z[i - l])`，再向后扩展并更新区间；每个位置最多扩展常数次，时间 `O(n)`、空间 `O(n)`。

匹配模式时构造 `pattern + "#" + text`（`#` 不在字符集中），`z` 值等于模式长度处就是一次匹配。Z 函数直接给出每个位置与开头的 LCP、代码更短；KMP 在周期与失配转移上更顺手。

| 对比项 | KMP | Z 函数 |
| --- | --- | --- |
| 核心数组 | `pi[i]`：前缀同时是后缀的长度 | `z[i]`：与后缀的 LCP |
| 典型用途 | 模式匹配、周期、失配转移 | 所有位置 LCP、一次匹配多位置 |
| 时间复杂度 | `O(n + m)` | `O(n + m)` |

```python title="z_function.py"
def z_function(s):
    # z[i] = s 与 s[i:] 的最长公共前缀长度，z[0] = 0
    n = len(s)
    z = [0] * n
    l = r = 0
    for i in range(1, n):
        if i < r:
            z[i] = min(r - i, z[i - l])
        while i + z[i] < n and s[z[i]] == s[i + z[i]]:
            z[i] += 1
        if i + z[i] > r:
            l, r = i, i + z[i]
    return z
```

## Trie：按前缀组织的树

Trie（字典树）每个节点代表一个前缀，边是字符；节点记录 `end`（单词结尾数）和 `through`（经过该前缀的单词数）。插入、查询、前缀计数都是 `O(L)`，空间 `O(总字符数 × 字符集)`，Python 用 `dict` 只存实际边。

适用于前缀查询、自动补全、字典序枚举；空串落在根，重复插入累加计数，无分支返回 0 或 `False`。

```python title="trie.py"
class Node:
    def __init__(self):
        self.child, self.end, self.through = {}, 0, 0

def insert(root, word):
    node = root
    node.through += 1
    for ch in word:
        node = node.child.setdefault(ch, Node())
        node.through += 1
    node.end += 1

def walk(root, text):
    node = root
    for ch in text:
        node = node.child.get(ch)
        if node is None:
            return None
    return node

def contains(root, word):
    node = walk(root, word)
    return node is not None and node.end > 0

def count_prefix(root, prefix):
    node = walk(root, prefix)
    return node.through if node else 0
```

## Trie 进阶：字典序第 k 小与最大异或对

**字典序第 k 小**：从根出发，先判断当前节点是否是单词结尾——结束标记排在所有子节点之前（短词比长词小），再按字符从小到大遍历子节点，用 `through` 跳过整棵子树。时间 `O(L · log 字符集)`。

**最大异或对**：把每个数按二进制位从高到低插入二叉 Trie；查询时从高位优先走相反位，走不通才走同位，得到该数的最大异或值，对所有数取最大。时间 `O(n · B)`、空间 `O(n · B)`。重复数和 0 都能处理；负数要按固定位宽转补码，或先转成非负。

```python title="trie_kth.py"
def build_trie(words):
    root = {"": 0}                  # "" 存经过该节点的单词数
    for word in words:
        node = root
        node[""] += 1
        for ch in word:
            node = node.setdefault(ch, {"": 0})
            node[""] += 1
        node["end"] = node.get("end", 0) + 1
    return root

def kth(root, k):
    # 按字典序返回第 k 个单词（k 从 1 开始）
    if not 1 <= k <= root[""]:
        return None
    result = []
    node = root
    while True:
        end = node.get("end", 0)    # 当前单词比子节点都短
        if end:
            if k <= end:
                return "".join(result)
            k -= end
        for ch in sorted(c for c in node if len(c) == 1):
            child = node[ch]
            if k > child[""]:
                k -= child[""]
            else:
                result.append(ch)
                node = child
                break
        else:
            return None
```

```python title="max_xor.py"
def max_xor(nums):
    if not nums:
        return 0
    top = max(nums).bit_length() - 1
    ch = [[-1, -1]]                 # 每个节点两个孩子的编号
    for x in nums:
        node = 0
        for b in range(top, -1, -1):
            bit = x >> b & 1
            if ch[node][bit] < 0:
                ch[node][bit] = len(ch)
                ch.append([-1, -1])
            node = ch[node][bit]
    best = 0
    for x in nums:
        node, cur = 0, 0
        for b in range(top, -1, -1):
            bit = x >> b & 1
            want = bit ^ 1
            if ch[node][want] >= 0:
                cur |= 1 << b
                node = ch[node][want]
            else:
                node = ch[node][bit]
        best = max(best, cur)
    return best
```

## Manacher：线性求最长回文子串

在字符之间插入分隔符 `#`（两端放哨兵），奇偶回文统一成奇数长度处理。`p[i]` 是以 `i` 为中心的回文半径，也是原串中对应回文的长度。维护最靠右的回文区间，利用对称位置的 `p` 值先取下界再扩展；每个字符只被扩展常数次，时间 `O(n)`、空间 `O(n)`。

还原答案：中心为 `i` 时，起点 `(i - p[i]) // 2`、长度 `p[i]`。边界：空串返回空串，单字符返回自身；全相同字符也能线性处理。

```python title="manacher.py"
def longest_palindrome(s):
    if not s:
        return ""
    t = "^#" + "#".join(s) + "#$"   # 分隔符统一奇偶长度
    n = len(t)
    p = [0] * n
    center = right = 0
    for i in range(1, n - 1):
        if i < right:
            p[i] = min(right - i, p[2 * center - i])
        while t[i - p[i] - 1] == t[i + p[i] + 1]:
            p[i] += 1
        if i + p[i] > right:
            center, right = i, i + p[i]
    i = max(range(n), key=lambda k: p[k])
    start = (i - p[i]) // 2
    return s[start:start + p[i]]
```

## AC 自动机：多模式匹配的入口

AC 自动机就是「Trie 上的 KMP」：每个节点加失配指针 `fail`，指向「当前前缀的最长真后缀且也是某模式前缀」的节点。按 BFS 求 `fail`：`u` 经字符 `c` 走向 `v` 时，从 `u.fail` 沿失配链找第一个有 `c` 边的节点 `p`，令 `v.fail = p.next[c]`；根孩子的 `fail` 指向根。查询时沿 `next` 走，失配沿 `fail` 跳，收集节点的 `out`（建树时合并 `fail` 的 `out`）。

适用于多模式匹配：模式多、文本长、要一次扫描找出全部出现；模式少或只查一次用 `in`/`find` 更简单。节点数 `O(总模式长度)`；完整转移表建树 `O(总模式长度 × 字符集)`，稀疏 `dict` 版本建树有回溯开销，文本扫描均摊线性。

::: tip
**什么时候需要 AC 自动机。**模式有几百个、文本有几十万字且要统计出现次数时才值得写；只查单个模式用 KMP 或 `str.find`，短文本多模式逐个匹配即可。
:::

```text title="ac_automaton_structure.txt"
Node：next[字符] -> 节点, fail -> 失败指针, out[] -> 末端模式
建树：把每个模式插入 Trie，经过节点可累计计数
求 fail：BFS 逐层处理；对 u 的字符 c 边指向 v
  从 u.fail 沿 fail 链找第一个有 c 边的节点 p
  v.fail = p.next[c]，并把 v.fail 的 out 合并到 v
匹配：沿 next 走，失配沿 fail 跳，收集 out
```

## 最小表示法、字符串排序与后缀数组

**最小表示法**求循环同构串中字典序最小者的起点：双指针 `i`、`j` 与已匹配长度 `k`，比较 `s[(i+k) % n]` 与 `s[(j+k) % n]`；较大一侧可一次跳过 `k+1` 个起点。时间 `O(n)`、空间 `O(1)`。

**排序与后缀数组**：`sorted(words)` 按 Unicode 码点逐字符比较，长串多时比较成本高。后缀数组是所有后缀按字典序排序后的起始下标，配合 LCP 数组可解决重复子串、最长公共子串等问题。`sorted(range(n), key=lambda i: s[i:])` 会复制 `O(n²)` 字符，只适合小数据；倍增法为 `O(n log n)` 到 `O(n log² n)`，工程中直接用成熟实现。

```python title="min_representation.py"
def min_representation(s):
    # 返回字典序最小的循环同构串的起点
    n = len(s)
    i, j, k = 0, 1, 0
    while i < n and j < n and k < n:
        a = s[(i + k) % n]
        b = s[(j + k) % n]
        if a == b:
            k += 1
            continue
        if a > b:
            i = i + k + 1
            if i == j:
                i += 1
        else:
            j = j + k + 1
            if i == j:
                j += 1
        k = 0
    return min(i, j)
```

## 常见坑与检查清单

- **空串与单字符**：每个函数先处理长度 0 和 1；空模式的匹配位置要有明确约定（这里包含末尾位置）。
- **哈希基数**：`BASE` 不用 0 或 1，应大于字符集且随机；双哈希或命中后校验原文；C++ 注意乘法溢出与减法取模。
- **KMP 下标**：0 起始的 `pi` 与 1 起始的 `next` 不能混用；完整匹配后要 `j = pi[j-1]` 继续找重叠匹配。
- **Z 函数**：约定 `z[0] = 0`；区间是 `[l, r)`；分隔符不能出现在原字符集中。
- **Trie 计数**：`through` 在根和进入子节点时都要累加；空串落在根；最大异或对注意位宽与负数。
- **Manacher**：哨兵保证扩展不越界；半径换算原串下标要除以 2；先处理空串。
- **AC 自动机**：把 `fail` 节点的 `out` 合并到当前节点，否则会漏后缀模式。

## 小结

- Python 字符串不可变，切片和拼接都会复制；批量拼接用 `join`，不要依赖循环里的 `+=`。
- 滚动哈希把子串变成整数，子串公式 `h[r] - h[l] * p[r-l]`；冲突用双哈希或原文校验。
- 最长重复子串可用「二分长度 + 哈希集合」在 `O(n log n)` 内求解。
- KMP 的前缀函数同时解决模式匹配、最短周期与重复串判断，整体 `O(n + m)`。
- Z 函数给出每个后缀与全串的 LCP，和 KMP 同为线性，按「周期/失配」还是「LCP 查询」选型。
- Trie 适合前缀统计、字典序枚举与最大异或对；计数要沿路径累加。
- Manacher 用分隔符统一奇偶回文，在线性时间内求最长回文子串。
- AC 自动机是 Trie 加失配指针，适合一次扫描匹配大量模式；少模式直接用 `find` 更简单。
