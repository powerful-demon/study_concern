## 控制流的每一处分支都是一个契约

`if` 和 `for` 没有难点，难点在于「分支写完之后，某个变量有没有被赋值」「循环体里 `break` 之后资源谁来释放」「函数返回的指针指向谁」。流程控制和函数的坑，几乎全在**生命周期与所有权**上，而不在语法上。

::: key 一句话概括
作用域决定「名字在哪儿可见」，存储期决定「对象能活多久」。C 把这两件事分开管理，于是「可见但已失效」的引用——悬垂指针——成为常态。
:::

### 分支

`if`/`else if`/`else` 链本身没有歧义，但有个经典写法问题：`else` 与最近的未匹配 `if` 结合（悬垂 `else`），缩进只误导人类，不误导编译器。

```c title="dangling-else.c"
#include <stdio.h>

int check(int a, int b)
{
    if (a > 0)
        if (b > 0)
            return 1;
    else
        return -1;   /* 实际属于 if (b > 0)，不是 if (a > 0) */
    return 0;
}

int main(void)
{
    printf("%d\n", check(-1, -1));   /* 0，不是 -1 */
    return 0;
}
```

内层 `if` 后面加花括号就能消除歧义。`-Wmisleading-indentation` 能发现缩进与逻辑不一致的写法，在 `-Wall` 里已经包含。

`switch` 的坑有两个：不写 `break` 会**贯穿**（fallthrough）到下一个 `case`；`case` 标签只接受整数常量表达式，`case 1.0` 或 `case x`（非常量）都编译不过。

```c title="switch.c"
#include <stdio.h>

static const char *kind(int op)
{
    switch (op) {
    case 1:
    case 2:
        return "加";
    case 3:
        return "减";
    default:
        return "未知";
    }
}

int main(void)
{
    int n = 0;
    switch (2) {
    case 1: n += 1;          /* 故意贯穿：无 break */
    case 2: n += 2;
    case 3: n += 3; break;
    default: n = -1;
    }
    printf("%d %s\n", n, kind(3));
    return 0;
}
```

C23 往 `switch` 里补了两件事：**`case` 标签后面可以直接跟声明语句**（C17 及以前要求先加一层花括号），以及标准的 `[[fallthrough]]` 属性——用它明确标注「这里是故意贯穿」，让编译器不再对缺失的 `break` 报警。`break` 跳出 `switch` 本身的语义没有变化。

```c title="fallthrough.c"
#include <stdio.h>

static int score(char grade)
{
    int base = 0;
    switch (grade) {
    case 'A':
    case 'B':
        base = 2;
        [[fallthrough]];
    case 'C':
        base += 1;
        [[fallthrough]];
    default:
        base += 1;
    }
    return base;
}

int main(void)
{
    printf("%d\n", score('A'));   /* 4 */
    printf("%d\n", score('C'));   /* 2 */
    return 0;
}
```

`[[fallthrough]]` 是 C23 标准属性，GCC 15 与 Clang 20 支持；GCC 也接受旧写法 `__attribute__((fallthrough))` 和 `/* fallthrough */` 注释。仍然建议：能不贯穿就别贯穿，贯穿时显式标注。

::: tip switch 与查表
分支数量多、条件互斥且可枚举时，用「数组 + 下标」代替 `switch`：`const char *names[] = {"加", "减", "乘"};` 查表 O(1) 且自动随枚举扩充，下一章函数指针表是同一思路的延伸。
:::

### 循环

`for`、`while`、`do-while` 三者可以互相改写，选择依据是「条件检查在不在循环开头」。`do-while` 至少执行一次，处理「先读、再判断是否结束」的输入循环时最自然。

```c title="loops.c"
#include <stdio.h>

int main(void)
{
    for (int i = 0; i < 3; i++)          /* C99 起可在 for 里声明 */
        printf("%d ", i);
    putchar('\n');

    int n = 10;
    while (n > 0)
        n /= 2;

    do {
        n++;
    } while (n < 3);                     /* 至少执行一次 */

    printf("%d\n", n);
    return 0;
}
```

