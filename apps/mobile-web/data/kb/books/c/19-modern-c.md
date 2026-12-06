C 标准从 1999 年到 2024 年跨了三个大版本，很多团队还停在 C99，代码里塞满 `#if __STDC_VERSION__` 和宏替代的「新特性」。C23 的改动跨度最大：`auto` 可以推断类型，`nullptr` 成了关键字，`constexpr` 进了语言，`typeof` 被标准化。

这一章按版本讲清楚「现在能写什么」，并给出可以直接抄进新项目模板的写法。所有示例都在 `gcc -std=c23 -Wall -Wextra` 下通过验证；平台差异单独标注。

## 时间线与 `__STDC_VERSION__`

| 版本 | 发布年份 | `__STDC_VERSION__` | 常用 `-std=` |
| --- | --- | --- | --- |
| C89 / C90 | 1989 / 1990 | 未定义（值 0） | `-std=c89` |
| C95 | 1995 | `199409L` | `-std=iso9899:199409` |
| C99 | 1999 | `199901L` | `-std=c99` |
| C11 | 2011 | `201112L` | `-std=c11` |
| C17 | 2018 | `201710L` | `-std=c17` |
| C23 | 2024 | `202311L` | `-std=c23`、`gnu23` |

```c title="version_check.c"
#include <stdio.h>

int main(void)
{
#if defined(__STDC_VERSION__)
    printf("__STDC_VERSION__ = %ldL\n", (long)__STDC_VERSION__);
#else
    puts("C89/C90: __STDC_VERSION__ 未定义");
#endif

#if __STDC_VERSION__ >= 202311L
    puts("C23 or later");
#elif __STDC_VERSION__ >= 201710L
    puts("C17");
#elif __STDC_VERSION__ >= 201112L
    puts("C11");
#elif __STDC_VERSION__ >= 199901L
    puts("C99");
#endif
    return 0;
}
```

::: note gnu23 与 c23 的区别
GCC 15 把默认值改成 `-std=gnu23`：语法按 C23，同时打开 GNU 扩展（`typeof`、语句表达式、`__attribute__`、`asm` 等）。写可移植代码用 `-std=c23`；Linux 内核等 GNU 项目用 `gnu23` 没问题，但要在 CI 里对 `c23` 也编一遍，否则扩展依赖会在换编译器时暴露。
:::

## C11：泛型、原子、线程

C11 的四个重要特性：`_Generic`（编译期按类型分派）、`_Static_assert`（编译期断言）、匿名结构体与联合、线程与原子。`<threads.h>` 的支持参差不齐：glibc 2.28 起提供完整实现，musl、macOS 不支持，MSVC 较新版本才补齐。

```c title="c11_generic.c"
#include <assert.h>
#include <stdatomic.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>

#define type_name(x) _Generic((x),            \
    int: "int",                               \
    unsigned: "unsigned",                     \
    long: "long",                             \
    double: "double",                         \
    char *: "char*",                          \
    const char *: "const char*",              \
    default: "other")

_Static_assert(sizeof(int64_t) == 8, "需要 64 位 int64_t");

struct vec3 {
    union {
        struct { double x, y, z; }; /* 匿名结构体 */
        double v[3];
    };
};

int main(void)
{
    int a = 1;
    double b = 2.0;
    char *s = "hi";
    const char *cs = "hi";
    printf("%s %s %s %s\n", type_name(a), type_name(b),
           type_name(s), type_name(cs));

    struct vec3 p = {.x = 1.0, .y = 2.0, .z = 3.0};
    printf("p.v[1] = %.1f\n", p.v[1]);

    _Atomic int counter = 0;
    atomic_fetch_add_explicit(&counter, 1, memory_order_relaxed);
    printf("counter = %d\n", atomic_load(&counter));
    return 0;
}
```

C11 还有 `aligned_alloc`（按指定对齐分配内存）与 `quick_exit`/`at_quick_exit`（跳过普通 `atexit` 与流刷新）。`aligned_alloc` 要求大小是对齐值的整数倍，否则行为未定义，这一点常被忽略；`posix_memalign` 没有这个限制。

