一个只带一个 `int*` 成员的类，不写拷贝构造函数时看起来完全正常：两个对象各自“拥有”一块堆内存，构造、析构和赋值都能通过编译。程序运行到它们离开作用域，同一个堆块被释放两次，堆管理器报错；若两次释放之间夹着构造，问题还可能表现为数据串改。类把数据和行为放进同一个类型，但不会自动替你决定拷贝是什么语义、资源由谁释放、哪些转换可以隐式发生。

对象模型要回答三个问题：对象里有哪些数据、谁有权访问它们；对象怎样被创建、复制、移动和销毁；函数调用时用对象自身还是显式传入的对象。下面的内容围绕这三个问题展开，最后落到一个可维护的类应当遵守的最小规则集。

## 从 struct 到 class

`class` 与 `struct` 的唯一语法差别是默认访问控制：`class` 的成员默认 `private`，`struct` 的成员默认 `public`；默认继承也分别对应 `private` 与 `public`。两者都能有构造函数、成员函数、静态成员和继承关系。常见约定是用 `struct` 表达没有不变式的数据聚合，用 `class` 表达有封装和不变式约束的抽象。

| 项目 | `class` | `struct` |
| --- | --- | --- |
| 默认成员访问 | `private` | `public` |
| 默认继承方式 | `private` | `public` |
| 典型用途 | 有不变式的抽象、资源管理 | 纯数据聚合、标签类型 |

```cpp title="counter.cpp"
#include <iostream>

class Counter {
public:
    void increment() { ++count_; }
    int value() const { return count_; }
private:
    int count_ = 0;
};

struct Point { int x = 0; int y = 0; };

int main() {
    Counter c;
    c.increment();
    Point p{3, 4};
    std::cout << c.value() << ' ' << p.x << ' ' << p.y << '\n';
}
```

每个非静态成员函数都隐含一个名为 `this` 的参数，它指向调用该函数的对象。在非 `const` 成员函数里 `this` 的类型是 `Counter*`，在 `const` 成员函数里是 `const Counter*`；`this` 本身是右值，不能赋值，但 `*this` 是左值，可以返回它来实现链式调用，例如 `Counter& reset() { count_ = 0; return *this; }`。成员函数也可以用 `&`、`&&` 限定调用对象是左值还是右值，例如 `std::string& data() &` 与 `std::string data() &&` 可以有不同的返回策略。静态成员函数没有 `this`，因此不能访问非静态成员。

## const 成员函数与 mutable

声明为 `const` 的成员函数承诺不通过 `this` 修改对象的可观察状态。`const` 对象只能调用 `const` 成员函数；对同一个成员函数可以同时提供 `const` 与非 `const` 重载，编译器按调用对象的 `const` 性质选择。`mutable` 成员可以在 `const` 成员函数里修改，用于缓存、日志计数或互斥量这类“对外可见状态不变”的实现细节；如果可变状态会影响逻辑结果，通常说明 `const` 的承诺本身不成立。

```cpp title="const_member.cpp"
#include <iostream>
#include <string>

class Cache {
public:
    std::string find(int key) const {
        ++lookups_;                 // mutable 成员允许修改
        return key == 1 ? value_ : "miss";
    }
    int lookups() const { return lookups_; }
private:
    std::string value_ = "one";
    mutable int lookups_ = 0;
};

int main() {
    const Cache cache;
    std::cout << cache.find(1) << ' ' << cache.lookups() << '\n';
}
```

## 构造函数与成员初始化列表

构造函数负责建立对象的不变式，在初始化列表里直接初始化成员，再执行函数体。初始化列表优于“先默认初始化、再在函数体里赋值”：后者对类类型成员意味着先构造一次再赋值，且对没有默认构造函数的成员、`const` 成员和引用成员根本无法工作。真正初始化成员的时机是进入函数体之前，初始化顺序由成员的声明顺序决定，与列表的书写顺序无关；编译器通常会对两者不一致给出警告，把列表顺序写成声明顺序可以消除隐患。

花括号初始化还能拒绝窄化转换（例如把 `double` 塞进 `int`），并避免代码里常见的“最令人困惑的解析”：`T t();` 声明的是一个函数而不是对象。构造函数还可以委托给同一类的另一个构造函数，`T() : T(0) {}` 就是这种形式。构造函数没有返回类型，不能声明为 `virtual`；C++11 起可以用 `using Base::Base` 引入基类构造函数，但那仍是在派生类中声明构造函数。虚函数依赖已经完成构造的对象，而构造过程中对象尚未完整。

