## 二进制、补码与运算符优先级

非负整数按二进制展开，第 `i` 位的权是 `2^i`。Python 的 `int` 任意精度、没有溢出；负数按无限高位的补码语义，右移是算术右移（向负无穷取整）：`-5 >> 1 == -3`，`~x == -x - 1`。C++ 的 `int` 固定 32 位；负数右移与有符号溢出在旧标准里是实现定义或未定义行为，位运算优先用 `unsigned` 或固定宽度类型。

优先级：`~` 高于 `<<`、`>>`，再是 `&`、`^`、`|`，比较运算最低。C++ 里 `==` 高于 `&`，`x & 1 == 0` 会解析成 `x & (1 == 0)`，参与比较时一律加括号。Python 3.10+ 的 `int.bit_count()` 与 `bit_length()` 直接给出 1 的个数与位数。

::: note
**位运算结果参与比较时加括号。**`x & 1 == 0` 在 Python 是 `(x & 1) == 0`，在 C++ 却是 `x & (1 == 0)`，跨语言抄代码时最容易踩。
:::

```python title="binary_basics.py"
x = 0b1011                          # 十进制 11
print(x.bit_length(), x.bit_count())    # 4 位、3 个 1
print(x >> 1, x << 2)               # 5、44
print(-5 >> 1, ~5)                  # -3、-6
print(1 << 100)                     # 任意精度，不会溢出
# 优先级：~ 高于 << >>，再是 &、^、|；C++ 里 == 高于 &
```

## 位运算常用技巧

`x & 1` 判奇偶；`x & -x`（lowbit）取最低位的 1；`x & (x - 1)` 去掉最低位的 1，循环可枚举所有为 1 的位；`x > 0 and (x & (x - 1)) == 0` 判断 2 的幂（0 不是）。异或满足交换律、结合律且 `a ^ a = 0`：只有一个数出现奇数次时，全部异或即可得到它，其余数必须成对出现。

交换两数可写 `a ^= b; b ^= a; a ^= b`，但 a、b 不能是同一变量或别名，工程里用临时变量更清楚。复杂度：机器字长下 `O(1)`，Python 大整数按位数计。

```python title="bit_tricks.py"
def is_odd(x): return x & 1 == 1
def lowbit(x): return x & -x       # 最低位的 1 所代表的数
def clear_lowest(x): return x & (x - 1)
def is_power_of_two(x): return x > 0 and (x & (x - 1)) == 0

def single_number(nums):
    ans = 0
    for x in nums:
        ans ^= x
    return ans

assert is_odd(7) and not is_odd(8)
assert lowbit(12) == 4 and clear_lowest(12) == 8
assert is_power_of_two(8) and not is_power_of_two(0)
assert (0b1011).bit_count() == 3 and single_number([4, 1, 2, 1, 2]) == 4
```

## 枚举子集与状态压缩

用 n 位二进制表示集合：`mask & (1 << i)` 判断元素 i 是否在集合中，`mask | (1 << i)` 加入，`mask & ~(1 << i)` 删除。枚举全部集合是 `range(1 << n)`，n 通常不超过 20；枚举 `mask` 的所有子集：从 `sub = mask` 开始反复 `sub = (sub - 1) & mask`，直到 0，包含空集。所有掩码的子集总量是 `3^n`，只适合小数据。

前提：每个元素的状态能用独立一位表示；若元素可重复，先明确重复元素是否区分。复杂度：遍历所有集合 `O(2^n)`，所有子集枚举 `O(3^n)`。

```python title="subset_enum.py"
def subsets(mask):
    # 枚举 mask 的所有子集（含空集）
    sub = mask
    while True:
        yield sub
        if sub == 0:
            break
        sub = (sub - 1) & mask

assert len(list(subsets(0b101))) == 4   # 000,001,100,101
```

## 快速幂：迭代与递归

求 `a^b mod m`：把 b 写成二进制，每次 b 右移一位、base 平方；当前位为 1 就把答案乘上 base。迭代版 `O(log b)` 时间、`O(1)` 空间；递归版每次先算 `a^(b/2)`，`O(log b)` 时间和递归深度。

边界：b=0 返回 `1 % m`；m=1 结果恒为 0；指数不能为负（需先求逆元）；C++ 乘法前先转 `long long` 或 `__int128`。快速幂的本质是结合律，矩阵、多项式都适用。

```python title="fast_power.py"
def pow_mod(a, b, mod):
    ans = 1 % mod
    base = a % mod
    while b:                       # 指数每次右移一位
        if b & 1:
            ans = ans * base % mod
        base = base * base % mod
        b >>= 1
    return ans

def pow_mod_rec(a, b, mod):
    if b == 0:
        return 1 % mod
    half = pow_mod_rec(a, b // 2, mod)
    if b & 1:
        return half * half % mod * (a % mod) % mod
    return half * half % mod

assert pow_mod(2, 10, 1000) == 24
```