```c title="c11_threads.c"
#include <stdio.h>
#include <threads.h>

static int worker(void *arg)
{
    int *value = arg;
    *value *= 2;
    return 0;
}

int main(void)
{
    int value = 21;
    thrd_t t;
    if (thrd_create(&t, worker, &value) != thrd_success) {
        puts("thrd_create failed");
        return 1;
    }
    int result = 0;
    if (thrd_join(t, &result) != thrd_success)
        return 1;
    printf("value = %d, thread result = %d\n", value, result);
    return 0;
}
```

`_Atomic` 的对象用 `atomic_*` 函数访问（或直接赋值/读取），不要和其他位运算混用；需要复合操作时用 `atomic_fetch_add`/`atomic_compare_exchange_strong`，不要先读再写。

## C17：基本没有新特性

C17（也叫 C18）主要是对 C11 的缺陷修正（defect reports），不引入新语法。`__STDC_VERSION__` 为 `201710L`，头文件与函数集合和 C11 相同（除少数实现层面的澄清）。可以理解为：C17 就是「C11 的补丁版」。

实际影响是：还在用 `-std=c11` 的项目升级到 `-std=c17` 基本零成本，却没有收益；想拿新特性必须上 C23。

## C23：跨度最大的一版

### `auto` 类型推断与 `typeof`

C23 把 `auto` 从「存储类说明符」改成「类型由初始化器推断」，类似 C++ 的 `auto`。它只能用于有初始化器的变量定义，且不能和其他类型说明符混用。`typeof`/`typeof_unqual` 从 GNU 扩展转为标准关键字：前者保留 `const`/`volatile` 限定，后者去掉。

```c title="c23_auto.c"
#include <stdio.h>
#include <stdlib.h>

struct point {
    int x, y;
};

#define ARRAY_LEN(a) (sizeof(a) / sizeof((a)[0]))

int main(void)
{
    auto n = 42;          /* int */
    auto d = 3.14;        /* double */
    auto p = (struct point){.x = 1, .y = 2};
    auto s = "hello";     /* char *，不是数组 */

    int arr[] = {3, 1, 4, 1, 5};
    typeof(arr) copy;     /* 类型是 int[5]，含 const 限定 */
    for (size_t i = 0; i < ARRAY_LEN(arr); ++i)
        copy[i] = arr[i] * 2;

    const int cst = 7;
    typeof(cst) still_const = 8;        /* const int */
    typeof_unqual(cst) plain = 9;       /* int，可写 */
    plain += 1;

    /* 复合字面量配合 auto：结果仍是数组，sizeof 是 3 */
    auto word = (char[]){'h', 'i', '\0'};
    printf("word=%s sizeof=%zu\n", word, sizeof word);
    printf("n=%d d=%.2f s=%s copy1=%d c=%d\n",
           n, d, s, copy[1], still_const);
    printf("p=(%d,%d) arr_len=%zu plain=%d\n",
           p.x, p.y, ARRAY_LEN(arr), plain);
    return 0;
}
```

坑在这里：`auto s = "hello"` 的 `s` 是指针，`sizeof s` 是 8 而不是 6；想要数组就写 `char s[] = "hello";`，或用复合字面量 `auto w = (char[]){'h','i','\0'};`，此时 `w` 的类型是 `char[3]`。`typeof(arr)` 展开成 `int[5]` 仍是数组，赋值 `copy = arr` 不合法，只能逐个元素复制。

### `nullptr` 与 `nullptr_t`

C23 引入关键字 `nullptr`（类型为 `nullptr_t`，定义在 `<stddef.h>`），可以隐式转换为任意指针类型的空指针。它比 `NULL` 好在：`NULL` 可能是 `0` 或 `((void *)0)`，传给可变参数函数时类型不确定，`nullptr` 是唯一的空指针常量类型。

```c title="c23_nullptr.c"
#include <stdbool.h>
#include <stddef.h>
#include <stdio.h>
#include <string.h>

static const char *describe(const char *s)
{
    return s == nullptr ? "(null)" : s;
}

int main(void)
{
    const char *p = nullptr;
    if (p == nullptr)
        puts("p is null");

    bool same = (p == nullptr);
    printf("%d\n", (int)same);
    printf("sizeof p = %zu\n", sizeof p);
    printf("%s\n", describe(p));
    printf("%s\n", describe("ok"));
    printf("%d\n", (int)(p == NULL));  /* 兼容，但新代码别混用 */
    (void)strlen(describe("ok"));
    return 0;
}
```

