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

深度从上往下数，高度从下往上数，空树的高度可记为 -1。满二叉树是特殊的完全二叉树；完全二叉树只允许最后一层右边缺节点，中间不能有空洞。

## 存储方式

链式节点含 `val`、`left`、`right`，由 `malloc` 分配、专用函数释放。完全二叉树也可按层序存进数组，下标从 0 开始：父 `(i-1)/2`、左 `2i+1`、右 `2i+2`；从 1 开始时为 `i/2`、`2i`、`2i+1`。非完全二叉树用数组会留空洞，浪费空间。

```c title="tree_node.c"
#include <stdlib.h>

typedef struct TreeNode {
    int val;
    struct TreeNode *left;
    struct TreeNode *right;
} TreeNode;

TreeNode *tree_new(int val, TreeNode *left, TreeNode *right) {
    TreeNode *n = malloc(sizeof *n);
    if (!n) return NULL;
    n->val = val;
    n->left = left;
    n->right = right;
    return n;
}

void tree_free(TreeNode *t) {
    if (!t) return;
    tree_free(t->left);
    tree_free(t->right);
    free(t);
}
```

## 递归遍历

前序是「根、左、右」，中序是「左、根、右」，后序是「左、右、根」。三者的代码只差写答案的位置，每个节点恰好访问一次：时间 O(n)，递归栈 O(h)，h 最坏为 n。

```c title="traversal_recursive.c"
#include <stddef.h>

typedef struct TreeNode {
    int val;
    struct TreeNode *left;
    struct TreeNode *right;
} TreeNode;

int preorder(const TreeNode *t, int *out, int i) {
    if (!t) return i;
    out[i++] = t->val;
    i = preorder(t->left, out, i);
    return preorder(t->right, out, i);
}

int inorder(const TreeNode *t, int *out, int i) {
    if (!t) return i;
    i = inorder(t->left, out, i);
    out[i++] = t->val;
    return inorder(t->right, out, i);
}

int postorder(const TreeNode *t, int *out, int i) {
    if (!t) return i;
    i = postorder(t->left, out, i);
    i = postorder(t->right, out, i);
    out[i++] = t->val;
    return i;
}
```

## 迭代遍历

把递归改写成显式栈：调用栈保存的正是「还没处理完的节点」。前序弹出就访问，先压右再压左；中序用 cur 一路向左压栈，弹出时访问再右转；后序按根、右、左访问再反转。用 `malloc` 的指针数组当栈。

```c title="traversal_iterative.c"
#include <stdlib.h>

typedef struct TreeNode {
    int val;
    struct TreeNode *left;
    struct TreeNode *right;
} TreeNode;

int preorder_iter(const TreeNode *root, int *out, int n) {
    const TreeNode **st = malloc((size_t)n * sizeof *st);
    if (!st) return 0;
    int top = 0, k = 0;
    if (root) st[top++] = root;
    while (top > 0) {
        const TreeNode *cur = st[--top];
        out[k++] = cur->val;
        if (cur->right) st[top++] = cur->right;
        if (cur->left) st[top++] = cur->left;
    }
    free(st);
    return k;
}

int inorder_iter(const TreeNode *root, int *out, int n) {
    const TreeNode **st = malloc((size_t)n * sizeof *st);
    if (!st) return 0;
    const TreeNode *cur = root;
    int top = 0, k = 0;
    while (cur || top > 0) {
        while (cur) {
            st[top++] = cur;
            cur = cur->left;
        }
        cur = st[--top];
        out[k++] = cur->val;
        cur = cur->right;
    }
    free(st);
    return k;
}

int postorder_iter(const TreeNode *root, int *out, int n) {
    const TreeNode **st = malloc((size_t)n * sizeof *st);
    if (!st) return 0;
    int top = 0, k = 0;
    if (root) st[top++] = root;
    while (top > 0) {
        const TreeNode *cur = st[--top];
        out[k++] = cur->val;
        if (cur->left) st[top++] = cur->left;
        if (cur->right) st[top++] = cur->right;
    }
    for (int i = 0, j = k - 1; i < j; i++, j--) {
        int tmp = out[i];
        out[i] = out[j];
        out[j] = tmp;
    }
    free(st);
    return k;
}
```

