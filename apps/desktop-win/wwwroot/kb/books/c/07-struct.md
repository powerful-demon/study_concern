## 结构体是「一段有名字的内存」

结构体把若干个成员排成一块连续内存，成员按声明顺序排列，中间按各自对齐要求插入填充字节。这两句话几乎解释了结构体的全部坑：大小不等于成员大小之和、重复声明同样的成员不合法、两个「看起来一样」的结构体布局可能不同。

::: key 先记住界面的约定
`sizeof(struct T)` 只保证「不小于成员大小之和」，具体数值由编译器决定。凡是把结构体直接写进文件、发到网络、映射到硬件寄存器的代码，都必须用 `static_assert`、`offsetof` 或显式序列化来锁定布局。
:::

### 定义与初始化

```c title="struct-basic.c"
#include <stdio.h>

struct point {
    int x;
    int y;
};

struct rect {
    struct point top_left;
    struct point bottom_right;
    unsigned int rgb;
};

int main(void)
{
    struct point a = {1, 2};                       /* 按顺序 */
    struct point b = {.y = 5, .x = 3};             /* 指定初始化器 */
    struct rect r = {
        .top_left = {0, 0},
        .bottom_right = {.x = 10, .y = 20},
        .rgb = 0xFF8800u,
    };
    printf("%d %d %d\n", a.x, b.x, b.y);
    printf("%d %d\n", r.bottom_right.x, r.bottom_right.y);
    return 0;
}
```

指定初始化器（designated initializer，C99 起）用 `.成员名 =` 赋值，未指定的成员被零初始化。它的好处是成员顺序变化不会让初始化错位，可读性也高；顺序初始化 `{1, 2}` 一旦结构体加了成员就全错位，是重构时的定时炸弹。

结构体内可以包含数组成员、指针成员，也可以是结构体数组：

```c title="struct-mixed.c"
#include <stddef.h>
#include <stdio.h>

#define NAME_MAX 32

struct device {
    char name[NAME_MAX];
    int ids[4];
    const char *vendor;
    size_t count;
};

int main(void)
{
    struct device d = {
        .name = "sensor0",
        .ids = {10, 11, 12, 13},
        .vendor = "acme",
        .count = 4,
    };
    printf("%s %s %d\n", d.name, d.vendor, d.ids[2]);
    printf("%zu\n", offsetof(struct device, vendor));
    return 0;
}
```

### 自引用结构：链表与树

结构体不能直接包含自己（大小会无限递归），但可以包含指向自己类型的指针。这正是链表与树的定义方式。

```c title="linked-list.c"
#include <stdio.h>
#include <stdlib.h>

struct node {
    int value;
    struct node *next;      /* 指针：大小固定，允许自引用 */
};

static struct node *push_front(struct node *head, int value)
{
    struct node *n = malloc(sizeof *n);
    if (!n)
        return head;
    n->value = value;
    n->next = head;
    return n;
}

static void free_list(struct node *head)
{
    while (head) {
        struct node *next = head->next;
        free(head);
        head = next;
    }
}

int main(void)
{
    struct node *head = NULL;
    for (int i = 3; i > 0; i--)
        head = push_front(head, i);
    for (struct node *p = head; p; p = p->next)
        printf("%d ", p->value);
    putchar('\n');
    free_list(head);
    return 0;
}
```

二叉树同理，用两个孩子指针。和链表的坑一样：释放要把 `next` 先存出来；插入失败要有明确的返回约定（这里用返回原头结点表示失败）。

### 传参与返回的开销

结构体按值传参时，整块内存被复制到栈帧上；按值返回时，整块内存又被复制回调用者（大结构体通常通过隐藏的返回缓冲区，省到一次拷贝，但语义上仍是值语义）。

| 方式 | 拷贝量 | 适合 |
| --- | --- | --- |
| `void f(struct T s)` | 整个结构体 | 小结构体（不超过 2 到 4 个机器字） |
| `void f(const struct T *s)` | 一个指针 | 大结构体、需要修改、或要求零拷贝 |
| `struct T f(void)` | 整个结构体（可能省略一次） | 构造小对象，语义清晰 |
| `int f(struct T *out)` | 一个指针加写入 | 大结构体、需要错误码，允许原地构造 |

`const struct T *` 既能避免拷贝、又能承诺不修改，是库接口的主流写法。小尺寸的结构体（比如两个 `int` 或一个复数）按值传反而更快，因为省去了解引用和别名分析的间接成本——具体以测量为准。

