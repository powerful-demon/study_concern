这一章用来查漏补缺：类型与转换、容器选择、算法、智能指针、并发、标准版本对照、编译命令。写代码时能直接对照。

## 类型与转换

| 需求 | 写法 |
| --- | --- |
| 固定宽度整数 | `std::int32_t`、`std::int64_t` |
| 无符号大小 | `std::size_t` |
| 编译期常量 | `constexpr` |
| 编译期断言 | `static_assert(cond, "msg")` |
| 数值转换 | `static_cast<double>(i)` |
| 安全向下转换 | `dynamic_cast<Derived*>(p)` |
| 结构化绑定 | `auto [a, b] = pair;` |
| 最大最小值 | `std::clamp`, `std::min`, `std::max` |

```cpp title="常用类型别名"
#include <cstdint>
#include <string>

using Id = std::int64_t;
using Byte = std::uint8_t;
using Name = std::string;

constexpr int kMaxRetry = 3;
```

## 容器选择

| 需求 | 容器 | 复杂度 |
| --- | --- | --- |
| 随机访问、尾部增删 | `std::vector` | 访问 O(1)，尾部 O(1) 均摊 |
| 两端增删 | `std::deque` | 两端 O(1) |
| 频繁中间插入删除 | `std::list` | 插入 O(1)，访问 O(n) |
| 固定大小 | `std::array` | 栈上、零开销 |
| 有序键值 | `std::map` | 查找 O(log n) |
| 无序键值、O(1) 查找 | `std::unordered_map` | 平均 O(1) |
| 有序唯一元素 | `std::set` | O(log n) |
| 无序唯一元素 | `std::unordered_set` | 平均 O(1) |
| 栈 / 队列 / 堆 | `std::stack` / `queue` / `priority_queue` | 适配器 |

```cpp title="vector 的常用操作"
#include <algorithm>
#include <vector>

std::vector<int> v;
v.reserve(100);              // 预留容量，避免多次扩容
v.push_back(1);
v.emplace_back(2);           // 原地构造

v.pop_back();
v.erase(v.begin());          // O(n)
v.clear();

auto it = std::find(v.begin(), v.end(), 2);
if (it != v.end()) v.erase(it);
```

::: tip 默认用 `vector`
90% 的场景 `vector` 都是最优或接近最优。需要「按 key 查」才用 `unordered_map` / `map`；需要「频繁中间插入」才用 `list`，而且要先测。
:::

## 算法速查

```cpp title="常用算法"
#include <algorithm>
#include <numeric>

std::sort(v.begin(), v.end());
std::stable_sort(v.begin(), v.end());
std::reverse(v.begin(), v.end());

auto it = std::lower_bound(v.begin(), v.end(), 5);
bool found = std::binary_search(v.begin(), v.end(), 5);

int total = std::accumulate(v.begin(), v.end(), 0);
int count = std::count_if(v.begin(), v.end(),
    [](int x) { return x > 3; });

// erase-remove 删除满足条件的元素
v.erase(std::remove_if(v.begin(), v.end(),
    [](int x) { return x % 2 == 0; }), v.end());

// 变换
std::transform(v.begin(), v.end(), v.begin(),
    [](int x) { return x * 2; });

std::for_each(v.begin(), v.end(),
    [](int x) { std::cout << x << ' '; });
```

| 分类 | 算法 |
| --- | --- |
| 排序 | `sort`、`stable_sort`、`partial_sort`、`nth_element` |
| 查找 | `find`、`find_if`、`count`、`binary_search`、`lower_bound` |
| 变换 | `transform`、`copy`、`copy_if`、`remove`、`unique` |
| 判断 | `all_of`、`any_of`、`none_of` |
| 数值 | `accumulate`、`reduce`、`iota`、`inner_product` |

## 智能指针

| 场景 | 用法 |
| --- | --- |
| 独占所有权 | `std::unique_ptr<T>` |
| 可拷贝共享 | `std::shared_ptr<T>` |
| 打破循环引用 | `std::weak_ptr<T>` |
| 创建 | `std::make_unique<T>(...)` / `std::make_shared<T>(...)` |
| 观察不拥有 | `T*` 或 `T&` |
| 可选值 | `std::optional<T>` |

```cpp title="智能指针速查"
#include <memory>

auto p = std::make_unique<int>(42);      // unique_ptr
auto q = std::make_shared<int>(42);      // shared_ptr

std::weak_ptr<int> w = q;                // 不增加引用计数
if (auto sp = w.lock()) {
    std::cout << *sp;
}
```

::: warn `shared_ptr` 不要用来表示「唯一的拥有者」
能用 `unique_ptr` 就用 `unique_ptr`，没有引用计数开销，也没有循环引用风险。只有真正需要共享所有权时才用 `shared_ptr`。
:::

