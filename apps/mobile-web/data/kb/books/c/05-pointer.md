## 指针就是一个地址，加一个类型

指针变量里存的只是内存地址——一个整数。真正决定行为的是**类型**：它告诉编译器解引用时读几个字节、如何解释这串位、`+1` 走多远。`int *p` 与 `char *p` 里存的地址可能相同，但 `*p` 的语义、`p + 1` 的步长完全不同。

这个「地址 + 类型」的组合，是 C 全部威力和全部灾难的来源。理解指针的唯一方法，是想清楚每一处：地址指向哪个对象、这个对象活到什么时候、读写越界了没有。

::: key 三条判据
每次写解引用之前问三件事：指针是否非空？它指向的对象仍存活吗？访问范围是否落在对象内？三条都满足，才是合法访问。
:::

### 指针的类型决定什么

解引用 `*p` 按 `p` 的类型读出「`sizeof(*p)` 个字节」，并按该类型解释。指针算术 `p + n` 的位移量是 `n * sizeof(*p)` 字节。所以 `int *` 的 `+1` 是 4 字节，`char *` 的 `+1` 是 1 字节，`struct foo *` 的 `+1` 是 `sizeof(struct foo)` 字节。

```c title="ptr-type.c"
#include <stdio.h>
#include <stdint.h>

int main(void)
{
    uint32_t value = 0x11223344u;
    unsigned char *bytes = (unsigned char *)&value;

    for (size_t i = 0; i < sizeof value; i++)
        printf("%02x ", bytes[i]);
    putchar('\n');                    /* 小端：44 33 22 11 */

    int arr[4] = {10, 20, 30, 40};
    int *pi = arr;
    printf("%d\n", *(pi + 1));
    return 0;
}
```

通过 `unsigned char *` 查看对象的字节表示（type punning 的字节视角）是标准明确允许的：C 规定字符类型可以访问任意对象的字节表示。但由此也暴露了字节序问题——小端机器上最小值在低地址，大端相反。

### 数组与指针：退化的规则

数组名在**大多数**表达式里会退化成指向首元素的指针，`a` 等价于 `&a[0]`，类型从 `int[4]` 变成 `int *`。只有少数例外它保持数组类型：

- `sizeof a` 得到整个数组的字节数，不是指针大小。
- `&a` 的类型是「指向整个数组的指针」`int (*)[4]`，不是 `int **`。
- `a` 作为字符串字面量参与初始化时，长度按整个字面量计。

正是这组例外，造成了下面这句经典统计：`sizeof(a) / sizeof(a[0])` 在同一个文件里能算对元素个数，一旦 `a` 作为参数传进函数，就变成了 `sizeof(int *) / sizeof(int)`，结果永远小于等于 2。

```c title="decay.c"
#include <stdio.h>

static void f(int a[4])
{
    /* a 是指针，sizeof 得到指针大小 */
    printf("in f:    sizeof(a) = %zu\n", sizeof a);
}

int main(void)
{
    int a[4] = {1, 2, 3, 4};
    printf("in main: sizeof(a) = %zu\n", sizeof a);
    f(a);
    return 0;
}
```

函数里要拿到数组长度，只能另传一个 `size_t n` 参数，或者用宏 `#define LEN(a) (sizeof(a) / sizeof((a)[0]))`——但宏只能在数组**还没有退化**的地方使用。

`a[i]` 与 `*(a + i)` 完全等价，这一点来自标准的定义。既然加法满足交换律，`*(a + i)` 等于 `*(i + a)`，于是 `i[a]` 与 `a[i]` 也是同一件事。写 `2[a]` 能编译、能运行，但它只是考试题，不要出现在真实代码里。

```c title="index.c"
#include <stdio.h>

int main(void)
{
    int a[3] = {7, 8, 9};
    printf("%d %d %d\n", a[1], *(a + 1), 1[a]);
    return 0;
}
```

二维数组的退化规则更高一层。`int a[3][4]` 的元素类型是 `int[4]`，数组名退化为 `int (*)[4]`——**指向含 4 个 int 的数组的指针**，不是 `int **`。`int **` 是「指向一个存着 `int *` 的位置」，与二维数组的内存布局完全不同。

