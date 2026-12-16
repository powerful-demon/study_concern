## 二进制、补码与运算符优先级

二进制第 i 位权是 2^i。C 的 `int` 通常 32 位，有符号溢出是未定义行为。补码：`~x == -x - 1`；负数右移在 C 里是实现定义，无符号右移是逻辑右移；优先级：`~` 高于 `<<`、`>>`，再是 `&`、`^`、`|`，比较最低；参与比较必须加括号。`1 << 31` 对 `int` 未定义，写 `1U << 31` 或 `1LL << 31`。`char`、`short` 参与运算会类型提升。

::: note
**位运算参与比较时加括号。**`x & 1 == 0` 在 Python 是 `(x & 1) == 0`，在 C 里 `==` 优先级高于 `&`，等于 `x & (1 == 0)`，跨语言抄代码时最容易踩。
:::

```c title="binary_basics.c"
#include <limits.h>
#include <stdio.h>

int main(void) {
    int a = 0b1011;
    printf("%d %d %d\n", a, a >> 1, a << 2);      /* 11 5 44 */
    unsigned u = UINT_MAX;
    printf("%u %u\n", u >> 1, u << 1);            /* 逻辑右移、回绕 */
    printf("%d %d\n", -5 >> 1, ~5);               /* gcc: -3 -6 */
    printf("%u\n", 1U << 31);   /* 1U 避开 int 溢出 */
    return 0;
}
```

## 位运算常用技巧

`x & 1` 判奇偶；`x & -x`（lowbit）取最低位的 1；`x & (x - 1)` 去掉最低位的 1，循环可枚举所有为 1 的位；`x > 0 && (x & (x - 1)) == 0` 判断 2 的幂。只有一个数出现奇数次时，全部异或即可得到它。位运算用 `unsigned`：`-x` 在 `INT_MIN` 会溢出，`x & (~x + 1U)` 更稳。交换两数可写 `a ^= b; b ^= a; a ^= b`，但两者不能是同变量或别名。

```c title="bit_tricks.c"
#include <stdbool.h>
#include <stdio.h>

int is_odd(unsigned x) { return (int)(x & 1U); }
unsigned lowbit(unsigned x) { return x & (~x + 1U); }
unsigned clear_lowest(unsigned x) { return x & (x - 1U); }
bool is_power_of_two(unsigned x) { return x != 0 && (x & (x - 1U)) == 0; }
int count_bits(unsigned x) {
    int c = 0;
    while (x) { x &= x - 1U; c++; }
    return c;
}
unsigned single_number(const unsigned *a, int n) {
    unsigned ans = 0;
    for (int i = 0; i < n; i++) ans ^= a[i];
    return ans;
}
int main(void) {
    unsigned a[] = {4, 1, 2, 1, 2};
    printf("%u %u %d %u %d\n", lowbit(12), clear_lowest(12),
           count_bits(0b1011), single_number(a, 5),
           (int)is_power_of_two(8));
    return 0;
}
```

## 枚举子集与状态压缩

用 n 位二进制表示集合：`mask & (1U << i)` 判断元素 i 是否在集合中，`mask | (1U << i)` 加入，`mask & ~(1U << i)` 删除。枚举全部集合是 `0 .. (1 << n) - 1`，n 通常不超过 20；枚举 `mask` 的所有子集：从 `sub = mask` 开始反复 `sub = (sub - 1) & mask`，直到 0，包含空集。所有掩码的子集总量是 `3^n`，只适合小数据。元素状态要能用独立一位表示。

```c title="subset_enum.c"
#include <stdio.h>

int main(void) {
    unsigned mask = 0b101U;
    int cnt = 0;
    for (unsigned sub = mask;; sub = (sub - 1U) & mask) {
        printf("%u ", sub); cnt++;
        if (sub == 0) break;
    }
    printf("| %d\n", cnt);             /* 5 4 1 0 | 4 */
    return 0;
}
```

## 快速幂：迭代与递归

求 `a^b mod m`：把 b 写成二进制，每次 b 右移一位、base 平方；当前位为 1 就把答案乘上 base。迭代 `O(log b)` 时间、`O(1)` 空间；递归版每次先算 `a^(b/2)`，`O(log b)` 时间和递归深度。边界：b=0 返回 `1 % m`；m=1 结果恒为 0；指数不能为负。C 的 `long long` 乘 `10^9` 量级两数约 `10^18` 未溢出，m 再大要 `__int128`。

