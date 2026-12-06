## 类型不是标签，是契约

同一个 `int`，在 8 位单片机上 16 位，在 64 位 Linux 上 32 位；同一个 `long`，Windows 上 32 位，Linux 上 64 位。标准只规定了**最小宽度**和**相对大小**（`sizeof(char) == 1 <= sizeof(short) <= sizeof(int) <= sizeof(long) <= sizeof(long long)`），没规定每一档到底几位。所以「int 是 4 字节」是平台事实，不是语言事实。

坑在这里：编译器只保证「你写的类型在目标平台上至少这么宽」。想把 `int` 当固定 32 位用，一换到嵌入式工具链就会错位——指针被截断、协议字段对不上、文件格式读错，而且错得毫无提示。

::: key 三条铁律
数值宽度可移植，用 `<stdint.h>` 的 `int32_t`/`uint64_t`；长度与下标用 `size_t`；指针差用 `ptrdiff_t`。别在跨平台的公共头里裸写 `int` 表示「4 字节」。
:::

### 基本类型一览

| 类型 | 最小值 | 64 位 Linux 常见位宽 | 典型用途 |
| --- | --- | --- | --- |
| `char` | 8 位 | 8 | 字节与字符（是否为有符号由实现决定） |
| `short` | 16 位 | 16 | 省内存的小整数 |
| `int` | 16 位 | 32 | 默认的整数运算类型 |
| `long` | 32 位 | 64 | 与指针等宽（LP64 平台） |
| `long long` | 64 位 | 64 | 可移植的大整数 |
| `float` | 6 位有效数字 | 32 | 精度要求低的浮点 |
| `double` | 10 位有效数字 | 64 | 默认浮点运算类型 |
| `long double` | 不低于 double | 80 或 128 | 高精度计算（平台差异极大） |
| `_Bool` / `bool` | 0 或 1 | 8 | 布尔值 |

`long double` 在 x86 上是 80 位扩展精度（占 16 字节），在 ARM 上通常就是 `double`，在部分平台是 `__float128`。它的大小、精度、调用约定都不统一，写进跨平台代码前先有测试。

`char` 是否有符号由实现决定（ARM 上多为无符号，x86 上多为有符号）。读单个字节用 `unsigned char` 或 `char` 加显式转换；要区分有符号、无符号的字符类型时，C 提供了 `signed char` 和 `unsigned char` 两个独立的类型。

```c title="types.c"
#include <stddef.h>
#include <stdint.h>
#include <stdio.h>

int main(void)
{
    printf("int        %zu\n", sizeof(int));
    printf("long       %zu\n", sizeof(long));
    printf("pointer    %zu\n", sizeof(void *));
    printf("size_t     %zu\n", sizeof(size_t));
    printf("int32_t    %zu\n", sizeof(int32_t));
    printf("bool       %zu\n", sizeof(_Bool));
    printf("long double %zu\n", sizeof(long double));
    return 0;
}
```

同一段程序在两种 64 位 ABI 下的结果：

| 类型 | LP64（Linux、macOS） | LLP64（Windows） |
| --- | --- | --- |
| `int` | 32 位 | 32 位 |
| `long` | 64 位 | 32 位 |
| `long long` | 64 位 | 64 位 |
| `void *` | 64 位 | 64 位 |
| `long double` | 80 位（占 16 字节） | 64 位 |

`size_t` 是无符号类型，`ptrdiff_t` 是有符号类型，二者都宽到足以装下任意对象的大小或两个指针之差，注意都带 `_t` 后缀。用 `%zu` 打印 `size_t`，用 `%td` 打印 `ptrdiff_t`——用 `%d` 打印它们属于格式与参数不匹配的未定义行为（undefined behavior）。

### 有符号、无符号与隐式转换

C 的算术运算有一套「够用就好」的规则：任何小于 `int` 的整数先做**整数提升**（integer promotion），`int` 与 `unsigned int` 混合时 `int` 转成 `unsigned int`，再逐级往更宽的类型「整型转换等级」靠近。转换发生在比较、算术、赋值和函数调用的瞬间，多数时候你察觉不到，偶尔它会静默地把负数变成天文数字。

