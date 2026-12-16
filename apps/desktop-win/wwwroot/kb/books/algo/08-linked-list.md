## 单链表的节点与哑节点

单链表节点只有值和后继指针，`None` 表示空指针。后续代码都假定 `ListNode` 已按下面定义：

```python title="list_node.py"
class ListNode:
    def __init__(self, val=0, next=None):
        self.val = val
        self.next = next
```

**哑节点**是放在真实头节点前的占位节点，值没有意义，`next` 指向真实头。有了它，头节点和其他节点一样有前驱：删除、插入、合并、反转不用特判头节点，函数统一返回 `dummy.next`。

| 操作 | 不用哑节点 | 用哑节点 |
| --- | --- | --- |
| 删除头节点 | 单独更新 head | 交给前驱统一处理 |
| 合并、反转的入口 | 额外记录新头 | 直接返回 `dummy.next` |
| 空链表 | 先判空 | 自然得到 `None` |

::: key
哑节点让「头节点可能被删或被换」的问题消失，代价只是一个临时节点。写完链表函数先检查：返回的是不是 `dummy.next`。
:::

## 反转链表：迭代与递归

迭代反转用 `prev` 和 `cur`：每轮先保存 `nxt = cur.next`，再改 `cur.next = prev`，最后两个指针一起前进。时间 O(n)、空间 O(1)。递归反转假设后缀已反转，返回新头 `new_head`；让 `head.next` 反过来指向 `head`，再把 `head.next` 置空。时间 O(n)，递归栈空间 O(n)。

```python title="reverse_list.py"
def reverse_list(head):
    prev, cur = None, head
    while cur:
        nxt = cur.next          # 先保存后继，防止断链
        cur.next = prev         # 当前节点指向前驱
        prev, cur = cur, nxt
    return prev


def reverse_list_rec(head):
    if head is None or head.next is None:
        return head
    new_head = reverse_list_rec(head.next)
    head.next.next = head       # 后继节点反过来指向 head
    head.next = None            # head 成为新链表尾部
    return new_head
```

::: warn
改指针前先保存 `next` 是链表题的铁律。忘记保存，后继节点就丢了；忘记把新尾节点的 `next` 置空，链表会成环并死循环。递归深度受 Python 上限约束，长链表优先用迭代版。
:::

## 区间反转与 K 个一组反转

区间反转先用哑节点和 `pre` 走到第 `left - 1` 个节点，`start = pre.next` 是区间原来的第一个节点；反转区间内 `right - left + 1` 个节点后，`pre.next` 接反转后的头，`start.next` 接后面的 `cur`。时间 O(n)、空间 O(1)，`left = 1`、`right = n`、`left == right` 都不用特判。

```python title="reverse_between.py"
def reverse_between(head, left, right):
    dummy = ListNode(0, head)
    pre = dummy
    for _ in range(left - 1):
        pre = pre.next          # pre 停在区间前一个节点
    start = pre.next            # 区间原来的第一个节点
    prev, cur = None, start
    for _ in range(right - left + 1):
        nxt = cur.next
        cur.next = prev
        prev, cur = cur, nxt
    pre.next = prev             # 接回反转后的区间
    start.next = cur            # start 变成区间尾部，接到后面
    return dummy.next
```

K 个一组反转的关键是「先数够 k 个再动手」：从 `group_prev` 往后走 k 步，遇到 `None` 说明最后一组不足 k 个，直接返回；否则记下 `group_next`，反转这一组，把 `group_prev.next` 指向新头，原来的组头变成组尾并作为下一组的 `group_prev`。每个节点只被反转一次，时间 O(n)、空间 O(1)。

```python title="reverse_k_group.py"
def reverse_k_group(head, k):
    dummy = ListNode(0, head)
    group_prev = dummy
    while True:
        kth = group_prev
        for _ in range(k):          # 先确认后面是否还剩 k 个节点
            kth = kth.next
            if kth is None:
                return dummy.next
        group_next = kth.next
        prev, cur = group_next, group_prev.next
        while cur is not group_next:    # 反转这一组
            nxt = cur.next
            cur.next = prev
            prev = cur
            cur = nxt
        old_head = group_prev.next
        group_prev.next = kth       # kth 成为该组新的头
        group_prev = old_head       # 原来的头变成组尾，作为下一组 pre
```

坑：`k = 1` 时每个节点自成一组，逻辑照常成立；提前保存 `old_head`，否则改完 `group_prev.next` 就找不到它；先保存 `group_next` 再反转，组尾才能接回后面。

## 合并有序链表