### 内存对齐

| 成员顺序 | 64 位常见布局（`int` 4 字节、`char` 1 字节） | 大小 |
| --- | --- | --- |
| `char; int; char` | 1 + 3 填充 + 4 + 1 + 3 尾部填充 | 12 |
| `int; char; char` | 4 + 1 + 1 + 2 尾部填充 | 8 |

对齐（alignment）指对象地址必须是某数的整数倍。`int` 通常要求 4 字节对齐，`double` 8 字节，`_Alignof(T)` 给出具体值。结构体的对齐等于各成员对齐的最大值，大小再补到该值的整数倍，以便数组中的下一个元素也对齐。

C23 把 `_Alignof` 改名为 `alignof`，`stdalign.h` 里的 `alignas`、`alignof` 宏直接可用：

```c title="alignment.c"
#include <stdalign.h>
#include <stddef.h>
#include <stdio.h>

struct bad {
    char a;        /* 偏移 0 */
    int b;         /* 偏移 4（3 字节填充） */
    char c;        /* 偏移 8 */
    /* 尾部填充 3 字节，使 sizeof 为 4 的倍数 */
};

struct good {
    int b;         /* 偏移 0 */
    char a;        /* 偏移 4 */
    char c;        /* 偏移 5 */
    /* 尾部填充 2 字节 */
};

static_assert(sizeof(struct good) <= sizeof(struct bad),
              "good 不应比 bad 更大");

int main(void)
{
    printf("alignof int   = %zu\n", alignof(int));
    printf("sizeof bad    = %zu\n", sizeof(struct bad));
    printf("sizeof good   = %zu\n", sizeof(struct good));
    printf("offset bad.c  = %zu\n", offsetof(struct bad, c));
    printf("offset good.c = %zu\n", offsetof(struct good, c));
    return 0;
}
```

在 64 位常见布局（`int` 4 字节、`char` 1 字节）：`struct bad` 为 `1 + 3 填充 + 4 + 1 + 3 填充 = 12`，`struct good` 为 `4 + 1 + 1 + 2 填充 = 8`。成员顺序一换，大小少了 4 字节——大量结构体时这是实打实的内存与缓存收益。

实际数值随平台变化（`int` 在嵌入式上可能 2 字节），所以不要写死。用 `offsetof` 打印实际偏移，用 `static_assert` 在编译期校验关键断言。验证布局的代码本身就是最好的文档。

::: tip 排序成员的原则
按对齐从大到小排（指针、`double`、`long`、`int`、`short`、`char`），一般能最小化填充。用 `pahole` 或 `-Wpadded` 检查；注意 `-Wpadded` 会对标准库结构体也报，通常只在本地调试时开。
:::

### 打包与位域

**`#pragma pack`** 与 **`__attribute__((packed))`** 都能取消填充，让结构体逐字节紧凑排列。它们是为处理「外部格式已经规定死布局」的场景而存在的：网络协议报文、磁盘文件格式、硬件寄存器映射。

```c title="packed.c"
#include <stdalign.h>
#include <stddef.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>

struct __attribute__((packed)) wire_hdr {
    uint8_t  version;   /* 偏移 0 */
    uint16_t length;    /* 偏移 1，非对齐 */
    uint32_t magic;     /* 偏移 3，非对齐 */
};

int main(void)
{
    printf("%zu %zu\n", sizeof(struct wire_hdr),
           offsetof(struct wire_hdr, magic));

    unsigned char raw[] = {0x01, 0x02, 0x00, 0xDE, 0xAD, 0xBE, 0xEF};
    struct wire_hdr h;
    memcpy(&h, raw, sizeof h);      /* memcpy 不要求对齐 */
    printf("%u %u %08x\n", h.version, h.length, h.magic);
    return 0;
}
```

代价有三个：

- 非对齐访问。在 x86 上通常能用多条指令拼出结果，在 ARM、RISC-V、MIPS 上会产生硬件异常或被内核处理成极慢的路径，某些平台上直接崩溃。
- `&h.length` 得到的地址不满足 `uint16_t` 的对齐要求，把这个指针传出去就是 UB。
- 复合字面量、数组元素也会被紧凑排列，整个结构体的对齐降为 1，放入别的结构体或映射到 DMA 缓冲区时容易出错。

**位域**（bit-field）让成员只占指定的位数，适合把协议标志位、硬件寄存器字段按位塞进一个整数里。

