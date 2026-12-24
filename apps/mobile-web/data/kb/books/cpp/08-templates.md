求两个值中较大的那个，可以写成接收一对 `int` 的函数，也可以写成接受 `double` 的函数，还可以对自定义类型重载。相同逻辑反复出现时，模板让编译器为每种具体类型生成一份代码：调用 `my_max<int>` 得到整数版本，调用 `my_max<std::string>` 得到字符串版本。这份“生成”发生在编译期，模板本身不是运行期存在的函数，而是生成函数的规则。

这条规则有三层含义。第一，模板参数必须从调用处推导出来，或由调用方显式写出，推导规则决定了哪些实参能匹配。第二，每实例化一次就是一个独立的函数或类型，类型检查在实例化时进行，错误也往往在此时以很长的上下文暴露出来。第三，模板的完整定义通常必须对被调用处可见，因此它大量出现在头文件中。理解这三点，就能理解泛型编程的能力边界和工程代价。

## 函数模板与类型推导

函数模板以 `template <typename T>` 开头声明类型参数，调用时编译器根据实参推导 `T`，也可以显式写 `f<double>(x)`。推导只依据函数的参数类型，返回类型不参与；两个参数都来自同一模板参数时，类型必须匹配，否则要么显式指定，要么引入第二个模板参数。`auto` 返回类型让编译器从函数体推导，写泛型函数时很常用。

推导中，按值形参 `T` 会丢弃顶层 `const` 和引用，数组实参会退化为指针；`const T&` 能接受左值与临时对象；`T&` 保留被引用对象的 `const`；`T&&` 在模板中通常是转发引用，左值实参推导出 `T` 为左值引用，右值实参推导出非引用类型。转发引用与完美转发留到第 12 章，但它对形参的推导规则是模板最容易出错的部分。

| 形参形式 | 实参 | 推导结果 |
| --- | --- | --- |
| `T` | `int` | `T = int` |
| `T` | `int[4]` | `T = int*`，数组退化 |
| `const T&` | `const int` | `T = int`，参数为 `const int&` |
| `T&` | `const int` | `T = const int`，参数为 `const int&` |
| `T&&` | 左值 `int` | `T = int&`，参数为 `int&` |

```cpp title="max_template.cpp"
#include <iostream>
#include <string>

template <typename T>
T my_max(const T& a, const T& b) {
    return a < b ? b : a;
}

int main() {
    std::cout << my_max(3, 7) << '\n';
    std::cout << my_max<std::string>("a", "z") << '\n';
    // my_max(3, 7.0);  // 两参数类型不一致，推导冲突
}
```

::: tip 模板形参如何传参
只读访问对象时写 `const T&`，可以接受左值、右值和不同类型但可比较的值；需要修改调用方对象时写 `T&`；需要复制一份独立值时写 `T`。泛型包装函数若要原样转发参数，才使用 `T&&` 配合 `std::forward`，不要因为“看起来更通用”就默认使用转发引用。
:::

## 类模板

类模板把类型参数带入整个类，`Box<int>`、`Box<std::string>` 是两个互不兼容的类型，各自拥有一份成员函数实现。类模板的成员函数并非在定义类时就全部生成，而是在被使用时实例化；即便如此，编译器在实例化点需要看到成员函数的完整定义，因为此时才知道 `T` 的具体类型、才能完成类型检查与代码生成。

这是模板一般写在头文件里的原因：每个使用 `Box<T>` 的翻译单元都要独立完成实例化，只声明不定义会导致编译通过而链接失败。对已知全部实例化类型的库，可以用显式实例化把定义移入源文件，并以 `extern template` 在头文件里抑制重复生成；这是一种需要明确维护类型清单的优化，不是默认做法。C++17 起，类模板可以借助构造函数参数做类模板实参推导，`Box box{42}` 能推导出 `Box<int>`，便于对固定类型的使用保持简洁。

```cpp title="box.cpp"
#include <iostream>
#include <string>
#include <utility>

template <typename T>
class Box {
public:
    explicit Box(T value) : value_(std::move(value)) {}
    const T& get() const { return value_; }
    void set(T value) { value_ = std::move(value); }
private:
    T value_;
};

int main() {
    Box<int> number{42};
    Box<std::string> word{"hi"};
    std::cout << number.get() << ' ' << word.get() << '\n';
}
```