两两合并用哑节点加 `tail`，比较两个头，较小者接到 `tail` 后面，最后 `tail.next = l1 or l2` 把剩余段整体挂上。时间 O(m + n)、空间 O(1)；递归版本更短，但栈空间 O(m + n)。

```python title="merge_two_lists.py"
def merge_two_lists(l1, l2):
    dummy = ListNode()
    tail = dummy
    while l1 and l2:
        if l1.val <= l2.val:
            tail.next = l1
            l1 = l1.next
        else:
            tail.next = l2
            l2 = l2.next
        tail = tail.next
    tail.next = l1 or l2        # 把剩下的一段直接接上
    return dummy.next
```

合并 K 个链表不要一条一条地接：逐个合并的代价是 O(N·k)。两两合并每轮让链表数量减半，每个节点参与约 log k 轮合并，总时间 O(N log k)。用队列保存当前所有链表，每轮取两条合并后放回。最小堆同样 O(N log k)，留到第 11 章。

```python title="merge_k_lists.py"
from collections import deque


def merge_k_lists(lists):
    queue = deque(lists)
    while len(queue) > 1:
        a = queue.popleft()
        b = queue.popleft()
        queue.append(merge_two_lists(a, b))
    return queue[0] if queue else None
```

| 方法 | 时间复杂度 | 额外空间 | 说明 |
| --- | --- | --- | --- |
| 逐个合并 | O(N·k) | O(1) | k 大时退化为平方级 |
| 两两 / 分治合并 | O(N log k) | O(k) 队列或 O(log k) 递归栈 | 本章采用 |
| 最小堆 | O(N log k) | O(k) | 第 11 章展开 |
| 收集后排序 | O(N log N) | O(N) | 没利用每条链表有序性 |

## 快慢指针：中点、判环与环入口

找中点：慢指针一步、快指针两步。`while fast and fast.next` 让偶数个节点时返回后一个中点；想返回前一个，把条件换成 `while fast.next and fast.next.next`。

```python title="middle_node.py"
def middle_node(head):
    slow = fast = head
    while fast and fast.next:
        slow = slow.next
        fast = fast.next.next
    return slow
```

Floyd 判环：第一次相遇后把慢指针放回头节点，两个指针都每次走一步，再次相遇的位置就是入口。设头到入口为 a、入口到相遇点为 b、环长为 c；相遇时慢走 a + b、快走 2(a + b)，差是 c 的倍数，所以 a 与 c - b 同余，从头和从相遇点分别走 a、c - b 步会同时到入口。时间 O(n)、空间 O(1)，返回 `None` 表示无环。

```python title="detect_cycle.py"
def detect_cycle(head):
    slow = fast = head
    while fast and fast.next:
        slow = slow.next
        fast = fast.next.next
        if slow is fast:
            slow = head
            while slow is not fast:
                slow = slow.next
                fast = fast.next
            return slow
    return None
```

坑：空链表返回 `None`；单节点自环也能返回该节点；快指针每次跳两步前必须先检查 `fast` 和 `fast.next` 都不为 `None`。

## 删除节点与重排链表

删除倒数第 n 个节点用哑节点和两个指针：快指针先走 n + 1 步，然后快慢一起走，快指针到 `None` 时慢指针正好停在待删节点的前一个。时间 O(n) 只扫一遍、空间 O(1)；`n` 等于链表长度时删的是真头节点，哑节点让这种情况不用特判。

```python title="remove_nth.py"
def remove_nth_from_end(head, n):
    dummy = ListNode(0, head)
    fast = slow = dummy
    for _ in range(n + 1):
        fast = fast.next
    while fast:
        slow = slow.next
        fast = fast.next
    slow.next = slow.next.next      # slow 停在待删节点的前一个
    return dummy.next
```

移除指定值：命中时只改 `cur.next`、不前进，这样连续多个目标值一次处理完；不命中才让 `cur` 前进。删除升序重复元素：比较 `cur.val` 与 `cur.next.val`，相同就跳过。

```python title="delete_nodes.py"
def remove_elements(head, val):
    dummy = ListNode(0, head)
    cur = dummy
    while cur.next:
        if cur.next.val == val:
            cur.next = cur.next.next    # 跳过被删节点
        else:
            cur = cur.next
    return dummy.next


def delete_duplicates(head):
    cur = head
    while cur and cur.next:
        if cur.val == cur.next.val:
            cur.next = cur.next.next
        else:
            cur = cur.next
    return head
```

重排链表分三步：快慢指针找中点、反转后半段、断开后交替合并两半。时间 O(n)、空间 O(1)。`slow.next` 必须置空，否则两半仍连着，遍历会成环。

