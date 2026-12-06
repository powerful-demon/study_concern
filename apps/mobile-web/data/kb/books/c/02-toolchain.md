C 的开发环境看起来简单：装个编译器、写个 `.c`、`gcc` 一下。但要做到「警告全开、单步调试、内存检查、构建可复现」，配置一次能省下之后无数小时。

## 选编译器

| 编译器 | 平台 | 特点 |
| --- | --- | --- |
| **GCC** | Linux / 嵌入式交叉编译 | 事实标准，GCC 15 默认 `gnu23` |
| **Clang** | macOS / Linux | 报错信息友好、工具链完整 |
| **MSVC** | Windows | Visual Studio 自带，C 支持偏旧 |
| TCC | 全平台 | 极小、极快，适合脚本式编译 |

```bash title="安装（Ubuntu / Debian）"
sudo apt update
sudo apt install build-essential gdb make cmake valgrind
# build-essential 会装上 gcc、g++、make、libc 头文件
```

```bash title="macOS：Xcode 命令行工具自带 clang"
xcode-select --install
clang --version
```

::: warn macOS 默认的 clang 与 Linux 的 libc
macOS 用的是 `clang` + 自带 SDK，部分 Linux 专有头文件（如 `<malloc.h>`）并不存在。写跨平台代码时尽量只用标准库，POSIX 特性通过 `#ifdef __linux__` 或 `_POSIX_C_SOURCE` 区分。
:::

## 必备编译选项

```bash title="推荐的统一编译命令"
gcc -std=c23 -Wall -Wextra -Wpedantic -Wconversion \
    -Wshadow -Wformat=2 -Wcast-align -Wstrict-prototypes \
    -O2 -g main.c -o app
```

| 选项 | 作用 | 为什么重要 |
| --- | --- | --- |
| `-std=c23` | 指定标准 | 避免用了默认扩展却不自知 |
| `-Wall -Wextra` | 常用警告 | 能提前发现大部分低级错误 |
| `-Wpedantic` | 严格标准检查 | 发现 GNU 扩展 |
| `-Wconversion` | 隐式转换警告 | 抓整数截断与符号转换 |
| `-Wshadow` | 变量遮蔽 | 抓内层变量覆盖外层 |
| `-Wformat=2` | 格式串检查 | 抓 `printf` 参数不匹配 |
| `-g` | 调试信息 | GDB 与 sanitizer 需要 |
| `-O2` | 优化 | 发布用；调试时用 `-O0 -g` |

```bash title="开发时与发布时两套参数"
# 开发：不优化，带调试信息，加 sanitizer
gcc -std=c23 -Wall -Wextra -O0 -g \
    -fsanitize=address,undefined main.c -o app

# 发布：优化、加保护
gcc -std=c23 -O2 -DNDEBUG -fstack-protector-strong \
    -D_FORTIFY_SOURCE=3 main.c -o app
```

::: tip 把选项写进变量
`CFLAGS="-std=c23 -Wall -Wextra -Wextra"` 这种重复手打的写法容易漏参数。用 Makefile（见下）或 CMake 统一管理，CI 里复用同一套。
:::

## 一个最小可用的 Makefile

```makefile title="Makefile"
CC      := gcc
CFLAGS  := -std=c23 -Wall -Wextra -Wpedantic -O2 -g
LDFLAGS := -lm
TARGET  := app
SRCS    := $(wildcard src/*.c)
OBJS    := $(SRCS:.c=.o)

$(TARGET): $(OBJS)
	$(CC) $^ -o $@ $(LDFLAGS)

%.o: %.c
	$(CC) $(CFLAGS) -c $< -o $@

debug:
	$(CC) $(CFLAGS) -O0 -g -fsanitize=address,undefined \
	    $(SRCS) -o $(TARGET)-debug

clean:
	rm -f $(OBJS) $(TARGET) $(TARGET)-debug

.PHONY: debug clean
```

关键点：

- **`$@` / `$^` / `$<` 是自动变量**，分别指目标、所有依赖、第一个依赖；
- 规则里的命令必须用 **Tab** 缩进，空格会报 `missing separator`；
- `$(wildcard)` 自动收集源文件，加新文件不用改 Makefile。

## CMake：稍大的项目用

