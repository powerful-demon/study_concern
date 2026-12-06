标准库不是"能用就行"的集合，而是一份按版本冻结的契约：写了 `#include <threads.h>` 就要求 C11 以上的环境，用了 `%b` 就要求 C23 的 libc。查表时最常见的困惑是「这个函数哪个版本加的」「这行代码为什么在朋友的机器上编译不过」。

这张全景表按头文件组织，每个条目给出「一句话用途 + 最常用函数 + 引入的标准版本」。时间线：C89/C90 → C99 → C11 → C17（缺陷修复）→ C23。

## 头文件总表

| 头文件 | 用途 | 最常用函数 | 版本 |
| --- | --- | --- | --- |
| `<assert.h>` | 调试断言 | `assert` | C89 |
| `<complex.h>` | 复数运算 | `cabs`、`cexp` | C99 |
| `<ctype.h>` | 字符分类与转换 | `isdigit`、`toupper` | C89 |
| `<errno.h>` | 错误码 | `errno`、`strerror` | C89 |
| `<fenv.h>` | 浮点环境与舍入模式 | `fesetround` | C99 |
| `<float.h>` | 浮点类型极限 | `FLT_EPSILON` | C89 |
| `<inttypes.h>` | 定宽整数格式化宏 | `PRId64`、`SCNu32` | C99 |
| `<iso646.h>` | 替代运算符宏 | `and`、`not` | C89 修订 1 |
| `<limits.h>` | 整数类型极限 | `INT_MAX`、`CHAR_BIT` | C89 |
| `<locale.h>` | 区域设置 | `setlocale`、`strftime` 相关 | C89 |
| `<math.h>` | 数学函数 | `sqrt`、`pow`、`fabs` | C89 |
| `<setjmp.h>` | 非局部跳转 | `setjmp`、`longjmp` | C89 |
| `<signal.h>` | 信号处理 | `signal`、`raise` | C89 |
| `<stdalign.h>` | 对齐宏（C23 起为兼容头） | `alignas`、`alignof` | C11 |
| `<stdarg.h>` | 可变参数 | `va_start`、`va_arg` | C89 |
| `<stdatomic.h>` | 原子类型与操作 | `atomic_fetch_add` | C11 |
| `<stdbit.h>` | 位操作 | `stdc_count_ones` | C23 |
| `<stdbool.h>` | 布尔（C23 起为兼容头） | `bool`、`true` | C99 |
| `<stdckdint.h>` | 带溢出检查的整数运算 | `ckd_add`、`ckd_mul` | C23 |
| `<stddef.h>` | 基础类型与宏 | `size_t`、`offsetof` | C89 |
| `<stdint.h>` | 定宽整数类型 | `int64_t`、`INT64_MAX` | C99 |
| `<stdio.h>` | 流式输入输出 | `printf`、`fopen`、`fread` | C89 |
| `<stdlib.h>` | 通用工具 | `malloc`、`strtol`、`qsort` | C89 |
| `<stdnoreturn.h>` | `noreturn` 宏（C23 起为兼容头） | `noreturn` | C11 |
| `<string.h>` | 字符串与内存块 | `memcpy`、`strlen` | C89 |
| `<tgmath.h>` | 泛型数学宏 | `sqrt` 自动分派 | C99 |
| `<threads.h>` | 线程、互斥量 | `thrd_create`、`mtx_lock` | C11 |
| `<time.h>` | 日历时间与计时 | `time`、`strftime`、`clock` | C89 |
| `<uchar.h>` | UTF-16/UTF-32 字符 | `mbrtoc32`、`c32rtomb` | C11 |
| `<wchar.h>` | 宽字符流与转换 | `wcslen`、`fwide` | C89 修订 1 |
| `<wctype.h>` | 宽字符分类 | `iswspace`、`towupper` | C89 修订 1 |

下面按「用得最多、错得最多」的顺序展开重要的几个。

