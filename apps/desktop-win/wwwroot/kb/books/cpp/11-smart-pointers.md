一个函数先 `new` 出对象，中途抛出异常，后面的 `delete` 就永远执行不到，内存泄漏。资源若是文件句柄、互斥量或数据库连接，后果更直接：句柄耗尽、锁永远不释放、连接池见底。用 `try/catch` 手动补 `delete` 既啰嗦又容易漏，RAII 给出一条不依赖调用者自觉的路线。

## 从异常泄漏说起

把释放动作放进析构函数，异常传播引发栈展开时，局部对象的析构函数一定被调用。下面这个文件包装类在构造时打开文件，析构时关闭；即使 `main` 里随后抛出异常，`f` 的析构函数也会执行。

```cpp title="raii_resource.cpp"
#include <cstdio>
#include <stdexcept>

class FileHandle {
public:
    explicit FileHandle(const char* path)
        : fp_(std::fopen(path, "r")) {
        if (!fp_) throw std::runtime_error("open failed");
    }
    ~FileHandle() { if (fp_) std::fclose(fp_); }
    FileHandle(const FileHandle&) = delete;
private:
    std::FILE* fp_;
};

int main() {
    try {
        FileHandle f("data.txt");
        throw std::runtime_error("read failed");
    } catch (const std::exception&) {
    }
}
```

## RAII：构造获取，析构释放

RAII 有三层含义：资源在构造函数里获得；资源归对象所有，随对象转移或销毁；释放动作放在析构函数里。对象通常在栈上，由作用域决定生命周期，离开作用域或异常展开都会触发析构，释放动作因此不可能被漏掉。

由此推出几条工程规则。析构函数默认 `noexcept`，不要让异常从析构函数里逃出去，否则栈展开途中再次抛出会直接调用 `std::terminate`。成员按声明顺序构造、按逆序析构，所以用一个 RAII 成员管理资源，类自身就不需要析构函数；多个资源成员中，先声明的后释放。构造过程中若在资源获取后抛出异常，已经构造好的成员会被析构，资源同样不会泄漏。

::: key RAII 的三个问题
拿到一个资源时问自己：谁拥有它？谁负责释放它？释放动作是否绑定在某个对象的析构函数上？三个问题都有了明确答案，手动 `delete`、`close`、`unlock` 就应当从业务代码里消失。
:::

## unique_ptr：独占所有权

`std::unique_ptr<T>` 表示同一时刻只有一个拥有者。它不可拷贝、只能移动，默认删除器 `std::default_delete` 用 `delete` 释放对象。它在编译后的大小通常与裸指针相同，没有额外开销，是动态对象的默认选择。

`std::make_unique<T>(args...)` 在 C++14 引入，把对象创建和所有权绑定在一次表达式里，避免 `new` 之后、交给智能指针之前的异常窗口。转移所有权用 `std::move`，转移之后原指针为空。

```cpp title="unique_ptr_basic.cpp"
#include <iostream>
#include <memory>

struct Task {
    int id;
    explicit Task(int i) : id(i) {}
    ~Task() { std::cout << "destroy " << id << '\n'; }
};

int main() {
    auto p = std::make_unique<Task>(7);
    auto q = std::move(p);         // 独占权转移
    std::cout << (p == nullptr) << ' ' << q->id << '\n';
    q.reset();                     // 释放并置空
}
```

`release()` 返回裸指针并放弃所有权，**不会**释放对象；`reset()` 释放当前对象并置空，可以传入新对象；`swap()` 交换两个指针管理的对象。三者中最容易误用的是 `release`：用它拿到指针后必须自己 `delete`，否则就是泄漏。

```cpp title="unique_release.cpp"
#include <iostream>
#include <memory>

int main() {
    auto p = std::make_unique<int>(42);
    int* raw = p.release();       // 放弃所有权
    std::cout << *raw << '\n';
    delete raw;                   // 此后由调用者负责
    auto a = std::make_unique<int>(1);
    auto b = std::make_unique<int>(2);
    a.swap(b);
    std::cout << *a << '\n';      // 现在 a 管理 2
}
```

::: warn release 不是 release-and-delete
`release()` 的语义是“解除绑定并返回裸指针”，对象仍然活着。只在马上要把它交给另一个拥有者（例如 C API）时使用，并且确保交接失败时也能 delete，否则改用 `reset` 或让智能指针自然析构。
:::

