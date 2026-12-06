## 内存不是一块，是几块性质不同的区域

一个 C 程序运行时，进程拿到的虚拟地址空间被分成若干段，每段的用途、权限、生命周期都不同。理解这些分界，才能回答「这个变量放在哪」「出了段错误该怀疑谁」「为什么局部数组一大就崩」。

```text title="layout.txt"
高地址
+--------------------------+
|  栈 stack                 |  局部变量/返回地址/栈帧  读写  自动回收
|        |                 |  向下增长，默认约 8 MiB
|        v                 |
+--------------------------+
|                          |
|  堆 heap（向上增长）       |  malloc/calloc/realloc  读写  手动 free
|                          |
+--------------------------+
|  bss（未初始化的全局变量）  |  零初始化，不占文件空间
+--------------------------+
|  data（已初始化的全局变量） |  初始值随程序加载
+--------------------------+
|  rodata（只读数据）        |  字符串字面量、常量表  只读
+--------------------------+
|  text（机器码）            |  代码，只读可执行
+--------------------------+
低地址
（注：图中各区宽度不代表实际大小比例）
```

| 段 | 内容 | 权限 | 生命周期 |
| --- | --- | --- | --- |
| text | 编译后的指令 | 读、执行 | 进程始终 |
| rodata | 字符串字面量、常量表 | 只读 | 进程始终 |
| data | 有初值的全局与 static 变量 | 读写 | 进程始终 |
| bss | 无初值或被零初始化的全局与 static | 读写 | 进程始终 |
| heap | `malloc` 系分配 | 读写 | 从分配到 `free` |
| stack | 局部变量、调用帧 | 读写 | 从进入作用域到离开 |

坑在这里：把局部变量的地址返回、把局部数组当长期存储、写字符串字面量——这三件事分别踩了栈、栈、只读段三处不同的雷，但编译器对第二种常常只给一个「返回局部变量地址」的警告，对第三种完全沉默。

### 栈：函数调用的工作台

每次函数调用在栈上压入一个**栈帧**（frame）：参数、返回地址、保存的寄存器、局部变量。函数返回时帧被弹出，帧内所有自动变量的生命周期同时结束。栈的分配与释放只是移动一个栈指针，代价极低，这也是局部变量是 C 默认选择的原因。

栈溢出（stack overflow）有三个常见来源：

- 局部大数组：`char buf[4 * 1024 * 1024];` 直接占用 4 MiB 栈空间，递归几层就超限。
- 无限递归：缺了终止条件，或终止条件写错导致永远不满足。
- 深递归加大的帧：每层几十字节，深度十万层同样出界。

```c title="stack-overflow.c"
#include <stdio.h>

static int depth = 0;

static long unwind(int n)
{
    char pad[1024];          /* 每层 1 KiB 帧 */
    pad[0] = (char)n;
    depth++;
    return (n > 0) ? unwind(n - 1) + pad[0] : 0;
}

int main(void)
{
    long r = unwind(100000);  /* 深度 10 万：约 100 MiB，必炸 */
    printf("%ld %d\n", r, depth);
    return 0;
}
```

在 Linux 上典型的崩溃是 `Segmentation fault`，用 `-fsanitize=address` 运行能看到 `stack-overflow` 报告并给出调用深度。嵌入式系统里栈常只有几 KiB，局部数组必须严格计算大小，`-fstack-usage` 可以打印每个函数的栈帧大小。

::: warn 不要返回局部变量的地址
`int *f(void) { int x = 1; return &x; }` 返回后 `x` 已失效，调用者解引用它就是未定义行为。要让返回值长期有效，用 `static` 局部变量（但不可重入）、调用者提供的缓冲区、或 `malloc`。VLA 与非 VLA 局部变量同理。
:::

### 堆：手动管理的生命周期

堆上的内存由 `malloc`、`calloc`、`realloc` 分配，由 `free` 释放，生命周期完全由程序员控制。标准库函数里 `strdup`、`getline` 这类返回动态内存的接口由 POSIX 规定，需要在源文件开头 `#define _POSIX_C_SOURCE 200809L` 才能在 glibc 上声明出来。

```c title="heap.c"
#include <stdio.h>
#include <stdlib.h>

int main(void)
{
    size_t n = 16;
    int *arr = calloc(n, sizeof *arr);   /* 清零，乘法溢出由实现防护 */
    if (!arr) {
        perror("calloc");
        return 1;
    }

    for (size_t i = 0; i < n; i++)
        arr[i] = (int)i * 2;

    size_t grown = n * 2;
    int *tmp = realloc(arr, grown * sizeof *tmp);
    if (!tmp) {
        free(arr);                       /* 原内存仍有效，必须释放 */
        return 1;
    }
    arr = tmp;
    n = grown;

    printf("%d %d\n", arr[0], arr[n - 1]);
    free(arr);
    arr = NULL;                          /* 防悬垂 */
    return 0;
}
```

几条必须遵守的规则：

