标准库最容易被低估的部分是 `<stdlib.h>`。它只有二十来个函数，却同时管着内存分配、字符串与数字互转、随机数、排序查找、环境变量和进程退出。出错率最高的三处也在这里：`atoi` 无法报告错误、`qsort` 的比较函数用减法溢出、`rand()` 在不同平台上产生完全不同的序列。

这一章按「转换 → 排序查找 → 随机数 → 环境退出 → 外部工具」的顺序走一遍，每个函数给出推荐写法而不是签名复述。

## `<stdlib.h>` 全貌

| 分组 | 函数 | 常见误用 |
| --- | --- | --- |
| 内存 | `malloc`/`calloc`/`realloc`/`free`/`aligned_alloc` | `realloc` 失败时丢失原指针 |
| 转换 | `atoi`/`atol`/`strtol`/`strtoul`/`strtoll`/`strtod`/`strtof` | 用 `atoi` 处理用户输入 |
| 随机 | `rand`/`srand`/`RAND_MAX` | 用 `rand() % n` 得到均匀分布 |
| 排序查找 | `qsort`/`bsearch` | 比较函数返回相减结果 |
| 环境 | `getenv`/`setenv`/`putenv`/`system` | 把 `getenv` 结果当持久存储 |
| 进程 | `exit`/`_Exit`/`quick_exit`/`abort`/`atexit`/`at_quick_exit` | 在 `atexit` 里再调用 `exit` |
| 其他 | `abs`/`labs`/`llabs`/`div`/`ldiv`/`mblen`/`mbtowc`/`wctomb` | 对 `INT_MIN` 取 `abs` |

::: note `realloc` 的正确姿势
`p = realloc(p, n)` 在失败时把 `p` 覆盖成 `NULL`，原内存从此无法释放。正确写法：`void *q = realloc(p, n); if (q == NULL) { /* 处理错误，p 仍有效 */ } p = q;`。此外 `realloc(p, 0)` 的行为由实现定义，释放内存请明确调用 `free`。
:::

```c title="grow_array.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

/* 按容量倍增地动态追加整数；失败时保留原数组 */
struct ints {
    int *data;
    size_t len;
    size_t cap;
};

static int ints_push(struct ints *a, int v)
{
    if (a->len == a->cap) {
        size_t cap = a->cap ? a->cap * 2 : 8;
        int *q = realloc(a->data, cap * sizeof *q);
        if (q == NULL)
            return -1;          /* a->data 仍指向旧块，可继续使用 */
        a->data = q;
        a->cap = cap;
    }
    a->data[a->len++] = v;
    return 0;
}

int main(void)
{
    struct ints a = {0};
    for (int i = 0; i < 20; ++i) {
        if (ints_push(&a, i * i) != 0) {
            fprintf(stderr, "out of memory at %d\n", i);
            free(a.data);
            return 1;
        }
    }
    printf("len=%zu cap=%zu last=%d\n", a.len, a.cap, a.data[a.len - 1]);
    free(a.data);
    return 0;
}
```

## `qsort` 与 `bsearch`

```c title="qsort_basic.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static int cmp_int_asc(const void *a, const void *b)
{
    int x, y;
    memcpy(&x, a, sizeof x); /* 避免类型双关别名问题 */
    memcpy(&y, b, sizeof y);
    return (x > y) - (x < y); /* 只返回 -1/0/1 */
}

int main(void)
{
    int v[] = {5, -3, 9, 0, 2, 7};
    size_t n = sizeof v / sizeof v[0];

    qsort(v, n, sizeof v[0], cmp_int_asc);
    for (size_t i = 0; i < n; ++i)
        printf("%d%c", v[i], i + 1 == n ? '\n' : ' ');

    int key = 7;
    int *hit = bsearch(&key, v, n, sizeof v[0], cmp_int_asc);
    printf("found %d at index %td\n", key, hit ? hit - v : (ptrdiff_t)-1);
    return 0;
}
```

