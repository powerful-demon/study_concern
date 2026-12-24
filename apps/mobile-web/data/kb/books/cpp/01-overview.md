C++ 是那种「学一次、用十年，但每次都能挖出新东西」的语言。它既要贴近硬件（指针、布局、零开销抽象），又要提供高级能力（泛型、面向对象、并发），这两头拉扯出了它的复杂度。这一章先建立整体图景。

## C++ 的定位

**系统级性能 + 高级抽象。** C++ 允许你直接管理内存、控制对象布局、写出和 C 差不多的性能，同时又能用类和模板把复杂度封装起来。

```cpp title="同一个任务的两种写法"
// 贴近底层：手动管理数组
int* arr = new int[10];
for (int i = 0; i < 10; ++i) arr[i] = i;
delete[] arr;

// 高级抽象：容器和算法
#include <vector>
#include <algorithm>
std::vector<int> v(10);
std::iota(v.begin(), v.end(), 0);
```

| 场景 | C++ 适合度 | 说明 |
| --- | --- | --- |
| 游戏引擎 / 图形 | 极高 | 性能与直接控制内存 |
| 高频交易 / 低延迟 | 极高 | 可控的延迟与内存布局 |
| 嵌入式 / 操作系统 | 极高 | 无 GC，可预测 |
| 数据库 / 存储引擎 | 极高 | 内存控制与并发 |
| 浏览器 / 运行时 | 极高 | 大型工程实践的代表 |
| 桌面应用 | 高 | Qt / ImGui |
| Web 后端 | 中 | 开发效率不如 Go/Java |
| 脚本 / 数据处理 | 低 | 用 Python |
| 移动端 App | 中 | 用 Kotlin/Swift 或跨平台框架 |

::: note 「零开销抽象」是什么意思
C++ 的设计原则之一：你为抽象付出的代价不应该超过手写底层代码。`std::vector` 的遍历、`std::sort` 的比较，编译后和手写循环/快排几乎一样快。代价是——你得先学会它，而且它不会替你兜底。
:::

## 标准与演进

```text title="标准版本地图"
C++98 / 03     第一个标准：STL、模板、异常
C++11          分水岭：auto、lambda、移动语义、智能指针、线程
C++14          小修：泛型 lambda、make_unique
C++17          结构化绑定、optional、filesystem、if constexpr
C++20          最大一次：concepts、ranges、modules、coroutines
C++23          expected、print、views::zip、deducing this
```

| 版本 | 代表特性 |
| --- | --- |
| C++11 | `auto`、`nullptr`、lambda、`unique_ptr`、`std::thread` |
| C++17 | `string_view`、`optional`、`filesystem`、结构化绑定 |
| C++20 | concepts、ranges、`std::format`、`jthread` |
| C++23 | `std::expected`、`std::print`、`deducing this` |

::: tip 学习顺序推荐 C++17 起步
C++11/17 是现代写法的基线，绝大多数项目（含存量代码）都在这个水平。先把 `auto`、范围 for、智能指针、移动语义、lambda、`optional` 用熟，再学 concepts 和 ranges。
:::

## 编译模型

C++ 的构建分三步，理解它才能看懂「头文件」「链接错误」是怎么回事。

```text title="从源码到可执行文件"
main.cpp
  │  预处理   展开 #include、宏替换
  ▼
main.i
  │  编译     语法分析、优化、生成汇编
  ▼
main.s
  │  汇编     汇编器生成目标文件
  ▼
main.o
  │  链接     合并目标文件、解析符号、链接库
  ▼
a.out / a.exe
```

```cpp title="头文件 + 源文件的最小组织"
// math.h
#pragma once
int add(int a, int b);

// math.cpp
#include "math.h"
int add(int a, int b) { return a + b; }

// main.cpp
#include "math.h"
#include <iostream>
int main() {
    std::cout << add(1, 2);
}
```

| 概念 | 含义 | 常见错误 |
| --- | --- | --- |
| 声明 vs 定义 | 声明告诉编译器「有这个东西」 | 只有声明没有定义 → 链接错误 |
| 一次定义规则 | 全局函数/变量只能定义一次 | 头文件里定义函数 → 重定义 |
| 头文件保护 | `#pragma once` 或 include guard | 重复包含 |
| 链接 | 把符号解析到地址 | `undefined reference` |

::: danger 「链接错误」几乎都是没定义
`undefined reference to 'foo()'` 表示编译时找到了声明，链接时找不到定义。常见原因：忘了编译某个 `.cpp`、函数声明与定义签名不一致、库没链接（`-lm`、`-lpthread`）。
:::

## 适合与不适合

| 需求 | 选 C++ | 选别的 |
| --- | --- | --- |
| 极致性能与内存控制 | ✅ | — |
| 大型泛型库（STL/Boost 风格） | ✅ | — |
| 快速开发 Web 后端 | — | Go / Java / Python |
| 数据分析与脚本 | — | Python |
| 内存绝对安全 | — | Rust / Java / C# |
| 简单 CRUD | — | 任何高级语言 |

## 学习路线

```text title="按投入产出排序"
第 1 周  编译模型、类型与 const、控制流与函数
第 2 周  指针、引用、内存与 RAII
第 3 周  类、构造/析构、运算符重载
第 4 周  继承、虚函数、多态
第 5 周  模板与 STL 容器、算法、lambda
第 6 周  智能指针、移动语义、异常
第 7 周  并发、IO、现代 C++ 新特性
长期     性能优化、CMake、坑与面试
```

三条建议：

1. **边写边编。** C++ 的报错是老师。每个代码块都亲手编译一遍，看错误信息怎么指向真正的问题。
2. **先学「现代写法」，再知旧写法。** 先学 `std::vector` 和 `unique_ptr`，再知道 `new[]` 和 `delete`；先学 lambda，再知道函数对象。
3. **理解 UB 比背语法重要。** C++ 很多「能跑」的代码其实是未定义行为，换个编译器/优化级别就崩。第 19 章专门讲这个。

## 小结

- C++ 的定位是「系统级性能 + 高级抽象」，靠零开销抽象把两者缝在一起。
- 标准从 C++98 走到 C++23，C++11、C++20 是两个大分水岭。
- 编译分预处理、编译、汇编、链接四步；「未定义引用」几乎都是没定义或没链接。
- 头文件放声明，源文件放定义；函数定义放头文件会导致重定义错误。
- 适合引擎、交易、嵌入式、数据库、浏览器这类性能敏感领域；不适合脚本与简单 CRUD。
- 学习顺序：现代写法优先，先容器与智能指针，再裸指针与手动内存。
- 未定义行为是 C++ 最大的坑，比语法细节更值得花时间。
- 报错要读，每个示例都亲手编译一遍，比看十遍强。
