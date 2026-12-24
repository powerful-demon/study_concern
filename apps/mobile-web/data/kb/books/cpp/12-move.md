一个按值返回 `std::vector<std::string>` 的函数，看起来每次调用都要复制十万个字符串，实测却几乎是常数时间。答案有两半：一半是移动，一半是拷贝消除。移动把“复制数据”变成“偷走指针”，而 RVO 让很多临时对象连构造函数都不调用。理解这套机制的第一块砖，是区分表达式是左值还是右值。

## 拷贝的代价

拷贝一个 `vector`，要分配同样大小的缓冲并逐个构造元素；如果元素是 `std::string`，每个字符串还要再复制自己的字符数组。数据量越大，代价越接近 O(n) 的堆分配与内存带宽。而移动只需把指针、大小、容量这三样搬过去，再把源对象置空，代价是常数级。

```cpp title="copy_cost.cpp"
#include <iostream>
#include <string>
#include <utility>
#include <vector>

int main() {
    std::vector<std::string> a(100000, "hello");
    std::vector<std::string> b = a;             // 深拷贝
    std::vector<std::string> c = std::move(a);  // 搬移指针
    std::cout << b.size() << ' ' << c.size() << '\n';
    std::cout << a.size() << '\n';  // 有效但未指定
}
```

但移动不是总比拷贝快：`std::array<int, 10000>` 没有可偷的指针，它的移动就是逐元素复制；`std::string` 在短字符串优化范围内同样要拷贝字符。移动的优势来自“持有资源、可以转移资源”的类型，而不是名字里带 move。

## 值类别：左值、右值与将亡值

C++ 按“有没有身份”和“能不能移动”两个维度把表达式分为五类。理解这张表，后面所有规则都能推出来。

| 类别 | 说明 | 例子 |
| --- | --- | --- |
| lvalue | 有名字、可取地址，如变量与解引用 | `x`、`a[0]`、`*p` |
| prvalue | 纯右值，临时计算结果 | `42`、`x + 1`、按值返回的函数调用 |
| xvalue | 将亡值，可以被移动的对象 | `std::move(x)`、返回 `T&&` 的函数调用 |
| glvalue | lvalue 与 xvalue 的统称，有身份 | 任何可取地址的表达式 |
| rvalue | prvalue 与 xvalue 的统称，可绑定右值引用 | 临时对象、`std::move(x)` |

左值引用 `T&` 只能绑定左值；右值引用 `T&&` 只能绑定右值；`const T&` 是特例，左右值都能绑定，这也是它成为只读参数默认选择的原因。重载可以根据实参的值类别选择不同版本：前者保留对象，后者允许掏空对象。

```cpp title="refs.cpp"
#include <iostream>
#include <string>

void take(std::string& s) { std::cout << "lvalue\n"; }
void take(std::string&& s) { std::cout << "rvalue\n"; }

int main() {
    std::string a = "hello";
    take(a);              // 左值
    take("world");        // 临时对象，右值
    take(std::move(a));   // 显式转为右值
    std::cout << a.size() << '\n';
}
```

## 移动构造与移动赋值

移动构造函数接收 `T&&`，从源对象“偷”走资源，并把源对象置为合法状态。移动赋值运算符还要处理自赋值，并释放自己已有的资源。写对这两个函数的关键是 `noexcept` 与置空源对象：前者让容器敢于在扩容时使用移动，后者避免一个资源被两个对象重复释放。

```cpp title="move_ctor.cpp"
#include <iostream>
#include <utility>

class Buffer {
public:
    explicit Buffer(int n) : n_(n), data_(new int[n]) {}
    ~Buffer() { delete[] data_; }
    Buffer(const Buffer&) = delete;
    Buffer& operator=(const Buffer&) = delete;
    Buffer(Buffer&& o) noexcept
        : n_(o.n_), data_(o.data_) {
        o.data_ = nullptr;
        o.n_ = 0;
    }
    Buffer& operator=(Buffer&& o) noexcept {
        if (this != &o) {
            delete[] data_;
            n_ = o.n_;
            data_ = std::exchange(o.data_, nullptr);
            o.n_ = 0;
        }
        return *this;
    }
    int size() const { return n_; }
private:
    int n_;
    int* data_;
};

int main() {
    Buffer a(10), b(std::move(a));
    Buffer c(1);
    c = std::move(b);
    std::cout << a.size() << ' ' << c.size() << '\n';
}
```

`std::exchange(o.data_, nullptr)` 一步完成“读出旧值并写入新值”，移动赋值里尤其好用。`noexcept` 不是装饰：标准容器在做扩容和重新排序时，会检查元素的移动构造是否 `noexcept`，否则宁可拷贝。

## std::move 不移动任何东西

`std::move(x)` 的定义是 `static_cast<T&&>(x)`，它只做一次类型转换，把表达式标记为“可以被移动”。真正发生移动，是接收这个右值引用的移动构造函数或移动赋值运算符被调用的时候。单纯写 `std::move(x)` 而不交给任何接收者，对象不会有任何变化。