## `<stdio.h>`：细节最多

三组核心：格式化（`printf`/`scanf` 家族）、字符/行读写（`fgetc`/`fgets`/`fputs`）、块读写（`fread`/`fwrite`）。再往下是定位（`fseek`/`ftell`）、缓冲（`setvbuf`/`fflush`）与错误（`ferror`/`feof`/`clearerr`）。C23 新增 `fopen` 的 `x` 模式（独占创建，已存在则失败）以及与 `printf` 的 `%b`、`%wN` 相关的扩展（见第 10 章）。

```c title="stdio_essentials.c"
#include <stdio.h>

int main(void)
{
    /* 一次调用拿到「字符 + 是否失败」的组合，避免 feof 误用 */
    int c;
    size_t bytes = 0;
    while ((c = getchar()) != EOF) {
        ++bytes;
        if (c == '\n')
            break;   /* 只读一行 */
    }
    if (ferror(stdin)) {
        perror("stdin");
        return 1;
    }
    printf("read %zu bytes\n", bytes);
    return 0;
}
```

`EOF` 是一个负的 `int`（通常是 -1），所以 `fgetc` 的返回值必须存进 `int` 而不是 `char`；把返回值截成 `char` 会让 `0xFF` 成为合法的"EOF"。

C23 给 `<stdio.h>` 新增的是 `fopen` 的 `x` 模式：打开已存在的文件直接失败，`errno` 为 `EEXIST`。这能代替「先 `access` 判断再创建」这类有竞态（TOCTOU）的写法：

```c title="exclusive_create.c"
#include <errno.h>
#include <stdio.h>
#include <string.h>

int main(void)
{
    /* "wx" 是 C23 标准行为，之前是 POSIX 扩展 */
    FILE *f = fopen("output.lock", "wx");
    if (f == NULL) {
        if (errno == EEXIST)
            puts("already locked, refuse to start");
        else
            printf("open failed: %s\n", strerror(errno));
        return 1;
    }
    fputs("pid 1234\n", f);
    fclose(f);
    return 0;
}
```

## `<stdlib.h>`：分配、转换、排序

最常用的四个函数是 `malloc`/`free`、`strtol` 家族、`qsort`、`exit`。细节见第 11 章。这里只强调一条边界：C23 起 `strdup` 与 `strndup` 正式进入标准（此前是 POSIX），返回 `malloc` 出来的副本，调用方负责 `free`。

## `<string.h>`：不是只有字符串

`<string.h>` 一半是字符串函数（`str*`），一半是内存块函数（`mem*`）。对二进制数据只能用 `mem*` 家族，因为它们按长度处理，不搜索 `\0`。`memcpy` 的重叠是 UB，块可能重叠时用 `memmove`。`memcmp` 比较的是字节值，拿它比较浮点或结构体的填充字节会出错。

## `<ctype.h>` 与 `<locale.h>`

`<ctype.h>` 的函数要求参数是 `unsigned char` 的值或 `EOF`；`<locale.h>` 决定它们对非 ASCII 输入的分类结果。`setlocale(LC_ALL, "C")` 是默认且唯一的"必定行为一致"的设置。程序启动时 locale 为 `"C"`，要处理本地格式的数字、日期、排序就得显式 `setlocale(LC_ALL, "")`，并接受结果随环境变化。

```c title="locale_demo.c"
#include <locale.h>
#include <stdio.h>

int main(void)
{
    printf("default LC_NUMERIC: %s\n", setlocale(LC_NUMERIC, NULL));
    double v = 1234.5;
    printf("printf = %.1f\n", v);

    /* 用户环境的 locale，结果随机器变化 */
    if (setlocale(LC_NUMERIC, "") == NULL)
        puts("setlocale(\"\") failed");
    printf("now %s -> %.1f\n", setlocale(LC_NUMERIC, NULL), v);

    /* 机械输出前切回 C，逗号换成点 */
    setlocale(LC_NUMERIC, "C");
    printf("json  = %.1f\n", v);
    return 0;
}
```

