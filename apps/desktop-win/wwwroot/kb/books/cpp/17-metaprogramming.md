运行时求值的算式、只能是常量的数组长度、按类型走不同分支——这三件事把编译期计算分成不同层次：`constexpr` 函数、模板实例化和约束检查。编译器不只是翻译器，它要在翻译阶段执行程序、推导类型，并在某个模板候选不可用时解释原因。

## constexpr：把计算放进编译期

`constexpr` 变量必须在编译期初始化；`constexpr` 函数在参数是常量表达式且上下文需要时可以在编译期求值，也可以留到运行期执行。`static_assert` 强制在编译期检查结果。

```cpp title="constexpr_math.cpp"
#include <iostream>
constexpr int factorial(int n) {
    int r = 1;
    for (int i = 2; i <= n; ++i) r *= i;
    return r;
}
constexpr int kFact5 = factorial(5);
static_assert(kFact5 == 120, "factorial");

int main() {
    std::cout << kFact5 << ' ' << factorial(6);
}
```

数组长度、模板实参、`case` 标签都要求常量表达式，调用 `factorial(4)` 会触发编译期求值；把结果赋给普通变量时，编译器可以自由决定是否在编译期算。`constexpr` 是能力，不是承诺。

::: note constexpr 是机会，不是保证
`constexpr` 函数既可以编译期求值，也可以运行期调用；只有 `static_assert`、常量表达式上下文或 `consteval` 才能强制在编译期完成。别把编译期开销大、运行期又必需的逻辑毫无理由地塞进 `constexpr`。
:::

## consteval 与 constinit

`consteval` 函数是立即函数，每次调用都必须在常量求值环境中完成，不能依赖运行期参数。`constinit` 约束静态存储期变量的初始化必须在编译期完成，但变量本身不是 `const`。

```cpp title="consteval_constinit.cpp"
#include <iostream>
consteval int square(int x) { return x * x; }
constinit int counter = 42;

int main() {
    int n = 5;
    constexpr int a = square(4);
    // int b = square(n);  // 编译错误：n 不是常量表达式
    counter += n;
    std::cout << a << ' ' << counter;
}
```

| 关键字 | 约束 | 典型用途 |
| --- | --- | --- |
| `constexpr` | 可以编译期求值，也可以运行期调用 | 通用编译期函数、常量 |
| `consteval` | 每次调用都必须在常量求值中完成 | 格式串、查找表、强制编译期检查 |
| `constinit` | 静态变量必须在编译期初始化 | 消除静态初始化顺序与启动开销 |

`constinit` 解决的是静态初始化顺序与动态初始化开销，不改变可变性；`consteval` 用于必须成为常量的值。二者都属于 C++20，和 `constexpr` 的「可以编译期求值」语义不同。

## type traits 与类型变换

类型特征是模板里的 `if` 语句：在编译期询问或变换类型。C++17 的 `_v` 变量模板和 `_t` 别名模板让写法更短，标准库里的 `is_same_v`、`is_integral_v`、`enable_if_t`、`conditional_t`、`remove_reference_t` 都是这一类。

```cpp title="traits_demo.cpp"
#include <iostream>
#include <type_traits>
template <class T>
std::enable_if_t<std::is_integral_v<T>, T> twice(T v) { return v * 2; }

int main() {
    static_assert(std::is_same_v<std::remove_reference_t<int&>, int>);
    static_assert(std::is_integral_v<int>);
    static_assert(std::is_same_v<std::conditional_t<true, int, char>, int>);
    std::cout << twice(21);
}
```

| 特征 | 作用 | 示例 |
| --- | --- | --- |
| `std::is_same_v` | 比较两个类型是否相同 | `is_same_v<int, int>` |
| `std::is_integral_v` | 判断是否为整数类型 | `is_integral_v<long>` |
| `std::enable_if_t` | 条件成立才提供类型，用于 SFINAE | `enable_if_t<Cond, T>` |
| `std::conditional_t` | 按条件在两种类型中选择 | `conditional_t<true, int, double>` |
| `std::remove_reference_t` | 去掉引用 | `remove_reference_t<int&>` |

`enable_if_t` 在条件不满足时让类型不存在，从而使模板替换失败（SFINAE）；`conditional_t` 在两个类型中选一个；`remove_reference_t` 去掉引用后再判断。优先使用标准 trait，只有标准库没有的检测才自己写。

## if constexpr 与 SFINAE

`if constexpr` 在模板实例化时判断条件，只保留成立的分支参与类型检查；它比用 `enable_if` 写多个重载更集中。例如整数分支可以直接写在函数体里的 `if constexpr (std::is_integral_v<T>)` 中，而 SFINAE 版本必须把条件放进返回类型或偏特化。SFINAE 发生在重载决议阶段：模板替换失败时，这个候选会被悄悄移除。

