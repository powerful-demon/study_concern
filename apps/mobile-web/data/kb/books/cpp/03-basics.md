写 C++ 时最先遇到的不是「不会写」，而是「类型对不上、隐式转换把值改了、const 传不下去」。这一章把类型系统、const、auto 和转换规则讲清楚。

## 基本类型

```cpp title="基础类型"
#include <cstdint>
#include <iostream>

int main() {
    int a = 42;
    long long b = 9'000'000'000LL;
    double c = 3.14;
    char d = 'x';
    bool e = true;

    std::int32_t f = 100;          // 固定宽度整型
    std::size_t n = sizeof(a);     // 无符号，表示大小
    std::cout << n << '\n';
}
```

| 类型 | 典型大小 | 注意 |
| --- | --- | --- |
| `int` | 4 字节 | 大小平台相关 |
| `long` | 4 或 8 | Windows 上 4 字节 |
| `long long` | 至少 8 | 跨平台稳 |
| `float` / `double` | 4 / 8 | 默认用 `double` |
| `char` | 1 | 有符号性平台相关 |
| `bool` | 1 | `true`/`false` |
| `size_t` | 指针大小 | `sizeof` 的结果类型 |

::: warn `int` 和 `size_t` 比较要小心
`v.size()` 返回 `size_t`（无符号），`int i = 0; i < v.size();` 会触发 `-Wsign-compare` 警告，负数会被当成巨大的无符号数。用 `size_t` 或 `std::ssize(v)`。
:::

## 初始化

C++ 有四种初始化写法，**优先用花括号**。

```cpp title="四种初始化"
int a = 42;          // 拷贝初始化
int b(42);           // 直接初始化（老式）
int c{42};           // 列表初始化（推荐）
int d{};             // 值初始化，为 0

// 列表初始化防止窄化转换
double x = 3.14;
// int e{x};         // 编译错误：double 到 int 会窄化
int f = x;           // 不报错（隐式转换）
```

::: danger 列表初始化不会帮你「偷偷转换」
`int e{x}` 在 x 是 `double` 时直接报错，这是好事——它拦住了你可能没意识到的精度丢失。`int f = x` 会静默截断。**新代码一律用 `{}` 初始化**。
:::

## const 与 constexpr

```cpp title="const 的三种位置"
const int MAX = 100;            // 运行时常量
int const MAX2 = 100;           // 等价写法

constexpr int SIZE = 100;       // 编译期常量
constexpr int square(int x) {
    return x * x;               // 可在编译期求值
}

int arr[SIZE];                  // 可用于数组长度
static_assert(square(4) == 16); // 编译期断言
```

| 关键字 | 含义 |
| --- | --- |
| `const` | 只读（可在运行期确定） |
| `constexpr` | 编译期可求值（也隐含 `const`） |
| `consteval` | 必须在编译期求值（C++20） |
| `constinit` | 编译期初始化（C++20） |

::: tip const 尽量往「能加就加」的方向用
参数、返回值、成员函数都加 `const`，编译器会帮你检查「这里不该改却改了」。const 正确性做得好的代码，读起来不用猜「这个函数会不会改我的对象」。
:::

## auto 与类型推断

```cpp title="auto 的常见用法"
#include <map>
#include <string>
#include <vector>

int main() {
    std::vector<int> v{1, 2, 3};
    auto it = v.begin();                 // iterator
    auto n = v.size();                   // size_t

    std::map<std::string, int> m;
    m["a"] = 1;

    for (const auto& [key, value] : m) { // 结构化绑定（C++17）
        (void)key;
        (void)value;
    }
}
```

| 写法 | 推导结果 |
| --- | --- |
| `auto x = expr;` | 丢掉引用与顶层 const |
| `const auto& x = expr;` | 常量引用，不拷贝 |
| `auto&& x = expr;` | 转发引用（第 12 章） |
| `decltype(expr)` | 精确类型（保留引用与 const） |

::: warn `auto` 会丢掉引用
`auto x = vec[0];` 拷贝了一份；想引用要写 `auto& x = vec[0];`，想只读写 `const auto& x = vec[0];`。这个坑在循环里尤其常见：`for (auto x : v)` 每个元素都拷贝一次。
:::