比较函数的约定：返回负数表示 `a < b`、0 表示等价、正数表示 `a > b`。写成 `return a->x - b->x;` 对 `int` 是溢出陷阱（严格来说有符号溢出是 UB，实践中会排错序），对 `double` 是隐式截断（`0.3 - 0.2` 转成 `int` 变成 0）。`(a > b) - (a < b)` 是通用安全写法。

```c title="qsort_struct.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

struct person {
    const char *name;
    unsigned char age;
    double score;
};

static int cmp_age(const void *pa, const void *pb)
{
    const struct person *a = pa;
    const struct person *b = pb;
    return (a->age > b->age) - (a->age < b->age);
}

static int cmp_score_desc(const void *pa, const void *pb)
{
    const struct person *a = pa;
    const struct person *b = pb;
    return (a->score < b->score) - (a->score > b->score);
}

/* 多关键字：先按年龄升序，年龄相同按名字 */
static int cmp_multi(const void *pa, const void *pb)
{
    const struct person *a = pa;
    const struct person *b = pb;
    if (a->age != b->age)
        return (a->age > b->age) - (a->age < b->age);
    return strcmp(a->name, b->name);
}

int main(void)
{
    struct person ps[] = {
        {"kai", 31, 88.5},
        {"lin", 24, 92.0},
        {"ada", 31, 77.25},
        {"bob", 24, 60.0},
    };
    size_t n = sizeof ps / sizeof ps[0];

    qsort(ps, n, sizeof ps[0], cmp_multi);
    for (size_t i = 0; i < n; ++i)
        printf("%-4s %3u %5.1f\n", ps[i].name, ps[i].age, ps[i].score);

    struct person probe = {"lin", 24, 0};
    struct person *p = bsearch(&probe, ps, n, sizeof ps[0], cmp_multi);
    printf("lookup lin: %s\n", p ? p->name : "miss");
    (void)cmp_age;
    (void)cmp_score_desc;
    return 0;
}
```

`bsearch` 要求数组已按同一个比较函数排序；比较函数只应比较排序键，不能读随机字段。`qsort` 不保证稳定，「年龄相同按输入顺序」的需求要靠加一个序号字段做次关键字，或者改用 `mergesort`（BSD 扩展，稳定）。

性能取舍：`qsort` 是泛型接口，每次比较都要一次函数调用，结构体元素则被 memcpy 搬迁，常数因子不小。元素数超过几十万、且对性能敏感时，可以：

- 数组里放指针而不是大结构体，比较时只解引用；
- 整数/浮点排序直接手写 introsort 或使用 `qsort_r`（glibc 的 `_GNU_SOURCE` 版本或 C23 的 `qsort_r`，参数顺序在两者间不同，注意区分）；
- 用 `bsearch` 之外的方式查找时（例如构造哈希表），注意 `bsearch` 未命中返回 `NULL`，与 `strcmp` 的 0 是两种「无」。

## 字符串转数字

`atoi` 无法告诉你「没转换任何字符」「值溢出」「后面还有垃圾」。标准规定溢出行为未定义，glibc 与 musl 的实际结果还不一样。

