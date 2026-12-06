namespace HongJiInn.Desktop.Data;

/// <summary>
/// W9 改编题（12 道）：取 v0.6 6.3 的 24 题改编清单前 12 题，按 PB-3 标注原题。
/// 只沿用考点与解法思路；题面表述、输入输出、用例、提示、参考解全部自写（PB-2）。
/// </summary>
public static partial class SeedProblems
{
    internal static readonly Sample[] AdaptedProblems =
    [
        new(
            Id: "two-sum",
            Title: "两数之和",
            Difficulty: "easy",
            Topics: ["数组", "哈希"],
            StatementMd: """
                给 `n` 个整数和目标值 `t`，找出两个不同的下标 `i < j`，使 `a[i] + a[j] = t`。题目保证恰好有一组解。学完这道题你应该能用「值 → 下标」的哈希表把两重循环压成一次扫描。

                ## 输入
                第一行两个整数 `n t`（2 ≤ n ≤ 2000，-1,000,000,000 ≤ t ≤ 1,000,000,000）；
                第二行 `n` 个整数。

                ## 输出
                一行两个整数 `i j`（0 起，`i < j`），表示那组解。

                ## 提示
                - 对每个 `a[j]`，需要知道前面有没有 `t - a[j]`
                - 用一个「值 → 下标」的表保存已经扫过的数
                """,
            InputFormat: "第一行 n t；第二行 n 个整数。",
            OutputFormat: "一行两个整数 i j（i < j）。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    long long t;
                    if (scanf("%d %lld", &n, &t) != 2) return 1;

                    long long a[2000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i]) != 1) return 1;
                    }

                    /* TODO: 找 i < j 且 a[i] + a[j] == t，输出 i j */
                    printf("0 0\n");
                    return 0;
                }
                """,
            Hints:
            [
                "最直接的两重循环是 O(n^2)；n=2000 时勉强能过，但题目想让你练哈希。",
                "边扫描边把「值 → 下标」记下来，遇到 `a[j]` 先查 `t - a[j]` 是否已经出现。",
                "查到的下标一定小于 `j`，天然满足 i < j。",
                "注意同一个下标不能用两次：先查表，再把当前数放进表里。",
            ],
            Tests:
            [
                ("4 9\n2 7 11 15", "0 1", false),
                ("4 8\n4 1 7 2", "1 2", true),
                ("3 6\n3 2 4", "1 2", false),
                ("2 -8\n-3 -5", "0 1", true),
                ("6 10\n4 4 6 5 5 3", "0 2", false),
            ],
            ReferenceCode: """
                #include <stdio.h>
                #include <stdlib.h>

                typedef struct { long long v; int i; } Pair;

                int cmp(const void *pa, const void *pb) {
                    const Pair *a = (const Pair *)pa;
                    const Pair *b = (const Pair *)pb;
                    if (a->v != b->v) return a->v < b->v ? -1 : 1;
                    if (a->i != b->i) return a->i < b->i ? -1 : 1;
                    return 0;
                }

                int main(void) {
                    int n;
                    long long t;
                    if (scanf("%d %lld", &n, &t) != 2) return 1;

                    Pair a[2000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i].v) != 1) return 1;
                        a[i].i = i;
                    }
                    qsort(a, (size_t)n, sizeof(Pair), cmp);

                    int l = 0, r = n - 1;
                    while (l < r) {
                        long long sum = a[l].v + a[r].v;
                        if (sum == t) {
                            int i = a[l].i < a[r].i ? a[l].i : a[r].i;
                            int j = a[l].i < a[r].i ? a[r].i : a[l].i;
                            printf("%d %d\n", i, j);
                            return 0;
                        }
                        if (sum < t) l++;
                        else r--;
                    }
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    long long t;
                    if (scanf("%d %lld", &n, &t) != 2) return 1;

                    long long a[2000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i]) != 1) return 1;
                    }

                    /* 错解：j 从 i 开始，同一个下标的元素可以被用两次 */
                    for (int i = 0; i < n; i++) {
                        for (int j = i; j < n; j++) {
                            if (a[i] + a[j] == t) {
                                printf("%d %d\n", i, j);
                                return 0;
                            }
                        }
                    }
                    return 0;
                }
                """,
            SourceType: "adapted",
            OriginUrl: "https://leetcode.cn/problems/two-sum/",
            OriginNote: "改编自 LeetCode #1 两数之和：只沿用考点与思路，题面、输入输出与用例均为自写。"),

        new(
            Id: "container-water",
            Title: "盛最多水的容器",
            Difficulty: "medium",
            Topics: ["双指针", "数组"],
            StatementMd: """
                给一排竖线的高度 `h[i]`，选两条线 `i < j`，用它们和 x 轴围成一个容器，容量是 `min(h[i], h[j]) * (j - i)`。求最大容量。这道题练双指针：每次移动较矮的那条线。

                ## 输入
                第一行一个整数 `n`（2 ≤ n ≤ 100,000）；
                第二行 `n` 个整数 `h[i]`（0 ≤ h[i] ≤ 1,000,000,000）。

                ## 输出
                一行一个整数，表示最大容量（可能超过 32 位整数范围）。

                ## 提示
                - 容量只由较短的一条线和两条线的距离决定
                - 双指针从两端开始，每次移动较矮的一边
                """,
            InputFormat: "第一行 n；第二行 n 个高度。",
            OutputFormat: "一行一个整数，最大容量。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    long long h[100000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &h[i]) != 1) return 1;
                    }

                    /* TODO: 双指针求最大容量，注意用 long long */
                    printf("0\n");
                    return 0;
                }
                """,
            Hints:
            [
                "从 `l = 0`、`r = n - 1` 开始，当前容量是 `min(h[l], h[r]) * (r - l)`。",
                "为什么移动较矮的一边？因为移动较高的一边只会让 min 更小或不变，宽度还变窄。",
                "每次更新最大值，再把较矮那边的指针向中间移一格。",
                "高度最大 10^9、宽度最大 10^5，容量要用 `long long`。",
            ],
            Tests:
            [
                ("9\n1 8 6 2 5 4 8 3 7", "49", false),
                ("2\n1 1", "1", true),
                ("5\n0 0 0 0 0", "0", true),
                ("6\n1000000000 1 1 1 1 1000000000", "5000000000", false),
                ("3\n5 4 3", "6", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    long long h[100000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &h[i]) != 1) return 1;
                    }

                    int l = 0, r = n - 1;
                    long long best = 0;
                    while (l < r) {
                        long long height = h[l] < h[r] ? h[l] : h[r];
                        long long area = height * (r - l);
                        if (area > best) best = area;
                        if (h[l] < h[r]) l++;
                        else r--;
                    }
                    printf("%lld\n", best);
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    long long h[100000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &h[i]) != 1) return 1;
                    }

                    /* 错解：只用了左边界的高度，没有取两条线中较矮的那条 */
                    int l = 0, r = n - 1;
                    long long best = 0;
                    while (l < r) {
                        long long area = h[l] * (r - l);
                        if (area > best) best = area;
                        l++;
                    }
                    printf("%lld\n", best);
                    return 0;
                }
                """,
            SourceType: "adapted",
            OriginUrl: "https://leetcode.cn/problems/container-with-most-water/",
            OriginNote: "改编自 LeetCode #11 盛最多水的容器：只沿用考点与思路，题面、输入输出与用例均为自写。"),

        new(
            Id: "move-zeroes",
            Title: "移动零",
            Difficulty: "easy",
            Topics: ["数组", "双指针"],
            StatementMd: """
                给 `n` 个整数，把所有 `0` 移到数组末尾，非零元素的相对顺序保持不变，输出移动后的数组。这道题练「写指针」：扫一遍就地把非零数往前放。

                ## 输入
                第一行一个整数 `n`（1 ≤ n ≤ 1000）；
                第二行 `n` 个整数（-1,000,000,000 ≤ 每个数 ≤ 1,000,000,000）。

                ## 输出
                一行 `n` 个整数，数字之间一个空格，行末不要多余空格。

                ## 提示
                - 用一个写指针 `p` 指向下一个非零数该放的位置
                - 扫完后把 `p` 之后的位置都补成 0
                """,
            InputFormat: "第一行 n；第二行 n 个整数。",
            OutputFormat: "一行 n 个整数：非零数保持顺序在前，0 在末尾。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    long long a[1000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i]) != 1) return 1;
                    }

                    /* TODO: 就地移动 0，然后按行输出，行末不要多余空格 */
                    printf("\n");
                    return 0;
                }
                """,
            Hints:
            [
                "写指针 `p` 从 0 开始；遇到非零数就写到 `a[p]`，然后 `p++`。",
                "扫完后，`p` 到 `n-1` 的位置全部填 0。",
                "非零元素的顺序会自然保留。",
                "输出时空格用「第一个数之后每个数前面补一个空格」处理。",
            ],
            Tests:
            [
                ("5\n0 1 0 3 12", "1 3 12 0 0", false),
                ("4\n0 0 0 0", "0 0 0 0", true),
                ("3\n1 2 3", "1 2 3", true),
                ("1\n0", "0", false),
                ("6\n-1 0 2 0 -3 0", "-1 2 -3 0 0 0", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    long long a[1000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i]) != 1) return 1;
                    }

                    int p = 0;
                    for (int i = 0; i < n; i++) {
                        if (a[i] != 0) a[p++] = a[i];
                    }
                    while (p < n) a[p++] = 0;

                    for (int i = 0; i < n; i++) {
                        printf("%lld", a[i]);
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
                    if (scanf("%d", &n) != 1) return 1;

                    long long a[1000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i]) != 1) return 1;
                    }

                    /* 错解：从后往前挑非零数，非零元素的相对顺序被反转了 */
                    long long out[1000];
                    int p = 0;
                    for (int i = n - 1; i >= 0; i--) {
                        if (a[i] != 0) out[p++] = a[i];
                    }
                    while (p < n) out[p++] = 0;

                    for (int i = 0; i < n; i++) {
                        printf("%lld", out[i]);
                        if (i < n - 1) putchar(' ');
                    }
                    putchar('\n');
                    return 0;
                }
                """,
            SourceType: "adapted",
            OriginUrl: "https://leetcode.cn/problems/move-zeroes/",
            OriginNote: "改编自 LeetCode #283 移动零：只沿用考点与思路，题面、输入输出与用例均为自写。"),

        new(
            Id: "three-sum-count",
            Title: "三数之和的组数",
            Difficulty: "hard",
            Topics: ["双指针", "排序"],
            StatementMd: """
                给 `n` 个整数，统计有多少组下标 `i < j < k` 满足 `a[i] + a[j] + a[k] = 0`。按下标计数：数值相同但下标不同的组分别算。这道题练排序后双指针，以及重复值的计数。

                ## 输入
                第一行一个整数 `n`（3 ≤ n ≤ 2000）；
                第二行 `n` 个整数（-1,000,000,000 ≤ 每个数 ≤ 1,000,000,000）。

                ## 输出
                一行一个整数，表示满足条件的三元组组数（可能超过 32 位整数范围）。

                ## 提示
                - 先排序，再枚举前两个数，第三个数用二分或双指针找
                - 数值相同但下标不同的三元组要分别计数，不能按值去重
                """,
            InputFormat: "第一行 n；第二行 n 个整数。",
            OutputFormat: "一行一个整数：和为 0 的下标三元组组数。",
            StarterCode: """
                #include <stdio.h>
                #include <stdlib.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    long long a[2000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i]) != 1) return 1;
                    }

                    /* TODO: 排序后统计和为 0 的三元组组数（答案用 long long） */
                    printf("0\n");
                    return 0;
                }
                """,
            Hints:
            [
                "排好序后，固定 `i`、`j`，需要知道 `j` 后面有多少个值等于 `-(a[i] + a[j])`。",
                "用二分找下界和上界，两个位置之差就是个数。",
                "注意三个数的和可能超过 32 位，比较时用 `long long`。",
                "答案最大约为 C(2000,3)，要开 `long long`。",
            ],
            Tests:
            [
                ("3\n0 0 0", "1", false),
                ("3\n-1 0 1", "1", false),
                ("4\n0 0 0 0", "4", true),
                ("5\n-1 0 1 2 -1", "3", false),
                ("6\n1 2 -3 0 0 0", "2", false),
            ],
            ReferenceCode: """
                #include <stdio.h>
                #include <stdlib.h>

                int cmp(const void *pa, const void *pb) {
                    long long a = *(const long long *)pa;
                    long long b = *(const long long *)pb;
                    return a < b ? -1 : a > b ? 1 : 0;
                }

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    long long a[2000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i]) != 1) return 1;
                    }
                    qsort(a, (size_t)n, sizeof(long long), cmp);

                    long long count = 0;
                    for (int i = 0; i < n; i++) {
                        for (int j = i + 1; j < n - 1; j++) {
                            long long need = -(a[i] + a[j]);
                            int lo = j + 1, hi = n;
                            while (lo < hi) {
                                int mid = lo + (hi - lo) / 2;
                                if (a[mid] < need) lo = mid + 1;
                                else hi = mid;
                            }
                            int first = lo;
                            lo = j + 1;
                            hi = n;
                            while (lo < hi) {
                                int mid = lo + (hi - lo) / 2;
                                if (a[mid] <= need) lo = mid + 1;
                                else hi = mid;
                            }
                            count += lo - first;
                        }
                    }
                    printf("%lld\n", count);
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>
                #include <stdlib.h>

                int cmp(const void *pa, const void *pb) {
                    long long a = *(const long long *)pa;
                    long long b = *(const long long *)pb;
                    return a < b ? -1 : a > b ? 1 : 0;
                }

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    long long a[2000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i]) != 1) return 1;
                    }
                    qsort(a, (size_t)n, sizeof(long long), cmp);

                    /* 错解：经典双指针只算「按值去重」的三元组，漏掉下标不同的重复组合 */
                    long long count = 0;
                    for (int i = 0; i < n; i++) {
                        int l = i + 1, r = n - 1;
                        while (l < r) {
                            long long sum = a[i] + a[l] + a[r];
                            if (sum == 0) {
                                count++;
                                l++;
                                r--;
                            } else if (sum < 0) {
                                l++;
                            } else {
                                r--;
                            }
                        }
                    }
                    printf("%lld\n", count);
                    return 0;
                }
                """,
            SourceType: "adapted",
            OriginUrl: "https://leetcode.cn/problems/3sum/",
            OriginNote: "改编自 LeetCode #15 三数之和：只沿用考点与思路，题面、输入输出与用例均为自写。"),

        new(
            Id: "reverse-list",
            Title: "反转链表",
            Difficulty: "easy",
            Topics: ["链表", "指针"],
            StatementMd: """
                按输入顺序建一个单链表，把它反转后按新顺序输出。这道题是链表指针改向的入门：每个节点只改一次 `next`。

                ## 输入
                第一行一个整数 `n`（1 ≤ n ≤ 1000）；
                第二行 `n` 个整数（-1,000,000,000 ≤ 值 ≤ 1,000,000,000）。

                ## 输出
                一行 `n` 个整数：反转后的链表值，数字之间一个空格，行末不要多余空格。

                ## 提示
                - 用 `prev`、`cur`、`next` 三个指针
                - 改 `cur->next` 之前先把原来的 `next` 存下来
                """,
            InputFormat: "第一行 n；第二行 n 个节点值。",
            OutputFormat: "一行 n 个整数：反转后的链表。",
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

                    /* TODO: 反转链表，head 指向新的头，然后按新顺序输出 */
                    for (Node *p = head; p != NULL; p = p->next) {
                        printf("%lld ", p->val);
                    }
                    printf("\n");
                    return 0;
                }
                """,
            Hints:
            [
                "`prev = NULL; cur = head;` 从旧头开始。",
                "循环里先 `next = cur->next`，再 `cur->next = prev`。",
                "然后 `prev = cur; cur = next;` 继续走。",
                "循环结束 `prev` 就是新的头节点；输出时最后一个数后不要空格。",
            ],
            Tests:
            [
                ("3\n1 2 3", "3 2 1", false),
                ("1\n42", "42", true),
                ("5\n-1 0 7 8 -3", "-3 8 7 0 -1", false),
                ("2\n1000000000 -1000000000", "-1000000000 1000000000", false),
                ("4\n5 5 5 5", "5 5 5 5", false),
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

                    Node *prev = NULL, *cur = head;
                    while (cur != NULL) {
                        Node *next = cur->next;
                        cur->next = prev;
                        prev = cur;
                        cur = next;
                    }
                    head = prev;

                    for (Node *p = head; p != NULL; p = p->next) {
                        printf("%lld", p->val);
                        if (p->next != NULL) putchar(' ');
                    }
                    putchar('\n');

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

                    Node *prev = NULL, *cur = head;
                    while (cur != NULL) {
                        Node *next = cur->next;
                        cur->next = prev;
                        prev = cur;
                        cur = next;
                    }
                    /* 错解：反转后忘了把 head 改成 prev，仍从旧头（现在是尾）开始输出 */
                    for (Node *p = head; p != NULL; p = p->next) {
                        printf("%lld", p->val);
                        if (p->next != NULL) putchar(' ');
                    }
                    putchar('\n');
                    return 0;
                }
                """,
            SourceType: "adapted",
            OriginUrl: "https://leetcode.cn/problems/reverse-linked-list/",
            OriginNote: "改编自 LeetCode #206 反转链表：只沿用考点与思路，题面、输入输出与用例均为自写。"),

        new(
            Id: "merge-two-lists",
            Title: "合并两个有序链表",
            Difficulty: "easy",
            Topics: ["链表", "双指针"],
            StatementMd: """
                给两个非递减的单链表，把它们合并成一个非递减链表，输出合并后的序列。这道题练「哑结点 + 双指针归并」。

                ## 输入
                第一行两个整数 `n m`（0 ≤ n,m ≤ 1000，n+m ≥ 1）；
                第二行 `n` 个整数（非递减，n=0 时是空行）；
                第三行 `m` 个整数（非递减，m=0 时是空行）。

                ## 输出
                一行 `n+m` 个整数：合并后的序列，数字之间一个空格，行末不要多余空格。

                ## 提示
                - 建一个哑结点，让 `tail` 从它开始
                - 每次比较两个链表当前节点的值，把小的接在 `tail` 后面
                """,
            InputFormat: "第一行 n m；第二行 n 个数；第三行 m 个数。",
            OutputFormat: "一行 n+m 个整数：合并后的非递减序列。",
            StarterCode: """
                #include <stdio.h>
                #include <stdlib.h>

                typedef struct Node {
                    long long val;
                    struct Node *next;
                } Node;

                Node *read_list(int n) {
                    Node *head = NULL, *tail = NULL;
                    for (int i = 0; i < n; i++) {
                        long long v;
                        if (scanf("%lld", &v) != 1) return head;
                        Node *node = (Node *)malloc(sizeof(Node));
                        if (node == NULL) return head;
                        node->val = v;
                        node->next = NULL;
                        if (head == NULL) head = tail = node;
                        else { tail->next = node; tail = node; }
                    }
                    return head;
                }

                int main(void) {
                    int n, m;
                    if (scanf("%d %d", &n, &m) != 2) return 1;
                    Node *a = read_list(n);
                    Node *b = read_list(m);

                    /* TODO: 归并两个有序链表，先输出第一个数，之后每个数前补一个空格 */
                    printf("\n");
                    return 0;
                }
                """,
            Hints:
            [
                "新链表的哑结点可以让代码少写很多「第一个节点」的特判。",
                "`while (a != NULL && b != NULL)`：谁小接谁，然后指针后移。",
                "循环结束后，把还没走完的那条链表整段接上。",
                "输出时注意 n+m 可能为 1，行末不要多余空格。",
            ],
            Tests:
            [
                ("3 3\n1 3 5\n2 4 6", "1 2 3 4 5 6", false),
                ("0 3\n\n7 8 9", "7 8 9", true),
                ("3 0\n1 2 3\n", "1 2 3", true),
                ("2 2\n1 1\n1 2", "1 1 1 2", false),
                ("4 2\n-10 -5 0 5\n-7 3", "-10 -7 -5 0 3 5", false),
            ],
            ReferenceCode: """
                #include <stdio.h>
                #include <stdlib.h>

                typedef struct Node {
                    long long val;
                    struct Node *next;
                } Node;

                Node *read_list(int n) {
                    Node *head = NULL, *tail = NULL;
                    for (int i = 0; i < n; i++) {
                        long long v;
                        if (scanf("%lld", &v) != 1) return head;
                        Node *node = (Node *)malloc(sizeof(Node));
                        if (node == NULL) return head;
                        node->val = v;
                        node->next = NULL;
                        if (head == NULL) head = tail = node;
                        else { tail->next = node; tail = node; }
                    }
                    return head;
                }

                int main(void) {
                    int n, m;
                    if (scanf("%d %d", &n, &m) != 2) return 1;
                    Node *a = read_list(n);
                    Node *b = read_list(m);

                    Node dummy;
                    dummy.val = 0;
                    dummy.next = NULL;
                    Node *tail = &dummy;

                    while (a != NULL && b != NULL) {
                        if (a->val <= b->val) {
                            tail->next = a;
                            a = a->next;
                        } else {
                            tail->next = b;
                            b = b->next;
                        }
                        tail = tail->next;
                    }
                    tail->next = a != NULL ? a : b;

                    int first = 1;
                    for (Node *p = dummy.next; p != NULL; p = p->next) {
                        if (!first) putchar(' ');
                        printf("%lld", p->val);
                        first = 0;
                    }
                    putchar('\n');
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

                Node *read_list(int n) {
                    Node *head = NULL, *tail = NULL;
                    for (int i = 0; i < n; i++) {
                        long long v;
                        if (scanf("%lld", &v) != 1) return head;
                        Node *node = (Node *)malloc(sizeof(Node));
                        if (node == NULL) return head;
                        node->val = v;
                        node->next = NULL;
                        if (head == NULL) head = tail = node;
                        else { tail->next = node; tail = node; }
                    }
                    return head;
                }

                int main(void) {
                    int n, m;
                    if (scanf("%d %d", &n, &m) != 2) return 1;
                    Node *a = read_list(n);
                    Node *b = read_list(m);

                    Node dummy;
                    dummy.val = 0;
                    dummy.next = NULL;
                    Node *tail = &dummy;

                    while (a != NULL && b != NULL) {
                        if (a->val <= b->val) {
                            tail->next = a;
                            a = a->next;
                        } else {
                            tail->next = b;
                            b = b->next;
                        }
                        tail = tail->next;
                    }
                    /* 错解：只接了 a 的剩余部分，b 剩下的一整段丢了 */
                    tail->next = a;

                    int first = 1;
                    for (Node *p = dummy.next; p != NULL; p = p->next) {
                        if (!first) putchar(' ');
                        printf("%lld", p->val);
                        first = 0;
                    }
                    putchar('\n');
                    return 0;
                }
                """,
            SourceType: "adapted",
            OriginUrl: "https://leetcode.cn/problems/merge-two-sorted-lists/",
            OriginNote: "改编自 LeetCode #21 合并两个有序链表：只沿用考点与思路，题面、输入输出与用例均为自写。"),

        new(
            Id: "list-cycle",
            Title: "环形链表判定",
            Difficulty: "medium",
            Topics: ["链表", "双指针"],
            StatementMd: """
                按顺序建一个单链表，然后把尾节点的 `next` 指向第 `pos` 个节点（`pos` 从 0 开始，`-1` 表示没有环）。判断链表里有没有环。这道题练 Floyd 快慢指针。

                ## 输入
                第一行两个整数 `n pos`（1 ≤ n ≤ 1000，-1 ≤ pos < n）；
                第二行 `n` 个整数（节点值）。

                ## 输出
                有环输出 `YES`，无环输出 `NO`。

                ## 提示
                - 快指针一次走两步，慢指针一次走一步
                - 有环时快指针一定会在环里追上慢指针
                """,
            InputFormat: "第一行 n pos；第二行 n 个节点值。",
            OutputFormat: "有环输出 YES，否则输出 NO。",
            StarterCode: """
                #include <stdio.h>
                #include <stdlib.h>

                typedef struct Node {
                    long long val;
                    struct Node *next;
                } Node;

                int main(void) {
                    int n, pos;
                    if (scanf("%d %d", &n, &pos) != 2) return 1;

                    Node **nodes = (Node **)malloc(sizeof(Node *) * (size_t)n);
                    if (nodes == NULL) return 1;
                    for (int i = 0; i < n; i++) {
                        long long v;
                        if (scanf("%lld", &v) != 1) return 1;
                        nodes[i] = (Node *)malloc(sizeof(Node));
                        if (nodes[i] == NULL) return 1;
                        nodes[i]->val = v;
                        nodes[i]->next = NULL;
                        if (i > 0) nodes[i - 1]->next = nodes[i];
                    }
                    if (pos >= 0) nodes[n - 1]->next = nodes[pos];

                    /* TODO: 快慢指针判断是否有环，输出 YES / NO */
                    printf("NO\n");
                    return 0;
                }
                """,
            Hints:
            [
                "`slow = head; fast = head;` 同时出发。",
                "`slow` 走一步、`fast` 走两步；如果 `fast` 或 `fast->next` 为空，说明没有环。",
                "如果某一刻 `slow == fast`，说明有环。",
                "`pos == -1` 时要保证尾节点的 `next` 是 NULL。",
            ],
            Tests:
            [
                ("4 -1\n3 2 0 -4", "NO", true),
                ("2 0\n1 2", "YES", false),
                ("1 -1\n1", "NO", true),
                ("1 0\n1", "YES", true),
                ("5 1\n1 2 3 4 5", "YES", false),
            ],
            ReferenceCode: """
                #include <stdio.h>
                #include <stdlib.h>

                typedef struct Node {
                    long long val;
                    struct Node *next;
                } Node;

                int main(void) {
                    int n, pos;
                    if (scanf("%d %d", &n, &pos) != 2) return 1;

                    Node **nodes = (Node **)malloc(sizeof(Node *) * (size_t)n);
                    if (nodes == NULL) return 1;
                    for (int i = 0; i < n; i++) {
                        long long v;
                        if (scanf("%lld", &v) != 1) return 1;
                        nodes[i] = (Node *)malloc(sizeof(Node));
                        if (nodes[i] == NULL) return 1;
                        nodes[i]->val = v;
                        nodes[i]->next = NULL;
                        if (i > 0) nodes[i - 1]->next = nodes[i];
                    }
                    if (pos >= 0) nodes[n - 1]->next = nodes[pos];

                    Node *slow = nodes[0], *fast = nodes[0];
                    int hasCycle = 0;
                    while (fast != NULL && fast->next != NULL) {
                        slow = slow->next;
                        fast = fast->next->next;
                        if (slow == fast) {
                            hasCycle = 1;
                            break;
                        }
                    }
                    printf("%s\n", hasCycle ? "YES" : "NO");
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
                    int n, pos;
                    if (scanf("%d %d", &n, &pos) != 2) return 1;

                    Node **nodes = (Node **)malloc(sizeof(Node *) * (size_t)n);
                    if (nodes == NULL) return 1;
                    for (int i = 0; i < n; i++) {
                        long long v;
                        if (scanf("%lld", &v) != 1) return 1;
                        nodes[i] = (Node *)malloc(sizeof(Node));
                        if (nodes[i] == NULL) return 1;
                        nodes[i]->val = v;
                        nodes[i]->next = NULL;
                        if (i > 0) nodes[i - 1]->next = nodes[i];
                    }
                    if (pos >= 0) nodes[n - 1]->next = nodes[pos];

                    /* 错解：快指针也只走一步，快慢指针永远同速，有环也追不上 */
                    Node *slow = nodes[0], *fast = nodes[0];
                    int hasCycle = 0;
                    while (fast != NULL && fast->next != NULL) {
                        slow = slow->next;
                        fast = fast->next;
                        if (slow == fast) {
                            hasCycle = 1;
                            break;
                        }
                    }
                    printf("%s\n", hasCycle ? "YES" : "NO");
                    return 0;
                }
                """,
            SourceType: "adapted",
            OriginUrl: "https://leetcode.cn/problems/linked-list-cycle/",
            OriginNote: "改编自 LeetCode #141 环形链表：只沿用考点与思路，题面、输入输出与用例均为自写。"),

        new(
            Id: "remove-nth-from-end",
            Title: "删除倒数第 N 个节点",
            Difficulty: "medium",
            Topics: ["链表", "双指针"],
            StatementMd: """
                按顺序建一个单链表，删除倒数第 `k` 个节点，输出剩下的节点值。这道题练「快指针先走 k 步」的经典做法，只扫描一遍。

                ## 输入
                第一行两个整数 `n k`（2 ≤ n ≤ 1000，1 ≤ k ≤ n）；
                第二行 `n` 个整数（节点值）。

                ## 输出
                一行 `n-1` 个整数：删除后的链表值，数字之间一个空格，行末不要多余空格。

                ## 提示
                - 快指针先从头发走 `k` 步
                - 快慢指针一起走，快指针到最后一个节点时，慢指针正好在待删节点的前一个
                """,
            InputFormat: "第一行 n k；第二行 n 个节点值。",
            OutputFormat: "一行 n-1 个整数：删除后的链表。",
            StarterCode: """
                #include <stdio.h>
                #include <stdlib.h>

                typedef struct Node {
                    long long val;
                    struct Node *next;
                } Node;

                int main(void) {
                    int n, k;
                    if (scanf("%d %d", &n, &k) != 2) return 1;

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

                    /* TODO: 删除倒数第 k 个节点（k == n 时要换头），再输出 */
                    printf("\n");
                    return 0;
                }
                """,
            Hints:
            [
                "`fast` 先走 `k` 步；如果此时 `fast == NULL`，说明要删的是头节点。",
                "否则 `slow = head`，和 `fast` 一起走，直到 `fast->next == NULL`。",
                "此时 `slow->next` 就是要删的节点。",
                "删除头节点后记得更新 `head`。",
            ],
            Tests:
            [
                ("5 2\n1 2 3 4 5", "1 2 3 5", false),
                ("2 1\n7 9", "7", true),
                ("2 2\n7 9", "9", true),
                ("4 3\n-1 0 7 8", "-1 7 8", false),
                ("6 6\n1 2 3 4 5 6", "2 3 4 5 6", false),
            ],
            ReferenceCode: """
                #include <stdio.h>
                #include <stdlib.h>

                typedef struct Node {
                    long long val;
                    struct Node *next;
                } Node;

                int main(void) {
                    int n, k;
                    if (scanf("%d %d", &n, &k) != 2) return 1;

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

                    Node *fast = head;
                    for (int i = 0; i < k; i++) fast = fast->next;
                    if (fast == NULL) {
                        head = head->next;
                    } else {
                        Node *slow = head;
                        while (fast->next != NULL) {
                            slow = slow->next;
                            fast = fast->next;
                        }
                        slow->next = slow->next->next;
                    }

                    int first = 1;
                    for (Node *p = head; p != NULL; p = p->next) {
                        if (!first) putchar(' ');
                        printf("%lld", p->val);
                        first = 0;
                    }
                    putchar('\n');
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
                    int n, k;
                    if (scanf("%d %d", &n, &k) != 2) return 1;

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

                    /* 错解：下标差算错一位，删的不是倒数第 k 个 */
                    int target = n - k + 1;
                    Node *prev = NULL, *cur = head;
                    for (int i = 0; i < target; i++) {
                        prev = cur;
                        cur = cur->next;
                    }
                    if (prev == NULL) head = head->next;
                    else prev->next = cur->next;

                    int first = 1;
                    for (Node *p = head; p != NULL; p = p->next) {
                        if (!first) putchar(' ');
                        printf("%lld", p->val);
                        first = 0;
                    }
                    putchar('\n');
                    return 0;
                }
                """,
            SourceType: "adapted",
            OriginUrl: "https://leetcode.cn/problems/remove-nth-node-from-end-of-list/",
            OriginNote: "改编自 LeetCode #19 删除链表的倒数第 N 个结点：只沿用考点与思路，题面、输入输出与用例均为自写。"),

        new(
            Id: "valid-parens",
            Title: "有效括号",
            Difficulty: "easy",
            Topics: ["栈", "字符串"],
            StatementMd: """
                给一行只含 `()[]{}` 的字符串，判断括号是否有效：每个左括号都有同类型的右括号，而且嵌套顺序正确。这道题是栈的入门应用。

                ## 输入
                一行字符串，长度 0 到 1000（空行表示空串）。

                ## 输出
                有效输出 `YES`，否则输出 `NO`。

                ## 提示
                - 左括号入栈，右括号要和栈顶配对
                - 扫描结束后栈必须为空
                """,
            InputFormat: "一行只含 ()[]{} 的字符串（可能为空行）。",
            OutputFormat: "有效输出 YES，否则输出 NO。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    char st[1005];
                    int top = 0;
                    int c;

                    while ((c = getchar()) != EOF && c != '\n') {
                        /* TODO: 左括号入栈；右括号检查栈顶并弹出 */
                    }

                    /* TODO: 栈空输出 YES，否则 NO */
                    printf("NO\n");
                    return 0;
                }
                """,
            Hints:
            [
                "遇到 `(`、`[`、`{` 就压栈。",
                "遇到右括号时，如果栈空直接判 NO；否则看栈顶是不是同类型左括号。",
                "匹配就弹出栈顶，不匹配立刻判 NO。",
                "空串也是有效括号，扫描结束时栈空就输出 YES。",
            ],
            Tests:
            [
                ("()", "YES", false),
                ("", "YES", true),
                ("([{}])", "YES", false),
                ("(]", "NO", false),
                ("(((", "NO", true),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    char st[1005];
                    int top = 0;
                    int c;

                    while ((c = getchar()) != EOF && c != '\n') {
                        if (c == '(' || c == '[' || c == '{') {
                            st[top++] = (char)c;
                        } else if (c == ')' || c == ']' || c == '}') {
                            char want = c == ')' ? '(' : c == ']' ? '[' : '{';
                            if (top == 0 || st[top - 1] != want) {
                                printf("NO\n");
                                return 0;
                            }
                            top--;
                        }
                    }
                    printf("%s\n", top == 0 ? "YES" : "NO");
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    /* 错解：只比较左括号和右括号的总数，不检查类型与嵌套顺序 */
                    int open = 0, close = 0;
                    int c;
                    while ((c = getchar()) != EOF && c != '\n') {
                        if (c == '(' || c == '[' || c == '{') open++;
                        else if (c == ')' || c == ']' || c == '}') close++;
                    }
                    printf("%s\n", open == close ? "YES" : "NO");
                    return 0;
                }
                """,
            SourceType: "adapted",
            OriginUrl: "https://leetcode.cn/problems/valid-parentheses/",
            OriginNote: "改编自 LeetCode #20 有效的括号：只沿用考点与思路，题面、输入输出与用例均为自写。"),

        new(
            Id: "longest-common-prefix",
            Title: "最长公共前缀",
            Difficulty: "easy",
            Topics: ["字符串"],
            StatementMd: """
                给 `n` 个只含小写字母的字符串，求它们的最长公共前缀。没有公共前缀时输出 `-`。这道题练「以第一个串为基准，逐字符收缩」。

                ## 输入
                第一行一个整数 `n`（1 ≤ n ≤ 100）；
                接下来 `n` 行，每行一个非空字符串，长度不超过 1000。

                ## 输出
                一行：最长公共前缀；不存在时输出 `-`。

                ## 提示
                - 先假设第一个字符串就是答案
                - 每读一个字符串，就把当前前缀缩短到匹配为止
                """,
            InputFormat: "第一行 n；接下来 n 行字符串。",
            OutputFormat: "一行：最长公共前缀，或 -。",
            StarterCode: """
                #include <stdio.h>
                #include <string.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    char prefix[1005];
                    if (scanf("%1004s", prefix) != 1) return 1;
                    int len = (int)strlen(prefix);

                    for (int i = 1; i < n; i++) {
                        char s[1005];
                        if (scanf("%1004s", s) != 1) return 1;
                        /* TODO: 把 prefix 缩短到与 s 的公共前缀 */
                    }

                    /* TODO: len == 0 时输出 "-"，否则输出 prefix */
                    printf("-\n");
                    return 0;
                }
                """,
            Hints:
            [
                "当前前缀长度是 `len`，每读一个新字符串就逐字符比较。",
                "`while (len > 0 && strncmp(prefix, s, (size_t)len) != 0) len--;`",
                "前缀缩短到 0 就可以直接停止。",
                "最后 `len == 0` 输出 `-`，否则给 `prefix[len]` 补 `'\\0'` 再输出。",
            ],
            Tests:
            [
                ("3\nflower\nflow\nflight", "fl", false),
                ("1\nsingle", "single", true),
                ("3\nabc\nxyz\nabd", "-", true),
                ("4\naaaa\naaa\naa\na", "a", false),
                ("2\nsame\nsame", "same", false),
            ],
            ReferenceCode: """
                #include <stdio.h>
                #include <string.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    char prefix[1005];
                    if (scanf("%1004s", prefix) != 1) return 1;
                    int len = (int)strlen(prefix);

                    for (int i = 1; i < n; i++) {
                        char s[1005];
                        if (scanf("%1004s", s) != 1) return 1;
                        while (len > 0 && strncmp(prefix, s, (size_t)len) != 0) {
                            len--;
                        }
                    }

                    if (len == 0) {
                        printf("-\n");
                    } else {
                        prefix[len] = '\0';
                        printf("%s\n", prefix);
                    }
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>
                #include <string.h>

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    char prefix[1005];
                    if (scanf("%1004s", prefix) != 1) return 1;
                    int len = (int)strlen(prefix);

                    /* 错解：只和第二个字符串比了一次，后面的字符串全忽略了 */
                    if (n > 1) {
                        char s[1005];
                        if (scanf("%1004s", s) != 1) return 1;
                        while (len > 0 && strncmp(prefix, s, (size_t)len) != 0) {
                            len--;
                        }
                    }

                    if (len == 0) {
                        printf("-\n");
                    } else {
                        prefix[len] = '\0';
                        printf("%s\n", prefix);
                    }
                    return 0;
                }
                """,
            SourceType: "adapted",
            OriginUrl: "https://leetcode.cn/problems/longest-common-prefix/",
            OriginNote: "改编自 LeetCode #14 最长公共前缀：只沿用考点与思路，题面、输入输出与用例均为自写。"),

        new(
            Id: "quick-sort",
            Title: "快速排序",
            Difficulty: "medium",
            Topics: ["排序", "递归"],
            StatementMd: """
                给 `n` 个整数，用快速排序把它们升序排列后输出。这道题练「选基准 → 分区 → 递归两边」，并注意重复元素不能让分区退化。

                ## 输入
                第一行一个整数 `n`（1 ≤ n ≤ 100,000）；
                第二行 `n` 个整数（-1,000,000,000 ≤ 每个数 ≤ 1,000,000,000）。

                ## 输出
                一行 `n` 个整数，升序排列，数字之间一个空格，行末不要多余空格。

                ## 提示
                - 选中间的元素作基准可以避开「已排序」的最坏情况
                - Hoare 分区用两个指针从两端向中间扫
                """,
            InputFormat: "第一行 n；第二行 n 个整数。",
            OutputFormat: "一行 n 个整数：升序排列。",
            StarterCode: """
                #include <stdio.h>

                void quick_sort(long long *a, int l, int r) {
                    /* TODO: 选基准、分区、递归左右两半 */
                }

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    static long long a[100000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i]) != 1) return 1;
                    }

                    quick_sort(a, 0, n - 1);

                    for (int i = 0; i < n; i++) {
                        printf("%lld", a[i]);
                        if (i < n - 1) putchar(' ');
                    }
                    putchar('\n');
                    return 0;
                }
                """,
            Hints:
            [
                "递归终止条件：`l >= r`。",
                "取 `pivot = a[l + (r - l) / 2]`，`i = l`、`j = r`。",
                "`while (a[i] < pivot) i++; while (a[j] > pivot) j--;` 然后交换。",
                "递归写成 `quick_sort(a, l, j); quick_sort(a, i, r);`，重复元素也能正确处理。",
            ],
            Tests:
            [
                ("5\n3 1 4 1 5", "1 1 3 4 5", false),
                ("1\n42", "42", true),
                ("6\n5 5 5 5 5 5", "5 5 5 5 5 5", true),
                ("4\n4 3 2 1", "1 2 3 4", false),
                ("8\n-1 0 -1 1000000000 -1000000000 7 7 0", "-1000000000 -1 -1 0 0 7 7 1000000000", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                static void swap(long long *a, long long *b) {
                    long long t = *a;
                    *a = *b;
                    *b = t;
                }

                void quick_sort(long long *a, int l, int r) {
                    if (l >= r) return;
                    long long pivot = a[l + (r - l) / 2];
                    int i = l, j = r;
                    while (i <= j) {
                        while (a[i] < pivot) i++;
                        while (a[j] > pivot) j--;
                        if (i <= j) {
                            swap(&a[i], &a[j]);
                            i++;
                            j--;
                        }
                    }
                    quick_sort(a, l, j);
                    quick_sort(a, i, r);
                }

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    static long long a[100000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i]) != 1) return 1;
                    }

                    quick_sort(a, 0, n - 1);

                    for (int i = 0; i < n; i++) {
                        printf("%lld", a[i]);
                        if (i < n - 1) putchar(' ');
                    }
                    putchar('\n');
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                static void swap(long long *a, long long *b) {
                    long long t = *a;
                    *a = *b;
                    *b = t;
                }

                void quick_sort(long long *a, int l, int r) {
                    if (l >= r) return;
                    long long pivot = a[r];
                    int i = l;
                    for (int j = l; j < r; j++) {
                        if (a[j] < pivot) {
                            swap(&a[i], &a[j]);
                            i++;
                        }
                    }
                    swap(&a[i], &a[r]);
                    /* 错解：只递归了左半区，右半区没有排序 */
                    quick_sort(a, l, i - 1);
                }

                int main(void) {
                    int n;
                    if (scanf("%d", &n) != 1) return 1;

                    static long long a[100000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i]) != 1) return 1;
                    }

                    quick_sort(a, 0, n - 1);

                    for (int i = 0; i < n; i++) {
                        printf("%lld", a[i]);
                        if (i < n - 1) putchar(' ');
                    }
                    putchar('\n');
                    return 0;
                }
                """,
            SourceType: "adapted",
            OriginUrl: "https://leetcode.cn/problems/sort-an-array/",
            OriginNote: "改编自 LeetCode #912 排序数组（快速排序）：只沿用考点与思路，题面、输入输出与用例均为自写。"),

        new(
            Id: "binary-search",
            Title: "二分查找",
            Difficulty: "easy",
            Topics: ["二分", "数组"],
            StatementMd: """
                给 `n` 个升序整数和目标值 `t`，输出 `t` 第一次出现的下标（从 0 开始）；不存在输出 `-1`。这道题练「找下界」的二分写法。

                ## 输入
                第一行两个整数 `n t`（1 ≤ n ≤ 100,000）；
                第二行 `n` 个非递减整数（-1,000,000,000 ≤ 每个数 ≤ 1,000,000,000）。

                ## 输出
                一行一个整数：第一次出现的下标，或 `-1`。

                ## 提示
                - 二分结束时 `lo` 指向第一个大于等于 t 的位置
                - 还要检查 `lo < n && a[lo] == t`，否则不存在
                """,
            InputFormat: "第一行 n t；第二行 n 个有序整数。",
            OutputFormat: "一行一个整数：下标或 -1。",
            StarterCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    long long t;
                    if (scanf("%d %lld", &n, &t) != 2) return 1;

                    static long long a[100000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i]) != 1) return 1;
                    }

                    /* TODO: 二分找第一个 >= t 的位置，再判断是否等于 t */
                    printf("-1\n");
                    return 0;
                }
                """,
            Hints:
            [
                "`lo = 0, hi = n`，循环条件 `lo < hi`。",
                "`mid = lo + (hi - lo) / 2`；`a[mid] < t` 时 `lo = mid + 1`，否则 `hi = mid`。",
                "循环结束时 `lo` 是第一个 `>= t` 的位置。",
                "要额外判断 `lo < n && a[lo] == t`，否则输出 `-1`。",
            ],
            Tests:
            [
                ("5 3\n1 3 3 3 5", "1", false),
                ("1 42\n42", "0", true),
                ("1 7\n42", "-1", true),
                ("6 1\n1 2 3 4 5 6", "0", false),
                ("6 6\n1 2 3 4 5 6", "5", false),
            ],
            ReferenceCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    long long t;
                    if (scanf("%d %lld", &n, &t) != 2) return 1;

                    static long long a[100000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i]) != 1) return 1;
                    }

                    int lo = 0, hi = n;
                    while (lo < hi) {
                        int mid = lo + (hi - lo) / 2;
                        if (a[mid] < t) lo = mid + 1;
                        else hi = mid;
                    }
                    printf("%d\n", (lo < n && a[lo] == t) ? lo : -1);
                    return 0;
                }
                """,
            WrongCode: """
                #include <stdio.h>

                int main(void) {
                    int n;
                    long long t;
                    if (scanf("%d %lld", &n, &t) != 2) return 1;

                    static long long a[100000];
                    for (int i = 0; i < n; i++) {
                        if (scanf("%lld", &a[i]) != 1) return 1;
                    }

                    /* 错解：命中就返回，重复元素时可能返回中间那一个 */
                    int lo = 0, hi = n - 1;
                    while (lo <= hi) {
                        int mid = lo + (hi - lo) / 2;
                        if (a[mid] == t) {
                            printf("%d\n", mid);
                            return 0;
                        }
                        if (a[mid] < t) lo = mid + 1;
                        else hi = mid - 1;
                    }
                    printf("-1\n");
                    return 0;
                }
                """,
            SourceType: "adapted",
            OriginUrl: "https://leetcode.cn/problems/binary-search/",
            OriginNote: "改编自 LeetCode #704 二分查找：只沿用考点与思路，题面、输入输出与用例均为自写。"),
    ];
}