## 并发

| 原语 | 用途 |
| --- | --- |
| `std::thread` | 启动线程 |
| `std::jthread` | 自动 join + 取消（C++20） |
| `std::mutex` | 互斥锁 |
| `std::lock_guard` | 作用域锁（简单） |
| `std::unique_lock` | 可延迟加锁、配合条件变量 |
| `std::scoped_lock` | 同时锁多个互斥量（防死锁） |
| `std::condition_variable` | 线程等待条件 |
| `std::atomic<T>` | 原子操作 |
| `std::async` / `std::future` | 异步任务与结果 |

```cpp title="线程 + 锁的最小写法"
#include <iostream>
#include <mutex>
#include <thread>
#include <vector>

int main() {
    int counter = 0;
    std::mutex mtx;
    std::vector<std::thread> ts;

    for (int i = 0; i < 4; ++i) {
        ts.emplace_back([&] {
            std::lock_guard<std::mutex> lk(mtx);
            ++counter;
        });
    }
    for (auto& t : ts) t.join();
    std::cout << counter << '\n';
}
```

## 标准版本特性对照

| 版本 | 关键特性 |
| --- | --- |
| C++11 | `auto`、lambda、移动语义、`unique_ptr`、`thread`、`nullptr` |
| C++14 | 泛型 lambda、`make_unique`、变量模板 |
| C++17 | 结构化绑定、`optional`、`string_view`、`filesystem`、`if constexpr` |
| C++20 | concepts、ranges、`format`、`jthread`、`span`、`<=>` |
| C++23 | `expected`、`print`、`views::zip`、`deducing this` |

## 编译与构建

```bash title="常用编译命令"
g++ -std=c++23 -Wall -Wextra -O2 main.cpp -o demo
g++ -std=c++23 -g -O0 main.cpp -o demo      # 调试
g++ -std=c++23 -fsanitize=address,undefined main.cpp
clang++ -std=c++23 -Wall -Wextra main.cpp
```

```cmake title="CMake 最小模板"
cmake_minimum_required(VERSION 3.20)
project(demo LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 23)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

add_executable(demo main.cpp)
target_compile_options(demo PRIVATE -Wall -Wextra -O2)
```

## 错误与异常

| 场景 | 做法 |
| --- | --- |
| 参数非法 | 抛 `std::invalid_argument` |
| 越界访问 | `vector::at()` 抛 `std::out_of_range` |
| 内存分配失败 | `std::bad_alloc` |
| 可能无返回值 | `std::optional<T>` |
| 错误码 | `std::error_code` |
| 性能敏感路径 | 返回错误码或 `expected` |
| 析构函数 | 不要抛异常（默认 `noexcept`） |
| 异常安全 | 用 RAII 保证析构释放资源 |

## 一页速记

```text title="最容易忘的点"
const 成员函数里改 mutable 成员    合法但要想清楚
auto 丢失引用与顶层 const          只读遍历用 const auto&
vector 扩容会使迭代器失效          reserve 或重建迭代器
map::operator[] 会插入默认值       查找用 find/count
std::endl 会 flush                 循环里用 '\n'
按值传参大对象会拷贝                用 const&
用户定义析构会抑制移动构造          要移动就显式 = default
delete 后指针不置空                 悬垂指针；用 nullptr
shared_ptr 互相引用造成泄漏         用 weak_ptr 或 unique_ptr
move 后对象仍可访问但状态未知        不再依赖它的值
int 比 size_t 触发符号警告          std::ssize()
```

::: key 判断一段 C++ 代码是否靠谱
看三件事：**类型是否 const 正确**、**资源是否由 RAII 管理**、**是否存在未定义行为**。这三条能覆盖日常 80% 的问题，剩下的才是性能与设计。
:::

## 小结

- 类型优先用固定宽度与 `constexpr`；转换用 `static_cast`，不要用 C 风格。
- 容器默认 `vector`，按查找需求选 `unordered_map`/`map`，按插入模式选 `list`。
- 算法配合 lambda 与 `erase-remove` 惯用法，覆盖大部分手写循环。
- 智能指针按所有权选：独占 `unique_ptr`、共享 `shared_ptr`、观察用裸指针。
- 并发记住「锁有作用域」（`lock_guard`）、「条件变量要配谓词」、「原子不等于线程安全」。
- 标准从 C++11 到 C++23 演进，C++17 是日常基线，C++20 是最大跃迁。
- 编译打开 `-Wall -Wextra`，调试用 `-g -O0`，查内存用 sanitizer。
- 判断代码质量看三点：const 正确性、RAII、有没有 UB。
