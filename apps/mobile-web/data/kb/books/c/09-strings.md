C 没有字符串类型。所谓字符串，只是一段 `char` 数组，外加一个约定：第一个值为 0 的字节（写作 `'\0'`）标记结束。长度不保存在任何地方，想知道多长只能从头扫到 `\0`。几乎所有字符串 bug 都能追到这条约定上：少写一个 `\0`、写越界一个字节、把二进制数据当字符串、把字节数当字符数。

这一章把常用函数逐个拆开讲语义和坑，再给出可以放心用的替代写法。看函数时先问三个问题：它会不会写目标缓冲区、它写到哪个字节为止、它失败时报什么。

## 字符串的本质

```c title="strlen_vs_sizeof.c"
#include <stdio.h>
#include <string.h>

int main(void)
{
    char s[] = "hello";          /* 6 字节：5 个字符 + '\0' */
    char *p = "hello";           /* 指向只读字符串字面量 */
    char buf[64] = "hi";         /* 64 字节，后面是 62 个 '\0' */

    printf("sizeof s = %zu, strlen s = %zu\n",
           sizeof s, strlen(s)); /* 6, 5 */
    printf("sizeof p = %zu, strlen p = %zu\n",
           sizeof p, strlen(p)); /* 8, 5：指针大小不是长度 */
    printf("sizeof buf = %zu, strlen buf = %zu\n",
           sizeof buf, strlen(buf)); /* 64, 2 */
    return 0;
}
```

`sizeof` 是编译期量数组占用的字节数，`strlen` 是运行期扫到 `\0` 为止的字节数。对指针用 `sizeof` 得到一个指针的大小，和内容毫无关系。函数参数里写成 `char s[]` 的数组会退化成指针，`sizeof s` 立刻变成 8（64 位），这是把长度单独传参的原因。

```bash title="strings.sh"
gcc -std=c23 -Wall -Wextra strlen_vs_sizeof.c -o strlen_vs_sizeof
valgrind -q ./strlen_vs_sizeof
```

::: danger 没有 \0 的「字符串」
`char buf[4] = {'a','b','c','d'};` 是合法数组但不是字符串，`strlen(buf)` 会一直向后读，直到恰好碰到 0 或越界访问。`strlen` 无法失败，也无法自检：它只能崩溃或返回垃圾值。
:::

## 常用函数的语义与陷阱

下表按「会不会写目标缓冲区」分组，记住右侧一列比记住签名更有用。

| 函数 | 语义 | 主要陷阱 |
| --- | --- | --- |
| `strlen` | 返回 `\0` 之前的字节数 | 参数字符串必须确实有结尾 |
| `strcpy` | 把 `src` 连同 `\0` 复制到 `dst` | 不检查目标容量，经典溢出 |
| `strncpy` | 最多复制 n 字节，不足时补 `\0` | 恰好 n 字节时不以 `\0` 结尾 |
| `strcat` | 追加到 `dst` 末尾并补 `\0` | 需要自己保证容量，溢出 |
| `strncat` | 最多追加 n 字节再加 `\0` | n 是追加长度，不含结尾 |
| `strcmp` | 逐字节比较，返回 `<0`/`0`/`>0` | 不能检查大小写，不看「相等」以外的值 |
| `strncmp` | 最多比较 n 字节 | n 语义是字节数，不是「前 n 个字符相等」 |
| `strchr` | 找第一个字符（含 `\0` 可查） | 结果为 `NULL` 时未检查 |
| `strstr` | 找第一次出现的子串 | 空串 `""` 总是命中开头 |
| `strtok` | 按分隔符切分，改写原串 | 破坏输入、不可重入 |

### `strncpy` 不保证结尾

```c title="strncpy_trap.c"
#include <stdio.h>
#include <string.h>

int main(void)
{
    char a[4];
    char b[8];

    strncpy(a, "hello", sizeof a);      /* 只复制 "hell"，无 '\0' */
    printf("a = %.4s\n", a);            /* 只能按长度打印 */
    printf("a is terminated? %s\n",
           (a[3] == '\0') ? "yes" : "no"); /* no */

    strncpy(b, "hi", sizeof b);         /* 剩下的全补 '\0' */
    printf("b = %s (len %zu)\n", b, strlen(b));
    return 0;
}
```

`strncpy` 的设计初衷是填充定长字段（比如早期的目录项），它按字节补 0，因此在源串很短时会写满整个目标，白白浪费带宽。手写「复制字符串并截断」时最常用的写法是 `dst[sizeof dst - 1] = '\0';` 再检查，但最省事的做法是直接换 `snprintf`。

