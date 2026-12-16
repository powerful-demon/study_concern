一份在 Debug 构建下测试全过的代码，加上 `-O2` 后开始偶尔算错，崩溃位置指向一行看起来完全正常的语句；换一台机器，问题又消失了。这类现象通常不是编译器背叛了代码，而是程序进入了未定义行为（undefined behavior，UB）：语言不规定结果，优化器便可以按“这件事不会发生”来改写。更难缠的是，大部分内存错误与性能异常也长在这份清单上，只是表现成了随机的慢或随机的快。

## 未定义行为

未定义行为不要求诊断，程序可以崩溃、算出错误结果，也可以在某个构建上完全正常。下面这些是最常遇到的类型，需要记住的是触发条件，而不是某个固定输出。

- 越界访问：合法下标是 `[0, n)`；`operator[]` 不检查，写越界会破坏相邻内存。
- 悬垂指针与引用：对象已销毁、容器已扩容或元素已删除，原指针或引用仍被使用。
- 有符号整数溢出：`int` 溢出未定义，编译器可以据此删掉溢出检查；无符号溢出按模回绕，有定义。
- 读未初始化变量：自动变量的值不确定，读取它是未定义行为，不是得到一个“随机数”。
- 对同一对象多次无序修改：`i = i++ + ++i` 这类表达式仍是未定义行为；C++17 只明确了部分求值顺序。
- 违反严格别名：用不兼容类型的指针访问对象，编译器可以假定两个指针不重叠；`char`、`unsigned char`、`std::byte` 是例外。
- 其他：空指针解引用、用非虚析构的基类指针释放派生对象、`new[]` 与 `delete` 不配对，都属于 UB。

```cpp title="ub.cpp"
// ub.cpp
#include <array>
#include <cstdint>
#include <iostream>

int main() {
    std::array<int, 3> a{1, 2, 3};
    std::cout << a.at(1) << '\n';   // 反例：a[3] 越界
    long long big = static_cast<long long>(INT32_MAX) + 1;
    std::cout << big << '\n';       // 反例：int 溢出未定义
    int count = 0;                  // 反例：未初始化即读取
    ++count;
    std::cout << count << '\n';
}
```

::: danger 未定义行为没有“安全模式”
`-O0` 下看似正常的代码，在 `-O2` 下可能因为 UB 被重排而崩溃；未初始化内存恰好是 0，也不代表程序正确。发现可疑的越界、悬垂或求值顺序问题，用 sanitizer 与静态分析确认，而不是换一台机器再试。
:::

## 迭代器失效与悬垂引用

容器在修改时会移动或销毁元素，此前取得的迭代器、指针、引用可能指向已经不存在的对象。`vector` 的扩容会让全部元素搬家，之后再用旧迭代器就是 UB；`erase` 只保证返回值可用。

```cpp title="iterators.cpp"
// iterators.cpp
#include <iostream>
#include <vector>

int main() {
    std::vector<int> v{1, 2, 3, 4, 5};
    for (auto it = v.begin(); it != v.end();) {
        if (*it % 2 == 0) {
            it = v.erase(it);   // 用返回的下一个有效迭代器
        } else {
            ++it;
        }
    }
    for (int x : v) std::cout << x << ' ';
    std::cout << '\n';
}
```

| 容器 | 操作 | 失效范围 |
| --- | --- | --- |
| `std::vector` | 扩容（`push_back`、`insert`） | 所有迭代器、指针、引用 |
| `std::vector` | `erase` | 被删位置及其后的迭代器、引用 |
| `std::deque` | 两端插入 | 所有迭代器失效，引用仍然有效 |
| `std::map`、`std::set` | 插入、删除 | 只有被删元素的迭代器失效 |
| `std::unordered_map` | 插入引发 rehash | 所有迭代器失效，引用仍然有效 |
| `std::list` | 插入、删除 | 只有被删元素的迭代器失效 |

::: warn 清理不等于保留
`v.erase(it)` 之后 `it` 及其后的迭代器失效；`push_back` 触发扩容会使所有迭代器失效。把引用或指针存进成员、回调、缓存之前，要假定下一次修改容器会让它失效；需要跨修改遍历时，优先用下标，或每次重新获取迭代器。
:::

悬垂引用还有一种更隐蔽的来源：函数返回局部变量的引用，或者把局部变量的引用捕获进 lambda、线程、回调，等到执行时那个变量已经离开作用域。异步任务按值捕获整数通常安全，但捕获 `this`、引用或局部容器的指针时，必须保证任务在对象销毁前结束。

