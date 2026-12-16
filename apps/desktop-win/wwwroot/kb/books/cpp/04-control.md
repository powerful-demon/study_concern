函数是 C++ 里承载抽象的基本单位。除了「定义与调用」，重载、默认参数、作用域、命名空间与 ADL 这些细节决定了 C++ 代码怎么组织、为什么会报「ambiguous」。

## 函数定义与声明

```cpp title="声明在前，定义在后"
#include <iostream>

int add(int a, int b);          // 声明

int main() {
    std::cout << add(1, 2) << '\n';
}

int add(int a, int b) {         // 定义
    return a + b;
}
```

| 成分 | 作用 |
| --- | --- |
| 声明 | 告诉编译器签名，可多次出现 |
| 定义 | 提供实现，全局只能一次 |
| 默认实参 | 声明时指定，只能写一次 |
| `inline` | 允许在多个翻译单元定义（不是「必然内联」） |

::: tip 把声明放头文件、定义放源文件
大函数放 `.cpp`，只把声明放 `.h`。头文件里定义函数会导致重定义（除非加 `inline`）。小函数（几行）在头文件里写 `inline` 也可以。
:::

## 重载与默认参数

```cpp title="重载与默认值"
void print(int x) { std::cout << x << '\n'; }
void print(double x) { std::cout << x << '\n'; }
void print(const std::string& s) { std::cout << s << '\n'; }

// 默认参数：只能写在声明里
void log(const std::string& msg, int level = 1);

void log(const std::string& msg, int level) {
    std::cout << "[" << level << "] " << msg << '\n';
}
```

| 规则 | 说明 |
| --- | --- |
| 重载靠签名 | 参数类型/个数不同（返回类型不算） |
| 默认参数只写一次 | 声明或定义，不要两处都写 |
| 默认参数靠后 | 有默认值的参数必须放最后 |
| 二义性 | `f(1)` 在 `f(int)` 和 `f(double)` 同时存在时选 `int`，但 `f(long)` 与 `f(double)` 之间会报歧义 |

::: warn 重载不要过度
参数只差一个 `int`/`long` 的重载很容易让调用者看懂，但 `f(char*)` 与 `f(bool)` 这种会埋坑：字符串字面量可能匹配到 `bool`。需要明确时用强类型或模板约束。
:::

## inline 与链接性

```cpp title="inline 函数的正确用法"
// 头文件里
inline int square(int x) { return x * x; }

// 头文件里定义全局变量（C++17 起）
inline constexpr int kMaxSize = 1024;
```

| 术语 | 含义 |
| --- | --- |
| `inline` | 允许多个 TU 中有相同定义（ODR 例外） |
| 内联展开 | 编译器的优化决策，`inline` 只是建议 |
| `static` 函数 | 内部链接，只在本 TU 可见 |
| 匿名命名空间 | 同样实现内部链接（现代写法） |

::: note `inline` 不再是「强制内联」
现代编译器自己决定是否内联，`inline` 的实际意义变成「这个函数可以有多个相同定义（放在头文件里）」。把「想内联」当成主要目的会误导。
:::

## 参数传递

```cpp title="五种传参方式"
void f1(int x);                       // 按值拷贝
void f2(int& x);                      // 引用，可修改
void f3(const std::string& s);        // 只读引用
void f4(std::string&& s);             // 右值引用
void f5(const char* s);               // 指针（C 风格接口）
```

| 类型 | 说明 |
| --- | --- |
| 按值 | 小对象最快；大对象会拷贝 |
| `T&` | 修改调用方的对象 |
| `const T&` | 只读、不拷贝 |
| `T&&` | 接受右值并可能移动 |
| 指针 | 可空、可改指向 |

## 递归

```cpp title="递归与尾递归"
long long fact(int n) {
    if (n <= 1) return 1;
    return n * fact(n - 1);
}

int fib(int n) {
    if (n < 2) return n;
    return fib(n - 1) + fib(n - 2);   // 指数级，别这么写
}
```

::: warn C++ 标准不保证尾调用优化
很多编译器在 `-O2` 下会做尾调用优化，但语言标准不保证。深度递归（十万级）可能栈溢出，改用迭代或显式栈。
:::

## 命名空间

```cpp title="命名空间的使用"
namespace app {
    namespace detail {
        int helper();
    }

    class User {
    public:
        void greet() const;
    };
}

// 让某个名字可见
using app::User;
```

```cpp title="匿名命名空间：内部链接"
namespace {
    int counter = 0;       // 只在本翻译单元可见
}
```

| 写法 | 作用 |
| --- | --- |
| `namespace X {}` | 定义命名空间 |
| `using X::name;` | 引入一个名字 |
| `using namespace X;` | 引入整个命名空间（头文件里禁用） |
| 匿名命名空间 | 内部链接，替代 `static` 全局 |
| 嵌套命名空间 `A::B` | C++17 起可写 `namespace A::B {}` |

::: danger 头文件里别写 `using namespace std`
在头文件里 `using namespace std;` 会污染所有包含它的文件，可能让 `count`、`distance`、`size` 这类名字产生歧义。代码里可以局部用，头文件里绝对别用。
:::

## 作用域解析与 ADL

```cpp title="作用域解析符 ::"
int value = 10;

namespace ns {
    int value = 20;
}

int main() {
    std::cout << ::value;        // 全局的 10
    std::cout << ns::value;      // 命名空间里的 20
}
```

```cpp title="ADL：参数依赖查找"
#include <string>

namespace my {
    struct Data {};
    void run(Data d);          // 与 Data 同命名空间
}

int main() {
    my::Data d;
    run(d);                    // 不用写 my::run，ADL 会找到
}
```

| 概念 | 说明 |
| --- | --- |
| `::name` | 从全局作用域找 |
| `A::B::name` | 从指定命名空间找 |
| ADL | 函数调用时按实参类型的命名空间查找，`std::cout << s` 就是靠它 |

::: tip 重载运算符用 ADL
把 `operator<<` 和类型放在同一个命名空间里，调用方写 `std::cout << myObj` 就能自动找到，不用写 `std::operator<<`。这是个有用的约定。
:::

## 条件与循环（速览）

```cpp title="现代 C++ 的循环写法"
#include <vector>

int main() {
    std::vector<int> v{1, 2, 3};

    for (int x : v)             std::cout << x;      // 拷贝
    for (int& x : v)            x *= 2;              // 可改
    for (const auto& x : v)     std::cout << x;      // 只读不拷贝

    if (auto it = v.begin(); it != v.end()) {        // C++17 if 初始化
        std::cout << *it;
    }
}
```

| 语句 | 说明 |
| --- | --- |
| `for (init; cond; step)` | 经典循环 |
| `for (auto x : v)` | 范围 for（基于 begin/end） |
| `while` / `do-while` | 条件在前 / 后 |
| `if constexpr` | 编译期分支（第 16 章） |
| `switch` | 整数/枚举分支，注意 `break` |

## 小结

- 声明放头文件、定义放源文件；头文件里定义函数要加 `inline`。
- 重载靠参数签名，返回类型不参与重载；默认参数只能写一次且放在末尾。
- `inline` 真正的含义是「允许在多个翻译单元定义」，内联由编译器决定。
- 传参按大小与语义选：小对象按值，大对象 `const&`，要改 `T&`，要移动 `T&&`。
- 递归深度大时用迭代，C++ 标准不保证尾调用优化。
- 匿名命名空间等价于内部链接，现代写法比 `static` 全局函数更直观。
- 头文件里不要 `using namespace std;`，会污染包含方。
- ADL 让 `std::cout << obj` 这种写法成立，重载运算符与类型放同一命名空间。