## 模板参数：类型、非类型与默认值

模板参数不只有类型。非类型模板参数在编译期接受一个常量，于是数组长度、固定容量和栈上缓冲区的大小可以由类型携带，不需要动态分配。非类型参数在 C++17 允许 `auto` 推导，C++20 放宽到浮点数和满足结构类型要求的类类型；传入的实参必须是编译期常量，且不能依赖运行期状态。默认模板参数允许调用处省略部分参数，`FixedArray<int>` 即使用默认长度。

```cpp title="fixed_array.cpp"
#include <cstddef>
#include <iostream>

template <typename T, std::size_t N = 4>
class FixedArray {
public:
    T& operator[](std::size_t i) { return data_[i]; }
    constexpr std::size_t size() const { return N; }
private:
    T data_[N]{};
};

int main() {
    FixedArray<int> a;
    a[2] = 9;
    std::cout << a.size() << ' ' << a[2] << '\n';
}
```

| 类别 | 写法示例 | 说明 |
| --- | --- | --- |
| 类型参数 | `typename T` | 接受任意类型，最常见 |
| 非类型参数 | `std::size_t N` | 编译期常量，通常是整型、枚举、指针或引用 |
| 模板模板参数 | `template <typename> class C` | 接受一个类模板作为参数 |
| 默认参数 | `typename T = int` | 实例化时可省略 |
| 参数包 | `typename... Ts` | 表示零个或多个类型 |

## 特化与偏特化

模板特化针对特定类型提供专用实现。全特化把主模板的全部参数都确定下来，例如为 `std::string` 单独实现一个字符串处理行为；偏特化只确定一部分参数或对参数形态加限定，例如针对所有指针类型 `T*` 提供一份实现。主模板必须已经声明，所有特化必须在第一次使用之前可见，否则不同的翻译单元可能实例化出不同定义，产生难以诊断的 ODR 违规。类模板支持全特化和偏特化；函数模板只有全特化，没有偏特化，而且函数模板的特化不参与重载决议，通常优先使用普通函数重载。

```cpp title="stringify.cpp"
#include <iostream>
#include <string>

template <typename T>
struct Stringify {
    static std::string apply(const T& value) {
        return std::to_string(value);
    }
};

template <>
struct Stringify<std::string> {
    static std::string apply(const std::string& value) {
        return value;
    }
};

template <typename T>
struct Stringify<T*> {
    static std::string apply(T*) { return "pointer"; }
};

int main() {
    std::string text = "hi";
    int number = 3;
    std::cout << Stringify<int>::apply(number) << ' '
              << Stringify<std::string>::apply(text) << ' '
              << Stringify<int*>::apply(&number) << '\n';
}
```

::: note 特化是接口的一部分
类模板的特化必须在所有使用点之前声明，库头文件通常把特化和主模板放在一起。把特化写在某个用户的源文件里，会让该翻译单元与其他翻译单元看到不同的类定义，属于未定义行为。函数模板需要特化行为时，先把需求写成一个普通重载，再判断是否真的需要 `template <>` 形式。
:::

## 可变参数模板

可变参数模板用参数包接受任意数量、任意类型的实参：类型部分的写法是 `typename... Ts`，函数参数包写作 `Ts... args`。`sizeof...(Ts)` 在编译期给出包中元素个数。包展开出现在初始化列表、函数实参、模板实参和继承列表等上下文中，展开时用 `...` 标记。C++17 的折叠表达式把常见的递归展开压缩成一行：`(args + ... + 0)` 是带初值的二元折叠，`((std::cout << args), ...)` 是逗号折叠，用于对每个参数执行副作用。空包时，带初值的折叠和规定初值的运算符仍合法，无初值的折叠可能不合法，需要根据运算符和场景选择形式。

```cpp title="fold_sum.cpp"
#include <iostream>
#include <string>

template <typename... Ts>
auto sum(const Ts&... values) {
    return (values + ... + 0);
}

template <typename... Ts>
void print_all(const Ts&... values) {
    ((std::cout << values << ' '), ...);
    std::cout << '\n';
}

int main() {
    std::cout << sum(1, 2, 3) << '\n';
    print_all(std::string("a"), 1, 2.5);
}
```

