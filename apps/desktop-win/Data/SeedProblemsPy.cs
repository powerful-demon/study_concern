namespace HongJiInn.Desktop.Data;

/// <summary>
/// W13 Python 题库 15 题（全部原创）：每题 5 个用例（含边界）、4 级提示、
/// 参考正解与至少 1 份会被判错的错解；判题走内置 Python（见 Judge/PythonRunner.cs）。
/// </summary>
public static partial class SeedProblems
{
    private static readonly Sample[] NewPythonProblems =
    [
        new(
            Id: "py-word-frequency",
            Title: "词频统计",
            Difficulty: "easy",
            Topics: ["字符串", "哈希"],
            StatementMd: """
            给一行由空格分隔的小写单词，统计出现次数最多的单词。
            
            ## 输入
            一行若干小写单词，空格分隔（1 ≤ 单词数 ≤ 1000）。
            
            ## 输出
            一行两部分：出现次数最多的单词和它的次数，用空格分隔。次数并列时取字典序最小的单词。
            """,
            InputFormat: "一行小写单词，空格分隔。",
            OutputFormat: "一行「单词 次数」；并列时取字典序最小的单词。",
            StarterCode: """
            import sys
            from collections import Counter
            
            words = sys.stdin.read().split()
            
            # TODO: 统计词频，按（-次数, 单词）排序取第一项
            print("", 0)
            """,
            Hints:
            [
                "先把这一行拆成单词列表，再统计每个单词出现几次。",
                "`collections.Counter` 可以一次完成计数，`counts.items()` 拿到（单词, 次数）。",
                "并列时要取字典序最小的单词：排序键写成 `(-次数, 单词)`。",
                "`word, count = min(counts.items(), key=lambda kv: (-kv[1], kv[0]))`，然后 `print(word, count)`。",
            ],
            Tests:
            [
                ("apple banana apple", "apple 2", false),
                ("b a b a c", "a 2", true),
                ("z", "z 1", true),
                ("cat dog dog cat ant", "cat 2", false),
                ("x y z x y x", "x 3", false),
            ],
            ReferenceCode: """
            import sys
            from collections import Counter
            
            words = sys.stdin.read().split()
            counts = Counter(words)
            word, count = min(counts.items(), key=lambda kv: (-kv[1], kv[0]))
            print(word, count)
            """,
            WrongCode: """
            import sys
            from collections import Counter
            
            words = sys.stdin.read().split()
            word, count = Counter(words).most_common(1)[0]
            print(word, count)
            """,
            Lang: "python"),
        new(
            Id: "py-two-sum",
            Title: "两数之和（下标）",
            Difficulty: "medium",
            Topics: ["数组", "哈希"],
            StatementMd: """
            给一个整数数组和目标值，找出和为目标的唯一一对下标。
            
            ## 输入
            第一行两个整数 `n` 和 `target`（2 ≤ n ≤ 1000）。
            第二行 `n` 个整数，空格分隔。
            
            ## 输出
            一行两个下标（从 0 开始，升序），用空格分隔。保证恰有一组解。
            """,
            InputFormat: "第一行 n target；第二行 n 个整数。",
            OutputFormat: "一行两个下标，空格分隔，升序。",
            StarterCode: """
            import sys
            
            data = sys.stdin.read().split()
            n, target = int(data[0]), int(data[1])
            nums = list(map(int, data[2:2 + n]))
            
            # TODO: 用字典记录「值 -> 下标」，对每个数找 target - 当前值
            print(-1, -1)
            """,
            Hints:
            [
                "两层循环能过，但 O(n²)；想想怎么用哈希表把「找搭档」降到 O(1)。",
                "遍历一次，用字典记下已经见过的「值 -> 下标」。",
                "对当前值 value，先查 `target - value` 是否在字典里，再把 value 存进去；这样不会用到同一个下标两次。",
                "`need = target - value; if need in seen: print(seen[need], i); break; seen[value] = i`。",
            ],
            Tests:
            [
                ("""
            4 9
            2 7 11 15
            """, "0 1", false),
                ("""
            3 6
            3 3 4
            """, "0 1", true),
                ("""
            2 5
            1 4
            """, "0 1", true),
                ("""
            5 12
            5 1 9 3 2
            """, "2 3", false),
                ("""
            5 -8
            -3 -5 -2 0 1
            """, "0 1", false),
            ],
            ReferenceCode: """
            import sys
            
            data = sys.stdin.read().split()
            n, target = int(data[0]), int(data[1])
            nums = list(map(int, data[2:2 + n]))
            
            seen = {}
            for i, value in enumerate(nums):
                need = target - value
                if need in seen:
                    print(seen[need], i)
                    break
                seen[value] = i
            """,
            WrongCode: """
            import sys
            
            data = sys.stdin.read().split()
            n, target = int(data[0]), int(data[1])
            nums = list(map(int, data[2:2 + n]))
            
            ordered = sorted(nums)
            left, right = 0, n - 1
            while left < right:
                total = ordered[left] + ordered[right]
                if total == target:
                    break
                if total < target:
                    left += 1
                else:
                    right -= 1
            print(left, right)
            """,
            Lang: "python"),
        new(
            Id: "py-matrix-transpose",
            Title: "矩阵转置",
            Difficulty: "easy",
            Topics: ["数组", "矩阵"],
            StatementMd: """
            给一个 `m` 行 `n` 列的整数矩阵，输出它的转置。
            
            ## 输入
            第一行两个整数 `m`、`n`（1 ≤ m,n ≤ 100）。
            接下来 `m` 行，每行 `n` 个整数。
            
            ## 输出
            `n` 行，每行 `m` 个整数，用空格分隔。
            """,
            InputFormat: "第一行 m n；接下来 m 行每行 n 个整数。",
            OutputFormat: "n 行，每行 m 个整数。",
            StarterCode: """
            import sys
            
            lines = sys.stdin.read().strip().splitlines()
            m, n = map(int, lines[0].split())
            rows = [list(map(int, lines[i + 1].split())) for i in range(m)]
            
            # TODO: 按列输出：第 j 列变成第 j 行
            for row in rows:
                print(" ".join(map(str, row)))
            """,
            Hints:
            [
                "转置就是原来的第 j 列变成新矩阵的第 j 行。",
                "用两层循环：外层枚举列 j（0..n-1），内层枚举行 i（0..m-1）。",
                "新矩阵第 j 行有 m 个数：`rows[0][j], rows[1][j], ...`。",
                "`print(\" \".join(str(rows[i][j]) for i in range(m)))`，外层 `for j in range(n)`。",
            ],
            Tests:
            [
                ("""
            2 3
            1 2 3
            4 5 6
            """, """
            1 4
            2 5
            3 6
            """, false),
                ("""
            1 1
            7
            """, "7", true),
                ("""
            3 1
            1
            2
            3
            """, "1 2 3", true),
                ("""
            2 2
            1 2
            3 4
            """, """
            1 3
            2 4
            """, false),
                ("""
            2 3
            -1 0 1
            2 -3 4
            """, """
            -1 2
            0 -3
            1 4
            """, false),
            ],
            ReferenceCode: """
            import sys
            
            lines = sys.stdin.read().strip().splitlines()
            m, n = map(int, lines[0].split())
            rows = [list(map(int, lines[i + 1].split())) for i in range(m)]
            
            for j in range(n):
                print(" ".join(str(rows[i][j]) for i in range(m)))
            """,
            WrongCode: """
            import sys
            
            lines = sys.stdin.read().strip().splitlines()
            m, n = map(int, lines[0].split())
            rows = [list(map(int, lines[i + 1].split())) for i in range(m)]
            
            for row in rows:
                print(" ".join(str(value) for value in row))
            """,
            Lang: "python"),
        new(
            Id: "py-merge-intervals",
            Title: "合并区间",
            Difficulty: "medium",
            Topics: ["数组", "排序"],
            StatementMd: """
            给若干个闭区间，合并所有重叠或相接的区间。
            
            ## 输入
            第一行整数 `n`（1 ≤ n ≤ 1000）。
            接下来 `n` 行，每行两个整数 `l r`（l ≤ r，顺序任意）。
            
            ## 输出
            合并后的区间，每行 `l r`，按左端点升序。
            """,
            InputFormat: "第一行 n；接下来 n 行每行 l r。",
            OutputFormat: "合并后的区间，每行 l r，按左端点升序。",
            StarterCode: """
            import sys
            
            lines = sys.stdin.read().strip().splitlines()
            n = int(lines[0])
            intervals = [tuple(map(int, lines[i + 1].split())) for i in range(n)]
            
            # TODO: 先按左端点排序，再依次合并（注意 l <= 当前右端点也算重叠）
            merged = []
            print(len(merged))
            """,
            Hints:
            [
                "乱序区间不好合并，先按左端点排序。",
                "排序后维护一个「当前区间」，下一个区间的左端点与当前右端点比较。",
                "`l <= end`（包括相等）就要合并，右端点取两者最大值；否则把当前区间收下、换新的。",
                "循环结束后别忘了把最后一个当前区间也 append 进去。",
            ],
            Tests:
            [
                ("""
            3
            1 3
            2 6
            8 10
            """, """
            1 6
            8 10
            """, false),
                ("""
            2
            1 4
            4 5
            """, "1 5", true),
                ("""
            1
            -5 -1
            """, "-5 -1", true),
                ("""
            4
            5 6
            1 2
            8 9
            2 3
            """, """
            1 3
            5 6
            8 9
            """, false),
                ("""
            3
            10 12
            1 2
            3 4
            """, """
            1 2
            3 4
            10 12
            """, false),
            ],
            ReferenceCode: """
            import sys
            
            lines = sys.stdin.read().strip().splitlines()
            n = int(lines[0])
            intervals = [tuple(map(int, lines[i + 1].split())) for i in range(n)]
            intervals.sort()
            
            merged = []
            start, end = intervals[0]
            for left, right in intervals[1:]:
                if left <= end:
                    end = max(end, right)
                else:
                    merged.append((start, end))
                    start, end = left, right
            merged.append((start, end))
            
            for left, right in merged:
                print(left, right)
            """,
            WrongCode: """
            import sys
            
            lines = sys.stdin.read().strip().splitlines()
            n = int(lines[0])
            intervals = [tuple(map(int, lines[i + 1].split())) for i in range(n)]
            intervals.sort()
            
            merged = []
            start, end = intervals[0]
            for left, right in intervals[1:]:
                if left < end:
                    end = max(end, right)
                else:
                    merged.append((start, end))
                    start, end = left, right
            merged.append((start, end))
            
            for left, right in merged:
                print(left, right)
            """,
            Lang: "python"),
        new(
            Id: "py-json-group",
            Title: "JSON 分组求和",
            Difficulty: "medium",
            Topics: ["JSON", "哈希"],
            StatementMd: """
            给一个 JSON 数组，每个元素形如 `{"team": "A", "score": 3}`，按 team 汇总 score。
            
            ## 输入
            一行 JSON 数组（可能为空数组 `[]`）；`score` 为整数。
            
            ## 输出
            每个 team 一行 `team 总分`，按 team 字典序升序。没有元素时不输出。
            """,
            InputFormat: "一行 JSON 数组。",
            OutputFormat: "每行 `team 总分`，按 team 升序；空数组不输出。",
            StarterCode: """
            import sys
            import json
            from collections import defaultdict
            
            groups = json.loads(sys.stdin.read())
            
            # TODO: 按 team 汇总 score，按 team 字典序输出
            print(len(groups))
            """,
            Hints:
            [
                "先用 `json.loads` 解析，得到一个 list[dict]。",
                "用一个字典把 team 映射到总分，`defaultdict(int)` 可以省掉初始化。",
                "输出顺序按 team 字典序，不是输入顺序：`sorted(totals.items())`。",
                "`for team, total in sorted(totals.items()): print(team, total)`。",
            ],
            Tests:
            [
                ("[{\"team\":\"A\",\"score\":3},{\"team\":\"B\",\"score\":2},{\"team\":\"A\",\"score\":5}]", """
            A 8
            B 2
            """, false),
                ("[{\"team\":\"b\",\"score\":1}]", "b 1", true),
                ("[]", "", true),
                ("[{\"team\":\"C\",\"score\":-2},{\"team\":\"C\",\"score\":-3}]", "C -5", false),
                ("[{\"team\":\"x\",\"score\":1},{\"team\":\"a\",\"score\":2}]", """
            a 2
            x 1
            """, false),
            ],
            ReferenceCode: """
            import sys
            import json
            from collections import defaultdict
            
            groups = json.loads(sys.stdin.read())
            totals = defaultdict(int)
            for item in groups:
                totals[item["team"]] += item["score"]
            
            for team, total in sorted(totals.items()):
                print(team, total)
            """,
            WrongCode: """
            import sys
            import json
            from collections import defaultdict
            
            groups = json.loads(sys.stdin.read())
            totals = defaultdict(int)
            for item in groups:
                totals[item["team"]] += item["score"]
            
            for team, total in totals.items():
                print(team, total)
            """,
            Lang: "python"),
        new(
            Id: "py-brackets",
            Title: "有效括号",
            Difficulty: "medium",
            Topics: ["栈", "字符串"],
            StatementMd: """
            给若干个只含 `()`、`[]`、`{}` 的字符串，判断每个是否括号匹配。
            
            ## 输入
            第一行整数 `n`（1 ≤ n ≤ 100）。
            接下来 `n` 行，每行一个括号串（长度 ≤ 1000，可能为空行）。
            
            ## 输出
            每行 `YES` 或 `NO`。
            """,
            InputFormat: "第一行 n；接下来 n 行括号串（可能为空行）。",
            OutputFormat: "每行 YES / NO。",
            StarterCode: """
            import sys
            
            lines = sys.stdin.read().split("\n")
            n = int(lines[0])
            
            # TODO: 用栈匹配；遇到右括号时栈顶必须是配对的左括号
            for i in range(1, n + 1):
                s = lines[i] if i < len(lines) else ""
                print("YES")
            """,
            Hints:
            [
                "括号匹配是栈的典型问题：左括号入栈，右括号和栈顶配对。",
                "配对表可以写成 `{')': '(', ']': '[', '}': '{'}`。",
                "右括号来时栈为空，或者栈顶不配对，直接 NO；字符串处理完栈必须为空。",
                "注意空串算匹配，输出 YES；这里按行读取，不要用 split()，否则空行会丢。",
            ],
            Tests:
            [
                ("""
            3
            ()
            (]
            {[()]}
            """, """
            YES
            NO
            YES
            """, false),
                ("""
            1
            (
            """, "NO", true),
                ("""
            1
            
            
            """, "YES", true),
                ("""
            2
            ()[]{}
            ([)]
            """, """
            YES
            NO
            """, false),
                ("""
            1
            {{{{}}}}
            """, "YES", false),
            ],
            ReferenceCode: """
            import sys
            
            lines = sys.stdin.read().split("\n")
            n = int(lines[0])
            pairs = {")": "(", "]": "[", "}": "{"}
            
            for i in range(1, n + 1):
                s = lines[i].strip() if i < len(lines) else ""
                stack = []
                ok = True
                for ch in s:
                    if ch in "([{":
                        stack.append(ch)
                    elif ch in pairs:
                        if not stack or stack[-1] != pairs[ch]:
                            ok = False
                            break
                        stack.pop()
                    else:
                        ok = False
                        break
                print("YES" if ok and not stack else "NO")
            """,
            WrongCode: """
            import sys
            
            lines = sys.stdin.read().split("\n")
            n = int(lines[0])
            
            for i in range(1, n + 1):
                s = lines[i].strip() if i < len(lines) else ""
                left = sum(s.count(ch) for ch in "([{")
                right = sum(s.count(ch) for ch in ")]}")
                print("YES" if left == right else "NO")
            """,
            Lang: "python"),
        new(
            Id: "py-pd-csv-total",
            Title: "pandas：CSV 销售合计",
            Difficulty: "easy",
            Topics: ["pandas", "CSV"],
            StatementMd: """
            给一段 CSV 文本（表头 `city,sales`），用 pandas 读入并求所有销售额之和。
            
            ## 输入
            CSV 文本：第一行表头 `city,sales`，之后至少一行数据；`sales` 为整数。
            
            ## 输出
            一行一个整数，表示 sales 列的总和。
            """,
            InputFormat: "CSV 文本（表头 city,sales + 数据行）。",
            OutputFormat: "一行整数：sales 列总和。",
            StarterCode: """
            import sys
            import io
            import pandas as pd
            
            df = pd.read_csv(io.StringIO(sys.stdin.read()))
            
            # TODO: 求 sales 列的总和并输出整数
            print(0)
            """,
            Hints:
            [
                "`pd.read_csv` 不只接文件名，也能接 `io.StringIO` 里的文本。",
                "读进来后 `df[\"sales\"]` 就是销售额这一列。",
                "求和用 `.sum()`；输出整数记得 `int(...)`，否则可能是 `numpy.int64` 的样子。",
                "`print(int(df[\"sales\"].sum()))`。",
            ],
            Tests:
            [
                ("""
            city,sales
            杭州,120
            苏州,90
            
            """, "210", false),
                ("""
            city,sales
            A,0
            
            """, "0", true),
                ("""
            city,sales
            A,-5
            B,10
            
            """, "5", false),
                ("""
            city,sales
            A,1
            B,2
            C,3
            
            """, "6", false),
                ("""
            city,sales
            X,1000000
            
            """, "1000000", true),
            ],
            ReferenceCode: """
            import sys
            import io
            import pandas as pd
            
            df = pd.read_csv(io.StringIO(sys.stdin.read()))
            print(int(df["sales"].sum()))
            """,
            WrongCode: """
            import sys
            import io
            import pandas as pd
            
            df = pd.read_csv(io.StringIO(sys.stdin.read()))
            print(len(df))
            """,
            Lang: "python"),
        new(
            Id: "py-pd-filter-top",
            Title: "pandas：筛选前两名",
            Difficulty: "easy",
            Topics: ["pandas", "排序"],
            StatementMd: """
            给一段 CSV 文本（表头 `name,score`），输出分数最高的前 2 名。
            
            ## 输入
            CSV 文本：第一行表头 `name,score`，之后至少一行；`score` 为整数。
            
            ## 输出
            每行 `name score`，按分数降序；同分按 name 升序；不足 2 行就输出全部。
            """,
            InputFormat: "CSV 文本（表头 name,score + 数据行）。",
            OutputFormat: "每行 name score，按分数降序、同分按名字升序。",
            StarterCode: """
            import sys
            import io
            import pandas as pd
            
            df = pd.read_csv(io.StringIO(sys.stdin.read()))
            
            # TODO: 先按 score 降序、再按 name 升序，取前 2 行
            top = df.head(2)
            for name, score in zip(top["name"], top["score"]):
                print(name, score)
            """,
            Hints:
            [
                "排序要同时考虑两列：主键 score 降序，同分再按 name 升序。",
                "`sort_values` 可以接收列名列表与对应的 ascending 列表。",
                "`ascending=[False, True]` 表示第一列降序、第二列升序。",
                "`top = df.sort_values([\"score\", \"name\"], ascending=[False, True]).head(2)`。",
            ],
            Tests:
            [
                ("""
            name,score
            A,88
            B,95
            C,70
            
            """, """
            B 95
            A 88
            """, false),
                ("""
            name,score
            B,5
            A,5
            C,5
            
            """, """
            A 5
            B 5
            """, true),
                ("""
            name,score
            A,1
            
            """, "A 1", true),
                ("""
            name,score
            Z,10
            Y,20
            X,30
            
            """, """
            X 30
            Y 20
            """, false),
                ("""
            name,score
            A,5
            B,6
            C,7
            
            """, """
            C 7
            B 6
            """, false),
            ],
            ReferenceCode: """
            import sys
            import io
            import pandas as pd
            
            df = pd.read_csv(io.StringIO(sys.stdin.read()))
            top = df.sort_values(["score", "name"], ascending=[False, True]).head(2)
            for name, score in zip(top["name"], top["score"]):
                print(name, int(score))
            """,
            WrongCode: """
            import sys
            import io
            import pandas as pd
            
            df = pd.read_csv(io.StringIO(sys.stdin.read()))
            top = df.sort_values("name").head(2)
            for name, score in zip(top["name"], top["score"]):
                print(name, int(score))
            """,
            Lang: "python"),
        new(
            Id: "py-pd-groupby",
            Title: "pandas：按城市汇总销售",
            Difficulty: "medium",
            Topics: ["pandas", "分组"],
            StatementMd: """
            给一段 CSV 文本（表头 `city,item,sales`），按城市汇总销售额。
            
            ## 输入
            CSV 文本：第一行表头 `city,item,sales`，之后至少一行；`sales` 为整数。
            
            ## 输出
            每个城市一行 `city 合计`，按合计降序；合计并列按 city 字典序升序。
            """,
            InputFormat: "CSV 文本（表头 city,item,sales + 数据行）。",
            OutputFormat: "每行 city 合计，按合计降序、并列按城市名升序。",
            StarterCode: """
            import sys
            import io
            import pandas as pd
            
            df = pd.read_csv(io.StringIO(sys.stdin.read()))
            
            # TODO: groupby city 求和，按合计降序、城市名升序输出
            print(df["sales"].sum())
            """,
            Hints:
            [
                "先把同一城市的多行合成一行：`groupby` + `sum`。",
                "`as_index=False` 能让城市重新变回普通列，方便接着排序。",
                "排序键是 `[\"sales\", \"city\"]`，方向是 `[False, True]`。",
                "`result = df.groupby(\"city\", as_index=False)[\"sales\"].sum().sort_values([\"sales\", \"city\"], ascending=[False, True])`。",
            ],
            Tests:
            [
                ("""
            city,item,sales
            杭州,A,100
            杭州,B,60
            苏州,A,80
            苏州,A,20
            
            """, """
            杭州 160
            苏州 100
            """, false),
                ("""
            city,item,sales
            B,x,10
            A,y,10
            
            """, """
            A 10
            B 10
            """, true),
                ("""
            city,item,sales
            A,x,5
            
            """, "A 5", true),
                ("""
            city,item,sales
            B,x,1
            A,y,2
            B,z,3
            
            """, """
            B 4
            A 2
            """, false),
                ("""
            city,item,sales
            A,x,-1
            B,y,0
            
            """, """
            B 0
            A -1
            """, false),
            ],
            ReferenceCode: """
            import sys
            import io
            import pandas as pd
            
            df = pd.read_csv(io.StringIO(sys.stdin.read()))
            result = (df.groupby("city", as_index=False)["sales"].sum()
                        .sort_values(["sales", "city"], ascending=[False, True]))
            for city, total in zip(result["city"], result["sales"]):
                print(city, int(total))
            """,
            WrongCode: """
            import sys
            import io
            import pandas as pd
            
            df = pd.read_csv(io.StringIO(sys.stdin.read()))
            result = (df.groupby("city", as_index=False)["sales"].mean()
                        .sort_values(["sales", "city"], ascending=[False, True]))
            for city, total in zip(result["city"], result["sales"]):
                print(city, int(total))
            """,
            Lang: "python"),
        new(
            Id: "py-pd-missing",
            Title: "pandas：缺失值补均值",
            Difficulty: "medium",
            Topics: ["pandas", "缺失值"],
            StatementMd: """
            给一段 CSV 文本（表头 `name,score`），score 列可能有空值。用该列均值填充空值（保留 1 位小数）后输出。
            
            ## 输入
            CSV 文本：第一行表头 `name,score`，之后至少一行；score 可能为空（如 `B,`）。
            
            ## 输出
            按输入顺序，每行 `name score`，score 保留 1 位小数（如 `90.0`）。
            """,
            InputFormat: "CSV 文本（表头 name,score；score 可能为空）。",
            OutputFormat: "每行 name score（1 位小数），按输入顺序。",
            StarterCode: """
            import sys
            import io
            import pandas as pd
            
            df = pd.read_csv(io.StringIO(sys.stdin.read()))
            
            # TODO: 用 score 列均值填充空值（保留 1 位小数），再按输入顺序输出
            for name, score in zip(df["name"], df["score"]):
                print(name, score)
            """,
            Hints:
            [
                "空值读进来是 `NaN`，用 `df[\"score\"].isna()` 能看出来。",
                "均值用 `.mean()`；题目要求保留 1 位小数，先 `round(..., 1)` 再填充。",
                "`fillna` 会返回新列，记得赋回 `df[\"score\"]`。",
                "输出用 f-string：`f\"{score:.1f}\"`，这样 80 会显示成 80.0。",
            ],
            Tests:
            [
                ("""
            name,score
            A,80
            B,
            C,100
            
            """, """
            A 80.0
            B 90.0
            C 100.0
            """, false),
                ("""
            name,score
            A,70
            
            """, "A 70.0", true),
                ("""
            name,score
            A,88
            B,
            C,95
            D,70
            
            """, """
            A 88.0
            B 84.3
            C 95.0
            D 70.0
            """, false),
                ("""
            name,score
            A,1
            B,2
            C,
            
            """, """
            A 1.0
            B 2.0
            C 1.5
            """, false),
                ("""
            name,score
            A,-2
            B,
            C,2
            
            """, """
            A -2.0
            B 0.0
            C 2.0
            """, false),
            ],
            ReferenceCode: """
            import sys
            import io
            import pandas as pd
            
            df = pd.read_csv(io.StringIO(sys.stdin.read()))
            mean = round(df["score"].mean(), 1)
            df["score"] = df["score"].fillna(mean)
            for name, score in zip(df["name"], df["score"]):
                print(name, f"{score:.1f}")
            """,
            WrongCode: """
            import sys
            import io
            import pandas as pd
            
            df = pd.read_csv(io.StringIO(sys.stdin.read()))
            df["score"] = df["score"].fillna(0)
            for name, score in zip(df["name"], df["score"]):
                print(name, f"{score:.1f}")
            """,
            Lang: "python"),
        new(
            Id: "py-api-sum",
            Title: "FastAPI：查询参数求和",
            Difficulty: "easy",
            Topics: ["FastAPI", "Web"],
            StatementMd: """
            用 FastAPI 写一个 GET 接口 `/add`，接收两个整数查询参数 `a`、`b`，返回 `{"sum": a + b}`。
            
            ## 输入
            一行两个整数 `a b`（-1,000,000 ≤ a,b ≤ 1,000,000）。
            
            ## 输出
            一行：`状态码 JSON`，例如 `200 {'sum': 7}`。
            """,
            InputFormat: "一行两个整数 a b。",
            OutputFormat: "一行「状态码 + JSON」，例如 200 {'sum': 7}。",
            StarterCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI
            from fastapi.testclient import TestClient
            
            app = FastAPI()
            
            # TODO: 定义 GET /add，接收 a、b 两个 int 查询参数，返回 {"sum": a + b}
            
            data = sys.stdin.read().split()
            a, b = int(data[0]), int(data[1])
            client = TestClient(app)
            resp = client.get("/add", params={"a": a, "b": b})
            print(resp.status_code, resp.json())
            """,
            Hints:
            [
                "路由写成 `@app.get(\"/add\")`，函数参数就是查询参数。",
                "把参数标成 `a: int, b: int`，FastAPI 会自动把字符串转成整数。",
                "函数返回 dict，FastAPI 会把它序列化成 JSON。",
                "`@app.get(\"/add\")\\ndef add(a: int, b: int): return {\"sum\": a + b}`。",
            ],
            Tests:
            [
                ("3 4", "200 {'sum': 7}", false),
                ("-5 2", "200 {'sum': -3}", false),
                ("0 0", "200 {'sum': 0}", true),
                ("1000000 2000000", "200 {'sum': 3000000}", false),
                ("7 -10", "200 {'sum': -3}", false),
            ],
            ReferenceCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI
            from fastapi.testclient import TestClient
            
            app = FastAPI()
            
            @app.get("/add")
            def add(a: int, b: int):
                return {"sum": a + b}
            
            data = sys.stdin.read().split()
            a, b = int(data[0]), int(data[1])
            client = TestClient(app)
            resp = client.get("/add", params={"a": a, "b": b})
            print(resp.status_code, resp.json())
            """,
            WrongCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI
            from fastapi.testclient import TestClient
            
            app = FastAPI()
            
            @app.get("/add")
            def add(a: int, b: int):
                return {"sum": a - b}
            
            data = sys.stdin.read().split()
            a, b = int(data[0]), int(data[1])
            client = TestClient(app)
            resp = client.get("/add", params={"a": a, "b": b})
            print(resp.status_code, resp.json())
            """,
            Lang: "python"),
        new(
            Id: "py-api-orders",
            Title: "FastAPI：订单模型与校验",
            Difficulty: "medium",
            Topics: ["FastAPI", "Pydantic"],
            StatementMd: """
            用 FastAPI 写 POST `/orders`：请求体 `{"item": "...", "count": 3}`，`count` 必须在 1..10。
            成功返回 `{"item": item, "total": count * 10}`；不合法由 Pydantic 自动返回 422。
            
            ## 输入
            第一行物品名（字符串）；第二行数量（整数）。
            
            ## 输出
            成功：`200 {'item': '茶', 'total': 30}`；失败：`422`。
            """,
            InputFormat: "第一行物品名；第二行整数 count。",
            OutputFormat: "成功输出 200 + JSON；失败只输出 422。",
            StarterCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI
            from fastapi.testclient import TestClient
            from pydantic import BaseModel, Field
            
            class Order(BaseModel):
                # TODO: item 为字符串；count 为整数，范围 1..10
                item: str
                count: int
            
            app = FastAPI()
            
            # TODO: POST /orders 接收 Order，返回 {"item": item, "total": count * 10}
            
            lines = sys.stdin.read().splitlines()
            item = lines[0].strip()
            count = int(lines[1])
            client = TestClient(app)
            resp = client.post("/orders", json={"item": item, "count": count})
            if resp.status_code == 200:
                print(resp.status_code, resp.json())
            else:
                print(resp.status_code)
            """,
            Hints:
            [
                "请求体用 `BaseModel` 描述；函数参数写 `order: Order`。",
                "范围约束用 `Field`：`count: int = Field(gt=0, le=10)`。",
                "Pydantic 校验失败会由 FastAPI 转成 422，你不需要自己写 422。",
                "`@app.post(\"/orders\")\\ndef create(order: Order): return {\"item\": order.item, \"total\": order.count * 10}`。",
            ],
            Tests:
            [
                ("""
            茶
            3
            """, "200 {'item': '茶', 'total': 30}", false),
                ("""
            面
            1
            """, "200 {'item': '面', 'total': 10}", false),
                ("""
            茶
            0
            """, "422", true),
                ("""
            茶
            11
            """, "422", true),
                ("""
            书
            10
            """, "200 {'item': '书', 'total': 100}", false),
            ],
            ReferenceCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI
            from fastapi.testclient import TestClient
            from pydantic import BaseModel, Field
            
            class Order(BaseModel):
                item: str
                count: int = Field(gt=0, le=10)
            
            app = FastAPI()
            
            @app.post("/orders")
            def create(order: Order):
                return {"item": order.item, "total": order.count * 10}
            
            lines = sys.stdin.read().splitlines()
            item = lines[0].strip()
            count = int(lines[1])
            client = TestClient(app)
            resp = client.post("/orders", json={"item": item, "count": count})
            if resp.status_code == 200:
                print(resp.status_code, resp.json())
            else:
                print(resp.status_code)
            """,
            WrongCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI
            from fastapi.testclient import TestClient
            from pydantic import BaseModel, Field
            
            class Order(BaseModel):
                item: str
                count: int
            
            app = FastAPI()
            
            @app.post("/orders")
            def create(order: Order):
                return {"item": order.item, "total": order.count * 10}
            
            lines = sys.stdin.read().splitlines()
            item = lines[0].strip()
            count = int(lines[1])
            client = TestClient(app)
            resp = client.post("/orders", json={"item": item, "count": count})
            if resp.status_code == 200:
                print(resp.status_code, resp.json())
            else:
                print(resp.status_code)
            """,
            Lang: "python"),
        new(
            Id: "py-api-items",
            Title: "FastAPI：路径参数与 404",
            Difficulty: "easy",
            Topics: ["FastAPI", "路径参数"],
            StatementMd: """
            用 FastAPI 写 GET `/items/{item_id}`：1→茶、2→面、3→书，返回 `{"id": id, "name": 名称}`；其他 id 返回 404 `{"detail": "not found"}`。
            
            ## 输入
            一行一个整数 `item_id`。
            
            ## 输出
            `200 {'id': 1, 'name': '茶'}` 或 `404 {'detail': 'not found'}`。
            """,
            InputFormat: "一行一个整数 item_id。",
            OutputFormat: "一行「状态码 + JSON」。",
            StarterCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI
            from fastapi.testclient import TestClient
            
            app = FastAPI()
            ITEMS = {1: "茶", 2: "面", 3: "书"}
            
            # TODO: GET /items/{item_id}：存在返回 {"id": id, "name": 名称}，否则抛 HTTPException(404, "not found")
            
            item_id = int(sys.stdin.read().strip())
            client = TestClient(app)
            resp = client.get(f"/items/{item_id}")
            print(resp.status_code, resp.json())
            """,
            Hints:
            [
                "路径参数写在路由里：`@app.get(\"/items/{item_id}\")`，函数参数同名。",
                "1..3 有对应名称，其余要返回 404，而不是 200 + 空值。",
                "FastAPI 用 `from fastapi import HTTPException` 抛 404。",
                "`raise HTTPException(status_code=404, detail=\"not found\")`，这样响应体是 `{'detail': 'not found'}`。",
            ],
            Tests:
            [
                ("1", "200 {'id': 1, 'name': '茶'}", false),
                ("3", "200 {'id': 3, 'name': '书'}", false),
                ("4", "404 {'detail': 'not found'}", true),
                ("0", "404 {'detail': 'not found'}", true),
                ("-1", "404 {'detail': 'not found'}", true),
            ],
            ReferenceCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI, HTTPException
            from fastapi.testclient import TestClient
            
            app = FastAPI()
            ITEMS = {1: "茶", 2: "面", 3: "书"}
            
            @app.get("/items/{item_id}")
            def get_item(item_id: int):
                if item_id not in ITEMS:
                    raise HTTPException(status_code=404, detail="not found")
                return {"id": item_id, "name": ITEMS[item_id]}
            
            item_id = int(sys.stdin.read().strip())
            client = TestClient(app)
            resp = client.get(f"/items/{item_id}")
            print(resp.status_code, resp.json())
            """,
            WrongCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI
            from fastapi.testclient import TestClient
            
            app = FastAPI()
            ITEMS = {1: "茶", 2: "面", 3: "书"}
            
            @app.get("/items/{item_id}")
            def get_item(item_id: int):
                return {"id": item_id, "name": ITEMS.get(item_id, "未知")}
            
            item_id = int(sys.stdin.read().strip())
            client = TestClient(app)
            resp = client.get(f"/items/{item_id}")
            print(resp.status_code, resp.json())
            """,
            Lang: "python"),
        new(
            Id: "py-api-tasks",
            Title: "FastAPI：limit 校验",
            Difficulty: "medium",
            Topics: ["FastAPI", "Web"],
            StatementMd: """
            用 FastAPI 写 GET `/tasks`，查询参数 `limit` 默认 3，至少为 1；返回前 limit 个任务的数量 `{"count": N}`（任务固定 3 个）。
            limit 小于 1 时由 FastAPI 返回 422。
            
            ## 输入
            一行一个整数 `limit`。
            
            ## 输出
            成功：`200 {'count': N}`；失败：`422`。
            """,
            InputFormat: "一行一个整数 limit。",
            OutputFormat: "成功输出 200 + JSON；失败只输出 422。",
            StarterCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI, Query
            from fastapi.testclient import TestClient
            
            TASKS = [{"id": 1, "done": True}, {"id": 2, "done": False}, {"id": 3, "done": True}]
            app = FastAPI()
            
            # TODO: GET /tasks?limit=，limit 至少 1、默认 3；返回 {"count": len(TASKS[:limit])}
            
            limit = int(sys.stdin.read().strip())
            client = TestClient(app)
            resp = client.get("/tasks", params={"limit": limit})
            if resp.status_code == 200:
                print(resp.status_code, resp.json())
            else:
                print(resp.status_code)
            """,
            Hints:
            [
                "查询参数约束用 `Query`：`limit: int = Query(default=3, ge=1)`。",
                "`ge=1` 表示大于等于 1；不满足时 FastAPI 返回 422。",
                "取前 N 个用切片 `TASKS[:limit]`，超过长度也只会返回全部。",
                "`@app.get(\"/tasks\")\\ndef tasks(limit: int = Query(default=3, ge=1)): return {\"count\": len(TASKS[:limit])}`。",
            ],
            Tests:
            [
                ("1", "200 {'count': 1}", false),
                ("3", "200 {'count': 3}", false),
                ("5", "200 {'count': 3}", false),
                ("0", "422", true),
                ("2", "200 {'count': 2}", false),
            ],
            ReferenceCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI, Query
            from fastapi.testclient import TestClient
            
            TASKS = [{"id": 1, "done": True}, {"id": 2, "done": False}, {"id": 3, "done": True}]
            app = FastAPI()
            
            @app.get("/tasks")
            def tasks(limit: int = Query(default=3, ge=1)):
                return {"count": len(TASKS[:limit])}
            
            limit = int(sys.stdin.read().strip())
            client = TestClient(app)
            resp = client.get("/tasks", params={"limit": limit})
            if resp.status_code == 200:
                print(resp.status_code, resp.json())
            else:
                print(resp.status_code)
            """,
            WrongCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI, Query
            from fastapi.testclient import TestClient
            
            TASKS = [{"id": 1, "done": True}, {"id": 2, "done": False}, {"id": 3, "done": True}]
            app = FastAPI()
            
            @app.get("/tasks")
            def tasks(limit: int = 3):
                return {"count": len(TASKS[:limit])}
            
            limit = int(sys.stdin.read().strip())
            client = TestClient(app)
            resp = client.get("/tasks", params={"limit": limit})
            if resp.status_code == 200:
                print(resp.status_code, resp.json())
            else:
                print(resp.status_code)
            """,
            Lang: "python"),
        new(
            Id: "py-api-body-sum",
            Title: "FastAPI：请求体求和",
            Difficulty: "easy",
            Topics: ["FastAPI", "Pydantic"],
            StatementMd: """
            用 FastAPI 写 POST `/sum`：请求体 `{"nums": [1, 2, 3]}`，返回 `{"sum": 所有元素之和}`。
            
            ## 输入
            一行若干整数，空格分隔（至少 1 个）。
            
            ## 输出
            一行：`200 {'sum': 6}`。
            """,
            InputFormat: "一行若干整数，空格分隔。",
            OutputFormat: "一行「状态码 + JSON」。",
            StarterCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI
            from fastapi.testclient import TestClient
            from pydantic import BaseModel
            
            class Numbers(BaseModel):
                nums: list[int]
            
            app = FastAPI()
            
            # TODO: POST /sum 接收 Numbers，返回 {"sum": 所有元素之和}
            
            nums = [int(x) for x in sys.stdin.read().split()]
            client = TestClient(app)
            resp = client.post("/sum", json={"nums": nums})
            print(resp.status_code, resp.json())
            """,
            Hints:
            [
                "请求体模型已经给你了：`Numbers.nums` 是 `list[int]`。",
                "函数参数写 `payload: Numbers`，访问 `payload.nums`。",
                "求和可以直接用内置 `sum(...)`。",
                "`@app.post(\"/sum\")\\ndef total(payload: Numbers): return {\"sum\": sum(payload.nums)}`。",
            ],
            Tests:
            [
                ("1 2 3", "200 {'sum': 6}", false),
                ("-1 -2 -3", "200 {'sum': -6}", false),
                ("5", "200 {'sum': 5}", true),
                ("1000 2000", "200 {'sum': 3000}", false),
                ("0 0 0", "200 {'sum': 0}", true),
            ],
            ReferenceCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI
            from fastapi.testclient import TestClient
            from pydantic import BaseModel
            
            class Numbers(BaseModel):
                nums: list[int]
            
            app = FastAPI()
            
            @app.post("/sum")
            def total(payload: Numbers):
                return {"sum": sum(payload.nums)}
            
            nums = [int(x) for x in sys.stdin.read().split()]
            client = TestClient(app)
            resp = client.post("/sum", json={"nums": nums})
            print(resp.status_code, resp.json())
            """,
            WrongCode: """
            import sys
            import warnings
            warnings.filterwarnings("ignore")
            from fastapi import FastAPI
            from fastapi.testclient import TestClient
            from pydantic import BaseModel
            
            class Numbers(BaseModel):
                nums: list[int]
            
            app = FastAPI()
            
            @app.post("/sum")
            def total(payload: Numbers):
                return {"sum": payload.nums[0]}
            
            nums = [int(x) for x in sys.stdin.read().split()]
            client = TestClient(app)
            resp = client.post("/sum", json={"nums": nums})
            print(resp.status_code, resp.json())
            """,
            Lang: "python"),
    ];
}
