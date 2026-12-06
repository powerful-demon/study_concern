namespace HongJiInn.Desktop.Data;

/// <summary>
/// W9 原创 C 进阶题（8 道）：分支 / 数组 / 字符串 / 指针 / 循环 / 函数 / 整数溢出。
/// 题面、用例、提示、参考解与错解全部自写；与学习路径 C 章 15 关的考点对应。
/// </summary>
public static partial class SeedProblems
{
    internal static readonly Sample[] NewCProblems =
    [
        new(
            Id: "leap-year",
            Title: "闰年判断",
            Difficulty: "easy",
            Topics: ["分支", "逻辑运算"],
            StatementMd: """
                给一个年份，判断它是不是闰年。学完这道题你应该能用一条逻辑表达式写清「整百年」的例外。

                闰年规则：能被 4 整除但不能被 100 整除，或者能被 400 整除。

                ## 输入
                一行一个整数 `y`（1 ≤ y ≤ 9999）。

                ## 输出
                是闰年输出 `YES`，否则输出 `NO`。

                ## 提示
                - 1900 能被 4 整除，但不是闰年
                - 2000 能被 400 整除，是闰年
                """,
            InputFormat: "一行一个整数 y。",
            OutputFormat: "是闰年输出 YES，否则输出 NO。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    int y;
                    if (scanf("%d", &y) != 1) return 1;

                    /* TODO: 按闰年规则输出 YES 或 NO */
                    printf("NO\n");

                    return 0;
                }
                """,
            Hints:
            [
                "闰年有两种情况：普通年份能被 4 整除，整百年份必须能被 400 整除。",
                "写成 `(y % 4 == 0 && y % 100 != 0) || y % 400 == 0`。",
                "1900 能被 4 整除，但它是整百年且不能被 400 整除，所以不是闰年。",
                "`if ((y % 4 == 0 && y % 100 != 0) || y % 400 == 0) printf(\"YES\\n\"); else printf(\"NO\\n\");`",
            ],
            Tests:
            [
                ("1900", "NO", true),
                ("2000", "YES", false),
                ("2004", "YES", false),
                ("2023", "NO", false),
                ("1", "NO", true),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    int y;
                    if (scanf("%d", &y) != 1) return 1;

                    if ((y % 4 == 0 && y % 100 != 0) || y % 400 == 0) {
                        printf("YES\n");
                    } else {
                        printf("NO\n");
                    }
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    int y;
                    if (scanf("%d", &y) != 1) return 1;

                    /* 错解：只判断了「能被 4 整除」，漏掉整百年的例外 */
                    if (y % 4 == 0) {
                        printf("YES\n");
                    } else {
                        printf("NO\n");
                    }
                    return 0;
                }
                """),

        new(
            Id: "char-class-count",
            Title: "统计字母、数字和空格",
            Difficulty: "easy",
            Topics: ["字符串", "字符处理"],
            StatementMd: """
                给一行字符，分别统计其中字母、数字和空格的个数。这道题练的是用 `getchar()` 逐字符处理输入。

                ## 输入
                一行字符（可能为空行），长度不超过 1000，只含字母、数字和空格。

                ## 输出
                一行三个整数：字母个数、数字个数、空格个数，用空格分隔。

                ## 提示
                - 读到换行或文件结束就停
                - `<ctype.h>` 的 `isalpha` / `isdigit` 能判断字符类别
                """,
            InputFormat: "一行字符（可能为空行）。",
            OutputFormat: "一行三个整数：字母数 数字数 空格数。",
            StarterCode: """
                #include <stdio.h>
                #include <ctype.h>

                int main(void) {
                    int letters = 0, digits = 0, spaces = 0;
                    int c;
                    while ((c = getchar()) != EOF && c != '\n') {
                        /* TODO: 分别统计字母、数字、空格 */
                    }

                    printf("%d %d %d\n", letters, digits, spaces);
                    return 0;
                }
                """,
            Hints:
            [
                "用 `getchar()` 循环读字符，遇到 `'\\n'` 或 `EOF` 停止。",
                "`isalpha(c)` 判断字母（大小写都算），`isdigit(c)` 判断数字。",
                "空行也要输出 `0 0 0`，这是正确的边界结果。",
                "`if (isalpha(c)) letters++; else if (isdigit(c)) digits++; else if (c == ' ') spaces++;`",
            ],
            Tests:
            [
                ("Hello 123", "5 3 1", false),
                ("abc", "3 0 0", false),
                ("123 456", "0 6 1", false),
                ("", "0 0 0", true),
                ("  ", "0 0 2", true),
            ],
            ReferenceCode: """
                #include <stdio.h>
                #include <ctype.h>

                int main(void) {
                    int letters = 0, digits = 0, spaces = 0;
                    int c;
                    while ((c = getchar()) != EOF && c != '\n') {
                        if (isalpha((unsigned char)c)) letters++;
                        else if (isdigit((unsigned char)c)) digits++;
                        else if (c == ' ') spaces++;
                    }
                    printf("%d %d %d\n", letters, digits, spaces);
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>
                #include <ctype.h>

                int main(void) {
                    int letters = 0, digits = 0, spaces = 0;
                    int c;
                    while ((c = getchar()) != EOF && c != '\n') {
                        /* 错解：只统计了大写字母，小写字母全漏了 */
                        if (c >= 'A' && c <= 'Z') letters++;
                        else if (isdigit((unsigned char)c)) digits++;
                        else if (c == ' ') spaces++;
                    }
                    printf("%d %d %d\n", letters, digits, spaces);
                    return 0;
                }
                """),