```c title="matrix.c"
#include <stdio.h>

static void print_row(const int (*row)[4])
{
    for (int j = 0; j < 4; j++)
        printf("%d ", (*row)[j]);
    putchar('\n');
}

int main(void)
{
    int a[3][4] = {
        {1, 2, 3, 4},
        {5, 6, 7, 8},
        {9, 10, 11, 12},
    };
    print_row(&a[1]);       /* 类型是 int (*)[4] */
    printf("%zu %zu\n", sizeof a, sizeof *a);
    return 0;
}
```

`sizeof a` 是 48，`sizeof *a` 是 16——`*a` 的类型是 `int[4]`。矩阵按行优先连续存放，这是传二维数组给函数时必须保留第二维长度、并且写法是 `int (*)[4]` 的原因。

### 数组指针与指针数组

`int (*p)[4]` 是**数组指针**：指向一个含 4 个 int 的数组，`p++` 前进 16 字节。`int *p[4]` 是**指针数组**：一个包含 4 个 `int *` 的数组。两者只差一对括号，含义天差地别。

| 声明 | 读法 | `p + 1` 前进 |
| --- | --- | --- |
| `int (*p)[4]` | p 是指针，指向一个含 4 个 int 的数组 | 16 字节 |
| `int *p[4]` | p 是数组，含 4 个指向 int 的指针 | 不适用，元素各 8 字节 |
| `int *(*p)[4]` | p 是指针，指向含 4 个 int 指针的数组 | 32 字节 |
| `int (*f[4])(int)` | f 是数组，含 4 个返回 int 的函数指针 | 不适用 |

```c title="arr-vs-ptr.c"
#include <stdio.h>

int main(void)
{
    int grid[2][3] = {{1, 2, 3}, {4, 5, 6}};
    int (*rowp)[3] = grid;      /* 数组指针，指向一整行 */
    int *ptrs[2];               /* 指针数组 */

    ptrs[0] = grid[0];
    ptrs[1] = grid[1];

    printf("%d %d\n", rowp[1][2], *ptrs[1]);
    return 0;
}
```

函数指针数组就是「跳转表」，让 `switch` 的多路分支变成一次查表访问。它在状态机、命令行解释器、虚拟机指令分派里是常用写法。

```c title="jump-table.c"
#include <stdio.h>

typedef int (*op_fn)(int, int);

static int op_add(int a, int b) { return a + b; }
static int op_mul(int a, int b) { return a * b; }

int main(void)
{
    static const op_fn table[] = {op_add, op_mul};
    size_t count = sizeof table / sizeof table[0];

    size_t idx = 1;
    if (idx < count)
        printf("%d\n", table[idx](6, 7));
    return 0;
}
```

### 指针与 const，从右往左读

`const` 修饰的是「它左边最近的类型」；如果 `const` 在最左边，修饰的是它右边的类型。更稳的读法是：**从变量名开始，从右往左读，遇到 `*` 停一下**。

| 声明 | 读法 | 能改指针？ | 能改指向的内容？ |
| --- | --- | --- | --- |
| `const int *p` | p 指向 const int | 能 | 不能 |
| `int *const p` | p 是 const 的指针，指向 int | 不能 | 能 |
| `const int *const p` | p 是 const 指针，指向 const int | 不能 | 不能 |
| `char *const *p` | p 指向「const 的 char 指针」 | 能 | 能改 `*p` 的 char，不能改 `(*p)` 本身 |
| `const char **p` | p 指向「指向 const char 的指针」 | 能 | 不能改字符，能改 `*p` |

```c title="const-ptr.c"
#include <stdio.h>

static void show(const char *name)
{
    printf("%s\n", name);
    /* name[0] = 'X';    错：内容不可改 */
}

int main(void)
{
    char buf[] = "hello";
    const char *a = buf;      /* 内容只读 */
    char *const b = buf;      /* 指针只读 */
    char *const *c = &b;      /* 指向一个只读指针 */

    a = "world";              /* 改建指针：允许 */
    (*c)[0] = 'H';            /* 经二级指针内容可改：允许 */
    show(a);
    puts(b);
    return 0;
}
```