### 数组版本

`std::make_unique<T[]>(n)` 返回 `unique_ptr<T[]>`，析构时调用 `delete[]`，支持下标访问和 `get()`。注意不能给数组版本的 `make_unique` 传“元素个数加初始值”这样的参数，需要指定初值就先用普通数组再接管。`unique_ptr<T>` 与 `unique_ptr<T[]>` 之间不能互相转换。

```cpp title="unique_array.cpp"
#include <algorithm>
#include <iostream>
#include <memory>

int main() {
    auto buf = std::make_unique<int[]>(5);
    for (int i = 0; i < 5; ++i) buf[i] = i * i;
    std::sort(buf.get(), buf.get() + 5);
    std::cout << buf[4] << '\n';
    std::unique_ptr<int[]> zeroed(new int[3]{});
    std::cout << zeroed[0] << '\n';
}
```

### 作为工厂返回值

工厂函数返回 `unique_ptr`，把所有权交给调用方，既清晰又零开销。`unique_ptr<Circle>` 能隐式转换成 `unique_ptr<Shape>`，前提是基类有虚析构函数，否则通过基类指针删除派生对象是未定义行为。多态容器应存 `unique_ptr<Shape>` 而不是 `Shape`，否则会发生对象切片。

```cpp title="factory.cpp"
#include <iostream>
#include <memory>
#include <vector>

struct Shape {
    virtual ~Shape() = default;
    virtual int sides() const = 0;
};

struct Circle : Shape {
    int sides() const override { return 1; }
};

std::unique_ptr<Shape> make_shape() {
    return std::make_unique<Circle>();
}

int main() {
    std::vector<std::unique_ptr<Shape>> shapes;
    shapes.push_back(make_shape());
    std::cout << shapes[0]->sides() << '\n';
}
```

## shared_ptr：共享所有权

`std::shared_ptr<T>` 允许多个指针共同拥有一个对象。每个被管理的对象对应一个控制块，里面存强引用计数、弱引用计数、删除器和分配器信息；拷贝指针时强计数原子加一，销毁或重置时原子减一，减到零就调用删除器。它的对象和智能指针本体是两个内存位置，sizeof 通常等于两个裸指针。

```cpp title="shared_ptr_basic.cpp"
#include <iostream>
#include <memory>

struct Item {
    ~Item() { std::cout << "bye\n"; }
};

int main() {
    auto a = std::make_shared<Item>();
    std::cout << a.use_count() << '\n';     // 1
    {
        auto b = a;                         // 拷贝：计数 +1
        std::cout << a.use_count() << '\n'; // 2
    }
    std::cout << a.use_count() << '\n';     // 1
}
```

`use_count()` 只用于调试和测试，不要拿它做逻辑判断：它的值在多线程下可能过时，复制一份指针的时机也可能与判断不一致。是否需要共享，应该在设计时由所有权关系决定。

| 维度 | `unique_ptr` | `shared_ptr` |
| --- | --- | --- |
| 所有权 | 独占 | 共享 |
| 大小 | 一个指针（默认删除器） | 两个指针：对象与控制块 |
| 拷贝 | 不允许 | 允许，原子计数增减 |
| 删除器 | 属于指针类型 | 存在控制块里，类型擦除 |
| 性能 | 接近裸指针 | 原子操作、间接访问 |
| 适用 | 默认选择 | 生命周期确实需要共享 |

### make_shared 与拷贝成本

`std::make_shared<T>(args...)` 一次分配同时放下对象和控制块，比 `std::shared_ptr<T>(new T)` 的两次分配更省，也避免了 `new` 完成到交给智能指针之间的异常窗口。代价是对象和控制块绑定在同一块内存上：只要还有 `weak_ptr` 存在，即使对象已析构，这块内存也不能完全释放。

拷贝一个 `shared_ptr` 要原子地增加强计数，这是跨线程安全的底气，也是成本来源。函数只需要读取对象，不接受所有权时传 `T&` 或 `const T&`；需要共享所有权才按值传 `shared_ptr<T>`，否则不必要地多一次原子操作。

### weak_ptr 与循环引用

