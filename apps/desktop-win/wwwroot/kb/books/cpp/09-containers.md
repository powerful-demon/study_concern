同样存一百万条日志，`std::vector` 的追加通常比 `std::list` 快一个数量级；可一旦要在中间插入元素，`list` 又似乎更合适。真实结论常让人意外：在多数规模下，`vector` 连中间插入都能赢，因为它省掉了逐节点分配和指针追逐。容器的性能差异不在接口，而在底层内存布局。

## 从连续内存到节点

`std::array` 把长度固化在类型里，元素直接嵌在对象内部，没有堆分配。`std::vector` 在堆上拥有一段连续缓冲，容量可以增长。`std::deque` 由若干等长块拼成，两端都能高效插入，代价是访问时多一次间接寻址。`std::list` 是双向链表，每个元素单独分配一个节点并带前后两个指针。`std::forward_list` 是单向链表，只存后继指针，省内存但不支持反向遍历。

| 容器 | 底层结构 | 随机访问 | 内存开销 | 典型场景 |
| --- | --- | --- | --- | --- |
| `array` | 内嵌定长数组 | O(1) | 无 | 编译期已知大小 |
| `vector` | 连续缓冲 | O(1) | 有少量余量 | 默认选择 |
| `deque` | 分段连续块 | O(1) | 每块少量管理开销 | 两端频繁进出 |
| `list` | 双向链表 | 不支持 | 每元素两个指针 | 中间频繁插入且需稳定地址 |
| `forward_list` | 单向链表 | 不支持 | 每元素一个指针 | 只向前遍历的队列 |

| 操作 | `vector` | `deque` | `list` | `forward_list` |
| --- | --- | --- | --- | --- |
| 随机访问 | O(1) | O(1) | O(n) | O(n) |
| 尾部插入 | 均摊 O(1) | 均摊 O(1) | O(1) | 无尾部接口 |
| 头部插入 | O(n) | O(1) | O(1) | O(1) |
| 中间插入 | O(n) | O(n) | O(1) | O(1)，需前驱 |
| 按键查找 | O(n) | O(n) | O(n) | O(n) |

最容易被忽略的是内存局部性。`vector` 插入要挪动元素，但搬移的是相邻字节，CPU 预取器全速工作；`list` 的插入看似 O(1)，却要为新节点分配内存、更新指针，遍历时每次访问都跳到不连续地址。小对象、少数量时，`vector` 的优势往往压过复杂度上的劣势。

## vector 的扩容与预留

`size` 是元素个数，`capacity` 是当前缓冲能容纳的个数。容量不足时 `vector` 会申请更大的缓冲、搬移旧元素、释放旧内存，这是插入变慢的根源。标准只要求新容量大于原容量，实现通常按 1.5 到 2 倍增长：GCC 用 2 倍，MSVC 用 1.5 倍。

```cpp title="vector_capacity.cpp"
#include <iostream>
#include <vector>

int main() {
    std::vector<int> v;
    for (int i = 0; i < 10; ++i) {
        v.push_back(i);
        std::cout << v.size() << '/' << v.capacity()
                  << '\n';
    }
    v.reserve(64);
    std::cout << v.capacity() << '\n';
    v.shrink_to_fit();      // 非强制请求
}
```

`reserve` 把容量至少提到指定值，元素数量不变。已知最终元素个数时，提前 `reserve` 能把多次重新分配压缩成一次。`shrink_to_fit` 是**非强制**请求，实现可以忽略；老代码里的 `std::vector<int>(v).swap(v)` 才是保证收缩的写法，代价是搬一次元素。

### emplace_back 与 push_back

`push_back` 接收一个已经存在的对象，右值时将其移动进容器；`emplace_back` 接收构造参数，直接在容器存储上原地构造，省掉一次中间对象。对不可移动类型、大对象和带多个参数的构造，`emplace` 更直接。

```cpp title="emplace_demo.cpp"
#include <string>
#include <utility>
#include <vector>

struct Entry {
    std::string name;
    int level;
    Entry(std::string n, int l)
        : name(std::move(n)), level(l) {}
};

int main() {
    std::vector<Entry> v;
    v.push_back(Entry("a", 1));   // 临时对象 + 移动
    v.emplace_back("b", 2);       // 原地构造
    return v.size() == 2 ? 0 : 1;
}
```

