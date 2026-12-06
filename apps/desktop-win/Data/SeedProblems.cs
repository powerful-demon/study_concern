using System.Text.Json;

namespace HongJiInn.Desktop.Data;

/// <summary>
/// 题库种子：W9 起为正式 30 题（原创 18 + 改编 12，PB-1）；W13 追加 Python 15 题、W14 追加 JavaScript 15 题，现共 60 题。
///
/// - 原创 18：<see cref="NewCProblems"/>（8 道 C 语法/数组/字符串/指针）
///   + <see cref="NewAlgoProblems"/>（5 道算法）+ 本文件原有的 5 道基础题；
/// - 改编 12：<see cref="AdaptedProblems"/>，取 v0.6 6.3 的 24 题清单前 12 题，
///   题面/用例全部自写，只保留考点与解法思路，并按 PB-3 标注「改编自 LeetCode #n」+ 原题外链。
///
/// 每道题：5 个用例（含至少 1 个边界）、4 级提示、参考正解与至少 1 份错解。
/// 判题仍走 W5 的 <c>JudgeService</c>（LB-4 / 本机 gcc 显式降级），本文件只提供数据。
/// </summary>
public static partial class SeedProblems
{
    /// <summary>题库内容版本；Database 用它决定是否给已有库刷新题目、用例与提示（W14：60 题，含 JavaScript 15 题）。</summary>
    public const int Version = 4;

    public sealed record Sample(
        string Id,
        string Title,
        string Difficulty,
        string[] Topics,
        string StatementMd,
        string InputFormat,
        string OutputFormat,
        string StarterCode,
        string[] Hints,
        (string Input, string Expected, bool IsEdge)[] Tests,
        string ReferenceCode,
        string WrongCode,
        string SourceType = "original",
        string? OriginUrl = null,
        string? OriginNote = null,
        string Lang = "c");

    /// <summary>W5 的 5 道基础题（保留 id，已有做题记录不受影响），归入原创 18。</summary>
    private static readonly Sample[] BasicSamples =
    [
        new(
            Id: "sum-1-to-n",
            Title: "1 到 n 的和",
            Difficulty: "easy",
            Topics: ["循环", "整数溢出"],
            StatementMd: """
                给一个正整数 `n`，求 `1 + 2 + ... + n` 的结果。

                ## 输入
                一行一个整数 `n`（1 ≤ n ≤ 1,000,000）。

                ## 输出
                一行一个整数，表示累加结果。

                ## 提示
                - 结果可能超过 32 位整数范围，用 `long long`
                - 可以直接循环累加，也可以用等差数列公式
                """,
            InputFormat: "一行一个整数 n。",
            OutputFormat: "一行一个整数，表示 1 到 n 的和。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    long long n;
                    if (scanf("%lld", &n) != 1) return 1;

                    /* TODO: 计算 1 + 2 + ... + n，并输出到 stdout */
                    printf("%lld\n", 0LL);

                    return 0;
                }
                """,
            Hints:
            [
                "先想清楚求的是 1 到 n 的和，不是 1 到 n-1。",
                "可以用循环累加，也可以直接用等差数列公式 n(n+1)/2。",
                "n 最大 1,000,000，和会超过 int，用 long long 保存。",
                "`printf(\"%lld\\n\", n * (n + 1) / 2);`",
            ],
            Tests:
            [
                ("1", "1", false),
                ("10", "55", false),
                ("100", "5050", false),
                ("1000000", "500000500000", true),
                ("999999", "499999500000", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    long long n;
                    if (scanf("%lld", &n) != 1) return 1;
                    printf("%lld\n", n * (n + 1) / 2);
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;
                    int sum = 0;
                    for (int i = 1; i < n; i++) sum += i;
                    printf("%d\n", sum);
                    return 0;
                }
                """),

