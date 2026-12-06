这一章是查漏补缺用的。前半部分是真实项目里反复出现的问题，中间是面试常问的问题，最后一页是速查表。

## 20 个高频坑

### 指针与内存

**1. 未初始化指针直接解引用。** `int *p; *p = 1;` 写到了随机地址。声明就初始化，或 `int *p = NULL` 后先检查。

**2. `malloc` 不检查返回值。** 内存紧张时返回 `NULL`，随后解引用直接崩溃。每次分配都要判空。

**3. `sizeof(指针)` 当数组长度。** `malloc(sizeof(p))` 只分配了 8 字节，`sizeof(int *)/sizeof(int)` 不等于元素个数。

**4. 释放后继续使用。** `free(p)` 后 `p` 仍指向已释放内存，必须 `p = NULL` 并保证不再访问。

**5. 结构体成员内存泄漏。** 只 `free` 了外层结构体，忘了释放里面的 `char *`。释放由内到外。

**6. 字符串越界。** `char buf[10]; strcpy(buf, "0123456789");` 漏算 `\0`。用 `snprintf` 并检查返回值。

### 指针与数组

**7. 数组名与指针混淆。** `sizeof(arr)` 在函数参数里得到的是指针大小；数组作为参数会退化为指针。

**8. `char *s = "abc"` 后修改。** 字符串字面量是只读的，要用 `char s[] = "abc"`。

**9. `*p++` 与 `(*p)++` 混用。** 前者先取 `*p` 再移动指针，后者自增所指的值。

**10. 返回局部数组的地址。** 函数返回后栈已失效，返回的是悬垂指针。

### 类型与运算

**11. 有符号整数溢出。** 未定义行为，`INT_MAX + 1` 可能被优化掉。先判断再运算，或用 `ckd_add`。

**12. 有符号与无符号比较。** `-1 < 0u` 为假。编译加 `-Wsign-compare`，尽量统一类型。

**13. 整数除法截断。** `5 / 2` 是 `2`，不是 `2.5`；`(double)5 / 2` 才是 `2.5`。

**14. 浮点相等比较。** `0.1 + 0.2 != 0.3`，用 `fabs(a - b) < 1e-9`。

### 格式化与 IO

**15. printf 格式串与参数不匹配。** `%d` 传了 `long`，或 `%zu` 写成了 `%d`。打开 `-Wformat=2`，`size_t` 用 `%zu`。

**16. `scanf` 返回值理解错。** 它返回成功赋值的项数，不是 0/1；`%s` 不限制长度。

**17. `while (!feof(f))` 多读一行。** `feof` 在读完那次读取后才置位，应检查 `fread`/`fgets` 的返回值。

### 预处理与工程

**18. 宏参数不加括号。** `#define SQ(x) x * x`，`SQ(2+3)` 变成 `2+3*2+3`。每个参数和整个体都要加括号。

**19. 头文件里写函数定义。** 多文件包含时链接报 `multiple definition`。改 `static inline` 或移到 `.c`。

**20. 用 `volatile` 实现多线程同步。** 它不提供原子性，用 `<stdatomic.h>` 或互斥锁。

::: tip 怎么避免这些坑
靠工具：`-Wall -Wextra -Wconversion -Wformat=2`、ASan/UBSan、valgrind、cppcheck、clang-tidy，加上 CI 里的 `-Werror`。把检查放进流水线，比背清单有效。
:::

## 面试题

### 基础

**Q：`sizeof` 和 `strlen` 的区别？**

`sizeof` 是编译期运算符，返回类型或对象占用的字节数；`strlen` 是运行期函数，扫描到 `\0` 为止，返回字符数。

**Q：数组名和指针有什么区别？**

数组名在大多数表达式里会退化为首元素指针，但它本身不是指针：`sizeof(arr)` 得到整个数组大小，`&arr` 的类型是数组指针；数组不能自增。

**Q：`static` 关键字的三种含义？**

修饰局部变量：生命周期变为整个程序；修饰全局变量或函数：链接属性变为内部链接（只在本文件可见）；修饰数组参数：编译器认为至少有一个元素。

**Q：`const` 有哪些用法？**

修饰变量表示只读；修饰指针要区分 `const int *p`（指向的内容只读）与 `int * const p`（指针本身只读）；修饰函数参数表示不修改。

**Q：`extern` 和 `static` 的关系？**

`extern` 声明符号来自其他编译单元，`static` 让符号只在本编译单元可见，两者互斥。

### 内存

**Q：栈和堆的区别？**

栈由编译器自动管理，随函数调用分配释放，空间小、速度快；堆通过 `malloc`/`free` 手动管理，可跨函数使用，容易泄漏与碎片。

**Q：`malloc` 和 `calloc` 的区别？**

`malloc` 只分配不初始化，`calloc` 分配并清零，且参数是「元素个数 × 元素大小」，能检查乘法溢出。

**Q：`realloc` 的坑？**

