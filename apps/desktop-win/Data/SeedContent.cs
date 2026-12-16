using System.Text.Json;

namespace HongJiInn.Desktop.Data;

/// <summary>
/// 开发种子内容（W3 竖切片）。
///
/// 只给 2 关写「真内容」（C / 算法各 1），用来验收「能读完 1 关」：
/// 正文 + 可运行示例 + 来源折叠区三条链路都真的走得通，示例代码用 gcc 跑过并核对输出。
/// 其余 28 关保持明确标注的「开发占位」——正式内容按 v0.7 排期由 W6 内容管线产出、
/// W7–W8 人工终审后替换（CB-4/CB-5 两道闸不能省）。
///
/// 来源只放能核对的官方文档（cppreference），不编造掘金文章链接；
/// 正式内容终审时会补「讲法参考」那一条。
/// </summary>
public static class SeedContent
{
    /// <summary>当前种子内容版本；Database 用它决定要不要给已有库做内容迁移（v0.12：v9 新增 4 个方向 80 关阅读课，共 256 关阅读 / 316 关）。</summary>
    public const int Version = 9;

    public sealed record Source(string Url, string Title, string UsedFor);

    public sealed record DemoLevel(string Id, string BodyMd, string Code, string ExpectedOutput, string CardBack, Source[] Sources);

    /// <summary>C 语言：变量的声明与赋值。</summary>
    private const string VarBody = """
        **类比**：变量像客栈里的一间客房——类型决定房间能住什么客（`int` 只住整数），变量名是门牌号，赋值就是把客人送进房间。

        **反例**：`int a = 1.5;` 不会四舍五入，小数部分直接被截断成 1。编译器一般只给个警告，数据已经悄悄丢了。

        **结论**：先声明（定类型），再赋值（放数据）。类型同时决定内存大小和取值范围，所以别用 `char` 去装 1000。

        ## 本关要点
        - `int x;` 只声明，里面是未初始化的垃圾值，读它属于未定义行为
        - `int x = 0;` 声明并初始化，推荐写法
        - 同一作用域里不能重复声明同名变量

        跑一遍下面的例子，注意每次赋值后变量里剩下什么。
        """;

    private const string VarCode = """
        #include <stdio.h>

        int main(void) {
            int a = 7;      /* 声明 + 初始化 */
            int b;          /* 只声明：值是垃圾，先别读 */
            b = a * 2;      /* 赋值 */
            printf("a=%d b=%d\n", a, b);

            a = a + 1;      /* 重新赋值 */
            printf("a=%d\n", a);
            return 0;
        }
        """;

    /// <summary>算法：时间复杂度入门。</summary>
    private const string ComplexityBody = """
        **类比**：时间复杂度不看秒表，只看「规模翻倍时工作量怎么涨」。像找客栈里的房间：一间间数是 O(n)，按门牌号直接找是 O(1)。

        **反例**：在自己电脑上测出 A 跑 1 ms、B 跑 2 ms，就断定 A 更快——这只说明这台机器这一次的情况。n 涨到一百万时，B 可能反超，因为大 O 看的是增长趋势，不是某次耗时。

        **结论**：大 O 忽略常数和低阶项，只保留涨得最快的一项：3n² + 2n + 7 记作 O(n²)。

        ## 本关要点
        - 增长速度：O(1) < O(log n) < O(n) < O(n log n) < O(n²)
        - 嵌套循环常见 O(n²)，但内层次数与 n 无关时不是
        - 写题前先估复杂度，再决定用什么数据结构

        下面的例子把两种写法各跑一遍，数一数循环执行了多少次。
        """;

    private const string ComplexityCode = """
        #include <stdio.h>

        int main(void) {
            int n = 5;
            int linear = 0, quadratic = 0;

            for (int i = 0; i < n; i++) linear++;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++) quadratic++;

            printf("n=%d linear=%d quadratic=%d\n", n, linear, quadratic);
            return 0;
        }
        """;

    public static readonly DemoLevel[] Demos =
    [
        new(
            Id: "c.var-01",
            BodyMd: VarBody,
            Code: VarCode,
            ExpectedOutput: "a=7 b=14\na=8",
            CardBack: "类型决定内存大小与取值范围；声明后先初始化再用，读未初始化变量是未定义行为。",
            Sources:
            [
                new("https://en.cppreference.com/w/c/language/declarations",
                    "C 语言声明（cppreference）", "事实核对"),
                new("https://en.cppreference.com/w/c/language/arithmetic_types",
                    "C 算术类型：取值范围与转换（cppreference）", "事实核对"),
            ]),
        new(
            Id: "algo.complexity-01",
            BodyMd: ComplexityBody,
            Code: ComplexityCode,
            ExpectedOutput: "n=5 linear=5 quadratic=25",
            CardBack: "大 O 只看增长趋势：忽略常数与低阶项，3n²+2n+7 记作 O(n²)。",
            Sources: []),
    ];

    /// <summary>占位关卡的示例：能编译、能跑，但明确说没内容，不冒充真示例。</summary>
    public const string PlaceholderCode = """
        #include <stdio.h>

        int main(void) {
            printf("TODO: level content pending (W6 pipeline)\n");
            return 0;
        }
        """;

    public const string PlaceholderExpected = "TODO: level content pending (W6 pipeline)";

    /// <summary>把 <c>{lang, code, expected_output}</c> 序列化成 level.runnable_json（用序列化避免手写转义出错）。</summary>
    public static string RunnableJson(string code, string expectedOutput) =>
        JsonSerializer.Serialize(new { lang = "c", code, expected_output = expectedOutput });

    /// <summary>按关卡标题/知识点生成占位正文（老库升级时也用它刷新）。</summary>
    public static string PlaceholderBody(string title, string node) => $"""
        本关是**开发占位内容**：正式讲法与示例由 W6 内容管线产出、W7–W8 人工终审后替换。

        ## 本关会讲什么
        - 标题：{title}
        - 知识点：`{node}`

        ## 为什么先占位
        内容必须过「真编译 + 来源核对」两道闸（CB-4、CB-5）才能发布；没过闸的讲法宁可空着，也不先放假内容充数。
        """;
}