`std::weak_ptr<T>` 是 `shared_ptr` 的观察者，不增加强引用计数。它不能直接解引用，用 `lock()` 尝试升级成一个 `shared_ptr`：对象还在就拿到有效指针，否则得到空指针；`expired()` 用来判断对象是否已经销毁。典型用途是观察者列表、缓存、父子节点反向引用。

循环引用是共享所有权最经典的泄漏：两个对象各用一个 `shared_ptr` 指向对方，离开作用域时双方计数都还是 1，永远减不到零。解决办法是让其中一条反向边改用 `weak_ptr`。

```cpp title="cycle_fixed.cpp"
#include <iostream>
#include <memory>

struct Node {
    std::shared_ptr<Node> next;
    std::weak_ptr<Node> prev;    // 弱引用，不增加计数
};

int main() {
    auto a = std::make_shared<Node>();
    auto b = std::make_shared<Node>();
    a->next = b;                 // a 强引用 b
    b->prev = a;                 // b 弱引用 a
    std::cout << a.use_count() << ' ' << b.use_count() << '\n';
    if (auto locked = b->prev.lock()) {
        std::cout << (locked == a) << '\n';
    }
    std::cout << b->prev.expired() << '\n';
}
```

::: danger 强引用成环就会泄漏
只要对象图中存在一个由 `shared_ptr` 组成的环，环上每个对象的计数都至少为 1，析构永远不会开始。父节点持有子节点的 `shared_ptr`、子节点持有父节点的 `shared_ptr` 是最常见的形态。排查办法是画所有权图：单向 owns 用 `unique_ptr`，共享节点用 `shared_ptr`，反向或可选的观察用 `weak_ptr` 或裸指针。
:::

## 自定义删除器

资源不一定是 `new` 出来的。C 库的 `FILE*`、系统句柄、`malloc` 的内存、第三方库的对象都需要对应的释放函数。`unique_ptr<T, Deleter>` 把删除器作为模板参数，删除器为无状态函数对象时能被优化掉；`shared_ptr` 把删除器存在控制块里，类型擦除，因此 `shared_ptr<FILE>` 的删除器不必出现在类型里，但每次销毁多一层间接调用。

```cpp title="unique_deleter.cpp"
#include <cstdio>
#include <memory>

struct FileCloser {
    void operator()(std::FILE* f) const noexcept {
        if (f) std::fclose(f);
    }
};

int main() {
    std::unique_ptr<std::FILE, FileCloser> f(
        std::fopen("data.txt", "r"));
    if (f) std::puts("opened");
}
```

```cpp title="shared_deleter.cpp"
#include <cstdio>
#include <memory>

int main() {
    std::shared_ptr<std::FILE> f(
        std::fopen("data.txt", "r"),
        [](std::FILE* p) { if (p) std::fclose(p); });
    std::printf("%d\n", f ? 1 : 0);
}
```

## 所有权在接口上的表达

函数签名应当说清楚两件事：参数是否可能为空、调用方是否交出了所有权。`T&` 表示一定存在且不转移所有权；`T*` 表示可能为空且不转移所有权；按值传 `unique_ptr<T>` 表示接管；按值传 `shared_ptr<T>` 表示加入共享；接收 `const T&` 是最常见的只读约定。能用引用就不用指针，能用观察者就不用共享指针。

| 参数形式 | 含义 | 典型场景 |
| --- | --- | --- |
| `T&` | 一定存在，可修改，不涉所有权 | 输出参数、原地操作 |
| `const T&` | 只读，不拷贝，不涉所有权 | 传大对象 |
| `T*` | 可为空的观察者 | 可选参数、C 风格接口 |
| `unique_ptr<T>` | 转移独占所有权 | 接管、存入容器 |
| `shared_ptr<T>` | 共享所有权 | 回调、异步任务延长生命周期 |
| `const shared_ptr<T>&` | 只想用对象，不想共享 | 旧接口、内部读取 |
| `T` | 值语义，进入即拥有一份 | 小型可拷贝类型 |

按值传智能指针会产生一次移动或计数操作，语义也更重。接口只需要对象时，传 `T&` 或 `const T&`，把“选择哪种智能指针”的决定留在拥有者手里。工厂函数返回 `unique_ptr` 或 `shared_ptr` 是合理的，调用方可以把它升级或仅作为观察者使用；从 `shared_ptr` 降级回 `unique_ptr` 则做不到，需要重新考虑设计。

