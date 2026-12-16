一个图形基类声明了 `area()` 虚函数，程序用 `Shape*` 保存圆、矩形，调用 `area()` 时都得到正确结果。可是程序退出时只析构了基类部分：如果基类析构函数没有声明为 `virtual`，通过基类指针删除派生对象只执行基类析构，派生类持有的资源、成员容器全部泄漏，标准还把这种行为定为未定义行为。这个例子说明，多态能否成立不只取决于虚函数，还取决于对象在销毁、复制和按值传递时被如何处理。

继承引入了一个对象内部的“基类子对象”，也引入了两套名字查找和绑定规则：有些调用在编译期按静态类型确定，有些则在运行期按动态类型分派。把访问控制、虚函数、对象布局和构造析构顺序放在一起看，虚析构、对象切片和菱形继承这些经典问题就不再是孤立的规则。

## 继承与访问控制

`public` 继承表达“派生类是一种基类”（is-a）：派生对象包含一个完整的基类子对象，基类的 `public` 接口对使用派生对象的代码可见，`protected` 成员对派生类及其后代可见，`private` 成员只有基类自己能访问。继承方式改变的是基类成员在派生类中的可见级别，基类成员的原始访问级别决定了它们能否被继承进入派生类。

| 基类成员 | `public` 继承后 | `protected` 继承后 | `private` 继承后 |
| --- | --- | --- | --- |
| `public` | `public` | `protected` | `private` |
| `protected` | `protected` | `protected` | `private` |
| `private` | 不可访问 | 不可访问 | 不可访问 |

`protected` 继承和 `private` 继承用于“按基类的实现来实现派生类”，不是对外表达接口：外界不能把派生对象当作基类使用，派生类内部却可以使用基类的 `public`/`protected` 成员。“私有继承”与“包含一个基类对象”常常都能实现复用，但继承会暴露受保护的接口，让派生类和基类实现永久耦合；多数情况下组合更清晰。接口继承使用公共继承加纯虚函数，对象只用于多态调用，不用于共享实现细节。

## 虚函数与动态分派

成员函数在基类声明为 `virtual` 后，通过指针或引用调用它时，实际执行哪个版本由对象的动态类型决定，这叫动态分派；直接通过对象名调用、非虚函数调用和构造函数内的一些调用则按静态类型在编译期决议。派生类要覆写虚函数，函数名、参数列表、`const` 与引用限定符必须一致；返回类型只在协变返回的情况下可以不同。写 `override` 可以让编译器验证“确实覆写了一个基类虚函数”，否则拼错签名、漏写 `const` 时会悄悄产生一个新函数，造成“明明调用了派生类版本却没有生效”的困惑。

| 项目 | 非虚函数 | 虚函数 |
| --- | --- | --- |
| 决议时机 | 编译期，按静态类型 | 运行期，按动态类型 |
| 调用路径 | 通常直接调用 | 通常经虚表间接调用 |
| 能否内联 | 容易内联 | 常规较难，可在去虚化后内联 |
| 额外开销 | 无 | 查虚表、间接跳转，并可能影响优化 |

```cpp title="shape.cpp"
#include <iostream>
#include <memory>

class Shape {
public:
    virtual ~Shape() = default;
    virtual const char* name() const = 0;
    virtual double area() const = 0;
};

class Circle : public Shape {
public:
    explicit Circle(double r) : r_(r) {}
    const char* name() const override { return "circle"; }
    double area() const override { return 3.14 * r_ * r_; }
private:
    double r_;
};

int main() {
    std::unique_ptr<Shape> shape = std::make_unique<Circle>(2.0);
    std::cout << shape->name() << ' ' << shape->area() << '\n';
}
```

::: tip 优先写 override
`override` 不是运行期机制，而是编译期检查。没有它时，签名不一致会在派生类里建立一个新的虚函数，旧函数继续从基类继承，引发难以察觉的分派错误。工具链还可以开启 `-Wsuggest-override`，让所有覆写都必须显式标注。
:::

## vtable、vptr 与分派开销

常见实现给每个含虚函数的类生成一张虚函数表（vtable），表中按固定顺序放置各个虚函数的地址以及类型信息；每个对象内部多出一个隐藏的虚表指针（vptr），指向其动态类型对应的表。通过基类指针调用虚函数时，代码从对象里取出 vptr，再按槽位读取函数地址并跳转。虚表本身在同类对象间共享，每个对象只多存一个指针。