`emplace` 用圆括号转发实参，显式构造函数同样可用。若容器没来得及 `reserve`，扩容搬移的成本远大于这里省下的一次移动，优先解决扩容才是大头。

### vector<bool> 的代理引用

`std::vector<bool>` 为节省空间做了位压缩，每个元素只占一位。代价是 `v[i]` 不再返回 `bool&`，而返回一个代理对象。取地址、绑定非 const 引用、传给 `bool&` 形参都会失败，多个线程写同一字节里的不同位也不安全。

::: warn 不要把 vector<bool> 当普通容器
需要大量布尔标志时，`std::vector<char>` 或 `std::bitset` 更省心：前者元素是真实字节，可以取地址；后者长度固定，提供位运算接口。两者都不涉及代理引用。
:::

## 关联容器：有序的代价

`std::map` 和 `std::set` 是红黑树，元素按键有序，查找、插入、删除都是 O(log n)。有序的好处是范围查询、有序遍历和 `lower_bound`；代价是节点式分配与额外的父指针、颜色位，内存通常比同规模 `vector` 大两到三倍。

`map` 存 `std::pair<const Key, T>`，`set` 只存键。键一旦插入就不允许修改，否则破坏树序；修改值直接改 `it->second`。`std::multimap` 和 `std::multiset` 允许重复键，树序仍然保持。

自定义类型作键需要可比较：写成员 `operator<`，或在模板参数里传比较器。比较器必须满足严格弱序，尤其不能对同一个元素返回真。下面的例子同时演示两种方式，`ByAbs` 按键的绝对值排序。

```cpp title="map_key.cpp"
#include <cstdlib>
#include <map>
#include <tuple>

struct Point {
    int x, y;
    bool operator<(const Point& rhs) const {
        return std::tie(x, y) < std::tie(rhs.x, rhs.y);
    }
};

struct ByAbs {
    bool operator()(int a, int b) const {
        return std::abs(a) < std::abs(b);
    }
};

int main() {
    std::map<Point, int> m;
    m[{2, 1}] = 1;
    std::map<int, int, ByAbs> n;
    n[-5] = 5;
    n[3] = 3;
    return n.begin()->first == 3 ? 0 : 1;
}
```

### operator[] 的插入副作用

`map::operator[]` 在键不存在时会**默认构造一个值并插入**，然后返回它的引用。本意是查询却改了容器大小，是很多 bug 的来源。只查询用 `find`，只判断存在用 `contains`（C++20）或 `count`，确定存在才取值用 `at`。

```cpp title="map_lookup.cpp"
#include <iostream>
#include <map>
#include <string>

int main() {
    std::map<std::string, int> s{{"alice", 90}};
    int a = s["bob"];             // 插入 bob，值为 0
    auto it = s.find("carol");    // 不插入
    bool has = s.count("bob") > 0;
    std::cout << a << ' ' << has << ' '
              << s.size() << ' ' << s.at("alice") << '\n';
}
```

::: note operator[] 只适合写入
值类型没有默认构造函数时，`operator[]` 无法编译，只能使用 `insert`、`emplace`、`try_emplace`。C++17 的 `try_emplace` 在键已存在时不构造值，`insert_or_assign` 则会覆盖原有值。
:::

### multimap 与 multiset

允许重复键的版本把相同键的元素放在相邻位置，`equal_range` 一次返回这对迭代器。它们没有 `operator[]`，因为一个键对应多个值，取哪个值没有唯一答案。

```cpp title="multimap_demo.cpp"
#include <iostream>
#include <map>
#include <string>

int main() {
    std::multimap<std::string, int> s;
    s.emplace("alice", 90);
    s.emplace("alice", 95);
    s.emplace("bob", 85);
    auto r = s.equal_range("alice");
    for (auto it = r.first; it != r.second; ++it) {
        std::cout << it->second << ' ';
    }
    std::cout << s.count("alice") << '\n';
}
```

## 无序容器：哈希表

