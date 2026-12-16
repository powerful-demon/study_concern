访问 `std::vector` 的 `operator[]` 越界时，程序往往只是读到一块垃圾内存；换成 `at()`，同样的越界会立刻抛出 `std::out_of_range`。同一个错误，一种写法让它悄悄发生，另一种写法逼着调用方面对。错误处理要回答的正是这个问题：失败由谁发现、由谁清理、由谁决定下一步。

## throw、try 与 catch

`throw` 抛出一个对象，控制流沿调用栈向外寻找类型匹配的 `catch`。找不到匹配时调用 `std::terminate`。异常对象的类型由抛出时的静态类型决定，`catch` 做的是类型匹配而不是字符串比较。

```cpp title="basic_try.cpp"
#include <iostream>
#include <stdexcept>
#include <vector>

int main() {
    std::vector<int> v{1, 2, 3};
    try {
        std::cout << v.at(5) << '\n';
    } catch (const std::out_of_range& e) {
        std::cerr << "out_of_range: " << e.what() << '\n';
    }
}
```

匹配规则和函数重载类似，但方向相反：允许派生类到基类的转换，不做普通算术转换。`int` 不会匹配 `long` 的 handler，`const char*` 不会匹配 `bool`（除非确实想捕获指针……）。因此派生异常要写在基类异常前面，否则永远轮不到。捕获时用 `const` 引用，避免拷贝，也避免在 handler 内部改到异常对象。

```cpp title="rethrow.cpp"
#include <iostream>
#include <stdexcept>

void load() {
    throw std::runtime_error("config parse failed");
}

void call_with_context() {
    try {
        load();
    } catch (const std::exception& e) {
        std::cerr << "context: while loading config\n";
        throw;  // 保留原异常的类型与信息
    }
}

int main() {
    try {
        call_with_context();
    } catch (const std::runtime_error& e) {
        std::cerr << e.what() << '\n';
    } catch (...) {
        std::cerr << "unknown\n";
    }
}
```

不带表达式的 `throw;` 只能在 `catch` 块里使用，它重新抛出当前异常。写 `throw e;` 会按静态类型重新构造一个对象，很可能把派生异常切成基类，也丢失原始调用栈相关的上下文。`catch (...)` 捕获所有类型，适合最外层的兜底日志，或者在清理后必须重新抛出的边界。

## 栈展开与 RAII

异常离开一个函数时，编译器会沿着作用域逐层销毁自动存储期的对象，这个过程叫栈展开（stack unwinding）。局部对象、临时对象、已经构造完成的成员都会按构造的逆序析构。清理逻辑放在析构函数里，就不再需要为每条失败路径补一段释放代码。

```cpp title="raii_unwind.cpp"
#include <fstream>
#include <iostream>
#include <stdexcept>

void save() {
    std::ofstream out("out.txt");
    out << "data";
    throw std::runtime_error("disk full");
    // 抛出后 out 仍会析构，文件自动关闭
}

int main() {
    try {
        save();
    } catch (const std::exception& e) {
        std::cout << e.what() << '\n';
    }
}
```

构造函数的情况更微妙：成员按声明顺序构造，构造函数体执行时所有成员已经构造完毕。如果函数体抛出，已构造成员的析构函数会执行，但这个类自己的析构函数不会执行。手动 `new` 出来的资源如果在构造过程中泄漏，就再也回不去了。

```cpp title="ctor_failure.cpp"
#include <iostream>
#include <stdexcept>
#include <string>

struct Part {
    std::string name;
    explicit Part(const char* n) : name(n) {
        std::cout << "construct " << name << '\n';
    }
    ~Part() { std::cout << "destroy " << name << '\n'; }
};

struct Device {
    Part first{"cpu"};
    Part second{"gpu"};
    Device() { throw std::runtime_error("init failed"); }
};

int main() {
    try {
        Device d;
    } catch (const std::exception& e) {
        std::cout << "caught: " << e.what() << '\n';
    }
}
```

输出会先出现两次 `construct`，接着是两次 `destroy`（逆序），最后是 `caught`。如果第二个成员构造时抛出，则第一个成员的析构会执行，第二个成员的析构不会执行——它没有构造成功。构造函数里申请的资源应该立刻交给一个 RAII 成员保管，而不是留到函数体里裸奔。

::: warn 构造函数失败不等于对象存在
构造没完成的对象不执行自身析构，但已经构造完成的基类和成员会正常析构。构造函数体里的裸指针、文件句柄必须在成员里用 RAII 托管，否则抛异常时必然泄漏。
:::

## 三个异常安全等级

讨论异常安全时，先要标明「什么保证」。业界通常分三级：不抛、强保证、基本保证。标准库容器的大多数操作至少提供基本保证；提交式的 `push_back`、`swap`、`clear` 等在条件满足时提供强保证或不抛保证。

| 等级 | 失败后的状态 | 典型手段 |
| --- | --- | --- |
| no-throw | 操作不抛异常，否则直接终止 | `swap`、`vector::empty`、析构函数 |
| strong | 对象保持操作前的状态 | copy-and-swap、先构造后交换 |
| basic | 对象仍有效、无泄漏，但内容可能改变 | 标准容器的大多数失败情形 |