`explicit` 禁止编译器用单个实参做隐式转换。对于带默认参数或多个参数的构造函数，它同样能阻止花括号的隐式转换列表初始化。把转换构造函数标记为 `explicit` 是默认选择，除非类型之间的隐式转换本身就是需要表达的业务语义。

```cpp title="init_list_explicit.cpp"
#include <iostream>
#include <string>
#include <utility>

class Person {
public:
    explicit Person(std::string name, int age = 0)
        : name_(std::move(name)), age_(age) {}
    const std::string& name() const { return name_; }
private:
    std::string name_;
    int age_;
};

int main() {
    Person p("Ada", 36);
    Person r{"Grace"};
    std::cout << p.name() << ' ' << r.name() << '\n';
    // Person q = "Ada";  // 被 explicit 阻止
}
```

::: tip 初始化列表里的顺序
成员按声明顺序初始化，列表顺序只影响可读性与警告。把依赖其他成员的成员排在它之后，并让列表顺序与声明一致，可以避免“未初始化就读”的隐蔽缺陷。禁止在初始化列表里用 `this` 指向尚未构造完成的成员调用虚函数，构造阶段的多态与运行时不同。
:::

## 拷贝、移动与特殊成员函数

编译器会按规则隐式生成默认构造、拷贝构造、拷贝赋值、移动构造、移动赋值和析构。默认版本按成员逐个处理：拷贝构造对每个成员执行拷贝构造，移动构造对每个成员执行移动构造，析构对每个成员执行析构。成员自身的类型决定了这些操作是否可用；例如含有不可拷贝成员的类，其隐式拷贝构造会被定义为删除。用户一旦声明了某些特殊成员，其余成员的隐式生成就会受到抑制，这正是“Rule of Three/Five/Zero”存在的理由。

| 成员函数 | 隐式生成的条件 | 相关规则 |
| --- | --- | --- |
| 默认构造 | 没有用户声明的构造函数 | 声明任一构造函数后需自行提供 |
| 拷贝构造 | 没有用户声明的拷贝构造 | 声明移动操作时定义为删除；声明析构或拷贝赋值时弃用 |
| 拷贝赋值 | 没有用户声明的拷贝赋值 | 声明移动操作时定义为删除；声明析构或拷贝构造时弃用 |
| 移动构造、移动赋值 | 没有声明拷贝操作、移动操作和析构 | 成员不可移动时定义为删除 |
| 析构 | 没有用户声明的析构函数 | 多态基类应显式声明为 `virtual` |

用户声明析构函数或拷贝操作会让移动操作不再隐式生成，也会让编译器生成拷贝操作的做法被标记为弃用；这种类往往需要同时声明全部五个操作。若成员自带正确的资源管理（例如 `std::string`、`std::vector`、智能指针），就不该写任何特殊成员，让编译器生成默认版本即可。

默认拷贝只复制成员的值；如果成员是指针，复制的是地址，两个对象随后会操作同一块资源，这叫浅拷贝。深拷贝需要自己分配新存储并复制内容。下面两个例子分别展示默认拷贝的风险和正确的深拷贝实现。

```cpp title="shallow_copy.cpp"
#include <iostream>

struct Raw {
    int* data;
    explicit Raw(int v) : data(new int(v)) {}
    ~Raw() { delete data; }   // 默认拷贝只复制指针
};

int main() {
    Raw a(1);
    // Raw b = a;  // 两对象析构同一地址，重复释放
    std::cout << *a.data << '\n';
}
```

```cpp title="buffer.cpp"
#include <cstddef>
#include <cstring>
#include <iostream>
#include <utility>

class Buffer {
public:
    explicit Buffer(std::size_t n) : size_(n), data_(new char[n]{}) {}
    Buffer(const Buffer& other) : size_(other.size_),
        data_(new char[other.size_]) {
        std::memcpy(data_, other.data_, size_);
    }
    Buffer& operator=(const Buffer& other) {
        if (this != &other) {
            Buffer copy(other);
            std::swap(size_, copy.size_);
            std::swap(data_, copy.data_);
        }
        return *this;
    }
    ~Buffer() { delete[] data_; }
    std::size_t size() const { return size_; }
private:
    std::size_t size_;
    char* data_;
};

int main() {
    Buffer a(8);
    Buffer b = a;
    std::cout << a.size() << ' ' << b.size() << '\n';
}
```