```c title="parse_num.c"
#include <errno.h>
#include <inttypes.h>
#include <limits.h>
#include <stdio.h>
#include <stdlib.h>

/* 把整串解析成 long；成功返回 0 */
static int parse_long(const char *s, long *out)
{
    if (s == NULL || *s == '\0')
        return -1;
    errno = 0;
    char *end = NULL;
    long v = strtol(s, &end, 10);
    if (errno == ERANGE)
        return -1;   /* 超出 LONG_MIN..LONG_MAX */
    if (end == s || *end != '\0')
        return -1;   /* 没数字，或后面有残留 */
    *out = v;
    return 0;
}

/* 解析带进制的无符号数，如 "0xff" 用 base=0 自动识别 */
static int parse_u32(const char *s, uint32_t *out)
{
    errno = 0;
    char *end = NULL;
    unsigned long long v = strtoull(s, &end, 0);
    if (errno == ERANGE || v > UINT32_MAX)
        return -1;
    if (end == s || *end != '\0')
        return -1;
    *out = (uint32_t)v;
    return 0;
}

int main(void)
{
    const char *inputs[] = {"42", "-7", "12abc", " 42 ", "0xff", NULL};
    for (int i = 0; inputs[i] != NULL; ++i) {
        long v = 0;
        int rc = parse_long(inputs[i], &v);
        printf("strtol(%-8s) rc=%2d v=%ld\n", inputs[i], rc, v);
    }

    for (int i = 0; inputs[i] != NULL; ++i) {
        uint32_t u = 0;
        int rc = parse_u32(inputs[i], &u);
        printf("u32   (%-8s) rc=%2d v=0x%" PRIx32 "\n", inputs[i], rc, u);
    }
    return 0;
}
```

推荐写法要点：`errno = 0` → 调用 → 检查 `ERANGE` → 检查 `end` 是否前移、是否停在 `'\0'` → 检查范围。`strtoul("-1", ...)` 会静默回绕成极大值，负号也会被接受，解析无符号数时要在第一位自己拒绝 `'-'`。`strtod` 同理，另外要留意 `NAN`、`INF`、hex float（`0x1p3`）在部分实现上会被接受。

## 数字转字符串

```c title="to_string.c"
#include <float.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

int main(void)
{
    char buf[32];
    int n = snprintf(buf, sizeof buf, "%d", 12345);
    printf("%s (need %d)\n", buf, n);

    /* 浮点：%.17g 能往返 double，%.9g 能往返 float */
    double d = 0.1 + 0.2;
    snprintf(buf, sizeof buf, "%.17g", d);
    printf("round-trip: %s -> %d\n", buf, strtod(buf, NULL) == d);
    snprintf(buf, sizeof buf, "%.2f", d);
    printf("display: %s\n", buf);

    /* 十六进制、八进制；二进制用 C23 新增的 %b，自己补 0b 前缀，
       因为部分 libc 尚未实现 %#b 的前缀规则 */
    snprintf(buf, sizeof buf, "%#x %#o 0b%b", 255u, 255u, 255u);
    printf("%s\n", buf);
    return 0;
}
```

`itoa` 不是标准函数（glibc 未提供，MSVC 有 `_itoa`），别在跨平台代码里用它。科学计数法与最简输出的取舍：`%g` 会在有效数字少时切到指数形式，`%f` 永远不用指数。需要 JSON 或配置输出时用 `%.17g` 保精度最好；展示给用户看用 `%.2f` 或 `%g`。

## 随机数与安全随机

```c title="rand_trap.c"
#include <stdio.h>
#include <stdlib.h>
#include <time.h>

int main(void)
{
    /* 只适合玩具：质量差、周期短、可预测 */
    srand((unsigned)time(NULL) ^ (unsigned)clock());
    for (int i = 0; i < 5; ++i)
        printf("%d ", 1 + rand() % 6);   /* 低位的偏差更明显 */
    putchar('\n');

    /* 均匀分布的正确做法：拒绝采样，去掉不完整区段 */
    const unsigned range = 6;
    unsigned limit = RAND_MAX - (unsigned)(RAND_MAX % range + 1) % range;
    unsigned r;
    do {
        r = (unsigned)rand();
    } while (r > limit);
    printf("unbiased: %u\n", r % range + 1);
    return 0;
}
```

`rand()` 的实现由标准库决定：glibc 用 32 位 LCG（linear congruential generator，线性同余发生器）的 rand_r 变体，MSVC 只用 16 位状态，两者序列完全不同、都不能跨平台复现。**不要用它生成密码、令牌、加密密钥或任何需要不可预测性的值**——同一秒内的 `srand` 种子可以被暴力枚举。