## 类型转换

```cpp title="显式转换"
double d = 3.14;
int i = static_cast<int>(d);           // 静态转换（推荐）
const char* s = "hello";
auto p = reinterpret_cast<const void*>(s);  // 重解释（少用）
const int x = 1;
const_cast<int&>(x) = 2;                // 去掉 const（危险）

// C 风格转换：能用但不好搜，不推荐
int j = (int)d;
```

| 转换 | 用途 | 风险 |
| --- | --- | --- |
| `static_cast` | 数值转换、继承体系向下转换 | 向下转换不检查 |
| `dynamic_cast` | 多态类型向下转换（运行期检查） | 有运行时开销 |
| `reinterpret_cast` | 位模式重解释 | 极易未定义行为 |
| `const_cast` | 去掉 const | 改真正的常量是 UB |
| C 风格 `(T)x` | 以上四种的混合 | 难搜索、难发现 |

::: danger 别用 `const_cast` 改真正的常量
对象本身是 `const` 时，通过 `const_cast` 修改它是未定义行为。`const_cast` 只应该在「接口不完善但对象本来非 const」的场合临时用。
:::

## 枚举

```cpp title="普通枚举与 enum class"
enum Color { Red, Green, Blue };          // 会污染外层作用域
Color c = Red;

enum class Status { Pending, Done };      // 枚举类，不污染作用域
Status s = Status::Pending;

int v = static_cast<int>(s);              // 显式转换
```

| 对比 | 普通枚举 | `enum class` |
| --- | --- | --- |
| 作用域 | 泄漏到外层 | 限定在枚举内 |
| 隐式转 int | 允许 | 不允许（要 cast） |
| 可前向声明 | 困难 | 可以 |
| 推荐 | 少用 | 优先用 |

## 引用与 const 正确性

```cpp title="传参的四种选择"
void f1(std::vector<int> v);              // 拷贝（除非确实要副本）
void f2(const std::vector<int>& v);       // 只读引用（推荐）
void f3(std::vector<int>& v);             // 要修改原对象
void f4(std::vector<int>&& v);            // 拿走所有权（移动）
```

| 传参 | 含义 |
| --- | --- |
| `T` | 拷贝（小对象可以） |
| `const T&` | 只读，不拷贝 |
| `T&` | 可修改原对象 |
| `T&&` | 绑定右值，通常用于移动 |

::: note 小对象的传值比引用好
`int`、`double`、指针、`std::string_view` 这类很小或根本不该拷贝的对象，按值传反而更快（寄存器传递），也避免别名问题。
:::

## 作用域与生命周期

```cpp title="作用域与遮蔽"
int x = 1;                  // 全局

int main() {
    int x = 2;              // 遮蔽全局 x
    {
        int x = 3;          // 块作用域
        std::cout << x;     // 3
    }
    std::cout << x;         // 2
}
```

| 概念 | 含义 |
| --- | --- |
| 块作用域 | 离开 `{}` 即销毁 |
| 生命周期 | 构造函数执行到析构函数结束 |
| 存储期 | 自动、静态、动态、线程 |
| 名字查找 | 由内向外，找到即停 |

::: tip 缩小变量作用域
变量声明得越晚、作用域越小，越不容易误用和泄漏。循环里用完就销毁的对象，把声明放循环内。
:::

## 小结

- `int` 大小与 `char` 签名因平台而异，跨平台用 `std::int32_t` 这类固定宽度类型。
- 初始化优先用 `{}`，它阻止窄化转换；`int x = 3.14` 会静默截断。
- `const` 是只读，`constexpr` 是编译期可求值，`consteval` 是必须编译期。
- `auto` 会丢掉引用与顶层 const，只读遍历用 `const auto&`。
- 转换用 `static_cast` 等命名转换，不要用 C 风格，更不要用 `const_cast` 改真常量。
- 枚举优先 `enum class`，不污染作用域且不隐式转 int。
- 传参：大对象用 `const T&`，要修改用 `T&`，要转移所有权用 `T&&`，小对象可按值。
- 缩小变量作用域，生命周期越短越不容易出问题。
