C 程序崩溃时往往只给一句 `Segmentation fault`，没有堆栈、没有行号。这一章把调试工具、测试框架与性能分析串起来，并用一个真实案例走一遍排错流程。

## 段错误的排查流程

```text title="从现象到根因"
程序崩溃
  → 1. 用 ASan 重编跑一遍，拿到出错文件与行号
  → 2. 用 gdb 复现，查看调用栈与变量
  → 3. 用 valgrind 查是否越界 / 释放后用 / 泄漏
  → 4. 回到代码确认逻辑
  → 5. 写一个能复现的最小测试
```

```bash title="第一步：ASan"
gcc -std=c23 -g -O0 -fsanitize=address,undefined crash.c -o crash
./crash
```

ASan 的输出会直接告诉你：

```text title="ASan 报错片段（示意）"
==12345==ERROR: AddressSanitizer: heap-buffer-overflow
READ of size 4 at 0x602000000010 thread T0
    #0 0x401234 in get_at crash.c:12
    #1 0x4012ab in main crash.c:20
0x602000000010 is located 0 bytes after 10-byte region
```

| 关键字 | 含义 |
| --- | --- |
| `heap-buffer-overflow` | 堆上越界读写 |
| `stack-buffer-overflow` | 栈上越界（常见大数组下标） |
| `use-after-free` | 释放后继续使用 |
| `double-free` | 重复释放 |
| `global-buffer-overflow` | 全局数组越界 |
| `LeakSanitizer: detected memory leaks` | 内存泄漏 |

## GDB 常用操作

```bash title="编译时带调试信息"
gcc -std=c23 -g -O0 app.c -o app
gdb ./app
```

| 命令 | 作用 |
| --- | --- |
| `run` / `r` | 运行 |
| `b main` / `b file.c:42` | 断点 |
| `next` / `n` | 单步（不进函数） |
| `step` / `s` | 单步（进函数） |
| `finish` | 执行到当前函数返回 |
| `bt` | 打印调用栈 |
| `frame N` | 切到第 N 帧 |
| `p var` / `p *ptr` | 打印变量 |
| `x/16xw ptr` | 按 16 个 4 字节十六进制看内存 |
| `info locals` | 当前所有局部变量 |
| `watch var` | 变量变化时停下 |
| `continue` / `c` | 继续 |

```text title="崩溃后的现场"
Program received signal SIGSEGV, Segmentation fault.
0x0000000000401149 in get_at (arr=0x0, i=3) at crash.c:7
7           return arr[i];
(gdb) bt
#0  get_at (arr=0x0, i=3) at crash.c:7
#1  main () at crash.c:20
(gdb) p arr
$1 = (int *) 0x0
```

一眼就能看出：`arr` 是空指针，调用方传了 `NULL`。

## 一个完整的排错案例

假设程序处理一批订单，运行一段时间后随机崩溃：

```c title="buggy.c：问题代码"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

typedef struct {
    char *name;
    int qty;
} Order;

static Order *new_order(const char *name, int qty)
{
    Order *o = malloc(sizeof *o);
    if (!o) return NULL;
    o->name = malloc(strlen(name) + 1);
    if (!o->name) { free(o); return NULL; }
    strcpy(o->name, name);
    o->qty = qty;
    return o;
}

static void free_order(Order *o)
{
    free(o);            /* 泄漏了 o->name */
}

int main(void)
{
    for (int i = 0; i < 1000; ++i) {
        Order *o = new_order("widget", i);
        if (!o) break;
        free_order(o);
    }
    puts("done");
    return 0;
}
```

```bash title="定位"
gcc -std=c23 -g -O0 -fsanitize=address buggy.c -o buggy
./buggy
```

ASan 会报 `LeakSanitizer: detected memory leaks`，并给出泄漏点：`new_order` 里的 `malloc`。修复：

```c title="修复"
static void free_order(Order *o)
{
    if (!o) return;
    free(o->name);      /* 先释放成员 */
    free(o);            /* 再释放结构体 */
}
```