`for (int i = 0; ...)` 的 `i` 作用域仅限循环体，循环结束后名字就不可见；这一点在 C89 里做不到，所以老代码会写 `int i;` 提到函数开头。新代码没有理由再这么写。

`break` 只跳出最内层循环，`continue` 跳到循环的下一轮更新（`do-while` 的 `continue` 跳到条件判断）。嵌套循环里「找到就退出」通常有三种写法：加一个 `found` 标志、把内层循环封成函数、用 `goto`。

::: danger 不要用 goto 模拟结构化控制流
`goto` 不能用于向前跳进一个带初始化器的块，也不能跨越变长数组声明。它真正有价值的场景只有一种：多层嵌套或大量分配步骤中，统一跳到函数末尾的清理代码。
:::

```c title="goto-cleanup.c"
#include <stdio.h>
#include <stdlib.h>

static int load_and_process(const char *path)
{
    int rc = -1;
    FILE *fp = NULL;
    char *buf = NULL;

    fp = fopen(path, "r");
    if (!fp)
        goto out;

    buf = malloc(4096);
    if (!buf)
        goto out;

    /* ... 真正的工作 ... */
    rc = 0;

out:
    free(buf);
    if (fp)
        fclose(fp);
    return rc;
}

int main(void)
{
    printf("%d\n", load_and_process("/nonexistent"));
    return 0;
}
```

所有资源在函数入口置为其「空」值，每个失败点跳同一个标签，标签与分配顺序相反地释放。这个模式在 Linux 内核、大量 C 项目里是标准写法，胜过嵌套五层的 `if (a) { if (b) { if (c) ...`。

### 作用域、链接与存储期

| 概念 | 取值 | 含义 |
| --- | --- | --- |
| 作用域 scope | 块、文件、函数原型、函数 | 名字从声明处开始的可见范围 |
| 存储期 duration | 自动、静态、分配、线程 | 对象存在的时间段 |
| 链接 linkage | 无、内部、外部 | 不同翻译单元是否共享同一个名字 |

与函数相关的存储类：`static` 见下节；`extern` 声明「定义在别处」；`register` 只是历史提示，新代码不要用。函数返回后其自动变量全部失效，只有静态存储期、线程存储期与 malloc 得到的内存能跨越函数边界。

块作用域的名字从声明处生效，前向引用非法；同名的内层变量会**遮蔽**（shadow）外层变量，`-Wshadow` 可以报警。文件作用域的名字在整个翻译单元可见，链接性决定它能否被其他 `.c` 文件使用。

`static` 在三个位置是三种含义，这是 C 里最容易被混为一谈的关键字：

```c title="static-meaning.c"
#include <stdio.h>

static int counter(void)          /* 函数内 static：只初始化一次，跨调用保持 */
{
    static int hits = 0;
    return ++hits;
}

static int file_local = 42;       /* 文件作用域 static：内部链接，外部不可见 */

void print_array(int a[static 4]) /* 参数 static：承诺至少 4 个元素 */
{
    for (int i = 0; i < 4; i++)
        printf("%d ", a[i]);
    putchar('\n');
}

int main(void)
{
    counter();
    counter();
    printf("%d %d\n", counter(), file_local);
    int a[4] = {1, 2, 3, 4};
    print_array(a);
    return 0;
}
```

- 函数内 `static` 变量放在静态存储区，生命周期是整个程序，初始化在程序启动前完成一次。
- 文件作用域 `static` 函数或变量只在本翻译单元可见，是隐藏辅助函数的标准手段。
- 数组参数中的 `static` 只是给编译器的优化提示，调用者可能传更短的数组，编译器不做运行时检查。

`extern` 声明「这个名字定义在别处」，用于跨文件共享全局变量；`register` 只是历史遗留的提示，现代编译器会忽略，新代码不要用。

### 函数

函数声明（原型）告诉编译器参数个数和类型，定义提供实现。调用前必须有可见的原型，否则 C23 直接是约束违例（C89 的隐式声明规则早已被 C99 废弃）。

参数传递**全部按值**。指针参数能修改的也只是「指针指向的对象」，不是指针本身——想修改调用者的指针，需要传指针的指针或返回新指针。