```cpp title="if_constexpr.cpp"
#include <iostream>
#include <string>
#include <type_traits>
template <class T>
std::string kind(T) {
    if constexpr (std::is_integral_v<T>) return "integral";
    else if constexpr (std::is_floating_point_v<T>) return "floating";
    else return "other";
}

int main() {
    std::cout << kind(1) << ' ' << kind(1.5) << ' ' << kind("x");
}
```

检测某个表达式是否存在，一个常见的写法是 `void_t`：偏特化只在表达式合法时匹配，主模板作为兜底。这就是 detection idiom 的最小形式。

```cpp title="void_t_detect.cpp"
#include <iostream>
#include <type_traits>
#include <utility>
template <class, class = void>
struct has_value : std::false_type {};

template <class T>
struct has_value<T, std::void_t<decltype(std::declval<T>().value)>>
    : std::true_type {};

struct With { int value = 1; };
struct Without {};

int main() {
    static_assert(has_value<With>::value);
    static_assert(!has_value<Without>::value);
    std::cout << has_value<With>::value;
}
```

## 编译期计算的经典例子

递归模板是图灵完备的：`Fact` 通过 `N * Fact<N - 1>::value` 在实例化时展开，`type_list` 用偏特化实现类型层面的 `push_back`；`std::integer_sequence` 把 `0..N-1` 编码成类型，再用折叠表达式拆开。

```cpp title="tmp_basics.cpp"
#include <cstddef>
#include <iostream>
#include <utility>

template <int N>
struct Fact {
    static constexpr int value = N * Fact<N - 1>::value;
};
template <>
struct Fact<0> { static constexpr int value = 1; };

template <class... Ts>
struct type_list { static constexpr int size = sizeof...(Ts); };

template <class List, class T>
struct push_back;
template <class... Ts, class T>
struct push_back<type_list<Ts...>, T> {
    using type = type_list<Ts..., T>;
};

template <class F, std::size_t... Is>
void for_each(F f, std::index_sequence<Is...>) {
    (f(std::integral_constant<std::size_t, Is>{}), ...);
}

int main() {
    static_assert(Fact<5>::value == 120);
    using Numbers = type_list<int, long>;
    using Result = push_back<Numbers, double>::type;
    static_assert(Result::size == 3);
    for_each([](auto i) { std::cout << decltype(i)::value; },
             std::make_index_sequence<3>{});
}
```

真实项目里少写递归模板，多用 `constexpr` 函数与标准算法；但 `type_list` 的思想是 type traits、tuple 和 ranges 的基础。`std::make_index_sequence<N>` 生成 `std::index_sequence<0, ..., N-1>`，`std::apply` 展开 tuple 的实现在概念上与此相近。

## concepts：给模板写约束

`concept` 用 `requires` 表达式描述一组语法要求；约束写在 `template` 后，既表达对类型的要求，也参与重载选择。`requires` 子句约束模板参数，`requires` 表达式检查表达式是否合法。

```cpp title="concepts_demo.cpp"
#include <concepts>
#include <iostream>
#include <ranges>
#include <vector>

template <class T>
concept Addable = requires(T a, T b) { a + b; };

template <class T> requires Addable<T>
T add(T a, T b) { return a + b; }

template <std::ranges::range R>
void show(R&& r) {
    for (auto&& x : r) std::cout << x << ' ';
}

int main() {
    static_assert(std::integral<int>);
    static_assert(std::floating_point<double>);
    show(std::vector<int>{1, 2, 3});
    std::cout << add(2, 3);
}
```

`std::integral`、`std::floating_point` 和 `std::ranges::range` 是标准库提供的概念。与 `enable_if` 相比，concepts 的约束出现在签名里，错误信息指出不满足哪个概念，代码可读性也更好。

## CRTP 与策略式设计

CRTP 让基类把派生类作为模板参数，基类在编译期 `static_cast` 到派生类。相比虚函数，它没有运行时分派开销，适合静态多态；把可复用的能力放进 CRTP 基类，就是 mixin 的常见写法。

```cpp title="crtp.cpp"
#include <iostream>

template <class Derived>
struct Base {
    void greet() const {
        static_cast<const Derived*>(this)->hello();
    }
};

struct Dog : Base<Dog> {
    void hello() const { std::cout << "woof\n"; }
};

int main() {
    Dog{}.greet();
}
```

策略式设计把变化点作为模板参数传入，调用方在编译期选择策略类；策略只提供静态接口，调用会被内联。

```cpp title="policy.cpp"
#include <iostream>

struct Square {
    static int apply(int x) { return x * x; }
};
struct Cube {
    static int apply(int x) { return x * x * x; }
};

template <class Policy>
int apply_twice(int x) {
    return Policy::apply(Policy::apply(x));
}

int main() {
    std::cout << apply_twice<Square>(3) << ' '
              << apply_twice<Cube>(2);
}
```