这里的拷贝赋值采用“先构造副本再交换”的写法，复制过程中抛出异常不会留下半修改的对象。`= default` 显式请求编译器生成实现，只能用于特殊成员（C++20 起还包括默认比较运算符）；`= delete` 可用于任何函数，例如删掉某个重载以禁止意外的隐式转换。`= delete` 的删除声明还会参与重载决议，使调用在编译期失败而不是悄悄转换。

```cpp title="default_delete.cpp"
#include <iostream>
#include <utility>

class Handle {
public:
    Handle() = default;
    Handle(const Handle&) = delete;
    Handle& operator=(const Handle&) = delete;
    Handle(Handle&&) noexcept = default;
    Handle& operator=(Handle&&) noexcept = default;
};

int main() {
    Handle a;
    // Handle b = a;         // 拷贝已删除
    Handle c = std::move(a); // 移动可用
    std::cout << sizeof(c) << '\n';
}
```

::: warn 浅拷贝与双释放
带裸指针成员的类如果依赖默认拷贝，两个对象会持有同一地址，析构时发生重复释放；如果其中一个对象被提前析构，另一个对象立刻变成悬垂。复制语义必须和资源所有权一起设计：或者禁止拷贝，或者实现深拷贝，或者改用能表达所有权的智能指针。只写析构函数而不写拷贝操作，等于默认生成浅拷贝，是最常见的错误组合。
:::

一句话概括：需要自定义析构、拷贝或移动中的一个，通常要同时考虑另外几个（Rule of Three/Five）；如果成员已经正确管理资源，就一个都不写（Rule of Zero）。五个特殊成员的生成细节与移动语义留到第 12 章展开。

## 运算符重载

运算符重载让用户类型拥有与内置类型相似的表达式写法，但它不改变优先级、结合性与操作数个数，也不能发明新运算符。应当只在语义直观时重载，例如复数加法、容器下标或流输出；让 `+` 做插入、让 `==` 产生随机结果，只会增加阅读成本。重载为成员函数时，左操作数必须是该类的对象，且隐式转换不会作用于左操作数；重载为非成员函数时，两侧都可以进行隐式转换，适合对称的二元运算符。需要访问私有成员的非成员运算符通常声明为友元，或通过公开接口实现。

| 写法 | 左操作数要求 | 两侧隐式转换 | 典型运算符 |
| --- | --- | --- | --- |
| 成员函数 | 必须是类对象 | 仅右操作数 | `+=`、`[]`、`()`、`=` |
| 非成员函数 | 不要求 | 两侧都可以 | `+`、`==`、`<<` |

`operator[]` 应返回引用，否则无法通过下标写回元素；通常成对提供 `const` 与非 `const` 版本。`operator<<` 与 `operator>>` 的左操作数是流对象，不能是成员函数，因此常用友元或普通非成员函数实现。赋值运算符应处理自赋值并返回 `*this`。C++20 起可以 `= default` 生成基于成员比较的 `operator==`，并由此合成 `!=`，手写比较链的需求因此减少了很多。

```cpp title="array_view.cpp"
#include <cstddef>
#include <iostream>
#include <vector>

class IntArray {
public:
    explicit IntArray(std::size_t n) : values_(n) {}
    int& operator[](std::size_t i) { return values_[i]; }
    const int& operator[](std::size_t i) const {
        return values_[i];
    }
    std::size_t size() const { return values_.size(); }
private:
    std::vector<int> values_;
};

int main() {
    IntArray a(3);
    a[0] = 7;
    const IntArray& ca = a;
    std::cout << ca[0] << ' ' << a.size() << '\n';
}
```

`operator[]` 通常不做边界检查，越界访问是未定义行为；需要检查时使用 `at()` 或标准容器自带的检查接口。下标类型习惯写成 `std::size_t`，它能容纳所有对象大小，避免有符号与无符号混用带来的比较错误。