- **检查返回值**。`malloc` 失败返回 `NULL`，不检查等于把空指针往下传。
- **`sizeof` 与元素个数**。`malloc(n * sizeof(int))` 比 `malloc(n * 4)` 可维护；分配时用 `sizeof *p` 这种「以指针为模板」的写法，改类型时不会漏改。
- **`realloc` 失败时原指针仍然有效**。所以先存到 `tmp`，成功后再赋回，否则内存泄漏。
- **`free(NULL)` 是合法的空操作**，所以 `free` 后置 `NULL` 能让重复释放变得安全。
- **乘法溢出**。`n * sizeof(T)` 在上亿元素时会溢出为小值，分配成功但不够用。glibc 的扩展函数 `reallocarray(nmemb, size)` 会先把乘法结果按溢出检查；可移植的写法是先用 `<stdckdint.h>` 的 `ckd_mul` 算总数再分配。
- **`malloc(0)`** 允许返回 `NULL` 或一个可以传给 `free` 的指针，取决于实现；无论哪种，这个指针都不能解引用。

`calloc(n, size)` 在 C 语言层面会执行乘法并把结果清零；实现通常自己处理溢出（glibc 会返回 `NULL`）。用 `calloc` 代替「`malloc` 加 `memset`」更简洁，还能顺带得到全零的初始状态。

### 常见错误速查

| 错误 | 后果 | 修复 |
| --- | --- | --- |
| 内存泄漏 | 进程内存持续增长直到 OOM | 分配与释放成对出现，统一在 `out:` 标签释放 |
| 重复释放 | 破坏分配器元数据，随机崩溃 | `free` 后立即置 `NULL` |
| 悬垂指针 | 读写已回收的内存，数据被复用 | 置空，或改所有权由单一方负责 |
| 野指针 | 解引用未初始化指针 | 声明即初始化 `= NULL` |
| 越界写 | 覆盖相邻对象或分配器头部 | 用 ASan 捕获，循环边界用 `< n` |
| `malloc(sizeof(ptr))` | 只分配了一个指针大小 | 用 `sizeof *ptr` 或 `sizeof(T) * n` |
| `malloc(0)` 后解引用 | UB | 明确拒绝零长度，或按 1 处理 |
| 忘记检查 `malloc` | 空指针解引用 | 每次分配后判断 |

### 一个最小 arena 分配器

频繁 `malloc`/`free` 小块内存（比如解析器构造一堆小节点）时，分配器开销与内存碎片会成为瓶颈。arena（区域分配器）的思路是：一次性向系统申请一大块，之后所有分配只是「移动指针」，最后整体释放，不单独回收。

```c title="arena.c"
#include <stdalign.h>
#include <stddef.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>

typedef struct {
    unsigned char *buf;
    size_t cap, used;
} arena;

static int arena_init(arena *a, size_t cap)
{
    a->buf = malloc(cap);
    a->cap = cap;
    a->used = 0;
    return a->buf ? 0 : -1;
}

static void *arena_alloc(arena *a, size_t size)
{
    size_t align = alignof(max_align_t);
    size_t off = (a->used + align - 1) & ~(align - 1);
    if (size > a->cap || off > a->cap - size)
        return NULL;
    a->used = off + size;
    return a->buf + off;
}

static void arena_reset(arena *a)
{
    a->used = 0;             /* O(1) 回收全部对象 */
}

static void arena_free(arena *a)
{
    free(a->buf);
    a->buf = NULL;
    a->cap = a->used = 0;
}

int main(void)
{
    arena a;
    if (arena_init(&a, 4096) != 0)
        return 1;

    for (int i = 0; i < 10; i++) {
        int *p = arena_alloc(&a, sizeof *p);
        if (!p)
            break;
        *p = i;
        printf("%d ", *p);
    }
    putchar('\n');

    arena_reset(&a);         /* 全部一起还，不需要逐个 free */
    arena_free(&a);
    return 0;
}
```

这个实现对每个请求按 `max_align_t` 对齐，拒绝放不下的请求，回收只能是「全部」或「没有」。它适合**阶段性、生命周期一致**的对象：解析一次请求的全部 AST 节点、一帧渲染的全部临时数据结构、编译单个翻译单元。不适合大小差异极大或需要单独释放长寿命对象的场景，那些场合用带 size class 的池分配器或直接回退到 `malloc`。

::: tip 什么时候值得自己写分配器
先用 `perf` 或 `valgrind --tool=massif` 证明 `malloc` 是瓶颈，再动手。多数业务代码里，连续存放（数组、`realloc` 增长的动态数组）带来的收益远大于换分配器。
:::

### 字符串与缓冲区

C 字符串是「以 `'\0'` 结尾的 `char` 数组」，没有长度字段。这让边界处理成为第一要务。

```c title="buffers.c"
#include <stdio.h>
#include <string.h>

int main(void)
{
    char buf[16];

    int n = snprintf(buf, sizeof buf, "value=%d", 123456789);
    if (n < 0 || (size_t)n >= sizeof buf)
        puts("被截断，或格式化失败");
    printf("[%s] 需要 %d 字节\n", buf, n);

    char cpy[16];
    memcpy(cpy, buf, strlen(buf) + 1);   /* 手动拷贝长度 */
    puts(cpy);
    return 0;
}
```