`nullptr` 能当整型用（转换后是 0），但不是 `int` 类型的常量：`switch (nullptr)` 不合法；`memcpy(dst, nullptr, 0)` 是合法且有用的。兼容旧代码时混用 `NULL` 与 `nullptr` 会触发 `-Wnull-conversion` 一类的警告，统一用 `nullptr` 最省心。`stddef.h` 里声明 `nullptr_t` 的版本（glibc 2.39 起）很少，`sizeof(nullptr_t)` 在新编译器上未必能编过，取指针大小用 `sizeof p` 更稳。

### `constexpr` 与 `enum` 的底层类型

`constexpr` 声明的是编译期常量表达式，可以用于数组大小、`case` 标签与 `static_assert`。与 `const` 的区别：`const` 只是"只读"，值仍可能在运行期确定（例如来自函数参数），不能用于要求常量表达式的场合。

```c title="c23_constexpr_enum.c"
#include <stdio.h>

constexpr int kMaxLen = 16;
constexpr size_t kLimit = kMaxLen * 2;

enum color : unsigned char { RED = 1, GREEN = 2, BLUE = 4 };
enum big : long long { BIG_ONE = 1, BIG_MAX = 0x7FFFFFFFFFFFFFFFLL };

int main(void)
{
    char buf[kMaxLen];
    (void)buf;
    static_assert(kLimit == 32);

    printf("enum color size = %zu\n", sizeof(enum color));
    printf("enum big size   = %zu\n", sizeof(enum big));
    printf("GREEN = %d\n", (int)GREEN);

    switch (GREEN) {
    case BLUE:
        puts("blue");
        break;
    case GREEN:
        puts("green");
        break;
    default:
        break;
    }
    return 0;
}
```

`enum` 的底层类型在 C23 前由实现决定；指定后，`sizeof` 与符号性都确定下来，二进制序列化与 `switch` 的行为也就可复现。

### `= {}` 空初始化与 `[[attributes]]`

C23 允许 `T x = {};` 把对象全部零初始化，包括数组、结构体与联合，不必再写 `{0}` 或 `{{{0}}}`。属性使用双层方括号，位置在声明处或函数后。GCC 15 / Clang 20 支持 `[[nodiscard]]`、`[[fallthrough]]`、`[[maybe_unused]]`、`[[deprecated]]`、`[[noreturn]]`、`[[unsequenced]]`、`[[reproducible]]`。

```c title="c23_attrs.c"
#include <stdio.h>

struct buf {
    char data[16];
    size_t len;
};

[[nodiscard]] static int parse(const char *s, int *out)
{
    if (s == nullptr || out == nullptr)
        return -1;
    *out = 0;
    for (const char *p = s; *p >= '0' && *p <= '9'; ++p)
        *out = *out * 10 + (*p - '0');
    return 0;
}

int main(void)
{
    struct buf b = {};                 /* 全零 */
    int v = 0;
    int rc = parse("123", &v);

    if (rc == -1) {
        puts("bad input");
        return 1;
    }
    printf("rc=%d v=%d len=%zu\n", rc, v, b.len);
    return 0;
}
```

`[[maybe_unused]]` 的典型用法是常量或参数在某些编译配置下不被使用；`[[fallthrough]]` 只在确实要穿透到下一个 `case` 时使用，写在两条语句之间。

::: warn `[[fallthrough]]` 的写法
`[[fallthrough]];` 的标准位置是「上一条语句之后、下一个 `case` 标签之前」的独立一行。贴进 `case` 标签里或写在标签之前，GCC 15 可能报出属性位置相关错误，遇到时先把它挪到独立行。
:::

### `bool`/`true`/`false` 成为关键字

C23 把三个名字变成关键字，不再依赖 `<stdbool.h>` 的宏；该头文件保留，内容为 `#define __bool_true_false_are_defined 1`（或空），因此旧代码仍能编译。注意这会与用户自己定义的 `bool`/`true` 宏冲突，升级旧代码时要先 `grep` 这些标识符。

### `_BitInt(N)`、`%b`、`<stdbit.h>`、`<stdckdint.h>`