CRTP 适合对性能和内存布局敏感的场景；需要运行期替换实现、跨模块接口或插件机制时，虚函数更合适。策略类可以把算法、分配器、比较器作为参数组合，代价是类型数量随组合增长。

## apply、invoke 与 decltype

`std::apply` 把 tuple 展开成函数实参；`std::invoke` 统一处理函数指针、成员函数指针、成员指针和可调用对象，是 `std::thread`、`std::async`、`std::function` 的统一调用入口。

```cpp title="apply_invoke.cpp"
#include <functional>
#include <iostream>
#include <tuple>
#include <utility>

int add(int a, int b) { return a + b; }

int main() {
    std::cout << std::apply(add, std::tuple{2, 3}) << ' ';
    std::pair<int, int> p{6, 7};
    std::cout << std::invoke(&std::pair<int, int>::first, p);
}
```

`decltype` 保留表达式的引用与 `const` 属性；`std::declval` 在不产生运行期求值的上下文中给出某个类型 `T` 的右值引用，常与 `decltype` 组合做类型计算。

```cpp title="decltype_declval.cpp"
#include <iostream>
#include <type_traits>
#include <utility>

int& get_ref();

int main() {
    static_assert(std::is_same_v<decltype(get_ref()), int&>);
    using Sum = decltype(std::declval<int&>() + std::declval<int>());
    static_assert(std::is_same_v<Sum, int>);
    int x = 4;
    decltype(auto) y = (x);
    y = 9;
    std::cout << x;
}
```

`get_ref()` 只有声明、没有定义，出现在 `decltype` 这种不求值的上下文中不会产生链接需求；`decltype(auto)` 搭配括号表达式 `(x)` 能保留引用，去掉括号则推导为值类型。这是模板库中写转发与完美转发时的常用技巧。

## 代价与边界

元编程的收益是零开销抽象与编译期校验，成本是编译时间、错误信息长度和心智负担。模板实例化爆炸会让编译变慢；嵌套错误诊断可能指向模板内部而不是调用点；类型层面的技巧对不熟悉模板的读者可读性很差。

::: warn 先测量，再上元编程
把运行时分支改成模板特化之前，先确认它真的是热点，或确实需要编译期保证。模板代码的调试与重构成本高于普通函数，接口越公共，约束和文档越重要。
:::

下面这些情况适合停下来重新考虑：

- 计算只在启动时执行一次，运行期少做一次也已足够；编译期求值能省下的只是这一次。
- 只有一两个类型需要特殊处理，直接写重载或普通函数，比引入类型特征与偏特化更清晰。
- 团队不熟悉模板，错误信息的排查成本会超过性能收益。
- 编译时间是瓶颈、增量构建频繁；大量模板实例化会拖慢每一次构建。
- 失败来自运行期数据（文件、网络、输入），编译期无从判断。
- 需要对外部使用者隐藏实现，而模板细节进入了公共头文件；接口稳定性和二进制兼容要另行评估。
- 类型约束依赖需求中易变的部分，频繁的类型重构会让模板 API 变得难以维护。

更稳妥的分界是：运行期能解决的不搬到编译期；公共接口优先 concepts 而不是 `enable_if` 技巧；把复杂类型运算封装在库内部并写清契约。

::: tip 约束优先于技巧
能用 concepts 表达的约束不要写成 `enable_if` 链；能用 `if constexpr` 处理的分支不要拆成多个重载。只有当需要兼容旧标准或实现底层类型特征时，SFINAE 才值得作为首选手段。
:::

## 小结

- `constexpr` 函数和变量可以在编译期求值，但不是自动编译期执行；`static_assert`、常量表达式上下文和 `consteval` 才能强制。
- `consteval` 是立即函数，每次调用都必须在常量求值中完成；`constinit` 只要求静态变量编译期初始化，变量仍可变。
- type traits 在编译期询问与变换类型；`is_same_v`、`is_integral_v` 做判断，`enable_if_t`、`conditional_t`、`remove_reference_t` 做变换与选择。
- `if constexpr` 在实例化时丢弃分支；SFINAE 在重载决议时移除候选；`void_t` 是 detection idiom 的基础，concepts 则把约束写进签名。
- 递归模板可以计算阶乘、构建 `type_list` 并根据 `integer_sequence` 展开参数；复杂逻辑尽量用 `constexpr` 函数和标准库替代。
- `std::apply` 展开 tuple，`std::invoke` 统一调用形式；`decltype` 与 `std::declval` 是许多模板类型计算的积木。
- 元编程要付出编译时间、错误信息与可读性成本；业务逻辑、少量类型、资源受限或团队不熟悉的场景，直白代码往往更优。
