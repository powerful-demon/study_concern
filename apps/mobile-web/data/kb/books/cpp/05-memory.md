一个函数返回局部数组的首地址，调用方拿到指针后写入数据。这样的程序在调试构建下往往能跑完，换成优化构建、换一个编译器或换一台机器才暴露问题。故障的根源不在优化器：指针所指向的对象在函数返回时已经结束生命，剩下的只是一个数值上仍然有效的地址。

对象占用的**存储**何时存在，与存放在其中的**对象**何时活着，是两个必须分开的概念。指针、引用和值只是访问对象的三条路径，它们在可空性、能否重绑定和生命周期约束上各不相同。把存储、生存期与间接访问放在一起，`new`/`delete`、数组退化和悬垂这些问题才有统一的解释。

## 指针与引用：两种间接访问

指针是一个保存地址的对象，`&` 取得对象地址，`*` 通过地址访问对象。指针可以拷贝、留下悬空的空值、重新指向别的对象，也能做算术。引用是对象的别名，在初始化时绑定，此后每一次使用都等同于使用被绑定的对象；引用不能改成绑定另一个对象，合法代码里也不存在“空引用”。

```cpp title="reference_vs_pointer.cpp"
#include <iostream>

void bump(int& value) { ++value; }
void bump_ref(int* value) { ++*value; }

int main() {
    int a = 1;
    int b = 2;
    int& ref = a;          // ref 是 a 的别名
    ref = b;               // 赋值；不是让 ref 改绑到 b
    std::cout << a << ' ' << b << '\n';  // 2 2

    int* ptr = &a;
    ptr = &b;              // 指针可以改指向
    bump(a);
    bump_ref(ptr);
    std::cout << a << ' ' << b << '\n';  // 3 3
}
```

| 特性 | `T*` | `T&` |
| --- | --- | --- |
| 是否可为空 | 可以 | 不可以（正规代码不构造空引用） |
| 能否改指其他对象 | 能 | 不能，初始化即绑定 |
| 是否必须初始化 | 可以延后赋值 | 必须初始化 |
| 自增 `++p` 的含义 | 指向下一个元素 | 所指对象自增 |
| `sizeof` | 指针自身大小 | 所指对象大小 |
| 指针算术 | 支持 | 不支持 |
| 常见接口语义 | 可选、需要重绑定、C 接口 | 必选对象、输出参数 |

::: tip 参数该用哪种间接访问
`T&` 表示“必须存在、允许修改”的对象，用于输出参数；`const T&` 表示只读且不拷贝，能同时绑定左值和临时对象；`T*` 表示“可能为空”或“需要换指向”，常见于 C 风格接口和可选的输出参数。为了避开拷贝而随手改用指针，通常只会把空指针检查扩散到调用方。
:::

## const 与指针的四种组合

`const` 靠近谁，约束的就是谁。从右向左读声明最不容易出错：`const int* const p` 中右边的 `const` 约束指针 `p` 本身，左边的 `const` 约束 `p` 指向的 `int`。`const int* p` 与 `int const* p` 完全等价。

| 写法 | 约束对象 | 能否改所指对象 | 能否改指针 |
| --- | --- | --- | --- |
| `int* p` | 无 | 能 | 能 |
| `const int* p` | 所指对象只读 | 不能 | 能 |
| `int* const p` | 指针本身只读 | 能 | 不能 |
| `const int* const p` | 两者都只读 | 不能 | 不能 |

```cpp title="const_pointers.cpp"
#include <iostream>

int main() {
    int value = 1;
    const int* to_const = &value;  // 不能通过它改写 value
    int* const fixed = &value;     // fixed 永远指向 value
    const int* const frozen = &value;

    // *to_const = 2;   // 错误：所指对象只读
    // fixed = nullptr; // 错误：指针本身只读
    *fixed = 3;
    std::cout << *to_const << ' ' << *frozen << '\n';
}
```

函数参数里的顶层 `const` 会被忽略：`void f(int* const p)` 与 `void f(int*)` 声明的是同一个函数，不能用来区分重载。`const` 成员函数里的 `this` 类型是 `const T*`，这一点在第 06 章展开。

