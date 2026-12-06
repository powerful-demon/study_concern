namespace HongJiInn.Desktop.Data;

/// <summary>
/// W14 JavaScript 题库 15 题（全部原创）：每题 5 个用例（含边界）、4 级提示、
/// 参考正解与至少 1 份会被判错的错解；判题走内置 Node.js（见 Judge/NodeRunner.cs）。
/// </summary>
public static partial class SeedProblems
{
    private static readonly Sample[] NewJavaScriptProblems =
    [
        new(
            Id: "js-sum-range",
            Title: "1 到 n 的和",
            Difficulty: "easy",
            Topics: ["循环", "数学"],
            StatementMd: """
            给一个正整数 `n`，求 `1 + 2 + ... + n` 的结果。
            
            ## 输入
            一行一个整数 `n`（1 ≤ n ≤ 1,000,000）。
            
            ## 输出
            一行一个整数，表示累加结果。
            
            ## 提示
            - 可以用循环累加，也可以直接用等差数列公式
            - n 最大 1,000,000，结果约 5×10¹¹，在 Number 安全整数范围内
            """,
            InputFormat: "一行一个整数 n。",
            OutputFormat: "一行一个整数，表示 1 到 n 的和。",
            StarterCode: """
            const fs = require('node:fs');
            
            const n = Number(fs.readFileSync(0, 'utf8').trim());
            
            // TODO: 计算 1 + 2 + ... + n，并输出
            console.log(0);
            """,
            Hints:
            [
                "先想清楚求的是 1 到 n 的和，不是 1 到 n-1。",
                "可以用循环累加，也可以直接用等差数列公式 n(n+1)/2。",
                "n 最大 1,000,000，结果约 5×10¹¹，Number 能精确表示。",
                "`console.log(n * (n + 1) / 2);`",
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
            const fs = require('node:fs');
            
            const n = Number(fs.readFileSync(0, 'utf8').trim());
            console.log(n * (n + 1) / 2);
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const n = Number(fs.readFileSync(0, 'utf8').trim());
            let sum = 0;
            for (let i = 1; i < n; i++) sum += i;
            console.log(sum);
            """,
            Lang: "javascript"),
        new(
            Id: "js-word-frequency",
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
            const fs = require('node:fs');
            
            const words = fs.readFileSync(0, 'utf8').trim().split(/\s+/);
            
            // TODO: 用 Map 统计词频，再按（次数降序, 单词升序）取第一项
            console.log('', 0);
            """,
            Hints:
            [
                "先把这一行拆成单词数组，再统计每个单词出现几次。",
                "`Map` 可以保存「单词 → 次数」，遍历时用 `get` / `set` 累加。",
                "并列时要取字典序最小的单词：比较次数，次数相同再比较单词。",
                "遍历 `counts`，用 `count > best[1] || (count === best[1] && word < best[0])` 更新最优。",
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
            const fs = require('node:fs');
            
            const words = fs.readFileSync(0, 'utf8').trim().split(/\s+/);
            const counts = new Map();
            for (const word of words) counts.set(word, (counts.get(word) || 0) + 1);
            
            let best = null;
            for (const [word, count] of counts) {
              if (!best || count > best[1] || (count === best[1] && word < best[0])) {
                best = [word, count];
              }
            }
            console.log(best[0], best[1]);
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const words = fs.readFileSync(0, 'utf8').trim().split(/\s+/);
            const counts = new Map();
            for (const word of words) counts.set(word, (counts.get(word) || 0) + 1);
            
            let best = ['', 0];
            for (const [word, count] of counts) {
              if (count > best[1]) best = [word, count];
            }
            console.log(best[0], best[1]);
            """,
            Lang: "javascript"),
        new(
            Id: "js-two-sum",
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
            const fs = require('node:fs');
            
            const data = fs.readFileSync(0, 'utf8').trim().split(/\s+/).map(Number);
            const [n, target] = data;
            const nums = data.slice(2, 2 + n);
            
            // TODO: 用一个 Map 记录「值 -> 下标」，边遍历边找 target - 当前值
            console.log(-1, -1);
            """,
            Hints:
            [
                "两层循环能过，但 O(n²)；想想怎么把「找搭档」降到 O(1)。",
                "遍历一次，用 Map 记下已经见过的「值 -> 下标」。",
                "对当前值 value，先查 target - value 是否已在 Map 里，再把 value 存进去；这样不会用到同一个下标两次。",
                "`const need = target - value; if (seen.has(need)) { ... } seen.set(value, i);`",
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
            const fs = require('node:fs');
            
            const data = fs.readFileSync(0, 'utf8').trim().split(/\s+/).map(Number);
            const [n, target] = data;
            const nums = data.slice(2, 2 + n);
            
            const seen = new Map();
            for (let i = 0; i < nums.length; i++) {
              const need = target - nums[i];
              if (seen.has(need)) {
                console.log(seen.get(need), i);
                break;
              }
              seen.set(nums[i], i);
            }
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const data = fs.readFileSync(0, 'utf8').trim().split(/\s+/).map(Number);
            const [n, target] = data;
            const nums = data.slice(2, 2 + n);
            
            const pairs = nums.map((value, index) => [value, index]).sort((a, b) => a[0] - b[0]);
            let left = 0;
            let right = n - 1;
            while (left < right) {
              const sum = pairs[left][0] + pairs[right][0];
              if (sum === target) {
                console.log(pairs[left][1], pairs[right][1]);
                break;
              }
              if (sum < target) left++;
              else right--;
            }
            """,
            Lang: "javascript"),
        new(
            Id: "js-brackets",
            Title: "有效括号",
            Difficulty: "medium",
            Topics: ["栈", "字符串"],
            StatementMd: """
            给一个只包含 `()`、`[]`、`{}` 的字符串，判断括号是否配对且嵌套正确。
            
            ## 输入
            一行括号字符串（长度 ≤ 10,000，可能为空行）。
            
            ## 输出
            合法输出 `YES`，否则输出 `NO`。
            """,
            InputFormat: "一行括号字符串。",
            OutputFormat: "YES 或 NO。",
            StarterCode: """
            const fs = require('node:fs');
            
            const text = fs.readFileSync(0, 'utf8').trim();
            
            // TODO: 用栈：左括号入栈，右括号检查栈顶是否配对
            console.log('NO');
            """,
            Hints:
            [
                "先想清楚「配对」不只要求左右括号数量相等，还要求嵌套顺序正确。",
                "遇到左括号就入栈；遇到右括号就看栈顶是不是对应的左括号。",
                "右括号出现时栈为空、或栈顶不配对，都直接判 NO；遍历完栈必须为空。",
                "用数组当栈：`stack.push(ch)` / `stack.pop()`，右括号用映射表查对应的左括号。",
            ],
            Tests:
            [
                ("()", "YES", false),
                ("([)]", "NO", true),
                ("{[]}", "YES", false),
                ("", "YES", true),
                ("(((", "NO", false),
            ],
            ReferenceCode: """
            const fs = require('node:fs');
            
            const text = fs.readFileSync(0, 'utf8').trim();
            const pairs = { ')': '(', ']': '[', '}': '{' };
            const stack = [];
            let ok = true;
            for (const ch of text) {
              if (ch === '(' || ch === '[' || ch === '{') stack.push(ch);
              else if (ch === ')' || ch === ']' || ch === '}') {
                if (stack.pop() !== pairs[ch]) {
                  ok = false;
                  break;
                }
              }
            }
            if (stack.length > 0) ok = false;
            console.log(ok ? 'YES' : 'NO');
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const text = fs.readFileSync(0, 'utf8').trim();
            let balance = 0;
            for (const ch of text) {
              if ('([{'.includes(ch)) balance++;
              else if (')]}'.includes(ch)) balance--;
            }
            console.log(balance === 0 ? 'YES' : 'NO');
            """,
            Lang: "javascript"),
        new(
            Id: "js-group-sales",
            Title: "JSON 分组求和",
            Difficulty: "medium",
            Topics: ["JSON", "哈希"],
            StatementMd: """
            给一行 JSON 数组，每个元素形如 `{"city":"hangzhou","amount":120}`，按城市汇总销售额。
            
            ## 输入
            一行合法 JSON 数组（0 ≤ 元素数 ≤ 1000），`city` 为小写英文，`amount` 为非负整数。
            
            ## 输出
            每行 `城市 总额`，按城市字典序升序；空数组不输出任何行。
            """,
            InputFormat: "一行 JSON 数组。",
            OutputFormat: "每行「城市 总额」，按城市升序；空数组无输出。",
            StarterCode: """
            const fs = require('node:fs');
            
            const rows = JSON.parse(fs.readFileSync(0, 'utf8').trim() || '[]');
            
            // TODO: 用 Map 按城市累加，再按城市名排序输出
            console.log('', 0);
            """,
            Hints:
            [
                "先用 `JSON.parse` 把输入读成数组，空输入要当成空数组。",
                "用 `Map` 做「城市 → 总额」，遍历时累加，别让同名城市互相覆盖。",
                "输出前把 Map 转成数组，按城市名升序排序。",
                "`const sorted = [...totals].sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0));`",
            ],
            Tests:
            [
                ("[{\"city\":\"hangzhou\",\"amount\":120},{\"city\":\"suzhou\",\"amount\":80},{\"city\":\"hangzhou\",\"amount\":50}]", """
            hangzhou 170
            suzhou 80
            """, false),
                ("[{\"city\":\"beijing\",\"amount\":10}]", "beijing 10", false),
                ("[]", "", true),
                ("[{\"city\":\"a\",\"amount\":5},{\"city\":\"b\",\"amount\":7},{\"city\":\"a\",\"amount\":3},{\"city\":\"b\",\"amount\":1}]", """
            a 8
            b 8
            """, false),
                ("[{\"city\":\"z\",\"amount\":0}]", "z 0", false),
            ],
            ReferenceCode: """
            const fs = require('node:fs');
            
            const text = fs.readFileSync(0, 'utf8').trim();
            const rows = text ? JSON.parse(text) : [];
            const totals = new Map();
            for (const { city, amount } of rows) {
              totals.set(city, (totals.get(city) || 0) + amount);
            }
            const lines = [...totals]
              .sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0))
              .map(([city, total]) => `${city} ${total}`);
            console.log(lines.join('\n'));
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const text = fs.readFileSync(0, 'utf8').trim();
            const rows = text ? JSON.parse(text) : [];
            const totals = new Map();
            for (const { city, amount } of rows) {
              totals.set(city, amount);
            }
            const lines = [...totals]
              .sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0))
              .map(([city, total]) => `${city} ${total}`);
            console.log(lines.join('\n'));
            """,
            Lang: "javascript"),
        new(
            Id: "js-flatten",
            Title: "嵌套数组扁平化",
            Difficulty: "easy",
            Topics: ["数组", "递归"],
            StatementMd: """
            给一个可能多层嵌套的 JSON 数组，把它压平成一维数组。
            
            ## 输入
            一行合法 JSON 数组，元素是整数或更深的数组（嵌套深度 ≤ 20）。
            
            ## 输出
            一行扁平化后的 JSON 数组。
            """,
            InputFormat: "一行 JSON 数组。",
            OutputFormat: "一行扁平后的 JSON 数组。",
            StarterCode: """
            const fs = require('node:fs');
            
            const input = JSON.parse(fs.readFileSync(0, 'utf8').trim());
            
            // TODO: 递归处理：是数组就继续拆，不是数组就放进结果
            console.log(JSON.stringify(input));
            """,
            Hints:
            [
                "先判断当前元素是不是数组：`Array.isArray(value)`。",
                "是数组就递归处理每个元素，不是数组就直接收集。",
                "不要用 `flat()` 的默认深度，题目要求任意深度。",
                "`function flatten(list) { const out = []; for (const item of list) { if (Array.isArray(item)) out.push(...flatten(item)); else out.push(item); } return out; }`",
            ],
            Tests:
            [
                ("[1,[2,[3,4]],5]", "[1,2,3,4,5]", false),
                ("[[[1]]]", "[1]", false),
                ("[]", "[]", true),
                ("[1,2,3]", "[1,2,3]", false),
                ("[[],[1,[2,3]],[4]]", "[1,2,3,4]", false),
            ],
            ReferenceCode: """
            const fs = require('node:fs');
            
            const input = JSON.parse(fs.readFileSync(0, 'utf8').trim());
            function flatten(list) {
              const out = [];
              for (const item of list) {
                if (Array.isArray(item)) out.push(...flatten(item));
                else out.push(item);
              }
              return out;
            }
            console.log(JSON.stringify(flatten(input)));
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const input = JSON.parse(fs.readFileSync(0, 'utf8').trim());
            const flattened = [];
            for (const item of input) {
              if (Array.isArray(item)) flattened.push(...item);
              else flattened.push(item);
            }
            console.log(JSON.stringify(flattened));
            """,
            Lang: "javascript"),
        new(
            Id: "js-matrix-transpose",
            Title: "矩阵转置",
            Difficulty: "easy",
            Topics: ["数组", "矩阵"],
            StatementMd: """
            给一个 `n` 行 `m` 列的整数矩阵，输出它的转置（`m` 行 `n` 列）。
            
            ## 输入
            第一行两个整数 `n`、`m`（1 ≤ n, m ≤ 100）。
            接下来 `n` 行，每行 `m` 个整数。
            
            ## 输出
            `m` 行，每行 `n` 个整数，表示转置后的矩阵。
            """,
            InputFormat: "第一行 n m；接下来 n 行每行 m 个整数。",
            OutputFormat: "m 行，每行 n 个整数。",
            StarterCode: """
            const fs = require('node:fs');
            
            const lines = fs.readFileSync(0, 'utf8').trim().split('\n');
            const [n, m] = lines[0].split(' ').map(Number);
            const matrix = lines.slice(1, 1 + n).map((line) => line.split(' ').map(Number));
            
            // TODO: 输出 m 行，每行是原矩阵对应列的元素
            console.log(n, m);
            """,
            Hints:
            [
                "转置后第 `j` 行第 `i` 列的元素，来自原矩阵第 `i` 行第 `j` 列。",
                "先建 `m` 行、每行 `n` 个空位的结果，再逐格填值。",
                "注意输出时每行元素之间用一个空格分隔，行末不要多空格。",
                "`result[j][i] = matrix[i][j]`，最后 `result.map(row => row.join(' ')).join('\\n')`。",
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
            3 2
            1 2
            3 4
            5 6
            """, """
            1 3 5
            2 4 6
            """, false),
                ("""
            2 2
            1 2
            3 4
            """, """
            1 3
            2 4
            """, true),
                ("""
            4 1
            1
            2
            3
            4
            """, "1 2 3 4", false),
            ],
            ReferenceCode: """
            const fs = require('node:fs');
            
            const lines = fs.readFileSync(0, 'utf8').trim().split('\n');
            const [n, m] = lines[0].split(' ').map(Number);
            const matrix = lines.slice(1, 1 + n).map((line) => line.split(' ').map(Number));
            
            const result = Array.from({ length: m }, () => Array(n).fill(0));
            for (let i = 0; i < n; i++) {
              for (let j = 0; j < m; j++) {
                result[j][i] = matrix[i][j];
              }
            }
            console.log(result.map((row) => row.join(' ')).join('\n'));
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const lines = fs.readFileSync(0, 'utf8').trim().split('\n');
            const [n, m] = lines[0].split(' ').map(Number);
            const matrix = lines.slice(1, 1 + n).map((line) => line.split(' ').map(Number));
            
            console.log(matrix.map((row) => row.join(' ')).join('\n'));
            """,
            Lang: "javascript"),
        new(
            Id: "js-merge-intervals",
            Title: "合并区间",
            Difficulty: "medium",
            Topics: ["数组", "排序"],
            StatementMd: """
            给 `n` 个闭区间 `[l, r]`，合并所有重叠或相接的区间。
            
            ## 输入
            第一行一个整数 `n`（1 ≤ n ≤ 1000）。
            接下来 `n` 行，每行两个整数 `l`、`r`（0 ≤ l ≤ r ≤ 10,000）。
            
            ## 输出
            每行一个合并后的区间 `l r`，按左端点升序。
            """,
            InputFormat: "第一行 n；接下来 n 行每行 l r。",
            OutputFormat: "每行一个区间 l r，按左端点升序。",
            StarterCode: """
            const fs = require('node:fs');
            
            const lines = fs.readFileSync(0, 'utf8').trim().split('\n');
            const n = Number(lines[0]);
            const intervals = lines.slice(1, 1 + n).map((line) => line.split(' ').map(Number));
            
            // TODO: 按左端点排序，再扫描合并
            console.log(n);
            """,
            Hints:
            [
                "先按左端点从小到大排序，重叠的区间才会挨在一起。",
                "维护「当前合并区间」，下一个区间的左端点 ≤ 当前右端点时就合并。",
                "题目说「相接」也算重叠：`[1,4]` 和 `[4,5]` 合并成 `[1,5]`，所以判断用 `<=` 不是 `<`。",
                "合并时右端点取 `Math.max(current[1], next[1])`，别直接覆盖。",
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
            5 7
            """, "5 7", true),
                ("""
            3
            5 7
            1 2
            3 4
            """, """
            1 2
            3 4
            5 7
            """, false),
                ("""
            2
            1 10
            2 3
            """, "1 10", true),
            ],
            ReferenceCode: """
            const fs = require('node:fs');
            
            const lines = fs.readFileSync(0, 'utf8').trim().split('\n');
            const n = Number(lines[0]);
            const intervals = lines.slice(1, 1 + n).map((line) => line.split(' ').map(Number));
            intervals.sort((a, b) => a[0] - b[0]);
            
            const merged = [];
            for (const [left, right] of intervals) {
              const last = merged[merged.length - 1];
              if (last && left <= last[1]) last[1] = Math.max(last[1], right);
              else merged.push([left, right]);
            }
            console.log(merged.map(([left, right]) => `${left} ${right}`).join('\n'));
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const lines = fs.readFileSync(0, 'utf8').trim().split('\n');
            const n = Number(lines[0]);
            const intervals = lines.slice(1, 1 + n).map((line) => line.split(' ').map(Number));
            intervals.sort((a, b) => a[0] - b[0]);
            
            const merged = [];
            for (const [left, right] of intervals) {
              const last = merged[merged.length - 1];
              if (last && left < last[1]) last[1] = Math.max(last[1], right);
              else merged.push([left, right]);
            }
            console.log(merged.map(([left, right]) => `${left} ${right}`).join('\n'));
            """,
            Lang: "javascript"),
        new(
            Id: "js-top-k-words",
            Title: "前 K 个高频词",
            Difficulty: "medium",
            Topics: ["哈希", "排序"],
            StatementMd: """
            给 `k` 和一行小写单词，输出出现次数最多的前 `k` 个单词。
            
            ## 输入
            第一行一个整数 `k`（1 ≤ k ≤ 不同单词数）。
            第二行若干小写单词，空格分隔（1 ≤ 单词数 ≤ 1000）。
            
            ## 输出
            `k` 行，每行「单词 次数」：次数降序，次数相同按单词字典序升序。
            """,
            InputFormat: "第一行 k；第二行小写单词，空格分隔。",
            OutputFormat: "k 行「单词 次数」，次数降序、同次数按单词升序。",
            StarterCode: """
            const fs = require('node:fs');
            
            const lines = fs.readFileSync(0, 'utf8').trim().split('\n');
            const k = Number(lines[0]);
            const words = lines[1].trim().split(/\s+/);
            
            // TODO: 统计词频，按（次数降序, 单词升序）排序后取前 k 个
            console.log(k);
            """,
            Hints:
            [
                "先用 `Map` 统计每个单词出现的次数。",
                "排序规则有两级：次数多的在前；次数相同按单词字典序升序。",
                "排序回调可以写成 `(a, b) => b[1] - a[1] || (a[0] < b[0] ? -1 : 1)`。",
                "`[...counts].sort(...).slice(0, k).map(...)` 输出前 k 个。",
            ],
            Tests:
            [
                ("""
            2
            a b a c b a
            """, """
            a 3
            b 2
            """, false),
                ("""
            1
            x y z
            """, "x 1", true),
                ("""
            3
            m n m n p
            """, """
            m 2
            n 2
            p 1
            """, false),
                ("""
            2
            z z y y x
            """, """
            y 2
            z 2
            """, true),
                ("""
            1
            q
            """, "q 1", true),
            ],
            ReferenceCode: """
            const fs = require('node:fs');
            
            const lines = fs.readFileSync(0, 'utf8').trim().split('\n');
            const k = Number(lines[0]);
            const words = lines[1].trim().split(/\s+/);
            
            const counts = new Map();
            for (const word of words) counts.set(word, (counts.get(word) || 0) + 1);
            
            const sorted = [...counts].sort((a, b) => {
              if (b[1] !== a[1]) return b[1] - a[1];
              return a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0;
            });
            console.log(sorted.slice(0, k).map(([word, count]) => `${word} ${count}`).join('\n'));
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const lines = fs.readFileSync(0, 'utf8').trim().split('\n');
            const k = Number(lines[0]);
            const words = lines[1].trim().split(/\s+/);
            
            const counts = new Map();
            for (const word of words) counts.set(word, (counts.get(word) || 0) + 1);
            
            const sorted = [...counts].sort((a, b) => b[1] - a[1]);
            console.log(sorted.slice(0, k).map(([word, count]) => `${word} ${count}`).join('\n'));
            """,
            Lang: "javascript"),
        new(
            Id: "js-palindrome",
            Title: "回文判断",
            Difficulty: "easy",
            Topics: ["字符串", "双指针"],
            StatementMd: """
            判断一行文本是否为回文：忽略大小写和非字母数字字符。
            
            ## 输入
            一行文本（长度 ≤ 10,000，可能为空行）。
            
            ## 输出
            是回文输出 `YES`，否则输出 `NO`。
            """,
            InputFormat: "一行文本。",
            OutputFormat: "YES 或 NO。",
            StarterCode: """
            const fs = require('node:fs');
            
            const text = fs.readFileSync(0, 'utf8').trim();
            
            // TODO: 只保留字母和数字、转小写，再判断是否回文
            console.log('NO');
            """,
            Hints:
            [
                "先把无关字符去掉：只保留 `a-z`、`A-Z`、`0-9`，并统一转小写。",
                "清洗后，用双指针从两端向中间比较；也可以用 `s === [...s].reverse().join('')`。",
                "空字符串也算回文。",
                "`const clean = text.toLowerCase().replace(/[^a-z0-9]/g, '');`",
            ],
            Tests:
            [
                ("A man, a plan, a canal: Panama", "YES", false),
                ("race a car", "NO", false),
                ("", "YES", true),
                ("0P", "NO", false),
                ("aba", "YES", true),
            ],
            ReferenceCode: """
            const fs = require('node:fs');
            
            const text = fs.readFileSync(0, 'utf8').trim();
            const clean = text.toLowerCase().replace(/[^a-z0-9]/g, '');
            let left = 0;
            let right = clean.length - 1;
            while (left < right) {
              if (clean[left] !== clean[right]) {
                console.log('NO');
                process.exit(0);
              }
              left++;
              right--;
            }
            console.log('YES');
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const text = fs.readFileSync(0, 'utf8').trim();
            const reversed = [...text].reverse().join('');
            console.log(text === reversed ? 'YES' : 'NO');
            """,
            Lang: "javascript"),
        new(
            Id: "js-binary-search",
            Title: "二分查找",
            Difficulty: "easy",
            Topics: ["二分", "数组"],
            StatementMd: """
            给一个升序整数数组和目标值，返回目标值的下标；不存在返回 `-1`。
            
            ## 输入
            第一行两个整数 `n` 和 `target`（1 ≤ n ≤ 100,000）。
            第二行 `n` 个升序整数，空格分隔。
            
            ## 输出
            一行一个整数：目标值的下标（从 0 开始），不存在输出 `-1`。
            """,
            InputFormat: "第一行 n target；第二行 n 个升序整数。",
            OutputFormat: "下标或 -1。",
            StarterCode: """
            const fs = require('node:fs');
            
            const data = fs.readFileSync(0, 'utf8').trim().split(/\s+/).map(Number);
            const [n, target] = data;
            const nums = data.slice(2, 2 + n);
            
            // TODO: 二分查找，注意区间写成左闭右闭还是左闭右开
            console.log(-1);
            """,
            Hints:
            [
                "先确定区间定义：这里建议用左闭右闭 `[left, right]`，循环条件 `left <= right`。",
                "取中点后比较：相等就返回下标，小了去右半边，大了去左半边。",
                "最容易被忽略的是「目标在最后一个位置」，循环条件写错会漏掉它。",
                "`const mid = (left + right) >> 1;` 比 `Math.floor` 更短，但要保证区间不越界。",
            ],
            Tests:
            [
                ("""
            5 4
            1 3 4 7 9
            """, "2", false),
                ("""
            5 10
            1 3 4 7 9
            """, "-1", false),
                ("""
            1 5
            5
            """, "0", true),
                ("""
            6 -1
            -3 -1 0 2 5 8
            """, "1", true),
                ("""
            4 8
            1 2 3 8
            """, "3", false),
            ],
            ReferenceCode: """
            const fs = require('node:fs');
            
            const data = fs.readFileSync(0, 'utf8').trim().split(/\s+/).map(Number);
            const [n, target] = data;
            const nums = data.slice(2, 2 + n);
            
            let left = 0;
            let right = n - 1;
            let answer = -1;
            while (left <= right) {
              const mid = (left + right) >> 1;
              if (nums[mid] === target) {
                answer = mid;
                break;
              }
              if (nums[mid] < target) left = mid + 1;
              else right = mid - 1;
            }
            console.log(answer);
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const data = fs.readFileSync(0, 'utf8').trim().split(/\s+/).map(Number);
            const [n, target] = data;
            const nums = data.slice(2, 2 + n);
            
            let left = 0;
            let right = n - 1;
            let answer = -1;
            while (left < right) {
              const mid = (left + right) >> 1;
              if (nums[mid] === target) {
                answer = mid;
                break;
              }
              if (nums[mid] < target) left = mid + 1;
              else right = mid - 1;
            }
            console.log(answer);
            """,
            Lang: "javascript"),
        new(
            Id: "js-json-deep-sum",
            Title: "JSON 深层求和",
            Difficulty: "medium",
            Topics: ["JSON", "递归"],
            StatementMd: """
            给一行 JSON（对象或数组，字段值可能是数字、字符串、数组或嵌套对象），求所有数字叶子节点的和。
            
            ## 输入
            一行合法 JSON（嵌套深度 ≤ 20）。
            
            ## 输出
            一行一个数：所有数字值的和（没有数字输出 `0`）。
            """,
            InputFormat: "一行 JSON（对象或数组）。",
            OutputFormat: "一行一个数，表示所有数字叶子之和。",
            StarterCode: """
            const fs = require('node:fs');
            
            const value = JSON.parse(fs.readFileSync(0, 'utf8').trim());
            
            // TODO: 递归遍历对象/数组，只累加 typeof === 'number' 的值
            console.log(0);
            """,
            Hints:
            [
                "先判断当前值的类型：数组、对象，还是数字。",
                "数组用 `for...of`，对象用 `Object.values`，两者都继续递归。",
                "字符串、布尔值、null 都不算数字，不要累加。",
                "`if (typeof value === 'number') return value; if (Array.isArray(value)) return value.reduce((sum, item) => sum + deepSum(item), 0);`",
            ],
            Tests:
            [
                ("{\"a\":1,\"b\":{\"c\":2},\"d\":[3,4]}", "10", false),
                ("[1,2,[3,[4]]]", "10", false),
                ("{}", "0", true),
                ("{\"x\":5}", "5", false),
                ("{\"a\":-2,\"b\":[10,0.5]}", "8.5", false),
            ],
            ReferenceCode: """
            const fs = require('node:fs');
            
            const value = JSON.parse(fs.readFileSync(0, 'utf8').trim());
            function deepSum(node) {
              if (typeof node === 'number') return node;
              if (Array.isArray(node)) return node.reduce((sum, item) => sum + deepSum(item), 0);
              if (node && typeof node === 'object') {
                return Object.values(node).reduce((sum, item) => sum + deepSum(item), 0);
              }
              return 0;
            }
            console.log(deepSum(value));
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const value = JSON.parse(fs.readFileSync(0, 'utf8').trim());
            let total = 0;
            for (const item of Object.values(value)) {
              if (typeof item === 'number') total += item;
            }
            console.log(total);
            """,
            Lang: "javascript"),
        new(
            Id: "js-rle",
            Title: "行程长度编码",
            Difficulty: "easy",
            Topics: ["字符串", "循环"],
            StatementMd: """
            把连续重复的字符压缩成「字符 + 次数」的形式。
            
            ## 输入
            一行小写字母组成的字符串（长度 ≤ 10,000，可能为空行）。
            
            ## 输出
            编码后的字符串，例如 `aaabbc` 输出 `a3b2c1`；空串输出空行。
            """,
            InputFormat: "一行小写字母。",
            OutputFormat: "行程长度编码结果。",
            StarterCode: """
            const fs = require('node:fs');
            
            const text = fs.readFileSync(0, 'utf8').trim();
            
            // TODO: 扫描字符串，统计连续相同字符的个数
            console.log('');
            """,
            Hints:
            [
                "从左到右扫描，记住当前字符和它已经连续出现的次数。",
                "遇到不同字符时，把「字符 + 次数」写进结果，再把计数重置为 1。",
                "循环结束后，最后一段还没写入，别忘了补上。",
                "次数即使是 1 也要写出来：`abc` 编码是 `a1b1c1`，不是 `abc`。",
            ],
            Tests:
            [
                ("aaabbc", "a3b2c1", false),
                ("abc", "a1b1c1", false),
                ("a", "a1", true),
                ("aabbaa", "a2b2a2", false),
                ("", "", true),
            ],
            ReferenceCode: """
            const fs = require('node:fs');
            
            const text = fs.readFileSync(0, 'utf8').trim();
            let result = '';
            let index = 0;
            while (index < text.length) {
              const ch = text[index];
              let count = 0;
              while (index < text.length && text[index] === ch) {
                index++;
                count++;
              }
              result += ch + count;
            }
            console.log(result);
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const text = fs.readFileSync(0, 'utf8').trim();
            let result = '';
            let index = 0;
            while (index < text.length) {
              const ch = text[index];
              let count = 0;
              while (index < text.length && text[index] === ch) {
                index++;
                count++;
              }
              if (count > 1) result += ch + count;
              else result += ch;
            }
            console.log(result);
            """,
            Lang: "javascript"),
        new(
            Id: "js-caesar",
            Title: "凯撒密码",
            Difficulty: "easy",
            Topics: ["字符串", "循环"],
            StatementMd: """
            把一行小写字母按字母表循环右移 `k` 位，空格保持不变。
            
            ## 输入
            第一行一个整数 `k`（0 ≤ k ≤ 25）。
            第二行一行小写字母和空格（长度 ≤ 10,000）。
            
            ## 输出
            位移后的文本。
            """,
            InputFormat: "第一行 k；第二行小写字母与空格。",
            OutputFormat: "位移后的文本。",
            StarterCode: """
            const fs = require('node:fs');
            
            const lines = fs.readFileSync(0, 'utf8').split('\n');
            const k = Number(lines[0]);
            const text = (lines[1] || '').trim();
            
            // TODO: 只移动 a-z，超过 z 要回到 a；空格原样保留
            console.log(text);
            """,
            Hints:
            [
                "用 `charCodeAt` 拿到字符编码，`String.fromCharCode` 转回字符。",
                "小写字母范围是 97（a）到 122（z）；先减去 97，位移后对 26 取模，再加回 97。",
                "不要直接 `+ k`，`z` 加 1 会变成 `{`，必须取模。",
                "`(code - 97 + k) % 26 + 97`，空格保持不动。",
            ],
            Tests:
            [
                ("""
            3
            abc
            """, "def", false),
                ("""
            1
            xyz
            """, "yza", false),
                ("""
            0
            hello world
            """, "hello world", true),
                ("""
            25
            az
            """, "zy", false),
                ("""
            13
            attack at dawn
            """, "nggnpx ng qnja", false),
            ],
            ReferenceCode: """
            const fs = require('node:fs');
            
            const lines = fs.readFileSync(0, 'utf8').split('\n');
            const k = Number(lines[0]);
            const text = (lines[1] || '').trim();
            
            let result = '';
            for (const ch of text) {
              const code = ch.charCodeAt(0);
              if (code >= 97 && code <= 122) {
                result += String.fromCharCode(((code - 97 + k) % 26) + 97);
              } else {
                result += ch;
              }
            }
            console.log(result);
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const lines = fs.readFileSync(0, 'utf8').split('\n');
            const k = Number(lines[0]);
            const text = (lines[1] || '').trim();
            
            let result = '';
            for (const ch of text) {
              const code = ch.charCodeAt(0);
              if (code >= 97 && code <= 122) {
                result += String.fromCharCode(code + k);
              } else {
                result += ch;
              }
            }
            console.log(result);
            """,
            Lang: "javascript"),
        new(
            Id: "js-reverse-words",
            Title: "反转单词顺序",
            Difficulty: "easy",
            Topics: ["字符串"],
            StatementMd: """
            给一行由单个空格分隔的单词，反转单词顺序后输出。
            
            ## 输入
            一行若干小写单词，单词之间一个空格（1 ≤ 单词数 ≤ 1000）。
            
            ## 输出
            一行单词顺序反转后的文本。
            """,
            InputFormat: "一行小写单词，单个空格分隔。",
            OutputFormat: "反转单词顺序后的一行文本。",
            StarterCode: """
            const fs = require('node:fs');
            
            const text = fs.readFileSync(0, 'utf8').trim();
            
            // TODO: 按空格切分，反转数组，再拼回去
            console.log(text);
            """,
            Hints:
            [
                "先按空格把句子拆成单词数组。",
                "数组的 `reverse()` 会原地反转，再 `join(' ')` 拼回一行。",
                "注意不是反转字符，`inn tea` 应输出 `tea inn`。",
                "`text.split(/\\s+/).reverse().join(' ')`。",
            ],
            Tests:
            [
                ("inn tea welcome", "welcome tea inn", false),
                ("a", "a", true),
                ("one two", "two one", false),
                ("red guest", "guest red", true),
                ("a b c d e", "e d c b a", false),
            ],
            ReferenceCode: """
            const fs = require('node:fs');
            
            const text = fs.readFileSync(0, 'utf8').trim();
            console.log(text.split(/\s+/).reverse().join(' '));
            """,
            WrongCode: """
            const fs = require('node:fs');
            
            const text = fs.readFileSync(0, 'utf8').trim();
            console.log([...text].reverse().join(''));
            """,
            Lang: "javascript"),
    ];
}
