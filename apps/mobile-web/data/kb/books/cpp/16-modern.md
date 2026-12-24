同一段逻辑，C++98 要手写函数对象、裸指针和 `new`/`delete`；C++11 之后可以用 lambda、智能指针和范围 for 写成一屏。版本特性不只是语法糖清单：类型推导、生命周期、并发模型与编译期计算都在一次次标准演进中改变了写法。按标准版本梳理这些特性，才能知道哪些代码可以放心写、哪些边界需要留意。

## C++11：现代 C++ 的起点

C++11 是分水岭：右值引用与移动语义、lambda、`auto`、智能指针、线程库一起进入标准。下表覆盖这一版的核心特性，代码再挑一部分演示；智能指针、移动语义与并发分别在后续章节展开。

| 特性 | 一句话说明 | 小例 |
| --- | --- | --- |
| `auto` | 从初始化表达式推导变量类型 | `auto n = f();` |
| 范围 for | 遍历有 `begin`/`end` 的序列 | `for (int x : v) sum += x;` |
| lambda | 就地创建匿名函数对象 | `auto f = [](int x) { return x; };` |
| `nullptr` | 类型安全的空指针常量 | `int* p = nullptr;` |
| `constexpr` | 允许变量与函数在编译期求值 | `constexpr int k = 8;` |
| `override` / `final` | 显式标记重写、禁止再派生或重写 | `void f() override;` |
| `unique_ptr` / `shared_ptr` | 独占所有权与共享所有权的智能指针 | `std::unique_ptr<T> p(new T);` |
| `std::thread` | 标准线程对象，需 `join` / `detach` | `std::thread t(f); t.join();` |
| 移动语义 | 右值引用、移动构造与移动赋值 | `auto b = std::move(a);` |
| `enum class` | 强类型枚举，不隐式转为整数 | `enum class Mode { on, off };` |
| `= default` / `= delete` | 显式默认或删除特殊成员函数 | `Widget(const Widget&) = delete;` |
| `static_assert` | 编译期断言 | `static_assert(sizeof(int) == 4);` |
| `decltype` | 推导表达式的类型并保留引用/const | `decltype(x) y = x;` |
| `using` 别名 | 替代 `typedef` 的类型别名语法 | `using Id = std::uint64_t;` |
| 变参模板 | 参数包与递归展开 | `template <class... Ts> void f(Ts...);` |
| `std::function` | 类型擦除的可调用对象包装 | `std::function<int(int)> f = g;` |

```cpp title="cpp11_core.cpp"
#include <iostream>
#include <vector>
enum class Color { red, green };
constexpr int kWidth = 96;

struct Shape {
    virtual ~Shape() = default;
    virtual int sides() const { return 0; }
};
struct Square final : Shape {
    int sides() const override { return 4; }
    Square() = default;
    Square(const Square&) = delete;
};

int main() {
    auto square = [](int x) { return x * x; };
    for (int x : std::vector<int>{1, 2, 3})
        std::cout << square(x) << ' ';
    Square sq;
    Color c = Color::green;
    int* p = nullptr;
    decltype(kWidth) w = kWidth;
    std::cout << sq.sides() << int(c) << (p == nullptr) << w << '\n';
}
```

`auto` 默认按值推导，顶层 `const` 和引用会丢失；`decltype` 则保留表达式的引用与 `const` 属性。`override` 让拼写错误在编译期暴露，`final` 阻止继续重写或派生。智能指针、`std::thread`、变参模板与 `std::function` 也是这一版引入的，分别在第 11、14、08、10 章有完整例子。

## C++14：小步修补

C++14 补齐 C++11 的边角：泛型 lambda 允许 `auto` 出现在参数列表，变量模板让常量按类型参数化，`std::make_unique` 补上智能指针的创建入口，`constexpr` 函数允许局部变量和循环，还有二进制字面量。

```cpp title="cpp14.cpp"
#include <iostream>
#include <memory>
template <class T>
constexpr T pi_v = T(3.14159265358979323846);

constexpr int square(int x) { int y = x * x; return y; }
static_assert(square(5) == 25, "C++14 constexpr");

int main() {
    auto twice = [](auto x) { return x + x; };
    auto p = std::make_unique<int>(7);
    constexpr auto bits = 0b1010;
    std::cout << twice(1.5) << *p << bits << square(3) << pi_v<double>;
}
```

## C++17：表达力的大跨步