### `strncat` 的 n 是追加长度

`strncat(dst, src, n)` 复制 `src` 最多 n 个字节，然后**总是**在末尾补一个 `\0`。所以目标缓冲区至少要能容纳 `strlen(dst) + n + 1` 字节。写成 `strncat(dst, src, sizeof dst)` 是经典的错误：边界条件算错一个字节，溢出。

::: warn 参数顺序很容易写反
`strncpy(dst, src, n)`、`strncat(dst, src, n)`、`memcpy(dst, src, n)` 都是「目标在前、源在后」。`snprintf(buf, n, fmt, ...)` 的目标同样是第一个参数，但第二参数是容量而非源。混着写时，编译器对 `snprintf` 的参数类型检查能救一部分错误，对 `strncpy` 无能为力。
:::

### `strtok` 会改写原串

```c title="strtok_demo.c"
#define _POSIX_C_SOURCE 200809L
#include <stdio.h>
#include <string.h>

int main(void)
{
    char text[] = "a,,b;c";
    char *save = NULL;

    /* 连续分隔符视为一个，空字段被跳过 */
    for (char *tok = strtok_r(text, ",;", &save);
         tok != NULL;
         tok = strtok_r(NULL, ",;", &save)) {
        printf("[%s]\n", tok);
    }
    /* 演示 strtok_r 的可重入性：两层循环互不干扰 */
    char row1[] = "x y";
    char row2[] = "1 2 3";
    char *s1 = NULL;
    for (char *r = strtok_r(row1, " ", &s1);
         r != NULL; r = strtok_r(NULL, " ", &s1)) {
        char inner[16];
        snprintf(inner, sizeof inner, "%s", row2);
        char *s2 = NULL;
        for (char *c = strtok_r(inner, " ", &s2);
             c != NULL; c = strtok_r(NULL, " ", &s2)) {
            printf("%s.%s\n", r, c);
        }
    }
    return 0;
}
```

`strtok` 按下标把分隔符改写成 `\0`，返回每段的首地址。它把剩余位置记在一个静态变量里，所以两层嵌套循环共用一个切分状态会互相踩踏。POSIX 的 `strtok_r` 让调用方自己提供 `save` 指针，可重入且线程安全。需要"保留空字段"时（例如解析 CSV），`strtok` 家族都不合适，改用 `strchr` 手动切。

## 手写实现与库版本的差距

```c title="my_str.c"
#include <stddef.h>
#include <stdint.h>
#include <string.h>

size_t my_strlen(const char *s)
{
    const char *p = s;
    while (*p)
        ++p;
    return (size_t)(p - s);
}

char *my_strcpy(char *dst, const char *src)
{
    char *ret = dst;
    while ((*dst++ = *src++) != '\0')
        ;
    return ret;
}

/* 只在源与目标不重叠时正确；重叠请用 memmove */
void *my_memcpy(void *dst, const void *src, size_t n)
{
    unsigned char *d = dst;
    const unsigned char *s = src;
    size_t word = sizeof(size_t);

    /* 先把未对齐的前缀逐字节复制，使 d 按字对齐 */
    while (n > 0 && ((uintptr_t)d % word) != 0) {
        *d++ = *s++;
        --n;
    }
    while (n >= word) {
        memcpy(d, s, word);   /* 对齐后的块，让编译器生成字/向量移动 */
        d += word;
        s += word;
        n -= word;
    }
    while (n-- > 0)
        *d++ = *s++;
    return dst;
}
```

上面这段是「可读的版本」，不是「最快的版本」。标准库的 `memcpy` 通常用 SIMD 一次搬 16/32 字节、预取缓存行，并且在重叠这种 UB（undefined behavior，未定义行为）上不做任何检查。手写版本在 Linux 上用 `gcc -O2` 编译后有可能被编译器直接识别成对 `memcpy` 的调用；这种「模式识别」反而说明自己写并不划算。

对齐为什么重要：x86 上未对齐的 `uint64_t` 读写能跑但慢一些，某些 ARM 配置上会直接触发总线错误。上面的写法保证 `memcpy` 每次调用时指针都是按 `size_t` 对齐的。

::: key 什么时候该自己写
- 想理解语义时：手写一遍。
- 嵌入式没有 libc 时：手写最小版本。
- 其他情况一律用标准库：它经过二十年以上的基准测试与平台特殊优化。
:::

