从一万条订单里挑出金额大于 500 的，按时间排序，取前十条，再映射成报表行。手写三层循环要三十行，拼错一个下标就崩溃，还很难看出意图。标准算法把这些循环拆成积木：查找、排序、变换、汇总各自独立，用迭代器串起来，用 Lambda 描述每一步的规则。理解迭代器的能力和彼此约定，是读懂这套积木的前提。

## 迭代器：容器与算法的契约

算法只接收一对迭代器，既不知道容器类型，也不关心里面存了什么。它只需要知道迭代器能做什么：能不能后移、能不能回头、能不能一次跳 n 步、能不能比较大小。这种能力分级就是迭代器类别，算法据此选择实现，容器据此选择能用的算法。

| 类别 | 能力 | 代表 | 典型算法 |
| --- | --- | --- | --- |
| 输入 | 只读、单遍 | `istream_iterator` | `find` |
| 输出 | 只写、单遍 | `back_inserter` | `copy` |
| 前向 | 多遍、只增 | `forward_list` | `replace` |
| 双向 | 可后退 | `list`、`map`、`set` | `reverse` |
| 随机访问 | 可加整数、可比较 | `vector`、`deque` | `sort` |
| 连续 | 随机访问且内存连续 | `vector`、`array`、`span` | 取 `data()` |

类别可以用 `std::iterator_traits` 在编译期检查，下面两个断言说明 `vector` 是随机访问迭代器，`list` 是双向迭代器。

```cpp title="iterator_traits.cpp"
#include <iterator>
#include <list>
#include <type_traits>
#include <vector>

static_assert(std::is_same_v<
    std::iterator_traits<
        std::vector<int>::iterator>::iterator_category,
    std::random_access_iterator_tag>);

static_assert(std::is_same_v<
    std::iterator_traits<
        std::list<int>::iterator>::iterator_category,
    std::bidirectional_iterator_tag>);

int main() {
    std::vector<int> v{1, 2, 3};
    auto it = std::next(v.begin(), 2);
    return *it == 3 ? 0 : 1;
}
```

`std::next` 和 `std::distance` 在随机访问迭代器上是 O(1)，在链表上要一步步走。因此 `std::sort` 要求随机访问迭代器，`std::list` 不能直接排序，它有成员函数 `sort`；`std::find` 只要求输入迭代器，链表也能用。写泛型函数时，用 `std::distance` 求距离，而不是假定迭代器相减可用。

## 查找：线性与二分

找不到时返回 `end()`，这是查找类算法的统一约定。`find` 用相等比较，`find_if` 用谓词，`count` 数出现次数，`count_if` 数满足谓词的元素。四者都是 O(n)，适合无序数据；需要逐个执行副作用的场景用 `std::for_each`，它把每个元素依次交给函数对象。

```cpp title="find_count.cpp"
#include <algorithm>
#include <iostream>
#include <vector>

int main() {
    std::vector<int> v{3, 1, 4, 1, 5, 9};
    auto it = std::find(v.begin(), v.end(), 5);
    std::cout << (it - v.begin()) << '\n';
    std::cout << std::count(v.begin(), v.end(), 1) << '\n';
    auto is_big = [](int x) { return x > 4; };
    auto first = std::find_if(v.begin(), v.end(), is_big);
    std::cout << (first != v.end() ? *first : -1) << '\n';
    std::cout << std::count_if(v.begin(), v.end(), is_big);
    std::cout << '\n';
}
```

数据已经排序时，用二分家族的 O(log n)。`binary_search` 只回答是否存在；`lower_bound` 找第一个不小于给定值的元素，`upper_bound` 找第一个大于给定值的元素。两者之差正好是相等元素的数量，`equal_range` 一次返回这对位置。

```cpp title="ordered_search.cpp"
#include <algorithm>
#include <iostream>
#include <vector>

int main() {
    std::vector<int> v{1, 3, 3, 3, 7, 9};
    bool has = std::binary_search(v.begin(), v.end(), 7);
    auto lo = std::lower_bound(v.begin(), v.end(), 3);
    auto hi = std::upper_bound(v.begin(), v.end(), 3);
    std::cout << has << ' ' << (lo - v.begin()) << ' '
              << (hi - v.begin()) << '\n';
}
```

