namespace HongJiInn.Desktop.Data;

/// <summary>
/// W9 原创算法题（5 道）：哈希计数 / 队列模拟 / 栈求值 / 排序合并 / 链表快慢指针。
/// 与学习路径算法章 15 关的「复杂度、数组、链表、队列、哈希」对应。
/// </summary>
public static partial class SeedProblems
{
    internal static readonly Sample[] NewAlgoProblems =
    [
        new(
            Id: "hash-most-char",
            Title: "出现次数最多的字符",
            Difficulty: "medium",
            Topics: ["哈希", "字符串", "复杂度"],
            StatementMd: """
                给一行只含小写字母的字符串，找出出现次数最多的字符。次数并列时输出字典序最小的那个。这道题练「用长度 26 的数组当哈希表」，一次扫描 O(n)。

                ## 输入
                一行字符串，长度 1 到 1000，只含小写字母。

                ## 输出
                一行：出现次数最多的字符和一个空格，再输出它的次数。

                ## 提示
                - 用 `cnt[26]` 统计每个字母出现次数
                - 并列时选字典序最小的，从 `'a'` 往 `'z'` 扫即可
                """,
            InputFormat: "一行只含小写字母的字符串。",
            OutputFormat: "一行：字符 空格 次数。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    char s[1005];
                    if (scanf("%1004s", s) != 1) return 1;

                    int cnt[26] = {0};
                    /* TODO: 统计每个字母出现次数 */

                    /* TODO: 找出次数最多、并列时字典序最小的字母并输出 */
                    printf("a 0\n");
                    return 0;
                }
                """,
            Hints:
            [
                "`cnt[s[i] - 'a']++` 把字母映射到 0–25 的下标。",
                "找出最大值时从 `'a'` 到 `'z'` 扫，只有严格大于当前最大值才更新。",
                "这样并列时自然保留字典序更小的字符。",
                "输出格式是「字符 空格 次数」，例如 `b 3`。",
            ],
            Tests:
            [
                ("aabbbcc", "b 3", false),
                ("z", "z 1", true),
                ("abcabc", "a 2", false),
                ("aaaa", "a 4", false),
                ("thequickbrownfox", "o 2", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    char s[1005];
                    if (scanf("%1004s", s) != 1) return 1;

                    int cnt[26] = {0};
                    for (int i = 0; s[i] != '\0'; i++) {
                        cnt[s[i] - 'a']++;
                    }

                    int best = 0;
                    for (int i = 1; i < 26; i++) {
                        if (cnt[i] > cnt[best]) best = i;
                    }
                    printf("%c %d\n", 'a' + best, cnt[best]);
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    char s[1005];
                    if (scanf("%1004s", s) != 1) return 1;

                    int cnt[26] = {0};
                    for (int i = 0; s[i] != '\0'; i++) {
                        cnt[s[i] - 'a']++;
                    }

                    /* 错解：从 z 往 a 扫，并列时保留了字典序更大的字符 */
                    int best = 25;
                    for (int i = 24; i >= 0; i--) {
                        if (cnt[i] > cnt[best]) best = i;
                    }
                    printf("%c %d\n", 'a' + best, cnt[best]);
                    return 0;
                }
                """),