递归展开是折叠表达式出现之前的标准写法：提供一个处理单个参数和剩余包的重载，以及处理空包的终止重载。现代编译器会内联这些调用，但递归层数会随包大小增长，可能触发递归深度限制；参数很多时折叠表达式更直接。两种写法都要求每个参数可被对应操作接受，模板错误在实例化时才会显现。

```cpp title="pack_recursion.cpp"
#include <iostream>

void show() { std::cout << '\n'; }

template <typename T, typename... Rest>
void show(const T& first, const Rest&... rest) {
    std::cout << sizeof...(Rest) << ':' << first << ' ';
    show(rest...);
}

int main() {
    show(1, "two", 3.0);
}
```

## SFINAE、enable_if 与 type traits

SFINAE 指“替换失败不是错误”：模板实参替换到函数声明中时，如果某个候选的失效发生在立即上下文中，编译器只会把这个候选从重载集合中移除，而不是让整个翻译失败。利用这一点，可以在返回类型或模板参数位置放一个条件表达式，让不满足条件的重载不可见。`std::enable_if_t<condition, T>` 在条件为真时等于 `T`，条件为假时没有成员类型，于是触发替换失败。函数体内部发生的错误不属于立即上下文，不会触发 SFINAE。

type traits 是编译期查询和变换类型的模板工具，既用于 `static_assert` 和 `if constexpr`，也用于构造 SFINAE 条件。`std::is_same_v<A, B>` 判断类型相同，`std::is_integral_v<T>` 判断整数类型，`std::remove_cvref_t<T>` 去掉引用与顶层 cv，`std::decay_t<T>` 做数组到指针、函数到指针以及去 cvref 的退化。`_v` 是 C++17 的变量模板，`_t` 是别名模板，写 `if constexpr` 和约束时比老的 `::type`、`::value` 形式更简洁。

```cpp title="enable_if.cpp"
#include <iostream>
#include <type_traits>

template <typename T>
std::enable_if_t<std::is_integral_v<T>, T> twice(T value) {
    return value + value;
}

template <typename T>
std::enable_if_t<std::is_floating_point_v<T>, T> twice(T value) {
    return value * 2.0;
}

int main() {
    std::cout << twice(3) << ' ' << twice(1.5) << '\n';
}
```

```cpp title="traits.cpp"
#include <iostream>
#include <type_traits>

template <typename T>
struct is_pointer : std::false_type {};

template <typename T>
struct is_pointer<T*> : std::true_type {};

static_assert(is_pointer<int*>::value);
static_assert(!is_pointer<int>::value);
static_assert(std::is_same_v<int, std::remove_cvref_t<const int&>>);

int main() {
    std::cout << is_pointer<double*>::value << '\n';
}
```

::: warn SFINAE 的可读性成本
嵌套的 `enable_if` 往往让函数签名变成难以阅读的条件表达式，错误信息也会列出所有被替换失败的候选。C++17 的 `if constexpr` 能处理函数体内部的分支，C++20 的 concepts 能把约束写在接口上并给出清晰的诊断。新代码优先使用 concepts；为兼容 C++17 或实现类型探测工具时才退回到 SFINAE。
:::

## C++20 concepts

concept 是一个命名的布尔编译期谓词，用来表达模板参数需要满足的条件。`requires` 表达式检查一组操作是否合法，例如某个成员函数是否存在、表达式返回的类型是否满足另一个 concept；`requires` 子句则把 concept 或谓词直接放在模板声明上。`template <typename T> requires Sized<T>` 与 `template <Sized T>` 等价，`std::integral auto` 这种带约束的 `auto` 形式还能用于简写函数模板。concept 不能显式特化，它们不是类型，而是对类型的约束。

约束参与重载决议，编译器会比较哪个候选的约束更严格；两个候选都可行且约束没有包含关系时，调用会产生歧义。concept 失败时，诊断通常会指出具体哪条约束不满足，比 `enable_if` 的替换失败更接近“接口契约”。标准库在 `<concepts>` 中提供 `std::integral`、`std::floating_point`、`std::same_as`、`std::convertible_to` 等常用 concept，可以组合使用，也可以基于它们定义领域特有的概念。

