同一段矩阵求和代码，按行遍历耗时 8 毫秒，换成按列遍历变成 260 毫秒，编译选项完全相同。两条循环的指令数几乎一致，差别只在访问内存的顺序。性能问题大多如此：表面是“代码不够快”，根源却常落在数据布局、分配次数，以及编译器能否看到全局信息。优化的第一步不是改代码，而是拿到证据：热点在哪里，瓶颈是计算还是访存，改动能换来多少收益、又要付出多少可读性。

## 先测量，再优化

加 `inline`、手工展开循环、把局部变量换成 `register`，这些流传很广的技巧绝大多数已由编译器接管，凭直觉改往往让代码更慢也更难读。合理的顺序是：用真实数据跑真实负载，确认时间花在哪里，只对热点动手，其余地方保持清晰。

`std::chrono::high_resolution_clock` 是最易用的计时工具，适合粗粒度比较。基准要满足几个条件：用 `-O2`（或 `-O3`）构建、关闭调试检查、预热几轮、重复多次取中位数，并确保结果被真正使用，否则编译器可以直接删掉整段计算。Google Benchmark 一类框架会处理这些细节，手写计时则要自己留意。

```cpp title="bench.cpp"
#include <chrono>
#include <cstdint>
#include <iostream>
#include <vector>
int main() {
    constexpr int n = 20'000'000;
    std::vector<std::uint32_t> data(n, 1);
    auto t0 = std::chrono::high_resolution_clock::now();
    std::uint64_t sum = 0;
    for (int round = 0; round < 10; ++round) {
        for (auto x : data) sum += x;
    }
    auto t1 = std::chrono::high_resolution_clock::now();
    auto ms = std::chrono::duration<double, std::milli>(t1 - t0);
    std::cout << "sum=" << sum << " time=" << ms.count() << "ms\n";
}
```

拿到数字以后，需要知道时间具体花在哪个函数。`gprof` 需要 `-pg` 编译；`perf` 基于采样，适合看热点和调用栈；`valgrind --tool=callgrind` 统计指令数与调用关系，慢但稳定，适合比较两个版本的相对开销。三者回答的都是“慢在哪里”，值不值得改仍要靠收益判断。

```bash title="profile.sh"
g++ -O2 -g -pg bench.cpp -o bench && ./bench && gprof ./bench gmon.out
perf record -g ./bench && perf report
valgrind --tool=callgrind ./bench
```

编译选项直接决定基线。`-O2` 完成内联、寄存器分配等常规优化；`-O3` 在其上追加自动向量化、循环展开，通常更快，也可能因代码体积膨胀、寄存器压力上升而变慢。比较优化效果时必须固定其他条件。`-ffast-math` 会改变浮点语义，数值代码不要随手打开；`-march=native` 生成的指令可能无法在别的机器上运行。

| 工具或选项 | 用途 | 备注 |
| --- | --- | --- |
| `perf record -g` | 采样热点函数与调用栈 | Linux 上最常用，读取内核符号可能需要权限 |
| `gprof` | 插桩统计函数调用耗时 | 需要 `-pg` 编译，短程序误差较大 |
| `valgrind --tool=callgrind` | 指令级调用图与分支统计 | 比原生慢数十倍，看相对值 |
| `-O2` | 内联、寄存器分配等常规优化 | 性能基准的默认基线 |
| `-O3` | 追加自动向量化、循环展开 | 代码体积变大，未必更快 |
| `-DNDEBUG` | 关闭 `assert` | 发布构建的常见做法 |

::: warn 基准测试的三个前提
在 Debug 构建、没有预热、或拿合成数据测出来的数字没有比较价值。先固定 `-O2 -DNDEBUG`，用真实规模的数据，至少跑 5 次再看分布；优化前后使用同一台机器、同一组编译选项。
:::

## 缓存与内存层次

CPU 按缓存行读写内存，典型大小 64 字节。连续访问时，取一行能顺带满足后面十几个元素的请求；随机访问时，每次都可能等到下一级缓存甚至主存。矩阵的例子正是如此：按行遍历时，内层循环拿到的元素在同一行里；按列遍历时，每一步都跨过一整行，缓存行取回来只用上一个元素。