## 排序、分区与只要前几个

`std::sort` 是内省排序，平均 O(n log n)，最坏也有保证，且不稳定。需要保持等价元素的相对次序时用 `std::stable_sort`，代价通常是额外的 O(n) 内存。只要前 k 个用 `partial_sort`；只要求第 k 个位置上是正确元素，用 `nth_element`，平均 O(n)。

```cpp title="sorting.cpp"
#include <algorithm>
#include <iostream>
#include <vector>

int main() {
    std::vector<int> v{5, 2, 9, 1, 7, 4};
    std::sort(v.begin(), v.end());
    std::nth_element(v.begin(), v.begin() + 3, v.end());
    std::cout << v[3] << '\n';
    auto mid = std::partition(
        v.begin(), v.end(), [](int x) { return x % 2 == 0; });
    std::cout << *mid << '\n';
    std::stable_sort(v.begin(), v.end(),
                     [](int a, int b) { return a > b; });
    std::cout << v[0] << '\n';
}
```

`partition` 把满足谓词的元素放到前面，返回第二段的起点。调用后两段内部分别有序吗？不保证，它只负责分类。对分组内部也有要求时，用 `stable_partition` 或先分区再排序。

::: warn sort 只接受随机访问迭代器
`std::sort`、`partial_sort`、`nth_element` 都要求随机访问迭代器，传 `list` 或 `forward_list` 的迭代器无法编译。`list::sort` 是成员函数，`forward_list` 也有自己的 `sort`。C++20 的 `std::ranges::sort` 同样只要求随机访问范围，有范围检查版本但不会为链表破例。
:::

## 变换与删除：erase-remove 惯用法

`std::remove` 和 `std::remove_if` **不删除元素**，也不改变容器大小。它们把不需要删除的元素向前搬，覆盖掉被删的位置，返回新的逻辑结尾；旧结尾到新结尾之间的元素处于有效但未指定的状态。要真正删掉，必须再调用容器的 `erase`。算法只操作迭代器，不知道容器的 `end()` 在哪，这是分隔职责的设计结果。

```cpp title="remove_erase.cpp"
#include <algorithm>
#include <iostream>
#include <iterator>
#include <vector>

int main() {
    std::vector<int> v{1, 2, 3, 4, 5, 6};
    auto last = std::remove(v.begin(), v.end(), 3);
    std::cout << v.size() << ' ' << (last - v.begin()) << '\n';
    v.erase(last, v.end());

    auto even = [](int x) { return x % 2 == 0; };
    v.erase(std::remove_if(v.begin(), v.end(), even), v.end());

    std::vector<int> dst;
    std::copy_if(v.begin(), v.end(), std::back_inserter(dst),
                 [](int x) { return x > 1; });
    std::cout << v.size() << ' ' << dst.size() << '\n';
}
```

改写元素的算法同样只写入已有区间：`transform` 把每个输入映射成一个输出并写入目标迭代器，`copy` 原样复制，`copy_if` 复制满足条件的元素。目标区间要提前准备好空间，或者传入 `back_inserter` 让容器自己增长。`unique` 只去掉**相邻**重复，完全去重要先排序再 `unique`，最后照样接上 `erase`。C++20 提供了容器级的 `std::erase` 和 `std::erase_if`，`erase_if(v, pred)` 一步完成“删加擦”。

::: note 为什么 remove 之后必须 erase
`std::remove` 只返回新结尾，容器自己的 `size` 不变。只写 `std::remove(...)` 而不接 `erase`，元素数量不变，末尾还留着已经失效的旧值。这是语言里最容易遗漏的配对操作之一，所以惯用法被固定成 `v.erase(std::remove(...), v.end())`。
:::

## 数值算法

`std::accumulate` 是确定性左折叠，返回类型由初始值决定；`std::reduce`（C++17）允许重排结合顺序，可以配合并行执行策略。两者都不做类型提升，初始值写 `0` 时整数溢出就是真的溢出。`std::iota` 往区间里填连续递增的值，`std::inner_product` 计算点积。