**规律**：结构体持有指针时，释放要「由内到外」；分配要「由外到内」。这与第 12 章的所有权约定是同一件事。

## 单元测试

C 没有内置测试框架，常用的有 Unity（嵌入式常用）、CMocka、Check、以及自己写断言宏。

```c title="test_runner.c：极简测试框架"
#include <stdio.h>
#include <string.h>

static int failures = 0;

#define CHECK(cond)                                                   \
    do {                                                              \
        if (!(cond)) {                                                \
            fprintf(stderr, "%s:%d: CHECK failed: %s\n",              \
                    __FILE__, __LINE__, #cond);                       \
            failures++;                                               \
        }                                                             \
    } while (0)

#define CHECK_EQ_INT(a, b)                                            \
    do {                                                              \
        int _a = (a), _b = (b);                                       \
        if (_a != _b) {                                               \
            fprintf(stderr, "%s:%d: %d != %d\n",                      \
                    __FILE__, __LINE__, _a, _b);                      \
            failures++;                                               \
        }                                                             \
    } while (0)

static void test_parse_int(void);
static void test_vec_push(void);

int main(void)
{
    test_parse_int();
    test_vec_push();
    printf(failures ? "FAILED %d\n" : "PASSED\n", failures);
    return failures ? 1 : 0;
}
```

用 Unity 时：

```c title="Unity 风格"
void test_push_grows_capacity(void)
{
    IntVec v;
    vec_init(&v);
    for (int i = 0; i < 100; ++i) {
        TEST_ASSERT_TRUE(vec_push(&v, i));
    }
    TEST_ASSERT_EQUAL_INT(100, v.len);
    vec_free(&v);
}
```

测试要覆盖：正常路径、边界（空、满、最大）、错误路径（分配失败、非法参数）、以及**内存安全**（在测试里启用 ASan）。

## 性能分析

| 工具 | 用途 | 命令 |
| --- | --- | --- |
| `perf` | CPU 采样与热点 | `perf record ./app && perf report` |
| `gprof` | 函数级耗时 | `-pg` 编译后运行 |
| `valgrind --tool=callgrind` | 指令级计数 | `callgrind_annotate` |
| `time` | 粗略计时 | `/usr/bin/time -v ./app` |
| `gdb` 的 `starti` | 单步查看启动 | - |

```bash title="perf 定位热点"
perf record -g ./app
perf report --stdio | head -40
```

**先测量再优化**。常见的 C 性能问题来源：

| 问题 | 典型表现 | 优化 |
| --- | --- | --- |
| 缓存不友好 | 链表遍历慢、随机访问数组慢 | 改连续数组、按结构拆分 |
| 频繁 malloc | 初始化与循环慢 | 内存池、批量分配 |
| 重复计算 | CPU 热点在纯计算函数 | 预计算、查表 |
| 字符串拼接 | `strcat` 在循环里 | 先算长度再 memcpy |
| 系统调用过多 | 读写小块数据 | 加缓冲、批量读写 |

## 核心转储（core dump）

```bash title="开启 core dump"
ulimit -c unlimited
cat /proc/sys/kernel/core_pattern
```

```bash title="分析 core 文件"
gdb ./app core
(gdb) bt
(gdb) info registers
```

线上崩溃时，core 文件是最完整的现场：调用栈、寄存器、内存都在。CI 或容器里注意给 `ulimit -c` 配上。

## 小结

- 崩溃先上 ASan，报错直接给文件和行号；
- gdb 的 `bt`、`p`、`x` 是查看现场的核心；
- 结构体持有指针时，释放顺序由内到外；
- C 测试框架用 Unity/CMocka，或自写断言宏；
- 性能先 `perf` 采样，再针对缓存、分配、字符串优化；
- 开启 core dump，线上崩溃可用 gdb 分析现场。

下一章讲 C 语言经典陷阱与未定义行为。