::: tip 递归与显式栈的对应
递归函数里 `dfs(node.left)` 之前的语句在进入左子树前执行；`dfs(node.left)` 返回后执行下一句。安排好「进入前」和「返回后」两个时机就是迭代版。
:::

## 层序遍历

层序遍历就是 BFS：用队列把节点按层出队。C 里用数组模拟队列，head 与 tail 两个下标，队列数组由调用方传入（长度至少为节点数 n）；每轮先记下 `tail - head`，这一层节点数固定，处理完再处理下一层。时间 O(n)，空间 O(n)。

```c title="level_order.c"
typedef struct TreeNode {
    int val;
    struct TreeNode *left;
    struct TreeNode *right;
} TreeNode;

void level_order(const TreeNode *root, int *out, const TreeNode **q) {
    int head = 0, tail = 0, k = 0;
    if (root) q[tail++] = root;
    while (head < tail) {
        int cnt = tail - head;
        for (int i = 0; i < cnt; i++) {
            const TreeNode *cur = q[head++];
            out[k++] = cur->val;
            if (cur->left) q[tail++] = cur->left;
            if (cur->right) q[tail++] = cur->right;
        }
    }
}
```

## 二叉搜索树

BST 的性质：左子树所有值都小于节点，右子树所有值都大于节点，中序遍历得到升序序列。查找、插入、删除平均 O(log n)，最坏 O(n)。删除分三种：无孩子直接删；只有一个孩子用孩子顶替；有两个孩子用中序后继（右子树最小节点）替换值，再递归删掉后继。C 的实现还要负责每个节点的 `free`。

```c title="bst.c"
#include <stdlib.h>

typedef struct TreeNode {
    int val;
    struct TreeNode *left;
    struct TreeNode *right;
} TreeNode;

const TreeNode *bst_search(const TreeNode *root, int target) {
    while (root) {
        if (target == root->val) return root;
        root = target < root->val ? root->left : root->right;
    }
    return NULL;
}

TreeNode *bst_insert(TreeNode *root, int val) {
    TreeNode *n = malloc(sizeof *n);
    if (!n) return root;
    n->val = val;
    n->left = n->right = NULL;
    if (!root) return n;
    TreeNode *cur = root, *parent = NULL;
    while (cur) {
        parent = cur;
        if (val < cur->val) cur = cur->left;
        else if (val > cur->val) cur = cur->right;
        else { free(n); return root; }
    }
    if (val < parent->val) parent->left = n;
    else parent->right = n;
    return root;
}

TreeNode *bst_delete(TreeNode *root, int val) {
    if (!root) return NULL;
    if (val < root->val) {
        root->left = bst_delete(root->left, val);
    } else if (val > root->val) {
        root->right = bst_delete(root->right, val);
    } else {
        if (!root->left) {
            TreeNode *right = root->right;
            free(root);
            return right;
        }
        if (!root->right) {
            TreeNode *left = root->left;
            free(root);
            return left;
        }
        TreeNode *succ = root->right;
        while (succ->left) succ = succ->left;
        root->val = succ->val;
        root->right = bst_delete(root->right, succ->val);
    }
    return root;
}
```

验证 BST 必须带上下界向下传：每个节点都要落在祖先规定的开区间里。C 里用 `long long` 的 `LLONG_MIN` 与 `LLONG_MAX` 作初始边界，调用写 `is_valid_bst(root, LLONG_MIN, LLONG_MAX)`，避免 `int` 极值误判。

```c title="validate_bst.c"
#include <stdbool.h>
#include <limits.h>

typedef struct TreeNode {
    int val;
    struct TreeNode *left;
    struct TreeNode *right;
} TreeNode;

bool is_valid_bst(const TreeNode *t, long long low, long long high) {
    if (!t) return true;
    if (t->val <= low || t->val >= high) return false;
    return is_valid_bst(t->left, low, t->val) &&
           is_valid_bst(t->right, t->val, high);
}
```

::: warn BST 验证要带上下界
只检查节点比左孩子大、比右孩子小是错的：左子树里更深的节点可能越过祖先的范围。把区间 `(low, high)` 一路传下去才能挡住。
:::

## 平衡树