`snprintf` 返回「假如空间足够时本该写入的字符数」（不含结尾 `'\0'`），并且保证写入不超过缓冲区，截断时一定会以 `'\0'` 结尾。用它判断是否截断的标准写法是 `(size_t)n >= sizeof buf`。注意 `n < 0` 表示编码错误（宽字符转换失败时），也要单独处理。

`strcpy` 不知道目标缓冲区大小，`strncpy` 在截断时不补 `'\0'`、且会把剩余空间全部填零，两者都不该在新代码里出现。复制已知长度的内存用 `memcpy`，它不关心 `'\0'`、不检查重叠；源与目标可能重叠时用 `memmove`。

结构体整体赋值（`dst = src`）会拷贝所有成员，但填充字节（padding）的值是未定义的。所以比较两个结构体不能用 `memcmp`，必须逐字段比较，否则未初始化的填充字节会让「内容相同」的两份数据判为不等。

```c title="struct-copy.c"
#include <stdio.h>
#include <string.h>

struct point {
    int x;
    int y;
};

static int point_equal(const struct point *a, const struct point *b)
{
    return a->x == b->x && a->y == b->y;
}

int main(void)
{
    struct point p1 = {1, 2};
    struct point p2;
    p2 = p1;                       /* 整体赋值，包含填充 */
    printf("%d\n", point_equal(&p1, &p2));
    return 0;
}
```

### 一次完整的排错流程

内存 bug 的共同特征是「症状与原因隔得很远」：越界写在半小时后崩，泄漏在跑了几小时后 OOM。正确的流程不是靠读代码猜，而是让工具把「写入点」和「崩溃点」对起来。

先看一个最小可复现的例子，它有一个经典的差一错误：

```c title="buggy.c"
#include <stdio.h>
#include <stdlib.h>

int main(void)
{
    int *a = malloc(4 * sizeof *a);
    if (!a)
        return 1;
    for (int i = 0; i <= 4; i++)   /* 应为 i < 4 */
        a[i] = i;
    printf("%d\n", a[3]);
    free(a);
    return 0;
}
```

第一步，用 ASan 重新编译运行：

```bash title="asan.sh"
gcc -std=c23 -Wall -Wextra -g -O1 \
    -fsanitize=address,undefined -fno-omit-frame-pointer \
    buggy.c -o buggy-asan
./buggy-asan
```

输出会直接指出 `WRITE of size 4`、地址、`allocated by thread T0 here` 的分配位置，以及出错的源文件行号 `buggy.c:10` 和它相对分配块的偏移 `0 bytes after 4-byte region`。

第二步，如果是泄漏而不是越界，ASan 的 `detect_leaks=1`（Linux 上默认开启）会在程序退出时打印泄漏栈；或者用 valgrind：

```bash title="valgrind.sh"
valgrind --leak-check=full --show-leak-kinds=all --track-origins=yes \
    ./buggy
```

第三步，修复并回归：把循环改成 `i < 4`，重跑 sanitizer 直到干净，再把「分配后按元素个数循环」写成固定模式——`for (size_t i = 0; i < n; i++)` 且只用一个 `n` 表示元素个数。最后再跑一次不带 sanitizer 的发布构建，确认性能与行为没有变化。

常见的 sanitizer 开关与它们覆盖的问题：

| 选项 | 捕获 | 开销 |
| --- | --- | --- |
| `-fsanitize=address` | 越界、UAF、double free、泄漏 | 约 2 倍 |
| `-fsanitize=undefined` | 有符号溢出、空指针、对齐、移位越界 | 低 |
| `-fsanitize=thread` | 数据竞争 | 约 5 到 10 倍 |
| `valgrind` | 未初始化读、越界、泄漏 | 约 20 到 50 倍 |

开发与测试阶段默认打开前两个，CI 里跑一遍带 sanitizer 的单元测试，是性价比最高的防御。GDB、`core dump`、`gdb -p` 附加进程等完整排错手段放在第 17 章。

## 小结

- 地址空间分为 text、rodata、data、bss、heap、stack，权限与生命周期各不相同；段错误的定位从「这个地址属于哪一段」开始。
- 栈帧随函数返回自动失效；返回局部变量地址、局部大数组、深递归是栈溢出的三大来源。
- 堆内存由 `malloc` 系分配、`free` 手动回收；检查返回值、用 `sizeof *p`、`realloc` 先存临时指针是三件必做的事。
- 泄漏、重复释放、悬垂、野指针、越界、`malloc(0)` 都有对应的固定防御写法，`free` 后置 `NULL` 能挡住其中两类。
- arena 分配器适合生命周期一致的小对象批量创建与整体回收，选择它之前先用工具确认分配器是瓶颈。
- `snprintf` 的返回值表示「本应写入的长度」，大于等于缓冲区大小就是被截断了。
- 结构体赋值会拷贝填充字节，比较结构体要逐字段进行，不能用 `memcmp`。
- 排错流程：ASan 复现并获得写入点与分配点的双向信息、修复、重跑直到干净；valgrind 补充未初始化读与泄漏的细节。
