两个线程各自把同一个 `int` 加一 100000 次，程序结束后却打印出 143872。语句没有少写，编译也没有报错，问题在于 `++counter` 既读又写，两个线程的操作交错进行，互相覆盖了结果。这类由交错执行引发的错误正是并发编程的主战场。

## 线程的创建与收尾

`std::thread` 构造后立刻开始执行。对象析构前必须调用 `join()` 等待结束，或者调用 `detach()` 与线程脱钩，否则析构函数会直接调用 `std::terminate`。`join` 会阻塞当前线程，因此结果和错误都能在 join 之后安全读取。

```cpp title="basic_thread.cpp"
#include <iostream>
#include <thread>

int main() {
    auto work = [](int id) {
        std::cout << "worker " << id << " on "
                  << std::this_thread::get_id() << '\n';
    };
    std::thread a(work, 1);
    std::thread b(work, 2);
    a.join();
    b.join();
}
```

C++20 的 `std::jthread` 把「析构时请求停止并 join」做成了语言层面的默认行为。它的构造参数可以接收 `std::stop_token`，线程通过它检查停止请求，而不是靠一个不安全的布尔标志。

```cpp title="jthread_stop.cpp"
#include <chrono>
#include <iostream>
#include <stop_token>
#include <thread>

void worker(std::stop_token st) {
    while (!st.stop_requested()) {
        std::this_thread::sleep_for(std::chrono::milliseconds(50));
    }
}

int main() {
    std::jthread t(worker);
    std::this_thread::sleep_for(std::chrono::milliseconds(220));
    t.request_stop();  // 析构时还会自动 join
}
```

| 方式 | 收尾行为 | 适用场景 |
| --- | --- | --- |
| `join` | 阻塞等待线程结束 | 明确知道线程何时完成 |
| `detach` | 分离线程，之后无法等待 | 生命周期与进程一致的守护任务 |
| `std::jthread` | 析构时 `request_stop` 并 `join` | 作用域内可协作停止的线程 |

::: danger detach 最容易埋下悬垂引用
线程函数如果按引用捕获局部变量，或持有局部对象的指针，函数返回后线程仍在运行就会访问已销毁的内存。detach 之前要确认所有数据的生命周期都长于线程，或者把数据按值移入闭包。
:::

## 数据竞争、互斥量与锁

数据竞争的定义很明确：两个线程访问同一内存位置，至少一个线程在写，且两者之间没有同步关系（happens-before）。发生数据竞争就是未定义行为，不是「偶尔算错」而已。竞态条件（race condition）范围更宽，指的是结果依赖调度顺序，即使每个共享访问都被锁保护，程序逻辑也可能仍然有竞态。

```cpp title="mutex_counter.cpp"
#include <iostream>
#include <mutex>
#include <thread>

std::mutex mtx;
long counter = 0;

int main() {
    auto add = [] {
        for (int i = 0; i < 100000; ++i) {
            std::lock_guard lk(mtx);
            ++counter;
        }
    };
    std::thread a(add), b(add);
    a.join();
    b.join();
    std::cout << counter << '\n';
}
```

同时需要两把锁时，按不同顺序加锁会形成死锁：线程 A 持有锁 1 等锁 2，线程 B 持有锁 2 等锁 1。C++17 的 `std::scoped_lock` 可以一次锁多个互斥量，内部使用避免死锁的算法（例如按地址顺序加锁）。

```cpp title="scoped_lock.cpp"
#include <iostream>
#include <mutex>

struct Account {
    std::mutex mtx;
    int balance = 0;
};

void transfer(Account& from, Account& to, int amount) {
    std::scoped_lock lk(from.mtx, to.mtx);  // 一次锁两把，避免顺序死锁
    from.balance -= amount;
    to.balance += amount;
}

int main() {
    Account a{{}, 100}, b{};
    transfer(a, b, 30);
    std::cout << a.balance << ' ' << b.balance << '\n';
}
```

| 工具 | 能力 | 典型用途 |
| --- | --- | --- |
| `lock_guard` | 构造加锁、析构解锁 | 短小的临界区 |
| `unique_lock` | 可延迟加锁、手动解锁、移动转移 | 条件变量、需要跨作用域持锁 |
| `timed_mutex` | `try_lock_for` / `try_lock_until` | 等待有上限的路径 |

`std::timed_mutex` 的 `try_lock_for` 在超时后返回 `false`，适合「拿不到锁就走降级路径」的设计；`unique_lock` 通过 `try_lock_for` 也能做到同样的事。读写分离的场景可以用 C++17 的 `std::shared_mutex`，读共享、写独占；但要注意读锁也不等于无同步，写期间仍不能读。

## 条件变量

条件变量让线程在某个条件不满足时睡眠，直到另一个线程改变条件并发出通知。它必须和互斥量一起使用：判断谓词、修改谓词都在锁内完成。`wait` 可能被虚假唤醒，所以标准用法是带谓词的循环等待。