```cpp title="concepts.cpp"
#include <concepts>
#include <cstddef>
#include <iostream>
#include <string>

template <typename T>
concept Sized = requires(const T& value) {
    { value.size() } -> std::same_as<std::size_t>;
};

template <typename T>
    requires Sized<T>
void report(const T& value) {
    std::cout << value.size() << '\n';
}

template <std::integral T>
T square(T value) {
    return value * value;
}

void show(std::integral auto value) {
    std::cout << value << '\n';
}

int main() {
    report(std::string("hello"));
    show(square(5));
}
```

| 项目 | SFINAE 与 `enable_if` | concepts |
| --- | --- | --- |
| 约束写在哪里 | 返回类型、模板参数等替换位置 | 模板参数或 `requires` 子句 |
| 失败时的诊断 | 列出替换失败，信息冗长 | 指出未满足的 constraint |
| 重载选择 | 依赖替换是否成功 | 比较约束的包含关系 |
| 声明可读性 | 条件表达式嵌套，较难阅读 | 命名谓词，接近接口文档 |

::: key 优先用约束表达接口
把模板要求写成 concept，既能在调用处给出清晰错误，也能让重载决议依据约束选择更具体的实现。concept 与 `if constexpr` 解决的是不同问题：前者在接口层筛选候选，后者在函数体内部按类型编译分支。类型特征依然有用，它们通常作为 concept 的实现基础。
:::

## 模板的代价与适用边界

每次实例化都会生成一份独立的代码，类型越多，目标文件中的函数体和符号越多，编译时间、二进制体积和指令缓存压力都随之增加。模板的错误信息在实例化时产生，调试器里看到的类型名可能很长。缓解办法是让模板只承担真正需要泛型的部分，把稳定的算法抽成普通函数，用 concept 约束接口、减少无效实例化，并在知道全部类型时用显式实例化控制代码生成。模板写在头文件中是必要的代价，`export` 在 C++11 被弃用、C++20 被移除，现代方案是模块，但那需要编译器和构建系统的完整支持。

模板与运行期多态不能混为一谈：类模板可以有虚函数，但成员函数模板不能声明为 `virtual`。原因是虚表的大小和槽位在定义类时就必须固定，而模板实例化的数量依赖调用方实际使用的类型；运行期分派需要固定索引，编译期生成需要按需展开，两者机制冲突。需要编译期静态多态时可以用 CRTP——把派生类作为基类的模板参数，在第 17 章展开；需要运行期替换实现时，虚函数、类型擦除或 `std::variant` 更合适。

```cpp title="if_constexpr.cpp"
#include <iostream>
#include <type_traits>

template <typename T>
void describe(const T& value) {
    if constexpr (std::is_pointer_v<T>) {
        std::cout << "pointer " << *value << '\n';
    } else {
        std::cout << "value " << value << '\n';
    }
}

int main() {
    int number = 5;
    describe(number);
    describe(&number);
}
```

::: note 头文件与编译时间
模板定义被每个包含它的源文件解析，一个重模板头文件会把编译时间成本扩散到整个工程。分层头文件、尽量不 include 用不到的重头文件、把非模板逻辑移到源文件，都是控制编译时间的常规手段。模板的抽象应服务于明确的复用需求：只为单一类型写模板，或为每个稍有不同的接口新增一组模板参数，通常只会把复杂度转移给调用方。
:::

## 小结

- 函数模板由实参推导模板参数，返回类型不参与推导；按值形参会退化并去顶层 cv，`const T&` 与转发引用有不同的推导规则。
- 类模板的每个实例化都是独立类型，成员函数按需实例化；完整定义必须对每个实例化点可见，因此通常放在头文件中。
- 模板参数包括类型、非类型、模板模板、默认参数和参数包；非类型参数必须是编译期常量，C++17 起可用 `auto` 推导。
- 类模板支持全特化与偏特化，函数模板只有全特化且通常应改用重载；特化必须在首次使用前可见。
- 参数包配合 `sizeof...`、递归展开和 C++17 折叠表达式能写出接受任意数量实参的接口。
- `enable_if` 利用 SFINAE 在重载集合中筛选候选，type traits 提供类型查询与变换；`if constexpr` 用于函数体内的编译分支。
- C++20 concepts 用 `concept`、`requires` 表达式、`requires` 子句和带约束的 `auto` 表达接口要求，诊断清晰且参与重载排序。
- 模板以编译时间、代码膨胀和错误信息可读性为代价；成员函数模板不能是虚函数，`export` 已被移除，编译期多态可用 CRTP。