## 栈与堆

局部变量和参数使用自动存储期，通常放在调用栈的栈帧里。进入作用域时获得存储，初始化后对象开始生存，离开作用域时按构造的逆序析构并释放存储。栈的分配只是调整指针，速度很快，但容量有限：常见桌面平台的主线程栈为几 MB，超大局部数组和过深的递归都可能触发栈溢出。大块数据应放进 `std::vector` 等堆上容器。

堆上的对象使用动态存储期，由 `new` 表达式获得。`new T(args)` 先分配足够且对齐的存储，再在该存储上构造 `T`；`delete p` 先调用析构函数，再释放存储。`new` 失败默认抛出 `std::bad_alloc`，也可以用 `new (std::nothrow)` 让失败返回空指针。分配与释放跨越了对象生命周期，所有权落在程序员手里，这正是内存错误的主要来源。

```cpp title="new_delete.cpp"
#include <iostream>

struct Tracked {
    int value;
    explicit Tracked(int v) : value(v) {}
    ~Tracked() { std::cout << "destroy " << value << '\n'; }
};

int main() {
    int* single = new int(42);
    delete single;

    Tracked* arr = new Tracked[3]{Tracked(1), Tracked(2), Tracked(3)};
    delete[] arr;   // 必须与 new[] 配对
}
```

::: danger 配对规则不是风格建议
`new` 必须配 `delete`，`new[]` 必须配 `delete[]`，`malloc` 必须配 `free`，三者不可混用。用 `delete` 释放 `new[]` 得到的数组，或对同一地址释放两次，都是未定义行为；很多分配器在错误发生时不报错，只在进程退出时报告堆损坏。删除空指针是安全的，但删除之后继续访问或再次删除并不安全。
:::

## 数组退化与指针算术

数组名在大多数表达式中会转换成指向首元素的指针，这个转换叫数组退化。函数形参写成 `int a[]` 时，实际类型是指针，函数内部无法从形参得知元素个数。指针算术只在同一个数组（含尾后位置）之内有定义：`p + n` 移动到第 `n` 个元素，两个指针相减得到元素个数，类型为 `std::ptrdiff_t`；尾后指针可以用来比较和求差，但不能解引用。

```cpp title="array_decay.cpp"
#include <cstddef>
#include <iostream>
#include <iterator>

void takes_pointer(int* p) {
    std::cout << sizeof(p) << '\n';   // 指针自身的大小
}

int main() {
    int data[] = {10, 20, 30, 40};
    std::cout << sizeof(data) << '\n';  // 整个数组的字节数
    takes_pointer(data);                // 退化为 &data[0]

    int* end = data + std::size(data);  // 尾后指针合法
    std::cout << end - data << '\n';    // 4
    std::cout << *(data + 2) << '\n';   // 30
}
```

::: note 长度要单独传递
C++17 起可以用 `std::size` 求内置数组长度，但进入函数后数组已经退化为指针。保留长度和边界的现代做法是 `std::span`（C++20），它同时接受数组和连续容器，不拥有数据。`std::span` 不会检查越界，越界访问依然是未定义行为。
:::

```cpp title="span_view.cpp"
#include <iostream>
#include <span>
#include <vector>

int sum(std::span<const int> values) {
    int total = 0;
    for (int value : values) {
        total += value;
    }
    return total;
}

int main() {
    std::vector<int> vec{1, 2, 3, 4};
    int raw[] = {5, 6};
    std::cout << sum(vec) << ' ' << sum(raw) << '\n';
}
```

## nullptr 与空指针

空指针常量在历史上写成 `0` 或宏 `NULL`，而 `NULL` 在不同平台上可能是 `0` 也可能是 `0L`。这种类型含糊会在重载时选出意料之外的函数：面对 `f(int)` 与 `f(char*)`，传入 `NULL` 往往调用 `f(int)`。C++11 引入的 `nullptr` 类型为 `std::nullptr_t`，能转换为任意指针类型，也能和任意指针比较，不会伪装成整数。