C++17 让「返回多个值」和「按类型分支」变得自然：结构化绑定解构 `pair`、`tuple` 与普通结构体；`if` 初始化语句把查找和判断限定在同一个作用域；`if constexpr` 在实例化时丢弃不成立的分支，取代大量 `enable_if`。`optional` / `variant` / `any` 带来值语义的可选值与类型擦除，`string_view` 提供只读视图，`filesystem` 补上文件系统接口。

```cpp title="cpp17_bind.cpp"
#include <iostream>
#include <optional>
#include <utility>
int main() {
    auto [name, score] = std::pair{"amy", 92};  // CTAD + 结构化绑定
    std::optional<int> bonus{5};
    if (auto b = bonus; b && score > 90) {
        std::cout << name << ':' << score + *b << '\n';
    }
}
```

```cpp title="cpp17_compile.cpp"
#include <array>
#include <iostream>
#include <string>
#include <tuple>
#include <type_traits>

inline constexpr int kVersion = 17;

template <class T>
std::string describe(T v) {
    if constexpr (std::is_integral_v<T>) {
        return "int:" + std::to_string(v);
    } else {
        return "other";
    }
}

int main() {
    std::array arr{1, 2, 3};  // CTAD
    std::cout << describe(arr[0]) << ' ' << kVersion << ' '
              << std::apply([](auto... xs) { return (xs + ...); }, arr);
}
```

`inline` 变量解决了头文件中定义常量的 ODR 问题；`std::apply` 把 tuple 展开成参数；折叠表达式把参数包求和写成 `(xs + ...)`；CTAD 让 `std::array arr{1, 2, 3}` 不必手写模板参数。`if constexpr` 的弃用分支不参与实例化，因此不会因为类型不支持某个操作而报错。

```cpp title="cpp17_types.cpp"
#include <any>
#include <filesystem>
#include <iostream>
#include <string>
#include <string_view>
#include <variant>

int main() {
    std::variant<int, std::string> v = 42;
    std::any a = 3.5;
    std::string_view sv = "hello";
    std::cout << std::get<int>(v) << ' '
              << std::any_cast<double>(a) << ' '
              << sv.substr(1, 3) << ' '
              << std::filesystem::create_directories("demo");
}
```

`std::any` 适合插件式透传任意类型的值，但取出时要做类型检查且可能抛 `std::bad_any_cast`；`std::variant` 的访问应优先 `std::visit`，而不是层层 `get_if`。`std::optional` 不携带失败原因，需要原因时用 `variant` 或错误码；`string_view` 与 `filesystem` 的生命周期和路径细节见 I/O 一章。

## C++20：约束、范围与协程

C++20 是 C++11 之后最大的一次扩展：concepts 把模板约束写进签名，ranges 让算法管道式组合，modules 取代包含式头文件，coroutines 提供协程基础设施；标准库补上 `span`、`format`、`jthread`、`bit_cast`，语言加入指定初始化器和三路比较。

```cpp title="cpp20_concepts_ranges.cpp"
#include <concepts>
#include <iostream>
#include <ranges>
#include <vector>

template <class T>
concept Addable = requires(T a, T b) { a + b; };

template <Addable T>
T add(T a, T b) { return a + b; }

int main() {
    static_assert(Addable<int>);
    std::vector<int> v{5, 2, 8, 1};
    auto out = v | std::views::filter([](int x) { return x > 2; })
                 | std::views::transform([](int x) { return x * x; });
    for (int x : out) std::cout << add(x, 1) << ' ';
}
```

```cpp title="cpp20_library.cpp"
#include <bit>
#include <compare>
#include <format>
#include <iostream>
#include <span>
#include <thread>

struct Point {
    int x = 0, y = 0;
    auto operator<=>(const Point&) const = default;
};

int sum(std::span<const int> xs) {
    int total = 0;
    for (int x : xs) total += x;
    return total;
}

int main() {
    int data[] = {1, 2, 3};
    Point p{.x = 1, .y = 2};
    auto bits = std::bit_cast<unsigned>(1.0f);
    std::cout << std::format("{} {} {}\n", sum(data), bits,
                             (p <=> Point{}) == 0);
    std::jthread t([] { std::cout << "bg\n"; });
}
```