```cpp title="matrix.cpp"
#include <chrono>
#include <iostream>
#include <vector>
int main() {
    constexpr int n = 2048;
    std::vector<int> m(n * n, 1);
    auto now = [] { return std::chrono::steady_clock::now(); };
    auto ms = [](auto a, auto b) {
        return std::chrono::duration<double, std::milli>(b - a).count();
    };

    long long row = 0, col = 0;
    auto t0 = now();
    for (int i = 0; i < n; ++i)
        for (int j = 0; j < n; ++j)
            row += m[i * n + j];
    auto t1 = now();
    for (int j = 0; j < n; ++j)
        for (int i = 0; i < n; ++i)
            col += m[i * n + j];
    auto t2 = now();
    std::cout << row << ' ' << col << '\n';
    std::cout << ms(t0, t1) << "ms " << ms(t1, t2) << "ms\n";
}
```

`std::vector` 把元素连续存放，天然适合预取器和缓存；`std::list` 的每个节点单独分配，遍历时不断追逐指针，节点较小时一条缓存行装不下几个。需要频繁遍历的集合，优先选择连续存储。面向数据设计（data-oriented design）把“一帧里处理所有实体的位置分量”作为组织单位，让同类数据挨在一起，是同一思路在架构层面的延伸。

| 访问模式 | 典型开销 | 改进手段 |
| --- | --- | --- |
| 顺序读连续数组 | 一条缓存行服务多个元素 | 优先 `std::vector`、`std::array` |
| 跨行大步长访问 | 几乎每一步都缓存缺失 | 交换循环顺序、分块（tiling） |
| 链表遍历 | 指针追逐、预取器失效 | 改用连续容器存索引或扁平化节点 |
| 随机查表 | 受整块缓存容量限制 | 缩小元素体积、按 key 排序后再处理 |

## 伪共享与对齐

多线程下，两个线程写各自独立的变量，只要它们落在同一条缓存行里，硬件的缓存一致性协议仍会把整行判为已修改，两个核心来回争夺这一行，性能可能比单线程还差。这种开销叫伪共享（false sharing）。解决办法是让每个线程的计数器占据独立缓存行：`alignas(64)` 提高对象的对齐，同时把它的大小补齐到 64 的倍数。

```cpp title="false_sharing.cpp"
#include <atomic>
#include <chrono>
#include <functional>
#include <iostream>
#include <thread>
struct alignas(64) Counter {
    std::atomic<int> value{0};
};

int main() {
    Counter a, b;
    auto work = [](std::atomic<int>& c) {
        for (int i = 0; i < 10'000'000; ++i)
            c.fetch_add(1, std::memory_order_relaxed);
    };
    auto t0 = std::chrono::steady_clock::now();
    std::thread ta(work, std::ref(a.value));
    std::thread tb(work, std::ref(b.value));
    ta.join();
    tb.join();
    auto t1 = std::chrono::steady_clock::now();
    double ms =
        std::chrono::duration<double, std::milli>(t1 - t0).count();
    std::cout << a.value << ' ' << b.value << ' ' << ms << '\n';
}
```

去掉 `alignas(64)` 再运行一次：计数逻辑完全相同，两个 `std::atomic<int>` 紧挨着，耗时通常显著上升。多线程程序里计数器、队列的头尾指针、线程本地缓冲区最容易中招，可以用 `perf c2c` 定位，或者对比加填充前后的耗时。

::: note 对齐不是万能
`alignas(64)` 会放大对象体积，对只被单线程访问的数据没有必要。先确认缓存行争用存在，再为热点的共享状态加填充；把整个结构体都对齐到 64 字节，通常只是浪费内存。
:::

## 内存对齐与结构体布局

每个类型都有对齐要求，`alignof(T)` 给出它，`sizeof(T)` 是补齐后的完整大小。编译器在成员之间插入填充，让每个成员落在自己的对齐边界上；成员顺序不同，填充量就不同。下面的结构体只交换了成员顺序，大小从 24 字节变成 16 字节。

```cpp title="layout.cpp"
#include <cstddef>
#include <iostream>
struct Bad {
    char flag;
    double value;
    char tag;
};

struct Good {
    double value;
    char flag;
    char tag;
};

int main() {
    std::cout << sizeof(Bad) << ' ' << offsetof(Bad, value) << '\n';
    std::cout << sizeof(Good) << ' ' << offsetof(Good, value) << '\n';
}
```

输出第一列是 `sizeof`，第二列是 `offsetof`。`Bad` 在 `char` 之后插入 7 字节填充才能放 `double`，末尾再补齐到 8 的倍数，共 24 字节；`Good` 把 `double` 放前面，两个 `char` 共用同一段尾部填充，只需 16 字节。成员从大到小排列是最简单的优化。`offsetof` 只能用于标准布局类型；`alignof` 查询对齐，`alignas` 指定对齐，例如 `struct alignas(16) Vec4`。

## 分配器与内存池