```cpp title="condition_variable.cpp"
#include <chrono>
#include <condition_variable>
#include <iostream>
#include <mutex>
#include <thread>

std::mutex mtx;
std::condition_variable cv;
bool ready = false;

int main() {
    std::thread worker([] {
        std::unique_lock lk(mtx);
        cv.wait(lk, [] { return ready; });
        std::cout << "worker woke\n";
    });
    std::this_thread::sleep_for(std::chrono::milliseconds(100));
    {
        std::lock_guard lk(mtx);
        ready = true;
    }
    cv.notify_one();
    worker.join();
}
```

```text title="wait 的等价展开"
while (!pred()) {
    cv.wait(lock);  // 解锁并睡眠，醒来后重新加锁
}
```

`notify_one` 唤醒一个等待者，`notify_all` 唤醒全部。通知时不必持有锁，但修改谓词的步骤必须在锁内，否则会出现「检查完条件、还没睡下，通知已经发出去」的丢失唤醒。谓词 lambda 每次醒来都会重新评估，这才是抵御虚假唤醒与竞争的关键。

::: warn 条件变量必须配谓词
`cv.wait(lock)` 不带谓词的写法只应出现在极少数底层封装里。业务代码一律用 `cv.wait(lock, predicate)`，并且在持锁时修改谓词。把通知当作「条件已经成立」的保证是错的。
:::

## 原子操作与内存序

`std::atomic<T>` 的读写不可分割，并提供「修改对其他线程何时可见」的控制。默认的 `std::memory_order_seq_cst` 最直观：所有线程看到一致的全序。掌握四个常用顺序即可：`relaxed` 只保证原子性，适合统计计数；`acquire` / `release` 成对使用，建立发布与订阅关系；`seq_cst` 保证全局顺序，是默认值。

```cpp title="atomic_orders.cpp"
#include <atomic>
#include <cassert>
#include <iostream>
#include <string>
#include <thread>

std::string payload;
std::atomic<bool> ready{false};

void writer() {
    payload = "hello";
    ready.store(true, std::memory_order_release);
}

void reader() {
    while (!ready.load(std::memory_order_acquire)) {
        std::this_thread::yield();
    }
    assert(payload == "hello");
}

int main() {
    std::thread a(writer), b(reader);
    a.join();
    b.join();
    std::cout << payload << '\n';
}
```

`writer` 对 `payload` 的写入发生在 `release` 之前，`reader` 的 `acquire` 读到 `true` 之后能看到它，二者之间建立了 happens-before。这就是发布-订阅模式的最小版本。把这里换成 `relaxed`，断言可能失败，数据竞争依然存在。

| 顺序 | 保证 | 适合的场合 |
| --- | --- | --- |
| `relaxed` | 只保证原子性，不建立跨线程同步 | 统计计数、无需排序的标志 |
| `acquire` | 之后的读写不会重排到该读之前 | 读端订阅 |
| `release` | 之前的读写不会重排到该写之后 | 写端发布 |
| `seq_cst` | 所有线程一致的全局顺序 | 默认值、普通同步逻辑 |

`volatile` 不是同步工具。它只阻止编译器优化掉可见的访问，不保证原子性，也不建立 happens-before，无法替代 `std::atomic`。C++20 起 `atomic` 还支持 `wait()` / `notify_one()`，可以在原子变量上实现更轻量的等待，但复杂同步仍应优先考虑互斥量与条件变量。

## future、promise 与异步

`std::async` 启动一个异步任务并返回 `std::future`。指定 `std::launch::async` 明确要求新线程执行；`std::launch::deferred` 表示延迟执行，等到 `get()` 或 `wait()` 时才在当前线程运行；不指定时实现可以自行选择，因此「它到底开不开线程」没有保证。

```cpp title="async_future.cpp"
#include <chrono>
#include <future>
#include <iostream>
#include <thread>

int compute(int x) {
    std::this_thread::sleep_for(std::chrono::seconds(1));
    return x * x;
}

int main() {
    std::future<int> f = std::async(std::launch::async, compute, 7);
    std::cout << "working...\n";
    std::cout << f.get() << '\n';  // get 只能调用一次
    std::future<int> d = std::async(std::launch::deferred, compute, 3);
    std::cout << d.get() << '\n';  // 延迟到 get 才执行
}
```

`future::get()` 取走结果后 future 失效，再次调用会抛出 `std::future_error`（`future_already_retrieved`）。任务里抛出的异常会被保存，在 `get()` 时重新抛出，因此异步错误不会悄悄消失。`std::async` 返回的 future 析构时会等待任务完成，而 `std::launch::deferred` 的任务如果不调用 `get()`/`wait()`，生命周期结束时不会执行。

`std::promise` 是手动设置结果的另一侧：`set_value` 或 `set_exception` 之后，对应的 `future` 才能取到结果。它适合「线程池里的任务将来才完成」这类场景，异常同样可以通过 `std::current_exception` 转交给等待方。`std::packaged_task` 把可调用对象打包成任务，调用它即可产生对应的 future，是线程池提交接口的常用零件。

`std::this_thread::sleep_for` 让当前线程至少睡指定时长，`std::this_thread::yield` 提示调度器让出时间片；两者都不会释放互斥量，持锁睡眠是典型的性能与死锁隐患。