函数参数写成 `const T *` 是接口文档：调用者知道函数不会修改数据。在 `char **argv` 这类场合，把它改成 `char *const *argv` 会改变接口语义，不要随手动。

::: warn 不要靠 cast 去掉 const
把 `const int *` 强转成 `int *` 再写，如果原对象真的是 `const` 定义的（或存放在只读段），写操作是未定义行为，通常表现为段错误。`const` 一旦加上，就当作契约执行。
:::

### void * 与通用指针

`void *` 是「无类型指针」，用来装任意类型的地址。C 允许 `void *` 与任何对象指针**隐式**互转，不需要强制转换：`int *p = malloc(n);` 是合法的，`t = malloc(...)` 前不用写 `(int *)`。反过来，`void *` 不能解引用——它不知道要读几个字节——也不能做指针算术（GNU 扩展把 `void *` 当 `char *` 算，但那是扩展）。

`(void)0` 是一个常见技巧：展开成「不产生任何效果、但后面仍要跟一个分号」的表达式，用来在功能被禁用时让宏调用仍然语法合法。标准库的 `assert` 在定义了 `NDEBUG` 时正是展开成 `((void)0)`。

```c title="voidptr.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static void *dup_block(const void *src, size_t n)
{
    void *dst = malloc(n);
    if (dst)
        memcpy(dst, src, n);
    return dst;
}

int main(void)
{
    int origin = 42;
    int *copy = dup_block(&origin, sizeof origin);   /* 无需 cast */
    if (copy) {
        printf("%d\n", *copy);
        free(copy);
    }

#ifdef NDEBUG
#define CHECK(e) ((void)0)
#else
#define CHECK(e) ((e) ? (void)0 : (void)puts("check failed"))
#endif
    CHECK(origin == 42);
    return 0;
}
```

`void *` 的代价是丢掉了类型信息：从 `void *` 拿回来时必须自己保证 `(int *)` 的转换与原始类型一致，否则是违反严格别名规则（strict aliasing）的未定义行为。需要保存类型时，用带标签的联合体（第 7 章）或回调加参数，别裸传 `void *` 走遍天下。

### 多级指针：修改调用者的指针

按值传递意味着函数拿到的是指针的**副本**。要让函数修改调用者手里的指针，必须把那个指针的地址传进去，参数类型于是变成「指针的指针」。

最常见的场景是「分配缓冲区并返回」：函数用 `char **out` 写回分配结果，用返回值报告错误码。

```c title="double-ptr.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static int make_message(char **out, const char *who)
{
    size_t n = strlen(who) + 16;
    char *buf = malloc(n);
    if (!buf)
        return -1;
    snprintf(buf, n, "hello, %s", who);
    *out = buf;
    return 0;
}

int main(void)
{
    char *msg = NULL;
    if (make_message(&msg, "c23") == 0)
        puts(msg);
    free(msg);
    return 0;
}
```

坑在这里：如果函数在失败路径上提前返回且从未给 `*out` 赋值，而调用者传入的是未初始化的指针，函数返回后那个指针仍是垃圾值；如果函数把 `*out` 先写成本地临时变量再出错，调用者手上就是悬垂指针。约定是「调用者入口置空、函数失败时不修改（或清空）、成功时恰好赋值一次」，并用返回值区分成功与失败。

链表头指针的修改、`strtok_r` 类迭代器中「保存位置的指针」、argv 的遍历，都需要二级指针。三级指针通常意味着接口设计出了问题，先考虑把 `T **` 封装进一个结构体。

### 指针的典型陷阱

下标越界、解引用未初始化指针、跨对象相减、解引用 `NULL`、使用已释放的内存——这五类占了 C 崩溃现场的大多数。标准对它们的定性如下：

| 行为 | 标准定性 | 典型现象 |
| --- | --- | --- |
| 读未初始化指针 | 未定义行为 | 随机崩溃或读到垃圾 |
| 解引用 `NULL` | 未定义行为 | 段错误（常见但不是保证） |
| `a + n` 越出数组（含 `a[n]` 位置） | 未定义行为 | 静默改坏相邻内存 |
| 两个不同数组的指针相减 | 未定义行为 | 得到无意义的差值 |
| 使用已 `free` 的内存（悬垂指针） | 未定义行为 | 数据被复用、重复释放 |