标准没有规定虚表的存在、槽位顺序或 vptr 的位置，不同编译器、不同 ABI 的实现细节可能不同，多重继承下对象甚至可能含有多个 vptr。对象大小因此受虚函数影响，但实际数值要按目标平台测量。虚函数调用不能被完全消除时，会带来一次间接跳转，通常还可能阻止内联；在热点循环中大量虚调用时，这个成本会累积。把类或函数标记为 `final` 可以让编译器确认没有后续覆写：当动态类型已知时，编译器可以直接解析到具体函数并内联，这称为去虚化；链接期或全程序优化也能在更广范围内完成这种替换。

```cpp title="vptr_size.cpp"
#include <iostream>

struct Plain { int value; };
struct Polymorphic {
    int value;
    virtual ~Polymorphic() = default;
};

int main() {
    std::cout << sizeof(Plain) << ' '
              << sizeof(Polymorphic) << '\n';
}
```

## 虚析构函数

如果类被设计为多态基类，并且可能通过基类指针或引用删除派生对象，析构函数必须声明为 `virtual`。析构函数是特殊的虚函数：删除基类指针时，运行期先调用最派生类的析构函数，再依次调用基类析构函数；析构函数不是虚函数时，只执行基类版本。对于通过 `std::unique_ptr<Base>` 管理的对象，同样依赖这条规则。

```cpp title="virtual_dtor.cpp"
#include <iostream>
#include <memory>

class Base {
public:
    virtual ~Base() { std::cout << "Base\n"; }
};

class Derived : public Base {
public:
    ~Derived() override { std::cout << "Derived\n"; }
};

int main() {
    std::unique_ptr<Base> p = std::make_unique<Derived>();
}
```

::: danger 多态基类删对象的入场条件
基类析构函数不是 `virtual` 时，通过基类指针 `delete` 派生对象会跳过派生类析构，资源不释放，程序行为未定义。基类一旦有虚函数，就当默认要仔细考虑析构函数：要么声明为 `public virtual` 允许通过基类删除，要么声明为 `protected` 且非虚并禁止外部删除。派生类析构会自动覆写虚基类析构，写上 `override` 可以让编译器检查这一点。
:::

## override、final 与抽象接口

`final` 可以修饰虚函数，表示它不允许再被覆写；也可以修饰类，表示类不允许被继承。前者让编译器确认后续没有覆盖，后者让编译器确认动态类型不会继续分化，两者都能辅助去虚化。`final` 不是访问控制，使用它之前要确认类型确实不打算扩展，否则会打破下游代码的继承设计。

纯虚函数以 `= 0` 声明，含有纯虚函数的类叫抽象类，不能按值创建对象，只能作为基类被继承。派生类必须实现所有纯虚函数才能变成具体类。接口类通常只有 `public` 纯虚函数和虚析构函数，没有数据成员；它规定调用方需要的能力，不规定实现方式，依赖注入也正是基于这个模式。纯虚函数可以有定义（在类外提供），供派生类显式调用基类版本，但派生类仍必须覆写。

```cpp title="override_final.cpp"
#include <iostream>

class Base {
public:
    virtual ~Base() = default;
    virtual int id() const { return 1; }
};
class Leaf final : public Base {
public:
    int id() const override { return 2; }
};

int main() {
    Leaf leaf;
    Base& base = leaf;
    std::cout << base.id() << '\n';
}
```

```cpp title="logger.cpp"
#include <iostream>
#include <string>

class Logger {
public:
    virtual ~Logger() = default;
    virtual void log(const std::string& line) = 0;
};

class ConsoleLogger : public Logger {
public:
    void log(const std::string& line) override {
        std::cout << line << '\n';
    }
};

void run(Logger& logger) { logger.log("started"); }

int main() {
    ConsoleLogger logger;
    run(logger);
}
```

## 构造与析构中的虚调用

