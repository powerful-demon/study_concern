# 关卡草稿：数组与链表：查找插入的取舍

- 节点：algo.array-vs-list-01
- 生成模型：deepseek-chat
- 生成耗时：4.7 s
- 机器质检：✅ 通过

## 正文（389 字）

数组把元素连续放在内存里，找第 i 个元素只需一次地址计算（基地址 + i × 元素大小），所以随机访问是 O(1)。链表把逻辑顺序和内存位置解耦，节点靠指针串起来，找第 i 个必须从头遍历，代价 O(n)。

生活类比：数组像电影院连排座位，知道排号就能直接坐下；链表像寻宝游戏，每张纸条写着下一张的位置，必须按顺序找。

反例：在数组中间插入元素，要搬移后面所有元素，代价 O(n)；链表已知插入位置时只改指针，代价 O(1)，但找这个位置仍要 O(n)。另外链表每个节点多存一个指针，空间开销更大；数组连续存放对 CPU 缓存友好，链表节点分散，缓存命中率低。

结论：没有绝对更好的结构。频繁随机访问选数组，频繁在已知位置插入删除选链表。算法优化的本质是消除不必要的计算：排除不可能、复用已算过、只算变化的部分。

下面代码演示数组中间插入要搬移元素，链表插入只改指针。

## 可运行示例（c）

```c
#include <stdio.h>
#include <stdlib.h>

// 数组中间插入：把 pos 及之后的元素后移一位
typedef struct { int data[8]; int len; } Array;

void array_insert(Array *a, int pos, int val) {
    for (int i = a->len; i > pos; i--) { // 从后往前搬移
        a->data[i] = a->data[i - 1];
    }
    a->data[pos] = val;
    a->len++;
}

// 链表节点
struct Node { int val; struct Node *next; };

// 在节点 prev 之后插入新节点，只改指针
void list_insert_after(struct Node *prev, int val) {
    struct Node *n = malloc(sizeof(struct Node));
    n->val = val;
    n->next = prev->next;
    prev->next = n;
}

int main(void) {
    Array a = {{1, 2, 3, 4}, 4};
    array_insert(&a, 2, 9); // 在索引 2 处插入 9
    printf("数组插入后: ");
    for (int i = 0; i < a.len; i++) printf("%d ", a.data[i]);
    printf("\n");

    struct Node *head = malloc(sizeof(struct Node));
    head->val = 1; head->next = NULL;
    list_insert_after(head, 9); // 在头节点后插入 9
    printf("链表插入后: ");
    for (struct Node *p = head; p; p = p->next) printf("%d ", p->val);
    printf("\n");

    // 释放链表
    while (head) { struct Node *t = head; head = head->next; free(t); }
    return 0;
}
```

预期输出：

```text
数组插入后: 1 2 9 3 4 
链表插入后: 1 9 

```

## 随堂题

1. 在数组中间插入一个元素，最坏时间复杂度是多少？
   A. O(1)
   B. O(log n)
   C. O(n)  ← 答案
   D. O(n^2)

## 复习卡

- 正面：数组和链表在查找、插入上各有什么代价？
- 背面：数组随机访问 O(1)，中间插入/删除 O(n)；链表已知位置插入/删除 O(1)，但查找位置 O(n)。链表多存指针，缓存不友好。

## 来源

- [数据结构与算法的本质：从记忆套路到理解计算](https://juejin.cn/post/7715759698444353579) —— 讲法参考
- [C arrays - cppreference](https://en.cppreference.com/w/c/language/array) —— 事实核对
- [Malloc Examples - GNU C Library](https://www.gnu.org/software/libc/manual/html_node/Malloc-Examples.html) —— 事实核对

## 事实断言

- 数组元素在内存中连续存放，可通过基地址和下标计算元素地址。
  - verified_by: https://en.cppreference.com/w/c/language/array
- 链表节点通过指针连接，插入操作只需修改指针。
  - verified_by: https://www.gnu.org/software/libc/manual/html_node/Malloc-Examples.html