前四项的共同防御手段是「每次解引用前检查来源」，而最有效的是让工具帮你打仗：`-fsanitize=address,undefined` 能在越界、悬垂指针、空指针、对齐、有符号溢出发生时立刻终止并打印调用栈。详见第 6 章与第 17 章。

```c title="dangling.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

int main(void)
{
    char *p = malloc(8);          /* 未检查返回值 */
    if (!p)
        return 1;
    strcpy(p, "abc");
    free(p);
    /* puts(p);   悬垂指针：p 已失效，读它是 UB */
    p = NULL;                     /* 显式清空，防止误用 */

    int n = 4;
    int *q = &n;
    *q += 1;
    printf("%d\n", n);
    return 0;
}
```

### 一组经典指针题

**`*p++`、`(*p)++`、`++*p` 的区别。** 后缀 `++` 的优先级高于一元 `*`，所以 `*p++` 是 `*(p++)`：先取指针值再自增，表达式值是指针**原来**指向的对象。`(*p)++` 先把指针解引用，再对对象做后缀自增，指针不动、对象加一。`++*p` 是 `++(*p)`，对象先加一再取值。

```c title="inc-dec.c"
#include <stdio.h>

int main(void)
{
    int arr[3] = {10, 20, 30};
    int *p = arr;

    int a = *p++;            /* a = 10，p 指向 arr[1] */
    int b = (*p)++;          /* b = 20，arr[1] 变成 21 */
    int c = ++*p;            /* arr[1] 变成 22，c = 22 */

    printf("%d %d %d | %d %d %d\n",
           a, b, c, arr[0], arr[1], arr[2]);
    printf("%td\n", p - arr);   /* 1 */
    return 0;
}
```

想避免这种歧义，一个语句里只对同一个指针或对象做一次自增，用临时变量拆开写。现代编译器的 `-Wsequence-point` 会警告未定义顺序的多次修改。

**`sizeof(数组)` 与 `sizeof(指针)`。** 同上所述，数组名在 `sizeof` 中保持数组类型；传参后变成指针。`sizeof("hello")` 是 6，因为字符串字面量的类型是 `char[6]`。

**`char s[] = "abc"` 与 `char *s = "abc"` 的可修改性。** 前者在栈上分配 4 个字节并拷贝字符，`s[0] = 'X'` 合法。后者让指针指向**字符串字面量**，字面量的类型是 `const char[]`——但为了兼容旧的 `char *` 代码，标准允许指针类型写 `char *`，写它却是未定义行为。实际在 Linux 上字符串常量放在只读段，写入直接段错误。

```c title="str-literal.c"
#include <stdio.h>

int main(void)
{
    char s[] = "abc";     /* 数组：可写副本，4 字节 */
    char *t = "abc";      /* 指向只读字面量，别写它 */

    s[0] = 'X';
    printf("%s %s\n", s, t);
    printf("%zu %zu\n", sizeof s, sizeof t);   /* 4 8 */
    return 0;
}
```

现代写法是 `const char *t = "abc";`，让编译器帮你挡住写入。需要可修改时用数组，需要共享只读文本时用 `const char *`。

## 小结

- 指针是「地址 + 类型」：类型决定解引用读几字节、指针算术的步长，地址决定指向哪个对象。
- 数组名在 `sizeof`、`&`、字符串初始化以外的场合退化为首元素指针；二维数组退化为 `int (*)[4]`，绝不是 `int **`。
- `a[i]`、`*(a+i)`、`i[a]` 三者等价；数组指针 `int (*p)[4]` 与指针数组 `int *p[4]` 只差一对括号。
- `const` 一律从右往左读，修饰的是它左边的类型；用 cast 去掉 `const` 再写是未定义行为。
- `void *` 承载任意对象地址、可隐式转换，但不能解引用、不能做指针算术，取回类型要自己保证。
- 修改调用者的指针必须传二级指针，约定「入口置空、失败不改、成功赋值一次」。
- 越界、空指针、悬垂指针、跨对象相减都是未定义行为，靠 sanitizer 在开发期拦截最划算。
- 自增与解引用的组合优先加括号；字符串字面量不可写，需要可写文本就用数组。