```c title="byvalue.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static void try_reset_wrong(char *s)
{
    s = "reset";              /* 只改了局部副本 */
}

static char *make_copy(const char *s)
{
    size_t n = strlen(s) + 1;
    char *p = malloc(n);
    if (p)
        memcpy(p, s, n);
    return p;
}

int main(void)
{
    char buf[16] = "hello";
    try_reset_wrong(buf);
    puts(buf);                /* 仍是 hello */

    char *copy = make_copy(buf);
    if (copy) {
        puts(copy);
        free(copy);
    }
    return 0;
}
```

数组作为参数时会退化为指向首元素的指针，所以函数里 `sizeof(arr)` 得到的是指针大小而不是数组大小。在函数签名里类型写成 `int a[]` 或 `int *a` 没有区别；把长度另作参数传入是唯一可靠的方式。

返回值的生命周期要特别小心：

- 返回 `int`、`double`、结构体（不含指向局部的指针）都是安全的，值被复制或放到约定位置。
- 返回**指向局部变量的指针**是悬垂指针，函数返回后栈帧已失效，标准明确规定这是一次未定义行为，写法本身也常常被警告。
- 返回值在函数返回后不再可用，例如 `const char *get_msg(void) { char buf[32] = "..."; return buf; }` 必须改成 `static char buf[32]` 或让调用者提供缓冲区。

::: warn 返回值的有效期
「函数返回了对象」和「对象还在」是两件事。返回指针时，指向的对象必须在函数返回之后依然存活：静态存储期、调用者提供的缓冲区、或 `malloc` 出来的堆内存。
:::

递归把问题缩小的代价是栈帧。每层递归占用一个栈帧，深度上万就可能栈溢出（stack overflow），在嵌入式系统上深度几百就可能炸。递归改为显式栈或循环，能在确定性内存预算下运行。

尾递归（函数最后一个动作是调用自身）在某些语言里可被编译器优化成循环，C 不保证尾递归优化，GCC 只在 `-O2` 等优化档位下按 `-foptimize-sibling-calls` 的规则把部分尾调用改成跳转，且没有语言层面的保证，所以不要指望靠尾递归省栈。要控制深度就改写成循环。

```c title="recursion.c"
#include <stdio.h>

static long long fact(int n)
{
    if (n <= 1)
        return 1;
    return (long long)n * fact(n - 1);
}

int main(void)
{
    printf("%lld\n", fact(10));
    return 0;
}
```

### 可变参数

`<stdarg.h>` 提供 `va_list` 与 `va_start`/`va_arg`/`va_end`，让一个函数接受不定个数、不定类型的参数。代价是：参数个数和类型**在函数里完全不可知**，只能靠调用方约定（格式串、哨兵值、前置计数）。

```c title="varargs.c"
#include <stdarg.h>
#include <stdio.h>

static int sum_ints(int count, ...)
{
    va_list ap;
    int total = 0;

    va_start(ap, count);          /* 最后一个具名参数 */
    for (int i = 0; i < count; i++)
        total += va_arg(ap, int); /* 类型必须与传入的完全一致 */
    va_end(ap);
    return total;
}

static void log_pair(const char *fmt, ...)
{
    va_list ap, ap2;

    va_start(ap, fmt);
    va_copy(ap2, ap);             /* 想读两遍，必须复制 */
    vprintf(fmt, ap);
    va_end(ap);
    vfprintf(stderr, fmt, ap2);
    va_end(ap2);
}

int main(void)
{
    printf("%d\n", sum_ints(3, 1, 2, 3));
    log_pair("pair: %d %s\n", 7, "seven");
    return 0;
}
```

常见的错误：`va_arg(ap, int)` 去读一个实际上传了 `double` 的参数（未经默认实参提升的类型），或读一个未启用的 `va_list`。`char`/`short` 在可变参数中会被提升为 `int`，`float` 会被提升为 `double`，所以读取时要用提升后的类型。想读第二遍就 `va_copy` 一份再 `va_end`。