## 裸指针何时合理

裸指针并非禁用词。作为**非拥有**的观察者，它完全合理：指向调用方保证存活的栈对象、指向 `vector` 中稳定的元素、实现链表内部的链、与 C API 交互。判断标准是所有权：由谁负责释放、释放几次；这个责任交给智能指针或容器，裸指针只负责“看”。指向容器的裸指针和迭代器一样会失效，需要受前一章那些规则约束。

## 线程安全

`shared_ptr` 的线程安全经常被误解。控制块的引用计数是原子的，所以多个线程各自拷贝、销毁**不同**的 `shared_ptr` 对象，同时指向同一个对象，是安全的。对**同一个** `shared_ptr` 实例并发读写（一侧 `reset`，另一侧拷贝）是数据竞争，需要外部加锁，或改用 C++20 的 `std::atomic<std::shared_ptr<T>>`。对象本身没有任何保护，多个线程读写对象成员仍然需要另配同步。

::: note 线程安全只说了一半
计数原子只保证控制块不被破坏，不保证对象字段、不保证线程看到同一个对象内容。把这层保证当成“shared_ptr 天生线程安全”是很多并发 bug 的起点。`weak_ptr::lock()` 内部也会原子地检查计数，但对象成员的访问仍需自行同步。
:::

## enable_shared_from_this

需要从对象内部交出指向自己的 `shared_ptr` 时，继承 `std::enable_shared_from_this<T>` 并调用 `shared_from_this()`。它依赖对象已经由 `shared_ptr` 管理，否则会抛 `std::bad_weak_ptr`；直接 `std::make_shared` 或在 `new` 后立即构造 `shared_ptr` 都是在析构前完成管理，不能在构造函数里调用。

```cpp title="shared_from_this.cpp"
#include <iostream>
#include <memory>

struct Session : std::enable_shared_from_this<Session> {
    std::shared_ptr<Session> self() {
        return shared_from_this();
    }
};

int main() {
    auto s = std::make_shared<Session>();
    auto t = s->self();
    std::cout << s.use_count() << '\n';   // 2
}
```

## shared_ptr 与 unique_ptr 的选择

| 场景 | 选择 | 理由 |
| --- | --- | --- |
| 独占的动态对象 | `unique_ptr` | 零额外开销，可移动 |
| 多态对象入容器 | `unique_ptr<Base>` | 所有权清晰，支持转换 |
| 函数返回新建对象 | `unique_ptr` | 调用方可决定是否共享 |
| 确实需要延长生命周期 | `shared_ptr` | 引用计数，覆盖回调与异步 |
| 观察而不拥有，可能失效 | `weak_ptr` | 可升级，避免泄漏 |
| 栈对象、成员对象 | 直接值或引用 | 不需要堆和指针 |
| 全局单例 | 函数局部 `static` | 线程安全初始化，销毁有序 |
| 线程间共享同一句柄 | `shared_ptr` 加锁 | 对象成员仍需同步 |

::: tip 优先 unique_ptr
新代码默认从 `unique_ptr` 起步，确实需要多处共享生命周期时再改用 `shared_ptr`。反过来降级往往牵动一堆调用方。接口参数优先用引用或裸指针表达“不转移所有权”。
:::

## 小结

- RAII 把资源获取放进构造函数、释放放进析构函数，异常栈展开时释放仍然执行。
- 析构函数不应该抛异常；资源成员按声明逆序析构，拥有者通常无需再写析构函数。
- `unique_ptr` 独占、只能移动、默认删除器无额外开销，是动态对象的默认选择。
- `make_unique` 与 `make_shared` 避免 raw new 的异常窗口；`release` 只交还指针不释放。
- `shared_ptr` 通过控制块共享所有权，拷贝有原子计数成本，不要用 `use_count` 做业务逻辑。
- 强引用成环必然泄漏，反向边用 `weak_ptr`，通过 `lock()` 安全升级。
- 删除器让智能指针管理 `FILE*`、句柄、`malloc` 内存；`unique_ptr` 的删除器属于类型，`shared_ptr` 的删除器被类型擦除。
- 接口用 `T&`、`const T&`、`T*` 表达观察，用按值的智能指针表达所有权转移；控制块线程安全不等于对象线程安全。