每次 `new` 都要经过分配器，内部有查找、元数据、可能的加锁与空闲块合并，大对象还可能直接落到系统调用。单个开销不算大，但热路径上每次构造都分配一次，累计起来足以成为瓶颈；多线程并发分配还会争用同一把锁。C++17 的 `std::pmr` 把分配策略从容器类型里抽出来，让同一段代码在普通分配器和自定义资源上切换。

```cpp title="pmr_arena.cpp"
#include <iostream>
#include <memory_resource>
#include <vector>
int main() {
    std::pmr::monotonic_buffer_resource arena(1 << 20);
    std::pmr::vector<int> v(&arena);
    v.reserve(100'000);
    for (int i = 0; i < 100'000; ++i) v.push_back(i);
    std::cout << v.size() << ' ' << v.capacity() << '\n';
}
```

`monotonic_buffer_resource` 从一块预分配内存里顺序切片，`deallocate` 是空操作，资源销毁时一次性归还。它适合生命周期一致的临时数据，比如一帧的顶点、一次请求的解析结果；释放单个对象没有意义。需要反复创建和销毁的固定大小对象，则可以用对象池：预分配槽位，`acquire` 取空闲槽位，`release` 归还，避免每次构造都触碰分配器。

```cpp title="slot_pool.cpp"
#include <iostream>
#include <vector>
struct Particle { double x = 0, y = 0; };

int main() {
    std::vector<Particle> storage(1024);   // 一次分配
    std::vector<int> free_ids;
    for (int i = 1023; i >= 0; --i) free_ids.push_back(i);
    auto acquire = [&] {
        int id = free_ids.back();
        free_ids.pop_back();
        return id;
    };
    auto release = [&](int id) { free_ids.push_back(id); };
    int a = acquire();
    storage[a] = Particle{1.0, 2.0};
    std::cout << storage[a].x << '\n';
    release(a);
}
```

对象池把“分配”降级成下标操作，代价是所有权更简单、也更需要人工保证：归还后的槽位不得再使用，池本身的生命周期必须覆盖所有借出的对象。粒子系统、网络连接、任务对象这些数量有上界的场景常这样处理。如果对象构造函数有副作用，或者类型不可平凡复制，槽位池需要配合显式的构造与析构，不能只靠赋值。

## 容量与复制成本

`std::vector` 按几何级数扩容：容量不够时分配更大的块、搬移或复制现有元素、释放旧块。已知最终数量时，`reserve` 一次把容量要够，循环里的 push_back 就不会触发重分配；`shrink_to_fit` 只是请求收缩，标准不保证一定生效，而且会触发搬移，不适合放进热路径。

```cpp title="reserve.cpp"
#include <iostream>
#include <vector>
int main() {
    std::vector<int> v;
    v.reserve(1024);              // 一次分配到位
    for (int i = 0; i < 1000; ++i) v.push_back(i);
    std::cout << v.capacity() << '\n';
    v.shrink_to_fit();            // 请求收缩，非强制
    std::cout << v.capacity() << '\n';
}
```

元素搬家时，如果移动构造声明了 `noexcept`，`std::vector` 可以放心使用移动；否则为了异常安全，它宁可复制。这是 `noexcept` 移动构造对性能的实际影响。返回值方面，返回局部对象时应让编译器自己选择 NRVO；`return std::move(x);` 反而禁止 NRVO，只能退化为移动。函数参数尽量用 `const T&`，确实要保留一份副本时再按值传入。

```cpp title="rvo.cpp"
#include <iostream>
#include <string>
#include <type_traits>
struct Buffer {
    std::string data;
    Buffer() = default;
    Buffer(Buffer&&) noexcept = default;
    Buffer& operator=(Buffer&&) noexcept = default;
};

Buffer make_buffer() {
    Buffer b;
    b.data = "payload";
    return b;                 // NRVO，或隐式 move
}

int main() {
    static_assert(std::is_nothrow_move_constructible_v<Buffer>);
    Buffer b = make_buffer();
    std::cout << b.data.size() << '\n';
}
```

## 字符串与视图

`std::string` 对短字符串使用小字符串优化（SSO），把内容直接放在对象内部，不产生堆分配；libstdc++ 上通常 15 字节以内都走这条路。字符串内容较长、需要频繁传给只读函数时，`std::string_view` 只保存指针和长度，避免复制整段文本。

```cpp title="string_view.cpp"
#include <iostream>
#include <string>
#include <string_view>
std::size_t count_char(std::string_view s, char c) {
    std::size_t n = 0;
    for (char ch : s) n += (ch == c);
    return n;
}

int main() {
    std::string s = "cdn";
    std::string_view v = s;         // 不拷贝缓冲区
    std::cout << s.capacity() << ' ';
    std::cout << count_char(v, 'c') << '\n';
}
```