```c title="unsigned-trap.c"
#include <stdio.h>

int main(void)
{
    if (-1 < 0u)
        puts("-1 小于 0u");
    else
        puts("-1 不小于 0u");   /* 实际走这条分支 */

    unsigned int n = 5;
    if (n - 10 > 0)             /* 5u - 10 回绕成 4294967291 */
        printf("n - 10 大于 0：%u\n", n - 10);
    return 0;
}
```

`-1 < 0u` 为假，是 C 最常见、也最难靠肉眼发现的坑：`-1` 被转成 `UINT_MAX`。反过来 `n - 10` 也不是 `-5`，而是回绕后的巨大正数。

循环里最常见的写法错误是「倒序遍历却用 `unsigned`」：

```c title="reverse-loop.c"
#include <stdio.h>

int main(void)
{
    int a[5] = {1, 2, 3, 4, 5};

    for (size_t i = 4; i >= 0; i--)   /* 错：i 减到 0 再减就回绕 */
        printf("%d\n", a[i]);

    for (size_t i = 5; i-- > 0;)      /* 对：先用后减，减到 0 时结束 */
        printf("%d\n", a[i]);
    return 0;
}
```

第一行在 `i == 0` 时看起来还在工作，下一次 `i--` 变成 `SIZE_MAX`，`a[i]` 直接越界读。正确写法是 `for (size_t i = 5; i-- > 0;)` 或干脆用有符号的 `ptrdiff_t`。

::: warn 编译器帮不了你
`-Wall -Wextra` 能抓到一部分常量情形，例如直接写 `-1 < 0u`，但抓不到变量经运算才变成无符号的情形。开 `-Wsign-compare` 并把它当错误处理，比事后 debug 便宜得多。
:::

### 整数溢出：有符号是 UB，无符号是回绕

有符号整数溢出是未定义行为（UB）。编译器可以假定它永不发生，于是删掉你写的检查、把循环变量优化成无限循环——这不是 bug，是标准允许的推理。

```c title="overflow.c"
#include <stdckdint.h>
#include <stdio.h>

int main(void)
{
    int a = 2147483647;
    int r;

    if (ckd_add(&r, a, 1))
        puts("加法溢出，r 的值不可用");
    else
        printf("结果 %d\n", r);

    /* C23 的 __builtin_add_overflow 系由编译器提供，
       标准接口是 <stdckdint.h> 的 ckd_add / ckd_sub / ckd_mul */
    long long big = 0;
    if (__builtin_mul_overflow((long long)a, 1000LL, &big))
        puts("乘法溢出");
    return 0;
}
```

`<stdckdint.h>` 是 C23 新增的，提供 `ckd_add`、`ckd_sub`、`ckd_mul` 三个「带溢出检测的算术」宏，全部通过 `bool` 返回值报告是否溢出。GCC 15 与 Clang 20 在 `-std=c23` 下都已实现。

没有 C23 时手写检测也不难，关键是**在运算之前用减法或除法判断**，而不是算完再看：

```c title="handwritten.c"
#include <limits.h>
#include <stdio.h>

/* 把 a + b 写进 *out，溢出返回 1 */
int safe_add(int a, int b, int *out)
{
    if ((b > 0 && a > INT_MAX - b) || (b < 0 && a < INT_MIN - b))
        return 1;
    *out = a + b;
    return 0;
}

int main(void)
{
    int r;
    if (!safe_add(INT_MAX, 1, &r))
        printf("%d\n", r);
    else
        puts("溢出");
    return 0;
}
```

无符号类型不产生 UB，而是按 `2^N` 取模回绕，标准明确规定了这一行为。哈希、校验和、伪随机数都依赖这一点；但把回绕当成「近似有符号运算」用就会出错。

### 字面量与常量

字面量的「坑」大多出在进制前缀和后缀上。`010` 是八进制，等于十进制 8；`08` 甚至无法编译，因为八进制没有数字 8。新手复制粘贴 IP 地址、端口号、权限位时最容易踩到。