`std::unordered_map` 和 `std::unordered_set` 用哈希函数把键映射到桶，平均查找 O(1)；最坏情况下所有键撞进同一个桶，退化为 O(n)。它们不保证遍历顺序，也没有范围有序查询。

设计要点有三条：元素数量可预估时先 `reserve`，否则反复 rehash 会拖慢插入；负载因子由 `max_load_factor` 控制，默认 1.0；自定义键要提供哈希器（`std::hash` 特化或模板参数）以及一致的 `operator==`。散列函数要混合各个字段，避免键只在一个维度上变化。

```cpp title="unordered_map_demo.cpp"
#include <iostream>
#include <string>
#include <unordered_map>

int main() {
    std::unordered_map<std::string, int> m;
    m.max_load_factor(0.7f);
    m.reserve(100);
    for (int i = 0; i < 50; ++i) {
        m["k" + std::to_string(i)] = i;
    }
    std::cout << m.size() << ' ' << m.bucket_count() << '\n';
}
```

## 容器适配器

`std::stack`、`std::queue`、`std::priority_queue` 不是容器，而是基于某个底层容器封装的接口，默认底层容器依次是 `deque`、`deque`、`vector`，都可以换成 `vector` 或 `list`。它们只暴露受限接口，没有迭代器，因为随机遍历多数场景下没有意义。

`priority_queue` 默认是大顶堆，取最大值 O(1)，进出 O(log n)。要小顶堆就传入 `std::greater<>`。它不提供修改或删除任意元素的接口，需要这些操作时，直接用 `std::make_heap`、`std::push_heap`、`std::pop_heap` 配合 `vector`。

```cpp title="adapters_demo.cpp"
#include <functional>
#include <iostream>
#include <queue>
#include <stack>
#include <vector>

int main() {
    std::stack<int> st;
    st.push(1);
    st.push(2);
    std::cout << st.top() << '\n';
    std::priority_queue<int> pq;
    for (int x : {3, 1, 4, 1, 5}) pq.push(x);
    std::cout << pq.top() << '\n';
    std::priority_queue<int, std::vector<int>,
                        std::greater<int>> min_pq;
    min_pq.push(3);
    min_pq.push(1);
    std::cout << min_pq.top() << '\n';
}
```

## 轻量类型：pair、tuple 与 optional

`std::pair` 是两个值的聚合，`std::tuple` 是任意个值的聚合，二者都支持结构化绑定；`std::optional<T>` 表示“可能没有值”，用 `has_value()`、`value_or()` 访问，不涉及堆分配。`optional` 接收值语义，没有被误解引用的风险。`span<T>`（C++20）则是连续内存的轻量**视图**，指针加长度，不拥有数据，可同时接收 `vector`、数组和切片，把只读借用写成 `std::span<const T>` 即可。

```cpp title="span_view.cpp"
#include <span>
#include <vector>

int sum(std::span<const int> data) {
    int total = 0;
    for (int x : data) total += x;
    return total;
}

int main() {
    std::vector<int> v{1, 2, 3};
    return sum(v) == 6 ? 0 : 1;
}
```

## 迭代器失效规则

插删元素会导致某些迭代器、指针、引用失效。表格里的“全部失效”指指向该容器的所有迭代器都不可再用：

| 操作 | `vector` | `deque` | `list` / `map` / `set` | `unordered_*` |
| --- | --- | --- | --- | --- |
| 尾部插入 | 不扩容时仅尾后失效 | 仅尾后失效 | 不失效 | 可能 rehash |
| 中间插入 | 插入点之后失效 | 首尾外全部失效 | 不失效 | 可能 rehash |
| 扩容或 rehash | 全部失效 | 无此问题 | 无此问题 | 全部失效 |
| `erase` | 被删及之后失效 | 首尾外全部失效 | 仅被删的元素 | 仅被删的元素 |

`list`、`map`、`set` 的元素地址稳定，插入删除不影响其他元素；`unordered_*` 的迭代器会因 rehash 失效，但元素的引用和指针不会失效；`vector` 的迭代器最“脆”。`span` 的生命周期由调用者负责，把临时容器的视图存下来会留下悬垂视图。