## 安全替代方案

安全字符串处理的核心不是「换一个安全的函数」，而是「任何写入都必须带上容量，任何返回值都必须检查」。

```c title="safe_strcpy.c"
#define _POSIX_C_SOURCE 200809L
#include <stdarg.h>
#include <stdbool.h>
#include <stdio.h>
#include <string.h>

/* 把 src 复制进 dst（容量 cap，含结尾），截断则返回 false */
static bool safe_strcpy(char *dst, size_t cap, const char *src)
{
    if (dst == NULL || src == NULL || cap == 0)
        return false;
    size_t n = strlen(src);
    size_t copy = (n < cap - 1) ? n : cap - 1;
    memcpy(dst, src, copy);
    dst[copy] = '\0';
    return copy == n;
}

/* 把多个片段拼进 dst，任何一段放不下就返回 false 并保留已写内容 */
static bool sane_strcat(char *dst, size_t cap, const char *first, ...)
{
    size_t used = strlen(dst);
    va_list ap;
    va_start(ap, first);
    for (const char *s = first; s != NULL; s = va_arg(ap, const char *)) {
        size_t n = strlen(s);
        if (used + n >= cap) {
            va_end(ap);
            dst[used < cap ? used : cap - 1] = '\0';
            return false;
        }
        memcpy(dst + used, s, n + 1);
        used += n;
    }
    va_end(ap);
    return true;
}

int main(void)
{
    char path[16];
    bool ok = safe_strcpy(path, sizeof path, "/usr/local/share/zz");
    printf("ok=%d path=%s (len %zu)\n", ok, path, strlen(path));

    char cmd[32] = "run";
    ok = sane_strcat(cmd, sizeof cmd, " --", "verbose", " --out=x", NULL);
    printf("ok=%d cmd=%s\n", ok, cmd);

    ok = sane_strcat(cmd, sizeof cmd, " --extra-long-flag=1", NULL);
    printf("ok=%d cmd=%s\n", ok, cmd);
    return 0;
}
```

三个可选项的取舍：

| 方案 | 可用性 | 返回值 | 注意 |
| --- | --- | --- | --- |
| `snprintf(buf, cap, "%s", src)` | ISO C89 起全部平台 | 需要的长度（不含 `\0`）或负数 | 返回 `>= cap` 说明被截断 |
| `strlcpy` / `strlcat` | BSD、glibc 2.38+、musl | 源串长度 | 仍要知道返回值大于容量 |
| `strcpy_s` / `strcat_s` | C11 Annex K，多数实现缺失 | `errno_t` | 失败时清零目标，可设约束处理函数 |

`snprintf` 的最佳实践是检查返回值：`int n = snprintf(buf, cap, "%s", src); if (n < 0 || (size_t)n >= cap) { /* 截断 */ }`。GCC 15 与 Clang 20 都支持 `-Wformat-truncation` 直接报出有风险的调用。

## `<ctype.h>` 的字符分类

```c title="ctype_ub.c"
#include <ctype.h>
#include <stdio.h>

int main(void)
{
    const char *s = "Hello, World 42!";
    int upper = 0, digit = 0;

    for (const unsigned char *p = (const unsigned char *)s; *p; ++p) {
        upper += isupper(*p) != 0; /* 参数必须转成 unsigned char */
        digit += isdigit(*p) != 0;
    }
    printf("upper=%d digit=%d\n", upper, digit);

    /* 下面的写法在 -1 && 0xFF 之外的值上是 UB */
    printf("%d\n", toupper('a'));
    printf("%d\n", isalpha(EOF));   /* EOF 是合法参数，返回 0 */
    return 0;
}
```

`<ctype.h>` 的每个函数都接收一个「要么是 `unsigned char` 的值，要么是 `EOF`」的 `int`。如果传入的是 `char`（常见平台上 `char` 默认有符号），`0x80` 以上的字节会被当成负数 -128~-1，很多实现用下标查表，直接越界。正确写法就是上面的 `(const unsigned char *)` 转换。

`isdigit` 一类的分类还受 locale 影响：C locale 下只认 ASCII；设置 `setlocale(LC_CTYPE, "")` 后，`isalpha` 可能把当前编码下的其他字母当成字母（glibc 对 UTF-8 locale 的处理有限）。跨语言文本处理不要指望 `<ctype.h>`。

## 宽字符与 UTF-8

`strlen` 返回的是字节数，UTF-8 的「é」「中」占 2~3 字节，因此 `strlen("中文") == 6` 而不是 2。按字节做 `strlen` 会得到缓冲区大小，按字节截断会切出半个字符（非法序列）。