::: note 类型安全的可变参数
C23 的 `__VA_OPT__` 与 `<stdarg.h>` 的改进让宏更安全，但 `va_arg` 的本质没变。需要类型检查时，用 `printf` 的格式串配合 `-Wformat` 让编译器检查，或者改用固定参数的接口。
:::

### 函数指针

函数名在表达式里退化为指向函数的指针，类型是「返回 T、参数为 (...)」。函数指针让 C 拥有回调（callback）和跳转表。

```c title="funcptr.c"
#include <stdio.h>
#include <stdlib.h>

typedef int (*binop_t)(int, int);

static int add(int a, int b) { return a + b; }
static int sub(int a, int b) { return a - b; }

static int apply(binop_t op, int a, int b)
{
    return op(a, b);
}

static int cmp_int(const void *lhs, const void *rhs)
{
    int a = *(const int *)lhs;
    int b = *(const int *)rhs;
    return (a > b) - (a < b);
}

int main(void)
{
    binop_t ops[] = {add, sub};
    int v[] = {5, 1, 4, 2, 3};

    printf("%d\n", apply(ops[1], 10, 3));
    qsort(v, sizeof v / sizeof v[0], sizeof v[0], cmp_int);
    for (size_t i = 0; i < sizeof v / sizeof v[0]; i++)
        printf("%d ", v[i]);
    putchar('\n');
    return 0;
}
```

`qsort` 的比较函数约定：小于返回负数、等于返回 0、大于返回正数。直接写 `return a - b;` 在两数相减溢出时会返回错误符号，所以用 `(a > b) - (a < b)` 这种「三值化」写法。

声明函数指针时最容易记错优先级：`int *f(int)` 是返回 `int*` 的函数，`int (*f)(int)` 才是函数指针。typedef 能大幅降低可读性负担：`typedef void (*handler_t)(void *ctx);` 之后 `handler_t h;` 就是完整声明。

### inline 与 noreturn

`inline` 只是「建议内联」，是否真的展开由编译器决定。在 C 里它有链接相关的复杂含义：`static inline` 放在头文件里最安全（每个翻译单元各一份），`inline` 加外部定义则要配合 `extern inline` 的规则，写错了会重复定义。写库头文件时统一用 `static inline` 或把定义放进 `.c` 文件。

`_Noreturn`（C11）告诉编译器这个函数不返回，优化器可以省掉返回路径的检查，`switch` 中调用的情况也更清晰。C23 起推荐写 C++ 风格的属性 `[[noreturn]]`，两者等价，GCC 15 与 Clang 20 都支持。`abort`、`exit`、`longjmp` 都是这样的函数。

```c title="noreturn.c"
#include <stdio.h>
#include <stdlib.h>

[[noreturn]] static void die(const char *msg)
{
    fprintf(stderr, "fatal: %s\n", msg);
    exit(EXIT_FAILURE);
}

int main(void)
{
    if (1 > 2)
        die("impossible");      /* 不会执行 */
    puts("done");
    return 0;                   /* 收敛控制流，去掉 -Wreturn-type */
}
```

声明成 `[[noreturn]]` 的函数如果真的返回了，是未定义行为。编译器会据此认定后续代码不可达。

## 小结

- 悬垂 `else` 属于最近的内层 `if`，加花括号消除歧义；`switch` 的贯穿用 `[[fallthrough]]` 显式标注，别再依赖注释。
- `for` 里声明循环变量（C99），作用域控制在循环内；`break` 只跳出最内层，`continue` 跳到下一轮更新。
- `goto` 唯一值得使用的场景是函数末尾的统一清理，所有资源先置空、按相反顺序释放。
- 作用域、存储期、链接是三个独立概念；`static` 在函数内、文件作用域、数组参数三处含义完全不同。
- 参数全部按值传递，数组名退化为指针；返回指向局部变量的指针是悬垂指针。
- 递归深度受栈大小限制，C 不保证尾递归优化，需要深度控制就改成循环。
- `va_arg` 的类型必须与默认实参提升后的类型一致，重复读取 `va_list` 前要 `va_copy`。
- 函数指针用 typedef 简化，`qsort` 的比较函数用三值化返回避免溢出。