```c title="literals.c"
#include <stdio.h>

int main(void)
{
    int oct = 010;          /* 8，不是 10 */
    int hex = 0x1F;         /* 31 */
    int bin = 0b1010;       /* 10，C23 起为标准写法 */
    long big = 1000000L;    /* 至少 long 宽 */
    unsigned u = 42u;
    double d = 3.5e3;       /* 3500.0 */
    float f = 1.5f;         /* 别漏 f：1.5 默认是 double */
    int sep = 1'000'000;    /* 数字分隔符，C23 起 */

    char nl = '\n';         /* 一个字节，值 10 */
    const char *s = "\n";   /* 两个字节，内容 10 和 0 */

    printf("%d %d %d %d %d\n", oct, hex, bin, sep, (int)d);
    printf("%zu %zu\n", sizeof(nl), sizeof(s));
    printf("%ld %d\n", big + (long)u, (int)f);
    return 0;
}
```

`'\n'` 是 1 个 `char`，`"\n"` 是 2 个 `char`：后者是字符串字面量，隐含结尾的 `'\0'`。把两者混用是 `strlen` 结果差一、`switch` 匹配不到的常见原因。

相邻字符串字面量会被编译器拼接，这是写长文本、跨行 `printf` 的标准手法，而且拼接发生在**预处理之后、解析之前**，与宏无关：

```c title="concat.c"
#include <stdio.h>

#define NAME "handbook"

int main(void)
{
    const char *msg = "C 语言"
                      "学习手册 "
                      NAME;
    puts(msg);
    return 0;
}
```

`const` 量是真正的对象：有类型、可被 `sizeof`、可被调试器看到，只是不能通过这个名字修改。`#define` 只是文本替换，没有类型、没有作用域、没有调试信息，还可能重复求值。写常量时优先 `const` 或 `enum`；`#define` 留给需要预处理期判断的场合。

```c title="const-vs-macro.c"
#include <stddef.h>
#include <stdio.h>

#define MAX_LEN 128              /* 文本替换，无类型 */
const size_t max_name = 32;      /* 有类型的常量对象 */

int main(void)
{
    char buf[MAX_LEN];           /* 定长数组要求常量表达式 */
    int arr[max_name];           /* 错：约束违例 */
    int n = sizeof(buf) / sizeof(buf[0]);
    printf("%d %zu\n", n, max_name);
    return 0;
}
```

常数表达式用于静态初始化、数组大小、`case` 标签、位域宽度等场合。`#define` 可以无条件用于这些位置；`const` 在 C 中不一定能（部分实现允许，但那不是可移植保证）。C23 的 `constexpr` 提供了类型安全的编译期常量，详见第 19 章。

### 运算符：只记住容易错的几组

C 有 15 级优先级，全背下来没有意义；真正会咬人的是下面几组，混合出现时**直接加括号**。

| 写法 | 实际解析 | 意图 |
| --- | --- | --- |
| `1 << 2 + 3` | `1 << (2 + 3)` = 32 | 加法高于移位 |
| `& 0xF0 == 0x10` | `& (0xF0 == 0x10)` = `& 0` | 比较高于按位与 |
| `*p++` | `*(p++)` | 先取指针值再自增 |
| `*p & 0xF` | `(*p) & 0xF`（对） | 一元高于二元 |
| `a = b = 0` | `a = (b = 0)` | 赋值右结合 |
| `x & y == 0` | `x & (y == 0)` | 比较高于按位与 |

优先级表里最容易记错的一行：**移位 `<<` `>>` 的优先级低于加减、高于关系比较；`&` 低于 `==`**。凡是一行里同时出现位运算和比较，一律加括号。

`&&` 和 `||` 是短路求值：`p != NULL && p->x > 0` 之所以安全，是因为左边为假时右边根本不会被求值。`&` 和 `|` **没有**短路语义，用 `&` 代替 `&&` 会把两个分支都算一遍。

```c title="short-circuit.c"
#include <stddef.h>
#include <stdio.h>

struct node { int value; };

static int visit(const struct node *p)
{
    if (p != NULL && p->value > 0)   /* 顺序不能反 */
        return p->value;
    return 0;
}

int main(void)
{
    int a = 0, b = 0;
    (void)(a && b++);               /* b 不会自增 */
    (void)(a & b++);                /* b 会自增 */
    printf("%d\n", b);
    printf("%d\n", visit(NULL));
    return 0;
}
```

