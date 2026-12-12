namespace HongJiInn.Desktop.Data;

/// <summary>
/// v0.11 题库分类：一套题，只分「算法题」和「解法题」两类。
///
/// - 算法题（algorithm）：解题的关键是选对算法/数据结构，或者复杂度是考点；
/// - 解法题（solution）：解题的关键是语法、标准库、框架 API、输入输出格式处理。
///
/// 这个划分只看「这题在练什么」，不看难度；同一道题换语言不改变分类。
/// </summary>
public static partial class SeedProblems
{
    public const string KindAlgorithm = "algorithm";
    public const string KindSolution = "solution";

    private static readonly Dictionary<string, string> KindById = new(StringComparer.Ordinal)
    {
        // C 原题
        ["array-rotate"] = KindAlgorithm,
        ["binary-search"] = KindAlgorithm,
        ["char-class-count"] = KindSolution,
        ["container-water"] = KindAlgorithm,
        ["count-vowels"] = KindSolution,
        ["fib-mod"] = KindAlgorithm,
        ["gcd-lcm"] = KindAlgorithm,
        ["hash-most-char"] = KindAlgorithm,
        ["is-prime"] = KindAlgorithm,
        ["josephus"] = KindAlgorithm,
        ["leap-year"] = KindSolution,
        ["list-cycle"] = KindAlgorithm,
        ["list-middle"] = KindAlgorithm,
        ["longest-common-prefix"] = KindAlgorithm,
        ["max-of-three"] = KindSolution,
        ["merge-intervals"] = KindAlgorithm,
        ["merge-two-lists"] = KindAlgorithm,
        ["move-zeroes"] = KindAlgorithm,
        ["palindrome-string"] = KindAlgorithm,
        ["pointer-swap"] = KindSolution,
        ["quick-sort"] = KindAlgorithm,
        ["remove-nth-from-end"] = KindAlgorithm,
        ["reverse-array"] = KindSolution,
        ["reverse-list"] = KindAlgorithm,
        ["second-max"] = KindAlgorithm,
        ["stack-eval"] = KindAlgorithm,
        ["sum-1-to-n"] = KindSolution,
        ["three-sum-count"] = KindAlgorithm,
        ["two-sum"] = KindAlgorithm,
        ["valid-parens"] = KindAlgorithm,

        // JavaScript 原题
        ["js-binary-search"] = KindAlgorithm,
        ["js-brackets"] = KindAlgorithm,
        ["js-caesar"] = KindSolution,
        ["js-flatten"] = KindAlgorithm,
        ["js-group-sales"] = KindSolution,
        ["js-json-deep-sum"] = KindAlgorithm,
        ["js-matrix-transpose"] = KindSolution,
        ["js-merge-intervals"] = KindAlgorithm,
        ["js-palindrome"] = KindSolution,
        ["js-reverse-words"] = KindSolution,
        ["js-rle"] = KindSolution,
        ["js-sum-range"] = KindSolution,
        ["js-top-k-words"] = KindAlgorithm,
        ["js-two-sum"] = KindAlgorithm,
        ["js-word-frequency"] = KindAlgorithm,

        // Python 原题
        ["py-api-body-sum"] = KindSolution,
        ["py-api-items"] = KindSolution,
        ["py-api-orders"] = KindSolution,
        ["py-api-sum"] = KindSolution,
        ["py-api-tasks"] = KindSolution,
        ["py-brackets"] = KindAlgorithm,
        ["py-json-group"] = KindSolution,
        ["py-matrix-transpose"] = KindSolution,
        ["py-merge-intervals"] = KindAlgorithm,
        ["py-pd-csv-total"] = KindSolution,
        ["py-pd-filter-top"] = KindSolution,
        ["py-pd-groupby"] = KindSolution,
        ["py-pd-missing"] = KindSolution,
        ["py-two-sum"] = KindAlgorithm,
        ["py-word-frequency"] = KindAlgorithm,
    };

    public static string KindOf(string problemId) =>
        KindById.TryGetValue(problemId, out var kind) ? kind : KindAlgorithm;

    public static string KindLabel(string kind) => kind == KindSolution ? "解法题" : "算法题";
}