```c title="fast_power.c"
#include <stdio.h>

long long pow_mod(long long a, long long b, long long m) {
    long long ans = 1 % m;
    a %= m;
    while (b > 0) {
        if (b & 1LL) ans = ans * a % m;
        a = a * a % m;
        b >>= 1;
    }
    return ans;
}
long long pow_mod_rec(long long a, long long b, long long m) {
    if (b == 0) return 1 % m;
    long long half = pow_mod_rec(a, b / 2, m);
    if (b & 1LL) return half * half % m * (a % m) % m;
    return half * half % m;
}
```

## 矩阵快速幂与斐波那契

矩阵乘法满足结合律，快速幂可原样搬过去：结果初始化为单位矩阵，指数右移时矩阵平方。k×k 矩阵单次乘法 `O(k³)`，总时间 `O(k³ log n)`、空间 `O(k²)`。斐波那契对应 `[[1,1],[1,0]]`，`M^n` 的右上角是 `F(n)`（`F(0)=0`）。每一步乘法都要取模。

```c title="matrix_power.c"
#include <stdio.h>

typedef struct { long long m[2][2]; } Mat;
Mat mat_mul(Mat a, Mat b, long long mod) {
    Mat c = {{{0, 0}, {0, 0}}};
    for (int i = 0; i < 2; i++)
        for (int k = 0; k < 2; k++)
            for (int j = 0; j < 2; j++)
                c.m[i][j] = (c.m[i][j] + a.m[i][k] * b.m[k][j]) % mod;
    return c;
}
Mat mat_pow(Mat base, long long exp, long long mod) {
    Mat res = {{{1, 0}, {0, 1}}};
    while (exp > 0) {
        if (exp & 1LL) res = mat_mul(res, base, mod);
        base = mat_mul(base, base, mod);
        exp >>= 1;
    }
    return res;
}
long long fib(long long n, long long mod) {
    if (n == 0) return 0;
    Mat base = {{{1, 1}, {1, 0}}};
    return mat_pow(base, n, mod).m[0][1];
}
```

## GCD、LCM 与扩展欧几里得

欧几里得算法 `gcd(a,b) = gcd(b, a % b)` 直到 b=0；`lcm(a,b) = a / gcd(a,b) * b`；扩展欧几里得求 `(g,x,y)` 使 `a*x + b*y = g`：由 `b*x1 + (a%b)*y1 = g` 回推 `x = y1`、`y = x1 - (a/b)*y1`；a、b 非负，系数可能为负，验算 `a*x + b*y == g`。

```c title="gcd_extgcd.c"
#include <stdio.h>
#include <stdlib.h>

long long gcd(long long a, long long b) {
    a = llabs(a); b = llabs(b);
    while (b) { long long t = a % b; a = b; b = t; }
    return a;
}
long long lcm(long long a, long long b) {
    if (a == 0 || b == 0) return 0;
    return llabs(a / gcd(a, b) * b);
}
long long extgcd(long long a, long long b, long long *x, long long *y) {
    if (b == 0) { *x = 1; *y = 0; return a; }
    long long x1, y1;
    long long g = extgcd(b, a % b, &x1, &y1);
    *x = y1; *y = x1 - (a / b) * y1;
    return g;
}
```

## 同余、逆元与负数取模

`a ≡ b (mod m)` 表示差是 m 的倍数。加减乘可随时取模；除法要乘逆元，`a` 的逆元存在当且仅当 `gcd(a,m)=1`。扩展欧几里得对任意互素模数有效，算出 x 后取 `x % m`；费马小定理在 m 为素数且 a 不被 m 整除时给出 `a^(m-2) mod m`。负数取模：C 的 `%` 保留被除数符号，`-7 % 3 == -1`，需要非负余数写 `(x % m + m) % m`。

::: warn
**逆元的前提是互素。**模数不是素数时不能用费马小定理；写库函数先判 `gcd(a, m) == 1`。
:::

```c title="mod_inverse.c"
#include <stdio.h>

long long mod_pow(long long a, long long b, long long m) {
    long long ans = 1 % m; a %= m;
    while (b > 0) {
        if (b & 1LL) ans = ans * a % m;
        a = a * a % m; b >>= 1;
    }
    return ans;
}
long long norm(long long x, long long m) { return (x % m + m) % m; }
long long inv_ext(long long a, long long m) {
    long long old_r = a, r = m, old_s = 1, s = 0;
    while (r) {
        long long q = old_r / r, t;
        t = old_r - q * r; old_r = r; r = t;
        t = old_s - q * s; old_s = s; s = t;
    }
    if (old_r != 1) return -1;
    return norm(old_s, m);
}
long long inv_fermat(long long a, long long p) {
    return mod_pow(a, p - 2, p);
}
```

## 素数筛：埃氏与线性筛