```cpp title="numeric_demo.cpp"
#include <functional>
#include <iostream>
#include <numeric>
#include <vector>

int main() {
    std::vector<int> v(10);
    std::iota(v.begin(), v.end(), 1);
    int sum = std::accumulate(v.begin(), v.end(), 0);
    int dot = std::inner_product(v.begin(), v.begin() + 3,
                                 v.begin() + 1, 0);
    int prod = std::reduce(v.begin(), v.end(), 1,
                           std::multiplies<int>{});
    std::cout << sum << ' ' << dot << ' ' << prod << '\n';
}
```

## Lambda：捕获、可变与泛型

Lambda 是匿名函数对象，`std::greater<>`、`std::less<>`、`std::plus<>` 是标准库预置的函数对象。无状态的函数对象通常被内联优化掉，没有调用开销；`greater<>` 的模板参数留空是 C++14 的透明比较器，让 `set`、`map` 在异质查找时不必先把参数转成键类型。

Lambda 由捕获列表、参数列表、返回类型和函数体组成，编译后是一个重载了 `operator()` 的类。捕获决定它能看到哪些外部变量，以及这些变量是拷贝还是引用。

| 写法 | 含义 | 注意 |
| --- | --- | --- |
| `[]` | 不捕获 | 只能用全局、静态变量 |
| `[=]` | 按值捕获用到的外层变量 | 拷贝是只读的，除非 `mutable` |
| `[&]` | 按引用捕获用到的外层变量 | 生命周期由外部决定 |
| `[x]` | 只按值捕获 x | 独立副本 |
| `[&x]` | 只按引用捕获 x | 可修改原变量 |
| `[=, &x]` | 默认按值，x 按引用 | 混合捕获 |

```cpp title="lambda_capture.cpp"
#include <algorithm>
#include <iostream>
#include <vector>

int main() {
    int limit = 10;
    std::vector<int> v{3, 12, 7, 20, 5};
    auto by_value = [limit](int x) { return x < limit; };
    auto by_ref = [&limit](int x) { return x < limit; };
    limit = 4;
    int n1 = std::count_if(v.begin(), v.end(), by_value);
    int n2 = std::count_if(v.begin(), v.end(), by_ref);
    std::cout << n1 << ' ' << n2 << '\n';
}
```

按值捕获的副本默认是 const，修改它要加 `mutable`；加 `mutable` 不会影响原变量，只是让 Lambda 自身的成员可写。

```cpp title="lambda_mutable.cpp"
#include <iostream>

int main() {
    int base = 10;
    auto next = [base](int x) mutable { return base++ + x; };
    std::cout << next(0) << ' ' << next(0) << '\n';
    std::cout << base << '\n';   // 原变量未变
}
```

参数写成 `auto` 就是泛型 Lambda，调用时按实参类型实例化。配合 `constexpr`，Lambda 还能在编译期求值；C++20 进一步允许模板参数列表形式的 Lambda。

```cpp title="generic_lambda.cpp"
#include <iostream>
#include <string>

int main() {
    auto add = [](auto a, auto b) { return a + b; };
    std::cout << add(1, 2) << ' ' << add(std::string("a"), "b")
              << '\n';

    auto square = [](int x) constexpr { return x * x; };
    constexpr int s = square(9);
    static_assert(s == 81);
    std::cout << s << '\n';
}
```

::: warn 悬垂的 Lambda
按引用捕获的 Lambda 如果比被捕获的变量活得更久，调用时就是悬垂引用。返回 Lambda、把它存进容器、传给异步任务之前，确认它用不到的变量没有被按引用捕获；`[=]` 捕获 `this` 后在对象销毁后再调用同样危险。C++20 起可用 `[=, this]` 显式说明捕获指针。
:::

## std::function 的类型擦除成本

`std::function` 能装下 Lambda、函数指针、函数对象，代价是类型擦除。模板算法看到 Lambda 的具体类型，能把调用内联；`std::function` 只能通过虚函数或函数指针间接调用，而且捕获数据较大时还会分配堆内存。热路径里不要用它包装 Lambda。