        new(
            Id: "pointer-swap",
            Title: "用指针交换两个数",
            Difficulty: "easy",
            Topics: ["指针", "函数"],
            StatementMd: """
                读入两个整数，通过指针参数交换它们，再输出交换后的结果。这道题练的是「函数通过指针修改调用方变量」。

                ## 输入
                一行两个整数 `a b`（-1,000,000,000 ≤ a,b ≤ 1,000,000,000）。

                ## 输出
                一行两个整数：交换后的 `a b`，用空格分隔。

                ## 提示
                - 形参写成 `long long *a, long long *b`
                - 函数里用 `*a`、`*b` 访问调用方的变量
                """,
            InputFormat: "一行两个整数 a b。",
            OutputFormat: "一行两个整数：交换后的 a b。",
            StarterCode: """
                #include <stdio.h>

                void swap(long long *a, long long *b) {
                    /* TODO: 通过指针交换 *a 和 *b */
                }

                int main(void) {
                    long long a, b;
                    if (scanf("%lld %lld", &a, &b) != 2) return 1;

                    swap(&a, &b);
                    printf("%lld %lld\n", a, b);
                    return 0;
                }
                """,
            Hints:
            [
                "形参是指针，函数里 `*a` 才是调用方的变量。",
                "先用一个临时变量保存 `*a`，再赋值。",
                "调用时传地址：`swap(&a, &b)`。",
                "`long long t = *a; *a = *b; *b = t;`",
            ],
            Tests:
            [
                ("3 5", "5 3", false),
                ("-7 7", "7 -7", false),
                ("0 0", "0 0", true),
                ("1000000000 -1000000000", "-1000000000 1000000000", false),
                ("-1 42", "42 -1", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                void swap(long long *a, long long *b) {
                    long long t = *a;
                    *a = *b;
                    *b = t;
                }

                int main(void) {
                    long long a, b;
                    if (scanf("%lld %lld", &a, &b) != 2) return 1;
                    swap(&a, &b);
                    printf("%lld %lld\n", a, b);
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                /* 错解：形参是普通变量，函数里交换的只是副本 */
                void swap(long long a, long long b) {
                    long long t = a;
                    a = b;
                    b = t;
                }

                int main(void) {
                    long long a, b;
                    if (scanf("%lld %lld", &a, &b) != 2) return 1;
                    swap(a, b);
                    printf("%lld %lld\n", a, b);
                    return 0;
                }
                """),

        new(
            Id: "second-max",
            Title: "严格第二大值",
            Difficulty: "medium",
            Topics: ["数组", "边界处理"],
            StatementMd: """
                给 `n` 个非负整数，求其中「严格第二大」的值（相同数值只算一个）。如果所有数都相同，就不存在第二大值。这道题练的是边界与去重。

                ## 输入
                第一行一个整数 `n`（2 ≤ n ≤ 1000）；第二行 `n` 个整数（0 ≤ 每个数 ≤ 1,000,000,000）。

                ## 输出
                严格第二大的值；不存在时输出 `NO`。

                ## 提示
                - 维护最大和次大两个变量
                - 和最大值相等的数不能算作第二大
                """,
            InputFormat: "第一行整数 n；第二行 n 个整数。",
            OutputFormat: "严格第二大的值，或 NO。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    long long best = -1, second = -1;
                    for (int i = 0; i < n; i++) {
                        long long x;
                        if (scanf("%lld", &x) != 1) return 1;
                        /* TODO: 更新 best 与 second（相同值只算一次） */
                    }

                    if (second < 0) printf("NO\n");
                    else printf("%lld\n", second);
                    return 0;
                }
                """,
            Hints:
            [
                "用 `best` 存最大值，`second` 存严格小于它的最大值。",
                "`x > best` 时把旧 `best` 挪给 `second`；`x < best && x > second` 时更新 `second`。",
                "`x == best` 要跳过，否则重复值会被当成第二大。",
                "所有数都是非负的，所以 `second` 初值可以设成 -1 表示「还没有」。",
            ],
            Tests:
            [
                ("5\n3 1 4 1 5", "4", false),
                ("3\n5 5 5", "NO", true),
                ("2\n1 2", "1", true),
                ("6\n9 8 7 6 5 4", "8", false),
                ("4\n1000000000 0 1000000000 0", "0", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    long long best = -1, second = -1;
                    for (int i = 0; i < n; i++) {
                        long long x;
                        if (scanf("%lld", &x) != 1) return 1;
                        if (x > best) {
                            second = best;
                            best = x;
                        } else if (x < best && x > second) {
                            second = x;
                        }
                    }

                    if (second < 0) printf("NO\n");
                    else printf("%lld\n", second);
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    long long best = -1, second = -1;
                    for (int i = 0; i < n; i++) {
                        long long x;
                        if (scanf("%lld", &x) != 1) return 1;
                        if (x > best) {
                            second = best;
                            best = x;
                        } else if (x > second) {
                            /* 错解：没有排除「等于最大值」的重复值 */
                            second = x;
                        }
                    }

                    if (second < 0) printf("NO\n");
                    else printf("%lld\n", second);
                    return 0;
                }
                """),

        new(
            Id: "array-rotate",
            Title: "数组循环右移",
            Difficulty: "medium",
            Topics: ["数组", "取模"],
            StatementMd: """
                给 `n` 个整数，把整个数组循环右移 `k` 位后输出。这道题练的是下标取模与「移动次数可能比长度大」。

                ## 输入
                第一行两个整数 `n k`（1 ≤ n ≤ 1000，0 ≤ k ≤ 1,000,000,000）；
                第二行 `n` 个整数（用空格分隔）。

                ## 输出
                右移后的 `n` 个整数，一行输出，数字之间一个空格，行末不要多余空格。

                ## 提示
                - `k` 可能远大于 `n`，先做 `k %= n`
                - 输出第 `i` 个数时，它来自原数组的哪个下标
                """,
            InputFormat: "第一行 n k；第二行 n 个整数。",
            OutputFormat: "一行 n 个整数，右移 k 位后的结果。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    long long k;
                    if (scanf("%d %lld", &n, &k) != 2) return 1;

                    int a[1000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%d", &a[i]) != 1) return 1;
                    }

                    /* TODO: 循环右移 k 位后按行输出，行末不要多余空格 */
                    printf("\n");
                    return 0;
                }
                """,
            Hints:
            [
                "先把 `k` 对 `n` 取模；移动 `n` 位等于没动。",
                "右移 `k` 位后，结果第 `i` 位来自原数组的 `(i - k + n) % n`。",
                "也可以从原数组下标 `n - k` 开始，绕一圈输出。",
                "输出空格的老办法：先输出第一个数，之后每个数前面补空格。",
            ],
            Tests:
            [
                ("5 2\n1 2 3 4 5", "4 5 1 2 3", false),
                ("3 0\n7 8 9", "7 8 9", true),
                ("4 4\n1 2 3 4", "1 2 3 4", false),
                ("1 1000000000\n42", "42", true),
                ("6 4\n1 2 3 4 5 6", "3 4 5 6 1 2", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    long long k;
                    if (scanf("%d %lld", &n, &k) != 2) return 1;

                    int a[1000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%d", &a[i]) != 1) return 1;
                    }

                    k %= n;
                    for (int i = 0; i < n; i++) {
                        int idx = (int)((i - k + n) % n);
                        printf("%d", a[idx]);
                        if (i < n - 1) putchar(' ');
                    }
                    putchar('\n');
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    long long k;
                    if (scanf("%d %lld", &n, &k) != 2) return 1;

                    int a[1000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%d", &a[i]) != 1) return 1;
                    }

                    /* 错解：这是循环左移，方向反了 */
                    k %= n;
                    for (int i = 0; i < n; i++) {
                        printf("%d", a[(int)((i + k) % n)]);
                        if (i < n - 1) putchar(' ');
                    }
                    putchar('\n');
                    return 0;
                }
                """),

        new(
            Id: "palindrome-string",
            Title: "判断回文串",
            Difficulty: "easy",
            Topics: ["字符串", "双指针"],
            StatementMd: """
                给一个只含小写字母的字符串，判断它正着读和反着读是否一样。这道题练的是用两个下标从两头向中间比较。

                ## 输入
                一行字符串，长度 1 到 1000，只含小写字母。

                ## 输出
                是回文串输出 `YES`，否则输出 `NO`。

                ## 提示
                - 左指针从 0 开始，右指针从 `len - 1` 开始
                - 任意一对字符不相等就可以直接判 NO
                """,
            InputFormat: "一行只含小写字母的字符串。",
            OutputFormat: "是回文串输出 YES，否则输出 NO。",
            StarterCode: """
                #include <stdio.h>
                #include <string.h>

                int main(void) {
                    char s[1005];
                    if (scanf("%1004s", s) != 1) return 1;
                    int len = (int)strlen(s);

                    /* TODO: 判断 s 是否为回文串，输出 YES 或 NO */
                    printf("NO\n");

                    return 0;
                }
                """,
            Hints:
            [
                "用 `i` 指向头、`j` 指向尾，每次比较 `s[i]` 和 `s[j]`。",
                "循环条件是 `i < j`；相等就 `i++`、`j--`。",
                "一旦发现不相等，立刻输出 NO 并返回。",
                "只用 `len / 2` 次比较也能判断，但两边向中间更好理解。",
            ],
            Tests:
            [
                ("a", "YES", true),
                ("abba", "YES", false),
                ("abcba", "YES", false),
                ("ab", "NO", false),
                ("level", "YES", false),
            ],
            ReferenceCode: """
                #include <stdio.h>
                #include <string.h>

                int main(void) {
                    char s[1005];
                    if (scanf("%1004s", s) != 1) return 1;
                    int len = (int)strlen(s);

                    int i = 0, j = len - 1;
                    while (i < j) {
                        if (s[i] != s[j]) {
                            printf("NO\n");
                            return 0;
                        }
                        i++;
                        j--;
                    }
                    printf("YES\n");
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>
                #include <string.h>

                int main(void) {
                    char s[1005];
                    if (scanf("%1004s", s) != 1) return 1;
                    int len = (int)strlen(s);

                    /* 错解：下标写成了 len - i，越过了字符串末尾的 '\0' */
                    for (int i = 0; i < len / 2; i++) {
                        if (s[i] != s[len - i]) {
                            printf("NO\n");
                            return 0;
                        }
                    }
                    printf("YES\n");
                    return 0;
                }
                """),

        new(
            Id: "gcd-lcm",
            Title: "最大公约数与最小公倍数",
            Difficulty: "medium",
            Topics: ["数学", "函数"],
            StatementMd: """
                给两个正整数，求它们的最大公约数与最小公倍数。这道题练辗转相除，以及「先除后乘」防溢出。

                ## 输入
                一行两个正整数 `a b`（1 ≤ a,b ≤ 1,000,000,000）。

                ## 输出
                一行两个整数：`gcd(a,b)` 与 `lcm(a,b)`，用空格分隔。`lcm` 可能超过 32 位整数范围。

                ## 提示
                - 辗转相除：`gcd(a,b) = gcd(b, a % b)`
                - `lcm = a / gcd * b`，先除后乘
                """,
            InputFormat: "一行两个正整数 a b。",
            OutputFormat: "一行两个整数：gcd 与 lcm。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    long long a, b;
                    if (scanf("%lld %lld", &a, &b) != 2) return 1;

                    /* TODO: 求 gcd 与 lcm（lcm 用 long long，先除后乘） */
                    printf("%lld %lld\n", 0LL, 0LL);
                    return 0;
                }
                """,
            Hints:
            [
                "用 `while (b != 0) { t = a % b; a = b; b = t; }` 求 gcd。",
                "循环结束时 `a` 就是最大公约数。",
                "`lcm = a / gcd * b`，如果先乘再除，两个 10^9 相乘会溢出 32 位。",
                "`a = b = 1` 时答案是 `1 1`，这是最小边界。",
            ],
            Tests:
            [
                ("12 18", "6 36", false),
                ("1 1", "1 1", true),
                ("7 13", "1 91", false),
                ("1000000000 999999999", "1 999999999000000000", false),
                ("1000000000 1", "1 1000000000", true),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    long long a, b;
                    if (scanf("%lld %lld", &a, &b) != 2) return 1;

                    long long x = a, y = b;
                    while (y != 0) {
                        long long t = x % y;
                        x = y;
                        y = t;
                    }
                    long long g = x;
                    printf("%lld %lld\n", g, a / g * b);
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    int a, b;
                    if (scanf("%d %d", &a, &b) != 2) return 1;

                    int x = a, y = b;
                    while (y != 0) {
                        int t = x % y;
                        x = y;
                        y = t;
                    }
                    /* 错解：用 int 存 lcm，两个 10^9 相乘会溢出 */
                    printf("%d %d\n", x, a / x * b);
                    return 0;
                }
                """),

        new(
            Id: "fib-mod",
            Title: "斐波那契数取模",
            Difficulty: "medium",
            Topics: ["循环", "递推", "取模"],
            StatementMd: """
                求斐波那契数列第 `n` 项对 1,000,000,007 取模的结果。这道题练递推，以及「每步取模」防溢出的写法。

                斐波那契数列：`F(1)=1`、`F(2)=1`，从第三项起 `F(n)=F(n-1)+F(n-2)`。

                ## 输入
                一行一个整数 `n`（1 ≤ n ≤ 1,000,000）。

                ## 输出
                一行一个整数，表示 `F(n) mod 1,000,000,007`。

                ## 提示
                - 用循环从第三项推到第 n 项，O(n) 足够
                - 每一步都取模，不要等最后才取
                """,
            InputFormat: "一行一个整数 n。",
            OutputFormat: "一行一个整数，F(n) 对 1,000,000,007 取模。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    long long n;
                    if (scanf("%lld", &n) != 1) return 1;

                    const long long MOD = 1000000007;
                    long long a = 1, b = 1;

                    /* TODO: 递推到第 n 项，输出 b % MOD */
                    printf("%lld\n", b);
                    return 0;
                }
                """,
            Hints:
            [
                "n 只有 1 或 2 时答案都是 1。",
                "从 `i = 3` 循环到 `n`，每次 `c = (a + b) % MOD`，再把 `a`、`b` 往后挪。",
                "每一步都取模，可以把数值一直压在 1,000,000,007 以内。",
                "用 `unsigned int` 不取模会按 2^32 回绕，和「对 1,000,000,007 取模」是两回事。",
            ],
            Tests:
            [
                ("1", "1", true),
                ("2", "1", true),
                ("3", "2", false),
                ("10", "55", false),
                ("50", "586268941", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    long long n;
                    if (scanf("%lld", &n) != 1) return 1;

                    const long long MOD = 1000000007;
                    if (n <= 2) {
                        printf("1\n");
                        return 0;
                    }

                    long long a = 1, b = 1;
                    for (long long i = 3; i <= n; i++) {
                        long long c = (a + b) % MOD;
                        a = b;
                        b = c;
                    }
                    printf("%lld\n", b);
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    long long n;
                    if (scanf("%lld", &n) != 1) return 1;

                    /* 错解：用 unsigned int 且完全不取模，数值按 2^32 回绕 */
                    unsigned int a = 1, b = 1;
                    for (long long i = 3; i <= n; i++) {
                        unsigned int c = a + b;
                        a = b;
                        b = c;
                    }
                    printf("%u\n", b);
                    return 0;
                }
                """),
    ];
}