```cpp title="async_capture.cpp"
// async_capture.cpp
#include <future>
#include <iostream>

std::future<int> start(int value) {
    // 反例：若写成 [&value]，返回后引用悬垂
    return std::async(std::launch::async, [value] {
        return value * 2;
    });
}

int main() {
    std::cout << start(21).get() << '\n';
}
```

返回引用同理。函数返回局部变量的引用，编译可能只给警告；调用方拿到的是悬垂引用。要么返回按值，要么保证被引用的对象生命周期更长，例如静态对象或调用方持有的对象。

## 值语义的陷阱

对象切片发生在按值传递或赋值时：派生类对象被复制成基类对象，派生部分被丢弃，虚调用按基类分派。多态对象应以引用或指针传递；容器存多态对象时存 `std::unique_ptr<Base>`，不要存 `Base`。

```cpp title="slicing.cpp"
// slicing.cpp
#include <iostream>

struct Base {
    virtual ~Base() = default;
    virtual void name() const { std::cout << "Base\n"; }
};

struct Derived : Base {
    void name() const override { std::cout << "Derived\n"; }
};

void show_by_value(Base b) { b.name(); }
void show_by_ref(const Base& b) { b.name(); }

int main() {
    Derived d;
    Base copy = d;      // 切片：只复制 Base 部分
    copy.name();
    show_by_value(d);   // Base
    show_by_ref(d);     // Derived
}
```

需要复制时，如果派生类型有资源，按值传参会同时丢失重写后的行为；`Base copy = d;` 也可能悄悄触发切片。把基类拷贝构造设为受保护或删除，可以帮助在编译期拦住这类误用。

`operator[]` 不检查下标，越界是 UB；`at()` 检查并在越界时抛出 `std::out_of_range`。`std::map::operator[]` 的语义还多一层：键不存在时插入一个值初始化的元素。只读查询用 `find`、`contains`（C++20）或 `at`；需要“不存在才插入”时用 `try_emplace`，避免先默认构造再赋值。

```cpp title="lookup.cpp"
// lookup.cpp
#include <iostream>
#include <map>
#include <stdexcept>
#include <string>
#include <vector>

int main() {
    std::vector<int> v{10, 20, 30};
    std::cout << v[1] << ' ' << v.at(1) << '\n';
    try {
        std::cout << v.at(3) << '\n';
    } catch (const std::out_of_range& e) {
        std::cout << e.what() << '\n';
    }
    std::map<std::string, int> scores;
    scores["alice"] = 90;
    int a = scores["alice"];
    int b = scores["bob"];     // 不存在就插入默认值 0
    std::cout << a << ' ' << b << ' ' << scores.size() << '\n';
}
```

所有 `unordered_*` 容器都不保证迭代顺序，插入、删除、rehash 都可能改变遍历次序；依赖顺序时改用有序容器或对键排序。

`std::move` 本身不搬任何东西，它只是把表达式转成右值，让随后调用的移动构造或移动赋值有机会接管资源。移动后的对象仍然有效，但内容未指定，继续读取或拼接前要重新赋值；自移动赋值的结果同样未指定。需要表达“吃掉参数”的接口，按值接收再移动进成员更清晰。

`const` 成员函数里的 `mutable` 成员可以修改，常见于缓存、惰性计算与互斥量。`mutable std::mutex mu_;` 是合理设计；但 `mutable` 计数器若没有同步就会产生数据竞争，`const` 只表达逻辑不变，不等于线程安全。

## 裸指针、数组与所有权

`delete` 之后指针仍然保存旧地址，立刻置为 `nullptr` 是防御习惯，能防止重复 `delete`，却不能防止解引用悬垂指针；`delete nullptr` 本身合法且无效果。`new[]` 只能用 `delete[]` 释放，`new` 只能用 `delete`，混用是 UB；元素有析构函数时，用 `delete` 释放数组会漏掉后面的析构。标准容器与智能指针优先于手写配对。

```cpp title="delete_rules.cpp"
// delete_rules.cpp
#include <iostream>
#include <memory>

int main() {
    auto arr = std::make_unique<int[]>(4);
    arr[2] = 3;
    std::cout << arr[2] << '\n';
    int* p = new int(7);
    delete p;
    p = nullptr;       // 只防重复 delete，不防悬垂解引用
    // delete p;       // 反例：double free
    // 反例：new[] 分配却用 delete 释放
}
```

数组作为函数形参会退化成指针：`void f(int a[10])` 里的 `a` 类型是 `int*`，`sizeof(a)` 得到指针大小而不是 40。需要长度时用 `std::array<int, 10>`、`std::span<int, 10>`，或者额外传入长度；C++20 的 `std::span` 能把指针和长度合成一个参数。