```c title="mbrtowc_demo.c"
#include <locale.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <uchar.h>

int main(void)
{
    if (setlocale(LC_ALL, "") == NULL) {
        puts("setlocale failed");
        return 1;
    }
    const char *s = "a\u4e2d\U0001F600z";
    printf("bytes=%zu\n", strlen(s));

    mbstate_t st = {0};
    size_t count = 0;
    const char *p = s;
    while (*p) {
        char32_t cp = 0;
        size_t len = mbrtoc32(&cp, p, MB_CUR_MAX, &st);
        if (len == (size_t)-1 || len == (size_t)-2) {
            puts("invalid sequence");
            break;
        }
        if (len == 0)
            break;
        ++count;
        printf("U+%04X len=%zu\n", (unsigned)cp, len);
        p += len;
    }
    printf("characters=%zu\n", count);
    return 0;
}
```

要点：有状态转换必须用同一个 `mbstate_t` 走完全串；`mbrtoc32` 在 C11 起可用，比 `mbrtowc` 更适合确定 Unicode 码点（`wchar_t` 在 Windows 上是 16 位，`mbrtowc` 要处理代理对）。更常见的工程选择是直接使用「UTF-8 都是 `char`」：把字符串当字节串存储、传输，只在需要按字符定位时临时解码一个码点。

::: note UTF-8 下如何「按字符截断」
从截断位置向前回退，跳过所有 `10xxxxxx` 形式的续字节（`((unsigned char)c & 0xC0) == 0x80`），退到第一个非续字节处截断，就能保证不切坏字符。这条规则很多项目有现成实现，不必手写解码器。
:::

## 常见漏洞与替代写法

| 危险写法 | 问题 | 替代 |
| --- | --- | --- |
| `gets(buf)` | 不限长度，C11 已从标准删除，C23 仍不存在 | `fgets(buf, sizeof buf, stdin)` |
| `strcpy(dst, src)` | 不检查容量，溢出即 UB | `snprintf` 或 `safe_strcpy` |
| `sprintf(buf, fmt, ...)` | 不检查容量 | `snprintf` + 返回值检查 |
| `printf(user_input)` | 格式化字符串漏洞，`%n` 可任意写 | `printf("%s", user_input)` 或 `fputs` |
| `strcat` 链式拼接 | 每次重扫整个目标，且不检查容量 | 记录当前位置的 `snprintf` 指针推进 |
| `char *p = "abc"; p[0] = 'x';` | 修改只读字面量，SIGSEGV | 写成 `char a[] = "abc";` |

`sprintf` 的下一个隐患是 `%n`：它把已输出字节数写进 `int*` 参数。只要格式化字符串里混入用户可控内容，攻击者就能用 `%n` 改写栈上的返回地址。

```bash title="harden.sh"
gcc -std=c23 -Wall -Wextra -Wformat=2 -Wformat-security \
    -fstack-protector-strong -D_FORTIFY_SOURCE=3 -O2 \
    parse.c -o parse
```

`-Wformat-security` 会对 `printf(variable)` 这类「非字面量格式化串」报警；`_FORTIFY_SOURCE` 让部分 libc 函数在编译期已知容量时插入检查。两者都只是补丁，语义正确要靠写代码时就检查容量。

## 小结

- C 字符串是「以 `\0` 结尾的字节数组」，长度靠扫描；`sizeof` 给字节容量，`strlen` 给有效长度。
- `strncpy` 在源串长度 ≥ n 时不补 `\0`；`strncat` 的 n 只算追加部分，目标至少 `strlen(dst) + n + 1`。
- `strtok` 会改写原串且不可重入，新代码用 `strtok_r`（POSIX 2008）或自己用 `strchr` 切。
- 手写 `strlen`/`strcpy` 只为理解语义；性能交给标准库，它用了 SIMD 与平台专用指令。
- 安全替代首选 `snprintf` 并检查返回值；BSD 的 `strlcpy` 与 Annex K 的 `strcpy_s` 按平台决定。
- `<ctype.h>` 的参数必须是 `unsigned char` 的值或 `EOF`，否则在某些平台上查表越界。
- UTF-8 下 `strlen` 是字节数不是字符数；按字符截断要先跳过续字节。
- `gets`、`strcpy`、`sprintf`、`printf(user)` 是四大历史漏洞，逐个换成 `fgets`、`snprintf`、`fputs`。