`std::span` 是「指针 + 长度」的非拥有视图，函数参数用它代替裸指针加长度，能自然接收数组、`vector` 和连续区间。`std::format` 的类型安全格式串、`std::jthread` 的自动 `join`、`std::bit_cast` 的位重解释分别是格式化、并发与底层表示的新工具。`std::ranges` 的视图是惰性的，组合管道时不会先构造中间容器。

协程方面，C++20 提供 `co_await` / `co_yield` / `co_return` 的语言机制，C++23 的 `std::generator` 让生成器开箱即用：

```cpp title="coroutine.cpp"
#include <generator>
#include <iostream>

std::generator<int> countdown(int n) {
    for (int i = n; i > 0; --i) co_yield i;
}

int main() {
    for (int x : countdown(3)) std::cout << x << ' ';
}
```

模块用 `export module` 定义接口，使用方 `import` 后只看到导出的内容；一个最小的模块接口单元如下：

```cpp title="math.ixx"
export module math;

export int add(int a, int b) {
    return a + b;
}
```

模块有望消除宏污染和重复解析，但目前标准库模块、构建系统与第三方库的支持还在补齐；在既有工程中有条件地引入，比一次性迁移更现实。

## C++23：标准库继续补齐

C++23 补齐了几处常用能力：`std::expected` 把成功值和错误值放进一个返回类型，`std::print` 直接输出格式化文本，`views::zip` 并行遍历多个范围，`deducing this` 允许显式对象参数（也方便写递归 lambda），`if consteval` 把运行期与编译期路径分开。

```cpp title="cpp23.cpp"
#include <expected>
#include <print>
#include <ranges>
#include <vector>

enum class Error { invalid };

std::expected<int, Error> parse(int n) {
    if (n < 0) return std::unexpected(Error::invalid);
    return n * 2;
}

constexpr int compile_answer() {
    if consteval {
        return 42;
    }
    return 0;
}
static_assert(compile_answer() == 42);

int main() {
    std::print("{}\n", *parse(21));
    std::vector<int> a{1, 2, 3};
    std::vector<char> b{'a', 'b', 'c'};
    for (auto [x, y] : std::views::zip(a, b)) std::print("{}{} ", x, y);
    auto fib = [](this auto&& self, int n) -> int {
        return n < 2 ? n : self(n - 1) + self(n - 2);
    };
    std::print("\n{}\n", fib(10));
}
```

C++23 的特性实现进度差异最大：`std::expected`、`std::print`、`views::zip` 与 `deducing this` 在各编译器上的可用版本并不一致。写跨平台库时，用特性宏或编译器版本做隔离，而不是假设所有目标工具链同时支持；MinGW-w64 上 `std::print` 可能还需要额外链接 `-lstdc++exp`。

## auto 的常见坑

`auto` 的规则来自模板参数推导：按值初始化会去掉顶层 `const` 和引用，数组与函数退化为指针。想要引用就写 `auto&`，只读且不拷贝写 `const auto&`；`auto&&` 是转发引用，传入左值会被折叠成左值引用。

| 写法 | 推导结果 | 后果 |
| --- | --- | --- |
| `auto x = v[0];` | 元素类型（按值） | 拷贝一份，改不到容器 |
| `auto& x = v[0];` | 元素引用 | 可修改原元素，需保证容器存活 |
| `const auto& x = v[0];` | 常量引用 | 无拷贝、只读，也能绑定临时值 |
| `auto x = get_ref();` | 去掉引用后的值 | 函数返回引用时发生意外拷贝 |
| `auto&& x = expr;` | 转发引用 | 保留值类别，但需要理解左值折叠 |

结构化绑定默认也按值拷贝：`auto [a, b] = pair;` 得到两个副本，需要修改原值时要写 `auto& [a, b] = pair;`。此外，代理类型（例如 `std::vector<bool>::reference`）下 `auto` 推导出的是代理对象而不是 `bool`，取地址或绑定引用时要格外小心。

::: tip 以 C++17 为可维护基线
新项目如果没有特殊约束，建议至少以 C++17 为基线：它覆盖绝大多数现代写法，所有主流编译器都完整支持。C++20/23 的特性按模块逐步引入，并用构建配置明确版本，避免代码依赖了某个编译器私有的实现。
:::

## constexpr、consteval 与 constinit

`constexpr` 变量要求编译期可初始化，函数在参数为常量表达式时可以编译期求值，但编译期求值不是强制的。`consteval`（C++20）声明立即函数，每次调用都必须在编译期完成；`constinit` 只保证静态存储期变量在编译期初始化，变量本身仍然可变。例如 `consteval int square(int x) { return x * x; }` 与 `constinit int counter = 42;` 分别展示这两种约束。