```cpp title="vec2.cpp"
#include <iostream>

class Vec2 {
public:
    Vec2(double x, double y) : x_(x), y_(y) {}
    friend Vec2 operator+(const Vec2& a, const Vec2& b) {
        return Vec2(a.x_ + b.x_, a.y_ + b.y_);
    }
    friend std::ostream& operator<<(std::ostream& os,
                                    const Vec2& v) {
        return os << '(' << v.x_ << ", " << v.y_ << ')';
    }
private:
    double x_;
    double y_;
};

int main() {
    Vec2 a(1, 2), b(3, 4);
    std::cout << a + b << '\n';
}
```

## 静态成员、友元与嵌套类

静态成员变量属于类而不属于某个对象，所有对象共享同一份存储；静态成员函数没有 `this`，只能访问静态成员，可以用 `类名::成员` 的形式在创建对象之前访问。C++17 之前，非内联的静态数据成员必须在类外定义一次，否则链接器会找不到定义；C++17 起，在类内用 `inline static` 声明并初始化即可，不需要再写类外定义。`static constexpr` 数据成员从 C++17 起也隐式内联。局部静态变量在首次执行声明时初始化，C++11 起该初始化是线程安全的。

```cpp title="static_members.cpp"
#include <iostream>

class Config {
public:
    static constexpr int version = 3;  // 隐式 inline
    inline static int instances = 0;   // C++17：类内即定义
    static int limit;                  // 仅声明，下一步定义
    Config() { ++instances; }
    static int count() { return instances; }
};

int Config::limit = 10;

int main() {
    Config a;
    std::cout << Config::version << ' ' << Config::limit
              << ' ' << Config::count() << '\n';
}
```

嵌套类是在另一个类内部定义的类，它像普通成员一样受访问控制，类型名写作 `Outer::Inner`。C++11 起，嵌套类可以访问外围类的私有成员，但外围类不会自动获得嵌套类私有成员的访问权，也不能通过嵌套类的对象访问外围类的非静态成员。嵌套类常用于把只在实现中出现的辅助类型隐藏起来，例如迭代器、结点或内部尺寸类型。

```cpp title="nested.cpp"
#include <iostream>

class Matrix {
public:
    class Row {
    public:
        explicit Row(int v) : value_(v) {}
        int value() const { return value_; }
    private:
        int value_;
    };
};

int main() {
    Matrix::Row row(7);
    std::cout << row.value() << '\n';
}
```

友元声明允许一个函数或另一个类访问当前类的私有成员。友元关系是单向的：A 声明 B 为友元，不代表 B 的私有成员对 A 开放；友元关系不被继承，也不具有传递性。成员函数运算符无法接受流对象作为左操作数，所以 `operator<<` 通常写成友元非成员函数；测试用辅助函数、序列化器和紧密协作的工厂类也常见友元用法。友元是封装边界的显式例外，应当少而明确，能用公开接口完成的操作不需要它。

::: note 少写特殊成员，多表达不变式
类设计的重点不是把每个成员函数都写出来，而是让“哪些状态合法、谁能修改、拷贝后所有权如何分布”只有一种容易验证的答案。成员私有化、构造函数建立不变式、`const` 成员函数承诺只读、`explicit` 封住意外转换、删除或默认特殊成员，这些手段共同降低出错面。
:::

## 小结

- `class` 与 `struct` 只差默认访问控制和默认继承方式；封装的关键在于不变式是否被保持，而不是用哪个关键字。
- 非静态成员函数隐含 `this`，非 `const` 成员函数中是 `T*`，`const` 成员函数中是 `const T*`；静态成员函数没有 `this`。
- `const` 成员函数只能读对象，`mutable` 允许修改不影响逻辑状态的实现细节，并让 `const` 重载成为可能。
- 成员在进入构造函数体之前已初始化；初始化列表直接构造成员，顺序按声明而非书写，花括号能拒绝窄化转换。
- `explicit` 阻止隐式转换，应当默认使用；默认参数、委托构造和默认成员初始化可以显著简化构造逻辑。
- 默认拷贝是浅拷贝；持有资源的类需要深拷贝、禁用拷贝或改用智能指针，依赖隐式生成时必须确认成员语义。
- `= default` 让编译器生成，`= delete` 从重载集合移除；编译器按固定规则生成或抑制特殊成员，声明其中一个往往意味着要审视全部。
- 运算符重载只用于语义直观的场合，`operator[]` 返回引用并成对提供 `const` 版本；友元是单向、不传递、不继承的访问许可。
