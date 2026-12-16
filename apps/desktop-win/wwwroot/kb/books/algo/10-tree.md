## 树的术语

树是 n 个节点组成的连通无环结构：有一个根，其余节点分成若干互不相交的子树。

| 术语 | 含义 |
| --- | --- |
| 根 | 没有父节点的唯一节点 |
| 叶 | 没有子节点的节点，度为 0 |
| 度 | 节点拥有的子节点个数 |
| 深度 | 根到该节点的边数，根的深度为 0 |
| 高度 | 该节点到最远叶子的边数，叶为 0 |
| 满二叉树 | 每一层都排满，第 k 层有 2^(k-1) 个节点 |
| 完全二叉树 | 除最后一层外全满，最后一层从左到右连续 |

深度从上往下数，高度从下往上数，空树的高度可记为 -1。满二叉树是特殊的完全二叉树；完全二叉树允许最后一层右边缺几个节点，但不允许中间有空洞。

## 存储方式

链式存储的节点有 `val`、`left`、`right` 三个字段。完全二叉树还可以用数组按层序存放，下标从 0 开始：父节点 `(i-1)//2`，左孩子 `2i+1`，右孩子 `2i+2`；从 1 开始时依次为 `i//2`、`2i`、`2i+1`。不是完全二叉树时数组中间要留空，浪费空间。

```python title="tree_node.py"
class TreeNode:  # 二叉树节点
    def __init__(self, val=0, left=None, right=None):
        self.val = val
        self.left = left
        self.right = right


root = TreeNode(1)
root.left = TreeNode(2)
root.right = TreeNode(3)
print(root.left.val, root.right.val)   # 2 3
```

```python title="tree_array.py"
# 完全二叉树的数组表示，下标从 0 开始
tree = [1, 2, 3, 4, 5, 6, 7]


def left(i):
    return 2 * i + 1


def right(i):
    return 2 * i + 2


def parent(i):
    return (i - 1) // 2


print(left(0), right(0), parent(3))   # 1 2 1
```

## 递归遍历

前序是「根、左、右」，中序是「左、根、右」，后序是「左、右、根」。三者的代码只差 `out.append` 的位置，都访问每个节点恰好一次：时间 O(n)，递归栈空间 O(h)，h 最坏为 n。

```python title="traversal_recursive.py"
def preorder(root, out):
    if not root:
        return
    out.append(root.val)        # 根
    preorder(root.left, out)    # 左
    preorder(root.right, out)   # 右


def inorder(root, out):
    if not root:
        return
    inorder(root.left, out)
    out.append(root.val)        # 根在中间
    inorder(root.right, out)


def postorder(root, out):
    if not root:
        return
    postorder(root.left, out)
    postorder(root.right, out)
    out.append(root.val)        # 根在最后
```

## 迭代遍历

把递归改写成显式栈：递归的调用栈保存的是「还没处理完的节点」，显式栈做同一件事。前序：弹出就访问，先压右再压左。中序：用 cur 一路向左压栈，弹出时访问再转右。后序：按根、右、左的顺序访问后反转，得到左、右、根。

```python title="traversal_iterative.py"
def preorder_iter(root):
    res, stack = [], [root] if root else []
    while stack:
        node = stack.pop()
        res.append(node.val)
        if node.right:
            stack.append(node.right)     # 先压右，后压左
        if node.left:
            stack.append(node.left)
    return res


def inorder_iter(root):
    res, stack = [], []
    cur = root
    while cur or stack:
        while cur:
            stack.append(cur)
            cur = cur.left
        cur = stack.pop()
        res.append(cur.val)
        cur = cur.right
    return res


def postorder_iter(root):
    if not root:
        return []
    res, stack = [], [root]
    while stack:
        node = stack.pop()
        res.append(node.val)
        if node.left:
            stack.append(node.left)
        if node.right:
            stack.append(node.right)
    return res[::-1]                    # 根-右-左 反转
```

::: tip 递归与显式栈的对应
递归函数里 `dfs(node.left)` 之前的语句在进入左子树前执行；`dfs(node.left)` 返回后执行下一句。把「进入前」和「返回后」两个时机安排好，就得到迭代版前序和中序。
:::

## 层序遍历

层序遍历就是 BFS：用队列把节点按层出队。每轮先记下 `len(q)`，这一层的节点数固定，处理完它们再处理下一层。时间 O(n)，空间 O(n)。