## 矩阵快速幂与斐波那契

矩阵乘法满足结合律，快速幂可原样搬过去：结果初始化为单位矩阵，指数右移时矩阵平方。k×k 矩阵单次乘法 `O(k³)`，总时间 `O(k³ log n)`、空间 `O(k²)`。斐波那契对应 `[[1,1],[1,0]]`，`M^n` 的右上角就是 `F(n)`（`F(0)=0`）。

前提：递推线性、系数固定；边界：每一步乘法都要取模，矩阵乘法注意循环顺序与零元素剪枝。

```python title="matrix_power.py"
def mat_mul(a, b, mod):
    n = len(a)
    c = [[0] * n for _ in range(n)]
    for i in range(n):
        for k in range(n):
            if a[i][k]:
                for j in range(n):
                    c[i][j] = (c[i][j] + a[i][k] * b[k][j]) % mod
    return c

def matrix_pow(mat, exp, mod):
    n = len(mat)
    res = [[int(i == j) for j in range(n)] for i in range(n)]
    while exp:
        if exp & 1:
            res = mat_mul(res, mat, mod)
        mat = mat_mul(mat, mat, mod)
        exp >>= 1
    return res

def fib(n, mod=10 ** 9 + 7):
    return matrix_pow([[1, 1], [1, 0]], n, mod)[0][1]

assert fib(10) == 55 and fib(0) == 0
```

## GCD、LCM 与扩展欧几里得

欧几里得算法 `gcd(a,b) = gcd(b, a % b)` 直到 b=0，时间 `O(log min(a,b))`；Python 的 `math.gcd` 已处理符号与 0，手写时取绝对值。`lcm(a,b) = a // gcd(a,b) * b`，先除后乘避免中间结果变大；0 与任何数的 lcm 为 0。

扩展欧几里得求 `(g,x,y)` 使 `a*x + b*y = g`：由 `b*x1 + (a % b)*y1 = g` 回推 `x = y1`、`y = x1 - (a // b) * y1`；a、b 非负，系数可能为负，返回值检查 `a*x + b*y == g`。它用于求逆元、解线性同余方程。

```python title="gcd_extgcd.py"
def gcd(a, b):
    while b:
        a, b = b, a % b
    return abs(a)

def lcm(a, b):
    if a == 0 or b == 0:
        return 0
    return abs(a // gcd(a, b) * b)

def extgcd(a, b):
    # a, b >= 0；返回 (g, x, y) 使 a*x + b*y = g
    if b == 0:
        return a, 1, 0
    g, x1, y1 = extgcd(b, a % b)
    return g, y1, x1 - (a // b) * y1

assert gcd(12, 18) == 6 and lcm(12, 18) == 36 and lcm(0, 5) == 0
```

## 同余、逆元与模运算

`a ≡ b (mod m)` 表示差是 m 的倍数。加减乘可随时取模；除法要乘逆元，`a` 的逆元存在当且仅当 `gcd(a,m)=1`。扩展欧几里得对任意互素模数有效，算出 x 后取 `x % m`；费马小定理在 m 为素数且 a 不被 m 整除时给出 `a^(m-2) mod m`。Python 3.8+ 可直接 `pow(a, -1, m)`，不可逆抛 `ValueError`。

负数取模：Python 结果与除数同号，正模数下落在 `[0, m)`；C++ 保留被除数符号，`-7 % 3 == -1`，需 `(x % m + m) % m`。

::: warn
**逆元的前提是互素。**模数不是素数时不能用费马小定理；`pow(a, -1, m)` 在 `gcd(a, m) > 1` 时也会失败，写库函数先判 gcd。
:::

```python title="mod_inverse.py"
def inv_ext(a, m):
    # 迭代扩展欧几里得，要求 gcd(a, m) == 1
    old_r, r = a, m
    old_s, s = 1, 0
    while r:
        q = old_r // r
        old_r, r = r, old_r - q * r
        old_s, s = s, old_s - q * s
    if old_r != 1:
        raise ValueError("no inverse")
    return old_s % m

def inv_fermat(a, p):
    # p 为素数且 a % p != 0
    return pow(a, p - 2, p)

assert inv_ext(3, 7) == 5 and inv_fermat(3, 7) == 5
```

## 素数筛：埃氏与线性筛

埃氏筛：若 i 是素数，把 `i*i, i*i+i, …` 标记为合数；从 `i*i` 开始因为更小的倍数已被更小的素因子筛过，时间 `O(n log log n)`、空间 `O(n)`。线性筛：对每个 i 遍历已发现的素数 p 标记 `i*p`，p 整除 i 时立即 break；每个合数只被最小素因子标记一次，时间 `O(n)`、空间 `O(n)`。