```text title="locale_demo.out"
# Linux，系统装有 de_DE.UTF-8 时
default LC_NUMERIC: C
printf = 1234.5
now de_DE.UTF-8 -> 1234,5
json  = 1234.5
```

::: warn 浮点输出与解析依赖 locale
设置了 `LC_NUMERIC=de_DE.UTF-8` 后，`printf("%f")` 输出 `1234,5`，而 JSON 要求 `1234.5`。同时代码里的 `strtod("1.5")` 会只解析出 `1`。需要机器可读输出时要在写之前切回 `setlocale(LC_NUMERIC, "C")`，或使用不受 locale 影响的转换方式。
:::

## `<math.h>` 与 `<float.h>`

`<math.h>` 的函数分单精度 `f` 后缀（`sqrtf`）与长双精度 `l` 后缀（`sqrtl`），不带后缀的 `sqrt` 只接受 `double`；C23 新增 `sinpi`、`cospi`、`tanpi`、`exp2m1`、`log10p1` 等，把「乘以 π」「加 1 后取对数」这类容易丢失精度的运算做成专用函数。`<tgmath.h>` 提供同名泛型宏，根据实参类型自动分派到正确版本。

`<float.h>` 给出 `FLT_MAX`、`DBL_EPSILON` 等极限。比较浮点数时，判断"是否近似相等"的标准做法是看差的绝对值是否小于一个基于 `epsilon` 的容差；不要写 `if (a == b)`。

| 宏 | 含义 | 典型值（IEEE 754） |
| --- | --- | --- |
| `FLT_EPSILON` | 1.0 与下一个 float 的差 | 约 `1.19e-7` |
| `DBL_EPSILON` | 1.0 与下一个 double 的差 | 约 `2.22e-16` |
| `FLT_MANT_DIG` | 尾数位数 | 24 |
| `DBL_MANT_DIG` | 尾数位数 | 53 |
| `FLT_MAX` | float 最大值 | 约 `3.4e38` |

`<math.h>` 的错误处理走 `errno`（`EDOM`/`ERANGE`）与 `<fenv.h>`，不同实现对特殊值（`NAN`、`INFINITY`）的细节有差异，用 `isnan`、`isfinite` 判断比比较大小可靠。

## `<errno.h>` 与错误检查

`errno` 是一个可修改的左值（通常是线程局部的宏），只在库函数失败后有定义。写法固定三步：清零、调用、检查。`strerror(errno)` 返回一个静态字符串，多线程下可能被覆盖，需要持久化就复制。GNU 扩展的 `strerror_r` 有 POSIX 与 GNU 两个不兼容版本，跨平台代码更常用 `perror` 或自己维护报文表。

## `<stdint.h>` 与 `<inttypes.h>`

`<stdint.h>` 提供 `int8_t`~`int64_t`、`uintptr_t`、`intmax_t` 与 `INT32_MAX` 一类的极限宏；`<inttypes.h>` 提供格式化宏与 `imaxdiv` 一类函数。用 `int64_t` 时格式化必须写 `%" PRId64`，把 `int` 硬套 `%ld` 在 32 位与 64 位平台上宽度不同。

```c title="inttypes_demo.c"
#include <inttypes.h>
#include <stdint.h>
#include <stdio.h>

int main(void)
{
    int64_t big = INT64_C(9007199254740993);
    uint32_t u = UINT32_C(4000000000);
    intptr_t diff = (intptr_t)((char *)&u - (char *)&big);

    printf("big  = %" PRId64 "\n", big);
    printf("bin  = %b\n", (unsigned long long)big); /* C23 */
    printf("u    = %" PRIu32 "\n", u);
    printf("addr = %#" PRIxPTR "\n", (uintptr_t)&u);
    printf("diff = %" PRIdPTR " bytes\n", diff);
    return 0;
}
```