```c title="bitfield.c"
#include <stdio.h>

struct flags {
    unsigned int ready : 1;
    unsigned int error : 1;
    unsigned int mode  : 3;   /* 0..7 */
    unsigned int seq   : 4;   /* 0..15 */
};

int main(void)
{
    struct flags f = {0};
    f.ready = 1;
    f.mode = 5;
    f.seq = 15;
    printf("%u %u %u\n", f.ready, f.mode, f.seq);
    return 0;
}
```

位域的坑很集中：

- 位域的分配顺序（从低位数起还是高位数起）由实现定义，跨编译器、跨字节序不可移植。
- 相邻位域的打包方式、是否跨存储单元边界，同样由实现定义。
- 不能取位域成员的地址（`&f.mode` 非法），因此不能把位域按指针传递。
- 位域只能声明为 `int`、`unsigned int`、`_Bool`（C23 放宽到任意整数类型），宽度不得超过该类型能容纳的位数。
- 对位域赋值会截断高位，`f.mode = 9` 实际存成 1。

结论：位域适合纯内部使用的紧凑标志，不适合解析外部协议。协议解析用 `uint8_t` 数组加移位和掩码（第 3 章的位运算），或者读入后逐字段显式转换，可读性和可移植性都更好。

### union：一块内存的多种解释

`union` 的成员共享同一块存储，大小等于最大的成员。C99 起，通过一个成员写入、再通过另一个成员读取，是**定义良好**的行为（读出的值依实现而定，类型双关不再是非法的 UB，但读到的内容取决于字节序与表示）。

```c title="union.c"
#include <stdint.h>
#include <stdio.h>

union ipv4 {
    uint32_t raw;
    uint8_t bytes[4];
};

int main(void)
{
    union ipv4 u = {.raw = 0x7F000001u};   /* 127.0.0.1 */
    printf("%u.%u.%u.%u\n", u.bytes[3], u.bytes[2],
           u.bytes[1], u.bytes[0]);        /* 小端才如此 */
    return 0;
}
```

需要同时知道「这块数据是什么类型」时，用**判别式联合**（tagged union）：一个表示当前有效成员的 tag，加上联合体本身。这是 C 里表达「变体类型」的标准方式。

```c title="tagged-union.c"
#include <stdio.h>

enum value_kind { KIND_INT, KIND_DOUBLE, KIND_TEXT };

struct value {
    enum value_kind kind;
    union {
        int as_int;
        double as_double;
        const char *as_text;
    } u;
};

static void print_value(const struct value *v)
{
    switch (v->kind) {
    case KIND_INT:    printf("%d\n", v->u.as_int); break;
    case KIND_DOUBLE: printf("%f\n", v->u.as_double); break;
    case KIND_TEXT:   printf("%s\n", v->u.as_text); break;
    }
}

int main(void)
{
    struct value v = {.kind = KIND_DOUBLE, .u.as_double = 2.5};
    print_value(&v);
    return 0;
}
```

「先看 tag 再读对应的成员」是永远不能忘的纪律。直接读非活动成员的「内容」是合法的类型双关，但把 `int` 成员里的位当成 `double` 解释，几乎必然得到垃圾。

### enum

枚举把一组命名的整数常量组织在一起，本质仍然是整数常量，不是独立类型。

```c title="enum.c"
#include <stdio.h>

/* C23：指定底层类型与固定值，适合序列化与 ABI */
enum status : unsigned char {
    STATUS_IDLE = 0x10,
    STATUS_BUSY = 0x20,
    STATUS_DONE = 0x7F,
};

int main(void)
{
    enum status s = STATUS_BUSY;
    printf("%d %zu\n", s, sizeof(enum status));
    s = 99;                       /* 合法：枚举值就是 int 一类 */
    printf("%d\n", s);
    return 0;
}
```

传统写法 `enum foo { A, B, C };` 的枚举值从 0 开始依次加一，底层类型由实现选择（只需能容纳所有值，实践中通常是 `int`）。C23 允许在枚举名后写 `: 底层类型`，把存储宽度与取值范围钉死，对协议、持久化、跨语言接口最有用。

::: warn enum 没有类型检查
C 的 `enum` 不是类型安全的：`enum A` 和 `enum B` 可以互相赋值（GCC 会给出警告），把任意整数赋给枚举变量在 C 里同样合法，编译器不校验取值范围。要真正约束取值，得在接口层用函数校验，或改用「枚举加查表」。C++ 的强类型枚举语义 C 里没有。
:::