`constexpr` 函数里允许局部变量、循环和 `if`（C++14 起）；C++20 起可以配合 `std::is_constant_evaluated()`，C++23 的 `if consteval` 是更直接的编译期分支写法。`constinit` 只约束初始化阶段，不会让变量变成 `const`，也不会阻止运行期修改，它解决的是「静态变量在启动阶段才初始化」的隐患。

## std::span 与函数签名

旧接口里的 `(const int* data, size_t len)` 可以用 `std::span<const int>` 替代：长度随视图传递，调用方直接传数组、`vector` 或连续区间；需要修改就接受 `std::span<int>`。`span` 不拥有数据，不能返回指向局部数组的 `span`，也不要把它保存在比底层数据生命周期更长的对象里；需要持久拥有时改为容器或拥有所有权的视图。

## if constexpr、SFINAE 与 concepts

三者分工不同：SFINAE 通过让替换失败来从候选集中移除函数模板，是 `enable_if` 与 detection idiom 的底层机制；`if constexpr` 只在实例化函数体时丢弃分支，不参与重载决议；concepts 把约束写在模板头或 `requires` 子句，重载选择更直接，错误信息也更清晰。例如 `std::enable_if_t<std::is_integral_v<T>>` 需要写进返回类型，`if constexpr (std::is_integral_v<T>)` 则是一条函数体内分支。

能用 concepts 就不用 `enable_if`；函数内部按类型分支用 `if constexpr`；需要兼容 C++11 或实现类型特征时才回到 `void_t` / `enable_if`。检测某个表达式是否存在，C++20 之后通常直接用 `requires` 表达式，而不必手写 detection idiom。

::: note consteval 与 constinit 不是同一件事
`consteval` 限制的是「调用时机」，`constinit` 限制的是「初始化时机」。一个 `constinit` 变量可以在运行期修改；一个 `constexpr` 函数也不保证每次调用都在编译期。把三者混用会写出「能编译但语义不符」的代码。
:::

## #include 与 modules 的现状

`#include` 是文本替换：每个翻译单元都重复解析头文件，宏会泄漏到包含者；模块按语义导入，隔离宏并减少重复解析，还能让模板实例化与编译缓存更高效。但目前的工程状态是混合的：标准库模块支持因编译器而异，大量第三方库仍只提供头文件，构建系统对模块的依赖扫描也还在成熟过程中。

短期内可行的做法是：新项目可局部试验模块，内部模块优先，对外 API 与跨平台代码继续使用头文件；不要为了模块而迁移整套构建，也不要在混合项目中让模块与宏产生隐蔽依赖。C++23 之后模块生态仍在快速变化，关注所用工具链的发布日期比追逐标准文档更重要。

::: warn 模块不是零成本迁移
模块要求编译器与构建系统同时支持，跨模块的宏、include 顺序、编译器标志和预编译头都可能带来兼容问题。把模块引入到一处小而独立的组件，先用相应的构建配置验证，再逐步推广。
:::

## 小结

- C++11 的基石是 `auto`、范围 for、lambda、`nullptr`、`constexpr`、智能指针、移动语义与线程库；`override`/`final`、`enum class`、`= default`/`= delete` 让类型规则更明确。
- C++14 补齐泛型 lambda、变量模板、`make_unique`、二进制字面量与放宽的 `constexpr`，代码更简洁但改动幅度小。
- C++17 带来结构化绑定、`if` 初始化、`if constexpr`、`optional`/`variant`/`any`、`string_view`、`filesystem`、`inline` 变量、`apply`、折叠表达式与 CTAD。
- C++20 的核心是 concepts、ranges、modules、coroutines，以及 `span`、`format`、`jthread`、`bit_cast`、指定初始化和三路比较。
- C++23 提供 `expected`、`print`、`views::zip`、`deducing this` 与 `if consteval`；这些特性对编译器版本要求更高，跨平台库需做隔离。
- `auto` 默认丢引用和顶层 `const`；只读用 `const auto&`，需要修改用 `auto&`，转发才用 `auto&&`；结构化绑定默认拷贝。
- `constexpr` 可以编译期求值也可运行期调用，`consteval` 强制编译期调用，`constinit` 只强制编译期初始化；`std::span` 是推荐的无所有权连续区间参数。