C23 引入定宽位整数 `_BitInt(N)`（N 从 2 到 `BITINT_MAXWIDTH`，GCC 默认上限 65535），适合 24 位硬件寄存器、128 位哈希等场景。`printf` 增加 `%b`/`%B` 二进制格式与 `%wN`/`%wfN` 位宽格式。

```c title="c23_bits.c"
#include <stdio.h>

int main(void)
{
    unsigned _BitInt(24) reg = 0;
    reg = (unsigned _BitInt(24))0xABCDEF;
    reg = reg << 4;          /* 仍按 24 位回绕 */
    printf("reg = 0x%06x (size %zu)\n", (unsigned)reg, sizeof reg);

    printf("bin = %b\n", 0x2Du);
    printf("bin = %#B\n", 0x2Du);
    _BitInt(128) acc = 1;
    for (int i = 0; i < 100; ++i)
        acc *= 3;
    printf("3^100 fits in %zu bytes\n", sizeof acc);
    return 0;
}
```

`<stdbit.h>` 提供 `stdc_count_ones`、`stdc_count_zeros`、`stdc_leading_zeros`、`stdc_trailing_zeros`、`stdc_bit_width`、`stdc_bit_floor`、`stdc_bit_ceil` 等；`<stdckdint.h>` 提供 `ckd_add`/`ckd_sub`/`ckd_mul`，返回非 0 表示溢出，结果写进第一个参数。

```c title="c23_overflow.c"
#include <limits.h>
#include <stdckdint.h>
#include <stdio.h>

int main(void)
{
    int r = 0;
    if (ckd_add(&r, INT_MAX, 1)) {
        puts("overflow detected");
    } else {
        printf("r = %d\n", r);
    }

    unsigned long long m = 0;
    if (ckd_mul(&m, 1ULL << 40, 1ULL << 40)) {
        puts("mul overflow");
    } else {
        printf("m = %llu\n", m);
    }
    return 0;
}
```

`stdc_*` 与 `ckd_*` 都是写成宏的函数式接口，实参被求值一次；`<stdbit.h>` 在部分 libc 上仍未提供，使用前用 `#if __has_include(<stdbit.h>)` 探测并准备后备实现。

### `strdup`/`strndup` 进标准、二进制字面量与数字分隔符

C23 把 POSIX 的 `strdup`/`strndup` 纳入 `<string.h>`（返回 `malloc` 出来的副本）。字面量新增 `0b1010` 二进制写法，以及 `'` 作为数字分隔符（C++14 早已有之）。

```c title="c23_literals.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

int main(void)
{
    char *copy = strdup("legacy name");
    if (copy == nullptr)
        return 1;
    printf("copy = %s\n", copy);
    free(copy);

    int mask = 0b1010'1010;
    long big = 1'000'000;
    unsigned long long hash = 0xDEAD'BEEF'CAFE'BABEULL;
    printf("mask=0x%02x big=%ld hash=%016llx\n",
           (unsigned)mask, big, hash);

    printf("u8 bytes = %zu\n", strlen((const char *)u8"中文"));
    return 0;
}
```

`u8"..."` 在 C23 前是 `char` 数组，C23 起类型变为 `char8_t[]`（C23 把 `char8_t` 定义为 `unsigned char`）。直接 `const char *p = u8"..."` 在 C23 下会报类型不兼容，迁移时这一处要加 `(const char *)` 显式转换；旧版 libc 的 `<uchar.h>` 也可能还没定义 `char8_t`，先编译确认再决定是否直接转换。

## 新代码模板

```c title="template.c"
/* template.c —— C23 单文件程序模板
 * 编译: gcc -std=c23 -Wall -Wextra -Wpedantic -O2 template.c
 */
#include <errno.h>
#include <stdckdint.h>
#include <stddef.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#define ARRAY_LEN(a) (sizeof(a) / sizeof((a)[0]))

static_assert(sizeof(int) >= 4, "需要至少 32 位 int");
static_assert(ARRAY_LEN(((char[8]){0})) == 8, "ARRAY_LEN 宏失效");

[[nodiscard]] static int parse_args(int argc, char **argv)
{
    if (argc < 2)
        return -1;
    long count = 0;
    char *end = nullptr;
    errno = 0;
    count = strtol(argv[1], &end, 10);
    if (errno == ERANGE || end == argv[1] || *end != '\0')
        return -1;
    int n = 0;
    if (ckd_mul(&n, (int)count, 2))
        return -2;
    return n;
}

int main(int argc, char **argv)
{
    int n = parse_args(argc, argv);
    if (n < 0) {
        fprintf(stderr, "usage: %s NUMBER\n", argv[0]);
        return EXIT_FAILURE;
    }
    printf("2 * N = %d\n", n);
    return EXIT_SUCCESS;
}
```