```python title="reorder_list.py"
def reorder_list(head):
    if not head or not head.next:
        return
    slow, fast = head, head
    while fast.next and fast.next.next:
        slow = slow.next
        fast = fast.next.next
    second = reverse_list(slow.next)   # 反转后半段
    slow.next = None                   # 断开两半
    first = head
    while second:
        first_next, second_next = first.next, second.next
        first.next, second.next = second, first_next
        first, second = first_next, second_next
```

## 相交链表与回文链表

两个指针从各自头部出发，走完自己那条就换到对方头部；总步数都是 m + n，有交点必相遇，无交点同时变成 `None`。时间 O(m + n)、空间 O(1)。

```python title="get_intersection_node.py"
def get_intersection_node(head_a, head_b):
    a, b = head_a, head_b
    while a is not b:
        a = a.next if a else head_b
        b = b.next if b else head_a
    return a
```

回文链表：中点 + 反转后半段 + 逐对比较。偶数节点用后一个中点；奇数节点中间元素不参与比较。时间 O(n)、空间 O(1)；修改了后半段指针，需要时比较完再反转回来。

```python title="is_palindrome_list.py"
def is_palindrome_list(head):
    if not head or not head.next:
        return True
    slow, fast = head, head
    while fast.next and fast.next.next:
        slow = slow.next
        fast = fast.next.next
    second = reverse_list(slow.next)
    p1, p2 = head, second
    while p2:
        if p1.val != p2.val:
            return False
        p1 = p1.next
        p2 = p2.next
    return True
```

## 双向链表、LRU 与缓存局部性

双向链表节点多一个 `prev`；已知节点删除、头部插入、尾部删除都是 O(1)。LRU 的哈希表部分在第 7 章，这里只看链表：头尾哨兵之间，`head` 侧最新、`tail` 侧最旧；`remove` 删任意节点，`add_front` 头插，`pop_back` 淘汰尾部。

```python title="lru_list_part.py"
class DListNode:
    def __init__(self, key=0, value=0):
        self.key = key
        self.value = value
        self.prev = None
        self.next = None


class LRUList:
    def __init__(self):
        self.head = DListNode()
        self.tail = DListNode()
        self.head.next = self.tail
        self.tail.prev = self.head

    def remove(self, node):
        node.prev.next = node.next
        node.next.prev = node.prev

    def add_front(self, node):
        node.next = self.head.next
        node.prev = self.head
        self.head.next.prev = node
        self.head.next = node

    def pop_back(self):
        node = self.tail.prev
        self.remove(node)
        return node
```

坑：初始化时两个哨兵要互相指向；`add_front` 先设新节点的 `prev`、`next`，再改邻居指针。与第 7 章配合：`get` 命中时 `remove` 加 `add_front`；`put` 超容量时 `pop_back` 并同步删哈希表里的键。

数组连续，随机访问 O(1) 且 CPU 预取友好；链表节点分散，遍历是指针追逐，缓存未命中常让实际速度慢一个数量级。

| 操作 | Python 列表（动态数组） | 单链表 |
| --- | --- | --- |
| 按下标访问 | O(1) | O(n) |
| 头部插入、删除 | O(n) | O(1) |
| 已知前驱后插入 | O(n) | O(1) |
| 查找某个值 | O(n) | O(n) |
| 内存布局 | 连续，缓存友好 | 分散，指针开销 |

## 常见坑清单

- **空链表与单节点**：反转返回 `None` 或原节点；回文返回 True；重排直接返回；快慢指针的循环条件不能丢掉 `fast.next` 判空。
- **头节点被删或更换**：一律加哑节点，返回 `dummy.next`，不要返回 `dummy`。
- **断链与成环**：改 `next` 前保存后继；区间反转把 `start.next` 接到后面；新尾节点的 `next` 要置空。
- **递归深度**：递归反转、递归合并的空间是 O(n)，长链表可能触发 Python 递归上限，迭代版更稳。
- **共享与修改**：合并、重排、删除会改动原链表；要保留就先复制节点。

## 小结

- 单链表节点只有值和后继指针，哑节点让头尾操作统一，返回 `dummy.next`。
- 反转链表迭代 O(1) 空间、递归 O(n) 栈空间；改指针前必须先保存后继。
- 区间反转和 K 组反转都靠哑节点、区间前驱和区间后面的 `cur` 接回。
- 两两合并 K 个有序链表是 O(N log k)，逐个合并在 k 大时退化成 O(N·k)。
- Floyd 判环后把慢指针放回头部再同步走一步，第二次相遇就是环入口。
- 删除倒数第 n 个、删除重复、移除指定值都依赖哑节点和「删完不前进」。
- 双向链表配哈希表实现 LRU；数组缓存友好，链表节点分散，工程里不要只看 Big-O。
