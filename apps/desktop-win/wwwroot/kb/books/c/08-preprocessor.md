## 宏在编译之前就已经消失了

预处理器是编译的第一个阶段：它在真正解析 C 之前完成文本处理——把 `#include` 的内容拼进来、把 `#define` 的宏展开、按 `#if` 决定保留哪些行、删掉注释、处理行接续。输出是一份**纯粹的 C 源文本**，交给编译器。这也意味着：宏展开后出现什么错，报错行号可能指向宏定义处，变量没有类型检查，调试器看不到宏。

```bash title="cpp.sh"
# 查看预处理结果，排查宏展开问题最直接的办法
gcc -std=c23 -E -P demo.c | head -40
```

理解预处理器只需要记住一件事：**它是文本替换器，不是类型的守门人**。所有宏的坑都源于这一点。

### include 的两种写法

`#include <stdio.h>` 使用尖括号，`#include "config.h"` 使用引号。标准的正文只规定「两种写法对应两套搜索目录的先后」，具体是哪些目录由实现决定；主流实现（GCC、Clang、MSVC）遵循同一个约定：

| 形式 | GCC 与 Clang 的查找顺序 |
| --- | --- |
| `"..."` | 先查当前文件所在目录，再按 `-I` 指定的路径查，最后查系统头文件目录 |
| `<...>` | 只按 `-I` 与系统头文件目录查，不看当前目录 |

实践含义：项目自己的头文件用 `"..."`，靠 `-I` 路径找到的公共头文件两种都可以，标准库与系统头文件一律用 `<...>`。用 `"..."` 去引系统头文件，会让当前目录里的同名头文件被误取，这是「改了头文件但编译器没看到」的常见原因。

头文件应当自包含：随便一个 `.c` 文件单独 `#include "x.h"` 就能编译通过，头文件自己负责把依赖的头文件引进来，别指望调用方按顺序包含。

### 对象宏与函数宏

对象宏替换一段文本，函数宏带参数。两者最核心的纪律是：**每个参数、整个替换体都要加括号**，多语句宏用 `do { } while (0)` 包起来。

```c title="macro-paren.c"
#include <stdio.h>

#define BAD_SQUARE(x) x * x
#define GOOD_SQUARE(x) ((x) * (x))
#define BAD_DOUBLE(x) x + x
#define GOOD_DOUBLE(x) ((x) + (x))

int main(void)
{
    printf("%d\n", BAD_SQUARE(1 + 2));    /* 1 + 2 * 1 + 2 = 5 */
    printf("%d\n", GOOD_SQUARE(1 + 2));   /* 9 */
    printf("%d\n", 2 * BAD_DOUBLE(3));    /* 3 + 3 * 2 = 9 */
    printf("%d\n", 2 * GOOD_DOUBLE(3));   /* 12 */
    return 0;
}
```

括号解决的是优先级问题，解决不了**求值次数**的问题。`GOOD_SQUARE(i++)` 仍然是 `((i++) * (i++))`，同一个变量被修改两次且没有序列点，是未定义行为。带副作用的参数只能交给函数：

```c title="macro-side-effect.c"
#include <stdio.h>

#define MAX(a, b) ((a) > (b) ? (a) : (b))

static int imax(int a, int b)
{
    return a > b ? a : b;
}

int main(void)
{
    int i = 1;
    int j = 2;
    int bad = MAX(i++, j++);   /* i、j 各被求值两次，UB */
    printf("%d\n", bad);

    i = 1;
    j = 2;
    int good = imax(i++, j++); /* 函数：参数只求值一次 */
    printf("%d %d %d\n", good, i, j);
    return 0;
}
```

类型安全也是函数完胜：`MAX(2.5, 1)` 展开后的三元表达式会让两个分支做通常算术转换，结果类型未必是你想要的；`imax` 则直接把 `double` 转成 `int` 传参，意图清楚。能用 `static inline` 函数的地方就不要用宏。

::: tip 标准对宏参数有额外约束
上面 `MAX` 在标准 C 里其实已经违反约束：参数 `b` 在展开文本中出现两次，而 C 规定这样的宏，其参数在替换列表里必须只出现一次，并且只能出现在 `#` 或 `##` 的操作数里。GCC 15 在 `-std=c23` 下对这类宏会给出警告。结论不变：会「求值两次」的宏，标准本身并不认可，换成 `static inline` 函数。
:::

::: danger 多语句宏必须用 do-while(0)
`#define FAIL() log(); return -1` 在 `if (x) FAIL(); else ...` 里展开成 `if (x) log(); return -1; else ...`，`else` 失去配对，编译错误甚至语义错乱。`do { log(); return -1; } while (0)` 展开成一个完整语句，加括号后可以安全嵌在 `if`/`for` 中，还能正常 `break`。
:::