它可能返回新地址并把旧内存释放；失败时返回 `NULL`，若直接赋值给原指针会导致原内存泄漏。应先用临时指针接收。

**Q：什么是内存泄漏？怎么排查？**

分配后没有释放，程序长期运行内存持续增长。用 valgrind `--leak-check=full` 或 ASan 的 LeakSanitizer 定位。

**Q：悬垂指针和野指针？**

悬垂指针指向已释放的内存；野指针是未初始化的指针。前者要释放后置空，后者要声明即初始化。

### 机制与标准

**Q：什么是指针和引用？（对比 C++）**

C 只有指针：保存地址的变量，可为 `NULL`、可运算；C++ 的引用是别名，必须初始化、不能为空。

**Q：什么是未定义行为？举几个例子。**

标准不规定结果的情况。例如有符号整数溢出、除零、越界访问、空指针解引用、同一表达式内多次修改同一对象、修改字符串字面量。

**Q：`sizeof` 是函数吗？**

不是，它是运算符，在编译期求值（变长数组除外），所以 `sizeof(arr++)` 不会让 `arr` 自增。

**Q：头文件的 `#ifndef` guard 和 `#pragma once` 区别？**

guard 是标准做法，所有编译器支持；`#pragma once` 实现依赖但更简洁且能处理某些边界情况（如不同路径指向同一文件）。

**Q：C 和 C++ 的区别？**

C++ 有类、模板、异常、引用、RAII、标准容器与并发库，而 C 保持小而可控；C++ 更接近 C 的语法但不完全兼容。

### 系统与工程

**Q：`read` 和 `fread` 的区别？**

`read` 是系统调用，无缓冲；`fread` 是标准 IO，有缓冲区与格式化，内部最终调用 `read`。

**Q：如何避免缓冲区溢出？**

不用 `gets`/`strcpy`/`sprintf`，改用带长度限制的 `fgets`/`snprintf`/`strncpy` 并检查；开启编译器保护（`-D_FORTIFY_SOURCE`、stack protector）。

**Q：如何排查段错误？**

用 ASan 或 gdb 复现，看 `bt` 调用栈与出错行的指针值；valgrind 查越界与未初始化；线上分析 core dump。

**Q：如何做单元测试？**

用 Unity、CMocka 或自写断言宏，覆盖正常、边界与错误路径，CI 里同时跑 ASan 版本。

## 速查表

### 编译与调试

| 命令 | 作用 |
| --- | --- |
| `gcc -std=c23 -Wall -Wextra -g` | 编译并带警告与调试信息 |
| `gcc -fsanitize=address,undefined` | ASan + UBSan |
| `gdb ./app` | 调试 |
| `valgrind --leak-check=full ./app` | 查泄漏 |
| `perf record ./app` | 性能采样 |

### 常用标准库

| 头文件 | 常用函数 |
| --- | --- |
| `<stdio.h>` | `printf` `fprintf` `fopen` `fread` `fwrite` `fgets` `snprintf` |
| `<stdlib.h>` | `malloc` `calloc` `realloc` `free` `qsort` `bsearch` `strtol` `exit` |
| `<string.h>` | `strlen` `strcmp` `strcpy` `strncpy` `memcpy` `memset` `strstr` |
| `<ctype.h>` | `isdigit` `isalpha` `toupper` `tolower` |
| `<math.h>` | `sqrt` `pow` `fabs` `floor` `ceil` |
| `<stdint.h>` | `int32_t` `uint64_t` `INT_MAX` |
| `<stdbool.h>` | `bool` `true` `false` |
| `<errno.h>` | `errno` `strerror` |
| `<stdarg.h>` | `va_list` `va_start` `va_arg` `va_end` |
| `<stdatomic.h>` | `atomic_int` `atomic_fetch_add` |

### 格式说明符

| 类型 | 说明符 |
| --- | --- |
| `int` | `%d` |
| `unsigned` | `%u` |
| `long` | `%ld` |
| `long long` | `%lld` |
| `size_t` | `%zu` |
| `double` | `%f` / `%g` |
| `char *` | `%s` |
| `void *` | `%p` |

### 安全函数对照

| 危险 | 替代 |
| --- | --- |
| `gets` | `fgets` |
| `strcpy` | `snprintf` / `strlcpy` |
| `strcat` | `snprintf` / `strlcat` |
| `sprintf` | `snprintf` |
| `scanf("%s")` | `fgets` + `strtol` |
| `atoi` | `strtol`（带 `endptr`） |

## 写在最后

C 的知识点不算多，难的是理解「什么情况下是未定义行为」以及「内存归谁管」。

如果你能独立完成下面这件事，这本手册的内容就算真正掌握了：

> 用 C 写一个能解析文本配置、维护链表与哈希表、把数据持久化为二进制文件、带单元测试与 ASan 检查、并能用 gdb 定位一次真实段错误的小程序。

从第 1 章读到这里，你已经有了全部素材。剩下的就是动手。
