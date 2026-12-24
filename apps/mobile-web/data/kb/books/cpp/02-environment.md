C++ 的第一个门槛不是语法，而是「怎么把这段代码跑起来」。编译器选哪个、头文件和源文件怎么组织、CMake 怎么写、第三方库怎么接——这几件事不顺，后面全是摩擦。

## 编译器

| 编译器 | 平台 | 特点 |
| --- | --- | --- |
| GCC (`g++`) | Linux / Windows(MinGW) | Linux 默认，标准支持好 |
| Clang (`clang++`) | 全平台 | 错误信息友好，工具链强 |
| MSVC (`cl`) | Windows | Visual Studio 自带，Windows 生态 |

```bash title="命令行编译"
# 单文件
g++ -std=c++23 -Wall -Wextra -O2 main.cpp -o demo

# 多文件
g++ -std=c++23 -O2 main.cpp math.cpp -o demo

# Clang
clang++ -std=c++23 -Wall -Wextra main.cpp -o demo
```

| 选项 | 作用 |
| --- | --- |
| `-std=c++23` | 指定标准（`c++17`、`c++20`） |
| `-Wall -Wextra` | 打开常用警告 |
| `-O2` / `-O3` | 优化级别 |
| `-g` | 保留调试信息 |
| `-fsanitize=address` | 地址消毒器（查内存错误） |
| `-fsanitize=undefined` | 未定义行为检查 |
| `-I 目录` | 头文件搜索路径 |
| `-L 目录 -l 库名` | 链接库 |

::: tip 从第一天就开 `-Wall -Wextra`
不打开警告的 C++ 代码，一半问题要等运行时才暴露。把警告当错误写（`-Werror`），初期多花几分钟，后期少踩很多坑。
:::

## CMake 项目骨架

CMake 是现代 C++ 的事实标准构建工具：写一次描述，生成各平台的构建文件。

```text title="标准目录结构"
my-project/
├── CMakeLists.txt
├── include/
│   └── math.h
├── src/
│   ├── main.cpp
│   └── math.cpp
└── tests/
```

```cmake title="CMakeLists.txt"
cmake_minimum_required(VERSION 3.20)
project(demo LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 23)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

add_executable(demo
    src/main.cpp
    src/math.cpp
)
target_include_directories(demo PRIVATE include)
target_compile_options(demo PRIVATE -Wall -Wextra)
```

```bash title="配置、编译、运行"
cmake -S . -B build          # 生成构建文件到 build/
cmake --build build          # 编译
./build/demo                 # 运行
```

| 命令 | 作用 |
| --- | --- |
| `cmake -S . -B build` | 配置（生成 Makefile / Ninja / VS 工程） |
| `cmake --build build` | 编译 |
| `cmake --build build -j` | 并行编译 |
| `ctest` | 跑测试 |
| `cmake -S . -B build -G Ninja` | 指定生成器 |

::: note 为什么用 CMake 而不是手写 Makefile
CMake 描述的是「项目结构」，不是「每条命令」；换平台、换编译器、加依赖都是改几行。大型项目的依赖传递（`target_link_libraries`）也只有 CMake 体系能撑住。
:::

## 多文件组织

```cpp title="include/math.h"
#pragma once

int add(int a, int b);
int mul(int a, int b);
```

```cpp title="src/math.cpp"
#include "math.h"

int add(int a, int b) { return a + b; }
int mul(int a, int b) { return a * b; }
```

```cpp title="src/main.cpp"
#include "math.h"
#include <iostream>

int main() {
    std::cout << add(2, 3) << '\n';
    std::cout << mul(2, 3) << '\n';
}
```

| 规则 | 原因 |
| --- | --- |
| 头文件放声明，源文件放定义 | 避免重定义错误 |
| 头文件加 `#pragma once` | 防重复包含 |
| 每个 `.cpp` 编译成 `.o`，链接时合并 | 修改一个文件只需重编它 |
| 声明与定义签名完全一致 | 否则链接找不到符号 |

::: warn 头文件里不要定义全局函数或变量
除非加 `inline`（C++17 起变量也可以 `inline`），否则每个包含该头文件的 `.cpp` 都会生成一份定义，链接时报重定义。
:::

## 依赖管理