```cmake title="CMakeLists.txt"
cmake_minimum_required(VERSION 3.20)
project(app C)

set(CMAKE_C_STANDARD 23)
set(CMAKE_C_STANDARD_REQUIRED ON)
set(CMAKE_C_EXTENSIONS OFF)

add_compile_options(
    -Wall -Wextra -Wpedantic
    $<$<CONFIG:Debug>:-O0 -g -fsanitize=address,undefined>
)

add_executable(app src/main.c src/list.c src/util.c)
target_link_libraries(app PRIVATE m)

enable_testing()
add_test(NAME smoke COMMAND app --version)
```

```bash title="构建"
cmake -S . -B build -DCMAKE_BUILD_TYPE=Debug
cmake --build build -j
ctest --test-dir build --output-on-failure
```

CMake 的价值在于跨平台与依赖管理；只有三五个文件的小项目，Makefile 会更快。

## 调试器与内存检查

```bash title="GDB 常用"
gcc -std=c23 -O0 -g main.c -o app
gdb ./app
# (gdb) b main / run / n / s / p var / bt / x/16xw ptr / info locals
```

| 工具 | 用途 | 命令 |
| --- | --- | --- |
| gdb / lldb | 断点、单步、查看内存 | `gdb ./app` |
| valgrind | 内存泄漏、越界 | `valgrind --leak-check=full ./app` |
| ASan | 地址错误，编译期插桩 | `-fsanitize=address` |
| UBSan | 未定义行为 | `-fsanitize=undefined` |
| TSan | 数据竞争 | `-fsanitize=thread` |
| `-fanalyzer` | GCC 静态分析 | `gcc -fanalyzer` |
| cppcheck / clang-tidy | 静态检查 | 见第 16 章 |

```bash title="三件套一起跑"
gcc -std=c23 -g -O0 -fsanitize=address,undefined leak.c -o leak_app
./leak_app
valgrind --leak-check=full --show-leak-kinds=all ./leak_app 2>&1 | tail -20
```

## 编辑器与 IDE

| 工具 | 适合 |
| --- | --- |
| VS Code + C/C++ 或 clangd | 最通用，轻量 |
| CLion | 完整 IDE，调试与重构强 |
| Vim / Neovim + clangd | 键盘流 |
| Visual Studio | Windows 原生、MSVC |

配 `clangd` 时生成 `compile_commands.json`：

```bash title="生成编译数据库"
cmake -S . -B build -DCMAKE_EXPORT_COMPILE_COMMANDS=ON
ln -s build/compile_commands.json .
```

有了它，编辑器才能准确跳转、补全、报错。

## 跨平台与工具链

| 场景 | 方案 |
| --- | --- |
| Linux 本机 | gcc / clang |
| Windows 用 gcc | MSYS2（MinGW-w64）、WSL2 |
| Windows 原生 | MSVC / Visual Studio |
| 嵌入式 | 交叉编译器（如 `arm-none-eabi-gcc`） |
| 多平台 CI | 矩阵：ubuntu / macos / windows + gcc / clang / msvc |

::: warn 在 Windows 上写 C 的三个选择
**WSL2**（最省心，Linux 环境完整）、**MSYS2/MinGW-w64**（能生成 .exe，工具链偏 POSIX）、**MSVC**（原生但语法支持较旧，很多 C23 特性还没有）。新手推荐 WSL2。
:::

## 常见环境问题

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| `gcc: command not found` | 没装工具链 | `apt install build-essential` |
| `undefined reference to 'sqrt'` | 没链接数学库 | 命令行加 `-lm` |
| `No such file or directory: stdio.h` | 头文件路径缺失 | 装 `libc6-dev` / 检查 SDK |
| Makefile 报 `missing separator` | 用了空格缩进 | 改成 Tab |
| 程序编译通过但运行段错误 | 未定义行为 | 用 ASan 重编译定位 |
| 警告太多？ | 没分级别 | 先用 `-Wall`，稳定后再加 `-Wconversion` |

## 小结

- Linux 上 `build-essential` 一次装齐编译器、make 与调试工具；
- 编译参数统一加 `-std=c23 -Wall -Wextra -Wpedantic -g`；
- 小项目用 Makefile，大项目用 CMake；
- 调试三件套：gdb、valgrind、ASan/UBSan；
- 用 `compile_commands.json` 让编辑器准确跳转；
- Windows 上写 C，WSL2 是最省心的选择。

下一章把基础语法与类型钉死：类型、转换、溢出与位运算。