        new(
            Id: "max-of-three",
            Title: "三个数的最大值",
            Difficulty: "easy",
            Topics: ["分支", "比较"],
            StatementMd: """
                给三个整数 `a`、`b`、`c`，输出其中最大的一个。

                ## 输入
                一行三个整数，用空格分隔（-1,000,000,000 ≤ a,b,c ≤ 1,000,000,000）。

                ## 输出
                一行一个整数，表示最大值。

                ## 提示
                - 三个数都可能是负数
                - 先把 a 和 b 的较大值存下来，再和 c 比较
                """,
            InputFormat: "一行三个整数 a b c。",
            OutputFormat: "一行一个整数，表示三个数中的最大值。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    long long a, b, c;
                    if (scanf("%lld %lld %lld", &a, &b, &c) != 3) return 1;

                    /* TODO: 求三个数的最大值 */
                    printf("%lld\n", 0LL);

                    return 0;
                }
                """,
            Hints:
            [
                "先把 a 和 b 中较大的那个放进一个变量。",
                "再拿这个变量和 c 比较。",
                "所有数都可能是负数，别把初值写成 0。",
                "`long long max = a > b ? a : b; if (c > max) max = c;`",
            ],
            Tests:
            [
                ("1 2 3", "3", false),
                ("-5 -2 -9", "-2", true),
                ("7 7 7", "7", false),
                ("1000000000 -1000000000 0", "1000000000", false),
                ("0 -1 0", "0", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    long long a, b, c;
                    if (scanf("%lld %lld %lld", &a, &b, &c) != 3) return 1;
                    long long max = a > b ? a : b;
                    if (c > max) max = c;
                    printf("%lld\n", max);
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    int a, b, c;
                    if (scanf("%d %d %d", &a, &b, &c) != 3) return 1;
                    int max = 0;
                    if (a > max) max = a;
                    if (b > max) max = b;
                    if (c > max) max = c;
                    printf("%d\n", max);
                    return 0;
                }
                """),

        new(
            Id: "count-vowels",
            Title: "统计小写元音",
            Difficulty: "easy",
            Topics: ["字符串", "循环"],
            StatementMd: """
                给一行只含小写字母和空格的字符串，统计其中元音字母 `a`、`e`、`i`、`o`、`u` 的个数。

                输入可能是一行空字符串（此时答案是 0）。

                ## 输入
                一行字符串，长度不超过 1000，只含小写字母和空格。

                ## 输出
                一行一个整数，表示元音字母个数。

                ## 提示
                - 逐个字符读，遇到换行或文件结束就停止
                - 只统计小写元音，不用管大写
                """,
            InputFormat: "一行字符串（可能为空行）。",
            OutputFormat: "一行一个整数，表示元音字母个数。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    int c;
                    int count = 0;
                    while ((c = getchar()) != EOF && c != '\n') {
                        /* TODO: 判断 c 是不是小写元音 a/e/i/o/u */
                    }

                    printf("%d\n", count);
                    return 0;
                }
                """,
            Hints:
            [
                "用 getchar() 逐个读字符，读到换行或 EOF 就停。",
                "只需判断 a、e、i、o、u 五个字符。",
                "空行也要输出 0，这是正确的边界结果。",
                "`if (c == 'a' || c == 'e' || c == 'i' || c == 'o' || c == 'u') count++;`",
            ],
            Tests:
            [
                ("hello", "2", false),
                ("aeiou", "5", false),
                ("xyz", "0", false),
                ("", "0", true),
                ("the quick brown fox", "5", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    int count = 0;
                    int c;
                    while ((c = getchar()) != EOF && c != '\n') {
                        if (c == 'a' || c == 'e' || c == 'i' || c == 'o' || c == 'u') count++;
                    }
                    printf("%d\n", count);
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    int count = 0;
                    int c;
                    while ((c = getchar()) != EOF && c != '\n') {
                        if (c == 'a') count++;
                    }
                    printf("%d\n", count);
                    return 0;
                }
                """),

        new(
            Id: "reverse-array",
            Title: "反转数组输出",
            Difficulty: "easy",
            Topics: ["数组", "循环"],
            StatementMd: """
                第一行给整数 `n`，第二行给 `n` 个整数。把这 `n` 个数按相反顺序输出。

                ## 输入
                第一行一个整数 `n`（1 ≤ n ≤ 1000）；第二行 `n` 个整数，用空格分隔。

                ## 输出
                一行 `n` 个整数，数字之间用一个空格分隔，行末不要有多余空格。

                ## 提示
                - 先把数据存进数组，再从最后一个下标往前遍历
                - 注意行末空格：最后一个数字后面不要再输出空格
                """,
            InputFormat: "第一行整数 n；第二行 n 个整数。",
            OutputFormat: "一行 n 个整数，倒序排列，用一个空格分隔。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    int a[1000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%d", &a[i]) != 1) return 1;
                    }

                    /* TODO: 倒序输出，数字之间一个空格，行末不要多余空格 */
                    printf("\n");

                    return 0;
                }
                """,
            Hints:
            [
                "先把 n 个数存进数组。",
                "然后从下标 n-1 一直遍历到 0。",
                "数字之间一个空格，最后一个数字后面不要空格。",
                "先输出 a[i]，当 i > 0 时再补一个空格。",
            ],
            Tests:
            [
                ("3\n1 2 3", "3 2 1", false),
                ("1\n42", "42", true),
                ("5\n-1 0 7 8 -3", "-3 8 7 0 -1", false),
                ("4\n5 5 5 5", "5 5 5 5", false),
                ("2\n1000000 -1000000", "-1000000 1000000", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    int a[1000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%d", &a[i]) != 1) return 1;
                    }

                    for (int i = n - 1; i >= 0; i--) {
                        printf("%d", a[i]);
                        if (i > 0) putchar(' ');
                    }
                    putchar('\n');
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    for (int i = 0; i < n; i++) {
                        int x;
                        if (scanf("%d", &x) != 1) return 1;
                        printf("%d", x);
                        if (i < n - 1) putchar(' ');
                    }
                    putchar('\n');
                    return 0;
                }
                """),

        new(
            Id: "is-prime",
            Title: "判断素数",
            Difficulty: "medium",
            Topics: ["循环", "数学"],
            StatementMd: """
                给一个整数 `n`，判断它是不是素数。

                素数是只能被 1 和它本身整除、且大于 1 的整数。`1` 不是素数，`2` 是素数。

                ## 输入
                一行一个整数 `n`（1 ≤ n ≤ 1,000,000,000）。

                ## 输出
                是素数输出 `YES`，否则输出 `NO`。

                ## 提示
                - 只试除到 `sqrt(n)` 就够
                - 用 `i * i <= n` 当循环条件，避免浮点误差
                """,
            InputFormat: "一行一个整数 n。",
            OutputFormat: "是素数输出 YES，否则输出 NO。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    long long n;
                    if (scanf("%lld", &n) != 1) return 1;

                    /* TODO: 是素数输出 YES，否则输出 NO */
                    printf("NO\n");

                    return 0;
                }
                """,
            Hints:
            [
                "1 不是素数，2 是素数，先把这两种情况想清楚。",
                "只需试除到 sqrt(n)，不用试到 n-1。",
                "用 i * i <= n 作为循环条件，避免浮点误差。",
                "找到因子立刻输出 NO 并 return；循环结束输出 YES。",
            ],
            Tests:
            [
                ("1", "NO", true),
                ("2", "YES", false),
                ("17", "YES", false),
                ("1000000000", "NO", false),
                ("999999937", "YES", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    long long n;
                    if (scanf("%lld", &n) != 1) return 1;

                    if (n < 2) {
                        printf("NO\n");
                        return 0;
                    }
                    for (long long i = 2; i * i <= n; i++) {
                        if (n % i == 0) {
                            printf("NO\n");
                            return 0;
                        }
                    }
                    printf("YES\n");
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    long long n;
                    if (scanf("%lld", &n) != 1) return 1;

                    for (long long i = 2; i * i <= n; i++) {
                        if (n % i == 0) {
                            printf("NO\n");
                            return 0;
                        }
                    }
                    printf("YES\n");
                    return 0;
                }
                """),
    ];

    /// <summary>正式题库：原创 C 基础 5 + 原创 C 进阶 8 + 原创算法 5 + 改编 12 + W13 Python 15 + W14 JavaScript 15。</summary>
    public static Sample[] Samples { get; }

    static SeedProblems()
    {
        Samples =
        [
            .. BasicSamples,
            .. NewCProblems,
            .. NewAlgoProblems,
            .. AdaptedProblems,
            .. NewPythonProblems,
            .. NewJavaScriptProblems,
        ];
    }

    public static Sample? Find(string id) =>
        Samples.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.Ordinal));

    public static string TopicsJson(Sample sample) => JsonSerializer.Serialize(sample.Topics);

    public static string StarterJson(Sample sample) =>
        JsonSerializer.Serialize(new { lang = sample.Lang, code = sample.StarterCode });

    public static string ReferenceCode(string id) => Find(id)?.ReferenceCode ?? string.Empty;

    public static string WrongCode(string id) => Find(id)?.WrongCode ?? string.Empty;
}