| 方式 | 适合 | 命令 |
| --- | --- | --- |
| 系统包管理器 | Linux 上快速装库 | `apt install libfmt-dev` |
| vcpkg | 跨平台 | `vcpkg install fmt` |
| Conan | 大型与多配置 | `conan install .` |
| FetchContent | 少量头文件库 | CMake 内置，直接拉源码 |
| 直接拷贝头文件 | header-only 库 | 放 `third_party/` |

```cmake title="FetchContent 拉 header-only 库"
include(FetchContent)

FetchContent_Declare(
    fmt
    GIT_REPOSITORY https://github.com/fmtlib/fmt.git
    GIT_TAG 11.0.0
)
FetchContent_MakeAvailable(fmt)

target_link_libraries(demo PRIVATE fmt::fmt)
```

::: tip header-only 库直接放 third_party/
像 nlohmann/json、fmt（部分）这种只有头文件的库，直接放进 `third_party/` 加一个 `target_include_directories` 最省事，不用引入包管理器。
:::

## 调试：gdb 与 lldb

```bash title="编译带调试信息，再用 gdb"
g++ -std=c++23 -g -O0 main.cpp -o demo
gdb ./demo
# 常用命令：
#   break main      在 main 打断点
#   run             运行
#   next / step     下一行 / 进入函数
#   print x         打印变量
#   bt              调用栈
#   continue        继续
```

```text title="调试器的三类断点"
普通断点    break main.cpp:12
条件断点    break main.cpp:12 if x > 100
观察点      watch x          （x 被修改时停下）
```

| 工具 | 用途 |
| --- | --- |
| `gdb` / `lldb` | 命令行调试 |
| VS Code + gdb | 图形化断点与变量查看 |
| `valgrind --leak-check=full` | 内存泄漏检查 |
| `-fsanitize=address` | 运行时查越界、UAF、泄漏 |
| `-fsanitize=thread` | 查数据竞争 |
| `perf` / `gprof` | 性能分析 |

::: danger 不要用 `cout` 调试代替断点
`cout` 会改变时序（尤其在多线程里），还会污染输出。用断点看变量、看调用栈，是定位问题最快的方式。
:::

## 格式化与静态检查

```bash title="clang-format / clang-tidy"
clang-format -i src/*.cpp include/*.h      # 统一格式
clang-tidy src/main.cpp -p build           # 静态检查
```

```text title=".clang-format 片段"
BasedOnStyle: Google
IndentWidth: 4
ColumnLimit: 80
PointerAlignment: Left
```

| 工具 | 作用 |
| --- | --- |
| `clang-format` | 自动格式化（团队统一风格） |
| `clang-tidy` | 静态分析（未初始化、多余拷贝、裸 new 等） |
| `cppcheck` | 轻量静态检查 |
| `include-what-you-use` | 多余的 include 分析 |

::: note 格式化交给工具
团队里争论缩进 2 格还是 4 格没有意义，让 `clang-format` 统一格式化，代码评审只看逻辑。
:::

## 常见编译错误速查

| 错误 | 含义 | 修法 |
| --- | --- | --- |
| `undefined reference to ...` | 链接时找不到定义 | 编译上对应的 `.cpp` 或链接库 |
| `multiple definition of ...` | 重复定义 | 头文件里别定义函数，或加 `inline` |
| `expected ';' before ...` | 语法错误（常是上一行缺分号） | 看报错行的上一行 |
| `no matching function for call` | 参数类型不匹配 | 检查类型与重载 |
| `'x' was not declared in this scope` | 没包含头文件或拼错 | 补 `#include` |
| `cannot convert ... to ...` | 隐式转换不允许 | 用 `explicit` 的构造或静态转换 |

## 小结

- 编译器按平台选：GCC / Clang / MSVC，务必开 `-std=` 与 `-Wall -Wextra`。
- CMake 描述项目结构，`cmake -S . -B build` + `cmake --build build` 是标准流程。
- 头文件放声明、源文件放定义、加 `#pragma once`，否则会重定义。
- 小依赖用 FetchContent 或 `third_party/`，大依赖用 vcpkg / Conan。
- 调试用断点而不是 `cout`，`-g -O0` 编译，`gdb` 加条件断点与观察点。
- 运行时错误用 `-fsanitize=address,undefined`，它比事后排查省十倍时间。
- 格式化与静态检查交给 `clang-format` 与 `clang-tidy`。
- 链接错误看「有没有编译/链接对应的定义」，重定义错误看「头文件里是不是写了定义」。