```cpp title="nullptr.cpp"
#include <cstddef>
#include <iostream>

void pick(int) { std::cout << "int\n"; }
void pick(std::nullptr_t) { std::cout << "nullptr\n"; }
void pick(const char*) { std::cout << "char*\n"; }

int main() {
    pick(nullptr);  // 明确调用 nullptr 重载
    pick(0);        // 调用 int 重载
    int* p = nullptr;
    if (!p) {
        std::cout << "null\n";
    }
    delete p;       // 删除空指针是安全的
}
```

新代码统一写 `nullptr`，判断空指针写 `if (p)`，比较写 `p != nullptr`。不要把 `NULL` 传给模板参数，否则推导出的类型会随平台实现漂移；也不要在删除后保留指针再去访问，删除不会把指针自动清空。

## 地址、对齐与内存布局

每个类型都有对齐要求，即对象地址必须是某个值的倍数。编译器会在结构体成员之间和末尾插入填充字节，让数组中的后继元素仍然满足对齐。`alignof(T)` 查询对齐，`alignas(n)` 提高变量、成员或类型的对齐要求。`sizeof` 包含填充，所以不要假设相邻成员之间没有空隙，也不要指望用 `memcpy` 把结构体直接映射到文件格式。

```cpp title="alignment.cpp"
#include <cstdint>
#include <iostream>

struct Plain {
    char c;
    int i;
};

struct alignas(16) Wide {
    float values[4];
};

int main() {
    std::cout << alignof(int) << ' ' << alignof(Plain) << '\n';
    std::cout << sizeof(Plain) << ' ' << sizeof(Wide) << '\n';
    alignas(32) unsigned char buffer[64];
    auto addr = reinterpret_cast<std::uintptr_t>(buffer);
    std::cout << addr % 32 << '\n';
}
```

| 类型 | 常见大小 | 常见对齐 | 说明 |
| --- | --- | --- | --- |
| `char` | 1 | 1 | 按定义 `sizeof(char)` 为 1 |
| `int` | 4 | 4 | 具体值由 ABI 决定 |
| `long long` | 8 | 8 | 至少 64 位 |
| `double` | 8 | 8 | 浮点格式随平台变化 |
| 任意指针 | 8 | 8 | 64 位目标上通常是 8 |

::: warn 不要依赖具体偏移
`reinterpret_cast` 到 `std::uintptr_t`、用字节指针遍历对象、按固定偏移解析结构体，都只在特定 ABI 上成立。对齐不足的地址上做带类型的访问是未定义行为。需要原始字节时用 `std::byte`；需要在一块既有存储上显式构造对象时用 placement new：`new (buffer) T(args)`，并记得手动调用析构，C++20 的 `std::construct_at` 与 `std::destroy_at` 更安全。各平台的大小与对齐可用 `static_assert` 固定下来。
:::

## 对象生命周期

存储期描述存储从获得到释放的时间段，生存期描述对象从构造完成到析构开始的阶段。两者不必重合：`alignas` 的字节数组可以先有存储而没有对象，`new` 可以在其中构造对象；`delete` 之后存储已经释放，对象也已经结束。局部对象的生存期到作用域末尾，成员按声明顺序在构造函数体执行前初始化、在析构函数体执行后按逆序销毁。临时对象的默认生存期到完整表达式结束，绑定到局部 `const` 引用或右值引用时会延长到该引用的生存期。

| 存储期 | 获得方式 | 结束时机 | 典型例子 |
| --- | --- | --- | --- |
| 自动 | 进入局部作用域 | 离开作用域 | `int x;`、函数参数 |
| 静态 | 程序启动时或首次执行声明时 | 程序结束时（含 `main` 返回后） | 全局变量、`static` 局部 |
| 线程 | 线程启动时 | 线程结束时 | `thread_local` 变量 |
| 动态 | `new` 或分配器 | 显式 `delete` 或所有权对象析构 | `new T` |

```cpp title="lifetime.cpp"
#include <iostream>
#include <string>
#include <utility>

struct Probe {
    std::string name;
    explicit Probe(std::string n) : name(std::move(n)) {
        std::cout << "construct " << name << '\n';
    }
    ~Probe() { std::cout << "destroy " << name << '\n'; }
};

int main() {
    Probe outer("outer");
    {
        Probe inner("inner");
        std::cout << inner.name << '\n';
    }
    std::cout << "block done\n";
    static Probe shared("static");
}
```