替换体里有逗号、需要当作一个表达式传给别的宏时，用括号或逗号运算符包裹；宏名本身不会递归展开（`#define foo foo` 展开结果仍是 `foo`，不会无限递归），这是标准规定的自我保护。要临时取消宏，用 `#undef`，它在「标准库函数名被同名的宏遮蔽」时很有用。

### # 与 ##

`#` 把宏参数**字符串化**：添加双引号并转义参数里的引号与反斜杠。`##` 把两个记号**粘连**成一个新记号，常用于生成有前缀的函数名。

```c title="stringify.c"
#include <stdio.h>

#define STR(x) #x
#define XSTR(x) STR(x)
#define CAT(a, b) a##b

#define VERSION_MAJOR 3
#define VERSION_MINOR 14

static int calculate_v2(void) { return 22; }

int main(void)
{
    puts(STR(hello world));          /* "hello world" */
    puts(XSTR(VERSION_MAJOR));       /* "3"：先展开再字符串化 */
    puts(STR(VERSION_MAJOR));        /* "VERSION_MAJOR" */

    printf("%d\n", CAT(calculate_, v2)());
    return 0;
}
```

两级字符串化是标准惯用法：`STR(x)` 直接字符串化参数，得到参数名的字面文本；`XSTR(x)` 先用一层 `STR` 让宏先展开，再字符串化，得到宏的**值**。想打印宏的展开结果必须用 `XSTR`。

`##` 的参数如果展开后为空（参数没传），粘连会得到参数本身那一侧的名字，因此 `##` 常用于生成可选前缀。注意 `##` 的结果必须是一个合法的记号，`CAT(1, 2)` 得到 `12`（一个数字），`CAT(foo, bar)` 得到 `foobar`，但 `CAT(1, +)` 得不到合法记号。

### 可变参数宏与 __VA_ARGS__

C99 起支持可变参数宏：`...` 部分用 `__VA_ARGS__` 引用。

```c title="variadic-macro.c"
#include <stdio.h>
#include <stdarg.h>

#define LOGF(fmt, ...) printf("[log] " fmt "\n", __VA_ARGS__)

static void vlogf(const char *fmt, ...)
{
    va_list ap;
    va_start(ap, fmt);
    vprintf(fmt, ap);
    va_end(ap);
    putchar('\n');
}

#define SAFE_LOG(fmt, ...) vlogf(fmt __VA_OPT__(,) __VA_ARGS__)

int main(void)
{
    LOGF("value=%d", 42);
    SAFE_LOG("hello");               /* 没有额外参数 */
    SAFE_LOG("x=%d y=%d", 1, 2);
    return 0;
}
```

问题在于「没有额外参数」时：`LOGF("done")` 展开后是 `printf("[log] " "done" "\n", )`，末尾多一个逗号，C99 下语法错误。历史上 GNU 扩展 `, ##__VA_ARGS__` 会吃掉这个逗号，很多项目至今在用，但它是扩展，`-pedantic` 下会警告。

标准解法是 C23 正式引入的 `__VA_OPT__(内容)`：可变参数为空时整个展开为空，不为空时展开为括号里的内容（包括其中的逗号）。上面的 `SAFE_LOG` 在任何标准编译器上都能正确处理两种情况。

### #if 家族：条件编译

`#ifdef X` 判断「是否定义过」，`#if defined(X)` 是 `#if` 表达式的一种写法，可以和其他条件组合。经验规则是：

- 只关心「定义没定义」用 `#ifdef`，短小直观。
- 需要比较值、需要 `#if X > 2` 时用 `#if`，此时 `X` 必须展开为常数表达式。
- 同时判断多个条件时用 `#if defined(A) && !defined(B)`，避免 `#ifdef` 里写布尔表达式。

`#if X` 在 `X` 未定义时，预处理器把**所有未定义的标识符当成 0**，所以 `#if FEATURE_FLAG` 在未定义时安静地走 `#else`。这很方便，也很危险：拼错了宏名不会报错。用 `#if defined(X) && X` 或依赖 `-Wundef` 能把拼写错误揪出来。

`#if 0 ... #endif` 是最可靠的「注释掉一大段」手法，比 `/* */` 安全得多：

```c title="if0.c"
#include <stdio.h>

int main(void)
{
#if 0
    printf("old path\n");
    这一整段都不会进入编译，里面的 /* 注释 */ 也随便写
    printf("old path 2\n");
#endif
    puts("new path");
    return 0;
}
```