`shared_ptr` 用控制块管理引用计数，两个对象互相持有对方的 `shared_ptr` 时计数永远不归零，形成循环引用。用 `weak_ptr` 打破其中一侧，需要访问时通过 `lock()` 临时提升为 `shared_ptr`；不涉及所有权的观察者一律用裸指针或引用，所有权用 `unique_ptr` 表达。

## ODR、头文件与链接

一个定义规则（ODR）要求类、模板、`inline` 函数、`inline` 变量在程序中的定义一致。把普通函数或非 `inline` 变量直接定义在头文件里，被两个源文件包含后，链接器会报重复定义；`static` 函数虽然能避开链接错误，却会让每个翻译单元各有一份副本与内部状态。

```cpp title="widget.hpp"
// widget.hpp
#pragma once
#include <string>

inline int version() { return 3; }  // 头文件中定义函数需 inline
inline int widget_count = 0;        // C++17：inline 变量
struct Widget {
    std::string name;
};
```

```cpp title="use_widget.cpp"
// use_widget.cpp
#include "widget.hpp"
#include <iostream>

int main() {
    Widget w{"demo"};
    std::cout << w.name << ' ' << version() << '\n';
    std::cout << widget_count << '\n';
}
```

循环包含的头文件通常会给出“类型不完整”的报错。解决办法是用前置声明打断依赖，把必要定义放到源文件；include guard（`#ifndef` / `#define` / `#endif`）或 `#pragma once` 防止同一翻译单元重复展开。`#pragma once` 简洁且主流编译器支持，但不是标准；include guard 可移植，注意宏名唯一。

::: tip 头文件的三条底线
放声明不放非 `inline` 定义；用 `#pragma once` 或 include guard；依赖关系用前置声明和拆分头文件拆成有向无环图。跨文件共享的可修改变量优先收进函数，或用 `inline` 变量并说明初始化顺序。
:::

## 隐式转换与语法细节

构造函数如果可以用一个实参调用，默认允许隐式转换；`explicit` 只对声明它的构造函数生效，能避免 `Meter m = 1.5` 这类意外构造，单参数构造函数通常应默认加 `explicit`。`nullptr` 是 `std::nullptr_t` 类型的空指针常量，能参与重载决策且不会与整数字面量混淆；`NULL` 通常是宏定义的 0，在重载 `f(int)` 与 `f(char*)` 时可能选错。

```cpp title="explicit.cpp"
// explicit.cpp
#include <iostream>

class Meter {
public:
    explicit Meter(double v) : value_(v) {}
    double value() const { return value_; }
private:
    double value_;
};

int read(const int* p) { return p ? *p : -1; }

int main() {
    Meter m = static_cast<Meter>(1.5);
    // Meter bad = 2.5;    // 错误：explicit 禁止隐式转换
    int x = 7;
    std::cout << m.value() << ' ' << read(&x) << ' ';
    std::cout << read(nullptr) << '\n';
}
```

`static` 局部变量的初始化在 C++11 起是线程安全的：多个线程首次同时调用，只有一个执行初始化，其他线程等待；初始化抛异常时，下次调用会重试。它常被用来实现线程安全的懒加载，比手写双重检查更简单。但静态对象的析构顺序跨翻译单元不确定，依赖其他全局对象时要小心。

```cpp title="static_init.cpp"
// static_init.cpp
#include <future>
#include <iostream>
#include <vector>

const std::vector<int>& table() {
    static const std::vector<int> data = [] {
        std::vector<int> v;
        for (int i = 0; i < 100; ++i) v.push_back(i * i);
        return v;
    }();
    return data;
}
int main() {
    auto a = std::async(std::launch::async, [] { return table().size(); });
    auto b = std::async(std::launch::async, [] { return table().back(); });
    std::cout << a.get() << ' ' << b.get() << '\n';
}
```

`char` 的符号性由实现决定，可能是 signed 也可能 unsigned，跨平台比较字节时用 `unsigned char` 或显式转换。整数除法向零截断，余数符号与被除数一致，`-7 / 2` 得 `-3`、`-7 % 2` 得 `-1`。浮点数不要用 `==` 比较，改用容差判断，例如 `std::abs(a - b) < 1e-9`；`-ffast-math` 会牺牲 NaN、Inf 与精度保证，数值代码不要打开。`switch` 忘记 `break` 会落入下一个分支，除非是故意贯穿，否则编译器会警告。输出换行优先 `'\n'`，`std::endl` 每次都会 flush，循环里用它会显著拖慢输出。