逗号运算符 `,` 从左到右求值，结果是最后一个表达式的值，常用于 `for` 的更新部分。它和函数参数分隔符是两个不同的东西：`f((a, b))` 传给 `f` 的是一个参数，值为 `b`。

`sizeof` 作用于类型名时求值会执行，作用于对象或表达式时不求值。下面这段 `i++` 不会发生，但 `sizeof(i)` 编译期为 `sizeof(int)`，所以结果是 4（或平台上的其他值）。

```c title="sizeof-noval.c"
#include <stdio.h>

int main(void)
{
    int i = 0;
    size_t s = sizeof(i++);
    printf("i = %d, s = %zu\n", i, s);   /* i 仍是 0 */
    return 0;
}
```

`sizeof` 对变长数组（VLA）例外：其操作数会求值。这一点在 `int n = f(); int a[n]; sizeof(a);` 中才会出现，普通定长数组无此问题。

三元运算符 `?:` 的坑在于类型转换：`(a > b) ? a : b` 两个分支类型不同时会做**通常算术转换**，结果类型由两边共同决定。

```c title="ternary.c"
#include <stdio.h>

int main(void)
{
    int a = -1;
    unsigned b = 1u;
    printf("%u\n", a < b ? a : b);   /* 两个分支都变成 unsigned */
    return 0;
}
```

`a` 是 `-1`，可它先被转成 `unsigned int` 再与 `b` 比较，`4294967295 < 1` 为假，输出的是 `b` 还是 `a` 取决于你打算比较什么——反正不是你想的那个。

### 隐式转换与强制转换

赋值、传参、返回值都会做**隐式转换**：窄类型向宽类型安全，宽向窄是截断，浮点与整数之间的转换会丢精度。截断本身在 C 里是良定义的：无符号取模，有符号要么实现定义、要么 UB，具体看目标类型。

```c title="convert.c"
#include <stdio.h>

int main(void)
{
    double d = 3.99;
    int i = d;                  /* 截断为 3，向零取整 */
    unsigned char c = 300;      /* 300 % 256 = 44 */
    int neg = -1;
    unsigned u = (unsigned)neg; /* 4294967295，在位模式上定义良好 */

    printf("%d %u %u\n", i, c, u);
    printf("%d\n", 7 / 2);      /* 3：整数除法向零截断 */
    printf("%d\n", -7 / 2);     /* -3 */
    printf("%d\n", -7 % 2);     /* -1：余数符号跟随被除数 */
    printf("%d\n", 7 % -2);     /* 1 */
    return 0;
}
```

整数除法向零截断，取模结果的符号跟随被除数，与数学上的「取模」不同——`-7 % 2` 是 `-1`，不是 `1`。做循环下标、哈希桶、环形缓冲区索引时，务必先把被除数归一化到非负。

浮点数不该用 `==` 比较。`0.1 + 0.2 != 0.3` 是二进制表示无法精确表达十进制小数导致的，正确做法是与容差比较或改用整数缩放：

```c title="float-cmp.c"
#include <math.h>
#include <stdio.h>

static int nearly_equal(double a, double b, double eps)
{
    return fabs(a - b) <= eps;
}

int main(void)
{
    double x = 0.1 + 0.2;
    if (x == 0.3)
        puts("相等");
    else
        puts("不相等");
    printf("%d\n", nearly_equal(x, 0.3, 1e-9));
    return 0;
}
```

::: warn 强制转换不是万能药
`(int)d` 不会检查值域，`(char*)p` 也不会检查布局。强制转换只是让编译器闭嘴，语义是否成立由你负责。能用转换函数、`static_cast` 式封装（C 里靠宏或内联函数）表达的，就别用裸 cast。
:::

### 位运算

位运算的语法简单，语义却处处有平台依赖。先看一组常用操作：

```c title="bits.c"
#include <stdio.h>

#define BIT(n) (1u << (n))

int main(void)
{
    unsigned flags = 0;

    flags |= BIT(2);            /* 置位： 0b100 */
    flags &= ~BIT(2);           /* 清零： 0b000 */
    flags ^= BIT(0);            /* 取反某位 */
    int isset = (flags & BIT(0)) != 0;

    printf("%u %d\n", flags, isset);
    printf("%u\n", 0xFFFFFFFFu << 4);   /* 回绕后的值 */
    return 0;
}
```