```cpp title="move_is_cast.cpp"
#include <utility>

int main() {
    int x = 42;
    int&& r = std::move(x);   // 只是类型转换
    r = 43;                   // 仍在操作 x
    return x == 43 ? 0 : 1;
}
```

::: note 移动之后的对象仍然合法
标准保证被移动的对象处于“有效但未指定的状态”：可以安全地赋值、销毁、调用不依赖值的不变式成员函数，但不应假设内容。`int` 这类平凡类型移动后仍是原值；`vector` 的移动通常把源清空，但标准没有强制。对同一个对象连续 `std::move` 两次并不会第一次就“偷走”，只是执行两次移动，具体结果取决于类型。
:::

对 `const` 对象调用 `std::move` 得到 `const T&&`，它无法绑定到 `T&&`，只能绑定 `const T&`，于是调用的还是拷贝构造。给成员函数加 `const` 会让 `std::move(member)` 在返回时失效，这是常见的性能 bug。需要真正转移时，确保对象本身不是 `const`。

## 完美转发与 std::forward

写一个转发函数，把实参原样传给下层函数，同时保留它的值类别，这就是完美转发。形参写 `T&&` 且 `T` 是模板参数时，它是**转发引用**，会根据实参自动推导；函数内部再用 `std::forward<T>(x)` 还原实参原本是左值还是右值。

```cpp title="forwarding.cpp"
#include <iostream>
#include <string>
#include <utility>

void process(std::string&) { std::cout << "lvalue\n"; }
void process(std::string&&) { std::cout << "rvalue\n"; }

template <class T>
void relay(T&& x) {
    process(std::forward<T>(x));   // 保留值类别
}

int main() {
    std::string s = "hi";
    relay(s);                 // 左值
    relay(std::string("x"));  // 右值
}
```

推导规则可以由引用折叠推出：`T` 推导为 `std::string&` 时，`T&&` 折叠成 `std::string&`；`T` 推导为 `std::string` 时，`T&&` 就是右值引用。`std::forward` 仅在转发引用上使用；对非模板的普通 `T&&` 使用它没有意义，直接 `std::move` 反而更清楚。

| 实参 | `T` 推导为 | 形参类型 | `forward<T>(x)` |
| --- | --- | --- | --- |
| 左值 `s` | `std::string&` | `std::string&` | 左值 |
| 右值 `std::string{}` | `std::string` | `std::string&&` | 右值 |
| `const` 左值 | `const std::string&` | `const std::string&` | `const` 左值 |

::: warn 转发引用的两个前提
`T&&` 成为转发引用有两个条件：参数必须有模板参数 `T`，并且写法必须正好是 `T&&`。`std::vector<T>&&`、`const T&&` 都不是转发引用，只是普通的右值引用。另外 `forward` 只能转发一次，同一个参数既转发给函数 A 又转发给函数 B 时，第一次可能已经把它移走。
:::

## 返回局部对象与拷贝消除

返回局部变量时，编译器可以直接在调用方的存储上构造结果，省掉临时对象和移动，这叫 NRVO。C++17 起，返回 prvalue（如 `return std::string("x");`）的拷贝消除是**强制**的，连可观察的拷贝构造都不调用；NRVO 针对有名字的局部变量，是允许但不强制的优化，主流编译器都会做。

```cpp title="return_rvo.cpp"
#include <iostream>
#include <string>
#include <utility>

std::string make_name() {
    std::string s = "alice";
    return s;             // NRVO
}

std::string bad_move() {
    std::string s = "bob";
    return std::move(s);  // 阻止 NRVO
}

int main() {
    std::cout << make_name() << ' ' << bad_move() << '\n';
}
```

::: warn 不要 return std::move(局部变量)
对局部变量写 `return std::move(s)`，会把本来可以省略的构造变成一个移动构造，阻止 NRVO，还让返回值不再能享受拷贝消除。直接 `return s;` 即可；只有返回成员变量或参数时才需要显式 `std::move`。`std::move_if_noexcept` 在移动可能抛出且类型可拷贝时返回左值，让调用方退回拷贝，容器扩容内部就用它做决策。
:::

## noexcept：扩容时移动还是拷贝

`vector` 扩容时要把旧元素搬到新缓冲。如果搬运过程中某个移动构造函数抛出异常，旧缓冲已经被破坏、新缓冲又构造了一半，容器无法回到原状。为了保持强异常安全，标准库规定：只有在移动构造不会抛异常，或类型根本不可拷贝时，才使用移动；否则改用拷贝，因为拷贝失败时旧元素原封不动。