派生对象的构造顺序是：虚基类（若有）先初始化，随后按声明顺序初始化直接基类，再初始化非静态数据成员，最后执行构造函数体。析构顺序正好相反：先执行当前类析构函数体，再按相反顺序销毁成员，最后销毁基类。构造期间，对象的动态类型随着每个基类构造函数的进入而逐层变化；基类构造函数里调用虚函数，只会分派到当前正在构造的那一层，不会到达派生类版本。析构函数中同理，派生类部分已经销毁，虚调用也只会落在当前层。

```cpp title="ctor_dtor_order.cpp"
#include <iostream>

class Base {
public:
    Base() { tell(); }
    virtual ~Base() { tell(); }
    virtual void tell() const { std::cout << "Base\n"; }
};

class Derived : public Base {
public:
    Derived() { tell(); }
    ~Derived() override { tell(); }
    void tell() const override { std::cout << "Derived\n"; }
};

int main() {
    Derived d;
}
```

::: warn 不要在构造和析构里等待派生行为
基类构造函数执行时，派生类成员还没有构造；基类析构函数执行时，派生类成员已经销毁。此时调用虚函数只能得到基类版本，这是语言有意保证的正确行为，而不是“没有生效”的 bug。需要依赖完整对象的逻辑，应放到构造完成后的显式初始化步骤或工厂函数中；在构造或析构中通过虚调用命中纯虚函数会导致未定义行为。
:::

## 多重继承与菱形继承

一个类可以同时继承多个基类，这在接口设计中很常见：一个类可以实现多个纯虚接口，各接口没有状态，不引入共享实现的耦合。每个基类子对象在派生对象中占据独立位置，把派生类指针转换成基类指针时，编译器会按布局做地址调整；接口方法经不同的基类指针调用时都要回到最终覆写者，虚拟继承和动态分派会参与这些地址修正。基类中同名成员在派生类里产生歧义，需要用 `Base::name` 显式限定。

菱形继承发生在两条继承路径汇聚到同一个基类时。普通继承会在最派生对象中生成两份共同基类的子对象，访问共同基类的成员会产生歧义；用 `virtual` 继承让共同基类只保留一份子对象，由最派生类负责初始化。代价是对象布局和构造规则更复杂，虚基类的构造参数需要由最派生类提供，因此只有真正需要共享状态时才使用，接口多重继承通常不需要它。

```cpp title="diamond.cpp"
#include <iostream>

struct Device { int id = 0; };
struct Scanner : virtual Device {};
struct Printer : virtual Device {};
struct AllInOne : Scanner, Printer {};

int main() {
    AllInOne unit;
    unit.id = 7;   // 沿虚继承共享同一个 Device
    std::cout << unit.id << '\n';
}
```

## 对象切片

把派生类对象按值赋给基类对象，或按值把派生类传给以基类为参数类型的函数，会发生对象切片：只有基类子对象被复制，派生类新增的成员被丢弃，虚函数身份也变成基类。切片后的对象是真正的 `Base` 对象，调用虚函数不会再回到派生类版本。含虚函数的类通常不应当按值传递或放进存值的容器，除非确实只需要基类部分的数据。

| 传递方式 | 是否保留派生部分 | 虚调用按谁分派 |
| --- | --- | --- |
| `void f(Base b)` | 否，发生切片 | `Base` 版本 |
| `void f(Base& b)` | 是 | 动态类型 |
| `void f(Base* b)` | 是 | 动态类型 |
| `std::vector<Base>` | 否，保存 `Base` 对象 | `Base` 版本 |

```cpp title="slicing.cpp"
#include <iostream>

struct Base {
    virtual ~Base() = default;
    virtual void speak() const { std::cout << "base\n"; }
};
struct Derived : Base {
    int extra = 1;
    void speak() const override { std::cout << "derived\n"; }
};
void by_value(Base b) { b.speak(); }
void by_ref(const Base& b) { b.speak(); }

int main() {
    Derived d;
    by_value(d);
    by_ref(d);
    Base sliced = d;
    sliced.speak();
}
```

::: tip 多态对象的传参形式
需要多态行为时，参数写成 `Base&`、`const Base&` 或 `Base*`，不要写成 `Base`。需要容器保存多种派生类型时，使用 `std::vector<std::unique_ptr<Base>>`；如果值语义更重要，就考虑 `std::variant` 或类型擦除。传递 `Base&&` 也救不了切片，它只绑定基类子对象，依然会复制出一个 `Base`。
:::

## dynamic_cast 与 RTTI