视图不拥有内存，生命周期不得超过它指向的字符串；不能返回指向局部字符串的 `string_view`，也不能保存 `std::string` 临时对象产生的视图。拼接场景同样要少造临时对象：循环里把 `s = s + part` 换成 `s += part`，或先算出总长度 `reserve`，比反复分配快得多。

## 内联、提示与检查

`inline` 的现代含义主要是允许多个翻译单元定义同一个函数，从而能放在头文件里；是否真的内联由优化器决定。C++20 的 `[[likely]]`、`[[unlikely]]` 告诉编译器分支的常见走向，`[[nodiscard]]` 让忽略返回值的调用产生警告。它们都是提示，不能替代算法和布局上的改进。

```cpp title="hints.cpp"
#include <cstdint>
[[nodiscard]] int read_port() { return 8080; }

int classify(std::int64_t n) {
    if (n < 0) [[unlikely]] {
        return -1;
    }
    if (n == 0) [[likely]] {
        return 0;
    }
    return 1;
}

int main() {
    int port = read_port();
    return port > 0 ? classify(0) : -1;
}
```

需要缩小二进制体积时，一些项目会加 `-fno-exceptions -fno-rtti`，代价是无法使用异常，`dynamic_cast` 与 `typeid` 也受限，部分标准库组件不能再用；这类开关应在项目层面统一评估。

很多看似性能的问题其实是正确性问题。越界写、悬垂读、未初始化值在优化构建里可能“变快”，因为编译器基于未定义行为不会发生的假设重排或删除了代码。修改性能代码前先用 sanitizer 跑一遍，再和基准一起确认结果。

```bash title="sanitize.sh"
g++ -std=c++23 -O1 -g -fsanitize=address,undefined \
    -fno-omit-frame-pointer bench.cpp -o bench_asan
./bench_asan
```

::: key 正确性先于速度
编译器的优化建立在程序没有未定义行为的前提上。可疑的内存访问先交给 `-fsanitize=address,undefined` 检查，再谈性能；为了跑得更快而关闭检查、打开语义激进的选项，只会把错误藏得更深。
:::

## 常见性能问题对照表

下表把常见现象、原因与手段放在一起。排查时先对照现象，再用采样确认，不要直接照搬手段。

| 现象 | 常见原因 | 手段 |
| --- | --- | --- |
| 循环耗时随规模超线性增长 | 反复分配与扩容、嵌套查找 | `reserve`、换哈希容器、减少临时对象 |
| 单线程快、多线程不加速 | 伪共享、锁竞争、内存带宽饱和 | `alignas(64)` 隔离、缩小临界区、检查带宽 |
| 按行快、按列慢 | 缓存不友好、跨行步长大 | 调整循环顺序、分块、改为 SoA 布局 |
| 传参或返回大对象开销高 | 拷贝、缺少移动、RVO 被 `std::move` 挡住 | `const&`、`noexcept` 移动、直接返回局部对象 |
| 小函数调用成本异常高 | 未开优化、虚调用未内联 | 确认 `-O2`、热路径去虚化、模板或内联 |
| 性能波动大且难以复现 | 分配与锁竞争、基准方法有误 | 固定环境、多轮取中位数、先看 profiler |
| 只改了标志就出现诡异结果 | 未定义行为、`-ffast-math` 放大问题 | sanitizer、移除激进标志、检查边界 |

## 小结

- 先测量后优化，基准要固定构建选项与数据规模，再看 profiler 指出的热点。
- 缓存友好度常常比指令数更重要：连续访问胜于随机访问，循环顺序决定访问模式。
- 伪共享会让多线程写相邻变量明显变慢，用 `alignas(64)` 或填充把热数据隔开。
- 结构体按对齐要求排列成员，大成员放前面通常可以减少填充；`sizeof`、`offsetof`、`alignas` 是布局分析的基本工具。
- 热路径减少分配次数：已知规模用 `reserve`，生命周期一致的数据用 `std::pmr`，固定大小对象用对象池。
- 移动构造尽量 `noexcept`，返回局部对象交给 NRVO，只读参数用 `const T&`，只读字符串参数用 `string_view`。
- `inline`、`[[likely]]`、`[[nodiscard]]` 是提示而非保证，不能替代算法和布局层面的改进。
- 怀疑性能问题时先用 sanitizer 排除未定义行为，删掉 `alignas` 或注释掉检查来“提速”前，要确认没有违反语言规则。