在循环里删除元素要写对。`erase` 返回被删元素之后的位置，把它接回迭代器，再判断是否继续增。**不要**写成 `for (auto it = v.begin(); it != v.end(); ++it)` 再在循环里 `erase(it)`，会跳过元素甚至解引用失效迭代器。

```cpp title="erase_loop.cpp"
#include <iostream>
#include <map>
#include <vector>

int main() {
    std::vector<int> v{1, 2, 3, 4, 5};
    for (auto it = v.begin(); it != v.end();) {
        if (*it % 2 == 0) it = v.erase(it);
        else ++it;
    }
    std::map<int, int> m{{1, 10}, {2, 20}};
    for (auto it = m.begin(); it != m.end();) {
        if (it->first == 1) it = m.erase(it);
        else ++it;
    }
    std::cout << v.size() << ' ' << m.size() << '\n';
}
```

::: danger 迭代器失效是未定义行为
失效之后继续解引用、自增或比较，都属于未定义行为，可能当场崩溃，也可能在发布版本里静静地读错数据。持有指向元素的指针或引用时同样受上表约束，之后对容器做过插入，就要重新获取。
:::

## 范围 for 的引用与 const 引用

范围 for 展开成一对迭代器的循环。循环变量写 `auto` 会拷贝每个元素，写 `auto&` 得到可修改的引用，写 `const auto&` 得到只读引用。遍历 `vector<std::string>` 这类大元素时，`auto` 的逐元素拷贝成本很高。范围 for 期间对容器做插入或删除会让内部迭代器失效；需要边遍历边删除时，回到上文的 `erase` 循环。

```cpp title="range_for.cpp"
#include <iostream>
#include <string>
#include <vector>

int main() {
    std::vector<std::string> words{"a", "bb", "ccc"};
    for (const auto& w : words) std::cout << w;
    for (auto& w : words) w += '!';
    for (auto w : words) w.clear();   // 拷贝，无效
    std::cout << '\n' << words[0] << '\n';
}
```

## 容器选择决策表

| 需求 | 首选 | 理由 |
| --- | --- | --- |
| 默认存一批元素 | `vector` | 连续内存，缓存友好 |
| 编译期定长 | `array` | 无堆分配，可整体拷贝 |
| 两端频繁进出 | `deque` | 首尾均摊 O(1) |
| 按键查找且需有序 | `map` / `set` | 红黑树，O(log n) 且有序 |
| 按键查找只求快 | `unordered_map` / `unordered_set` | 均摊 O(1) |
| 中间频繁插入且需稳定地址 | `list` | 节点不搬移 |
| 取最大或最小 | `priority_queue` | 堆，出入 O(log n) |
| 只读借用一段连续内存 | `span<T>` | 零拷贝视图 |
| 位标志 | `vector<char>` 或 `bitset` | 避开 `vector<bool>` 代理 |

::: key 选择原则
先想清楚三件事：是否要按顺序访问、是否要按键查找、元素地址是否必须稳定。三问的答案基本唯一确定容器。拿不准时从 `vector` 开始，实测之后再替换，而不是为想象中的性能预先选择 `list`。
:::

## 小结

- 序列容器的差别在内存布局：`vector`、`array`、`deque` 连续或分段连续，`list`、`forward_list` 是节点链接。
- `vector` 默认是最佳起点；已知数量时先 `reserve`，`shrink_to_fit` 只是非强制请求。
- `emplace_back` 原地构造，减少一次临时对象；扩容搬移才是更大的开销来源。
- `map`、`set` 有序且 O(log n)，自定义键需要 `operator<` 或比较器，并满足严格弱序。
- `unordered_map`、`unordered_set` 均摊 O(1)，预知规模时用 `reserve`，注意最坏 O(n) 与 rehash。
- `map::operator[]` 会插入不存在的键，查询一律用 `find`、`count` 或 `at`。
- 容器适配器封装底层容器，接口受限，没有迭代器；`priority_queue` 默认大顶堆。
- 迭代器失效由容器类型和操作决定，循环中删除用 `erase` 返回值；`vector<bool>` 的元素是代理。