## 线程池的简单实现

每次任务都新建线程，开销会随任务数线性增长。线程池预先启动固定数量的 worker，从共享队列中取任务执行。这个最小实现包含任务队列、互斥量、条件变量、停止标志和一组 `std::thread`。

```cpp title="thread_pool.cpp"
#include <condition_variable>
#include <functional>
#include <iostream>
#include <mutex>
#include <queue>
#include <thread>
#include <vector>

class ThreadPool {
public:
    explicit ThreadPool(int n) {
        for (int i = 0; i < n; ++i)
            workers_.emplace_back([this] { run(); });
    }
    ~ThreadPool() {
        { std::lock_guard lk(mtx_); stop_ = true; }
        cv_.notify_all();
        for (auto& w : workers_) w.join();
    }
    void submit(std::function<void()> task) {
        { std::lock_guard lk(mtx_); tasks_.push(std::move(task)); }
        cv_.notify_one();
    }
private:
    void run() {
        while (true) {
            std::function<void()> task;
            {
                std::unique_lock lk(mtx_);
                cv_.wait(lk, [this] { return stop_ || !tasks_.empty(); });
                if (stop_ && tasks_.empty()) return;
                task = std::move(tasks_.front());
                tasks_.pop();
            }
            task();  // 在锁外执行，避免阻塞其他 worker
        }
    }
    std::mutex mtx_;
    std::condition_variable cv_;
    std::queue<std::function<void()>> tasks_;
    std::vector<std::thread> workers_;
    bool stop_ = false;
};

int main() {
    ThreadPool pool(4);
    for (int i = 0; i < 8; ++i)
        pool.submit([i] { std::cout << "task " << i << '\n'; });
}
```

析构时先设置停止标志并唤醒所有 worker，再逐个 join；worker 在停止且队列为空时退出。任务返回值与异常传播可以用 `std::packaged_task` 包装成 `std::function<void()>` 后提交，返回对应的 `future`。真实项目还要考虑任务优先级、拒绝策略、动态扩容与停机时限。

## 常见并发缺陷

- **数据竞争**：共享变量没有同步就被并发读写，属于未定义行为；工具只能帮你发现问题，不能替你设计同步。
- **死锁**：多把锁顺序不一致、持锁时回调外部代码、持锁等待另一个线程 join 都是常见来源。能用 `scoped_lock` 就一次锁完，并明确全局锁顺序。
- **忘记 join / detach**：`std::thread` 析构时仍可 join 会直接终止程序；优先使用 `jthread`。
- **迭代器与引用失效**：一个线程修改 `std::vector`，另一个线程仍持有其元素引用或迭代器，扩容后访问即悬垂。
- **`shared_ptr` 的边界**：引用计数与控制块是线程安全的，但指向对象本身不线程安全；多个线程写 `*sp` 仍需原子操作或锁。引用计数归零时的析构也只发生在一个线程，析构函数的线程安全仍需自己保证。
- **初始化顺序**：函数内的静态局部变量初始化是线程安全的（magic static），但全局对象的动态初始化顺序在跨翻译单元时无法保证，应避免依赖。

## 用工具定位问题

数据竞争难以靠阅读代码发现，需要借助动态检测工具。ThreadSanitizer（TSan）在运行时记录内存访问的向量时钟，发现并报告数据竞争、锁顺序倒置等问题。

```bash title="run-tsan.sh"
g++ -std=c++20 -fsanitize=thread -g -O1 race.cpp -o race
./race
```

TSan 只能发现实际执行到的竞争，没有报告不等于没有竞争。它与 AddressSanitizer 通常不能同时启用；构建时要保留调试信息，否则报告里的栈很难读。MSVC 对应的是 `/fsanitize=address`，TSan 主要依赖 Clang/GCC 工具链。

::: tip 先同步，再优化
先用互斥量和条件变量把正确性写对、用 TSan 验证，再考虑原子操作和无锁结构。`relaxed` 只适合明确知道不需要跨线程可见性的计数；省下的那点开销，往往不值得承担推理成本。
:::

## 小结

- `std::thread` 必须 `join` 或 `detach`；`jthread` 析构时自动请求停止并等待结束，`stop_token` 提供协作式取消。
- 数据竞争指无同步的并发读写且至少一个写，属于未定义行为；互斥量、原子操作和锁的封装是基础工具。
- `lock_guard` 管简单临界区，`unique_lock` 支持延迟与转让，`scoped_lock` 一次锁多把以避免顺序死锁，`timed_mutex` 提供超时获取。
- 条件变量必须配合互斥量与谓词使用，`wait` 的循环和谓词负责抵御虚假唤醒与丢失通知。
- `atomic` 默认 `seq_cst`；`relaxed` 只保原子性，`acquire`/`release` 建立发布订阅关系，`volatile` 不能替代同步。
- `async`/`future` 传递结果与异常，`get()` 只能调用一次；`launch::async` 明确新线程，`deferred` 延迟到首次 `wait`/`get`。
