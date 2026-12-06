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