## 悬垂指针与悬垂引用

指针或引用仍然指向一块“地址看起来没变”的存储，但那里的对象已经结束或存储已经被复用，这就是悬垂。典型来源有：返回局部变量的地址或引用；`delete` 之后继续访问；容器扩容后仍持有指向旧存储的指针、引用或迭代器；把局部变量的引用存进生命周期更长的对象。

```cpp title="dangling.cpp"
#include <iostream>
#include <string>
#include <vector>

const std::string& bad_name() {
    std::string local = "temporary";
    return local;   // 返回后 local 已销毁
}

int main() {
    std::vector<int> numbers{1, 2, 3};
    int* data = numbers.data();
    std::cout << data[0] << '\n';  // 扩容前有效
    numbers.reserve(1024);   // 重新分配，data 失效
    // std::cout << *data;   // 未定义行为
    // const std::string& name = bad_name();  // 悬垂引用
    std::cout << numbers[0] << '\n';
}
```

避免悬垂靠约定与工具双管齐下：按值返回；容器变动后重新获取指针，或者保存下标与迭代器范围；不要把引用成员绑定到临时对象；对可疑路径开启 AddressSanitizer 或 Dr. Memory。C++ 标准不要求悬垂访问立即崩溃，未定义行为可能表现为读旧值、随机值或看似正常，因此“测试通过”不构成证据。

## 从裸 new 到 RAII

裸 `new` 的问题不只是忘记 `delete`：异常或早退会跳过清理代码，拷贝一个持有裸指针的对象会导致重复释放，所有权在参数之间传递时难以追踪。RAII（资源获取即初始化）把资源的释放绑定到对象析构：资源在构造时取得，在析构或所有权转移时释放，局部对象离开作用域时由语言保证调用析构函数。标准容器、`std::string`、`std::unique_ptr` 都是这一模式的产物。

```cpp title="raii_compare.cpp"
#include <memory>
#include <string>
#include <vector>

void manual_style() {
    std::string* text = new std::string("hello");
    if (text->empty()) {
        delete text;   // 每条路径都要记得释放
        return;
    }
    delete text;
}

void raii_style() {
    auto text = std::make_unique<std::string>("hello");
    std::vector<std::string> names{"a", "b"};
    if (names.empty()) {
        return;        // text 与 names 自动清理
    }
}

int main() {
    manual_style();
    raii_style();
}
```

::: ok 现代 C++ 的默认选择
优先用值语义和标准容器管理动态存储，让 `std::vector` 负责数组扩容、让 `std::string` 负责字符缓冲；确实需要独占的动态对象时用 `std::unique_ptr`，共享所有权才考虑 `std::shared_ptr`。裸 `new`/`delete` 只应出现在自己实现资源封装的最底层，并且要与析构函数、拷贝和移动策略一起设计。智能指针与所有权设计留到第 11 章，移动语义留到第 12 章。
:::

## 小结

- 指针可空、可重绑定、可做算术；引用初始化后始终绑定同一对象；`const` 的位置决定约束的是所指对象还是指针本身。
- 栈分配快但容量有限；堆允许对象跨越作用域，代价是管理所有权；`new`/`delete` 与 `new[]`/`delete[]` 必须严格配对，混用和重复释放都是未定义行为。
- 数组在表达式中退化为指针，函数形参无法保留长度；需要长度时用 `std::size`、`std::span` 或容器。
- 空指针统一用 `nullptr`；`sizeof` 包含填充，类型的大小与对齐随 ABI 变化；原始字节用 `std::byte`，对齐要求用 `alignof`/`alignas` 明确表达。
- 生存期由构造和析构界定，与存储的存续不必重合；返回局部对象、跨扩容缓存引用、删除后继续访问都会产生悬垂。
- 构造和析构期间调用虚函数不会分派到派生类；显式析构与 placement new 必须自己保证恰好析构一次。
- 默认用容器与智能指针表达所有权，把裸 `new`/`delete` 收拢到资源封装的底层，这是 RAII 与 Rule of Zero 的起点。
