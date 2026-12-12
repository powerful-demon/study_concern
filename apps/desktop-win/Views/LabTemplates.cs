using HongJiInn.Desktop.Data;

namespace HongJiInn.Desktop.Views;

/// <summary>
/// v0.11 实验室多语言模板：
/// - 空白练习：三种语言各给一个能跑的最小例子；
/// - 关卡跨语言重做：保留原关卡的期望输出，给目标语言一份起手骨架，
///   让用户用另一种语言复现同样的结果（这就是「切换编译器训练」）。
/// </summary>
public static class LabTemplates
{
    public const int ScratchExpected = 5050;

    public static string Scratch(string lang) => lang switch
    {
        "python" => """
            # 求 1 + 2 + ... + 100，输出结果
            n = 100
            print(sum(range(1, n + 1)))
            """,
        "javascript" => """
            // 求 1 + 2 + ... + 100，输出结果
            const n = 100;
            let sum = 0;
            for (let i = 1; i <= n; i++) sum += i;
            console.log(sum);
            """,
        _ => """
            #include <stdio.h>

            int main(void) {
                int n = 100;
                int sum = 0;
                for (int i = 1; i <= n; i++) {
                    sum += i;
                }
                printf("%d\n", sum);
                return 0;
            }
            """,
    };

    /// <summary>关卡切到另一种语言时的起手骨架：原示例语言只写在注释里，期望输出仍由阅读器/实验室显示。</summary>
    public static string ForLevel(Database.LevelDetail level, string targetLang, string originalLang)
    {
        var title = level.Title.Replace("\n", " ").Trim();
        if (title.Length > 40) title = title[..40] + "…";
        var from = originalLang switch
        {
            "python" => "Python",
            "javascript" => "JavaScript",
            _ => "C",
        };

        return targetLang switch
        {
            "python" => $"""
                # 本关《{title}》原示例是 {from}；用 Python 复现同样的输出。
                # 输出必须与「期望输出」逐字符一致；需要什么就先写注释再实现。
                # TODO: 在这里写 Python 代码
                print("")
                """,
            "javascript" => $"""
                // 本关《{title}》原示例是 {from}；用 JavaScript 复现同样的输出。
                // 输出必须与「期望输出」逐字符一致；需要什么就先写注释再实现。
                // TODO: 在这里写 JavaScript 代码
                console.log("");
                """,
            _ => $$"""
                #include <stdio.h>

                int main(void) {
                    /* 本关《{{title}}》原示例是 {{from}}；用 C 复现同样的输出。
                       输出必须与「期望输出」逐字符一致。 */
                    /* TODO: 在这里写 C 代码 */
                    return 0;
                }
                """,
        };
    }
}