注意：被跳过的行仍要被拆分、识别注释和引号。块注释不嵌套，所以段内如果出现没配对引号的 `/* 注释 */`，注释会一直延续下去；而段里单独的一个 `"` 在跳过分支里也会触发「missing terminating "」警告。要整段屏蔽，先保证注释记号与引号都是成对的。

`#error` 在条件满足时立即中止编译并打印消息，适合在编译期拦截非法配置：

```c title="error.c"
#include <stdio.h>

#if !defined(LOG_LEVEL)
#error "必须定义 LOG_LEVEL（-DLOG_LEVEL=2）"
#endif

#if LOG_LEVEL < 0 || LOG_LEVEL > 3
#error "LOG_LEVEL 必须在 0 到 3 之间"
#endif

int main(void)
{
    printf("log level = %d\n", LOG_LEVEL);
    return 0;
}
```

编译：`gcc -std=c23 -DLOG_LEVEL=2 error.c`。

### include guard 与 #pragma once

同一个头文件被两次 `#include`，其中的结构体定义、宏都会重复出现，导致「重复定义」错误。两种防护：

```h title="include-guard.h"
#ifndef PROJECT_INCLUDE_GUARD_H
#define PROJECT_INCLUDE_GUARD_H

#include <stddef.h>

struct config {
    size_t size;
};

int config_init(struct config *c);

#endif /* PROJECT_INCLUDE_GUARD_H */
```

传统 include guard 是标准 C，所有编译器都支持；`#pragma once` 更短、无需想唯一的名字、对符号链接和路径差异的处理更宽容，但它是**非标准**扩展（GCC、Clang、MSVC 都支持）。工程上的共识：新项目用 `#pragma once` 减少样板，需要兼容罕见编译器或严格要求标准一致性的库用 include guard。

::: note 头文件里放什么
只放声明：函数原型、类型定义、宏、`extern` 变量声明、`static inline` 函数。不放在头文件里定义非 `static` 的普通变量或函数——它们会被每个包含者重复定义，链接期报重复符号。
:::

### 预定义宏：做日志的基础

| 宏或标识符 | 含义 | 是否预处理期可用 |
| --- | --- | --- |
| `__FILE__` | 当前文件名（字符串字面量） | 是 |
| `__LINE__` | 当前行号（整数） | 是 |
| `__func__` | 当前函数名（静态数组，C99） | 否，是编译器提供的标识符 |
| `__STDC_VERSION__` | 标准版本，C23 为 `202311L` | 是 |
| `__DATE__` / `__TIME__` | 编译日期与时间，构建不可复现 | 是 |
| `__COUNTER__` | 每次展开自增的整数（GCC/Clang 扩展） | 是 |

`__func__` 不是宏，它是编译器在每个函数体内隐式定义的一个 `static const char[]`，因此可以用 `sizeof`、可以取地址，但不能被 `#if` 判断。

把文件、行号、函数名拼起来，就是最轻量的调试日志。关键技巧是可变参数宏里用 `__VA_OPT__` 处理格式串后无参数的情况：

```c title="debug-log.c"
#include <stdio.h>

#define DEBUG 1

#if DEBUG
#define DBG(fmt, ...)                                                  \
    fprintf(stderr, "%s:%d: %s: " fmt "\n",                            \
            __FILE__, __LINE__, __func__ __VA_OPT__(,) __VA_ARGS__)
#else
#define DBG(fmt, ...) ((void)0)
#endif

static int divide(int a, int b)
{
    if (b == 0) {
        DBG("b 为 0，返回默认值");
        return 0;
    }
    DBG("a=%d b=%d", a, b);
    return a / b;
}

int main(void)
{
    printf("%d\n", divide(10, 2));
    printf("%d\n", divide(1, 0));
#if __STDC_VERSION__ >= 202311L
    puts("C23 或更新");
#else
    puts("旧标准");
#endif
    return 0;
}
```

多行宏每一行末尾的反斜杠之后**不能有任何空格**，否则会提前结束宏定义，报出一堆莫名其妙的行号错误。

### X-Macro：一份列表生成多份代码

同一个错误码列表，通常要在好几处各写一遍：枚举、名称表、消息表、查询函数。改一处漏两处是常态。X-Macro 把列表收敛成一条 `PROJECT_RECORDS(X)` 宏，每个使用点重新定义 `X`、再展开它，列表只维护一份。

