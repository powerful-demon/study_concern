这一章按「为什么会炸」组织：每一条都是真实项目里出过事的写法，给出原因、后果与防御方式。C 的很多问题不是「写错了」，而是「写对了但属于未定义行为」。

## 先认识未定义行为

**未定义行为（Undefined Behavior，UB）** 是指标准完全不规定结果的情况：编译器可以生成任意代码，程序可以崩溃、可以「看起来正常」、也可以换个优化等级就出错。

```c title="经典 UB：有符号整数溢出"
int x = INT_MAX;
x = x + 1;          /* UB：可能变成 INT_MIN，也可能被优化掉 */
printf("%d\n", x);  /* 优化后这段可能整段消失 */
```

UB 的可怕之处在于**编译器可以假设它不会发生**，于是做出不合直觉的优化：

```c title="UB 让分支被删掉"
int abs_value(int x) {
    if (x < 0) x = -x;   /* -INT_MIN 是 UB */
    return x;
}
/* 编译器可能认为 x 不可能为负之外的情况，直接优化掉比较 */
```

| 常见 UB 类别 | 例子 |
| --- | --- |
| 有符号溢出 | `INT_MAX + 1` |
| 除零 / 取模零 | `1 / 0`、`x % 0` |
| 越界访问 | `a[n]`、`*(p + n)` 超出对象 |
| 解引用空指针 | `*p` 且 `p == NULL` |
| 悬垂指针 | `free(p)` 后再用 `*p` |
| 未初始化读取 | `int x; return x;` |
| 序列点违规 | `i = i++ + ++i;`、`printf("%d %d", i++, i++)` |
| 非法指针运算 | 两个不同数组的指针相减、越界指针加减 |
| 修改字符串字面量 | `char *s = "abc"; s[0] = 'x';` |
| 位运算越界 | `1 << 32`（int 只有 32 位） |
| 错误格式串 | `printf("%d", (long)1);` |

::: key 一句话
**只要一段代码在任何一个平台上可能触发 UB，就不要依赖它在当前平台「跑出来了正确结果」。** 用 UBSan 跑一遍是最省事的排查方式。
:::

## 整数溢出

### 有符号与无符号

```c title="无符号回绕、有符号 UB"
#include <limits.h>
#include <stdio.h>

int main(void) {
    unsigned u = UINT_MAX;
    u = u + 1;                 /* 回绕成 0，是定义好的 */
    printf("%u\n", u);

    int i = INT_MAX;
    /* i = i + 1;  UB，别这么写 */
    if (i > INT_MAX - 1) {     /* 先判断，再运算 */
        printf("would overflow\n");
    }
    return 0;
}
```

C23 提供了标准的溢出检查：

```c title="C23 的 stdckdint.h"
#include <stdckdint.h>
#include <stdio.h>

int main(void) {
    int r;
    int a = 2147483600, b = 100;
    if (ckd_add(&r, a, b)) {
        printf("overflow detected\n");
    } else {
        printf("result = %d\n", r);
    }
    return 0;
}
```

| 函数 | 语义 |
| --- | --- |
| `ckd_add(&r, a, b)` | 加法，溢出返回非 0 |
| `ckd_sub(&r, a, b)` | 减法 |
| `ckd_mul(&r, a, b)` | 乘法 |

老编译器上没有这个头文件时，用 `__builtin_add_overflow`（GCC/Clang）。

### 混合比较的坑

```c title="有符号与无符号比较"
unsigned int n = 0;
int i = -1;
if (i < n) {            /* 为假！i 被转换成无符号的 4294967295 */
    puts("expected");
}
```

规则：有符号与无符号混合运算时，编译器会把有符号转换成无符号（如果无符号的等级不低于有符号）。防御方式是**编译时加 `-Wsign-compare`，尽量用同一种类型，循环计数用 `size_t` 或明确用 `int` 保持一致**。

## 未初始化变量

```c title="未初始化读取"
int x;
if (x > 0) { ... }     /* UB：x 是垃圾值，还可能是编译器认为不可能的分支 */
```

防御：

- 声明时就初始化：`int x = 0;`；
- 打开 `-Wmaybe-uninitialized`；
- 用 valgrind 或 MSan（`-fsanitize=memory`）。

## 数组与缓冲区

```c title="越界写"
int a[4];
for (int i = 0; i <= 4; ++i) {   /* i == 4 时越界 */
    a[i] = i;
}
```

缓冲区溢出是安全漏洞的头号来源：

```c title="经典的栈溢出"
void greet(const char *name) {
    char buf[16];
    strcpy(buf, name);   /* name 超过 15 字节就溢出 */
    printf("hi %s\n", buf);
}
```

```c title="防御写法"
void greet(const char *name) {
    char buf[16];
    snprintf(buf, sizeof buf, "%s", name);   /* 截断而不是溢出 */
    printf("hi %s\n", buf);
}
```