普通 BST 在有序数据下会退化成链表，树高 n，操作从 O(log n) 变成 O(n)。AVL 树要求每个节点左右子树高度差不超过 1，失衡时用四种旋转修复。红黑树用颜色约束保证从任一节点到叶子的每条路径黑节点数相同：根和叶子 NIL 是黑，红节点的两个孩子必须黑。两者的查找、插入、删除都是 O(log n)，C 标准库没有树容器。

| 失衡类型 | 情形 | 调整 |
| --- | --- | --- |
| LL | 左孩子的左子树过高 | 右旋一次 |
| RR | 右孩子的右子树过高 | 左旋一次 |
| LR | 左孩子的右子树过高 | 先左旋再右旋 |
| RL | 右孩子的左子树过高 | 先右旋再左旋 |

AVL 平衡更严格、查得快，但插入删除的旋转多；红黑树放宽了平衡，增删的旋转少，工程里更常见：C++ 的 `map`、`set`，Java 的 `TreeMap`，Linux 内核的 rbtree 用的都是红黑树。

## 树形 DP

树形 DP 的套路是后序遍历：函数返回子树信息，用左右孩子的结果拼出当前答案。最大深度是 `1 + max(左深, 右深)`；直径是任意两节点间最长路径的边数，在每个节点处用 `左深 + 右深` 更新全局最大值；最大路径和允许从任意节点起止，孩子返回的负数直接剪成 0；打家劫舍 III 返回选与不选两个值，选当前节点时孩子不能选。C 没有 `nonlocal`，用 `int *best` 带回全局最优，调用前初始化为 0 或 `INT_MIN`。

```c title="tree_dp.c"
typedef struct TreeNode {
    int val;
    struct TreeNode *left;
    struct TreeNode *right;
} TreeNode;

int max_depth(const TreeNode *t) {
    if (!t) return 0;
    int l = max_depth(t->left);
    int r = max_depth(t->right);
    return 1 + (l > r ? l : r);
}

int diameter_dfs(const TreeNode *t, int *best) {
    if (!t) return 0;
    int l = diameter_dfs(t->left, best);
    int r = diameter_dfs(t->right, best);
    if (l + r > *best) *best = l + r;
    return 1 + (l > r ? l : r);
}

int gain(const TreeNode *t, int *best) {
    if (!t) return 0;
    int l = gain(t->left, best);
    int r = gain(t->right, best);
    if (l < 0) l = 0;
    if (r < 0) r = 0;
    if (t->val + l + r > *best) *best = t->val + l + r;
    return t->val + (l > r ? l : r);
}
```

```c title="rob_tree.c"
typedef struct TreeNode {
    int val;
    struct TreeNode *left;
    struct TreeNode *right;
} TreeNode;

typedef struct {
    int take;
    int skip;
} Rob;

Rob rob_dfs(const TreeNode *t) {
    if (!t) return (Rob){0, 0};
    Rob l = rob_dfs(t->left);
    Rob r = rob_dfs(t->right);
    int take = t->val + l.skip + r.skip;
    int skip = (l.take > l.skip ? l.take : l.skip)
             + (r.take > r.skip ? r.take : r.skip);
    return (Rob){take, skip};
}

int rob(const TreeNode *root) {
    Rob res = rob_dfs(root);
    return res.take > res.skip ? res.take : res.skip;
}
```

::: key 树形 DP 先想返回值
后序遍历时，每个节点要向父节点交回什么信息，决定了状态怎么设。把返回值的含义写在函数注释里。
:::

## 最近公共祖先

找两节点的最近公共祖先用后序递归：在左右子树分别找 p、q。两侧都找到就是分叉点；当前节点本身是 p 或 q 就直接返回；否则把非空的一边往上交。C 里比较节点指针（地址），不是 `val`。时间 O(n)，递归栈 O(h)。

```c title="lca.c"
#include <stddef.h>

typedef struct TreeNode {
    int val;
    struct TreeNode *left;
    struct TreeNode *right;
} TreeNode;

const TreeNode *lca(const TreeNode *root, const TreeNode *p,
                    const TreeNode *q) {
    if (!root || root == p || root == q) return root;
    const TreeNode *left = lca(root->left, p, q);
    const TreeNode *right = lca(root->right, p, q);
    if (left && right) return root;
    return left ? left : right;
}
```