### typedef 与命名

写结构体有两种风格：`typedef struct { ... } T;` 让 `T` 直接是个类型名，省掉 `struct` 关键字；`struct T { ... };` 保留 `struct` 关键字，便于辨识「它是结构体」。两种都能用，项目里统一一种即可。

```c title="typedef-struct.c"
#include <stdbool.h>
#include <stdio.h>

typedef struct Node Node;      /* 前置声明：便于自引用 */

struct Node {
    int value;
    Node *next;                /* 可以省掉 struct */
};

typedef bool (*node_pred)(const Node *n);

static Node *find_if(Node *head, node_pred pred)
{
    for (Node *p = head; p; p = p->next)
        if (pred(p))
            return p;
    return NULL;
}

static bool is_even(const Node *n) { return n->value % 2 == 0; }

int main(void)
{
    Node c = {.value = 4, .next = NULL};
    Node b = {.value = 3, .next = &c};
    Node a = {.value = 2, .next = &b};
    Node *hit = find_if(&a, is_even);
    printf("%d\n", hit ? hit->value : -1);
    return 0;
}
```

`typedef struct Node Node;` 这一行看起来冗余，但它让 `Node` 这个名字在结构体定义**之前**就可用了——自引用、相互引用（`A` 含 `B*`、`B` 含 `A*`）都靠它。直接 `typedef struct { Node *next; } Node;` 在定义内部引用自己是不完整的，C 不允许。

### 用结构体加函数指针模拟面向对象

C 没有类，但「一组数据 + 一组操作」可以用「结构体持有函数指针」表达。把函数指针单独放进一个表（vtable，虚函数表），每个实例指向同一张表，就得到了 C 版本的动态派发。

```c title="vtable.c"
#include <stdio.h>
#include <stdlib.h>

typedef struct Shape Shape;

typedef struct {
    double (*area)(const Shape *self);
    void (*destroy)(Shape *self);
} ShapeVtbl;

struct Shape {
    const ShapeVtbl *vtable;
};

typedef struct {
    Shape base;
    double radius;
} Circle;

static double circle_area(const Shape *self)
{
    const Circle *c = (const Circle *)self;
    return 3.141592653589793 * c->radius * c->radius;
}

static void circle_destroy(Shape *self)
{
    free(self);
}

static const ShapeVtbl circle_vtbl = {circle_area, circle_destroy};

Shape *circle_new(double radius)
{
    Circle *c = malloc(sizeof *c);
    if (!c)
        return NULL;
    c->base.vtable = &circle_vtbl;
    c->radius = radius;
    return &c->base;
}

int main(void)
{
    Shape *s = circle_new(2.0);
    if (!s)
        return 1;
    printf("%f\n", s->vtable->area(s));
    s->vtable->destroy(s);
    return 0;
}
```

要点是「基类结构体必须是第一个成员」，这样 `Shape *` 与 `Circle *` 指向同一地址，把 `Circle *` 转成 `Shape *` 在布局上是合法的。驱动模型的 `file_operations`、网络协议栈的 `netdev_ops`、GUI 框架的 widget 回调，都是这个模式。它比真正的面向对象需要更多的手工纪律：初始化的成员必须齐全（用 `static const` 表保证），析构函数必须负责释放自身与所有成员。

## 小结

- 结构体的填充字节由对齐规则产生，成员从大到小排序通常能减小大小；用 `offsetof` 与 `static_assert` 验证布局，别写死数值。
- 按值传参复制整个结构体，大结构体一律 `const struct T *`；按值返回需要错误码时改用 `int f(struct T *out)`。
- 自引用结构必须用指针成员，前向声明 `typedef struct Node Node;` 让名字在定义前可用。
- `#pragma pack` 与 `__attribute__((packed))` 能压缩布局，代价是非对齐访问；跨机器数据应逐字段序列化，而不是 memcpy 结构体。
- 位域的位序、打包方式由实现定义，适合内部标志，不适合解析外部协议。
- `union` 的成员共享存储，C99 起读写不同成员是定义良好的类型双关；变体数据用带 tag 的判别式联合。
- C23 允许 `enum` 指定底层类型，但枚举值本质上仍是整数，没有类型安全保证。
- vtable 模式把函数指针表挂在结构体首位，是 C 里表达动态派发的标准做法。
