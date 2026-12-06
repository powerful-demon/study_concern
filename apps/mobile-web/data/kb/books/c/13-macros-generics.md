C 没有模板，但有一整套「宏 + 类型系统」的技巧能写出接近泛型的东西。这些技巧在 Linux 内核、SQLite、Redis 里随处可见，学会了能看懂大量高质量 C 代码。

## `_Generic`：按类型分派

C11 引入的 `_Generic` 允许按表达式类型选择不同实现：

```c title="printf 的泛型包装"
#include <stdio.h>

#define DPRINT(expr) _Generic((expr), \
    int:         printf("%d\n", expr), \
    unsigned:    printf("%u\n", expr), \
    long:        printf("%ld\n", expr), \
    long long:   printf("%lld\n", expr), \
    double:      printf("%f\n", expr), \
    const char *: printf("%s\n", expr), \
    default:     printf("<unknown type>\n"))

int main(void)
{
    DPRINT(42);
    DPRINT(3.14);
    DPRINT("hello");
    return 0;
}
```

注意：`_Generic` 的每个分支都会做**语法检查**，但只会**求值**被选中的那一个。所以 `DPRINT(3.14)` 不会把 `%d` 分支执行成未定义行为。

### 用它写一个泛型求和

```c title="sum.h"
#ifndef SUM_H
#define SUM_H

#define SUM_SCALAR(T) \
    static inline T sum_##T(const T *a, size_t n) { \
        T s = (T)0; \
        for (size_t i = 0; i < n; ++i) s += a[i]; \
        return s; \
    }

#define SUM(a, n) _Generic((a), \
    int *:        sum_int, \
    double *:     sum_double, \
    const int *:  sum_int)(a, n)

#endif
```

## `typeof`：拿到表达式的类型

GCC/Clang 的老扩展 `__typeof__` 在 C23 里成为标准的 `typeof`：

```c title="MAX 的完全安全版本"
#include <stdio.h>

/* 用 typeof 声明与参数同类型的临时变量，
   避免 MAX(i++, j++) 把参数求值两次或类型被截断 */
#define MAX(a, b) ({          \
    __typeof__(a) _a = (a);   \
    __typeof__(b) _b = (b);   \
    _a > _b ? _a : _b;        \
})

int main(void)
{
    int i = 1, j = 2;
    printf("%d\n", MAX(i, j));
    return 0;
}
```

`typeof_unqual`（C23）会去掉顶层 `const`/`volatile`：

```c title="typeof_unqual"
const int x = 3;
typeof_unqual(x) y = 4;   /* y 是可写的 int */
y = 5;
```

## 语句表达式：宏里能写多条语句

`({ ... })` 是 GCC 扩展（不是标准 C），Flutter 那套「宏可以返回值」的写法就靠它。C23 没把它纳入标准，但主流编译器都支持。

```c title="返回值的宏"
#define SQUARE_AND_REPORT(x) ({      \
    __typeof__(x) _x = (x);          \
    __typeof__(_x) _r = _x * _x;     \
    printf("%s^2 = %d\n", #x, (int)_r); \
    _r;                              \
})
```

::: warn 语句表达式不是标准 C
写 `-Wpedantic` 会报 warning。要严格标准 C，用 `static inline` 函数代替，或者在头文件里用 `#if defined(__GNUC__)` 区分实现。
:::

## 容器宏：一份代码生成一种类型

「类型安全」与「零运行时开销」可以靠宏生成：

```c title="vec_gen.h：生成任意类型的动态数组"
#ifndef VEC_GEN_H
#define VEC_GEN_H

#include <stdlib.h>

/* 在需要的地方展开它，生成 int 版本的 push / get */
#define DEFINE_VEC(T, Name)                                   \
    typedef struct { T *data; size_t len, cap; } Name;        \
    static inline bool Name##_push(Name *v, T x) {            \
        if (v->len == v->cap) {                               \
            size_t c = v->cap ? v->cap * 2 : 8;               \
            T *p = realloc(v->data, c * sizeof *p);           \
            if (!p) return false;                             \
            v->data = p; v->cap = c;                          \
        }                                                     \
        v->data[v->len++] = x;                                \
        return true;                                          \
    }                                                         \
    static inline void Name##_free(Name *v) {                 \
        free(v->data); v->data = NULL; v->len = v->cap = 0;   \
    }

#endif
```

```c title="使用"
#define DEFINE_VEC_IMPL
#include "vec_gen.h"

DEFINE_VEC(int, IntVec)
DEFINE_VEC(double, DblVec)
```

缺点是宏一写错，错误信息会非常难读，调试体验差。**能用单头文件库（如 `stb_ds`）就别自己造**。

## `container_of`：从成员反推外层结构

Linux 内核里最常见的技巧：已知结构体某个成员的地址，反推出整个结构体的地址。

```c title="container_of"
#include <stddef.h>

#define container_of(ptr, type, member) \
    ((type *)((char *)(ptr) - offsetof(type, member)))

struct item {
    int id;
    char name[16];
};

static void handle(int *id_ptr)
{
    struct item *it = container_of(id_ptr, struct item, id);
    /* 现在能访问 it->name 了 */
    (void)it;
}
```

原理是 `offsetof` 给出成员在结构体中的偏移，减掉它就到结构体起点。**前提是成员地址确实来自该结构体**，否则是未定义行为。

## 编译期断言

```c title="static_assert"
#include <assert.h>

struct header {
    unsigned char type;
    unsigned char flags;
    unsigned short len;
};

/* 协议要求头部恰好 4 字节，编译期就检查 */
static_assert(sizeof(struct header) == 4, "header layout mismatch");

int main(void) { return 0; }
```

C23 起 `static_assert` 可以只写一个参数，C11/C17 需要写消息字符串。它比运行时 `assert` 更好的地方是**不符合条件直接编译失败**。

## 线程与原子操作（C11）

C 标准库自带线程支持（`<threads.h>`），但部分平台实现不全，生产里常用 pthread：

```c title="stdatomic：无锁计数"
#include <stdatomic.h>
#include <stdio.h>
#include <threads.h>

atomic_int counter = 0;

int worker(void *arg)
{
    for (int i = 0; i < 100000; ++i) {
        atomic_fetch_add(&counter, 1);
    }
    return 0;
}

int main(void)
{
    thrd_t t1, t2;
    thrd_create(&t1, worker, NULL);
    thrd_create(&t2, worker, NULL);
    thrd_join(t1, NULL);
    thrd_join(t2, NULL);
    printf("counter = %d\n", atomic_load(&counter));
    return 0;
}
```

内存序：

| 内存序 | 语义 |
| --- | --- |
| `memory_order_relaxed` | 只保证原子性，不保证顺序 |
| `memory_order_acquire/release` | 消费者/生产者语义 |
| `memory_order_seq_cst` | 默认，最强，最慢 |

::: warn 不要用 volatile 代替原子操作
`volatile` 只阻止编译器优化访问，**不提供原子性**，也不能在多个线程之间建立内存序。多线程共享数据用 `<stdatomic.h>` 或互斥锁。
:::

## 小结

- `_Generic` 做编译期类型分派，是 C 里写泛型的核心工具；
- `typeof` 与语句表达式让宏更安全，但后者不是标准 C；
- 容器宏能生成类型安全的代码，代价是报错难读；
- `container_of` 用 `offsetof` 反推外层结构，是内核的核心技巧；
- `static_assert` 在编译期检查布局与常量条件；
- C11 提供 `<threads.h>` 与 `<stdatomic.h>`，但 `volatile` 不是原子操作。

下一章把标准库整体过一遍：每个头文件能干什么、哪些容易误用。