## 序列化与反序列化

用前序遍历写序列，节点间用逗号分隔，空节点写 `#` 标记，树的形状可以唯一还原。C 里用 `sprintf` 往调用方给的缓冲区写，序列化返回写完的位置，调用方补 `\0`；反序列化用 `strtol` 和游标按前序递归建树，游标地址作参数。两种操作都是 O(n) 时间、O(n) 空间；缓冲区由调用方保证足够大（n 个节点约 `12n+2` 字节）。

```c title="codec.c"
#include <stdio.h>
#include <stdlib.h>

typedef struct TreeNode {
    int val;
    struct TreeNode *left;
    struct TreeNode *right;
} TreeNode;

char *serialize(const TreeNode *t, char *p) {
    if (!t) return p + sprintf(p, "#,");
    p += sprintf(p, "%d,", t->val);
    p = serialize(t->left, p);
    return serialize(t->right, p);
}

TreeNode *deserialize(char **p) {
    if (**p == '#') {
        *p += 2;
        return NULL;
    }
    char *end;
    int v = (int)strtol(*p, &end, 10);
    *p = end + 1;
    TreeNode *n = malloc(sizeof *n);
    if (!n) return NULL;
    n->val = v;
    n->left = deserialize(p);
    n->right = deserialize(p);
    return n;
}
```

## Morris 遍历

Morris 遍历利用空指针做线索，把中序遍历空间降到 O(1)，时间 O(n)。cur 没有左孩子就访问并右移；有左孩子则找到左子树最右的 pre：`pre.right` 为空就指向 cur 并进入左子树；已指向 cur 说明左子树走完，拆掉线索、访问 cur、转向右。线索必须恢复原样。

```c title="morris_inorder.c"
#include <stddef.h>

typedef struct TreeNode {
    int val;
    struct TreeNode *left;
    struct TreeNode *right;
} TreeNode;

int morris_inorder(TreeNode *root, int *out) {
    TreeNode *cur = root;
    int k = 0;
    while (cur) {
        if (!cur->left) {
            out[k++] = cur->val;
            cur = cur->right;
        } else {
            TreeNode *pre = cur->left;
            while (pre->right && pre->right != cur) {
                pre = pre->right;
            }
            if (!pre->right) {
                pre->right = cur;
                cur = cur->left;
            } else {
                pre->right = NULL;
                out[k++] = cur->val;
                cur = cur->right;
            }
        }
    }
    return k;
}
```

## 常见坑

- **空树与空指针**：所有递归先写 `if (!t) return`，`tree_free(NULL)` 应安全返回；解引用前判空，每次 `malloc` 都检查返回值。单节点直径是 0，最大路径和是该节点的值。
- **递归深度**：链状树深达 n，C 栈空间有限，深度上万可能溢出；改成显式栈或减小栈帧。
- **节点释放**：删除或销毁前先保存孩子指针再 `free`，别在返回父节点后访问已释放的节点。
- **BST 的重复值**：先约定重复值放哪一侧（如 `<` 进左、`>=` 进右），查找、插入与验证用同一约定。
- **深度与高度别写反**：深度从根往下数，高度从节点往下数，两个变量别混用。

## 小结

- 满二叉树每层满，完全二叉树只允许最后一层右侧缺节点；深度自上而下，高度自下而上。
- 完全二叉树用数组存时父 `(i-1)/2`、左 `2i+1`、右 `2i+2`；链式节点用 `malloc` 建、`free` 销毁。
- 三序遍历只差访问根的位置，递归与显式栈对应，层序用数组队列。
- BST 的中序是升序，删除有两个孩子的节点用中序后继替换，验证必须传上下界。
- 平衡树防退化：AVL 用四种旋转，红黑树靠颜色约束，操作都是 O(log n)。
- 树形 DP 是后序返回信息：最大深度、直径、最大路径和、打家劫舍 III 同理。
- LCA 用后序递归，序列化用前序加空标记，Morris 遍历用空指针线索做到 O(1) 空间。
- 常见坑：空指针、递归深度、节点释放、BST 重复值、上下界。