埃氏筛：若 i 是素数，把 `i*i, i*i+i, …` 标记为合数；从 `i*i` 开始因为更小的倍数已被更小的素因子筛过，时间 `O(n log log n)`。线性筛：对每个 i 遍历已发现的素数 p 标记 `i*p`，p 整除 i 时立即 break；每个合数只被最小素因子标记一次，时间 `O(n)`。边界：n<2 返回 0；0、1 不是素数；C 用 `(long long)i * i <= n` 防溢出；注意数组是否包含 n。

```c title="sieve.c"
#include <stdio.h>
#include <stdlib.h>

int sieve_eratosthenes(int n, int *primes) {
    if (n < 2) return 0;
    unsigned char *composite = calloc((size_t)n + 1, 1);
    if (!composite) return -1;
    int cnt = 0;
    for (int i = 2; i <= n; i++) {
        if (composite[i]) continue;
        primes[cnt++] = i;
        if ((long long)i * i <= n)
            for (long long j = (long long)i * i; j <= n; j += i)
                composite[j] = 1;
    }
    free(composite); return cnt;
}
int sieve_linear(int n, int *primes) {
    if (n < 2) return 0;
    unsigned char *composite = calloc((size_t)n + 1, 1);
    if (!composite) return -1;
    int cnt = 0;
    for (int i = 2; i <= n; i++) {
        if (!composite[i]) primes[cnt++] = i;
        for (int j = 0; j < cnt && (long long)i * primes[j] <= n; j++) {
            composite[i * primes[j]] = 1;
            if (i % primes[j] == 0) break;
        }
    }
    free(composite); return cnt;
}
```

## 分解质因数与约数枚举

试除法从 2 试到 `sqrt(n)`：能整除就统计指数并持续除尽，最后大于 1 的剩余部分是素因子。最坏 `O(sqrt n)`。枚举约数试到 `sqrt(n)`，每找到 i 同时记录 i 与 n//i。边界：n=1 的质因数表为空、正约数为 `[1]`；负数先取绝对值。

```c title="factorize.c"
#include <stdio.h>

typedef struct { long long p; int e; } Factor;
int factorize(long long n, Factor *out) {
    int cnt = 0;
    for (long long p = 2; p <= n / p; p += (p == 2 ? 1 : 2)) {
        if (n % p) continue;
        int e = 0;
        while (n % p == 0) { n /= p; e++; }
        out[cnt++] = (Factor){p, e};
    }
    if (n > 1) out[cnt++] = (Factor){n, 1};
    return cnt;
}
int divisors(long long n, long long *out) {
    int cnt = 0;
    for (long long d = 1; d <= n / d; d++) {
        if (n % d) continue;
        out[cnt++] = d;
        if (d != n / d) out[cnt++] = n / d;
    }
    return cnt;
}
```

## 组合数：杨辉三角、阶乘逆元与卢卡斯

杨辉三角：`C(n,k) = C(n-1,k-1) + C(n-1,k)`，阶乘加逆元：预处理 `fact` 与 `invfact`，`C(n,k)=fact[n]*invfact[k]*invfact[n-k] % p`，`O(n)` 预处理、`O(1)` 查询，要求 p 为素数且 n < p。卢卡斯定理处理大 n：把 n、k 写成 p 进制，`C(n,k) ≡ ∏ C(n_i,k_i) (mod p)`；某位 `k_i > n_i` 时结果为 0。

::: key
**n 不小于模数时用卢卡斯。**阶乘逆元法在 n ≥ p 时得到 0 和不可逆的阶乘；先检查 `n < p`，不满足就换卢卡斯或杨辉三角。
:::

```c title="combinations.c"
#include <stdio.h>
#include <stdlib.h>

long long mod_pow(long long a, long long b, long long p) {
    long long ans = 1 % p; a %= p;
    while (b > 0) {
        if (b & 1LL) ans = ans * a % p;
        a = a * a % p; b >>= 1;
    }
    return ans;
}
long long comb_pascal(int n, int k, long long p) {
    if (k < 0 || k > n) return 0;
    if (k > n - k) k = n - k;
    long long *row = calloc((size_t)k + 1, sizeof *row);
    if (!row) return -1;
    row[0] = 1 % p;
    for (int i = 1; i <= n; i++)
        for (int j = i < k ? i : k; j >= 1; j--)
            row[j] = (row[j] + row[j - 1]) % p;
    long long ans = row[k]; free(row); return ans;
}
void prepare_fact(int n, long long p, long long *fact, long long *invfact) {
    fact[0] = 1;
    for (int i = 1; i <= n; i++) fact[i] = fact[i - 1] * i % p;
    invfact[n] = mod_pow(fact[n], p - 2, p);
    for (int i = n; i > 0; i--) invfact[i - 1] = invfact[i] * i % p;
}
long long comb_fact(int n, int k, long long p, const long long *fact,
                    const long long *invfact) {
    if (k < 0 || k > n) return 0;
    return fact[n] * invfact[k] % p * invfact[n - k] % p;
}
long long lucas(long long n, long long k, long long p,
                const long long *fact, const long long *invfact) {
    long long ans = 1;
    while (n > 0 || k > 0) {
        if (k % p > n % p) return 0;
        long long part = comb_fact((int)(n % p), (int)(k % p), p,
                                   fact, invfact);
        ans = ans * part % p;
        n /= p; k /= p;
    }
    return ans;
}
```