模板要点：`[[nodiscard]]` 标在返回错误码的函数上；`static_assert` 一条验证平台假设、一条验证宏正确性；`nullptr`、`= {}`、`ckd_mul` 覆盖了最容易出错的几类写法。

## 从 C99 迁移到 C23

| 旧写法（C99） | 新写法（C23） | 注意 |
| --- | --- | --- |
| `#include <stdbool.h>` + `bool` | 直接用 `bool`/`true`/`false` | 删除自定义的 `bool` 宏 |
| `T x = {0};` | `T x = {};` | 数组与联合也适用 |
| `NULL` | `nullptr` | 混合使用可能有警告 |
| `#define MAX 16` | `constexpr int MAX = 16;` | 需要常量表达式的位置才能用 |
| GNU `__typeof__` | `typeof` / `typeof_unqual` | 去掉 `__` 前缀更可移植 |
| `__attribute__((warn_unused_result))` | `[[nodiscard]]` | 优先用标准属性 |
| 手写溢出检查 | `ckd_add`/`ckd_mul` | 需要 libc 提供 `<stdckdint.h>` |
| 手写位计数 | `stdc_count_ones` 等 | 需要 `<stdbit.h>` |
| `char *p = u8"..."` | `const char *p = (const char *)u8"..."` | `u8` 字面量类型变成 `char8_t[]` |
| `fprintf(f, "%d", sizeof x)` | `printf("%zu", sizeof x)` | C99 起就有，迁移时一并修 |
| `atoi` | `strtol` + `errno` | 与版本无关，但迁移期一并修 |

编译器支持现状（2026 年）：GCC 15 默认 `-std=gnu23`，`auto`、`nullptr`、`constexpr`、`typeof`、`enum` 底层类型、`[[attributes]]`、`0b` 与 `'` 均可用；Clang 20 对 C23 语言特性的覆盖接近完整，`_BitInt` 在部分位宽上仍有限制；MSVC 对 `nullptr`、`constexpr`、`typeof` 的支持不完全，`_BitInt` 尚未提供。跨平台代码在 CI 里至少跑 GCC 与 Clang 两套 `-std=c23 -Wpedantic`。

::: key 升级策略
1. 先打开 `-std=c23 -Wpedantic` 观察报错，不要一次改完。
2. 把自定义的 `bool`/`true`/`false` 宏与 `NULL` 用法找出来，逐个换成关键字与 `nullptr`。
3. 能力检测用 `__has_include` 包住 `<stdbit.h>`、`<stdckdint.h>`，给旧 libc 留后备。
4. 团队内部统一 `= {}` 与 `[[nodiscard]]` 的用法，写进代码规范。
:::

## 小结

- 版本号用 `__STDC_VERSION__` 判断：C11 是 `201112L`、C17 是 `201710L`、C23 是 `202311L`。
- C11 带来 `_Generic`、`_Static_assert`、匿名结构体、`_Atomic`、`<threads.h>`、`aligned_alloc`、`quick_exit`。
- C17 基本只有缺陷修复，升级无收益；想要新特性必须上 C23。
- C23 的 `auto`、`constexpr`、`typeof`、`nullptr`、`= {}`、`enum` 底层类型、`[[attributes]]` 让代码更短、更安全。
- `bool`/`true`/`false` 成为关键字，`<stdbool.h>` 保留仅为兼容；`strdup`/`strndup` 进入标准。
- `_BitInt(N)`、`%b`、`0b` 字面量、`'` 分隔符、`<stdbit.h>`、`<stdckdint.h>` 解决位运算与溢出检测的常见手写代码。
- 迁移时优先清理自定义的 `bool`/`NULL` 宏，能力检测用 `__has_include`，CI 覆盖 GCC 与 Clang 的 `-std=c23 -Wpedantic`。