```cpp title="noexcept_move.cpp"
#include <iostream>
#include <type_traits>
#include <vector>

struct Good {
    Good() = default;
    Good(Good&&) noexcept = default;
    Good(const Good&) = default;
};

struct Bad {
    Bad() = default;
    Bad(Bad&&) noexcept(false) {}
    Bad(const Bad&) = default;
};

int main() {
    std::cout << std::is_nothrow_move_constructible_v<Good>
              << ' ' << std::is_nothrow_move_constructible_v<Bad>
              << '\n';
    std::vector<Bad> v(2);
    v.push_back(Bad{});   // 扩容时退回拷贝
    std::cout << v.size() << '\n';
}
```

::: tip 移动操作尽量标 noexcept
标准容器的容器类本身（如 `std::vector`、`std::string`）的移动都是 `noexcept`，这也是它们能高效地移动进其他容器的原因。自定义类型的移动构造与移动赋值如果确实不抛异常，就加上 `noexcept`；否则一旦放进 `vector`，扩容时可能被悄悄降级成拷贝。C++20 中用 `= default` 声明的移动，只要成员满足条件，会自动带上合适的 `noexcept`。
:::

## Rule of Three、Five 与 Zero

只要类直接管理裸资源（指针、文件句柄、锁），就需要成套地定义特殊成员。C++11 之后还要考虑移动；而写对的终极形态是让类不直接管理资源，交给标准库的 RAII 成员，特殊成员一个都不写。

| 规则 | 内容 | 适用 |
| --- | --- | --- |
| Rule of Three | 析构、拷贝构造、拷贝赋值三者只要有一个自定义，另外两个也要考虑 | 手动管理资源的类 |
| Rule of Five | 在 Three 基础上再加移动构造与移动赋值 | 资源可转移、需要高效移动 |
| Rule of Zero | 不声明任何特殊成员，资源交给 RAII 成员 | 绝大多数新代码 |

声明了用户自定义的析构函数、拷贝构造函数或拷贝赋值运算符时，隐式移动构造与移动赋值**不会再被声明**，右值实参于是回退到拷贝；成员不可移动（如 `const` 成员、引用成员）或显式 `= delete` 时，移动才是真正被删除。C++11 曾把这种隐式移动的抑制标为弃用，C++20 后仍建议显式写清意图。

```cpp title="fallback_copy.cpp"
#include <iostream>
#include <utility>

struct HasDtor {
    ~HasDtor() {}
    HasDtor() = default;
    HasDtor(const HasDtor&) {
        std::cout << "copy\n";
    }
};

int main() {
    HasDtor a;
    HasDtor b = std::move(a);   // 移动构造未声明，选中拷贝
}
```

::: key 先想 Rule of Zero
需要写析构函数时，先问能不能换成 `std::unique_ptr`、`std::vector`、`std::string` 这些成员。能换就换，类里不出现裸 `new`/`delete`，Rule of Five 自然不必手写，也不会漏掉异常安全和自赋值这类边角。
:::

## 小字符串优化与移动后的状态

`std::string` 的实现普遍带有小字符串优化（SSO）：一定长度以内的字符串直接存放在对象内部，不申请堆内存。因此移动一个短字符串常常只是拷贝内部小缓冲，而不是 O(1) 的指针转移；长字符串的移动才真正只搬指针。SSO 是实现的常见做法，标准没有规定阈值。

```cpp title="sso_demo.cpp"
#include <iostream>
#include <string>

int main() {
    std::string s = "hello";   // 短串通常直接存在对象内
    std::string t = std::move(s);
    std::cout << t << ' ' << sizeof(s) << '\n';
}
```

移动后的对象处于有效但未指定的状态。要继续使用，先明确地重新赋值或清空；被移走的容器通常为空但不必依赖这一点。标准库容器保证移动后可以安全地 `clear`、赋值、比较或析构，引用、迭代器则不再有效。

```cpp title="moved_from.cpp"
#include <iostream>
#include <string>
#include <utility>

int main() {
    std::string s = "hello";
    std::string t = std::move(s);
    s.clear();              // 重新初始化
    s += "world";
    std::cout << t << ' ' << s << '\n';
    // 标准只保证 s 处于有效但未指定的状态
}
```

## 小结

- 移动的收益来自资源转移，拷贝的代价是分配与逐字节复制；平凡类型和小字符串可能没有收益。
- 表达式分为 lvalue、prvalue、xvalue，glvalue 与 rvalue 是它们的并集；右值引用绑定右值。
- 移动构造与移动赋值偷取资源并置空源对象，自赋值需要检查，两个操作都应尽量标 `noexcept`。
- `std::move` 只是转换成右值引用；对 `const` 对象使用会退回拷贝，转发引用之外的 `T&&` 不是转发引用。
- `std::forward<T>` 在模板中保留实参的值类别，只在转发引用上使用。
- 返回局部对象直接 `return s`，NRVO 与 C++17 的强制拷贝消除比手写移动更快。
- 容器扩容只在移动不抛异常或不可拷贝时使用移动；`noexcept` 决定性能路径。
- Rule of Zero 是默认目标：声明了析构或拷贝会把隐式移动变没，被移动对象处于有效但未指定的状态。