        new(
            Id: "josephus",
            Title: "约瑟夫环",
            Difficulty: "medium",
            Topics: ["队列", "模拟"],
            StatementMd: """
                `n` 个人围成一圈，从 1 号开始报数，报到 `k` 的人出圈，下一个人重新从 1 报数。问最后剩下几号。这道题练用队列（或数组）模拟出圈过程。

                ## 输入
                一行两个整数 `n k`（1 ≤ n ≤ 1000，1 ≤ k ≤ 1000）。

                ## 输出
                一行一个整数：最后剩下的人的编号。

                ## 提示
                - 可以用数组保存还活着的人，每轮删掉一个
                - 出圈位置是 `(当前位置 + k - 1) % 剩余人数`
                """,
            InputFormat: "一行两个整数 n k。",
            OutputFormat: "一行一个整数：最后剩下的人的编号。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    int n, k;
                    if (scanf("%d %d", &n, &k) != 2) return 1;

                    int a[1000];
                    for (int i = 0; i < n; i++) a[i] = i + 1;

                    /* TODO: 每轮数到 k 的人出圈，最后输出剩下的人 */
                    printf("%d\n", a[0]);
                    return 0;
                }
                """,
            Hints:
            [
                "把还活着的人放在数组前面，维护 `len`（剩余人数）和 `idx`（从谁开始数）。",
                "报到 `k` 的人在 `idx = (idx + k - 1) % len`。",
                "把他删掉：后面的元素整体前移，`len--`；如果删的是最后一个，`idx` 回到 0。",
                "只剩一个人时输出 `a[0]`。",
            ],
            Tests:
            [
                ("5 2", "3", false),
                ("1 5", "1", true),
                ("5 1", "5", true),
                ("10 3", "4", false),
                ("7 4", "2", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    int n, k;
                    if (scanf("%d %d", &n, &k) != 2) return 1;

                    int a[1000];
                    for (int i = 0; i < n; i++) a[i] = i + 1;

                    int len = n;
                    int idx = 0;
                    while (len > 1) {
                        idx = (idx + k - 1) % len;
                        for (int i = idx; i < len - 1; i++) a[i] = a[i + 1];
                        len--;
                        if (idx == len) idx = 0;
                    }
                    printf("%d\n", a[0]);
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    int n, k;
                    if (scanf("%d %d", &n, &k) != 2) return 1;

                    int a[1000];
                    for (int i = 0; i < n; i++) a[i] = i + 1;

                    int len = n;
                    int idx = 0;
                    while (len > 1) {
                        /* 错解：原地报数时把起点又数了一遍，步进应该减 1 */
                        idx = (idx + k) % len;
                        for (int i = idx; i < len - 1; i++) a[i] = a[i + 1];
                        len--;
                        if (idx == len) idx = 0;
                    }
                    printf("%d\n", a[0]);
                    return 0;
                }
                """),

        new(
            Id: "stack-eval",
            Title: "后缀表达式求值",
            Difficulty: "medium",
            Topics: ["栈", "字符串"],
            StatementMd: """
                给一行后缀表达式（逆波兰式），操作数是 0 到 9 的一位数字，运算符是 `+`、`-`、`*`，每两个记号之间用一个空格分隔。求它的值。这道题是栈最经典的应用。

                ## 输入
                一行后缀表达式，长度不超过 1000 个字符，格式合法。

                ## 输出
                一行一个整数，表示表达式的值。

                ## 提示
                - 遇到数字就压栈
                - 遇到运算符就弹出两个数，先弹出的是右操作数
                """,
            InputFormat: "一行后缀表达式（数字与运算符用空格分隔）。",
            OutputFormat: "一行一个整数，表达式的值。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    char tok[16];
                    int st[1005];
                    int top = 0;

                    while (scanf("%15s", tok) == 1) {
                        /* TODO: 数字压栈；运算符弹两个、算完再压栈 */
                    }

                    printf("%d\n", st[0]);
                    return 0;
                }
                """,
            Hints:
            [
                "用 `tok[0] >= '0' && tok[0] <= '9'` 判断是不是一位数字。",
                "遇运算符先 `b = st[--top]` 再 `a = st[--top]`，计算 `a op b`。",
                "注意减法是 `a - b`，不是 `b - a`。",
                "扫描结束后栈里只剩一个数，就是结果。",
            ],
            Tests:
            [
                ("3 4 +", "7", false),
                ("5", "5", true),
                ("3 4 + 5 *", "35", false),
                ("9 3 - 2 *", "12", false),
                ("2 3 4 * +", "14", true),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    char tok[16];
                    int st[1005];
                    int top = 0;

                    while (scanf("%15s", tok) == 1) {
                        if (tok[0] >= '0' && tok[0] <= '9') {
                            st[top++] = tok[0] - '0';
                            continue;
                        }
                        int b = st[--top];
                        int a = st[--top];
                        int r = 0;
                        if (tok[0] == '+') r = a + b;
                        else if (tok[0] == '-') r = a - b;
                        else r = a * b;
                        st[top++] = r;
                    }
                    printf("%d\n", st[top - 1]);
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    char tok[16];
                    int st[1005];
                    int top = 0;

                    while (scanf("%15s", tok) == 1) {
                        if (tok[0] >= '0' && tok[0] <= '9') {
                            st[top++] = tok[0] - '0';
                            continue;
                        }
                        int b = st[--top];
                        int a = st[--top];
                        int r = 0;
                        if (tok[0] == '+') r = a + b;
                        /* 错解：减法的两个操作数顺序反了 */
                        else if (tok[0] == '-') r = b - a;
                        else r = a * b;
                        st[top++] = r;
                    }
                    printf("%d\n", st[top - 1]);
                    return 0;
                }
                """),

        new(
            Id: "merge-intervals",
            Title: "合并区间",
            Difficulty: "hard",
            Topics: ["排序", "数组"],
            StatementMd: """
                给 `n` 个闭区间 `[l, r]`，合并所有重叠的区间，并按左端点从小到大输出结果。区间端点相等也算重叠。这道题练「先排序、再一遍扫描」。

                ## 输入
                第一行一个整数 `n`（1 ≤ n ≤ 1000）；
                接下来 `n` 行，每行两个整数 `l r`（0 ≤ l ≤ r ≤ 1,000,000,000）。

                ## 输出
                第一行一个整数 `m`，表示合并后的区间数；
                接下来 `m` 行，每行 `l r`，按左端点升序。

                ## 提示
                - 先按左端点排序，左端点相同按右端点排序
                - 合并条件：当前区间左端点 ≤ 上一个区间的右端点
                """,
            InputFormat: "第一行 n；接下来 n 行每行 l r。",
            OutputFormat: "第一行 m；接下来 m 行，每行合并后的区间。",
            StarterCode: """
                #include <stdio.h>
                #include <stdlib.h>

                typedef struct { long long l, r; } Interval;

                int cmp(const void *pa, const void *pb) {
                    const Interval *a = (const Interval *)pa;
                    const Interval *b = (const Interval *)pb;
                    if (a->l != b->l) return a->l < b->l ? -1 : 1;
                    if (a->r != b->r) return a->r < b->r ? -1 : 1;
                    return 0;
                }

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    Interval a[1000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld %lld", &a[i].l, &a[i].r) != 2) return 1;
                    }

                    qsort(a, (size_t)n, sizeof(Interval), cmp);

                    /* TODO: 扫描合并重叠区间，先输出个数再输出区间 */
                    printf("0\n");
                    return 0;
                }
                """,
            Hints:
            [
                "排序后，把第一个区间当作当前区间 `cur`。",
                "从第二个区间开始：如果它的左端点 `<= cur.r`，就把 `cur.r` 更新成两者较大值。",
                "否则当前区间可以定稿，输出它，再把新区间当作 `cur`。",
                "先统计合并后的个数，再按同样顺序输出；`long long` 存端点。",
            ],
            Tests:
            [
                ("3\n1 3\n2 6\n8 10", "2\n1 6\n8 10", false),
                ("2\n5 7\n1 2", "2\n1 2\n5 7", true),
                ("1\n0 0", "1\n0 0", true),
                ("3\n1 2\n2 3\n3 4", "1\n1 4", false),
                ("4\n0 1000000000\n1 2\n3 4\n1000000000 1000000000", "1\n0 1000000000", true),
            ],
            ReferenceCode: """
                #include <stdio.h>
                #include <stdlib.h>

                typedef struct { long long l, r; } Interval;

                int cmp(const void *pa, const void *pb) {
                    const Interval *a = (const Interval *)pa;
                    const Interval *b = (const Interval *)pb;
                    if (a->l != b->l) return a->l < b->l ? -1 : 1;
                    if (a->r != b->r) return a->r < b->r ? -1 : 1;
                    return 0;
                }

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    Interval a[1000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld %lld", &a[i].l, &a[i].r) != 2) return 1;
                    }

                    qsort(a, (size_t)n, sizeof(Interval), cmp);

                    Interval merged[1000];
                    int m = 0;
                    Interval cur = a[0];
                    for (int i = 1; i < n; i++) {
                        if (a[i].l <= cur.r) {
                            if (a[i].r > cur.r) cur.r = a[i].r;
                        } else {
                            merged[m++] = cur;
                            cur = a[i];
                        }
                    }
                    merged[m++] = cur;

                    printf("%d\n", m);
                    for (int i = 0; i < m; i++) {
                        printf("%lld %lld\n", merged[i].l, merged[i].r);
                    }
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>
                #include <stdlib.h>

                typedef struct { long long l, r; } Interval;

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    Interval a[1000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld %lld", &a[i].l, &a[i].r) != 2) return 1;
                    }

                    /* 错解：没有排序，直接按输入顺序扫描合并 */
                    Interval merged[1000];
                    int m = 0;
                    Interval cur = a[0];
                    for (int i = 1; i < n; i++) {
                        if (a[i].l <= cur.r) {
                            if (a[i].r > cur.r) cur.r = a[i].r;
                        } else {
                            merged[m++] = cur;
                            cur = a[i];
                        }
                    }
                    merged[m++] = cur;

                    printf("%d\n", m);
                    for (int i = 0; i < m; i++) {
                        printf("%lld %lld\n", merged[i].l, merged[i].r);
                    }
                    return 0;
                }
                """),

        new(
            Id: "list-middle",
            Title: "链表的中间节点",
            Difficulty: "easy",
            Topics: ["链表", "双指针"],
            StatementMd: """
                按顺序给出一串节点值，找出链表的中间节点。节点个数是偶数时，取中间偏后的那个。这道题练「快慢指针」：快指针一次走两步，慢指针一次走一步。

                ## 输入
                第一行一个整数 `n`（1 ≤ n ≤ 1000）；
                第二行 `n` 个整数，表示从头到尾的节点值（-1,000,000,000 ≤ 值 ≤ 1,000,000,000）。

                ## 输出
                一行一个整数：中间节点的值。

                ## 提示
                - 先按输入顺序建一个单链表
                - `slow` 走一步、`fast` 走两步，`fast` 到尾时 `slow` 正好在中间
                """,
            InputFormat: "第一行 n；第二行 n 个节点值。",
            OutputFormat: "一行一个整数：中间节点的值。",
            StarterCode: """
                #include <stdio.h>
                #include <stdlib.h>

                typedef struct Node {
                    long long val;
                    struct Node *next;
                } Node;

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    Node *head = NULL, *tail = NULL;
                    for (int i = 0; i < n; i++) {
                        long long v;
                        if (scanf("%lld", &v) != 1) return 1;
                        Node *node = (Node *)malloc(sizeof(Node));
                        if (node == NULL) return 1;
                        node->val = v;
                        node->next = NULL;
                        if (head == NULL) head = tail = node;
                        else { tail->next = node; tail = node; }
                    }

                    /* TODO: 快慢指针找中间节点，输出它的值 */
                    printf("%lld\n", head->val);

                    /* 释放链表 */
                    while (head != NULL) {
                        Node *next = head->next;
                        free(head);
                        head = next;
                    }
                    return 0;
                }
                """,
            Hints:
            [
                "`slow = head; fast = head;` 两个指针同时出发。",
                "循环条件 `fast != NULL && fast->next != NULL`。",
                "循环体里 `slow = slow->next; fast = fast->next->next;`。",
                "循环结束时 `slow` 指的就是中间节点；偶数个时它停在后一个中间。",
            ],
            Tests:
            [
                ("5\n1 2 3 4 5", "3", false),
                ("1\n42", "42", true),
                ("2\n7 9", "9", true),
                ("4\n-1 -2 -3 -4", "-3", false),
                ("6\n10 20 30 40 50 60", "40", false),
            ],
            ReferenceCode: """
                #include <stdio.h>
                #include <stdlib.h>

                typedef struct Node {
                    long long val;
                    struct Node *next;
                } Node;

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    Node *head = NULL, *tail = NULL;
                    for (int i = 0; i < n; i++) {
                        long long v;
                        if (scanf("%lld", &v) != 1) return 1;
                        Node *node = (Node *)malloc(sizeof(Node));
                        if (node == NULL) return 1;
                        node->val = v;
                        node->next = NULL;
                        if (head == NULL) head = tail = node;
                        else { tail->next = node; tail = node; }
                    }

                    Node *slow = head, *fast = head;
                    while (fast != NULL && fast->next != NULL) {
                        slow = slow->next;
                        fast = fast->next->next;
                    }
                    printf("%lld\n", slow->val);

                    while (head != NULL) {
                        Node *next = head->next;
                        free(head);
                        head = next;
                    }
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>
                #include <stdlib.h>

                typedef struct Node {
                    long long val;
                    struct Node *next;
                } Node;

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    Node *head = NULL, *tail = NULL;
                    for (int i = 0; i < n; i++) {
                        long long v;
                        if (scanf("%lld", &v) != 1) return 1;
                        Node *node = (Node *)malloc(sizeof(Node));
                        if (node == NULL) return 1;
                        node->val = v;
                        node->next = NULL;
                        if (head == NULL) head = tail = node;
                        else { tail->next = node; tail = node; }
                    }

                    /* 错解：循环条件少走一步，偶数个节点时停在前一个中间 */
                    Node *slow = head, *fast = head;
                    while (fast->next != NULL && fast->next->next != NULL) {
                        slow = slow->next;
                        fast = fast->next->next;
                    }
                    printf("%lld\n", slow->val);

                    while (head != NULL) {
                        Node *next = head->next;
                        free(head);
                        head = next;
                    }
                    return 0;
                }
                """),
    ];
}