```python title="level_order.py"
from collections import deque


def level_order(root):
    if not root:
        return []
    res = []
    q = deque([root])
    while q:
        level = []
        for _ in range(len(q)):     # 当前层的节点数固定下来
            node = q.popleft()
            level.append(node.val)
            if node.left:
                q.append(node.left)
            if node.right:
                q.append(node.right)
        res.append(level)
    return res
```

## 二叉搜索树

BST 的性质：对任意节点，左子树的所有值都小于它，右子树的所有值都大于它，所以中序遍历得到升序序列。查找、插入、删除平均 O(log n)，最坏 O(n)。删除分三种：没有孩子直接删；只有一个孩子用孩子顶替；有两个孩子就用中序后继（右子树最小节点）的值替换，再递归删掉后继节点。

```python title="bst.py"
def search(root, target):  # 迭代查找
    while root:
        if target == root.val:
            return root
        root = root.left if target < root.val else root.right
    return None


def insert(root, val):  # 递归插入
    if not root:
        return TreeNode(val)
    if val < root.val:
        root.left = insert(root.left, val)
    elif val > root.val:
        root.right = insert(root.right, val)
    return root


def delete(root, val):  # 递归删除
    if not root:
        return None
    if val < root.val:
        root.left = delete(root.left, val)
    elif val > root.val:
        root.right = delete(root.right, val)
    else:
        if not root.left:
            return root.right
        if not root.right:
            return root.left
        succ = root.right
        while succ.left:
            succ = succ.left
        root.val = succ.val
        root.right = delete(root.right, succ.val)
    return root
```

验证 BST 不能只比较父子节点的直接关系，必须带上下界向下传：每个节点都要落在祖先规定的开区间里。

```python title="validate_bst.py"
def is_valid_bst(node, low=float("-inf"), high=float("inf")):
    # 每个节点必须落在祖先传下的开区间内
    if not node:
        return True
    if not low < node.val < high:
        return False
    return (is_valid_bst(node.left, low, node.val)
            and is_valid_bst(node.right, node.val, high))
```

::: warn BST 验证要带上下界
只检查每个节点比左孩子大、比右孩子小是错的：左子树里更深的节点可能越过祖先的范围。把区间 `(low, high)` 一路传下去，才能挡住这种情况。
:::

## 平衡树

普通 BST 在有序数据下会退化成一条链表，树高 n，操作从 O(log n) 变成 O(n)，所以需要平衡。AVL 树要求每个节点左右子树的高度差不超过 1，失衡时用四种旋转修复。红黑树用颜色约束保证从任一节点到叶子的每条路径黑节点数相同：节点红或黑，根是黑，叶子 NIL 是黑，红节点的两个孩子必须黑。两者的查找、插入、删除都是 O(log n)，平衡树本身不再手写代码。

| 失衡类型 | 情形 | 调整 |
| --- | --- | --- |
| LL | 左孩子的左子树过高 | 右旋一次 |
| RR | 右孩子的右子树过高 | 左旋一次 |
| LR | 左孩子的右子树过高 | 先左旋再右旋 |
| RL | 右孩子的左子树过高 | 先右旋再左旋 |

AVL 平衡更严格、查得快，但插入删除的旋转多；红黑树放宽了平衡，增删的旋转少，工程里更常见：C++ 的 `map`、`set`，Java 的 `TreeMap`，Linux 内核的 rbtree 用的都是红黑树。

## 树形 DP

树形 DP 的套路是后序遍历：函数返回子树内的信息，用左右孩子的返回值拼出当前节点的答案。最大深度是 `1 + max(左深, 右深)`；直径是任意两个节点间最长路径的边数，在每个节点处用 `左深 + 右深` 更新全局最大值；最大路径和允许从任意节点起止，孩子返回的负数直接剪成 0；打家劫舍 III 返回 `(选, 不选)` 两个值，选当前节点时孩子不能选。

```python title="tree_dp.py"
def max_depth(root):
    if not root:
        return 0
    return 1 + max(max_depth(root.left), max_depth(root.right))


def diameter(root):
    best = 0

    def depth(node):
        nonlocal best
        if not node:
            return 0
        left = depth(node.left)
        right = depth(node.right)
        best = max(best, left + right)      # 当前节点为拐点
        return 1 + max(left, right)

    depth(root)
    return best


def max_path_sum(root):
    best = float("-inf")

    def gain(node):
        nonlocal best
        if not node:
            return 0
        left = max(gain(node.left), 0)      # 负贡献不要
        right = max(gain(node.right), 0)
        best = max(best, node.val + left + right)
        return node.val + max(left, right)

    gain(root)
    return best
```