边界：n<2 返回空列表；0、1 不是素数；C++ 用 `1LL*i*i <= n` 防溢出；注意数组是否包含 n。

```python title="sieve.py"
def primes_eratosthenes(n):
    if n < 2:
        return []
    is_prime = [True] * (n + 1)
    is_prime[0] = is_prime[1] = False
    i = 2
    while i * i <= n:
        if is_prime[i]:
            for j in range(i * i, n + 1, i):
                is_prime[j] = False
        i += 1
    return [i for i in range(2, n + 1) if is_prime[i]]

def primes_linear(n):
    if n < 2:
        return []
    is_prime = [True] * (n + 1)
    primes = []
    for i in range(2, n + 1):
        if is_prime[i]:
            primes.append(i)
        for p in primes:
            if i * p > n:
                break
            is_prime[i * p] = False
            if i % p == 0:
                break
    return primes

```

## 分解质因数与约数枚举

试除法从 2 试到 `sqrt(n)`：能整除就统计指数并持续除尽，最后大于 1 的剩余部分是素因子。最坏 `O(sqrt n)`；多次询问同一上限时先用筛法预处理最小素因子，分解降到 `O(log n)`。枚举约数试到 `sqrt(n)`，每找到 i 同时记录 i 与 n//i，`i*i == n` 时不重复。

边界：n=0 不做质因数分解；n=1 的质因数表为空、正约数为 `[1]`；负数先取绝对值。

```python title="factorize.py"
def factorize(n):
    # 返回 [(质因子, 指数), ...]，要求 n >= 1
    n = abs(n)
    res = []
    p = 2
    while p * p <= n:
        if n % p == 0:
            e = 0
            while n % p == 0:
                n //= p
                e += 1
            res.append((p, e))
        p += 1 if p == 2 else 2   # 跳过除 2 外的偶数
    if n > 1:
        res.append((n, 1))
    return res

```

## 组合数：杨辉三角、阶乘逆元与卢卡斯

杨辉三角：`C(n,k) = C(n-1,k-1) + C(n-1,k)`，边界 `C(n,0)=C(n,n)=1`，时间空间 `O(n²)`，不要求模数为素数，适合 n 几千以内。阶乘加逆元：预处理 `fact` 与 `invfact`（费马小定理求一次逆元再倒推），`C(n,k)=fact[n]*invfact[k]*invfact[n-k] % p`，`O(n)` 预处理、`O(1)` 查询，要求 p 为素数且 n < p；n ≥ p 时阶乘为 0，不能直接相除。

卢卡斯定理处理 n、k 可达 `10^18` 的情况：把 n、k 写成 p 进制，`C(n,k) ≡ ∏ C(n_i,k_i) (mod p)`；某位 `k_i > n_i` 时结果为 0；需把 `fact`/`invfact` 预处理到 p-1。

::: key
**n 不小于模数时用卢卡斯。**阶乘逆元法在 n ≥ p 时得到 0 和不可逆的阶乘；先检查 `n < p`，不满足就换卢卡斯或杨辉三角。
:::

```python title="combinations.py"
def pascal_triangle(n):
    rows = [[1]]
    for i in range(1, n + 1):
        row = [1] * (i + 1)
        for j in range(1, i):
            row[j] = rows[-1][j - 1] + rows[-1][j]
        rows.append(row)
    return rows

def prepare_fact(n, p):
    # p 为素数且 n < p
    fact = [1] * (n + 1)
    for i in range(1, n + 1):
        fact[i] = fact[i - 1] * i % p
    invfact = [1] * (n + 1)
    invfact[n] = pow(fact[n], p - 2, p)
    for i in range(n, 0, -1):
        invfact[i - 1] = invfact[i] * i % p
    return fact, invfact

def comb_mod_fact(n, k, p, fact, invfact):
    if k < 0 or k > n:
        return 0
    return fact[n] * invfact[k] % p * invfact[n - k] % p

assert pascal_triangle(4)[4] == [1, 4, 6, 4, 1]
fact, invfact = prepare_fact(10, 13)
assert comb_mod_fact(10, 3, 13, fact, invfact) == 120 % 13
```

## 容斥原理与鸽巢原理

容斥原理：`|A∪B| = |A|+|B| - |A∩B|`；对 k 个条件枚举非空子集 S，奇数个集合的交集加、偶数个减。适用于「至少满足一个」的计数，直接分类会重复时用容斥，时间 `O(2^k · k)`。边界：条件为空时答案为 0；交集大小可能为 0；取模注意减法符号。