## 容斥原理与鸽巢原理

容斥原理：`|A∪B| = |A|+|B| - |A∩B|`；对 k 个条件枚举非空子集 S，奇数个集合的交集加、偶数个减。时间 `O(2^k · k)`。鸽巢原理：N 个物品放进 k 个盒子，N>k 时至少一个盒子有两个；推广为某个盒子不少于 `ceil(N/k)`。常见应用：`n+1` 个前缀和按 n 取模必有重复，故存在连续子数组的和被 n 整除。

```c title="inclusion_exclusion.c"
#include <stdio.h>

long long gcd(long long a, long long b) {
    while (b) { long long t = a % b; a = b; b = t; }
    return a;
}
int count_divisible(int n, const int *primes, int k) {
    int total = 0;
    for (int mask = 1; mask < (1 << k); mask++) {
        long long mult = 1; int bits = 0;
        for (int i = 0; i < k; i++)
            if (mask >> i & 1) {
                mult = mult / gcd(mult, primes[i]) * primes[i];
                bits++;
            }
        int c = (int)(n / mult);
        total += bits % 2 ? c : -c;
    }
    return total;
}
```

## 常见计数模型

计数模型：加法与乘法原理；排列 `P(n,k) = n!/(n-k)!`、组合 `C(n,k) = n!/(k!(n-k)!)`、可重复组合 `C(n+k-1,k)`；圆排列 `(n-1)!`、重复元素排列 `n!/(c1!·c2!·…)`；错排 `D(n)=(n-1)(D(n-1)+D(n-2))`；卡特兰数 `C(2n,n)/(n+1)`。

## 常见坑：溢出、负数取模与浮点

**溢出**：C 的 `int` 通常 32 位，两个 `10^9` 相乘就超出范围，有符号溢出是未定义行为，无符号按 `2^32` 回绕。乘法前先转 `long long`：`1LL * a * b % MOD`；模乘接近 `10^18` 时用 `__int128`。**负数取模**：`-7 % 3 == -1`，需要非负余数写 `(x % m + m) % m`。**浮点误差**：`0.1 + 0.2 != 0.3`，比较用 `fabs(a - b) < 1e-9`。

| 行为 | Python | C |
| --- | --- | --- |
| 整数溢出 | 任意精度，不溢出 | 固定位宽，有符号溢出未定义 |
| 负数右移 | 算术右移 | 实现定义（gcc 算术右移） |
| 负数取模 | `-7 % 3 == 2` | `-7 % 3 == -1` |

::: danger
**C 的乘法先转型再乘。**`a * b % MOD` 中 a、b 都是 `int` 时乘法先溢出；写成 `(long long)a * b % MOD`。
:::

```c title="overflow.c"
#include <stdio.h>

int main(void) {
    int a = 1000000000, b = 1000000000;
    long long safe = 1LL * a * b % 1000000007LL;
    unsigned int wrapped = (unsigned int)a * (unsigned int)b;
    printf("%lld %u\n", safe, wrapped);
    printf("%d %d\n", -7 % 3, (-7 % 3 + 3) % 3);
    return 0;                         /* 49 1000000000 ; -1 2 */
}
```

## 小结

- C 的整数是固定位宽，有符号溢出未定义；补码下 `~x == -x - 1`，负数右移是实现定义。
- `x & -x` 取 lowbit，`x & (x - 1)` 去掉最低位的 1；异或可找唯一奇数次出现的数。
- 枚举子集用 `sub = (sub - 1) & mask`，所有掩码的子集总量是 `O(3^n)`。
- 快速幂用二进制拆分指数，`O(log b)`；矩阵快速幂把同一模板用于线性递推。
- 扩展欧几里得求 `a*x + b*y = gcd(a,b)`；逆元存在的前提是 `gcd(a,m)=1`。
- 埃氏筛 `O(n log log n)`，线性筛 `O(n)`；分解质因数试除到 `sqrt(n)`。
- 杨辉三角适合小 n，阶乘逆元适合素数模且 `n < p`，`n ≥ p` 时用卢卡斯定理。
- 容斥、鸽巢与计数模型先确认对象是否区分、顺序是否算不同，并注意取模与溢出。