```cpp title="strong_guarantee.cpp"
#include <iostream>
#include <vector>

void assign(std::vector<int>& dst, const std::vector<int>& src) {
    std::vector<int> copy(src);  // 可能抛异常的工作先做
    dst.swap(copy);              // 交换本身不抛异常
}

int main() {
    std::vector<int> v{1, 2, 3};
    assign(v, {4, 5});
    std::cout << v.size() << '\n';
}
```

强保证常用「先复制、后交换」实现：新内容在临时对象里做完所有可能失败的步骤，最后用不抛异常的交换提交。代价是额外的分配与拷贝，不总是值得。很多时候只要保证对象仍处于可析构、可继续使用的状态（基本保证）就够了。

## noexcept 与异常边界

`noexcept` 是对调用方的承诺：这个函数不会让异常穿出去。违反承诺的后果是 `std::terminate`，不会给上层任何补救机会。`noexcept(expr)` 则是运算符，回答「表达式是否可能抛异常」。

```cpp title="noexcept_move.cpp"
#include <iostream>
#include <memory>
#include <type_traits>
#include <utility>
#include <vector>

struct Buf {
    std::unique_ptr<int[]> data;
    Buf() = default;
    Buf(Buf&&) noexcept = default;
    Buf& operator=(Buf&&) noexcept = default;
    Buf(const Buf&) = delete;
};

static_assert(std::is_nothrow_move_constructible_v<Buf>);
static_assert(noexcept(std::declval<Buf&>() = std::declval<Buf&&>()));

int main() {
    std::vector<Buf> v;
    v.emplace_back();
    v.emplace_back();
    std::cout << noexcept(Buf(std::declval<Buf&&>())) << '\n';
}
```

这个承诺会影响性能：`std::vector` 扩容时，如果元素的移动构造是 `noexcept`，就放心地移动元素；否则它宁可复制元素来保留强异常保证。所以移动构造和移动赋值应当尽可能声明 `noexcept`。

析构函数默认也是 `noexcept(true)`。这是合理的：栈展开过程中再抛异常，通常意味着撤销逻辑本身失败，继续展开也无从收拾，标准选择直接调用 `std::terminate`。确实有失败可能的清理操作，要在析构函数内部捕获并记录。

需要关闭的连接、需要 flush 的网络缓冲，应当提供显式的 `close()` 或 `flush()`，让调用方在正常路径上检查结果；析构函数只做不会失败的最后清理。把失败报告延迟到析构阶段，调用方既没法选择重试，也没法记录有意义的上下文。

::: danger 析构函数不得向外抛异常
从析构函数抛出的异常若发生在栈展开期间会立刻终止程序；即使不在展开期间，调用方也很难安全地处理一个「对象已经半销毁」的错误。需要报告失败就提供显式的 `close()` / `flush()`，让调用方自己检查。
:::

## 标准异常体系

标准库以 `std::exception` 作为异常根类，`what()` 返回一段说明文字。常见分支按「谁的问题」划分：`logic_error` 表示调用方违反了前置条件，通常在发版前就应当修掉；`runtime_error` 表示运行环境给出的失败，调用方需要准备应对。

| 类型 | 含义 | 常见来源 |
| --- | --- | --- |
| `std::exception` | 所有标准异常的基类 | `what()` 返回错误描述 |
| `std::logic_error` | 程序逻辑或前置条件错误 | `invalid_argument`、`out_of_range` |
| `std::runtime_error` | 运行环境导致的失败 | 文件、网络、解析 |
| `std::bad_alloc` | 内存分配失败 | `new`、容器扩容 |
| `std::system_error` | 携带 `std::error_code` 的异常 | 系统调用、线程创建 |
| `std::bad_cast` | 错误的向下类型转换 | `dynamic_cast` 引用形式 |

自定义异常通常继承 `std::runtime_error`，这样既保留 `what()`，又能让调用方按具体类型区分。

```cpp title="custom_error.cpp"
#include <iostream>
#include <stdexcept>
#include <string>
#include <utility>

class ConfigError : public std::runtime_error {
public:
    ConfigError(std::string key, const std::string& reason)
        : std::runtime_error("config '" + key + "': " + reason),
          key_(std::move(key)) {}
    const std::string& key() const noexcept { return key_; }
private:
    std::string key_;
};

int main() {
    try {
        throw ConfigError("timeout", "must be positive");
    } catch (const ConfigError& e) {
        std::cerr << e.what() << " [key=" << e.key() << "]\n";
    } catch (const std::exception& e) {
        std::cerr << "other: " << e.what() << '\n';
    }
}
```

## 用类型表达「可能失败」

异常适合罕见、无法就地处理的失败。参数错误、查找未命中、解析失败这类可预期的结果，用返回值表达往往更清楚，也更容易在性能敏感的路径上使用。C++17 的 `std::optional` 表示「可能有值，也可能没有」，但不携带失败原因。