C23 把两个通用头文件纳入标准：`<stdbit.h>` 提供 `stdc_count_ones`、`stdc_bit_width`、`stdc_bit_floor`、`stdc_leading_zeros` 等按位操作；`<stdckdint.h>` 提供 `ckd_add`/`ckd_sub`/`ckd_mul`，溢出时返回非 0 而不是产生 UB。两者都写成宏形式，实现可由编译器内建指令直接生成（GCC 15 与 Clang 20 均已支持 `stdckdint.h`，`stdbit.h` 视 libc 版本而定，使用前先 `#if __has_include(<stdbit.h>)` 探测）。

安全随机数用平台接口：Linux 用 `getrandom(2)` 或读 `/dev/urandom`；BSD/macOS 用 `arc4random_buf`；Windows 用 `BCryptGenRandom`（POSIX 与 Windows 见第 15 章）。

::: danger 随机数与安全
`rand() % n` 的分布偏差、`srand(time(NULL))` 的可预测性，在任何涉及令牌、会话、抽奖金额的场景都是可被利用的漏洞。安全相关一律用系统熵源，并且不要自己实现随机数发生器。
:::

## 环境与退出

```c title="env_exit.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static void on_exit_log(void)
{
    fputs("cleanup: atexit handler\n", stdout);
}

int main(int argc, char **argv)
{
    /* argv[0] 是程序名，argv[argc] 一定是 NULL */
    for (int i = 0; i < argc; ++i)
        printf("argv[%d] = %s\n", i, argv[i] ? argv[i] : "(null)");

    if (atexit(on_exit_log) != 0) {
        fputs("atexit failed\n", stderr);
        return EXIT_FAILURE;
    }

    const char *home = getenv("HOME");
    if (home == NULL)
        home = getenv("USERPROFILE"); /* Windows */
    printf("home = %s\n", home ? home : "(unset)");

    if (argc > 1 && strcmp(argv[1], "fail") == 0)
        exit(EXIT_FAILURE);
    return EXIT_SUCCESS;
}
```

几个确定性规则：

- `exit` 依次：运行 `atexit` 处理器（后注册先运行）、刷新关闭所有流、返回 `status`；`_Exit` 与 `quick_exit` 跳过部分或全部清理，`abort` 直接 `SIGABRT` 且不刷新。
- `EXIT_SUCCESS` 与 `EXIT_FAILURE` 是唯一可移植的退出码；想让 linux 工具链认识「退出码 2 = 用法错误」之类的约定，可以自己定义，但不要再依赖它们跨平台。
- `getenv` 返回的指针可能在下一次 `getenv`/`putenv`/`setenv` 后失效，需要保存时 `strdup` 一份。`putenv` 与 `setenv` 是否线程安全由实现决定，glibc 中 `setenv` 可安全并发。
- `system("rm -rf ...")` 会经过 shell 解释，任何拼进命令的变量都是命令注入；安全场景改用 `fork` + `execve`（POSIX）传参数组。

```c title="argv_parse.c"
#include <stdio.h>
#include <string.h>

int main(int argc, char **argv)
{
    const char *name = NULL;
    int verbose = 0;

    for (int i = 1; i < argc; ++i) {
        if (strcmp(argv[i], "--name") == 0 && i + 1 < argc) {
            name = argv[++i];
        } else if (strcmp(argv[i], "--verbose") == 0) {
            verbose = 1;
        } else {
            fprintf(stderr, "unknown option: %s\n", argv[i]);
            return 2;
        }
    }
    fprintf(stderr, "%s: %s%s\n", argv[0],
            name ? name : "(none)", verbose ? " verbose" : "");
    return 0;
}
```

`--name` 故意放在最后一个位置也不会越界，因为 `i + 1 < argc` 不满足时直接落进 `unknown option` 分支。`argv[argc]` 恒为 `NULL`，那只说明数组末尾有一个空指针可以检查，**不能**替你判断后面还有没有值。参数解析更省事的做法是 POSIX 的 `getopt`/`getopt_long`。