`dynamic_cast` 在运行期检查指针或引用实际指向的动态类型，用于沿继承层次向下转换、交叉转换或在虚基类之间转换。对指针版本，转换失败返回空指针；对引用版本，失败抛出 `std::bad_cast`。被转换的源类型必须是含虚函数的多态类，否则无法获取运行时类型信息；目标类型还必须与源类型存在继承关系。转换成功只是说明类型关系成立，调用方仍需根据业务检查转换意图。

运行时类型信息（RTTI）通常通过多态类的虚表关联类型描述符，使 `dynamic_cast` 和 `typeid` 能在运行期查询类型。它给每次转换带来查表和遍历继承层次的开销，还会增加二进制体积；在热循环里反复做类型判断通常不是好设计。能用虚函数把行为下放到类型自身时，优先虚函数；确实需要类型判断时，把 `dynamic_cast` 封装在边界处的一次性辅助函数里，而不是散布在核心算法中。某些构建会禁用 RTTI，相关特性随之不可用。

```cpp title="dynamic_cast.cpp"
#include <iostream>
#include <memory>

class Animal {
public:
    virtual ~Animal() = default;
};

class Dog : public Animal {
public:
    void bark() const { std::cout << "woof\n"; }
};

int main() {
    auto owner = std::make_unique<Dog>();
    Animal* animal = owner.get();
    if (auto* dog = dynamic_cast<Dog*>(animal)) {
        dog->bark();
    }
    // 指针版本失败返回 nullptr；引用版本失败抛 bad_cast
}
```

## 组合优于继承

继承把派生类固定在基类的实现上：基类增加一个成员、修改一个受保护方法的内部行为，或者改变调用约定，都可能影响所有派生类。层次一旦加深，修改一个基类常常需要检查整棵继承树，这被称为脆弱基类问题。组合把“是一个”换成“有一个”：类持有一个组件对象，通过其公开接口完成工作，替换组件、注入测试实现、独立演化组件都比修改继承层次容易。

判断标准是替换性：派生类必须能在任何使用基类的地方正确工作（Liskov 替换原则），否则不适合公共继承。只是复用若干方法而不存在这种关系时，优先把共享实现做成成员对象或接受接口参数的策略对象。继承本身并非坏的机制，它适合表达真正的类型层义和运行时多态；把接口与实现都做成可替换的组件，往往能用更少的继承获得更大的灵活性。

```cpp title="composition.cpp"
#include <iostream>
#include <string>

class Engine {
public:
    void start() const { std::cout << "engine\n"; }
};

class Car {
public:
    void start() const { engine_.start(); }
private:
    Engine engine_;
};

int main() {
    Car car;
    car.start();
}
```

::: ok 用组合隔离变化
组件之间的依赖用成员或接口注入表达，替换行为不需要修改继承树；接口用纯虚基类表达，组件实现用普通类或智能指针成员；只有在类型确实需要被当作基类使用、并且派生类满足替换性时，才采用公共继承。`final` 在确认不再扩展时还能帮助编译器去虚化，但不要让优化成为设计的主要理由。
:::

## 小结

- 公共继承表达可替换的 is-a 关系；访问级别由基类成员的访问权限和继承方式共同决定，`private` 继承与组合常用于实现复用。
- 虚函数通过指针或引用按动态类型分派，非虚调用按静态类型决议；覆写签名必须严格一致，`override` 让编译器把关。
- 常见实现用每类一张虚表和每个多态对象一个 vptr 完成动态分派，布局由 ABI 决定；虚调用有间接跳转和内联受阻的成本。
- 多态基类若可能被基类指针删除，析构函数必须为 `virtual`；否则派生类析构不会执行，行为未定义。
- 抽象类由纯虚函数定义，接口类只规定能力；`final` 禁止后续覆写或继承，并为去虚化提供信息。
- 构造按虚基类、直接基类、成员、函数体的顺序进行，析构逆序；构造和析构期间的虚调用不会分派到派生类。
- 接口的多重继承很实用；菱形继承需要虚继承；按值传递会切片，`dynamic_cast` 依赖 RTTI，优先用虚函数表达类型相关的行为。
- 继承与基类实现强耦合，优先组合；仅当派生类满足替换性、需要运行时多态时才使用公共继承。