鸽巢原理：N 个物品放进 k 个盒子，N>k 时至少一个盒子有两个；推广为某个盒子不少于 `ceil(N/k)`。常见应用：`n+1` 个前缀和（含 0）按 n 取模必有重复，故存在非空连续子数组的和能被 n 整除。

```python title="inclusion_exclusion.py"
from math import gcd

def lcm(a, b):
    return a // gcd(a, b) * b

def count_divisible(n, primes):
    # 1..n 中能被 primes 中至少一个整除的个数
    total = 0
    k = len(primes)
    for mask in range(1, 1 << k):
        mult = 1
        bits = 0
        for i in range(k):
            if mask >> i & 1:
                mult = lcm(mult, primes[i])
                bits += 1
        cnt = n // mult
        total += cnt if bits % 2 else -cnt
    return total

assert count_divisible(10, [2, 3]) == 7
```

## 常见计数模型

把计数对象翻译成熟悉的模型，比直接套公式可靠：

- **加法与乘法原理**：分类用加法，分步用乘法；确认事件互斥、步骤独立。
- **排列与组合**：`P(n,k) = n!/(n-k)!`，`C(n,k) = n!/(k!(n-k)!)`；允许重复的组合是 `C(n+k-1,k)`（隔板法）；顺序是否算不同先定清楚。
- **圆排列**：`(n-1)!`；有重复元素的排列是 `n!/(c1!·c2!·…)`。
- **错排**：`D(n) = (n-1)(D(n-1)+D(n-2))`，`D(1)=0, D(2)=1`；「至少/至多」常用总数减反面。
- **卡特兰数**：`C(2n,n) - C(2n,n+1) = C(2n,n)/(n+1)`，对应括号匹配、出栈序列等。

计数题两条纪律：先确定对象是否可区分、顺序是否算不同；结果大时全程取模，减法写成加模数再取模。

## 常见坑：溢出、负数取模与浮点

**溢出**：Python 整数任意精度不溢出；C++ 的 `int` 通常 32 位，两个 `10^9` 相乘就超出范围，有符号溢出是未定义行为，无符号按 `2^32` 回绕。乘法前先转 `long long`（`1LL * a * b`），模乘接近 `10^18` 时用 `__int128`；二分中点写 `l + (r - l) / 2`。

**负数取模**：Python 的 `-7 % 3 == 2`，C++ 的 `-7 % 3 == -1`；C++ 需要非负余数时写 `(x % m + m) % m`。

**浮点误差**：`0.1 + 0.2 != 0.3`，比较用 `abs(a - b) < 1e-9`；完全平方数、开方、坐标等整数判定用 `math.isqrt`、整数乘法或有理数；超过 `2^53` 的整数转 `float` 会丢精度。

**筛法边界**：n<2、从 `i*i` 开始标记、`i*i` 溢出、结果是否包含 n。

| 行为 | Python | C++ |
| --- | --- | --- |
| 整数溢出 | 任意精度，不溢出 | 固定位宽，有符号溢出未定义 |
| 负数右移 | 算术右移，向负无穷取整 | C++20 起为算术右移，旧标准实现定义 |
| 负数取模 | `-7 % 3 == 2` | `-7 % 3 == -1` |

::: danger
**C++ 的乘法先转型再乘。**`a * b % MOD` 中 a、b 都是 `int` 时乘法先溢出；写成 `(long long)a * b % MOD`。
:::

```cpp title="overflow.cpp"
#include <iostream>
int main() {
    int a = 1000000000, b = 1000000000;
    long long safe = 1LL * a * b % 1000000007LL;
    // 有符号乘法会溢出（未定义行为）；无符号按 2^32 回绕
    unsigned int wrapped = (unsigned int)a * (unsigned int)b;
    std::cout << safe << ' ' << wrapped << '\n';
    return 0;
}
```

## 小结

- Python 整数是无限精度的补码语义，右移是算术右移；C++ 注意固定位宽、有符号溢出和优先级差异。
- `x & -x` 取 lowbit，`x & (x - 1)` 去掉最低位的 1；异或可找唯一奇数次出现的数。
- 枚举子集用 `sub = (sub - 1) & mask`，所有掩码的子集总量是 `O(3^n)`。
- 快速幂用二进制拆分指数，`O(log b)`；矩阵快速幂把同一模板用于线性递推。
- 扩展欧几里得求 `a*x + b*y = gcd(a,b)`；逆元存在的前提是 `gcd(a,m)=1`。
- 埃氏筛 `O(n log log n)`，线性筛 `O(n)`；分解质因数试除到 `sqrt(n)`。
- 杨辉三角适合小 n，阶乘逆元适合素数模且 `n < p`，`n ≥ p` 时用卢卡斯定理。
- 容斥、鸽巢与常见计数模型都先确认「对象是否区分、顺序是否算不同」，并全程注意取模与溢出。