```cpp title="optional_result.cpp"
#include <iostream>
#include <optional>
#include <string>

std::optional<int> parse_int(const std::string& s) {
    try {
        std::size_t pos = 0;
        int v = std::stoi(s, &pos);
        if (pos != s.size()) return std::nullopt;
        return v;
    } catch (...) {
        return std::nullopt;
    }
}

int main() {
    if (auto v = parse_int("42")) {
        std::cout << *v << '\n';
    }
    std::cout << parse_int("4x").value_or(-1) << '\n';
}
```

C++23 的 `std::expected<T, E>` 把成功值和错误值放进同一个返回类型，适合需要错误原因的场合，且避免了异常。`std::variant` 也能表达「成功值或某几种错误」的和类型，但访问时要用 `std::get_if` 或 `std::visit` 区分分支。三者的取舍见后文。

```cpp title="expected_result.cpp"
#include <expected>
#include <iostream>
#include <string_view>

enum class ParseError { invalid };

std::expected<int, ParseError> parse(std::string_view s) {
    if (s.empty()) return std::unexpected(ParseError::invalid);
    int value = 0;
    for (char c : s) {
        if (c < '0' || c > '9') {
            return std::unexpected(ParseError::invalid);
        }
        value = value * 10 + (c - '0');
    }
    return value;
}

int main() {
    auto ok = parse("123");
    if (ok) std::cout << "ok " << *ok << '\n';
    auto bad = parse("12x");
    if (!bad) std::cout << "error\n";
}
```

系统级 API 则常用 `std::error_code`：它包含一个整数错误值和一个分类（category），可以按值传递、不依赖异常。这类接口通常有「抛异常」和「传入 error_code」两个重载，例如 `std::filesystem` 的操作。

`std::system_error` 是携带 `error_code` 的异常类型，`std::thread` 构造失败、`std::mutex` 的某些操作都可能抛出它。捕获后可用 `e.code()` 取出错误码做进一步判断。`std::filesystem::file_size(p, ec)` 这类带 `error_code&` 参数的重载不会因为文件不存在而抛异常，而是把状态写进 `ec` 并返回一个无效值，适合把错误交给调用方自己决定的场合。

| 机制 | 优点 | 代价 |
| --- | --- | --- |
| 异常 | 不污染返回类型，构造失败也能报告 | 抛出昂贵，要求调用链上允许异常 |
| `error_code` / `expected` | 局部、显式、易于嵌入性能热点 | 每层都要转发和检查 |
| `variant` | 可携带多种错误负载 | 访问需要分支或 `visit` |

## 异常与错误码的取舍

选择机制时看三个问题：失败是否可预期、失败后能否就地处理、调用链上是否允许异常传播。可预期的失败（查找未命中、输入格式不对）用返回值；无法返回错误码的构造函数、运算符重载、深层调用中的环境故障用异常。二者混用不是罪过，重要的是同一层接口的约定保持一致。

异常的运行时成本要分清两件事：进入 `try` 块与正常返回路径，在零成本异常模型下基本不产生额外指令，编译器只生成元数据表；真正昂贵的是 `throw` 本身——分配异常对象、查表、展开栈、调用析构。异常被用于正常控制流时，代价才显著。

编译选项也会影响体积与能力：`-fno-exceptions` 可以让编译器去掉展开相关的元数据，但使用 `throw`、`try`、`catch` 的代码无法编译，标准库的某些边界行为也需要重新评估。嵌入式或禁用异常的工程常配合 `error_code`、`expected` 风格的接口。

```bash title="build-options.sh"
# 常规构建，保留异常
g++ -std=c++23 -O2 app.cpp -o app

# 关闭异常（源码中不能出现 throw / try / catch）
g++ -std=c++23 -O2 -fno-exceptions app.cpp -o app_noeh
```

::: note 零成本的是「进入 try」
现代实现用表驱动展开：不抛异常时，`try` 块的正常路径几乎没有运行时代价。抛出一个异常则要走分配、类型查找、栈展开等一系列步骤，量级通常是微秒。结论是「用异常表达异常情况」，而不是「禁止使用异常」。
:::

## 小结

- `throw` 抛出对象，`catch` 按类型匹配；捕获用 `const` 引用，派生类写在基类前，`catch (...)` 只做兜底。
- `throw;` 重新抛出当前异常并保留原始类型与信息；`throw e;` 可能触发对象切片。
- 栈展开会自动析构已构造完成的局部对象与成员；异常安全的根基是 RAII，而不是成排的 `catch`。
- 异常安全分 no-throw、strong、basic 三级；copy-and-swap 是强保证的典型手法，但要权衡拷贝开销。
- `noexcept` 是接口承诺；析构函数默认 `noexcept`，移动构造尽量 `noexcept`，以便容器优先移动。
- 自定义异常通常继承 `std::runtime_error`；`std::exception` 体系提供了 `what()` 与类型区分的共同基础。
- `optional` 表示缺失，`expected` / `variant` 携带失败原因，`error_code` 面向系统错误；接口约定要统一。