其他高风险函数：`gets`（已从 C11 移除）、`strcpy`、`strcat`、`sprintf`、`scanf("%s")`。替代方案见第 9 章。

## 悬垂指针与重复释放

```c title="悬垂指针"
int *p = malloc(sizeof(int));
*p = 42;
free(p);
printf("%d\n", *p);   /* UB：内存可能已被重用 */
p = NULL;              /* 防御：释放后置空 */
```

```c title="重复释放"
free(p);
free(p);   /* 双重释放，通常直接崩 */
```

防御清单：

| 问题 | 防御 |
| --- | --- |
| 忘记释放 | 统一所有权约定（第 12 章）、ASan 与 valgrind |
| 释放后继续用 | `free` 后立即 `p = NULL` |
| 重复释放 | 只让一个函数负责释放 |
| 返回局部变量地址 | 用调用者传入缓冲区，或分配堆内存 |

## 序列点与求值顺序

```c title="UB：同一表达式中多次修改同一对象"
int i = 0;
i = i++ + ++i;          /* UB */
printf("%d %d\n", i++, i++);   /* UB */
```

规则：**在同一个完整表达式内，不要对同一个对象修改超过一次，也不要在读它的同时改它**。拆成多条语句。

## 字符串字面量

```c title="字面量不可修改"
char *s = "hello";
/* s[0] = 'H';  UB：可能直接段错误 */
char t[] = "hello";   /* 数组是副本，可修改 */
t[0] = 'H';
```

## 指针相关

| 写法 | 问题 |
| --- | --- |
| `int *p; *p = 1;` | 未初始化指针直接解引用 |
| `int *p = NULL; *p = 1;` | 空指针解引用 |
| `free(p); *p = 1;` | 悬垂指针 |
| `int *q = p + 100;` | 越界指针运算 |
| `(char *)&x + 1` | 类双关，可能违反严格别名规则 |
| `int (*p)[4] = &a[0];` 写成 `&a` | 类型不匹配，被当成 `int (*)[4]` |

对齐与别名：

```c title="严格别名规则"
float f = 1.0f;
/* int i = *(int *)&f;  未定义行为：违反严格别名 */
int i;
memcpy(&i, &f, sizeof i);   /* 正确：按字节拷贝 */
```

## printf 格式串

这是最高频的「编译不报错、运行时输出乱」问题：

```c title="常见错误"
long n = 1;
printf("%d\n", n);          /* 长度修饰符错，读的是 4 字节 */
size_t s = 0;
printf("%d\n", s);          /* size_t 要用 %zu */

printf("%s", raw_user_input);  /* 如果输入含 %n，格式化字符串漏洞 */
```

| 类型 | 正确格式 |
| --- | --- |
| `int` | `%d` |
| `unsigned` | `%u` |
| `long` | `%ld` |
| `long long` | `%lld` |
| `size_t` | `%zu` |
| `int64_t` | `%" PRId64 "`（`<inttypes.h>`） |
| `double` | `%f` / `%g` / `%.2f` |
| `char *` | `%s` |

防御：打开 `-Wformat=2`，并**永远不要**把用户输入直接当格式串。

## 切换 fallthrough 与 switch

```c title="忘了 break"
switch (code) {
case 1:
    do_a();
    /* 忘了 break，会继续执行 case 2 */
case 2:
    do_b();
    break;
}
```

C23 可以用 `[[fallthrough]]` 明确表示「故意的」：

```c title="显式 fallthrough"
switch (code) {
case 1:
    do_a();
    [[fallthrough]];
case 2:
    do_b();
    break;
}
```

## 未定义行为检查组

| 措施 | 覆盖 |
| --- | --- |
| `-Wall -Wextra -Wpedantic` | 大部分语法与类型问题 |
| `-Wconversion -Wsign-compare` | 隐式转换与符号比较 |
| `-fsanitize=address` | 越界、悬垂、泄漏 |
| `-fsanitize=undefined` | 溢出、除零、对齐、空指针 |
| valgrind | 未初始化读、越界 |
| `gcc -fanalyzer` / clang-tidy | 静态分析 |
| 单元测试 + fuzz | 边界输入 |

## 小结

- UB 比「报错」更危险，因为它让编译器可以随便优化；
- 有符号溢出是 UB，无符号回绕是定义好的，C23 用 `ckd_check` 家族检测；
- 有符号与无符号混用比较是最隐蔽的坑之一；
- 数组越界、`strcpy`、格式化串是最常见的漏洞来源；
- 释放后置 NULL、统一所有权约定能消灭多数悬垂指针；
- 同一表达式里不要对同一对象修改多次；
- 用 sanitizer 与静态分析把 UB 挡在发布前。

最后一章做一次收口：避坑、面试与速查。