## 单头文件库

「单头文件库」把实现写在 `.h` 里，用宏控制「只在一个编译单元里展开实现」，集成成本几乎为零。

| 库 | 用途 | 实现方式 |
| --- | --- | --- |
| `stb_ds.h` | 动态数组与哈希表（宏实现） | 复制头文件，不用定义宏 |
| `stb_image.h` | 解码 PNG/JPEG 等 | 定义 `STB_IMAGE_IMPLEMENTATION` |
| `cJSON` | JSON 解析与生成 | `cJSON.c` 一起编译 |
| `uthash.h` | 哈希表、链表、红黑树（纯宏） | 复制头文件，结构体加 `UT_hash_handle` |
| `zlog` | 日志 | 需要编译 `.c`，配置驱动 |
| `log.c` | 极简日志 | 单文件编译 |

```c title="uthash_demo.c"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "uthash.h"

struct user {
    int id;
    char name[32];
    UT_hash_handle hh; /* 使结构体能放进 uthash 哈希表 */
};

static struct user *users = NULL;

/* 先查再插入：uthash 不拒绝重复键 */
static void add_user(int id, const char *name)
{
    struct user *found = NULL;
    HASH_FIND_INT(users, &id, found);
    if (found != NULL)
        return;
    struct user *u = malloc(sizeof *u);
    if (u == NULL)
        return;
    u->id = id;
    snprintf(u->name, sizeof u->name, "%s", name);
    HASH_ADD_INT(users, id, u);
}

static struct user *find_user(int id)
{
    struct user *u = NULL;
    HASH_FIND_INT(users, &id, u);
    return u;
}

int main(void)
{
    add_user(1, "ada");
    add_user(2, "lin");
    add_user(1, "dup"); /* 先查再插入，这次重复被挡住 */

    struct user *u = find_user(2);
    printf("id=2 -> %s\n", u ? u->name : "(none)");

    unsigned count = HASH_COUNT(users);
    printf("count=%u\n", count);

    struct user *tmp;
    HASH_ITER(hh, users, u, tmp) {
        printf("entry %d %s\n", u->id, u->name);
        HASH_DEL(users, u);
        free(u);
    }
    return 0;
}
```

`uthash` 是纯头文件宏库，`UT_hash_handle` 会在每个节点里塞指针与哈希值，内存开销要自己折算；它不做键重复检查，`HASH_ADD_INT` 前要自己查。`stb_ds` 的动态数组用一条宏 `arrput`/`arrlen` 管理，`realloc` 会移动地址，所以不能长期保存元素指针。

取舍：单头文件库省掉了依赖管理，但通常没有版本化 API 保证（`stb` 明确说「API 可能变」）、文档偏少、许可证虽然 MIT/BSD 但需要你备份一份固定版本。生产项目建议 vendored 一份到 `third_party/` 并在 `README` 记下 commit。

## 小结

- `qsort` 的比较函数只返回负数/0/正数，用 `(a > b) - (a < b)`，禁止用减法避免溢出与浮点截断。
- `bsearch` 必须与 `qsort` 使用同一个比较函数，未命中返回 `NULL`。
- `atoi` 无法检测错误，用户输入一律 `errno = 0` + `strtol`/`strtoull` + 检查 `endptr` 与范围。
- 数字转字符串用 `snprintf`，浮点往返用 `%.17g`；`itoa` 非标准。
- `rand()` 质量差、平台相关、可预测，安全场景用 `getrandom`/`arc4random`。
- `exit` 会跑 `atexit` 并刷新流，`_Exit` 与 `abort` 不会；`EXIT_SUCCESS`/`EXIT_FAILURE` 是唯一可移植退出码。
- `getenv` 返回的指针不持久，需要保存时复制。
- 单头文件库集成成本低，但要固定版本、注意宏库的内存与 API 稳定性风险。