C23 配套给 `<inttypes.h>` 加了 `PRIb64`/`SCNb64` 一族二进制格式宏（[glibc 提交记录](https://www.sourceware.org/pipermail/glibc-cvs/2023q1/082139.html)）。GCC 的 `-Wformat` 认识 `%b`，但 libc 是否定义 `PRIb64` 取决于版本，glibc 2.38 起才有；不确定时用 `#ifdef PRIb64` 包一层，或直接对 `unsigned long long` 用 `%b`。

::: tip 打印定宽整数的固定组合
`PRId8`/`PRId16`/`PRId32`/`PRId64` 对应有符号，`PRIu*`/`PRIx*` 对应无符号，`SCN*` 用于 `scanf`；C23 新增大写 `PRIX*` 与二进制 `PRIb*`。注意 `int8_t` 会被提升成 `int` 传递，所以 `printf("%" PRId8, x)` 在部分平台上会有警告，稳妥的写法是先转 `int`。
:::

## `<stdbool.h>`、`<stddef.h>`、`<stdalign.h>`

- `<stdbool.h>`：C99 定义 `bool`/`true`/`false` 宏；C23 起这三个成为关键字，该头保留为空或只保留 `__bool_true_false_are_defined`。
- `<stddef.h>`：`size_t`、`ptrdiff_t`、`wchar_t`、`NULL`、`offsetof`，C11 新增 `max_align_t`。
- `<stdalign.h>`：C11 定义 `alignas`/`alignof` 宏；C23 起 `alignas`/`alignof` 成为关键字，头文件保留用于兼容。

## `<time.h>`

`time()` 给日历时间，`clock()` 给进程 CPU 时间，`difftime` 求秒差，`strftime` 格式化。精度问题：`clock()` 的 `CLOCKS_PER_SEC` 随平台变化，Windows 上常是 1000，Linux 上是 100 万；测量墙钟时间用 POSIX 的 `clock_gettime(CLOCK_MONOTONIC)`。Linux 上这些函数由 `<time.h>` 在定义 `_POSIX_C_SOURCE 200809L` 后提供，编译时记得加上。

```c title="time_demo.c"
#define _POSIX_C_SOURCE 200809L
#include <stdio.h>
#include <time.h>

int main(void)
{
    time_t now = time(NULL);
    struct tm tmnow;
    if (localtime_r(&now, &tmnow) == NULL) {
        perror("localtime_r");
        return 1;
    }
    char buf[64];
    size_t n = strftime(buf, sizeof buf, "%Y-%m-%d %H:%M:%S", &tmnow);
    printf("now = %s (%zu chars)\n", buf, n);

    struct timespec ts;
    if (clock_gettime(CLOCK_MONOTONIC, &ts) == 0)
        printf("monotonic = %lld.%09ld\n",
               (long long)ts.tv_sec, ts.tv_nsec);
    return 0;
}
```

`localtime` 返回指向静态结构体的指针，不是线程安全的，多线程用 `localtime_r`。C23 给 `<time.h>` 增加了 `timespec_getres`，用于查询某个时间基准的分辨率；GCC 15 + glibc 2.40 起可用，旧 libc 需要先 `#if __has_include` 或手动声明。

## `<signal.h>` 与 `<setjmp.h>`

`signal` 处理异步信号，可移植的部分只有：`signal` 与 `raise`、读写 `volatile sig_atomic_t`、`_Exit`。在信号处理函数里 `printf`、`malloc`、`free` 都不是 async-signal-safe，可能死锁。优雅的做法：用 POSIX 的 `sigaction`，把信号转成 `sig_atomic_t` 标志，主循环检查标志后退出。

`<setjmp.h>` 用 `setjmp`/`longjmp` 做非局部跳转，常在嵌入式与解析器里给 C 模拟异常。代价：跳过的栈帧不会执行清理代码（资源泄漏、锁未释放），`longjmp` 回到已返回的函数是 UB。慎用，优先用返回值传递错误。

```c title="setjmp_sketch.c"
#include <setjmp.h>
#include <stdio.h>

static jmp_buf env;

static void divide(int a, int b)
{
    if (b == 0)
        longjmp(env, 1); /* 第二个参数非 0，返回值为 1 */
    printf("%d / %d = %d\n", a, b, a / b);
}

int main(void)
{
    /* setjmp 返回值：0 表示初次到达，非 0 表示从 longjmp 跳回 */
    if (setjmp(env) == 0) {
        divide(10, 2);
        divide(10, 0); /* 触发 longjmp */
        puts("unreachable");
    } else {
        puts("division by zero recovered");
    }
    return 0;
}
```

`setjmp` 所在的函数里，会被 `longjmp` 修改的局部变量必须声明为 `volatile`，否则在跳回后可能读到寄存器里的旧值。

## `<stdarg.h>` 与可变参数

`va_start`/`va_arg`/`va_end` 配合 `vprintf`/`vsnprintf` 构造自己的格式化函数。C89/C99 要求至少有一个具名参数；C23 引入 `va_start` 的单参数形式（借用了 `__VA_OPT__`），`va_start(ap)` 在 GCC 15 与 Clang 20 上可用。永远不要对结构体、`float`（提升为 `double`）、`char`（提升为 `int`）以外的类型做错误的 `va_arg`，这是未定义行为。

```c title="logfmt.c"
#include <stdarg.h>
#include <stdio.h>

void log_message(const char *fmt, ...)
{
    va_list ap;
    va_start(ap, fmt);
    fputs("[log] ", stdout);
    vprintf(fmt, ap);
    fputc('\n', stdout);
    va_end(ap);
}

int main(void)
{
    log_message("x = %d, name = %s", 42, "ada");
    return 0;
}
```

## C11 新增：并发与泛型

| 特性 | 头文件 | 说明 |
| --- | --- | --- |
| 线程 | `<threads.h>` | `thrd_create`/`thrd_join`，返回值 `thrd_success` 等 |
| 互斥量 | `<threads.h>` | `mtx_init`/`mtx_lock`/`mtx_unlock` |
| 原子 | `<stdatomic.h>` | `_Atomic`、`atomic_load`/`atomic_store`/`atomic_fetch_add` |
| UTF 转换 | `<uchar.h>` | `mbrtoc32`、`c32rtomb` 处理 Unicode |
| 静态断言 | `<assert.h>` | `_Static_assert`，无需运行时 |
| 泛型选择 | — | `_Generic(expr, type1: ..., ...)` |
| 不可返回 | `<stdnoreturn.h>` | `noreturn`，C23 改为 `[[noreturn]]` |

`<threads.h>` 的支持参差不齐：glibc 2.28 起提供，macOS 不提供，MSVC 14.28 起可用。可移植的并发代码常直接用 pthread（POSIX）或 `<stdatomic.h>` 加平台线程原语。

C17 在这一层没有改动：`__STDC_VERSION__` 为 `201710L`，头文件集合与 C11 相同，只是修正了一批缺陷。所以「C11 加平台层」的策略在 C17 下同样成立。

## C23 新增

| 特性 | 头文件 | 说明 |
| --- | --- | --- |
| 位操作 | `<stdbit.h>` | `stdc_count_ones`/`stdc_bit_floor` 等，宏实现 |
| 溢出检查 | `<stdckdint.h>` | `ckd_add(&r, a, b)` 返回非 0 表示溢出 |
| `va_start` 改进 | `<stdarg.h>` | 允许单参数调用 |
| 时间分辨率 | `<time.h>` | `timespec_getres` 查询分辨率 |
| 独占创建 | `<stdio.h>` | `fopen(path, "wx")` 已存在则失败 |
| 空指针类型 | `<stddef.h>` | `nullptr` 常量与 `nullptr_t` 类型 |
| 定宽位整数 | `<limits.h>` 相关 | `_BitInt(N)` 类型，`BITINT_MAXWIDTH` 上限宏 |
| UTF-8 字面量 | — | `u8"..."` 的类型改为 `char8_t[]` |
| 二进制格式 | `<stdio.h>` | `printf` 的 `%b`，`<inttypes.h>` 的 `PRIb64` |

## 「该用哪个版本」

| 场景 | 建议标准 | 理由 |
| --- | --- | --- |
| 老编译器或旧嵌入式工具链 | C89 | 唯一保证到处可编译的基线 |
| 需要 `int64_t`、`<stdint.h>`、逐行注释 | C99 | 定宽整数与 VLA；VLA 有栈溢出风险，建议禁用 |
| 需要线程与原子 | C11 | `<threads.h>` 与 `<stdatomic.h>` 齐备 |
| 新项目（GCC 15 / Clang 20） | C23 | `auto`、`nullptr`、`constexpr`、`[[nodiscard]]` 让代码更短更安全 |
| 跨平台生产代码 | C11 + 平台层 | 避开 C23 中 libc 覆盖不一致的扩展 |

::: key 版本选择的经验法则
"标准决定语法，libc 决定函数"。编译器的 `-std=c23` 代表语法层面可用，具体函数要看目标系统的 libc：`%b` 需要 C23 的 printf 实现，`<stdbit.h>` 需要 libc 提供头文件。产线代码在 CMake 里显式 `set(CMAKE_C_STANDARD 23)`，并给旧环境留一份 `__STDC_VERSION__` 判断的降级实现。
:::

## 常见误用速查表

| 误用 | 后果 | 正确做法 |
| --- | --- | --- |
| `char c = fgetc(f)` | `0xFF` 字节与 EOF 混淆 | 存进 `int` |
| `while (!feof(f))` | 多处理一次 | 看 `fread`/`fgets` 返回值 |
| `printf("%d", size_t_value)` | 截断或 UB | `%zu` |
| `strtok` 用于线程或嵌套 | 状态被覆盖 | `strtok_r` |
| `qsort` 比较函数返回 `a - b` | 溢出排错序 | `(a > b) - (a < b)` |
| `atoi` 解析用户输入 | 无法检测错误 | `strtol` + `errno` + `endptr` |
| `isdigit(c)` 传 `char` | 负值越界 | 转 `unsigned char` |
| 信号处理函数里 `printf` | 死锁或未定义行为 | 只置 `sig_atomic_t` 标志 |
| `setlocale` 忘记恢复 | 输出格式随环境变化 | 机械输出前切回 `"C"` |
| `longjmp` 跳过清理逻辑 | 资源泄漏 | 优先返回值传错误 |

## 小结

- 标准库按版本冻结：C89 → C99 → C11 → C17（缺陷修复）→ C23，语法看编译器、函数看 libc。
- `<stdio.h>` 的错误几乎都和「把返回值存成 `char`」或「用 `feof` 判断循环」有关。
- `<inttypes.h>` 的 `PRId64`/`PRIxPTR` 是打印定宽整数的唯一可移植方式，C23 补齐了 `PRIb64` 二进制格式。
- locale 会改变浮点输出与输入解析，机器可读格式必须在 `"C"` locale 下生成。
- `<threads.h>` 与 `<stdatomic.h>` 在 C11 引入，但平台支持不一，需按目标平台验证。
- C23 加入 `<stdbit.h>`、`<stdckdint.h>`、`va_start` 单参数、`timespec_getres`、`fopen` 的 `x` 模式与 `nullptr_t`。
- 标准决策按目标环境走：最宽兼容用 C89，现代新项目用 C23，跨平台生产代码取 C11 加平台层。
- 速查表的 10 条误用覆盖了标准库日常出错的大部分场景，写代码时逐条对照。