```cpp title="function_cost.cpp"
#include <chrono>
#include <functional>
#include <iostream>
#include <vector>

int main() {
    std::vector<int> v(1000000, 3);
    auto lambda = [](int x) { return x * 2; };
    std::function<int(int)> f = lambda;
    long long a = 0, b = 0;
    auto t0 = std::chrono::steady_clock::now();
    for (int x : v) a += lambda(x);
    for (int x : v) b += f(x);
    auto ms = std::chrono::duration_cast<
        std::chrono::milliseconds>(
        std::chrono::steady_clock::now() - t0).count();
    std::cout << a << ' ' << b << ' ' << ms << '\n';
}
```

需要存起来再调用、接口签名固定时才用 `std::function`。只移动的 Lambda 可以放进 C++23 的 `std::move_only_function`；想零成本，就把算法写成模板，直接接收可调用对象。

## C++20 ranges

ranges 把“首尾迭代器对”包装成范围，算法写成 `ranges::sort(v)` 即可。真正的变化是视图：`views::filter`、`views::transform`、`views::take` 都是惰性适配器，组合链上不创建中间容器，元素只在最终遍历时逐个经过各层规则。

```cpp title="ranges_demo.cpp"
#include <algorithm>
#include <iostream>
#include <ranges>
#include <vector>

int main() {
    std::vector<int> v{1, 2, 3, 4, 5, 6, 7, 8};
    auto evens = v
        | std::views::filter([](int x) { return x % 2 == 0; })
        | std::views::transform([](int x) { return x * x; })
        | std::views::take(3);
    for (int x : evens) std::cout << x << ' ';
    std::cout << '\n';
    std::vector<int> w{3, 1, 2};
    std::ranges::sort(w);
    std::cout << w[0] << '\n';
}
```

视图**不拥有数据**，它持有底层范围的引用。把 `evens` 保存到 `v` 销毁之后再用就是悬垂；需要物化结果时用 `std::ranges::to<std::vector<int>>()`（C++23）或手动 `copy`。

::: tip 惰性求值是双刃剑
管道只在遍历时计算，`take(10)` 处理一百万个元素时收益巨大；反过来，同一视图遍历两次就会计算两次。需要多次使用时先物化成容器，或者在管道末尾接上物化操作。
:::

## 算法还是手写循环

标准算法的价值有三层：意图更清楚（`find_if` 一眼看出是找第一个满足条件的元素）、正确性更有保障（迭代器失效、越界等细节由库处理）、性能通常不差（经过充分测试，还能被编译器内联）。手写循环的优势是能一次扫描同时做几件事，或者逻辑复杂到算法表达不清。

| 需求 | 算法 | 复杂度 |
| --- | --- | --- |
| 无序查找 | `find`、`find_if` | O(n) |
| 有序查找 | `binary_search`、`lower_bound` | O(log n) |
| 全排序 | `sort`、`stable_sort` | O(n log n) |
| 只要前 k 个 | `partial_sort`、`nth_element` | O(n log k) 或 O(n) |
| 删除元素 | `remove` 加 `erase` | O(n) |
| 汇总 | `accumulate`、`reduce` | O(n) |
| 分组筛选 | `partition` | O(n) |

需要索引参与、同时维护多个结果、或者算法组合后要额外扫描多次时，手写循环更合适。判断标准是：算法的写法能否用一句话说清意图，且没有比手写多做一倍的遍历。

## 小结

- 迭代器类别决定算法能否使用：输入、输出、前向、双向、随机访问，C++20 增加连续类别。
- `sort`、`partial_sort`、`nth_element` 需要随机访问迭代器，链表用各自的成员 `sort`。
- 有序数据用二分查找，`lower_bound` 与 `upper_bound` 共同界定相等区间。
- `remove`、`remove_if` 不删元素，必须接 `erase`；`unique` 只处理相邻重复。
- `accumulate` 是确定性折叠，`reduce` 允许重排；`iota` 负责填充连续值。
- Lambda 的捕获方式决定可见范围与生命周期，泛型 Lambda 和 `constexpr` Lambda 让算法更灵活。
- `std::function` 有类型擦除开销，热路径用模板或 Lambda 直接传参。
- ranges 的视图惰性、不拥有数据，用管道组合；需要复用或保存时先物化。