`~` 的结果取决于操作数的类型：`~0` 是 `-1`，`~0u` 是 `UINT_MAX`。写掩码时统一用无符号类型和 `u` 后缀，能省掉一半的符号问题。

两个真正的 UB 陷阱：

- **移位数超宽或为负**：`x << 32`（`int` 只有 32 位）是 UB，`x << -1` 也是 UB。C23 之前左移负数或溢出也是 UB，C23 把「左移结果落到有符号类型不可表示范围」仍然算 UB，只有放进无符号类型才定义良好。
- **`>>` 对负数**：有符号右移是**实现定义**（implementation-defined），可能是算术右移（补符号位），也可能是逻辑右移（补 0）。想拿到确定行为，先转 `unsigned` 再移，或用手写的算术右移。

```c title="shift.c"
#include <stdio.h>
#include <limits.h>

static int asr_shift(int value, unsigned n)
{
    /* 不依赖 >> 对负数的行为：拆成正负数分别处理 */
    if (value >= 0)
        return value >> n;
    return ~((~value) >> n);
}

int main(void)
{
    unsigned u = 0x80000000u;
    printf("%u\n", u >> 1);          /* 逻辑右移：0x40000000 */
    printf("%d\n", asr_shift(-8, 2)); /* -2 */
    printf("%d %d\n", INT_MAX, INT_MIN);
    return 0;
}
```

填充结构体、序列化协议、加密算法时，右移是最容易写出「本机对、换机器错」的地方之一。判断符号位用 `x < 0` 或 `(unsigned)x >> 31`，别对负数直接 `>>`。

C23 还引入了 `_BitInt(N)`：宽度由你指定的整数类型，`unsigned _BitInt(7)` 就是 7 位。它在固定宽度的协议字段、位域替代、加密大整数等场景有用，GCC 15 与 Clang 20 均已支持。正常业务代码里用 `int32_t` 一类的固定宽度类型就够了，第 19 章会展开。

### 存储期与作用域预告

类型决定「有多宽」，存储类决定「活多久、在哪儿可见」。C 有四种存储期（storage duration）：自动（auto）、静态（static）、动态（allocated）、线程（thread）。`static` 一个关键字在三个位置有三种含义：文件作用域的 `static` 是内部链接，函数内的 `static` 是持久化局部变量，参数位置的 `static`（数组参数）只是告诉编译器「至少有这么多元素」。

这些细节与流程控制、函数结合得更紧，放在下一章展开。这里只需记住：写在函数里的变量默认「活到函数返回」，写在文件作用域的变量默认「活到程序结束」，而 `malloc` 出来的对象活到你 `free` 为止——三者的生命周期完全由存储期决定，与类型无关。

## 小结

- 标准只规定最小宽度，`sizeof(int)`、`sizeof(long)`、`long double` 的格式都因平台而异；固定宽度整数用 `<stdint.h>`，长度用 `size_t`（`%zu`），指针差用 `ptrdiff_t`（`%td`）。
- 有符号与无符号混合时 `int` 会被转成 `unsigned int`，`-1 < 0u` 为假；倒序遍历不要用无符号下标。
- 有符号溢出是未定义行为，编译器可以据此优化；无符号溢出是定义良好的模运算。C23 用 `<stdckdint.h>` 的 `ckd_add` 等做带检查的算术。
- 字面量注意前缀与后缀：`010` 是八进制，`1.5f` 才是 `float`，`'\n'` 与 `"\n"` 长度差一；相邻字符串字面量会自动拼接。
- 运算符里最危险的是「位运算混比较」：`x & 0xF0 == 0` 实际是 `x & (0xF0 == 0)`；`&&`/`||` 短路，`&`/`|` 不短路；`sizeof` 对表达式不求值。
- 整数除法向零截断、余数符号跟随被除数；浮点不要用 `==` 比较。
- 移位数越界是 UB，负数的 `>>` 是实现定义行为；掩码统一用无符号类型，判断符号位别靠右移负数。
- 类型之外还要看存储类：自动、静态、动态、线程四种存储期决定变量的生命周期，下一章详细展开。