```python title="rob_tree.py"
def rob(root):  # 返回选与不选当前节点的最大值
    def dfs(node):
        if not node:
            return 0, 0
        left_take, left_skip = dfs(node.left)
        right_take, right_skip = dfs(node.right)
        take = node.val + left_skip + right_skip
        skip = max(left_take, left_skip) + max(right_take, right_skip)
        return take, skip

    return max(dfs(root))
```

::: key 树形 DP 先想返回值
后序遍历时，每个节点要向父节点交回什么信息，决定了状态怎么设。最大深度返回高度，直径返回高度同时更新全局答案，打家劫舍返回选与不选两个值。把返回值的含义写在函数注释里。
:::

## 最近公共祖先

在普通二叉树里找两节点的最近公共祖先，用后序递归：在左右子树分别找 p、q。两边都找到了，当前节点就是分叉点；当前节点本身是 p 或 q 就直接返回；否则把非空的一边往上交。每个节点访问一次，时间 O(n)，递归栈 O(h)。

```python title="lca.py"
def lowest_common_ancestor(root, p, q):
    if not root or root is p or root is q:
        return root
    left = lowest_common_ancestor(root.left, p, q)
    right = lowest_common_ancestor(root.right, p, q)
    if left and right:        # 两侧各找到一个，当前就是分叉点
        return root
    return left or right
```

## 序列化与反序列化

用前序遍历写序列，节点之间用逗号分隔，空节点写 `#` 当标记，这样树的形状可以唯一还原。反序列化用一个迭代器按同样的前序顺序递归建树：读到 `#` 就返回 None，否则创建节点再递归左右孩子。两种操作都是 O(n) 时间、O(n) 空间。

```python title="codec.py"
def serialize(root):  # 前序序列，空节点用 # 标记
    def dfs(node):
        if not node:
            return ["#"]
        return [str(node.val)] + dfs(node.left) + dfs(node.right)

    return ",".join(dfs(root))


def deserialize(data):
    tokens = iter(data.split(","))

    def build():
        val = next(tokens)
        if val == "#":
            return None
        node = TreeNode(int(val))
        node.left = build()
        node.right = build()
        return node

    return build()
```

## Morris 遍历

Morris 遍历利用空指针做线索，把中序遍历的额外空间降到 O(1)。当前节点 cur 没有左孩子就访问它并向右走；有左孩子则找到左子树最右的节点 pre：若 `pre.right` 为空，让它指向 cur 并进入左子树；若 `pre.right` 已经是 cur，说明左子树走完，拆掉线索、访问 cur、转向右子树。时间 O(n)，空间 O(1)，用过之后必须把线索恢复原样。

```python title="morris_inorder.py"
def morris_inorder(root):
    res = []
    cur = root
    while cur:
        if not cur.left:
            res.append(cur.val)
            cur = cur.right
        else:
            pre = cur.left
            while pre.right and pre.right is not cur:
                pre = pre.right
            if not pre.right:
                pre.right = cur          # 建立临时线索
                cur = cur.left
            else:
                pre.right = None         # 拆掉线索，恢复原树
                res.append(cur.val)
                cur = cur.right
    return res
```

## 常见坑

- **空树与单节点**：所有递归先写 `if not root: return`；单节点的直径是 0，最大路径和是该节点的值。
- **递归深度**：链状树深达 n，Python 默认递归上限约 1000，要改迭代或 `sys.setrecursionlimit`。
- **BST 的重复值**：先约定重复值放哪一侧（如 `<` 进左、`>=` 进右），查找、插入和上下界验证要同一约定。
- **静态的父子比较不够**：验证 BST 必须传上下界，不能只比较父亲两个孩子的值。
- **深度与高度别写反**：深度从根往下数，高度从节点往下数，根的定义不同会影响递推边界。

## 小结

- 树的名字来自度、深度、高度；满二叉树每层满，完全二叉树只允许最后一层缺右侧。
- 完全二叉树用数组存，父与左右孩子的下标关系固定，链式存储则是三个字段。
- 前中后序只差访问根的位置；递归与显式栈一一对应，层序用 BFS 队列。
- BST 的中序是升序，删除有两个孩子的节点用中序后继替换，验证必须传上下界。
- 平衡树防退化：AVL 用四种旋转，红黑树靠颜色和黑高相等，都是 O(log n)。
- 树形 DP 是后序返回信息：最大深度、直径、最大路径和、打家劫舍 III 都是这个套路。
- LCA 用后序递归，序列化用前序加空标记，Morris 遍历用空指针线索做到 O(1) 空间。
- 常见坑：空树、单节点、递归深度、BST 重复值、上下界不传。