```cpp title="details.cpp"
// details.cpp
#include <cmath>
#include <iostream>
#include <string>
#include <unordered_map>

int main() {
    std::unordered_map<std::string, int> m{{"a", 1}, {"b", 2}};
    for (const auto& [k, v] : m) std::cout << k << v << ' ';
    std::cout << '\n';        // 迭代顺序不确定

    char c = '\xff';
    std::cout << static_cast<int>(c) << '\n';    // 符号性由实现定义

    int neg = -7;
    std::cout << neg / 2 << ' ' << neg % 2 << '\n';   // -3 -1

    double sum = 0.1 + 0.2;
    std::cout << (std::abs(sum - 0.3) < 1e-12) << '\n';

    int x = 2;
    switch (x) {
    case 1: std::cout << "one\n"; break;
    case 2: std::cout << "two\n"; break;
    default: break;
    }
    std::cout << "line" << std::endl;    // endl 会 flush
}
```

## 高频面试题

| 问题 | 一句话答案 |
| --- | --- |
| C 与 C++ 的区别？ | C++ 在 C 基础上加入类、模板、异常、命名空间、引用、重载、RAII 与标准库；它不是 C 的超集。 |
| 指针与引用有什么区别？ | 指针可为空、可改指向、可多级；引用必须绑定对象、绑定后不可换，通常更安全，但也能悬垂。 |
| `new`、`delete` 与 `malloc`、`free` 有什么区别？ | `new` 分配并构造、`delete` 析构并释放；`malloc` 只分配裸内存，需要手动调用构造与析构。 |
| 虚函数表是什么？ | 每个多态类一张表，表项是虚函数地址；对象里存指向表的指针，虚调用经表间接分派，多态基类需虚析构。 |
| 空类的 `sizeof` 是多少？为什么？ | 通常为 1，保证不同对象有不同地址；空基类优化可让派生类不额外占空间。 |
| 拷贝构造与移动构造有什么区别？ | 拷贝从已有对象复制资源，移动接管右值对象的资源；移动通常更便宜，应声明 `noexcept`。 |
| `const` 有哪些用法？ | 修饰变量、指针与引用、成员函数、参数与返回值，核心是表达“不可修改”并用编译器检查。 |
| `static` 有哪些用法？ | 函数内静态局部变量、文件或命名空间作用域的内部链接、类的静态成员；局部静态在 C++11 起线程安全初始化。 |
| `inline` 有什么意义？ | 允许函数、变量在多个翻译单元定义并合并；也是给优化器的内联建议，但不是强制。 |
| STL 容器底层是什么？ | `vector`、`array`、`deque` 为连续或分段连续数组，`list` 为双向链表，`map`、`set` 为红黑树，`unordered_*` 为哈希桶。 |
| `shared_ptr` 为什么循环引用？ | 两个对象互相持有 `shared_ptr`，引用计数永远不归零；用 `weak_ptr` 打破其中一侧即可。 |
| `noexcept` 有什么用？ | 声明函数不抛异常；让容器在扩容时放心移动、避免运行时开销，但若真的抛出会直接终止程序。 |
| RVO 是什么？ | 返回值优化或拷贝消除，允许把返回的局部对象直接构造在调用方空间；C++17 起部分场景保证省略。 |
| `std::move` 做了什么？ | 只是把表达式转为右值引用，本身不移动；真正的移动由随后调用的移动构造或移动赋值完成。 |

::: key 回答面试题的顺序
先给定义，再讲机制，最后说适用场景与例外。例如“`std::move` 是什么”，先答它是把表达式转换为右值引用的类型转换，再说明真正搬资源的是移动构造，最后补一句“移动后的对象有效但未指定，别继续依赖其值”。
:::

## 小结

- 未定义行为没有可预测结果，编译器可以基于它不会发生来优化；越界、悬垂、有符号溢出、未初始化读取是高频来源。
- 容器修改会让迭代器、指针、引用失效；遍历中删除用 `erase` 的返回值，跨修改不要保存指向元素的引用。
- 返回局部变量的引用、把局部变量按引用捕获进异步任务，都会产生悬垂；异步数据按值捕获，或用 `shared_ptr` 管理生命周期。
- 多态对象按引用或指针使用，避免对象切片；`operator[]` 不检查，`at()` 才抛异常，`map::operator[]` 会插入默认值。
- `new[]` 配 `delete[]`，`new` 配 `delete`；`delete` 后置空只防重复释放，不防悬垂解引用；数组形参会退化为指针。
- 头文件只放声明和 `inline` 定义；用 include guard 或 `#pragma once`，用前置声明打破循环依赖。
- 单参数构造函数加 `explicit`，空指针用 `nullptr`；`char` 符号性、整数除模、浮点比较、`switch` 贯穿、`std::endl` 都是经常踩到的细节。
- `std::move` 只是类型转换；移动后的对象有效但未指定。局部静态变量的初始化自 C++11 起线程安全。