```h title="list.h"
#ifndef PROJECT_LIST_H
#define PROJECT_LIST_H

/* 唯一的事实来源：每个 X 展开成一个条目 */
#define PROJECT_RECORDS(X)                 \
    X(OK, 0, "成功")                       \
    X(EINVAL, 22, "参数无效")              \
    X(ENOMEM, 12, "内存不足")              \
    X(EIO, 5, "I/O 错误")

#endif /* PROJECT_LIST_H */
```

```h title="errors.h"
#ifndef PROJECT_ERRORS_H
#define PROJECT_ERRORS_H

#include "list.h"

enum err_code {
#define X(name, value, msg) ERR_##name = value,
    PROJECT_RECORDS(X)
#undef X
};

const char *err_name(int code);
const char *err_msg(int code);

#endif /* PROJECT_ERRORS_H */
```

实现侧在每个使用点重新定义 `X`、展开 `PROJECT_RECORDS(X)`，一份列表生成四份代码：

```c title="errors.c"
#include "errors.h"

#define ERR_COUNT 4

static const char *const names[ERR_COUNT] = {
#define X(name, value, msg) #name,
    PROJECT_RECORDS(X)
#undef X
};

static const char *const messages[ERR_COUNT] = {
#define X(name, value, msg) msg,
    PROJECT_RECORDS(X)
#undef X
};

static const int codes[ERR_COUNT] = {
#define X(name, value, msg) value,
    PROJECT_RECORDS(X)
#undef X
};

static int lookup(int code)
{
    for (int i = 0; i < ERR_COUNT; i++)
        if (codes[i] == code)
            return i;
    return -1;
}

const char *err_name(int code)
{
    int i = lookup(code);
    return i >= 0 ? names[i] : "UNKNOWN";
}

const char *err_msg(int code)
{
    int i = lookup(code);
    return i >= 0 ? messages[i] : "未知错误";
}
```

一份 `PROJECT_RECORDS(X)` 同时派生出枚举、名称表、消息表、值表四份代码，加一个错误码只需改一行。代价是宏展开后的代码在调试器与 IDE 里不能直接跳转；X-Macro 适合列表稳定、需要多处派生的场合，只生成一处的地方没必要用它。

### 条件编译处理平台差异

平台差异应该集中在一处头文件里，业务代码只面对统一的接口，而不是满地 `#ifdef`。

```h title="platform.h"
#ifndef PROJECT_PLATFORM_H
#define PROJECT_PLATFORM_H

#if defined(_WIN32)
#  define PATH_SEP '\\'
#  define PATH_MAX_LEN 260
#elif defined(__linux__)
#  define PATH_SEP '/'
#  define PATH_MAX_LEN 4096
#else
#  error "未支持的目标平台"
#endif

#endif /* PROJECT_PLATFORM_H */
```

几条建议：

- 判断宏要用编译器与平台真实定义的：`_WIN32`（Windows，含 64 位）、`__linux__`、`__APPLE__` 与 `__MACH__`、`__ELF__`、`__x86_64__`、`__aarch64__`。
- `#ifdef _WIN32` 里不要放成段的业务逻辑，只把平台相关的实现拆成 `platform_windows.c` 与 `platform_posix.c`，由 `#if` 在构建系统里选择。
- 条件编译的组合会成倍增长。超过两三个平台开关时，改用构建系统（CMake 的 `if(WIN32)` 加目标级宏）管理，源码里只保留「调用哪个实现」的最小判断。
- `#error` 放在 `#else` 里，保证新增平台时编译直接失败，而不是悄悄用到错误实现。

## 小结

- 预处理器是文本替换器，不是类型检查器；宏展开后的错误行号常指向定义处，调试先用 `gcc -E` 看展开结果。
- `"..."` 先查当前目录，`<...>` 只查搜索路径；头文件必须自包含。
- 每个宏参数和整个替换体都要加括号；带副作用的参数只能交给函数；多语句宏用 `do { } while (0)` 包裹。
- `#` 字符串化、`##` 拼接，打印宏的展开值要用两级 `STR`/`XSTR`；可变参数的逗号问题用 C23 的 `__VA_OPT__` 解决，`##__VA_ARGS__` 是 GNU 扩展。
- 条件编译优先 `#if defined(X) && X` 避免拼写错误静默为 0；`#if 0` 屏蔽代码、`#error` 拦截非法配置。
- 头文件用 include guard 或 `#pragma once` 防重复包含，头文件里只放声明。
- `__FILE__`、`__LINE__` 是预处理期宏，`__func__` 是编译器提供的静态数组；调试日志宏的每行反斜杠后不能有空格。
- X-Macro 把一份列表派生为枚举、字符串、函数；平台差异集中到头文件或用构建系统，别在业务代码里撒 `#ifdef`。
