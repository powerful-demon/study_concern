using System.Text.Json;

namespace HongJiInn.Desktop.Data;

/// <summary>
/// v0.8 长课：C / Python / JavaScript 各 20 章，基于 fstudy 学习手册改编。
/// 每章含长文正文、原创漫画/图解、1 个可运行动手实验、2 条官方来源。
/// 本文件由 .dsh/course-v8/build_course.py 生成，改内容请改生成器。
/// </summary>
public static class SeedCourseContent
{
    public sealed record Source(string Url, string Title, string UsedFor);

    public sealed record Chapter(
        string Lang, string ChapterId, string Prefix, int Index, string Key, string Title,
        string Summary, string BodyMd, string DemoCode, string DemoExpected, string DemoSource,
        string? Diagram, Source[] Sources);

    public static readonly Chapter[] Chapters =
    [
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 1,
            Key: "c/01-overview",
            Title: "认识 C 语言",
            Summary: "C 是「可移植的汇编」。这一章讲清它的编译模型、C23 这一版的变化、它为什么至今仍是操作系统与嵌入式的默认语言，以及适合与不适合的场景。",
            BodyMd: """
            > 导读：C 是「可移植的汇编」。这一章讲清它的编译模型、C23 这一版的变化、它为什么至今仍是操作系统与嵌入式的默认语言，以及适合与不适合的场景。
            
            ![客栈小剧场 · 认识 C 语言](course/c/01-overview.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            C 语言常被称作「可移植的汇编」：它足够接近机器，能让你精确控制内存布局；又足够抽象，能在几十种 CPU 和操作系统上编译运行。操作系统的内核、数据库的引擎、嵌入式的固件，大量底层组件至今仍是 C 写的。
            
            它的特点很鲜明：语法简单、标准库克制、**几乎不对你做任何检查**。这正是它快的原因，也是它容易出事故的原因——理解 C 的「信任边界」，比背语法重要得多。
            
            ## 编译模型
            
            C 不像 Python、Java 那样直接运行源文件，要经过四步：
            
            ```text
            hello.c
              │ 1. 预处理：展开 #include、#define，处理条件编译
              ▼
            hello.i（纯 C 文本）
              │ 2. 编译：语法分析 → 中间表示 → 优化 → 生成汇编
              ▼
            hello.s（汇编）
              │ 3. 汇编：汇编器把汇编转成机器码，得到目标文件
              ▼
            hello.o（目标文件，含符号表）
              │ 4. 链接：把多个 .o 和库（libc、m、pthread）拼起来
              ▼
            a.out / hello（可执行文件）
            ```
            
            ```bash
            gcc -E hello.c -o hello.i     # 预处理
            gcc -S hello.i -o hello.s     # 编译成汇编
            gcc -c hello.s -o hello.o     # 汇编成目标文件
            gcc hello.o -o hello          # 链接
            bash -c './hello'             # 运行
            ```
            
            这条链路解释了很多现象：为什么需要**头文件**（声明在预处理阶段被复制进来）、为什么会有**链接错误 undefined reference**（声明有了，定义没找到）、为什么 `static` 能隐藏符号。
            
            ## 一个最小的完整程序
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
                printf("Hello, C23!\n");
                return 0;
            }
            ```
            
            ```bash
            gcc -std=c23 -Wall -Wextra -O2 hello.c -o hello
            ./hello
            ```
            
            几个细节：
            
            | 元素 | 说明 |
            | --- | --- |
            | `int main(void)` | `void` 明确表示无参数；`main(int argc, char *argv[])` 是带参数的版本 |
            | `return 0` | 返回给操作系统，`0` 表示成功 |
            | `#include <stdio.h>` | 引入标准库中的声明，不是链接 |
            | `-std=c23` | 指定语言标准；GCC 15 起默认就是 `gnu23` |
            | `-Wall -Wextra` | 打开几乎全部有用警告，**永远建议打开** |
            
            ## 为什么 C 至今仍是底层默认
            
            | 优势 | 说明 |
            | --- | --- |
            | 运行效率 | 生成的机器码接近手写汇编，没有运行时和 GC |
            | 内存控制 | 布局、对齐、生命周期全部可控 |
            | 可移植性 | 标准库与编译器覆盖几乎所有平台 |
            | 与硬件接口 | 寄存器、中断、DMA 都能直接操作 |
            | 生态 | 几乎所有语言和库都提供 C 接口（FFI） |
            | 简单 | 语言核心小，一年能学完语法，剩下的是经验 |
            
            代价也同样明确：
            
            | 代价 | 说明 |
            | --- | --- |
            | 没有自动内存管理 | 泄漏、悬垂指针、重复释放全靠自己 |
            | 没有边界检查 | 数组越界不会报错，直接踩内存 |
            | 未定义行为 | 很多写法「看起来能跑」，换个编译器或优化等级就崩 |
            | 字符串与容器原始 | 没有长度、没有泛型、没有标准容器 |
            | 并发与错误处理 | 标准库克制，多数要靠 POSIX 或第三方 |
            
            ::: key 一句话概括
            **C 把「控制权」和「安全责任」一起交给你。** 写 C 的核心能力不是语法，而是判断「这段代码在什么情况下会是未定义行为」。
            :::
            
            ## 标准版本怎么选
            
            | 版本 | 年份 | 关键变化 | 建议 |
            | --- | --- | --- | --- |
            | C89 / C90 | 1989 | 第一个正式标准 | 只用于极老平台或课程 |
            | C99 | 1999 | `for` 内声明变量、`//` 注释、可变长数组、`inline`、`<stdint.h>` | 最小可用基线 |
            | C11 | 2011 | `_Generic`、`_Static_assert`、线程库、原子操作 | 已很常用 |
            | C17 | 2017 | 缺陷修复，无新特性 | 与 C11 几乎一致 |
            | **C23** | **2024**（ISO/IEC 9899:2024） | `auto` 推断、`nullptr`、`constexpr`、`typeof`、`[[attributes]]`、`_BitInt`、二进制字面量 | **新代码首选** |
            
            **GCC 15（2025 年发布）与 Clang 20** 都已较完整支持 C23，GCC 15 起不加 `-std` 时默认就是 `gnu23`。老项目为了兼容仍可写 `-std=c11`，但新代码没有理由停在 C99。
            
            ::: tip 学 C 要学的「版本」
            网上大量教程写于 C99 之前，里面混着 `void main()`、`gets()`、`fflush(stdin)` 这些错误写法。学到任何写法，先用 `-std=c23 -Wall -Wextra -pedantic` 编译一遍，编译器会告诉你哪些不对。
            :::
            
            ## 适合什么，不适合什么
            
            **适合：**
            
            - 操作系统、驱动、嵌入式固件；
            - 数据库、编译器、虚拟机等对性能敏感的基础设施；
            - 需要被其他语言调用的底层库（FFI 接口）；
            - 对内存布局有硬性要求的场景（协议解析、序列化）；
            - 学习计算机系统的第一步。
            
            **不太适合：**
            
            - 业务逻辑复杂、迭代快的应用（用 Go、Rust、Python 更快出活）；
            - 需要大量字符串处理与数据结构的场景（C 里这些都要自己造）；
            - 团队里没人熟悉内存与未定义行为（事故率会很高）。
            
            ## 和 C++、Rust、Go 的对比
            
            | 维度 | C | C++ | Rust | Go |
            | --- | --- | --- | --- | --- |
            | 内存安全 | 无保障 | 部分（RAII、智能指针） | 编译期强保证 | GC |
            | 抽象能力 | 弱 | 极强（模板、类） | 强（trait） | 中 |
            | 学习曲线 | 语法简单，坑深 | 最陡 | 陡（所有权） | 平缓 |
            | 运行时 | 几乎为零 | 可接近零 | 极小 | 自带运行时 |
            | 生态 | 极广 | 广 | 成长中 | 广 |
            | 典型用途 | 内核、嵌入式、库 | 游戏、图形、系统 | 系统、基础设施 | 云原生服务 |
            
            选型的务实说法：**要极致控制或对接硬件 → C**；**要 C 的性能又要结构 → C++**；**新系统项目且团队愿意投入 → Rust**；**写服务 → Go**。
            
            ## 这本手册怎么读
            
            全书 20 章，分六个部分：
            
            - **起步（1–3）**：认识 C、装好工具链、把类型与运算符钉死；
            - **语法与数据结构（4–7）**：控制流与函数、指针、内存、结构体；
            - **核心机制（8–10）**：预处理器、字符串、IO；
            - **标准库（11–14）**：stdlib、数据结构实现、宏与泛型、标准库全景；
            - **系统与工程（15–17）**：系统编程与嵌入式、工程化、调试测试；
            - **实战（18–20）**：未定义行为与陷阱、C23 新特性、避坑与面试。
            
            建议顺序：先读 3–6 章，这是 C 的地基；再读 8–10 章，这是日常写代码最常踩的地方；然后按需看 11–17 章。
            
            ::: tip 需要的前置知识
            会任意一门编程语言、知道「变量在内存里」这件事就够了。汇编与操作系统可以边读边补，第 6 章的内存模型、第 15 章的系统编程会顺带讲到。
            :::
            
            ## 小结
            
            - C 的编译分预处理、编译、汇编、链接四步，解释了大量日常现象；
            - 语言核心小、控制力强、几乎不做安全检查；
            - C23 是当前标准，GCC 15 / Clang 20 支持良好，新代码优先用；
            - 适合系统、嵌入式、底层库，不适合复杂业务应用；
            - 学 C 的关键是理解未定义行为与内存，而不是背语法；
            - 永远打开 `-Wall -Wextra`。
            
            下一章把工具链装好，并配出一套能报警告、能调试、能跑 sanitizer 的开发环境。
            
            ## 本关速查
            - C 把「控制权」和「安全责任」一起交给你。
            
            > 本关改编自《C 语言学习手册》第 01 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            
            int main(void)
            {
                printf("Hello, C23!\n");
                return 0;
            }
            """,
            DemoExpected: "Hello, C23!",
            DemoSource: "auto:block3",
            Diagram: null,
            Sources:
            [
                new("https://en.cppreference.com/w/c/language", "cppreference：C 语言参考", "讲法参考"),
                new("https://en.cppreference.com/w/c/23", "cppreference：C23", "事实核对"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 2,
            Key: "c/02-toolchain",
            Title: "开发环境与工具链",
            Summary: "gcc / clang / MSVC 的安装与编译选项、预处理到链接的每一步、Makefile 与 CMake、调试器与 sanitizer。",
            BodyMd: """
            > 导读：gcc / clang / MSVC 的安装与编译选项、预处理到链接的每一步、Makefile 与 CMake、调试器与 sanitizer。
            
            ![客栈小剧场 · 开发环境与工具链](course/c/02-toolchain.png)
            
            ![概念图解](course/diagrams/c-compile-pipeline.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            C 的开发环境看起来简单：装个编译器、写个 `.c`、`gcc` 一下。但要做到「警告全开、单步调试、内存检查、构建可复现」，配置一次能省下之后无数小时。
            
            ## 选编译器
            
            | 编译器 | 平台 | 特点 |
            | --- | --- | --- |
            | **GCC** | Linux / 嵌入式交叉编译 | 事实标准，GCC 15 默认 `gnu23` |
            | **Clang** | macOS / Linux | 报错信息友好、工具链完整 |
            | **MSVC** | Windows | Visual Studio 自带，C 支持偏旧 |
            | TCC | 全平台 | 极小、极快，适合脚本式编译 |
            
            ```bash
            sudo apt update
            sudo apt install build-essential gdb make cmake valgrind
            # build-essential 会装上 gcc、g++、make、libc 头文件
            ```
            
            ```bash
            xcode-select --install
            clang --version
            ```
            
            ::: warn macOS 默认的 clang 与 Linux 的 libc
            macOS 用的是 `clang` + 自带 SDK，部分 Linux 专有头文件（如 `<malloc.h>`）并不存在。写跨平台代码时尽量只用标准库，POSIX 特性通过 `#ifdef __linux__` 或 `_POSIX_C_SOURCE` 区分。
            :::
            
            ## 必备编译选项
            
            ```bash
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
            
            ```bash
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
            
            ```makefile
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
            
            ```cmake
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
            
            ```bash
            cmake -S . -B build -DCMAKE_BUILD_TYPE=Debug
            cmake --build build -j
            ctest --test-dir build --output-on-failure
            ```
            
            CMake 的价值在于跨平台与依赖管理；只有三五个文件的小项目，Makefile 会更快。
            
            ## 调试器与内存检查
            
            ```bash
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
            
            ```bash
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
            
            ```bash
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
            
            ## 本关速查
            - 选编译器
            - 必备编译选项
            - 一个最小可用的 Makefile
            - CMake：稍大的项目用
            
            > 本关改编自《C 语言学习手册》第 02 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            
            int main(void)
            {
                printf("compile pipeline: .c -> .o -> .exe\n");
                printf("hello from C\n");
                return 0;
            }
            """,
            DemoExpected: """
            compile pipeline: .c -> .o -> .exe
            hello from C
            """,
            DemoSource: "fallback",
            Diagram: "c-compile-pipeline",
            Sources:
            [
                new("https://gcc.gnu.org/onlinedocs/gcc/", "GCC 官方手册", "讲法参考"),
                new("https://cmake.org/cmake/help/latest/", "CMake 官方文档", "事实核对"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 3,
            Key: "c/03-basics",
            Title: "基础语法与类型",
            Summary: "基本类型与 sizeof、整数溢出与隐式转换、常量与字面量、运算符优先级与常见陷阱，把「能跑」变成「确定对」。",
            BodyMd: """
            > 导读：基本类型与 sizeof、整数溢出与隐式转换、常量与字面量、运算符优先级与常见陷阱，把「能跑」变成「确定对」。
            
            ![客栈小剧场 · 基础语法与类型](course/c/03-basics.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            ## 类型不是标签，是契约
            
            同一个 `int`，在 8 位单片机上 16 位，在 64 位 Linux 上 32 位；同一个 `long`，Windows 上 32 位，Linux 上 64 位。标准只规定了**最小宽度**和**相对大小**（`sizeof(char) == 1 <= sizeof(short) <= sizeof(int) <= sizeof(long) <= sizeof(long long)`），没规定每一档到底几位。所以「int 是 4 字节」是平台事实，不是语言事实。
            
            坑在这里：编译器只保证「你写的类型在目标平台上至少这么宽」。想把 `int` 当固定 32 位用，一换到嵌入式工具链就会错位——指针被截断、协议字段对不上、文件格式读错，而且错得毫无提示。
            
            ::: key 三条铁律
            数值宽度可移植，用 `<stdint.h>` 的 `int32_t`/`uint64_t`；长度与下标用 `size_t`；指针差用 `ptrdiff_t`。别在跨平台的公共头里裸写 `int` 表示「4 字节」。
            :::
            
            ### 基本类型一览
            
            | 类型 | 最小值 | 64 位 Linux 常见位宽 | 典型用途 |
            | --- | --- | --- | --- |
            | `char` | 8 位 | 8 | 字节与字符（是否为有符号由实现决定） |
            | `short` | 16 位 | 16 | 省内存的小整数 |
            | `int` | 16 位 | 32 | 默认的整数运算类型 |
            | `long` | 32 位 | 64 | 与指针等宽（LP64 平台） |
            | `long long` | 64 位 | 64 | 可移植的大整数 |
            | `float` | 6 位有效数字 | 32 | 精度要求低的浮点 |
            | `double` | 10 位有效数字 | 64 | 默认浮点运算类型 |
            | `long double` | 不低于 double | 80 或 128 | 高精度计算（平台差异极大） |
            | `_Bool` / `bool` | 0 或 1 | 8 | 布尔值 |
            
            `long double` 在 x86 上是 80 位扩展精度（占 16 字节），在 ARM 上通常就是 `double`，在部分平台是 `__float128`。它的大小、精度、调用约定都不统一，写进跨平台代码前先有测试。
            
            `char` 是否有符号由实现决定（ARM 上多为无符号，x86 上多为有符号）。读单个字节用 `unsigned char` 或 `char` 加显式转换；要区分有符号、无符号的字符类型时，C 提供了 `signed char` 和 `unsigned char` 两个独立的类型。
            
            ```c
            #include <stddef.h>
            #include <stdint.h>
            #include <stdio.h>
            
            int main(void)
            {
                printf("int        %zu\n", sizeof(int));
                printf("long       %zu\n", sizeof(long));
                printf("pointer    %zu\n", sizeof(void *));
                printf("size_t     %zu\n", sizeof(size_t));
                printf("int32_t    %zu\n", sizeof(int32_t));
                printf("bool       %zu\n", sizeof(_Bool));
                printf("long double %zu\n", sizeof(long double));
                return 0;
            }
            ```
            
            同一段程序在两种 64 位 ABI 下的结果：
            
            | 类型 | LP64（Linux、macOS） | LLP64（Windows） |
            | --- | --- | --- |
            | `int` | 32 位 | 32 位 |
            | `long` | 64 位 | 32 位 |
            | `long long` | 64 位 | 64 位 |
            | `void *` | 64 位 | 64 位 |
            | `long double` | 80 位（占 16 字节） | 64 位 |
            
            `size_t` 是无符号类型，`ptrdiff_t` 是有符号类型，二者都宽到足以装下任意对象的大小或两个指针之差，注意都带 `_t` 后缀。用 `%zu` 打印 `size_t`，用 `%td` 打印 `ptrdiff_t`——用 `%d` 打印它们属于格式与参数不匹配的未定义行为（undefined behavior）。
            
            ### 有符号、无符号与隐式转换
            
            C 的算术运算有一套「够用就好」的规则：任何小于 `int` 的整数先做**整数提升**（integer promotion），`int` 与 `unsigned int` 混合时 `int` 转成 `unsigned int`，再逐级往更宽的类型「整型转换等级」靠近。转换发生在比较、算术、赋值和函数调用的瞬间，多数时候你察觉不到，偶尔它会静默地把负数变成天文数字。
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
                if (-1 < 0u)
                    puts("-1 小于 0u");
                else
                    puts("-1 不小于 0u");   /* 实际走这条分支 */
            
                unsigned int n = 5;
                if (n - 10 > 0)             /* 5u - 10 回绕成 4294967291 */
                    printf("n - 10 大于 0：%u\n", n - 10);
                return 0;
            }
            ```
            
            `-1 < 0u` 为假，是 C 最常见、也最难靠肉眼发现的坑：`-1` 被转成 `UINT_MAX`。反过来 `n - 10` 也不是 `-5`，而是回绕后的巨大正数。
            
            循环里最常见的写法错误是「倒序遍历却用 `unsigned`」：
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
                int a[5] = {1, 2, 3, 4, 5};
            
                for (size_t i = 4; i >= 0; i--)   /* 错：i 减到 0 再减就回绕 */
                    printf("%d\n", a[i]);
            
                for (size_t i = 5; i-- > 0;)      /* 对：先用后减，减到 0 时结束 */
                    printf("%d\n", a[i]);
                return 0;
            }
            ```
            
            第一行在 `i == 0` 时看起来还在工作，下一次 `i--` 变成 `SIZE_MAX`，`a[i]` 直接越界读。正确写法是 `for (size_t i = 5; i-- > 0;)` 或干脆用有符号的 `ptrdiff_t`。
            
            ::: warn 编译器帮不了你
            `-Wall -Wextra` 能抓到一部分常量情形，例如直接写 `-1 < 0u`，但抓不到变量经运算才变成无符号的情形。开 `-Wsign-compare` 并把它当错误处理，比事后 debug 便宜得多。
            :::
            
            ### 整数溢出：有符号是 UB，无符号是回绕
            
            有符号整数溢出是未定义行为（UB）。编译器可以假定它永不发生，于是删掉你写的检查、把循环变量优化成无限循环——这不是 bug，是标准允许的推理。
            
            ```c
            #include <stdckdint.h>
            #include <stdio.h>
            
            int main(void)
            {
                int a = 2147483647;
                int r;
            
                if (ckd_add(&r, a, 1))
                    puts("加法溢出，r 的值不可用");
                else
                    printf("结果 %d\n", r);
            
                /* C23 的 __builtin_add_overflow 系由编译器提供，
                   标准接口是 <stdckdint.h> 的 ckd_add / ckd_sub / ckd_mul */
                long long big = 0;
                if (__builtin_mul_overflow((long long)a, 1000LL, &big))
                    puts("乘法溢出");
                return 0;
            }
            ```
            
            `<stdckdint.h>` 是 C23 新增的，提供 `ckd_add`、`ckd_sub`、`ckd_mul` 三个「带溢出检测的算术」宏，全部通过 `bool` 返回值报告是否溢出。GCC 15 与 Clang 20 在 `-std=c23` 下都已实现。
            
            没有 C23 时手写检测也不难，关键是**在运算之前用减法或除法判断**，而不是算完再看：
            
            ```c
            #include <limits.h>
            #include <stdio.h>
            
            /* 把 a + b 写进 *out，溢出返回 1 */
            int safe_add(int a, int b, int *out)
            {
                if ((b > 0 && a > INT_MAX - b) || (b < 0 && a < INT_MIN - b))
                    return 1;
                *out = a + b;
                return 0;
            }
            
            int main(void)
            {
                int r;
                if (!safe_add(INT_MAX, 1, &r))
                    printf("%d\n", r);
                else
                    puts("溢出");
                return 0;
            }
            ```
            
            无符号类型不产生 UB，而是按 `2^N` 取模回绕，标准明确规定了这一行为。哈希、校验和、伪随机数都依赖这一点；但把回绕当成「近似有符号运算」用就会出错。
            
            ### 字面量与常量
            
            字面量的「坑」大多出在进制前缀和后缀上。`010` 是八进制，等于十进制 8；`08` 甚至无法编译，因为八进制没有数字 8。新手复制粘贴 IP 地址、端口号、权限位时最容易踩到。
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
                int oct = 010;          /* 8，不是 10 */
                int hex = 0x1F;         /* 31 */
                int bin = 0b1010;       /* 10，C23 起为标准写法 */
                long big = 1000000L;    /* 至少 long 宽 */
                unsigned u = 42u;
                double d = 3.5e3;       /* 3500.0 */
                float f = 1.5f;         /* 别漏 f：1.5 默认是 double */
                int sep = 1'000'000;    /* 数字分隔符，C23 起 */
            
                char nl = '\n';         /* 一个字节，值 10 */
                const char *s = "\n";   /* 两个字节，内容 10 和 0 */
            
                printf("%d %d %d %d %d\n", oct, hex, bin, sep, (int)d);
                printf("%zu %zu\n", sizeof(nl), sizeof(s));
                printf("%ld %d\n", big + (long)u, (int)f);
                return 0;
            }
            ```
            
            `'\n'` 是 1 个 `char`，`"\n"` 是 2 个 `char`：后者是字符串字面量，隐含结尾的 `'\0'`。把两者混用是 `strlen` 结果差一、`switch` 匹配不到的常见原因。
            
            相邻字符串字面量会被编译器拼接，这是写长文本、跨行 `printf` 的标准手法，而且拼接发生在**预处理之后、解析之前**，与宏无关：
            
            ```c
            #include <stdio.h>
            
            #define NAME "handbook"
            
            int main(void)
            {
                const char *msg = "C 语言"
                                  "学习手册 "
                                  NAME;
                puts(msg);
                return 0;
            }
            ```
            
            `const` 量是真正的对象：有类型、可被 `sizeof`、可被调试器看到，只是不能通过这个名字修改。`#define` 只是文本替换，没有类型、没有作用域、没有调试信息，还可能重复求值。写常量时优先 `const` 或 `enum`；`#define` 留给需要预处理期判断的场合。
            
            ```c
            #include <stddef.h>
            #include <stdio.h>
            
            #define MAX_LEN 128              /* 文本替换，无类型 */
            const size_t max_name = 32;      /* 有类型的常量对象 */
            
            int main(void)
            {
                char buf[MAX_LEN];           /* 定长数组要求常量表达式 */
                int arr[max_name];           /* 错：约束违例 */
                int n = sizeof(buf) / sizeof(buf[0]);
                printf("%d %zu\n", n, max_name);
                return 0;
            }
            ```
            
            常数表达式用于静态初始化、数组大小、`case` 标签、位域宽度等场合。`#define` 可以无条件用于这些位置；`const` 在 C 中不一定能（部分实现允许，但那不是可移植保证）。C23 的 `constexpr` 提供了类型安全的编译期常量，详见第 19 章。
            
            ### 运算符：只记住容易错的几组
            
            C 有 15 级优先级，全背下来没有意义；真正会咬人的是下面几组，混合出现时**直接加括号**。
            
            | 写法 | 实际解析 | 意图 |
            | --- | --- | --- |
            | `1 << 2 + 3` | `1 << (2 + 3)` = 32 | 加法高于移位 |
            | `& 0xF0 == 0x10` | `& (0xF0 == 0x10)` = `& 0` | 比较高于按位与 |
            | `*p++` | `*(p++)` | 先取指针值再自增 |
            | `*p & 0xF` | `(*p) & 0xF`（对） | 一元高于二元 |
            | `a = b = 0` | `a = (b = 0)` | 赋值右结合 |
            | `x & y == 0` | `x & (y == 0)` | 比较高于按位与 |
            
            优先级表里最容易记错的一行：**移位 `<<` `>>` 的优先级低于加减、高于关系比较；`&` 低于 `==`**。凡是一行里同时出现位运算和比较，一律加括号。
            
            `&&` 和 `||` 是短路求值：`p != NULL && p->x > 0` 之所以安全，是因为左边为假时右边根本不会被求值。`&` 和 `|` **没有**短路语义，用 `&` 代替 `&&` 会把两个分支都算一遍。
            
            ```c
            #include <stddef.h>
            #include <stdio.h>
            
            struct node { int value; };
            
            static int visit(const struct node *p)
            {
                if (p != NULL && p->value > 0)   /* 顺序不能反 */
                    return p->value;
                return 0;
            }
            
            int main(void)
            {
                int a = 0, b = 0;
                (void)(a && b++);               /* b 不会自增 */
                (void)(a & b++);                /* b 会自增 */
                printf("%d\n", b);
                printf("%d\n", visit(NULL));
                return 0;
            }
            ```
            
            逗号运算符 `,` 从左到右求值，结果是最后一个表达式的值，常用于 `for` 的更新部分。它和函数参数分隔符是两个不同的东西：`f((a, b))` 传给 `f` 的是一个参数，值为 `b`。
            
            `sizeof` 作用于类型名时求值会执行，作用于对象或表达式时不求值。下面这段 `i++` 不会发生，但 `sizeof(i)` 编译期为 `sizeof(int)`，所以结果是 4（或平台上的其他值）。
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
                int i = 0;
                size_t s = sizeof(i++);
                printf("i = %d, s = %zu\n", i, s);   /* i 仍是 0 */
                return 0;
            }
            ```
            
            `sizeof` 对变长数组（VLA）例外：其操作数会求值。这一点在 `int n = f(); int a[n]; sizeof(a);` 中才会出现，普通定长数组无此问题。
            
            三元运算符 `?:` 的坑在于类型转换：`(a > b) ? a : b` 两个分支类型不同时会做**通常算术转换**，结果类型由两边共同决定。
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
                int a = -1;
                unsigned b = 1u;
                printf("%u\n", a < b ? a : b);   /* 两个分支都变成 unsigned */
                return 0;
            }
            ```
            
            `a` 是 `-1`，可它先被转成 `unsigned int` 再与 `b` 比较，`4294967295 < 1` 为假，输出的是 `b` 还是 `a` 取决于你打算比较什么——反正不是你想的那个。
            
            ### 隐式转换与强制转换
            
            赋值、传参、返回值都会做**隐式转换**：窄类型向宽类型安全，宽向窄是截断，浮点与整数之间的转换会丢精度。截断本身在 C 里是良定义的：无符号取模，有符号要么实现定义、要么 UB，具体看目标类型。
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
                double d = 3.99;
                int i = d;                  /* 截断为 3，向零取整 */
                unsigned char c = 300;      /* 300 % 256 = 44 */
                int neg = -1;
                unsigned u = (unsigned)neg; /* 4294967295，在位模式上定义良好 */
            
                printf("%d %u %u\n", i, c, u);
                printf("%d\n", 7 / 2);      /* 3：整数除法向零截断 */
                printf("%d\n", -7 / 2);     /* -3 */
                printf("%d\n", -7 % 2);     /* -1：余数符号跟随被除数 */
                printf("%d\n", 7 % -2);     /* 1 */
                return 0;
            }
            ```
            
            整数除法向零截断，取模结果的符号跟随被除数，与数学上的「取模」不同——`-7 % 2` 是 `-1`，不是 `1`。做循环下标、哈希桶、环形缓冲区索引时，务必先把被除数归一化到非负。
            
            浮点数不该用 `==` 比较。`0.1 + 0.2 != 0.3` 是二进制表示无法精确表达十进制小数导致的，正确做法是与容差比较或改用整数缩放：
            
            ```c
            #include <math.h>
            #include <stdio.h>
            
            static int nearly_equal(double a, double b, double eps)
            {
                return fabs(a - b) <= eps;
            }
            
            int main(void)
            {
                double x = 0.1 + 0.2;
                if (x == 0.3)
                    puts("相等");
                else
                    puts("不相等");
                printf("%d\n", nearly_equal(x, 0.3, 1e-9));
                return 0;
            }
            ```
            
            ::: warn 强制转换不是万能药
            `(int)d` 不会检查值域，`(char*)p` 也不会检查布局。强制转换只是让编译器闭嘴，语义是否成立由你负责。能用转换函数、`static_cast` 式封装（C 里靠宏或内联函数）表达的，就别用裸 cast。
            :::
            
            ### 位运算
            
            位运算的语法简单，语义却处处有平台依赖。先看一组常用操作：
            
            ```c
            #include <stdio.h>
            
            #define BIT(n) (1u << (n))
            
            int main(void)
            {
                unsigned flags = 0;
            
                flags |= BIT(2);            /* 置位： 0b100 */
                flags &= ~BIT(2);           /* 清零： 0b000 */
                flags ^= BIT(0);            /* 取反某位 */
                int isset = (flags & BIT(0)) != 0;
            
                printf("%u %d\n", flags, isset);
                printf("%u\n", 0xFFFFFFFFu << 4);   /* 回绕后的值 */
                return 0;
            }
            ```
            
            `~` 的结果取决于操作数的类型：`~0` 是 `-1`，`~0u` 是 `UINT_MAX`。写掩码时统一用无符号类型和 `u` 后缀，能省掉一半的符号问题。
            
            两个真正的 UB 陷阱：
            
            - **移位数超宽或为负**：`x << 32`（`int` 只有 32 位）是 UB，`x << -1` 也是 UB。C23 之前左移负数或溢出也是 UB，C23 把「左移结果落到有符号类型不可表示范围」仍然算 UB，只有放进无符号类型才定义良好。
            - **`>>` 对负数**：有符号右移是**实现定义**（implementation-defined），可能是算术右移（补符号位），也可能是逻辑右移（补 0）。想拿到确定行为，先转 `unsigned` 再移，或用手写的算术右移。
            
            ```c
            #include <stdio.h>
            #include <limits.h>
            
            static int asr_shift(int value, unsigned n)
            {
                /* 不依赖 >> 对负数的行为：拆成正负数分别处理 */
                if (value >= 0)
                    return value >> n;
                return ~((~value) >> n);
            }
            
            int main(void)
            {
                unsigned u = 0x80000000u;
                printf("%u\n", u >> 1);          /* 逻辑右移：0x40000000 */
                printf("%d\n", asr_shift(-8, 2)); /* -2 */
                printf("%d %d\n", INT_MAX, INT_MIN);
                return 0;
            }
            ```
            
            填充结构体、序列化协议、加密算法时，右移是最容易写出「本机对、换机器错」的地方之一。判断符号位用 `x < 0` 或 `(unsigned)x >> 31`，别对负数直接 `>>`。
            
            C23 还引入了 `_BitInt(N)`：宽度由你指定的整数类型，`unsigned _BitInt(7)` 就是 7 位。它在固定宽度的协议字段、位域替代、加密大整数等场景有用，GCC 15 与 Clang 20 均已支持。正常业务代码里用 `int32_t` 一类的固定宽度类型就够了，第 19 章会展开。
            
            ### 存储期与作用域预告
            
            类型决定「有多宽」，存储类决定「活多久、在哪儿可见」。C 有四种存储期（storage duration）：自动（auto）、静态（static）、动态（allocated）、线程（thread）。`static` 一个关键字在三个位置有三种含义：文件作用域的 `static` 是内部链接，函数内的 `static` 是持久化局部变量，参数位置的 `static`（数组参数）只是告诉编译器「至少有这么多元素」。
            
            这些细节与流程控制、函数结合得更紧，放在下一章展开。这里只需记住：写在函数里的变量默认「活到函数返回」，写在文件作用域的变量默认「活到程序结束」，而 `malloc` 出来的对象活到你 `free` 为止——三者的生命周期完全由存储期决定，与类型无关。
            
            ## 小结
            
            - 标准只规定最小宽度，`sizeof(int)`、`sizeof(long)`、`long double` 的格式都因平台而异；固定宽度整数用 `<stdint.h>`，长度用 `size_t`（`%zu`），指针差用 `ptrdiff_t`（`%td`）。
            - 有符号与无符号混合时 `int` 会被转成 `unsigned int`，`-1 < 0u` 为假；倒序遍历不要用无符号下标。
            - 有符号溢出是未定义行为，编译器可以据此优化；无符号溢出是定义良好的模运算。C23 用 `<stdckdint.h>` 的 `ckd_add` 等做带检查的算术。
            - 字面量注意前缀与后缀：`010` 是八进制，`1.5f` 才是 `float`，`'\n'` 与 `"\n"` 长度差一；相邻字符串字面量会自动拼接。
            - 运算符里最危险的是「位运算混比较」：`x & 0xF0 == 0` 实际是 `x & (0xF0 == 0)`；`&&`/`||` 短路，`&`/`|` 不短路；`sizeof` 对表达式不求值。
            - 整数除法向零截断、余数符号跟随被除数；浮点不要用 `==` 比较。
            - 移位数越界是 UB，负数的 `>>` 是实现定义行为；掩码统一用无符号类型，判断符号位别靠右移负数。
            - 类型之外还要看存储类：自动、静态、动态、线程四种存储期决定变量的生命周期，下一章详细展开。
            
            ## 本关速查
            - 数值宽度可移植，用 <stdint.h 的 int32t/uint64t；长度与下标用 sizet；指针差用 ptrdifft。
            
            > 本关改编自《C 语言学习手册》第 03 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stddef.h>
            #include <stdint.h>
            #include <stdio.h>
            
            int main(void)
            {
                printf("int        %zu\n", sizeof(int));
                printf("long       %zu\n", sizeof(long));
                printf("pointer    %zu\n", sizeof(void *));
                printf("size_t     %zu\n", sizeof(size_t));
                printf("int32_t    %zu\n", sizeof(int32_t));
                printf("bool       %zu\n", sizeof(_Bool));
                printf("long double %zu\n", sizeof(long double));
                return 0;
            }
            """,
            DemoExpected: """
            int        4
            long       4
            pointer    8
            size_t     8
            int32_t    4
            bool       1
            long double 16
            """,
            DemoSource: "auto:block1",
            Diagram: null,
            Sources:
            [
                new("https://en.cppreference.com/w/c/language/types", "cppreference：C 类型", "事实核对"),
                new("https://en.cppreference.com/w/c/language/arithmetic_types", "cppreference：算术类型", "讲法参考"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 4,
            Key: "c/04-control",
            Title: "流程控制与函数",
            Summary: "分支、循环、goto 的正确用法；变量的作用域与生命周期、存储类、递归、函数指针与可变参数。",
            BodyMd: """
            > 导读：分支、循环、goto 的正确用法；变量的作用域与生命周期、存储类、递归、函数指针与可变参数。
            
            ![客栈小剧场 · 流程控制与函数](course/c/04-control.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            ## 控制流的每一处分支都是一个契约
            
            `if` 和 `for` 没有难点，难点在于「分支写完之后，某个变量有没有被赋值」「循环体里 `break` 之后资源谁来释放」「函数返回的指针指向谁」。流程控制和函数的坑，几乎全在**生命周期与所有权**上，而不在语法上。
            
            ::: key 一句话概括
            作用域决定「名字在哪儿可见」，存储期决定「对象能活多久」。C 把这两件事分开管理，于是「可见但已失效」的引用——悬垂指针——成为常态。
            :::
            
            ### 分支
            
            `if`/`else if`/`else` 链本身没有歧义，但有个经典写法问题：`else` 与最近的未匹配 `if` 结合（悬垂 `else`），缩进只误导人类，不误导编译器。
            
            ```c
            #include <stdio.h>
            
            int check(int a, int b)
            {
                if (a > 0)
                    if (b > 0)
                        return 1;
                else
                    return -1;   /* 实际属于 if (b > 0)，不是 if (a > 0) */
                return 0;
            }
            
            int main(void)
            {
                printf("%d\n", check(-1, -1));   /* 0，不是 -1 */
                return 0;
            }
            ```
            
            内层 `if` 后面加花括号就能消除歧义。`-Wmisleading-indentation` 能发现缩进与逻辑不一致的写法，在 `-Wall` 里已经包含。
            
            `switch` 的坑有两个：不写 `break` 会**贯穿**（fallthrough）到下一个 `case`；`case` 标签只接受整数常量表达式，`case 1.0` 或 `case x`（非常量）都编译不过。
            
            ```c
            #include <stdio.h>
            
            static const char *kind(int op)
            {
                switch (op) {
                case 1:
                case 2:
                    return "加";
                case 3:
                    return "减";
                default:
                    return "未知";
                }
            }
            
            int main(void)
            {
                int n = 0;
                switch (2) {
                case 1: n += 1;          /* 故意贯穿：无 break */
                case 2: n += 2;
                case 3: n += 3; break;
                default: n = -1;
                }
                printf("%d %s\n", n, kind(3));
                return 0;
            }
            ```
            
            C23 往 `switch` 里补了两件事：**`case` 标签后面可以直接跟声明语句**（C17 及以前要求先加一层花括号），以及标准的 `[[fallthrough]]` 属性——用它明确标注「这里是故意贯穿」，让编译器不再对缺失的 `break` 报警。`break` 跳出 `switch` 本身的语义没有变化。
            
            ```c
            #include <stdio.h>
            
            static int score(char grade)
            {
                int base = 0;
                switch (grade) {
                case 'A':
                case 'B':
                    base = 2;
                    [[fallthrough]];
                case 'C':
                    base += 1;
                    [[fallthrough]];
                default:
                    base += 1;
                }
                return base;
            }
            
            int main(void)
            {
                printf("%d\n", score('A'));   /* 4 */
                printf("%d\n", score('C'));   /* 2 */
                return 0;
            }
            ```
            
            `[[fallthrough]]` 是 C23 标准属性，GCC 15 与 Clang 20 支持；GCC 也接受旧写法 `__attribute__((fallthrough))` 和 `/* fallthrough */` 注释。仍然建议：能不贯穿就别贯穿，贯穿时显式标注。
            
            ::: tip switch 与查表
            分支数量多、条件互斥且可枚举时，用「数组 + 下标」代替 `switch`：`const char *names[] = {"加", "减", "乘"};` 查表 O(1) 且自动随枚举扩充，下一章函数指针表是同一思路的延伸。
            :::
            
            ### 循环
            
            `for`、`while`、`do-while` 三者可以互相改写，选择依据是「条件检查在不在循环开头」。`do-while` 至少执行一次，处理「先读、再判断是否结束」的输入循环时最自然。
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
                for (int i = 0; i < 3; i++)          /* C99 起可在 for 里声明 */
                    printf("%d ", i);
                putchar('\n');
            
                int n = 10;
                while (n > 0)
                    n /= 2;
            
                do {
                    n++;
                } while (n < 3);                     /* 至少执行一次 */
            
                printf("%d\n", n);
                return 0;
            }
            ```
            
            `for (int i = 0; ...)` 的 `i` 作用域仅限循环体，循环结束后名字就不可见；这一点在 C89 里做不到，所以老代码会写 `int i;` 提到函数开头。新代码没有理由再这么写。
            
            `break` 只跳出最内层循环，`continue` 跳到循环的下一轮更新（`do-while` 的 `continue` 跳到条件判断）。嵌套循环里「找到就退出」通常有三种写法：加一个 `found` 标志、把内层循环封成函数、用 `goto`。
            
            ::: danger 不要用 goto 模拟结构化控制流
            `goto` 不能用于向前跳进一个带初始化器的块，也不能跨越变长数组声明。它真正有价值的场景只有一种：多层嵌套或大量分配步骤中，统一跳到函数末尾的清理代码。
            :::
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            
            static int load_and_process(const char *path)
            {
                int rc = -1;
                FILE *fp = NULL;
                char *buf = NULL;
            
                fp = fopen(path, "r");
                if (!fp)
                    goto out;
            
                buf = malloc(4096);
                if (!buf)
                    goto out;
            
                /* ... 真正的工作 ... */
                rc = 0;
            
            out:
                free(buf);
                if (fp)
                    fclose(fp);
                return rc;
            }
            
            int main(void)
            {
                printf("%d\n", load_and_process("/nonexistent"));
                return 0;
            }
            ```
            
            所有资源在函数入口置为其「空」值，每个失败点跳同一个标签，标签与分配顺序相反地释放。这个模式在 Linux 内核、大量 C 项目里是标准写法，胜过嵌套五层的 `if (a) { if (b) { if (c) ...`。
            
            ### 作用域、链接与存储期
            
            | 概念 | 取值 | 含义 |
            | --- | --- | --- |
            | 作用域 scope | 块、文件、函数原型、函数 | 名字从声明处开始的可见范围 |
            | 存储期 duration | 自动、静态、分配、线程 | 对象存在的时间段 |
            | 链接 linkage | 无、内部、外部 | 不同翻译单元是否共享同一个名字 |
            
            与函数相关的存储类：`static` 见下节；`extern` 声明「定义在别处」；`register` 只是历史提示，新代码不要用。函数返回后其自动变量全部失效，只有静态存储期、线程存储期与 malloc 得到的内存能跨越函数边界。
            
            块作用域的名字从声明处生效，前向引用非法；同名的内层变量会**遮蔽**（shadow）外层变量，`-Wshadow` 可以报警。文件作用域的名字在整个翻译单元可见，链接性决定它能否被其他 `.c` 文件使用。
            
            `static` 在三个位置是三种含义，这是 C 里最容易被混为一谈的关键字：
            
            ```c
            #include <stdio.h>
            
            static int counter(void)          /* 函数内 static：只初始化一次，跨调用保持 */
            {
                static int hits = 0;
                return ++hits;
            }
            
            static int file_local = 42;       /* 文件作用域 static：内部链接，外部不可见 */
            
            void print_array(int a[static 4]) /* 参数 static：承诺至少 4 个元素 */
            {
                for (int i = 0; i < 4; i++)
                    printf("%d ", a[i]);
                putchar('\n');
            }
            
            int main(void)
            {
                counter();
                counter();
                printf("%d %d\n", counter(), file_local);
                int a[4] = {1, 2, 3, 4};
                print_array(a);
                return 0;
            }
            ```
            
            - 函数内 `static` 变量放在静态存储区，生命周期是整个程序，初始化在程序启动前完成一次。
            - 文件作用域 `static` 函数或变量只在本翻译单元可见，是隐藏辅助函数的标准手段。
            - 数组参数中的 `static` 只是给编译器的优化提示，调用者可能传更短的数组，编译器不做运行时检查。
            
            `extern` 声明「这个名字定义在别处」，用于跨文件共享全局变量；`register` 只是历史遗留的提示，现代编译器会忽略，新代码不要用。
            
            ### 函数
            
            函数声明（原型）告诉编译器参数个数和类型，定义提供实现。调用前必须有可见的原型，否则 C23 直接是约束违例（C89 的隐式声明规则早已被 C99 废弃）。
            
            参数传递**全部按值**。指针参数能修改的也只是「指针指向的对象」，不是指针本身——想修改调用者的指针，需要传指针的指针或返回新指针。
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            static void try_reset_wrong(char *s)
            {
                s = "reset";              /* 只改了局部副本 */
            }
            
            static char *make_copy(const char *s)
            {
                size_t n = strlen(s) + 1;
                char *p = malloc(n);
                if (p)
                    memcpy(p, s, n);
                return p;
            }
            
            int main(void)
            {
                char buf[16] = "hello";
                try_reset_wrong(buf);
                puts(buf);                /* 仍是 hello */
            
                char *copy = make_copy(buf);
                if (copy) {
                    puts(copy);
                    free(copy);
                }
                return 0;
            }
            ```
            
            数组作为参数时会退化为指向首元素的指针，所以函数里 `sizeof(arr)` 得到的是指针大小而不是数组大小。在函数签名里类型写成 `int a[]` 或 `int *a` 没有区别；把长度另作参数传入是唯一可靠的方式。
            
            返回值的生命周期要特别小心：
            
            - 返回 `int`、`double`、结构体（不含指向局部的指针）都是安全的，值被复制或放到约定位置。
            - 返回**指向局部变量的指针**是悬垂指针，函数返回后栈帧已失效，标准明确规定这是一次未定义行为，写法本身也常常被警告。
            - 返回值在函数返回后不再可用，例如 `const char *get_msg(void) { char buf[32] = "..."; return buf; }` 必须改成 `static char buf[32]` 或让调用者提供缓冲区。
            
            ::: warn 返回值的有效期
            「函数返回了对象」和「对象还在」是两件事。返回指针时，指向的对象必须在函数返回之后依然存活：静态存储期、调用者提供的缓冲区、或 `malloc` 出来的堆内存。
            :::
            
            递归把问题缩小的代价是栈帧。每层递归占用一个栈帧，深度上万就可能栈溢出（stack overflow），在嵌入式系统上深度几百就可能炸。递归改为显式栈或循环，能在确定性内存预算下运行。
            
            尾递归（函数最后一个动作是调用自身）在某些语言里可被编译器优化成循环，C 不保证尾递归优化，GCC 只在 `-O2` 等优化档位下按 `-foptimize-sibling-calls` 的规则把部分尾调用改成跳转，且没有语言层面的保证，所以不要指望靠尾递归省栈。要控制深度就改写成循环。
            
            ```c
            #include <stdio.h>
            
            static long long fact(int n)
            {
                if (n <= 1)
                    return 1;
                return (long long)n * fact(n - 1);
            }
            
            int main(void)
            {
                printf("%lld\n", fact(10));
                return 0;
            }
            ```
            
            ### 可变参数
            
            `<stdarg.h>` 提供 `va_list` 与 `va_start`/`va_arg`/`va_end`，让一个函数接受不定个数、不定类型的参数。代价是：参数个数和类型**在函数里完全不可知**，只能靠调用方约定（格式串、哨兵值、前置计数）。
            
            ```c
            #include <stdarg.h>
            #include <stdio.h>
            
            static int sum_ints(int count, ...)
            {
                va_list ap;
                int total = 0;
            
                va_start(ap, count);          /* 最后一个具名参数 */
                for (int i = 0; i < count; i++)
                    total += va_arg(ap, int); /* 类型必须与传入的完全一致 */
                va_end(ap);
                return total;
            }
            
            static void log_pair(const char *fmt, ...)
            {
                va_list ap, ap2;
            
                va_start(ap, fmt);
                va_copy(ap2, ap);             /* 想读两遍，必须复制 */
                vprintf(fmt, ap);
                va_end(ap);
                vfprintf(stderr, fmt, ap2);
                va_end(ap2);
            }
            
            int main(void)
            {
                printf("%d\n", sum_ints(3, 1, 2, 3));
                log_pair("pair: %d %s\n", 7, "seven");
                return 0;
            }
            ```
            
            常见的错误：`va_arg(ap, int)` 去读一个实际上传了 `double` 的参数（未经默认实参提升的类型），或读一个未启用的 `va_list`。`char`/`short` 在可变参数中会被提升为 `int`，`float` 会被提升为 `double`，所以读取时要用提升后的类型。想读第二遍就 `va_copy` 一份再 `va_end`。
            
            ::: note 类型安全的可变参数
            C23 的 `__VA_OPT__` 与 `<stdarg.h>` 的改进让宏更安全，但 `va_arg` 的本质没变。需要类型检查时，用 `printf` 的格式串配合 `-Wformat` 让编译器检查，或者改用固定参数的接口。
            :::
            
            ### 函数指针
            
            函数名在表达式里退化为指向函数的指针，类型是「返回 T、参数为 (...)」。函数指针让 C 拥有回调（callback）和跳转表。
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            
            typedef int (*binop_t)(int, int);
            
            static int add(int a, int b) { return a + b; }
            static int sub(int a, int b) { return a - b; }
            
            static int apply(binop_t op, int a, int b)
            {
                return op(a, b);
            }
            
            static int cmp_int(const void *lhs, const void *rhs)
            {
                int a = *(const int *)lhs;
                int b = *(const int *)rhs;
                return (a > b) - (a < b);
            }
            
            int main(void)
            {
                binop_t ops[] = {add, sub};
                int v[] = {5, 1, 4, 2, 3};
            
                printf("%d\n", apply(ops[1], 10, 3));
                qsort(v, sizeof v / sizeof v[0], sizeof v[0], cmp_int);
                for (size_t i = 0; i < sizeof v / sizeof v[0]; i++)
                    printf("%d ", v[i]);
                putchar('\n');
                return 0;
            }
            ```
            
            `qsort` 的比较函数约定：小于返回负数、等于返回 0、大于返回正数。直接写 `return a - b;` 在两数相减溢出时会返回错误符号，所以用 `(a > b) - (a < b)` 这种「三值化」写法。
            
            声明函数指针时最容易记错优先级：`int *f(int)` 是返回 `int*` 的函数，`int (*f)(int)` 才是函数指针。typedef 能大幅降低可读性负担：`typedef void (*handler_t)(void *ctx);` 之后 `handler_t h;` 就是完整声明。
            
            ### inline 与 noreturn
            
            `inline` 只是「建议内联」，是否真的展开由编译器决定。在 C 里它有链接相关的复杂含义：`static inline` 放在头文件里最安全（每个翻译单元各一份），`inline` 加外部定义则要配合 `extern inline` 的规则，写错了会重复定义。写库头文件时统一用 `static inline` 或把定义放进 `.c` 文件。
            
            `_Noreturn`（C11）告诉编译器这个函数不返回，优化器可以省掉返回路径的检查，`switch` 中调用的情况也更清晰。C23 起推荐写 C++ 风格的属性 `[[noreturn]]`，两者等价，GCC 15 与 Clang 20 都支持。`abort`、`exit`、`longjmp` 都是这样的函数。
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            
            [[noreturn]] static void die(const char *msg)
            {
                fprintf(stderr, "fatal: %s\n", msg);
                exit(EXIT_FAILURE);
            }
            
            int main(void)
            {
                if (1 > 2)
                    die("impossible");      /* 不会执行 */
                puts("done");
                return 0;                   /* 收敛控制流，去掉 -Wreturn-type */
            }
            ```
            
            声明成 `[[noreturn]]` 的函数如果真的返回了，是未定义行为。编译器会据此认定后续代码不可达。
            
            ## 小结
            
            - 悬垂 `else` 属于最近的内层 `if`，加花括号消除歧义；`switch` 的贯穿用 `[[fallthrough]]` 显式标注，别再依赖注释。
            - `for` 里声明循环变量（C99），作用域控制在循环内；`break` 只跳出最内层，`continue` 跳到下一轮更新。
            - `goto` 唯一值得使用的场景是函数末尾的统一清理，所有资源先置空、按相反顺序释放。
            - 作用域、存储期、链接是三个独立概念；`static` 在函数内、文件作用域、数组参数三处含义完全不同。
            - 参数全部按值传递，数组名退化为指针；返回指向局部变量的指针是悬垂指针。
            - 递归深度受栈大小限制，C 不保证尾递归优化，需要深度控制就改成循环。
            - `va_arg` 的类型必须与默认实参提升后的类型一致，重复读取 `va_list` 前要 `va_copy`。
            - 函数指针用 typedef 简化，`qsort` 的比较函数用三值化返回避免溢出。
            
            ## 本关速查
            - 作用域决定「名字在哪儿可见」，存储期决定「对象能活多久」。
            
            > 本关改编自《C 语言学习手册》第 04 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            
            int check(int a, int b)
            {
                if (a > 0)
                    if (b > 0)
                        return 1;
                else
                    return -1;   /* 实际属于 if (b > 0)，不是 if (a > 0) */
                return 0;
            }
            
            int main(void)
            {
                printf("%d\n", check(-1, -1));   /* 0，不是 -1 */
                return 0;
            }
            """,
            DemoExpected: "0",
            DemoSource: "auto:block1",
            Diagram: null,
            Sources:
            [
                new("https://en.cppreference.com/w/c/language/statements", "cppreference：语句", "讲法参考"),
                new("https://en.cppreference.com/w/c/language/function_declaration", "cppreference：函数声明", "事实核对"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 5,
            Key: "c/05-pointer",
            Title: "指针深入",
            Summary: "指针与地址的本质、指针与数组的关系、函数参数传值、多级指针、const 修饰、回调与函数指针，以及最经典的指针题。",
            BodyMd: """
            > 导读：指针与地址的本质、指针与数组的关系、函数参数传值、多级指针、const 修饰、回调与函数指针，以及最经典的指针题。
            
            ![客栈小剧场 · 指针深入](course/c/05-pointer.png)
            
            ![概念图解](course/diagrams/c-pointer.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            ## 指针就是一个地址，加一个类型
            
            指针变量里存的只是内存地址——一个整数。真正决定行为的是**类型**：它告诉编译器解引用时读几个字节、如何解释这串位、`+1` 走多远。`int *p` 与 `char *p` 里存的地址可能相同，但 `*p` 的语义、`p + 1` 的步长完全不同。
            
            这个「地址 + 类型」的组合，是 C 全部威力和全部灾难的来源。理解指针的唯一方法，是想清楚每一处：地址指向哪个对象、这个对象活到什么时候、读写越界了没有。
            
            ::: key 三条判据
            每次写解引用之前问三件事：指针是否非空？它指向的对象仍存活吗？访问范围是否落在对象内？三条都满足，才是合法访问。
            :::
            
            ### 指针的类型决定什么
            
            解引用 `*p` 按 `p` 的类型读出「`sizeof(*p)` 个字节」，并按该类型解释。指针算术 `p + n` 的位移量是 `n * sizeof(*p)` 字节。所以 `int *` 的 `+1` 是 4 字节，`char *` 的 `+1` 是 1 字节，`struct foo *` 的 `+1` 是 `sizeof(struct foo)` 字节。
            
            ```c
            #include <stdio.h>
            #include <stdint.h>
            
            int main(void)
            {
                uint32_t value = 0x11223344u;
                unsigned char *bytes = (unsigned char *)&value;
            
                for (size_t i = 0; i < sizeof value; i++)
                    printf("%02x ", bytes[i]);
                putchar('\n');                    /* 小端：44 33 22 11 */
            
                int arr[4] = {10, 20, 30, 40};
                int *pi = arr;
                printf("%d\n", *(pi + 1));
                return 0;
            }
            ```
            
            通过 `unsigned char *` 查看对象的字节表示（type punning 的字节视角）是标准明确允许的：C 规定字符类型可以访问任意对象的字节表示。但由此也暴露了字节序问题——小端机器上最小值在低地址，大端相反。
            
            ### 数组与指针：退化的规则
            
            数组名在**大多数**表达式里会退化成指向首元素的指针，`a` 等价于 `&a[0]`，类型从 `int[4]` 变成 `int *`。只有少数例外它保持数组类型：
            
            - `sizeof a` 得到整个数组的字节数，不是指针大小。
            - `&a` 的类型是「指向整个数组的指针」`int (*)[4]`，不是 `int **`。
            - `a` 作为字符串字面量参与初始化时，长度按整个字面量计。
            
            正是这组例外，造成了下面这句经典统计：`sizeof(a) / sizeof(a[0])` 在同一个文件里能算对元素个数，一旦 `a` 作为参数传进函数，就变成了 `sizeof(int *) / sizeof(int)`，结果永远小于等于 2。
            
            ```c
            #include <stdio.h>
            
            static void f(int a[4])
            {
                /* a 是指针，sizeof 得到指针大小 */
                printf("in f:    sizeof(a) = %zu\n", sizeof a);
            }
            
            int main(void)
            {
                int a[4] = {1, 2, 3, 4};
                printf("in main: sizeof(a) = %zu\n", sizeof a);
                f(a);
                return 0;
            }
            ```
            
            函数里要拿到数组长度，只能另传一个 `size_t n` 参数，或者用宏 `#define LEN(a) (sizeof(a) / sizeof((a)[0]))`——但宏只能在数组**还没有退化**的地方使用。
            
            `a[i]` 与 `*(a + i)` 完全等价，这一点来自标准的定义。既然加法满足交换律，`*(a + i)` 等于 `*(i + a)`，于是 `i[a]` 与 `a[i]` 也是同一件事。写 `2[a]` 能编译、能运行，但它只是考试题，不要出现在真实代码里。
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
                int a[3] = {7, 8, 9};
                printf("%d %d %d\n", a[1], *(a + 1), 1[a]);
                return 0;
            }
            ```
            
            二维数组的退化规则更高一层。`int a[3][4]` 的元素类型是 `int[4]`，数组名退化为 `int (*)[4]`——**指向含 4 个 int 的数组的指针**，不是 `int **`。`int **` 是「指向一个存着 `int *` 的位置」，与二维数组的内存布局完全不同。
            
            ```c
            #include <stdio.h>
            
            static void print_row(const int (*row)[4])
            {
                for (int j = 0; j < 4; j++)
                    printf("%d ", (*row)[j]);
                putchar('\n');
            }
            
            int main(void)
            {
                int a[3][4] = {
                    {1, 2, 3, 4},
                    {5, 6, 7, 8},
                    {9, 10, 11, 12},
                };
                print_row(&a[1]);       /* 类型是 int (*)[4] */
                printf("%zu %zu\n", sizeof a, sizeof *a);
                return 0;
            }
            ```
            
            `sizeof a` 是 48，`sizeof *a` 是 16——`*a` 的类型是 `int[4]`。矩阵按行优先连续存放，这是传二维数组给函数时必须保留第二维长度、并且写法是 `int (*)[4]` 的原因。
            
            ### 数组指针与指针数组
            
            `int (*p)[4]` 是**数组指针**：指向一个含 4 个 int 的数组，`p++` 前进 16 字节。`int *p[4]` 是**指针数组**：一个包含 4 个 `int *` 的数组。两者只差一对括号，含义天差地别。
            
            | 声明 | 读法 | `p + 1` 前进 |
            | --- | --- | --- |
            | `int (*p)[4]` | p 是指针，指向一个含 4 个 int 的数组 | 16 字节 |
            | `int *p[4]` | p 是数组，含 4 个指向 int 的指针 | 不适用，元素各 8 字节 |
            | `int *(*p)[4]` | p 是指针，指向含 4 个 int 指针的数组 | 32 字节 |
            | `int (*f[4])(int)` | f 是数组，含 4 个返回 int 的函数指针 | 不适用 |
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
                int grid[2][3] = {{1, 2, 3}, {4, 5, 6}};
                int (*rowp)[3] = grid;      /* 数组指针，指向一整行 */
                int *ptrs[2];               /* 指针数组 */
            
                ptrs[0] = grid[0];
                ptrs[1] = grid[1];
            
                printf("%d %d\n", rowp[1][2], *ptrs[1]);
                return 0;
            }
            ```
            
            函数指针数组就是「跳转表」，让 `switch` 的多路分支变成一次查表访问。它在状态机、命令行解释器、虚拟机指令分派里是常用写法。
            
            ```c
            #include <stdio.h>
            
            typedef int (*op_fn)(int, int);
            
            static int op_add(int a, int b) { return a + b; }
            static int op_mul(int a, int b) { return a * b; }
            
            int main(void)
            {
                static const op_fn table[] = {op_add, op_mul};
                size_t count = sizeof table / sizeof table[0];
            
                size_t idx = 1;
                if (idx < count)
                    printf("%d\n", tableidx);
                return 0;
            }
            ```
            
            ### 指针与 const，从右往左读
            
            `const` 修饰的是「它左边最近的类型」；如果 `const` 在最左边，修饰的是它右边的类型。更稳的读法是：**从变量名开始，从右往左读，遇到 `*` 停一下**。
            
            | 声明 | 读法 | 能改指针？ | 能改指向的内容？ |
            | --- | --- | --- | --- |
            | `const int *p` | p 指向 const int | 能 | 不能 |
            | `int *const p` | p 是 const 的指针，指向 int | 不能 | 能 |
            | `const int *const p` | p 是 const 指针，指向 const int | 不能 | 不能 |
            | `char *const *p` | p 指向「const 的 char 指针」 | 能 | 能改 `*p` 的 char，不能改 `(*p)` 本身 |
            | `const char **p` | p 指向「指向 const char 的指针」 | 能 | 不能改字符，能改 `*p` |
            
            ```c
            #include <stdio.h>
            
            static void show(const char *name)
            {
                printf("%s\n", name);
                /* name[0] = 'X';    错：内容不可改 */
            }
            
            int main(void)
            {
                char buf[] = "hello";
                const char *a = buf;      /* 内容只读 */
                char *const b = buf;      /* 指针只读 */
                char *const *c = &b;      /* 指向一个只读指针 */
            
                a = "world";              /* 改建指针：允许 */
                (*c)[0] = 'H';            /* 经二级指针内容可改：允许 */
                show(a);
                puts(b);
                return 0;
            }
            ```
            
            函数参数写成 `const T *` 是接口文档：调用者知道函数不会修改数据。在 `char **argv` 这类场合，把它改成 `char *const *argv` 会改变接口语义，不要随手动。
            
            ::: warn 不要靠 cast 去掉 const
            把 `const int *` 强转成 `int *` 再写，如果原对象真的是 `const` 定义的（或存放在只读段），写操作是未定义行为，通常表现为段错误。`const` 一旦加上，就当作契约执行。
            :::
            
            ### void * 与通用指针
            
            `void *` 是「无类型指针」，用来装任意类型的地址。C 允许 `void *` 与任何对象指针**隐式**互转，不需要强制转换：`int *p = malloc(n);` 是合法的，`t = malloc(...)` 前不用写 `(int *)`。反过来，`void *` 不能解引用——它不知道要读几个字节——也不能做指针算术（GNU 扩展把 `void *` 当 `char *` 算，但那是扩展）。
            
            `(void)0` 是一个常见技巧：展开成「不产生任何效果、但后面仍要跟一个分号」的表达式，用来在功能被禁用时让宏调用仍然语法合法。标准库的 `assert` 在定义了 `NDEBUG` 时正是展开成 `((void)0)`。
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            static void *dup_block(const void *src, size_t n)
            {
                void *dst = malloc(n);
                if (dst)
                    memcpy(dst, src, n);
                return dst;
            }
            
            int main(void)
            {
                int origin = 42;
                int *copy = dup_block(&origin, sizeof origin);   /* 无需 cast */
                if (copy) {
                    printf("%d\n", *copy);
                    free(copy);
                }
            
            #ifdef NDEBUG
            #define CHECK(e) ((void)0)
            #else
            #define CHECK(e) ((e) ? (void)0 : (void)puts("check failed"))
            #endif
                CHECK(origin == 42);
                return 0;
            }
            ```
            
            `void *` 的代价是丢掉了类型信息：从 `void *` 拿回来时必须自己保证 `(int *)` 的转换与原始类型一致，否则是违反严格别名规则（strict aliasing）的未定义行为。需要保存类型时，用带标签的联合体（第 7 章）或回调加参数，别裸传 `void *` 走遍天下。
            
            ### 多级指针：修改调用者的指针
            
            按值传递意味着函数拿到的是指针的**副本**。要让函数修改调用者手里的指针，必须把那个指针的地址传进去，参数类型于是变成「指针的指针」。
            
            最常见的场景是「分配缓冲区并返回」：函数用 `char **out` 写回分配结果，用返回值报告错误码。
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            static int make_message(char **out, const char *who)
            {
                size_t n = strlen(who) + 16;
                char *buf = malloc(n);
                if (!buf)
                    return -1;
                snprintf(buf, n, "hello, %s", who);
                *out = buf;
                return 0;
            }
            
            int main(void)
            {
                char *msg = NULL;
                if (make_message(&msg, "c23") == 0)
                    puts(msg);
                free(msg);
                return 0;
            }
            ```
            
            坑在这里：如果函数在失败路径上提前返回且从未给 `*out` 赋值，而调用者传入的是未初始化的指针，函数返回后那个指针仍是垃圾值；如果函数把 `*out` 先写成本地临时变量再出错，调用者手上就是悬垂指针。约定是「调用者入口置空、函数失败时不修改（或清空）、成功时恰好赋值一次」，并用返回值区分成功与失败。
            
            链表头指针的修改、`strtok_r` 类迭代器中「保存位置的指针」、argv 的遍历，都需要二级指针。三级指针通常意味着接口设计出了问题，先考虑把 `T **` 封装进一个结构体。
            
            ### 指针的典型陷阱
            
            下标越界、解引用未初始化指针、跨对象相减、解引用 `NULL`、使用已释放的内存——这五类占了 C 崩溃现场的大多数。标准对它们的定性如下：
            
            | 行为 | 标准定性 | 典型现象 |
            | --- | --- | --- |
            | 读未初始化指针 | 未定义行为 | 随机崩溃或读到垃圾 |
            | 解引用 `NULL` | 未定义行为 | 段错误（常见但不是保证） |
            | `a + n` 越出数组（含 `a[n]` 位置） | 未定义行为 | 静默改坏相邻内存 |
            | 两个不同数组的指针相减 | 未定义行为 | 得到无意义的差值 |
            | 使用已 `free` 的内存（悬垂指针） | 未定义行为 | 数据被复用、重复释放 |
            
            前四项的共同防御手段是「每次解引用前检查来源」，而最有效的是让工具帮你打仗：`-fsanitize=address,undefined` 能在越界、悬垂指针、空指针、对齐、有符号溢出发生时立刻终止并打印调用栈。详见第 6 章与第 17 章。
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            int main(void)
            {
                char *p = malloc(8);          /* 未检查返回值 */
                if (!p)
                    return 1;
                strcpy(p, "abc");
                free(p);
                /* puts(p);   悬垂指针：p 已失效，读它是 UB */
                p = NULL;                     /* 显式清空，防止误用 */
            
                int n = 4;
                int *q = &n;
                *q += 1;
                printf("%d\n", n);
                return 0;
            }
            ```
            
            ### 一组经典指针题
            
            **`*p++`、`(*p)++`、`++*p` 的区别。** 后缀 `++` 的优先级高于一元 `*`，所以 `*p++` 是 `*(p++)`：先取指针值再自增，表达式值是指针**原来**指向的对象。`(*p)++` 先把指针解引用，再对对象做后缀自增，指针不动、对象加一。`++*p` 是 `++(*p)`，对象先加一再取值。
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
                int arr[3] = {10, 20, 30};
                int *p = arr;
            
                int a = *p++;            /* a = 10，p 指向 arr[1] */
                int b = (*p)++;          /* b = 20，arr[1] 变成 21 */
                int c = ++*p;            /* arr[1] 变成 22，c = 22 */
            
                printf("%d %d %d | %d %d %d\n",
                       a, b, c, arr[0], arr[1], arr[2]);
                printf("%td\n", p - arr);   /* 1 */
                return 0;
            }
            ```
            
            想避免这种歧义，一个语句里只对同一个指针或对象做一次自增，用临时变量拆开写。现代编译器的 `-Wsequence-point` 会警告未定义顺序的多次修改。
            
            **`sizeof(数组)` 与 `sizeof(指针)`。** 同上所述，数组名在 `sizeof` 中保持数组类型；传参后变成指针。`sizeof("hello")` 是 6，因为字符串字面量的类型是 `char[6]`。
            
            **`char s[] = "abc"` 与 `char *s = "abc"` 的可修改性。** 前者在栈上分配 4 个字节并拷贝字符，`s[0] = 'X'` 合法。后者让指针指向**字符串字面量**，字面量的类型是 `const char[]`——但为了兼容旧的 `char *` 代码，标准允许指针类型写 `char *`，写它却是未定义行为。实际在 Linux 上字符串常量放在只读段，写入直接段错误。
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
                char s[] = "abc";     /* 数组：可写副本，4 字节 */
                char *t = "abc";      /* 指向只读字面量，别写它 */
            
                s[0] = 'X';
                printf("%s %s\n", s, t);
                printf("%zu %zu\n", sizeof s, sizeof t);   /* 4 8 */
                return 0;
            }
            ```
            
            现代写法是 `const char *t = "abc";`，让编译器帮你挡住写入。需要可修改时用数组，需要共享只读文本时用 `const char *`。
            
            ## 小结
            
            - 指针是「地址 + 类型」：类型决定解引用读几字节、指针算术的步长，地址决定指向哪个对象。
            - 数组名在 `sizeof`、`&`、字符串初始化以外的场合退化为首元素指针；二维数组退化为 `int (*)[4]`，绝不是 `int **`。
            - `a[i]`、`*(a+i)`、`i[a]` 三者等价；数组指针 `int (*p)[4]` 与指针数组 `int *p[4]` 只差一对括号。
            - `const` 一律从右往左读，修饰的是它左边的类型；用 cast 去掉 `const` 再写是未定义行为。
            - `void *` 承载任意对象地址、可隐式转换，但不能解引用、不能做指针算术，取回类型要自己保证。
            - 修改调用者的指针必须传二级指针，约定「入口置空、失败不改、成功赋值一次」。
            - 越界、空指针、悬垂指针、跨对象相减都是未定义行为，靠 sanitizer 在开发期拦截最划算。
            - 自增与解引用的组合优先加括号；字符串字面量不可写，需要可写文本就用数组。
            
            ## 本关速查
            - 每次写解引用之前问三件事：指针是否非空？
            
            > 本关改编自《C 语言学习手册》第 05 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            #include <stdint.h>
            
            int main(void)
            {
                uint32_t value = 0x11223344u;
                unsigned char *bytes = (unsigned char *)&value;
            
                for (size_t i = 0; i < sizeof value; i++)
                    printf("%02x ", bytes[i]);
                putchar('\n');                    /* 小端：44 33 22 11 */
            
                int arr[4] = {10, 20, 30, 40};
                int *pi = arr;
                printf("%d\n", *(pi + 1));
                return 0;
            }
            """,
            DemoExpected: """
            44 33 22 11 
            20
            """,
            DemoSource: "auto:block1",
            Diagram: "c-pointer",
            Sources:
            [
                new("https://en.cppreference.com/w/c/language/pointer", "cppreference：指针", "讲法参考"),
                new("https://en.cppreference.com/w/c/language/array", "cppreference：数组", "事实核对"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 6,
            Key: "c/06-memory",
            Title: "内存模型与管理",
            Summary: "程序地址空间、栈与堆、malloc/free 与内存池、字符串与缓冲区、数组越界、内存泄漏与一次完整的排错流程。",
            BodyMd: """
            > 导读：程序地址空间、栈与堆、malloc/free 与内存池、字符串与缓冲区、数组越界、内存泄漏与一次完整的排错流程。
            
            ![客栈小剧场 · 内存模型与管理](course/c/06-memory.png)
            
            ![概念图解](course/diagrams/c-memory.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            ## 内存不是一块，是几块性质不同的区域
            
            一个 C 程序运行时，进程拿到的虚拟地址空间被分成若干段，每段的用途、权限、生命周期都不同。理解这些分界，才能回答「这个变量放在哪」「出了段错误该怀疑谁」「为什么局部数组一大就崩」。
            
            ```text
            高地址
            +--------------------------+
            |  栈 stack                 |  局部变量/返回地址/栈帧  读写  自动回收
            |        |                 |  向下增长，默认约 8 MiB
            |        v                 |
            +--------------------------+
            |                          |
            |  堆 heap（向上增长）       |  malloc/calloc/realloc  读写  手动 free
            |                          |
            +--------------------------+
            |  bss（未初始化的全局变量）  |  零初始化，不占文件空间
            +--------------------------+
            |  data（已初始化的全局变量） |  初始值随程序加载
            +--------------------------+
            |  rodata（只读数据）        |  字符串字面量、常量表  只读
            +--------------------------+
            |  text（机器码）            |  代码，只读可执行
            +--------------------------+
            低地址
            （注：图中各区宽度不代表实际大小比例）
            ```
            
            | 段 | 内容 | 权限 | 生命周期 |
            | --- | --- | --- | --- |
            | text | 编译后的指令 | 读、执行 | 进程始终 |
            | rodata | 字符串字面量、常量表 | 只读 | 进程始终 |
            | data | 有初值的全局与 static 变量 | 读写 | 进程始终 |
            | bss | 无初值或被零初始化的全局与 static | 读写 | 进程始终 |
            | heap | `malloc` 系分配 | 读写 | 从分配到 `free` |
            | stack | 局部变量、调用帧 | 读写 | 从进入作用域到离开 |
            
            坑在这里：把局部变量的地址返回、把局部数组当长期存储、写字符串字面量——这三件事分别踩了栈、栈、只读段三处不同的雷，但编译器对第二种常常只给一个「返回局部变量地址」的警告，对第三种完全沉默。
            
            ### 栈：函数调用的工作台
            
            每次函数调用在栈上压入一个**栈帧**（frame）：参数、返回地址、保存的寄存器、局部变量。函数返回时帧被弹出，帧内所有自动变量的生命周期同时结束。栈的分配与释放只是移动一个栈指针，代价极低，这也是局部变量是 C 默认选择的原因。
            
            栈溢出（stack overflow）有三个常见来源：
            
            - 局部大数组：`char buf[4 * 1024 * 1024];` 直接占用 4 MiB 栈空间，递归几层就超限。
            - 无限递归：缺了终止条件，或终止条件写错导致永远不满足。
            - 深递归加大的帧：每层几十字节，深度十万层同样出界。
            
            ```c
            #include <stdio.h>
            
            static int depth = 0;
            
            static long unwind(int n)
            {
                char pad[1024];          /* 每层 1 KiB 帧 */
                pad[0] = (char)n;
                depth++;
                return (n > 0) ? unwind(n - 1) + pad[0] : 0;
            }
            
            int main(void)
            {
                long r = unwind(100000);  /* 深度 10 万：约 100 MiB，必炸 */
                printf("%ld %d\n", r, depth);
                return 0;
            }
            ```
            
            在 Linux 上典型的崩溃是 `Segmentation fault`，用 `-fsanitize=address` 运行能看到 `stack-overflow` 报告并给出调用深度。嵌入式系统里栈常只有几 KiB，局部数组必须严格计算大小，`-fstack-usage` 可以打印每个函数的栈帧大小。
            
            ::: warn 不要返回局部变量的地址
            `int *f(void) { int x = 1; return &x; }` 返回后 `x` 已失效，调用者解引用它就是未定义行为。要让返回值长期有效，用 `static` 局部变量（但不可重入）、调用者提供的缓冲区、或 `malloc`。VLA 与非 VLA 局部变量同理。
            :::
            
            ### 堆：手动管理的生命周期
            
            堆上的内存由 `malloc`、`calloc`、`realloc` 分配，由 `free` 释放，生命周期完全由程序员控制。标准库函数里 `strdup`、`getline` 这类返回动态内存的接口由 POSIX 规定，需要在源文件开头 `#define _POSIX_C_SOURCE 200809L` 才能在 glibc 上声明出来。
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            
            int main(void)
            {
                size_t n = 16;
                int *arr = calloc(n, sizeof *arr);   /* 清零，乘法溢出由实现防护 */
                if (!arr) {
                    perror("calloc");
                    return 1;
                }
            
                for (size_t i = 0; i < n; i++)
                    arr[i] = (int)i * 2;
            
                size_t grown = n * 2;
                int *tmp = realloc(arr, grown * sizeof *tmp);
                if (!tmp) {
                    free(arr);                       /* 原内存仍有效，必须释放 */
                    return 1;
                }
                arr = tmp;
                n = grown;
            
                printf("%d %d\n", arr[0], arr[n - 1]);
                free(arr);
                arr = NULL;                          /* 防悬垂 */
                return 0;
            }
            ```
            
            几条必须遵守的规则：
            
            - **检查返回值**。`malloc` 失败返回 `NULL`，不检查等于把空指针往下传。
            - **`sizeof` 与元素个数**。`malloc(n * sizeof(int))` 比 `malloc(n * 4)` 可维护；分配时用 `sizeof *p` 这种「以指针为模板」的写法，改类型时不会漏改。
            - **`realloc` 失败时原指针仍然有效**。所以先存到 `tmp`，成功后再赋回，否则内存泄漏。
            - **`free(NULL)` 是合法的空操作**，所以 `free` 后置 `NULL` 能让重复释放变得安全。
            - **乘法溢出**。`n * sizeof(T)` 在上亿元素时会溢出为小值，分配成功但不够用。glibc 的扩展函数 `reallocarray(nmemb, size)` 会先把乘法结果按溢出检查；可移植的写法是先用 `<stdckdint.h>` 的 `ckd_mul` 算总数再分配。
            - **`malloc(0)`** 允许返回 `NULL` 或一个可以传给 `free` 的指针，取决于实现；无论哪种，这个指针都不能解引用。
            
            `calloc(n, size)` 在 C 语言层面会执行乘法并把结果清零；实现通常自己处理溢出（glibc 会返回 `NULL`）。用 `calloc` 代替「`malloc` 加 `memset`」更简洁，还能顺带得到全零的初始状态。
            
            ### 常见错误速查
            
            | 错误 | 后果 | 修复 |
            | --- | --- | --- |
            | 内存泄漏 | 进程内存持续增长直到 OOM | 分配与释放成对出现，统一在 `out:` 标签释放 |
            | 重复释放 | 破坏分配器元数据，随机崩溃 | `free` 后立即置 `NULL` |
            | 悬垂指针 | 读写已回收的内存，数据被复用 | 置空，或改所有权由单一方负责 |
            | 野指针 | 解引用未初始化指针 | 声明即初始化 `= NULL` |
            | 越界写 | 覆盖相邻对象或分配器头部 | 用 ASan 捕获，循环边界用 `< n` |
            | `malloc(sizeof(ptr))` | 只分配了一个指针大小 | 用 `sizeof *ptr` 或 `sizeof(T) * n` |
            | `malloc(0)` 后解引用 | UB | 明确拒绝零长度，或按 1 处理 |
            | 忘记检查 `malloc` | 空指针解引用 | 每次分配后判断 |
            
            ### 一个最小 arena 分配器
            
            频繁 `malloc`/`free` 小块内存（比如解析器构造一堆小节点）时，分配器开销与内存碎片会成为瓶颈。arena（区域分配器）的思路是：一次性向系统申请一大块，之后所有分配只是「移动指针」，最后整体释放，不单独回收。
            
            ```c
            #include <stdalign.h>
            #include <stddef.h>
            #include <stdint.h>
            #include <stdio.h>
            #include <stdlib.h>
            
            typedef struct {
                unsigned char *buf;
                size_t cap, used;
            } arena;
            
            static int arena_init(arena *a, size_t cap)
            {
                a->buf = malloc(cap);
                a->cap = cap;
                a->used = 0;
                return a->buf ? 0 : -1;
            }
            
            static void *arena_alloc(arena *a, size_t size)
            {
                size_t align = alignof(max_align_t);
                size_t off = (a->used + align - 1) & ~(align - 1);
                if (size > a->cap || off > a->cap - size)
                    return NULL;
                a->used = off + size;
                return a->buf + off;
            }
            
            static void arena_reset(arena *a)
            {
                a->used = 0;             /* O(1) 回收全部对象 */
            }
            
            static void arena_free(arena *a)
            {
                free(a->buf);
                a->buf = NULL;
                a->cap = a->used = 0;
            }
            
            int main(void)
            {
                arena a;
                if (arena_init(&a, 4096) != 0)
                    return 1;
            
                for (int i = 0; i < 10; i++) {
                    int *p = arena_alloc(&a, sizeof *p);
                    if (!p)
                        break;
                    *p = i;
                    printf("%d ", *p);
                }
                putchar('\n');
            
                arena_reset(&a);         /* 全部一起还，不需要逐个 free */
                arena_free(&a);
                return 0;
            }
            ```
            
            这个实现对每个请求按 `max_align_t` 对齐，拒绝放不下的请求，回收只能是「全部」或「没有」。它适合**阶段性、生命周期一致**的对象：解析一次请求的全部 AST 节点、一帧渲染的全部临时数据结构、编译单个翻译单元。不适合大小差异极大或需要单独释放长寿命对象的场景，那些场合用带 size class 的池分配器或直接回退到 `malloc`。
            
            ::: tip 什么时候值得自己写分配器
            先用 `perf` 或 `valgrind --tool=massif` 证明 `malloc` 是瓶颈，再动手。多数业务代码里，连续存放（数组、`realloc` 增长的动态数组）带来的收益远大于换分配器。
            :::
            
            ### 字符串与缓冲区
            
            C 字符串是「以 `'\0'` 结尾的 `char` 数组」，没有长度字段。这让边界处理成为第一要务。
            
            ```c
            #include <stdio.h>
            #include <string.h>
            
            int main(void)
            {
                char buf[16];
            
                int n = snprintf(buf, sizeof buf, "value=%d", 123456789);
                if (n < 0 || (size_t)n >= sizeof buf)
                    puts("被截断，或格式化失败");
                printf("[%s] 需要 %d 字节\n", buf, n);
            
                char cpy[16];
                memcpy(cpy, buf, strlen(buf) + 1);   /* 手动拷贝长度 */
                puts(cpy);
                return 0;
            }
            ```
            
            `snprintf` 返回「假如空间足够时本该写入的字符数」（不含结尾 `'\0'`），并且保证写入不超过缓冲区，截断时一定会以 `'\0'` 结尾。用它判断是否截断的标准写法是 `(size_t)n >= sizeof buf`。注意 `n < 0` 表示编码错误（宽字符转换失败时），也要单独处理。
            
            `strcpy` 不知道目标缓冲区大小，`strncpy` 在截断时不补 `'\0'`、且会把剩余空间全部填零，两者都不该在新代码里出现。复制已知长度的内存用 `memcpy`，它不关心 `'\0'`、不检查重叠；源与目标可能重叠时用 `memmove`。
            
            结构体整体赋值（`dst = src`）会拷贝所有成员，但填充字节（padding）的值是未定义的。所以比较两个结构体不能用 `memcmp`，必须逐字段比较，否则未初始化的填充字节会让「内容相同」的两份数据判为不等。
            
            ```c
            #include <stdio.h>
            #include <string.h>
            
            struct point {
                int x;
                int y;
            };
            
            static int point_equal(const struct point *a, const struct point *b)
            {
                return a->x == b->x && a->y == b->y;
            }
            
            int main(void)
            {
                struct point p1 = {1, 2};
                struct point p2;
                p2 = p1;                       /* 整体赋值，包含填充 */
                printf("%d\n", point_equal(&p1, &p2));
                return 0;
            }
            ```
            
            ### 一次完整的排错流程
            
            内存 bug 的共同特征是「症状与原因隔得很远」：越界写在半小时后崩，泄漏在跑了几小时后 OOM。正确的流程不是靠读代码猜，而是让工具把「写入点」和「崩溃点」对起来。
            
            先看一个最小可复现的例子，它有一个经典的差一错误：
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            
            int main(void)
            {
                int *a = malloc(4 * sizeof *a);
                if (!a)
                    return 1;
                for (int i = 0; i <= 4; i++)   /* 应为 i < 4 */
                    a[i] = i;
                printf("%d\n", a[3]);
                free(a);
                return 0;
            }
            ```
            
            第一步，用 ASan 重新编译运行：
            
            ```bash
            gcc -std=c23 -Wall -Wextra -g -O1 \
                -fsanitize=address,undefined -fno-omit-frame-pointer \
                buggy.c -o buggy-asan
            ./buggy-asan
            ```
            
            输出会直接指出 `WRITE of size 4`、地址、`allocated by thread T0 here` 的分配位置，以及出错的源文件行号 `buggy.c:10` 和它相对分配块的偏移 `0 bytes after 4-byte region`。
            
            第二步，如果是泄漏而不是越界，ASan 的 `detect_leaks=1`（Linux 上默认开启）会在程序退出时打印泄漏栈；或者用 valgrind：
            
            ```bash
            valgrind --leak-check=full --show-leak-kinds=all --track-origins=yes \
                ./buggy
            ```
            
            第三步，修复并回归：把循环改成 `i < 4`，重跑 sanitizer 直到干净，再把「分配后按元素个数循环」写成固定模式——`for (size_t i = 0; i < n; i++)` 且只用一个 `n` 表示元素个数。最后再跑一次不带 sanitizer 的发布构建，确认性能与行为没有变化。
            
            常见的 sanitizer 开关与它们覆盖的问题：
            
            | 选项 | 捕获 | 开销 |
            | --- | --- | --- |
            | `-fsanitize=address` | 越界、UAF、double free、泄漏 | 约 2 倍 |
            | `-fsanitize=undefined` | 有符号溢出、空指针、对齐、移位越界 | 低 |
            | `-fsanitize=thread` | 数据竞争 | 约 5 到 10 倍 |
            | `valgrind` | 未初始化读、越界、泄漏 | 约 20 到 50 倍 |
            
            开发与测试阶段默认打开前两个，CI 里跑一遍带 sanitizer 的单元测试，是性价比最高的防御。GDB、`core dump`、`gdb -p` 附加进程等完整排错手段放在第 17 章。
            
            ## 小结
            
            - 地址空间分为 text、rodata、data、bss、heap、stack，权限与生命周期各不相同；段错误的定位从「这个地址属于哪一段」开始。
            - 栈帧随函数返回自动失效；返回局部变量地址、局部大数组、深递归是栈溢出的三大来源。
            - 堆内存由 `malloc` 系分配、`free` 手动回收；检查返回值、用 `sizeof *p`、`realloc` 先存临时指针是三件必做的事。
            - 泄漏、重复释放、悬垂、野指针、越界、`malloc(0)` 都有对应的固定防御写法，`free` 后置 `NULL` 能挡住其中两类。
            - arena 分配器适合生命周期一致的小对象批量创建与整体回收，选择它之前先用工具确认分配器是瓶颈。
            - `snprintf` 的返回值表示「本应写入的长度」，大于等于缓冲区大小就是被截断了。
            - 结构体赋值会拷贝填充字节，比较结构体要逐字段进行，不能用 `memcmp`。
            - 排错流程：ASan 复现并获得写入点与分配点的双向信息、修复、重跑直到干净；valgrind 补充未初始化读与泄漏的细节。
            
            ## 本关速查
            - 内存不是一块，是几块性质不同的区域
            - 小结
            
            > 本关改编自《C 语言学习手册》第 06 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdalign.h>
            #include <stddef.h>
            #include <stdint.h>
            #include <stdio.h>
            #include <stdlib.h>
            
            typedef struct {
                unsigned char *buf;
                size_t cap, used;
            } arena;
            
            static int arena_init(arena *a, size_t cap)
            {
                a->buf = malloc(cap);
                a->cap = cap;
                a->used = 0;
                return a->buf ? 0 : -1;
            }
            
            static void *arena_alloc(arena *a, size_t size)
            {
                size_t align = alignof(max_align_t);
                size_t off = (a->used + align - 1) & ~(align - 1);
                if (size > a->cap || off > a->cap - size)
                    return NULL;
                a->used = off + size;
                return a->buf + off;
            }
            
            static void arena_reset(arena *a)
            {
                a->used = 0;             /* O(1) 回收全部对象 */
            }
            
            static void arena_free(arena *a)
            {
                free(a->buf);
                a->buf = NULL;
                a->cap = a->used = 0;
            }
            
            int main(void)
            {
                arena a;
                if (arena_init(&a, 4096) != 0)
                    return 1;
            
                for (int i = 0; i < 10; i++) {
                    int *p = arena_alloc(&a, sizeof *p);
                    if (!p)
                        break;
                    *p = i;
                    printf("%d ", *p);
                }
                putchar('\n');
            
                arena_reset(&a);         /* 全部一起还，不需要逐个 free */
                arena_free(&a);
                return 0;
            }
            """,
            DemoExpected: "0 1 2 3 4 5 6 7 8 9 ",
            DemoSource: "auto:block4",
            Diagram: "c-memory",
            Sources:
            [
                new("https://en.cppreference.com/w/c/memory", "cppreference：动态内存", "讲法参考"),
                new("https://en.cppreference.com/w/c/memory/malloc", "cppreference：malloc", "事实核对"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 7,
            Key: "c/07-struct",
            Title: "结构体、联合与枚举",
            Summary: "结构体布局与内存对齐、位域、union 的多义复用、enum 的最新特性、typedef 与自引用结构，以及 C 里「模拟面向对象」的技巧。",
            BodyMd: """
            > 导读：结构体布局与内存对齐、位域、union 的多义复用、enum 的最新特性、typedef 与自引用结构，以及 C 里「模拟面向对象」的技巧。
            
            ![客栈小剧场 · 结构体、联合与枚举](course/c/07-struct.png)
            
            ![概念图解](course/diagrams/c-struct.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            ## 结构体是「一段有名字的内存」
            
            结构体把若干个成员排成一块连续内存，成员按声明顺序排列，中间按各自对齐要求插入填充字节。这两句话几乎解释了结构体的全部坑：大小不等于成员大小之和、重复声明同样的成员不合法、两个「看起来一样」的结构体布局可能不同。
            
            ::: key 先记住界面的约定
            `sizeof(struct T)` 只保证「不小于成员大小之和」，具体数值由编译器决定。凡是把结构体直接写进文件、发到网络、映射到硬件寄存器的代码，都必须用 `static_assert`、`offsetof` 或显式序列化来锁定布局。
            :::
            
            ### 定义与初始化
            
            ```c
            #include <stdio.h>
            
            struct point {
                int x;
                int y;
            };
            
            struct rect {
                struct point top_left;
                struct point bottom_right;
                unsigned int rgb;
            };
            
            int main(void)
            {
                struct point a = {1, 2};                       /* 按顺序 */
                struct point b = {.y = 5, .x = 3};             /* 指定初始化器 */
                struct rect r = {
                    .top_left = {0, 0},
                    .bottom_right = {.x = 10, .y = 20},
                    .rgb = 0xFF8800u,
                };
                printf("%d %d %d\n", a.x, b.x, b.y);
                printf("%d %d\n", r.bottom_right.x, r.bottom_right.y);
                return 0;
            }
            ```
            
            指定初始化器（designated initializer，C99 起）用 `.成员名 =` 赋值，未指定的成员被零初始化。它的好处是成员顺序变化不会让初始化错位，可读性也高；顺序初始化 `{1, 2}` 一旦结构体加了成员就全错位，是重构时的定时炸弹。
            
            结构体内可以包含数组成员、指针成员，也可以是结构体数组：
            
            ```c
            #include <stddef.h>
            #include <stdio.h>
            
            #define NAME_MAX 32
            
            struct device {
                char name[NAME_MAX];
                int ids[4];
                const char *vendor;
                size_t count;
            };
            
            int main(void)
            {
                struct device d = {
                    .name = "sensor0",
                    .ids = {10, 11, 12, 13},
                    .vendor = "acme",
                    .count = 4,
                };
                printf("%s %s %d\n", d.name, d.vendor, d.ids[2]);
                printf("%zu\n", offsetof(struct device, vendor));
                return 0;
            }
            ```
            
            ### 自引用结构：链表与树
            
            结构体不能直接包含自己（大小会无限递归），但可以包含指向自己类型的指针。这正是链表与树的定义方式。
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            
            struct node {
                int value;
                struct node *next;      /* 指针：大小固定，允许自引用 */
            };
            
            static struct node *push_front(struct node *head, int value)
            {
                struct node *n = malloc(sizeof *n);
                if (!n)
                    return head;
                n->value = value;
                n->next = head;
                return n;
            }
            
            static void free_list(struct node *head)
            {
                while (head) {
                    struct node *next = head->next;
                    free(head);
                    head = next;
                }
            }
            
            int main(void)
            {
                struct node *head = NULL;
                for (int i = 3; i > 0; i--)
                    head = push_front(head, i);
                for (struct node *p = head; p; p = p->next)
                    printf("%d ", p->value);
                putchar('\n');
                free_list(head);
                return 0;
            }
            ```
            
            二叉树同理，用两个孩子指针。和链表的坑一样：释放要把 `next` 先存出来；插入失败要有明确的返回约定（这里用返回原头结点表示失败）。
            
            ### 传参与返回的开销
            
            结构体按值传参时，整块内存被复制到栈帧上；按值返回时，整块内存又被复制回调用者（大结构体通常通过隐藏的返回缓冲区，省到一次拷贝，但语义上仍是值语义）。
            
            | 方式 | 拷贝量 | 适合 |
            | --- | --- | --- |
            | `void f(struct T s)` | 整个结构体 | 小结构体（不超过 2 到 4 个机器字） |
            | `void f(const struct T *s)` | 一个指针 | 大结构体、需要修改、或要求零拷贝 |
            | `struct T f(void)` | 整个结构体（可能省略一次） | 构造小对象，语义清晰 |
            | `int f(struct T *out)` | 一个指针加写入 | 大结构体、需要错误码，允许原地构造 |
            
            `const struct T *` 既能避免拷贝、又能承诺不修改，是库接口的主流写法。小尺寸的结构体（比如两个 `int` 或一个复数）按值传反而更快，因为省去了解引用和别名分析的间接成本——具体以测量为准。
            
            ### 内存对齐
            
            | 成员顺序 | 64 位常见布局（`int` 4 字节、`char` 1 字节） | 大小 |
            | --- | --- | --- |
            | `char; int; char` | 1 + 3 填充 + 4 + 1 + 3 尾部填充 | 12 |
            | `int; char; char` | 4 + 1 + 1 + 2 尾部填充 | 8 |
            
            对齐（alignment）指对象地址必须是某数的整数倍。`int` 通常要求 4 字节对齐，`double` 8 字节，`_Alignof(T)` 给出具体值。结构体的对齐等于各成员对齐的最大值，大小再补到该值的整数倍，以便数组中的下一个元素也对齐。
            
            C23 把 `_Alignof` 改名为 `alignof`，`stdalign.h` 里的 `alignas`、`alignof` 宏直接可用：
            
            ```c
            #include <stdalign.h>
            #include <stddef.h>
            #include <stdio.h>
            
            struct bad {
                char a;        /* 偏移 0 */
                int b;         /* 偏移 4（3 字节填充） */
                char c;        /* 偏移 8 */
                /* 尾部填充 3 字节，使 sizeof 为 4 的倍数 */
            };
            
            struct good {
                int b;         /* 偏移 0 */
                char a;        /* 偏移 4 */
                char c;        /* 偏移 5 */
                /* 尾部填充 2 字节 */
            };
            
            static_assert(sizeof(struct good) <= sizeof(struct bad),
                          "good 不应比 bad 更大");
            
            int main(void)
            {
                printf("alignof int   = %zu\n", alignof(int));
                printf("sizeof bad    = %zu\n", sizeof(struct bad));
                printf("sizeof good   = %zu\n", sizeof(struct good));
                printf("offset bad.c  = %zu\n", offsetof(struct bad, c));
                printf("offset good.c = %zu\n", offsetof(struct good, c));
                return 0;
            }
            ```
            
            在 64 位常见布局（`int` 4 字节、`char` 1 字节）：`struct bad` 为 `1 + 3 填充 + 4 + 1 + 3 填充 = 12`，`struct good` 为 `4 + 1 + 1 + 2 填充 = 8`。成员顺序一换，大小少了 4 字节——大量结构体时这是实打实的内存与缓存收益。
            
            实际数值随平台变化（`int` 在嵌入式上可能 2 字节），所以不要写死。用 `offsetof` 打印实际偏移，用 `static_assert` 在编译期校验关键断言。验证布局的代码本身就是最好的文档。
            
            ::: tip 排序成员的原则
            按对齐从大到小排（指针、`double`、`long`、`int`、`short`、`char`），一般能最小化填充。用 `pahole` 或 `-Wpadded` 检查；注意 `-Wpadded` 会对标准库结构体也报，通常只在本地调试时开。
            :::
            
            ### 打包与位域
            
            **`#pragma pack`** 与 **`__attribute__((packed))`** 都能取消填充，让结构体逐字节紧凑排列。它们是为处理「外部格式已经规定死布局」的场景而存在的：网络协议报文、磁盘文件格式、硬件寄存器映射。
            
            ```c
            #include <stdalign.h>
            #include <stddef.h>
            #include <stdint.h>
            #include <stdio.h>
            #include <string.h>
            
            struct __attribute__((packed)) wire_hdr {
                uint8_t  version;   /* 偏移 0 */
                uint16_t length;    /* 偏移 1，非对齐 */
                uint32_t magic;     /* 偏移 3，非对齐 */
            };
            
            int main(void)
            {
                printf("%zu %zu\n", sizeof(struct wire_hdr),
                       offsetof(struct wire_hdr, magic));
            
                unsigned char raw[] = {0x01, 0x02, 0x00, 0xDE, 0xAD, 0xBE, 0xEF};
                struct wire_hdr h;
                memcpy(&h, raw, sizeof h);      /* memcpy 不要求对齐 */
                printf("%u %u %08x\n", h.version, h.length, h.magic);
                return 0;
            }
            ```
            
            代价有三个：
            
            - 非对齐访问。在 x86 上通常能用多条指令拼出结果，在 ARM、RISC-V、MIPS 上会产生硬件异常或被内核处理成极慢的路径，某些平台上直接崩溃。
            - `&h.length` 得到的地址不满足 `uint16_t` 的对齐要求，把这个指针传出去就是 UB。
            - 复合字面量、数组元素也会被紧凑排列，整个结构体的对齐降为 1，放入别的结构体或映射到 DMA 缓冲区时容易出错。
            
            **位域**（bit-field）让成员只占指定的位数，适合把协议标志位、硬件寄存器字段按位塞进一个整数里。
            
            ```c
            #include <stdio.h>
            
            struct flags {
                unsigned int ready : 1;
                unsigned int error : 1;
                unsigned int mode  : 3;   /* 0..7 */
                unsigned int seq   : 4;   /* 0..15 */
            };
            
            int main(void)
            {
                struct flags f = {0};
                f.ready = 1;
                f.mode = 5;
                f.seq = 15;
                printf("%u %u %u\n", f.ready, f.mode, f.seq);
                return 0;
            }
            ```
            
            位域的坑很集中：
            
            - 位域的分配顺序（从低位数起还是高位数起）由实现定义，跨编译器、跨字节序不可移植。
            - 相邻位域的打包方式、是否跨存储单元边界，同样由实现定义。
            - 不能取位域成员的地址（`&f.mode` 非法），因此不能把位域按指针传递。
            - 位域只能声明为 `int`、`unsigned int`、`_Bool`（C23 放宽到任意整数类型），宽度不得超过该类型能容纳的位数。
            - 对位域赋值会截断高位，`f.mode = 9` 实际存成 1。
            
            结论：位域适合纯内部使用的紧凑标志，不适合解析外部协议。协议解析用 `uint8_t` 数组加移位和掩码（第 3 章的位运算），或者读入后逐字段显式转换，可读性和可移植性都更好。
            
            ### union：一块内存的多种解释
            
            `union` 的成员共享同一块存储，大小等于最大的成员。C99 起，通过一个成员写入、再通过另一个成员读取，是**定义良好**的行为（读出的值依实现而定，类型双关不再是非法的 UB，但读到的内容取决于字节序与表示）。
            
            ```c
            #include <stdint.h>
            #include <stdio.h>
            
            union ipv4 {
                uint32_t raw;
                uint8_t bytes[4];
            };
            
            int main(void)
            {
                union ipv4 u = {.raw = 0x7F000001u};   /* 127.0.0.1 */
                printf("%u.%u.%u.%u\n", u.bytes[3], u.bytes[2],
                       u.bytes[1], u.bytes[0]);        /* 小端才如此 */
                return 0;
            }
            ```
            
            需要同时知道「这块数据是什么类型」时，用**判别式联合**（tagged union）：一个表示当前有效成员的 tag，加上联合体本身。这是 C 里表达「变体类型」的标准方式。
            
            ```c
            #include <stdio.h>
            
            enum value_kind { KIND_INT, KIND_DOUBLE, KIND_TEXT };
            
            struct value {
                enum value_kind kind;
                union {
                    int as_int;
                    double as_double;
                    const char *as_text;
                } u;
            };
            
            static void print_value(const struct value *v)
            {
                switch (v->kind) {
                case KIND_INT:    printf("%d\n", v->u.as_int); break;
                case KIND_DOUBLE: printf("%f\n", v->u.as_double); break;
                case KIND_TEXT:   printf("%s\n", v->u.as_text); break;
                }
            }
            
            int main(void)
            {
                struct value v = {.kind = KIND_DOUBLE, .u.as_double = 2.5};
                print_value(&v);
                return 0;
            }
            ```
            
            「先看 tag 再读对应的成员」是永远不能忘的纪律。直接读非活动成员的「内容」是合法的类型双关，但把 `int` 成员里的位当成 `double` 解释，几乎必然得到垃圾。
            
            ### enum
            
            枚举把一组命名的整数常量组织在一起，本质仍然是整数常量，不是独立类型。
            
            ```c
            #include <stdio.h>
            
            /* C23：指定底层类型与固定值，适合序列化与 ABI */
            enum status : unsigned char {
                STATUS_IDLE = 0x10,
                STATUS_BUSY = 0x20,
                STATUS_DONE = 0x7F,
            };
            
            int main(void)
            {
                enum status s = STATUS_BUSY;
                printf("%d %zu\n", s, sizeof(enum status));
                s = 99;                       /* 合法：枚举值就是 int 一类 */
                printf("%d\n", s);
                return 0;
            }
            ```
            
            传统写法 `enum foo { A, B, C };` 的枚举值从 0 开始依次加一，底层类型由实现选择（只需能容纳所有值，实践中通常是 `int`）。C23 允许在枚举名后写 `: 底层类型`，把存储宽度与取值范围钉死，对协议、持久化、跨语言接口最有用。
            
            ::: warn enum 没有类型检查
            C 的 `enum` 不是类型安全的：`enum A` 和 `enum B` 可以互相赋值（GCC 会给出警告），把任意整数赋给枚举变量在 C 里同样合法，编译器不校验取值范围。要真正约束取值，得在接口层用函数校验，或改用「枚举加查表」。C++ 的强类型枚举语义 C 里没有。
            :::
            
            ### typedef 与命名
            
            写结构体有两种风格：`typedef struct { ... } T;` 让 `T` 直接是个类型名，省掉 `struct` 关键字；`struct T { ... };` 保留 `struct` 关键字，便于辨识「它是结构体」。两种都能用，项目里统一一种即可。
            
            ```c
            #include <stdbool.h>
            #include <stdio.h>
            
            typedef struct Node Node;      /* 前置声明：便于自引用 */
            
            struct Node {
                int value;
                Node *next;                /* 可以省掉 struct */
            };
            
            typedef bool (*node_pred)(const Node *n);
            
            static Node *find_if(Node *head, node_pred pred)
            {
                for (Node *p = head; p; p = p->next)
                    if (pred(p))
                        return p;
                return NULL;
            }
            
            static bool is_even(const Node *n) { return n->value % 2 == 0; }
            
            int main(void)
            {
                Node c = {.value = 4, .next = NULL};
                Node b = {.value = 3, .next = &c};
                Node a = {.value = 2, .next = &b};
                Node *hit = find_if(&a, is_even);
                printf("%d\n", hit ? hit->value : -1);
                return 0;
            }
            ```
            
            `typedef struct Node Node;` 这一行看起来冗余，但它让 `Node` 这个名字在结构体定义**之前**就可用了——自引用、相互引用（`A` 含 `B*`、`B` 含 `A*`）都靠它。直接 `typedef struct { Node *next; } Node;` 在定义内部引用自己是不完整的，C 不允许。
            
            ### 用结构体加函数指针模拟面向对象
            
            C 没有类，但「一组数据 + 一组操作」可以用「结构体持有函数指针」表达。把函数指针单独放进一个表（vtable，虚函数表），每个实例指向同一张表，就得到了 C 版本的动态派发。
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            
            typedef struct Shape Shape;
            
            typedef struct {
                double (*area)(const Shape *self);
                void (*destroy)(Shape *self);
            } ShapeVtbl;
            
            struct Shape {
                const ShapeVtbl *vtable;
            };
            
            typedef struct {
                Shape base;
                double radius;
            } Circle;
            
            static double circle_area(const Shape *self)
            {
                const Circle *c = (const Circle *)self;
                return 3.141592653589793 * c->radius * c->radius;
            }
            
            static void circle_destroy(Shape *self)
            {
                free(self);
            }
            
            static const ShapeVtbl circle_vtbl = {circle_area, circle_destroy};
            
            Shape *circle_new(double radius)
            {
                Circle *c = malloc(sizeof *c);
                if (!c)
                    return NULL;
                c->base.vtable = &circle_vtbl;
                c->radius = radius;
                return &c->base;
            }
            
            int main(void)
            {
                Shape *s = circle_new(2.0);
                if (!s)
                    return 1;
                printf("%f\n", s->vtable->area(s));
                s->vtable->destroy(s);
                return 0;
            }
            ```
            
            要点是「基类结构体必须是第一个成员」，这样 `Shape *` 与 `Circle *` 指向同一地址，把 `Circle *` 转成 `Shape *` 在布局上是合法的。驱动模型的 `file_operations`、网络协议栈的 `netdev_ops`、GUI 框架的 widget 回调，都是这个模式。它比真正的面向对象需要更多的手工纪律：初始化的成员必须齐全（用 `static const` 表保证），析构函数必须负责释放自身与所有成员。
            
            ## 小结
            
            - 结构体的填充字节由对齐规则产生，成员从大到小排序通常能减小大小；用 `offsetof` 与 `static_assert` 验证布局，别写死数值。
            - 按值传参复制整个结构体，大结构体一律 `const struct T *`；按值返回需要错误码时改用 `int f(struct T *out)`。
            - 自引用结构必须用指针成员，前向声明 `typedef struct Node Node;` 让名字在定义前可用。
            - `#pragma pack` 与 `__attribute__((packed))` 能压缩布局，代价是非对齐访问；跨机器数据应逐字段序列化，而不是 memcpy 结构体。
            - 位域的位序、打包方式由实现定义，适合内部标志，不适合解析外部协议。
            - `union` 的成员共享存储，C99 起读写不同成员是定义良好的类型双关；变体数据用带 tag 的判别式联合。
            - C23 允许 `enum` 指定底层类型，但枚举值本质上仍是整数，没有类型安全保证。
            - vtable 模式把函数指针表挂在结构体首位，是 C 里表达动态派发的标准做法。
            
            ## 本关速查
            - sizeof(struct T) 只保证「不小于成员大小之和」，具体数值由编译器决定。
            
            > 本关改编自《C 语言学习手册》第 07 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            
            struct point {
                int x;
                int y;
            };
            
            struct rect {
                struct point top_left;
                struct point bottom_right;
                unsigned int rgb;
            };
            
            int main(void)
            {
                struct point a = {1, 2};                       /* 按顺序 */
                struct point b = {.y = 5, .x = 3};             /* 指定初始化器 */
                struct rect r = {
                    .top_left = {0, 0},
                    .bottom_right = {.x = 10, .y = 20},
                    .rgb = 0xFF8800u,
                };
                printf("%d %d %d\n", a.x, b.x, b.y);
                printf("%d %d\n", r.bottom_right.x, r.bottom_right.y);
                return 0;
            }
            """,
            DemoExpected: """
            1 3 5
            10 20
            """,
            DemoSource: "auto:block1",
            Diagram: "c-struct",
            Sources:
            [
                new("https://en.cppreference.com/w/c/language/struct", "cppreference：struct", "讲法参考"),
                new("https://en.cppreference.com/w/c/language/union", "cppreference：union", "事实核对"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 8,
            Key: "c/08-preprocessor",
            Title: "预处理器",
            Summary: "宏的展开规则与所有坑、include 的两种写法、条件编译、# 与 ## 运算符、X-Macro 技巧，以及为什么「宏函数要加括号」。",
            BodyMd: """
            > 导读：宏的展开规则与所有坑、include 的两种写法、条件编译、# 与 ## 运算符、X-Macro 技巧，以及为什么「宏函数要加括号」。
            
            ![客栈小剧场 · 预处理器](course/c/08-preprocessor.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            ## 宏在编译之前就已经消失了
            
            预处理器是编译的第一个阶段：它在真正解析 C 之前完成文本处理——把 `#include` 的内容拼进来、把 `#define` 的宏展开、按 `#if` 决定保留哪些行、删掉注释、处理行接续。输出是一份**纯粹的 C 源文本**，交给编译器。这也意味着：宏展开后出现什么错，报错行号可能指向宏定义处，变量没有类型检查，调试器看不到宏。
            
            ```bash
            # 查看预处理结果，排查宏展开问题最直接的办法
            gcc -std=c23 -E -P demo.c | head -40
            ```
            
            理解预处理器只需要记住一件事：**它是文本替换器，不是类型的守门人**。所有宏的坑都源于这一点。
            
            ### include 的两种写法
            
            `#include <stdio.h>` 使用尖括号，`#include "config.h"` 使用引号。标准的正文只规定「两种写法对应两套搜索目录的先后」，具体是哪些目录由实现决定；主流实现（GCC、Clang、MSVC）遵循同一个约定：
            
            | 形式 | GCC 与 Clang 的查找顺序 |
            | --- | --- |
            | `"..."` | 先查当前文件所在目录，再按 `-I` 指定的路径查，最后查系统头文件目录 |
            | `<...>` | 只按 `-I` 与系统头文件目录查，不看当前目录 |
            
            实践含义：项目自己的头文件用 `"..."`，靠 `-I` 路径找到的公共头文件两种都可以，标准库与系统头文件一律用 `<...>`。用 `"..."` 去引系统头文件，会让当前目录里的同名头文件被误取，这是「改了头文件但编译器没看到」的常见原因。
            
            头文件应当自包含：随便一个 `.c` 文件单独 `#include "x.h"` 就能编译通过，头文件自己负责把依赖的头文件引进来，别指望调用方按顺序包含。
            
            ### 对象宏与函数宏
            
            对象宏替换一段文本，函数宏带参数。两者最核心的纪律是：**每个参数、整个替换体都要加括号**，多语句宏用 `do { } while (0)` 包起来。
            
            ```c
            #include <stdio.h>
            
            #define BAD_SQUARE(x) x * x
            #define GOOD_SQUARE(x) ((x) * (x))
            #define BAD_DOUBLE(x) x + x
            #define GOOD_DOUBLE(x) ((x) + (x))
            
            int main(void)
            {
                printf("%d\n", BAD_SQUARE(1 + 2));    /* 1 + 2 * 1 + 2 = 5 */
                printf("%d\n", GOOD_SQUARE(1 + 2));   /* 9 */
                printf("%d\n", 2 * BAD_DOUBLE(3));    /* 3 + 3 * 2 = 9 */
                printf("%d\n", 2 * GOOD_DOUBLE(3));   /* 12 */
                return 0;
            }
            ```
            
            括号解决的是优先级问题，解决不了**求值次数**的问题。`GOOD_SQUARE(i++)` 仍然是 `((i++) * (i++))`，同一个变量被修改两次且没有序列点，是未定义行为。带副作用的参数只能交给函数：
            
            ```c
            #include <stdio.h>
            
            #define MAX(a, b) ((a) > (b) ? (a) : (b))
            
            static int imax(int a, int b)
            {
                return a > b ? a : b;
            }
            
            int main(void)
            {
                int i = 1;
                int j = 2;
                int bad = MAX(i++, j++);   /* i、j 各被求值两次，UB */
                printf("%d\n", bad);
            
                i = 1;
                j = 2;
                int good = imax(i++, j++); /* 函数：参数只求值一次 */
                printf("%d %d %d\n", good, i, j);
                return 0;
            }
            ```
            
            类型安全也是函数完胜：`MAX(2.5, 1)` 展开后的三元表达式会让两个分支做通常算术转换，结果类型未必是你想要的；`imax` 则直接把 `double` 转成 `int` 传参，意图清楚。能用 `static inline` 函数的地方就不要用宏。
            
            ::: tip 标准对宏参数有额外约束
            上面 `MAX` 在标准 C 里其实已经违反约束：参数 `b` 在展开文本中出现两次，而 C 规定这样的宏，其参数在替换列表里必须只出现一次，并且只能出现在 `#` 或 `##` 的操作数里。GCC 15 在 `-std=c23` 下对这类宏会给出警告。结论不变：会「求值两次」的宏，标准本身并不认可，换成 `static inline` 函数。
            :::
            
            ::: danger 多语句宏必须用 do-while(0)
            `#define FAIL() log(); return -1` 在 `if (x) FAIL(); else ...` 里展开成 `if (x) log(); return -1; else ...`，`else` 失去配对，编译错误甚至语义错乱。`do { log(); return -1; } while (0)` 展开成一个完整语句，加括号后可以安全嵌在 `if`/`for` 中，还能正常 `break`。
            :::
            
            替换体里有逗号、需要当作一个表达式传给别的宏时，用括号或逗号运算符包裹；宏名本身不会递归展开（`#define foo foo` 展开结果仍是 `foo`，不会无限递归），这是标准规定的自我保护。要临时取消宏，用 `#undef`，它在「标准库函数名被同名的宏遮蔽」时很有用。
            
            ### # 与 ##
            
            `#` 把宏参数**字符串化**：添加双引号并转义参数里的引号与反斜杠。`##` 把两个记号**粘连**成一个新记号，常用于生成有前缀的函数名。
            
            ```c
            #include <stdio.h>
            
            #define STR(x) #x
            #define XSTR(x) STR(x)
            #define CAT(a, b) a##b
            
            #define VERSION_MAJOR 3
            #define VERSION_MINOR 14
            
            static int calculate_v2(void) { return 22; }
            
            int main(void)
            {
                puts(STR(hello world));          /* "hello world" */
                puts(XSTR(VERSION_MAJOR));       /* "3"：先展开再字符串化 */
                puts(STR(VERSION_MAJOR));        /* "VERSION_MAJOR" */
            
                printf("%d\n", CAT(calculate_, v2)());
                return 0;
            }
            ```
            
            两级字符串化是标准惯用法：`STR(x)` 直接字符串化参数，得到参数名的字面文本；`XSTR(x)` 先用一层 `STR` 让宏先展开，再字符串化，得到宏的**值**。想打印宏的展开结果必须用 `XSTR`。
            
            `##` 的参数如果展开后为空（参数没传），粘连会得到参数本身那一侧的名字，因此 `##` 常用于生成可选前缀。注意 `##` 的结果必须是一个合法的记号，`CAT(1, 2)` 得到 `12`（一个数字），`CAT(foo, bar)` 得到 `foobar`，但 `CAT(1, +)` 得不到合法记号。
            
            ### 可变参数宏与 __VA_ARGS__
            
            C99 起支持可变参数宏：`...` 部分用 `__VA_ARGS__` 引用。
            
            ```c
            #include <stdio.h>
            #include <stdarg.h>
            
            #define LOGF(fmt, ...) printf("[log] " fmt "\n", __VA_ARGS__)
            
            static void vlogf(const char *fmt, ...)
            {
                va_list ap;
                va_start(ap, fmt);
                vprintf(fmt, ap);
                va_end(ap);
                putchar('\n');
            }
            
            #define SAFE_LOG(fmt, ...) vlogf(fmt __VA_OPT__(,) __VA_ARGS__)
            
            int main(void)
            {
                LOGF("value=%d", 42);
                SAFE_LOG("hello");               /* 没有额外参数 */
                SAFE_LOG("x=%d y=%d", 1, 2);
                return 0;
            }
            ```
            
            问题在于「没有额外参数」时：`LOGF("done")` 展开后是 `printf("[log] " "done" "\n", )`，末尾多一个逗号，C99 下语法错误。历史上 GNU 扩展 `, ##__VA_ARGS__` 会吃掉这个逗号，很多项目至今在用，但它是扩展，`-pedantic` 下会警告。
            
            标准解法是 C23 正式引入的 `__VA_OPT__(内容)`：可变参数为空时整个展开为空，不为空时展开为括号里的内容（包括其中的逗号）。上面的 `SAFE_LOG` 在任何标准编译器上都能正确处理两种情况。
            
            ### #if 家族：条件编译
            
            `#ifdef X` 判断「是否定义过」，`#if defined(X)` 是 `#if` 表达式的一种写法，可以和其他条件组合。经验规则是：
            
            - 只关心「定义没定义」用 `#ifdef`，短小直观。
            - 需要比较值、需要 `#if X > 2` 时用 `#if`，此时 `X` 必须展开为常数表达式。
            - 同时判断多个条件时用 `#if defined(A) && !defined(B)`，避免 `#ifdef` 里写布尔表达式。
            
            `#if X` 在 `X` 未定义时，预处理器把**所有未定义的标识符当成 0**，所以 `#if FEATURE_FLAG` 在未定义时安静地走 `#else`。这很方便，也很危险：拼错了宏名不会报错。用 `#if defined(X) && X` 或依赖 `-Wundef` 能把拼写错误揪出来。
            
            `#if 0 ... #endif` 是最可靠的「注释掉一大段」手法，比 `/* */` 安全得多：
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
            #if 0
                printf("old path\n");
                这一整段都不会进入编译，里面的 /* 注释 */ 也随便写
                printf("old path 2\n");
            #endif
                puts("new path");
                return 0;
            }
            ```
            
            注意：被跳过的行仍要被拆分、识别注释和引号。块注释不嵌套，所以段内如果出现没配对引号的 `/* 注释 */`，注释会一直延续下去；而段里单独的一个 `"` 在跳过分支里也会触发「missing terminating "」警告。要整段屏蔽，先保证注释记号与引号都是成对的。
            
            `#error` 在条件满足时立即中止编译并打印消息，适合在编译期拦截非法配置：
            
            ```c
            #include <stdio.h>
            
            #if !defined(LOG_LEVEL)
            #error "必须定义 LOG_LEVEL（-DLOG_LEVEL=2）"
            #endif
            
            #if LOG_LEVEL < 0 || LOG_LEVEL > 3
            #error "LOG_LEVEL 必须在 0 到 3 之间"
            #endif
            
            int main(void)
            {
                printf("log level = %d\n", LOG_LEVEL);
                return 0;
            }
            ```
            
            编译：`gcc -std=c23 -DLOG_LEVEL=2 error.c`。
            
            ### include guard 与 #pragma once
            
            同一个头文件被两次 `#include`，其中的结构体定义、宏都会重复出现，导致「重复定义」错误。两种防护：
            
            ```h
            #ifndef PROJECT_INCLUDE_GUARD_H
            #define PROJECT_INCLUDE_GUARD_H
            
            #include <stddef.h>
            
            struct config {
                size_t size;
            };
            
            int config_init(struct config *c);
            
            #endif /* PROJECT_INCLUDE_GUARD_H */
            ```
            
            传统 include guard 是标准 C，所有编译器都支持；`#pragma once` 更短、无需想唯一的名字、对符号链接和路径差异的处理更宽容，但它是**非标准**扩展（GCC、Clang、MSVC 都支持）。工程上的共识：新项目用 `#pragma once` 减少样板，需要兼容罕见编译器或严格要求标准一致性的库用 include guard。
            
            ::: note 头文件里放什么
            只放声明：函数原型、类型定义、宏、`extern` 变量声明、`static inline` 函数。不放在头文件里定义非 `static` 的普通变量或函数——它们会被每个包含者重复定义，链接期报重复符号。
            :::
            
            ### 预定义宏：做日志的基础
            
            | 宏或标识符 | 含义 | 是否预处理期可用 |
            | --- | --- | --- |
            | `__FILE__` | 当前文件名（字符串字面量） | 是 |
            | `__LINE__` | 当前行号（整数） | 是 |
            | `__func__` | 当前函数名（静态数组，C99） | 否，是编译器提供的标识符 |
            | `__STDC_VERSION__` | 标准版本，C23 为 `202311L` | 是 |
            | `__DATE__` / `__TIME__` | 编译日期与时间，构建不可复现 | 是 |
            | `__COUNTER__` | 每次展开自增的整数（GCC/Clang 扩展） | 是 |
            
            `__func__` 不是宏，它是编译器在每个函数体内隐式定义的一个 `static const char[]`，因此可以用 `sizeof`、可以取地址，但不能被 `#if` 判断。
            
            把文件、行号、函数名拼起来，就是最轻量的调试日志。关键技巧是可变参数宏里用 `__VA_OPT__` 处理格式串后无参数的情况：
            
            ```c
            #include <stdio.h>
            
            #define DEBUG 1
            
            #if DEBUG
            #define DBG(fmt, ...)                                                  \
                fprintf(stderr, "%s:%d: %s: " fmt "\n",                            \
                        __FILE__, __LINE__, __func__ __VA_OPT__(,) __VA_ARGS__)
            #else
            #define DBG(fmt, ...) ((void)0)
            #endif
            
            static int divide(int a, int b)
            {
                if (b == 0) {
                    DBG("b 为 0，返回默认值");
                    return 0;
                }
                DBG("a=%d b=%d", a, b);
                return a / b;
            }
            
            int main(void)
            {
                printf("%d\n", divide(10, 2));
                printf("%d\n", divide(1, 0));
            #if __STDC_VERSION__ >= 202311L
                puts("C23 或更新");
            #else
                puts("旧标准");
            #endif
                return 0;
            }
            ```
            
            多行宏每一行末尾的反斜杠之后**不能有任何空格**，否则会提前结束宏定义，报出一堆莫名其妙的行号错误。
            
            ### X-Macro：一份列表生成多份代码
            
            同一个错误码列表，通常要在好几处各写一遍：枚举、名称表、消息表、查询函数。改一处漏两处是常态。X-Macro 把列表收敛成一条 `PROJECT_RECORDS(X)` 宏，每个使用点重新定义 `X`、再展开它，列表只维护一份。
            
            ```h
            #ifndef PROJECT_LIST_H
            #define PROJECT_LIST_H
            
            /* 唯一的事实来源：每个 X 展开成一个条目 */
            #define PROJECT_RECORDS(X)                 \
                X(OK, 0, "成功")                       \
                X(EINVAL, 22, "参数无效")              \
                X(ENOMEM, 12, "内存不足")              \
                X(EIO, 5, "I/O 错误")
            
            #endif /* PROJECT_LIST_H */
            ```
            
            ```h
            #ifndef PROJECT_ERRORS_H
            #define PROJECT_ERRORS_H
            
            #include "list.h"
            
            enum err_code {
            #define X(name, value, msg) ERR_##name = value,
                PROJECT_RECORDS(X)
            #undef X
            };
            
            const char *err_name(int code);
            const char *err_msg(int code);
            
            #endif /* PROJECT_ERRORS_H */
            ```
            
            实现侧在每个使用点重新定义 `X`、展开 `PROJECT_RECORDS(X)`，一份列表生成四份代码：
            
            ```c
            #include "errors.h"
            
            #define ERR_COUNT 4
            
            static const char *const names[ERR_COUNT] = {
            #define X(name, value, msg) #name,
                PROJECT_RECORDS(X)
            #undef X
            };
            
            static const char *const messages[ERR_COUNT] = {
            #define X(name, value, msg) msg,
                PROJECT_RECORDS(X)
            #undef X
            };
            
            static const int codes[ERR_COUNT] = {
            #define X(name, value, msg) value,
                PROJECT_RECORDS(X)
            #undef X
            };
            
            static int lookup(int code)
            {
                for (int i = 0; i < ERR_COUNT; i++)
                    if (codes[i] == code)
                        return i;
                return -1;
            }
            
            const char *err_name(int code)
            {
                int i = lookup(code);
                return i >= 0 ? names[i] : "UNKNOWN";
            }
            
            const char *err_msg(int code)
            {
                int i = lookup(code);
                return i >= 0 ? messages[i] : "未知错误";
            }
            ```
            
            一份 `PROJECT_RECORDS(X)` 同时派生出枚举、名称表、消息表、值表四份代码，加一个错误码只需改一行。代价是宏展开后的代码在调试器与 IDE 里不能直接跳转；X-Macro 适合列表稳定、需要多处派生的场合，只生成一处的地方没必要用它。
            
            ### 条件编译处理平台差异
            
            平台差异应该集中在一处头文件里，业务代码只面对统一的接口，而不是满地 `#ifdef`。
            
            ```h
            #ifndef PROJECT_PLATFORM_H
            #define PROJECT_PLATFORM_H
            
            #if defined(_WIN32)
            #  define PATH_SEP '\\'
            #  define PATH_MAX_LEN 260
            #elif defined(__linux__)
            #  define PATH_SEP '/'
            #  define PATH_MAX_LEN 4096
            #else
            #  error "未支持的目标平台"
            #endif
            
            #endif /* PROJECT_PLATFORM_H */
            ```
            
            几条建议：
            
            - 判断宏要用编译器与平台真实定义的：`_WIN32`（Windows，含 64 位）、`__linux__`、`__APPLE__` 与 `__MACH__`、`__ELF__`、`__x86_64__`、`__aarch64__`。
            - `#ifdef _WIN32` 里不要放成段的业务逻辑，只把平台相关的实现拆成 `platform_windows.c` 与 `platform_posix.c`，由 `#if` 在构建系统里选择。
            - 条件编译的组合会成倍增长。超过两三个平台开关时，改用构建系统（CMake 的 `if(WIN32)` 加目标级宏）管理，源码里只保留「调用哪个实现」的最小判断。
            - `#error` 放在 `#else` 里，保证新增平台时编译直接失败，而不是悄悄用到错误实现。
            
            ## 小结
            
            - 预处理器是文本替换器，不是类型检查器；宏展开后的错误行号常指向定义处，调试先用 `gcc -E` 看展开结果。
            - `"..."` 先查当前目录，`<...>` 只查搜索路径；头文件必须自包含。
            - 每个宏参数和整个替换体都要加括号；带副作用的参数只能交给函数；多语句宏用 `do { } while (0)` 包裹。
            - `#` 字符串化、`##` 拼接，打印宏的展开值要用两级 `STR`/`XSTR`；可变参数的逗号问题用 C23 的 `__VA_OPT__` 解决，`##__VA_ARGS__` 是 GNU 扩展。
            - 条件编译优先 `#if defined(X) && X` 避免拼写错误静默为 0；`#if 0` 屏蔽代码、`#error` 拦截非法配置。
            - 头文件用 include guard 或 `#pragma once` 防重复包含，头文件里只放声明。
            - `__FILE__`、`__LINE__` 是预处理期宏，`__func__` 是编译器提供的静态数组；调试日志宏的每行反斜杠后不能有空格。
            - X-Macro 把一份列表派生为枚举、字符串、函数；平台差异集中到头文件或用构建系统，别在业务代码里撒 `#ifdef`。
            
            ## 本关速查
            - 宏在编译之前就已经消失了
            - 小结
            
            > 本关改编自《C 语言学习手册》第 08 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            
            #define BAD_SQUARE(x) x * x
            #define GOOD_SQUARE(x) ((x) * (x))
            #define BAD_DOUBLE(x) x + x
            #define GOOD_DOUBLE(x) ((x) + (x))
            
            int main(void)
            {
                printf("%d\n", BAD_SQUARE(1 + 2));    /* 1 + 2 * 1 + 2 = 5 */
                printf("%d\n", GOOD_SQUARE(1 + 2));   /* 9 */
                printf("%d\n", 2 * BAD_DOUBLE(3));    /* 3 + 3 * 2 = 9 */
                printf("%d\n", 2 * GOOD_DOUBLE(3));   /* 12 */
                return 0;
            }
            """,
            DemoExpected: """
            5
            9
            9
            12
            """,
            DemoSource: "auto:block2",
            Diagram: null,
            Sources:
            [
                new("https://en.cppreference.com/w/c/preprocessor", "cppreference：预处理器", "讲法参考"),
                new("https://gcc.gnu.org/onlinedocs/cpp/", "GCC：C 预处理器手册", "事实核对"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 9,
            Key: "c/09-strings",
            Title: "字符串与字符处理",
            Summary: "C 字符串没有长度、以 \\0 结尾，这是无数 bug 的根源。strlen/strcpy 家族、strtok 陷阱、安全版本与手写实现。",
            BodyMd: """
            > 导读：C 字符串没有长度、以 \0 结尾，这是无数 bug 的根源。strlen/strcpy 家族、strtok 陷阱、安全版本与手写实现。
            
            ![客栈小剧场 · 字符串与字符处理](course/c/09-strings.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            C 没有字符串类型。所谓字符串，只是一段 `char` 数组，外加一个约定：第一个值为 0 的字节（写作 `'\0'`）标记结束。长度不保存在任何地方，想知道多长只能从头扫到 `\0`。几乎所有字符串 bug 都能追到这条约定上：少写一个 `\0`、写越界一个字节、把二进制数据当字符串、把字节数当字符数。
            
            这一章把常用函数逐个拆开讲语义和坑，再给出可以放心用的替代写法。看函数时先问三个问题：它会不会写目标缓冲区、它写到哪个字节为止、它失败时报什么。
            
            ## 字符串的本质
            
            ```c
            #include <stdio.h>
            #include <string.h>
            
            int main(void)
            {
                char s[] = "hello";          /* 6 字节：5 个字符 + '\0' */
                char *p = "hello";           /* 指向只读字符串字面量 */
                char buf[64] = "hi";         /* 64 字节，后面是 62 个 '\0' */
            
                printf("sizeof s = %zu, strlen s = %zu\n",
                       sizeof s, strlen(s)); /* 6, 5 */
                printf("sizeof p = %zu, strlen p = %zu\n",
                       sizeof p, strlen(p)); /* 8, 5：指针大小不是长度 */
                printf("sizeof buf = %zu, strlen buf = %zu\n",
                       sizeof buf, strlen(buf)); /* 64, 2 */
                return 0;
            }
            ```
            
            `sizeof` 是编译期量数组占用的字节数，`strlen` 是运行期扫到 `\0` 为止的字节数。对指针用 `sizeof` 得到一个指针的大小，和内容毫无关系。函数参数里写成 `char s[]` 的数组会退化成指针，`sizeof s` 立刻变成 8（64 位），这是把长度单独传参的原因。
            
            ```bash
            gcc -std=c23 -Wall -Wextra strlen_vs_sizeof.c -o strlen_vs_sizeof
            valgrind -q ./strlen_vs_sizeof
            ```
            
            ::: danger 没有 \0 的「字符串」
            `char buf[4] = {'a','b','c','d'};` 是合法数组但不是字符串，`strlen(buf)` 会一直向后读，直到恰好碰到 0 或越界访问。`strlen` 无法失败，也无法自检：它只能崩溃或返回垃圾值。
            :::
            
            ## 常用函数的语义与陷阱
            
            下表按「会不会写目标缓冲区」分组，记住右侧一列比记住签名更有用。
            
            | 函数 | 语义 | 主要陷阱 |
            | --- | --- | --- |
            | `strlen` | 返回 `\0` 之前的字节数 | 参数字符串必须确实有结尾 |
            | `strcpy` | 把 `src` 连同 `\0` 复制到 `dst` | 不检查目标容量，经典溢出 |
            | `strncpy` | 最多复制 n 字节，不足时补 `\0` | 恰好 n 字节时不以 `\0` 结尾 |
            | `strcat` | 追加到 `dst` 末尾并补 `\0` | 需要自己保证容量，溢出 |
            | `strncat` | 最多追加 n 字节再加 `\0` | n 是追加长度，不含结尾 |
            | `strcmp` | 逐字节比较，返回 `<0`/`0`/`>0` | 不能检查大小写，不看「相等」以外的值 |
            | `strncmp` | 最多比较 n 字节 | n 语义是字节数，不是「前 n 个字符相等」 |
            | `strchr` | 找第一个字符（含 `\0` 可查） | 结果为 `NULL` 时未检查 |
            | `strstr` | 找第一次出现的子串 | 空串 `""` 总是命中开头 |
            | `strtok` | 按分隔符切分，改写原串 | 破坏输入、不可重入 |
            
            ### `strncpy` 不保证结尾
            
            ```c
            #include <stdio.h>
            #include <string.h>
            
            int main(void)
            {
                char a[4];
                char b[8];
            
                strncpy(a, "hello", sizeof a);      /* 只复制 "hell"，无 '\0' */
                printf("a = %.4s\n", a);            /* 只能按长度打印 */
                printf("a is terminated? %s\n",
                       (a[3] == '\0') ? "yes" : "no"); /* no */
            
                strncpy(b, "hi", sizeof b);         /* 剩下的全补 '\0' */
                printf("b = %s (len %zu)\n", b, strlen(b));
                return 0;
            }
            ```
            
            `strncpy` 的设计初衷是填充定长字段（比如早期的目录项），它按字节补 0，因此在源串很短时会写满整个目标，白白浪费带宽。手写「复制字符串并截断」时最常用的写法是 `dst[sizeof dst - 1] = '\0';` 再检查，但最省事的做法是直接换 `snprintf`。
            
            ### `strncat` 的 n 是追加长度
            
            `strncat(dst, src, n)` 复制 `src` 最多 n 个字节，然后**总是**在末尾补一个 `\0`。所以目标缓冲区至少要能容纳 `strlen(dst) + n + 1` 字节。写成 `strncat(dst, src, sizeof dst)` 是经典的错误：边界条件算错一个字节，溢出。
            
            ::: warn 参数顺序很容易写反
            `strncpy(dst, src, n)`、`strncat(dst, src, n)`、`memcpy(dst, src, n)` 都是「目标在前、源在后」。`snprintf(buf, n, fmt, ...)` 的目标同样是第一个参数，但第二参数是容量而非源。混着写时，编译器对 `snprintf` 的参数类型检查能救一部分错误，对 `strncpy` 无能为力。
            :::
            
            ### `strtok` 会改写原串
            
            ```c
            #define _POSIX_C_SOURCE 200809L
            #include <stdio.h>
            #include <string.h>
            
            int main(void)
            {
                char text[] = "a,,b;c";
                char *save = NULL;
            
                /* 连续分隔符视为一个，空字段被跳过 */
                for (char *tok = strtok_r(text, ",;", &save);
                     tok != NULL;
                     tok = strtok_r(NULL, ",;", &save)) {
                    printf("[%s]\n", tok);
                }
                /* 演示 strtok_r 的可重入性：两层循环互不干扰 */
                char row1[] = "x y";
                char row2[] = "1 2 3";
                char *s1 = NULL;
                for (char *r = strtok_r(row1, " ", &s1);
                     r != NULL; r = strtok_r(NULL, " ", &s1)) {
                    char inner[16];
                    snprintf(inner, sizeof inner, "%s", row2);
                    char *s2 = NULL;
                    for (char *c = strtok_r(inner, " ", &s2);
                         c != NULL; c = strtok_r(NULL, " ", &s2)) {
                        printf("%s.%s\n", r, c);
                    }
                }
                return 0;
            }
            ```
            
            `strtok` 按下标把分隔符改写成 `\0`，返回每段的首地址。它把剩余位置记在一个静态变量里，所以两层嵌套循环共用一个切分状态会互相踩踏。POSIX 的 `strtok_r` 让调用方自己提供 `save` 指针，可重入且线程安全。需要"保留空字段"时（例如解析 CSV），`strtok` 家族都不合适，改用 `strchr` 手动切。
            
            ## 手写实现与库版本的差距
            
            ```c
            #include <stddef.h>
            #include <stdint.h>
            #include <string.h>
            
            size_t my_strlen(const char *s)
            {
                const char *p = s;
                while (*p)
                    ++p;
                return (size_t)(p - s);
            }
            
            char *my_strcpy(char *dst, const char *src)
            {
                char *ret = dst;
                while ((*dst++ = *src++) != '\0')
                    ;
                return ret;
            }
            
            /* 只在源与目标不重叠时正确；重叠请用 memmove */
            void *my_memcpy(void *dst, const void *src, size_t n)
            {
                unsigned char *d = dst;
                const unsigned char *s = src;
                size_t word = sizeof(size_t);
            
                /* 先把未对齐的前缀逐字节复制，使 d 按字对齐 */
                while (n > 0 && ((uintptr_t)d % word) != 0) {
                    *d++ = *s++;
                    --n;
                }
                while (n >= word) {
                    memcpy(d, s, word);   /* 对齐后的块，让编译器生成字/向量移动 */
                    d += word;
                    s += word;
                    n -= word;
                }
                while (n-- > 0)
                    *d++ = *s++;
                return dst;
            }
            ```
            
            上面这段是「可读的版本」，不是「最快的版本」。标准库的 `memcpy` 通常用 SIMD 一次搬 16/32 字节、预取缓存行，并且在重叠这种 UB（undefined behavior，未定义行为）上不做任何检查。手写版本在 Linux 上用 `gcc -O2` 编译后有可能被编译器直接识别成对 `memcpy` 的调用；这种「模式识别」反而说明自己写并不划算。
            
            对齐为什么重要：x86 上未对齐的 `uint64_t` 读写能跑但慢一些，某些 ARM 配置上会直接触发总线错误。上面的写法保证 `memcpy` 每次调用时指针都是按 `size_t` 对齐的。
            
            ::: key 什么时候该自己写
            - 想理解语义时：手写一遍。
            - 嵌入式没有 libc 时：手写最小版本。
            - 其他情况一律用标准库：它经过二十年以上的基准测试与平台特殊优化。
            :::
            
            ## 安全替代方案
            
            安全字符串处理的核心不是「换一个安全的函数」，而是「任何写入都必须带上容量，任何返回值都必须检查」。
            
            ```c
            #define _POSIX_C_SOURCE 200809L
            #include <stdarg.h>
            #include <stdbool.h>
            #include <stdio.h>
            #include <string.h>
            
            /* 把 src 复制进 dst（容量 cap，含结尾），截断则返回 false */
            static bool safe_strcpy(char *dst, size_t cap, const char *src)
            {
                if (dst == NULL || src == NULL || cap == 0)
                    return false;
                size_t n = strlen(src);
                size_t copy = (n < cap - 1) ? n : cap - 1;
                memcpy(dst, src, copy);
                dst[copy] = '\0';
                return copy == n;
            }
            
            /* 把多个片段拼进 dst，任何一段放不下就返回 false 并保留已写内容 */
            static bool sane_strcat(char *dst, size_t cap, const char *first, ...)
            {
                size_t used = strlen(dst);
                va_list ap;
                va_start(ap, first);
                for (const char *s = first; s != NULL; s = va_arg(ap, const char *)) {
                    size_t n = strlen(s);
                    if (used + n >= cap) {
                        va_end(ap);
                        dst[used < cap ? used : cap - 1] = '\0';
                        return false;
                    }
                    memcpy(dst + used, s, n + 1);
                    used += n;
                }
                va_end(ap);
                return true;
            }
            
            int main(void)
            {
                char path[16];
                bool ok = safe_strcpy(path, sizeof path, "/usr/local/share/zz");
                printf("ok=%d path=%s (len %zu)\n", ok, path, strlen(path));
            
                char cmd[32] = "run";
                ok = sane_strcat(cmd, sizeof cmd, " --", "verbose", " --out=x", NULL);
                printf("ok=%d cmd=%s\n", ok, cmd);
            
                ok = sane_strcat(cmd, sizeof cmd, " --extra-long-flag=1", NULL);
                printf("ok=%d cmd=%s\n", ok, cmd);
                return 0;
            }
            ```
            
            三个可选项的取舍：
            
            | 方案 | 可用性 | 返回值 | 注意 |
            | --- | --- | --- | --- |
            | `snprintf(buf, cap, "%s", src)` | ISO C89 起全部平台 | 需要的长度（不含 `\0`）或负数 | 返回 `>= cap` 说明被截断 |
            | `strlcpy` / `strlcat` | BSD、glibc 2.38+、musl | 源串长度 | 仍要知道返回值大于容量 |
            | `strcpy_s` / `strcat_s` | C11 Annex K，多数实现缺失 | `errno_t` | 失败时清零目标，可设约束处理函数 |
            
            `snprintf` 的最佳实践是检查返回值：`int n = snprintf(buf, cap, "%s", src); if (n < 0 || (size_t)n >= cap) { /* 截断 */ }`。GCC 15 与 Clang 20 都支持 `-Wformat-truncation` 直接报出有风险的调用。
            
            ## `<ctype.h>` 的字符分类
            
            ```c
            #include <ctype.h>
            #include <stdio.h>
            
            int main(void)
            {
                const char *s = "Hello, World 42!";
                int upper = 0, digit = 0;
            
                for (const unsigned char *p = (const unsigned char *)s; *p; ++p) {
                    upper += isupper(*p) != 0; /* 参数必须转成 unsigned char */
                    digit += isdigit(*p) != 0;
                }
                printf("upper=%d digit=%d\n", upper, digit);
            
                /* 下面的写法在 -1 && 0xFF 之外的值上是 UB */
                printf("%d\n", toupper('a'));
                printf("%d\n", isalpha(EOF));   /* EOF 是合法参数，返回 0 */
                return 0;
            }
            ```
            
            `<ctype.h>` 的每个函数都接收一个「要么是 `unsigned char` 的值，要么是 `EOF`」的 `int`。如果传入的是 `char`（常见平台上 `char` 默认有符号），`0x80` 以上的字节会被当成负数 -128~-1，很多实现用下标查表，直接越界。正确写法就是上面的 `(const unsigned char *)` 转换。
            
            `isdigit` 一类的分类还受 locale 影响：C locale 下只认 ASCII；设置 `setlocale(LC_CTYPE, "")` 后，`isalpha` 可能把当前编码下的其他字母当成字母（glibc 对 UTF-8 locale 的处理有限）。跨语言文本处理不要指望 `<ctype.h>`。
            
            ## 宽字符与 UTF-8
            
            `strlen` 返回的是字节数，UTF-8 的「é」「中」占 2~3 字节，因此 `strlen("中文") == 6` 而不是 2。按字节做 `strlen` 会得到缓冲区大小，按字节截断会切出半个字符（非法序列）。
            
            ```c
            #include <locale.h>
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            #include <uchar.h>
            
            int main(void)
            {
                if (setlocale(LC_ALL, "") == NULL) {
                    puts("setlocale failed");
                    return 1;
                }
                const char *s = "a\u4e2d\U0001F600z";
                printf("bytes=%zu\n", strlen(s));
            
                mbstate_t st = {0};
                size_t count = 0;
                const char *p = s;
                while (*p) {
                    char32_t cp = 0;
                    size_t len = mbrtoc32(&cp, p, MB_CUR_MAX, &st);
                    if (len == (size_t)-1 || len == (size_t)-2) {
                        puts("invalid sequence");
                        break;
                    }
                    if (len == 0)
                        break;
                    ++count;
                    printf("U+%04X len=%zu\n", (unsigned)cp, len);
                    p += len;
                }
                printf("characters=%zu\n", count);
                return 0;
            }
            ```
            
            要点：有状态转换必须用同一个 `mbstate_t` 走完全串；`mbrtoc32` 在 C11 起可用，比 `mbrtowc` 更适合确定 Unicode 码点（`wchar_t` 在 Windows 上是 16 位，`mbrtowc` 要处理代理对）。更常见的工程选择是直接使用「UTF-8 都是 `char`」：把字符串当字节串存储、传输，只在需要按字符定位时临时解码一个码点。
            
            ::: note UTF-8 下如何「按字符截断」
            从截断位置向前回退，跳过所有 `10xxxxxx` 形式的续字节（`((unsigned char)c & 0xC0) == 0x80`），退到第一个非续字节处截断，就能保证不切坏字符。这条规则很多项目有现成实现，不必手写解码器。
            :::
            
            ## 常见漏洞与替代写法
            
            | 危险写法 | 问题 | 替代 |
            | --- | --- | --- |
            | `gets(buf)` | 不限长度，C11 已从标准删除，C23 仍不存在 | `fgets(buf, sizeof buf, stdin)` |
            | `strcpy(dst, src)` | 不检查容量，溢出即 UB | `snprintf` 或 `safe_strcpy` |
            | `sprintf(buf, fmt, ...)` | 不检查容量 | `snprintf` + 返回值检查 |
            | `printf(user_input)` | 格式化字符串漏洞，`%n` 可任意写 | `printf("%s", user_input)` 或 `fputs` |
            | `strcat` 链式拼接 | 每次重扫整个目标，且不检查容量 | 记录当前位置的 `snprintf` 指针推进 |
            | `char *p = "abc"; p[0] = 'x';` | 修改只读字面量，SIGSEGV | 写成 `char a[] = "abc";` |
            
            `sprintf` 的下一个隐患是 `%n`：它把已输出字节数写进 `int*` 参数。只要格式化字符串里混入用户可控内容，攻击者就能用 `%n` 改写栈上的返回地址。
            
            ```bash
            gcc -std=c23 -Wall -Wextra -Wformat=2 -Wformat-security \
                -fstack-protector-strong -D_FORTIFY_SOURCE=3 -O2 \
                parse.c -o parse
            ```
            
            `-Wformat-security` 会对 `printf(variable)` 这类「非字面量格式化串」报警；`_FORTIFY_SOURCE` 让部分 libc 函数在编译期已知容量时插入检查。两者都只是补丁，语义正确要靠写代码时就检查容量。
            
            ## 小结
            
            - C 字符串是「以 `\0` 结尾的字节数组」，长度靠扫描；`sizeof` 给字节容量，`strlen` 给有效长度。
            - `strncpy` 在源串长度 ≥ n 时不补 `\0`；`strncat` 的 n 只算追加部分，目标至少 `strlen(dst) + n + 1`。
            - `strtok` 会改写原串且不可重入，新代码用 `strtok_r`（POSIX 2008）或自己用 `strchr` 切。
            - 手写 `strlen`/`strcpy` 只为理解语义；性能交给标准库，它用了 SIMD 与平台专用指令。
            - 安全替代首选 `snprintf` 并检查返回值；BSD 的 `strlcpy` 与 Annex K 的 `strcpy_s` 按平台决定。
            - `<ctype.h>` 的参数必须是 `unsigned char` 的值或 `EOF`，否则在某些平台上查表越界。
            - UTF-8 下 `strlen` 是字节数不是字符数；按字符截断要先跳过续字节。
            - `gets`、`strcpy`、`sprintf`、`printf(user)` 是四大历史漏洞，逐个换成 `fgets`、`snprintf`、`fputs`。
            
            ## 本关速查
            - - 想理解语义时：手写一遍。
            
            > 本关改编自《C 语言学习手册》第 09 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            #include <string.h>
            
            int main(void)
            {
                char s[] = "hello";          /* 6 字节：5 个字符 + '\0' */
                char *p = "hello";           /* 指向只读字符串字面量 */
                char buf[64] = "hi";         /* 64 字节，后面是 62 个 '\0' */
            
                printf("sizeof s = %zu, strlen s = %zu\n",
                       sizeof s, strlen(s)); /* 6, 5 */
                printf("sizeof p = %zu, strlen p = %zu\n",
                       sizeof p, strlen(p)); /* 8, 5：指针大小不是长度 */
                printf("sizeof buf = %zu, strlen buf = %zu\n",
                       sizeof buf, strlen(buf)); /* 64, 2 */
                return 0;
            }
            """,
            DemoExpected: """
            sizeof s = 6, strlen s = 5
            sizeof p = 8, strlen p = 5
            sizeof buf = 64, strlen buf = 2
            """,
            DemoSource: "auto:block1",
            Diagram: null,
            Sources:
            [
                new("https://en.cppreference.com/w/c/string/byte", "cppreference：字节字符串", "事实核对"),
                new("https://en.cppreference.com/w/c/string/byte/strlen", "cppreference：strlen", "讲法参考"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 10,
            Key: "c/10-io",
            Title: "输入输出与文件",
            Summary: "printf/scanf 的格式化与返回值、缓冲区与刷新、文件读写模式、二进制文件与结构体持久化、错误处理与 ferror。",
            BodyMd: """
            > 导读：printf/scanf 的格式化与返回值、缓冲区与刷新、文件读写模式、二进制文件与结构体持久化、错误处理与 ferror。
            
            ![客栈小剧场 · 输入输出与文件](course/c/10-io.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            写 C 的人几乎都在 `scanf` 上摔过：输入 12 条记录，程序在第 3 条就退出；明明输入了数字，`scanf` 返回 0；`while (!feof(f))` 最后一行被处理两次。这些现象都有确定的机制，和编译器无关。这一章把 `<stdio.h>` 的流模型、格式化细节与错误检测一次讲透。
            
            先记住一条分界线：**文本格式用于给人看与跨程序交换，二进制格式用于同一程序的持久化**。两条路线的取舍完全不同。
            
            ## 流与缓冲
            
            `stdin`、`stdout`、`stderr` 是三个预定义的 `FILE *`（流，stream）。标准只规定三种缓冲方式：全缓冲（写满才落盘）、行缓冲（遇到 `\n` 或缓冲满才写）、无缓冲（每次调用立即写）。默认规则：`stdout` 终止于终端时行缓冲，重定向到文件或管道时全缓冲；`stdin` 同理；`stderr` 始终无缓冲。
            
            实践中必踩的坑：程序崩溃或 `_exit()` 时，全缓冲的 `stdout` 内容丢失，调试输出看起来「少了几行」。
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            
            int main(void)
            {
                char buf[4096];
            
                /* 显式设置：大缓冲，避免频繁系统调用 */
                if (setvbuf(stdout, buf, _IOFBF, sizeof buf) != 0) {
                    perror("setvbuf");
                    return 1;
                }
                fputs("line 1\n", stdout);
                /* printf 之后想立刻看到，需要 fflush */
                fflush(stdout);
            
                /* stderr 无缓冲，日志总能先出现 */
                fputs("error: something\n", stderr);
            
                /* 不要对 stdout 调用 fclose，交给 exit 统一刷新 */
                return 0;
            }
            ```
            
            `setvbuf` 必须在任何读写之前调用一次；缓冲区 `buf` 在流关闭前必须一直有效（用全局数组或静态数组，不要传局部变量）。`fflush(stdout)` 只是把用户态缓冲交给内核，不保证数据真正落盘；真正落盘要 `fsync(fileno(f))`（POSIX）。对输入流调用 `fflush(stdin)` 是标准里未定义的扩展行为，用于「清空输入缓冲区」是错的。
            
            ## `printf` 家族
            
            ```c
            #include <stddef.h>
            #include <stdint.h>
            #include <stdio.h>
            
            int main(void)
            {
                const char *name = "Ada";
                size_t len = sizeof name;
                long big = 1234567890L;
                int tiny = -300;
                double ratio = 0.123456789;
                uint64_t id = UINT64_C(0xDEADBEEFCAFEBABE);
            
                printf("[%s] %3d %-6.2f %08.3f\n", name, big, ratio, ratio);
                printf("%zu %ld %hhd %lld\n", len, big, tiny, 1234567890123LL);
                printf("id=0x%016llx\n", (unsigned long long)id);
                printf("ptr=%p\n", (void *)&id);
                printf("sq=%#010x\n", 0x3A5u);
                return 0;
            }
            ```
            
            常用长度修饰符对应表：
            
            | 你想打印 | 正确写法 | 常见错误 |
            | --- | --- | --- |
            | `size_t` | `%zu` | `%u`、`%d`（丢弃高位或 UB） |
            | `long` / `unsigned long` | `%ld` / `%lu` | `%d` |
            | `long long` | `%lld` | `%ld` 在 Windows 上刚好同宽，换平台就错 |
            | 显式宽度整数 | `%` `PRId64` / `PRIu32` | 硬编码 `%lld` |
            | `signed char` 当整数打 | `%hhd` 配合实际传 `int` 时会被截断 | 直接传 `signed char` 提升为 `int` 后 `%hhd` 会截断再次提升 |
            | `char` 型数组的 `\0` 结尾串 | `%s` | 传了非 `\0` 结尾的缓冲区 |
            | `long double` | `%Lf` | 用 `%f`（参数类型不匹配是 UB） |
            | 任意指针 | `%p`，参数为 `(void *)` | 传 `int *`（多数实现容忍但不符合要求） |
            
            必查的一项：`printf` 返回本次写入的字符数，出错时为负值。写文件的关键数据时不要忽略它；`snprintf` 截断时返回「本应写下的长度」，比容量大并不等于错误，但它意味着内容不完整。
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            static int write_all(const char *path, const char *text)
            {
                FILE *f = fopen(path, "w");
                if (f == NULL) {
                    perror(path);
                    return -1;
                }
                int n = fprintf(f, "%s", text);
                if (n < 0 || ferror(f)) {
                    perror("fprintf");
                    fclose(f);
                    return -1;
                }
                /* 关闭时也可能出错（缓冲区回写失败），必须检查 */
                if (fclose(f) != 0) {
                    perror("fclose");
                    return -1;
                }
                return n;
            }
            
            int main(void)
            {
                int r = write_all("out.txt", "hello\n");
                printf("wrote %d bytes\n", r);
                return 0;
            }
            ```
            
            ::: danger 绝不把外部字符串当格式化串
            `printf(user_input)` 让用户可以用 `%x` 读栈、用 `%n` 写内存，是 CWE-134 格式化字符串漏洞的典型形态。改用 `fputs(s, stdout)` 或 `printf("%s", s)`；所有 GCC/Clang 项目都应打开 `-Wformat -Wformat-security`。
            :::
            
            C23 给 `printf` 补了一批格式：`%b` 输出二进制、`%B` 输出大写的二进制形式，`%wN`/`%wfN` 按指定位宽输出整数。`%b` 在 GCC 15 与 Clang 20 上可直接用；其他 C23 格式与 `%n` 改造在这些实现上的覆盖并不一致，跨平台代码需要先用 `-Wformat` 验证。
            
            ## `scanf` 家族的陷阱
            
            `scanf` 返回的是「成功赋值的转换项数」，不是 0/1。`scanf("%d %d", &a, &b)` 读到 `3 x` 时返回 1：`a` 已赋值，`b` 没动。循环条件写成 `while (scanf(...))` 会对返回 0 的情况死循环（匹配失败不算成功也不算 EOF，坏字符留在输入里，下次再失败）。
            
            ```c
            #define _POSIX_C_SOURCE 200809L
            #include <errno.h>
            #include <limits.h>
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            /* 读一行并解析整数；返回 0 成功，-1 失败，1 表示 EOF */
            static int read_int(const char *prompt, long long *out)
            {
                char line[128];
                if (prompt != NULL)
                    fputs(prompt, stdout);
                if (fgets(line, sizeof line, stdin) == NULL) {
                    clearerr(stdin);
                    return 1;
                }
                errno = 0;
                char *end = NULL;
                long long v = strtoll(line, &end, 10);
                if (end == line || (*end != '\n' && *end != '\0') || errno == ERANGE)
                    return -1;
                if (v < INT_MIN || v > INT_MAX)
                    return -1;
                *out = v;
                return 0;
            }
            
            int main(void)
            {
                long long x = 0;
                int rc = read_int("number> ", &x);
                if (rc == 0)
                    printf("got %lld\n", x);
                else if (rc == 1)
                    puts("eof");
                else
                    puts("invalid");
                return 0;
            }
            ```
            
            `%s` 不限制长度，`char buf[8]; scanf("%s", buf);` 输入 100 个字符就溢出；宽度必须显式写 `%7s`。`%d` 遇到换行会跳过空白，但输入 `12abc` 时只消费 `12`，`abc` 留在缓冲区里，后续 `fgets` 立刻读到它。`scanf("%d")` 与 `fgets` 混用的标准解法：**输入统一走 `fgets`，解析自己用 `strtol`**（或 `sscanf` 对已读出的整行做解析，并在返回值上做同样细致的检查）。
            
            ## 文件操作
            
            ```c
            #include <errno.h>
            #include <stdio.h>
            #include <string.h>
            
            static void try_open(const char *path, const char *mode)
            {
                FILE *f = fopen(path, mode);
                if (f == NULL) {
                    printf("%-6s %-10s -> %s\n", mode, path, strerror(errno));
                    return;
                }
                printf("%-6s %-10s -> ok\n", mode, path);
                fclose(f);
            }
            
            int main(void)
            {
                try_open("data_new.txt", "r");   /* 不存在：ENOENT */
                try_open("data_new.txt", "w");   /* 创建并清空 */
                try_open("data_new.txt", "a");   /* 创建并追加 */
                try_open("data_new.txt", "r+");  /* 存在才成功 */
                try_open("data_new.txt", "rb");  /* 二进制读 */
                /* C23 新增：独占创建，已存在则失败 */
                try_open("data_new.txt", "wx");
                return 0;
            }
            ```
            
            | 模式 | 读 | 写 | 已存在时 | 不存在时 |
            | --- | --- | --- | --- | --- |
            | `r` | 是 | 否 | 从头读 | 失败 |
            | `w` | 否 | 是 | 清空 | 创建 |
            | `a` | 否 | 追加 | 写到末尾 | 创建 |
            | `r+` | 是 | 是 | 不清空 | 失败 |
            | `w+` | 是 | 是 | 清空 | 创建 |
            | `a+` | 是 | 是 | 追加 | 创建 |
            | `rb` / `wb` / `ab` | 同上，关闭换行转换 | | | |
            
            Windows 上文本模式的 `\n` 与 `\r\n` 互转、`0x1A`（Ctrl-Z）被当作 EOF；Linux 上文本模式与二进制模式没有区别。**跨平台写二进制文件一律加 `b`**，否则文件大小会对不上，结构体存取直接错位。
            
            ### 定长读写与逐行读写
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            struct blob {
                unsigned char magic[4];
                unsigned int n;
                short samples[4];
            };
            
            int main(void)
            {
                struct blob b = {.magic = {'B', 'L', 'O', 'B'},
                                 .n = 4,
                                 .samples = {1, -2, 3, -4}};
                FILE *f = fopen("blob.bin", "wb");
                if (f == NULL) {
                    perror("fopen");
                    return 1;
                }
                size_t written = fwrite(&b, sizeof b, 1, f);
                if (written != 1 || fclose(f) != 0) {
                    perror("write");
                    return 1;
                }
            
                struct blob r;
                f = fopen("blob.bin", "rb");
                if (f == NULL) {
                    perror("fopen");
                    return 1;
                }
                size_t got = fread(&r, sizeof r, 1, f);
                fclose(f);
                if (got != 1) {
                    puts("short read");
                    return 1;
                }
                /* 一定要自己产生结尾 '\0'，fgets 不负责加 */
                char magic[5];
                memcpy(magic, r.magic, 4);
                magic[4] = '\0';
                printf("magic=%s n=%u s0=%d\n", magic, r.n, r.samples[0]);
                return 0;
            }
            ```
            
            `fread`/`fwrite` 的返回值是成功处理的「元素个数」，不是字节数。`fwrite(&b, sizeof b, 1, f)` 返回 1 或者 0；`fwrite(b.samples, sizeof b.samples[0], 4, f)` 返回 0~4。短读/短写必须当错误处理：`fwrite < 元素数` 几乎总是磁盘满或权限问题。
            
            ### 定位函数
            
            `fseek(f, offset, SEEK_SET/SEEK_CUR/SEEK_END)`、`ftell`、`rewind`（清错误标志并回到开头）。文本模式下 `ftell` 的返回值只保证能被 `fseek` 接受，不保证是字节偏移；想拿到可靠字节偏移，打开文件时用 `"rb"`。大文件（>2GB）用 `fseeko`/`ftello`（POSIX 2008，需 `_POSIX_C_SOURCE 200809L`）。
            
            ## 结构体的二进制持久化
            
            直接 `fwrite` 整个结构体只适合「本机、同编译器、同版本」的场景：字节序不同、对齐填充字节不定、`enum` 宽度不同、版本升级加字段都会让它失效。
            
            ```c
            #include <stdint.h>
            #include <stdio.h>
            #include <string.h>
            
            #define REC_MAGIC 0x52454331u /* "REC1" */
            #define REC_VERSION 2
            
            struct record {
                uint32_t id;
                uint32_t score;
                char name[16];
            };
            
            /* 只序列化字段，显式按小端写入，写入版本与魔数 */
            static int record_write(FILE *f, const struct record *r)
            {
                enum { OFF_NAME = 4 + 4 + 4, REC_SIZE = OFF_NAME + 16 };
                uint8_t buf[REC_SIZE];
                size_t off = 0;
                uint32_t hdr[3] = {REC_MAGIC, REC_VERSION, r->id};
                for (size_t i = 0; i < 3; ++i) {
                    for (int k = 0; k < 4; ++k)
                        buf[off++] = (uint8_t)(hdr[i] >> (8 * k));
                }
                for (int k = 0; k < 4; ++k)
                    buf[off++] = (uint8_t)(r->score >> (8 * k));
                memset(buf + off, 0, 16);
                size_t n = strnlen(r->name, sizeof r->name);
                memcpy(buf + off, r->name, n);
                off += 16;
                return fwrite(buf, 1, off, f) == off ? 0 : -1;
            }
            
            /* 读回并校验魔数、版本；不认识的东西必须拒绝而不是猜 */
            static int record_read(FILE *f, struct record *r)
            {
                enum { OFF_SCORE = 4 + 4 + 4, OFF_NAME = OFF_SCORE + 4,
                       REC_SIZE = OFF_NAME + 16 };
                uint8_t buf[REC_SIZE];
                if (fread(buf, 1, sizeof buf, f) != sizeof buf)
                    return -1;
                uint32_t hdr[3];
                for (size_t i = 0; i < 3; ++i) {
                    hdr[i] = 0;
                    for (int k = 3; k >= 0; --k)
                        hdr[i] = (hdr[i] << 8) | buf[i * 4 + (size_t)k];
                }
                if (hdr[0] != REC_MAGIC || hdr[1] != REC_VERSION)
                    return -1;
                r->id = hdr[2];
                r->score = 0;
                for (int k = 3; k >= 0; --k)
                    r->score = (r->score << 8) | buf[OFF_SCORE + (size_t)k];
                memcpy(r->name, buf + OFF_NAME, 16);
                r->name[15] = '\0';
                return 0;
            }
            
            int main(void)
            {
                struct record w = {.id = 7, .score = 980, .name = "lin"};
                FILE *f = fopen("record.bin", "wb");
                if (f == NULL)
                    return 1;
                if (record_write(f, &w) != 0) {
                    fclose(f);
                    return 1;
                }
                fclose(f);
            
                struct record r;
                f = fopen("record.bin", "rb");
                if (f == NULL)
                    return 1;
                int rc = record_read(f, &r);
                fclose(f);
                printf("rc=%d id=%u score=%u name=%s\n", rc, r.id, r.score, r.name);
                return 0;
            }
            ```
            
            等价写法可用 `htonl`/`ntohl`（POSIX）。工程里更常见的是选一个现成的格式：JSON（人可读，但浮点往返与精度要注意）、MessagePack、Protocol Buffers（schema 演进有官方规则）。自定义二进制格式至少要带魔数、版本号与长度字段。
            
            ## 错误处理与循环写法
            
            ```c
            #include <errno.h>
            #include <stdio.h>
            #include <string.h>
            
            #define CHUNK 4096
            
            int copy_file(const char *src, const char *dst)
            {
                FILE *in = fopen(src, "rb");
                if (in == NULL) {
                    fprintf(stderr, "open %s: %s\n", src, strerror(errno));
                    return -1;
                }
                FILE *out = fopen(dst, "wb");
                if (out == NULL) {
                    fprintf(stderr, "open %s: %s\n", dst, strerror(errno));
                    fclose(in);
                    return -1;
                }
            
                static unsigned char buf[CHUNK];
                size_t n;
                /* 正确写法：以 fread 的返回值为准 */
                while ((n = fread(buf, 1, sizeof buf, in)) > 0) {
                    if (fwrite(buf, 1, n, out) != n) {
                        fprintf(stderr, "write %s: %s\n", dst, strerror(errno));
                        fclose(in);
                        fclose(out);
                        return -1;
                    }
                }
                /* 循环结束后区分：正常的 EOF 还是读错误 */
                int rc = 0;
                if (ferror(in)) {
                    fprintf(stderr, "read %s: %s\n", src, strerror(errno));
                    rc = -1;
                }
                if (fclose(in) != 0 && rc == 0) {
                    rc = -1;
                }
                if (fclose(out) != 0 && rc == 0) {
                    fprintf(stderr, "close %s failed\n", dst);
                    rc = -1;
                }
                return rc;
            }
            
            int main(int argc, char **argv)
            {
                if (argc != 3) {
                    fprintf(stderr, "usage: %s SRC DST\n", argv[0]);
                    return 2;
                }
                return copy_file(argv[1], argv[2]) == 0 ? 0 : 1;
            }
            ```
            
            ::: warn `while (!feof(f))` 为什么错
            `feof` 只在一次读取**已经失败并碰到结尾之后**才返回真。按它的判断写法，循环体总会多执行一次，处理一份重复或未初始化的数据。判断依据永远是读取函数的返回值：`fread` 返回小于请求数、`fgets` 返回 `NULL` 才算到底。之后再用 `feof`/`ferror` 区分「读完」与「出错」。
            :::
            
            `errno` 只在函数失败后才需要看，且被任何一次失败的库调用覆盖。正确用法：调用前清 `errno = 0`，调用后立刻 `switch (errno)` 或 `strerror(errno)`。`perror` 会直接打印形如 `fopen: No such file or directory` 的一行。
            
            ## 大文件与逐行处理
            
            ```c
            #define _POSIX_C_SOURCE 200809L
            #include <stdio.h>
            #include <stdlib.h>
            
            int main(int argc, char **argv)
            {
                if (argc != 2)
                    return 2;
                FILE *f = fopen(argv[1], "r");
                if (f == NULL) {
                    perror(argv[1]);
                    return 1;
                }
                char *line = NULL;
                size_t cap = 0;
                ssize_t len;
                unsigned long lines = 0, max = 0, total = 0;
            
                while ((len = getline(&line, &cap, f)) != -1) {
                    ++lines;
                    total += (unsigned long)len;
                    if ((unsigned long)len > max)
                        max = (unsigned long)len;
                }
                if (ferror(f))
                    perror("read");
                free(line);
                fclose(f);
                printf("%lu lines, %lu bytes, longest %lu\n", lines, total, max);
                return 0;
            }
            ```
            
            `getline` 会自动 `realloc` 缓冲区，没有长度上限，比 `fgets` 更适合处理超长行；缺点是分配不失败时的性能不如固定缓冲区。数 GB 的日志用 `mmap` + 手动扫描 `\n` 或分块 `fread` 更快，但要注意换行可能跨块（在块边界保留残行）以及 UTF-8 的 BOM。
            
            ::: note 性能取舍
            - 逐行 `fprintf` 每行一次格式化 + 缓冲拷贝，最快换 `fputs` 或直接 `fwrite` 拼好的字符串。
            - 批量 `fwrite` 大块数据比小块多次调用快一个数量级。
            - 程序输出被管道接走时 `stdout` 变全缓冲，`printf` 的可见性延迟会误导调试，`setvbuf` 或 `fflush` 可解。
            - 缓冲只减少系统调用，不减少拷贝；要真正省掉一次拷贝，用第 15 章的 `mmap`。
            :::
            
            ## 小结
            
            - `stdout` 到终端行缓冲、到文件全缓冲；崩溃丢输出是因为没 `fflush`，`stderr` 总是无缓冲且适合日志。
            - 长度修饰符必须与实参类型精确匹配：`%zu` 配 `size_t`、`%ld` 配 `long`、`%Lf` 配 `long double`。
            - `printf` 返回写入字符数，负值表示失败；写文件时同时检查 `fprintf` 与 `fclose`。
            - C23 引入 `%b`、`%wN` 系列格式，GCC 15 / Clang 20 上写代码前先用 `-Wformat` 确认支持情况。
            - `scanf` 返回成功项数，`%s` 必须带宽度；输入解析统一用 `fgets` + `strtol`。
            - 二进制持久化加 `b` 模式，带魔数与版本号，按字段序列化且固定字节序，绝不 `fwrite` 裸结构体。
            - 读循环以 `fread`/`fgets` 返回值为准，`feof`/`ferror` 只在循环结束后区分原因。
            - 大文件逐行处理用 `getline`（POSIX），需要最高吞吐时用 `fread` 分块或 `mmap`。
            
            ## 本关速查
            - 流与缓冲
            - `printf` 家族
            - `scanf` 家族的陷阱
            - 文件操作
            
            > 本关改编自《C 语言学习手册》第 10 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            #include <stdlib.h>
            
            int main(void)
            {
                char buf[4096];
            
                /* 显式设置：大缓冲，避免频繁系统调用 */
                if (setvbuf(stdout, buf, _IOFBF, sizeof buf) != 0) {
                    perror("setvbuf");
                    return 1;
                }
                fputs("line 1\n", stdout);
                /* printf 之后想立刻看到，需要 fflush */
                fflush(stdout);
            
                /* stderr 无缓冲，日志总能先出现 */
                fputs("error: something\n", stderr);
            
                /* 不要对 stdout 调用 fclose，交给 exit 统一刷新 */
                return 0;
            }
            """,
            DemoExpected: "line 1",
            DemoSource: "auto:block1",
            Diagram: null,
            Sources:
            [
                new("https://en.cppreference.com/w/c/io", "cppreference：C I/O", "讲法参考"),
                new("https://en.cppreference.com/w/c/io/fopen", "cppreference：fopen", "事实核对"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 11,
            Key: "c/11-stdlib",
            Title: "stdlib 与通用工具",
            Summary: "动态分配、qsort/bsearch、atoi 家族与 strtol、rand 的正确用法，以及标准库之外最常用的第三方单头文件库。",
            BodyMd: """
            > 导读：动态分配、qsort/bsearch、atoi 家族与 strtol、rand 的正确用法，以及标准库之外最常用的第三方单头文件库。
            
            ![客栈小剧场 · stdlib 与通用工具](course/c/11-stdlib.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            标准库最容易被低估的部分是 `<stdlib.h>`。它只有二十来个函数，却同时管着内存分配、字符串与数字互转、随机数、排序查找、环境变量和进程退出。出错率最高的三处也在这里：`atoi` 无法报告错误、`qsort` 的比较函数用减法溢出、`rand()` 在不同平台上产生完全不同的序列。
            
            这一章按「转换 → 排序查找 → 随机数 → 环境退出 → 外部工具」的顺序走一遍，每个函数给出推荐写法而不是签名复述。
            
            ## `<stdlib.h>` 全貌
            
            | 分组 | 函数 | 常见误用 |
            | --- | --- | --- |
            | 内存 | `malloc`/`calloc`/`realloc`/`free`/`aligned_alloc` | `realloc` 失败时丢失原指针 |
            | 转换 | `atoi`/`atol`/`strtol`/`strtoul`/`strtoll`/`strtod`/`strtof` | 用 `atoi` 处理用户输入 |
            | 随机 | `rand`/`srand`/`RAND_MAX` | 用 `rand() % n` 得到均匀分布 |
            | 排序查找 | `qsort`/`bsearch` | 比较函数返回相减结果 |
            | 环境 | `getenv`/`setenv`/`putenv`/`system` | 把 `getenv` 结果当持久存储 |
            | 进程 | `exit`/`_Exit`/`quick_exit`/`abort`/`atexit`/`at_quick_exit` | 在 `atexit` 里再调用 `exit` |
            | 其他 | `abs`/`labs`/`llabs`/`div`/`ldiv`/`mblen`/`mbtowc`/`wctomb` | 对 `INT_MIN` 取 `abs` |
            
            ::: note `realloc` 的正确姿势
            `p = realloc(p, n)` 在失败时把 `p` 覆盖成 `NULL`，原内存从此无法释放。正确写法：`void *q = realloc(p, n); if (q == NULL) { /* 处理错误，p 仍有效 */ } p = q;`。此外 `realloc(p, 0)` 的行为由实现定义，释放内存请明确调用 `free`。
            :::
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            /* 按容量倍增地动态追加整数；失败时保留原数组 */
            struct ints {
                int *data;
                size_t len;
                size_t cap;
            };
            
            static int ints_push(struct ints *a, int v)
            {
                if (a->len == a->cap) {
                    size_t cap = a->cap ? a->cap * 2 : 8;
                    int *q = realloc(a->data, cap * sizeof *q);
                    if (q == NULL)
                        return -1;          /* a->data 仍指向旧块，可继续使用 */
                    a->data = q;
                    a->cap = cap;
                }
                a->data[a->len++] = v;
                return 0;
            }
            
            int main(void)
            {
                struct ints a = {0};
                for (int i = 0; i < 20; ++i) {
                    if (ints_push(&a, i * i) != 0) {
                        fprintf(stderr, "out of memory at %d\n", i);
                        free(a.data);
                        return 1;
                    }
                }
                printf("len=%zu cap=%zu last=%d\n", a.len, a.cap, a.data[a.len - 1]);
                free(a.data);
                return 0;
            }
            ```
            
            ## `qsort` 与 `bsearch`
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            static int cmp_int_asc(const void *a, const void *b)
            {
                int x, y;
                memcpy(&x, a, sizeof x); /* 避免类型双关别名问题 */
                memcpy(&y, b, sizeof y);
                return (x > y) - (x < y); /* 只返回 -1/0/1 */
            }
            
            int main(void)
            {
                int v[] = {5, -3, 9, 0, 2, 7};
                size_t n = sizeof v / sizeof v[0];
            
                qsort(v, n, sizeof v[0], cmp_int_asc);
                for (size_t i = 0; i < n; ++i)
                    printf("%d%c", v[i], i + 1 == n ? '\n' : ' ');
            
                int key = 7;
                int *hit = bsearch(&key, v, n, sizeof v[0], cmp_int_asc);
                printf("found %d at index %td\n", key, hit ? hit - v : (ptrdiff_t)-1);
                return 0;
            }
            ```
            
            比较函数的约定：返回负数表示 `a < b`、0 表示等价、正数表示 `a > b`。写成 `return a->x - b->x;` 对 `int` 是溢出陷阱（严格来说有符号溢出是 UB，实践中会排错序），对 `double` 是隐式截断（`0.3 - 0.2` 转成 `int` 变成 0）。`(a > b) - (a < b)` 是通用安全写法。
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            struct person {
                const char *name;
                unsigned char age;
                double score;
            };
            
            static int cmp_age(const void *pa, const void *pb)
            {
                const struct person *a = pa;
                const struct person *b = pb;
                return (a->age > b->age) - (a->age < b->age);
            }
            
            static int cmp_score_desc(const void *pa, const void *pb)
            {
                const struct person *a = pa;
                const struct person *b = pb;
                return (a->score < b->score) - (a->score > b->score);
            }
            
            /* 多关键字：先按年龄升序，年龄相同按名字 */
            static int cmp_multi(const void *pa, const void *pb)
            {
                const struct person *a = pa;
                const struct person *b = pb;
                if (a->age != b->age)
                    return (a->age > b->age) - (a->age < b->age);
                return strcmp(a->name, b->name);
            }
            
            int main(void)
            {
                struct person ps[] = {
                    {"kai", 31, 88.5},
                    {"lin", 24, 92.0},
                    {"ada", 31, 77.25},
                    {"bob", 24, 60.0},
                };
                size_t n = sizeof ps / sizeof ps[0];
            
                qsort(ps, n, sizeof ps[0], cmp_multi);
                for (size_t i = 0; i < n; ++i)
                    printf("%-4s %3u %5.1f\n", ps[i].name, ps[i].age, ps[i].score);
            
                struct person probe = {"lin", 24, 0};
                struct person *p = bsearch(&probe, ps, n, sizeof ps[0], cmp_multi);
                printf("lookup lin: %s\n", p ? p->name : "miss");
                (void)cmp_age;
                (void)cmp_score_desc;
                return 0;
            }
            ```
            
            `bsearch` 要求数组已按同一个比较函数排序；比较函数只应比较排序键，不能读随机字段。`qsort` 不保证稳定，「年龄相同按输入顺序」的需求要靠加一个序号字段做次关键字，或者改用 `mergesort`（BSD 扩展，稳定）。
            
            性能取舍：`qsort` 是泛型接口，每次比较都要一次函数调用，结构体元素则被 memcpy 搬迁，常数因子不小。元素数超过几十万、且对性能敏感时，可以：
            
            - 数组里放指针而不是大结构体，比较时只解引用；
            - 整数/浮点排序直接手写 introsort 或使用 `qsort_r`（glibc 的 `_GNU_SOURCE` 版本或 C23 的 `qsort_r`，参数顺序在两者间不同，注意区分）；
            - 用 `bsearch` 之外的方式查找时（例如构造哈希表），注意 `bsearch` 未命中返回 `NULL`，与 `strcmp` 的 0 是两种「无」。
            
            ## 字符串转数字
            
            `atoi` 无法告诉你「没转换任何字符」「值溢出」「后面还有垃圾」。标准规定溢出行为未定义，glibc 与 musl 的实际结果还不一样。
            
            ```c
            #include <errno.h>
            #include <inttypes.h>
            #include <limits.h>
            #include <stdio.h>
            #include <stdlib.h>
            
            /* 把整串解析成 long；成功返回 0 */
            static int parse_long(const char *s, long *out)
            {
                if (s == NULL || *s == '\0')
                    return -1;
                errno = 0;
                char *end = NULL;
                long v = strtol(s, &end, 10);
                if (errno == ERANGE)
                    return -1;   /* 超出 LONG_MIN..LONG_MAX */
                if (end == s || *end != '\0')
                    return -1;   /* 没数字，或后面有残留 */
                *out = v;
                return 0;
            }
            
            /* 解析带进制的无符号数，如 "0xff" 用 base=0 自动识别 */
            static int parse_u32(const char *s, uint32_t *out)
            {
                errno = 0;
                char *end = NULL;
                unsigned long long v = strtoull(s, &end, 0);
                if (errno == ERANGE || v > UINT32_MAX)
                    return -1;
                if (end == s || *end != '\0')
                    return -1;
                *out = (uint32_t)v;
                return 0;
            }
            
            int main(void)
            {
                const char *inputs[] = {"42", "-7", "12abc", " 42 ", "0xff", NULL};
                for (int i = 0; inputs[i] != NULL; ++i) {
                    long v = 0;
                    int rc = parse_long(inputs[i], &v);
                    printf("strtol(%-8s) rc=%2d v=%ld\n", inputs[i], rc, v);
                }
            
                for (int i = 0; inputs[i] != NULL; ++i) {
                    uint32_t u = 0;
                    int rc = parse_u32(inputs[i], &u);
                    printf("u32   (%-8s) rc=%2d v=0x%" PRIx32 "\n", inputs[i], rc, u);
                }
                return 0;
            }
            ```
            
            推荐写法要点：`errno = 0` → 调用 → 检查 `ERANGE` → 检查 `end` 是否前移、是否停在 `'\0'` → 检查范围。`strtoul("-1", ...)` 会静默回绕成极大值，负号也会被接受，解析无符号数时要在第一位自己拒绝 `'-'`。`strtod` 同理，另外要留意 `NAN`、`INF`、hex float（`0x1p3`）在部分实现上会被接受。
            
            ## 数字转字符串
            
            ```c
            #include <float.h>
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            int main(void)
            {
                char buf[32];
                int n = snprintf(buf, sizeof buf, "%d", 12345);
                printf("%s (need %d)\n", buf, n);
            
                /* 浮点：%.17g 能往返 double，%.9g 能往返 float */
                double d = 0.1 + 0.2;
                snprintf(buf, sizeof buf, "%.17g", d);
                printf("round-trip: %s -> %d\n", buf, strtod(buf, NULL) == d);
                snprintf(buf, sizeof buf, "%.2f", d);
                printf("display: %s\n", buf);
            
                /* 十六进制、八进制；二进制用 C23 新增的 %b，自己补 0b 前缀，
                   因为部分 libc 尚未实现 %#b 的前缀规则 */
                snprintf(buf, sizeof buf, "%#x %#o 0b%b", 255u, 255u, 255u);
                printf("%s\n", buf);
                return 0;
            }
            ```
            
            `itoa` 不是标准函数（glibc 未提供，MSVC 有 `_itoa`），别在跨平台代码里用它。科学计数法与最简输出的取舍：`%g` 会在有效数字少时切到指数形式，`%f` 永远不用指数。需要 JSON 或配置输出时用 `%.17g` 保精度最好；展示给用户看用 `%.2f` 或 `%g`。
            
            ## 随机数与安全随机
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            #include <time.h>
            
            int main(void)
            {
                /* 只适合玩具：质量差、周期短、可预测 */
                srand((unsigned)time(NULL) ^ (unsigned)clock());
                for (int i = 0; i < 5; ++i)
                    printf("%d ", 1 + rand() % 6);   /* 低位的偏差更明显 */
                putchar('\n');
            
                /* 均匀分布的正确做法：拒绝采样，去掉不完整区段 */
                const unsigned range = 6;
                unsigned limit = RAND_MAX - (unsigned)(RAND_MAX % range + 1) % range;
                unsigned r;
                do {
                    r = (unsigned)rand();
                } while (r > limit);
                printf("unbiased: %u\n", r % range + 1);
                return 0;
            }
            ```
            
            `rand()` 的实现由标准库决定：glibc 用 32 位 LCG（linear congruential generator，线性同余发生器）的 rand_r 变体，MSVC 只用 16 位状态，两者序列完全不同、都不能跨平台复现。**不要用它生成密码、令牌、加密密钥或任何需要不可预测性的值**——同一秒内的 `srand` 种子可以被暴力枚举。
            
            C23 把两个通用头文件纳入标准：`<stdbit.h>` 提供 `stdc_count_ones`、`stdc_bit_width`、`stdc_bit_floor`、`stdc_leading_zeros` 等按位操作；`<stdckdint.h>` 提供 `ckd_add`/`ckd_sub`/`ckd_mul`，溢出时返回非 0 而不是产生 UB。两者都写成宏形式，实现可由编译器内建指令直接生成（GCC 15 与 Clang 20 均已支持 `stdckdint.h`，`stdbit.h` 视 libc 版本而定，使用前先 `#if __has_include(<stdbit.h>)` 探测）。
            
            安全随机数用平台接口：Linux 用 `getrandom(2)` 或读 `/dev/urandom`；BSD/macOS 用 `arc4random_buf`；Windows 用 `BCryptGenRandom`（POSIX 与 Windows 见第 15 章）。
            
            ::: danger 随机数与安全
            `rand() % n` 的分布偏差、`srand(time(NULL))` 的可预测性，在任何涉及令牌、会话、抽奖金额的场景都是可被利用的漏洞。安全相关一律用系统熵源，并且不要自己实现随机数发生器。
            :::
            
            ## 环境与退出
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            static void on_exit_log(void)
            {
                fputs("cleanup: atexit handler\n", stdout);
            }
            
            int main(int argc, char **argv)
            {
                /* argv[0] 是程序名，argv[argc] 一定是 NULL */
                for (int i = 0; i < argc; ++i)
                    printf("argv[%d] = %s\n", i, argv[i] ? argv[i] : "(null)");
            
                if (atexit(on_exit_log) != 0) {
                    fputs("atexit failed\n", stderr);
                    return EXIT_FAILURE;
                }
            
                const char *home = getenv("HOME");
                if (home == NULL)
                    home = getenv("USERPROFILE"); /* Windows */
                printf("home = %s\n", home ? home : "(unset)");
            
                if (argc > 1 && strcmp(argv[1], "fail") == 0)
                    exit(EXIT_FAILURE);
                return EXIT_SUCCESS;
            }
            ```
            
            几个确定性规则：
            
            - `exit` 依次：运行 `atexit` 处理器（后注册先运行）、刷新关闭所有流、返回 `status`；`_Exit` 与 `quick_exit` 跳过部分或全部清理，`abort` 直接 `SIGABRT` 且不刷新。
            - `EXIT_SUCCESS` 与 `EXIT_FAILURE` 是唯一可移植的退出码；想让 linux 工具链认识「退出码 2 = 用法错误」之类的约定，可以自己定义，但不要再依赖它们跨平台。
            - `getenv` 返回的指针可能在下一次 `getenv`/`putenv`/`setenv` 后失效，需要保存时 `strdup` 一份。`putenv` 与 `setenv` 是否线程安全由实现决定，glibc 中 `setenv` 可安全并发。
            - `system("rm -rf ...")` 会经过 shell 解释，任何拼进命令的变量都是命令注入；安全场景改用 `fork` + `execve`（POSIX）传参数组。
            
            ```c
            #include <stdio.h>
            #include <string.h>
            
            int main(int argc, char **argv)
            {
                const char *name = NULL;
                int verbose = 0;
            
                for (int i = 1; i < argc; ++i) {
                    if (strcmp(argv[i], "--name") == 0 && i + 1 < argc) {
                        name = argv[++i];
                    } else if (strcmp(argv[i], "--verbose") == 0) {
                        verbose = 1;
                    } else {
                        fprintf(stderr, "unknown option: %s\n", argv[i]);
                        return 2;
                    }
                }
                fprintf(stderr, "%s: %s%s\n", argv[0],
                        name ? name : "(none)", verbose ? " verbose" : "");
                return 0;
            }
            ```
            
            `--name` 故意放在最后一个位置也不会越界，因为 `i + 1 < argc` 不满足时直接落进 `unknown option` 分支。`argv[argc]` 恒为 `NULL`，那只说明数组末尾有一个空指针可以检查，**不能**替你判断后面还有没有值。参数解析更省事的做法是 POSIX 的 `getopt`/`getopt_long`。
            
            ## 单头文件库
            
            「单头文件库」把实现写在 `.h` 里，用宏控制「只在一个编译单元里展开实现」，集成成本几乎为零。
            
            | 库 | 用途 | 实现方式 |
            | --- | --- | --- |
            | `stb_ds.h` | 动态数组与哈希表（宏实现） | 复制头文件，不用定义宏 |
            | `stb_image.h` | 解码 PNG/JPEG 等 | 定义 `STB_IMAGE_IMPLEMENTATION` |
            | `cJSON` | JSON 解析与生成 | `cJSON.c` 一起编译 |
            | `uthash.h` | 哈希表、链表、红黑树（纯宏） | 复制头文件，结构体加 `UT_hash_handle` |
            | `zlog` | 日志 | 需要编译 `.c`，配置驱动 |
            | `log.c` | 极简日志 | 单文件编译 |
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            #include "uthash.h"
            
            struct user {
                int id;
                char name[32];
                UT_hash_handle hh; /* 使结构体能放进 uthash 哈希表 */
            };
            
            static struct user *users = NULL;
            
            /* 先查再插入：uthash 不拒绝重复键 */
            static void add_user(int id, const char *name)
            {
                struct user *found = NULL;
                HASH_FIND_INT(users, &id, found);
                if (found != NULL)
                    return;
                struct user *u = malloc(sizeof *u);
                if (u == NULL)
                    return;
                u->id = id;
                snprintf(u->name, sizeof u->name, "%s", name);
                HASH_ADD_INT(users, id, u);
            }
            
            static struct user *find_user(int id)
            {
                struct user *u = NULL;
                HASH_FIND_INT(users, &id, u);
                return u;
            }
            
            int main(void)
            {
                add_user(1, "ada");
                add_user(2, "lin");
                add_user(1, "dup"); /* 先查再插入，这次重复被挡住 */
            
                struct user *u = find_user(2);
                printf("id=2 -> %s\n", u ? u->name : "(none)");
            
                unsigned count = HASH_COUNT(users);
                printf("count=%u\n", count);
            
                struct user *tmp;
                HASH_ITER(hh, users, u, tmp) {
                    printf("entry %d %s\n", u->id, u->name);
                    HASH_DEL(users, u);
                    free(u);
                }
                return 0;
            }
            ```
            
            `uthash` 是纯头文件宏库，`UT_hash_handle` 会在每个节点里塞指针与哈希值，内存开销要自己折算；它不做键重复检查，`HASH_ADD_INT` 前要自己查。`stb_ds` 的动态数组用一条宏 `arrput`/`arrlen` 管理，`realloc` 会移动地址，所以不能长期保存元素指针。
            
            取舍：单头文件库省掉了依赖管理，但通常没有版本化 API 保证（`stb` 明确说「API 可能变」）、文档偏少、许可证虽然 MIT/BSD 但需要你备份一份固定版本。生产项目建议 vendored 一份到 `third_party/` 并在 `README` 记下 commit。
            
            ## 小结
            
            - `qsort` 的比较函数只返回负数/0/正数，用 `(a > b) - (a < b)`，禁止用减法避免溢出与浮点截断。
            - `bsearch` 必须与 `qsort` 使用同一个比较函数，未命中返回 `NULL`。
            - `atoi` 无法检测错误，用户输入一律 `errno = 0` + `strtol`/`strtoull` + 检查 `endptr` 与范围。
            - 数字转字符串用 `snprintf`，浮点往返用 `%.17g`；`itoa` 非标准。
            - `rand()` 质量差、平台相关、可预测，安全场景用 `getrandom`/`arc4random`。
            - `exit` 会跑 `atexit` 并刷新流，`_Exit` 与 `abort` 不会；`EXIT_SUCCESS`/`EXIT_FAILURE` 是唯一可移植退出码。
            - `getenv` 返回的指针不持久，需要保存时复制。
            - 单头文件库集成成本低，但要固定版本、注意宏库的内存与 API 稳定性风险。
            
            ## 本关速查
            - `<stdlib.h>` 全貌
            - `qsort` 与 `bsearch`
            - 字符串转数字
            - 数字转字符串
            
            > 本关改编自《C 语言学习手册》第 11 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            /* 按容量倍增地动态追加整数；失败时保留原数组 */
            struct ints {
                int *data;
                size_t len;
                size_t cap;
            };
            
            static int ints_push(struct ints *a, int v)
            {
                if (a->len == a->cap) {
                    size_t cap = a->cap ? a->cap * 2 : 8;
                    int *q = realloc(a->data, cap * sizeof *q);
                    if (q == NULL)
                        return -1;          /* a->data 仍指向旧块，可继续使用 */
                    a->data = q;
                    a->cap = cap;
                }
                a->data[a->len++] = v;
                return 0;
            }
            
            int main(void)
            {
                struct ints a = {0};
                for (int i = 0; i < 20; ++i) {
                    if (ints_push(&a, i * i) != 0) {
                        fprintf(stderr, "out of memory at %d\n", i);
                        free(a.data);
                        return 1;
                    }
                }
                printf("len=%zu cap=%zu last=%d\n", a.len, a.cap, a.data[a.len - 1]);
                free(a.data);
                return 0;
            }
            """,
            DemoExpected: "len=20 cap=32 last=361",
            DemoSource: "auto:block1",
            Diagram: null,
            Sources:
            [
                new("https://en.cppreference.com/w/c/algorithm", "cppreference：算法", "讲法参考"),
                new("https://en.cppreference.com/w/c/algorithm/qsort", "cppreference：qsort", "事实核对"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 12,
            Key: "c/12-data-structures",
            Title: "用 C 实现常用数据结构",
            Summary: "没有泛型的语言怎么写出可复用的容器：链表、栈与队列、哈希表、动态数组、二叉搜索树与内存所有权约定。",
            BodyMd: """
            > 导读：没有泛型的语言怎么写出可复用的容器：链表、栈与队列、哈希表、动态数组、二叉搜索树与内存所有权约定。
            
            ![客栈小剧场 · 用 C 实现常用数据结构](course/c/12-data-structures.png)
            
            ![概念图解](course/diagrams/c-linked-list.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            C 没有标准容器，也没有泛型。链表、哈希表、动态数组这些结构都要自己写——这既是工作量，也是理解数据结构的绝佳机会。这一章给出一套「可复用、接口统一、内存所有权清晰」的实现。
            
            ## 先定三条约定
            
            在写任何容器之前，先把约定写下来，后面所有代码都遵守：
            
            | 约定 | 含义 |
            | --- | --- |
            | 谁分配谁释放 | 容器创建 `create`，销毁 `destroy`，`destroy` 释放容器持有的一切 |
            | 失败返回错误码 | 不用「返回 NULL 且设置 errno」这种混合风格，统一 `int` 或 `bool` |
            | 所有权显式说明 | 结构体里 `char *name` 是「容器拥有的」还是「借用的」，写在注释里 |
            
            ```c
            #ifndef COMMON_H
            #define COMMON_H
            
            #include <stdbool.h>
            
            typedef enum {
                OK = 0,
                ERR_ALLOC = 1,
                ERR_EMPTY = 2,
                ERR_FULL = 3,
                ERR_INVALID = 4,
            } status;
            
            /* 所有权策略：容器拷贝传入的字符串，并负责释放 */
            bool status_ok(status s);
            
            #endif
            ```
            
            ## 单向链表
            
            ```c
            #ifndef LIST_H
            #define LIST_H
            
            #include <stddef.h>
            
            typedef struct ListNode {
                int value;
                struct ListNode *next;
            } ListNode;
            
            typedef struct {
                ListNode *head;
                size_t size;
            } List;
            
            void list_init(List *l);
            bool list_push_front(List *l, int value);
            bool list_push_back(List *l, int value);
            bool list_remove(List *l, int value);
            const ListNode *list_find(const List *l, int value);
            void list_clear(List *l);
            size_t list_size(const List *l);
            
            #endif
            ```
            
            ```c
            #include "list.h"
            
            #include <stdlib.h>
            
            static ListNode *new_node(int value)
            {
                ListNode *n = malloc(sizeof *n);
                if (!n) return NULL;
                n->value = value;
                n->next = NULL;
                return n;
            }
            
            void list_init(List *l)
            {
                l->head = NULL;
                l->size = 0;
            }
            
            bool list_push_front(List *l, int value)
            {
                ListNode *n = new_node(value);
                if (!n) return false;
                n->next = l->head;
                l->head = n;
                l->size++;
                return true;
            }
            
            void list_clear(List *l)
            {
                ListNode *cur = l->head;
                while (cur) {
                    ListNode *next = cur->next;
                    free(cur);
                    cur = next;
                }
                l->head = NULL;
                l->size = 0;
            }
            ```
            
            要点：
            
            - `sizeof *n` 比 `sizeof(ListNode)` 更抗改动；
            - 释放时**先保存 next 再 free**，否则是悬垂指针；
            - 头插是 O(1)，尾插要么维护 tail 指针，要么 O(n)。
            
            ## 动态数组（可增长）
            
            ```c
            #ifndef VEC_H
            #define VEC_H
            
            #include <stddef.h>
            
            typedef struct {
                int *data;
                size_t len;
                size_t cap;
            } IntVec;
            
            void vec_init(IntVec *v);
            void vec_free(IntVec *v);
            bool vec_push(IntVec *v, int value);
            int vec_get(const IntVec *v, size_t i, int *out);
            
            #endif
            ```
            
            ```c
            #include "vec.h"
            
            #include <stdlib.h>
            #include <string.h>
            
            void vec_init(IntVec *v)
            {
                v->data = NULL;
                v->len = 0;
                v->cap = 0;
            }
            
            void vec_free(IntVec *v)
            {
                free(v->data);
                v->data = NULL;
                v->len = v->cap = 0;
            }
            
            static bool vec_grow(IntVec *v)
            {
                size_t cap = v->cap ? v->cap * 2 : 8;
                int *p = realloc(v->data, cap * sizeof *p);
                if (!p) return false;              /* realloc 失败时原指针仍有效 */
                v->data = p;
                v->cap = cap;
                return true;
            }
            
            bool vec_push(IntVec *v, int value)
            {
                if (v->len == v->cap && !vec_grow(v)) return false;
                v->data[v->len++] = value;
                return true;
            }
            ```
            
            **`realloc` 的三种坑**：
            
            ```c
            v->data = realloc(v->data, n);   /* 失败时 v->data 变成 NULL，原内存泄漏 */
            ```
            
            ```c
            int *tmp = realloc(v->data, n);
            if (!tmp) { /* 处理失败，v->data 仍然有效 */ return false; }
            v->data = tmp;
            ```
            
            ## 栈与队列
            
            栈用数组最简单；队列用**环形缓冲区**避免搬移：
            
            ```c
            #ifndef RING_H
            #define RING_H
            
            #include <stddef.h>
            
            typedef struct {
                int *buf;
                size_t cap;
                size_t head;
                size_t tail;
                size_t count;
            } Ring;
            
            void ring_init(Ring *r, size_t cap);
            void ring_free(Ring *r);
            bool ring_push(Ring *r, int value);
            bool ring_pop(Ring *r, int *out);
            bool ring_empty(const Ring *r);
            
            #endif
            ```
            
            ```c
            #include "ring.h"
            
            #include <stdlib.h>
            
            void ring_init(Ring *r, size_t cap)
            {
                r->buf = malloc(cap * sizeof *r->buf);
                r->cap = r->buf ? cap : 0;
                r->head = r->tail = r->count = 0;
            }
            
            bool ring_push(Ring *r, int value)
            {
                if (r->count == r->cap) return false;   /* 满 */
                r->buf[r->tail] = value;
                r->tail = (r->tail + 1) % r->cap;
                r->count++;
                return true;
            }
            
            bool ring_pop(Ring *r, int *out)
            {
                if (r->count == 0) return false;
                *out = r->buf[r->head];
                r->head = (r->head + 1) % r->cap;
                r->count--;
                return true;
            }
            ```
            
            环形队列的关键：**用 `count` 而不是 `head == tail` 判断满/空**，否则无法区分。
            
            ## 哈希表（链地址法）
            
            ```c
            #ifndef HT_H
            #define HT_H
            
            #include <stddef.h>
            #include <stdint.h>
            
            typedef struct HtEntry {
                char *key;              /* 表持有的副本 */
                int value;
                struct HtEntry *next;
            } HtEntry;
            
            typedef struct {
                HtEntry **buckets;
                size_t n_buckets;
                size_t size;
            } HashTable;
            
            void ht_init(HashTable *ht);
            void ht_free(HashTable *ht);
            bool ht_put(HashTable *ht, const char *key, int value);
            bool ht_get(const HashTable *ht, const char *key, int *out);
            bool ht_remove(HashTable *ht, const char *key);
            
            #endif
            ```
            
            ```c
            #include "ht.h"
            
            #include <stdlib.h>
            #include <string.h>
            
            static uint64_t fnv1a(const char *s)
            {
                uint64_t h = 1469598103934665603ULL;
                for (; *s; ++s) {
                    h ^= (unsigned char)*s;
                    h *= 1099511628211ULL;
                }
                return h;
            }
            
            bool ht_put(HashTable *ht, const char *key, int value)
            {
                size_t idx = (size_t)(fnv1a(key) % ht->n_buckets);
                for (HtEntry *e = ht->buckets[idx]; e; e = e->next) {
                    if (strcmp(e->key, key) == 0) {
                        e->value = value;          /* 已存在：更新 */
                        return true;
                    }
                }
                HtEntry *e = malloc(sizeof *e);
                if (!e) return false;
                e->key = strdup(key);              /* C23 起 strdup 进入标准 */
                if (!e->key) { free(e); return false; }
                e->value = value;
                e->next = ht->buckets[idx];
                ht->buckets[idx] = e;
                ht->size++;
                return true;
            }
            ```
            
            | 设计点 | 选择 | 说明 |
            | --- | --- | --- |
            | 哈希函数 | FNV-1a | 简单、分布尚可，适合字符串键 |
            | 冲突处理 | 链地址法 | 实现简单，删除方便 |
            | 扩容 | 负载因子 > 0.75 时翻倍 | 不做扩容会退化成链表 |
            | key 所有权 | 拷贝一份 | 避免调用者传临时字符串 |
            
            ## 二叉搜索树
            
            ```c
            #include <stdlib.h>
            
            typedef struct BstNode {
                int value;
                struct BstNode *left;
                struct BstNode *right;
            } BstNode;
            
            static BstNode *insert(BstNode *root, int value)
            {
                if (!root) {
                    BstNode *n = malloc(sizeof *n);
                    if (n) { n->value = value; n->left = n->right = NULL; }
                    return n;
                }
                if (value < root->value) root->left = insert(root->left, value);
                else if (value > root->value) root->right = insert(root->right, value);
                return root;
            }
            
            static void inorder(const BstNode *n, void (*visit)(int))
            {
                if (!n) return;
                inorder(n->left, visit);
                visit(n->value);
                inorder(n->right, visit);
            }
            ```
            
            注意：递归实现的 BST 是**非平衡的**，有序输入会退化成链表（O(n)）。生产里用红黑树、AVL 或跳表，标准库没有，可以看 `sys/tree.h`（BSD）或第三方库。
            
            ## 选型速查
            
            | 需求 | 结构 | 复杂度 |
            | --- | --- | --- |
            | 频繁头尾增删 | 链表 | 插删 O(1) |
            | 随机访问、追加 | 动态数组 | 访问 O(1) |
            | 先进先出 | 环形队列 | O(1) |
            | 键值查找 | 哈希表 | 平均 O(1) |
            | 有序遍历、范围查询 | 平衡树 | O(log n) |
            | 优先级 | 二叉堆 | 插入/弹出 O(log n) |
            
            ::: tip 单头文件库能省很多事
            `uthash`（哈希表）、`stb_ds`（动态数组 + 哈希 + 排序）都是单头文件，直接 `#include` 就能用，接口也做了宏泛型。自己写适合学习，生产里用成熟库更稳（见第 11 章）。
            :::
            
            ## 小结
            
            - 动手写容器前先定好错误码与所有权约定；
            - 链表释放时先存 next 再 free；
            - 动态数组扩容时 `realloc` 先存临时指针；
            - 环形队列用 `count` 区分满和空；
            - 哈希表要处理扩容，key 需要拷贝；
            - 非平衡 BST 会退化，生产用平衡树或成熟库；
            - 按访问模式选结构，不要什么都用链表。
            
            下一章讲宏的高级技巧与泛型：`_Generic`、`typeof`、语句表达式与 `container_of`。
            
            ## 本关速查
            - 先定三条约定
            - 单向链表
            - 动态数组（可增长）
            - 栈与队列
            
            > 本关改编自《C 语言学习手册》第 12 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            #include <stdlib.h>
            
            struct Node {
                int value;
                struct Node *next;
            };
            
            int main(void)
            {
                struct Node *head = NULL;
                for (int i = 3; i >= 1; i--) {
                    struct Node *node = malloc(sizeof *node);
                    node->value = i;
                    node->next = head;
                    head = node;
                }
            
                for (struct Node *p = head; p != NULL; p = p->next)
                    printf("%d%s", p->value, p->next != NULL ? " " : "\n");
            
                while (head != NULL) {
                    struct Node *next = head->next;
                    free(head);
                    head = next;
                }
                return 0;
            }
            """,
            DemoExpected: "1 2 3",
            DemoSource: "fallback",
            Diagram: "c-linked-list",
            Sources:
            [
                new("https://en.cppreference.com/w/c/language/struct", "cppreference：结构体", "事实核对"),
                new("https://en.cppreference.com/w/c/memory", "cppreference：内存管理", "讲法参考"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 13,
            Key: "c/13-macros-generics",
            Title: "宏的高级技巧与泛型",
            Summary: "_Generic、typeof、语句表达式、容器宏、container_of，以及 C11 线程库与原子操作的入门。",
            BodyMd: """
            > 导读：_Generic、typeof、语句表达式、容器宏、container_of，以及 C11 线程库与原子操作的入门。
            
            ![客栈小剧场 · 宏的高级技巧与泛型](course/c/13-macros-generics.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            C 没有模板，但有一整套「宏 + 类型系统」的技巧能写出接近泛型的东西。这些技巧在 Linux 内核、SQLite、Redis 里随处可见，学会了能看懂大量高质量 C 代码。
            
            ## `_Generic`：按类型分派
            
            C11 引入的 `_Generic` 允许按表达式类型选择不同实现：
            
            ```c
            #include <stdio.h>
            
            #define DPRINT(expr) _Generic((expr), \
                int:         printf("%d\n", expr), \
                unsigned:    printf("%u\n", expr), \
                long:        printf("%ld\n", expr), \
                long long:   printf("%lld\n", expr), \
                double:      printf("%f\n", expr), \
                const char *: printf("%s\n", expr), \
                default:     printf("<unknown type>\n"))
            
            int main(void)
            {
                DPRINT(42);
                DPRINT(3.14);
                DPRINT("hello");
                return 0;
            }
            ```
            
            注意：`_Generic` 的每个分支都会做**语法检查**，但只会**求值**被选中的那一个。所以 `DPRINT(3.14)` 不会把 `%d` 分支执行成未定义行为。
            
            ### 用它写一个泛型求和
            
            ```c
            #ifndef SUM_H
            #define SUM_H
            
            #define SUM_SCALAR(T) \
                static inline T sum_##T(const T *a, size_t n) { \
                    T s = (T)0; \
                    for (size_t i = 0; i < n; ++i) s += a[i]; \
                    return s; \
                }
            
            #define SUM(a, n) _Generic((a), \
                int *:        sum_int, \
                double *:     sum_double, \
                const int *:  sum_int)(a, n)
            
            #endif
            ```
            
            ## `typeof`：拿到表达式的类型
            
            GCC/Clang 的老扩展 `__typeof__` 在 C23 里成为标准的 `typeof`：
            
            ```c
            #include <stdio.h>
            
            /* 用 typeof 声明与参数同类型的临时变量，
               避免 MAX(i++, j++) 把参数求值两次或类型被截断 */
            #define MAX(a, b) ({          \
                __typeof__(a) _a = (a);   \
                __typeof__(b) _b = (b);   \
                _a > _b ? _a : _b;        \
            })
            
            int main(void)
            {
                int i = 1, j = 2;
                printf("%d\n", MAX(i, j));
                return 0;
            }
            ```
            
            `typeof_unqual`（C23）会去掉顶层 `const`/`volatile`：
            
            ```c
            const int x = 3;
            typeof_unqual(x) y = 4;   /* y 是可写的 int */
            y = 5;
            ```
            
            ## 语句表达式：宏里能写多条语句
            
            `({ ... })` 是 GCC 扩展（不是标准 C），Flutter 那套「宏可以返回值」的写法就靠它。C23 没把它纳入标准，但主流编译器都支持。
            
            ```c
            #define SQUARE_AND_REPORT(x) ({      \
                __typeof__(x) _x = (x);          \
                __typeof__(_x) _r = _x * _x;     \
                printf("%s^2 = %d\n", #x, (int)_r); \
                _r;                              \
            })
            ```
            
            ::: warn 语句表达式不是标准 C
            写 `-Wpedantic` 会报 warning。要严格标准 C，用 `static inline` 函数代替，或者在头文件里用 `#if defined(__GNUC__)` 区分实现。
            :::
            
            ## 容器宏：一份代码生成一种类型
            
            「类型安全」与「零运行时开销」可以靠宏生成：
            
            ```c
            #ifndef VEC_GEN_H
            #define VEC_GEN_H
            
            #include <stdlib.h>
            
            /* 在需要的地方展开它，生成 int 版本的 push / get */
            #define DEFINE_VEC(T, Name)                                   \
                typedef struct { T *data; size_t len, cap; } Name;        \
                static inline bool Name##_push(Name *v, T x) {            \
                    if (v->len == v->cap) {                               \
                        size_t c = v->cap ? v->cap * 2 : 8;               \
                        T *p = realloc(v->data, c * sizeof *p);           \
                        if (!p) return false;                             \
                        v->data = p; v->cap = c;                          \
                    }                                                     \
                    v->data[v->len++] = x;                                \
                    return true;                                          \
                }                                                         \
                static inline void Name##_free(Name *v) {                 \
                    free(v->data); v->data = NULL; v->len = v->cap = 0;   \
                }
            
            #endif
            ```
            
            ```c
            #define DEFINE_VEC_IMPL
            #include "vec_gen.h"
            
            DEFINE_VEC(int, IntVec)
            DEFINE_VEC(double, DblVec)
            ```
            
            缺点是宏一写错，错误信息会非常难读，调试体验差。**能用单头文件库（如 `stb_ds`）就别自己造**。
            
            ## `container_of`：从成员反推外层结构
            
            Linux 内核里最常见的技巧：已知结构体某个成员的地址，反推出整个结构体的地址。
            
            ```c
            #include <stddef.h>
            
            #define container_of(ptr, type, member) \
                ((type *)((char *)(ptr) - offsetof(type, member)))
            
            struct item {
                int id;
                char name[16];
            };
            
            static void handle(int *id_ptr)
            {
                struct item *it = container_of(id_ptr, struct item, id);
                /* 现在能访问 it->name 了 */
                (void)it;
            }
            ```
            
            原理是 `offsetof` 给出成员在结构体中的偏移，减掉它就到结构体起点。**前提是成员地址确实来自该结构体**，否则是未定义行为。
            
            ## 编译期断言
            
            ```c
            #include <assert.h>
            
            struct header {
                unsigned char type;
                unsigned char flags;
                unsigned short len;
            };
            
            /* 协议要求头部恰好 4 字节，编译期就检查 */
            static_assert(sizeof(struct header) == 4, "header layout mismatch");
            
            int main(void) { return 0; }
            ```
            
            C23 起 `static_assert` 可以只写一个参数，C11/C17 需要写消息字符串。它比运行时 `assert` 更好的地方是**不符合条件直接编译失败**。
            
            ## 线程与原子操作（C11）
            
            C 标准库自带线程支持（`<threads.h>`），但部分平台实现不全，生产里常用 pthread：
            
            ```c
            #include <stdatomic.h>
            #include <stdio.h>
            #include <threads.h>
            
            atomic_int counter = 0;
            
            int worker(void *arg)
            {
                for (int i = 0; i < 100000; ++i) {
                    atomic_fetch_add(&counter, 1);
                }
                return 0;
            }
            
            int main(void)
            {
                thrd_t t1, t2;
                thrd_create(&t1, worker, NULL);
                thrd_create(&t2, worker, NULL);
                thrd_join(t1, NULL);
                thrd_join(t2, NULL);
                printf("counter = %d\n", atomic_load(&counter));
                return 0;
            }
            ```
            
            内存序：
            
            | 内存序 | 语义 |
            | --- | --- |
            | `memory_order_relaxed` | 只保证原子性，不保证顺序 |
            | `memory_order_acquire/release` | 消费者/生产者语义 |
            | `memory_order_seq_cst` | 默认，最强，最慢 |
            
            ::: warn 不要用 volatile 代替原子操作
            `volatile` 只阻止编译器优化访问，**不提供原子性**，也不能在多个线程之间建立内存序。多线程共享数据用 `<stdatomic.h>` 或互斥锁。
            :::
            
            ## 小结
            
            - `_Generic` 做编译期类型分派，是 C 里写泛型的核心工具；
            - `typeof` 与语句表达式让宏更安全，但后者不是标准 C；
            - 容器宏能生成类型安全的代码，代价是报错难读；
            - `container_of` 用 `offsetof` 反推外层结构，是内核的核心技巧；
            - `static_assert` 在编译期检查布局与常量条件；
            - C11 提供 `<threads.h>` 与 `<stdatomic.h>`，但 `volatile` 不是原子操作。
            
            下一章把标准库整体过一遍：每个头文件能干什么、哪些容易误用。
            
            ## 本关速查
            - `_Generic`：按类型分派
            - `typeof`：拿到表达式的类型
            - 语句表达式：宏里能写多条语句
            - 容器宏：一份代码生成一种类型
            
            > 本关改编自《C 语言学习手册》第 13 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            
            #define DPRINT(expr) _Generic((expr), \
                int:         printf("%d\n", expr), \
                unsigned:    printf("%u\n", expr), \
                long:        printf("%ld\n", expr), \
                long long:   printf("%lld\n", expr), \
                double:      printf("%f\n", expr), \
                const char *: printf("%s\n", expr), \
                default:     printf("<unknown type>\n"))
            
            int main(void)
            {
                DPRINT(42);
                DPRINT(3.14);
                DPRINT("hello");
                return 0;
            }
            """,
            DemoExpected: """
            42
            3.140000
            <unknown type>
            """,
            DemoSource: "auto:block1",
            Diagram: null,
            Sources:
            [
                new("https://en.cppreference.com/w/c/language/_Generic", "cppreference：_Generic", "事实核对"),
                new("https://en.cppreference.com/w/c/thread", "cppreference：threads.h", "讲法参考"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 14,
            Key: "c/14-libc",
            Title: "标准库全景",
            Summary: "按头文件梳理标准库：哪些常用、哪些容易误用、哪些是 C11/C23 新增、哪些建议换成安全版本，附一份速查索引。",
            BodyMd: """
            > 导读：按头文件梳理标准库：哪些常用、哪些容易误用、哪些是 C11/C23 新增、哪些建议换成安全版本，附一份速查索引。
            
            ![客栈小剧场 · 标准库全景](course/c/14-libc.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            标准库不是"能用就行"的集合，而是一份按版本冻结的契约：写了 `#include <threads.h>` 就要求 C11 以上的环境，用了 `%b` 就要求 C23 的 libc。查表时最常见的困惑是「这个函数哪个版本加的」「这行代码为什么在朋友的机器上编译不过」。
            
            这张全景表按头文件组织，每个条目给出「一句话用途 + 最常用函数 + 引入的标准版本」。时间线：C89/C90 → C99 → C11 → C17（缺陷修复）→ C23。
            
            ## 头文件总表
            
            | 头文件 | 用途 | 最常用函数 | 版本 |
            | --- | --- | --- | --- |
            | `<assert.h>` | 调试断言 | `assert` | C89 |
            | `<complex.h>` | 复数运算 | `cabs`、`cexp` | C99 |
            | `<ctype.h>` | 字符分类与转换 | `isdigit`、`toupper` | C89 |
            | `<errno.h>` | 错误码 | `errno`、`strerror` | C89 |
            | `<fenv.h>` | 浮点环境与舍入模式 | `fesetround` | C99 |
            | `<float.h>` | 浮点类型极限 | `FLT_EPSILON` | C89 |
            | `<inttypes.h>` | 定宽整数格式化宏 | `PRId64`、`SCNu32` | C99 |
            | `<iso646.h>` | 替代运算符宏 | `and`、`not` | C89 修订 1 |
            | `<limits.h>` | 整数类型极限 | `INT_MAX`、`CHAR_BIT` | C89 |
            | `<locale.h>` | 区域设置 | `setlocale`、`strftime` 相关 | C89 |
            | `<math.h>` | 数学函数 | `sqrt`、`pow`、`fabs` | C89 |
            | `<setjmp.h>` | 非局部跳转 | `setjmp`、`longjmp` | C89 |
            | `<signal.h>` | 信号处理 | `signal`、`raise` | C89 |
            | `<stdalign.h>` | 对齐宏（C23 起为兼容头） | `alignas`、`alignof` | C11 |
            | `<stdarg.h>` | 可变参数 | `va_start`、`va_arg` | C89 |
            | `<stdatomic.h>` | 原子类型与操作 | `atomic_fetch_add` | C11 |
            | `<stdbit.h>` | 位操作 | `stdc_count_ones` | C23 |
            | `<stdbool.h>` | 布尔（C23 起为兼容头） | `bool`、`true` | C99 |
            | `<stdckdint.h>` | 带溢出检查的整数运算 | `ckd_add`、`ckd_mul` | C23 |
            | `<stddef.h>` | 基础类型与宏 | `size_t`、`offsetof` | C89 |
            | `<stdint.h>` | 定宽整数类型 | `int64_t`、`INT64_MAX` | C99 |
            | `<stdio.h>` | 流式输入输出 | `printf`、`fopen`、`fread` | C89 |
            | `<stdlib.h>` | 通用工具 | `malloc`、`strtol`、`qsort` | C89 |
            | `<stdnoreturn.h>` | `noreturn` 宏（C23 起为兼容头） | `noreturn` | C11 |
            | `<string.h>` | 字符串与内存块 | `memcpy`、`strlen` | C89 |
            | `<tgmath.h>` | 泛型数学宏 | `sqrt` 自动分派 | C99 |
            | `<threads.h>` | 线程、互斥量 | `thrd_create`、`mtx_lock` | C11 |
            | `<time.h>` | 日历时间与计时 | `time`、`strftime`、`clock` | C89 |
            | `<uchar.h>` | UTF-16/UTF-32 字符 | `mbrtoc32`、`c32rtomb` | C11 |
            | `<wchar.h>` | 宽字符流与转换 | `wcslen`、`fwide` | C89 修订 1 |
            | `<wctype.h>` | 宽字符分类 | `iswspace`、`towupper` | C89 修订 1 |
            
            下面按「用得最多、错得最多」的顺序展开重要的几个。
            
            ## `<stdio.h>`：细节最多
            
            三组核心：格式化（`printf`/`scanf` 家族）、字符/行读写（`fgetc`/`fgets`/`fputs`）、块读写（`fread`/`fwrite`）。再往下是定位（`fseek`/`ftell`）、缓冲（`setvbuf`/`fflush`）与错误（`ferror`/`feof`/`clearerr`）。C23 新增 `fopen` 的 `x` 模式（独占创建，已存在则失败）以及与 `printf` 的 `%b`、`%wN` 相关的扩展（见第 10 章）。
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
                /* 一次调用拿到「字符 + 是否失败」的组合，避免 feof 误用 */
                int c;
                size_t bytes = 0;
                while ((c = getchar()) != EOF) {
                    ++bytes;
                    if (c == '\n')
                        break;   /* 只读一行 */
                }
                if (ferror(stdin)) {
                    perror("stdin");
                    return 1;
                }
                printf("read %zu bytes\n", bytes);
                return 0;
            }
            ```
            
            `EOF` 是一个负的 `int`（通常是 -1），所以 `fgetc` 的返回值必须存进 `int` 而不是 `char`；把返回值截成 `char` 会让 `0xFF` 成为合法的"EOF"。
            
            C23 给 `<stdio.h>` 新增的是 `fopen` 的 `x` 模式：打开已存在的文件直接失败，`errno` 为 `EEXIST`。这能代替「先 `access` 判断再创建」这类有竞态（TOCTOU）的写法：
            
            ```c
            #include <errno.h>
            #include <stdio.h>
            #include <string.h>
            
            int main(void)
            {
                /* "wx" 是 C23 标准行为，之前是 POSIX 扩展 */
                FILE *f = fopen("output.lock", "wx");
                if (f == NULL) {
                    if (errno == EEXIST)
                        puts("already locked, refuse to start");
                    else
                        printf("open failed: %s\n", strerror(errno));
                    return 1;
                }
                fputs("pid 1234\n", f);
                fclose(f);
                return 0;
            }
            ```
            
            ## `<stdlib.h>`：分配、转换、排序
            
            最常用的四个函数是 `malloc`/`free`、`strtol` 家族、`qsort`、`exit`。细节见第 11 章。这里只强调一条边界：C23 起 `strdup` 与 `strndup` 正式进入标准（此前是 POSIX），返回 `malloc` 出来的副本，调用方负责 `free`。
            
            ## `<string.h>`：不是只有字符串
            
            `<string.h>` 一半是字符串函数（`str*`），一半是内存块函数（`mem*`）。对二进制数据只能用 `mem*` 家族，因为它们按长度处理，不搜索 `\0`。`memcpy` 的重叠是 UB，块可能重叠时用 `memmove`。`memcmp` 比较的是字节值，拿它比较浮点或结构体的填充字节会出错。
            
            ## `<ctype.h>` 与 `<locale.h>`
            
            `<ctype.h>` 的函数要求参数是 `unsigned char` 的值或 `EOF`；`<locale.h>` 决定它们对非 ASCII 输入的分类结果。`setlocale(LC_ALL, "C")` 是默认且唯一的"必定行为一致"的设置。程序启动时 locale 为 `"C"`，要处理本地格式的数字、日期、排序就得显式 `setlocale(LC_ALL, "")`，并接受结果随环境变化。
            
            ```c
            #include <locale.h>
            #include <stdio.h>
            
            int main(void)
            {
                printf("default LC_NUMERIC: %s\n", setlocale(LC_NUMERIC, NULL));
                double v = 1234.5;
                printf("printf = %.1f\n", v);
            
                /* 用户环境的 locale，结果随机器变化 */
                if (setlocale(LC_NUMERIC, "") == NULL)
                    puts("setlocale(\"\") failed");
                printf("now %s -> %.1f\n", setlocale(LC_NUMERIC, NULL), v);
            
                /* 机械输出前切回 C，逗号换成点 */
                setlocale(LC_NUMERIC, "C");
                printf("json  = %.1f\n", v);
                return 0;
            }
            ```
            
            ```text
            # Linux，系统装有 de_DE.UTF-8 时
            default LC_NUMERIC: C
            printf = 1234.5
            now de_DE.UTF-8 -> 1234,5
            json  = 1234.5
            ```
            
            ::: warn 浮点输出与解析依赖 locale
            设置了 `LC_NUMERIC=de_DE.UTF-8` 后，`printf("%f")` 输出 `1234,5`，而 JSON 要求 `1234.5`。同时代码里的 `strtod("1.5")` 会只解析出 `1`。需要机器可读输出时要在写之前切回 `setlocale(LC_NUMERIC, "C")`，或使用不受 locale 影响的转换方式。
            :::
            
            ## `<math.h>` 与 `<float.h>`
            
            `<math.h>` 的函数分单精度 `f` 后缀（`sqrtf`）与长双精度 `l` 后缀（`sqrtl`），不带后缀的 `sqrt` 只接受 `double`；C23 新增 `sinpi`、`cospi`、`tanpi`、`exp2m1`、`log10p1` 等，把「乘以 π」「加 1 后取对数」这类容易丢失精度的运算做成专用函数。`<tgmath.h>` 提供同名泛型宏，根据实参类型自动分派到正确版本。
            
            `<float.h>` 给出 `FLT_MAX`、`DBL_EPSILON` 等极限。比较浮点数时，判断"是否近似相等"的标准做法是看差的绝对值是否小于一个基于 `epsilon` 的容差；不要写 `if (a == b)`。
            
            | 宏 | 含义 | 典型值（IEEE 754） |
            | --- | --- | --- |
            | `FLT_EPSILON` | 1.0 与下一个 float 的差 | 约 `1.19e-7` |
            | `DBL_EPSILON` | 1.0 与下一个 double 的差 | 约 `2.22e-16` |
            | `FLT_MANT_DIG` | 尾数位数 | 24 |
            | `DBL_MANT_DIG` | 尾数位数 | 53 |
            | `FLT_MAX` | float 最大值 | 约 `3.4e38` |
            
            `<math.h>` 的错误处理走 `errno`（`EDOM`/`ERANGE`）与 `<fenv.h>`，不同实现对特殊值（`NAN`、`INFINITY`）的细节有差异，用 `isnan`、`isfinite` 判断比比较大小可靠。
            
            ## `<errno.h>` 与错误检查
            
            `errno` 是一个可修改的左值（通常是线程局部的宏），只在库函数失败后有定义。写法固定三步：清零、调用、检查。`strerror(errno)` 返回一个静态字符串，多线程下可能被覆盖，需要持久化就复制。GNU 扩展的 `strerror_r` 有 POSIX 与 GNU 两个不兼容版本，跨平台代码更常用 `perror` 或自己维护报文表。
            
            ## `<stdint.h>` 与 `<inttypes.h>`
            
            `<stdint.h>` 提供 `int8_t`~`int64_t`、`uintptr_t`、`intmax_t` 与 `INT32_MAX` 一类的极限宏；`<inttypes.h>` 提供格式化宏与 `imaxdiv` 一类函数。用 `int64_t` 时格式化必须写 `%" PRId64`，把 `int` 硬套 `%ld` 在 32 位与 64 位平台上宽度不同。
            
            ```c
            #include <inttypes.h>
            #include <stdint.h>
            #include <stdio.h>
            
            int main(void)
            {
                int64_t big = INT64_C(9007199254740993);
                uint32_t u = UINT32_C(4000000000);
                intptr_t diff = (intptr_t)((char *)&u - (char *)&big);
            
                printf("big  = %" PRId64 "\n", big);
                printf("bin  = %b\n", (unsigned long long)big); /* C23 */
                printf("u    = %" PRIu32 "\n", u);
                printf("addr = %#" PRIxPTR "\n", (uintptr_t)&u);
                printf("diff = %" PRIdPTR " bytes\n", diff);
                return 0;
            }
            ```
            
            C23 配套给 `<inttypes.h>` 加了 `PRIb64`/`SCNb64` 一族二进制格式宏（[glibc 提交记录](https://www.sourceware.org/pipermail/glibc-cvs/2023q1/082139.html)）。GCC 的 `-Wformat` 认识 `%b`，但 libc 是否定义 `PRIb64` 取决于版本，glibc 2.38 起才有；不确定时用 `#ifdef PRIb64` 包一层，或直接对 `unsigned long long` 用 `%b`。
            
            ::: tip 打印定宽整数的固定组合
            `PRId8`/`PRId16`/`PRId32`/`PRId64` 对应有符号，`PRIu*`/`PRIx*` 对应无符号，`SCN*` 用于 `scanf`；C23 新增大写 `PRIX*` 与二进制 `PRIb*`。注意 `int8_t` 会被提升成 `int` 传递，所以 `printf("%" PRId8, x)` 在部分平台上会有警告，稳妥的写法是先转 `int`。
            :::
            
            ## `<stdbool.h>`、`<stddef.h>`、`<stdalign.h>`
            
            - `<stdbool.h>`：C99 定义 `bool`/`true`/`false` 宏；C23 起这三个成为关键字，该头保留为空或只保留 `__bool_true_false_are_defined`。
            - `<stddef.h>`：`size_t`、`ptrdiff_t`、`wchar_t`、`NULL`、`offsetof`，C11 新增 `max_align_t`。
            - `<stdalign.h>`：C11 定义 `alignas`/`alignof` 宏；C23 起 `alignas`/`alignof` 成为关键字，头文件保留用于兼容。
            
            ## `<time.h>`
            
            `time()` 给日历时间，`clock()` 给进程 CPU 时间，`difftime` 求秒差，`strftime` 格式化。精度问题：`clock()` 的 `CLOCKS_PER_SEC` 随平台变化，Windows 上常是 1000，Linux 上是 100 万；测量墙钟时间用 POSIX 的 `clock_gettime(CLOCK_MONOTONIC)`。Linux 上这些函数由 `<time.h>` 在定义 `_POSIX_C_SOURCE 200809L` 后提供，编译时记得加上。
            
            ```c
            #define _POSIX_C_SOURCE 200809L
            #include <stdio.h>
            #include <time.h>
            
            int main(void)
            {
                time_t now = time(NULL);
                struct tm tmnow;
                if (localtime_r(&now, &tmnow) == NULL) {
                    perror("localtime_r");
                    return 1;
                }
                char buf[64];
                size_t n = strftime(buf, sizeof buf, "%Y-%m-%d %H:%M:%S", &tmnow);
                printf("now = %s (%zu chars)\n", buf, n);
            
                struct timespec ts;
                if (clock_gettime(CLOCK_MONOTONIC, &ts) == 0)
                    printf("monotonic = %lld.%09ld\n",
                           (long long)ts.tv_sec, ts.tv_nsec);
                return 0;
            }
            ```
            
            `localtime` 返回指向静态结构体的指针，不是线程安全的，多线程用 `localtime_r`。C23 给 `<time.h>` 增加了 `timespec_getres`，用于查询某个时间基准的分辨率；GCC 15 + glibc 2.40 起可用，旧 libc 需要先 `#if __has_include` 或手动声明。
            
            ## `<signal.h>` 与 `<setjmp.h>`
            
            `signal` 处理异步信号，可移植的部分只有：`signal` 与 `raise`、读写 `volatile sig_atomic_t`、`_Exit`。在信号处理函数里 `printf`、`malloc`、`free` 都不是 async-signal-safe，可能死锁。优雅的做法：用 POSIX 的 `sigaction`，把信号转成 `sig_atomic_t` 标志，主循环检查标志后退出。
            
            `<setjmp.h>` 用 `setjmp`/`longjmp` 做非局部跳转，常在嵌入式与解析器里给 C 模拟异常。代价：跳过的栈帧不会执行清理代码（资源泄漏、锁未释放），`longjmp` 回到已返回的函数是 UB。慎用，优先用返回值传递错误。
            
            ```c
            #include <setjmp.h>
            #include <stdio.h>
            
            static jmp_buf env;
            
            static void divide(int a, int b)
            {
                if (b == 0)
                    longjmp(env, 1); /* 第二个参数非 0，返回值为 1 */
                printf("%d / %d = %d\n", a, b, a / b);
            }
            
            int main(void)
            {
                /* setjmp 返回值：0 表示初次到达，非 0 表示从 longjmp 跳回 */
                if (setjmp(env) == 0) {
                    divide(10, 2);
                    divide(10, 0); /* 触发 longjmp */
                    puts("unreachable");
                } else {
                    puts("division by zero recovered");
                }
                return 0;
            }
            ```
            
            `setjmp` 所在的函数里，会被 `longjmp` 修改的局部变量必须声明为 `volatile`，否则在跳回后可能读到寄存器里的旧值。
            
            ## `<stdarg.h>` 与可变参数
            
            `va_start`/`va_arg`/`va_end` 配合 `vprintf`/`vsnprintf` 构造自己的格式化函数。C89/C99 要求至少有一个具名参数；C23 引入 `va_start` 的单参数形式（借用了 `__VA_OPT__`），`va_start(ap)` 在 GCC 15 与 Clang 20 上可用。永远不要对结构体、`float`（提升为 `double`）、`char`（提升为 `int`）以外的类型做错误的 `va_arg`，这是未定义行为。
            
            ```c
            #include <stdarg.h>
            #include <stdio.h>
            
            void log_message(const char *fmt, ...)
            {
                va_list ap;
                va_start(ap, fmt);
                fputs("[log] ", stdout);
                vprintf(fmt, ap);
                fputc('\n', stdout);
                va_end(ap);
            }
            
            int main(void)
            {
                log_message("x = %d, name = %s", 42, "ada");
                return 0;
            }
            ```
            
            ## C11 新增：并发与泛型
            
            | 特性 | 头文件 | 说明 |
            | --- | --- | --- |
            | 线程 | `<threads.h>` | `thrd_create`/`thrd_join`，返回值 `thrd_success` 等 |
            | 互斥量 | `<threads.h>` | `mtx_init`/`mtx_lock`/`mtx_unlock` |
            | 原子 | `<stdatomic.h>` | `_Atomic`、`atomic_load`/`atomic_store`/`atomic_fetch_add` |
            | UTF 转换 | `<uchar.h>` | `mbrtoc32`、`c32rtomb` 处理 Unicode |
            | 静态断言 | `<assert.h>` | `_Static_assert`，无需运行时 |
            | 泛型选择 | — | `_Generic(expr, type1: ..., ...)` |
            | 不可返回 | `<stdnoreturn.h>` | `noreturn`，C23 改为 `[[noreturn]]` |
            
            `<threads.h>` 的支持参差不齐：glibc 2.28 起提供，macOS 不提供，MSVC 14.28 起可用。可移植的并发代码常直接用 pthread（POSIX）或 `<stdatomic.h>` 加平台线程原语。
            
            C17 在这一层没有改动：`__STDC_VERSION__` 为 `201710L`，头文件集合与 C11 相同，只是修正了一批缺陷。所以「C11 加平台层」的策略在 C17 下同样成立。
            
            ## C23 新增
            
            | 特性 | 头文件 | 说明 |
            | --- | --- | --- |
            | 位操作 | `<stdbit.h>` | `stdc_count_ones`/`stdc_bit_floor` 等，宏实现 |
            | 溢出检查 | `<stdckdint.h>` | `ckd_add(&r, a, b)` 返回非 0 表示溢出 |
            | `va_start` 改进 | `<stdarg.h>` | 允许单参数调用 |
            | 时间分辨率 | `<time.h>` | `timespec_getres` 查询分辨率 |
            | 独占创建 | `<stdio.h>` | `fopen(path, "wx")` 已存在则失败 |
            | 空指针类型 | `<stddef.h>` | `nullptr` 常量与 `nullptr_t` 类型 |
            | 定宽位整数 | `<limits.h>` 相关 | `_BitInt(N)` 类型，`BITINT_MAXWIDTH` 上限宏 |
            | UTF-8 字面量 | — | `u8"..."` 的类型改为 `char8_t[]` |
            | 二进制格式 | `<stdio.h>` | `printf` 的 `%b`，`<inttypes.h>` 的 `PRIb64` |
            
            ## 「该用哪个版本」
            
            | 场景 | 建议标准 | 理由 |
            | --- | --- | --- |
            | 老编译器或旧嵌入式工具链 | C89 | 唯一保证到处可编译的基线 |
            | 需要 `int64_t`、`<stdint.h>`、逐行注释 | C99 | 定宽整数与 VLA；VLA 有栈溢出风险，建议禁用 |
            | 需要线程与原子 | C11 | `<threads.h>` 与 `<stdatomic.h>` 齐备 |
            | 新项目（GCC 15 / Clang 20） | C23 | `auto`、`nullptr`、`constexpr`、`[[nodiscard]]` 让代码更短更安全 |
            | 跨平台生产代码 | C11 + 平台层 | 避开 C23 中 libc 覆盖不一致的扩展 |
            
            ::: key 版本选择的经验法则
            "标准决定语法，libc 决定函数"。编译器的 `-std=c23` 代表语法层面可用，具体函数要看目标系统的 libc：`%b` 需要 C23 的 printf 实现，`<stdbit.h>` 需要 libc 提供头文件。产线代码在 CMake 里显式 `set(CMAKE_C_STANDARD 23)`，并给旧环境留一份 `__STDC_VERSION__` 判断的降级实现。
            :::
            
            ## 常见误用速查表
            
            | 误用 | 后果 | 正确做法 |
            | --- | --- | --- |
            | `char c = fgetc(f)` | `0xFF` 字节与 EOF 混淆 | 存进 `int` |
            | `while (!feof(f))` | 多处理一次 | 看 `fread`/`fgets` 返回值 |
            | `printf("%d", size_t_value)` | 截断或 UB | `%zu` |
            | `strtok` 用于线程或嵌套 | 状态被覆盖 | `strtok_r` |
            | `qsort` 比较函数返回 `a - b` | 溢出排错序 | `(a > b) - (a < b)` |
            | `atoi` 解析用户输入 | 无法检测错误 | `strtol` + `errno` + `endptr` |
            | `isdigit(c)` 传 `char` | 负值越界 | 转 `unsigned char` |
            | 信号处理函数里 `printf` | 死锁或未定义行为 | 只置 `sig_atomic_t` 标志 |
            | `setlocale` 忘记恢复 | 输出格式随环境变化 | 机械输出前切回 `"C"` |
            | `longjmp` 跳过清理逻辑 | 资源泄漏 | 优先返回值传错误 |
            
            ## 小结
            
            - 标准库按版本冻结：C89 → C99 → C11 → C17（缺陷修复）→ C23，语法看编译器、函数看 libc。
            - `<stdio.h>` 的错误几乎都和「把返回值存成 `char`」或「用 `feof` 判断循环」有关。
            - `<inttypes.h>` 的 `PRId64`/`PRIxPTR` 是打印定宽整数的唯一可移植方式，C23 补齐了 `PRIb64` 二进制格式。
            - locale 会改变浮点输出与输入解析，机器可读格式必须在 `"C"` locale 下生成。
            - `<threads.h>` 与 `<stdatomic.h>` 在 C11 引入，但平台支持不一，需按目标平台验证。
            - C23 加入 `<stdbit.h>`、`<stdckdint.h>`、`va_start` 单参数、`timespec_getres`、`fopen` 的 `x` 模式与 `nullptr_t`。
            - 标准决策按目标环境走：最宽兼容用 C89，现代新项目用 C23，跨平台生产代码取 C11 加平台层。
            - 速查表的 10 条误用覆盖了标准库日常出错的大部分场景，写代码时逐条对照。
            
            ## 本关速查
            - "标准决定语法，libc 决定函数"。
            
            > 本关改编自《C 语言学习手册》第 14 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            
            int main(void)
            {
                /* 一次调用拿到「字符 + 是否失败」的组合，避免 feof 误用 */
                int c;
                size_t bytes = 0;
                while ((c = getchar()) != EOF) {
                    ++bytes;
                    if (c == '\n')
                        break;   /* 只读一行 */
                }
                if (ferror(stdin)) {
                    perror("stdin");
                    return 1;
                }
                printf("read %zu bytes\n", bytes);
                return 0;
            }
            """,
            DemoExpected: "read 0 bytes",
            DemoSource: "auto:block1",
            Diagram: null,
            Sources:
            [
                new("https://en.cppreference.com/w/c/header", "cppreference：C 标准库头文件", "事实核对"),
                new("https://en.cppreference.com/w/c", "cppreference：C 参考总览", "讲法参考"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 15,
            Key: "c/15-system",
            Title: "系统编程与嵌入式",
            Summary: "文件描述符、POSIX 系统调用、进程与线程、网络 socket 的最小骨架，以及嵌入式 C 的限制与常见写法。",
            BodyMd: """
            > 导读：文件描述符、POSIX 系统调用、进程与线程、网络 socket 的最小骨架，以及嵌入式 C 的限制与常见写法。
            
            ![客栈小剧场 · 系统编程与嵌入式](course/c/15-system.png)
            
            ![概念图解](course/diagrams/c-process.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            C 没有「标准框架」，只有 C 标准库。它很克制：不提供网络、线程（C11 才加）、容器与 JSON，但提供了所有底层积木。这一章讲系统编程里最常用的 POSIX 接口，以及嵌入式里需要特别注意的地方。
            
            ## 文件描述符
            
            Unix 的「一切皆文件」体现在文件描述符（fd）上：一个非负整数，代表打开的文件、管道、socket 或设备。
            
            ```text
            0  stdin
            1  stdout
            2  stderr
            3+ 你自己打开的
            ```
            
            | 标准 IO（`FILE *`） | 系统调用（`int fd`） | 说明 |
            | --- | --- | --- |
            | `fopen` | `open` | 打开 |
            | `fread` / `fwrite` | `read` / `write` | 读写 |
            | `fclose` | `close` | 关闭 |
            | `fseek` | `lseek` | 定位 |
            | 带缓冲 | 无缓冲 | 系统调用更直接 |
            
            标准 IO 有缓冲与格式化，系统调用更底层、更可控。写网络服务、设备驱动接口时用系统调用；写普通文件处理用 `FILE *` 更方便。
            
            ```c
            #define _POSIX_C_SOURCE 200809L
            #include <fcntl.h>
            #include <stdio.h>
            #include <unistd.h>
            
            int main(void)
            {
                int fd = open("data.txt", O_RDONLY);
                if (fd < 0) {
                    perror("open");
                    return 1;
                }
                char buf[4096];
                ssize_t n;
                while ((n = read(fd, buf, sizeof buf)) > 0) {
                    if (write(STDOUT_FILENO, buf, (size_t)n) != n) {
                        perror("write");
                        break;
                    }
                }
                if (n < 0) perror("read");
                close(fd);
                return 0;
            }
            ```
            
            ::: warn read / write 可能只处理一部分
            `read` 返回的字节数可能小于请求的（网络、管道尤其常见），`write` 也可能短写。**必须循环直到处理完或出错**，这是服务端代码最常见的 bug 之一。
            :::
            
            ## 进程与信号
            
            ```c
            #define _POSIX_C_SOURCE 200809L
            #include <stdio.h>
            #include <sys/wait.h>
            #include <unistd.h>
            
            int main(void)
            {
                pid_t pid = fork();
                if (pid < 0) {
                    perror("fork");
                    return 1;
                }
                if (pid == 0) {
                    execlp("echo", "echo", "from child", (char *)NULL);
                    _exit(127);   /* exec 失败才走到这里 */
                }
                int status = 0;
                waitpid(pid, &status, 0);
                if (WIFEXITED(status)) {
                    printf("child exit code = %d\n", WEXITSTATUS(status));
                }
                return 0;
            }
            ```
            
            | 接口 | 作用 |
            | --- | --- |
            | `fork` | 复制当前进程 |
            | `exec*` | 替换为新程序 |
            | `waitpid` / `WIFEXITED` | 回收子进程、读退出码 |
            | `kill` / `signal` / `sigaction` | 发信号、装处理器 |
            | `pipe` / `mkfifo` | 管道 |
            
            ## 线程与同步
            
            ```c
            #define _POSIX_C_SOURCE 200809L
            #include <pthread.h>
            #include <stdio.h>
            
            static pthread_mutex_t mu = PTHREAD_MUTEX_INITIALIZER;
            static int counter = 0;
            
            static void *worker(void *arg)
            {
                (void)arg;
                for (int i = 0; i < 100000; ++i) {
                    pthread_mutex_lock(&mu);
                    counter++;
                    pthread_mutex_unlock(&mu);
                }
                return NULL;
            }
            
            int main(void)
            {
                pthread_t a, b;
                pthread_create(&a, NULL, worker, NULL);
                pthread_create(&b, NULL, worker, NULL);
                pthread_join(a, NULL);
                pthread_join(b, NULL);
                printf("%d\n", counter);
                return 0;
            }
            ```
            
            ```bash
            gcc -std=c23 -Wall -Wextra -pthread main.c -o app
            ```
            
            条件变量用于「等某个条件成立」，必须配合互斥锁，且用 `while` 而不是 `if` 判断条件（防止虚假唤醒）：
            
            ```c
            pthread_mutex_lock(&mu);
            while (!ready) {
                pthread_cond_wait(&cv, &mu);
            }
            /* 条件成立，做事情 */
            pthread_mutex_unlock(&mu);
            ```
            
            ## Socket 最小骨架
            
            ```c
            #define _POSIX_C_SOURCE 200809L
            #include <arpa/inet.h>
            #include <stdio.h>
            #include <string.h>
            #include <sys/socket.h>
            #include <unistd.h>
            
            int main(void)
            {
                int s = socket(AF_INET, SOCK_STREAM, 0);
                if (s < 0) { perror("socket"); return 1; }
            
                int on = 1;
                setsockopt(s, SOL_SOCKET, SO_REUSEADDR, &on, sizeof on);
            
                struct sockaddr_in addr = {0};
                addr.sin_family = AF_INET;
                addr.sin_addr.s_addr = htonl(INADDR_ANY);
                addr.sin_port = htons(8080);
            
                if (bind(s, (struct sockaddr *)&addr, sizeof addr) < 0) {
                    perror("bind");
                    return 1;
                }
                if (listen(s, 16) < 0) { perror("listen"); return 1; }
            
                puts("listening on :8080");
                for (;;) {
                    int c = accept(s, NULL, NULL);
                    if (c < 0) continue;
                    const char *msg = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nOK";
                    write(c, msg, strlen(msg));
                    close(c);
                }
            }
            ```
            
            真实的服务器还要处理：非阻塞 IO 与 `epoll`、超时、半关闭、SIGPIPE（写已关闭的连接会收到信号导致进程退出，需 `signal(SIGPIPE, SIG_IGN)`）。
            
            ## 嵌入式 C 的特别之处
            
            | 限制 | 影响 | 应对 |
            | --- | --- | --- |
            | 没有操作系统 | 不能用 `malloc`、`printf` | 静态分配、自己实现输出 |
            | 内存极小（KB 级） | 栈溢出风险高 | 控制局部数组大小、避免深递归 |
            | 没有浮点单元 | 浮点运算很慢 | 定点运算 |
            | 编译器扩展 | 依赖 `__attribute__`、内联汇编 | 用 `#ifdef` 区分 |
            | 中断与主循环 | 共享变量会被中断修改 | `volatile` + 临界区 |
            | 没有标准库 | 需要 `newlib-nano` 等裁剪库 | 提供 `_sbrk` 等桩函数 |
            
            ```c
            #include <stdint.h>
            
            #define BASE 0x40020000UL
            #define GPIOA ((volatile uint32_t *)BASE)
            
            /* 置位第 5 位 */
            static void led_on(void)
            {
                GPIOA[3] |= (1u << 5);   /* 简化示意：实际按手册的 ODR 偏移 */
            }
            
            /* 被中断修改的变量必须 volatile */
            static volatile uint8_t irq_flag = 0;
            ```
            
            ```c
            #define BUF_SIZE 256
            
            typedef struct {
                uint8_t buf[BUF_SIZE];
                volatile uint16_t head;
                volatile uint16_t tail;
            } ring_t;
            
            static inline bool ring_put(ring_t *r, uint8_t b)
            {
                uint16_t n = (uint16_t)((r->head + 1) % BUF_SIZE);
                if (n == r->tail) return false;   /* 满 */
                r->buf[r->head] = b;
                r->head = n;
                return true;
            }
            ```
            
            ::: tip volatile 只解决「编译器优化」，不解决「原子性」
            `volatile` 告诉编译器每次都去读内存，但它**不保证读-改-写是原子的**。主循环与中断共享的 16 位计数器在 8 位 MCU 上仍可能读到一半改一半，需要用锁标志位或关中断保护。
            :::
            
            ## 编译期与运行时的边界
            
            | 你需要什么 | 用什么 |
            | --- | --- |
            | 固定的缓冲区 | 静态数组 / `static` |
            | 变长但可预测 | 固定上限 + 长度检查 |
            | 真正动态 | `malloc`（了解堆碎片风险） |
            | 超长生命周期 | 静态分配或内存池 |
            | 中断上下文 | 静态分配，不用 `malloc` |
            
            嵌入式里 `malloc` 最大的问题不是慢，而是**碎片**：运行几个月后，虽然总空闲内存够，但找不到连续的一块。
            
            ## 小结
            
            - fd 是 Unix 的资源句柄，标准 IO 带缓冲，系统调用更底层；
            - `read` / `write` 可能短读短写，必须循环；
            - 进程三件套 `fork` / `exec` / `waitpid`，信号用 `sigaction`；
            - 线程同步用互斥锁 + 条件变量，条件判断要用 `while`；
            - socket 服务器要处理 SIGPIPE 与非阻塞；
            - 嵌入式避免 `malloc`，共享变量用 `volatile` + 临界区；
            - `volatile` 不等于原子操作。
            
            下一章讲工程化与最佳实践。
            
            ## 本关速查
            - 文件描述符
            - 进程与信号
            - 线程与同步
            - Socket 最小骨架
            
            > 本关改编自《C 语言学习手册》第 15 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            
            int main(void)
            {
                const char *path = "inn-note.txt";
                FILE *out = fopen(path, "w");
                if (out == NULL) return 1;
                fputs("tea 12\n", out);
                fclose(out);
            
                FILE *in = fopen(path, "r");
                if (in == NULL) return 1;
                char line[64];
                while (fgets(line, sizeof line, in) != NULL)
                    fputs(line, stdout);
                fclose(in);
                remove(path);
                return 0;
            }
            """,
            DemoExpected: "tea 12",
            DemoSource: "fallback",
            Diagram: "c-process",
            Sources:
            [
                new("https://learn.microsoft.com/en-us/windows/win32/api/", "Microsoft：Win32 API 文档", "讲法参考"),
                new("https://man7.org/linux/man-pages/man2/syscalls.2.html", "Linux man-pages：系统调用", "事实核对"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 16,
            Key: "c/16-project",
            Title: "工程化与最佳实践",
            Summary: "头文件与源文件的组织、接口设计、错误处理约定、日志与断言、静态分析、代码格式化与 CI，把脚本级 C 变成工程级 C。",
            BodyMd: """
            > 导读：头文件与源文件的组织、接口设计、错误处理约定、日志与断言、静态分析、代码格式化与 CI，把脚本级 C 变成工程级 C。
            
            ![客栈小剧场 · 工程化与最佳实践](course/c/16-project.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            ﻿能编译的 C 和能维护的 C 是两回事。这一章讲工程化：头文件怎么分、接口怎么设计、错误怎么传、日志与断言怎么写、静态分析与 CI 怎么配。
            
            ## 目录结构
            
            ```text
            project/
            ├── include/            # 对外公开的头文件
            │   └── project/
            │       ├── list.h
            │       └── vec.h
            ├── src/                # 内部实现与私有头文件
            │   ├── list.c
            │   ├── vec.c
            │   ├── util_internal.h
            │   └── main.c
            ├── tests/
            │   ├── test_list.c
            │   └── test_vec.c
            ├── third_party/
            ├── Makefile
            └── README.md
            ```
            
            原则：
            
            - **公开头文件只放接口**，实现细节放 `src/` 里的私有头；
            - 头文件用统一的 include guard，名字带项目前缀；
            - 内部函数加 `static`，减少符号污染。
            
            ## 头文件规范
            
            ```c
            #ifndef PROJECT_LIST_H
            #define PROJECT_LIST_H
            
            #include <stddef.h>
            
            #ifdef __cplusplus
            extern "C" {
            #endif
            
            typedef struct ProjectList ProjectList;
            
            ProjectList *project_list_create(void);
            void project_list_destroy(ProjectList *list);
            bool project_list_push(ProjectList *list, int value);
            size_t project_list_size(const ProjectList *list);
            
            #ifdef __cplusplus
            }
            #endif
            
            #endif /* PROJECT_LIST_H */
            ```
            
            几个要点：
            
            | 做法 | 原因 |
            | --- | --- |
            | `#ifndef` guard | 避免重复包含 |
            | `extern "C"` | 让 C++ 能链接 C 库 |
            | **不透明指针**（`typedef struct X X;`） | 隐藏内部布局，修改实现不破坏 ABI |
            | `const` 修饰只读参数 | 明确接口语义 |
            | 所有声明都在头文件，且函数有原型 | 避免隐式声明 |
            
            ::: warn 头文件里不要写函数定义
            头文件里写非 `inline`、非 `static` 的函数，被多个 `.c` 包含时会**重复定义**，链接报 `multiple definition`。要写就写 `static inline`。
            :::
            
            ## 接口设计
            
            | 原则 | 反面例子 | 正面做法 |
            | --- | --- | --- |
            | 单一职责 | `do_everything()` | 拆成 `parse` / `validate` / `store` |
            | 参数不超过 5 个 | 一堆 `int` 参数 | 用配置结构体 |
            | 明确所有权 | 不知道返回的指针该不该 free | 文档写明「调用者负责释放」 |
            | 一致的错误返回 | 有的返回 -1，有的返回 NULL | 统一 `bool` 或错误码枚举 |
            | 不暴露内部布局 | 结构体字段直接给调用者改 | 不透明指针 + 访问函数 |
            
            ```c
            typedef struct {
                size_t max_connections;
                int timeout_ms;
                bool tls;
                const char *cert_path;
            } ServerConfig;
            
            Server *server_create(const ServerConfig *cfg);
            ```
            
            ## 错误处理约定
            
            C 没有异常，错误传递要选一种风格并贯彻到底：
            
            | 风格 | 示例 | 适合 |
            | --- | --- | --- |
            | 返回错误码 + 出参 | `int parse(const char *s, int *out)` | 需要区分多种错误 |
            | 返回 `bool` | `bool init(Thing *t)` | 只有成功/失败 |
            | 返回指针，`NULL` 表示失败 | `Obj *obj_new(void)` | 工厂函数 |
            | `errno` 风格 | 返回 -1，置 `errno` | 仿 POSIX，函数签名简单 |
            
            ```c
            typedef enum {
                PARSE_OK = 0,
                PARSE_EMPTY,
                PARSE_RANGE,
                PARSE_SYNTAX,
            } ParseResult;
            
            ParseResult parse_int(const char *s, int *out)
            {
                if (!s || !*s) return PARSE_EMPTY;
                errno = 0;
                char *end = NULL;
                long v = strtol(s, &end, 10);
                if (errno == ERANGE || v < INT_MIN || v > INT_MAX) return PARSE_RANGE;
                if (*end != '\0') return PARSE_SYNTAX;
                *out = (int)v;
                return PARSE_OK;
            }
            ```
            
            **清理路径**要用 `goto`，这是 C 里唯一合理的 goto 用法：
            
            ```c
            bool do_work(void)
            {
                bool ok = false;
                FILE *f = NULL;
                char *buf = NULL;
            
                f = fopen("data.txt", "rb");
                if (!f) goto done;
            
                buf = malloc(4096);
                if (!buf) goto done;
            
                if (fread(buf, 1, 4096, f) == 0 && ferror(f)) goto done;
            
                ok = true;
            
            done:
                free(buf);
                if (f) fclose(f);
                return ok;
            }
            ```
            
            ## 日志与断言
            
            ```c
            #ifndef LOG_H
            #define LOG_H
            
            #include <stdio.h>
            
            typedef enum { LOG_DEBUG, LOG_INFO, LOG_WARN, LOG_ERROR } LogLevel;
            
            void log_set_level(LogLevel level);
            void log_write(LogLevel level, const char *file, int line,
                           const char *fmt, ...);
            
            #define LOGD(...) log_write(LOG_DEBUG, __FILE__, __LINE__, __VA_ARGS__)
            #define LOGI(...) log_write(LOG_INFO, __FILE__, __LINE__, __VA_ARGS__)
            #define LOGW(...) log_write(LOG_WARN, __FILE__, __LINE__, __VA_ARGS__)
            #define LOGE(...) log_write(LOG_ERROR, __FILE__, __LINE__, __VA_ARGS__)
            
            #endif
            ```
            
            | 用途 | 工具 |
            | --- | --- |
            | 调试期检查 | `assert(cond)`，`NDEBUG` 时被移除 |
            | 发布期不可违反的约束 | 自己写检查并返回错误 |
            | 编译期检查布局 | `static_assert` |
            | 用户可见的日志 | 写 stderr 或日志文件 |
            
            ::: danger 不要把副作用写在 assert 里
            `assert(open_file(&f) > 0);` 在 Release 构建（定义了 `NDEBUG`）时整句被删掉，文件根本不会打开。**assert 里只放纯检查**。
            :::
            
            ## 静态分析与格式化
            
            | 工具 | 作用 | 命令 |
            | --- | --- | --- |
            | clang-format | 统一代码风格 | `clang-format -i src/*.c` |
            | clang-tidy | 静态检查与重构建议 | `clang-tidy src/*.c -- -std=c23` |
            | cppcheck | 轻量静态分析 | `cppcheck --enable=all src` |
            | gcc `-fanalyzer` | GCC 自带的路径分析 | `gcc -fanalyzer src/*.c` |
            | scan-build | clang 静态分析器 | `scan-build make` |
            
            ```ini
            BasedOnStyle: LLVM
            IndentWidth: 4
            ColumnLimit: 80
            AllowShortFunctionsOnASingleLine: Empty
            PointerAlignment: Right
            ```
            
            CI 里至少要跑：编译（全警告）、静态分析、单元测试、ASan 版本测试。
            
            ## CI 配置
            
            ```text
            name: ci
            
            on: [push, pull_request]
            
            jobs:
              build:
                runs-on: ubuntu-latest
                strategy:
                  matrix:
                    cc: [gcc, clang]
                    std: [c11, c23]
                steps:
                  - uses: actions/checkout@v4
                  - run: sudo apt-get update && sudo apt-get install -y cppcheck
                  - name: Build
                    run: |
                      make CC=${{ matrix.cc }} CFLAGS="-std=${{ matrix.std }} \
                        -Wall -Wextra -Wpedantic -Werror"
                  - name: Sanitizers
                    run: |
                      make CC=${{ matrix.cc }} CFLAGS="-std=${{ matrix.std }} \
                        -g -O1 -fsanitize=address,undefined" clean all
                      make test
                  - name: Static analysis
                    run: cppcheck --error-exitcode=1 --enable=warning,style src
            ```
            
            `-Werror` 在 CI 里很有用：警告当错误，避免「警告越积越多」。
            
            ## 代码评审清单
            
            | 检查项 | 关注什么 |
            | --- | --- |
            | 内存 | 每个 `malloc` 有对应的 `free`，失败分支有没有泄漏 |
            | 边界 | 数组下标、`strcpy` 长度、循环上下界 |
            | 返回值 | `malloc`、`read`、`fopen` 是否检查 |
            | 类型 | 有符号/无符号混用、隐式截断、格式串 |
            | 所有权 | 函数返回的指针谁负责释放，写清楚 |
            | 并发 | 共享变量保护、锁顺序 |
            | 可移植性 | 依赖了哪个平台头文件、是否用了 GNU 扩展 |
            
            ## 小结
            
            - 公开头文件只放接口，内部实现放 `src/` 并用 `static`；
            - 用不透明指针隐藏实现，写清所有权；
            - 错误处理选一种风格贯彻到底，清理路径用 `goto`；
            - 日志分级别，assert 里不放副作用；
            - 用 clang-format、clang-tidy、cppcheck 把规范自动化；
            - CI 矩阵覆盖 gcc/clang × C11/C23，并跑 sanitizer；
            - 评审重点看内存、边界、返回值与所有权。
            
            下一章讲调试、测试与性能：怎么把段错误找出来。
            
            ## 本关速查
            - 目录结构
            - 头文件规范
            - 接口设计
            - 错误处理约定
            
            > 本关改编自《C 语言学习手册》第 16 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <assert.h>
            #include <stdio.h>
            
            static int add(int a, int b)
            {
                return a + b;
            }
            
            int main(void)
            {
                assert(add(2, 3) == 5);
                printf("project check: add(2,3)=%d\n", add(2, 3));
                return 0;
            }
            """,
            DemoExpected: "project check: add(2,3)=5",
            DemoSource: "fallback",
            Diagram: null,
            Sources:
            [
                new("https://www.gnu.org/software/make/manual/make.html", "GNU Make 手册", "讲法参考"),
                new("https://cmake.org/cmake/help/latest/", "CMake 官方文档", "事实核对"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 17,
            Key: "c/17-debug-test",
            Title: "调试、测试与性能",
            Summary: "GDB 与 lldb 的常用操作、valgrind 与 sanitizer、单元测试框架、性能剖析，以及一次真实的段错误排查全过程。",
            BodyMd: """
            > 导读：GDB 与 lldb 的常用操作、valgrind 与 sanitizer、单元测试框架、性能剖析，以及一次真实的段错误排查全过程。
            
            ![客栈小剧场 · 调试、测试与性能](course/c/17-debug-test.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            C 程序崩溃时往往只给一句 `Segmentation fault`，没有堆栈、没有行号。这一章把调试工具、测试框架与性能分析串起来，并用一个真实案例走一遍排错流程。
            
            ## 段错误的排查流程
            
            ```text
            程序崩溃
              → 1. 用 ASan 重编跑一遍，拿到出错文件与行号
              → 2. 用 gdb 复现，查看调用栈与变量
              → 3. 用 valgrind 查是否越界 / 释放后用 / 泄漏
              → 4. 回到代码确认逻辑
              → 5. 写一个能复现的最小测试
            ```
            
            ```bash
            gcc -std=c23 -g -O0 -fsanitize=address,undefined crash.c -o crash
            ./crash
            ```
            
            ASan 的输出会直接告诉你：
            
            ```text
            ==12345==ERROR: AddressSanitizer: heap-buffer-overflow
            READ of size 4 at 0x602000000010 thread T0
                #0 0x401234 in get_at crash.c:12
                #1 0x4012ab in main crash.c:20
            0x602000000010 is located 0 bytes after 10-byte region
            ```
            
            | 关键字 | 含义 |
            | --- | --- |
            | `heap-buffer-overflow` | 堆上越界读写 |
            | `stack-buffer-overflow` | 栈上越界（常见大数组下标） |
            | `use-after-free` | 释放后继续使用 |
            | `double-free` | 重复释放 |
            | `global-buffer-overflow` | 全局数组越界 |
            | `LeakSanitizer: detected memory leaks` | 内存泄漏 |
            
            ## GDB 常用操作
            
            ```bash
            gcc -std=c23 -g -O0 app.c -o app
            gdb ./app
            ```
            
            | 命令 | 作用 |
            | --- | --- |
            | `run` / `r` | 运行 |
            | `b main` / `b file.c:42` | 断点 |
            | `next` / `n` | 单步（不进函数） |
            | `step` / `s` | 单步（进函数） |
            | `finish` | 执行到当前函数返回 |
            | `bt` | 打印调用栈 |
            | `frame N` | 切到第 N 帧 |
            | `p var` / `p *ptr` | 打印变量 |
            | `x/16xw ptr` | 按 16 个 4 字节十六进制看内存 |
            | `info locals` | 当前所有局部变量 |
            | `watch var` | 变量变化时停下 |
            | `continue` / `c` | 继续 |
            
            ```text
            Program received signal SIGSEGV, Segmentation fault.
            0x0000000000401149 in get_at (arr=0x0, i=3) at crash.c:7
            7           return arr[i];
            (gdb) bt
            #0  get_at (arr=0x0, i=3) at crash.c:7
            #1  main () at crash.c:20
            (gdb) p arr
            $1 = (int *) 0x0
            ```
            
            一眼就能看出：`arr` 是空指针，调用方传了 `NULL`。
            
            ## 一个完整的排错案例
            
            假设程序处理一批订单，运行一段时间后随机崩溃：
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            typedef struct {
                char *name;
                int qty;
            } Order;
            
            static Order *new_order(const char *name, int qty)
            {
                Order *o = malloc(sizeof *o);
                if (!o) return NULL;
                o->name = malloc(strlen(name) + 1);
                if (!o->name) { free(o); return NULL; }
                strcpy(o->name, name);
                o->qty = qty;
                return o;
            }
            
            static void free_order(Order *o)
            {
                free(o);            /* 泄漏了 o->name */
            }
            
            int main(void)
            {
                for (int i = 0; i < 1000; ++i) {
                    Order *o = new_order("widget", i);
                    if (!o) break;
                    free_order(o);
                }
                puts("done");
                return 0;
            }
            ```
            
            ```bash
            gcc -std=c23 -g -O0 -fsanitize=address buggy.c -o buggy
            ./buggy
            ```
            
            ASan 会报 `LeakSanitizer: detected memory leaks`，并给出泄漏点：`new_order` 里的 `malloc`。修复：
            
            ```c
            static void free_order(Order *o)
            {
                if (!o) return;
                free(o->name);      /* 先释放成员 */
                free(o);            /* 再释放结构体 */
            }
            ```
            
            **规律**：结构体持有指针时，释放要「由内到外」；分配要「由外到内」。这与第 12 章的所有权约定是同一件事。
            
            ## 单元测试
            
            C 没有内置测试框架，常用的有 Unity（嵌入式常用）、CMocka、Check、以及自己写断言宏。
            
            ```c
            #include <stdio.h>
            #include <string.h>
            
            static int failures = 0;
            
            #define CHECK(cond)                                                   \
                do {                                                              \
                    if (!(cond)) {                                                \
                        fprintf(stderr, "%s:%d: CHECK failed: %s\n",              \
                                __FILE__, __LINE__, #cond);                       \
                        failures++;                                               \
                    }                                                             \
                } while (0)
            
            #define CHECK_EQ_INT(a, b)                                            \
                do {                                                              \
                    int _a = (a), _b = (b);                                       \
                    if (_a != _b) {                                               \
                        fprintf(stderr, "%s:%d: %d != %d\n",                      \
                                __FILE__, __LINE__, _a, _b);                      \
                        failures++;                                               \
                    }                                                             \
                } while (0)
            
            static void test_parse_int(void);
            static void test_vec_push(void);
            
            int main(void)
            {
                test_parse_int();
                test_vec_push();
                printf(failures ? "FAILED %d\n" : "PASSED\n", failures);
                return failures ? 1 : 0;
            }
            ```
            
            用 Unity 时：
            
            ```c
            void test_push_grows_capacity(void)
            {
                IntVec v;
                vec_init(&v);
                for (int i = 0; i < 100; ++i) {
                    TEST_ASSERT_TRUE(vec_push(&v, i));
                }
                TEST_ASSERT_EQUAL_INT(100, v.len);
                vec_free(&v);
            }
            ```
            
            测试要覆盖：正常路径、边界（空、满、最大）、错误路径（分配失败、非法参数）、以及**内存安全**（在测试里启用 ASan）。
            
            ## 性能分析
            
            | 工具 | 用途 | 命令 |
            | --- | --- | --- |
            | `perf` | CPU 采样与热点 | `perf record ./app && perf report` |
            | `gprof` | 函数级耗时 | `-pg` 编译后运行 |
            | `valgrind --tool=callgrind` | 指令级计数 | `callgrind_annotate` |
            | `time` | 粗略计时 | `/usr/bin/time -v ./app` |
            | `gdb` 的 `starti` | 单步查看启动 | - |
            
            ```bash
            perf record -g ./app
            perf report --stdio | head -40
            ```
            
            **先测量再优化**。常见的 C 性能问题来源：
            
            | 问题 | 典型表现 | 优化 |
            | --- | --- | --- |
            | 缓存不友好 | 链表遍历慢、随机访问数组慢 | 改连续数组、按结构拆分 |
            | 频繁 malloc | 初始化与循环慢 | 内存池、批量分配 |
            | 重复计算 | CPU 热点在纯计算函数 | 预计算、查表 |
            | 字符串拼接 | `strcat` 在循环里 | 先算长度再 memcpy |
            | 系统调用过多 | 读写小块数据 | 加缓冲、批量读写 |
            
            ## 核心转储（core dump）
            
            ```bash
            ulimit -c unlimited
            cat /proc/sys/kernel/core_pattern
            ```
            
            ```bash
            gdb ./app core
            (gdb) bt
            (gdb) info registers
            ```
            
            线上崩溃时，core 文件是最完整的现场：调用栈、寄存器、内存都在。CI 或容器里注意给 `ulimit -c` 配上。
            
            ## 小结
            
            - 崩溃先上 ASan，报错直接给文件和行号；
            - gdb 的 `bt`、`p`、`x` 是查看现场的核心；
            - 结构体持有指针时，释放顺序由内到外；
            - C 测试框架用 Unity/CMocka，或自写断言宏；
            - 性能先 `perf` 采样，再针对缓存、分配、字符串优化；
            - 开启 core dump，线上崩溃可用 gdb 分析现场。
            
            下一章讲 C 语言经典陷阱与未定义行为。
            
            ## 本关速查
            - 段错误的排查流程
            - GDB 常用操作
            - 一个完整的排错案例
            - 单元测试
            
            > 本关改编自《C 语言学习手册》第 17 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            typedef struct {
                char *name;
                int qty;
            } Order;
            
            static Order *new_order(const char *name, int qty)
            {
                Order *o = malloc(sizeof *o);
                if (!o) return NULL;
                o->name = malloc(strlen(name) + 1);
                if (!o->name) { free(o); return NULL; }
                strcpy(o->name, name);
                o->qty = qty;
                return o;
            }
            
            static void free_order(Order *o)
            {
                free(o);            /* 泄漏了 o->name */
            }
            
            int main(void)
            {
                for (int i = 0; i < 1000; ++i) {
                    Order *o = new_order("widget", i);
                    if (!o) break;
                    free_order(o);
                }
                puts("done");
                return 0;
            }
            """,
            DemoExpected: "done",
            DemoSource: "auto:block6",
            Diagram: null,
            Sources:
            [
                new("https://sourceware.org/gdb/documentation/", "GDB 官方文档", "讲法参考"),
                new("https://github.com/google/sanitizers/wiki/AddressSanitizer", "AddressSanitizer Wiki", "事实核对"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 18,
            Key: "c/18-pitfalls",
            Title: "经典陷阱与未定义行为",
            Summary: "未定义行为、整数溢出、悬垂指针、缓冲区溢出、对齐与别名、序列点，按「为什么会炸」组织，每条给出防御写法。",
            BodyMd: """
            > 导读：未定义行为、整数溢出、悬垂指针、缓冲区溢出、对齐与别名、序列点，按「为什么会炸」组织，每条给出防御写法。
            
            ![客栈小剧场 · 经典陷阱与未定义行为](course/c/18-pitfalls.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            这一章按「为什么会炸」组织：每一条都是真实项目里出过事的写法，给出原因、后果与防御方式。C 的很多问题不是「写错了」，而是「写对了但属于未定义行为」。
            
            ## 先认识未定义行为
            
            **未定义行为（Undefined Behavior，UB）** 是指标准完全不规定结果的情况：编译器可以生成任意代码，程序可以崩溃、可以「看起来正常」、也可以换个优化等级就出错。
            
            ```c
            int x = INT_MAX;
            x = x + 1;          /* UB：可能变成 INT_MIN，也可能被优化掉 */
            printf("%d\n", x);  /* 优化后这段可能整段消失 */
            ```
            
            UB 的可怕之处在于**编译器可以假设它不会发生**，于是做出不合直觉的优化：
            
            ```c
            int abs_value(int x) {
                if (x < 0) x = -x;   /* -INT_MIN 是 UB */
                return x;
            }
            /* 编译器可能认为 x 不可能为负之外的情况，直接优化掉比较 */
            ```
            
            | 常见 UB 类别 | 例子 |
            | --- | --- |
            | 有符号溢出 | `INT_MAX + 1` |
            | 除零 / 取模零 | `1 / 0`、`x % 0` |
            | 越界访问 | `a[n]`、`*(p + n)` 超出对象 |
            | 解引用空指针 | `*p` 且 `p == NULL` |
            | 悬垂指针 | `free(p)` 后再用 `*p` |
            | 未初始化读取 | `int x; return x;` |
            | 序列点违规 | `i = i++ + ++i;`、`printf("%d %d", i++, i++)` |
            | 非法指针运算 | 两个不同数组的指针相减、越界指针加减 |
            | 修改字符串字面量 | `char *s = "abc"; s[0] = 'x';` |
            | 位运算越界 | `1 << 32`（int 只有 32 位） |
            | 错误格式串 | `printf("%d", (long)1);` |
            
            ::: key 一句话
            **只要一段代码在任何一个平台上可能触发 UB，就不要依赖它在当前平台「跑出来了正确结果」。** 用 UBSan 跑一遍是最省事的排查方式。
            :::
            
            ## 整数溢出
            
            ### 有符号与无符号
            
            ```c
            #include <limits.h>
            #include <stdio.h>
            
            int main(void) {
                unsigned u = UINT_MAX;
                u = u + 1;                 /* 回绕成 0，是定义好的 */
                printf("%u\n", u);
            
                int i = INT_MAX;
                /* i = i + 1;  UB，别这么写 */
                if (i > INT_MAX - 1) {     /* 先判断，再运算 */
                    printf("would overflow\n");
                }
                return 0;
            }
            ```
            
            C23 提供了标准的溢出检查：
            
            ```c
            #include <stdckdint.h>
            #include <stdio.h>
            
            int main(void) {
                int r;
                int a = 2147483600, b = 100;
                if (ckd_add(&r, a, b)) {
                    printf("overflow detected\n");
                } else {
                    printf("result = %d\n", r);
                }
                return 0;
            }
            ```
            
            | 函数 | 语义 |
            | --- | --- |
            | `ckd_add(&r, a, b)` | 加法，溢出返回非 0 |
            | `ckd_sub(&r, a, b)` | 减法 |
            | `ckd_mul(&r, a, b)` | 乘法 |
            
            老编译器上没有这个头文件时，用 `__builtin_add_overflow`（GCC/Clang）。
            
            ### 混合比较的坑
            
            ```c
            unsigned int n = 0;
            int i = -1;
            if (i < n) {            /* 为假！i 被转换成无符号的 4294967295 */
                puts("expected");
            }
            ```
            
            规则：有符号与无符号混合运算时，编译器会把有符号转换成无符号（如果无符号的等级不低于有符号）。防御方式是**编译时加 `-Wsign-compare`，尽量用同一种类型，循环计数用 `size_t` 或明确用 `int` 保持一致**。
            
            ## 未初始化变量
            
            ```c
            int x;
            if (x > 0) { ... }     /* UB：x 是垃圾值，还可能是编译器认为不可能的分支 */
            ```
            
            防御：
            
            - 声明时就初始化：`int x = 0;`；
            - 打开 `-Wmaybe-uninitialized`；
            - 用 valgrind 或 MSan（`-fsanitize=memory`）。
            
            ## 数组与缓冲区
            
            ```c
            int a[4];
            for (int i = 0; i <= 4; ++i) {   /* i == 4 时越界 */
                a[i] = i;
            }
            ```
            
            缓冲区溢出是安全漏洞的头号来源：
            
            ```c
            void greet(const char *name) {
                char buf[16];
                strcpy(buf, name);   /* name 超过 15 字节就溢出 */
                printf("hi %s\n", buf);
            }
            ```
            
            ```c
            void greet(const char *name) {
                char buf[16];
                snprintf(buf, sizeof buf, "%s", name);   /* 截断而不是溢出 */
                printf("hi %s\n", buf);
            }
            ```
            
            其他高风险函数：`gets`（已从 C11 移除）、`strcpy`、`strcat`、`sprintf`、`scanf("%s")`。替代方案见第 9 章。
            
            ## 悬垂指针与重复释放
            
            ```c
            int *p = malloc(sizeof(int));
            *p = 42;
            free(p);
            printf("%d\n", *p);   /* UB：内存可能已被重用 */
            p = NULL;              /* 防御：释放后置空 */
            ```
            
            ```c
            free(p);
            free(p);   /* 双重释放，通常直接崩 */
            ```
            
            防御清单：
            
            | 问题 | 防御 |
            | --- | --- |
            | 忘记释放 | 统一所有权约定（第 12 章）、ASan 与 valgrind |
            | 释放后继续用 | `free` 后立即 `p = NULL` |
            | 重复释放 | 只让一个函数负责释放 |
            | 返回局部变量地址 | 用调用者传入缓冲区，或分配堆内存 |
            
            ## 序列点与求值顺序
            
            ```c
            int i = 0;
            i = i++ + ++i;          /* UB */
            printf("%d %d\n", i++, i++);   /* UB */
            ```
            
            规则：**在同一个完整表达式内，不要对同一个对象修改超过一次，也不要在读它的同时改它**。拆成多条语句。
            
            ## 字符串字面量
            
            ```c
            char *s = "hello";
            /* s[0] = 'H';  UB：可能直接段错误 */
            char t[] = "hello";   /* 数组是副本，可修改 */
            t[0] = 'H';
            ```
            
            ## 指针相关
            
            | 写法 | 问题 |
            | --- | --- |
            | `int *p; *p = 1;` | 未初始化指针直接解引用 |
            | `int *p = NULL; *p = 1;` | 空指针解引用 |
            | `free(p); *p = 1;` | 悬垂指针 |
            | `int *q = p + 100;` | 越界指针运算 |
            | `(char *)&x + 1` | 类双关，可能违反严格别名规则 |
            | `int (*p)[4] = &a[0];` 写成 `&a` | 类型不匹配，被当成 `int (*)[4]` |
            
            对齐与别名：
            
            ```c
            float f = 1.0f;
            /* int i = *(int *)&f;  未定义行为：违反严格别名 */
            int i;
            memcpy(&i, &f, sizeof i);   /* 正确：按字节拷贝 */
            ```
            
            ## printf 格式串
            
            这是最高频的「编译不报错、运行时输出乱」问题：
            
            ```c
            long n = 1;
            printf("%d\n", n);          /* 长度修饰符错，读的是 4 字节 */
            size_t s = 0;
            printf("%d\n", s);          /* size_t 要用 %zu */
            
            printf("%s", raw_user_input);  /* 如果输入含 %n，格式化字符串漏洞 */
            ```
            
            | 类型 | 正确格式 |
            | --- | --- |
            | `int` | `%d` |
            | `unsigned` | `%u` |
            | `long` | `%ld` |
            | `long long` | `%lld` |
            | `size_t` | `%zu` |
            | `int64_t` | `%" PRId64 "`（`<inttypes.h>`） |
            | `double` | `%f` / `%g` / `%.2f` |
            | `char *` | `%s` |
            
            防御：打开 `-Wformat=2`，并**永远不要**把用户输入直接当格式串。
            
            ## 切换 fallthrough 与 switch
            
            ```c
            switch (code) {
            case 1:
                do_a();
                /* 忘了 break，会继续执行 case 2 */
            case 2:
                do_b();
                break;
            }
            ```
            
            C23 可以用 `[[fallthrough]]` 明确表示「故意的」：
            
            ```c
            switch (code) {
            case 1:
                do_a();
                [[fallthrough]];
            case 2:
                do_b();
                break;
            }
            ```
            
            ## 未定义行为检查组
            
            | 措施 | 覆盖 |
            | --- | --- |
            | `-Wall -Wextra -Wpedantic` | 大部分语法与类型问题 |
            | `-Wconversion -Wsign-compare` | 隐式转换与符号比较 |
            | `-fsanitize=address` | 越界、悬垂、泄漏 |
            | `-fsanitize=undefined` | 溢出、除零、对齐、空指针 |
            | valgrind | 未初始化读、越界 |
            | `gcc -fanalyzer` / clang-tidy | 静态分析 |
            | 单元测试 + fuzz | 边界输入 |
            
            ## 小结
            
            - UB 比「报错」更危险，因为它让编译器可以随便优化；
            - 有符号溢出是 UB，无符号回绕是定义好的，C23 用 `ckd_check` 家族检测；
            - 有符号与无符号混用比较是最隐蔽的坑之一；
            - 数组越界、`strcpy`、格式化串是最常见的漏洞来源；
            - 释放后置 NULL、统一所有权约定能消灭多数悬垂指针；
            - 同一表达式里不要对同一对象修改多次；
            - 用 sanitizer 与静态分析把 UB 挡在发布前。
            
            最后一章做一次收口：避坑、面试与速查。
            
            ## 本关速查
            - 只要一段代码在任何一个平台上可能触发 UB，就不要依赖它在当前平台「跑出来了正确结果」。
            
            > 本关改编自《C 语言学习手册》第 18 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <limits.h>
            #include <stdio.h>
            
            int main(void) {
                unsigned u = UINT_MAX;
                u = u + 1;                 /* 回绕成 0，是定义好的 */
                printf("%u\n", u);
            
                int i = INT_MAX;
                /* i = i + 1;  UB，别这么写 */
                if (i > INT_MAX - 1) {     /* 先判断，再运算 */
                    printf("would overflow\n");
                }
                return 0;
            }
            """,
            DemoExpected: """
            0
            would overflow
            """,
            DemoSource: "auto:block3",
            Diagram: null,
            Sources:
            [
                new("https://en.cppreference.com/w/c/language/behavior", "cppreference：未定义行为", "事实核对"),
                new("https://en.cppreference.com/w/c/language/arithmetic_types", "cppreference：整数转换", "讲法参考"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 19,
            Key: "c/19-modern-c",
            Title: "C11 / C17 / C23 新特性",
            Summary: "auto 推断、nullptr、constexpr、typeof、初始化改进、attributes、bitint、printf 增强，以及新代码该怎么用。",
            BodyMd: """
            > 导读：auto 推断、nullptr、constexpr、typeof、初始化改进、attributes、bitint、printf 增强，以及新代码该怎么用。
            
            ![客栈小剧场 · C11 / C17 / C23 新特性](course/c/19-modern-c.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            C 标准从 1999 年到 2024 年跨了三个大版本，很多团队还停在 C99，代码里塞满 `#if __STDC_VERSION__` 和宏替代的「新特性」。C23 的改动跨度最大：`auto` 可以推断类型，`nullptr` 成了关键字，`constexpr` 进了语言，`typeof` 被标准化。
            
            这一章按版本讲清楚「现在能写什么」，并给出可以直接抄进新项目模板的写法。所有示例都在 `gcc -std=c23 -Wall -Wextra` 下通过验证；平台差异单独标注。
            
            ## 时间线与 `__STDC_VERSION__`
            
            | 版本 | 发布年份 | `__STDC_VERSION__` | 常用 `-std=` |
            | --- | --- | --- | --- |
            | C89 / C90 | 1989 / 1990 | 未定义（值 0） | `-std=c89` |
            | C95 | 1995 | `199409L` | `-std=iso9899:199409` |
            | C99 | 1999 | `199901L` | `-std=c99` |
            | C11 | 2011 | `201112L` | `-std=c11` |
            | C17 | 2018 | `201710L` | `-std=c17` |
            | C23 | 2024 | `202311L` | `-std=c23`、`gnu23` |
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
            #if defined(__STDC_VERSION__)
                printf("__STDC_VERSION__ = %ldL\n", (long)__STDC_VERSION__);
            #else
                puts("C89/C90: __STDC_VERSION__ 未定义");
            #endif
            
            #if __STDC_VERSION__ >= 202311L
                puts("C23 or later");
            #elif __STDC_VERSION__ >= 201710L
                puts("C17");
            #elif __STDC_VERSION__ >= 201112L
                puts("C11");
            #elif __STDC_VERSION__ >= 199901L
                puts("C99");
            #endif
                return 0;
            }
            ```
            
            ::: note gnu23 与 c23 的区别
            GCC 15 把默认值改成 `-std=gnu23`：语法按 C23，同时打开 GNU 扩展（`typeof`、语句表达式、`__attribute__`、`asm` 等）。写可移植代码用 `-std=c23`；Linux 内核等 GNU 项目用 `gnu23` 没问题，但要在 CI 里对 `c23` 也编一遍，否则扩展依赖会在换编译器时暴露。
            :::
            
            ## C11：泛型、原子、线程
            
            C11 的四个重要特性：`_Generic`（编译期按类型分派）、`_Static_assert`（编译期断言）、匿名结构体与联合、线程与原子。`<threads.h>` 的支持参差不齐：glibc 2.28 起提供完整实现，musl、macOS 不支持，MSVC 较新版本才补齐。
            
            ```c
            #include <assert.h>
            #include <stdatomic.h>
            #include <stdint.h>
            #include <stdio.h>
            #include <stdlib.h>
            
            #define type_name(x) _Generic((x),            \
                int: "int",                               \
                unsigned: "unsigned",                     \
                long: "long",                             \
                double: "double",                         \
                char *: "char*",                          \
                const char *: "const char*",              \
                default: "other")
            
            _Static_assert(sizeof(int64_t) == 8, "需要 64 位 int64_t");
            
            struct vec3 {
                union {
                    struct { double x, y, z; }; /* 匿名结构体 */
                    double v[3];
                };
            };
            
            int main(void)
            {
                int a = 1;
                double b = 2.0;
                char *s = "hi";
                const char *cs = "hi";
                printf("%s %s %s %s\n", type_name(a), type_name(b),
                       type_name(s), type_name(cs));
            
                struct vec3 p = {.x = 1.0, .y = 2.0, .z = 3.0};
                printf("p.v[1] = %.1f\n", p.v[1]);
            
                _Atomic int counter = 0;
                atomic_fetch_add_explicit(&counter, 1, memory_order_relaxed);
                printf("counter = %d\n", atomic_load(&counter));
                return 0;
            }
            ```
            
            C11 还有 `aligned_alloc`（按指定对齐分配内存）与 `quick_exit`/`at_quick_exit`（跳过普通 `atexit` 与流刷新）。`aligned_alloc` 要求大小是对齐值的整数倍，否则行为未定义，这一点常被忽略；`posix_memalign` 没有这个限制。
            
            ```c
            #include <stdio.h>
            #include <threads.h>
            
            static int worker(void *arg)
            {
                int *value = arg;
                *value *= 2;
                return 0;
            }
            
            int main(void)
            {
                int value = 21;
                thrd_t t;
                if (thrd_create(&t, worker, &value) != thrd_success) {
                    puts("thrd_create failed");
                    return 1;
                }
                int result = 0;
                if (thrd_join(t, &result) != thrd_success)
                    return 1;
                printf("value = %d, thread result = %d\n", value, result);
                return 0;
            }
            ```
            
            `_Atomic` 的对象用 `atomic_*` 函数访问（或直接赋值/读取），不要和其他位运算混用；需要复合操作时用 `atomic_fetch_add`/`atomic_compare_exchange_strong`，不要先读再写。
            
            ## C17：基本没有新特性
            
            C17（也叫 C18）主要是对 C11 的缺陷修正（defect reports），不引入新语法。`__STDC_VERSION__` 为 `201710L`，头文件与函数集合和 C11 相同（除少数实现层面的澄清）。可以理解为：C17 就是「C11 的补丁版」。
            
            实际影响是：还在用 `-std=c11` 的项目升级到 `-std=c17` 基本零成本，却没有收益；想拿新特性必须上 C23。
            
            ## C23：跨度最大的一版
            
            ### `auto` 类型推断与 `typeof`
            
            C23 把 `auto` 从「存储类说明符」改成「类型由初始化器推断」，类似 C++ 的 `auto`。它只能用于有初始化器的变量定义，且不能和其他类型说明符混用。`typeof`/`typeof_unqual` 从 GNU 扩展转为标准关键字：前者保留 `const`/`volatile` 限定，后者去掉。
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            
            struct point {
                int x, y;
            };
            
            #define ARRAY_LEN(a) (sizeof(a) / sizeof((a)[0]))
            
            int main(void)
            {
                auto n = 42;          /* int */
                auto d = 3.14;        /* double */
                auto p = (struct point){.x = 1, .y = 2};
                auto s = "hello";     /* char *，不是数组 */
            
                int arr[] = {3, 1, 4, 1, 5};
                typeof(arr) copy;     /* 类型是 int[5]，含 const 限定 */
                for (size_t i = 0; i < ARRAY_LEN(arr); ++i)
                    copy[i] = arr[i] * 2;
            
                const int cst = 7;
                typeof(cst) still_const = 8;        /* const int */
                typeof_unqual(cst) plain = 9;       /* int，可写 */
                plain += 1;
            
                /* 复合字面量配合 auto：结果仍是数组，sizeof 是 3 */
                auto word = (char[]){'h', 'i', '\0'};
                printf("word=%s sizeof=%zu\n", word, sizeof word);
                printf("n=%d d=%.2f s=%s copy1=%d c=%d\n",
                       n, d, s, copy[1], still_const);
                printf("p=(%d,%d) arr_len=%zu plain=%d\n",
                       p.x, p.y, ARRAY_LEN(arr), plain);
                return 0;
            }
            ```
            
            坑在这里：`auto s = "hello"` 的 `s` 是指针，`sizeof s` 是 8 而不是 6；想要数组就写 `char s[] = "hello";`，或用复合字面量 `auto w = (char[]){'h','i','\0'};`，此时 `w` 的类型是 `char[3]`。`typeof(arr)` 展开成 `int[5]` 仍是数组，赋值 `copy = arr` 不合法，只能逐个元素复制。
            
            ### `nullptr` 与 `nullptr_t`
            
            C23 引入关键字 `nullptr`（类型为 `nullptr_t`，定义在 `<stddef.h>`），可以隐式转换为任意指针类型的空指针。它比 `NULL` 好在：`NULL` 可能是 `0` 或 `((void *)0)`，传给可变参数函数时类型不确定，`nullptr` 是唯一的空指针常量类型。
            
            ```c
            #include <stdbool.h>
            #include <stddef.h>
            #include <stdio.h>
            #include <string.h>
            
            static const char *describe(const char *s)
            {
                return s == nullptr ? "(null)" : s;
            }
            
            int main(void)
            {
                const char *p = nullptr;
                if (p == nullptr)
                    puts("p is null");
            
                bool same = (p == nullptr);
                printf("%d\n", (int)same);
                printf("sizeof p = %zu\n", sizeof p);
                printf("%s\n", describe(p));
                printf("%s\n", describe("ok"));
                printf("%d\n", (int)(p == NULL));  /* 兼容，但新代码别混用 */
                (void)strlen(describe("ok"));
                return 0;
            }
            ```
            
            `nullptr` 能当整型用（转换后是 0），但不是 `int` 类型的常量：`switch (nullptr)` 不合法；`memcpy(dst, nullptr, 0)` 是合法且有用的。兼容旧代码时混用 `NULL` 与 `nullptr` 会触发 `-Wnull-conversion` 一类的警告，统一用 `nullptr` 最省心。`stddef.h` 里声明 `nullptr_t` 的版本（glibc 2.39 起）很少，`sizeof(nullptr_t)` 在新编译器上未必能编过，取指针大小用 `sizeof p` 更稳。
            
            ### `constexpr` 与 `enum` 的底层类型
            
            `constexpr` 声明的是编译期常量表达式，可以用于数组大小、`case` 标签与 `static_assert`。与 `const` 的区别：`const` 只是"只读"，值仍可能在运行期确定（例如来自函数参数），不能用于要求常量表达式的场合。
            
            ```c
            #include <stdio.h>
            
            constexpr int kMaxLen = 16;
            constexpr size_t kLimit = kMaxLen * 2;
            
            enum color : unsigned char { RED = 1, GREEN = 2, BLUE = 4 };
            enum big : long long { BIG_ONE = 1, BIG_MAX = 0x7FFFFFFFFFFFFFFFLL };
            
            int main(void)
            {
                char buf[kMaxLen];
                (void)buf;
                static_assert(kLimit == 32);
            
                printf("enum color size = %zu\n", sizeof(enum color));
                printf("enum big size   = %zu\n", sizeof(enum big));
                printf("GREEN = %d\n", (int)GREEN);
            
                switch (GREEN) {
                case BLUE:
                    puts("blue");
                    break;
                case GREEN:
                    puts("green");
                    break;
                default:
                    break;
                }
                return 0;
            }
            ```
            
            `enum` 的底层类型在 C23 前由实现决定；指定后，`sizeof` 与符号性都确定下来，二进制序列化与 `switch` 的行为也就可复现。
            
            ### `= {}` 空初始化与 `[[attributes]]`
            
            C23 允许 `T x = {};` 把对象全部零初始化，包括数组、结构体与联合，不必再写 `{0}` 或 `{{{0}}}`。属性使用双层方括号，位置在声明处或函数后。GCC 15 / Clang 20 支持 `[[nodiscard]]`、`[[fallthrough]]`、`[[maybe_unused]]`、`[[deprecated]]`、`[[noreturn]]`、`[[unsequenced]]`、`[[reproducible]]`。
            
            ```c
            #include <stdio.h>
            
            struct buf {
                char data[16];
                size_t len;
            };
            
            [[nodiscard]] static int parse(const char *s, int *out)
            {
                if (s == nullptr || out == nullptr)
                    return -1;
                *out = 0;
                for (const char *p = s; *p >= '0' && *p <= '9'; ++p)
                    *out = *out * 10 + (*p - '0');
                return 0;
            }
            
            int main(void)
            {
                struct buf b = {};                 /* 全零 */
                int v = 0;
                int rc = parse("123", &v);
            
                if (rc == -1) {
                    puts("bad input");
                    return 1;
                }
                printf("rc=%d v=%d len=%zu\n", rc, v, b.len);
                return 0;
            }
            ```
            
            `[[maybe_unused]]` 的典型用法是常量或参数在某些编译配置下不被使用；`[[fallthrough]]` 只在确实要穿透到下一个 `case` 时使用，写在两条语句之间。
            
            ::: warn `[[fallthrough]]` 的写法
            `[[fallthrough]];` 的标准位置是「上一条语句之后、下一个 `case` 标签之前」的独立一行。贴进 `case` 标签里或写在标签之前，GCC 15 可能报出属性位置相关错误，遇到时先把它挪到独立行。
            :::
            
            ### `bool`/`true`/`false` 成为关键字
            
            C23 把三个名字变成关键字，不再依赖 `<stdbool.h>` 的宏；该头文件保留，内容为 `#define __bool_true_false_are_defined 1`（或空），因此旧代码仍能编译。注意这会与用户自己定义的 `bool`/`true` 宏冲突，升级旧代码时要先 `grep` 这些标识符。
            
            ### `_BitInt(N)`、`%b`、`<stdbit.h>`、`<stdckdint.h>`
            
            C23 引入定宽位整数 `_BitInt(N)`（N 从 2 到 `BITINT_MAXWIDTH`，GCC 默认上限 65535），适合 24 位硬件寄存器、128 位哈希等场景。`printf` 增加 `%b`/`%B` 二进制格式与 `%wN`/`%wfN` 位宽格式。
            
            ```c
            #include <stdio.h>
            
            int main(void)
            {
                unsigned _BitInt(24) reg = 0;
                reg = (unsigned _BitInt(24))0xABCDEF;
                reg = reg << 4;          /* 仍按 24 位回绕 */
                printf("reg = 0x%06x (size %zu)\n", (unsigned)reg, sizeof reg);
            
                printf("bin = %b\n", 0x2Du);
                printf("bin = %#B\n", 0x2Du);
                _BitInt(128) acc = 1;
                for (int i = 0; i < 100; ++i)
                    acc *= 3;
                printf("3^100 fits in %zu bytes\n", sizeof acc);
                return 0;
            }
            ```
            
            `<stdbit.h>` 提供 `stdc_count_ones`、`stdc_count_zeros`、`stdc_leading_zeros`、`stdc_trailing_zeros`、`stdc_bit_width`、`stdc_bit_floor`、`stdc_bit_ceil` 等；`<stdckdint.h>` 提供 `ckd_add`/`ckd_sub`/`ckd_mul`，返回非 0 表示溢出，结果写进第一个参数。
            
            ```c
            #include <limits.h>
            #include <stdckdint.h>
            #include <stdio.h>
            
            int main(void)
            {
                int r = 0;
                if (ckd_add(&r, INT_MAX, 1)) {
                    puts("overflow detected");
                } else {
                    printf("r = %d\n", r);
                }
            
                unsigned long long m = 0;
                if (ckd_mul(&m, 1ULL << 40, 1ULL << 40)) {
                    puts("mul overflow");
                } else {
                    printf("m = %llu\n", m);
                }
                return 0;
            }
            ```
            
            `stdc_*` 与 `ckd_*` 都是写成宏的函数式接口，实参被求值一次；`<stdbit.h>` 在部分 libc 上仍未提供，使用前用 `#if __has_include(<stdbit.h>)` 探测并准备后备实现。
            
            ### `strdup`/`strndup` 进标准、二进制字面量与数字分隔符
            
            C23 把 POSIX 的 `strdup`/`strndup` 纳入 `<string.h>`（返回 `malloc` 出来的副本）。字面量新增 `0b1010` 二进制写法，以及 `'` 作为数字分隔符（C++14 早已有之）。
            
            ```c
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            int main(void)
            {
                char *copy = strdup("legacy name");
                if (copy == nullptr)
                    return 1;
                printf("copy = %s\n", copy);
                free(copy);
            
                int mask = 0b1010'1010;
                long big = 1'000'000;
                unsigned long long hash = 0xDEAD'BEEF'CAFE'BABEULL;
                printf("mask=0x%02x big=%ld hash=%016llx\n",
                       (unsigned)mask, big, hash);
            
                printf("u8 bytes = %zu\n", strlen((const char *)u8"中文"));
                return 0;
            }
            ```
            
            `u8"..."` 在 C23 前是 `char` 数组，C23 起类型变为 `char8_t[]`（C23 把 `char8_t` 定义为 `unsigned char`）。直接 `const char *p = u8"..."` 在 C23 下会报类型不兼容，迁移时这一处要加 `(const char *)` 显式转换；旧版 libc 的 `<uchar.h>` 也可能还没定义 `char8_t`，先编译确认再决定是否直接转换。
            
            ## 新代码模板
            
            ```c
            /* template.c —— C23 单文件程序模板
             * 编译: gcc -std=c23 -Wall -Wextra -Wpedantic -O2 template.c
             */
            #include <errno.h>
            #include <stdckdint.h>
            #include <stddef.h>
            #include <stdio.h>
            #include <stdlib.h>
            #include <string.h>
            
            #define ARRAY_LEN(a) (sizeof(a) / sizeof((a)[0]))
            
            static_assert(sizeof(int) >= 4, "需要至少 32 位 int");
            static_assert(ARRAY_LEN(((char[8]){0})) == 8, "ARRAY_LEN 宏失效");
            
            [[nodiscard]] static int parse_args(int argc, char **argv)
            {
                if (argc < 2)
                    return -1;
                long count = 0;
                char *end = nullptr;
                errno = 0;
                count = strtol(argv[1], &end, 10);
                if (errno == ERANGE || end == argv[1] || *end != '\0')
                    return -1;
                int n = 0;
                if (ckd_mul(&n, (int)count, 2))
                    return -2;
                return n;
            }
            
            int main(int argc, char **argv)
            {
                int n = parse_args(argc, argv);
                if (n < 0) {
                    fprintf(stderr, "usage: %s NUMBER\n", argv[0]);
                    return EXIT_FAILURE;
                }
                printf("2 * N = %d\n", n);
                return EXIT_SUCCESS;
            }
            ```
            
            模板要点：`[[nodiscard]]` 标在返回错误码的函数上；`static_assert` 一条验证平台假设、一条验证宏正确性；`nullptr`、`= {}`、`ckd_mul` 覆盖了最容易出错的几类写法。
            
            ## 从 C99 迁移到 C23
            
            | 旧写法（C99） | 新写法（C23） | 注意 |
            | --- | --- | --- |
            | `#include <stdbool.h>` + `bool` | 直接用 `bool`/`true`/`false` | 删除自定义的 `bool` 宏 |
            | `T x = {0};` | `T x = {};` | 数组与联合也适用 |
            | `NULL` | `nullptr` | 混合使用可能有警告 |
            | `#define MAX 16` | `constexpr int MAX = 16;` | 需要常量表达式的位置才能用 |
            | GNU `__typeof__` | `typeof` / `typeof_unqual` | 去掉 `__` 前缀更可移植 |
            | `__attribute__((warn_unused_result))` | `[[nodiscard]]` | 优先用标准属性 |
            | 手写溢出检查 | `ckd_add`/`ckd_mul` | 需要 libc 提供 `<stdckdint.h>` |
            | 手写位计数 | `stdc_count_ones` 等 | 需要 `<stdbit.h>` |
            | `char *p = u8"..."` | `const char *p = (const char *)u8"..."` | `u8` 字面量类型变成 `char8_t[]` |
            | `fprintf(f, "%d", sizeof x)` | `printf("%zu", sizeof x)` | C99 起就有，迁移时一并修 |
            | `atoi` | `strtol` + `errno` | 与版本无关，但迁移期一并修 |
            
            编译器支持现状（2026 年）：GCC 15 默认 `-std=gnu23`，`auto`、`nullptr`、`constexpr`、`typeof`、`enum` 底层类型、`[[attributes]]`、`0b` 与 `'` 均可用；Clang 20 对 C23 语言特性的覆盖接近完整，`_BitInt` 在部分位宽上仍有限制；MSVC 对 `nullptr`、`constexpr`、`typeof` 的支持不完全，`_BitInt` 尚未提供。跨平台代码在 CI 里至少跑 GCC 与 Clang 两套 `-std=c23 -Wpedantic`。
            
            ::: key 升级策略
            1. 先打开 `-std=c23 -Wpedantic` 观察报错，不要一次改完。
            2. 把自定义的 `bool`/`true`/`false` 宏与 `NULL` 用法找出来，逐个换成关键字与 `nullptr`。
            3. 能力检测用 `__has_include` 包住 `<stdbit.h>`、`<stdckdint.h>`，给旧 libc 留后备。
            4. 团队内部统一 `= {}` 与 `[[nodiscard]]` 的用法，写进代码规范。
            :::
            
            ## 小结
            
            - 版本号用 `__STDC_VERSION__` 判断：C11 是 `201112L`、C17 是 `201710L`、C23 是 `202311L`。
            - C11 带来 `_Generic`、`_Static_assert`、匿名结构体、`_Atomic`、`<threads.h>`、`aligned_alloc`、`quick_exit`。
            - C17 基本只有缺陷修复，升级无收益；想要新特性必须上 C23。
            - C23 的 `auto`、`constexpr`、`typeof`、`nullptr`、`= {}`、`enum` 底层类型、`[[attributes]]` 让代码更短、更安全。
            - `bool`/`true`/`false` 成为关键字，`<stdbool.h>` 保留仅为兼容；`strdup`/`strndup` 进入标准。
            - `_BitInt(N)`、`%b`、`0b` 字面量、`'` 分隔符、`<stdbit.h>`、`<stdckdint.h>` 解决位运算与溢出检测的常见手写代码。
            - 迁移时优先清理自定义的 `bool`/`NULL` 宏，能力检测用 `__has_include`，CI 覆盖 GCC 与 Clang 的 `-std=c23 -Wpedantic`。
            
            ## 本关速查
            - 1. 先打开 -std=c23 -Wpedantic 观察报错，不要一次改完。
            
            > 本关改编自《C 语言学习手册》第 19 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            
            int main(void)
            {
            #if defined(__STDC_VERSION__)
                printf("__STDC_VERSION__ = %ldL\n", (long)__STDC_VERSION__);
            #else
                puts("C89/C90: __STDC_VERSION__ 未定义");
            #endif
            
            #if __STDC_VERSION__ >= 202311L
                puts("C23 or later");
            #elif __STDC_VERSION__ >= 201710L
                puts("C17");
            #elif __STDC_VERSION__ >= 201112L
                puts("C11");
            #elif __STDC_VERSION__ >= 199901L
                puts("C99");
            #endif
                return 0;
            }
            """,
            DemoExpected: """
            __STDC_VERSION__ = 202311L
            C23 or later
            """,
            DemoSource: "auto:block1",
            Diagram: null,
            Sources:
            [
                new("https://en.cppreference.com/w/c/23", "cppreference：C23 新特性", "事实核对"),
                new("https://en.cppreference.com/w/c/language/attributes", "cppreference：attributes", "讲法参考"),
            ]),
        new(
            Lang: "c",
            ChapterId: "c",
            Prefix: "c",
            Index: 20,
            Key: "c/20-summary",
            Title: "避坑、面试与速查",
            Summary: "20 个高频坑、精选面试题和一页纸速查表，用来查漏补缺和面试前快速回顾。",
            BodyMd: """
            > 导读：20 个高频坑、精选面试题和一页纸速查表，用来查漏补缺和面试前快速回顾。
            
            ![客栈小剧场 · 避坑、面试与速查](course/c/20-summary.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            这一章是查漏补缺用的。前半部分是真实项目里反复出现的问题，中间是面试常问的问题，最后一页是速查表。
            
            ## 20 个高频坑
            
            ### 指针与内存
            
            **1. 未初始化指针直接解引用。** `int *p; *p = 1;` 写到了随机地址。声明就初始化，或 `int *p = NULL` 后先检查。
            
            **2. `malloc` 不检查返回值。** 内存紧张时返回 `NULL`，随后解引用直接崩溃。每次分配都要判空。
            
            **3. `sizeof(指针)` 当数组长度。** `malloc(sizeof(p))` 只分配了 8 字节，`sizeof(int *)/sizeof(int)` 不等于元素个数。
            
            **4. 释放后继续使用。** `free(p)` 后 `p` 仍指向已释放内存，必须 `p = NULL` 并保证不再访问。
            
            **5. 结构体成员内存泄漏。** 只 `free` 了外层结构体，忘了释放里面的 `char *`。释放由内到外。
            
            **6. 字符串越界。** `char buf[10]; strcpy(buf, "0123456789");` 漏算 `\0`。用 `snprintf` 并检查返回值。
            
            ### 指针与数组
            
            **7. 数组名与指针混淆。** `sizeof(arr)` 在函数参数里得到的是指针大小；数组作为参数会退化为指针。
            
            **8. `char *s = "abc"` 后修改。** 字符串字面量是只读的，要用 `char s[] = "abc"`。
            
            **9. `*p++` 与 `(*p)++` 混用。** 前者先取 `*p` 再移动指针，后者自增所指的值。
            
            **10. 返回局部数组的地址。** 函数返回后栈已失效，返回的是悬垂指针。
            
            ### 类型与运算
            
            **11. 有符号整数溢出。** 未定义行为，`INT_MAX + 1` 可能被优化掉。先判断再运算，或用 `ckd_add`。
            
            **12. 有符号与无符号比较。** `-1 < 0u` 为假。编译加 `-Wsign-compare`，尽量统一类型。
            
            **13. 整数除法截断。** `5 / 2` 是 `2`，不是 `2.5`；`(double)5 / 2` 才是 `2.5`。
            
            **14. 浮点相等比较。** `0.1 + 0.2 != 0.3`，用 `fabs(a - b) < 1e-9`。
            
            ### 格式化与 IO
            
            **15. printf 格式串与参数不匹配。** `%d` 传了 `long`，或 `%zu` 写成了 `%d`。打开 `-Wformat=2`，`size_t` 用 `%zu`。
            
            **16. `scanf` 返回值理解错。** 它返回成功赋值的项数，不是 0/1；`%s` 不限制长度。
            
            **17. `while (!feof(f))` 多读一行。** `feof` 在读完那次读取后才置位，应检查 `fread`/`fgets` 的返回值。
            
            ### 预处理与工程
            
            **18. 宏参数不加括号。** `#define SQ(x) x * x`，`SQ(2+3)` 变成 `2+3*2+3`。每个参数和整个体都要加括号。
            
            **19. 头文件里写函数定义。** 多文件包含时链接报 `multiple definition`。改 `static inline` 或移到 `.c`。
            
            **20. 用 `volatile` 实现多线程同步。** 它不提供原子性，用 `<stdatomic.h>` 或互斥锁。
            
            ::: tip 怎么避免这些坑
            靠工具：`-Wall -Wextra -Wconversion -Wformat=2`、ASan/UBSan、valgrind、cppcheck、clang-tidy，加上 CI 里的 `-Werror`。把检查放进流水线，比背清单有效。
            :::
            
            ## 面试题
            
            ### 基础
            
            **Q：`sizeof` 和 `strlen` 的区别？**
            
            `sizeof` 是编译期运算符，返回类型或对象占用的字节数；`strlen` 是运行期函数，扫描到 `\0` 为止，返回字符数。
            
            **Q：数组名和指针有什么区别？**
            
            数组名在大多数表达式里会退化为首元素指针，但它本身不是指针：`sizeof(arr)` 得到整个数组大小，`&arr` 的类型是数组指针；数组不能自增。
            
            **Q：`static` 关键字的三种含义？**
            
            修饰局部变量：生命周期变为整个程序；修饰全局变量或函数：链接属性变为内部链接（只在本文件可见）；修饰数组参数：编译器认为至少有一个元素。
            
            **Q：`const` 有哪些用法？**
            
            修饰变量表示只读；修饰指针要区分 `const int *p`（指向的内容只读）与 `int * const p`（指针本身只读）；修饰函数参数表示不修改。
            
            **Q：`extern` 和 `static` 的关系？**
            
            `extern` 声明符号来自其他编译单元，`static` 让符号只在本编译单元可见，两者互斥。
            
            ### 内存
            
            **Q：栈和堆的区别？**
            
            栈由编译器自动管理，随函数调用分配释放，空间小、速度快；堆通过 `malloc`/`free` 手动管理，可跨函数使用，容易泄漏与碎片。
            
            **Q：`malloc` 和 `calloc` 的区别？**
            
            `malloc` 只分配不初始化，`calloc` 分配并清零，且参数是「元素个数 × 元素大小」，能检查乘法溢出。
            
            **Q：`realloc` 的坑？**
            
            它可能返回新地址并把旧内存释放；失败时返回 `NULL`，若直接赋值给原指针会导致原内存泄漏。应先用临时指针接收。
            
            **Q：什么是内存泄漏？怎么排查？**
            
            分配后没有释放，程序长期运行内存持续增长。用 valgrind `--leak-check=full` 或 ASan 的 LeakSanitizer 定位。
            
            **Q：悬垂指针和野指针？**
            
            悬垂指针指向已释放的内存；野指针是未初始化的指针。前者要释放后置空，后者要声明即初始化。
            
            ### 机制与标准
            
            **Q：什么是指针和引用？（对比 C++）**
            
            C 只有指针：保存地址的变量，可为 `NULL`、可运算；C++ 的引用是别名，必须初始化、不能为空。
            
            **Q：什么是未定义行为？举几个例子。**
            
            标准不规定结果的情况。例如有符号整数溢出、除零、越界访问、空指针解引用、同一表达式内多次修改同一对象、修改字符串字面量。
            
            **Q：`sizeof` 是函数吗？**
            
            不是，它是运算符，在编译期求值（变长数组除外），所以 `sizeof(arr++)` 不会让 `arr` 自增。
            
            **Q：头文件的 `#ifndef` guard 和 `#pragma once` 区别？**
            
            guard 是标准做法，所有编译器支持；`#pragma once` 实现依赖但更简洁且能处理某些边界情况（如不同路径指向同一文件）。
            
            **Q：C 和 C++ 的区别？**
            
            C++ 有类、模板、异常、引用、RAII、标准容器与并发库，而 C 保持小而可控；C++ 更接近 C 的语法但不完全兼容。
            
            ### 系统与工程
            
            **Q：`read` 和 `fread` 的区别？**
            
            `read` 是系统调用，无缓冲；`fread` 是标准 IO，有缓冲区与格式化，内部最终调用 `read`。
            
            **Q：如何避免缓冲区溢出？**
            
            不用 `gets`/`strcpy`/`sprintf`，改用带长度限制的 `fgets`/`snprintf`/`strncpy` 并检查；开启编译器保护（`-D_FORTIFY_SOURCE`、stack protector）。
            
            **Q：如何排查段错误？**
            
            用 ASan 或 gdb 复现，看 `bt` 调用栈与出错行的指针值；valgrind 查越界与未初始化；线上分析 core dump。
            
            **Q：如何做单元测试？**
            
            用 Unity、CMocka 或自写断言宏，覆盖正常、边界与错误路径，CI 里同时跑 ASan 版本。
            
            ## 速查表
            
            ### 编译与调试
            
            | 命令 | 作用 |
            | --- | --- |
            | `gcc -std=c23 -Wall -Wextra -g` | 编译并带警告与调试信息 |
            | `gcc -fsanitize=address,undefined` | ASan + UBSan |
            | `gdb ./app` | 调试 |
            | `valgrind --leak-check=full ./app` | 查泄漏 |
            | `perf record ./app` | 性能采样 |
            
            ### 常用标准库
            
            | 头文件 | 常用函数 |
            | --- | --- |
            | `<stdio.h>` | `printf` `fprintf` `fopen` `fread` `fwrite` `fgets` `snprintf` |
            | `<stdlib.h>` | `malloc` `calloc` `realloc` `free` `qsort` `bsearch` `strtol` `exit` |
            | `<string.h>` | `strlen` `strcmp` `strcpy` `strncpy` `memcpy` `memset` `strstr` |
            | `<ctype.h>` | `isdigit` `isalpha` `toupper` `tolower` |
            | `<math.h>` | `sqrt` `pow` `fabs` `floor` `ceil` |
            | `<stdint.h>` | `int32_t` `uint64_t` `INT_MAX` |
            | `<stdbool.h>` | `bool` `true` `false` |
            | `<errno.h>` | `errno` `strerror` |
            | `<stdarg.h>` | `va_list` `va_start` `va_arg` `va_end` |
            | `<stdatomic.h>` | `atomic_int` `atomic_fetch_add` |
            
            ### 格式说明符
            
            | 类型 | 说明符 |
            | --- | --- |
            | `int` | `%d` |
            | `unsigned` | `%u` |
            | `long` | `%ld` |
            | `long long` | `%lld` |
            | `size_t` | `%zu` |
            | `double` | `%f` / `%g` |
            | `char *` | `%s` |
            | `void *` | `%p` |
            
            ### 安全函数对照
            
            | 危险 | 替代 |
            | --- | --- |
            | `gets` | `fgets` |
            | `strcpy` | `snprintf` / `strlcpy` |
            | `strcat` | `snprintf` / `strlcat` |
            | `sprintf` | `snprintf` |
            | `scanf("%s")` | `fgets` + `strtol` |
            | `atoi` | `strtol`（带 `endptr`） |
            
            ## 写在最后
            
            C 的知识点不算多，难的是理解「什么情况下是未定义行为」以及「内存归谁管」。
            
            如果你能独立完成下面这件事，这本手册的内容就算真正掌握了：
            
            > 用 C 写一个能解析文本配置、维护链表与哈希表、把数据持久化为二进制文件、带单元测试与 ASan 检查、并能用 gdb 定位一次真实段错误的小程序。
            
            从第 1 章读到这里，你已经有了全部素材。剩下的就是动手。
            
            ## 本关速查
            - 20 个高频坑
            - 面试题
            - 速查表
            - 写在最后
            
            > 本关改编自《C 语言学习手册》第 20 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            #include <stdio.h>
            
            int main(void)
            {
                printf("sizeof char=%zu int=%zu pointer=%zu\n",
                       sizeof(char), sizeof(int), sizeof(void *));
                printf("INT_MAX=%d\n", 2147483647);
                return 0;
            }
            """,
            DemoExpected: """
            sizeof char=1 int=4 pointer=8
            INT_MAX=2147483647
            """,
            DemoSource: "fallback",
            Diagram: null,
            Sources:
            [
                new("https://en.cppreference.com/w/c", "cppreference：C 参考", "事实核对"),
                new("https://en.cppreference.com/w/c/language", "cppreference：C 语言", "讲法参考"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 1,
            Key: "python/01-overview",
            Title: "认识 Python",
            Summary: "Python 的设计哲学、3.14 带来的变化（自由线程与实验性 JIT）、适合什么与不适合什么，以及一条能走通的学习路线。",
            BodyMd: """
            > 导读：Python 的设计哲学、3.14 带来的变化（自由线程与实验性 JIT）、适合什么与不适合什么，以及一条能走通的学习路线。
            
            ![客栈小剧场 · 认识 Python](course/python/01-overview.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            Python 的定位很特殊：它既是脚本语言，也是机器学习、后端服务和数据工程的主力语言。理解它擅长什么、不擅长什么，能帮你少走弯路。
            
            ## Python 是什么
            
            由 Guido van Rossum 于 1991 年发布，目前由 Python 软件基金会维护。语言设计强调**可读性**——用缩进表达代码块，减少符号噪音。
            
            ```python
            # Python：缩进即语法，没有多余括号
            def active_users(users):
                return [
                    u.name for u in users
                    if u.is_active and u.age >= 18
                ]
            ```
            
            ::: note 关于「语言」与「实现」
            平时说的 Python 通常指 **CPython**（用 C 写的官方实现）。除此之外还有 PyPy（带 JIT，快）、Jython（跑在 JVM 上）、MicroPython（微控制器）。日常开发、第三方包生态、面试，都以 CPython 为准。
            :::
            
            ## 设计哲学
            
            `import this` 会打印 Tim Peters 的《Python 之禅》，其中几条最能解释 Python 的 API 风格：
            
            | 条目 | 体现 |
            | --- | --- |
            | 显式优于隐式 | 没有隐式类型转换，`"1" + 1` 直接报错 |
            | 简单优于复杂 | 内置 `in`、切片、推导式覆盖大多数场景 |
            | 可读性很重要 | 缩进是语法，PEP 8 规定风格 |
            | 应该有一种明显做法 | 一个列表有多种建法，但推荐推导式 |
            | 错误不应悄悄通过 | 异常机制，不用返回码 |
            
            ```python
            # 显式类型转换，不做隐式猜测
            count = int(input("数量: "))
            price = Decimal("19.90")
            total = price * count
            print(f"{total:.2f}")
            ```
            
            ## 版本与生态现状
            
            | 版本 | 状态 | 说明 |
            | --- | --- | --- |
            | 3.9 | 已停止安全更新 | 生产里还有存量 |
            | 3.10 | 维护期 | `match` 语法、`X \| Y` 类型联合 |
            | 3.11 | 维护期 | 大幅提速、`TaskGroup` 前身、更好的错误信息 |
            | 3.12 | 稳定 | 更好的报错提示、`itertools.batched` |
            | 3.13 | 稳定 | free-threaded 实验版、新 REPL |
            | 3.14 | 当前最新 | free-threaded 正式支持、实验 JIT、延迟注解 |
            
            ::: tip 新项目选哪个版本
            **3.12 或 3.14**。3.12 生态兼容性最好，3.14 能用新特性。不要新开 3.9 项目——大量新库的最低支持版本已经是 3.10 了。
            :::
            
            ## 3.14 值得关注的五点
            
            **一、free-threaded 构建（PEP 779）。** 官方提供不带 GIL 的解释器构建，多线程可以真正并行。单线程性能有损耗，且部分 C 扩展尚未适配。
            
            **二、实验性 JIT。** 官方构建里可启用，目前主要改善长期运行的 CPU 密集程序，收益仍在迭代。
            
            **三、注解延迟求值（PEP 649）。** 注解不再定义时立即求值，`from __future__ import annotations` 的必要性下降。
            
            **四、模板字符串（t-string，PEP 750）。** `t"..."` 返回可检查的模板对象，适合安全拼接 SQL、HTML。
            
            **五、标准库调整。** 多个长期废弃的模块被移除，升级前务必跑一遍测试。
            
            ```python
            # t-string：先拿模板对象，再决定怎么拼
            name = "<script>"
            tpl = t"Hello {name}"
            print(type(tpl))              # Template
            print(tpl.strings)            # ('Hello ', '')
            
            # 延迟注解：前向引用无需引号
            def load(user: User) -> list[User]:
                return []
            
            class User:
                pass
            ```
            
            ## 适合与不适合
            
            | 场景 | 适合度 | 原因 |
            | --- | --- | --- |
            | 数据处理与清洗 | 极高 | pandas / Polars 生态成熟 |
            | 机器学习 / AI | 极高 | PyTorch、scikit-learn、HF 生态 |
            | Web API 与后端服务 | 高 | FastAPI 开发效率高 |
            | 自动化脚本、运维工具 | 极高 | 标准库够用，改一行就能跑 |
            | 爬虫与数据采集 | 高 | requests / httpx / Playwright |
            | CLI 工具 | 高 | typer / click，打包也方便 |
            | 桌面 GUI | 中 | 能用，但体验不如原生 |
            | 移动端 App | 低 | 没有官方方案 |
            | 高频交易 / 实时系统 | 低 | 延迟不可控，GC 与 GIL 都是障碍 |
            | 内核、驱动 | 低 | 需要 C/Rust |
            
            ::: warn 性能敏感的地方
            CPython 的执行速度约为 C 的 1/30 到 1/100。处理方式是**把热点挪到 C 扩展**（NumPy、PyTorch）而不是「优化 Python 代码」。业务逻辑用 Python 写，计算用库写，这是 Python 生态的标准分工。
            :::
            
            ## 运行方式
            
            ```bash
            python main.py                  # 直接跑脚本
            python -m http.server 8000      # 以模块方式运行（会把当前目录加入路径）
            python -c "print('hi')"         # 执行一行
            python -i main.py               # 跑完进入交互环境
            python -X importtime main.py    # 看导入耗时
            python -m pdb main.py           # 调试器
            ```
            
            | 参数 | 作用 |
            | --- | --- |
            | `-m` | 按模块运行，而不是按文件路径 |
            | `-i` | 结束后进入 REPL |
            | `-O` | 去掉断言，设置 `__debug__ = False` |
            | `-X dev` | 开发模式，打开额外警告 |
            | `-X utf8` | 强制 UTF-8 模式 |
            | `-u` | 不缓冲输出（容器里常用） |
            
            ::: tip `-m` 优先于直接跑文件
            `python -m mypkg.cli` 会把当前目录放进 `sys.path` 并以包内方式导入，相对导入和包内资源定位都能正常工作；`python mypkg/cli.py` 容易踩到导入路径问题。
            :::
            
            ## 学习路线
            
            ```text
            第 1 周   基础语法、数据类型、流程控制、函数 ── 第 2-4 章
            第 2 周   面向对象、类型注解、模块与包 ────── 第 5-7 章
            第 3 周   迭代器、异常、上下文管理器 ─────── 第 8-9 章
            第 4 周   内存、并发（线程/进程/异步）───── 第 10-11 章
            第 5-7 周 第三方生态：数据、Web、工具 ────── 第 12-14 章
            第 8 周   测试、工程化、标准库巡览 ──────── 第 15-17 章
            长期      坑、内部机制、持续实践 ────────── 第 18-20 章
            ```
            
            三条建议：
            
            1. **先跑通再理解。** 装 Python、装 uv、建一个环境，把每章代码跑一遍。
            2. **选一个方向深挖。** 数据方向看第 12 章，后端方向看第 13 章，别两个同时学。
            3. **用项目倒逼。** 看完测试那章就去给现有项目补测试，比做十个练习题有效。
            
            ## 小结
            
            - 日常说的 Python 就是 CPython；语言和实现不是一回事。
            - 设计哲学的核心是显式、简单、可读，这解释了它大多数 API 的取舍。
            - 新项目用 3.12 或 3.14，不要新开 3.9。
            - 3.14 的 free-threaded 构建、实验 JIT、延迟注解是这一版的三个大变化。
            - 数据处理、AI、后端、脚本、爬虫是 Python 的强项；GUI、移动端、实时系统不是。
            - 性能问题优先靠 C 扩展库解决，而不是抠 Python 代码。
            - 运行时优先用 `python -m`，参数里 `-X dev` 和 `-u` 最常用。
            - 学习路径：语法 → 类型与模块 → 迭代与异常 → 并发 → 生态 → 工程。
            
            ## 本关速查
            - Python 是什么
            - 设计哲学
            - 版本与生态现状
            - 3.14 值得关注的五点
            
            > 本关改编自《Python 学习手册》第 01 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            import sys
            
            print("Python", sys.version_info.major, sys.version_info.minor)
            print("hello, 客栈")
            """,
            DemoExpected: """
            Python 3 12
            hello, 客栈
            """,
            DemoSource: "fallback",
            Diagram: null,
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/index.html", "Python 官方教程", "讲法参考"),
                new("https://peps.python.org/pep-0020/", "PEP 20：Python 之禅", "事实核对"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 2,
            Key: "python/02-environment",
            Title: "环境与工具链",
            Summary: "解释器安装、uv 与 pip 的取舍、虚拟环境、pyproject.toml、依赖锁定、格式化与静态检查，一条干净的起步流程。",
            BodyMd: """
            > 导读：解释器安装、uv 与 pip 的取舍、虚拟环境、pyproject.toml、依赖锁定、格式化与静态检查，一条干净的起步流程。
            
            ![客栈小剧场 · 环境与工具链](course/python/02-environment.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            装 Python 这件事比想象中麻烦：系统自带版本太旧、装了好几个版本不知道在用哪个、pip 装的东西互相冲突。这一章把环境和依赖管理一次讲清楚。
            
            ## 装解释器
            
            ### 通过 uv（推荐）
            
            ```bash
            # 先装 uv
            pipx install uv        # 或者用官方安装脚本
            
            uv python install 3.12
            uv python install 3.14
            uv python list         # 看已安装和可安装的版本
            uv python pin 3.12     # 在当前目录写 .python-version
            ```
            
            `uv` 自己下载独立的 CPython 构建（来自 python-build-standalone），不污染系统，也不需要管理员权限。同一台机器上并存多个版本毫无压力。
            
            ### 官方安装包
            
            | 平台 | 方式 |
            | --- | --- |
            | Windows | python.org 下载安装包，勾选「Add python.exe to PATH」 |
            | macOS | 官网安装包，或 `brew install python@3.12` |
            | Debian/Ubuntu | `sudo apt install python3.12 python3.12-venv` |
            | Fedora | `sudo dnf install python3.12` |
            
            ::: warn 不要用系统自带的 Python 装包
            发行版自带 Python 是给系统工具用的，直接 `pip install` 会破坏系统工具（很多发行版已经用 PEP 668 拦住了）。项目一律用虚拟环境。
            :::
            
            ## 确认用的是哪个
            
            装了多个版本后，最常见的困惑是「我到底在跑哪一个」。
            
            ```bash
            python --version
            python -c "import sys; print(sys.executable)"
            python -c "import sys; print(sys.path)"
            which python        # Windows: where python
            uv run python -c "import sys; print(sys.executable)"
            ```
            
            ::: tip 最可靠的确认方式
            `sys.executable` 打印的是**当前进程真正在用的解释器路径**，比 `which python` 可靠——脚本里、IDE 里、容器里，先看它。
            :::
            
            ## 虚拟环境
            
            虚拟环境让每个项目有独立的 `site-packages`。
            
            ```bash
            python -m venv .venv
            .venv\Scripts\activate          # Windows
            source .venv/bin/activate       # macOS / Linux
            python -m pip install -U pip
            ```
            
            用 uv 更省事，它会自动创建和同步：
            
            ```bash
            uv init my-app
            cd my-app
            uv add requests                # 自动建 .venv，写 pyproject，更新 uv.lock
            uv run python main.py          # 不需要 activate
            uv sync                        # 从 lock 文件恢复环境
            ```
            
            | 对比项 | `venv` + `pip` | `uv` |
            | --- | --- | --- |
            | 创建环境 | 手动 | `uv add` / `uv run` 自动 |
            | 装依赖速度 | 慢 | 快一到两个数量级 |
            | 锁文件 | 需另装 pip-tools | 内置 `uv.lock` |
            | 装解释器 | 不支持 | `uv python install` |
            | 激活 | 必须 | 不必须 |
            
            ## 依赖声明
            
            ### pyproject.toml
            
            ```toml
            [project]
            name = "my-app"
            version = "0.1.0"
            requires-python = ">=3.12"
            dependencies = [
                "httpx>=0.27",
                "pydantic>=2.7,<3",
            ]
            
            [dependency-groups]
            dev = [
                "pytest>=8",
                "ruff",
                "mypy",
            ]
            ```
            
            | 文件 | 作用 | 要不要提交 |
            | --- | --- | --- |
            | `pyproject.toml` | 直接依赖声明 | 提交 |
            | `uv.lock` | 完整依赖树（含间接依赖） | 应用必须提交 |
            | `requirements.txt` | 老式声明，无锁信息 | 迁移完就可以删 |
            | `.python-version` | 解释器版本 | 提交 |
            
            ::: note 直接依赖 vs 间接依赖
            `pyproject.toml` 里写的是**你想要什么**；`uv.lock` 记录的是**最终解析出的完整清单**（精确版本 + 哈希）。别人 `uv sync` 装出来的依赖树和你完全一致。
            :::
            
            ## 版本约束的写法
            
            ```toml
            dependencies = [
                "requests",              # 任意版本（不建议）
                "httpx>=0.27",           # 最低版本
                "pydantic>=2.7,<3",      # 不跨大版本
                "numpy~=1.26.0",         # 兼容版本：>=1.26.0, <1.27
                "torch==2.4.1",          # 精确锁定（只在应用里用）
            ]
            ```
            
            ::: warn 库不要锁精确版本
            如果你发布的是库，写死 `==` 会让下游无法共存。库应该放宽下界、不设上界（或只设大版本上界），把锁定留给应用方的锁文件。
            :::
            
            ## 常用第三方包速览
            
            这张表只列「装什么」，用法在后面的章节。
            
            | 类别 | 包 |
            | --- | --- |
            | 环境与依赖 | `uv`、`pip-tools`、`poetry` |
            | 代码质量 | `ruff`、`mypy`、`pyright` |
            | 测试 | `pytest`、`pytest-cov`、`hypothesis` |
            | HTTP 客户端 | `httpx`、`requests`、`aiohttp` |
            | Web 框架 | `fastapi`、`flask`、`django` |
            | 数据 | `numpy`、`pandas`、`polars`、`matplotlib` |
            | 机器学习 | `scikit-learn`、`pytorch`、`xgboost` |
            | CLI | `typer`、`rich`、`loguru` |
            | 数据库 | `sqlalchemy`、`asyncpg`、`psycopg` |
            | 校验 | `pydantic`、`pydantic-settings` |
            
            ## 代码检查与格式化
            
            ```bash
            uv add --dev ruff
            uv run ruff check .            # 检查
            uv run ruff check --fix .      # 自动修复
            uv run ruff format .           # 格式化（替代 black）
            uv run ruff format --check .   # CI 里用
            ```
            
            ```toml
            [tool.ruff]
            line-length = 88
            target-version = "py312"
            
            [tool.ruff.lint]
            select = ["E", "F", "I", "UP", "B", "SIM", "RUF"]
            ignore = ["E501"]
            
            [tool.ruff.format]
            quote-style = "double"
            ```
            
            | 工具 | 作用 | 现状 |
            | --- | --- | --- |
            | `ruff format` | 格式化 | 替代 black |
            | `ruff check` | lint | 替代 flake8 + isort + 一堆插件 |
            | `mypy` | 类型检查 | 成熟，严格模式能发现真问题 |
            | `pyright` | 类型检查 | VS Code 内置，快 |
            | `pre-commit` | 提交前钩子 | 把上面几个串起来 |
            
            ```yaml
            repos:
              - repo: https://github.com/astral-sh/ruff-pre-commit
                rev: v0.6.9
                hooks:
                  - id: ruff
                    args: [--fix]
                  - id: ruff-format
              - repo: https://github.com/pre-commit/mirrors-mypy
                rev: v1.11.2
                hooks:
                  - id: mypy
                    additional_dependencies: [pydantic]
            ```
            
            ::: tip 类型检查从 `check_untyped_defs` 开始
            已有项目直接开 `strict = true` 会报出上千条错误。先开 `check_untyped_defs = true` 和 `disallow_untyped_defs` 分模块推进，比一次性重构现实。
            :::
            
            ## 从 requirements.txt 迁移
            
            ```bash
            # 1. 旧项目导入现有依赖
            uv init --bare                 # 只生成 pyproject.toml
            uv add -r requirements.txt
            # 2. 检查 pyproject.toml 里的约束是否合理
            # 3. 删除 requirements.txt，提交 uv.lock
            uv sync
            ```
            
            ## 小结
            
            - 用 `uv python install` 装解释器，不污染系统，多版本并存无需配置。
            - `sys.executable` 是确认「到底在跑哪个解释器」最可靠的办法。
            - 每个项目一个虚拟环境，绝不往系统 Python 装包。
            - `pyproject.toml` 声明直接依赖，`uv.lock` 记录完整依赖树，两个都要提交。
            - 库宽松声明版本范围，应用用锁文件锁定，不要在库里写 `==`。
            - `ruff` 一个工具搞定格式化和 lint，配合 `pre-commit` 自动执行。
            - 类型检查在存量项目上分模块推进，别一步到位开 strict。
            - 老项目从 `requirements.txt` 用 `uv add -r` 平滑迁移。
            
            ## 本关速查
            - 装解释器
            - 确认用的是哪个
            - 虚拟环境
            - 依赖声明
            
            > 本关改编自《Python 学习手册》第 02 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            import platform
            import sys
            
            print("implementation:", platform.python_implementation())
            print("version:", platform.python_version())
            print("executable exists:", bool(sys.executable))
            """,
            DemoExpected: """
            implementation: CPython
            version: 3.12.10
            executable exists: True
            """,
            DemoSource: "fallback",
            Diagram: null,
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/library/venv.html", "Python：venv 虚拟环境", "事实核对"),
                new("https://docs.astral.sh/uv/", "uv 官方文档", "讲法参考"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 3,
            Key: "python/03-basics",
            Title: "基础语法与内置类型",
            Summary: "数字、字符串、列表、字典、集合、元组，以及切片、推导式、解包与常用的内置函数，把基础打扎实。",
            BodyMd: """
            > 导读：数字、字符串、列表、字典、集合、元组，以及切片、推导式、解包与常用的内置函数，把基础打扎实。
            
            ![客栈小剧场 · 基础语法与内置类型](course/python/03-basics.png)
            
            ![概念图解](course/diagrams/py-objects.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            ## 内置类型：一张地图
            
            Python 的类型不是「语法关键字」，而是普通对象：`int`、`str`、`list` 都是运行时可以拿来 `isinstance`、可以继承的类。类型本身分为可变（mutable）与不可变（immutable）两类，这条界线贯穿整本书——函数默认值、字典键、哈希、浅拷贝的坑全都源于它。
            
            不可变类型有 `int`、`float`、`complex`、`bool`、`str`、`bytes`、`tuple`、`frozenset`；可变类型有 `list`、`dict`、`set`、`bytearray` 和大多数自定义类实例。对不可变对象「修改」只是重新绑定名字，这决定了后面切片的复制语义与 `+=` 的行为差异。
            
            | 类型 | 可变 | 哈希 | 典型用途 |
            | --- | --- | --- | --- |
            | `int` | 否 | 是 | 任意精度整数，没有溢出 |
            | `float` | 否 | 是 | IEEE 754 双精度，有精度损失 |
            | `complex` | 否 | 是 | 科学计算，`1+2j` |
            | `bool` | 否 | 是 | `int` 的子类，`True == 1` |
            | `str` | 否 | 是 | Unicode 文本序列 |
            | `bytes` | 否 | 是 | 原始字节，`b"..."` |
            | `tuple` | 否 | 视元素而定 | 定长记录、字典键 |
            | `frozenset` | 否 | 是 | 可哈希的集合，作 key |
            | `list` | 是 | 否 | 有序可重复序列 |
            | `dict` | 是 | 否 | 键值映射，3.7+ 保插入序 |
            | `set` | 是 | 否 | 去重与集合运算 |
            
            ## 数字：int 与 float
            
            `int` 是任意精度的大整数，`2**100` 会得到精确结果，不会像 C/Java 那样溢出回绕。代价是大数运算变慢，并且与 C 扩展交互时可能溢出 `Py_ssize_t`。
            
            `float` 才是坑最多的地方。`0.1 + 0.2 == 0.3` 为 `False`，因为 0.1、0.2 在二进制里是无限循环小数，只能近似存储。需要精确十进制时用 `decimal.Decimal("0.1")`；需要精确分数时用 `fractions.Fraction(1, 3)`。
            
            ```python
            from decimal import Decimal
            from fractions import Fraction
            import sys
            
            print(2**100)                      # 大整数，精确
            print(0.1 + 0.2)                   # 0.30000000000000004
            print(0.1 + 0.2 == 0.3)            # False
            print(Decimal("0.1") + Decimal("0.2"))
            print(Decimal("0.1") + Decimal("0.2") == Decimal("0.3"))
            print(Fraction(1, 3) + Fraction(2, 3))   # 1
            print(sys.float_info.max)
            print(isinstance(True, int))       # True，bool 是 int 子类
            ```
            
            比较浮点数用 `math.isclose(a, b, rel_tol=1e-9)`，不要手写 `abs(a - b) < 1e-9` 就完事——量级不同时绝对误差完全不适用。另外 `/` 总是返回 `float`，`//` 是向下取整（`-7 // 2 == -4`），只有 `divmod` 同时给出商与余数。
            
            ## 字符串与 bytes
            
            `str` 是 Unicode 码点序列，`bytes` 是 0–255 的字节序列。两者之间的转换必须显式调用 `encode`/`decode`，编码默认是 UTF-8，但读写文件、网络传输时永远显式写出 `encoding="utf-8"` 更省心。
            
            坑在这里：`len("é")` 可能为 1 也可能为 2，取决于它在源码文件里是预组合字符还是 `e` 加组合符。需要用户可见的「字符」数时，用 `unicodedata.normalize("NFC", s)` 先归一化。
            
            f-string 是默认选择。3.12 起 f-string 可以复用外层引号、可以写反斜杠，嵌套也合法，这让 `%` 与 `.format` 只在读旧代码时才出现。
            
            ```python
            name = "世界"
            n = 3
            print(f"{name} x {n}")            # 3.12+ 可以嵌套同种引号
            print(f'{"a" + "b":>6}')          # 表达式里出现引号
            print(f"{0.1:0.3f} {10_000:,} {255:#x}")
            print(f"{'ok':*>10}")             # 填充对齐
            
            # 仍需认识的老写法
            print("%s-%05d" % (name, n))      # C 风格，只用于读旧码
            print("{}: {}".format(name, n))
            ```
            
            常用方法记住这组就够用大部分日常：`split`/`rsplit`、`join`（必须是 `str.join(iterable)`，反转惯用法很常见）、`strip`/`lstrip`/`rstrip`（参数是字符集合不是前缀）、`replace`、`find`/`rfind`（找不到返回 `-1`，`index` 才是抛异常）、`startswith`/`endswith`（可传元组）、`casefold`（比 `lower` 更适合做大小写无关比较）。
            
            | 方法 | 返回 | 注意点 |
            | --- | --- | --- |
            | `s.split(sep=None)` | `list[str]` | 不传 sep 时按空白折叠并去首尾 |
            | `sep.join(parts)` | `str` | parts 必须全是 `str`，不能有数字 |
            | `s.strip(chars)` | `str` | chars 是字符集合，不是子串 |
            | `s.removeprefix(p)` | `str` | 3.9+，语义比 `lstrip` 清楚 |
            | `s.find(t)` | `int` | 找不到返回 `-1` |
            | `s.count(t)` | `int` | 统计非重叠出现次数 |
            | `s.casefold()` | `str` | 大小写无关比较优先用它 |
            | `s.startswith(t)` | `bool` | t 可以是元组，一次匹配多个 |
            
            `bytes` 不可变，所以 `b[0]` 得到的是 `int` 而不是 `b"x"`；需要逐字节修改时用 `bytearray`，它支持 `append`、切片赋值和原地 `+=`。拼接大量文本用 `"".join(parts)` 或 `io.StringIO`，不要循环 `s += piece`。
            
            ## 容器：list、tuple、dict、set
            
            `list` 有顺序、可重复、可变；`tuple` 一旦建好就不能改动，因此可哈希（元素都可哈希时），能当字典键；`dict` 3.7 起保证插入顺序，`set` 无序，迭代顺序与哈希有关。
            
            `dict` 取值有两个入口：`d[k]` 缺失时抛 `KeyError`，`d.get(k, default)` 缺失时返回默认值。计数、分组这类任务别手写 `if k in d`，用 `collections.Counter` 和 `collections.defaultdict`，后者按 key 首次访问时自动调用工厂函数。
            
            ```python
            from collections import Counter, defaultdict
            
            counts = Counter("abracadabra")
            print(counts.most_common(2))       # [('a', 5), ('b', 2)]
            
            groups = defaultdict(list)
            for word in ["apple", "avocado", "banana", "blueberry"]:
                groups[word[0]].append(word)
            print(dict(groups))
            
            users = {1: "alice", 2: "bob"}
            print(users.get(3, "unknown"))
            users.setdefault(3, "carol")       # 只在缺失时写入
            print(users)
            
            a = {1, 2, 3}
            b = {2, 3, 4}
            print(a | b, a & b, a - b, a ^ b)
            print(a.issubset(a | b))
            print(frozenset({1, 2}))           # 可哈希，能作 dict 的 key
            ```
            
            坑在这里：`set()` 空集合必须写成 `set()`，`{}` 是空字典。`set` 元素必须可哈希，塞进去一个 `list` 会立刻抛 `TypeError: unhashable type`。集合运算虽然直观，但 `a | b` 会新建集合，处理大集合时注意内存。
            
            | 操作 | `list` | `tuple` | `dict` | `set` |
            | --- | --- | --- | --- | --- |
            | 追加 | `append`/`extend` | 不支持 | `d[k] = v` | `add`/`update` |
            | 删除 | `pop(i)`/`remove`/`del` | 不支持 | `pop(k)`/`del` | `discard`/`remove` |
            | 查找 | `index` | `index` | `d[k]`/`get` | `in`（O(1)） |
            | 判断包含 | `in`（O(n)） | `in`（O(n)） | `in`（O(1)） | `in`（O(1)） |
            | 排序 | `list.sort()` 原地 | `sorted` 返回新 | 按 key 排序用 `sorted` | `sorted(s)` |
            
            ## 切片：不越界的「复制」
            
            切片语法是 `a[start:stop:step]`，左闭右开，索引越界不会报错：`a[100:]` 返回 `[]`，而 `a[100]` 抛 `IndexError`。`step` 为负时方向反转，此时 `start`/`stop` 的含义也随之反向，这是最容易写错的地方。
            
            `a[:]` 与 `a.copy()` 都是浅拷贝（shallow copy），内层对象仍然共享；深拷贝要 `copy.deepcopy`。切片赋值可以改变列表长度，甚至清空列表，这是少数几个「原地修改」且能改变长度的语法。
            
            ```python
            a = [0, 1, 2, 3, 4, 5]
            print(a[-1], a[-2:])          # 5 [4, 5]
            print(a[::-1])                # 反转
            print(a[1:5:2])               # [1, 3]
            print(a[100:])                # [] 不越界
            print(a[::2])
            
            a[1:3] = ["x", "y", "z"]      # 切片赋值改变长度
            print(a)
            a[:] = []                     # 原地清空，其他引用也看到为空
            print(a)
            
            s = "hello"
            print(s[::-1])                # 字符串也能切片
            ```
            
            坑在这里：`a[::-1]` 反转返回新对象，`list.reverse()` 才是原地；对 `str` 的切片同样创建新字符串，循环里反复切片大文本会有性能问题，这与后面讲的生成器有关。
            
            ## 推导式：一个表达式建一个容器
            
            列表推导式 `[expr for x in it if cond]`、字典推导式 `{k: v for ...}`、集合推导式 `{expr for ...}`、生成器表达式 `(expr for ...)` 四种形态语法几乎一致。生成器表达式不立即求值、不占内存，这里只提一句，第 08 章会系统讲惰性求值与迭代协议。
            
            推导式可以有多个 `for` 子句形成嵌套，但超过两层或者需要复杂条件时，写成普通循环反而更快读懂。可读性边界很简单：一眼看不出结果的，就别用推导式。
            
            ```python
            words = ["Alpha", "beta", "gamma", "delta"]
            print([w.upper() for w in words if len(w) > 4])
            print({w: len(w) for w in words})
            print({len(w) for w in words})
            
            pairs = [(x, y) for x in range(3) for y in range(3) if x < y]
            print(pairs)
            
            matrix = [[1, 2], [3, 4]]
            print([[v * 2 for v in row] for row in matrix])
            print(list(v * 2 for v in [1, 2, 3]))
            print(sum(v * v for v in range(10)))
            ```
            
            注意 `[(v * 2) for v in ...]` 里嵌套推导的顺序：外层 `for` 写在前，与写两层 `for` 循环的顺序一致。在 Python 3 里推导式有自己的作用域，循环变量不会泄漏到外部。
            
            ## 解包与常用内置函数
            
            多重赋值、`*rest`、`**` 合并字典、`zip`、`enumerate`、`sorted(key=...)` 构成了 Python 代码里最高频的「胶水」语法。要点是：`*` 在赋值时只能出现一次，在函数返回多值时本质是返回 tuple。
            
            `sorted` 与 `min`/`max` 都接受 `key=`，`key` 只被调用一次，比手动 `cmp` 高效；多级排序用返回 tuple 的 key，`sorted(items, key=lambda p: (p.age, p.name))` 会按键元组逐级比较。
            
            ```python
            from operator import attrgetter
            from dataclasses import dataclass
            
            first, second, *rest = range(6)
            print(first, second, rest)
            
            point = (3, 4)
            x, y = point
            print(x, y)
            
            base = {"a": 1, "b": 2}
            merged = {**base, "c": 3, "b": 99}
            print(merged)
            
            names = ["amy", "bob"]
            scores = [90, 85]
            for i, (name, score) in enumerate(zip(names, scores), start=1):
                print(i, name, score)
            
            names = ["amy", "bob", "cid"]
            print(sorted(names, key=len))
            print(list(zip(names, [3, 3, 3], strict=True)))
            ```
            
            `zip(..., strict=True)` 是 3.10+ 的新参数，长度不一致时直接抛 `ValueError`，比静默截断安全得多。解包还能在 `for` 头里直接用：`for key, value in d.items()`。
            
            ## 真值判断、== 与 is
            
            任何对象都能用在布尔上下文里。假值集合是：`False`、`None`、`0`、`0.0`、`0j`、`""`、`[]`、`()`、`{}`、`set()`，以及定义了 `__bool__` 返回 `False` 或 `__len__` 返回 `0` 的对象。其余都是真值。
            
            坑在这里：`==` 比较值，`is` 比较身份（同一个对象）。判断 `None` 必须用 `is None`，因为 `None` 是单例；判断 `0` 不能用 `if not x`，因为空列表也是假值。小整数与短字符串有缓存，导致 `a is b` 偶尔为 `True`，这完全是实现细节，不能依赖。
            
            ```python
            from typing import Any
            
            values: list[Any] = [0, 0.0, "", [], {}, set(), None, False]
            for v in values:
                assert not v, repr(v)
            
            print(10 // 3, 10 % 3, divmod(10, 3))
            print(round(2.5), round(3.5))          # 银行家舍入：都是偶数
            print(round(2.675, 2))                  # 2.67，二进制表示造成
            print(abs(-7), len([1, 2]), max(1, 2, 3))
            print(any([False, True]), all([True, 1, ""]))
            print(list(map(str, [1, 2])), list(filter(None, [0, 1, 2])))
            print(list(reversed([1, 2, 3])), list(range(2, 10, 3)))
            ```
            
            `round` 用的是银行家舍入（round half to even），不是四舍五入；`round(2.5)` 得 2。金额计算不要碰 `round`，用 `Decimal` 的 `quantize`。
            
            ## 标准输入输出
            
            `print` 的 `sep`、`end`、`file`、`flush` 四个参数几乎覆盖所有调试与日志场景；`input` 永远返回 `str`，读数字必须自己转换，读文件或管道时要知道它是按行返回的。
            
            ```python
            import sys
            
            name = input("你的名字：")      # 交互运行时才会阻塞
            value = input("一个整数：")
            
            print("你好", name, sep=" | ")
            print(f"翻倍：{int(value) * 2}")
            print("进度", end="\r", flush=True)
            
            lines = sys.stdin.read().splitlines()
            print(f"标准输入里还剩 {len(lines)} 行")
            ```
            
            ::: tip 性能小习惯
            字典与集合的成员判断是 O(1)，列表是 O(n)。在循环里反复 `in list` 是最常见的隐性性能问题，把列表换成 `set` 通常就够了。
            :::
            
            ::: warn 浅拷贝不是复制
            `b = a[:]`、`b = a.copy()`、`b = list(a)` 都只复制最外层。嵌套列表要逐个复制内层，或者直接用 `copy.deepcopy`，否则改 `b[0]` 会影响 `a[0]`。
            :::
            
            ## 小结
            
            - 不可变类型可哈希、可作字典键；可变类型不能，`list`、`dict`、`set` 都不可哈希。
            - `int` 任意精度，`float` 是 IEEE 754 近似值；金额与精确十进制用 `Decimal`，比较浮点用 `math.isclose`。
            - `str` 与 `bytes` 必须显式 `encode`/`decode`；3.12+ 的 f-string 可以嵌套引号和反斜杠。
            - `dict` 3.7+ 保插入序，取值优先 `get`/`setdefault`，计数与分组用 `Counter`、`defaultdict`。
            - 切片不越界、左闭右开、`step` 为负反转方向；切片是浅拷贝。
            - 推导式四种形态语法一致，嵌套超过两层或逻辑绕就改回循环；生成器表达式留给第 08 章。
            - `*rest`、`**merged`、`zip(..., strict=True)`、`key=` 是最高频的胶水语法。
            - 假值集合记住 `0`、`""`、`[]`、`{}`、`None`；判空用 `not x`，判 `None` 用 `is None`。
            
            ## 本关速查
            - 内置类型：一张地图
            - 数字：int 与 float
            - 字符串与 bytes
            - 容器：list、tuple、dict、set
            
            > 本关改编自《Python 学习手册》第 03 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            from decimal import Decimal
            from fractions import Fraction
            import sys
            
            print(2**100)                      # 大整数，精确
            print(0.1 + 0.2)                   # 0.30000000000000004
            print(0.1 + 0.2 == 0.3)            # False
            print(Decimal("0.1") + Decimal("0.2"))
            print(Decimal("0.1") + Decimal("0.2") == Decimal("0.3"))
            print(Fraction(1, 3) + Fraction(2, 3))   # 1
            print(sys.float_info.max)
            print(isinstance(True, int))       # True，bool 是 int 子类
            """,
            DemoExpected: """
            1267650600228229401496703205376
            0.30000000000000004
            False
            0.3
            True
            1
            1.7976931348623157e+308
            True
            """,
            DemoSource: "auto:block1",
            Diagram: "py-objects",
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/introduction.html", "Python 教程：使用 Python 解释器", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/library/stdtypes.html", "Python：内置类型", "事实核对"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 4,
            Key: "python/04-control",
            Title: "流程控制、函数与作用域",
            Summary: "条件与循环、函数的参数体系（默认值、*args、**kwargs、仅限关键字）、闭包与作用域（LEGB）、装饰器入门。",
            BodyMd: """
            > 导读：条件与循环、函数的参数体系（默认值、*args、**kwargs、仅限关键字）、闭包与作用域（LEGB）、装饰器入门。
            
            ![客栈小剧场 · 流程控制、函数与作用域](course/python/04-control.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            ## 分支与循环的 Python 味
            
            `if`/`elif` 前面没有括号，条件后面必须冒号，缩进就是语法。三元表达式 `a if cond else b` 是唯一的内联条件写法，嵌套三元就该拆开。
            
            `for` 只遍历可迭代对象，没有 C 风格的 `for (int i = 0; ...)`；需要索引时用 `enumerate`，需要同时遍历多个序列时用 `zip`。`while` 用于「条件未知、循环次数不固定」的场景，超过三层的 `while` 嵌套基本可以判定设计有问题。
            
            Python 独有的是循环的 `else` 子句：只有循环自然结束（没有被 `break`）时才执行。它和 try 的 `else` 同源，最适合「查找时提前退出」的写法。
            
            ```python
            numbers = [3, 7, 2, 9, 4]
            
            target = 8
            for n in numbers:
                if n == target:
                    print("found", n)
                    break
            else:
                print("not found")          # 没有 break 时才执行
            
            i = 0
            while i < len(numbers):
                if numbers[i] % 2 == 0:
                    i += 1
                    continue                # 跳过后面的代码，继续下一轮
                print("odd", numbers[i])
                i += 1
            
            label = "even" if target % 2 == 0 else "odd"
            print(label)
            ```
            
            坑在这里：`for-else` 里的 `else` 经常被误读成「循环为空时执行」，实际是「没有 break 时执行」。团队里有人不认识这个语法时，显式用标志变量更容易读。
            
            ## match 语句与模式匹配
            
            `match` 在 3.10 引入，是结构化的模式匹配，不是 C 的 `switch`。它的关键能力是**解构**：把对象拆成部件并同时绑定变量。匹配按顺序尝试，第一个匹配的分支执行；`case _` 是兜底。
            
            模式支持：字面量、`|` 或模式、类模式 `Point(x=0, y=y)`、序列模式 `[first, *rest]`、映射模式 `{"type": "error", "msg": msg}`、守卫 `if` 条件。注意 `case SOME_CONST:` 里的名字如果不是点号属性访问，会被当作**捕获变量**而不是常量比较。
            
            ```python
            from dataclasses import dataclass
            
            @dataclass
            class Point:
                x: int
                y: int
            
            def describe(value: object) -> str:
                match value:
                    case Point(x=0, y=0):
                        return "原点"
                    case Point(x=0, y=y):
                        return f"在 y 轴上，y={y}"
                    case Point(x=x, y=y) if x == y:
                        return f"对角线上，坐标 {x}"
                    case Point():
                        return "普通的点"
                    case [first, *rest] if rest:
                        return f"第一个是 {first}，后面还有 {len(rest)} 个"
                    case {"kind": "error", "msg": msg}:
                        return f"错误：{msg}"
                    case 1 | 2 | 3:
                        return "小数字"
                    case _:
                        return "其他"
            
            print(describe(Point(0, 0)))
            print(describe(Point(2, 2)))
            print(describe([1, 2, 3]))
            ```
            
            捕获变量在模式里一旦绑定就会覆盖同名变量，这与守卫条件的执行顺序有关，守卫在绑定之后求值。`match` 不做类型转换，`case 1` 不会匹配 `"1"`，也不匹配 `True`（因为 `True == 1` 但模式匹配用的是更严格的等价判断）。
            
            ## 函数参数体系
            
            参数分五类，顺序固定：位置参数、默认参数、`*args`、仅限关键字参数（`*` 之后）、`**kwargs`。`/` 之前的是仅限位置参数（3.8+），`*` 之后的是仅限关键字参数。
            
            可变默认值是最经典的坑：默认值在函数**定义时**只求值一次，之后所有调用共享同一个对象。正确做法是用 `None` 作哨兵，在函数体内新建。同理，`def f(x, acc=[])` 会跨调用累积数据。
            
            ```python
            def log(msg: str, level: str = "INFO",
                    *, timestamp: bool = True, **extra: object) -> None:
                prefix = f"[{level}]" if timestamp else f"[{level} ]"
                print(prefix, msg, extra if extra else "")
            
            log("started")
            log("bad", level="WARN", timestamp=False, user="amy")
            
            # 可变默认值的错误写法与正确写法
            def append_bad(item: object, bucket: list = []) -> list:
                bucket.append(item)       # 每次调用共享同一个列表
                return bucket
            
            def append_good(item: object, bucket: list | None = None) -> list:
                if bucket is None:
                    bucket = []
                bucket.append(item)
                return bucket
            
            print(append_bad(1), append_bad(2))     # [1, 2] [1, 2]
            print(append_good(1), append_good(2))   # [1] [2]
            ```
            
            组合顺序示例：`def f(a, b, /, c, d=1, *args, e, f, **kw)`。`/` 之前不可用关键字传参，`*` 之后必须用关键字传参。`*args` 是 tuple，`**kw` 是 dict。
            
            | 参数形式 | 位置 | 传参方式 | 典型用途 |
            | --- | --- | --- | --- |
            | `a` | 最前 | 位置或关键字 | 普通参数 |
            | `a, /` | `/` 之前 | 只能位置 | 名字是别名、或想防关键字冲突 |
            | `d=1` | `/` 之后 | 可省略 | 有合理默认值的可选参数 |
            | `*args` | 中段 | 收集多余位置参数 | 装饰器透传 |
            | `*, e` | `*` 之后 | 只能关键字 | 布尔开关，避免误传 |
            | `**kw` | 最后 | 收集多余关键字 | 转发配置、透传 |
            
            调用时 `*` 与 `**` 反向用于展开：`f(*seq)` 把序列按位置传，`f(**mapping)` 按键传。这也解释了为什么想「透传参数」时写 `def wrapper(*args, **kw)`。
            
            ```python
            def point(x: float, y: float, *, label: str = "") -> str:
                text = f"({x:.1f}, {y:.1f})"
                return f"{label}{text}"
            
            coords = (1.234, 5.678)
            opts = {"label": "P"}
            
            print(point(*coords))
            print(point(*coords, **opts))
            print(point(x=0, y=0))
            ```
            
            ::: danger 默认值求值时机
            `def f(x, cache={})` 的 `{}` 在模块导入时就创建，生命周期与函数对象相同。测试里常常因为前一个用例污染了默认值而出现「单独跑通过、一起跑失败」的诡异问题。
            :::
            
            ## 返回值与函数即对象
            
            Python 没有 `void`，没有 `return` 的函数返回 `None`。返回多个值时用 tuple 打包，调用处解包即可。注解里返回 `None` 时显式写 `-> None`，比省略更清楚。
            
            函数是对象：可以赋值给变量、放进列表、作为参数传递、在函数里定义并返回。`functools.partial`、装饰器、策略表都建立在这个性质上。
            
            ```python
            from collections.abc import Callable
            
            def add(a: int, b: int) -> int:
                return a + b
            
            def sub(a: int, b: int) -> int:
                return a - b
            
            def div(a: int, b: int) -> float:
                return a / b
            
            ops: dict[str, Callable[[int, int], float]] = {
                "+": add, "-": sub, "/": div,
            }
            print(ops"+")
            
            def make_adder(n: int) -> Callable[[int], int]:
                def adder(x: int) -> int:
                    return x + n
                return adder
            
            add5 = make_adder(5)
            print(add5(10))
            ```
            
            ## 作用域：LEGB 与闭包
            
            名字查找顺序是 LEGB：Local → Enclosing（外层函数）→ Global（模块）→ Builtins。赋值语句在函数体任何位置出现，该名字在**整个函数**内都是局部变量，这就是 `UnboundLocalError` 的来源。
            
            `global` 声明修改模块级变量，`nonlocal` 声明修改外层函数变量。闭包捕获的是变量本身而不是值，循环里创建的多个函数共享同一个循环变量，这就是**延迟绑定**问题；解决办法是用默认参数固定当前值，或者把函数定义在另一个函数里。
            
            ```python
            count = 0
            
            def bump() -> None:
                global count
                count += 1
            
            def make_counter() -> "Callable[[], int]":
                total = 0
                def step() -> int:
                    nonlocal total
                    total += 1
                    return total
                return step
            
            counter_a = make_counter()
            print(counter_a(), counter_a())     # 1 2，每个闭包独立
            
            fs = [lambda: i for i in range(3)]
            print([f() for f in fs])            # [2, 2, 2] 延迟绑定
            
            fs = [lambda i=i: i for i in range(3)]
            print([f() for f in fs])            # [0, 1, 2] 用默认参数固定
            ```
            
            闭包可以通过 `__closure__` 检查捕获了哪些变量：`counter_a.__closure__[0].cell_contents` 就是当前的 `total`。这些单元只读观察，真正修改要走 `nonlocal`。
            
            ```python
            def make_counter() -> "Callable[[], int]":
                total = 0
                def step() -> int:
                    nonlocal total
                    total += 1
                    return total
                return step
            
            c = make_counter()
            c()
            print(c.__closure__)                       # 一个 cell 的 tuple
            print(c.__closure__[0].cell_contents)      # 1
            print(c.__code__.co_freevars)              # ('total',)
            print(c.__code__.co_varnames)
            ```
            
            ## 装饰器
            
            装饰器本质是 `f = deco(f)`：接收函数、返回新函数（或别的可调用对象）。`functools.wraps` 保留原函数的 `__name__`、`__doc__`、`__wrapped__`，否则调试与自省会全乱。
            
            带参数的装饰器是「三层结构」：最外层接收装饰器参数，返回真正的装饰器。`functools.lru_cache`、Flask 的 `@app.route("/")`、pytest 的 `@pytest.mark.parametrize(...)` 都是这种形态。
            
            ```python
            from functools import wraps
            
            def retry(times: int = 3):
                def deco(fn):
                    @wraps(fn)
                    def wrapper(*args, **kwargs):
                        for attempt in range(1, times + 1):
                            try:
                                return fn(*args, **kwargs)
                            except ValueError as exc:
                                if attempt == times:
                                    raise
                                print("retry", attempt, exc)
                    return wrapper
                return deco
            
            calls = {"n": 0}
            
            @retry(times=3)
            def unstable() -> int:
                calls["n"] += 1
                if calls["n"] < 3:
                    raise ValueError("暂时失败")
                return calls["n"]
            
            print(unstable())
            print(unstable.__name__)        # 仍然是 unstable，wraps 的功劳
            ```
            
            类也能当装饰器：实现 `__call__` 即可，好处是可以把状态存在实例里，坏处是签名与自省不如函数直观。
            
            ```python
            from functools import update_wrapper
            
            class CountCalls:
                def __init__(self, fn):
                    self.fn = fn
                    self.count = 0
                    update_wrapper(self, fn)
            
                def __call__(self, *args, **kwargs):
                    self.count += 1
                    return self.fn(*args, **kwargs)
            
            @CountCalls
            def ping() -> str:
                return "pong"
            
            ping()
            ping()
            print(ping.count)       # 2
            ```
            
            ## 类内三个常用装饰器
            
            `@staticmethod` 不自动传入任何参数，纯粹是命名空间归类的函数；`@classmethod` 第一个参数是类本身，常见于备选构造器（`from_dict`、`from_json`）；`@property` 把方法暴露为属性，第 05 章会深入 setter 与描述符。
            
            ```python
            class Temperature:
                def __init__(self, celsius: float) -> None:
                    self._celsius = celsius
            
                @classmethod
                def from_fahrenheit(cls, f: float) -> "Temperature":
                    return cls((f - 32) * 5 / 9)
            
                @staticmethod
                def is_valid(c: float) -> bool:
                    return c >= -273.15
            
                @property
                def fahrenheit(self) -> float:
                    return self._celsius * 9 / 5 + 32
            
            t = Temperature.from_fahrenheit(212)
            print(t.fahrenheit)                 # 100.0
            print(Temperature.is_valid(-300))
            ```
            
            ## 高阶函数与 functools
            
            `partial` 固定部分参数，适合复用回调签名；`lru_cache` 记忆化递归与纯函数，参数必须可哈希；`reduce` 做累积运算，但绝大多数场景 `sum`、`math.prod` 或显式循环更清楚。
            
            `lambda` 只适合单表达式、无语句的情形：作为 `key=` 的参数、回调、简单的工厂返回。需要多行、需要注解、需要在 traceback 里看到名字时，写 `def`。团队成员可能需要单独测试它——`def` 才有名字。
            
            ```python
            from functools import lru_cache, partial, reduce
            from operator import mul
            
            def power(base: int, exp: int) -> int:
                return base ** exp
            
            square = partial(power, exp=2)
            cube = partial(power, exp=3)
            print(square(7), cube(3))
            
            @lru_cache(maxsize=None)
            def fib(n: int) -> int:
                if n < 2:
                    return n
                return fib(n - 1) + fib(n - 2)
            
            print(fib(80))
            print(fib.cache_info())
            
            print(reduce(mul, range(1, 6)))     # 120，等价 math.prod
            rows = [("amy", 90), ("bob", 85), ("cid", 95)]
            print(max(rows, key=lambda r: r[1]))
            print(sorted(rows, key=lambda r: (-r[1], r[0])))
            ```
            
            ::: note 递归不会自动加速
            没有 `lru_cache` 的朴素递归斐波那契是 O(2^n)；加了缓存才是 O(n)。但 CPython 的递归深度默认约 1000，深度递归仍应改成迭代或显式栈。
            :::
            
            ::: key 循环变量共享同一份
            闭包里延迟绑定的根因是「捕获变量而非值」。任何在循环里创建 lambda、生成器、回调的代码，都要在创建时就固定当前值（默认参数或 `partial`）。
            :::
            
            ## 小结
            
            - `for-else` 在循环未被 `break` 时执行，适合「查找 + 提前退出」；`continue` 跳过本轮剩余代码。
            - `match` 是结构化模式匹配，支持解构、`|` 或模式、守卫；裸名字是捕获变量，不是常量。
            - 参数顺序固定为位置、默认、`*args`、仅限关键字、`**kwargs`；`/` 和 `*` 分别划定仅限位置与仅限关键字。
            - 默认值在函数定义时求值一次，可变默认值必须换成 `None` 哨兵。
            - 作用域是 LEGB，函数内任何赋值都会让名字在整个函数里成为局部变量。
            - 闭包捕获变量本身，循环里创建函数要防止延迟绑定，用默认参数或 `partial` 固定值。
            - 装饰器是 `f = deco(f)`，带参数的装饰器是三层结构，记得 `functools.wraps`。
            - `partial`、`lru_cache`、`reduce` 各有适用面；`lambda` 只用在单表达式的小场景。
            
            ## 本关速查
            - 闭包里延迟绑定的根因是「捕获变量而非值」。
            
            > 本关改编自《Python 学习手册》第 04 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            numbers = [3, 7, 2, 9, 4]
            
            target = 8
            for n in numbers:
                if n == target:
                    print("found", n)
                    break
            else:
                print("not found")          # 没有 break 时才执行
            
            i = 0
            while i < len(numbers):
                if numbers[i] % 2 == 0:
                    i += 1
                    continue                # 跳过后面的代码，继续下一轮
                print("odd", numbers[i])
                i += 1
            
            label = "even" if target % 2 == 0 else "odd"
            print(label)
            """,
            DemoExpected: """
            not found
            odd 3
            odd 7
            odd 9
            even
            """,
            DemoSource: "auto:block1",
            Diagram: null,
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/controlflow.html", "Python 教程：流程控制", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/reference/compound_stmts.html", "Python：复合语句", "事实核对"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 5,
            Key: "python/05-oop",
            Title: "面向对象",
            Summary: "类与实例、属性与描述符、魔术方法、继承与 MRO、dataclass 与 slots、抽象基类、枚举与组合优于继承。",
            BodyMd: """
            > 导读：类与实例、属性与描述符、魔术方法、继承与 MRO、dataclass 与 slots、抽象基类、枚举与组合优于继承。
            
            ![客栈小剧场 · 面向对象](course/python/05-oop.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            ## 类与实例：三个容易混淆的概念
            
            `class` 语句执行时创建一个类对象，类自己也是一个对象，属于 `type` 的实例。实例由 `__new__` 分配、由 `__init__` 初始化。绝大多数时候只写 `__init__`；需要控制不可变类型子类（如 `tuple` 子类）或单例时，才实现 `__new__`。
            
            `self` 没有魔法，它就是普通的第一参数，名字可以随便改，但没人这么干。实例方法在类字典里是**普通函数**，通过实例访问时才被绑定成方法对象（bound method），这一步正是 descriptor 协议在起作用。
            
            方法分三类：实例方法接收 `self`，类方法 `@classmethod` 接收 `cls`，静态方法 `@staticmethod` 什么都不接收。`__slots__` 声明后实例不再有 `__dict__`，每个属性的存储开销从字典降为定长槽位，内存显著降低，代价是不能动态加属性、不能和带 `__dict__` 的父类混用。
            
            ```python
            class Point:
                __slots__ = ("x", "y")
                dims = 2                     # 类属性，所有实例共享
            
                def __init__(self, x: float, y: float) -> None:
                    self.x = x
                    self.y = y
            
                def __repr__(self) -> str:
                    return f"Point({self.x!r}, {self.y!r})"
            
            p = Point(1.0, 2.0)
            print(p, p.dims)
            print(type(p) is Point, isinstance(p, Point))
            print(p.__slots__)
            
            try:
                p.z = 3                      # 没有 __dict__，也不会走 slots
            except AttributeError as exc:
                print("AttributeError:", exc)
            ```
            
            坑在这里：`__slots__` 只限制实例属性，类属性仍然可以任意添加；如果子类不声明 `__slots__`，子类实例又会有 `__dict__`，父类的省内存效果只对父类实例生效。
            
            ## 属性机制：property 与描述符
            
            `@property` 让方法在访问时求值，`@x.setter` 让赋值走校验逻辑。属性访问是 Python 里最常被低估的机制：方法、属性、类方法在类字典里都只是「实现了 `__get__` 的对象」，这就是 descriptor（描述符）协议。
            
            描述符规则：类属性中定义了 `__get__`/`__set__`/`__delete__` 的对象，在实例属性访问时优先介入。只实现 `__get__` 的称非数据描述符（non-data descriptor），函数就是这种；同时实现 `__set__` 的称数据描述符，优先级高于实例字典。下面用描述符实现「只允许正数」的字段校验。
            
            ```python
            from typing import Any
            
            class Positive:
                def __set_name__(self, owner: type, name: str) -> None:
                    self.name = name
            
                def __get__(self, obj: Any, objtype: type | None = None) -> Any:
                    if obj is None:
                        return self
                    return obj.__dict__[self.name]
            
                def __set__(self, obj: Any, value: float) -> None:
                    if value <= 0:
                        raise ValueError(f"{self.name} must be positive")
                    obj.__dict__[self.name] = value
            
                def __delete__(self, obj: Any) -> None:
                    del obj.__dict__[self.name]
            
            class Order:
                price = Positive()
                quantity = Positive()
            
                def __init__(self, price: float, quantity: int) -> None:
                    self.price = price
                    self.quantity = quantity
            
            o = Order(9.9, 3)
            print(o.price, o.quantity)
            try:
                o.price = -1
            except ValueError as exc:
                print("ValueError:", exc)
            ```
            
            `__getattr__` 与 `__getattribute__` 的区别是面试高频：`__getattribute__` 对**每一次**属性访问都被调用，默认实现会查实例字典、数据描述符、类字典；`__getattr__` 只在前者抛出 `AttributeError` 之后作为兜底被调用。日常扩展用 `__getattr__`，改 `__getattribute__` 极易造成无限递归。
            
            ```python
            class Config:
                def __init__(self, **values: object) -> None:
                    self._data = values
            
                def __getattr__(self, name: str) -> object:
                    try:
                        return self._data[name]
                    except KeyError:
                        raise AttributeError(name) from None
            
            cfg = Config(host="localhost", port=8000)
            print(cfg.host, cfg.port)
            print(getattr(cfg, "debug", False))
            ```
            
            注意 `__getattr__` 里必须抛 `AttributeError`，不能抛 `KeyError`，否则 `hasattr` 与 `getattr(..., default)` 都会失效。
            
            ## 魔术方法：让对象说 Python
            
            魔术方法（magic method，也称 dunder method，双下划线方法）让自定义类接入语言内建语义。下面是最常用的一批。`__repr__` 面向开发者，应尽量返回可重建对象的表达式；`__str__` 面向用户，缺省时回退到 `__repr__`。
            
            定义了 `__eq__` 而不定义 `__hash__`，类会变成不可哈希（`__hash__` 被设为 `None`）；因为值相等但哈希不同的对象会破坏字典和集合。可变对象应当不可哈希，这正是 `list` 与 `tuple` 的分野。
            
            ```python
            from functools import total_ordering
            
            @total_ordering
            class Money:
                def __init__(self, cents: int) -> None:
                    self.cents = cents
            
                def __repr__(self) -> str:
                    return f"Money({self.cents})"
            
                def __str__(self) -> str:
                    return f"${self.cents / 100:.2f}"
            
                def __eq__(self, other: object) -> bool:
                    if not isinstance(other, Money):
                        return NotImplemented
                    return self.cents == other.cents
            
                def __hash__(self) -> int:
                    return hash((Money, self.cents))
            
                def __lt__(self, other: "Money") -> bool:
                    if not isinstance(other, Money):
                        return NotImplemented
                    return self.cents < other.cents
            
                def __add__(self, other: "Money") -> "Money":
                    return Money(self.cents + other.cents)
            
            a, b = Money(150), Money(1250)
            print(a, repr(b), a == Money(150), a < b)
            print(a + b)
            print({a: "cheap", b: "pricey"}[a])
            ```
            
            `__eq__` 对无法比较的类型应返回 `NotImplemented` 而不是 `False`，这样 Python 会尝试反射比较，也能让 `1 == "1"` 得到正确的 `False`。`@total_ordering` 在只定义了 `__eq__` 和 `__lt__` 时自动补出 `__le__`、`__gt__`、`__ge__`。
            
            | 魔术方法 | 触发场景 | 关键点 |
            | --- | --- | --- |
            | `__repr__`/`__str__` | `repr()`/`print()` | `str` 缺省回退到 `repr` |
            | `__eq__` | `==` | 返回 `NotImplemented` 交给对方 |
            | `__hash__` | 放入 `dict`/`set` | 定义 `__eq__` 后默认不可哈希 |
            | `__lt__` | `<` 排序 | 配 `total_ordering` 或全部比较方法 |
            | `__len__` | `len()` | 返回值必须是非负 `int` |
            | `__getitem__` | `obj[i]` | 可支持切片，也可让对象可迭代 |
            | `__iter__` | `for` | 返回迭代器，第 08 章展开 |
            | `__contains__` | `in` | 不定义时退化为 `__iter__` |
            | `__call__` | `obj()` | 让实例像函数一样可调用 |
            | `__enter__`/`__exit__` | `with` | 返回 `False` 则异常继续传播 |
            | `__init_subclass__` | 子类定义时 | 类装饰器的轻量替代 |
            
            ```python
            class Playlist:
                def __init__(self, songs: list[str]) -> None:
                    self._songs = songs
            
                def __len__(self) -> int:
                    return len(self._songs)
            
                def __getitem__(self, index: int) -> str:
                    return self._songs[index]
            
                def __iter__(self):
                    return iter(self._songs)
            
                def __contains__(self, song: object) -> bool:
                    return song in self._songs
            
                def __call__(self, times: int) -> None:
                    for _ in range(times):
                        print(" -> ".join(self._songs))
            
            pl = Playlist(["intro", "verse", "chorus"])
            print(len(pl), pl[0], pl[-1])
            print("chorus" in pl, list(pl))
            pl(2)
            ```
            
            `__enter__`/`__exit__` 的细节（例如 `__exit__` 返回 `True` 会吞掉异常）在异常与上下文管理器一章细讲。
            
            ## 继承与 MRO
            
            Python 支持多重继承，方法解析顺序由 C3 线性化算出的 MRO 决定。`Cls.__mro__` 可以直接看顺序。`super()` 不是「调用父类」，而是「在 MRO 里找下一个类」，所以多重继承下必须每个类都用 `super().__init__(...)` 协作，否则初始化链会断。
            
            菱形继承的经典解法就是协作式 `super()`：每个 `__init__` 接收并转发 `**kwargs`，把关键字参数一路传到底。不这样做，就会出现「基类初始化了两次」或「某个基类根本没被初始化」的问题。
            
            ```python
            class Base:
                def __init__(self, **kwargs: object) -> None:
                    super().__init__(**kwargs)
                    print("Base init")
            
            class A(Base):
                def __init__(self, **kwargs: object) -> None:
                    super().__init__(**kwargs)
                    print("A init")
            
            class B(Base):
                def __init__(self, **kwargs: object) -> None:
                    super().__init__(**kwargs)
                    print("B init")
            
            class C(A, B):
                def __init__(self, **kwargs: object) -> None:
                    super().__init__(**kwargs)
                    print("C init")
            
            print([cls.__name__ for cls in C.__mro__])
            c = C()
            print(isinstance(c, Base), issubclass(C, B))
            ```
            
            输出顺序是 `Base init`、`B init`、`A init`、`C init`，MRO 为 C → A → B → Base → object。`isinstance` 与 `issubclass` 都尊重 MRO 与 `__instancecheck__`，对抽象基类还能做结构化判断。
            
            ## 抽象基类与协议
            
            `abc.ABC` 加 `@abstractmethod` 表示「子类必须实现」。含未实现抽象方法的子类无法实例化，这是约定成规的接口。`collections.abc` 提供现成的 ABC，比如 `Sequence`、`Mapping`，自定义容器只需实现少量方法再继承，其余方法由 mixin 补齐。
            
            Protocol 是结构化子类型：不要求继承，只看有没有对应的方法。一句话记住它的存在，第 06 章会与类型注解联合讲解。
            
            ```python
            from abc import ABC, abstractmethod
            from collections.abc import Sequence
            
            class Shape(ABC):
                @abstractmethod
                def area(self) -> float:
                    ...
            
                def describe(self) -> str:
                    return f"{type(self).__name__} 面积 {self.area():.2f}"
            
            class Square(Shape):
                def __init__(self, side: float) -> None:
                    self.side = side
            
                def area(self) -> float:
                    return self.side ** 2
            
            print(Square(3).describe())
            try:
                Shape()
            except TypeError as exc:
                print("TypeError:", exc)
            
            def total_area(shapes: Sequence[Shape]) -> float:
                return sum(s.area() for s in shapes)
            
            print(total_area([Square(2), Square(3)]))
            ```
            
            ### 抽象基类与 protocol
            
            ::: note Protocol 不是 ABC
            ABC 按名义子类型（nominal subtyping）判断，必须显式继承；Protocol 按结构化子类型（structural subtyping）判断，只要方法对得上就算通过。两者在 `isinstance` 上的行为也不同，`runtime_checkable` 才能用于运行时检查。
            :::
            
            ## dataclass：少写样板
            
            手写 `__init__`、`__repr__`、`__eq__` 的类在业务代码里占比很高，`@dataclass` 自动生成这些方法。常用选项：`frozen=True` 让实例不可变并可哈希，`order=True` 生成比较方法，`slots=True`（3.10+）生成 `__slots__`，`kw_only=True` 让字段只能用关键字传入。
            
            可变默认值在 dataclass 里会直接报错（`ValueError: mutable default`），必须写 `field(default_factory=list)`。`field()` 还支持 `init=False`、`repr=False`、`compare=False`，适合派生的内部状态。
            
            ```python
            from dataclasses import dataclass, field
            
            @dataclass(frozen=True, slots=True)
            class User:
                name: str
                age: int
                tags: list[str] = field(default_factory=list)
            
                def __post_init__(self) -> None:
                    if self.age < 0:
                        raise ValueError("age must be non-negative")
            
            u = User("amy", 30, ["admin"])
            print(u)
            print(u == User("amy", 30, ["admin"]))
            print(hash(User("amy", 30, ("admin",))))
            
            try:
                u.name = "bob"
            except Exception as exc:
                print(type(exc).__name__, exc)
            ```
            
            坑在这里：`frozen=True` 只阻止属性重新绑定，`tags` 这种可变字段仍然能 `append`，哈希也要求字段可哈希——把 `list` 放进 frozen dataclass 会让 `hash` 在运行时崩溃，列表字段更适合用 `tuple`。
            
            ## 枚举：别再用字符串常量
            
            `enum.Enum` 的成员是单例，比较用 `is`。`IntEnum` 可以与整数比较、能作为整数使用；`StrEnum`（3.11+）成员本身就是 `str` 子类，能直接拼进 f-string 或传给接受字符串的接口，比 `Enum` 少一次 `.value`。`auto()` 自动编号。
            
            ```python
            from enum import StrEnum, IntEnum, auto
            
            class Role(StrEnum):
                ADMIN = "admin"
                USER = "user"
            
            class Status(IntEnum):
                PENDING = auto()
                RUNNING = auto()
                DONE = auto()
            
            print(Role.ADMIN, f"role={Role.ADMIN}")
            print(Status.DONE == 3, list(Status))
            print(Role.ADMIN.value, str(Role("user")))
            ```
            
            枚举值在序列化、日志、API 契约里都比散落的字符串常量安全：拼错的属性名会立刻 `AttributeError`，而不是在运行到某条分支时才暴露。
            
            ## 组合优于继承与「神类」
            
            继承用于「is-a」（子类型语义），组合用于「has-a」（功能复用）。一个类如果为了复用几行代码而继承，往往在两三层之后就开始互相纠缠：父类新增方法污染子类命名空间、方法覆盖顺序难追踪、改父类要考虑所有子类。
            
            「神类」（god class）的典型症状：几百行、二十个方法、七个不同领域的状态、外部都要按顺序调用。拆解方式是按职责拆成小对象，用组合拼起来，每个小对象单独测试。
            
            ```python
            class Message:
                def __init__(self, text: str) -> None:
                    self.text = text
            
            class Repo:
                def __init__(self) -> None:
                    self.items: list[Message] = []
            
                def save(self, msg: Message) -> None:
                    self.items.append(msg)
            
            class Mailer:
                def send(self, msg: Message) -> str:
                    return f"sent: {msg.text}"
            
            class Notifier:
                def __init__(self, repo: Repo, mailer: Mailer) -> None:
                    self.repo = repo
                    self.mailer = mailer
            
                def notify(self, text: str) -> str:
                    msg = Message(text)
                    self.repo.save(msg)
                    return self.mailer.send(msg)
            
            n = Notifier(Repo(), Mailer())
            print(n.notify("hello"))
            ```
            
            组合让依赖显式传入（依赖注入的雏形），测试里可以塞假的 `Mailer`，替换实现不影响调用方。
            
            ::: warn 别在 `__init__` 里做重活
            构造函数里发网络请求、读文件、启动线程，会让测试必须 mock 这些副作用，也让异常栈更难追踪。把重活挪到显式的 `load()`/`connect()` 方法，构造只做赋值。
            :::
            
            ::: tip 先问「是还是用」
            设计类关系时问一句：这东西「是」另一个东西，还是「用」另一个东西？「是」用继承，「用」用组合。拿不准时默认用组合，改起来成本低得多。
            :::
            
            ## 小结
            
            - `__new__` 负责创建、`__init__` 负责初始化；`__slots__` 省内存但子类不声明就失效。
            - `@property` 只是 descriptor 的一层糖；数据描述符优先于实例字典，非数据描述符次之。
            - `__getattribute__` 每次访问都调用，`__getattr__` 只在找不到时兜底，后者必须抛 `AttributeError`。
            - `__repr__` 面向开发者，`__str__` 面向用户；`__eq__` 与 `__hash__` 要一起考虑，可变对象不可哈希。
            - MRO 由 C3 线性化决定；多重继承必须协作式 `super()`，否则初始化链断裂。
            - ABC 按名义子类型约束，Protocol 按结构化子类型约束，后者与静态检查配合更好。
            - dataclass 用 `field(default_factory=...)` 处理可变默认值，`frozen`、`slots`、`kw_only` 按需开启。
            - 枚举比字符串常量安全；能组合就别继承，拒绝堆出「神类」。
            
            ## 本关速查
            - 类与实例：三个容易混淆的概念
            - 属性机制：property 与描述符
            - 魔术方法：让对象说 Python
            - 继承与 MRO
            
            > 本关改编自《Python 学习手册》第 05 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            class Point:
                __slots__ = ("x", "y")
                dims = 2                     # 类属性，所有实例共享
            
                def __init__(self, x: float, y: float) -> None:
                    self.x = x
                    self.y = y
            
                def __repr__(self) -> str:
                    return f"Point({self.x!r}, {self.y!r})"
            
            p = Point(1.0, 2.0)
            print(p, p.dims)
            print(type(p) is Point, isinstance(p, Point))
            print(p.__slots__)
            
            try:
                p.z = 3                      # 没有 __dict__，也不会走 slots
            except AttributeError as exc:
                print("AttributeError:", exc)
            """,
            DemoExpected: """
            Point(1.0, 2.0) 2
            True True
            ('x', 'y')
            AttributeError: 'Point' object has no attribute 'z'
            """,
            DemoSource: "auto:block1",
            Diagram: null,
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/classes.html", "Python 教程：类", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/library/dataclasses.html", "Python：dataclasses", "事实核对"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 6,
            Key: "python/06-typing",
            Title: "类型注解与现代类型系统",
            Summary: "从 typing 到 PEP 604/695：泛型、协议、TypedDict、Literal、TypeVar、类型收窄与 mypy/pyright 的用法，类型即文档也是检查器。",
            BodyMd: """
            > 导读：从 typing 到 PEP 604/695：泛型、协议、TypedDict、Literal、TypeVar、类型收窄与 mypy/pyright 的用法，类型即文档也是检查器。
            
            ![客栈小剧场 · 类型注解与现代类型系统](course/python/06-typing.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            ## 为什么值得写注解
            
            Python 的类型注解默认**不执行**，它只是一份元数据：给读代码的人看、给 IDE 做补全、给静态检查器做推断、给框架做运行时反射（pydantic、FastAPI 都靠这个）。这四点分别对应文档、体验、质量、生态，任何一条都足以让你在团队项目里认真对待注解。
            
            关键认知：注解不能替代运行时校验。用户输入、JSON 解析出来的数据，注解管不了；要真正保证边界上的数据形状，得靠 `isinstance`、pydantic 或 `TypedDict` 加手写校验。
            
            ```python
            def total(prices: list[float], tax: float = 0.0) -> float:
                return sum(prices) * (1 + tax)
            
            # 标注是提示，不是强制
            print(total([1, 2, 3]))
            print(total(["1", "2"]))        # 运行时照样报错，只是原因不同
            print(total.__annotations__)    # 3.14 起是延迟求值的注解
            ```
            
            ::: tip 注解也是文档
            函数签名里的 `list[float]`、返回值的 `-> float`，比 docstring 里写「参数 prices 是浮点列表」更难过期。签名与实现放在同一处，改错时 IDE 会立刻提示。
            :::
            
            ## 基础：变量、函数与 Optional
            
            变量注解只影响检查器，不会创建对象；函数签名同理。可选类型过去写 `Optional[T]`，3.10+ 用 `T | None` 更短，两者等价。
            
            `Any` 与 `object` 的区别必须讲清：`Any` 关掉检查器（任何操作都放行，并且返回也是 `Any`），`object` 是所有类型的最小公共父类型，访问任何非 `object` 方法都会被拒绝。`NoReturn` 与 3.11 的 `Never` 表示「函数永不返回」（抛异常或死循环），用于辅助控制流分析。
            
            | 写法 | 含义 | 检查器行为 |
            | --- | --- | --- |
            | `int` | 具体类型 | 严格检查 |
            | `int` 或 `None` | 可能为空 | 使用前必须收窄 |
            | `Optional[int]` | 同上，旧写法 | 与上者等价 |
            | `Any` | 任意类型 | 全部放行，并向四周传染 |
            | `object` | 任意对象 | 只能调用 `object` 的方法 |
            | `Never` / `NoReturn` | 永不返回 | 用于不可能到达的分支 |
            
            ```python
            from typing import Any, Never, NoReturn
            
            def greet(name: str, times: int = 1) -> str:
                return "; ".join(f"hi {name}" for _ in range(times))
            
            def log_and_exit(msg: str) -> NoReturn:
                raise SystemExit(msg)
            
            def consume(x: object) -> str:
                return repr(x)          # object 只能用 object 的方法
            
            def passthrough(x: Any) -> Any:
                return x.method_that_might_exist()      # 检查器不报错
            
            def fail(msg: str) -> Never:
                raise ValueError(msg)
            
            greet("amy", 2)
            print(consume(42), passthrough([1]))
            ```
            
            ::: warn Any 会传染
            `Any` 进入一个变量后，后续基于它的运算、属性访问、嵌套容器都会静默变成 `Any`，检查器的保护一路失效。`Any` 只应在与无类型第三方库的边界上出现，并且尽量立刻用 `cast` 或校验收敛成具体类型。
            :::
            
            ## 容器类型与抽象类型
            
            内置容器已经支持 PEP 585 泛型写法：`list[int]`、`dict[str, float]`、`tuple[int, ...]`、`tuple[int, str]`（定长异构）、`set[int]`。3.9 之前的小写 `List`/`Dict` 来自 `typing`，新代码不必再用。
            
            参数用抽象类型、返回用具体类型，这是接口设计的经验法则：参数声明 `Iterable[T]`/`Sequence[T]`/`Mapping[K, V]`，调用方传什么兼容类型都行；返回值声明 `list[T]`/`dict[K, V]`，调用方知道拿到的是什么。
            
            | 抽象类型 | 来源 | 参数该用它的理由 |
            | --- | --- | --- |
            | `Iterable[T]` | `collections.abc` | 只遍历一次，接受生成器与容器 |
            | `Sequence[T]` | `collections.abc` | 需要索引、`len`、切片 |
            | `Mapping[K, V]` | `collections.abc` | 只读字典视图，不承诺可变 |
            | `MutableMapping` | `collections.abc` | 明确要修改，比如写入缓存 |
            | `Callable[[int, str], bool]` | `collections.abc` | 描述回调的完整签名 |
            | `Hashable` | `collections.abc` | 作为 `dict` 键或 `set` 元素 |
            
            ```python
            from collections.abc import Iterable, Mapping, Sequence
            
            def average(nums: Iterable[float]) -> float:
                items = list(nums)
                return sum(items) / len(items) if items else 0.0
            
            def head_all(rows: Sequence[Mapping[str, int]]) -> list[int]:
                return [r["id"] for r in rows]
            
            print(average(x for x in [1.0, 2.0, 3.0]))
            print(head_all([{"id": 1}, {"id": 2}]))
            pair: tuple[int, str] = (1, "a")
            nums: tuple[int, ...] = (1, 2, 3)
            table: dict[str, list[int]] = {"a": [1]}
            ```
            
            坑在这里：`list` 是可变的，在类型系统里是不变的（invariant），`list[int]` 不能被当成 `list[float]`；而 `Sequence`、`Iterable` 是只读的，可以协变。参数写 `Sequence[int]` 能接受更多调用方的类型，也更诚实地说明「我只读不写」。
            
            ## 泛型：TypeVar、Generic 与 PEP 695
            
            旧写法用 `TypeVar` 声明类型变量，用 `Generic[T]` 声明泛型类。3.12 引入 PEP 695 新语法：`class Box[T]:` 与 `def firstT`，类型参数作用域限定在类或函数内，不再需要全局 `TypeVar`，也不会与同名变量冲突。
            
            新旧语法可以共存，新项目一律用 PEP 695；维护老库时读得懂旧写法即可。3.12+ 还支持类型参数上界 `T: SomeProtocol` 与默认值 `T = int`。
            
            ```python
            from typing import Generic, TypeVar
            
            T = TypeVar("T")
            
            class OldBox(Generic[T]):
                def __init__(self, item: T) -> None:
                    self.item = item
            
                def get(self) -> T:
                    return self.item
            
            def old_first(items: list[T]) -> T:
                return items[0]
            
            class Box[T]:
                def __init__(self, item: T) -> None:
                    self.item = item
            
                def get(self) -> T:
                    return self.item
            
                def mapU -> "Box[U]":
                    return Box(fn(self.item))
            
            def firstT -> T:
                return items[0]
            
            print(OldBox(1).get(), old_first([2]))
            print(Box("x").map(str.upper).get())
            print(first([3]))
            ```
            
            `map[U]` 展示了方法级类型参数：`U` 只在方法内有效，与类的 `T` 互相独立，这正是旧语法里必须额外声明一个 `TypeVar("U")` 的地方。
            
            ## Protocol：结构化子类型
            
            `typing.Protocol` 让「看起来像」就算数：任何实现了 `area` 方法的对象都能传给要求 `HasArea` 的函数，不需要继承。这对接入第三方库、在测试里替换实现极为友好，也是「鸭子类型」的静态化表达。
            
            `@runtime_checkable` 允许 `isinstance` 检查，但只检查方法是否存在，不检查签名；而且它不适用于带非方法成员的 Protocol。尽量避免在运行时依赖它。
            
            ```python
            from typing import Protocol, runtime_checkable
            
            @runtime_checkable
            class HasArea(Protocol):
                def area(self) -> float: ...
            
            class Circle:
                def __init__(self, r: float) -> None:
                    self.r = r
            
                def area(self) -> float:
                    return 3.14159 * self.r ** 2
            
            class Square:
                def __init__(self, side: float) -> None:
                    self.side = side
            
                def area(self) -> float:
                    return self.side ** 2
            
            def report(shape: HasArea) -> str:
                return f"面积 {shape.area():.2f}"
            
            print(report(Circle(1)), report(Square(2)))
            print(isinstance(Circle(1), HasArea))
            ```
            
            坑在这里：实现类里的方法必须带完整标注，否则检查器判定不符合；`@runtime_checkable` 的 `isinstance` 只看名字，不看参数与返回值，可能给出假阳性。
            
            ## 其他常用构造
            
            `Literal` 限定字面量集合；`TypedDict` 描述 JSON 形状的字典；`Final` 表示不可重新绑定；`ClassVar` 表示类级变量（不参与实例初始化）；`Self`（3.11+）表示返回当前类型的实例，适合链式方法与备选构造器；`Annotated[T, meta]` 给类型附加元数据，供框架读取而不影响类型本身。
            
            ```python
            from typing import Annotated, ClassVar, Final, Literal, Self, TypedDict
            
            Mode = Literal["r", "w", "a"]
            MAX_RETRIES: Final = 3
            
            class Movie(TypedDict):
                title: str
                year: int
                tags: list[str]
            
            class Builder:
                count: ClassVar[int] = 0
            
                def __init__(self) -> None:
                    Builder.count += 1
            
                def add(self) -> Self:
                    return self
            
            UserId = Annotated[int, "数据库主键"]
            
            m: Movie = {"title": "Alien", "year": 1979, "tags": ["sci-fi"]}
            mode: Mode = "r"
            b = Builder().add()
            print(m["title"], mode, Builder.count, b)
            ```
            
            需要「语义化 ID」时，`NewType` 比 `Annotated` 更强：`UserId = NewType("UserId", int)` 在静态层面与 `int` 不可混用，运行时就是 `int`，零开销。需要运行时校验时用 pydantic 的 `Annotated[int, Field(gt=0)]`，注解与校验合二为一。
            
            ## 类型收窄
            
            检查器不会自动相信你的判断，它需要证据：`isinstance` 分支、`None` 判空、`match` 的模式匹配、`assert`、`is not None` 的早返回，都是常见的收窄手段。
            
            ```python
            from typing import assert_type
            
            def render(value: int | str | list[str] | None) -> str:
                if value is None:
                    return ""
                if isinstance(value, str):
                    return value
                if isinstance(value, list):
                    return ", ".join(value)
                return str(value)
            
            def tokens(data: dict[str, object]) -> str:
                match data:
                    case {"cmd": str(cmd), "args": list(args)}:
                        return cmd + " " + " ".join(map(str, args))
                    case {"cmd": str(cmd)}:
                        return cmd
                    case _:
                        return "unknown"
            
            assert_type(render(1), str)
            print(render([1, 2]))
            print(tokens({"cmd": "ls", "args": ["-l"]}))
            ```
            
            `render([1, 2])` 在运行时并不做校验，`", ".join([1, 2])` 会抛 `TypeError`——注解只是给检查器的承诺，兑现承诺是调用方的责任。
            
            `assert` 与收窄的关系要分清：`assert x is not None` 对检查器有效，但 `python -O` 会移除断言，运行时校验不能依赖它。生产环境要么写显式 `if ... raise`，要么用专门的校验库。
            
            ## 工具链与注解求值
            
            静态检查器主流是 mypy 与 pyright（VS Code 的 Pylance 以内核形式集成它）。两者对标准库与常见框架的覆盖都很好，差异主要在严格模式的检查项与推断细节：mypy 更可配置、生态更老，pyright 更快、默认更严格。配置集中写在 `pyproject.toml` 里。
            
            对库作者来说，`py.typed` 标记（PEP 561）让检查器知道「这个包自带类型信息」；没有它，检查器会直接忽略包内的注解，调用方拿到的全是 `Any`。
            
            ```toml
            [tool.mypy]
            python_version = "3.14"
            strict = true
            warn_unused_ignores = true
            
            [[tool.mypy.overrides]]
            module = ["legacy_lib.*"]
            ignore_missing_imports = true
            
            [tool.pyright]
            pythonVersion = "3.14"
            typeCheckingMode = "strict"
            reportMissingTypeStubs = true
            ```
            
            注解求值的历史值得记住：3.7 引入 `from __future__ import annotations`，让所有注解变成字符串延迟求值；后来考虑把它设为默认（PEP 563），但运行时反射受了冲击，方案搁置。最终在 **3.14 落地的是 PEP 649/749**：注解默认不再在定义时立即求值，而是在访问 `__annotations__` 时才惰性计算。
            
            这个变化带来三个实际好处：模块导入更快；自引用和前向引用不必加引号；`__annotations__` 仍然返回真实对象而不是字符串，`typing.get_type_hints` 与 `inspect.get_annotations` 的行为更一致。
            
            ```python
            import inspect
            from typing import get_type_hints
            
            class Node:
                def __init__(self, next: Node | None = None) -> None:
                    self.next = next
            
            print(Node.__init__.__annotations__)     # 3.14 起惰性求值
            print(inspect.get_annotations(Node.__init__))
            print(get_type_hints(Node.__init__))
            ```
            
            ::: note 跨版本兼容
            要让同一份代码在 3.13 及更早版本上也能跑，有两种写法：自引用保留字符串引号，或者在文件顶部加 `from __future__ import annotations`。3.14 的延迟求值语义与之兼容，但能拿到真实类型对象。
            :::
            
            ## 常见错误与建议
            
            过度注解与不注解一样有害：所有局部变量都写类型、`Any` 到处填、为通过检查写一堆 `# type: ignore`。注解的真正价值在模块边界：公开函数签名、数据类字段、Protocol 与 TypedDict 定义，这些写对，内部实现交给检查器推断。
            
            另一个常见误区是在运行时用标注做校验：拿 `__annotations__` 加手写 `isinstance` 递归检查，很快会撞上泛型、`Literal`、前向引用、`Annotated` 等边界。需要运行时校验就用 pydantic，它在注解之上提供了一套成熟的校验引擎。
            
            ::: danger 不要用类型注解做业务逻辑
            框架靠 `__annotations__` 做路由或依赖注入是合理的（FastAPI 就是这样），但业务代码里「因为注解写了 `int`，值就一定是 `int`」这个假设不成立。运行时的真相永远以实际对象为准。
            :::
            
            ## 小结
            
            - 注解默认不执行，服务于文档、补全、静态检查与框架反射；运行时校验要另做。
            - `Optional[T]` 与 `T | None` 等价；`Any` 关闭检查并会传染，`object` 只放行 `object` 的方法。
            - 参数写抽象类型（`Iterable`/`Sequence`/`Mapping`），返回写具体类型（`list`/`dict`）。
            - 泛型新代码用 PEP 695（`class Box[T]`、`def first[T]`），老代码的 `TypeVar` + `Generic` 要能读懂。
            - Protocol 用结构化子类型替代继承，`runtime_checkable` 只检查成员是否存在。
            - `Literal`、`TypedDict`、`Final`、`ClassVar`、`Self`、`Annotated` 覆盖了大部分日常场景。
            - 收窄靠 `isinstance`、`match`、显式早返回与 `assert`；`assert` 会在 `-O` 下被移除。
            - mypy 与 pyright 配到严格模式，库要带 `py.typed`；3.14 起注解默认延迟求值，自引用不必再引号。
            
            ## 本关速查
            - 为什么值得写注解
            - 基础：变量、函数与 Optional
            - 容器类型与抽象类型
            - 泛型：TypeVar、Generic 与 PEP 695
            
            > 本关改编自《Python 学习手册》第 06 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            from collections.abc import Iterable, Mapping, Sequence
            
            def average(nums: Iterable[float]) -> float:
                items = list(nums)
                return sum(items) / len(items) if items else 0.0
            
            def head_all(rows: Sequence[Mapping[str, int]]) -> list[int]:
                return [r["id"] for r in rows]
            
            print(average(x for x in [1.0, 2.0, 3.0]))
            print(head_all([{"id": 1}, {"id": 2}]))
            pair: tuple[int, str] = (1, "a")
            nums: tuple[int, ...] = (1, 2, 3)
            table: dict[str, list[int]] = {"a": [1]}
            """,
            DemoExpected: """
            2.0
            [1, 2]
            """,
            DemoSource: "auto:block3",
            Diagram: null,
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/library/typing.html", "Python：typing", "事实核对"),
                new("https://peps.python.org/pep-0604/", "PEP 604：联合类型新语法", "讲法参考"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 7,
            Key: "python/07-modules",
            Title: "模块、包与标准库",
            Summary: "模块与包机制、import 的执行模型、__init__ 与 __main__、常用标准库（collections、itertools、functools、pathlib、json、datetime）。",
            BodyMd: """
            > 导读：模块与包机制、import 的执行模型、__init__ 与 __main__、常用标准库（collections、itertools、functools、pathlib、json、datetime）。
            
            ![客栈小剧场 · 模块、包与标准库](course/python/07-modules.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            写一个 `utils.py`，`import` 它之后控制台多打印了一行日志；换个目录运行，`ImportError` 又冒了出来。两个现象背后是同一件事：`import` 是一条语句，执行时会真的运行被导入文件里的代码，而「找到哪个文件」取决于 `sys.path` 谁在最前。
            
            ## import 做了什么
            
            `import foo` 的执行顺序可以拆成四步：
            
            1. 查 `sys.modules`，命中就直接绑定已有模块对象，不再执行文件。
            2. 未命中则交给 `sys.meta_path` 上的 finder（查找器）定位，默认先查内置与冻结模块，再遍历 `sys.path`。
            3. 为模块创建对象、登记进 `sys.modules`，然后从头执行它的顶层语句。
            4. 执行完把名字绑定到当前作用域；包登记的是 `__init__`。
            
            ```python
            import sys
            
            print("before:", "json" in sys.modules)
            import json
            
            print("after:", "json" in sys.modules)
            print(json.__name__, json.__file__)
            import json as again   # 只拿到缓存对象，不重新执行文件
            print(again is json)
            ```
            
            坑在这里：模块在第 3 步末就登记了，**顶层语句还在执行中**，循环导入拿到的因此是「半成品」。
            
            ### `__name__` 与 `__main__`
            
            每个模块对象都有 `__name__`。`python foo.py` 直接运行时，被运行的文件得到特殊名字 `"__main__"` 而非文件名，于是同一份文件被运行和被导入时行为可以不同。这正是 `__main__` 守卫要解决的问题：
            
            ```python
            def summarize(rows: list[int]) -> dict[str, int]:
                return {"count": len(rows), "total": sum(rows)}
            
            if __name__ == "__main__":
                data = [3, 1, 4, 1, 5, 9, 2, 6]
                print(summarize(data))
            ```
            
            `if __name__ == "__main__":` 就是「只有作为脚本直接执行时才跑这段」，不加守卫，导入就会顺带执行逻辑，即**导入副作用**。
            
            
            
            ::: warn 导入时只该做「定义」
            模块顶层放常量、类与函数定义、以及必要的 import。不要读文件、连数据库、解析命令行参数、`input()`。需要副作用时封装成 `main()`，放进守卫里。
            :::
            
            ## 包的形态与导入规则
            
            包是带 `__init__.py` 的目录，把「模块」扩展成树：导入子模块会先执行父包的 `__init__`，再执行子模块本身。
            
            ```text
            mybot/
            ├── __init__.py      # 包入口：导入时执行
            ├── cli.py           # python -m mybot.cli 的入口
            ├── core/
            │   ├── __init__.py
            │   └── engine.py
            └── plugins/
                ├── __init__.py
                └── ping.py
            ```
            
            | 形态 | 有 `__init__.py` | 典型用途 | 注意点 |
            | --- | --- | --- | --- |
            | 普通包 | 是 | 绝大多数项目与库 | `__init__` 会自动执行 |
            | 命名空间包 | 否 | 插件、分片发布 | 拼错目录不报错，`__file__` 为 `None` |
            | 单文件模块 | 不适用 | 小型工具、脚本 | 文件名即模块名 |
            | zip 中的包 | 视内容而定 | 单文件分发 | 不能包含 C 扩展 |
            
            ### 绝对导入与相对导入
            
            绝对导入从包的顶层写起；相对导入以当前模块所在包为基准，`.` 表示当前包，`..` 表示上一级：
            
            ```python
            from ..plugins import ping        # 上一级包的 plugins 子包
            from . import helpers             # 同级模块
            
            def run(name: str) -> str:
                return ping.reply(name) + helpers.suffix()
            ```
            
            坑在这里：相对导入只在「模块属于某个包」时可用。直接 `python mybot/core/engine.py` 时它的 `__name__` 是 `__main__`，不属于任何包，`from . import` 直接 `ImportError`。改用 `python -m mybot.core.engine`。
            
            ### `__all__` 与 `from pkg import *`
            
            `__all__` 是字符串列表，声明 `from 模块 import *` 导出的名字，也向 IDE 与检查器标记公开 API。没有它时，`import *` 导出所有不以下划线开头的名字，包的入口文件通常这样写：
            
            ```python
            from .core.engine import run
            from .plugins.ping import reply
            
            __all__ = ["run", "reply"]
            ```
            
            ::: tip 别在生产代码里用 `import *`
            它把来源藏起来，读者无法从名字反推模块，还会悄悄覆盖同名变量。只在交互式探索和包入口用，并始终配 `__all__`。
            :::
            
            ## 导入的四个常见坑
            
            **循环导入。** 调整结构：把共享部分下沉到低层模块（如 `mybot/types.py`），或把 import 挪进函数体延后执行。
            
            **`sys.path` 与当前目录。** 脚本所在目录自动排在 `sys.path[0]`。「换个目录就找不到模块」几乎总是没走 `-m`，或没把项目根写进 `PYTHONPATH`。
            
            **`python -m` 的意义。** `python -m pkg.mod` 先把项目根加入 `sys.path`，再从包的角度导入，相对导入正常。可以用 `importlib` 验证点分导入的行为：
            
            **导入副作用。** 「导入即注册」的设计（装饰器在 import 时登记路由）必须保证文件确实被导入。
            
            ```python
            import sys
            from importlib import import_module
            
            print(sys.path[0])
            # 按点分路径导入子模块，拿到的是子模块而非顶层包
            mod = import_module("json.decoder")
            print(mod.__name__, mod.__package__)
            ```
            
            ## 标准库速查
            
            下面按「数据加工、I/O、外部世界」三组过一遍，每项一句话加一个能直接跑的例子，完整全景见第 17 章。
            
            `collections` 是专用容器：`Counter` 直接给出频次排名，`defaultdict(list)` 免写 `setdefault`，`deque(maxlen=N)` 是可限长队列。
            
            ```python
            from collections import Counter, defaultdict, deque, namedtuple
            
            words = "a b a c b a".split()
            print(Counter(words).most_common(2))
            
            groups = defaultdict(list)
            for w in words:
                groups[w[0]].append(w)
            print(dict(groups), deque([1, 2], maxlen=2))
            point = namedtuple("Point", "x y")
            print(point(1, 2)._replace(y=5))
            ```
            
            `itertools` 是惰性迭代器工厂：`chain` 把多个序列串成一条流，`islice` 截取前 N 个且不复制，`product` 适合穷举参数组合。
            
            ```python
            from itertools import chain, groupby, islice, product
            
            print(list(chain([1, 2], "ab")), list(islice(range(100), 3)))
            print(list(product("ab", range(2))))
            rows = [("r", 1), ("r", 2), ("s", 3)]
            grp = groupby(rows, key=lambda r: r[0])
            print([(k, [v for _, v in g]) for k, g in grp])
            ```
            
            `functools` 处理函数：`lru_cache` 做记忆化，递归的 `fib(60)` 因此从指数级降到线性；`partial` 预绑定参数，`reduce` 折叠序列。
            
            ```python
            from functools import lru_cache, partial, reduce
            
            @lru_cache(maxsize=None)
            def fib(n: int) -> int:
                return n if n < 2 else fib(n - 1) + fib(n - 2)
            
            print(fib(60), partial(int, base=2)("1011"))
            print(reduce(lambda a, b: a * b, [1, 2, 3, 4]))
            ```
            
            `pathlib` 用 `/` 拼路径、跨平台分隔符由它处理；`json.dumps(..., ensure_ascii=False)` 能写出可读的中文。
            
            ```python
            import json
            from pathlib import Path
            
            folder = Path("data")
            folder.mkdir(exist_ok=True)
            p = folder / "config.json"
            p.write_text(json.dumps({"owner": "dev"}), encoding="utf-8")
            print(json.loads(p.read_text(encoding="utf-8"))["owner"], p.stem)
            ```
            
            时间戳存 UTC，显示时才转本地。裸的 `datetime.now()` 假设了「本地时区」，跨时区必错；`zoneinfo` 读系统或 `tzdata` 包里的 IANA 时区库。
            
            ```python
            from datetime import datetime, timezone
            from zoneinfo import ZoneInfo
            
            now = datetime.now(ZoneInfo("Asia/Shanghai"))
            print(now.tzinfo, now.utcoffset(), now.astimezone(timezone.utc))
            try:
                ZoneInfo("Mars/Olympus")
            except Exception as exc:
                print("bad zone:", type(exc).__name__)
            ```
            
            `re` 正则需要复用或出现在循环里时，先 `re.compile` 编成对象；`random.Random(seed)` 可避免污染全局状态；`statistics` 比手写累加少踩浮点坑。
            
            ```python
            import math
            import random
            import re
            import statistics
            
            m = re.search(r"(?P<name>\w+)=(?P<val>\d+)", "size=42 ok")
            print(m.group("name"), m.group("val"))
            print(re.sub(r"\s+", " ", "  多个   空白 ").strip())
            nums = [random.uniform(0, 10) for _ in range(1000)]
            print(round(statistics.mean(nums), 3), round(math.hypot(3, 4), 3))
            ```
            
            `tempfile` 建临时目录并在 `with` 退出时清理；`subprocess` 调外部命令要传列表而非字符串，并加 `check=True` 让非零返回码抛异常。
            
            ```python
            import os
            import subprocess
            import sys
            import tempfile
            
            print(os.name, sys.version_info[:2])
            out = subprocess.run(
                [sys.executable, "-c", "print(1 + 1)"],
                capture_output=True, text=True, check=True,
            )
            print(out.stdout.strip())
            with tempfile.TemporaryDirectory() as tmp:
                note = os.path.join(tmp, "note.txt")
                with open(note, "w", encoding="utf-8") as fh:
                    fh.write("hi")
                print(sorted(os.listdir(tmp)))
            ```
            
            `argparse` 把参数解析成对象并自动生成 `--help`；`shutil` 覆盖文件操作里最不想手写的那部分。
            
            ```python
            import argparse
            import shutil
            from pathlib import Path
            
            parser = argparse.ArgumentParser()
            parser.add_argument("src", type=Path)
            args = parser.parse_args()
            shutil.copytree(args.src, Path("copy"), dirs_exist_ok=True)
            print(shutil.disk_usage(Path("copy")).free)
            ```
            
            | 模块 | 一句话 | 记住一个函数 |
            | --- | --- | --- |
            | `collections` | 专用容器 | `Counter` 计数 |
            | `itertools` | 迭代器工具 | `islice` 截断无限序列 |
            | `functools` | 高阶函数工具 | `lru_cache` 缓存 |
            | `pathlib` | 面向对象路径 | `Path.read_text` |
            | `json` | 文本序列化 | `json.loads` |
            | `datetime` 与 `zoneinfo` | 时间与时区 | `ZoneInfo` 命名时区 |
            | `re` | 正则 | `re.compile` |
            | `statistics` | 统计量 | `mean` 与 `median` |
            | `subprocess` | 调外部进程 | `run(check=True)` |
            | `tempfile` 与 `shutil` | 临时目录与文件操作 | `TemporaryDirectory` |
            | `argparse` | 命令行参数解析 | `add_argument(type=Path)` |
            
            ## 依赖管理与选型原则
            
            依赖写进 `pyproject.toml` 的 `[project]` 段，由 uv 或 pip 解析安装（见第 2 章）。纪律只有一条：标准库优先，第三方库要用得值。
            
            ```toml
            [project]
            name = "mybot"
            version = "0.3.1"
            requires-python = ">=3.12"
            dependencies = ["httpx>=0.27", "pydantic>=2.7"]
            ```
            
            选标准库：功能够用、零依赖是硬要求、不想为几行逻辑添维护负担。
            
            选第三方库：标准库明确不覆盖（`numpy` 的数组运算、`httpx` 的高阶 HTTP 特性）、或生态兼容重要（`pytest` 之于 `unittest`）。看维护频率与依赖树大小，而不是 star 数。
            
            ::: note 一个模块只能有一个名字
            同一文件既能 `import mybot.mod` 又能作为 `__main__` 运行，内存里就会出现两份模块对象，模块级全局状态（缓存、注册表、单例）互不相通。统一用 `python -m` 可避开绝大多数这类问题。
            :::
            
            ## 小结
            
            - `import` 先查 `sys.modules`，未命中才定位、登记、执行顶层代码、绑定名字；同一模块只执行一次。
            - 直接运行的文件 `__name__` 是 `"__main__"`，用守卫把脚本行为与导入行为分开，顶层不做 I/O。
            - 模块在执行完前就登记进 `sys.modules`，这是循环导入半成品的来源；优先重构依赖层次。
            - 普通包有 `__init__.py`，命名空间包没有；相对导入只在包内可用，用 `python -m` 运行包内模块。
            - `__all__` 声明公开 API；生产代码尽量显式导入，少用 `import *`。
            - 标准库按「数据加工 / I/O / 外部世界」记高频模块，完整 API 按需查文档。
            - 依赖写进 `pyproject.toml` 并锁定；标准库能解决就不要引入依赖。
            
            ## 本关速查
            - import 做了什么
            - 包的形态与导入规则
            - 导入的四个常见坑
            - 标准库速查
            
            > 本关改编自《Python 学习手册》第 07 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            import sys
            from pathlib import Path
            
            Path("mymod.py").write_text("VALUE = 42\n", encoding="utf-8")
            print("before:", "mymod" in sys.modules)
            import mymod
            
            print("after:", "mymod" in sys.modules)
            print(mymod.__name__, mymod.VALUE)
            import mymod as again
            print(again is mymod)
            """,
            DemoExpected: """
            before: False
            after: True
            mymod 42
            True
            """,
            DemoSource: "override:path-free",
            Diagram: null,
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/modules.html", "Python 教程：模块", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/library/collections.html", "Python：collections", "事实核对"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 8,
            Key: "python/08-iterators",
            Title: "可迭代对象、迭代器与生成器",
            Summary: "迭代协议、生成器函数与表达式、惰性求值与内存、yield from 与协程雏形，以及什么时候该用生成器替代列表。",
            BodyMd: """
            > 导读：迭代协议、生成器函数与表达式、惰性求值与内存、yield from 与协程雏形，以及什么时候该用生成器替代列表。
            
            ![客栈小剧场 · 可迭代对象、迭代器与生成器](course/python/08-iterators.png)
            
            ![概念图解](course/diagrams/py-iterator.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            `for x in data` 这行代码每天写几十遍，但很少人问：`data` 到底是「一堆数据」还是「一个按需产出的机器」？这两者混用时会出现 bug——同一个生成器传给两个函数，第二个函数拿到的是空结果，而且不报错。区别在协议：**可迭代对象**（iterable）承诺「能造出迭代器」，**迭代器**（iterator）是「一次性的、带游标的取数器」。生成器只是实现迭代器协议最省事的一种写法。
            
            ## 两个协议，两类对象
            
            `__iter__` 返回一个迭代器；`__next__` 返回下一个元素，取完时抛 `StopIteration`。迭代器本身也必须实现 `__iter__` 且返回 `self`，这样「迭代器也是可迭代对象」，`for` 才能统一处理。
            
            | 对象 | `__iter__` | `__next__` | 可重复遍历 |
            | --- | --- | --- | --- |
            | 可迭代对象：`list`、`dict` | 有，返回新迭代器 | 没有 | 可以 |
            | 迭代器：生成器、`iter(list)`、`zip` | 有，返回 `self` | 有 | 不可以 |
            | 生成器函数：含 `yield` 的 `def` | 调用后得到迭代器 | 不适用 | 每次新建 |
            | 生成器表达式：`(x * 2 for x in xs)` | 本身就是迭代器 | 不适用 | 不可以 |
            
            ```python
            xs = [1, 2, 3]
            it = iter(xs)
            
            print(hasattr(xs, "__next__"), hasattr(it, "__next__"))
            print(iter(it) is it, type(it).__name__)
            print(next(it), next(it), next(it))
            print(list(it))
            ```
            
            坑在这里：列表是**容器**，`for` 每次调用 `__iter__` 新建游标，所以能反复遍历；迭代器自己就是游标，遍历完再 `list(it)` 得到 `[]`。参数标注成「可迭代对象」却传入迭代器，第二次消费就什么都拿不到。
            
            ## for 循环的展开
            
            `for` 只是语法糖。展开后是显式的 `iter()` 加循环加异常捕获：
            
            ```python
            def show(items):
                it = iter(items)
                while True:
                    try:
                        item = next(it)
                    except StopIteration:
                        break
                    print(item)
            
            show([10, 20])
            show(x * x for x in range(3))
            ```
            
            这也解释了「循环里改列表会跳元素」：游标与长度错位了。要改就遍历副本 `for x in list(xs):`；`next(it, default)` 则省掉 `StopIteration`。
            
            ## 生成器函数
            
            函数体里出现 `yield`，调用它时函数体不执行，而是返回一个生成器对象。每次 `next()` 恢复执行到下一个 `yield` 并暂停，**全部局部变量都被保留**。
            
            ```python
            def countdown(n: int):
                print("start")
                while n > 0:
                    yield n
                    n -= 1
                print("done")
            
            g = countdown(3)
            print(type(g).__name__)
            print(next(g), *g)
            ```
            
            输出里 `start` 出现在第一次 `next` 时才打印，之后是 `3 2 1 done`——`done` 是在取到最后一个值之后的再一次 `next` 里执行的，触发 `StopIteration`。
            
            ### `send` / `throw` / `close`
            
            生成器是暂停在执行中间的函数，所以可以双向通信。`send(v)` 把 `v` 作为当前 `yield` 表达式的值，并把生成器推进到下一个 `yield`：
            
            ```python
            def accumulator():
                total = 0
                while True:
                    item = yield total
                    if item is None:
                        break
                    total += item
            
            acc = accumulator()
            print(next(acc), acc.send(5), acc.send(7))
            acc.close()
            print("closed")
            ```
            
            - `send(v)`：把值送回 `yield` 处，首次须先 `next()` 启动。
            - `throw(exc)`：在暂停点抛出异常，不捕获则向上传播并结束生成器。
            - `close()`：注入 `GeneratorExit` 释放资源；若内部捕获后继续 `yield`，抛 `RuntimeError`。
            
            ### `yield from` 委托
            
            `yield from sub` 把控制权转交给子迭代器：子迭代器产出的值原样转发，其 `return` 值成为 `yield from` 表达式的值，`send`/`throw`/`close` 也一并转发。它让「分层的生成器」像函数调用一样自然：
            
            ```python
            def inner(prefix: str):
                for i in range(2):
                    yield f"{prefix}{i}"
                return "inner done"
            
            def outer():
                result = yield from inner("x")
                yield result
                yield from range(2)
            
            print(list(outer()))
            ```
            
            ## 生成器表达式与惰性求值
            
            方括号是列表推导，圆括号是生成器表达式。前者立刻算完并占用内存，后者只产出一个迭代器，内存恒定：
            
            ```python
            import sys
            
            expr = (x * x for x in range(1_000_000))
            lst = [x * x for x in range(1_000_000)]
            print(sys.getsizeof(expr), sys.getsizeof(lst))
            print(sum(expr), sum(x * x for x in range(1000)))
            ```
            
            传进 `sum`、`any`、`max` 这类聚合函数时直接写生成器表达式，不要先建列表。惰性的好处是省内存、能处理无限或超大序列、能提前短路；代价是「算到哪才知道错」、只能遍历一次、调试时看不到中间状态。
            
            ::: tip 只有终端消费时才用生成器
            如果下游需要 `len()`、索引、多次遍历或排序，生成器反而添乱——要么先 `list()` 物化，要么干脆用推导式。选择标准是「消费一次还是消费多次」。
            :::
            
            ## 三种典型用途
            
            **逐行处理大文件。** 文件对象本身就是迭代器，按行惰性读取，内存占用与文件大小无关：
            
            ```python
            from collections.abc import Iterable, Iterator
            from pathlib import Path
            
            def non_blank(lines: Iterable[str]) -> Iterator[str]:
                for line in lines:
                    if line.strip():
                        yield line.strip()
            
            path = Path("access.log")
            path.write_text("a 1\n\nb 2\n", encoding="utf-8")
            with path.open(encoding="utf-8") as fh:
                print(list(non_blank(fh)))
            ```
            
            **管道式处理。** 每个阶段都是生成器，数据像流过管道一样一枚一枚流转，阶段之间不缓冲整个集合：
            
            ```python
            from pathlib import Path
            
            def read(path: Path):
                with path.open(encoding="utf-8") as fh:
                    yield from fh
            
            def parse(lines):
                for line in lines:
                    name, _, score = line.partition(",")
                    yield name.strip(), int(score)
            
            def top(pairs, n: int):
                best = sorted(pairs, key=lambda p: -p[1])[:n]
                yield from best
            
            path = Path("scores.csv")
            path.write_text("ann, 91\nbob, 66\ncid, 77\n", encoding="utf-8")
            print(list(top(parse(read(path)), 2)))
            ```
            
            注意 `top` 里的 `sorted` 已经物化了一次——需要全局排序时惰性也就到头了。真正的惰性体现在 `read` 与 `parse` 逐行流动、从不整体驻留。
            
            **无限序列。** `itertools.count` 是无限迭代器，配合 `islice`、`takewhile` 取到够为止：
            
            ```python
            import itertools
            
            squares = (i * i for i in itertools.count(1))
            print(list(itertools.islice(squares, 5)))
            print(list(itertools.takewhile(lambda x: x < 20, squares)))
            # 上面一步就耗尽了：第二次得到空列表
            ```
            
            `while True: yield ...` 让「无限」可以安全表达，何时停止由调用方决定。
            
            ## 自定义迭代类与生成器类
            
            内置生成器无法直接保存业务状态或复用接口时，就手写类。最省事的写法是在 `__iter__` 里 `yield`，这样类是可迭代对象，每次遍历都得到新生成器：
            
            ```python
            class CountUp:
                def __init__(self, stop: int) -> None:
                    self.stop = stop
            
                def __iter__(self):
                    yield from range(self.stop)
            
            c = CountUp(4)
            print(list(c), list(c))
            ```
            
            要实现真正的迭代器（一次性），就同时写 `__next__` 并让 `__iter__` 返回 `self`：
            
            ```python
            class LineIter:
                def __init__(self, text: str) -> None:
                    self._lines = iter(text.splitlines())
            
                def __iter__(self):
                    return self
            
                def __next__(self) -> str:
                    return next(self._lines).upper()
            
            it = LineIter("ab\ncd")
            print(next(it), next(it), list(it))
            ```
            
            ::: warn 迭代器类的状态坑
            手动写的迭代器把游标挂在实例上，复用同一个实例第二次遍历会得到空结果。除非确实需要「一次性句柄」，否则优先 `__iter__` 里写生成器。
            :::
            
            ## 协程雏形
            
            生成器的暂停与恢复，正是协程（coroutine）的基础。Python 3.4 的 `@asyncio.coroutine` 配合 `yield from`，就是一个能「挂起等待」的生成器；3.5 之后换成 `async def` + `await`，语义更明确，事件循环仍然驱动协程的挂起与恢复。
            
            ```python
            def co_routine():
                received = []
                while True:
                    got = yield list(received)
                    received.append(got)
            
            c = co_routine()
            next(c)
            print(c.send("a"), c.send("b"))
            ```
            
            这个模式——「调用方 send 数据、生成器处理并 yield 结果」——就是「生成器即协程」的最初形态。`await` 之于 `async def`，就像 `yield` 之于生成器：向调度器交出控制权。真正的并发模型、`TaskGroup` 与超时，见第 11 章。
            
            ## 生成器的常见坑
            
            **只能遍历一次。** 最高频的 bug：函数返回生成器，调用方先 `sum()` 再 `list()`，第二次得到空。要么函数返回列表，要么文档写明「一次性迭代器」，调用方自己物化。
            
            **生成器与 `return`。** `return value` 表示结束，值挂在 `StopIteration.value` 上；普通 `for` 看不到，`yield from` 能接住。
            
            ```python
            def guarded():
                yield 1
                return "finished"
            
            g = guarded()
            print(next(g))
            try:
                next(g)
            except StopIteration as exc:
                print("value:", exc.value)
            ```
            
            **副作用时机。** 生成器体只在 `next()` 时执行，日志与计数器按消费节奏触发；另外耗尽后再 `next` 永远抛 `StopIteration`，`send` 未启动时抛 `TypeError`。
            
            ::: note 生成器与垃圾回收
            一个被放弃的生成器对象在回收时会被 `close()`，在暂停点注入 `GeneratorExit`。所以 `with` 写在生成器里，资源会在停止消费时释放——但释放时机取决于引用计数与 GC，不能依赖「立刻」。
            :::
            
            ## 小结
            
            - 可迭代对象有 `__iter__`、能反复遍历；迭代器多一个 `__next__`、一次即尽，`iter(it) is it` 可判别。
            - `for` 等价于 `iter()` 加循环 `next()` 再加捕获 `StopIteration`，遍历中改容器要遍历副本。
            - 生成器函数调用时只造对象不执行，`next` 恢复运行到下一个 `yield`，局部状态全程保留。
            - `send`/`throw`/`close` 提供双向通信，`yield from` 转发产出、返回值与控制信号。
            - 生成器表达式惰性求值、内存恒定，适合单次消费；把它当管道中间层，数据就能一枚一枚流过。
            - 典型场景：逐行读大文件、管道式处理、无限序列；多次遍历或排序则先物化。
            - 手写迭代器类要把游标挂在实例上，除非确需一次性句柄，优先写生成器。
            - 最大的坑是「只能遍历一次」，其次是副作用时机与 `StopIteration.value` 的取值。
            - 暂停与恢复就是协程雏形，`async`/`await` 把它正式化为第 11 章的事件循环模型。
            
            ## 本关速查
            - 两个协议，两类对象
            - for 循环的展开
            - 生成器函数
            - 生成器表达式与惰性求值
            
            > 本关改编自《Python 学习手册》第 08 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            xs = [1, 2, 3]
            it = iter(xs)
            
            print(hasattr(xs, "__next__"), hasattr(it, "__next__"))
            print(iter(it) is it, type(it).__name__)
            print(next(it), next(it), next(it))
            print(list(it))
            """,
            DemoExpected: """
            False True
            True list_iterator
            1 2 3
            []
            """,
            DemoSource: "auto:block1",
            Diagram: "py-iterator",
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/reference/datamodel.html#iterators", "Python 数据模型：迭代器", "事实核对"),
                new("https://docs.python.org/zh-cn/3/reference/expressions.html#yieldexpr", "Python：yield 表达式", "讲法参考"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 9,
            Key: "python/09-exceptions-context",
            Title: "异常与上下文管理器",
            Summary: "异常层次与传播、自定义异常、try/except/else/finally、异常链（raise from）、with 与 contextlib 的写法。",
            BodyMd: "> 导读：异常层次与传播、自定义异常、try/except/else/finally、异常链（raise from）、with 与 contextlib 的写法。\n\n![客栈小剧场 · 异常与上下文管理器](course/python/09-exceptions-context.png)\n\n::: note 本关怎么学\n先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。\n:::\n\n一段读 JSON 的代码报了 `KeyError`，另一段读网络请求的代码报了 `TimeoutError`，第三段逻辑判错却没报错。异常的价值不在于「让程序别崩」，而在于把「可预期的失败」与「真正的 bug」区分开，并让资源在失败时也被正确释放。理解层次怎么分、在哪里捕获、怎样保留原始原因、`with` 怎样保证收尾，调试时就不必靠猜。\n\n## 异常层次\n\n异常是对象，有继承树。捕获时按 MRO 匹配，先匹配到谁就由谁处理。简化后的主干：\n\n```text\nBaseException\n├── SystemExit            # sys.exit() 抛出，不是错误\n├── KeyboardInterrupt     # Ctrl+C\n├── GeneratorExit         # 生成器被 close()\n└── Exception             # 业务异常的共同根\n    ├── StopIteration\n    ├── ArithmeticError\n    │   └── ZeroDivisionError\n    ├── LookupError\n    │   ├── IndexError\n    │   └── KeyError\n    ├── OSError\n    │   ├── FileNotFoundError\n    │   ├── PermissionError\n    │   └── TimeoutError\n    ├── ValueError\n    ├── TypeError\n    ├── RuntimeError\n    ├── AttributeError\n    └── ImportError\n        └── ModuleNotFoundError\n```\n\n`BaseException` 直下的三个成员用于「进程层面的退出信号」，它们不是程序逻辑错误。捕获 `BaseException` 会把 `KeyboardInterrupt` 一起吞掉，让 Ctrl+C 失效；正确的捕获粒度是 `Exception`，必要时再单独处理 `SystemExit`。\n\n| 异常类型 | 典型来源 | 处理建议 |\n| --- | --- | --- |\n| `ValueError` | 值不合法，结构对 | 校验输入或转成业务异常 |\n| `TypeError` | 类型或参数用法错 | 通常是 bug，不要静默捕获 |\n| `KeyError` 与 `IndexError` | 查不存在的数据 | 用 `get`、`in` 或显式分支 |\n| `OSError` 家族 | 文件、网络、权限 | 按子类分别处理 |\n| `AttributeError` | 属性或方法不存在 | 检查拼写与协议 |\n\n## try 的四个分支\n\n`else` 只在 `try` 块**没有抛异常**时执行；`finally` 无论如何都执行。把「可能失败的语句」放进 `try`，把「依赖成功结果的后续逻辑」放进 `else`，可以避免误捕：\n\n```python\ndef parse_score(raw: str) -> int:\n    try:\n        score = int(raw)\n    except (TypeError, ValueError) as exc:\n        print(\"bad input:\", exc)\n        return 0\n    else:\n        return score * 2\n\nfor item in [\"7\", \"x\", None]:\n    print(parse_score(item))\n```\n\n坑在这里：`return score * 2` 若也放进 `try`，一次整数转换之外的错误会被当成输入问题，诊断信息全丢。\n\n### 多个 except 与 `as`\n\n多个 `except` 从上到下匹配，**第一个匹配的生效**，所以子类要写在父类前面。多个类型用元组合并，`as e` 把异常对象绑定到局部名：\n\n```python\ndef load(value: object) -> str:\n    try:\n        return value.encode(\"utf-8\").decode(\"ascii\")\n    except (AttributeError, UnicodeError) as e:\n        return f\"failed: {e}\"\n```\n\n`e` 有一个反直觉的细节：`except` 块结束时，Python 会 `del e`。这是为了打破「异常对象 → traceback → 栈帧 → 局部变量 → 异常对象」的循环引用，避免内存泄漏。所以块外再引用 `e` 会 `NameError`，需要保留就先赋给另一个变量。\n\n::: warn 不要裸写 except\n`except:` 等价于捕获 `BaseException`，连 `KeyboardInterrupt` 与 `SystemExit` 都不放过。至少写 `except Exception`，并且尽量收窄到具体类型；捕获后必须记录或重抛，不要 `pass` 到底。\n:::\n\n## 异常链\n\n当你在一个异常处理器里抛出另一个异常，Python 会保留两者关系：新异常是 `__context__`，提示「在处理这个异常时又出了错」。显式 `raise ... from exc` 则设置 `__cause__`，表示「我是由它引起的」，traceback 显示为「The above exception was the direct cause」。\n\n```python\nclass ConfigError(Exception):\n    pass\n\n\ndef read_port(raw: str) -> int:\n    try:\n        return int(raw)\n    except ValueError as exc:\n        raise ConfigError(f\"端口必须是整数: {raw!r}\") from exc\n\n\ntry:\n    read_port(\"80a\")\nexcept ConfigError as err:\n    print(type(err.__cause__).__name__, err.__context__ is err.__cause__)\n```\n\n`raise X from None` 会压掉上下文，用于「底层细节对调用方无意义」时清理 traceback。在 `except` 块里写裸 `raise` 表示原样重抛，保留原 traceback，是「记录日志后再向上抛」的标准写法。注意 `raise` 只能出现在 `except`、`else` 或 `finally` 块里，否则会抛 `RuntimeError`。\n\n```python\nimport logging\n\n\ndef risky(n: int) -> int:\n    return 10 // n\n\ntry:\n    risky(0)\nexcept ZeroDivisionError:\n    logging.exception(\"compute failed\")\n    raise\n```\n\n## 自定义异常\n\n自定义异常要继承 `Exception`，命名以 `Error` 结尾，并携带足以定位问题的上下文。库的异常组织成包的公开 API，让调用方能精确捕获：\n\n```python\nclass AppError(Exception):\n    \"\"\"项目所有业务异常的基类。\"\"\"\n\n\nclass ValidationError(AppError):\n    def __init__(self, field: str, reason: str) -> None:\n        super().__init__(f\"{field}: {reason}\")\n        self.field = field\n        self.reason = reason\n\nclass NotFoundError(AppError):\n    def __init__(self, resource: str, key: object) -> None:\n        super().__init__(f\"{resource} 不存在: {key!r}\")\n        self.resource = resource\n        self.key = key\n```\n\n在包顶层 `__init__.py` 里 import 这些异常并写进 `__all__`，调用方就能 `from mypkg import NotFoundError`，而不必知道它们定义在哪个子模块。不要从 `BaseException` 继承，也不要让异常层次深过三层——捕获逻辑会变得难以推理。\n\n## 什么时候不该用异常\n\n异常不必避免，也不能当 `goto` 用。每次抛出与捕获都有开销——构造 traceback 比普通返回贵一个数量级，但 `try` 不抛异常时几乎免费；真正的问题是把正常分支写成异常，控制流难以阅读。\n\nEAFP（Easier to Ask for Forgiveness than Permission，\"先做，出错了再处理\"）与 LBYL（Look Before You Leap，\"先检查，再做\"）的取舍：有竞态或检查代价高时用 EAFP，比如文件存在性检查——检查完到打开之间文件可能被删；检查本身廉价且失败代价高时用 LBYL，比如参数校验。\n\n| 场景 | 推荐 | 理由 |\n| --- | --- | --- |\n| 字典取可能缺的键 | `d.get(k, default)` | 不抛异常，语义清楚 |\n| 循环中的元素级失败 | `try` 包在循环体内 | 单个失败不影响整体 |\n| 批量操作 | `try` 包在循环外 | 一次失败就整体回滚 |\n| 文件存在后再打开 | 直接 `open` 并捕获 `OSError` | 避开检查与使用间的竞态 |\n| 高频路径上的可预期分支 | `if` 判断 | 异常开销与可读性都不划算 |\n\n::: tip 异常的边界放在哪里\n函数内部用返回值或 `Optional` 表达「可能没有」；跨模块、跨层的失败用异常。在架构边界（HTTP handler、命令行入口、任务队列消费者）统一捕获，转换成用户可见的错误与日志，内部不重复捕获。\n:::\n\n## with 与上下文管理器\n\n上下文管理器（context manager）用 `__enter__`/`__exit__` 把「获取资源—使用—释放」三段固定下来，保证释放代码在异常路径上也会执行：\n\n```python\nimport time\n\n\nclass Timer:\n    def __init__(self, label: str) -> None:\n        self.label = label\n\n    def __enter__(self):\n        self._t0 = time.perf_counter()\n        return self\n\n    def __exit__(self, exc_type, exc, tb) -> bool:\n        cost = time.perf_counter() - self._t0\n        print(f\"{self.label}: {cost:.4f}s\")\n        return False\n\nwith Timer(\"loop\"):\n    sum(range(100_000))\n```\n\n`__exit__` 返回 `True` 表示「异常已处理，吞掉」，返回 `False`（或 `None`）则继续向上抛。绝大多数情况应返回 `False`；吞异常是极少数需要显式设计的行为。\n\n嵌套 `with` 按**由内向外**退出，像洋葱一样。资源数量在运行时才确定，或者退出顺序有依赖，用 `ExitStack`：\n\n```python\nfrom contextlib import ExitStack\n\nwith ExitStack() as stack:\n    a = stack.enter_context(open(\"a.txt\", \"w\", encoding=\"utf-8\"))\n    b = stack.enter_context(open(\"b.txt\", \"w\", encoding=\"utf-8\"))\n    stack.callback(print, \"cleanup\")\n    a.write(\"1\")\n    b.write(\"2\")\nprint(\"both closed\")\n```\n\n### `contextlib` 的几个常用工具\n\n用 `@contextmanager` 装饰一个生成器，`yield` 之前是 `__enter__`、之后是 `__exit__`。如果 `yield` 处抛了异常，异常会在生成器内被抛出，可用 `try/finally` 收尾：\n\n```python\nimport logging\nfrom contextlib import contextmanager, suppress\n\n\n@contextmanager\ndef error_scope(label: str):\n    try:\n        yield\n    except Exception as exc:\n        logging.warning(\"%s failed: %s\", label, exc)\n        raise\n    finally:\n        print(f\"[{label}] exit\")\n\nwith error_scope(\"demo\"):\n    print(\"body\")\n\nwith suppress(FileNotFoundError):\n    open(\"missing.txt\", encoding=\"utf-8\")\n```\n\n`suppress` 用于「已知可以忽略的少数异常」，比自己写 `try/except: pass` 更能表达意图；但只应包住**单条**已知会失败的语句。`@contextmanager` 的生成器**只能 yield 一次**，第二次 `next()` 会抛 `RuntimeError`。\n\n::: note `with` 与异常链\n在 `__exit__` 里抛出新异常，会替换正在传播的异常，并记录为它的 `__context__`。收尾代码失败时，日志里会同时看到「body 失败」与「关闭失败」——这通常正是你需要的诊断信息。\n:::\n\n### 异常组与 `except*`\n\nPython 3.11 引入异常组 `ExceptionGroup`，用来把多个并发失败一起抛出（`asyncio.TaskGroup` 就依赖它）。`except*` 按类型挑出匹配的子异常分别处理，不匹配的留在组里继续向上抛：\n\n完整例子：\n\n```python\ndef both() -> None:\n    excs = [ValueError(\"v\"), TypeError(\"t\")]\n    raise ExceptionGroup(\"批量失败\", excs)\n\ntry:\n    both()\nexcept* ValueError as group:\n    print(\"value:\", len(group.exceptions))\nexcept* TypeError:\n    print(\"type handled\")\n```\n\n普通 `except` 无法拆开异常组，所以并发任务的多重失败要用 `except*` 处理。\n\n### 断言不是校验\n\n`assert` 是给「不可能发生」的内部不变量用的调试工具：在 `python -O` 下整条语句会被移除。用它做输入校验，等于换一个优化开关程序就失去保护：\n\n```python\nclass InsufficientFunds(Exception):\n    def __init__(self, balance: int, amount: int) -> None:\n        super().__init__(f\"余额 {balance} 不足以取出 {amount}\")\n        self.balance = balance\n        self.amount = amount\n\n\ndef withdraw(balance: int, amount: int) -> int:\n    if amount <= 0:\n        raise ValueError(\"金额必须为正\")\n    if amount > balance:\n        raise InsufficientFunds(balance, amount)\n    return balance - amount\n```\n\n对外部来源的数据（请求参数、配置文件、命令行）用显式校验并抛 `ValueError`；`assert` 只留给内部不变量。\n\n## 小结\n\n- `Exception` 是业务异常的根，`SystemExit`、`KeyboardInterrupt`、`GeneratorExit` 不该被业务代码捕获。\n- `else` 放依赖成功的后续逻辑，`finally` 保证释放，`except` 从上到下第一个匹配，子类写在前面。\n- `except ... as e` 结束后 `e` 会被删除，要保留就另存变量；捕获后要么处理，要么记录并 `raise`。\n- `raise ... from exc` 建立 `__cause__`，隐式链记录在 `__context__`，`from None` 剪掉嵌套。\n- 自定义异常继承 `Exception`、携带上下文、作为包的公开 API，层次不超过三层。\n- EAFP 与 LBYL 按检查代价与竞态风险取舍；异常用于失败，不用于高频的正常分支。\n- `with` 保证异常路径上的释放；`suppress` 表达已知可忽略，`ExitStack` 处理运行时才知道的资源。\n- `except*` 处理异常组；`assert` 只留给内部不变量，输入校验用显式异常。\n\n## 本关速查\n- 异常层次\n- try 的四个分支\n- 异常链\n- 自定义异常\n\n> 本关改编自《Python 学习手册》第 09 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。",
            DemoCode: """
            def parse_score(raw: str) -> int:
                try:
                    score = int(raw)
                except (TypeError, ValueError) as exc:
                    print("bad input:", exc)
                    return 0
                else:
                    return score * 2
            
            for item in ["7", "x", None]:
                print(parse_score(item))
            """,
            DemoExpected: """
            14
            bad input: invalid literal for int() with base 10: 'x'
            0
            bad input: int() argument must be a string, a bytes-like object or a real number, not 'NoneType'
            0
            """,
            DemoSource: "auto:block2",
            Diagram: null,
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/tutorial/errors.html", "Python 教程：错误与异常", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/library/contextlib.html", "Python：contextlib", "事实核对"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 10,
            Key: "python/10-memory",
            Title: "对象模型、内存与垃圾回收",
            Summary: "一切皆对象、引用计数与分代 GC、可变与不可变的深意（浅拷贝坑）、__slots__ 省内存、字节码与性能分析工具。",
            BodyMd: """
            > 导读：一切皆对象、引用计数与分代 GC、可变与不可变的深意（浅拷贝坑）、__slots__ 省内存、字节码与性能分析工具。
            
            ![客栈小剧场 · 对象模型、内存与垃圾回收](course/python/10-memory.png)
            
            ![概念图解](course/diagrams/py-refcount.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            `a is b` 对两个 `257` 返回 `False`，同一个函数用默认参数 `items=[]` 调用两次，第二次拿到的是第一次留下的元素。这些「玄学」都来自同一套机制：一切值都是对象，变量只是名字，而名字与对象的绑定决定了它活多久。
            
            ## 一切皆对象
            
            `id()` 给出对象在本次运行中的唯一标识（CPython 里就是内存地址），`type()` 给出类型，两者在对象生命周期内不变。变量只是名字，赋值是把名字绑定到对象上，不复制对象。
            
            ```python
            a = [1, 2, 3]
            b = a
            print(a is b, id(a) == id(b))
            
            a.append(4)
            print(b)
            
            x = 10
            y = x
            print(id(x) == id(y))
            y = y + 1
            print(id(y) != id(x), x, y)
            ```
            
            `y = y + 1` 不是修改整数，而是算出新整数 `11` 并让 `y` 指向它，`x` 仍指向 `10`。**可变对象原地改，不可变对象只能重新绑定**，这是后面所有坑的源头。
            
            | 容器或类型 | 可变性 | 原地修改 | 哈希可用 | 作为字典键 |
            | --- | --- | --- | --- | --- |
            | `int`、`float`、`str`、`bytes` | 不可变 | 否 | 是 | 可以 |
            | `tuple` | 不可变 | 否 | 元素可哈希才可用 | 可以 |
            | `frozenset` | 不可变 | 否 | 是 | 可以 |
            | `list`、`dict`、`set` | 可变 | 是 | 否 | 不可以 |
            | `bytearray` | 可变 | 是 | 否 | 不可以 |
            
            `isinstance(obj, cls)` 沿继承链判断，`type(obj) is cls` 要求精确匹配。判断「是不是某类东西」用前者，只有确实需要排除子类时才用后者。
            
            ## 引用计数：为什么「立即回收」
            
            CPython 用混合策略：**引用计数（reference counting）** 为主，辅以**分代 GC** 收拾循环引用。名字、容器元素、属性或参数指向对象时计数加一，解除则减一，降到 `0` 立刻释放。这就是「局部变量离开作用域，文件对象马上关闭」的原因：不是 GC 定时运行，而是计数在那一刻归零。
            
            ```python
            import sys
            obj = object()
            print(sys.getrefcount(obj))
            aliases = [obj, obj]
            print(sys.getrefcount(obj))
            del aliases
            print(sys.getrefcount(obj))
            ```
            
            `sys.getrefcount` 的参数本身也是临时引用，所以结果永远比你以为的多 1。这是一个诊断工具，不是可以依赖的常量。
            
            ::: warn 引用计数的代价
            引用计数让内存回收变成「随时可能发生的写操作」，在多线程里需要原子操作，在循环引用上失效。真正只靠引用计数的实现会泄漏环，所以 CPython 才需要额外的分代 GC。自由线程构建（3.13+ 的实验性 no-GIL 解释器）为此改用了偏向式引用计数，细节见第 11 章。
            :::
            
            ## 循环引用与分代 GC
            
            两个对象互相持有，计数永远到不了 0，这就是循环引用，分代 GC 专门扫这种不可达的环：
            
            ```python
            import gc
            
            
            class Node:
                def __init__(self, name: str) -> None:
                    self.name = name
                    self.peer = None
            
            a, b = Node("a"), Node("b")
            a.peer, b.peer = b, a
            print(gc.is_tracked(a), gc.get_threshold())
            del a, b
            print("collected:", gc.collect())
            ```
            
            **分代**的意思是：新对象在第 0 代，熬过一次回收就晋升到第 1 代，再到第 2 代。GC 只频繁扫年轻代，因为活得越久的对象越大概率继续活。默认阈值 `(700, 10, 10)` 表示第 0 代分配增长 700 次触发一次第 0 代回收，第 0 代回收 10 次触发一次第 1 代，依此类推。
            
            - `gc.collect()`：立即全量回收，压测前清场、内存测试取基线时用。
            - `gc.disable()`：关掉自动分代回收，适合「启动时建好大量长期对象、之后不再产生环」的服务，避免随机暂停；但必须确认没有泄漏。
            - `gc.freeze()`：把现有对象移入永久代不再扫描，常用于预分叉服务器在 fork 前调用。
            - `gc.set_debug(gc.DEBUG_SAVEALL)`：把垃圾留在 `gc.garbage`，排查「这个环为什么没被收」。
            - `gc.get_referrers(obj)`：列出谁在引用这个对象，找「谁把它留住了」时最直接。
            
            ## 小整数缓存与字符串驻留
            
            CPython 预建了 `-5` 到 `256` 的整数对象，并合并编译期能确定的相同字符串常量（驻留，interning）。所以有些 `is` 成立，有些失败：
            
            ```python
            import sys
            
            # 同一段源码里的字面量会共享缓存对象
            print(256 is 256)
            print(int("257") is 257)
            print(sys.intern("hello") is "hel" + "lo")
            print("hello" is "hel" + "lo")
            print(int("257") == 257)
            ```
            
            **不要依赖这个行为。** `is` 比较的是同一个对象，缓存与驻留是实现细节，跨版本、跨构建（如自由线程构建）、跨表达式都可能变化。判断值相等永远用 `==`；`is` 只用于 `None`、`True`、`False`、`Ellipsis`、`NotImplemented` 以及与哨兵对象比较。`sys.intern` 在解析大量重复字符串时能省内存、加速查找，因为等值字符串哈希后可直接按指针比较。
            
            `sys.intern` 把大量重复字符串（如日志字段名）映射到同一对象，能省内存、加速查找。
            
            ::: tip 为什么要缓存小整数
            计数、索引、枚举值这类小整数出现频率极高，缓存免去反复分配与回收。代价是永不释放，但对小整数来说那正是它该有的行为。
            :::
            
            ## 可变与不可变的深意
            
            ### 函数默认参数
            
            默认值在**函数定义时**求值一次，并挂在函数对象的 `__defaults__` 上，每次调用共享同一个对象。可变默认参数就是经典事故：
            
            ```python
            def good(item: str, bucket: list[str] | None = None) -> list[str]:
                if bucket is None:
                    bucket = []
                bucket.append(item)
                return bucket
            
            def bad(item: str, bucket: list[str] = []) -> list[str]:
                bucket.append(item)
                return bucket
            
            print(good("a"), good("b"))
            print(bad("a"), bad("b"))
            ```
            
            规范写法是默认 `None`，在函数体内新建。哨兵值优于 `None` 的场景（`None` 是合法输入）就用一个模块级单例：`_MISSING = object()`。
            
            ### 浅拷贝与深拷贝
            
            `copy.copy` 复制容器本身，**元素仍是原来的引用**；`copy.deepcopy` 递归复制所有层级。嵌套结构上的差异是无数 bug 的来源：
            
            ```python
            import copy
            
            row = [[0, 0], [1, 1]]
            shallow = copy.copy(row)
            deep = copy.deepcopy(row)
            shallow[0][0] = 99
            deep[0][1] = 77
            print(row, shallow, deep)
            ```
            
            `row` 被 `shallow` 的改动波及了，因为 `shallow[0]` 与 `row[0]` 是同一个列表，`deep` 则完全独立。**切片与 `list()` 也都是浅拷贝**：`[r[:] for r in matrix]` 只复制第一层，`[[""] * 3] * 4` 的四行其实是同一条列表。
            
            `deepcopy` 处理不可拷贝对象（文件、锁、连接）时，可在类上定义 `__deepcopy__(self, memo)`；它也慢，对大数据结构要谨慎，优先考虑不改原对象的不可变数据结构。
            
            ::: danger 默认参数的「可变」不只是 list
            `def f(x, seen={})`、`def f(cb, cache={})`、`def f(t=datetime.now())` 都属于同一类错误：默认值在定义时求值一次。后者更隐蔽，时间戳永远停在模块导入那一刻。
            :::
            
            ## `__slots__` 与内存测量
            
            普通实例用 `__dict__` 存属性，字典本身的固定开销不小。`__slots__` 声明允许的属性名后，解释器改用固定槽位存储，省下整个字典，也禁止动态添加属性。
            
            ```python
            import sys
            
            
            class PointPlain:
                def __init__(self, x: float, y: float) -> None:
                    self.x, self.y = x, y
            
            
            class PointSlots:
                __slots__ = ("x", "y")
            
                def __init__(self, x: float, y: float) -> None:
                    self.x, self.y = x, y
            
            print(sys.getsizeof(PointPlain(1, 2)))
            print(sys.getsizeof(PointSlots(1, 2)))
            print(hasattr(PointPlain(1, 2), "__dict__"))
            print(hasattr(PointSlots(1, 2), "__dict__"))
            ```
            
            `sys.getsizeof` 只统计对象自身，**不含**它引用的对象，比较容器大小时帮助有限。要看「实际分配了多少」用 `tracemalloc`：
            
            ```python
            import tracemalloc
            
            tracemalloc.start()
            snap1 = tracemalloc.take_snapshot()
            rows = [{"id": i, "name": f"user-{i}"} for i in range(20_000)]
            snap2 = tracemalloc.take_snapshot()
            for stat in snap2.compare_to(snap1, "lineno")[:3]:
                print(stat)
            
            current, peak = tracemalloc.get_traced_memory()
            print(f"current={current // 1024} KiB peak={peak // 1024} KiB")
            ```
            
            `__slots__` 的限制：不能与实例 `__dict__` 并存（除非显式加 `"__dict__"`），不支持多继承中的布局冲突，且不能让 `dataclass` 的默认值机制完全照旧——`@dataclass(slots=True)` 是推荐的写法。大量小对象（点、事件、树节点）才值得，几十个对象的类不必操心。
            
            `memory_profiler`（`pip install memory-profiler`）用 `@profile` 装饰器逐行报告内存增量，适合定位「哪一行在大对象潮里占了大头」。它靠定期采样进程的 RSS，对被 `gc.freeze()` 或 C 扩展分配的内存同样有效。
            
            ## 弱引用
            
            弱引用（weak reference）不增加引用计数：它指向一个对象，但不阻止对象被回收；对象没了，弱引用自动失效（访问返回 `None` 或抛 `ReferenceError`，取决于用的是 `ref()` 还是 `proxy`）。
            
            典型用途：缓存不阻止回收、观察者列表不造成泄漏、父子节点互相引用但不形成环。
            
            ```python
            import weakref
            
            class Session:
                def __init__(self, sid: str) -> None:
                    self.sid = sid
            
            cache = weakref.WeakValueDictionary()
            cache["abc"] = Session("abc")
            print(cache["abc"].sid)
            print(len(cache))
            del cache["abc"]
            print(len(cache))
            ```
            
            `WeakValueDictionary` 让「只要还有人用就留着，没人用就自动清掉」的缓存成为一行代码；`WeakSet` 可做不阻止回收的登记表。
            
            坑在这里：`int`、`str`、`tuple` 等不可变类型通常不支持弱引用，需要时得套一个包装类。`weakref.ref(obj)` 在对象被回收后返回 `None`，访问弱引用前必须判空。
            
            ## 性能观测
            
            先测量再优化，只在真热点上动手：
            
            - `timeit`：比较同一小段代码的多种写法，自动多次运行取最短/平均。
            - `cProfile`：函数级累计耗时与调用次数，找出「谁吃掉了时间」，用 `pstats` 排序。
            - `line_profiler`：`@profile` 装饰后逐行报告，定位函数内部那一行慢，第三方包，开销较大。
            
            ```python
            import cProfile
            import pstats
            import timeit
            stmt = "'-'.join(str(i) for i in range(50))"
            print(timeit.timeit(stmt, number=2000))
            print(timeit.repeat(stmt, number=2000, repeat=3))
            
            def work() -> int:
                return sum(i * i for i in range(50_000))
            
            cProfile.run("work()", "out.prof")
            pstats.Stats("out.prof").sort_stats("tottime").print_stats(3)
            ```
            
            | 工具 | 回答的问题 | 开销 | 输出 |
            | --- | --- | --- | --- |
            | `timeit` | 哪种写法更快 | 高（需多次重复） | 秒数 |
            | `cProfile` | 哪个函数占大头 | 中 | 函数级调用树 |
            | `line_profiler` | 函数里哪一行慢 | 高 | 逐行耗时 |
            | `tracemalloc` | 内存涨在哪里 | 中 | 分配点统计 |
            
            `tracemalloc` 解决内存问题，`timeit` 与 `cProfile` 解决 CPU 问题（`cProfile` 额外跟踪调用次数与子调用累计时间），`line_profiler` 在处理完 `cProfile` 的结论后再用。
            
            `cProfile` 结果里 `tottime` 是函数自身耗时，`cumtime` 含被调用的子函数，`ncalls` 暴露「同一个函数被调了几万次」。
            
            对 I/O 密集的代码，CPU 分析器只会告诉你「时间都在等待」——那时该看的是并发模型（第 11 章）。所有工具都基于采样或插桩，**被测代码要在真实规模上运行**，几十次迭代的微基准容易得出反直觉的结论。
            
            ::: note 关于 3.14 的解释器变化
            3.14 的注解默认延迟求值（PEP 649），注解在对处访问时才被求值并缓存；自由线程构建与实验性 JIT 仍在演进。这些都不改变本章的语义——对象、引用、回收与拷贝规则由语言参考决定，不随实现优化而变。切换构建后若遇到 `is` 结果差异，正好说明它只是实现细节。
            :::
            
            ## 小结
            
            - 一切皆对象；`id` 标识身份、`type` 标识类型，赋值只绑名字。
            - 可变对象原地改，不可变对象只能重新绑定，这是可变默认参数与浅拷贝问题的源头。
            - CPython 以引用计数立即释放为主，分代 GC（默认阈值 `700/10/10`）收拾环。
            - 小整数缓存与字符串驻留是实现细节，判断相等只用 `==`。
            - 可变默认参数只在定义时求值一次，用 `None` 或哨兵值代替；切片与 `copy.copy` 只是浅拷贝。
            - `__slots__` 省下实例字典、适合海量小对象；弱引用不阻止回收，缓存与观察者首选。
            - 优化前先测量：`timeit` 比写法，`cProfile` 找热点，`line_profiler` 定位行。
            - 解读 `cProfile` 先看 `tottime` 再看 `cumtime`，`ncalls` 异常大常是隐藏的循环开销。
            - 弱引用只解决「不阻止回收」，不能代替显式的资源释放与 `with`。
            
            ## 本关速查
            - 一切皆对象
            - 引用计数：为什么「立即回收」
            - 循环引用与分代 GC
            - 小整数缓存与字符串驻留
            
            > 本关改编自《Python 学习手册》第 10 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            a = [1, 2, 3]
            b = a
            print(a is b, id(a) == id(b))
            
            a.append(4)
            print(b)
            
            x = 10
            y = x
            print(id(x) == id(y))
            y = y + 1
            print(id(y) != id(x), x, y)
            """,
            DemoExpected: """
            True True
            [1, 2, 3, 4]
            True
            True 10 11
            """,
            DemoSource: "auto:block1",
            Diagram: "py-refcount",
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/reference/datamodel.html", "Python 数据模型", "事实核对"),
                new("https://docs.python.org/zh-cn/3/library/gc.html", "Python：gc 垃圾回收", "讲法参考"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 11,
            Key: "python/11-concurrency",
            Title: "并发与并行",
            Summary: "GIL 的真相、线程与锁、多进程、asyncio 事件循环、TaskGroup 与超时，以及 3.14 自由线程构建（no-GIL）的现状与选择。",
            BodyMd: """
            > 导读：GIL 的真相、线程与锁、多进程、asyncio 事件循环、TaskGroup 与超时，以及 3.14 自由线程构建（no-GIL）的现状与选择。
            
            ![客栈小剧场 · 并发与并行](course/python/11-concurrency.png)
            
            ![概念图解](course/diagrams/py-gil.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            「Python 慢」和「Python 只能单核」是流传最广的两句话，它们都与一个东西有关：**GIL**。理解 GIL 才能选对并发模型；了解 3.14 的自由线程构建，才知道这条边界正在怎么移动。
            
            ## GIL 是什么
            
            GIL（Global Interpreter Lock，全局解释器锁）是 CPython 解释器的一把锁：**同一时刻只有一个线程在执行 Python 字节码**。
            
            这带来两个后果：
            
            - CPU 密集的多线程**不会变快**，只会多出切换开销；
            - I/O 密集的多线程**依然有收益**，因为线程在等待 I/O 时会释放 GIL。
            
            ```python
            import threading
            import time
            
            
            def burn(n: int) -> int:
                total = 0
                for i in range(n):
                    total += i * i
                return total
            
            
            def run_serial(n: int, times: int) -> float:
                start = time.perf_counter()
                for _ in range(times):
                    burn(n)
                return time.perf_counter() - start
            
            
            def run_threads(n: int, times: int) -> float:
                start = time.perf_counter()
                threads = [
                    threading.Thread(target=burn, args=(n,))
                    for _ in range(times)
                ]
                for t in threads:
                    t.start()
                for t in threads:
                    t.join()
                return time.perf_counter() - start
            
            
            if __name__ == "__main__":
                n = 5_000_000
                print(f"serial  {run_serial(n, 4):.2f}s")
                print(f"threads {run_threads(n, 4):.2f}s")   # 与 serial 接近
            ```
            
            ## 四种并发方式怎么选
            
            | 场景 | 方式 | 原因 |
            | --- | --- | --- |
            | 等网络、等磁盘（I/O 密集） | `threading` 或 `asyncio` | 等待时释放 GIL |
            | 大量并发连接 | `asyncio` | 单线程事件循环，开销极小 |
            | 纯 CPU 计算 | `multiprocessing` | 每个进程独立解释器与 GIL |
            | 少量前台任务、简单脚本 | 线程池 | 简单，无需改造成异步 |
            | 需要大量进程间通信 | 多进程 + 共享内存或队列 | 进程隔离，通信有成本 |
            
            ::: key 一句话
            **GIL 管的只是「同一进程里同时执行字节码的线程数」。** 用多进程绕开它，用异步 IO 在单线程里并发等待，都是在同一个限制下的正确解法。
            :::
            
            ## 线程与锁
            
            ```python
            import threading
            
            counter = 0
            lock = threading.Lock()
            
            
            def worker(n: int) -> None:
                global counter
                for _ in range(n):
                    with lock:
                        counter += 1
            
            
            if __name__ == "__main__":
                threads = [threading.Thread(target=worker, args=(100_000,))
                           for _ in range(4)]
                for t in threads:
                    t.start()
                for t in threads:
                    t.join()
                print(counter)   # 400000
            ```
            
            不加锁时 `counter += 1` 不是原子的，结果会小于 400000。常见同步原语：
            
            | 原语 | 用途 |
            | --- | --- |
            | `Lock` | 互斥 |
            | `RLock` | 可重入，同线程可重复获取 |
            | `Semaphore` | 限制并发数 |
            | `Event` | 线程间通知 |
            | `Condition` | 条件等待 |
            | `queue.Queue` | 线程安全队列，线程池首选 |
            
            ## 线程池与进程池
            
            ```python
            from concurrent.futures import ProcessPoolExecutor, ThreadPoolExecutor
            
            import requests
            
            
            def fetch(url: str) -> int:
                return len(requests.get(url, timeout=10).content)
            
            
            def cpu_task(n: int) -> int:
                return sum(i * i for i in range(n))
            
            
            if __name__ == "__main__":
                urls = [f"https://httpbin.org/delay/1?i={i}" for i in range(8)]
            
                with ThreadPoolExecutor(max_workers=8) as pool:
                    sizes = list(pool.map(fetch, urls))     # I/O 密集
            
                with ProcessPoolExecutor() as pool:
                    results = list(pool.map(cpu_task, [2_000_000] * 4))  # CPU 密集
            
                print(sizes, results)
            ```
            
            `Executor` 的 `submit` 返回 `Future`，可以用 `as_completed` 按完成顺序处理，或者 `map` 按输入顺序拿结果。
            
            ## asyncio：单线程高并发
            
            ```python
            import asyncio
            
            import httpx
            
            
            async def fetch(client: httpx.AsyncClient, url: str) -> int:
                resp = await client.get(url, timeout=10)
                return len(resp.content)
            
            
            async def main() -> None:
                async with httpx.AsyncClient() as client:
                    urls = [f"https://httpbin.org/delay/1?i={i}" for i in range(20)]
                    async with asyncio.TaskGroup() as tg:
                        tasks = [tg.create_task(fetch(client, u)) for u in urls]
                print([t.result() for t in tasks])
            
            
            if __name__ == "__main__":
                asyncio.run(main())
            ```
            
            `asyncio` 的关键点：
            
            | 概念 | 说明 |
            | --- | --- |
            | `async def` | 定义协程函数，调用它只得到协程对象 |
            | `await` | 挂起当前协程，让事件循环去跑别的任务 |
            | `asyncio.run(main())` | 创建事件循环并运行到结束 |
            | `asyncio.gather` | 并发多个协程，按顺序返回结果 |
            | `asyncio.TaskGroup`（3.11+） | 结构化并发，一个失败会取消其余 |
            | `asyncio.timeout`（3.11+） | 给整组操作设超时 |
            | `asyncio.to_thread` | 把阻塞函数丢到线程池 |
            
            ::: warn 在 async 函数里调用阻塞代码
            `time.sleep()`、`requests.get()`、同步数据库驱动，在 `async def` 里会把整个事件循环卡住。必须换异步库，或者用 `asyncio.to_thread()`。
            :::
            
            ```python
            import asyncio
            
            
            async def limited(tasks: list, limit: int = 10) -> list:
                sem = asyncio.Semaphore(limit)
            
                async def run(coro):
                    async with sem:
                        return await coro
            
                async with asyncio.timeout(30):
                    return await asyncio.gather(*(run(t) for t in tasks))
            ```
            
            ## 多进程与共享数据
            
            ```python
            from multiprocessing import Pool
            
            
            def square(x: int) -> int:
                return x * x
            
            
            if __name__ == "__main__":
                with Pool(processes=4) as p:
                    print(p.map(square, range(10)))
            ```
            
            多进程的代价：**进程间通信要序列化**，共享大对象最好用 `multiprocessing.shared_memory`、`Value`/`Array` 或 `Manager`，或者改用专门的数值库（NumPy 在 C 层并行）。
            
            ## 3.14 的自由线程构建
            
            Python 3.13 引入实验性的 free-threaded 构建（PEP 703），**3.14 起正式支持（PEP 779）**：可以安装不带 GIL 的解释器，多线程真正并行执行字节码。
            
            ```bash
            # 官方安装器或 uv 提供的 free-threaded 版本
            uv python install 3.14t
            python3.14t -c "import sys; print(sys._is_gil_enabled())"
            # False 表示 GIL 已关闭
            ```
            
            现状与注意事项：
            
            | 项目 | 说明 |
            | --- | --- |
            | 单线程性能 | 约为普通构建的 90%–95% |
            | 依赖兼容 | 许多 C 扩展尚未声明支持，导入时可能自动重新启用 GIL |
            | 生态成熟度 | 在提升，但生产使用前要逐个验证依赖 |
            | 适用 | 大量 Python 级线程并行、且依赖已兼容的场景 |
            
            ::: note 现在该怎么选
            **绝大多数项目还不需要 free-threaded 构建**。I/O 密集用 asyncio 或线程池，CPU 密集用多进程；等依赖都跟上之后，再把「多线程真并行」作为可选优化评估。
            :::
            
            ## 小结
            
            - GIL 让同一进程同时只有一个线程执行字节码，CPU 密集多线程无收益；
            - I/O 密集用线程或 asyncio，CPU 密集用多进程；
            - 共享状态要加锁，线程间通信用 `queue`。
            - `Executor` 是线程池与进程池的统一入口；
            - asyncio 里不能放阻塞调用，用 `to_thread` 或异步库；
            - 3.14 自由线程构建已正式支持，但生态兼容与性能取舍要评估后再用；
            - 选并发模型先判断任务类型，再看是否需要共享内存。
            
            下一章进入第三方生态：数据科学常用的包。
            
            ## 本关速查
            - GIL 管的只是「同一进程里同时执行字节码的线程数」。
            
            > 本关改编自《Python 学习手册》第 11 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            import threading
            
            counter = 0
            lock = threading.Lock()
            
            
            def worker(n: int) -> None:
                global counter
                for _ in range(n):
                    with lock:
                        counter += 1
            
            
            if __name__ == "__main__":
                threads = [threading.Thread(target=worker, args=(100_000,))
                           for _ in range(4)]
                for t in threads:
                    t.start()
                for t in threads:
                    t.join()
                print(counter)   # 400000
            """,
            DemoExpected: "400000",
            DemoSource: "auto:block2",
            Diagram: "py-gil",
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/library/asyncio.html", "Python：asyncio", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/library/threading.html", "Python：threading", "事实核对"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 12,
            Key: "python/12-thirdparty-data",
            Title: "数据科学常用包",
            Summary: "NumPy、pandas、Polars、Matplotlib、Plotly、scikit-learn、PyTorch 的定位与最小可用示例，按「解决什么问题」选型。",
            BodyMd: """
            > 导读：NumPy、pandas、Polars、Matplotlib、Plotly、scikit-learn、PyTorch 的定位与最小可用示例，按「解决什么问题」选型。
            
            ![客栈小剧场 · 数据科学常用包](course/python/12-thirdparty-data.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            数据处理是 Python 最强的领域。这一章讲清楚主流库的分工：什么时候用 NumPy、什么时候用 pandas、什么时候该换 Polars，以及画图和机器学习怎么选。
            
            ## 怎么选
            
            | 库 | 定位 | 什么时候用 |
            | --- | --- | --- |
            | **NumPy** | 多维数组与数值计算的基础 | 一切数值计算的底座 |
            | **pandas** | 表格数据分析（DataFrame） | 数据量在内存里、需要复杂变换 |
            | **Polars** | 基于 Rust 的 DataFrame | 数据大、要快、要流式处理 |
            | **Matplotlib** | 静态绘图 | 论文、报告、精确控制 |
            | **Plotly** | 交互式图表 | 网页、看板、探索 |
            | **scikit-learn** | 传统机器学习 | 分类、回归、聚类、预处理 |
            | **PyTorch** | 深度学习 | 神经网络、GPU 训练 |
            
            ::: note 一条经验
            **数组运算用 NumPy，表格分析用 pandas，数据超过几 GB 考虑 Polars，建模用 sklearn，深度学习才上 PyTorch。** 不要用 pandas 做大规模数值计算，也不要为了「先进」在小数据上硬上 Polars。
            :::
            
            ## NumPy：数组与向量化
            
            NumPy 的核心是 `ndarray`：连续内存 + 固定 dtype + 向量化运算，把循环下推到 C 层。
            
            ```python
            import numpy as np
            
            a = np.array([[1, 2, 3], [4, 5, 6]], dtype=np.float64)
            print(a.shape, a.dtype, a.ndim)      # (2, 3) float64 2
            
            # 向量化：不用写循环
            print(a * 2 + 1)
            print(a.sum(axis=0))                 # 按列求和 [5. 7. 9.]
            print(a.mean(), a.std())
            
            # 广播：形状不同也能算
            col = np.array([[10], [20]])
            print((a + col).shape)               # (2, 3)
            ```
            
            ```python
            import numpy as np
            
            rng = np.random.default_rng(42)
            x = rng.normal(size=(4, 5))
            
            print(x[0, :2])          # 第一行前两个
            print(x[:, -1])          # 最后一列
            print(x[x > 0].size)     # 布尔掩码取元素
            print(np.where(x > 0, x, 0))   # 条件替换
            
            idx = np.argsort(x[:, 0])
            print(x[idx][:2])         # 按第一列排序取前两行
            ```
            
            | 操作 | 说明 |
            | --- | --- |
            | `a.reshape(-1, 3)` | 改变形状，-1 表示自动推断 |
            | `a.T` / `a.transpose()` | 转置 |
            | `np.concatenate` / `np.stack` | 拼接 |
            | `np.split` | 切分 |
            | `np.einsum` | 爱因斯坦求和，复杂下标运算 |
            
            ::: warn 视图 vs 副本
            切片返回**视图**，修改会改到原数组；布尔索引和花式索引返回**副本**。不确定时用 `arr.base is not None` 判断或直接 `.copy()`。
            :::
            
            ```python
            import numpy as np
            
            A = np.array([[3.0, 1.0], [1.0, 2.0]])
            b = np.array([9.0, 8.0])
            
            print(np.linalg.inv(A) @ b)        # 解线性方程
            print(np.linalg.eigvalsh(A))       # 特征值
            print(np.linalg.svd(A, compute_uv=False))
            print(np.percentile(np.arange(100), [25, 50, 90]))
            ```
            
            ## pandas：表格分析
            
            两个核心结构：`Series`（一维带标签）和 `DataFrame`（二维带标签）。
            
            ```python
            import pandas as pd
            
            df = pd.read_csv("orders.csv", parse_dates=["created_at"])
            print(df.shape, df.dtypes)
            print(df.head())
            print(df.info())             # 含缺失值统计
            print(df.describe())
            
            df.to_parquet("orders.parquet", index=False)   # 比 CSV 快且省空间
            ```
            
            ```python
            import pandas as pd
            
            df = pd.read_parquet("orders.parquet")
            
            # 条件筛选
            big = df[(df["amount"] > 100) & (df["status"] == "paid")]
            
            # 新增列：向量化，不要用 apply
            df["amount_with_tax"] = df["amount"] * 1.06
            df["month"] = df["created_at"].dt.to_period("M")
            
            # 分组聚合
            by_city = (
                df.groupby("city", as_index=False)
                  .agg(orders=("id", "count"), revenue=("amount", "sum"))
                  .sort_values("revenue", ascending=False)
            )
            ```
            
            ```python
            import pandas as pd
            
            users = pd.DataFrame({"id": [1, 2], "name": ["ann", "bob"]})
            orders = pd.DataFrame({"user_id": [1, 1, 2], "amount": [10, 20, 5]})
            
            merged = orders.merge(
                users, left_on="user_id", right_on="id", how="left"
            )
            print(merged)
            
            pivot = merged.pivot_table(
                index="name", values="amount", aggfunc=["sum", "mean"]
            )
            print(pivot)
            ```
            
            ```python
            import pandas as pd
            
            df = pd.read_csv("raw.csv")
            print(df.isna().sum())
            
            df["amount"] = pd.to_numeric(df["amount"], errors="coerce")
            df = df.dropna(subset=["id"])
            df["city"] = df["city"].fillna("未知")
            
            # 分类类型能省内存、加速分组
            df["status"] = df["status"].astype("category")
            ```
            
            | 操作 | 写法 |
            | --- | --- |
            | 选列 | `df[["a", "b"]]` |
            | 条件 | `df[df.a > 0]`，多个条件加括号用 `&` `\|` |
            | 索引 | `.loc[行标签, 列名]` / `.iloc[行号, 列号]` |
            | 新列 | `df.assign(c=df.a + df.b)` |
            | 分组 | `.groupby(...).agg(...)` |
            | 透视 | `.pivot_table(...)` |
            | 窗口 | `.rolling(7).mean()` |
            | 排序 | `.sort_values("a", ascending=False)` |
            
            ::: warn SettingWithCopyWarning
            `df[df.a > 0]["b"] = 1` 是在临时副本上赋值，不会生效。始终用 `.loc`：`df.loc[df.a > 0, "b"] = 1`。
            :::
            
            带 `.apply` 的写法慢在把 Python 函数逐行调用。只有当逻辑无法向量化时才用它，并且优先考虑 `np.where`、`map`、`merge`。
            
            ## Polars：大规模表格
            
            Polars 用 Rust 实现、支持多线程与惰性执行，API 与 pandas 不同（表达式的链式风格）。
            
            ```python
            import polars as pl
            
            df = pl.read_parquet("orders.parquet")
            
            out = (
                df.filter(pl.col("amount") > 100)
                  .with_columns(
                      (pl.col("amount") * 1.06).alias("amount_with_tax"),
                      pl.col("created_at").dt.month().alias("month"),
                  )
                  .group_by("city")
                  .agg(
                      pl.len().alias("orders"),
                      pl.col("amount").sum().alias("revenue"),
                  )
                  .sort("revenue", descending=True)
            )
            ```
            
            ```python
            import polars as pl
            
            # lazy() 之后是查询计划，collect() 才真正执行
            result = (
                pl.scan_parquet("bigdata/*.parquet")     # 不下全量进内存
                  .filter(pl.col("status") == "paid")
                  .group_by("city")
                  .agg(pl.col("amount").sum())
                  .collect(engine="streaming")           # 流式处理
            )
            ```
            
            | 对比 | pandas | Polars |
            | --- | --- | --- |
            | 实现 | C / Cython | Rust，多线程 |
            | 惰性执行 | 无 | `lazy()` + `collect()` |
            | 大文件 | 需分块 | `scan_*` 流式 |
            | API | 索引 + 方法 | 表达式 |
            | 生态 | 最广 | 正在追赶 |
            
            ::: tip 迁移策略
            读 `scan_parquet` / 写 `write_parquet` 两边通用；真正卡住的是 pandas 的 `apply` 和自定义索引逻辑。数据量不到 1 GB 时，迁移成本通常不划算——先 profile，确认瓶颈真的在 DataFrame 层再换。
            :::
            
            ## Matplotlib：静态绘图
            
            ```python
            import matplotlib
            matplotlib.use("Agg")                  # 无界面环境（服务器/CI）
            import matplotlib.pyplot as plt
            import numpy as np
            
            x = np.linspace(0, 2 * np.pi, 200)
            fig, axes = plt.subplots(1, 2, figsize=(10, 4))
            
            axes[0].plot(x, np.sin(x), label="sin")
            axes[0].plot(x, np.cos(x), "--", label="cos")
            axes[0].set(title="Trig", xlabel="x", ylabel="y")
            axes[0].legend()
            
            axes[1].hist(np.random.default_rng(0).normal(size=1000), bins=30)
            axes[1].set_title("Histogram")
            
            fig.tight_layout()
            fig.savefig("plot.png", dpi=150)
            ```
            
            ::: warn 中文显示成方框
            Matplotlib 默认字体不含中文。加一行 `plt.rcParams["font.sans-serif"] = ["Noto Sans CJK SC", "Microsoft YaHei"]` 和 `plt.rcParams["axes.unicode_minus"] = False` 即可。
            :::
            
            ## Plotly：交互式图表
            
            ```python
            import plotly.express as px
            import pandas as pd
            
            df = px.data.gapminder()
            fig = px.scatter(
                df.query("year == 2007"),
                x="gdpPercap", y="lifeExp",
                size="pop", color="continent",
                hover_name="country", log_x=True,
            )
            fig.write_html("gapminder.html")     # 生成独立 HTML
            ```
            
            | 库 | 输出 | 适用 |
            | --- | --- | --- |
            | Matplotlib | PNG / PDF / SVG | 论文、报告、精确排版 |
            | Seaborn | 基于 Matplotlib，统计图更省事 | 分布、相关性 |
            | Plotly | HTML / 图片 | 网页、看板 |
            | Altair | Vega-Lite 声明式 | 快速探索 |
            
            ## scikit-learn：传统机器学习
            
            ```python
            from sklearn.datasets import load_iris
            from sklearn.ensemble import RandomForestClassifier
            from sklearn.metrics import classification_report
            from sklearn.model_selection import cross_val_score, train_test_split
            from sklearn.pipeline import make_pipeline
            from sklearn.preprocessing import StandardScaler
            
            X, y = load_iris(return_X_y=True)
            X_train, X_test, y_train, y_test = train_test_split(
                X, y, test_size=0.2, random_state=42, stratify=y
            )
            
            pipe = make_pipeline(
                StandardScaler(),
                RandomForestClassifier(n_estimators=200, random_state=0),
            )
            pipe.fit(X_train, y_train)
            print(classification_report(y_test, pipe.predict(X_test)))
            print(cross_val_score(pipe, X, y, cv=5).mean())
            ```
            
            | 任务 | 常用算法 |
            | --- | --- |
            | 分类 | `LogisticRegression`、`RandomForest`、`HistGradientBoosting` |
            | 回归 | `Ridge`、`RandomForestRegressor`、`GradientBoosting` |
            | 聚类 | `KMeans`、`DBSCAN`、`AgglomerativeClustering` |
            | 降维 | `PCA`、`TSNE`、`UMAP`（第三方） |
            | 预处理 | `StandardScaler`、`OneHotEncoder`、`SimpleImputer` |
            
            ::: key 用 Pipeline 装起来
            把预处理和模型放进同一个 `Pipeline`，可以避免训练集/测试集信息泄漏，也让交叉验证与线上推理走完全一致的流程。这是 sklearn 最重要的使用习惯。
            :::
            
            ## PyTorch：深度学习入门
            
            ```python
            import torch
            from torch import nn
            
            X = torch.randn(500, 10)
            y = (X.sum(dim=1, keepdim=True) > 0).float()
            
            model = nn.Sequential(nn.Linear(10, 16), nn.ReLU(), nn.Linear(16, 1))
            loss_fn = nn.BCEWithLogitsLoss()
            opt = torch.optim.Adam(model.parameters(), lr=0.01)
            
            for epoch in range(50):
                opt.zero_grad()
                loss = loss_fn(model(X), y)
                loss.backward()
                opt.step()
            
            print(f"final loss {loss.item():.4f}")
            device = "cuda" if torch.cuda.is_available() else "cpu"
            print(f"device {device}")
            ```
            
            ::: note 什么时候需要 PyTorch
            带 `id`/`__init__` 的 sklearn 能解决的，不要上 PyTorch。文本、图像、序列建模、需要 GPU 或自定义损失时才进深度学习。另外：安装 PyTorch 前先确认 CUDA 版本，直接 `pip install torch` 装的是 CPU 版。
            :::
            
            ## 小结
            
            - NumPy 是数值计算的底座，向量化比循环快一到两个数量级。
            - NumPy 切片是视图，布尔/花式索引是副本，这决定了改数据时要不要 `.copy()`。
            - pandas 里优先向量化，`.apply` 是最后的手段，赋值一律走 `.loc`。
            - 存中间数据用 Parquet 替代 CSV，快得多也更省空间。
            - 数据超过内存时改用 Polars 的 `scan_*` + 流式 `collect`。
            - Matplotlib 要手动配置中文字体，否则中文全是方框。
            - sklearn 用 `Pipeline` 串起预处理与模型，避免信息泄漏。
            - 深度学习先确认设备与 CUDA 版本，简单任务不要上 PyTorch。
            
            ## 本关速查
            - 把预处理和模型放进同一个 Pipeline，可以避免训练集/测试集信息泄漏，也让交叉验证与线上推理走完全一致的流程。
            
            > 本关改编自《Python 学习手册》第 12 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            import numpy as np
            
            a = np.array([[1, 2, 3], [4, 5, 6]], dtype=np.float64)
            print(a.shape, a.dtype, a.ndim)      # (2, 3) float64 2
            
            # 向量化：不用写循环
            print(a * 2 + 1)
            print(a.sum(axis=0))                 # 按列求和 [5. 7. 9.]
            print(a.mean(), a.std())
            
            # 广播：形状不同也能算
            col = np.array([[10], [20]])
            print((a + col).shape)               # (2, 3)
            """,
            DemoExpected: """
            (2, 3) float64 2
            [[ 3.  5.  7.]
             [ 9. 11. 13.]]
            [5. 7. 9.]
            3.5 1.707825127659933
            (2, 3)
            """,
            DemoSource: "auto:block1",
            Diagram: null,
            Sources:
            [
                new("https://numpy.org/doc/stable/user/absolute_beginners.html", "NumPy：绝对入门", "讲法参考"),
                new("https://pandas.pydata.org/docs/user_guide/index.html", "pandas 用户指南", "事实核对"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 13,
            Key: "python/13-thirdparty-web",
            Title: "Web、网络与爬虫工具",
            Summary: "requests/httpx、FastAPI/Flask、pydantic、SQLAlchemy、BeautifulSoup/Playwright、调度与任务队列，按场景组合技术栈。",
            BodyMd: """
            > 导读：requests/httpx、FastAPI/Flask、pydantic、SQLAlchemy、BeautifulSoup/Playwright、调度与任务队列，按场景组合技术栈。
            
            ![客栈小剧场 · Web、网络与爬虫工具](course/python/13-thirdparty-web.png)
            
            ![概念图解](course/diagrams/py-http.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            Python 在后端最主流的用法是「API 服务 + 数据库 + 外部接口调用」。这一章讲这条链路上每个环节该用哪个库。
            
            ## 组件地图
            
            | 环节 | 首选 | 备选 |
            | --- | --- | --- |
            | HTTP 客户端 | `httpx` | `requests`、`aiohttp` |
            | Web 框架 | `fastapi` | `flask`、`django` |
            | 数据校验 | `pydantic` v2 | 手写校验 |
            | ORM | `sqlalchemy` 2.x | `sqlmodel`、`peewee` |
            | HTML 解析 | `beautifulsoup4` + `lxml` | `selectolax` |
            | 浏览器自动化 | `playwright` | `selenium` |
            | 任务队列 | `celery` | `dramatiq`、`rq`、`arq` |
            
            ::: note 一条主线
            FastAPI 把 pydantic 校验、类型注解、自动文档串成了一条流水线。选它意味着后面几乎所有数据都在 pydantic 模型里流动，因此**pydantic 是这个技术栈的核心，不是可选项**。
            :::
            
            ## HTTP 客户端
            
            ```python
            import httpx
            
            # 同步
            with httpx.Client(base_url="https://api.example.com", timeout=10) as c:
                r = c.get("/users", params={"page": 1})
                r.raise_for_status()
                print(r.json())
            
            # 异步
            import asyncio
            
            async def fetch_all(urls: list[str]) -> list[dict]:
                async with httpx.AsyncClient(timeout=10) as c:
                    tasks = [c.get(u) for u in urls]
                    resp = await asyncio.gather(*tasks)
                return [r.json() for r in resp]
            
            print(len(asyncio.run(fetch_all(["https://httpbin.org/get"] * 3))))
            ```
            
            | 库 | 异步 | HTTP/2 | 评价 |
            | --- | --- | --- | --- |
            | `requests` | 否 | 否 | 最经典，但已停止新功能开发 |
            | `httpx` | 是 | 是 | requests 的现代替代，推荐 |
            | `aiohttp` | 仅异步 | 否 | 老牌异步，API 略啰嗦 |
            
            ::: warn 一定要设 timeout
            不设 timeout 的请求会一直挂着，线上表现为线程/连接池耗尽。httpx 默认 5 秒，但显式写上更清楚。
            :::
            
            ## FastAPI
            
            ```python
            from fastapi import FastAPI, HTTPException
            from pydantic import BaseModel, EmailStr, Field
            
            app = FastAPI(title="Orders")
            
            
            class UserIn(BaseModel):
                name: str = Field(min_length=1, max_length=50)
                email: EmailStr
            
            
            class UserOut(UserIn):
                id: int
            
            
            DB: dict[int, UserOut] = {}
            
            
            @app.post("/users", response_model=UserOut, status_code=201)
            async def create_user(payload: UserIn) -> UserOut:
                uid = len(DB) + 1
                user = UserOut(id=uid, **payload.model_dump())
                DB[uid] = user
                return user
            
            
            @app.get("/users/{uid}", response_model=UserOut)
            async def get_user(uid: int) -> UserOut:
                if uid not in DB:
                    raise HTTPException(404, "not found")
                return DB[uid]
            ```
            
            启动与文档：
            
            ```bash
            uv add fastapi "uvicorn[standard]"
            uv run uvicorn main:app --reload --port 8000
            # 接口文档自动生成在 /docs（Swagger）和 /redoc
            ```
            
            | 概念 | 作用 |
            | --- | --- |
            | `response_model` | 出参校验与字段裁剪 |
            | `Depends` | 依赖注入（数据库会话、鉴权、分页） |
            | `APIRouter` | 按模块拆分路由 |
            | `BackgroundTasks` | 请求后执行轻量任务 |
            | `lifespan` | 启动/关闭时建连、释放资源 |
            
            ```python
            from contextlib import asynccontextmanager
            from fastapi import Depends, FastAPI
            
            @asynccontextmanager
            async def lifespan(app: FastAPI):
                print("startup: 建立连接池")
                yield
                print("shutdown: 关闭连接池")
            
            app = FastAPI(lifespan=lifespan)
            
            
            def pagination(page: int = 1, size: int = 20) -> dict:
                return {"offset": (page - 1) * size, "limit": size}
            
            
            @app.get("/items")
            async def list_items(p: dict = Depends(pagination)) -> dict:
                return p
            ```
            
            ::: tip 别在 `async def` 里写同步阻塞
            数据库驱动、文件读写、`requests.get` 都会阻塞事件循环。要么用异步驱动（`asyncpg`、`httpx`），要么把函数写成普通 `def`（FastAPI 会放到线程池里跑），要么 `await asyncio.to_thread(...)`。
            :::
            
            ## pydantic v2
            
            ```python
            from datetime import datetime
            from typing import Annotated, Literal
            
            from pydantic import BaseModel, Field, field_validator, ConfigDict
            
            
            class Order(BaseModel):
                model_config = ConfigDict(str_strip_whitespace=True)
            
                id: int
                status: Literal["pending", "paid", "shipped"] = "pending"
                amount: Annotated[float, Field(gt=0)]
                created_at: datetime
                tags: list[str] = []
            
                @field_validator("tags")
                @classmethod
                def unique_tags(cls, v: list[str]) -> list[str]:
                    return list(dict.fromkeys(v))
            
            
            o = Order(id=1, amount=9.9, created_at="2024-05-01T10:00:00")
            print(o.model_dump())
            print(o.model_dump_json())
            ```
            
            | 用法 | 说明 |
            | --- | --- |
            | `model_validate` | 从 dict 校验构造 |
            | `model_dump(exclude_none=True)` | 转 dict 并裁剪字段 |
            | `field_validator` | 单字段校验 |
            | `model_validator(mode="after")` | 跨字段校验 |
            | `TypeAdapter` | 给非 BaseModel 类型做校验 |
            
            ::: warn pydantic v1 与 v2 的差别
            `validator` → `field_validator`、`parse_obj` → `model_validate`、`Config` 类 → `model_config`。装包时注意有的库还在用 v1，`pydantic>=2` 会连带升级，需要跑一遍测试。
            :::
            
            ## SQLAlchemy 2.x
            
            ```python
            from datetime import datetime
            from sqlalchemy import DateTime, String, func, select
            from sqlalchemy.ext.asyncio import AsyncSession, create_async_engine
            from sqlalchemy.orm import DeclarativeBase, Mapped, mapped_column
            
            
            class Base(DeclarativeBase):
                pass
            
            
            class User(Base):
                __tablename__ = "users"
            
                id: Mapped[int] = mapped_column(primary_key=True)
                name: Mapped[str] = mapped_column(String(50), index=True)
                email: Mapped[str] = mapped_column(String(120), unique=True)
                created_at: Mapped[datetime] = mapped_column(
                    DateTime, server_default=func.now()
                )
            
            
            engine = create_async_engine("sqlite+aiosqlite:///app.db")
            
            
            async def get_user(session: AsyncSession, uid: int) -> User | None:
                stmt = select(User).where(User.id == uid)
                return (await session.execute(stmt)).scalar_one_or_none()
            ```
            
            ```python
            from sqlalchemy import delete, update
            
            async with AsyncSession(engine) as s:
                s.add(User(name="ann", email="ann@example.com"))
                await s.commit()
            
                await s.execute(
                    update(User).where(User.name == "ann").values(name="ann2")
                )
                await s.execute(delete(User).where(User.id == 9))
                await s.commit()
            ```
            
            ::: key 避免 N+1 查询
            访问关联对象时懒加载会一条一条查库。用 `selectinload(User.orders)` 或 `joinedload` 显式预加载，SQL 数量从 N+1 降到 2。
            :::
            
            ## 爬虫：解析与自动化
            
            ```python
            import httpx
            from bs4 import BeautifulSoup
            
            r = httpx.get("https://example.com/news", timeout=10,
                          headers={"User-Agent": "Mozilla/5.0"})
            r.raise_for_status()
            
            soup = BeautifulSoup(r.text, "lxml")     # lxml 比 html.parser 快
            for li in soup.select("ul.news > li"):
                title = li.get_text(strip=True)
                link = li.find("a")["href"] if li.find("a") else ""
                print(title, link)
            ```
            
            ```python
            from playwright.sync_api import sync_playwright
            
            with sync_playwright() as p:
                browser = p.chromium.launch(headless=True)
                page = browser.new_page()
                page.goto("https://example.com", wait_until="networkidle")
                page.fill("input[name=q]", "python")
                page.keyboard.press("Enter")
                page.wait_for_selector(".result")
                print(page.locator(".result").first.inner_text())
                browser.close()
            ```
            
            | 场景 | 工具 |
            | --- | --- |
            | 静态 HTML | `httpx` + `bs4` / `lxml` |
            | 有 JSON 接口 | 直接调接口，别解析 HTML |
            | JS 渲染 | `playwright` |
            | 大规模并发抓取 | `scrapy` |
            | 反爬较强 | 浏览器自动化 + 代理池 |
            
            ::: warn 爬虫的边界
            先看 `robots.txt` 与站点条款，控制频率、设置合理 UA，别把对方服务器打挂。生产环境要加退避重试与缓存，同一 URL 不要反复抓。
            :::
            
            ## 任务队列
            
            ```python
            from celery import Celery
            
            app = Celery("tasks", broker="redis://localhost:6379/0")
            
            
            @app.task(bind=True, max_retries=3)
            def send_mail(self, to: str) -> str:
                try:
                    return f"sent to {to}"
                except Exception as exc:
                    raise self.retry(exc=exc, countdown=5)
            ```
            
            ```bash
            celery -A tasks worker -l info -c 4
            celery -A tasks beat -l info            # 定时任务
            ```
            
            ::: note 什么时候真的需要队列
            只是「发个通知、写个日志」用 FastAPI 的 `BackgroundTasks` 就够。需要重试、削峰、定时、跨服务分发时才上 Celery；用异步栈的话 `arq` 比 Celery 轻得多。
            :::
            
            ## 小结
            
            - 新项目 HTTP 客户端用 `httpx`，同步异步同一套 API，都别忘了设 timeout。
            - FastAPI + pydantic v2 + SQLAlchemy 2.x 是目前最顺手的组合。
            - `response_model` 天然做字段裁剪，避免把内部字段漏给前端。
            - pydantic 校验失败要转成友好的 422，别把内部堆栈暴露出去。
            - SQLAlchemy 用 `selectinload` 预加载，避免 N+1 查询。
            - 爬虫优先找 API，其次解析 HTML，最后才用 Playwright 渲染。
            - Celery 只在需要重试、削峰、定时的时候引入，轻量场景 `BackgroundTasks` 足够。
            - 异步框架里绝不调用阻塞函数，否则整个事件循环都会被拖住。
            
            ## 本关速查
            - 访问关联对象时懒加载会一条一条查库。
            
            > 本关改编自《Python 学习手册》第 13 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            from datetime import datetime
            from typing import Annotated, Literal
            
            from pydantic import BaseModel, Field, field_validator, ConfigDict
            
            
            class Order(BaseModel):
                model_config = ConfigDict(str_strip_whitespace=True)
            
                id: int
                status: Literal["pending", "paid", "shipped"] = "pending"
                amount: Annotated[float, Field(gt=0)]
                created_at: datetime
                tags: list[str] = []
            
                @field_validator("tags")
                @classmethod
                def unique_tags(cls, v: list[str]) -> list[str]:
                    return list(dict.fromkeys(v))
            
            
            o = Order(id=1, amount=9.9, created_at="2024-05-01T10:00:00")
            print(o.model_dump())
            print(o.model_dump_json())
            """,
            DemoExpected: """
            {'id': 1, 'status': 'pending', 'amount': 9.9, 'created_at': datetime.datetime(2024, 5, 1, 10, 0), 'tags': []}
            {"id":1,"status":"pending","amount":9.9,"created_at":"2024-05-01T10:00:00","tags":[]}
            """,
            DemoSource: "auto:block5",
            Diagram: "py-http",
            Sources:
            [
                new("https://requests.readthedocs.io/zh-cn/latest/", "requests 官方文档", "讲法参考"),
                new("https://fastapi.tiangolo.com/zh/", "FastAPI 官方中文文档", "事实核对"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 14,
            Key: "python/14-thirdparty-utils",
            Title: "工具与通用包",
            Summary: "CLI（typer/rich）、日志（loguru）、配置（pydantic-settings）、调度（APScheduler）、重试（tenacity）与序列化（orjson），把脚本变成顺手的工具。",
            BodyMd: "> 导读：CLI（typer/rich）、日志（loguru）、配置（pydantic-settings）、调度（APScheduler）、重试（tenacity）与序列化（orjson），把脚本变成顺手的工具。\n\n![客栈小剧场 · 工具与通用包](course/python/14-thirdparty-utils.png)\n\n::: note 本关怎么学\n先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。\n:::\n\n有一类包不解决具体业务，而是让写代码这件事本身更舒服：命令行更好看、日志更清楚、配置更好管。这一章讲这些「万能工具包」。\n\n## 命令行：typer\n\n```python\nimport typer\nfrom pathlib import Path\nfrom typing import Annotated\n\napp = typer.Typer(help=\"数据处理工具\")\n\n\n@app.command()\ndef convert(\n    src: Annotated[Path, typer.Argument(\n        exists=True, readable=True, help=\"输入文件\")],\n    dst: Annotated[Path, typer.Argument(help=\"输出\")] = Path(\"out.json\"),\n    pretty: Annotated[bool, typer.Option(\"--pretty/--no-pretty\")] = True,\n    level: Annotated[int, typer.Option(\"-l\", min=0, max=9)] = 3,\n) -> None:\n    \"\"\"把文件转成 JSON。\"\"\"\n    typer.echo(f\"{src} -> {dst} (level={level}, pretty={pretty})\")\n\n\nif __name__ == \"__main__\":\n    app()\n```\n\n```bash\npython app.py convert data.csv out.json --pretty -l 5\npython app.py convert --help          # 自动生成的帮助\n```\n\n| 特性 | 说明 |\n| --- | --- |\n| 类型注解即参数 | `int` 校验整数、`Path` 校验文件存在 |\n| `Annotated` | 加 `help`、范围、别名 |\n| 子命令 | `@app.command()` 组合成多命令工具 |\n| 自动补全 | 支持 bash / zsh / fish |\n\n::: tip typer 和 argparse 怎么选\n标准库 `argparse` 没有依赖，适合简单脚本；参数超过三个、要子命令与自动补全时，`typer` 写起来快得多，代码量大约省一半。\n:::\n\n## 终端输出：rich\n\n```python\nfrom rich.console import Console\nfrom rich.progress import track\nfrom rich.table import Table\n\nconsole = Console()\n\ntable = Table(title=\"依赖检查\", show_header=True)\ntable.add_column(\"包\", style=\"cyan\")\ntable.add_column(\"版本\", justify=\"right\")\ntable.add_column(\"状态\", style=\"green\")\ntable.add_row(\"httpx\", \"0.27.2\", \"ok\")\ntable.add_row(\"pydantic\", \"2.9.1\", \"ok\")\nconsole.print(table)\n\nfor _ in track(range(50), description=\"处理中...\"):\n    pass\n\nconsole.print(\"[bold red]错误[/] 配置缺失\", highlight=False)\n```\n\n| 组件 | 用途 |\n| --- | --- |\n| `Console` | 统一输出，自动处理颜色与宽度 |\n| `Table` | 对齐的表格 |\n| `Progress` / `track` | 进度条 |\n| `Panel` / `Tree` | 分隔框、目录树 |\n| `Syntax` | 代码高亮 |\n| `Console.export_html()` | 导出带样式的 HTML |\n\n## 日志：loguru\n\n标准库 `logging` 配置繁琐，`loguru` 开箱即用。\n\n```python\nfrom loguru import logger\n\nlogger.remove()                       # 去掉默认 handler\nlogger.add(\n    \"logs/app.log\",\n    rotation=\"10 MB\",                 # 按大小滚动\n    retention=\"7 days\",               # 保留 7 天\n    compression=\"zip\",\n    level=\"INFO\",\n    enqueue=True,                     # 多进程安全\n    backtrace=True,\n    diagnose=False,                   # 生产环境关掉，避免泄露变量\n)\n\nlogger.info(\"服务启动 port={}\", 8000)   # 用 {} 惰性格式化\nlogger.warning(\"重试 {}/{}\", 2, 3)\nlogger.bind(user_id=42).info(\"命中缓存\")  # 结构化上下文\n\ntry:\n    1 / 0\nexcept ZeroDivisionError:\n    logger.exception(\"计算失败\")\n```\n\n::: warn `diagnose=False` 是生产默认值\n`diagnose=True` 会在异常时打印局部变量，方便调试，但可能把密码、令牌写进日志。生产环境务必关掉。\n:::\n\n## 配置：pydantic-settings\n\n```python\nfrom functools import lru_cache\nfrom pydantic import Field\nfrom pydantic_settings import BaseSettings, SettingsConfigDict\n\n\nclass Settings(BaseSettings):\n    model_config = SettingsConfigDict(\n        env_file=\".env\",\n        env_file_encoding=\"utf-8\",\n        env_prefix=\"APP_\",\n        extra=\"ignore\",\n    )\n\n    debug: bool = False\n    database_url: str = \"sqlite:///app.db\"\n    workers: int = Field(default=4, ge=1, le=64)\n    allowed_hosts: list[str] = [\"localhost\"]\n\n\n@lru_cache\ndef get_settings() -> Settings:\n    return Settings()\n\n\ndef main() -> None:\n    s = get_settings()\n    print(s.workers, s.allowed_hosts)\n\n\nif __name__ == \"__main__\":\n    main()\n```\n\n```text\nAPP_DEBUG=true\nAPP_WORKERS=8\nAPP_ALLOWED_HOSTS=[\"api.example.com\",\"localhost\"]\n```\n\n| 来源 | 优先级 |\n| --- | --- |\n| 直接传参 `Settings(workers=2)` | 最高 |\n| 环境变量 | 高 |\n| `.env` 文件 | 中 |\n| 默认值 | 最低 |\n\n## 定时任务：APScheduler\n\n```python\nfrom apscheduler.schedulers.blocking import BlockingScheduler\nfrom apscheduler.triggers.cron import CronTrigger\n\n\ndef sync_orders() -> None:\n    print(\"同步订单\")\n\n\nsched = BlockingScheduler(timezone=\"Asia/Shanghai\")\nsched.add_job(sync_orders, CronTrigger(hour=2, minute=0), id=\"sync\")\nsched.add_job(sync_orders, \"interval\", minutes=30)\nsched.start()\n```\n\n| 触发器 | 用途 |\n| --- | --- |\n| `cron` | 按时刻（每天 2 点） |\n| `interval` | 固定间隔 |\n| `date` | 一次性 |\n\n::: note 单进程才用 BlockingScheduler\n多实例部署时进程内调度会让任务重复执行。这种场景应该用外部调度（Celery beat、系统 cron、Kubernetes CronJob），进程内调度只适合单实例。\n:::\n\n## 序列化与校验\n\n| 库 | 用途 |\n| --- | --- |\n| `orjson` | 最快的 JSON 库 |\n| `msgspec` | 高性能序列化 + 校验 |\n| `dataclasses`（标准库） | 轻量数据类 |\n| `attrs` | 比 dataclass 更早、功能更多 |\n\n```python\nimport dataclasses\nimport orjson\n\n\n@dataclasses.dataclass(slots=True)\nclass Point:\n    x: float\n    y: float\n\n\np = Point(1.0, 2.0)\nprint(orjson.dumps(dataclasses.asdict(p)))\nprint(orjson.loads(b'{\"a\": 1}'))\n```\n\n::: tip orjson 的注意点\n`orjson.dumps` 返回 `bytes` 而不是 `str`；默认不支持 `NaN`/`Infinity`，也不支持非字符串键。追求极致性能才换，普通场景标准库 `json` 足够。\n:::\n\n## 重试与限流\n\n```python\nfrom tenacity import (\n    retry, stop_after_attempt, wait_exponential, retry_if_exception_type\n)\nimport httpx\n\n\n@retry(\n    retry=retry_if_exception_type(httpx.TransportError),\n    stop=stop_after_attempt(4),\n    wait=wait_exponential(multiplier=0.5, max=8),\n    reraise=True,\n)\ndef fetch(url: str) -> dict:\n    r = httpx.get(url, timeout=5)\n    r.raise_for_status()\n    return r.json()\n```\n\n::: warn 重试要区分错误类型\n只对网络抖动、5xx、超时重试；对 4xx（参数错、没权限）重试只会浪费时间。指数退避 + 上限次数是标配，避免把对方打挂。\n:::\n\n## 小结\n\n- 命令行工具用 `typer`，类型注解直接变成参数校验和帮助文档。\n- 交互式输出用 `rich`，表格、进度条、树形结构都能直接生成。\n- 日志用 `loguru`，生产关掉 `diagnose`。\n- 配置用 `pydantic-settings`，优先级是入参 > 环境变量 > `.env` > 默认值。\n- 进程内定时任务只适合单实例，多副本部署用外部调度器。\n- 注意力集中在少数几个核心库上，工具库换得太频繁反而增加维护成本。\n- 标准库 `logging` / `argparse` / `json` 足够覆盖多数场景，第三方包是在痛点上补强，而不是替代。\n\n## 本关速查\n- 命令行：typer\n- 终端输出：rich\n- 日志：loguru\n- 配置：pydantic-settings\n\n> 本关改编自《Python 学习手册》第 14 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。",
            DemoCode: """
            from rich.console import Console
            from rich.progress import track
            from rich.table import Table
            
            console = Console()
            
            table = Table(title="依赖检查", show_header=True)
            table.add_column("包", style="cyan")
            table.add_column("版本", justify="right")
            table.add_column("状态", style="green")
            table.add_row("httpx", "0.27.2", "ok")
            table.add_row("pydantic", "2.9.1", "ok")
            console.print(table)
            
            for _ in track(range(50), description="处理中..."):
                pass
            
            console.print("[bold red]错误[/] 配置缺失", highlight=False)
            """,
            DemoExpected: """
                      依赖检查          
            ┌──────────┬────────┬──────┐
            │ 包       │   版本 │ 状态 │
            ├──────────┼────────┼──────┤
            │ httpx    │ 0.27.2 │ ok   │
            │ pydantic │  2.9.1 │ ok   │
            └──────────┴────────┴──────┘
            处理中... ---------------------------------------- 100% 0:00:00
            错误 配置缺失
            """,
            DemoSource: "auto:block3",
            Diagram: null,
            Sources:
            [
                new("https://rich.readthedocs.io/en/stable/", "Rich 官方文档", "事实核对"),
                new("https://docs.pydantic.dev/latest/", "Pydantic 官方文档", "讲法参考"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 15,
            Key: "python/15-testing",
            Title: "测试与调试",
            Summary: "pytest 的夹具与参数化、mock 与 monkeypatch、覆盖率、unittest 对照、pdb 与常见调试技巧。",
            BodyMd: """
            > 导读：pytest 的夹具与参数化、mock 与 monkeypatch、覆盖率、unittest 对照、pdb 与常见调试技巧。
            
            ![客栈小剧场 · 测试与调试](course/python/15-testing.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            测试是唯一能让你放心改代码的东西。这一章讲 pytest 的核心用法：夹具、参数化、打桩、覆盖率，以及怎么调试失败。
            
            ## 为什么是 pytest
            
            ```python
            def add(a: int, b: int) -> int:
                return a + b
            
            
            def test_add() -> None:
                assert add(1, 2) == 3
            ```
            
            ```bash
            uv add --dev pytest
            uv run pytest -q                    # 安静模式
            uv run pytest -k "add"              # 按名字筛选
            uv run pytest tests/test_x.py::test_add -x   # 失败即停
            uv run pytest -s                    # 显示 print
            uv run pytest -vv --tb=short        # 详细 + 短回溯
            ```
            
            pytest 用原生 `assert`，失败时自动重写断言表达式并打印中间值——不需要 `assertEqual` 这类方法。
            
            | 特性 | unittest | pytest |
            | --- | --- | --- |
            | 断言 | `assertEqual` 等 | 原生 `assert` |
            | 夹具 | `setUp`/`tearDown` | fixture（可组合、可作用域） |
            | 参数化 | 需第三方 | 内置 |
            | 插件生态 | 少 | 极丰富 |
            
            ## 夹具 fixture
            
            ```python
            import pytest
            from dataclasses import dataclass
            
            
            @dataclass
            class Client:
                token: str
            
                def get(self, path: str) -> dict:
                    return {"path": path, "token": self.token}
            
            
            @pytest.fixture(scope="session")
            def db_conn():
                print("建立连接（整个会话一次）")
                yield "conn"
                print("关闭连接")
            
            
            @pytest.fixture
            def client(db_conn: str) -> Client:
                return Client(token="t-" + db_conn)
            ```
            
            ```python
            def test_get(client: Client) -> None:
                assert client.get("/me")["token"] == "t-conn"
            ```
            
            | 作用域 | 生命周期 |
            | --- | --- |
            | `function`（默认） | 每个测试一次 |
            | `class` | 每个测试类一次 |
            | `module` | 每个文件一次 |
            | `session` | 整次运行一次 |
            
            ::: tip yield 之前是准备，之后是清理
            夹具用 `yield` 而不是 `return` 时，`yield` 之后的代码保证执行，等价于 `with` 的退出段。数据库回滚、临时目录删除都放在这里。
            :::
            
            ## 参数化
            
            ```python
            import pytest
            from typing import Any
            
            
            @pytest.mark.parametrize(
                ("expr", "expected"),
                [
                    ("1+1", 2),
                    ("2*3", 6),
                    ("10/4", 2.5),
                ],
            )
            def test_eval(expr: str, expected: float) -> None:
                assert eval(expr) == expected
            
            
            @pytest.mark.parametrize("bad", ["", "abc"])
            def test_payload_rejected(bad: str) -> None:
                with pytest.raises(ValueError):
                    int(bad)
            
            
            @pytest.mark.parametrize(
                "value,ok",
                [(1, True), (-1, False)],
                ids=["positive", "negative"],
            )
            def test_sign(value: int, ok: bool) -> None:
                assert (value > 0) is ok
            ```
            
            ## 打桩与 mock
            
            ```python
            from unittest.mock import AsyncMock, MagicMock, patch
            
            import httpx
            import pytest
            
            
            def fetch_price(symbol: str) -> float:
                r = httpx.get(f"https://api.example.com/{symbol}", timeout=5)
                return float(r.json()["price"])
            
            
            @patch("mymod.httpx.get")
            def test_fetch_price(mock_get: MagicMock) -> None:
                mock_get.return_value.json.return_value = {"price": "12.5"}
                assert fetch_price("AAPL") == 12.5
                mock_get.assert_called_once()
            
            
            async def test_async_dep() -> None:
                fake = AsyncMock(return_value={"ok": True})
                assert (await fake())["ok"] is True
            
            
            def test_side_effect() -> None:
                m = MagicMock(side_effect=[1, 2, ValueError("boom")])
                assert m() == 1 and m() == 2
                with pytest.raises(ValueError):
                    m()
            ```
            
            ::: warn patch 的目标是「使用处」而不是「定义处」
            `mymod.py` 里 `import httpx` 并调用 `httpx.get`，就要 patch `mymod.httpx.get`。patch `httpx.get` 不会影响已经绑定的模块引用。这是 mock 最常踩的坑。
            :::
            
            ## 异常与断言技巧
            
            ```python
            import pytest
            from decimal import Decimal
            
            
            def test_raises_with_message() -> None:
                with pytest.raises(ValueError, match=r"必须为正数"):
                    raise ValueError("金额必须为正数")
            
            
            def test_approx() -> None:
                assert 0.1 + 0.2 == pytest.approx(0.3)
                assert Decimal("1.10") == Decimal("1.1")
            
            
            def test_warns() -> None:
                with pytest.warns(DeprecationWarning):
                    import warnings
                    warnings.warn("old api", DeprecationWarning)
            ```
            
            ## 覆盖率
            
            ```bash
            uv add --dev pytest-cov
            uv run pytest --cov=src/mypkg --cov-report=term-missing
            uv run pytest --cov=src/mypkg --cov-report=html
            uv run pytest --cov=src/mypkg --cov-fail-under=80
            ```
            
            ::: note 覆盖率是下限不是目标
            80% 覆盖率说明「大部分代码被执行过」，不代表测对了。把 100% 当 KPI 会产出大量无断言的垃圾测试。优先覆盖**分支逻辑、边界值、错误路径**。
            :::
            
            ## 组织与常见插件
            
            ```text
            tests/
            ├── conftest.py                 # 共享夹具
            ├── test_api.py
            ├── unit/
            │   └── test_models.py
            └── integration/
                └── test_db.py
            ```
            
            ```toml
            [tool.pytest.ini_options]
            testpaths = ["tests"]
            addopts = "-q --strict-markers --strict-config"
            markers = [
                "slow: 慢测试",
                "integration: 需要外部服务",
            ]
            ```
            
            | 插件 | 用途 |
            | --- | --- |
            | `pytest-cov` | 覆盖率 |
            | `pytest-asyncio` | 异步测试（`@pytest.mark.asyncio`） |
            | `pytest-xdist` | `-n 4` 并行跑 |
            | `pytest-mock` | 提供 `mocker` 夹具 |
            | `hypothesis` | 基于属性的随机测试 |
            | `pytest-benchmark` | 性能基准 |
            | `freezegun` | 冻结时间 |
            
            ```python
            import pytest
            from hypothesis import given, strategies as st
            
            
            @pytest.mark.asyncio
            async def test_async_add() -> None:
                async def add(a: int, b: int) -> int:
                    return a + b
                assert await add(1, 2) == 3
            
            
            @given(st.lists(st.integers()))
            def test_sort_is_idempotent(xs: list[int]) -> None:
                assert sorted(sorted(xs)) == sorted(xs)
            ```
            
            ## 调试
            
            ```bash
            pytest --pdb                 # 失败时进调试器
            pytest --trace               # 每一步都进调试器
            pytest -l                    # 失败时打印局部变量
            pytest -x --lf               # 失败即停，只跑上次失败的
            python -m pdb main.py        # 调试脚本
            ```
            
            | 命令 | 作用 |
            | --- | --- |
            | `breakpoint()` | 3.7+ 内置，等价于 `pdb.set_trace()` |
            | `p x` | 打印变量 |
            | `n` / `s` / `r` | 下一行 / 步入 / 返回 |
            | `bt` | 调用栈 |
            | `interact` | 进入交互环境 |
            
            ::: tip 现代替代品
            `pdb` 够用但简陋。日常排查用 `pytest -l` 看局部变量，复杂问题用 VS Code / PyCharm 断点，或 `pip install pysnooper` 追踪执行流。
            :::
            
            ## 小结
            
            - pytest 用原生 `assert`，失败时自动重写并展示中间值。
            - 夹具用 `yield` 写准备与清理，作用域按开销选择。
            - `parametrize` 让一份逻辑覆盖多组输入，`ids` 让失败信息可读。
            - `patch` 的目标永远是使用处，mock 错了会得到「测试通过但代码是坏的」。
            - `pytest.raises(..., match=...)` 同时校验异常类型和消息。
            - 覆盖率当参考，20% 到 80% 最有价值，追 100% 会产出无意义测试。
            - CI 里跑 `--cov-fail-under`，把覆盖率作为护栏而不是目标。
            - `pytest --pdb -l` 是定位失败最快的手段。
            
            ## 本关速查
            - 为什么是 pytest
            - 夹具 fixture
            - 参数化
            - 打桩与 mock
            
            > 本关改编自《Python 学习手册》第 15 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            import contextlib
            import io
            import pathlib
            
            import pytest
            
            test_file = pathlib.Path("test_demo.py")
            test_file.write_text(
                "def test_add():\n"
                "    assert 1 + 1 == 2\n\n"
                "def test_upper():\n"
                "    assert 'a'.upper() == 'A'\n",
                encoding="utf-8",
            )
            try:
                buffer = io.StringIO()
                with contextlib.redirect_stdout(buffer):
                    code = pytest.main(["-q", "--tb=no", "-p", "no:cacheprovider", str(test_file)])
                print("pytest", "passed" if code == 0 else "failed", "2 tests")
            finally:
                test_file.unlink(missing_ok=True)
            """,
            DemoExpected: "pytest passed 2 tests",
            DemoSource: "fallback",
            Diagram: null,
            Sources:
            [
                new("https://docs.pytest.org/en/stable/", "pytest 官方文档", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/library/unittest.html", "Python：unittest", "事实核对"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 16,
            Key: "python/16-engineering",
            Title: "工程化与交付",
            Summary: "项目结构、依赖管理、日志与配置、打包发布、Docker 化、CI 流水线，把脚本级的代码变成可交付的产品。",
            BodyMd: """
            > 导读：项目结构、依赖管理、日志与配置、打包发布、Docker 化、CI 流水线，把脚本级的代码变成可交付的产品。
            
            ![客栈小剧场 · 工程化与交付](course/python/16-engineering.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            一个 Python 项目在三个月后还能被别人接手，靠的不是代码写得巧，而是环境能复现、依赖能锁定、检查能自动跑。这一章讲怎么把这三件事做好。
            
            ## 从 uv 开始
            
            `uv` 是目前最快、最省心的 Python 项目管理工具：一个二进制搞定安装解释器、创建虚拟环境、装依赖、锁版本、跑脚本。
            
            ```bash
            # macOS / Linux
            curl -LsSf https://astral.sh/uv/install.sh | sh
            # Windows (PowerShell)
            powershell -Command "irm https://astral.sh/uv/install.ps1 | iex"
            # 或用 pipx
            pipx install uv
            ```
            
            ```bash
            uv python install 3.14          # 安装解释器（不需要系统里已有 Python）
            uv python pin 3.14             # 写进 .python-version
            uv init my-app                 # 新建项目（生成 pyproject.toml）
            uv venv                        # 创建 .venv
            uv add httpx pydantic          # 加运行时依赖
            uv add --dev pytest ruff mypy  # 加开发依赖
            uv remove httpx                # 移除依赖
            uv sync                        # 按 uv.lock 精确同步环境
            uv run python main.py          # 在项目环境里执行
            uv run pytest -q
            uv lock --upgrade              # 升级依赖并重写锁文件
            ```
            
            ::: tip uv 的两个关键点
            `uv run` 会自动创建/同步环境，不需要先手动 activate；`uv.lock` 必须提交到 Git，它保证了所有人装出完全一致的依赖树。
            :::
            
            ## pyproject.toml
            
            现代项目的唯一配置入口，取代了 `setup.py`、`setup.cfg`、`requirements.txt` 的分散配置。
            
            ```toml
            [project]
            name = "my-app"
            version = "0.1.0"
            description = "A small service"
            readme = "README.md"
            requires-python = ">=3.11"
            dependencies = [
                "httpx>=0.27",
                "pydantic>=2.7,<3",
                "sqlalchemy>=2.0",
            ]
            
            [project.optional-dependencies]
            dev = ["pytest>=8", "pytest-cov", "ruff", "mypy"]
            
            [project.scripts]
            my-app = "my_app.cli:main"          # 安装后得到 my-app 命令
            
            [build-system]
            requires = ["hatchling"]
            build-backend = "hatchling.build"
            
            [tool.ruff]
            line-length = 88
            target-version = "py311"
            
            [tool.ruff.lint]
            select = ["E", "F", "I", "UP", "B", "SIM"]
            
            [tool.mypy]
            python_version = "3.11"
            strict = true
            
            [tool.pytest.ini_options]
            testpaths = ["tests"]
            addopts = "-q --strict-markers"
            ```
            
            | 字段 | 作用 |
            | --- | --- |
            | `dependencies` | 运行时依赖，带版本约束 |
            | `optional-dependencies` | 分组依赖，如 `dev`、`docs`、`gpu` |
            | `project.scripts` | 暴露命令行入口 |
            | `requires-python` | 声明支持的最低版本，工具据此检查语法 |
            | `build-system` | 打包后端（hatchling / setuptools / poetry） |
            
            ::: note 版本约束写法
            `>=1.2` 表示最低版本；`>=1.2,<2` 表示不跨大版本；`==1.2.3` 是精确锁定（只在应用里用，库不要这样写）。库应尽量放宽下界、不设上界，把锁定交给应用方的锁文件。
            :::
            
            ## 虚拟环境
            
            虚拟环境是一个独立目录，里面有自己的 `site-packages`，让不同项目的依赖互不干扰。
            
            ```bash
            python -m venv .venv            # 创建
            source .venv/bin/activate       # Linux/macOS 激活
            .venv\Scripts\activate          # Windows 激活
            deactivate                      # 退出
            python -m pip install -r requirements.txt
            ```
            
            ::: warn 别把依赖装进全局环境
            系统 Python 的 `site-packages` 一旦被污染，很难还原，还可能破坏系统自带的工具。任何项目都应该有自己的环境，这就是 PEP 668 在多数发行版上禁止全局 `pip install` 的原因。
            :::
            
            ## 项目结构
            
            ```text
            my-app/
            ├── pyproject.toml
            ├── uv.lock
            ├── README.md
            ├── .python-version
            ├── src/
            │   └── my_app/
            │       ├── __init__.py
            │       ├── cli.py
            │       ├── config.py
            │       ├── models.py
            │       ├── services/
            │       │   ├── __init__.py
            │       │   └── orders.py
            │       └── py.typed            # 声明本包带类型注解
            ├── tests/
            │   ├── conftest.py
            │   └── test_orders.py
            └── deploy/
                └── Dockerfile
            ```
            
            ::: key src 布局的好处
            源码放进 `src/`，可以避免「当前目录被当成可导入包」造成的假阳性——你没安装自己的包时，测试会因为导入失败而暴露，而不是从本地目录偷到一份旧代码。
            :::
            
            ## 日志
            
            用标准库 `logging` 而不是 `print`：有级别、有结构、可输出到文件、可按模块过滤。
            
            ```python
            import logging.config
            
            LOGGING = {
                "version": 1,
                "disable_existing_loggers": False,
                "formatters": {
                    "std": {
                        "format": "%(asctime)s %(levelname)s "
                                  "%(name)s %(message)s",
                        "datefmt": "%Y-%m-%d %H:%M:%S",
                    }
                },
                "handlers": {
                    "console": {
                        "class": "logging.StreamHandler",
                        "formatter": "std",
                    },
                    "file": {
                        "class": "logging.handlers.RotatingFileHandler",
                        "filename": "app.log",
                        "maxBytes": 10_000_000,
                        "backupCount": 5,
                        "formatter": "std",
                    },
                },
                "root": {"level": "INFO", "handlers": ["console", "file"]},
            }
            
            logging.config.dictConfig(LOGGING)
            log = logging.getLogger(__name__)
            log.info("service started", extra={"port": 8000})
            ```
            
            | 级别 | 用途 |
            | --- | --- |
            | `DEBUG` | 开发细节，线上关闭 |
            | `INFO` | 关键流程节点 |
            | `WARNING` | 可恢复的异常情况 |
            | `ERROR` | 功能失败但进程还活着 |
            | `CRITICAL` | 进程无法继续 |
            
            ::: warn 热点代码不要写 f-string 拼日志
            `log.debug(f"{big}")` 即使级别不够也会先格式化。用 `log.debug("%s", big)`，参数只在需要输出时才求值。
            :::
            
            ## 配置管理
            
            配置和代码分离：敏感信息放环境变量，默认值写在代码里。
            
            ```python
            from functools import lru_cache
            from pydantic_settings import BaseSettings, SettingsConfigDict
            
            
            class Settings(BaseSettings):
                model_config = SettingsConfigDict(
                    env_file=".env", env_prefix="APP_", extra="ignore"
                )
            
                debug: bool = False
                database_url: str = "sqlite:///local.db"
                redis_url: str = "redis://localhost:6379/0"
                workers: int = 4
                secret_key: str = ""
            
            
            @lru_cache
            def get_settings() -> Settings:
                return Settings()
            ```
            
            ```python
            APP_DEBUG=true
            APP_DATABASE_URL=postgresql://user:pass@localhost/app
            APP_SECRET_KEY=change-me
            ```
            
            ## Docker 部署
            
            ```dockerfile
            FROM python:3.14-slim AS base
            ENV PYTHONDONTWRITEBYTECODE=1 \
                PYTHONUNBUFFERED=1 \
                UV_COMPILE_BYTECODE=1
            
            # uv 单独拷贝进来
            COPY --from=ghcr.io/astral-sh/uv:latest /uv /bin/uv
            WORKDIR /app
            
            # 先只拷依赖描述，利用层缓存
            COPY pyproject.toml uv.lock ./
            RUN uv sync --frozen --no-dev --no-install-project
            
            COPY src ./src
            RUN uv sync --frozen --no-dev
            
            CMD ["uv", "run", "--no-sync", "python", "-m", "my_app"]
            ```
            
            ```text
            .venv/
            __pycache__/
            *.pyc
            .git/
            tests/
            .env
            ```
            
            ::: tip 镜像瘦身三招
            用 `-slim` 基础镜像；先装依赖再拷源码，改代码不触发重装；多阶段构建，把 uv 和构建缓存留在 builder 阶段。
            :::
            
            ## CI
            
            ```yaml
            name: CI
            on: [push, pull_request]
            jobs:
              test:
                runs-on: ubuntu-latest
                steps:
                  - uses: actions/checkout@v4
                  - uses: astral-sh/setup-uv@v3
                    with:
                      enable-cache: true
                  - run: uv python install
                  - run: uv sync --frozen
                  - run: uv run ruff check .
                  - run: uv run ruff format --check .
                  - run: uv run mypy src
                  - run: uv run pytest --cov=my_app --cov-fail-under=80
            ```
            
            ## 发布到 PyPI
            
            ```bash
            uv build                       # 生成 dist/*.whl 和 *.tar.gz
            uv run twine check dist/*
            uv publish                     # 需要 TWINE_USERNAME/__token__
            ```
            
            ::: note 库和应用的差别
            **应用**（要部署的东西）锁死版本、`uv.lock` 入库；**库**（给别人 import 的东西）只声明宽松的版本范围，绝不锁依赖，且必须写 `py.typed` 携带类型信息。
            :::
            
            ## 小结
            
            - `uv` 一个工具覆盖解释器安装、环境、依赖、锁文件、执行，新项目优先用它。
            - `pyproject.toml` 是唯一的配置入口，依赖、脚本入口、工具配置都放这里。
            - `uv.lock` 必须提交；应用的依赖锁死，库只声明范围。
            - 每个项目独立虚拟环境，绝不往全局 `site-packages` 装东西。
            - 用 `src/` 布局，避免本地目录冒充已安装的包。
            - 日志用 `logging` 的惰性格式化，热点路径不要拼 f-string。
            - 配置用 `pydantic-settings` 从环境变量读，密钥不进代码、不进 Git。
            - Docker 先拷依赖描述再拷源码，CI 里用 `--frozen` 保证可复现。
            
            ## 本关速查
            - 源码放进 src/，可以避免「当前目录被当成可导入包」造成的假阳性——你没安装自己的包时，测试会因为导入失败而暴露，而不是从本地目录偷到一份旧代码。
            
            > 本关改编自《Python 学习手册》第 16 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            import tomllib
            
            config = tomllib.loads(
                '[project]\n'
                'name = "hongji-inn"\n'
                'version = "0.8.0"\n'
                'requires-python = ">=3.12"\n'
            )
            print(config["project"]["name"], config["project"]["version"])
            print(config["project"]["requires-python"])
            """,
            DemoExpected: """
            hongji-inn 0.8.0
            >=3.12
            """,
            DemoSource: "fallback",
            Diagram: null,
            Sources:
            [
                new("https://packaging.python.org/zh-cn/latest/", "Python 打包用户指南", "事实核对"),
                new("https://docs.astral.sh/uv/guides/projects/", "uv：项目管理", "讲法参考"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 17,
            Key: "python/17-stdlib-tour",
            Title: "标准库全景",
            Summary: "按用途梳理内置标准库：文件与路径、文本与编码、时间与并发、网络与进程、数据与序列化，附常用函数速查。",
            BodyMd: """
            > 导读：按用途梳理内置标准库：文件与路径、文本与编码、时间与并发、网络与进程、数据与序列化，附常用函数速查。
            
            ![客栈小剧场 · 标准库全景](course/python/17-stdlib-tour.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            这一章按「什么时候用什么」组织标准库。不求列表全，只求遇到问题时能想起该翻哪个模块。
            
            ## 一切从这里开始
            
            | 模块 | 什么时候用 |
            | --- | --- |
            | `sys` | 解释器信息、`argv`、`exit`、`path` |
            | `os` | 环境变量、进程、文件系统底层操作 |
            | `pathlib` | 一切路径操作，**优先于 `os.path`** |
            | `shutil` | 复制/移动/删除目录树、磁盘空间 |
            | `glob` | 按模式找文件 |
            | `tempfile` | 临时文件与目录 |
            
            ```python
            from pathlib import Path
            
            root = Path("data")
            for p in root.rglob("*.csv"):        # 递归匹配
                print(p.name, p.stat().st_size)
            
            out = root / "out" / "report.txt"    # 用 / 拼路径
            out.parent.mkdir(parents=True, exist_ok=True)
            out.write_text("hello", encoding="utf-8")
            print(out.read_text(encoding="utf-8"))
            print(out.with_suffix(".json"))      # data/out/report.json
            print(Path.cwd(), Path.home())
            ```
            
            ::: key pathlib 为什么更好
            `Path` 是对象而非字符串，拼接、取父目录、改后缀、读写、递归都内置；跨平台自动处理分隔符，也不会像 `os.path.join` 那样被绝对路径静默覆盖。
            :::
            
            ## 数据结构
            
            ```python
            from collections import Counter, defaultdict, deque, namedtuple
            
            words = "the quick brown the fox the".split()
            print(Counter(words).most_common(2))     # [('the', 3), ('quick', 1)]
            
            buckets = defaultdict(list)
            for name in ["ann", "bob", "alex"]:
                buckets[name[0]].append(name)
            print(dict(buckets))                      # {'a': ['ann', 'alex'], ...}
            
            dq = deque([1, 2, 3], maxlen=3)
            dq.appendleft(0)                          # 自动丢弃最右元素
            print(list(dq))                           # [0, 1, 2]
            
            Point = namedtuple("Point", "x y")
            print(Point(1, 2).x)
            ```
            
            | 类型 | 解决什么 |
            | --- | --- |
            | `Counter` | 计数、Top N |
            | `defaultdict` | 免去判断 key 是否存在 |
            | `deque` | 两端 O(1) 进出的队列 |
            | `namedtuple` | 轻量不可变记录（需要默认值用 `dataclass`） |
            | `OrderedDict` | 需要 `move_to_end` 时 |
            | `ChainMap` | 多级配置合并查找 |
            
            ## 迭代工具
            
            ```python
            import itertools as it
            from functools import lru_cache, partial, reduce
            
            print(list(it.islice(it.count(10), 3)))         # [10, 11, 12]
            print(list(it.chain([1, 2], [3])))              # [1, 2, 3]
            print(list(it.pairwise([1, 2, 3])))             # [(1, 2), (2, 3)]
            print(list(it.batched(range(7), 3)))            # [(0,1,2),(3,4,5),(6,)]
            
            rows = [("a", 1), ("a", 2), ("b", 9)]
            for key, group in it.groupby(rows, key=lambda r: r[0]):
                print(key, list(group))                     # 需先按 key 排序
            
            @lru_cache(maxsize=None)
            def fib(n: int) -> int:
                return n if n < 2 else fib(n - 1) + fib(n - 2)
            
            add10 = partial(lambda a, b: a + b, 10)
            print(add10(5), reduce(lambda a, b: a * b, [1, 2, 3, 4]))
            ```
            
            ::: warn groupby 只分组相邻元素
            `itertools.groupby` 不会像 SQL 那样全局聚合，输入没按 key 排好序就会得到多个同名分组。先 `sorted(..., key=...)`。
            :::
            
            ## 文本与格式
            
            | 模块 | 用途 |
            | --- | --- |
            | `re` | 正则匹配、替换、命名分组 |
            | `string` | `Template` 安全替换、字符集常量 |
            | `textwrap` | 折行、缩短、缩进 |
            | `difflib` | 文本差异对比 |
            | `unicodedata` | 字符规范化、判断字符类别 |
            
            ```python
            import re
            
            log = "2024-05-01 12:00:03 ERROR user=ann code=500"
            m = re.search(r"(?P<level>\w+) user=(?P<user>\w+)", log)
            if m:
                print(m["level"], m["user"])          # ERROR ann
            
            pattern = re.compile(r"\d+")              # 循环里先编译
            print(pattern.sub("#", "a1b22"))          # a#b#
            ```
            
            ## 时间
            
            ```python
            from datetime import datetime, timedelta, timezone
            from zoneinfo import ZoneInfo
            
            now = datetime.now(ZoneInfo("Asia/Shanghai"))
            print(now.isoformat(timespec="seconds"))
            
            utc = now.astimezone(timezone.utc)
            print((utc + timedelta(hours=8)).date())
            
            # 解析 ISO 字符串
            print(datetime.fromisoformat("2024-05-01T12:00:00+08:00"))
            ```
            
            ::: tip 时间处理的铁律
            **存储和传输一律用 UTC 带时区的时间**，只在展示时转本地时区；不要用 `datetime.utcnow()`（返回 naive 时间，3.12 起已弃用），用 `datetime.now(timezone.utc)`。
            :::
            
            ## 序列化与文件格式
            
            | 模块 | 内容 |
            | --- | --- |
            | `json` | JSON 读写 |
            | `csv` | 表格读写 |
            | `configparser` | ini 文件 |
            | `tomllib` | 读 TOML（3.11+，只读） |
            | `pickle` | Python 对象序列化（**不要解析不可信数据**） |
            | `sqlite3` | 内置数据库 |
            | `zipfile` / `tarfile` | 压缩包 |
            | `struct` | 二进制打包 |
            
            ```python
            import csv, json
            from pathlib import Path
            
            data = {"users": [{"name": "ann", "age": 30}]}
            Path("out.json").write_text(
                json.dumps(data, ensure_ascii=False, indent=2), encoding="utf-8"
            )
            
            with open("out.csv", "w", newline="", encoding="utf-8") as f:
                writer = csv.DictWriter(f, fieldnames=["name", "age"])
                writer.writeheader()
                writer.writerows(data["users"])
            
            with open("out.csv", newline="", encoding="utf-8") as f:
                print(list(csv.DictReader(f)))
            ```
            
            ::: danger pickle 是代码执行入口
            `pickle.loads` 可以执行任意代码。只反序列化自己刚生成的数据；跨系统传输用 JSON / MessagePack / Protobuf。
            :::
            
            ## 系统与进程
            
            ```python
            import subprocess
            
            result = subprocess.run(
                ["git", "rev-parse", "--short", "HEAD"],
                capture_output=True, text=True, check=True,
            )
            print(result.stdout.strip())
            
            # 流式读输出
            proc = subprocess.Popen(
                ["ping", "-n", "2", "127.0.0.1"],
                stdout=subprocess.PIPE, text=True,
            )
            for line in proc.stdout:
                print(line, end="")
            ```
            
            | 模块 | 用途 |
            | --- | --- |
            | `subprocess` | 调用外部命令 |
            | `argparse` | 命令行参数解析 |
            | `shlex` | 安全地拆分/拼接命令行字符串 |
            | `platform` | 平台信息 |
            | `signal` | 信号处理 |
            | `atexit` | 退出前清理 |
            
            ::: note 什么时候不用 subprocess
            需要复杂交互、伪终端或大量管道时，`pexpect` 或 `plumbum` 更好用；只是拿一次输出就 `subprocess.run(..., check=True)`。
            :::
            
            ## 并发
            
            | 模块 | 场景 |
            | --- | --- |
            | `threading` | I/O 密集、需要共享状态 |
            | `queue` | 线程间安全传数据 |
            | `multiprocessing` | CPU 密集、绕过 GIL |
            | `concurrent.futures` | 线程/进程池的统一接口 |
            | `asyncio` | 高并发 I/O、网络服务 |
            
            ```python
            from concurrent.futures import ThreadPoolExecutor
            import asyncio
            
            
            def fetch(url: str) -> str:
                return f"done:{url}"
            
            
            with ThreadPoolExecutor(max_workers=4) as pool:
                print(list(pool.map(fetch, ["a", "b", "c"])))
            
            
            async def main() -> None:
                async def work(i: int) -> int:
                    await asyncio.sleep(0.1)
                    return i
            
                async with asyncio.TaskGroup() as tg:
                    tasks = [tg.create_task(work(i)) for i in range(3)]
                print([t.result() for t in tasks])
            
            
            asyncio.run(main())
            ```
            
            ## 其它常用
            
            | 模块 | 用途 |
            | --- | --- |
            | `functools` | `cache` / `partial` / `reduce` / `singledispatch` |
            | `operator` | `itemgetter` / `attrgetter` 作排序 key |
            | `contextlib` | `contextmanager` / `suppress` / `ExitStack` |
            | `dataclasses` | 数据类与 `field` / `asdict` |
            | `enum` | 枚举 |
            | `typing` | 类型注解 |
            | `abc` | 抽象基类 |
            | `uuid` | UUID |
            | `hashlib` / `hmac` / `secrets` | 摘要与安全随机 |
            | `base64` | 编码转换 |
            | `random` | 随机数（**不要用于安全场景**） |
            | `statistics` | 基础统计 |
            | `decimal` | 精确十进制运算（金额） |
            | `fractions` | 分数 |
            | `heapq` / `bisect` | 堆、有序插入 |
            | `copy` | 浅/深拷贝 |
            | `pprint` | 美化打印 |
            | `traceback` | 异常栈处理 |
            | `unittest.mock` | 打桩 |
            | `logging` | 日志 |
            | `warnings` | 废弃警告 |
            | `webbrowser` / `urllib.parse` | URL 处理 |
            
            ```python
            import heapq
            from contextlib import contextmanager, suppress
            from operator import itemgetter
            
            print(heapq.nlargest(2, [5, 1, 9, 3]))          # [9, 5]
            
            people = [{"n": "b", "a": 2}, {"n": "a", "a": 3}]
            print(sorted(people, key=itemgetter("a")))      # 比 lambda 快
            
            with suppress(FileNotFoundError):
                open("may-not-exist.txt").close()
            
            
            @contextmanager
            def tag(name: str):
                print(f"<{name}>")
                yield
                print(f"</{name}>")
            
            
            with tag("div"):
                print("body")
            ```
            
            ## 小结
            
            - 路径操作统一用 `pathlib`，递归、读写、拼接都比 `os.path` 清楚。
            - `Counter`、`defaultdict`、`deque` 能消灭一大半手写样板代码。
            - `itertools.groupby` 要求先排序，`itertools.batched`（3.12+）能直接分块。
            - 时间一律 UTC + 时区，不要用 `utcnow()`。
            - `pickle` 只处理自己生成的数据，跨系统传输用 JSON。
            - 调外部命令用 `subprocess.run(..., check=True)`，不要拼字符串。
            - 线程池、进程池、`asyncio` 按 I/O 与 CPU 的性质选，别混着用。
            - 抽空把标准库模块列表翻一遍，很多「第三方包」其实标准库早就有。
            
            ## 本关速查
            - Path 是对象而非字符串，拼接、取父目录、改后缀、读写、递归都内置；跨平台自动处理分隔符，也不会像 os.path.join 那样被绝对路径静默覆盖。
            
            > 本关改编自《Python 学习手册》第 17 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            from pathlib import Path
            
            root = Path("data")
            out = root / "out" / "report.txt"
            out.parent.mkdir(parents=True, exist_ok=True)
            out.write_text("hello", encoding="utf-8")
            print(out.read_text(encoding="utf-8"))
            print(out.with_suffix(".json").as_posix())
            """,
            DemoExpected: """
            hello
            data/out/report.json
            """,
            DemoSource: "override:path-free",
            Diagram: null,
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/library/index.html", "Python 标准库索引", "事实核对"),
                new("https://docs.python.org/zh-cn/3/howto/", "Python HOWTO", "讲法参考"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 18,
            Key: "python/18-pitfalls",
            Title: "经典陷阱与最佳实践",
            Summary: "可变默认参数、浅拷贝、闭包延迟绑定、迭代中修改集合、is 与 ==、整数缓存、循环引用与性能陷阱，每条给出正确写法。",
            BodyMd: """
            > 导读：可变默认参数、浅拷贝、闭包延迟绑定、迭代中修改集合、is 与 ==、整数缓存、循环引用与性能陷阱，每条给出正确写法。
            
            ![客栈小剧场 · 经典陷阱与最佳实践](course/python/18-pitfalls.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            新手写的 Python 大多能跑，但一上量、一并发、一进生产就出事。这一章把最常见的表现、原因和改法列清楚。
            
            ## 可变默认参数
            
            ```python
            def add_item(item, items=[]):
                items.append(item)
                return items
            
            
            print(add_item("a"))   # ['a']
            print(add_item("b"))   # ['a', 'b']，不是 ['b']
            ```
            
            默认参数只在函数定义时求值一次，列表被所有调用共享。正确写法：
            
            ```python
            def add_item(item, items=None):
                if items is None:
                    items = []
                items.append(item)
                return items
            ```
            
            ::: warn 同样的坑还有别的形式
            `def f(x, cache={})`、`def f(x, log=logging.getLogger())`、`def f(x, t=datetime.now())` 都是定义时求值。前者共享状态，后两者拿到的是导入时刻的固定值。
            :::
            
            ## 浅拷贝不是深拷贝
            
            ```python
            import copy
            
            a = [[1, 2], [3, 4]]
            b = a[:]          # 或 list(a)、copy.copy(a)
            b[0].append(99)
            print(a[0])       # [1, 2, 99] 内层仍共享
            
            c = copy.deepcopy(a)
            c[0].append(7)
            print(a[0])       # [1, 2, 99] 互不影响
            ```
            
            | 操作 | 层级 |
            | --- | --- |
            | `b = a` | 不复制，同一个对象 |
            | `a[:]` / `list(a)` / `dict(a)` / `copy.copy` | 只复制第一层 |
            | `copy.deepcopy(a)` | 递归复制所有层级 |
            
            ## 闭包延迟绑定
            
            ```python
            funcs = [lambda: i for i in range(3)]
            print([f() for f in funcs])    # [2, 2, 2]
            
            funcs = [lambda i=i: i for i in range(3)]
            print([f() for f in funcs])    # [0, 1, 2]
            ```
            
            闭包捕获的是变量而非值，调用时才去查当前值，循环结束时 `i` 都是 2。用默认参数或用 `functools.partial` 提前绑定。
            
            ## 遍历时修改容器
            
            ```python
            nums = [1, 2, 3, 4, 5]
            for n in nums:
                if n % 2:
                    nums.remove(n)
            print(nums)                   # [2, 4] 看着对？换个数据就错
            
            nums = [1, 2, 3]
            for n in nums:
                if n == 1:
                    nums.append(9)        # 可能无限循环
            ```
            
            删除用推导式重建，或遍历副本：
            
            ```python
            nums = [n for n in nums if n % 2 == 0]
            for n in nums[:]:
                if n % 2:
                    nums.remove(n)
            ```
            
            ## `is` 与 `==`
            
            ```python
            a = 256
            b = 256
            print(a is b)          # True 小整数缓存
            
            c = 257
            d = 257
            print(c is d)          # 交互式里可能 False
            
            x = "hello"
            y = "hello"
            print(x is y)          # 依赖驻留，不要依赖
            
            print([] == [])        # True
            print([] is [])        # False
            ```
            
            判断 `None`、`True`、`False`、哨兵对象用 `is`；其余一律 `==`。
            
            ## 整数与小对象缓存
            
            CPython 缓存 -5 到 256 的整数、单字符字符串、`None`/`True`/`False`。这解释了 `a is b` 的诡异结果，也意味着**不能把 `is` 当值比较**，更不能依赖缓存范围写逻辑。
            
            ## 字符串拼接
            
            ```python
            # 慢：每轮新建字符串
            s = ""
            for part in parts:
                s += part
            
            # 快：一次性合并
            s = "".join(parts)
            ```
            
            ::: tip 什么情况 `+` 没事
            两个字符串拼一次是 O(n)，完全没问题；只有**循环里**累加才是 O(n²)。CPython 对纯 `+=` 有优化，但一旦有其他引用介入就可能失效，不如直接写 `join`。
            :::
            
            ## 可变对象作字典 key
            
            ```python
            d = {}
            d[[1, 2]] = "x"          # TypeError: unhashable type: 'list'
            d[(1, 2)] = "x"          # 可以：元组不可变
            ```
            
            自定义类默认按 `id` 哈希，想要按值哈希要同时实现 `__hash__` 与 `__eq__`；`@dataclass(frozen=True)` 自动生成。
            
            ## 除零与浮点比较
            
            ```python
            print(0.1 + 0.2 == 0.3)              # False
            print(abs((0.1 + 0.2) - 0.3) < 1e-9)  # True
            print(round(2.675, 2))               # 2.67，二进制表示所致
            
            from decimal import Decimal
            print(Decimal("0.1") + Decimal("0.2"))  # 0.3
            ```
            
            金额用 `Decimal`，浮点比较用 `math.isclose`。
            
            ## 异常处理
            
            ```python
            # 1. 裸 except 吞掉一切
            try:
                risky()
            except:                      # 连 Ctrl+C 都吃
                pass
            
            # 2. 捕获过宽
            try:
                data = json.loads(text)
            except Exception:            # 编程错误也被掩盖
                data = {}
            
            # 3. 丢上下文
            try:
                load()
            except ValueError:
                raise RuntimeError("失败")   # 原始栈信息丢失，用 from e
            ```
            
            正确的形式：
            
            ```python
            try:
                data = json.loads(text)
            except json.JSONDecodeError as e:
                log.warning("bad payload: %s", e)
                raise ConfigError("配置解析失败") from e
            ```
            
            ## 资源与文件
            
            ```python
            # 没有 with，异常时句柄泄漏
            f = open("a.txt")
            data = f.read()
            f.close()
            
            # 正确
            with open("a.txt", encoding="utf-8") as f:
                data = f.read()
            ```
            
            ::: warn 永远显式 `encoding="utf-8"`
            不写 `encoding` 会使用平台默认编码，Windows 上是 GBK，Linux 上是 UTF-8，同一份代码在两台机器上行为不同。
            :::
            
            ## 导入相关
            
            | 现象 | 原因 |
            | --- | --- |
            | 脚本跑得通，`import` 就报错 | 用文件名当模块，相对导入失效 |
            | 同名模块遮蔽标准库 | 文件叫 `json.py`、`random.py` |
            | 改了代码不生效 | `__pycache__` 或已加载的旧模块 |
            | 循环导入 | A 导入 B，B 导入 A |
            
            ```python
            def main() -> None:
                ...
            
            
            if __name__ == "__main__":   # 只有直接运行才执行
                main()
            ```
            
            ## 性能相关
            
            ```python
            # 1. list 做成员判断：O(n)
            if x in big_list: ...
            
            # 2. 循环里拼接/查库
            for row in rows:
                user = db.query_one(row["uid"])   # N+1
            
            # 3. 重复计算属性
            for _ in range(1000):
                value = obj.heavy_property
            
            # 4. 该用内置却手写循环
            total = sum(x for x in data)          # 比手写 for 快
            ```
            
            ::: note 先测量再优化
            用 `timeit`、`cProfile`、`pyinstrument` 找到真正的热点。凭直觉优化，十有八九优化的是不重要的 3%。速度优化永远先看算法复杂度，再看常数。
            :::
            
            ## 小结
            
            - 默认参数用 `None` 哨兵，绝不用可变对象。
            - 浅拷贝只复制一层，嵌套结构要 `deepcopy` 或改用不可变数据。
            - 闭包捕获变量而非值，循环里用默认参数绑定。
            - 遍历容器时不要增删，重建或遍历副本。
            - 值比较用 `==`，只有 `None`/`True`/`False`/哨兵用 `is`。
            - 循环里用 `"".join`，不要 `+=` 累加字符串。
            - 文件一律用 `with`，并显式指定 UTF-8 编码。
            - `except Exception` 起步，保留 `from e`，热点代码先测量再优化。
            
            ## 本关速查
            - 可变默认参数
            - 浅拷贝不是深拷贝
            - 闭包延迟绑定
            - 遍历时修改容器
            
            > 本关改编自《Python 学习手册》第 18 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            def add_item(item, items=[]):
                items.append(item)
                return items
            
            
            print(add_item("a"))   # ['a']
            print(add_item("b"))   # ['a', 'b']，不是 ['b']
            """,
            DemoExpected: """
            ['a']
            ['a', 'b']
            """,
            DemoSource: "auto:block1",
            Diagram: null,
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/faq/programming.html", "Python 编程 FAQ", "讲法参考"),
                new("https://docs.python.org/zh-cn/3/tutorial/controlflow.html#default-argument-values", "默认参数陷阱（官方）", "事实核对"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 19,
            Key: "python/19-internals",
            Title: "CPython 内部机制",
            Summary: "字节码与 dis、编译与解释流程、小整数缓存与字符串驻留、属性查找与描述符协议、元类，理解这些才解释得清「为什么」。",
            BodyMd: """
            > 导读：字节码与 dis、编译与解释流程、小整数缓存与字符串驻留、属性查找与描述符协议、元类，理解这些才解释得清「为什么」。
            
            ![客栈小剧场 · CPython 内部机制](course/python/19-internals.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            写 Python 久了会遇到一类问题：为什么这个属性这么慢、为什么元类能改类、为什么 `import` 有副作用。答案在解释器内部。这一章挑最实用的部分讲。
            
            ## 从源码到执行
            
            ```text
            source.py
              │ 编译
              ▼
            code object（字节码 + 常量 + 变量表）
              │ 虚拟机逐条执行
              ▼
            结果
            ```
            
            CPython 的执行分三步：**词法/语法分析**生成 AST，**编译**成 code object，**CEval 循环**解释执行字节码。`import` 时会生成 `.pyc` 缓存字节码，避免每次重新编译。
            
            ```python
            import dis
            
            def add(a: int, b: int) -> int:
                return a + b
            
            dis.dis(add)
            print(add.__code__.co_code)
            print(add.__code__.co_consts)     # 常量池
            print(add.__code__.co_names)      # 全局名字
            ```
            
            ```text
              2           0 RESUME                   0
                          2 LOAD_FAST                0 (a)
                          4 LOAD_FAST                1 (b)
                          6 BINARY_OP                0 (+)
                         10 RETURN_VALUE
            ```
            
            | 指令 | 含义 |
            | --- | --- |
            | `LOAD_FAST` | 读局部变量（最快，数组下标） |
            | `LOAD_GLOBAL` | 读全局变量（字典查找） |
            | `LOAD_ATTR` | 读属性（走 `__getattribute__`） |
            | `LOAD_DEREF` | 读闭包变量 |
            | `CALL` | 函数调用 |
            | `BINARY_OP` | 3.11+ 合并后的算术运算 |
            
            ::: key 为什么局部变量快
            局部变量存在数组里，按下标取；全局变量要查字典，属性还要经过描述符协议。所以把热点循环里反复用的全局名/属性赋给局部变量，能明显提速。
            :::
            
            ```python
            import time
            
            data = list(range(10_000_000))
            LIMIT = 5_000_000
            
            
            def slow() -> int:
                return sum(x for x in data if x < LIMIT)
            
            
            def fast() -> int:
                d, lim = data, LIMIT          # 提升为局部变量
                return sum(x for x in d if x < lim)
            ```
            
            ## `.pyc` 与编译缓存
            
            字节码缓存在 `__pycache__/module.cpython-314.pyc`，文件头部记录了魔数、源码 mtime 与大小。源码改动后 mtime 变化，缓存失效并重新编译。
            
            ```bash
            python -c "import mymod; print(mymod.__cached__)"
            find . -name "__pycache__" -type d -exec rm -rf {} +
            python -X importtime -c "import json"   # 看导入耗时
            ```
            
            ::: note 魔数不匹配会重新编译
            不同 Python 版本的字节码不兼容，`.pyc` 头部魔数不同就会自动失效重编，所以升级解释器后第一次启动会慢一点。
            :::
            
            ## 对象内存布局
            
            每个 Python 对象都有引用计数和类型指针。
            
            ```python
            import sys
            
            print(sys.getsizeof(0))        # 28
            print(sys.getsizeof(1))        # 28
            print(sys.getsizeof(10**30))   # 40，大整数多一档
            print(sys.getsizeof("a"))      # 50
            print(sys.getsizeof([]))       # 56，空列表
            print(sys.getsizeof([1, 2]))   # 72，多出的指针
            print(sys.getsizeof(object())) # 16
            ```
            
            | 结构 | 大致开销 |
            | --- | --- |
            | `int`（小） | 28 字节 |
            | `float` | 24 字节 |
            | `str`（空） | 49 字节起 |
            | `list` | 56 字节 + 每元素 8 字节指针 |
            | `dict` | 64 字节 + 每项约 100 字节 |
            | `tuple` | 40 + 8n |
            
            ::: tip `__slots__` 省内存
            普通实例用 `__dict__` 存属性，开销很大。定义 `__slots__` 后实例改用固定偏移，单个实例能省几十字节，适合百万级对象。
            :::
            
            ## 小整数缓存与字符串驻留
            
            ```python
            a = 256
            b = 256
            print(a is b)                 # True，缓存在 -5..256
            
            x = 257
            y = 257
            print(x is y)                 # 交互式常为 False
            
            s1 = "hello"
            s2 = "hello"
            print(s1 is s2)               # True，编译期驻留
            
            s3 = "".join(["hel", "lo"])
            print(s3 is s1)               # 通常 False
            
            import sys
            print(sys.intern("hello") is s1)   # True
            ```
            
            驻留规则：标识符样的短字符串、编译期常量会被复用；运行时拼出来的字符串不会。`sys.intern` 可手动驻留，用于大量重复字符串（如解析日志的字段名）省内存。
            
            ## 引用计数与分代 GC
            
            ```python
            import gc, sys
            
            obj = []
            print(sys.getrefcount(obj))    # 参数本身也计数，所以是 2
            
            print(gc.get_threshold())      # (700, 10, 10)
            gc.disable()
            
            class Node:
                def __init__(self):
                    self.ref = None
            
            a, b = Node(), Node()
            a.ref = b
            b.ref = a
            del a, b
            print(gc.collect())            # 回收被循环引用的对象数
            ```
            
            | 机制 | 触发条件 | 负责什么 |
            | --- | --- | --- |
            | 引用计数 | 计数归零立即 | 绝大多数对象 |
            | 分代 GC | 分配次数超过阈值 | 循环引用 |
            | `gc.collect()` | 手动 | 立即清理 |
            
            三代结构：新对象进第 0 代，熬过一次回收就晋升。第 0 代回收最频繁，第 2 代最慢也最少。含 `__del__` 的对象在 3.4 之前无法被循环回收，现在已修复。
            
            ::: warn 别在热点路径禁用 GC
            `gc.disable()` 能减少卡顿，但循环引用会持续泄漏。真要禁用，得自己保证不产生循环引用，并在合适时机手动 `gc.collect()`。
            :::
            
            ## 描述符协议
            
            属性访问的底层机制。类属性实现了 `__get__` / `__set__` / `__delete__` 就成为描述符。
            
            ```python
            class Validated:
                def __set_name__(self, owner, name):
                    self.name = "_" + name
            
                def __get__(self, obj, objtype=None):
                    if obj is None:
                        return self
                    return getattr(obj, self.name)
            
                def __set__(self, obj, value):
                    if value < 0:
                        raise ValueError(f"{self.name} 必须非负")
                    setattr(obj, self.name, value)
            
            
            class Product:
                price = Validated()
            
                def __init__(self, price: float):
                    self.price = price
            
            
            p = Product(9.9)
            print(p.price)          # 9.9
            p.price = -1            # ValueError
            ```
            
            | 类型 | 实现 | 例子 |
            | --- | --- | --- |
            | 数据描述符 | 有 `__set__` | `property`、`Validated` |
            | 非数据描述符 | 只有 `__get__` | 函数、`classmethod` |
            | 查找优先级 | 数据描述符 > 实例 `__dict__` > 非数据描述符 > `__getattr__` | — |
            
            ::: note 方法是怎么绑定的
            函数是**非数据**描述符，`obj.method` 时 `__get__` 返回一个绑定了 `self` 的 `method` 对象。这就是「方法会自动带 self」的机制。
            :::
            
            ## 属性查找与 `__dict__`
            
            ```python
            class Meta(type):
                def __call__(cls, *args, **kwargs):
                    print("实例化被拦截:", cls.__name__)
                    return super().__call__(*args, **kwargs)
            
            
            class User(metaclass=Meta):
                kind = "person"
            
                def __init__(self, name: str):
                    self.name = name
            
            
            u = User("ann")
            print(u.__dict__)        # {'name': 'ann'}
            print(User.__dict__.keys())
            print(type(User))        # <class 'Meta'>，类的类型是元类
            ```
            
            ::: warn 元类要克制
            元类在导入期执行「魔法」，调试成本高。需要生成方法、校验字段时优先用 `__init_subclass__`、`__set_name__` 或装饰器，这些比元类好理解得多。
            :::
            
            ## MRO 与 super
            
            ```python
            class A:
                def hi(self) -> str:
                    return "A"
            
            
            class B(A):
                def hi(self) -> str:
                    return "B->" + super().hi()
            
            
            class C(A):
                def hi(self) -> str:
                    return "C->" + super().hi()
            
            
            class D(B, C):
                def hi(self) -> str:
                    return "D->" + super().hi()
            
            
            print(D().hi())                 # D->B->C->A
            print([c.__name__ for c in D.__mro__])   # ['D', 'B', 'C', 'A', 'object']
            ```
            
            C3 线性化保证：子类在父类前、声明顺序在前的优先、单调。`super()` 走的是 MRO 里的下一个类而不是父类，所以协作式继承里每一层都写 `super()` 才能真正串起来。
            
            ## 3.14 的运行时变化
            
            | 变化 | 影响 |
            | --- | --- |
            | free-threaded 构建正式支持（PEP 779） | 无 GIL 的多线程可用，但单线程略慢 |
            | 实验性 JIT（PEP 744 后续） | 官方构建可启用，收益仍在观察 |
            | 注解延迟求值（PEP 649） | 注解在执行到定义时才求值，`from __future__ import annotations` 不再必要 |
            | 新的交互式 shell | 支持语法高亮、多行编辑 |
            
            ```python
            import sys
            
            print(sys.version)
            print(sys.implementation.name)
            print(getattr(sys, "_is_gil_enabled", lambda: True)())
            print(sys.flags.optimize)      # -O 时为 1
            ```
            
            ## 小结
            
            - 执行链是「编译成 code object → 虚拟机执行字节码」，`.pyc` 只是缓存。
            - `LOAD_FAST` 比 `LOAD_GLOBAL` 快得多，热点循环把全局名提到局部。
            - `__slots__` 能省下海量小对象的内存。
            - 小整数缓存与字符串驻留只影响身份，值和身份永远不要混用。
            - 引用计数负责绝大多数回收，分代 GC 只处理循环引用。
            - 描述符是属性访问的底层协议，函数本身也是描述符。
            - 元类优先能用 `__init_subclass__` 就别用。
            - 3.14 的 free-threaded 构建和延迟注解会逐步改变性能与写法习惯。
            
            ## 本关速查
            - 局部变量存在数组里，按下标取；全局变量要查字典，属性还要经过描述符协议。
            
            > 本关改编自《Python 学习手册》第 19 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            import dis
            
            def add(a: int, b: int) -> int:
                return a + b
            
            dis.dis(add)
            print(add.__code__.co_code)
            print(add.__code__.co_consts)     # 常量池
            print(add.__code__.co_names)      # 全局名字
            """,
            DemoExpected: """
              3           0 RESUME                   0
            
              4           2 LOAD_FAST                0 (a)
                          4 LOAD_FAST                1 (b)
                          6 BINARY_OP                0 (+)
                         10 RETURN_VALUE
            b'\x97\x00|\x00|\x01z\x00\x00\x00S\x00'
            (None,)
            ()
            """,
            DemoSource: "auto:block2",
            Diagram: null,
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/library/dis.html", "Python：dis 字节码", "事实核对"),
                new("https://devguide.python.org/internals/", "CPython 开发者指南：内部机制", "讲法参考"),
            ]),
        new(
            Lang: "python",
            ChapterId: "py",
            Prefix: "py",
            Index: 20,
            Key: "python/20-summary",
            Title: "避坑、面试与速查",
            Summary: "20 个高频坑、精选面试题和一页纸速查表，用来查漏补缺和面试前快速回顾。",
            BodyMd: """
            > 导读：20 个高频坑、精选面试题和一页纸速查表，用来查漏补缺和面试前快速回顾。
            
            ![客栈小剧场 · 避坑、面试与速查](course/python/20-summary.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            这一章是查漏补缺用的。前半部分是真实项目里反复出现的问题，中间是面试常问的问题，最后一页是速查表。
            
            ## 20 个高频坑
            
            ### 语言基础
            
            **1. 可变默认参数。** `def add(item, items=[])` 的默认列表在所有调用间共享。用 `None` 作哨兵再新建。
            
            **2. 浅拷贝以为深拷贝。** `b = a[:]` 或 `dict(a)` 只复制第一层，嵌套的列表仍共享。需要深拷贝用 `copy.deepcopy`。
            
            **3. 用 `is` 比较值。** `is` 比较的是身份，字符串和整数有小对象缓存，小范围看起来对、大范围就错。值比较用 `==`，只有 `None` 用 `is`。
            
            **4. 默认参数在定义时求值。** `def f(x, t=datetime.now())` 的时间是导入时的，不是调用时的。改用 `None` 哨兵。
            
            **5. 循环里修改列表。** `for x in lst: lst.remove(x)` 会跳元素。遍历副本 `for x in lst[:]`，或构造新列表。
            
            ### 常见语义
            
            **6. 闭包延迟绑定。** 循环里创建 lambda 都捕获了同一个变量，调用时全是最后的值。用默认参数绑定 `lambda i=i: i`。
            
            **7. `x += y` 对列表是原地修改。** 元组里放列表时 `t[0] += [1]` 会抛异常但列表已被改，这是真实的坑。
            
            **8. 整数缓存陷阱。** `a = 256; b = 256; a is b` 为真，`257` 开始就不一定。不要依赖这个行为。
            
            **9. 字符串拼接用 `+`。** 循环里 `s += piece` 在旧版本是 O(n²)，用 `"".join(parts)`。
            
            **10. 可变对象作字典 key。** 列表不能作 key（不可哈希），要转元组。
            
            ### 异常与资源
            
            **11. 裸 `except:`。** 连 `KeyboardInterrupt`、`SystemExit` 都吞掉，排查困难。至少 `except Exception:`。
            
            **12. 异常处理粗暴。** `except Exception as e: raise` 会丢失上下文，裸 `except:` 更糟。用 `raise ... from e` 保留原始信息。
            
            **13. 忘记关闭文件。** 不用 `with` 打开文件，异常时句柄泄漏。一律用 `with`。
            
            **14. `finally` 里 `return`。** 会吞掉异常并覆盖返回值，行为极难推理。
            
            ### 并发与性能
            
            **15. 用多线程加速 CPU 计算。** GIL 下没有收益。用多进程或换成 C 扩展。
            
            **16. 在 `async def` 里调用阻塞代码。** 整个事件循环被卡住。用异步库或 `asyncio.to_thread`。
            
            **17. 在循环里查数据库。** N+1 查询。批量查询或预加载（ORM 的 `selectinload`）。
            
            **18. 用 `list` 做成员判断。** `if x in big_list` 是 O(n)，百万级数据用 `set` 或 `dict`。
            
            ### 工程
            
            **19. 用 `pip install` 污染全局环境。** 不同项目依赖互相覆盖。每个项目一个虚拟环境（venv/uv）。
            
            **20. 把密钥写进代码。** 提交到 Git 后泄露。用环境变量或 `.env`（并加入 `.gitignore`）。
            
            ::: tip 怎么避免这些坑
            靠工具：ruff 能抓一部分、mypy 抓类型问题、pytest 抓行为问题、`-W error` 让警告变错误。把检查放进 CI，比背清单有效。
            :::
            
            ## 面试题
            
            ### 基础
            
            **Q：Python 是解释型语言吗？**
            
            Python 代码先编译成字节码，再由 CPython 的虚拟机解释执行；严格说是「编译 + 解释」的混合模式，PyPy 等实现还会做 JIT。
            
            **Q：列表与元组的区别？**
            
            列表可变、开销略大，不能作字典 key；元组不可变、开销更小，可以作为字典 key 或集合元素，也常用来表示固定结构。
            
            **Q：`==` 和 `is` 的区别？**
            
            `==` 比较值（可以自定义 `__eq__`），`is` 比较对象身份（内存地址）。判断 `None` 用 `is None`。
            
            **Q：深拷贝与浅拷贝？**
            
            浅拷贝只复制第一层容器，内部对象仍共享引用；深拷贝递归复制所有层级。用 `copy.copy` / `copy.deepcopy`。
            
            **Q：Python 的参数传递是值传递还是引用传递？**
            
            都不是，叫「对象引用传递」：函数拿到的是对象的引用，修改可变对象会影响外部，重新赋值只改本地名字。
            
            **Q：`*args` 和 `**kwargs` 是什么？**
            
            `*args` 收集多余的位置参数为元组，`**kwargs` 收集多余的关键字参数为字典。调用时也可以用 `*` / `**` 展开。
            
            ### 面向对象与类型
            
            **Q：`@staticmethod`、`@classmethod`、普通方法的区别？**
            
            普通方法第一个参数是实例 `self`；`classmethod` 第一个参数是类 `cls`，常用于工厂方法；`staticmethod` 不接收隐式参数，就是一个挂在类命名空间里的普通函数。
            
            **Q：什么是魔术方法？举例。**
            
            以双下划线包裹的方法，让对象支持 Python 的语法：`__init__`、`__str__`、`__eq__`、`__len__`、`__iter__`、`__call__`、`__enter__` 等。
            
            **Q：`__new__` 和 `__init__` 的区别？**
            
            `__new__` 创建实例（返回对象），`__init__` 初始化已创建的实例。不可变类型或单例/元类场景常改写 `__new__`。
            
            **Q：`__getattr__` 与 `__getattribute__`？**
            
            `__getattribute__` 对**所有**属性访问生效，容易写出死循环；`__getattr__` 只在常规查找失败时调用，是更安全的兜底方式。
            
            **Q：什么是 MRO？**
            
            方法解析顺序，Python 用 C3 线性化算法计算多重继承的查找顺序，可用 `Cls.__mro__` 查看。
            
            **Q：描述符协议是什么？**
            
            实现 `__get__`/`__set__`/`__delete__` 的类可控制属性的读写，`property`、`staticmethod`、`classmethod` 本质都是描述符。
            
            ### 迭代与函数
            
            **Q：可迭代对象和迭代器的区别？**
            
            可迭代对象实现 `__iter__` 并能返回迭代器；迭代器同时实现 `__iter__` 与 `__next__`，有状态且只能遍历一次。
            
            **Q：生成器和列表推导式的区别？**
            
            列表推导式立即计算并占用内存；生成器表达式惰性求值，适合大数据或无限序列，但只能遍历一次。
            
            **Q：装饰器的原理？**
            
            装饰器是接收函数、返回新函数的高阶函数，`@deco` 等价于 `f = deco(f)`，实现依赖闭包；要用 `functools.wraps` 保留原函数元信息。
            
            **Q：闭包是什么？**
            
            函数与其引用的外层作用域变量组成的整体，即使外层函数已返回，变量依然被保存。
            
            ### 并发与内存
            
            **Q：GIL 是什么，影响是什么？**
            
            CPython 的全局解释器锁，保证同一时刻只有一个线程执行字节码。CPU 密集多线程不能并行；I/O 密集时线程会在等待时释放 GIL，仍有收益。
            
            **Q：如何绕过 GIL？**
            
            多进程（每个进程独立 GIL）、使用释放 GIL 的 C 扩展（NumPy 等）、异步 IO、或使用 3.14 起的 free-threaded 构建。
            
            **Q：Python 的垃圾回收机制？**
            
            以引用计数为主，对象计数归零立即回收；另有分代垃圾回收处理循环引用。
            
            **Q：循环引用怎么处理？**
            
            分代 GC 会周期性检测并回收。可临时用 `gc.collect()`，或从设计上避免循环引用（如用 `weakref`）。
            
            **Q：浅拷贝与深拷贝在真实项目里的典型坑？**
            
            配置字典复制后修改嵌套值，影响全局配置。用深拷贝或不可变数据结构（`MappingProxyType`、冻结的 dataclass）。
            
            ## 速查表
            
            ### 内置函数
            
            | 函数 | 用途 |
            | --- | --- |
            | `len` / `range` / `enumerate` / `zip` | 遍历 |
            | `sorted` / `reversed` / `min` / `max` / `sum` | 聚合排序 |
            | `any` / `all` | 条件聚合 |
            | `map` / `filter` | 函数式（优先用推导式） |
            | `isinstance` / `type` | 类型判断 |
            | `id` / `hash` | 身份与哈希 |
            | `open` / `print` / `input` | IO |
            | `getattr` / `setattr` / `hasattr` | 动态属性 |
            | `property` / `staticmethod` / `classmethod` | 装饰器 |
            
            ### 常用标准库
            
            | 模块 | 用途 |
            | --- | --- |
            | `collections` | Counter / defaultdict / deque / namedtuple |
            | `itertools` | chain / islice / groupby / product |
            | `functools` | lru_cache / partial / reduce |
            | `pathlib` | 路径操作 |
            | `json` / `csv` | 序列化 |
            | `datetime` / `zoneinfo` | 时间与时区 |
            | `re` | 正则 |
            | `subprocess` | 调用外部程序 |
            | `threading` / `multiprocessing` / `asyncio` | 并发 |
            | `typing` | 类型注解 |
            
            ### 依赖与工具
            
            | 工具 | 用途 |
            | --- | --- |
            | `uv` | 安装 Python、创建环境、装依赖、锁版本 |
            | `ruff` | 格式化 + lint |
            | `mypy` / `pyright` | 类型检查 |
            | `pytest` | 测试 |
            | `loguru` / `rich` | 日志与终端美化 |
            | `pydantic` | 数据校验 |
            | `requests` / `httpx` | HTTP 客户端 |
            | `FastAPI` / `Flask` | Web 框架 |
            | `NumPy` / `pandas` / `Polars` | 数据处理 |
            
            ### 常用命令
            
            ```bash
            uv init my-app
            uv add httpx pydantic
            uv run python main.py
            uv run pytest -q
            uv sync
            ruff check --fix .
            ruff format .
            ```
            
            ## 写在最后
            
            Python 的知识点看着多，其实围绕一条主线：**对象模型决定语义，GIL 与内存决定性能，生态决定能做什么**。
            
            如果你能独立完成下面这件事，这本手册的内容就算真正掌握了：
            
            > 用 Python 写一个带类型注解、单元测试、日志与配置管理的小服务，用 httpx 并发请求外部接口、用 pydantic 校验数据、用 pytest 覆盖关键路径，并部署成 Docker 镜像。
            
            从第 1 章读到这里，你已经有了全部素材。剩下的就是动手。
            
            ## 本关速查
            - 20 个高频坑
            - 面试题
            - 速查表
            - 写在最后
            
            > 本关改编自《Python 学习手册》第 20 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            from collections import Counter
            from itertools import islice
            
            words = ["茶", "面", "茶", "饼", "面", "茶"]
            print(Counter(words).most_common(2))
            print(list(islice(range(10), 2, 8, 3)))
            print(f"{3.14159:.2f}", f"{255:#04x}")
            """,
            DemoExpected: """
            [('茶', 3), ('面', 2)]
            [2, 5]
            3.14 0xff
            """,
            DemoSource: "fallback",
            Diagram: null,
            Sources:
            [
                new("https://docs.python.org/zh-cn/3/glossary.html", "Python 术语表", "事实核对"),
                new("https://docs.python.org/zh-cn/3/tutorial/index.html", "Python 官方教程", "讲法参考"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 1,
            Key: "javascript/01-overview",
            Title: "认识 JavaScript",
            Summary: "从浏览器脚本到全栈语言：语言特性、运行环境（浏览器 / Node / Bun / Deno）、ES 版本与提案流程、TypeScript 的关系，以及一条能走通的学习路线。",
            BodyMd: """
            > 导读：从浏览器脚本到全栈语言：语言特性、运行环境（浏览器 / Node / Bun / Deno）、ES 版本与提案流程、TypeScript 的关系，以及一条能走通的学习路线。
            
            ![客栈小剧场 · 认识 JavaScript](course/javascript/01-overview.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            JavaScript 用了三十年，从「给网页加点交互」的小脚本变成了全栈语言：浏览器里跑、服务器上跑、桌面和移动端也在跑。这一章讲清楚它是什么、在哪跑、这十几年发生了什么变化，以及该怎么学。
            
            ## 语言的三个身份
            
            同一个语言标准（ECMAScript）落在不同环境里，能做的事情完全不同。
            
            | 环境 | 运行时 | 有什么 | 没有什么 |
            | --- | --- | --- | --- |
            | 浏览器 | V8、SpiderMonkey 等 | DOM、事件、fetch | 文件读写、TCP |
            | Node.js | V8 + libuv | fs、http、npm 生态 | DOM、`window` |
            | Deno / Bun | V8 / JSCore | 上两者 + 内置 TS | 生态成熟度不一 |
            | 小程序 | 各家引擎 | 宿主注入的 API | 标准浏览器 API |
            
            所以「`document` 未定义」「`require` 未定义」这类报错，本质上是在错误的环境里用了不存在的 API。
            
            ```js
            const isBrowser = typeof window !== "undefined";
            const isNode = typeof process !== "undefined"
              && process.versions?.node != null;
            
            // 只在浏览器里访问 DOM
            if (isBrowser) {
              document.title = "ready";
            }
            ```
            
            ::: tip 为什么用 `typeof` 判断而不是 `window.x`
            直接写 `window` 在 Node 里会抛 `ReferenceError`（变量根本没有声明），而 `typeof 未声明变量` 是唯一不会抛错的写法。判断 Node 时用 `process.versions.node` 而不是 `process`，因为打包器可能注入同名的 polyfill。
            :::
            
            ## 语言的核心特征
            
            JavaScript 的几个设计决定，解释了它大部分「怪」的地方。
            
            **单线程 + 事件循环。** 主线程只有一个调用栈，异步靠事件循环调度。这带来简明的并发模型，也带来「一个长任务卡住整个页面」的问题。
            
            **原型继承。** 对象直接从另一个对象继承，`class` 只是语法糖，底层仍是原型链。所以 `instanceof` 会失效、运行时改原型能生效。
            
            **函数是一等公民。** 函数可以赋值、传参、返回，这撑起了回调、闭包、高阶函数、以及 Promise 的一切写法。
            
            **动态类型 + 自动转换。** `"1" + 1` 得到 `"11"`，`"1" - 1` 得到 `0`。灵活，也是绝大多数 bug 的来源——这就是 `===` 和 TypeScript 存在的理由。
            
            **垃圾回收。** 不需要手动释放，但闭包、事件监听、定时器忘记清理照样泄漏。
            
            ## 版本：从 ES5 到 ES2025
            
            ```text
            ES5    2009  strict mode、JSON、Array 高阶方法、defineProperty
            ES6    2015  let/const、箭头函数、class、Promise、模块、解构、Set/Map
            ES2016       includes、**
            ES2017       async/await、Object.values/entries
            ES2018       异步迭代、对象展开、正则命名分组
            ES2019       flat、Object.fromEntries、可选 catch 绑定
            ES2020       可选链 ?.、空值合并 ??、BigInt、动态 import
            ES2021       逻辑赋值、replaceAll、Promise.any、数字分隔符
            ES2022       顶层 await、class 私有字段、at()、Object.hasOwn
            ES2023       findLast、toSorted/toReversed/with、Hashbang
            ES2024       Object.groupBy、Promise.withResolvers、正则 v 标志
            ES2025       Set 集合运算、迭代器辅助方法、正则转义、import 属性
            ```
            
            ::: note 提案流程有五个阶段
            Stage 0 设想 → Stage 1 提案 → Stage 2 草案 → Stage 3 候选（引擎开始实现，Babel/TS 可用了）→ Stage 4 完成，进入下一年规范。日常开发只依赖 Stage 3 及以上、且目标浏览器支持的特性；查兼容性用 caniuse 或 MDN 的 Baseline 标记。
            :::
            
            ## 现代 JS 的写法基准
            
            ES2015 之前的写法很多已经不该再用。下面是今天写新代码的默认选择。
            
            | 旧写法 | 现在怎么写 |
            | --- | --- |
            | `var x = 1` | `const` / `let` |
            | `.bind(this)` | 箭头函数 |
            | `+new Date()` | `Date.now()` |
            | `indexOf(x) > -1` | `includes(x)` |
            | `a && a.b && a.b.c` | `a?.b?.c` |
            | `x \|\| y` | `x ?? y` |
            | `Object.assign` | 展开语法 |
            | `arguments` | 剩余参数 |
            | 回调嵌套 | `async/await` |
            | `require()` | ESM `import` |
            
            ```js
            // ES5 时代
            var self = this;
            items.forEach(function (item) {
              if (item && item.active) {
                self.picked.push(item.id);
              }
            });
            
            // ES2015
            const picked = items
              .filter((item) => item && item.active)
              .map((item) => item.id);
            
            // 更安全：可选链 + 空值合并
            const pickedIds = items
              .filter((item) => item?.active)
              .map((item) => item.id ?? -1);
            ```
            
            ## 要不要用 TypeScript
            
            | 场景 | 建议 |
            | --- | --- |
            | 团队协作、中大型项目 | 用 TS，收益随规模线性增长 |
            | 公共库 / 开源包 | 用 TS，并发布类型声明 |
            | 一次性脚本、快速原型 | 纯 JS，但开 `// @ts-check` |
            | 遗留代码库 | 先开 `checkJs`，逐文件迁移 |
            
            TypeScript 是 JS 的超集：类型在编译期擦除，运行时还是纯 JS。它不改变运行时行为，也不能替代测试——类型描述的是「形状对不对」，不是「逻辑对不对」。第 15 章会完整展开。
            
            ## 适合与不适合
            
            | 场景 | 适合度 | 说明 |
            | --- | --- | --- |
            | Web 前端 | 极高 | 唯一选择 |
            | Node/Bun 后端服务 | 高 | 生态成熟，CPU 密集不擅长 |
            | 桌面应用 | 高 | Electron、Tauri |
            | 移动端跨平台 | 中高 | React Native、Capacitor（非原生性能） |
            | 小程序 | 高 | 各家都是 JS 系 DSL |
            | CLI 工具 | 中高 | Node/Bun 可打包成单文件 |
            | 科学计算 / 机器学习 | 中 | 有生态，但不如 Python |
            | 大型数值计算 | 低 | 用 WASM / 原生扩展 |
            | 系统底层 | 低 | 用 Rust / C++ |
            
            ::: warn 前端最大的坑不是语言
            新手学 JS 常常卡住，原因往往不是语法，而是**同时面对语言、框架、构建工具、浏览器 API、CSS 五套东西**。建议的顺序：先把语言本身（本手册 3–11 章）打牢，再学框架；否则框架报错时根本分不清是 JS 还是框架的问题。
            :::
            
            ## 学习路线
            
            ```text
            第 1 周  语法、类型、相等比较、数组方法 ────── 第 3-4 章
            第 2 周  函数、this、闭包、原型与 class ────── 第 5-6 章
            第 3 周  模块、DOM、事件、fetch ───────────── 第 7-8 章
            第 4 周  异步：事件循环、Promise、async ───── 第 9 章
            第 5 周  执行机制、Proxy、生成器、内存 ────── 第 10-11 章
            第 6 周  渲染性能、测试、工程化、TypeScript ─ 第 12-15 章
            第 7 周  Node 服务端、模式、存储与网络 ────── 第 16-18 章
            长期     坑与速查表，持续实践 ────────────── 第 19-20 章
            ```
            
            三条建议：
            
            1. **在控制台里验证每个结论。** 本书每段代码都可以直接在 DevTools Console 里跑一遍，特别是题目问「输出顺序是什么」的例子。
            2. **读懂报错，而不是猜。** `TypeError: Cannot read properties of undefined` 意味着某处返回值是 `undefined`，往上找那一层，而不是到处加 `?.`。
            3. **别急着学框架。** 把第 9 章的事件循环和第 10 章的原型机制看懂，React/Vue 的很多「魔法」都会变得平凡。
            
            ## 小结
            
            - JavaScript 的语言标准是 ECMAScript，浏览器、Node、Deno/Bun 是不同的运行环境，可用 API 不同。
            - 单线程加事件循环、原型继承、函数一等公民、动态类型、自动 GC，这五点解释了语言的大部分设计。
            - `const` / `let`、箭头函数、`includes`、`?.`、`??`、展开语法、`async/await` 已经是今天的默认写法。
            - ES 提案分五个阶段，日常只看 Stage 3 以上且浏览器实际支持的特性。
            - TypeScript 是编译期类型检查，不改变运行时，也不替代测试。
            - JS 适合前端、Node 服务、桌面与跨平台应用；不适合系统底层和重度数值计算。
            - 学习顺序要先打语言基础再学框架，否则排错时分不清是谁的问题。
            - 所有结论都应该在 DevTools 里跑一遍验证。
            
            ## 本关速查
            - 语言的三个身份
            - 语言的核心特征
            - 版本：从 ES5 到 ES2025
            - 现代 JS 的写法基准
            
            > 本关改编自《JavaScript 学习手册》第 01 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            const prices = [12, 18, 6, 30];
            const doubled = prices.map((p) => p * 2);
            console.log("JS", doubled.join(","));
            console.log("runtime", process.versions.node.split(".")[0]);
            """,
            DemoExpected: """
            JS 24,36,12,60
            runtime 26
            """,
            DemoSource: "fallback",
            Diagram: null,
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Guide", "MDN：JavaScript 指南", "讲法参考"),
                new("https://tc39.es/ecma262/", "ECMAScript 语言规范", "事实核对"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 2,
            Key: "javascript/02-environment",
            Title: "运行环境与工具链",
            Summary: "浏览器 DevTools、Node.js 与包管理器（npm/pnpm）、Vite 起步、ESLint 与 Prettier、TypeScript 编译、格式化与调试断点的完整流程。",
            BodyMd: """
            > 导读：浏览器 DevTools、Node.js 与包管理器（npm/pnpm）、Vite 起步、ESLint 与 Prettier、TypeScript 编译、格式化与调试断点的完整流程。
            
            ![客栈小剧场 · 运行环境与工具链](course/javascript/02-environment.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            写 JavaScript 的体验很大程度取决于环境：在浏览器里靠 DevTools，在 Node 里靠命令行工具。这一章把两条路都走一遍，目标是「装好、跑通、能调试、格式统一」。
            
            ## 浏览器：先打开 DevTools
            
            现代浏览器自带完整的开发和调试能力，这是学 JS 最方便的沙盒。
            
            | 面板 | 用途 |
            | --- | --- |
            | Elements | 看 DOM 结构、改样式、看盒模型 |
            | Console | 执行代码、看日志、`$0` 引用选中元素 |
            | Sources | 断点调试、看调用栈、给请求打条件断点 |
            | Network | 看请求、耗时、瀑布图、缓存命中 |
            | Performance | 录一段运行时，找长任务与重排 |
            | Memory | 堆快照、找内存泄漏 |
            | Application | localStorage、Cookie、Service Worker、缓存 |
            
            ```js
            // $0 是 Elements 面板里当前选中的元素
            $0.tagName;
            
            // 用 CSS 选择器快捷取元素
            $$("a.link").map((a) => a.href);
            
            // 复制对象到剪贴板（Chrome）
            copy(performance.getEntriesByType("resource"));
            
            // 以表格形式展示数组
            console.table([{ a: 1 }, { a: 2 }]);
            ```
            
            ::: tip Console 的超能力
            `console.table` 看数组、`console.time/timeEnd` 计时、`monitor(fn)` 监听函数调用、`getEventListeners(el)` 列出监听器、`debug(fn)` 在函数首行下断点。这些都不需要装任何东西。
            :::
            
            ## Node.js 安装与版本管理
            
            Node 每年发两个大版本，长期维护版（LTS）才是生产选择。多个项目要求不同版本时，用版本管理器切换。
            
            ```bash
            # 用 fnm（跨平台，快）
            fnm install --lts
            fnm use --lts
            
            # 或 nvm（macOS / Linux 常见）
            nvm install --lts
            nvm use --lts
            
            node -v          # 确认版本，建议 >= 20 LTS
            npm -v
            ```
            
            | 工具 | 平台 | 特点 |
            | --- | --- | --- |
            | `fnm` | 全平台 | Rust 写的，快，支持 `.nvmrc` / `.node-version` |
            | `nvm` | macOS / Linux | 老牌，脚本式 |
            | `nvm-windows` | Windows | 图形化 |
            | `volta` | 全平台 | 按项目自动切版本 |
            
            ::: warn 不要用系统包管理器装 Node
            `apt install nodejs` 装到的往往是很旧的版本，还会和 nvm 抢 PATH。用版本管理器，或者用官方安装包。
            :::
            
            ## 包管理器：npm / pnpm / yarn / bun
            
            ```bash
            npm install                 pnpm install
            npm install lodash          pnpm add lodash
            npm i -D vitest             pnpm add -D vitest
            npm run dev                 pnpm dev
            npm test                    pnpm test
            npx vitest                  pnpm dlx vitest
            npm outdated                pnpm outdated
            ```
            
            | 包管理器 | 优点 | 适用 |
            | --- | --- | --- |
            | npm | 自带、兼容性最好 | 默认选择 |
            | pnpm | 硬链接省磁盘、安装快、依赖严格 | 多项目、monorepo |
            | yarn (berry) | Plug'n'Play | 已有生态 |
            | bun | 极快、内置 TS/测试/打包 | 追求速度、新项目 |
            
            ::: note lock 文件必须提交
            `package-lock.json` / `pnpm-lock.yaml` 记录了整棵依赖树的精确版本与哈希。提交它，`npm ci` 才能在 CI 里装出完全一致的环境；同项目里不要混用多个包管理器。
            :::
            
            ## 第一个 Vite 项目
            
            现代前端基本都走「构建工具 + 开发服务器」的路子，Vite 是目前的默认选项。
            
            ```bash
            npm create vite@latest my-app -- --template vanilla
            cd my-app
            npm install
            npm run dev        # 开发服务器，默认 http://localhost:5173
            npm run build      # 产出 dist/
            npm run preview    # 本地预览构建结果
            ```
            
            ```text
            my-app/
            ├── index.html          # 入口 HTML，引用 /src/main.js
            ├── package.json
            ├── vite.config.js
            ├── public/             # 原样拷贝的静态资源
            └── src/
                ├── main.js
                ├── style.css
                └── counter.js
            ```
            
            ::: tip 为什么不用 Live Server 就行
            直接开 `file://` 页面时，ESM 的 `import` 会被 CORS 拦住、`fetch` 读不了本地文件、模块路径也没有解析。哪怕不打包，开发时也要跑一个本地服务器——Vite 同时解决了这一点和热更新。
            :::
            
            ## ESLint 与 Prettier
            
            两个工具分工明确：ESLint 找**问题**（未定义变量、错误的写法），Prettier 统一**格式**（缩进、引号、换行）。
            
            ```bash
            npm i -D eslint @eslint/js prettier eslint-config-prettier
            npx eslint --init
            ```
            
            ```js
            import js from "@eslint/js";
            import prettier from "eslint-config-prettier";
            
            export default [
              js.configs.recommended,
              {
                languageOptions: {
                  ecmaVersion: "latest",
                  sourceType: "module",
                  globals: { window: "readonly", document: "readonly" },
                },
                rules: {
                  "no-unused-vars": ["warn", { argsIgnorePattern: "^_" }],
                  "no-console": "off",
                  eqeqeq: ["error", "smart"],
                  "prefer-const": "error",
                },
              },
              prettier,
            ];
            ```
            
            ```json
            {
              "semi": true,
              "singleQuote": false,
              "printWidth": 80,
              "trailingComma": "es5"
            }
            ```
            
            | 配置文件 | 作用 |
            | --- | --- |
            | `eslint.config.js` | ESLint 扁平配置（旧版是 `.eslintrc.*`） |
            | `.prettierrc.json` | Prettier 格式规则 |
            | `.editorconfig` | 缩进、换行符等编辑器级约定 |
            | `.gitignore` | 忽略 `node_modules`、`dist` |
            
            ::: warn 让 ESLint 不要管格式
            装了 Prettier 之后，ESLint 里那些缩进、分号、引号的规则全部关掉（`eslint-config-prettier` 就是干这个的）。两边同时管格式，一定会互相打架。
            :::
            
            ## 调试：断点比 console.log 强
            
            ```js
            // 1. 代码里写 debugger，运行时自动停下
            function buggy(n) {
              const half = n / 2;
              debugger;            // 打开 DevTools 时会停在这里
              return half * 2;
            }
            
            // 2. 条件断点：只在 n > 100 时停（在 Sources 面板设置）
            // 3. 日志断点：不暂停，只打印表达式
            
            // 4. Node 里用 --inspect 调试
            // node --inspect-brk app.js
            ```
            
            | 操作 | 快捷键（Chrome） |
            | --- | --- |
            | 继续 / 暂停 | F8 |
            | 单步跳过 | F10 |
            | 单步进入 | F11 |
            | 跳出 | Shift + F11 |
            | 在 Console 里用当前作用域变量 | 暂停时直接输入变量名 |
            
            ```bash
            node --inspect-brk app.js        # 断在首行，连 DevTools
            node --watch app.js              # 文件变化自动重启（Node 18.11+）
            node -e "console.log('hi')"      # 执行一行
            node --experimental-strip-types a.ts   # 直接跑 TS（Node 22.6+）
            ```
            
            ::: note 打包后的代码怎么调
            开发环境一般生成 sourcemap，DevTools 会把压缩代码映射回源码。生产环境要不要暴露 sourcemap 需要权衡：暴露便于定位线上错误，但也公开了源码，通常改为把 sourcemap 上传到监控平台而不随包发布。
            :::
            
            ## TypeScript 的最小配置
            
            ```bash
            npm i -D typescript
            npx tsc --init
            ```
            
            ```json
            {
              "compilerOptions": {
                "target": "ES2022",
                "module": "ESNext",
                "moduleResolution": "bundler",
                "strict": true,
                "noUncheckedIndexedAccess": true,
                "skipLibCheck": true,
                "noEmit": true,
                "types": ["node"]
              },
              "include": ["src"]
            }
            ```
            
            | 选项 | 建议值 | 说明 |
            | --- | --- | --- |
            | `strict` | `true` | 打开所有严格检查，新项目必须 |
            | `noUncheckedIndexedAccess` | `true` | 下标访问返回 `T \| undefined` |
            | `moduleResolution` | `bundler` | 配合 Vite / 现代打包器 |
            | `noEmit` | `true` | 只做类型检查，编译交给 Vite |
            | `skipLibCheck` | `true` | 跳过依赖包的类型检查，加快速度 |
            
            ::: tip 纯 JS 项目也能享受类型检查
            在文件头加 `// @ts-check`，或用 `jsconfig.json` 开 `checkJs: true`，就能在不迁移 TypeScript 的情况下获得大部分类型提示。JSDoc 注解 `@param`、`@returns` 会被识别。
            :::
            
            ## 小结
            
            - 浏览器 DevTools 是学 JS 最好的沙盒，Console、Sources、Network、Performance 四个面板要熟练。
            - Node 用版本管理器安装，生产跟 LTS 版本走。
            - npm 是默认包管理器，pnpm 省磁盘、依赖更严格；lock 文件必须提交。
            - Vite 提供开发服务器与热更新，`file://` 直接打开跑不了 ESM。
            - ESLint 管问题、Prettier 管格式，两者必须分工，否则规则会打架。
            - 断点加 `--watch` 比到处 `console.log` 高效得多；生产环境 sourcemap 要权衡暴露风险。
            - TypeScript 新项目应开 `strict`；纯 JS 项目用 `// @ts-check` 也能获得类型检查。
            - 环境装好、能调试、格式统一，再开始学语言本身，后面的坑会少一半。
            
            ## 本关速查
            - 浏览器：先打开 DevTools
            - Node.js 安装与版本管理
            - 包管理器：npm / pnpm / yarn / bun
            - 第一个 Vite 项目
            
            > 本关改编自《JavaScript 学习手册》第 02 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            console.log("node", typeof process.versions.node);
            console.log("require", typeof require);
            console.log("fetch", typeof fetch);
            """,
            DemoExpected: """
            node string
            require function
            fetch function
            """,
            DemoSource: "fallback",
            Diagram: null,
            Sources:
            [
                new("https://nodejs.org/zh-cn/learn/getting-started/introduction-to-nodejs", "Node.js：入门", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Learn_web_development/Getting_started/Environment_setup", "MDN：环境搭建", "事实核对"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 3,
            Key: "javascript/03-syntax",
            Title: "语法基元与类型",
            Summary: "变量声明（var/let/const 与 TDZ）、七种原始类型与对象、类型转换与相等比较（== 与 ===）、运算符、模板字符串与常见语法坑。",
            BodyMd: """
            > 导读：变量声明（var/let/const 与 TDZ）、七种原始类型与对象、类型转换与相等比较（== 与 ===）、运算符、模板字符串与常见语法坑。
            
            ![客栈小剧场 · 语法基元与类型](course/javascript/03-syntax.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            打开控制台敲下三行代码，得到的结果很值得玩味：
            
            ```js
            typeof null;          // 'object'，实现缺陷，兼容性约定
            [] == false;          // true
            '' == 0;              // true
            ```
            
            第一行是语言诞生初期留下的历史包袱，属于实现缺陷，被当作兼容性约定永久保留；后两行则是规范里写得清清楚楚、有严格推导步骤的规则。把这三条归为「JS 很怪」并不能解决问题，下一行代码照样会出错。真正有效的办法是搞清楚抽象相等比较的推导流程和 `typeof` 的判定逻辑，然后让脑子里对每个表达式都有确定的预期。本章沿声明、转换、比较、运算的顺序，把最底层的规则逐一拆开，它们也是函数、类、模块各章的公共底座。
            
            ## 七种原始类型与对象
            
            JavaScript 的运行时类型只有八种：七种原始类型，加上唯一的引用类型 `Object`。ES2020 加入 `BigInt` 后，原始类型列表最终定型。
            
            | 类型 | 字面量示例 | `typeof` 结果 | 说明 |
            | --- | --- | --- | --- |
            | `string` | `'abc'` 或 `` `abc` `` | `'string'` | 不可变，长度以 UTF-16 码元计 |
            | `number` | `42`、`1.5`、`0x1f` | `'number'` | 双精度浮点，无单独整型 |
            | `boolean` | `true` 或 `false` | `'boolean'` | 只有两个值 |
            | `undefined` | `undefined` | `'undefined'` | 变量已声明但没有值 |
            | `null` | `null` | `'object'` | 表示有意置空，见下文 |
            | `symbol` | `Symbol('id')` | `'symbol'` | 唯一且不可重复，常作属性键 |
            | `bigint` | `9007199254740993n` | `'bigint'` | 任意精度整数，不能混算 |
            | `Object` | `{}`、`[]`、函数、`Date` | `'object'` 或 `'function'` | 引用类型，可自由扩展 |
            
            原始类型的共同点是值不可变、按值比较、除 `null` 与 `undefined` 外都能自动装箱出临时对象。`'abc'.toUpperCase()` 能运行，是因为引擎临时把字符串包装成 `String` 对象、调用方法，随后丢弃该对象，原字符串一个字符都没变：
            
            ```js
            const s = 'abc';
            console.log(s.toUpperCase());        // 'ABC'
            console.log(s);                      // 'abc'，原始值不变
            console.log(new String('abc'));      // [String: 'abc']，包装对象
            console.log(typeof new String('a')); // 'object'，不是 'string'
            ```
            
            引用类型按引用比较，两个内容完全相同的对象也不是同一个值，判断内容相等必须自己写比较函数或借助深比较库。`number` 存在精度边界：安全整数上限是 2 的 53 次方减一，超过该范围的整数运算可能悄悄丢精度；需要精确大整数时用 `BigInt`，表示金额时用整数分单位。
            
            ::: warn 浮点数不是 JS 的锅
            `0.1 + 0.2` 的结果是 0.30000000000000004，原因是 IEEE 754 双精度无法精确表示 0.1。比较结果时用 `Math.abs(a - b) < 1e-10`，展示时交给 `toFixed` 或 `Intl.NumberFormat`，不要指望相等比较。
            :::
            
            ## typeof 与全部类型判定手段
            
            `typeof` 是最快的判定方式，但有两处不可靠：`typeof null` 返回 `'object'`；对未声明变量返回 `'undefined'` 而不抛错，这一特性反而适合做存在性检查。它也无法区分数组、`Date`、正则与普通对象，这些一律返回 `'object'`。`Object.prototype.toString` 返回形如 `[object Array]` 的标签，标签来自内部槽，不受对象自身属性改写影响，封装成工具函数即可覆盖绝大多数场景：
            
            ```js
            const toString = Object.prototype.toString;
            const getType = (v) => toString.call(v).slice(8, -1).toLowerCase();
            
            console.log(getType(null));         // 'null'
            console.log(getType([]));           // 'array'
            console.log(getType(new Date()));   // 'date'
            console.log(getType(/x/));          // 'regexp'
            console.log(getType(new Map()));    // 'map'
            console.log(getType(1n));           // 'bigint'
            ```
            
            数组有专门且更高效的 `Array.isArray()`，它能跨 realm 工作，而 `instanceof Array` 在 iframe 场景下会失效。`Number.isInteger`、`Number.isNaN`、`Number.isFinite` 是检测数值状态的正确入口，它们不做类型转换，比全局的 `isNaN` 与 `isFinite` 安全得多；`typeof` 对函数返回 `'function'`，也是判断可调用的标准方式。
            
            ::: tip `null` 的 typeof 为什么改不了
            早期实现用类型标签的低位识别原始值，`null` 对应的指针是全零，引擎因此把它当成对象。修正会让依赖 `typeof x === 'object'` 的旧代码集体出错，所以规范选择保留。代码里一律用 `x === null` 判定。
            :::
            
            ## var、let、const 与暂时性死区
            
            `var` 是函数作用域且带变量提升，`let` 与 `const` 是块级作用域且活在暂时性死区（TDZ）里。TDZ 指的是从块开始到声明语句执行之前的那段时间，此时访问该变量直接抛出 `ReferenceError`，而不是像 `var` 那样得到一个 `undefined`。这个设计让「先使用后声明」的代码立刻暴露问题。
            
            ```js
            try {
              console.log(value);   // 抛 ReferenceError，处于 TDZ
              let value = 1;
            } catch (e) {
              console.log(e.name);  // 'ReferenceError'
            }
            
            {
              console.log(typeof missing); // 同样抛错，不是 'undefined'
              const missing = 0;
            }
            console.log(typeof neverDeclared); // 'undefined'，未声明才安全
            ```
            
            `var` 允许同一作用域内重复声明，后一次静默覆盖前一次，这类 bug 极难排查；`let` 与 `const` 在语法分析阶段就报错。`const` 只约束绑定，不冻结对象内容。`switch` 的所有 `case` 共享一个块，在其中声明 `let` 必须加花括号。
            
            ```js
            const config = { debug: false };
            config.debug = true;          // 合法：改的是对象内容
            console.log(config.debug);    // true
            // config = {};               // TypeError: Assignment to constant
            
            let a = 10;
            {
              let a = 20;                 // 块内新变量，遮蔽外层
              console.log(a);             // 20
            }
            console.log(a);               // 10
            
            var counter = 0;
            // let counter = 1;           // SyntaxError: 同一作用域重复声明
            ```
            
            ## for 循环里的每次迭代绑定
            
            把异步回调放进 `for` 循环是经典陷阱。`var` 版本打印出一串相同的末值，`let` 版本则按预期输出 0、1、2：
            
            ```js
            for (var i = 0; i < 3; i++) {
              setTimeout(() => console.log('var:', i)); // 3 3 3
            }
            
            for (let j = 0; j < 3; j++) {
              setTimeout(() => console.log('let:', j)); // 0 1 2
            }
            ```
            
            原因在于规范为 `let` 声明的循环变量定义了「每轮迭代创建新的绑定」：进入新一轮时，引擎用上一轮结束时的值初始化一个新绑定，回调捕获的正是这一轮的那个绑定，效果等价于在循环体内部声明 `const`。`for...of` 与 `for...in` 同理，每次迭代都拿到新绑定，所以闭包写入数组时可以放心使用 `const`。`for...of` 遍历迭代器产生的值，`for...in` 遍历可枚举字符串属性名并包含继承链上的属性，两者不能混用；遍历数组下标请用 `for...of` 配 `entries()`，而不是 `for...in`。
            
            ## 类型转换：装箱、拆箱与 + 号
            
            显式转换只有三个终点：`Number`、`String`、`Boolean`。隐式转换则散落在比较、拼接、下标访问等位置，核心是规范里的 `ToPrimitive`：对象需要变成原始值时，先调用 `Symbol.toPrimitive`；没有就按「日期默认先字符串、其余默认先数字」的规则，依次尝试 `valueOf` 与 `toString`。
            
            ```js
            const price = {
              amount: 99,
              Symbol.toPrimitive {
                if (hint === 'number') return this.amount;
                if (hint === 'string') return `${this.amount} CNY`;
                return this.amount;            // default
              },
            };
            
            console.log(+price);        // 99，hint 为 number
            console.log(`${price}`);    // '99 CNY'，hint 为 string
            console.log(price + 1);     // 100，hint 为 default
            console.log([1, 2] + '');   // '1,2'，数组 toString 用逗号连接
            ```
            
            `+` 的规则只有一条：任意一侧经 `ToPrimitive` 得到字符串，就做字符串拼接；否则两边转数字相加。因此 `'5' - 1` 得到 4，`'5' + 1` 得到 `'51'`，`1 + true` 得到 2，而 `[1, 2] + [3]` 得到 `'1,23'`。`-`、`*`、`/`、`%` 只做数值运算，没有歧义。
            
            `parseInt` 与 `Number` 的区别常被面试问到。`Number` 要求整个字符串都是合法数字，首尾空白会被忽略，空串变 0；`parseInt` 从左往右尽可能多地读入数字，遇到非法字符就停，并且应当明确传入十进制基数。
            
            ```js
            Number('12px');      // NaN
            parseInt('12px');    // 12
            Number('');          // 0
            parseInt('');        // NaN
            Number(' 0x10 ');    // 16
            Number(null);        // 0
            Number(undefined);   // NaN
            String([1, [2, 3]]); // '1,2,3'
            Boolean([]);         // true，所有对象都是真值
            parseFloat('12.5kg'); // 12.5
            ```
            
            ## 假值表与相等比较
            
            只有 8 个值是假值：`false`、`0`、`-0`、`0n`、`''`、`null`、`undefined`、`NaN`。其余一切，包括空数组、空对象、空函数、字符串 `'0'` 与 `'false'`，都是真值。这张短表解释了为什么 `if ([])` 恒为真，判断数组非空要看 `arr.length`。
            
            | 表达式 | 结果 | 原因 |
            | --- | --- | --- |
            | `[] == false` | `true` | 布尔先转 0，数组经 `toString` 得空串再转 0 |
            | `'' == 0` | `true` | 字符串与数字比较，空串转 0 |
            | `null == undefined` | `true` | 规范专门规定二者抽象相等 |
            | `null == 0` | `false` | `null` 只等于 `undefined` 和自身 |
            | `NaN == NaN` | `false` | `NaN` 不等于任何值，含自身 |
            | `'1' == 1` | `true` | 字符串转数字后比较 |
            | `[] == {}` | `false` | 前者转空串，后者转 `[object Object]` |
            | `Object.is(NaN, NaN)` | `true` | 同值相等，专治 `NaN` |
            | `Object.is(0, -0)` | `false` | 同值相等能区分正负零 |
            
            `==` 的推导顺序是：类型相同就直接比较；一侧是 `null` 而另一侧是 `undefined` 时返回 `true`；布尔或字符串与数字比较时先把前者转成数字；一侧是对象、另一侧是原始值时，先做 `ToPrimitive` 再递归比较。`===` 则跳过全部转换，类型不同立即返回 `false`。
            
            `Object.is` 是「同值相等」，只有两点不同于 `===`：`Object.is(NaN, NaN)` 为 `true`，`Object.is(0, -0)` 为 `false`。框架用它判断状态是否真的变化，因为对 `NaN` 用 `===` 会一直认为「没变」，导致渲染不更新。
            
            ::: key 日常规则
            默认一律写 `===`；唯一值得用 `==` 的情况是 `x == null`，一次排除 `null` 与 `undefined`。浮点比较、`NaN` 比较、正负零敏感场景，改用 `Object.is` 或容差比较。
            :::
            
            ## 运算符：空值合并、可选链与逻辑赋值
            
            ES2020 之后，处理「可能为空」的代码不必层层嵌套。`??` 只在左侧为 `null` 或 `undefined` 时取右侧值，不像 `||` 那样把 `0`、`''`、`false` 也当成缺失；`?.` 遇到 `null` 或 `undefined` 就短路返回 `undefined`，不继续访问后面的属性。
            
            ```js
            const input = { user: { name: 'Lee', score: 0 } };
            
            console.log(input.user?.name);        // 'Lee'
            console.log(input.missing?.x.y);      // undefined，短路，不报错
            console.log(input.user?.score ?? 60); // 0，不是 60
            console.log(input.user?.score || 60); // 60，0 被当成假值
            
            const opts = { retries: 0, host: undefined, debug: false };
            opts.retries ??= 3;                   // 保留 0
            opts.host ??= 'localhost';
            opts.debug ||= true;                  // false 是假值，会被覆盖
            console.log(opts);                    // retries: 0, host, debug: true
            ```
            
            `??` 与 `?.` 不能和 `||`、`&&` 不加括号地混写，规范要求显式加括号，否则语法错误，这个限制逼着人写清意图。`&&=` 只在左值为真值时赋值，`||=` 与之相反，`??=` 只在左值为空时赋值，三者的取舍就是「什么算缺失」。
            
            `in` 判断属性是否存在于对象及其原型链上，`delete` 删除自有属性并返回布尔值，对数组下标使用只会留下空洞，`length` 不变。`instanceof` 检测右侧构造函数的 `prototype` 是否出现在左侧对象的原型链上，跨 realm 时会失效。逗号运算符依次求值每个操作数并返回最后一个，最普遍的用法在 `for` 头部更新多个变量。
            
            ```js
            const obj = { a: 1, hidden: undefined };
            console.log('a' in obj);            // true
            console.log('hidden' in obj);       // true，存在即为真
            console.log(delete obj.a);          // true
            console.log('a' in obj);            // false
            
            let x = 1;
            const y = (x += 1, x * 3);
            console.log(y);                     // 6，返回最后一个表达式的值
            
            class Point {}
            const p = new Point();
            console.log(p instanceof Point);    // true
            console.log(p instanceof Object);   // true，原型链上都有
            ```
            
            ## 模板字符串与标签模板
            
            模板字符串除了插值，还有两个常被忽略的能力：标签函数与原生多行文本。标签函数的第一个参数是字符串片段组成的数组，后面是各个插值；片段数组带着 `raw` 属性，保留反斜杠的原始写法，因此拼接 SQL、CSS-in-JS 样式与 i18n 翻译时可以安全地处理转义。
            
            ```js
            function highlight(strings, ...values) {
              return strings.reduce((out, str, i) => {
                const v = i < values.length ? `<b>${values[i]}</b>` : '';
                return out + str + v;
              }, '');
            }
            
            const name = 'Ada';
            console.log(highlight`Hi ${name}, ${3} items`);
            // 'Hi <b>Ada</b>, <b>3</b> items'
            
            const path = String.raw`C:\Users\dev\app.js`;
            console.log(path);              // C:\Users\dev\app.js，反斜杠保留
            console.log(`line1\nline2`);    // 换行生效
            ```
            
            `String.raw` 是内置标签模板：普通模板里的 `\n` 是换行符，`` String.raw`\n` `` 得到的却是两个字符。写正则模板、Windows 路径、LaTeX 片段时，它能省去成串的转义。模板插值会触发 `toString`，与前面的 `price` 例子走的是同一套转换机制；嵌套模板超过两层就该先算出中间变量，否则可读性急剧下降。
            
            ## 数值类型的新补丁
            
            ES2020+ 补了一批实用 API。`BigInt` 字面量以 `n` 结尾，`1n + 1` 会抛 `TypeError`，必须显式写成 `1n + 1n`；`Number.isSafeInteger` 用来守住精度边界；数字分隔符只用于字面量，不影响字符串解析。
            
            ```js
            console.log(0.1 + 0.2);                     // 0.30000000000000004
            console.log((0.1 + 0.2).toFixed(2));        // '0.30'，注意是字符串
            console.log(Number.isInteger(3.0));         // true
            console.log(Number.isSafeInteger(2 ** 53)); // false
            
            const big = 9007199254740993n;
            console.log(big + 1n);                      // 9007199254740994n
            console.log(Number(big) === 9007199254740992); // true，转换丢精度
            console.log(Number('1_000') + 0);           // NaN，分隔符不属于字符串
            ```
            
            输入校验最可靠的方向是先 `trim`，再 `Number`，最后用 `Number.isFinite` 拦截 `NaN` 与无穷大。字符串侧的新方法包括支持负索引的 `at()`、取代正则 `g` 标志的 `replaceAll()`、用于对齐的 `padStart` 与 `padEnd`，以及能配合 `Object.entries` 完成「带条件过滤」的 `Object.fromEntries`。
            
            ::: note 分隔符只属于源码
            `1_000_000` 中的下划线只在字面量里起作用，`Number('1_000_000')` 依然返回 `NaN`。解析后端返回的带单位、带分隔符的字符串时要先清洗，再转换。
            :::
            
            ## 小结
            
            - 运行时的类型判断不止 `typeof`：`null` 要用 `=== null`，数组用 `Array.isArray`，其余复杂对象用 `Object.prototype.toString` 取标签最稳妥。
            - `var` 带提升且作用域是函数，`let` 与 `const` 是块级并为 TDZ 内访问直接抛错；默认选 `const`，需要重新赋值才用 `let`，几乎不需要 `var`。
            - `for` 循环里用 `let` 时每轮迭代产生新绑定，闭包自然捕获当轮的值，这是异步回调不再打印同一末值的根本原因。
            - 对象转原始值先看 `Symbol.toPrimitive`，再看 `valueOf` 与 `toString`；`+` 一旦沾上字符串就变成拼接，其余算术运算符只做数值运算。
            - `parseInt` 从左往右读取尽可能多的数字，`Number` 要求整个字符串合法；前者解析带单位的输入，后者校验完整输入。
            - 只有 8 个假值，空数组与空对象都是真值；日常统一写 `===`，只有 `x == null` 是值得保留的例外。
            - `Object.is` 与 `===` 只在 `NaN` 与 `±0` 两处不同，框架用它判断状态是否真正变化。
            - `??`、`?.`、`??=` 处理缺失值比 `||` 精确；标签模板能拿到原始字符串片段，常用于安全拼接与美化输出。
            
            ## 本关速查
            - 默认一律写 ===；唯一值得用 == 的情况是 x == null，一次排除 null 与 undefined。
            
            > 本关改编自《JavaScript 学习手册》第 03 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            const s = 'abc';
            console.log(s.toUpperCase());        // 'ABC'
            console.log(s);                      // 'abc'，原始值不变
            console.log(new String('abc'));      // [String: 'abc']，包装对象
            console.log(typeof new String('a')); // 'object'，不是 'string'
            """,
            DemoExpected: """
            ABC
            abc
            [String: 'abc']
            object
            """,
            DemoSource: "auto:block2",
            Diagram: null,
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Guide/Grammar_and_types", "MDN：语法与类型", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Operators/Strict_equality", "MDN：严格相等", "事实核对"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 4,
            Key: "javascript/04-objects",
            Title: "对象、数组与内置对象",
            Summary: "对象字面量与属性描述符、数组方法全家桶（map/filter/reduce/flat/sort）、Set 与 Map、解构与展开、JSON、Date 与 Intl、Number 与 Math。",
            BodyMd: """
            > 导读：对象字面量与属性描述符、数组方法全家桶（map/filter/reduce/flat/sort）、Set 与 Map、解构与展开、JSON、Date 与 Intl、Number 与 Math。
            
            ![客栈小剧场 · 对象、数组与内置对象](course/javascript/04-objects.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            `Object.assign` 与展开运算符看起来干的是同一件事，细看却在两个点上不同：
            
            ```js
            const target = { a: 1 };
            console.log(Object.assign(target, { b: 2 }) === target); // true
            console.log({ ...target } === target); // false，展开总是新对象
            ```
            
            前者原地修改第一个参数并返回它，可能悄悄改写调用方传进来的对象；后者总是创建新对象，但只复刻一层。两者都只复制自有可枚举属性，嵌套引用原样保留，改副本的嵌套数组会连带改掉原对象。本章按「结构怎么建、数据怎么变、序列化怎么做、时间怎么格式化」把内置对象过一遍，重点放在一看就懂、一用就错的细节上。
            
            ## 对象字面量：简写、计算属性与方法
            
            现代对象字面量补齐了三类语法：属性简写让变量名直接成为键名，计算属性名让键来自表达式，方法简写省掉 `function` 且不会变成构造函数。访问器把派生值包装成属性，读取时计算，写入时校验。
            
            ```js
            const name = 'Ada';
            const key = 'role';
            const user = {
              name,                      // 属性简写，等价于 name: name
              [key]: 'admin',            // 计算属性名
              greet() {                  // 方法简写，不能 new
                return `hi ${this.name}`;
              },
              get label() {
                return `${this.name}(${this.role})`;
              },
            };
            console.log(user.greet());        // 'hi Ada'
            console.log(user.label);          // 'Ada(admin)'
            ```
            
            计算属性在键是动态值时省去「先建对象再赋值」的两步，常用来聚合成字典：`Object.fromEntries(list.map((x) => [x.id, x]))`。方法简写取出后单独调用会丢失 `this`，这一点放到函数章展开。
            
            ## 属性描述符与 defineProperty
            
            每个属性背后都有一组描述符：`value`、`writable`、`enumerable`、`configurable`，或者一对 `get` 与 `set`。字面量创建的属性上述三项均为真，`defineProperty` 创建的属性三项默认为假，这是两套 API 最容易混淆的地方。
            
            ```js
            const account = { balance: 100 };
            Object.defineProperty(account, 'id', {
              value: 'u_1',
              writable: false,
              enumerable: false,
              configurable: false,
            });
            account.id = 'hacked';             // 静默失败（严格模式抛 TypeError）
            console.log(account.id);           // 'u_1'
            console.log(Object.keys(account)); // ['balance']，不可枚举
            ```
            
            不可枚举属性不会出现在 `for...in`、`Object.keys`、展开与 `JSON.stringify` 中，适合放内部状态或隐藏标记。真实项目里需要「只读但可枚举」时必须显式写 `enumerable: true`，默认值常常让人踩坑。
            
            ::: tip 冻结与只读的区别
            `writable: false` 只禁止赋值，`configurable: false` 只禁止重定义与删除，两者都不影响属性所指向对象内部的变化。`Object.freeze` 等价于把自有属性全部设成不可写、不可配置，同样只冻结一层。
            :::
            
            ## Object 的常用静态方法与浅冻结
            
            `Object.keys`、`Object.values`、`Object.entries` 只遍历自有可枚举属性，顺序为整数键升序、字符串键按插入顺序，`Symbol` 键不参与。`Object.fromEntries` 是逆运算。`Object.freeze` 冻结后 `push` 无效，但嵌套对象仍可修改，数组元素是对象时尤其容易误判。
            
            ```js
            const scores = { alice: 90, bob: 75, carol: 88 };
            const passed = Object.fromEntries(
              Object.entries(scores).filter(([, v]) => v >= 80),
            );
            console.log(passed);                  // { alice: 90, carol: 88 }
            const copy = Object.assign({}, scores, { bob: 80 });
            console.log(copy.bob, scores.bob);    // 80 75，原对象未被改写
            const dict = Object.create(null);     // 无原型对象，适合做字典
            dict.admin = true;
            console.log('toString' in dict);      // false
            const config = Object.freeze({ mode: 'prod', list: [1, 2] });
            config.list.push(3);
            console.log(config.mode, config.list.length); // 'prod' 3，嵌套未冻结
            ```
            
            `Object.create(null)` 用作字典最安全：无论用户输入什么键，都不会撞上原型链上现成的 `toString`、`constructor`。深层冻结要递归并处理循环引用，代价不低，更适合导出配置常量而不是每个返回值。
            
            ## 数组的创建、稀疏性与方法选择
            
            `new Array(3)` 的单数字参数被当作长度，得到空洞数组；`Array.of(3)` 永远得到单元素数组；`Array.from` 能从类数组或可迭代对象生成数组并附带映射函数。稀疏数组在各方法里的表现并不一致：`map` 跳过空洞，`join` 当空串，`for...of` 却遍历出 `undefined`。
            
            ```js
            console.log(new Array(3).length);    // 3，空洞数组
            console.log(Array.of(3));            // [3]，单元素
            console.log(Array.from({ length: 3 }, (_, i) => i * 2)); // [0, 2, 4]
            console.log(Array.from(new Set([1, 1, 2]))); // [1, 2]
            const sparse = [1, , 3];
            console.log(sparse.length, 1 in sparse); // 3 false，下标 1 是空洞
            console.log(sparse.map((x) => x * 2));   // [2, <1 empty>, 6]
            ```
            
            数组方法按「是否改变原数组」分两类：`push`、`splice`、`sort`、`reverse`、`fill` 会原地修改，其余多数返回新值；ES2023 新增的 `toSorted`、`toReversed`、`with`、`toSpliced` 正是不改原数组的对应操作。
            
            | 需求 | 写法 | 是否改原数组 |
            | --- | --- | --- |
            | 映射与过滤 | `map(fn)`、`filter(fn)` | 否 |
            | 查找与判断 | `find`、`findIndex`、`some`、`every`、`includes` | 否 |
            | 展平一层 | `flat(1)` 或 `flatMap(fn)` | 否 |
            | 取末尾、替换下标 | `at(-1)`、`with(i, v)` | 否 |
            | 排序与取反 | `toSorted(cmp)`、`toReversed()` | 否 |
            | 原地插入删除 | `splice`、`push`、`pop`、`shift` | 是 |
            | 不改原数组的对应写法 | `toSpliced`、`with`、`concat` | 否 |
            
            ```js
            const orders = [
              { id: 1, city: '上海', total: 120 },
              { id: 2, city: '北京', total: 80 },
              { id: 3, city: '上海', total: 200 },
            ];
            const sumByCity = orders.reduce((acc, o) => {
              acc[o.city] = (acc[o.city] ?? 0) + o.total;
              return acc;
            }, {});
            console.log(sumByCity);            // { '上海': 320, '北京': 80 }
            console.log(orders.at(-1).id);     // 3
            console.log(orders.some((o) => o.total > 150)); // true
            console.log([1, 2, 3].with(1, 9));              // [1, 9, 3]
            ```
            
            `reduce` 万能但可读性会下降，能用专用方法就别用它。不带初始值时它拿第一个元素当种子，空数组抛 `TypeError`，公共函数里永远显式传初始值。`includes` 与 `indexOf` 的差别在 `NaN`：`[NaN].indexOf(NaN)` 返回 -1，`[NaN].includes(NaN)` 返回 `true`，判断存在性统一用 `includes`。
            
            ## sort 的字典序陷阱
            
            `sort` 不带比较函数时把所有元素转成字符串再按 UTF-16 码元比较，`[10, 9, 1].sort()` 得到 `[1, 10, 9]`。它还原地修改数组，在依赖引用比较的框架里极易引发「明明改了却不刷新」。`slice` 取左闭右开区间返回新数组，`splice` 原地增删并返回被删元素。
            
            ```js
            const nums = [10, 9, 100, 1];
            console.log(nums.sort());                    // [1, 10, 100, 9]
            console.log(nums.toSorted((a, b) => a - b)); // [1, 9, 10, 100]
            
            const users = [{ name: 'bob', age: 30 }, { name: 'amy', age: 25 }];
            const ordered = users.toSorted(
              (a, b) => a.age - b.age || a.name.localeCompare(b.name),
            );
            console.log(ordered.map((u) => u.name)); // ['amy', 'bob']
            console.log(users[0].name);              // 'bob'，原数组没变
            
            const list = ['a', 'b', 'c', 'd'];
            console.log(list.slice(1, 3), list.splice(1, 1, 'x'));
            console.log(list);                       // ['a', 'x', 'c', 'd']
            ```
            
            比较函数只需返回负数、零或正数；字符串排序用 `localeCompare`，它按本地区域规则处理大小写，`{ numeric: true }` 还能让 `file10` 排在 `file9` 之后。ES2023 起 `sort` 要求稳定排序，相等元素保持相对顺序。`slice` 取左闭右开区间返回新数组，`splice` 原地增删并返回被删元素，两者名字相似、语义完全不同。
            
            ## Set、Map 与弱引用集合
            
            去重、键值对、插入顺序、键不限于字符串，这些需求都指向 `Set` 与 `Map`。`Object` 的键只能是字符串或 `Symbol`，把对象当键会被转成 `'[object Object]'`，而 `Map` 会用引用本身。
            
            ```js
            const seen = new Set();
            seen.add(1).add(2).add(1);
            console.log([...seen], seen.size);  // [1, 2] 2
            const cache = new Map();
            cache.set({ id: 1 }, 'a');
            console.log(cache.get({ id: 1 }));  // undefined，对象按引用比较
            const users = [{ name: 'amy', age: 25 }];
            const byName = new Map(users.map((u) => [u.name, u]));
            console.log(byName.get('amy').age); // 25
            ```
            
            `WeakMap` 与 `WeakSet` 的键必须是对象，且对键是弱引用：外部引用丢弃后条目自动回收，因此不可枚举、没有 `size`。它们适合做「给对象附加私有数据又不阻止回收」，常被用来实现节点缓存与框架内部状态。
            
            | 集合 | 键类型 | 可否遍历 | 弱引用 | 典型用途 |
            | --- | --- | --- | --- | --- |
            | `Set` | 任意值 | 可以 | 否 | 去重、成员判断 |
            | `Map` | 任意值 | 可以 | 否 | 键值表、对象到数据的映射 |
            | `WeakMap` | 只能是对象 | 不可以 | 是 | 私有数据、节点缓存 |
            | `WeakSet` | 只能是对象 | 不可以 | 是 | 「已处理过」标记 |
            
            ::: note 弱集合为什么不能遍历
            遍历到一半时 GC 可能清掉条目，语义无法保证，规范因此取消了遍历能力。需要统计时，`Map` 加手动删除才是正确做法。`WeakRef` 与 `FinalizationRegistry` 能观察回收时机，但调度不确定，不适合承载业务逻辑。
            :::
            
            ## 解构与展开的取值规则
            
            解构把取值模式写成目标的结构。默认值只在对应位置为 `undefined` 时生效，`null` 会照原样赋进去，这是最常见的误解。函数参数的解构要带上 `= {}`，否则调用方不传实参会抛「不能解构 undefined」。
            
            ```js
            const [x, y = 0, z = x * 2] = [3, 4];
            console.log(x, y, z);              // 3 4 6
            const { name: userName, role = 'guest', meta: { tag } = {} } = {
              name: 'Ada',
              meta: { tag: 'vip' },
            };
            console.log(userName, role, tag);  // 'Ada' 'guest' 'vip'
            const draw = ({ size = 'md', color = 'blue' } = {}) => [size, color];
            console.log(draw({ size: 'lg' })); // ['lg', 'blue']
            ```
            
            `...` 在调用或字面量里是展开，在赋值目标或形参里是剩余。展开是浅拷贝：后出现的属性覆盖前面的，但嵌套对象整体替换而不是深层合并；解构出来剩余对象的顺序也不可依赖。从对象上取方法时解构会丢失 `this`，必须绑回原对象。
            
            ```js
            const base = { theme: 'light', opts: { a: 1 } };
            const next = { ...base, theme: 'dark' };
            console.log(next.opts === base.opts);   // true，嵌套共享引用
            const nums = [3, 1, 2];
            const [head, ...tail] = [...nums, 4];
            console.log(Math.max(...nums), head, tail); // 3 3 [1, 2, 4]
            ```
            
            `Math.max(...hugeArray)` 在超大数组上会抛「参数过多」的 `RangeError`，因为展开等价于逐元素传参，几万个以上就该改用 `reduce`。字符串展开成数组按码点切分，比 `split('')` 更适合处理 emoji 与生僻字。
            
            ## JSON 序列化的坑与 structuredClone
            
            `JSON.stringify` 只认识 JSON 支持的类型，其余按「尽量不为 null」的规则处理：`undefined`、函数、`Symbol` 作对象属性时被忽略，出现在数组里变成 `null`；`NaN` 与 `Infinity` 变成 `null`；`Date` 借 `toJSON` 变成 ISO 字符串；`Map`、`Set`、正则序列化成 `{}`；循环引用直接抛 `TypeError`。
            
            ```js
            const payload = {
              a: undefined,
              b: () => 1,
              c: NaN,
              d: new Date('2024-01-01T00:00:00Z'),
              e: new Map([['k', 1]]),
              f: [undefined, 1],
            };
            console.log(JSON.stringify(payload));
            // {"c":null,"d":"2024-01-01T00:00:00.000Z","e":{},"f":[null,1]}
            const cyclic = { name: 'root' };
            cyclic.self = cyclic;
            try {
              JSON.stringify(cyclic);
            } catch (e) {
              console.log(e.name);              // 'TypeError'
            }
            const plain = { id: 1, toJSON: () => ({ id: 1 }) };
            console.log(JSON.stringify(plain)); // {"id":1}，自定义序列化
            ```
            
            需要保留 `Map`、`Date`、`undefined` 甚至循环引用时，用 `structuredClone`。它基于结构化克隆算法，支持多数内置类型与循环引用，但会丢弃函数、`Symbol`、DOM 节点，克隆出的对象也不保留原型上的自定义方法。
            
            ```js
            const source = { when: new Date(), map: new Map([['a', 1]]) };
            source.self = source;
            const copy = structuredClone(source);
            console.log(copy.self === copy);            // true，循环被保留
            console.log(copy.map instanceof Map);       // true
            console.log(copy.map === source.map);       // false，深拷贝
            try {
              structuredClone({ run: () => 1 });
            } catch (e) {
              console.log(e.name);  // 'DataCloneError'，函数不可克隆
            }
            ```
            
            ::: warn toJSON 会悄悄改写报文
            `JSON.stringify` 自动调用对象上的 `toJSON`，所以给 `Date` 加了字段或给业务对象加了 `toJSON` 之后，序列化结果可能与源码写的不一样。调接口前先打印一次实际字符串，比对着源码推理快得多。
            :::
            
            ## Date、Intl、Math 与 Number
            
            `Date` 的坑足够单独成章，日常只需记住几条：`new Date('2024-01-01')` 这种纯日期字符串按 UTC 解析，而带时间的本地格式按本地时区解析；`getMonth` 返回 0 到 11；它也不处理时区夏令时之外的历法问题。现代代码用 `Intl` 做展示格式化，用时间戳做比较与排序。
            
            ```js
            const d = new Date('2024-03-05T08:30:00Z');
            console.log(d.getUTCMonth());              // 2，三月
            console.log(d.toISOString());              // '2024-03-05T08:30:00.000Z'
            const money = new Intl.NumberFormat('zh-CN', {
              style: 'currency',
              currency: 'CNY',
            }).format(12345.6);
            console.log(money);                        // '¥12,345.60'
            const rel = new Intl.RelativeTimeFormat('zh-CN', { numeric: 'auto' });
            console.log(rel.format(-1, 'day'));        // '昨天'
            const dt = new Intl.DateTimeFormat('zh-CN', {
              dateStyle: 'medium',
              timeStyle: 'short',
              timeZone: 'Asia/Shanghai',
            }).format(d);
            console.log(dt);                           // '2024年3月5日 16:30'
            ```
            
            `Intl` 让千分位、货币符号、月份名称、复数形式不再靠手写，构造函数开销较大，循环或渲染里应复用实例。
            
            ```js
            console.log(Math.max(1, 5, 3));                 // 5
            console.log(Math.round(2.5), Math.round(-2.5)); // 3 -2，负数要注意
            console.log((1234.5678).toFixed(2));            // '1234.57'，返回字符串
            console.log(Number.isFinite('12'));             // false，不做转换
            console.log(Math.trunc(-3.7), Math.sign(-3.7)); // -3 -1，取整与符号
            console.log(Math.floor(Math.random() * 6) + 1 >= 1); // true，掷骰子
            ```
            
            ::: ok 金额计算的惯例
            以「分」为单位存整数，展示时再除以 100 交给 `Intl.NumberFormat`。这样既避开浮点误差，也省掉到处 `toFixed` 的麻烦；跨币种还要考虑汇率精度，那属于后端与定点库的职责。
            :::
            
            ## 小结
            
            - `Object.assign` 原地修改第一个参数，展开总是创建新对象；两者都只浅拷贝自有可枚举属性，嵌套引用在副本之间共享。
            - `defineProperty` 创建的属性默认不可写、不可枚举、不可配置，与字面量默认全真相反；不可枚举属性不会进入展开、`JSON.stringify` 与 `for...in`。
            - `Object.keys`、`values`、`entries` 只遍历自有可枚举属性，`Object.fromEntries` 是逆运算；`Object.create(null)` 适合做字典，避免原型链污染。
            - `Object.freeze` 只冻结一层，深层冻结要处理循环引用；冻结最适合导出的配置常量，而不是每个返回值。
            - `sort` 默认按字符串比较且原地修改，数字排序必须给比较函数，字符串排序用 `localeCompare`；需要保持不变性时用 `toSorted`、`with`、`toSpliced`。
            - `reduce` 应当显式传初始值，`includes` 与 `indexOf` 对 `NaN` 结论不同，稀疏数组在各方法里表现不一致，创建数组优先 `Array.from`。
            - `Set` 与 `Map` 支持任意类型的键，`WeakMap` 与 `WeakSet` 只能以对象为键且不可遍历，适合给对象挂私有数据而不阻止回收。
            - `JSON.stringify` 丢掉 `undefined`、函数与 `Symbol`，遇循环引用抛错；需要完整克隆时用 `structuredClone`，展示数字与时间时优先 `Intl`。
            
            ## 本关速查
            - 对象字面量：简写、计算属性与方法
            - 属性描述符与 defineProperty
            - Object 的常用静态方法与浅冻结
            - 数组的创建、稀疏性与方法选择
            
            > 本关改编自《JavaScript 学习手册》第 04 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            const target = { a: 1 };
            console.log(Object.assign(target, { b: 2 }) === target); // true
            console.log({ ...target } === target); // false，展开总是新对象
            """,
            DemoExpected: """
            true
            false
            """,
            DemoSource: "auto:block1",
            Diagram: null,
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Guide/Working_with_objects", "MDN：对象", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Global_Objects/Array", "MDN：Array", "事实核对"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 5,
            Key: "javascript/05-functions",
            Title: "函数、作用域与 this",
            Summary: "函数声明与表达式、箭头函数、参数默认值与剩余参数、闭包与变量提升、this 的五种绑定规则、call/apply/bind、柯里化与高阶函数。",
            BodyMd: """
            > 导读：函数声明与表达式、箭头函数、参数默认值与剩余参数、闭包与变量提升、this 的五种绑定规则、call/apply/bind、柯里化与高阶函数。
            
            ![客栈小剧场 · 函数、作用域与 this](course/javascript/05-functions.png)
            
            ![概念图解](course/diagrams/js-this.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            按钮绑定事件时不小心写成 `setTimeout(this.count++, 1000)`，控制台不报错，计数却完全没更新；把对象方法赋给变量之后再调用，报「无法读取 undefined 的属性」。两种故障背后是同一个原因：`this` 的值不取决于函数在哪定义，而取决于它在哪被调用、用什么方式调用。
            
            ```js
            const counter = {
              n: 0,
              inc() { setTimeout(this.add, 10); },   // 传递函数时 this 丢失
              add() { this.n += 1; },
            };
            counter.inc();
            console.log(counter.n);          // 0
            ```
            
            `setTimeout` 拿到的是函数本身，调用它时没有接收者，`this.add` 里的 `this` 在非严格模式下指向全局对象，`this.n` 加到的是无关对象。把回调换成箭头函数，或者提前 `bind` 好，问题才会消失。闭包让函数记住定义时的环境，`this` 让函数拿到调用时的上下文，本章把函数形态、作用域、闭包、`this` 和高阶函数拆开讲，最后落到几个每天都用的工具函数上。
            
            ## 声明、表达式与箭头函数的差异
            
            三种写法语法上平起平坐，行为上却有明确分工。函数声明整体提升，可以在定义之前调用；函数表达式按变量声明的规则处理，`const` 版本在定义前处于暂时性死区；箭头函数没有自己的 `this`、`arguments` 与 `prototype`，也不能用 `new` 调用。
            
            | 特性 | 函数声明 | 函数表达式 | 箭头函数 |
            | --- | --- | --- | --- |
            | 是否提升 | 整体提升，可直接调用 | 不提升取值 | 不提升取值 |
            | 自有 `this` | 有 | 有 | 无，取外层 |
            | `arguments` | 有 | 有 | 无 |
            | 可否 `new` | 可以 | 可以 | 不可以 |
            | `prototype` 属性 | 有 | 有 | 无 |
            | 典型用途 | 具名逻辑 | 回调、条件定义 | 短回调、保留外层 `this` |
            
            ```js
            console.log(hoisted());   // 'ok'，函数声明整体提升
            function hoisted() { return 'ok'; }
            const expr = function named() { return typeof named; };
            console.log(expr());      // 'function'，具名表达式内部可递归
            console.log(typeof (() => 1).prototype); // 'undefined'，不能当构造器
            ```
            
            具名函数表达式的好处是调用栈里看得见名字，调试时栈帧不会显示成一串 anonymous。箭头函数适合一行回调，但一旦需要动态 `this`，或者要作为构造器使用，就必须换回普通函数。
            
            ## 参数：默认值、剩余参数与 arguments
            
            现代参数列表有三种写法：默认参数、剩余参数和解构参数。`arguments` 是旧时代留下的类数组对象，有 `length` 和下标却没有数组方法，需要 `Array.from(arguments)` 转换；箭头函数里根本拿不到 `arguments`。
            
            ```js
            function legacy(a, b) {
              console.log(arguments instanceof Array, arguments.length); // false 3
              return a + b;
            }
            legacy(1, 2, 3);
            function modern(a = 1, ...rest) { return [a, rest.length, rest]; }
            console.log(modern(undefined, 2, 3)); // [1, 2, [2, 3]]
            function range(from, to = from + 9) { return [from, to]; }
            console.log(range(5), range.length);  // [5, 14] 1
            ```
            
            默认值只在实参为 `undefined` 时生效，传 `null` 会照原样成为参数值。默认值表达式在调用时求值，每次调用都会重新执行，所以默认值写成对象时不会在不同调用之间共享；有默认值的参数也不计入 `Function.length`。
            
            ## 变量提升、函数提升与块内函数
            
            `var` 声明被提升到函数顶部并初始化为 `undefined`，函数声明被整体提升；`let` 与 `const` 也被提升但不初始化，声明语句执行前访问会抛错。函数声明写在块内时，严格模式下属块级作用域，块外不可见。
            
            ```js
            console.log(typeof fnDecl);     // 'function'，整体提升
            console.log(typeof varValue);   // 'undefined'，只提升声明
            function fnDecl() {}
            var varValue = 1;
            if (true) {
              function inner() { return 'block'; }  // 严格模式下属于块作用域
              console.log(inner());        // 'block'
            }
            try {
              inner();
            } catch (e) {
              console.log(e.name);          // 'ReferenceError'，块外不可见
            }
            ```
            
            ::: tip 类数组与可迭代对象
            `[...arguments]` 与 `Array.from(arguments)` 都能得到真数组，但现代代码直接用剩余参数代替它：参数数量和类型更直观，也不会在箭头函数里失效。
            :::
            
            ## 作用域链与闭包
            
            函数在定义时记录外层词法环境，形成作用域链。执行时查找变量先找局部环境，再沿作用域链往外找，直到全局。闭包指函数持有对外层变量的引用，即使外层函数已经返回，这些变量也不会被回收。
            
            ```js
            const createCounter = (start = 0) => {
              let count = start;            // 外层函数的局部变量，被闭包持有
              return {
                inc: () => ++count,
                get value() { return count; },
              };
            };
            const c1 = createCounter();
            const c2 = createCounter(10);
            c1.inc();
            c2.inc();
            console.log(c1.value, c2.value); // 1 11，各自独立
            ```
            
            闭包最常见的用途有三个：私有变量（外部无法直接读到 `count`）、状态持有（多次调用共享同一份数据）、函数工厂（预设参数后返回新函数）。闭包也是内存泄漏的常见来源，当它挂在大对象、定时器或 DOM 监听器上时，被引用的数据会一直存活，下面 `attach` 里的 `data` 就无法被回收。
            
            ```js
            let cache = null;
            function attach() {
              const data = new Array(1e5).fill('x');
              cache = () => data.length;    // 闭包持有 data，无法释放
            }
            attach();
            console.log(cache());           // 100000
            cache = null;                   // 解除引用，data 才可能被回收
            ```
            
            ::: warn 定时器与监听器
            `setInterval` 回调里引用的外部变量在 `clearInterval` 之前永远不会被回收。SPA 路由切换时忘记清理定时器与事件监听，是内存曲线持续上涨的最常见原因。
            :::
            
            ## this 的五种绑定规则
            
            `this` 的判定按优先级依次检查：`new` 调用新建的对象、`call`/`apply`/`bind` 显式指定的对象、`obj.method()` 的隐式绑定、默认绑定（严格模式为 `undefined`，非严格模式为全局对象）。箭头函数跳过全部规则，直接取外层 `this`。
            
            ```js
            'use strict';
            function who() { return this && this.name; }
            const obj = { name: 'obj', who };
            const other = { name: 'other' };
            console.log(who());               // undefined，默认绑定
            console.log(obj.who());           // 'obj'，隐式绑定
            console.log(who.call(other));     // 'other'，显式绑定
            console.log(who.bind(other)());   // 'other'，永久绑定
            ```
            
            箭头函数没有自己的 `this`，`call` 与 `bind` 都无法改变它，这使它特别适合放在回调里，也意味着不该把箭头函数当成对象方法或构造器。
            
            ```js
            const team = {
              name: 'core',
              members: ['a', 'b'],
              list() {
                return this.members.map((m) => `${this.name}/${m}`);
              },
              listBroken() {
                return this.members.map(function (m) {  // this 是 undefined
                  return `${this.name}/${m}`;
                });
              },
            };
            console.log(team.list());     // ['core/a', 'core/b']
            try {
              team.listBroken();
            } catch (e) {
              console.log(e.name);        // 'TypeError'
            }
            function Person(name) { this.name = name; } // new 绑定，this 是新对象
            console.log(new Person('p').name);  // 'p'
            ```
            
            ## 丢失 this 的三类典型场景
            
            三种写法最容易丢 `this`：把方法当回调传出去、把方法赋值给变量、用解构从对象上取方法。三者本质一致，都是把「有接收者的调用」变成了「裸函数调用」。
            
            ```js
            'use strict';
            const printer = {
              prefix: '>',
              print(text) { return `${this.prefix} ${text}`; },
            };
            const { print } = printer;
            try {
              print('hi');                  // 解构后丢失接收者
            } catch (e) {
              console.log(e.name);          // 'TypeError'
            }
            console.log(printer.print.bind(printer)('hi'));  // '> hi'
            ```
            
            `setTimeout(obj.method, 0)` 与 `arr.forEach(obj.method)` 属于同一类问题：库只拿到函数，不知道它属于谁。修复方式只有三种：箭头包装成 `() => obj.method()`、预先 `bind`、或改用类字段形式的箭头函数。React 早期在构造函数里 `bind`、Vue 选项式 API 自动绑定方法，都是针对这条规则的工程化规避。
            
            ## call、apply、bind 与纯函数
            
            `call` 与 `apply` 的区别只在参数形式：前者逐个传参，后者传数组或类数组。`bind` 返回新函数并永久固定 `this`，同时可以预设部分参数，这就是部分应用；但它绑定的 `this` 无法被后续 `call` 覆盖，这叫硬绑定。
            
            ```js
            function greet(greeting, name) { return `${greeting} ${this.role}`; }
            const ctx = { role: 'admin' };
            console.log(greet.call(ctx, 'hi', 'Ada'));    // 'hi admin'
            console.log(greet.apply(ctx, ['hi', 'Ada'])); // 'hi admin'
            const helloAdmin = greet.bind(ctx, 'hello');  // 预设第一个参数
            console.log(helloAdmin('Lee'));               // 'hello admin'
            ```
            
            纯函数满足两个条件：相同输入永远得到相同输出，且不修改任何外部状态。它让测试变简单，也让缓存变得可行——只有纯函数的结果才能安全复用。副作用包括写日志、发请求、改 DOM、修改传入对象。业务代码不必追求完全无副作用，但要让数据处理保持纯函数，把 I/O 收敛到边缘层。
            
            ```js
            const addMutable = (list, item) => {
              list.push(item);                // 副作用：改动了入参
              return list;
            };
            const addPure = (list, item) => [...list, item];
            const base = [1, 2];
            console.log(addPure(base, 3), base);  // [1, 2, 3] [1, 2]
            const memo = (fn, cache = new Map()) => (n) => {
              if (!cache.has(n)) cache.set(n, fn(n));
              return cache.get(n);
            };
            console.log(memo((n) => n * 2)(21)); // 42，纯函数才能安全缓存
            ```
            
            ## 柯里化、compose 与 pipe
            
            柯里化把多参数函数改造成一次一个参数的函数序列，组合与管道把单参数函数串起来，两者都是函数式编程的基础零件。
            
            ```js
            function curry(fn) {
              return function curried(...args) {
                if (args.length >= fn.length) return fn.apply(this, args);
                return (...next) => curried.apply(this, [...args, ...next]);
              };
            }
            const curried = curry((a, b, c) => a + b + c);
            console.log(curried(1)(2)(3), curried(1, 2)(3)); // 6 6
            const pipe = (...fns) => (x) => fns.reduce((v, f) => f(v), x);
            const exclaim = (s) => `${s}!`;
            console.log(pipe((s) => s.trim(), (s) => s.toUpperCase(), exclaim)(' hi '));
            ```
            
            `compose` 与 `pipe` 只差求值方向：前者从右到左，后者从左到右，`reduceRight` 天然适合实现 `compose`。组合的价值在于让数据流一眼可见，调试时也能逐层插入日志函数而不改原逻辑。
            
            ::: note 柯里化不等于部分应用
            部分应用固定已有参数、返回等待剩余参数的函数；柯里化要求严格一次一个参数。`bind` 实现的是部分应用，`curry` 实现的才是柯里化，两者常被混用称呼。
            :::
            
            ## once、debounce 与递归
            
            `once` 保证函数只执行一次，适合初始化与埋点去重；`debounce` 在停止触发一段时间后才执行，适合搜索框与窗口尺寸变化。`once` 内部的 `done` 在返回的函数之间共享，正是闭包最朴素的用法；节流与防抖的区别（是否允许期间执行）放到事件章节展开。
            
            ```js
            const once = (fn) => {
              let done = false;
              let result;
              return (...args) => {
                if (!done) { done = true; result = fn(...args); }
                return result;
              };
            };
            const init = once((x) => `init ${x}`);
            console.log(init(1), init(2));          // 'init 1' 'init 1'
            const debounce = (fn, ms) => {          // 停止触发 ms 毫秒后才执行
              let timer = null;
              return (...args) => {
                clearTimeout(timer);
                timer = setTimeout(() => fn(...args), ms);
              };
            };
            console.log(typeof debounce((q) => q, 300)); // 'function'，稍后才执行
            ```
            
            递归处理 DOM 树、目录、评论回复这类天然分层的结构最直观，但深度受限于调用栈，超过约一万层就会抛 `RangeError`。尾调用优化（TCO）写在规范里，V8 却没有实现，浏览器与 Node 都别指望递归自动变成循环。
            
            ```js
            const tree = {
              name: 'root',
              children: [
                { name: 'a', children: [] },
                { name: 'b', children: [{ name: 'b1', children: [] }] },
              ],
            };
            function walk(node, depth = 0, out = []) {
              out.push(`${depth}:${node.name}`);
              for (const c of node.children) walk(c, depth + 1, out);
              return out;
            }
            console.log(walk(tree).join(' '));  // '0:root 1:a 1:b 2:b1'
            // 深度不可控时改成显式栈，避免爆栈
            function iterative(root) {
              const out = [];
              const stack = [[root, 0]];
              while (stack.length) {
                const [node, depth] = stack.pop();
                out.push(`${depth}:${node.name}`);
                [...node.children].reverse()          // 保持从左到右
                  .forEach((c) => stack.push([c, depth + 1]));
              }
              return out;
            }
            console.log(iterative(tree).join(' '));
            ```
            
            ::: danger 不要指望尾递归优化
            `f(n - 1, acc + n)` 这样的尾递归写完优雅，在 V8 里依然是普通递归。深度可能过千时请改写为循环或显式栈；需要分治处理超大数组时，用分块循环配合小规模递归。
            :::
            
            ## 小结
            
            - 函数声明整体提升，函数表达式与箭头函数按变量规则处理；箭头函数没有 `this`、`arguments`、`prototype`，不能 `new`，适合回调而不适合当方法。
            - 默认参数与剩余参数已经可以完全替代 `arguments`，默认值按参数顺序在调用时求值，有默认值的参数不计入 `Function.length`。
            - 块内函数声明在严格模式下属块级作用域，块外不可见；用 `const` 加函数表达式写工具函数，行为最可预测。
            - 闭包让函数持有外层变量，适合做私有状态与函数工厂，也会延长变量生命周期；挂在定时器与监听器上的闭包是内存上涨的常见原因。
            - `this` 的优先级是：`new` 绑定、显式 `call`/`apply`/`bind`、隐式调用者、默认绑定；箭头函数跳过全部规则，取定义处的 `this`。
            - 方法被当回调传递、赋给变量、解构取出时都会丢失 `this`，修复手段是箭头包装、`bind` 或类字段箭头函数。
            - `bind` 是硬绑定并可做部分应用；柯里化、`pipe`、`once`、`debounce` 都用闭包实现，是函数式组合的基础零件。
            - 递归深度不可控时改写为循环或显式栈；纯函数让结果可以被安全缓存，副作用应收敛到 I/O 边缘层。
            
            ## 本关速查
            - 声明、表达式与箭头函数的差异
            - 参数：默认值、剩余参数与 arguments
            - 变量提升、函数提升与块内函数
            - 作用域链与闭包
            
            > 本关改编自《JavaScript 学习手册》第 05 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            const counter = {
              n: 0,
              inc() { setTimeout(this.add, 10); },   // 传递函数时 this 丢失
              add() { this.n += 1; },
            };
            counter.inc();
            console.log(counter.n);          // 0
            """,
            DemoExpected: "0",
            DemoSource: "auto:block1",
            Diagram: "js-this",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Guide/Functions", "MDN：函数", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Operators/this", "MDN：this", "事实核对"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 6,
            Key: "javascript/06-oop",
            Title: "原型、类与继承",
            Summary: "原型链与原型式继承、class 语法与私有字段、static 与访问器、extends 与 super、混入、getter/setter，以及组合优于继承的实践。",
            BodyMd: """
            > 导读：原型链与原型式继承、class 语法与私有字段、static 与访问器、extends 与 super、混入、getter/setter，以及组合优于继承的实践。
            
            ![客栈小剧场 · 原型、类与继承](course/javascript/06-oop.png)
            
            ![概念图解](course/diagrams/js-prototype.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            两行代码的结果都来自 `Object.prototype`，后面会解释原因。
            
            ```js
            const arr = [1, 2, 3];
            console.log(arr.toString());  // '1,2,3'，数组继承了 Object 的实现
            console.log(Object.getPrototypeOf(arr) === Array.prototype); // true
            ```
            
            数组自己没有 `toString`，它从 `Array.prototype` 继承而来；这条从实例一路指向 `null` 的链就是原型链，属性查找沿着它一层层往上传，直到找到为止。`class` 语法只是给这套机制穿上了一件更规整的外衣，理解原型链之后，`extends`、`super`、`instanceof` 的行为都变得可推导。
            
            ## prototype、__proto__ 与 getPrototypeOf
            
            三个名词经常被混用，实际指向两类东西：每个函数对象都带一个 `prototype` 属性，它是一个普通对象，将来会成为 `new` 出来的实例的原型；每个对象都有一个隐藏的原型引用，写作 `__proto__`，规范里的读法是 `Object.getPrototypeOf`。
            
            ```js
            function User(name) { this.name = name; }
            User.prototype.role = 'member';
            const u = new User('Ada');
            console.log(u.role);                          // 'member'，沿原型链找到
            console.log(Object.getPrototypeOf(u) === User.prototype); // true
            console.log(u.__proto__ === User.prototype);  // true，同一引用
            console.log(u.hasOwnProperty('role'));        // false，role 在原型上
            ```
            
            `__proto__` 是历史上的访问器，写在对象字面量里（`{ __proto__: base }`）会设置原型，其余情况应改用 `Object.getPrototypeOf` 与 `Object.setPrototypeOf`。`prototype` 只对函数有意义，普通对象有 `__proto__` 却没有 `prototype`。实例与函数之间还有一条 `constructor` 链：`u.constructor` 沿原型链找到 `User.prototype.constructor`，也就是 `User` 本身。
            
            | 表达式 | 指向 | 说明 |
            | --- | --- | --- |
            | `User.prototype` | 原型对象 | 函数特有，`new` 时作为新实例的原型 |
            | `Object.getPrototypeOf(u)` | `User.prototype` | 对象的原型引用，推荐写法 |
            | `u.__proto__` | `User.prototype` | 同上，旧式访问器 |
            | `u.constructor` | `User` | 来自原型对象的 `constructor` 属性 |
            
            ## 原型链查找与 constructor 被破坏
            
            属性访问先查自有属性，没有就沿原型链往上找，直到 `null`。赋值则只在对象自身创建属性，即使原型上有同名属性也不会覆盖原型本身。这套「读沿链、写落自身」的规则，解释了为什么实例赋值不会污染其它实例。
            
            ```js
            const proto = { greet() { return `hi ${this.name}`; } };
            const obj = Object.create(proto);
            obj.name = 'Ada';
            console.log(obj.greet(), Object.hasOwn(obj, 'name')); // 'hi Ada' true
            function Legacy() {}
            const self = new Legacy();
            Legacy.prototype = { replaced: true };
            console.log(self.replaced);        // undefined，实例仍指向旧原型
            console.log(new Legacy().constructor === Legacy); // false，丢了
            ```
            
            手工替换 `prototype` 之后，`constructor` 指向新对象上的 `Object`，判定变成 `false`。要保留这条线必须显式补回 `Legacy.prototype.constructor = Legacy`；`class` 语法会自动维护它，这也是类写法更安全的原因之一。
            
            ## new 运算符做了哪四件事
            
            `new Foo(...args)` 的语义可以拆成四步：创建一个新的空对象；把这个对象的原型设为 `Foo.prototype`；以新对象为 `this` 执行构造函数；如果构造函数返回了对象，就用返回值替换新对象，否则返回新对象。
            
            ```js
            function Point(x, y) {
              this.x = x;
              this.y = y;
              return { overridden: true };     // 返回对象，覆盖默认结果
            }
            console.log(new Point(1, 2));      // { overridden: true }
            
            function Point2(x, y) {
              this.x = x;
              this.y = y;
              return 42;                       // 返回原始值，被忽略
            }
            const p = new Point2(1, 2);
            console.log(p, Object.getPrototypeOf(p) === Point2.prototype);
            ```
            
            用 `Object.create` 与手动调用也能模拟这四步，这正是旧式继承的写法来源。箭头函数没有 `prototype`，调用 `new` 时抛 `TypeError`；`class` 构造器只能用 `new` 调用，直接调用会报错，这是对「忘记写 `new`」最直接的防护。
            
            ## 原型式继承与 ES5 组合继承的问题
            
            早期实现继承有两种典型写法：`Object.create(proto)` 直接指定原型，或者「构造函数继承实例属性 + 原型链继承共享方法」的组合继承。后一种写起来最像 Java，问题也最多：实例属性被复制、共享方法被逼着画在原型上、属性覆盖顺序依赖手写顺序。
            
            ```js
            function Animal(name) { this.name = name; }
            Animal.prototype.speak = function () {
              return `${this.name} makes a sound`;
            };
            
            function Dog(name, breed) {
              Animal.call(this, name);         // 借用父构造函数
              this.breed = breed;
            }
            Dog.prototype = Object.create(Animal.prototype);
            Dog.prototype.constructor = Dog;   // 手工修回 constructor
            Dog.prototype.bark = function () {
              return `${this.name} barks`;
            };
            
            const d = new Dog('Rex', 'lab');
            console.log(d.speak(), d.bark());  // 'Rex makes a sound' 'Rex barks'
            console.log(d instanceof Dog, d instanceof Animal); // true true
            ```
            
            这段代码能工作，但每一步都需要记忆：忘了 `Animal.call` 就丢属性，忘了 `Object.create` 就共享原型，忘了修 `constructor` 就查错类型。`class` 把这些步骤固化进语法，写出来的结果与上面完全等价。
            
            ## class 的基本结构与类字段
            
            `class` 声明不会被提升，必须先定义后使用。`constructor` 在 `new` 时调用，实例方法挂在 `prototype` 上，静态方法挂在类本身，`get` 与 `set` 定义访问器，`static {}` 静态块在类定义时执行一次，适合做静态初始化。
            
            ```js
            class Timer {
              static created = 0;              // 静态字段，挂在类上
              #ticks = 0;                      // 私有字段，外部无法访问
              label;
              constructor(label = 'timer') {
                this.label = label;
                Timer.created += 1;
              }
              static { Timer.AT = new Date().toISOString(); }  // 静态块
              tick() { this.#ticks += 1; return this; }
              get ticks() { return this.#ticks; }
              set ticks(v) {
                if (!Number.isInteger(v)) throw new TypeError('整数');
                this.#ticks = v;
              }
            }
            const t = new Timer('a').tick().tick();
            console.log(t.ticks, Timer.created); // 2 1
            console.log(Object.hasOwn(t, 'label')); // true，类字段是自有属性
            ```
            
            类字段（`label;`、`#ticks = 0`）在构造函数体执行之前按定义顺序初始化，所以 `#ticks` 在任何方法被调用前已经就位。类方法默认不可枚举，`for...in` 遍历不到，这与 `Class.prototype.x = fn` 的旧写法不同。
            
            ## 私有字段与方法、static 私有成员
            
            `#` 开头的成员是真正的私有，编译器层面禁止外部访问，外部触摸会直接抛 `SyntaxError` 或 `TypeError`，不是靠约定实现的「下划线私有」。私有方法可以内部调用，静态私有成员只能由类自身的静态逻辑访问。
            
            ```js
            class BankAccount {
              #balance = 0;
              static #count = 0;
              constructor(initial) {
                this.deposit(initial);
                BankAccount.#count += 1;
              }
              deposit(amount) {
                this.#assert(amount);
                this.#balance += amount;
                return this;
              }
              #assert(amount) {               // 私有方法
                if (!(amount > 0)) throw new RangeError('金额必须为正');
              }
              get balance() { return this.#balance; }
              static get count() { return BankAccount.#count; }
              static isAccount(v) { return #balance in v; } // 私有字段归属检测
            }
            const acc = new BankAccount(100).deposit(50);
            console.log(acc.balance, BankAccount.count); // 150 1
            console.log(BankAccount.isAccount(acc));        // true
            console.log(BankAccount.isAccount({}));         // false，非本类
            try {
              acc.deposit(-1);
            } catch (e) {
              console.log(e.name);            // 'RangeError'
            }
            ```
            
            私有字段的隔离是每个实例独立的，不能通过 `Object.keys`、`JSON.stringify` 或展开看到。需要序列化时，显式提供 `toJSON` 或把字段挑出来。私有成员也是判断「是否属于本类」的可靠依据：`#x in obj` 语法可以在不抛错的前提下检测一个对象是否带有该私有字段。
            
            ## extends 与 super
            
            `extends` 建立两条链：子类原型的原型指向父类原型，子类（构造器本身）的原型指向父类。`super()` 调用父类构造器，`super.method()` 在实例方法里沿父类原型查找，`super.method()` 在静态方法里沿父类自身查找。
            
            ```js
            class Shape {
              constructor(name) { this.name = name; }
              area() { return 0; }
              describe() { return `${this.name} ${this.area()}`; }
              static create(name) { return new this(name); }
            }
            class Square extends Shape {
              #side;
              constructor(side) {
                super('square');              // 必须先调用，才能用 this
                this.#side = side;
              }
              area() { return this.#side ** 2; }
            }
            const sq = new Square(3);
            console.log(sq.describe(), sq instanceof Shape); // 'square 9' true
            console.log(Object.getPrototypeOf(Square) === Shape); // true
            console.log(Shape.create('x') instanceof Shape);      // true
            ```
            
            派生类的 `constructor` 里，`super()` 之前访问 `this` 会抛 `ReferenceError`，因为 `this` 要到父构造器执行后才绑定。若子类没有写 `constructor`，语法会自动生成一个转发全部参数并调用 `super(...args)` 的构造器。`super.method()` 的查找起点是父类原型，而不是 `this`，所以即便子类重写了同名方法，也能安全地复用父类实现。
            
            ::: warn super 不能解构复用
            `const { area } = super` 这样的写法不合法，`super` 只能用在成员访问形式。需要复用父类方法时直接调用 `super.area()`；需要把父类方法单独传出去时，先用 `Field.prototype.area.call(this)` 显式绑定调用者。
            :::
            
            ## instanceof 与 Symbol.hasInstance
            
            `instanceof` 的判定规则是：右侧的 `Symbol.hasInstance` 方法返回 `true`。默认实现就是检查左侧对象的原型链上是否存在右侧的 `prototype`。自定义 `Symbol.hasInstance` 可以让类接受鸭子类型的对象，框架里常见的「可迭代」「可序列化」标记就靠这一手。
            
            ```js
            class Duck {
              static Symbol.hasInstance {
                return typeof obj?.quack === 'function';   // 自定义判定
              }
            }
            const fake = { quack() {} };
            console.log(fake instanceof Duck);        // true，鸭子类型
            console.log(fake instanceof Object);      // true，原型链兜底
            ```
            
            ::: danger 原型链的原子操作代价高
            `Object.setPrototypeOf` 与给对象新增原型会打乱引擎对隐藏类的假设，V8 中这类对象会失去内联缓存优化，性能可能骤降十倍以上。需要「无原型对象」时用 `Object.create(null)` 一步建好，别先用 `{}` 再改原型。
            :::
            
            ## 混入与组合优于继承
            
            单继承的类层次很快会遇到「既要可序列化又要可缓存」这类横切需求，多层继承随之变成意大利面条。混入（mixin）用函数把若干方法复制到原型上，组合则更进一步：不再继承，而是把能力作为成员挂上去。
            
            ```js
            const Cached = (Base) => class extends Base {
              #cache = new Map();
              memo(key, fn) {
                if (!this.#cache.has(key)) this.#cache.set(key, fn());
                return this.#cache.get(key);
              }
            };
            class Model {}
            class User extends Cached(Model) {
              constructor(name) { super(); this.name = name; }
            }
            const u = new User('Ada');
            console.log(u.memo('x', () => 1 + 1));   // 2
            console.log(u instanceof Model, u instanceof User); // true true
            ```
            
            混入本质仍是继承链，层数一多，方法来源同样难以追踪，而且两个混入定义同名方法时会静默覆盖。组合的写法是「有一个」而不是「是一个」：把缓存器、序列化器作为独立对象注入，测试与替换都更简单。
            
            ```js
            const createCache = () => {
              const store = new Map();
              return {
                remember: (k, fn) => {          // 命中则复用，未命中才计算
                  if (!store.has(k)) store.set(k, fn());
                  return store.get(k);
                },
              };
            };
            class Profile {
              constructor(cache = createCache()) {
                this.cache = cache;            // 组合：能力作为成员
              }
              load(id) {
                return this.cache.remember(id, () => ({ id, name: 'Ada' }));
              }
            }
            const p = new Profile();
            console.log(p.load(1) === p.load(1));   // true，命中缓存
            ```
            
            ::: ok 选择的经验法则
            需求能用「是一个」描述、层次不超过两级、且变化点集中时用继承；出现第三层、或者子类只想复用一两个方法时，立刻换成组合与混入。框架里的插件、中间件、策略对象几乎都是组合的思路。
            :::
            
            ## 跨 realm 与多包场景下的 instanceof
            
            `instanceof` 依赖原型链的身份。同一份代码跑在两个 realm（iframe、Web Worker、`vm` 上下文）里，各自有独立的 `Array`、`Object` 构造器，原型链互不相通，`iframe.contentWindow.Array` 造出来的数组在宿主页判定为 `false`。多包场景同理：项目里同时装了 lodash 的多个版本，它们导出的类彼此也不是同一身份。
            
            ```js
            // 页面里嵌一个同源 iframe，取出它自己的 Array 构造器
            const iframe = document.createElement('iframe');
            document.body.append(iframe);
            const foreign = new iframe.contentWindow.Array(1, 2, 3);
            console.log(foreign instanceof Array);   // false，原型链来自另一 realm
            console.log(Array.isArray(foreign));     // true，依靠内部槽
            iframe.remove();
            ```
            
            结论很清楚：判断内置类型用专门的静态方法（`Array.isArray`、`Object.prototype.toString`），判断「具备某种能力」用鸭子类型（检测方法是否存在），只有判断「某个具体类的实例」时才依赖 `instanceof`，并且要在同 realm、同包实例的前提下。
            
            ```js
            const isThenable = (v) => v != null && typeof v.then === 'function';
            console.log(isThenable({ then() {} }));        // true
            console.log(isThenable(Promise.resolve()));    // true
            const describe = (v) => Object.prototype.toString.call(v).slice(8, -1);
            console.log([describe([]), describe({}), describe(null)].join(','));
            ```
            
            ## 小结
            
            - 每个函数都有 `prototype`，`new` 时它成为实例的原型；对象读取原型的推荐写法是 `Object.getPrototypeOf`，`__proto__` 只是历史访问器。
            - 属性读沿原型链上行直到 `null`，写永远落在对象自身；手工替换 `prototype` 会丢掉 `constructor`，`class` 会自动维护它。
            - `new` 的四步是：建新对象、设原型、以它为 `this` 执行构造器、按返回值决定结果；返回原始值被忽略，返回对象会替换结果。
            - `class` 不会被提升，实例方法挂在原型上且不可枚举，类字段在构造器体之前按顺序初始化，`static {}` 在定义时执行一次。
            - `#` 私有成员在语言层面隔离外部访问，可用 `#x in obj` 检测；`super()` 必须先于任何 `this` 访问，`super.method()` 的查找起点是父类原型。
            - `instanceof` 基于原型链身份，跨 realm 或多版本包会失效；判断内置类型用 `Array.isArray` 与 `toString` 标签，判断能力用鸭子类型。
            - `Object.setPrototypeOf` 会破坏引擎优化，需要无原型对象时用 `Object.create(null)` 一步建好。
            - 继承只用「是一个」且层次不超过两级；横切能力优先用混入，变化点多的场景直接改成组合，「有一个」比「是一个」更易替换与测试。
            
            ## 本关速查
            - prototype、__proto__ 与 getPrototypeOf
            - 原型链查找与 constructor 被破坏
            - new 运算符做了哪四件事
            - 原型式继承与 ES5 组合继承的问题
            
            > 本关改编自《JavaScript 学习手册》第 06 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            const arr = [1, 2, 3];
            console.log(arr.toString());  // '1,2,3'，数组继承了 Object 的实现
            console.log(Object.getPrototypeOf(arr) === Array.prototype); // true
            """,
            DemoExpected: """
            1,2,3
            true
            """,
            DemoSource: "auto:block1",
            Diagram: "js-prototype",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Guide/Using_classes", "MDN：使用类", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Global_Objects/Object/prototype", "MDN：原型链", "事实核对"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 7,
            Key: "javascript/07-modules",
            Title: "模块、解构与 DOM",
            Summary: "ESM 的 import/export 与模块解析、CommonJS 的差异、模块循环依赖、动态 import 与代码分割；解构模式进阶、可选链与空值合并。",
            BodyMd: """
            > 导读：ESM 的 import/export 与模块解析、CommonJS 的差异、模块循环依赖、动态 import 与代码分割；解构模式进阶、可选链与空值合并。
            
            ![客栈小剧场 · 模块、解构与 DOM](course/javascript/07-modules.png)
            
            ![概念图解](course/diagrams/js-modules.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            把一段跑得好好的脚本改成模块，最常见的两个报错是 `Cannot use import statement outside a module` 和 `Warning: To load an ES module, set "type": "module"`。浏览器和 Node 默认都按传统脚本或 CommonJS 解析文件，`import` 是模块才有的语法，不告诉运行时「这是个模块」，语法在第一行就失败。
            
            ```html
            <script type="module" src="./app.js"></script>
            ```
            
            ```json
            { "name": "demo", "private": true, "type": "module" }
            ```
            
            第一段让浏览器把 `app.js` 当 ES 模块加载，第二段让 Node 把 `.js` 文件当 ESM 处理。模块化决定了作用域边界、加载顺序与循环依赖的处理方式，也决定了代码能否被工具静态分析与树摇。本章后半段接着讲解构的进阶用法与 DOM 的现代操作方式，事件的细节留到下一章。
            
            ## ESM 的导出与导入形式
            
            ESM 用 `export` 声明公开接口，用 `import` 建立静态链接。改动只在定义处发生，导入方拿到的永远是实时绑定：导出方重新赋值，导入方立即看到新值，而不是一份拷贝。
            
            ```js
            export const PI = 3.14;                 // 命名导出
            export const square = (n) => n * n;
            export function add(a, b) { return a + b; }
            export default function mul(a, b) {     // 默认导出
              return a * b;
            }
            export class Vector {}
            ```
            
            ```js
            import mul, { PI, add as plus, Vector } from './math.js';
            import * as math from './math.js';
            console.log(mul(2, 3), plus(PI, 1));    // 6 4.140000000000001
            console.log(math.add(1, 2), math.default(1, 2)); // 3 2
            ```
            
            导入语句会被整体提升，`import` 写在文件末尾也照样先执行；它也不能出现在 `if` 或函数体里，因为模块的依赖关系必须在代码执行前就确定。`import * as math` 得到命名空间对象，默认导出挂在 `math.default` 上。需要按条件加载时用 `import()`，它返回 `Promise`，可以放在任何位置。
            
            | 形式 | 写法 | 说明 |
            | --- | --- | --- |
            | 命名导出 | `export const x = 1` | 可多个，导入名必须对应 |
            | 重命名导入 | `import { x as y }` | 可在导入处改别名 |
            | 默认导出 | `export default fn` | 每个模块最多一个 |
            | 全部导入 | `import * as ns` | 命名空间对象，含 `default` |
            | 只执行 | `import './side-effect.js'` | 不引入绑定，只跑副作用 |
            | 动态导入 | `await import('./x.js')` | 返回命名空间对象的 Promise |
            | 再导出 | `export * from './a.js'` | 转发命名导出，不含 `default` |
            
            `export *` 不转发 `default`，需要转发时显式写 `export { default } from './a.js'`。用 `as` 可以同时导出两次别名的 `default`。入口文件常写 `export * from` 把若干子模块聚合成一个统一出口，框架的入口文件大量使用这种手法。
            
            ## 动态导入与代码分割
            
            `import()` 是函数，返回 Promise，常用于路由级懒加载、按需加载重型依赖、以及在 `if` 里加载浏览器能力差异模块。打包器看到 `import()` 会把它切成独立的 chunk，只有真正执行到这一行时才会下载。
            
            ```js
            async function initChart() {
              const { default: Chart } = await import('./chart.js');
              return new Chart(document.querySelector('#chart'));
            }
            async function loader() {                 // 能力检测后再加载
              if (!('IntersectionObserver' in window)) {
                await import('intersection-observer-polyfill');
              }
              return initChart();
            }
            loader().then((c) => console.log(typeof c)).catch(console.error);
            ```
            
            动态导入的路径如果是变量（`import(\`./locales/${lang}.js\`)`），打包器无法完全静态分析，会退化成把整个目录打成一个包，切分效果消失。需要按语言拆分时，写成可枚举的映射，让工具能看出所有可能的路径。
            
            ## 模块解析、裸标识符与导入映射
            
            `./math.js` 是相对路径，以 `/` 开头是根路径，`https://` 是完整 URL，三种写法都明确指向文件。`import x from 'lodash'` 这样不带前缀的写法叫裸标识符，浏览器原生不支持，交给打包器或导入映射处理。
            
            ```html
            <script type="importmap">
            {
              "imports": {
                "lodash-es": "https://esm.sh/lodash-es@4.17.21",
                "lodash-es/": "https://esm.sh/lodash-es@4.17.21/"
              }
            }
            </script>
            ```
            
            导入映射必须出现在第一个模块脚本之前，键以 `/` 结尾表示前缀映射，`"lodash-es/"` 那条让子路径也能正确解析。它让纯手写的静态页面也能写裸标识符，常用于演示页与免构建的原型。浏览器与 Node 都要求相对导入写明扩展名，省略扩展名的写法只有打包器会帮忙补齐。
            
            ::: tip 浏览器 ESM 的几个限制
            `file://` 协议下模块会被 CORS 拦下，需要起一个本地静态服务器；模块默认延迟执行（等同 `defer`），并在严格模式与独立作用域中运行，顶层 `this` 是 `undefined` 而不是 `window`。
            :::
            
            ## 模块的求值一次、循环依赖与顶层 await
            
            模块只求值一次。即使被多个文件导入，模块体也只执行一遍，之后共享同一份实例。循环依赖不会被禁止：对方模块体执行完之前，导入的绑定已经存在但尚未初始化，此时读取会抛暂时性死区错误。
            
            ```js
            import { bName } from './b.js';
            export const aName = 'A';
            console.log('a 执行', bName);       // 顺序执行完 b 之后才轮到
            ```
            
            ```js
            import { aName } from './a.js';
            export const bName = 'B';
            console.log('b 执行');
            ```
            
            入口 `a.js` 开始执行，遇到导入先求值 `b.js`；`b.js` 又导入 `a.js`，发现对方正在求值，于是直接拿到尚未完成的绑定继续往下跑，打印 `'b 执行'`，随后回到 `a.js` 打印 `'a 执行 B'`。如果 `b.js` 在模块顶层读取 `aName`，拿到的就是未初始化的绑定，直接抛错。把依赖改成函数调用、延迟到运行时再读取，就能绕开这个问题。
            
            顶层 `await` 是模块独有的能力，它让整个模块的求值变成异步，导入这个模块的文件会等到它完成。
            
            ```js
            const res = await fetch('/api/config');   // 顶层 await
            export const config = await res.json();
            ```
            
            ```js
            import { config } from './config.js';     // 等到 config.js 完成
            console.log(config.theme);
            ```
            
            顶层 `await` 只能出现在模块里，CommonJS 与普通脚本中都会报语法错误。它适合加载配置、初始化数据库连接等一次性准备工作，但会让依赖链上的所有模块都被推迟，滥用会让首屏变慢。
            
            ## CommonJS 与 ESM 的差异
            
            CommonJS 是 Node 早期的模块系统：用 `require()` 同步加载，`module.exports` 与 `exports` 导出对象，`__dirname`、`__filename` 提供路径信息，每个文件是一个独立的函数作用域，顶层 `this` 指向 `module.exports`。
            
            ```js
            const path = require('node:path');
            exports.name = 'cjs';
            module.exports.say = () => `from ${__filename}`;
            module.exports.dir = path.resolve(__dirname);
            console.log(this === module.exports);        // true
            console.log(require('node:path') === path);  // true，模块缓存
            ```
            
            `exports` 只是 `module.exports` 的初始引用，直接给 `exports` 赋值（`exports = {...}`）不会改变导出结果，必须写 `module.exports = {...}`。`require` 同步读取文件并执行，返回值被缓存，同一路径第二次调用直接拿缓存。
            
            | 维度 | CommonJS | ESM |
            | --- | --- | --- |
            | 语法 | `require` 与 `module.exports` | `import` 与 `export` |
            | 加载时机 | 运行时同步加载 | 解析期静态链接 |
            | 顶层 `this` | `module.exports` | `undefined` |
            | 严格模式 | 默认不开启 | 始终开启 |
            | 插值路径 | `__dirname`、`__filename` | `import.meta.url` |
            | 动态加载 | `require()` 任意位置 | `import()` 返回 Promise |
            | 树摇 | 几乎无法静态分析 | 打包器可静态分析 |
            
            ESM 文件中拿不到 `__dirname`，需要自己从 `import.meta.url` 推导。
            
            ```js
            import { fileURLToPath } from 'node:url';
            import { dirname } from 'node:path';
            
            const __filename = fileURLToPath(import.meta.url);
            const __dirname = dirname(__filename);
            console.log(__filename, import.meta.url.startsWith('file:'));
            ```
            
            ::: warn 不要在 CommonJS 里 require 静态 ESM
            新版 Node 支持从 ESM 里 `require` 同步模块，但反过来在 CommonJS 里 `require` 一个含顶层 `await` 的 ESM 文件会直接抛错，只能改用 `import()`。项目里两种格式混用时，统一看 `package.json` 的 `"type"` 字段与文件扩展名（`.mjs` 强制 ESM，`.cjs` 强制 CommonJS）。
            :::
            
            ## 打包器如何弥合两种模块
            
            Vite、Webpack、Rollup、esbuild 都做了同一件事：把两种语法统一成内部模块图，再做依赖分析、转换与输出。开发阶段 Vite 把裸标识符重写成 `/node_modules/.vite/deps/...` 的预构建产物，生产阶段则把模块合并成少数几个 chunk。
            
            ```bash
            npm create vite@latest demo -- --template vanilla
            cd demo && npm i && npm run dev
            npx vite build
            ```
            
            构建产物里，`import()` 被转成按 chunk 拆分的加载器，`require` 被包装成函数调用，`__dirname` 在多格式输出时由插件注入。这也解释了为什么同一种代码既能跑在 Node 的 CommonJS 项目里，也能跑在浏览器里：真正执行前，语法已经换成目标环境认识的形式。
            
            ## 解构模式进阶
            
            上一章讲过解构的基础，这里补四个容易踩的点：默认值的求值时机、解构中的剩余、交换变量、从返回值里取多个值。
            
            ```js
            const [a = 1, b = a + 1] = [];        // 默认值按顺序求值
            console.log(a, b);                    // 1 2
            let x = 1;
            let y = 2;
            [x, y] = [y, x];                      // 交换，不需要临时变量
            console.log(x, y);                    // 2 1
            const { id, ...rest } = { id: 7, name: 'Ada', age: 30 };
            console.log(rest);                    // { name: 'Ada', age: 30 }
            const [first, ...others] = 'Ada Lovelace Byron'.split(' ');
            console.log(first, others.join(' ')); // 'Ada' 'Lovelace Byron'
            ```
            
            默认值只在值严格等于 `undefined` 时生效；解构目标里的剩余必须是最后一个，收集的是浅拷贝；数组的解构与位置绑定，跳过的位置只能用逗号占位。解构与可选链可以配合，但可选链只是安全读取，不会补默认值，需要默认值仍然要靠解构的默认值或 `??`。
            
            ## 可选链与空值合并的组合
            
            接口返回的嵌套结构里任何一层都可能是空，`obj?.a?.b ?? fallback` 是处理这种情况的标准写法：`?.` 负责安全访问，`??` 负责缺失时的兜底，两者分工明确，也不会像 `||` 那样把 `0` 和 `''` 误判为缺失。
            
            ```js
            const response = { data: { user: { name: 'Ada', tags: [] } } };
            const tags = response.data?.user?.tags ?? [];
            console.log(tags.length);        // 0
            console.log(response.data?.user?.avatar ?? 'default.png');
            const count = { value: 0 }.value ?? 10;
            console.log(count);              // 0，不是 10
            const cfg = {};
            cfg.host ??= 'localhost';
            cfg.port ??= 8080;
            console.log(cfg.host, cfg.port);                // 'localhost' 8080
            ```
            
            可选链不能用在赋值左侧（`obj?.a = 1` 是语法错误），也不能直接调用一个可能不存在的方法而不加括号：`obj.fn?.()` 是「函数存在才调用」，`(obj.fn)?.()` 才是对结果做可选链。链太长时先把它拆成具名变量，阅读与调试都会轻松很多。
            
            ## DOM：选择元素与节点类型
            
            浏览器把 HTML 解析成一棵文档树，根是 `document`，页面上每个元素、文本、注释都是节点。常用选择 API 只有三个：`querySelector` 与 `querySelectorAll` 接受 CSS 选择器，`getElementById` 用 id 直接取，速度最快。
            
            ```js
            const nav = document.querySelector('nav.main');
            const items = document.querySelectorAll('.main li');
            console.log(nav.nodeType);           // 1，元素节点
            console.log(items.length);           // 只含元素子节点
            console.log(nav.firstChild.nodeType); // 3，文本节点也被算作子节点
            ```
            
            节点类型用 `nodeType` 判断：`1` 元素、`3` 文本、`8` 注释、`9` 文档、`11` 文档片段。实际业务几乎只操作元素节点，因此 `children`、`parentElement` 这一组「元素版」属性比 `childNodes`、`parentNode` 更省心；`querySelectorAll` 返回的是静态 `NodeList`，选择之后新增的元素不会出现在里面。
            
            ## textContent 与 innerHTML
            
            `textContent` 读写纯文本，`innerHTML` 读写 HTML 字符串。两者最关键的差别在安全：把用户输入拼进 `innerHTML` 就是 XSS 漏洞的入口，而 `textContent` 永远不会执行标签。
            
            ```js
            const box = document.querySelector('#box');
            const userInput = '<img src=x onerror="alert(1)">';
            box.textContent = userInput;      // 安全，按字面显示
            console.log(box.children.length); // 0，没有解析出元素
            
            const strong = document.createElement('strong');
            strong.textContent = '加粗';
            box.replaceChildren(strong);      // 只保留这一个子节点
            console.log(box.innerHTML);       // '<strong>加粗</strong>'
            ```
            
            拼接与显示用户内容时，优先用 `textContent`；需要富文本时，先经过白名单清洗（如 DOMPurify）再交给 `innerHTML`。`innerHTML` 还会触发页面的 HTML 解析器，频繁使用会让浏览器反复重排，批量插入应当用文档片段。
            
            ## 创建、插入与批量替换
            
            现代 DOM API 补齐了一批一次调用就能完成的操作：`append` 与 `prepend` 可一次插入多个节点或字符串，`before` 与 `after` 在自身前后插入，`replaceWith` 替换自身，`replaceChildren` 清空并替换全部子节点，`insertAdjacentHTML` 在指定位置插入 HTML 字符串。
            
            ```js
            const list = document.querySelector('#list');
            const fragment = document.createDocumentFragment();
            for (const name of ['Ada', 'Linus', 'Grace']) {
              const li = document.createElement('li');
              li.textContent = name;
              li.dataset.index = String(fragment.childNodes.length);
              fragment.append(li);
            }
            list.replaceChildren(fragment);           // 一次插入，只触发一次重排
            list.firstElementChild.after('插入在第二个之前');
            list.insertAdjacentHTML('beforeend', '<li class="new">new</li>');
            console.log(list.querySelectorAll('li').length); // 4
            ```
            
            文档片段是「脱离文档的容器」，往里面加节点不会触发布局，最后整体插入一次。与之相对，循环里逐个 `append` 到真实 DOM 会让浏览器重复计算样式与布局，元素一多就明显卡顿。`insertAdjacentHTML` 的四个位置参数是 `beforebegin`、`afterbegin`、`beforeend`、`afterend`，比拼接字符串再整体赋值更可控。
            
            ## dataset、classList 与表单读取
            
            `.data-user-id` 这类属性在 JS 里通过 `dataset` 读写，`data-user-id` 对应 `dataset.userId`，命名是驼峰转写。`classList` 提供 `add`、`remove`、`toggle`、`contains` 与 `replace`，比拼接 `className` 字符串安全得多。`form.elements` 是表单控件的集合，既可以用 `name` 索引，也可以用 `namedItem` 取值。
            
            ```js
            const card = document.querySelector('.card');
            card.dataset.userId = '42';
            console.log(card.getAttribute('data-user-id'));  // '42'
            card.classList.add('active');
            card.classList.toggle('active', true);           // 强制添加
            console.log(card.classList.contains('active'));  // true
            
            const form = document.querySelector('form');
            form.addEventListener('submit', (e) => {
              e.preventDefault();                            // 阻止默认提交
              console.log(Object.fromEntries(new FormData(form)));
              console.log(form.elements.age.value);          // 按名字取控件
            });
            ```
            
            `form.elements` 是表单控件的集合，既可以用 `name` 索引，也可以用 `namedItem` 取值。`FormData` 会自动收集所有启用控件的值，多选框与文件字段也在其列，转成对象时用 `Object.fromEntries(data)` 最省事；需要处理重复字段名时，遍历 `entries()` 自行归并。输入框的 `value` 永远返回字符串，数字字段记得显式转换。
            
            ::: note 后续阅读
            本章只覆盖了 DOM 的读取与写入。事件监听、捕获与冒泡、事件委托、表单校验、`fetch` 请求、`IntersectionObserver` 与其他浏览器 API，都在第 08 章「事件、DOM 与浏览器 API」里展开；`MutationObserver` 与渲染性能的关系则在第 12 章。
            :::
            
            ## 小结
            
            - ESM 用静态的 `import` 与 `export` 建立依赖，导入得到的是实时绑定；导入声明会被提升且必须在顶层，条件加载与懒加载交给动态 `import()`。
            - `export *` 不转发 `default`，需要转发时显式写 `export { default } from`；入口聚合文件大量使用再导出。
            - 裸标识符需要打包器或导入映射解析，浏览器与 Node 都要求相对导入写明扩展名，`file://` 下模块会被 CORS 拦住。
            - 模块只求值一次，循环依赖时对方绑定可能尚未初始化；顶层 `await` 让整个模块异步完成，也让依赖它的模块一起推迟。
            - CommonJS 同步加载、顶层 `this` 是 `module.exports`、有 `__dirname`；ESM 始终严格模式，用 `import.meta.url` 推导路径，`package.json` 的 `type` 字段决定 `.js` 的解析方式。
            - 打包器把两种模块语法统一成模块图再做切分，`import()` 的路径若为变量，代码分割会退化为整包加载。
            - 解构默认值按顺序求值且只对 `undefined` 生效，剩余元素是浅拷贝，`[a, b] = [b, a]` 可以无临时变量交换；`?.` 配 `??` 处理嵌套缺失比 `||` 更准确。
            - DOM 读取优先 `querySelector`，写入优先 `textContent`；批量插入用文档片段加 `replaceChildren`，属性用 `dataset` 与 `classList`，表单用 `FormData` 收集。
            
            ## 本关速查
            - ESM 的导出与导入形式
            - 动态导入与代码分割
            - 模块解析、裸标识符与导入映射
            - 模块的求值一次、循环依赖与顶层 await
            
            > 本关改编自《JavaScript 学习手册》第 07 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            const path = require('node:path');
            exports.name = 'cjs';
            module.exports.say = () => `from ${__filename}`;
            module.exports.dir = path.resolve(__dirname);
            console.log(this === module.exports);        // true
            console.log(require('node:path') === path);  // true，模块缓存
            """,
            DemoExpected: """
            true
            true
            """,
            DemoSource: "auto:block11",
            Diagram: "js-modules",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Guide/Modules", "MDN：模块", "讲法参考"),
                new("https://nodejs.org/api/modules.html", "Node.js：模块", "事实核对"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 8,
            Key: "javascript/08-events",
            Title: "事件、DOM 与浏览器 API",
            Summary: "DOM 选择与操作、事件流（捕获/冒泡）、事件委托、防抖节流、fetch 与 AbortController、Web Storage、History 与 URL API、Canvas 与观察器。",
            BodyMd: """
            > 导读：DOM 选择与操作、事件流（捕获/冒泡）、事件委托、防抖节流、fetch 与 AbortController、Web Storage、History 与 URL API、Canvas 与观察器。
            
            ![客栈小剧场 · 事件、DOM 与浏览器 API](course/javascript/08-events.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            一个列表页放了两千条数据，每条都挂一个点击监听，滚动时页面明显发涩。排查后发现问题不在渲染数量，而在于每次滚动触发重新渲染时，监听器只增不减：旧节点被移除，事件对象仍握着对它的引用，内存一路上涨，第二次进入这个页面时旧监听还在响应点击。这类问题几乎都指向同一组知识：事件在 DOM 树里到底怎么流动，监听器与节点的生命周期是什么关系，浏览器 API 的边界又在哪里。
            
            下面以一次真实点击为线索，依次拆开事件流、事件委托、自定义事件、输入事件、网络请求、存储与路由，最后落到观察器与坐标系统这些高频使用却常被误解的接口。每个接口都会给出可运行的示例与边界条件，因为浏览器 API 的坑几乎都藏在边界上。
            
            一个反复出现的前提值得先说清楚：JavaScript 在浏览器里并不是孤立的语言实现，它运行在一个由规范的 HTML 事件循环与渲染管线驱动的宿主中。`document`、`window`、`fetch`、`localStorage` 都不是语言标准的一部分，而是 Web 平台（WHATWG 与 W3C 一系列规范）提供的宿主对象。语言本身只规定了对象、函数、原型与错误，至于「点击时先派发给谁」「Promise 回调在什么时候执行」「布局在什么时候计算」，全部由平台规范描述。许多被认为「JavaScript 很奇怪」的现象，其实是被规范精确规定的行为，理解了规范给出的顺序，这些现象就不再是玄学。规范还保证了可预测性：不同浏览器实现之间，事件顺序、微任务清空时机、渲染提交时刻都对得上，差异主要集中在布局与滚动的像素级结果上。
            
            同样的思路也适用于「为什么这段代码在我的浏览器里正常、在别的环境里报错」。浏览器全局对象并不是所有环境都有：服务端渲染时页面里没有 `window` 与 `document`，Web Worker 里没有 `document` 但也没有 `localStorage`，小节脚本里连 `fetch` 都要经过 CORS 校验。编写通用模块时，先判断能力再调用，比到处用 `try/catch` 掩盖问题更可靠。
            
            
            这也解释了为什么同类 bug 总是成群出现：DOM 操作、事件、网络、存储、路由共享同一套宿主语义，任何一处用错都会沿着调用链放大。例如把 `fetch` 放进渲染循环、在重复渲染时叠加监听、在 `scroll` 事件里交替读写布局，这三类问题表面互不相干，实际根源都是没有分清「同步代码在什么时刻运行」与「浏览器在什么时刻提交结果」。下文介绍每个 API 时会标注它的执行时机与失败模式，这些标注比签名更值得记住。
            
            示例默认运行在现代浏览器中。`document`、`window`、`fetch`、`localStorage` 这些全局对象在 Node.js 里并不存在，在浏览器控制台或页面的模块脚本里粘贴运行才能看到完整效果；涉及网络请求的示例假定存在同源接口，只验证事件与 DOM 时用本地静态页面即可。第 02 章介绍过 DevTools，本章会反复用到 Console 与 Network 面板，建议边读边试。
            
            ## 一次点击在 DOM 树里走了多远
            
            在页面上点一下，浏览器并不会只通知被点中的那个元素。事件从 `Window` 出发，沿祖先链一路向下到达目标，再原路返回，这就是事件流的三个阶段：捕获（capture）、目标（target）、冒泡（bubble）。假设页面里有这样一层结构：
            
            ```html
            <div id="outer">
              <button id="inner">
                <span id="label">提交</span>
              </button>
            </div>
            ```
            
            给两层容器各挂捕获与冒泡监听，打印 `eventPhase`（1 捕获、2 目标、3 冒泡），点击 `span`：
            
            ```js
            const outer = document.getElementById('outer');
            const inner = document.getElementById('inner');
            const log = (tag) => (e) => {
              console.log(tag, e.eventPhase, e.target.tagName);
            };
            
            outer.addEventListener('click', log('outer-捕获'), true);
            outer.addEventListener('click', log('outer-冒泡'));
            inner.addEventListener('click', log('inner-捕获'), true);
            inner.addEventListener('click', log('inner-冒泡'));
            
            // 输出顺序（目标元素是 SPAN）：
            // outer-捕获 1  从 window 向下，先经过外层容器的捕获阶段
            // inner-捕获 1  到达 button 的捕获阶段
            // inner-冒泡 2  目标本身，捕获与冒泡监听都按注册顺序触发
            // outer-冒泡 3  沿祖先链向上冒泡
            ```
            
            几个容易记错的细节：
            
            - 目标元素上，捕获与冒泡两种监听都会触发，顺序只取决于**注册顺序**，与 `capture` 参数无关，此时 `eventPhase` 都是 2。
            - 冒泡的终点是 `document`，再往上是 `window`，所以挂在 `window` 上的冒泡监听能收到页面上几乎全部事件。
            - 不是所有事件都冒泡：`focus`、`blur`、`mouseenter`、`mouseleave`、`load` 都不冒泡，元素上的 `scroll` 也不冒泡。需要委托时改用 `focusin`、`focusout`、`pointerover` 这些可冒泡的近亲。
            - 阴影 DOM 内的事件默认止步于组件边界，加上 `composed: true` 才会穿透到宿主之外。
            
            ### addEventListener 的三个选项
            
            `addEventListener(type, listener, options)` 的第三个参数可以是布尔值（等价于 `{ capture }`），也可以是选项对象：
            
            ```js
            const btn = document.querySelector('#save');
            
            // capture：在捕获阶段触发，适合拦截面板外的点击
            btn.addEventListener('click', onSave, { capture: true });
            
            // once：触发一次后自动移除，省去手写 removeEventListener
            document.getElementById('agree').addEventListener('click', () => {
              console.log('协议已确认');
            }, { once: true });
            
            // passive：承诺不在回调里调用 preventDefault，浏览器立即滚动
            window.addEventListener('touchmove', onMove, { passive: true });
            
            // signal：一个 AbortController 统一移除一组监听
            const ac = new AbortController();
            document.addEventListener('keydown', onKey, { signal: ac.signal });
            
            function destroy() {
              ac.abort(); // 绑定在 ac.signal 上的所有监听一次性失效
            }
            ```
            
            ::: warn passive 与 preventDefault 互斥
            在 `passive: true` 的监听里调用 `preventDefault()` 不生效，控制台会给出警告，滚动照常发生。需要阻止滚动时，要么去掉 `passive`，要么改用 CSS 的 `touch-action` 或 `overscroll-behavior`，后者不参与主线程判断，效果更稳定。
            :::
            
            ### target 与 currentTarget 不是一回事
            
            `event.target` 是最初被点中的元素，事件流全程不变；`event.currentTarget` 是当前正在执行监听的那一层，等同于普通函数回调里的 `this`。箭头函数没有自己的 `this`，所以回调一旦写成箭头函数，就只能依靠 `currentTarget` 判断归属。它在事件分发结束后会被置为 `null`，想在异步里使用必须提前保存。
            
            ```js
            const list = document.querySelector('#list');
            
            list.addEventListener('click', function (e) {
              // 只有点到 list 的空白区域时两者才相等
              console.log(e.target === e.currentTarget);
              const btn = e.target.closest('button[data-id]');
              if (!btn || !this.contains(btn)) return; // 过滤越界点击
              requestAnimationFrame(() => {
                // 此刻 e.currentTarget 已是 null，提前捕获的 btn 才可靠
                btn.textContent = '已选';
              });
            });
            ```
            
            ## preventDefault 与 stopPropagation 是两种不同的意图
            
            这是最容易混淆的一对方法。它们作用在完全不同的对象上：一个管浏览器默认行为，一个管事件传播路径。
            
            | 方法 | 作用对象 | 效果 | 典型场景 |
            | --- | --- | --- | --- |
            | `preventDefault()` | 浏览器默认行为 | 取消默认行为 | 表单提交、跳转 |
            | `stopPropagation()` | 事件传播路径 | 默认行为照常执行，传播到此为止 | 弹窗内部点击不触发遮罩关闭 |
            | `stopImmediatePropagation()` | 传播路径与同元素监听队列 | 后续监听一并跳过 | 插件抢占同一事件 |
            
            `preventDefault()` 并非总能成功：在 `passive` 监听里、在事件分发完成后再调用，都会被忽略。判断是否已被取消应当读 `e.defaultPrevented`，而不是靠自己的局部变量猜测。
            
            `stopImmediatePropagation()` 往往意味着设计出了问题。它让代码之间形成隐式依赖：别人在你之后注册的监听永远不会执行，且没有任何提示。需要表达「这块区域由我处理」，更清晰的做法是在委托回调里判断职责归属，或用自定义事件做内部通信，而不是把事件流掐断。
            
            ::: key 两个方法的默认行为速查
            `preventDefault` 只影响浏览器动作，不影响任何监听；`stopPropagation` 只截断后续传播，不影响默认动作。需要同时做到两件事（例如在 SPA 中接管链接点击并阻止跳转）时必须两个都调用，漏掉任一个都会得到看似奇怪的结果：页面跳走了，或者弹窗没有关闭。
            :::
            
            ::: danger 三种高频误用
            其一，全局拦截 `click` 并 `preventDefault` 来接管 SPA 链接，结果 `Ctrl+Click` 新开标签、中键点击全部失效，应先判断修饰键再放行。其二，用 `stopPropagation` 解决「点弹窗内部却关掉了弹窗」，其实遮罩的关闭逻辑只需判断 `e.target === e.currentTarget`。其三，在委托回调里对任意目标 `preventDefault`，把复选框和输入框一起变哑，应先 `closest` 判断再决定。
            :::
            
            ## 事件委托：一个监听管一片区域
            
            事件委托利用冒泡，把监听挂在稳定的父容器上，靠 `target` 反查真实来源。它解决三个问题：动态插入的节点无需重新绑定；监听数量从 N 降到 1，内存与注册开销同时下降；统一入口让埋点、权限判断等横切逻辑更集中。
            
            ```js
            function delegate(root, selector, type, handler) {
              const onEvent = (e) => {
                const origin = e.target.closest(selector);
                if (!origin || !root.contains(origin)) return; // 已被移出或越界
                handler.call(origin, e, origin);
              };
              root.addEventListener(type, onEvent);
              return () => root.removeEventListener(type, onEvent); // 交给调用方回收
            }
            
            const table = document.querySelector('#orders');
            const off = delegate(table, 'button[data-action]', 'click', (e, btn) => {
              const id = btn.closest('tr').dataset.id;
              console.log('订单', id, '操作', btn.dataset.action);
            });
            
            // 之后用 innerHTML 整体替换表格内容，监听依然有效
            ```
            
            委托也有边界，硬用会带来新问题：
            
            - `closest` 每次触发都要沿祖先链查找，深层嵌套配合高频事件（`pointermove`、`input`）时开销不可忽略。
            - 不冒泡的事件无法委托，`focus`、`blur`、`mouseenter` 需要换用可冒泡变体，或直接绑定在目标上。
            - 带明显生命周期与状态的交互（拖拽、文件上传）更适合在元素上成对绑定与清理，改成委托反而让「谁在监听」变得隐蔽。
            - 委托挂在 `document` 上最容易被别人 `stopPropagation` 打断，优先挂在离元素最近的稳定祖先。
            - 事件频繁重建缓存时，在委托回调里做 DOM 查询并不比直接绑定便宜。
            
            ### 委托的生命周期要自己管
            
            委托把「绑定」集中了，却不自动解决「何时解绑」。单页应用切换路由时，如果容器本身被复用到另一个页面，旧页面的委托回调仍然挂着，新页面再挂一次，就变成同一操作执行两遍。可靠的做法是让每个页面模块返回自己的卸载函数，并在路由切换时统一调用：
            
            ```js
            function mountPage(root) {
              const aborter = new AbortController();
              const { signal } = aborter;
            
              root.addEventListener('click', onRowClick, { signal });
              root.addEventListener('change', onFilter, { signal });
              return () => aborter.abort();     // 路由离开时调用，一次性清理
            }
            
            function onRowClick(e) {
              const row = e.target.closest('tr[data-id]');
              if (!row) return;
              console.log('点击行', row.dataset.id);
            }
            
            function onFilter(e) {
              console.log('筛选条件变化', e.target.name, e.target.value);
            }
            ```
            
            ::: note 性能上真正值钱的是委托哪个事件
            把两千个 `click` 合并成一个监听，收益主要在内存与注册开销；但真正拖慢滚动的是 `scroll`、`pointermove` 这类高频事件。高频事件不要委托到 `document`，更不要在里面 `closest` 查找，而是用 `{ passive: true }` 加节流，在回调里只记录坐标，把 DOM 读写推迟到 `requestAnimationFrame` 中统一处理。
            :::
            
            ### 委托与 Shadow DOM
            
            现代组件库大量使用 Shadow DOM。事件从组件内部冒泡到宿主时，`event.target` 会被**重定向**为宿主元素，外部代码的 `closest` 找不到内部节点，`currentTarget` 也随之固定在宿主上。要穿透边界，事件需要带 `composed: true`，并经由 `event.composedPath()` 取完整路径再判断。跨到 `document` 做委托时，拿到的事件目标往往只是宿主，而非组件里的按钮；此时要么在组件内部完成委托，要么用 `composedPath()` 配合 `contains` 过滤。
            
            ## 自定义事件：让模块之间只靠事件说话
            
            `CustomEvent` 把业务语义写进 DOM 事件。它适合跨组件的松耦合通知：发送方不必知道谁在接收，接收方也不必知道是谁发起的。
            
            ```js
            const card = document.querySelector('#card-42');
            
            // 派发方：detail 存放业务数据
            card.dispatchEvent(new CustomEvent('cart:add', {
              bubbles: true,    // 允许祖先通过委托接收
              composed: true,   // 能穿透 Shadow DOM 边界
              cancelable: true, // 允许监听方阻止后续动作
              detail: { id: 42, price: 199 },
            }));
            
            // 接收方
            document.addEventListener('cart:add', (e) => {
              if (e.detail.price > 500) {
                e.preventDefault(); // 配合 cancelable 形成「能否添加」表决
                return;
              }
              console.log('加入购物车', e.detail);
            });
            ```
            
            ::: tip 命名与边界
            自定义事件名用「命名空间:动作」形式（如 `cart:add`），避免与原生事件撞车。构造时统一用 `new CustomEvent(...)`，不要用已废弃的 `document.createEvent('CustomEvent')`。`detail` 对象会跨模块传递引用，不要在 `detail` 里放可变的共享状态，否则会被监听方意外改写。
            :::
            
            ## 鼠标、键盘与指针：用对那一个 API
            
            老式代码里 `mousedown` 与 `touchstart` 并存，同一手势会触发两次逻辑。现代实现统一使用 Pointer Events：它把鼠标、触摸、手写笔合并成一套接口，还附带压力、指针类型等属性。拖拽用 `pointerdown` 配合 `setPointerCapture`，捕获指针后即使移出元素也仍能收到后续事件，不再需要全局监听兜底。
            
            `event.keyCode` 已经废弃，它返回与物理键位相关的数字，在不同键盘布局和移动输入法上都不可靠。判断按键一律使用 `event.key`，回车、方向键、字母都有明确的字符串值。输入法问题则是表单最常见的坑：用拼音打「你好」时按回车是在选字，而 `keydown` 会先收到这次回车，如果直接提交，用户永远选不出字；`input` 事件在组字期间也会持续触发，搜索联想会发出无意义的请求。因此 `keydown` 与 `input` 两个入口都要检查 `isComposing`。
            
            ```js
            const input = document.querySelector('#search');
            
            input.addEventListener('keydown', (e) => {
              if (e.isComposing) return;        // 组字中，回车属于输入法
              if (e.key === 'Enter') {
                e.preventDefault();
                submit(input.value);
              }
              if (e.key === 'Escape') input.blur();
            });
            
            input.addEventListener('compositionstart', () => {
              input.dataset.composing = 'true';
            });
            
            input.addEventListener('compositionend', () => {
              delete input.dataset.composing;
              submit(input.value);              // 组字结束才算一次有效输入
            });
            
            function submit(v) { console.log('submit', v); }
            ```
            
            ::: warn 输入的三个入口
            `keydown` 负责快捷键与回车提交，`input` 负责值变化（含粘贴、拖动、语音输入），`change` 只在值确实改变且失去焦点时触发。只监听 `keydown` 会漏掉粘贴；只监听 `input` 又会在组字中途触发。上层逻辑最好统一收敛到 `input`，并过滤 `isComposing`。
            :::
            
            ## 防抖与节流：控制处理频率
            
            `resize`、`scroll`、`input`、`pointermove` 的触发频率远高于业务需要。防抖（debounce）是「停下来之后才执行」，节流（throttle）是「固定间隔最多执行一次」，两者解决的问题不同。
            
            ```js
            function debounce(fn, wait = 200, opts = {}) {
              const { leading = false, trailing = true } = opts;
              let timer = null;
              let lastArgs = null;
              const debounced = function (...args) {
                lastArgs = [this, args];
                const atStart = leading && timer === null;
                clearTimeout(timer);              // 每次触发都重新计时
                timer = setTimeout(() => {
                  timer = null;
                  if (trailing && !atStart) fn.apply(...lastArgs);
                }, wait);
                if (atStart) fn.apply(this, args);
              };
              debounced.cancel = () => {
                clearTimeout(timer);
                timer = null;
              };
              debounced.flush = () => {
                if (lastArgs) fn.apply(...lastArgs);
                debounced.cancel();
              };
              return debounced;
            }
            
            const search = debounce((kw) => console.log('request', kw), 300);
            search('j');
            search('js');
            search('js ');
            // 只有 300ms 后的最后一次会真正发起请求
            ```
            
            ```js
            function throttle(fn, interval = 100, { leading = true } = {}) {
              let last = 0;
              let timer = null;
              return function (...args) {
                const now = Date.now();
                if (!last) last = leading ? now - interval : now;
                const remain = interval - (now - last);
                if (remain <= 0) {
                  clearTimeout(timer);            // 立即执行时取消待补的尾次
                  timer = null;
                  last = now;
                  fn.apply(this, args);
                } else if (!timer) {
                  timer = setTimeout(() => {      // 补一次尾部执行
                    last = Date.now();
                    timer = null;
                    fn.apply(this, args);
                  }, remain);
                }
              };
            }
            
            const onScroll = throttle(() => console.log('scroll'), 100);
            window.addEventListener('scroll', onScroll, { passive: true });
            ```
            
            两者都附带 `cancel` 语义：组件卸载时必须调用，否则待触发的定时器仍会执行，访问到已经移除的节点。若不便返回控制函数，可让内部改用 `AbortSignal` 能感知的写法，或把定时器 id 记在实例字段上，在 `disconnectedCallback` 之类的生命周期钩子里统一清理。
            
            选择哪一个，取决于「忽略中间触发是否会破坏结果」：搜索联想、表单校验用防抖 300–500ms，等用户停止输入再发请求；滚动定位、吸顶判断用节流 100–200ms 并配合 `passive`，让过程中持续跟随；窗口尺寸调整因重排昂贵宜用防抖；按钮防重复提交则必须同时加禁用态，防抖无法代替幂等。
            
            实践中还有一个容易被忽略的组合：滚动事件里读取布局。`scroll` 本身已经在主线程执行，若回调里调用 `getBoundingClientRect` 再写 DOM，就会形成「读—写—读—写」的模式，触发多次强制同步布局。正确姿势是回调里只记录最新的 `scrollY`，把真正的计算放进 `requestAnimationFrame`，让浏览器先把该做的事情做完；在只需要知道「元素是否可见」的场景下，干脆交给 `IntersectionObserver`。
            
            ```js
            function debouncedSearch(request, wait = 300) {
              let timer = null;
              let controller = null;
              const run = (...args) => {
                controller?.abort();            // 新输入到来，取消旧请求
                controller = new AbortController();
                request(args).catch((err) => {
                  if (err.name !== 'AbortError') console.error(err);
                });
              };
              return (...args) => {
                clearTimeout(timer);
                timer = setTimeout(() => run(...args), wait);
              };
            }
            
            const search = debouncedSearch(([kw]) => {
              console.log('发起请求', kw);
              return Promise.resolve();
            });
            search('vue');
            search('vue 3');
            // 只有 300ms 后的一次请求会真正发出
            ```
            
            防抖解决「输入太密」，取消解决「结果过期」，两者结合才是完整的搜索框体验；缺少取消时，用户快速输入会留下一串无意义的请求，服务端日志也会因此被污染。
            
            ::: key 容易被忽视的一点
            很多防抖库默认 `trailing: true` 却没有 `flush()`，组件卸载前最后一次输入永远不会提交。此外，请求类场景如果能取消，优先用 `AbortController` 取消旧请求，比用延迟赌「用户已经输完」更可靠。
            :::
            
            ## 表单校验：让浏览器做一部分工作
            
            表单事件各有精确语义：`input` 在值每次变化时触发，`change` 在值确实改变且失去焦点或回车确认时触发，`submit` 在表单提交时触发。现代表单 API 让校验不再散落成手写 if：`checkValidity()` 触发约束校验，`validity` 给出具体原因，`reportValidity()` 展示原生提示，`setCustomValidity()` 注入自定义错误。
            
            ```js
            const form = document.querySelector('#signup');
            const email = form.elements.email;   // 用 elements 命名访问更稳
            const tip = document.querySelector('#email-tip');
            
            email.addEventListener('blur', () => {
              const ok = email.checkValidity();  // 依赖 required、type="email"
              tip.textContent = ok ? '' : '邮箱格式不正确';
              email.setAttribute('aria-invalid', String(!ok));
            });
            
            form.addEventListener('submit', (e) => {
              e.preventDefault();                // 接管流程，改走 fetch 而非整页刷新
              const data = new FormData(form);   // 按 name 收集，支持文件字段
              const payload = Object.fromEntries(data);
              console.log(payload, data.get('avatar'));
            });
            ```
            
            ::: warn 程序化提交绕开监听
            `form.submit()` 不会触发 `submit` 事件，因此监听 `submit` 只能拦截用户触发的提交，拦不住脚本提交。需要统一入口时，把提交逻辑封装成一个 `handleSubmit()`，让按钮与脚本都走它。另外，单输入框表单里回车即提交，多行文本框里回车是换行，这是规范行为而非缺陷。
            :::
            
            ## fetch：错误不会自动 reject
            
            `fetch` 是本章讨论度最高、误解也最多的接口。只有**网络层失败**（断网、DNS 失败、CORS 被拦截）才让返回的 Promise 拒绝；HTTP 4xx 与 5xx 都会正常 resolve，只是 `response.ok` 为 `false`。也就是说，一个 500 响应默认会被当成成功。
            
            ```js
            async function getUser(id) {
              const res = await fetch(`/api/users/${id}`, {
                headers: { Accept: 'application/json' },
              });
              if (!res.ok) {                     // 必须手动判断状态码
                throw new Error(`HTTP ${res.status}: ${await res.text()}`);
              }
              return res.json();
            }
            ```
            
            `Response` 上最常打交道的成员是 `ok`、`status`、`statusText`，读取与转换则用 `json()`、`text()`、`blob()`、`formData()` 与 `arrayBuffer()`。这组读取方法都消耗 body 流，只能成功调用一次；需要读两次时先 `res.clone()`，处理流式响应时直接消费 `res.body`。状态码为 0 通常表示请求被跨域策略拦截。
            
            ::: danger 一次响应只能读一次 body
            调用过 `res.json()` 之后再调用 `res.text()` 会抛出 `TypeError: body used already`。要在日志里打印原始文本又要解析，必须在第一次读取前 `res.clone()`。这个错误在开发环境常被吞掉，上线后才暴露。
            :::
            
            ### 用 AbortController 做超时
            
            `fetch` 本身没有超时参数。常见的「3 秒超时」需要用 `AbortController` 主动 abort：
            
            ```js
            async function fetchWithTimeout(url, { timeout = 5000, ...init } = {}) {
              const ac = new AbortController();
              const timer = setTimeout(() => ac.abort(new Error('超时')), timeout);
              try {
                const res = await fetch(url, { ...init, signal: ac.signal });
                if (!res.ok) throw new Error(`HTTP ${res.status}`);
                return res;
              } finally {
                clearTimeout(timer);            // 成功时也要清理，否则定时器泄漏
              }
            }
            
            // 内置替代：超时信号与用户取消信号可合并
            const signal = AbortSignal.any([
              AbortSignal.timeout(5000),
              ac.signal,
            ]);
            ```
            
            `AbortSignal` 一旦被 abort 就不能重置，复用超时逻辑必须每次新建。`AbortSignal.timeout(ms)` 在超时后以 `TimeoutError` 拒绝，`AbortSignal.any([...])` 则能把多个取消源合并成一个。更细的一点是错误类型：区分「用户主动取消」与「超时」时，读 `signal.reason` 自行判断，不要只看错误信息文本。很多项目把取消包装成统一的业务错误码，但取消本质上不是失败，上层的错误上报应当把它过滤掉，否则用户每次切页都会产生一条假告警。另一个细节是响应体不会因为 `ok` 而自动消费，若只关心状态码就返回 `fetch` 的结果而不解析，能让后续逻辑自行决定读取方式。
            
            ### 并发请求与取消
            
            顺序 `await` 会让请求排队，本来 200ms 能完成的三个请求要花 600ms。彼此独立的请求应当同时发出：
            
            ```js
            const ac = new AbortController();
            const urls = ['/api/user', '/api/orders', '/api/coupons'];
            
            // 三个请求同时发出，全部完成后拿到结果数组
            const results = await Promise.all(
              urls.map((u) => fetch(u, { signal: ac.signal }).then((r) => r.json())),
            );
            
            // 任一项失败即整体失败，其余请求不会自动取消
            try {
              await Promise.all(urls.map((u) => fetch(u).then(check)));
            } catch (err) {
              ac.abort();                        // 失败时手动取消其余请求
            }
            ```
            
            部分失败也要用结果时选 `Promise.allSettled`；需要限制并发数时不能一把梭，要手写请求池或使用成熟的限流库，具体实现放在异步编程一章。同一页面重复请求同一接口时，把进行中的 Promise 按 URL 缓存几帧，能让并发请求自然合并。
            
            ## 存储：localStorage 与 sessionStorage 的真实约束
            
            Web Storage 提供同步键值存储，API 简单，但用之前必须接受三条硬约束：
            
            - **同步阻塞**：读写发生在主线程，数据越多、越大，阻塞越明显，循环里反复 `getItem` 是常见的卡顿源。
            - **只能存字符串**：数字、布尔、对象都要序列化，`JSON.stringify` 会丢掉 `undefined`、函数与 `Symbol`，`Map`、`Set` 会变成 `{}`。
            - **容量约 5MB**：超出会抛 `QuotaExceededError`，隐私模式下写入也可能直接抛错，必须 try/catch。
            
            在 Web Storage 与 Cookie 之间做选择时，记住几个关键差异即可：`localStorage` 永久保存但同源共享，`sessionStorage` 只在当前标签页存活，Cookie 容量约 4KB 且会随每个请求发送。三者都是同步接口，`localStorage` 与 `sessionStorage` 在主线程上读写，数据量大时会直接拖慢交互。
            
            ```js
            const KEY = 'handbook:settings';
            
            function readSettings(fallback) {
              try {
                const raw = localStorage.getItem(KEY);
                // JSON 被改坏或版本迁移后格式不符，都要兜底
                return raw ? JSON.parse(raw) : fallback;
              } catch {
                return fallback;
              }
            }
            
            function writeSettings(value) {
              try {
                localStorage.setItem(KEY, JSON.stringify(value));
              } catch (err) {
                console.warn('写入失败，可能超出配额', err.name);
              }
            }
            
            console.log(readSettings({ theme: 'light' }));
            ```
            
            ::: note 会话级数据的正确去处
            `sessionStorage` 不会跨标签页共享，适合存放「一次操作流程」的草稿与步骤状态；需要跨标签页同步的偏好放到 `localStorage` 并配合 `storage` 事件；超过 100KB 的结构化数据应交给 IndexedDB，那里原生支持结构化克隆，不经过字符串序列化。
            :::
            
            ## URL 与 History：SPA 路由的全部原理
            
            `URL` 与 `URLSearchParams` 把过去手写正则的解析工作变成了声明式操作，它们也是路由解析的基础。
            
            ```js
            const u = new URL('https://shop.example.com/goods/42?tab=spec#reviews');
            console.log(u.pathname);                  // /goods/42
            console.log(u.searchParams.get('tab'));   // spec
            
            u.searchParams.set('page', '2');
            u.searchParams.delete('tab');
            u.hash = '';                              // 去掉锚点
            
            const params = new URLSearchParams('a=1&a=2&b=%E4%B8%AD');
            console.log(params.getAll('a'));          // 重复参数
            console.log(params.get('b'));             // 中文自动解码
            
            // 对象与 URLSearchParams 可以直接互转
            const qs = new URLSearchParams({ page: 1, size: 20 }).toString();
            console.log(u.origin + u.pathname + '?' + qs);
            ```
            
            单页应用的路由本质只有两个 API：`history.pushState` 改地址栏而不刷新，`popstate` 监听浏览器前进后退，首次加载时再按当前路径主动渲染一次。
            
            ```js
            const app = document.querySelector('#app');
            
            const routes = [
              [/^\/$/, () => (app.textContent = '首页')],
              [/^\/list$/, () => (app.textContent = '列表')],
              [/^\/detail\/(\d+)$/, (m) => (app.textContent = `详情 ${m[1]}`)],
            ];
            
            function rerender() {
              for (const [re, view] of routes) {
                const m = location.pathname.match(re);
                if (m) return view(m);
              }
              app.textContent = '404';
            }
            
            function go(to, replace = false) {
              const state = { scroll: scrollY };
              if (replace) history.replaceState(state, '', to);
              else history.pushState(state, '', to);
              rerender();
            }
            
            rerender(); // 首次进入时按当前地址渲染
            
            window.addEventListener('popstate', (e) => {
              rerender();
              if (e.state?.scroll != null) scrollTo(0, e.state.scroll);
            });
            ```
            
            ::: warn 拦截链接的三个条件
            在委托中接管链接点击时，必须同时满足同源、无修饰键、左键，否则 `Ctrl+Click`、`Shift+Click`、中键点击打开新标签的能力会被破坏。另外，`history` 路由要求服务端把未知路径回退到入口 HTML，否则直接访问或刷新会 404；无法改服务端的静态托管更适合 `hash` 路由。
            :::
            
            ## 观察器：把「何时判断」交给浏览器
            
            三个观察器共同的意义是取代轮询与反复测量：浏览器在渲染管线的合适节点通知，而不是让脚本抢在布局前计算。
            
            | 观察器 | 解决的问题 | 关键回调参数 |
            | --- | --- | --- |
            | `IntersectionObserver` | 元素是否进入视口或某个祖先区域 | `isIntersecting`、`intersectionRatio` |
            | `ResizeObserver` | 元素自身尺寸变化 | `contentRect`、`borderBoxSize` |
            | `MutationObserver` | DOM 结构、属性、文本变化 | `type`、`target`、`addedNodes` |
            
            `IntersectionObserver` 的经典用途是图片懒加载与无限滚动。相比监听 `scroll` 后反复调用 `getBoundingClientRect`，它由渲染管线直接驱动，不会每帧触发强制布局。
            
            ```js
            // 懒加载：元素进入视口前 200px 就替换真实地址
            const io = new IntersectionObserver((entries) => {
              for (const entry of entries) {
                if (!entry.isIntersecting) continue;
                const img = entry.target;
                img.src = img.dataset.src;
                io.unobserve(img);              // 加载后立即停止观察
              }
            }, { rootMargin: '200px 0px', threshold: 0.01 });
            
            document.querySelectorAll('img[data-src]')
              .forEach((img) => io.observe(img));
            
            // 尺寸变化：图表容器自适应
            const ro = new ResizeObserver(([{ contentRect }]) => {
              console.log('容器宽度', contentRect.width);
            });
            ro.observe(document.querySelector('#chart'));
            
            // DOM 变化：监控第三方脚本注入的节点
            const mo = new MutationObserver((records) => {
              const added = records.flatMap((r) => [...r.addedNodes]);
              console.log('新增节点', added.length);
            });
            mo.observe(document.body, { childList: true, subtree: true });
            ```
            
            ::: danger 不要观察自己修改的元素
            `ResizeObserver` 的回调里若修改被观察元素自身的尺寸，可能触发「ResizeObserver loop」错误。把写操作放进 `requestAnimationFrame`，或改为观察不受写操作影响的祖先元素。`MutationObserver` 同理，回调里再次改 DOM 会形成循环，必须用标志位或比对结果来切断。
            :::
            
            ## 坐标与尺寸：一次说清
            
            坐标属性容易混用，是因为原点不同，而页面滚动只影响其中一部分。`clientX`、`clientY` 以视口左上角为原点，不受滚动影响，适合固定定位的弹层与指令面板；`pageX`、`pageY` 以文档左上角为原点，已经加上滚动偏移，适合随页面滚动的绘制；`screenX`、`screenY` 以物理屏幕为原点，用于多屏与原生弹窗定位；`offsetX`、`offsetY` 以目标元素的内边距盒为原点，是画板内部绘制的好选择。
            
            换算关系是 `pageX = clientX + scrollX`。在 `position: fixed` 弹层里用 `clientX`，在文档流里用 `pageX`，混用最常见的后果是「滚动后位置偏移」。元素尺寸属性同样有明确归属，而且读取会强制同步布局：
            
            ```js
            const el = document.querySelector('#panel');
            const rect = el.getBoundingClientRect();
            // 视口坐标下的浮点数，包含 transform 的实际渲染结果
            console.log(rect.left, rect.top, rect.width);
            
            // 相对滚动容器的位置：两套 rect 相减再加容器的滚动量
            function relativeTo(child, container) {
              const a = child.getBoundingClientRect();
              const b = container.getBoundingClientRect();
              return {
                x: a.left - b.left + container.scrollLeft,
                y: a.top - b.top + container.scrollTop,
              };
            }
            
            // 边框盒与内容盒的宽度差用于判断滚动条与边框
            console.log(el.offsetWidth, el.clientWidth, el.scrollWidth);
            ```
            
            `offsetWidth` 包含边框与滚动条，`clientWidth` 不含边框但含内边距，`scrollWidth` 是内容实际宽度，内容溢出时用它判断是否出现横向滚动。这些属性只在读取时才计算，读取本身会强制浏览器先把待处理的样式与布局算完，在循环里交替读写是性能问题的源头，渲染优化一章会给出批量读写的写法。
            
            还有两处常见的坐标系问题。其一，`getBoundingClientRect` 返回的是**视觉**位置，元素被 CSS `transform` 缩放或平移时，得到的是变换后的框，而 `offsetLeft` 与 `offsetTop` 相对的是偏移父元素且不含变换，两者在动画场景下会给出不同结果。其二，`position: fixed` 的元素在不同浏览器中对「视口的哪一部分」作为参照存在差异，移动端软键盘弹出、桌面端页面缩放时尤其明显，交互密集的弹层应通过 `VisualViewport` API 读取真实可视区域。
            
            ::: tip 一页速查
            事件：`target` 找来源、`currentTarget` 找监听层。阻止默认用 `preventDefault`，阻断传播用 `stopPropagation`。委托挂最近祖先，用 `closest` 反查。输入判断按键用 `event.key`，防输入法先看 `isComposing`。请求判状态读 `res.ok`，超时与取消交给 `AbortSignal`。存储用 try/catch 包住，大对象换 IndexedDB。路由靠 `pushState` 加 `popstate`。可见性交给观察器，尺寸读取避免在循环里做。
            :::
            
            
            ## 小结
            
            - 事件流分捕获、目标、冒泡三段，目标元素上的两种监听按注册顺序触发；`focus`、`blur`、`mouseenter` 与元素 `scroll` 不冒泡，委托要换用可冒泡变体。
            - `capture`、`once`、`passive`、`signal` 分别解决阶段控制、一次性逻辑、滚动性能与批量卸载，`passive` 下 `preventDefault` 无效。
            - `preventDefault` 取消默认行为，`stopPropagation` 截断传播路径，`stopImmediatePropagation` 还会吞掉同元素的后续监听。
            - 委托适合动态列表与统一入口，不适合高频事件与深层 DOM，应挂在最近的稳定祖先而非 `document`。
            - `fetch` 只在网络失败时 reject，4xx 与 5xx 要检查 `res.ok`；body 只能读一次；超时与取消统一交给 `AbortSignal`。
            - `localStorage` 同步阻塞、只能存字符串、约 5MB，写入必须 try/catch，大对象交给 IndexedDB。
            - SPA 路由的核心是 `pushState` 加 `popstate`，需要服务端回退未知路径，静态托管可改用 `hash` 路由。
            - 观察器把时机判断交还给浏览器，比轮询更省；坐标要用对原点，尺寸读取会触发强制同步布局。
            
            ## 本关速查
            - preventDefault 只影响浏览器动作，不影响任何监听；stopPropagation 只截断后续传播，不影响默认动作。
            - 很多防抖库默认 trailing: true 却没有 flush()，组件卸载前最后一次输入永远不会提交。
            
            > 本关改编自《JavaScript 学习手册》第 08 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            function debounce(fn, wait = 200, opts = {}) {
              const { leading = false, trailing = true } = opts;
              let timer = null;
              let lastArgs = null;
              const debounced = function (...args) {
                lastArgs = [this, args];
                const atStart = leading && timer === null;
                clearTimeout(timer);              // 每次触发都重新计时
                timer = setTimeout(() => {
                  timer = null;
                  if (trailing && !atStart) fn.apply(...lastArgs);
                }, wait);
                if (atStart) fn.apply(this, args);
              };
              debounced.cancel = () => {
                clearTimeout(timer);
                timer = null;
              };
              debounced.flush = () => {
                if (lastArgs) fn.apply(...lastArgs);
                debounced.cancel();
              };
              return debounced;
            }
            
            const search = debounce((kw) => console.log('request', kw), 300);
            search('j');
            search('js');
            search('js ');
            // 只有 300ms 后的最后一次会真正发起请求
            """,
            DemoExpected: "request js ",
            DemoSource: "auto:block9",
            Diagram: null,
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/API/Document", "MDN：Document", "事实核对"),
                new("https://developer.mozilla.org/zh-CN/docs/Learn_web_development/Core/Scripting/Events", "MDN：事件", "讲法参考"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 9,
            Key: "javascript/09-async",
            Title: "异步编程",
            Summary: "调用栈与事件循环、宏任务与微任务、回调地狱与 Promise 链、async/await 与并发控制、错误处理、AbortSignal、定时器与 requestAnimationFrame。",
            BodyMd: """
            > 导读：调用栈与事件循环、宏任务与微任务、回调地狱与 Promise 链、async/await 与并发控制、错误处理、AbortSignal、定时器与 requestAnimationFrame。
            
            ![客栈小剧场 · 异步编程](course/javascript/09-async.png)
            
            ![概念图解](course/diagrams/js-event-loop.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            ```js
            setTimeout(() => console.log('timeout'), 0);
            Promise.resolve().then(() => console.log('promise'));
            console.log('script');
            // 依次输出：script、promise、timeout
            ```
            
            很多人能背出这段代码的输出是 `script`、`promise`、`timeout`，却说不清为什么在 `await` 之后、在 `requestAnimationFrame` 回调里、在 `setTimeout` 嵌套到第五层时，顺序会跟着变化。异步编程的困难不在语法，而在心智模型：JavaScript 只有一个主线程，所有「同时进行」的事情都是被一个顺序确定的调度器排队执行的结果，顺序判断错了，代码逻辑也就错了。
            
            下面从调用栈讲起，把浏览器端的事件循环拆成可验证的规则，再沿 Promise、async/await、并发控制、取消与超时一路展开，最后处理定时器精度这个常被忽略的细节。
            
            ## 调用栈：单线程的执行边界
            
            每当调用一个函数，引擎就在调用栈上压入一个执行帧，函数返回时弹出。栈是同步执行的唯一载体：栈上某段代码运行期间，浏览器无法执行其他脚本，也无法渲染页面。这意味着两件事：任何耗时操作都会阻塞整个页面；要并发，就必须让出调用栈。
            
            还有一个相关概念是任务粒度。调用栈上的每个执行帧都由某段「任务」发起：脚本加载、事件回调、定时器回调、微任务续体，各是一个任务。任务之间是唯一的让出点，任务内部没有抢占。所以把一段长计算切成若干小任务，哪怕总工作量不变，页面的响应性也会显著不同，这正是用递归 `setTimeout` 或 `requestIdleCallback` 分片计算的原理。
            
            让出调用栈的方式是把工作交给宿主环境：`setTimeout` 交给定时器线程，网络请求交给网络线程，用户交互由浏览器输入线程排队。这些任务完成后不会直接执行，而是被放进队列，等待事件循环在**调用栈清空之后**取出执行。
            
            `await` 让出的只是当前函数的执行，并没有让出线程：`await` 之后仍要回到主线程继续执行，主线程上其他任务必须排队。这一点常被误解为「用了 `await` 就不卡页面」，实际上把一个大循环放进 `async` 函数里，页面照样会冻住，因为循环体本身从未让出调用栈。真正能让出主线程的只有两种手段：把工作交给其他线程（Web Worker），或把长任务拆成若干个由定时器、`requestAnimationFrame` 串起来的小任务。
            
            ```js
            // 分片计算：每片处理一部分，片间让出主线程
            async function processList(list, chunk, onProgress) {
              const result = [];
              for (let i = 0; i < list.length; i += chunk) {
                const part = list.slice(i, i + chunk);
                result.push(...part.map((x) => x * 2));
                onProgress(i + part.length, list.length);
                // 让出一轮宏任务，给输入与渲染留出机会
                await new Promise((r) => setTimeout(r, 0));
              }
              return result;
            }
            
            const data = Array.from({ length: 1000 }, (_, i) => i);
            const out = await processList(data, 200, (done, total) => {
              console.log(`进度 ${done}/${total}`);
            });
            console.log(out.length);
            ```
            
            分片的关键是控制单片耗时。单片过大会造成明显卡顿，过小则调度开销上升；经验上单片控制在 16ms 以内，接近一帧的预算。如果计算本身无法拆分（例如一次性解析一个巨大的 JSON），`structuredClone` 与 `JSON.parse` 都难以分片，正确做法是移入 Worker，或者干脆改由服务端处理后再下发。
            
            
            ```js
            function a() {
              b();
              console.log('a 结束');       // 3
            }
            
            function b() {
              setTimeout(() => console.log('定时器'), 0); // 5
              Promise.resolve().then(() => console.log('微任务')); // 4
              console.log('b 结束');       // 2
            }
            
            console.log('start');          // 1
            a();
            console.log('end');            // 先于所有异步回调
            // 输出：start b 结束 a 结束 end 微任务 定时器
            ```
            
            ## 事件循环：一个宏任务，清空微任务，再渲染
            
            浏览器端的事件循环可以概括成四步，顺序不能换：
            
            1. 从**宏任务队列**中取出**一个**任务执行（脚本首次执行本身也是一个宏任务）。
            2. 执行完毕后，**清空微任务队列**：每执行一个微任务，如果它又产生了新的微任务，也一并执行，直到队列为空。
            3. 如果浏览器认为需要渲染，执行渲染步骤：先执行 `requestAnimationFrame` 回调，再进行样式计算、布局、绘制与合成。
            4. 回到第 1 步，进入下一个循环。
            
            两个队列的会员身份决定了顺序：
            
            | 类别 | 成员 | 每轮执行量 | 插入位置 |
            | --- | --- | --- | --- |
            | 宏任务 | `setTimeout`、I/O、UI 事件 | 一轮一个 | 各自独立 |
            | 微任务 | `then`、`queueMicrotask` | 整轮清空 | 同一个 |
            
            ::: key 一个必须记住的不变式
            微任务队列总是在**当前宏任务结束后、下一个宏任务开始前**被彻底清空。因此微任务里再产生微任务，仍然在本轮内执行完；而 `setTimeout(fn, 0)` 不管排在多早，都必须等所有微任务跑完。无限产生微任务会让页面彻底卡死，因为它永远轮不到渲染。
            :::
            
            ::: note 渲染不是每轮都有
            渲染步骤在两个宏任务之间执行，但浏览器会按 60Hz 左右的节奏合并，并非每个宏任务后都渲染。空转的 `setTimeout` 循环或大量同步任务会让渲染机会被推迟，表现就是掉帧。`requestAnimationFrame` 回调排在渲染之前执行，正好适合在此时读取布局或写入动画属性。
            :::
            
            ### 一个可以自己验证的顺序题
            
            ```js
            console.log('1 同步');
            
            setTimeout(() => {
              console.log('2 宏任务');
              Promise.resolve().then(() => console.log('3 宏任务里的微任务'));
            }, 0);
            
            queueMicrotask(() => console.log('4 queueMicrotask'));
            
            Promise.resolve()
              .then(() => {
                console.log('5 then');
                return Promise.resolve();          // 返回 promise 会多耗一轮微任务
              })
              .then(() => console.log('6 then 链的下一环'));
            
            (async () => {
              console.log('7 同步部分');
              await null;                           // 等价于 await Promise.resolve()
              console.log('8 await 之后');
            })();
            
            console.log('9 同步结尾');
            ```
            
            实际输出是 `1 7 9 4 5 8 6 3 2`。逐段对照规则就能自证：
            
            - `1`、`7`、`9` 属于当前宏任务的同步代码，最先执行。
            - `4` 是 `queueMicrotask` 排入的微任务，`5` 是第一个 `then`，`8` 是 `await` 之后的续体。三者在注册时都进入了微任务队列，按注册顺序执行。
            - `6` 排在 `5` 的后面，因为 `then` 返回的 Promise 解析后又做了一次调度；`await null` 只消耗一轮，所以 `8` 早于 `6`。
            - `2` 是宏任务，最后执行；执行时产生新的微任务 `3`，在同一个宏任务结束后立刻清空。
            
            ::: warn await 到底等几轮
            `await value` 对非 Promise 值只让出一轮微任务；`await Promise.resolve()` 则会先解析外层 Promise，再解析返回值，往往需要多一轮。写「先后顺序依赖」的测试时，用 `await` 断言的时机必须显式等待，不能用 `setTimeout(0)` 猜测，那只是把问题推给时间片。
            :::
            
            `requestAnimationFrame` 的位置值得单独确认。它的回调不属于宏任务队列，也不属于微任务队列，而是在渲染步骤开始时执行：微任务清空之后、样式计算之前。所以在一轮里，顺序是「同步代码、所有微任务、rAF 回调、布局与绘制、下一个宏任务」。用 rAF 记录时间或批量修改样式，正是利用了「它在绘制前一刻运行」这一点。
            
            ```js
            const frame = () => {
              requestAnimationFrame(() => console.log('3 rAF'));
              Promise.resolve().then(() => console.log('2 微任务'));
              console.log('1 同步');
            };
            frame();
            setTimeout(() => console.log('4 宏任务'), 0);
            // 浏览器中的输出：1 同步、2 微任务、3 rAF、4 宏任务
            ```
            
            需要注意的是「渲染步骤要不要执行」由浏览器决定：页面在后台、或者没有可见变化时，rAF 回调可能被推迟到下一帧甚至暂停。把关键逻辑只放在 rAF 里，就意味着它在隐藏标签页中不会执行；隐藏期间需要完成的工作应当用 `visibilitychange` 事件感知，或者退回到定时器。
            
            ### await 的等价改写
            
            理解 `await` 的最好方式是手工改写成 `then`。`async` 函数返回一个 Promise，函数体同步执行到第一个 `await` 为止，之后的部分被包装成续体：
            
            ```js
            async function load(id) {
              const res = await fetchOne(id);
              const data = await res.json();
              return data.items.length;
            }
            
            // 等价的 then 写法
            function loadThen(id) {
              return fetchOne(id)
                .then((res) => res.json())
                .then((data) => data.items.length);
            }
            
            // fetchOne 是示意实现，便于在 Node 中运行
            function fetchOne(id) {
              return new Promise((resolve) => {
                setTimeout(() => resolve({ json: async () => ({ items: [id] }) }), 10);
              });
            }
            ```
            
            `async` 函数的异常处理等价于连续两层 `then` 之间的错误传播：任何一个 `await` 的 Promise 被拒绝，剩余函数体都不会执行，拒绝原因直接传给返回的 Promise。这种改写不只是纸面上成立，现代引擎实现 `async/await` 的方式本身就围绕 Promise 的续体调度，调试器里的异步调用栈也按同一结构还原。因此遇到「`await` 后面的代码没执行」，第一反应应当是检查它上方的哪个 Promise 被拒绝了；遇到「`then` 链里的错误没被外层 `try/catch` 捕获」，也要意识到 `then` 回调运行在另一个微任务里，同步的 `try/catch` 罩不住它。
            
            ## Promise：三种状态与两条规则
            
            一个 Promise 只有三种状态：`pending`、`fulfilled`、`rejected`，状态一旦确定就不可逆。
            
            状态不可逆带来一个重要后果：同一个 Promise 被多个地方 `then` 时，它们看到的是同一个结果，不会因为被消费而失效；反过来，想「重试」就不能复用旧的 Promise，必须重新调用创建它的函数。把创建与消费分开，也是把 Promise 缓存起来共享的前提，例如同一个用户的资料请求在页面上被多处使用，只发一次请求，返回同一个 Promise 给所有调用方。
            围绕它有两组规则，几乎所有「Promise 坑」都能在这里找到解释。
            
            **规则一：then 永远返回新的 Promise。** 回调的返回值决定新 Promise 的状态：返回普通值则 fulfilled；返回另一个 Promise（或 thenable）则跟随它的结果；抛出异常则 rejected。因此链式调用可以一直延伸，每一环都是独立的。
            
            **规则二：错误沿链向下冒泡。** 链上任何一环抛出或被拒绝，会跳过后面所有 `then` 的成功回调，直到遇到一个 `catch`。这也是为什么「再挂一个 `catch` 就算处理了」是错的：`catch` 之后如果又 `then`，异常已被消费，后面的错误才会重新产生。
            
            与 `catch` 配套的还有 `finally`，它不接收参数、也不改变结果，适合用来清理资源。在 async 函数里，`finally` 的作用同样明确：无论代码从哪一行返回或抛出，`finally` 块都会执行；如果 `finally` 里又发生异常或返回了值，它会覆盖原来的结果，这常是排查「返回值莫名其妙变了」的线索来源。
            
            
            ```js
            const p = Promise.resolve(1)
              .then((v) => v + 1)                     // 2
              .then(() => {
                throw new Error('步骤失败');
              })
              .then(() => console.log('不会执行'))      // 被跳过
              .catch((err) => err.message)             // 捕获后恢复为 fulfilled
              .then((msg) => console.log('恢复值', msg)); // 恢复值 步骤失败
            
            // 每次 then 都会把它排进微任务，即使前值已就绪
            console.log(p instanceof Promise);          // true
            ```
            
            ::: danger 忘记 return 让链断掉
            在 `then` 里启动了一个异步操作却没有 `return`，外层 Promise 会立刻 fulfilled，后续等待变成空等；如果内部操作失败，错误还会成为未处理的拒绝。链式写法里，`then` 回调最后一行几乎都应该有 `return`。
            :::
            
            ### 组合工具：all、allSettled、race、any
            
            | 方法 | 结果时机 | 失败条件 | 典型用途 |
            | --- | --- | --- | --- |
            | `Promise.all` | 全部成功时 | 任一拒绝即整体拒绝 | 并行请求多个必需资源 |
            | `Promise.allSettled` | 全部结束（成功或失败） | 永不拒绝 | 批量操作后汇总每项结果 |
            | `Promise.race` | 任一 settle（含拒绝） | 最先 settle 者决定 | 超时竞速、多镜像取最快 |
            | `Promise.any` | 任一成功 | 全部拒绝才拒绝 | 多地址备选，有一个通就行 |
            
            选用时最需要区分的是 `race` 与 `any`：`race` 抢的是「第一个结束」，失败也算结束，常用于超时；`any` 抢的是「第一个成功」，失败会被忽略直到全部失败，常用作镜像切换。`allSettled` 返回的每一项是 `{ status: 'fulfilled', value }` 或 `{ status: 'rejected', reason }`，批量任务的上报与重试都基于它。
            
            ```js
            const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
            const ok = (v, ms) => sleep(ms).then(() => v);
            const fail = (msg, ms) =>
              sleep(ms).then(() => Promise.reject(new Error(msg)));
            
            const results = await Promise.allSettled([
              ok('A', 10),
              fail('B 失败', 20),
              ok('C', 5),
            ]);
            console.log(results.map((r) => r.status));
            // ['fulfilled', 'rejected', 'fulfilled']
            
            const first = await Promise.any([fail('镜像一', 5), ok('镜像二', 10)]);
            console.log(first);                   // 镜像二
            
            const timeout = (ms) =>
              sleep(ms).then(() => Promise.reject(new Error('超时')));
            console.log(await Promise.race([ok('数据', 20), timeout(50)])); // 数据
            ```
            
            ::: warn 并发数没有上限的问题
            `Promise.all(array.map(fetch))` 会一次性发出所有请求。数组一万项时，浏览器对同源并发连接数的限制会让后半段在网络层排队，服务端可能直接限流。并发必须受控，见后面的请求池实现。
            :::
            
            ## 从回调地狱到 async/await
            
            用回调处理多步异步，嵌套层数会随步骤线性增长，错误处理要重复写在每一层，这正是「回调地狱」的由来。Promise 链把嵌套拍平，async/await 再把它改写成同步代码的外形，对调用栈与异常的处理也更接近直觉。这段演进用同一个业务描述最清楚：先取用户，再用用户 id 取订单，最后取订单详情。
            
            ```js
            // 回调时代：每一步都要重复错误分支
            function loadByCallback(uid, done) {
              getUser(uid, (err, user) => {
                if (err) return done(err);
                getOrders(user.id, (err2, orders) => {
                  if (err2) return done(err2);
                  getOrderDetail(orders[0], (err3, detail) => {
                    if (err3) return done(err3);
                    done(null, detail);
                  });
                });
              });
            }
            
            // Promise 链：错误集中到末尾，仍然需要搭结构
            function loadByPromise(uid) {
              return getUserP(uid)
                .then((user) => getOrdersP(user.id))
                .then((orders) => getOrderDetailP(orders[0]));
            }
            
            // async/await：线性阅读，try/catch 覆盖整段
            async function loadByAwait(uid) {
              try {
                const user = await getUserP(uid);
                const orders = await getOrdersP(user.id);
                return await getOrderDetailP(orders[0]);
              } catch (err) {
                console.error('加载失败', err);
                throw err;                       // 决定继续向上抛还是在这里兜底
              }
            }
            
            function getUserP(id) {
              return Promise.resolve({ id, name: 'u' });
            }
            function getOrdersP(id) {
              return Promise.resolve([{ id, no: 'A1' }]);
            }
            function getOrderDetailP(no) {
              return Promise.resolve({ no, total: 99 });
            }
            console.log(await loadByAwait(1));
            ```
            
            这也解释了混用两种写法时最常见的两个问题。第一个是在 `forEach` 里写 `await`：`Array.prototype.forEach` 不会等待回调返回的 Promise，循环会立刻走完，`await` 只让每个回调各自挂起，既不串行也不保证全部完成。需要串行时用 `for...of`，需要并发时用 `map` 配合 `Promise.all`。
            
            ```js
            const ids = [1, 2, 3];
            const slow = (id) => new Promise((r) => setTimeout(() => r(id), 50));
            
            // 错误：forEach 不等待，下面的日志先于任何结果打印
            ids.forEach(async (id) => console.log('forEach', await slow(id)));
            console.log('forEach 之后的同步代码');
            
            // 正确：并发全部完成后再继续
            const all = await Promise.all(ids.map((id) => slow(id)));
            console.log('并行结果', all);
            
            // 正确：串行，且每一项完成后再开始下一项
            for (const id of ids) {
              console.log('串行', await slow(id));
            }
            ```
            
            第二个问题是在 `await` 之后丢失状态。异步函数从暂停到恢复之间，外部环境可能已经变了：DOM 节点被移除、用户切换了页面、组件已经卸载。凡是在 `await` 之后访问共享状态，都要先确认它仍然有效，这正是取消机制存在的理由。
            
            ## 串行的循环与受控的并发
            
            `for (const x of list) await task(x)` 是串行执行，每一项都等前一项完成，总耗时是各项之和。彼此独立的任务应该并发，但也不能无限并发。
            选择串行还是并发，应当按依赖关系判断，而不是按「看起来快」判断。后一项的输入依赖前一项的输出，就必须串行；彼此独立，就应当并发；只有一部分独立时，先分组，再对每组并发。接口有速率限制、或后续步骤要读取前一步写入的数据时，并发反而会制造一致性错误。
            
            还要区分「I/O 并发」与「计算并发」。网络与文件请求在等待期间真的不占主线程，所以并发有效；而纯计算的「并发」只是把多段同步代码轮流执行，总时间不会变短，还会拖长每一段的响应延迟。计算密集的场景应当把任务交给 Web Worker（第 12 章会给出 Worker 卸载计算的具体做法），在主线程只保留结果汇总与渲染。
            
            
            ```js
            const t = (v, ms) => new Promise((r) => setTimeout(() => r(v), ms));
            const items = Array.from({ length: 6 }, (_, i) => i);
            
            // 1) 串行：总耗时是各项之和
            const serial = [];
            for (const id of items) serial.push(await t(id, 100));
            
            // 2) 全并发：总耗时是最慢那一项
            const parallel = await Promise.all(items.map((id) => t(id, 100)));
            
            // 3) 受控并发：最多同时 2 个，结果保持原顺序
            async function pool(list, limit, worker) {
              const results = new Array(list.length);
              let next = 0;
              async function run() {
                while (next < list.length) {
                  const i = next++;
                  try {
                    results[i] = { status: 'ok', value: await worker(list[i], i) };
                  } catch (err) {
                    results[i] = { status: 'err', reason: err };
                  }
                }
              }
              const lanes = Array.from({ length: Math.min(limit, list.length) }, run);
              await Promise.all(lanes);
              return results;
            }
            
            const capped = await pool(items, 2, (id) => t(`item-${id}`, 100));
            console.log(serial.length, parallel.length, capped[5]);
            ```
            
            实现并发上限的常见思路有两种：一是「池」，先创建固定数量的工人，让它们从同一个队列反复取任务，任何时刻并行度都不会超过工人数；二是「滑动窗口」，在一个批次的请求完成后再补下一个。前者实现简单，任务还在增加时也不会突然突破上限；后者在需要动态调整并发、或每一批有依赖关系时更合适。两者都需要保证结果顺序与输入顺序一致，否则界面上会出现「结果和列表项对不上」的错位。本节末尾的请求池按输入下标写回结果，天然保持顺序。
            
            另一种常见错误是「先 Promise.all 再筛失败项」。`Promise.all` 在第一个失败时就整体拒绝，失败的 Promise 被扔进回收站，但仍在进行的其他请求既不会被取消，也不会被报告，失败信息只留下第一条。需要完整结果时用 `Promise.allSettled`；需要失败即停止时，在 `catch` 里主动 `abort` 其余请求，让取消与失败两条路径都明确。
            
            时间紧迫的另一个手段是「先渲染再补齐」，即先把骨架屏渲染出来，让首屏可交互，再在后台并发加载各个区块。这会改变感知性能，但不改变实际完成顺序，因此每个区块必须独立处理 loading 与 error 状态，不能让一个区块的失败拖垮整页。
            
            ### async/await 的位置
            
            `async/await` 并没有替代 Promise，它只是 `then` 的语法糖：函数返回的仍然是 Promise，等待的仍然是 Promise。理解这一点，才能理解为什么 `await` 的拒绝必须有人处理，为什么异步函数的错误不会同步抛出，也才能在需要组合时自然地退回 `then`。
            
            请求池的写法要点是「固定数量的工人反复从队列取活」，而不是启动大批任务后等待。它天然实现了并发上限，又不会因为某一项失败而中断其他项。若要「失败即停止」，把内部的 `try/catch` 去掉，让错误沿 `Promise.all` 冒泡即可。
            
            两种常见反模式值得点名。第一种是「先 `Promise.all` 再筛失败项」：`Promise.all` 在第一个失败时就整体拒绝，其余仍在进行的请求既不会被取消，也不会被报告，失败信息只留下第一条，需要完整结果时应改用 `allSettled`，需要失败即停时则在 `catch` 里主动 `abort` 其余请求。第二种是「用批处理代替限流」：把数组切成 10 块依次 `Promise.all`，每一块内部仍是全并发，慢的那一块会拖住整体节奏，且无法在任务动态增加时保持上限。
            
            还有一种提升感知性能的手段与并发上限并不冲突：先把骨架屏渲染出来，再在后台并发加载各区块。它改变的是用户看到结果的时间，而不是实际完成顺序，因此每个区块都必须独立处理加载中与失败状态，不能让一个区块的失败拖垮整页。
            
            ::: tip 什么时候该限制并发
            纯计算任务在主线程上并发也不会变快，只会互相拖慢；网络请求的并发上限则取决于浏览器连接数、服务端限流与下游数据库压力。经验值是同一域名 4–6 个，跨域接口不超过 10 个，与服务端确认过 QPS 限制后再定。批量导入这类场景最好走服务端批量接口，而不是靠前端压并发。
            :::
            
            ## 错误处理：try/catch 只能罩住 await
            
            `try/catch` 能捕获 `await` 表达式的拒绝，因为拒绝会在 `await` 处被重新抛出为异常；但它捕获不到「启动了但没等待」的异步错误。下面两种写法结果完全不同：
            
            ```js
            async function work() {
              // 能捕获：await 把拒绝变成同步异常
              try {
                await Promise.reject(new Error('A'));
              } catch (e) {
                console.log('捕获', e.message);
              }
            
              // 捕获不到：Promise 没有被等待，拒绝成为全局未处理
              try {
                setTimeout(() => Promise.reject(new Error('B')), 0);
              } catch {
                console.log('永远打印不出来');
              }
            }
            
            work();
            setTimeout(() => console.log('主流程继续'), 10);
            ```
            
            为什么会有这种差异，原因仍是调度：`await` 把「等待」变成了函数的暂停点，拒绝在恢复执行时以 `throw` 的形式出现，所以 `try/catch` 作用域正好覆盖它；而 `setTimeout` 回调里的 Promise 从未被任何 `await` 或 `then` 连接，它拒绝时没有任何调用者等待，只能交给全局。判断一段代码会不会产生未处理拒绝，就看它的每个 Promise 是否都在某个地方被 `await`、`then` 或 `catch` 接住。
            
            浏览器对未处理的 Promise 拒绝会触发全局 `unhandledrejection` 事件。它是异步错误上报的最后一道网，适合做监控埋点，但不应该用来代替局部处理。与之配套的还有 `rejectionhandled`，当拒绝后来又被 `catch` 接住时触发，可用来修正误报。还有一个时间细节容易被误解：`unhandledrejection` 不是拒绝发生的那一刻同步触发的，而是在微任务队列清空后仍未有人处理时才触发，因此「先拒绝、稍后再挂 `catch`」的写法在某些场景下可能同时收到两条事件。
            
            上面的例子在浏览器控制台里能得到符合预期的结果，是因为 `setTimeout` 回调里的拒绝确实没有被任何 `then` 或 `catch` 连接。把同样的写法放进 `async` 函数并 `return` 出去，情况就不同了：返回的 Promise 会被调用方接住，错误随之变成「已处理」。这提示一条排查经验——遇到「明明有 `catch` 却还是报未处理拒绝」，要检查被拒绝的到底是哪一个 Promise，而不是只确认函数体里写了 `try`。
            
            ```js
            window.addEventListener('unhandledrejection', (e) => {
              // 上报时带上 promise 与原因，便于定位
              console.warn('未处理的拒绝', e.reason);
              e.preventDefault();                 // 阻止控制台默认红字（仅开发期）
            });
            
            window.addEventListener('rejectionhandled', (e) => {
              console.log('迟到的处理', e.promise);
            });
            ```
            
            ::: danger 吞掉拒绝比崩溃更危险
            空 `catch {}` 会让错误彻底消失：数据没更新、界面停在加载态、监控一片安静。即使是「预期内」的失败，也要至少上报一次或转为用户可理解的状态。可接受的做法是统一封装一个 `safe(promise, fallback)`，内部记录日志后返回兜底值。
            :::
            
            ## 取消与超时：AbortSignal 是通用语言
            
            异步操作的最大难点不是开始，而是结束。用户切走了页面、输入框又改了内容，旧请求仍可能返回并覆盖新结果。`AbortSignal` 提供了统一的取消协议：`fetch`、`addEventListener`、部分 Web API 都接受它。
            
            用法上有几个要点：控制器与信号成对使用，信号传给下游，控制器自己保留；`abort()` 之后信号永久处于已取消状态，不能「重新启用」，下一次操作必须新建控制器。超时定时器无论成功还是失败都要 `clearTimeout`，否则页面停留期间会积攒大量空转的定时器。若同一个操作既可能被用户取消、又可能超时，用 `AbortSignal.any` 合并两个来源，错误处理时再根据 `signal.reason` 区分是哪一种，而不是靠匹配错误信息猜。
            
            ```js
            // 带超时的通用执行器：成功、失败、超时、取消四种结局
            async function runWithTimeout(task, ms, external) {
              const controller = new AbortController();
              const timer = setTimeout(() => controller.abort('timeout'), ms);
              const signal = external
                ? AbortSignal.any([controller.signal, external])
                : controller.signal;
              try {
                return await task(signal);
              } finally {
                clearTimeout(timer);
              }
            }
            
            const request = (signal) => fetch('/api/config', { signal });
            const ctl = new AbortController();
            
            runWithTimeout(request, 5000, ctl.signal)
              .then((res) => res.json())
              .catch((err) => {
                if (err.name === 'AbortError') return; // 取消不是错误
                console.error(err);
              });
            
            // 用户离开页面或发起新操作时取消
            setTimeout(() => ctl.abort('用户切换'), 30);
            
            // 也支持基于 Promise 的等待形式
            const stop = new Promise((resolve) => {
              setTimeout(() => resolve('到点'), 5);
            });
            console.log(await stop);
            ```
            
            `AbortSignal.timeout(ms)` 是更简洁的内置封装，返回在超时后被拒绝的信号；`AbortSignal.any([...])` 把多个取消源合并。注意 `AbortError` 与超时错误要区分处理：前者是用户的意图，不应该上报为异常。
            
            超时还有两种实现路线，选择要看语义。第一种是上面的 `AbortSignal` 路线：真正中止请求，节省带宽与连接，但要求下游 API 支持信号。第二种是 `Promise.race` 路线：请求继续执行，只是不再等待结果。后者写起来简单，却会让已经放弃的请求在后台继续占用连接，还会在服务端产生无人接收的结果；只有在下游完全不支持取消时才应该使用，并且要在结果回来时主动丢弃。
            
            
            ## 竞态：让最后一次请求生效
            
            搜索框每输入一个字符就发请求，网络不稳定时，先发的请求可能后返回，界面就会闪回旧结果。这叫竞态，根因是「结果到达顺序」与「请求发起顺序」不一致。修法不是加延迟，而是给每个请求编号或取消旧请求。
            
            ```js
            let seq = 0;
            let current = null;
            
            async function search(keyword) {
              const id = ++seq;                    // 每次请求分配递增序号
              current?.abort();                    // 取消上一个仍在进行的请求
              current = new AbortController();
            
              const res = await fetch(
                `/api/search?q=${encodeURIComponent(keyword)}`,
                { signal: current.signal },
              ).catch((err) => {
                if (err.name === 'AbortError') return null; // 主动取消，静默
                throw err;
              });
            
              if (!res || id !== seq) return;      // 序号已过期，丢弃结果
              render(await res.json());
            }
            
            function render(list) {
              console.log('渲染结果', list);
            }
            ```
            
            `AbortController` 在 `fetch` 之外也被越来越多 API 接受：`addEventListener` 的 `signal` 选项、部分浏览器 API、Node 的流与定时器都支持它。统一使用 `AbortSignal` 的收益是取消链条可组合：用户点击取消时，一个 `abort()` 就能级联取消下游所有请求，而不是在每一层维护 `if (cancelled) return`。
            
            还有一点是取消的边界：真正的浏览器网络请求会因 `abort` 被中止，但如果任务本身在服务端触发了一个不可逆的写操作（下单、扣款），前端取消不会回滚服务端。此时把「取消」定义为「忽略结果」更准确，服务端仍应返回完整的处理结果，前端根据幂等键去重。前端取消只解决界面一致性问题，事务一致性必须由服务端保证。
            
            两层保护缺一不可：`abort` 能真正节省带宽，但在请求已经返回、只是渲染排在后面的情况下无能为力；序号比对能兜住所有「结果已到但仍被丢弃」的情况。同样的模式适用于 tab 切换、表单自动保存、长列表分页加载。
            
            竞态在「多步共享状态」时更复杂。例如两个并发的加载流程都要先检查缓存、再请求、最后写回缓存，中间如果没有「标记最新」的机制，后启动的流程可能被先启动的流程写回覆盖。解决思路只有两类：要么让每个流程持有自己的状态快照，结束时以快照为准写回；要么引入版本号，在写回时比较版本，较旧的版本直接丢弃。前者适合小型模块，后者适合跨模块共享的全局状态。
            
            
            竞态还有一个更隐蔽的变体：写操作被回读覆盖。用户点了两次「保存」，第一次请求携带旧数据、第二次携带新数据，但网络让第一次后到达，服务端最终落库的是旧值。请求侧的顺序控制解决不了这个问题，必须由服务端用版本号或时间戳做乐观锁，前端在冲突时提示刷新。前端能做的是给写请求加幂等键，并对同一表单的并发提交加禁用态。
            
            在调试竞态时，最有效的手段是给每个请求打上可追踪的 id 并记录发起与返回时间。只看到「偶现结果错乱」而无从下手，往往是因为日志里没有区分具体是哪一次请求的结果，补上 id 之后，问题通常在几分钟内就能复现。
            
            ## 定时器的精度：为什么 setInterval 会漂移
            
            `setTimeout` 的延迟是**最短等待时间**，不是精确时间。它表示「至少 10ms 后再考虑执行」，实际执行还取决于宏任务队列里前面排了多少任务、浏览器是否正在渲染、页面是否在后台。嵌套超过五层时，规范要求的最小延迟被提升到 4ms；后台标签页中定时器会被节流到 1 秒甚至更长。
            
            正因如此，定时器不应该被用来做「准时」的事。倒计时展示应当以结束时间戳为准，定时器只负责触发刷新；轮询间隔应当允许抖动，并在回调里比较上次成功时间；动画帧用 `requestAnimationFrame`，它在渲染前执行，天然与显示器刷新同步，掉帧时也会跟着变慢而不是堆积。
            
            ```js
            function countdown(endAt, onTick) {
              let raf = 0;
              const loop = () => {
                const left = Math.max(0, endAt - Date.now()); // 始终以结束时间为准
                onTick(left);
                if (left > 0) raf = requestAnimationFrame(loop);
              };
              loop();                                  // 首帧立即渲染
              return () => cancelAnimationFrame(raf);
            }
            
            const cancel = countdown(Date.now() + 3000, (ms) => {
              console.log('剩余毫秒', Math.floor(ms / 100) * 100);
            });
            setTimeout(cancel, 3200);
            ```
            
            这个写法在处理后台恢复时同样稳健：页面从后台切回，`Date.now()` 已经跳过了被节流的时间，下一帧计算出的剩余毫秒仍然正确，不需要补偿窗口。
            
            传入 `0` 表示「尽快」，但并不等于「立即」：规范允许实现把过小的延迟抬升到 4ms 左右，真实的最小间隔取决于浏览器与系统定时器精度。需要「下一帧之后」用 `requestAnimationFrame`，需要「本轮同步代码结束后」用 `queueMicrotask`，需要「空闲时」用 `requestIdleCallback`，三者都比特意传 `0` 更准确。
            
            
            `setInterval` 在这一点上更糟：它按固定间隔把回调塞进队列，如果某次回调耗时超过间隔，后续回调就会堆积并连着执行，表现为「漂移加突发」。需要稳定节奏时钟（如倒计时、轮询）时，用递归 `setTimeout` 并基于真实时间计算下一次延迟：
            
            下面的实现维护一个「下一次应当执行」的绝对时间点，每次回调后再按时钟重新计算剩余延迟。这样即使某一次被推迟，后续也会自动追上，不会把误差一路累加；当落后超过一整个周期时，直接跳过欠账，避免恢复时连续补发一串回调。
            
            ```js
            function startTicker(fn, interval) {
              let expected = performance.now() + interval;
              let stopped = false;
            
              function tick() {
                if (stopped) return;
                const now = performance.now();
                fn(now);                                // 回调只关心「现在」
                expected += interval;
                // 已经落后太多时跳过欠账，避免突发连续执行
                if (now - (expected - interval) > interval) {
                  expected = now + interval;
                }
                setTimeout(tick, Math.max(0, expected - now));
              }
            
              tick();
              return () => {
                stopped = true;
              };
            }
            
            const stop = startTicker((t) => console.log(Math.round(t)), 1000);
            setTimeout(stop, 3500);                     // 约 3.5 秒后停止
            ```
            
            ::: note 用时间戳而不是计数
            凡是需要「过去了多久」的逻辑，都应在回调里读取 `performance.now()` 或 `Date.now()` 并计算差值，而不是累加 `setInterval` 的次数。后台节流与页面卡顿都会让计数累积误差，而时间戳始终准确。
            :::
            
            ## 预判顺序与排查手段
            
            事件循环模型的价值在于预判。写完一段包含定时器、Promise 与渲染的代码，应当在运行前就能说出大致的执行顺序；遇到顺序不符合预期时，能用「宏任务、微任务、渲染」的分层解释找到原因，而不是靠加 `setTimeout` 碰运气。能稳定解释顺序的开发者在调试异步问题时效率明显更高，因为他们知道该在哪一层插入日志。
            
            调试手段也应当配合这个模型。`console.log` 本身是同步的，但通过 `console.trace` 可以看到调用栈，从栈里能看出回调是由哪一段调度触发的；在 Chrome DevTools 的 Performance 面板里，微任务清空的时间被算进当前任务内，长任务被标记为超过 50ms 的红色块，这些信息可以验证前面的判断。
            
            另外，理解事件循环的收益还体现在代码评审里：看到深层嵌套的 `setTimeout`、看到循环里未加限制的 `await`、看到没有兜底的 `then`，都能立刻联想到对应的风险。这些模式会不断出现，把风险与原因绑定在一起，就能在评审时快速识别。还有一个经常被忽视的外部因素：浏览器扩展注入的脚本、第三方埋点脚本与页面共享同一个主线程，它们制造的长任务同样会让事件循环的表现偏离预期，排查顺序问题时把「其他脚本」也纳入考虑范围，往往能省掉大量猜测。
            
            ## 浏览器与 Node 的事件循环不是同一套
            
            浏览器端的事件循环相对简单：宏任务与微任务两层，渲染夹在两轮之间；浏览器对页面可见性、用户输入、跨文档消息等任务会做优先级处理，输入事件通常先于定时器执行以保证交互及时，这种顺序并非规范强制，依赖它写代码并不可靠。Node.js 的事件循环由 libuv 驱动，分为多个阶段（定时器、待处理回调、轮询、检查等），每个阶段结束后清空微任务，而微任务又分为 `process.nextTick` 队列与 Promise 队列，前者优先级更高。所以同样一段 `setTimeout` 与 `Promise` 混排的代码，在 Node 里输出的顺序可能与浏览器不同。JavaScript 在 Deno、Worker、Service Worker 里也有各自的调度规则，微任务语义相同，宏任务阶段的划分却不同。这些差异是服务端开发的核心话题，第 16 章会结合流与并发模型展开。
            
            ## 小结
            
            - 调用栈是同步执行的唯一载体，耗时同步代码会阻塞渲染与交互；`await` 只让出当前函数，不会让出主线程，长任务要靠 Worker 或分片才能不卡页面。
            - 浏览器事件循环的顺序是「一个宏任务、清空全部微任务、必要时渲染」，微任务永远先于下一个宏任务，`requestAnimationFrame` 位于渲染步骤之前。
            - `await` 只是 `then` 的语法糖：`await value` 让出一轮微任务，`await Promise` 需要多轮，顺序断言必须用显式等待而不是猜时间。
            - `then` 返回新 Promise，错误沿链冒泡直到遇到 `catch`；`all`、`allSettled`、`race`、`any` 分别在「全部成功」「全部结束」「最先结束」「最先成功」上给出结果。
            - 循环内的 `await` 是串行，独立任务用 `Promise.all` 并发，但必须用手写请求池限制并发上限，`forEach` 里写 `await` 两种目的都达不成。
            - `try/catch` 只能捕获被 `await` 的拒绝，未处理的拒绝交给 `unhandledrejection`，空 `catch` 吞错比崩溃更难排查。
            - 取消与超时统一用 `AbortController` 与 `AbortSignal.any`，竞态问题用「取消旧请求加序号比对」保证最后一次生效。
            - `setTimeout` 的延迟只是下限，嵌套与后台节流都会让它失真；`setInterval` 会漂移，稳定节奏应改用递归 `setTimeout` 配合真实时间计算。
            
            ## 本关速查
            - 微任务队列总是在当前宏任务结束后、下一个宏任务开始前被彻底清空。
            
            > 本关改编自《JavaScript 学习手册》第 09 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            setTimeout(() => console.log('timeout'), 0);
            Promise.resolve().then(() => console.log('promise'));
            console.log('script');
            // 依次输出：script、promise、timeout
            """,
            DemoExpected: """
            script
            promise
            timeout
            """,
            DemoSource: "auto:block1",
            Diagram: "js-event-loop",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Guide/Using_promises", "MDN：使用 Promise", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Statements/async_function", "MDN：async function", "事实核对"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 10,
            Key: "javascript/10-advanced",
            Title: "执行机制与进阶特性",
            Summary: "执行上下文与作用域链、内存管理与垃圾回收、Proxy 与 Reflect、生成器与迭代器协议、Symbol 与元编程、WeakMap/WeakRef、正则表达式进阶。",
            BodyMd: """
            > 导读：执行上下文与作用域链、内存管理与垃圾回收、Proxy 与 Reflect、生成器与迭代器协议、Symbol 与元编程、WeakMap/WeakRef、正则表达式进阶。
            
            ![客栈小剧场 · 执行机制与进阶特性](course/javascript/10-advanced.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            ```js
            function makeCounter() {
              let count = 0;
              return () => ++count;
            }
            
            const c1 = makeCounter();
            const c2 = makeCounter();
            console.log(c1(), c1(), c2());   // 1 2 1
            ```
            
            同一个函数返回了两个互不干扰的计数器，说明每次调用都在创建一套新的环境，而不是共享一份状态。再看另一段代码：
            
            ```js
            console.log(typeof x, typeof f);   // undefined、function
            var x = 1;
            function f() {}
            
            try {
              console.log(y);                  // 抛 ReferenceError（暂时性死区）
            } catch (e) {
              console.log('TDZ', e.name);
            }
            let y = 2;
            
            // 函数表达式按赋值时机生效：此时 g 是 undefined
            console.log(typeof g);             // undefined
            var g = function () {};
            ```
            
            变量在这一行才能访问，意味着引擎在「执行」之前就已经做了一轮「准备」。执行上下文与作用域就是这套准备工作的产物，而内存管理、代理、生成器、迭代器这些进阶特性，全都建立在同一套对象模型与运行机制之上。下面从执行上下文开始，逐层推进到正则表达式的细枝末节。
            
            ## 执行上下文：创建阶段与执行阶段
            
            每进入一段可执行代码，引擎都会创建一个执行上下文，压入执行上下文栈。全局代码、每个函数调用、每个模块都有各自的上下文。一个上下文可以拆成三个部分：
            
            | 组成 | 存放什么 | 何时建立 |
            | --- | --- | --- |
            | 词法环境 | `let`、`const`、`class` 绑定，块级作用域链 | 创建阶段 |
            | 变量环境 | `var` 绑定、函数声明 | 创建阶段 |
            | `this` 绑定 | 当前调用的 `this` 值、`super` 引用 | 创建阶段 |
            
            上下文的生命周期分两个阶段，这个划分是理解很多现象的关键：
            
            1. **创建阶段**：扫描代码，先建立绑定并确定作用域链，再确定 `this`。此时函数声明被完整初始化，`var` 被初始化为 `undefined`，而 `let`、`const` 只「注册」了名字、没有赋值，直到执行到声明那一行才完成初始化。
            2. **执行阶段**：逐行执行代码，完成赋值、调用、求值。
            
            所谓「变量提升」，精确的说法是：**声明在创建阶段就被处理，初始化与赋值发生在各自的位置**。`var`、函数声明、`let`、`const`、`class` 之间的差异全部来自这一条。
            
            作用域链同样在创建阶段建立：函数在定义时就把外层词法环境记在内部槽里，而不是在调用时按调用者查找。这带来两个直接结论：一是闭包能访问定义处的外层变量，哪怕函数在千里之外被调用；二是「遮蔽」是静态的，内层声明了同名变量，整个内层作用域都看不到外层那个，连声明之前的行也一样（TDZ 的来源之一）。
            
            块级作用域是 ES2015 引入的新一层环境：`{}`、`if`、`for` 循环体都会创建词法环境，`let` 与 `const` 绑定在其中；`var` 则穿过块级作用域，直接绑定到最近的函数或全局环境。同一个块里用 `var` 与 `let` 声明同名变量会直接语法错误，而同名的 `let` 出现在嵌套块中只是遮蔽。模块顶层又是另一层环境：模块内的 `var` 不会成为全局对象属性，`this` 为 `undefined`，这是模块与传统脚本最容易被忽略的差异。
            
            ### 提升的精确描述
            
            ```js
            console.log(a);        // undefined：var 已初始化为 undefined
            var a = 1;
            
            console.log(typeof b); // 'function'：函数声明整体被初始化
            function b() {}
            
            if (false) {
              var c = 3;           // 声明照常提升，赋值不执行
            }
            console.log(c);        // undefined
            
            // 块内的函数声明在严格模式下不会漏到块外
            console.log(typeof d); // 'undefined'
            {
              function d() {}
            }
            
            // let 在 TDZ 中访问会抛错
            try {
              console.log(e);
            } catch (err) {
              console.log('let 在 TDZ 中', err.name);
            }
            let e = 4;
            ```
            
            暂时性死区（TDZ）不是一个额外的语法机制，而是「已经注册但尚未初始化」这个状态的自然结果：在初始化前访问，引擎只能抛出 `ReferenceError`。这也解释了为什么 `typeof` 对普通未声明变量返回 `'undefined'`，对 TDZ 中的变量却会抛错——前者根本没有绑定，后者有绑定但没有值。
            
            ::: warn 不要用「提升」来解释闭包
            闭包捕获的是**绑定**而不是值。`var` 在循环里只有一个绑定，所有回调共享它；`let` 每轮循环创建一个新绑定，回调各自持有。这不是「提升」的差别，而是绑定数量的差别。把这一点想清楚，循环里的事件监听、定时器，以及 React 里「闭包拿到了旧状态」的问题就有了统一解释。
            :::
            
            ## this 绑定在创建阶段确定
            
            `this` 的值属于执行上下文的一部分，在创建阶段就被确定，而非在调用时才「查找」。确定规则按优先级排列：
            
            | 写法 | `this` 指向 | 示例 |
            | --- | --- | --- |
            | 箭头函数 | 外层上下文，无法改变 | `() => this` |
            | `new` 调用 | 新创建的对象 | `new F()` |
            | 显式绑定 | `call`、`apply`、`bind` 的第一个参数 | `f.call(obj)` |
            | 方法调用 | 点号前的对象 | `obj.f()` |
            | 普通函数调用 | 严格模式为 `undefined`，否则为全局对象 | `f()` |
            | 类字段箭头函数 | 实例本身 | 类中 `onClick = () => {}` |
            
            箭头函数没有自己的 `this`，它在创建时把外层上下文的 `this` 捕获下来。这也是它在回调里不丢失 `this` 的根本原因，而不是某种语法糖。
            
            ```js
            'use strict';
            const obj = {
              name: 'obj',
              normal() { return this?.name; },
              arrow: () => this?.name,     // 捕获模块顶层的 this
            };
            
            console.log(obj.normal());     // obj
            console.log(obj.arrow());      // undefined，模块顶层 this 为 undefined
            
            const detached = obj.normal;
            console.log(detached());       // undefined：点号前的对象丢了
            console.log(obj.normal.call({ name: 'x' })); // x
            
            function Ctor() { this.v = 1; }
            console.log(new Ctor().v);     // 1
            ```
            
            `this` 的完整规则在第 05 章已经系统展开，这里只强调与执行上下文的关系：它是「创建时确定」的，所以 `bind` 之后再调用不会被 `call` 覆盖，类中作为字段定义的箭头函数也总能拿到实例。这种确定性与前面提到的作用域链、变量环境一样，都是先建立、后执行的产物。
            
            还有一个细节值得记住：`this` 在创建阶段确定，指的是上下文创建时绑定值被写入内部属性，而箭头函数是在**定义时**捕获外层 `this`，两者时间点略有不同。这解释了为什么类字段箭头函数无论被谁调用都能拿到实例，也解释了为什么在原型方法里返回箭头函数、再把它传给事件回调，`this` 仍然指向实例；但如果返回的是普通函数，`this` 就取决于调用方，会丢失。
            
            
            ::: danger 三种最常见的 this 丢失
            回调传给 `setTimeout`、`addEventListener` 处理函数、`Promise.then` 回调，并且在其中使用 `this`，是最常见的丢失场景。要么写成箭头函数，要么在调用处 `bind`，要么使用类字段箭头函数，三者选一，不要混用。
            :::
            
            ## 内存：可达性与标记清除
            
            内存管理在 JavaScript 里是引擎的工作，开发者需要理解的是**判定回收的依据**。现代引擎普遍采用标记清除：从一组根（全局对象、当前调用栈、闭包）出发，沿着引用关系遍历，能到达的对象是存活的，到不了的就是垃圾。引用计数早已退出主流实现，因为它无法处理循环引用。
            
            可达性有一个常被误解的推论：只要某个对象还能从根出发被访问到，它就一定不会被回收；反过来，一个对象即使「逻辑上已经废弃」，只要还挂在某个可达的位置上，就会一直占内存。绝大多数内存泄漏都源于此。
            引擎不会每创建几个对象就回收一次，而是按分配量动态选择时机，同时把回收拆成增量或并发标记，避免长时间停顿。年轻的、存活时间短的对象集中放在新生代，回收成本低；熬过几轮回收后晋升到老生代，那里的回收更昂贵。理解这一分层可以推出两条实践：处理大数组时尽快释放引用，让它停在新生代；长期存活的大缓存应当有上限与淘汰策略，否则会一直占用老生代空间。
            
            
            常见泄漏场景与成因如下：
            
            | 场景 | 成因 | 典型表现 |
            | --- | --- | --- |
            | 未解绑的监听 | 监听器持有回调，回调闭包持有节点或大对象 | 反复进入页面后堆内存持续增长 |
            | 定时器 | `setInterval` 未被清除，回调闭包持续存活 | 组件卸载后仍在执行、请求重复发出 |
            | 闭包持有大对象 | 闭包引用了整份大数组或大响应 | 单次操作后内存不回落 |
            | 全局缓存 | 以对象为键的 `Map` 只增不减 | 缓存本身成为根，永不释放 |
            | 游离 DOM 引用 | 变量持有已从文档移除的节点 | Detached DOM 树在快照中可见 |
            
            ```js
            // 1) 全局缓存：键是 DOM 节点，节点永远无法回收
            const cache = new Map();
            function remember(node) {
              cache.set(node, node.innerHTML);
            }
            
            // 2) 定时器：切换页面后仍持续运行
            function startPolling() {
              return setInterval(() => {
                console.log('轮询中');
              }, 1000);
            }
            const timerId = startPolling();
            // 正确的清理：离开页面时 clearInterval(timerId)
            
            // 3) 游离节点：从文档移除后仍被变量引用
            function forgetPanel(doc) {
              const removed = doc.querySelector('#old-panel');
              removed?.remove();
              // 只要 removed 这个变量还在，对应子树就不可回收
              return removed;
            }
            
            // 4) 监听器：每次渲染都新增，卸载时没有移除
            function bindClicks(button) {
              button.addEventListener('click', function onClick() {
                console.log('点击', this.dataset.id);
              });
              // 缺少 removeEventListener，元素与回调互相持有
            }
            
            console.log(typeof remember, typeof forgetPanel, typeof bindClicks);
            ```
            
            排查这些问题的正规路径在渲染优化一章会详细展开：用 Memory 面板的堆快照对比两次操作前后的对象数量，按构造函数排序，重点看 `Detached HTMLElement` 与不断增长的数组。日常防护则是把「谁创建、谁清理」写进组件生命周期：监听、定时器、缓存、订阅都要有对应的销毁函数。
            
            有一种泄漏特别隐蔽：闭包捕获了整个对象，而实际只需要其中一个字段。把对象整体传给闭包，等于让引擎保留对象的全部引用，包括已经用不到的大数组与缓存。解决方式是在创建闭包前先解构出需要的字段，或传值而不是传引用：
            
            ```js
            function createHandler(order) {
              // 只保留需要的字段，不把整个 order 带进闭包
              const { id, total } = order;
              return () => console.log('提交订单', id, total);
            }
            
            const big = { id: 7, total: 99, lines: new Array(1e6).fill('x') };
            const handler = createHandler(big);
            handler();                       // 闭包里只有 id 与 total 两个原始值
            
            // 反例：闭包持有整个对象，lines 无法被回收
            const leaky = () => console.log('订单', big.id);
            console.log(typeof leaky);
            ```
            
            这也解释了调试面板里一处常见的误判：快照显示某个对象「被闭包引用」，但看不出是哪一行代码，真正的原因往往只是回调里顺手用了整个对象，而调用方以为它已经用完。
            
            
            ## WeakMap、WeakRef 与 FinalizationRegistry
            
            弱引用集合给出了一条与可达性配套的工具：**被弱引用引用的对象，不会因为被引用而存活**。`WeakMap` 的键、`WeakSet` 的成员都是弱引用，键被回收时对应条目自动消失。这正好解决了「用对象做缓存键」造成的泄漏。
            
            ```js
            // 给元素附加元数据，元素被回收时条目自动消失
            const metaStore = new WeakMap();
            
            function renderMeta(el, meta) {
              metaStore.set(el, meta);
            }
            
            // WeakSet：记录「已处理过」的对象，不阻止其回收
            const visited = new WeakSet();
            function once(obj) {
              if (visited.has(obj)) return false;
              visited.add(obj);
              return true;
            }
            
            const obj = { id: 1 };
            console.log(once(obj), once(obj));   // true false
            console.log(metaStore.has(obj));     // false，从未登记
            renderMeta(obj, { dirty: true });
            console.log(metaStore.get(obj));     // { dirty: true }
            ```
            
            弱引用集合有三条硬限制：`WeakMap` 的键、`WeakSet` 的值必须是对象；不可枚举、不可迭代，拿不到「所有条目」，因此不能用来统计、遍历或序列化；没有 `size` 属性。这些限制不是缺陷，而是为了保证垃圾回收的实现效率。需要遍历的缓存就该用 `Map`，并搭配淘汰策略（如 LRU）。
            在原生私有字段 `#x` 出现之前，`WeakMap` 是模拟私有状态的常用手段：模块内部持有一个 `WeakMap`，对外只暴露方法，实例被回收时状态条目自动清除。今天声明私有字段已有语法支持，`WeakMap` 更适合「需要附加在第三方对象上、又不希望污染它们」的元数据场景，例如给 DOM 节点记录虚拟滚动的位置、给事件目标记录防抖计时器。
            
            
            `WeakRef` 与 `FinalizationRegistry` 提供更细粒度的控制：前者用来「可选地」引用一个可能很大的对象，后者在对象被回收后收到通知。它们的 GC 时机完全由引擎决定，不可预测，所以只能用于优化（例如重建耗时资源的缓存），不能用于业务逻辑的正确性。
            
            使用 `WeakRef` 与 `FinalizationRegistry` 时有两处需要特别小心。第一，`deref()` 返回的对象必须在当前同步代码内使用完，因为一旦引用被保存到别处，它就不再是「弱」的，GC 便不会回收它。第二，`FinalizationRegistry` 的回调运行在独立的微任务里，执行时机不确定，甚至可能在页面卸载前都不触发；依赖它做资源释放，会导致「看起来泄漏了」的误报。正确心态是把它们当作可选的优化，而不是资源管理的唯一依赖。
            
            ```js
            const registry = new FinalizationRegistry((label) => {
              console.log('已回收', label);
            });
            
            function createPanel() {
              const panel = { title: '大面板', data: new Array(1e5).fill(0) };
              registry.register(panel, panel.title);
              return new WeakRef(panel);
            }
            
            let ref = createPanel();
            console.log(ref.deref()?.title);   // 可能拿到对象
            setTimeout(() => {
              console.log(ref.deref()?.title); // 可能已被回收，返回 undefined
              // 需要对象时重新创建，而不是强行留住
            }, 2000);
            ```
            
            ::: warn 不要为了「省内存」而滥用 WeakRef
            `WeakRef` 的回收时机受引擎启发式策略影响，同一段代码在不同压力下表现不同。正确的做法是把它当作「缓存可能失效」的信号：`deref()` 返回 `undefined` 时重建对象即可。若用 `WeakRef` 实现引用计数式的资源管理，几乎一定会遇到「明显没用了却迟迟不回收」的问题。
            :::
            
            ### 弱引用集合的 GC 语义
            
            把三者的回收语义放在一起对照，边界就清楚了：
            
            | 结构 | 谁不影响回收 | 可遍历 | 典型用途 |
            | --- | --- | --- | --- |
            | `WeakMap` | 键对象 | 否 | 给对象附加元数据与缓存 |
            | `WeakSet` | 成员对象 | 否 | 标记去重、循环引用检测 |
            | `WeakRef` | `deref()` 返回的对象 | 否 | 可选的大对象缓存 |
            | `Map` / `Set` | 都不影响 | 是 | 需要统计、清理与遍历 |
            
            需要特别注意「弱」只作用于特定位置：`WeakMap` 的值、`WeakRef` 被赋值到普通变量之后，都是强引用。常见的错误是让 `WeakRef` 的目标被存进数组做缓存，结果目标永远可达，回收永远不发生。判断是否真正弱引用，看的是「目标对象是否存在除弱引用之外的路径能从根到达」。
            
            ## Proxy 与 Reflect：拦截对象行为
            
            `Proxy` 允许为一个目标对象挂上「处理器」，拦截 13 种内部操作（trap），其中最常见的六个是 `get`、`set`、`has`、`deleteProperty`、`apply`、`construct`。
            
            | trap | 拦截的语法 | 典型用途 |
            | --- | --- | --- |
            | `get` | 读取属性 `obj.x` | 响应式依赖收集、默认值、私有字段 |
            | `set` | 赋值 `obj.x = v` | 校验、变更通知、不可变封装 |
            | `has` | `'x' in obj` | 白名单字段、虚拟字段 |
            | `deleteProperty` | `delete obj.x` | 禁止删除、记录变更 |
            | `apply` | 调用函数 `fn()` | 函数包装、参数日志、缓存 |
            | `construct` | `new Ctor()` | 构造参数校验、实例缓存 |
            
            `Reflect` 提供与这些 trap 一一对应的方法，语义与默认行为一致。在 trap 内部使用 `Reflect` 而不是手工实现，可以避免遗漏边角情况，同时保留类继承中原型的正确行为。
            
            ```js
            const target = { name: '手册', count: 0 };
            
            const proxy = new Proxy(target, {
              get(t, key, receiver) {
                if (key === 'label') return `${t.name} v${t.count}`;
                return Reflect.get(t, key, receiver);
              },
              set(t, key, value, receiver) {
                if (key === 'count' && typeof value !== 'number') {
                  throw new TypeError('count 必须是数字');
                }
                return Reflect.set(t, key, value, receiver);
              },
              has(t, key) {
                return Reflect.has(t, key) || key === 'label';
              },
              deleteProperty(t, key) {
                if (key === 'name') {
                  console.warn('name 不允许删除');
                  return false;
                }
                return Reflect.deleteProperty(t, key);
              },
            });
            
            proxy.count = 1;
            console.log(proxy.label, 'label' in proxy);  // 手册 v1 true
            try {
              delete proxy.name;                          // 被 trap 拒绝，抛错
            } catch (e) {
              console.log('删除被阻止', e.name);
            }
            console.log(proxy.name);                      // 手册
            try {
              proxy.count = 'x';
            } catch (e) {
              console.log(e.message);
            }
            ```
            
            trap 还有两条不可违反的不变式：如果目标对象的属性是不可配置、不可写的，`get` 必须返回真实值；`set` 不能让它变成另一个值，否则直接抛 `TypeError`。这也是用 `Proxy` 做校验时，要注意目标对象本身的属性描述符的原因。
            
            一个相关且常见的选择题是「对象可迭代要不要用 `Proxy` 拦截 `Symbol.iterator`」。拦截之后，同一个对象可以按上下文呈现不同的迭代顺序，但 `for...of`、展开运算符、解构都会走同一条 trap，调试时很难看出实际遍历了哪里。除非在做可视化或调试工具，否则不要拦截迭代行为。
            
            ::: danger Proxy 的代价
            每个被拦截的属性访问都会多一层函数调用，在高频路径（动画循环、大数组遍历）里开销可观；`Proxy` 也无法被 `structuredClone` 复制，`JSON.stringify` 走的是 `get` trap，行为可能被改变。在需要极致性能的渲染循环里，避免让响应式代理对象参与每帧计算，读取普通值后再参与运算。
            :::
            
            ### 手写一个响应式
            
            `Proxy` 最广为人知的应用是框架的响应式系统。核心只有三件事：读取时收集依赖，赋值时触发依赖，以及嵌套对象也要被代理。下面是一个能把原理讲清的简化版：
            
            ```js
            const targetMap = new WeakMap(); // 对象 → 属性 → 依赖集合
            let activeEffect = null;
            
            function track(target, key) {
              if (!activeEffect) return;
              let deps = targetMap.get(target);
              if (!deps) targetMap.set(target, (deps = new Map()));
              let set = deps.get(key);
              if (!set) deps.set(key, (set = new Set()));
              set.add(activeEffect);
            }
            
            function trigger(target, key) {
              const deps = targetMap.get(target)?.get(key);
              deps?.forEach((effect) => effect());
            }
            
            const isObject = (v) => v !== null && typeof v === 'object';
            
            function reactive(raw) {
              return new Proxy(raw, {
                get(t, key, receiver) {
                  const value = Reflect.get(t, key, receiver);
                  track(t, key);
                  return isObject(value) ? reactive(value) : value;
                },
                set(t, key, value, receiver) {
                  const ok = Reflect.set(t, key, value, receiver);
                  trigger(t, key);
                  return ok;
                },
              });
            }
            
            function effect(fn) {
              activeEffect = fn;
              fn();                       // 首次执行，顺便收集依赖
              activeEffect = null;
            }
            
            const state = reactive({ count: 0, user: { name: '李雷' } });
            effect(() => console.log('渲染', state.count));
            state.count += 1;             // 触发一次
            state.user.name = '韩梅梅';    // 嵌套对象同样被追踪
            effect(() => console.log('用户', state.user.name));
            state.user.name = '王五';
            ```
            
            真实的框架还要解决分支依赖的清理（`if` 分支切换后旧依赖需要移除）、`Map`/`Set` 的拦截、数组方法与长度、批量更新去重与调度队列。但所有复杂度都建立在上面这三步之上，理解了它，再去读框架源码就不会迷路。
            
            手写版本有一个容易忽略的缺陷：副作用函数里如果访问了会变的属性，依赖集合会不断膨胀。例如 `effect(() => console.log(state.a ? state.b : state.c))`，首次访问 `a` 与 `b`，之后 `a` 变成 `false` 访问 `c`，依赖里同时留着 `a`、`b`、`c`，`b` 变化时回调会被无意义地再执行一次。真实实现会在每次执行前清空该副作用收集到的依赖，再重新收集，这套「清扫与重收集」的机制是响应式系统的关键一环。
            
            ## Symbol 与 well-known symbols
            
            `Symbol` 是原始类型，每次调用都返回唯一值，常用作对象上的「内部键」：不会被 `for...in`、`Object.keys`、`JSON.stringify` 发现，适合存放元数据或约定接口，避免与用户属性冲突。`Symbol.for('key')` 则从全局注册表取值，同样的描述返回同一个 Symbol。
            
            真正让 Symbol 有力量的是内置的 well-known symbols，它们定义了 ECMAScript 的扩展协议：
            
            内置 Symbol 的共同特点是「不会出现在普通枚举里」，所以给对象挂上它们不会影响 `Object.keys`、`JSON.stringify` 的结果，也不会与用户数据冲突。这一点让库作者可以把扩展点直接住在对象上，而不必维护一张外部注册表。
            
            
            | Symbol | 作用 | 使用方 |
            | --- | --- | --- |
            | `Symbol.iterator` | 定义如何被 `for...of`、展开、解构遍历 | 同步迭代协议 |
            | `Symbol.asyncIterator` | 定义如何被 `for await...of` 遍历 | 异步迭代协议 |
            | `Symbol.toPrimitive` | 定义对象转原始值的规则 | `+`、比较、模板字符串 |
            | `Symbol.toStringTag` | 定义 `Object.prototype.toString` 的标签 | 类型判断、日志 |
            | `Symbol.hasInstance` | 定义 `instanceof` 的行为 | 鸭子类型检测 |
            | `Symbol.dispose` | 配合 `using` 声明做资源清理 | 显式资源管理提案 |
            
            ```js
            class Money {
              constructor(cents) { this.cents = cents; }
            
              // 决定转字符串、转数字分别走哪条路
              Symbol.toPrimitive {
                if (hint === 'string') return `¥${(this.cents / 100).toFixed(2)}`;
                return this.cents / 100;
              }
            
              get [Symbol.toStringTag]() {
                return 'Money';
              }
            
              static Symbol.hasInstance {
                return typeof obj?.cents === 'number';
              }
            }
            
            const m = new Money(1299);
            console.log(`${m}`, m + 1);                          // ¥12.99 13.99
            console.log(Object.prototype.toString.call(m));      // [object Money]
            console.log({ cents: 5 } instanceof Money);          // true
            ```
            
            自定义 `Symbol.toPrimitive` 时要留意 `hint` 的三种取值：`'string'`（模板字符串、`String()`）、`'number'`（算术、比较）、`'default'`（`+` 与 `==` 的宽松比较）。只写一个分支时，另外两种会回落到默认逻辑，这往往是隐式转换异常的来源。
            
            `Symbol.toStringTag` 的用途不止日志：一些类型判断工具会读取 `Object.prototype.toString.call(x)` 的结果，给自定义类设置标签之后，这类工具就能正确识别。`Symbol.hasInstance` 则把 `instanceof` 从「原型链判断」改成可自定义的语义，适合鸭子类型（只关心有没有某个方法），但也意味着 `instanceof` 不再保证原型链信息，跨模块使用时要想清楚哪一侧更可信。
            
            
            ## 迭代器与生成器协议
            
            迭代协议规定：一个对象只要有 `[Symbol.iterator]()` 方法，该方法返回一个带 `next()` 的迭代器，它就是可迭代的。`next()` 返回 `{ value, done }`。数组、字符串、`Map`、`Set`、`NodeList` 默认都实现了它，所以能直接 `for...of`。
            
            生成器函数（`function*`）是用**暂停**来产出值的函数：每次 `yield` 挂起并把值交给调用方，下次 `next()` 从挂起点继续。返回值形态已经符合迭代器协议，因此生成器天然就是「惰性序列」的载体。
            
            ```js
            // 惰性序列：不提前生成全部元素
            function* naturals(start = 1) {
              let n = start;
              while (true) yield n++;
            }
            
            function* take(iterable, count) {
              if (count <= 0) return;
              let i = 0;
              for (const v of iterable) {
                yield v;
                if (++i >= count) return;
              }
            }
            
            console.log([...take(naturals(10), 5)]);   // [10, 11, 12, 13, 14]
            
            // yield* 委托另一个迭代器，并传递其返回值
            function* flatten(list) {
              for (const item of list) {
                if (Array.isArray(item)) yield* flatten(item);
                else yield item;
              }
            }
            console.log([...flatten([1, [2, [3, 4]], 5])]);
            
            // 双向通信：next 传入的值成为 yield 表达式的结果
            function* dialogue() {
              const name = yield '你叫什么？';
              const mood = yield `你好，${name}，心情如何？`;
              return `${name}：${mood}`;
            }
            const d = dialogue();
            console.log(d.next().value);
            console.log(d.next('小明').value);
            console.log(d.next('不错').value);
            ```
            
            生成器的两个额外能力值得了解。`return()` 与 `throw()` 可以从外部提前结束或注入异常，`for...of` 在 `break` 时会自动调用 `return()`，这正是资源清理可以挂在 `finally` 里的原因。
            
            这一特性可以直接用来做「资源管理」：把打开、使用、清理写在同一个生成器里，调用方只需 `for...of` 遍历，`break` 或抛错时生成器内部的 `finally` 总会执行。
            
            ```js
            function* withResource(path) {
              console.log('打开', path);
              try {
                yield `内容来自 ${path}`;
                yield '第二条内容';
              } finally {
                console.log('关闭', path);     // 无论正常结束还是提前 break 都会执行
              }
            }
            
            for (const line of withResource('/a.txt')) {
              console.log(line);
              break;                          // 触发 return()，finally 被执行
            }
            ```
            异步生成器（`async function*`）与 `for await...of` 则把惰性序列扩展到了异步数据源，适合处理分页接口、流式响应。
            
            ::: note 生成器与 async 的关系
            `async` 函数最早就是用生成器加自动执行器模拟出来的：`co` 库把 `yield promise` 改写为等待并回注。理解「生成器暂停、执行器驱动」这个结构，也就理解了 `await` 的暂停点为什么等价于微任务。今天不再需要手写执行器，但这一层认识在解释调试器行为时仍然有用。
            :::
            
            生成器还有一个与性能相关的特性：`for...of` 遍历生成器时，每次 `next()` 都是一次函数调用与栈帧切换，在元素量很大、又只是做简单映射的场景下，性能不如直接的 `for` 循环。惰性序列的价值在于「不需要的部分根本不计算」，例如从海量日志中找出前 10 条符合条件的记录；若最终仍要遍历全部元素，普通数组往往更快，代码也更直观。选择时要看数据规模与是否真的只需要前缀。
            
            ## defineProperty 与访问器：比字面量更细的控制
            
            对象属性有四个特征：可写（`writable`）、可枚举（`enumerable`）、可配置（`configurable`）、值或访问器。字面量创建的属性四个特征默认都为真，`Object.defineProperty` 则可以逐项指定，不指定的默认为 `false`，这是最容易踩的一个坑。
            
            描述符里最容易被低估的是 `enumerable`：它决定属性是否参与 `for...in`、`Object.keys`、展开运算符、`JSON.stringify` 与 `Object.assign`。内置对象上的方法几乎都是不可枚举的，所以 `for...in` 数组时不会拿到 `map` 和 `filter`，这就解释了「为什么 `for...in` 遍历数组只出下标」；而自定义对象上用 `defineProperty` 定义的方法默认也不可枚举，同样是这个原因。另一个与属性有关的细节是键的顺序：整数键按数值升序，字符串键按插入顺序，Symbol 键永远排在最后。依赖键顺序做序列化时，应当显式排序，而不是赌引擎的枚举顺序。
            
            
            ```js
            const config = {};
            Object.defineProperty(config, 'version', {
              value: '1.0.0',
              writable: false,      // 不能改
              enumerable: false,    // 不出现在 keys / for...in / JSON 中
              configurable: false,  // 不能再次定义或删除
            });
            
            console.log(Object.keys(config));      // []
            console.log(config.version);           // 1.0.0
            try {
              config.version = '2.0.0';            // 严格模式下抛错
            } catch (e) {
              console.log(e.name);                 // TypeError
            }
            
            // 访问器：自定义读取与写入的逻辑
            const temperatures = new WeakMap();
            const sensor = {};
            Object.defineProperty(sensor, 'celsius', {
              get() { return temperatures.get(this) ?? 25; },
              set(v) {
                if (typeof v !== 'number') throw new TypeError('需要数字');
                temperatures.set(this, v);
              },
              enumerable: true,
              configurable: true,
            });
            sensor.celsius = 30;
            console.log(sensor.celsius, Object.keys(sensor));
            ```
            
            访问器与类中的 `get`/`set` 本质相同，区别只在定义位置：前者可以定义在任意对象上，也可以对已有对象后期「改造」；后者在类体里声明，走的是同一条内部机制。需要区分的是「默认不可枚举」这个细节：用 `defineProperty` 定义的方法在 `for...in` 与 `Object.assign` 中都会消失，排查「数据序列化后字段不见了」时先检查属性描述符，往往三分钟就能定位。
            
            ## structuredClone 与深拷贝
            
            深拷贝的实现方式有好几种，行为差异很大：
            
            | 方式 | 循环引用 | 函数与原型 | `Date` / `Map` / `Set` | 适用场景 |
            | --- | --- | --- | --- | --- |
            | 展开运算符 | 不支持 | 函数丢失 | 不保留类型 | 一层浅拷贝 |
            | `JSON.parse(JSON.stringify())` | 抛错 | 全部丢失 | 退化为字符串或空对象 | 纯数据、无日期 |
            | 手写递归 | 加 `WeakMap` 可支持 | 自行处理 | 需逐一判断 | 有特殊需求 |
            | `structuredClone` | 支持 | 抛错 | 正确保留 | 绝大多数场景 |
            
            `structuredClone` 是浏览器与 Node 都内置的标准方案，支持循环引用、`Date`、`Map`、`Set`、`ArrayBuffer`、`Blob`、`Error` 等类型，但无法克隆函数、`Symbol`、`WeakMap`、DOM 节点，遇到会直接抛 `DataCloneError`。
            
            ```js
            const original = {
              name: '订单',
              created: new Date('2026-01-01'),
              tags: new Set(['新客']),
              meta: new Map([['source', 'web']]),
            };
            original.self = original;              // 循环引用
            
            const cloned = structuredClone(original);
            console.log(cloned.created instanceof Date, cloned.self === cloned);
            
            // 拷贝时转换：可以传入 transfer 列表转移所有权
            const buf = new ArrayBuffer(8);
            const copy = structuredClone({ buf }, { transfer: [buf] });
            console.log(copy.buf.byteLength, buf.byteLength);  // 8 0
            
            // 需要保留函数与原型时，使用自定义递归
            function deepClone(value, seen = new WeakMap()) {
              if (value === null || typeof value !== 'object') return value;
              if (seen.has(value)) return seen.get(value);     // 处理循环引用
              const out = Array.isArray(value)
                ? []
                : Object.create(Object.getPrototypeOf(value));
              seen.set(value, out);
              for (const key of Reflect.ownKeys(value)) {
                out[key] = deepClone(value[key], seen);
              }
              return out;
            }
            
            const obj = { fn() { return 1; } };
            const manual = deepClone(obj);
            console.log(manual.fn());                                    // 1
            console.log(Object.getPrototypeOf(manual) === Object.prototype);
            ```
            
            选择顺序很简单：能用 `structuredClone` 就用它，遇到函数或原型需求再考虑手写递归，`JSON` 往返只适合确定无日期、无 `undefined`、无嵌套特殊结构的纯数据。
            
            手写递归还有两处容易遗漏。其一，复制对象时要保留原型，否则类的实例会退化为普通对象，方法全部丢失；上面用 `Object.create(Object.getPrototypeOf(value))` 解决了这一点。其二，`Object.keys` 会漏掉不可枚举属性与 Symbol 键，需要完整复制时应当用 `Reflect.ownKeys`，并按属性描述符逐一复制，否则获取器和只读属性会在拷贝后变成普通值。这两点决定了「深拷贝」到底是复制数据还是复制对象。
            
            ## 正则表达式进阶
            
            正则的功能早已超出「匹配字符串」，但用好它需要分清「语法糖」与「真正的陷阱」。
            分析正则时先区分两种目标：验证（判断整个字符串是否符合格式）与提取（从文本中找出所有匹配）。验证应该用 `^` 与 `$` 锚定两端，并且优先使用「排除特定字符」的字符类；提取则往往需要 `g` 标志与 `exec`/`matchAll`，并注意多行文本要加 `m` 标志。混用两者是许多正则 bug 的起点：没有锚定的验证正则在长文本里会匹配到中间片段，看上去「有时对有时错」。
            
            
            ```js
            // 命名分组：比数字下标可读，可直接解构
            const date = /(?<year>\d{4})-(?<month>\d{2})-(?<day>\d{2})/u
              .exec('2026-02-14');
            console.log(date.groups.year, date.groups.month);
            
            // 后行断言：密码中至少一个大写字母，且前一位不是数字
            const safe = /(?<!\d)[A-Z]/u.test('aG');    // true
            const unsafe = /(?<!\d)[A-Z]/u.test('1G');  // false
            
            // matchAll 一次拿到全部匹配与分组信息
            const text = 'id=1; id=22; id=333';
            const ids = [...text.matchAll(/id=(?<id>\d+)/gu)].map((m) => m.groups.id);
            console.log(ids);                            // ['1', '22', '333']
            
            // u 标志让 \p{...} 生效；v 标志是 u 的增强，支持集合运算
            console.log(/\p{Script=Han}+/u.test('汉字')); // true
            const hasDigit = /[\p{L}--\p{ASCII}]/v;       // v 标志下的字符差集
            console.log(hasDigit.test('汉'), hasDigit.test('a'));
            
            // 具名分组 + replace 回调
            const masked = '13812345678'.replace(
              /^(?<prefix>\d{3})\d{4}(?<suffix>\d{4})$/u,
              '$<prefix>****$<suffix>',
            );
            console.log(masked);                         // 138****5678
            ```
            
            ::: danger 灾难性回溯
            嵌套量词是最危险的结构：`(a+)+$`、`(\w*)*`、`(.*)*` 在长字符串上会让尝试次数呈指数增长。构造一个长度几十的输入就足以让页面卡死几秒。规避方法有三条：避免嵌套量词；用占有量词或原子组（需要引擎支持，或改用其他写法）；对用户输入的长度设上限，并优先使用更具体的字符类（`[^"]*` 优于 `.*`）。
            :::
            
            ```js
            // 危险写法：嵌套量词，输入越长，回溯次数越呈爆炸式增长
            const bad = /(a+)+$/;
            
            // 改进一：合并量词，语义相同但只有单层回溯
            const good = /a+$/;
            
            // 改进二：用具体的字符类代替「任意字符 + 量词」
            const quoted = /"[^"]*"/;
            
            // 带 g 标志的正则会在多次 test 之间保留 lastIndex
            const flag = /id=(\d+)/g;
            const s = 'id=1; id=2';
            console.log(flag.test(s), flag.lastIndex);  // true 4
            console.log(flag.test(s), flag.lastIndex);  // true 10
            console.log(flag.test(s), flag.lastIndex);  // false 0，绕回起点
            
            const long = 'a'.repeat(22) + 'b';          // 只多 10 个字符
            const t0 = performance.now();
            console.log(bad.test(long));                 // false
            console.log('危险写法耗时', Math.round(performance.now() - t0));
            
            const t1 = performance.now();
            console.log(good.test(long), quoted.test('"hello"'));
            console.log('改进写法耗时', Math.round(performance.now() - t1));
            ```
            
            一组实用规则：`^` 与 `$` 在多行模式下要配合 `m` 标志；`g` 标志会让 `test()` 带上 `lastIndex` 状态，同一个正则复用时要小心结果在「命中」与「未命中」之间来回跳；`replace` 的第二个参数用函数时，函数收到的是全部捕获组与偏移量，修改时注意参数个数。正则写得越具体，性能与可读性都越好。
            
            ## 小结
            
            - 执行上下文在创建阶段建立词法环境、变量环境与 `this` 绑定，在执行阶段赋值求值；所谓提升就是「声明已处理、赋值未发生」。
            - 作用域链由词法环境串联，闭包捕获的是绑定而不是快照，因此 `var` 循环只共享一个绑定，`let` 每轮新建。
            - 垃圾回收依据可达性判定，从根出发不可达才会回收；大多数「内存泄漏」都是对象仍被某些引用挂着。
            - 未解绑的监听、未清理的定时器、闭包持有大对象、只增不减的全局缓存、游离 DOM 引用是最常见的五类泄漏。
            - `WeakMap` 与 `WeakSet` 的弱引用不阻止回收、不可遍历，适合对象键缓存；`WeakRef` 与 `FinalizationRegistry` 的时机不可预测，只能用于优化。
            - `Proxy` 拦截内部操作、`Reflect` 提供对应的默认行为，两者配合可以透明地增强对象；响应式系统的核心是读取收集依赖、写入触发依赖。
            - 生成器以暂停方式实现惰性序列与双向通信，`yield*` 可委托其他迭代器；well-known symbols 定义了可迭代、转原始值、类型标签等扩展协议。
            - `structuredClone` 支持循环引用与多数内置类型，但不支持函数与原型；`JSON` 往返只适合纯数据。正则要避免嵌套量词造成灾难性回溯。
            
            ## 本关速查
            - 执行上下文：创建阶段与执行阶段
            - this 绑定在创建阶段确定
            - 内存：可达性与标记清除
            - WeakMap、WeakRef 与 FinalizationRegistry
            
            > 本关改编自《JavaScript 学习手册》第 10 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            function makeCounter() {
              let count = 0;
              return () => ++count;
            }
            
            const c1 = makeCounter();
            const c2 = makeCounter();
            console.log(c1(), c1(), c2());   // 1 2 1
            """,
            DemoExpected: "1 2 1",
            DemoSource: "auto:block1",
            Diagram: null,
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Execution_model", "MDN：执行模型", "事实核对"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Global_Objects/Proxy", "MDN：Proxy", "讲法参考"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 11,
            Key: "javascript/11-errors",
            Title: "错误处理与调试",
            Summary: "Error 类型层级与自定义错误、throw 与 try/catch/finally、异步错误捕获、window.onerror 与 unhandledrejection、console 全家桶、断点与性能面板。",
            BodyMd: """
            > 导读：Error 类型层级与自定义错误、throw 与 try/catch/finally、异步错误捕获、window.onerror 与 unhandledrejection、console 全家桶、断点与性能面板。
            
            ![客栈小剧场 · 错误处理与调试](course/javascript/11-errors.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            `try/catch` 写得对不对，决定了一个项目在出问题时是「日志里一眼看到原因」还是「用户截图给你看白屏」。这一章讲错误的分类、传播路径、怎么捕获，以及怎么调试。
            
            ## 错误的五个来源
            
            | 来源 | 典型表现 | 能否预防 |
            | --- | --- | --- |
            | 语法错误 | 整个文件不执行，构建期就报 | 是（构建 + ESLint） |
            | 运行时错误 | `TypeError`、`ReferenceError` | 部分（类型检查 + 校验） |
            | 逻辑错误 | 不报错但结果不对 | 只能靠测试 |
            | 网络与外部依赖 | 超时、5xx、返回结构变了 | 部分（校验 + 重试） |
            | 用户与环境 | 不支持的 API、异常输入 | 部分（特性检测 + 边界校验） |
            
            ::: note 语法错误不影响其他文件
            浏览器加载脚本时，某个文件解析失败只会让那一个文件不执行，其他文件照常运行。但在打包后的产物里，整包会一起失败——这也是为什么构建期必须把语法错误拦住。
            :::
            
            ## Error 对象
            
            ```js
            const err = new Error("订单金额不合法");
            
            console.log(err.message);    // 订单金额不合法
            console.log(err.name);       // Error
            console.log(err.stack);      // 错误信息 + 调用栈（属性名不是标准的）
            
            // 标准内置子类
            new TypeError("参数应该是数字");
            new RangeError("数组长度必须是正整数");
            new SyntaxError("JSON 格式错误");
            new ReferenceError("访问了未声明的变量");
            new URIError("URI 编码错误");
            ```
            
            | 子类 | 触发场景 |
            | --- | --- |
            | `TypeError` | 调用了非函数、读 `null` 的属性 |
            | `RangeError` | 数值越界、非法长度 |
            | `SyntaxError` | 解析失败（`JSON.parse`、`eval`） |
            | `ReferenceError` | 变量未声明 |
            | `URIError` | `decodeURIComponent` 参数非法 |
            
            ::: warn `stack` 不是标准属性，但各引擎都实现了
            错误捕获上报时 `err.stack` 是定位问题的关键信息。注意它是**惰性采集**的：同一个错误对象重复读取 `stack` 可能开销很大，且不同浏览器格式不同，上报前最好做一次截断。
            :::
            
            ## 自定义错误
            
            业务代码一定要用自定义错误类型，否则调用方只能匹配字符串。
            
            ```js
            export class AppError extends Error {
              constructor(message, code) {
                super(message);
                this.name = "AppError";
                this.code = code;
                // 修复 instanceof 在转译后失效的问题
                Object.setPrototypeOf(this, new.target.prototype);
              }
            }
            
            export class NotFoundError extends AppError {
              constructor(what) {
                super(`${what} 不存在`, "NOT_FOUND");
                this.name = "NotFoundError";
              }
            }
            
            export class ValidationError extends AppError {
              constructor(fields) {
                super("参数校验失败", "VALIDATION");
                this.name = "ValidationError";
                this.fields = fields;
              }
            }
            
            try {
              throw new NotFoundError("用户 42");
            } catch (e) {
              if (e instanceof NotFoundError) {
                console.log(e.code);    // NOT_FOUND
              }
            }
            ```
            
            ::: tip 为什么需要 `Object.setPrototypeOf`
            用 Babel 把 `class` 转成 ES5 时，继承 `Error` 会丢掉原型链，`instanceof` 返回 `false`。这一行是为了在转译后的代码里保持原型链正确。目标是 ES2015+ 时可以省掉。
            :::
            
            ## try/catch/finally
            
            ```js
            function run() {
              try {
                const data = JSON.parse('{"a":}');
                return data;
              } catch (e) {
                console.error("解析失败：", e.message);
                return null;
              } finally {
                console.log("无论如何都执行");
              }
            }
            
            await run();
            ```
            
            | 部分 | 执行时机 | 注意 |
            | --- | --- | --- |
            | `try` | 正常执行 | 里面只放**可能出错且能处理**的代码 |
            | `catch` | 抛出异常时 | 参数在块内可见，出了块就没了 |
            | `finally` | 无论成败 | 里面 `return` 会覆盖前面的返回值 |
            
            ::: warn finally 里的 return 会吞掉异常
            `finally { return 1 }` 会让正在抛出的异常被静默丢弃。`finally` 只应该做清理（关闭连接、释放锁），不要有返回值。
            :::
            
            **捕获范围越小越好。** 把整个函数体包在 `try` 里，会把不相关的错误也吞掉，让真正的问题藏起来。
            
            ```js
            // 错误：所有错误都被当成解析失败
            try {
              const cfg = readConfig();
              const data = JSON.parse(raw);
              save(data);
            } catch (e) {
              return fallback;         // 到底哪一步错了？
            }
            
            // 正确：只包住需要处理的那一句
            const cfg = readConfig();
            let data;
            try {
              data = JSON.parse(raw);
            } catch (e) {
              throw new ValidationError({ raw: "不是合法 JSON" });
            }
            save(data);
            ```
            
            ## 异步错误
            
            同步代码的 `try/catch` 抓不到异步回调里的异常，这是最常见的漏网之处。
            
            ```js
            // 1. throw 发生在回调里：catch 抓不到
            try {
              setTimeout(() => {
                throw new Error("boom");
              }, 0);
            } catch (e) {
              console.log("永远不会执行");
            }
            
            // 2. Promise 拒绝：catch 抓不到
            try {
              Promise.reject(new Error("boom"));
            } catch (e) {
              console.log("也是不会执行");
            }
            
            // 3. await 的拒绝：能抓到
            try {
              await Promise.reject(new Error("boom"));
            } catch (e) {
              console.log("抓到了：", e.message);
            }
            ```
            
            ::: danger 未处理的 Promise 拒绝会让进程退出
            Node 15 之后，未处理的 rejection 默认终止进程。浏览器里则只是控制台报错，但功能已经坏了。所有 `promise` 都要有 `.catch` 或 `await` + `try`，或者用全局 `unhandledrejection` 兜底。
            :::
            
            ## 全局兜底
            
            ```js
            window.addEventListener("error", (event) => {
              // 资源加载失败时 event.message 为 undefined
              if (!event.message) {
                report({ type: "resource", target: event.target?.src });
                return;
              }
              report({
                type: "js",
                message: event.message,
                filename: event.filename,
                lineno: event.lineno,
                colno: event.colno,
                stack: event.error?.stack,
              });
            });
            
            window.addEventListener("unhandledrejection", (event) => {
              report({
                type: "promise",
                reason: String(event.reason?.message ?? event.reason),
                stack: event.reason?.stack,
              });
            });
            
            function report(payload) {
              // 用 sendBeacon 保证页面卸载时也能发出去
              navigator.sendBeacon(
                "/api/log",
                new Blob([JSON.stringify(payload)], {
                  type: "application/json",
                })
              );
            }
            ```
            
            | 事件 | 捕获内容 |
            | --- | --- |
            | `window.onerror` / `error` | 同步运行时错误、资源加载失败 |
            | `unhandledrejection` | 未处理的 Promise 拒绝 |
            | `error` 事件的冒泡 | 不冒泡，资源错误要在捕获阶段监听 |
            | `console.error` | 只是日志，不能当监控 |
            
            ::: note 上报要做去重与限流
            SDK 自身出错、循环报错、同一个错误每分钟几十次，都会把日志打爆。按「错误指纹 + 时间窗口」去重，并给单页设置上报上限。
            :::
            
            ## 防御式写法
            
            ```js
            // 1. 接收外部数据先校验
            function parseUser(raw) {
              if (typeof raw !== "object" || raw === null) {
                throw new ValidationError({ raw: "不是对象" });
              }
              const { id, name } = raw;
              if (!Number.isInteger(id) || typeof name !== "string") {
                throw new ValidationError({ raw: "字段类型错误" });
              }
              return { id, name };
            }
            
            // 2. 数组索引访问要判空
            const first = list?.at(0) ?? null;
            
            // 3. 消耗性 API 用 AbortController 兜底超时
            const ac = new AbortController();
            setTimeout(() => ac.abort(), 5000);
            const res = await fetch(url, { signal: ac.signal });
            ```
            
            ```js
            // 反例：靠抛错判断存在与否
            function exists(path) {
              try {
                readFileSync(path);
                return true;
              } catch {
                return false;
              }
            }
            
            // 正例：用专门的判断 API
            function exists(path) {
              return existsSync(path);
            }
            ```
            
            ## 调试手段
            
            ```bash
            # 1. 看 Console 第一条错误（后面的常是连锁反应）
            # 2. 断点：Sources 面板，或在代码里写 debugger
            # 3. 条件断点：右键行号 → Add conditional breakpoint
            # 4. 日志断点：右键行号 → Add logpoint，不暂停
            # 5. Network 面板过滤 XHR，看请求与响应
            # 6. 黑盒脚本：右键调用栈里的库文件 → Blackbox script
            ```
            
            | 现象 | 优先怀疑 |
            | --- | --- |
            | `Cannot read properties of undefined` | 上一层返回了 `undefined`，或缺 `await` |
            | 报错位置和写的代码对不上 | sourcemap 没生成 / 没加载 |
            | 偶发、刷新就好 | 时序问题、未处理的异步、缓存 |
            | 只在生产环境出错 | 压缩混淆、环境变量、浏览器差异 |
            | 页面白屏但控制台干净 | 检查 Network 里是否有失败请求 |
            
            ::: tip `debugger` 也能用在打包产物里
            生产环境临时排查时，在 Sources 里对压缩代码下断点，配合 Pretty Print（`{}` 按钮）格式化，比重新发版快得多。
            :::
            
            ## 小结
            
            - 错误分语法、运行时、逻辑、网络、环境五类，能拦截前两类就该在构建期拦截。
            - 业务错误用自定义 `Error` 子类并带 `code`，调用方用 `instanceof` 判断而不是匹配字符串。
            - 继承 `Error` 时加 `Object.setPrototypeOf(this, new.target.prototype)`，避免转译后 `instanceof` 失效。
            - `finally` 只做清理，不要在其中 `return`，否则会吞掉异常。
            - `try` 只包住需要处理的那一句，包太大等于把问题藏起来。
            - 异步错误只有 `await` 的拒绝能被 `try/catch` 抓到，其余靠 `.catch` 与全局事件兜底。
            - 全局用 `error` + `unhandledrejection` 上报，做指纹去重与限流。
            - 与其到处 `try`，不如在边界校验参数、给请求加超时。
            
            ## 本关速查
            - 错误的五个来源
            - Error 对象
            - 自定义错误
            - try/catch/finally
            
            > 本关改编自《JavaScript 学习手册》第 11 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            const err = new Error("订单金额不合法");
            
            console.log(err.message);
            console.log(err.name);
            console.log(err.stack.split("\n")[0]);
            console.log(new TypeError("金额应为数字").name);
            """,
            DemoExpected: """
            订单金额不合法
            Error
            Error: 订单金额不合法
            TypeError
            """,
            DemoSource: "override:path-free",
            Diagram: null,
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Global_Objects/Error", "MDN：Error", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/API/console", "MDN：console", "事实核对"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 12,
            Key: "javascript/12-browser-performance",
            Title: "浏览器渲染与性能优化",
            Summary: "关键渲染路径、重排与重绘、合成层与动画、Core Web Vitals、懒加载与预加载、缓存策略、Web Worker、内存泄漏检测与排障手法。",
            BodyMd: """
            > 导读：关键渲染路径、重排与重绘、合成层与动画、Core Web Vitals、懒加载与预加载、缓存策略、Web Worker、内存泄漏检测与排障手法。
            
            ![客栈小剧场 · 浏览器渲染与性能优化](course/javascript/12-browser-performance.png)
            
            ![概念图解](course/diagrams/js-render.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            页面滚动时偶尔卡一下，点击按钮后要等半秒才出现反馈，首屏图片总是在文字之后才慢慢出现。这些体感的来源并不同：前者多半是主线程被长任务占住，后者可能是布局与绘制被反复触发，图片晚到则涉及加载优先级与缓存。性能优化的难点不在于技巧的数量，而在于把「用户感受到的慢」映射到渲染管线的具体环节上。
            
            这条映射之所以难，是因为同一段代码在不同设备、不同网络、不同并发负载下的表现差异巨大。开发机上流畅的动画，到了中低端手机上可能每帧都超出预算；本地接口几十毫秒的响应，到了弱网环境会变成几秒。所以性能问题的第一手材料必须是现场数据，而不是开发者的体感。很多团队把优化做成「上线的最后一步」，后果是基线从未建立，改完之后也无法判断是变快了还是变慢了。
            
            浏览器里有一句经验说法：一帧的预算大约是 16 毫秒，留给脚本执行的实际时间往往不到 10 毫秒。超过这个预算，下一帧就来不及提交，用户看到的是一次卡顿。所有「让主线程更闲」的手段，本质上都是在把每个任务压缩到预算之内，或者把任务移出主线程。这个数字也解释了为什么 50 毫秒被定义为长任务的门槛：它已经足以让用户感觉到输入延迟。
            
            一帧内留给脚本的时间只是预算的一部分，样式计算、布局与绘制都要从中分走份额。因此「脚本只用了 8 毫秒」并不代表不会掉帧：若布局本身需要 20 毫秒，这一帧仍然会超时。评估时应当把脚本与渲染两部分的耗时相加，再与预算比较，而不是只看 JS 的执行时间。
            
            还有一个常被忽略的视角：性能问题往往来自「首屏之后」。首屏加载最慢的那一次，用户多少有心理准备；真正让人烦躁的是点击筛选条件后列表要等两秒、切换标签页时白屏一下、输入框里打字却要延迟出现。这类问题的根因通常在「一次交互触发了整页重渲染」，而不是单个 API 用得不好。所以优化清单应当覆盖「首屏、交互、持续滚动」三类场景，而不是只盯加载阶段。
            
            更麻烦的是，性能问题有「掩盖效应」：主线程被长任务占住时，其他问题会被一起放大，看起来处处都慢；而一旦把最长的那个任务拆掉，许多次级问题会同时消失。因此定位的第一步不是逐项排查，而是找到「最贵的那一处」，这也正是 Performance 面板存在的意义。
            
            下面沿浏览器的渲染管线走一遍，从 HTML 到合成，逐环节说明它会做什么、什么时候会被迫重做，再用 Core Web Vitals 把这些环节量化，最后落到资源加载、Worker、虚拟列表与内存排查这些可操作的层面。
            
            ## 关键渲染路径：从字节到像素
            
            浏览器把一段 HTML 变成屏幕上的像素，需要经过一条确定的流水线：
            
            | 阶段 | 做什么 | 对应产物 | 主要开销来源 |
            | --- | --- | --- | --- |
            | 解析 | 流式解析 HTML，构建 DOM | DOM 树 | 阻塞解析的脚本、过大 DOM |
            | 样式 | 解析 CSS，构建样式规则 | CSSOM | 大而深的 CSS、低效选择器 |
            | 布局 | 计算每个盒子的位置与尺寸 | Render 树与几何信息 | 布局范围扩大、强制同步布局 |
            | 绘制 | 生成绘制指令与图层 | 绘制记录、图层 | 大面积重绘、复杂阴影与滤镜 |
            | 合成 | 把图层交给合成器，按帧组装 | 帧 | 图层过多、合成层内存 |
            
            这条流水线的两个关键性质决定了优化的方向：一是**依赖关系严格**，任何阶段的输入变化都会让它之后的阶段重做；二是**并非每帧都全量执行**。如果一次修改只影响合成阶段的输入（例如只改 `transform`），浏览器可以跳过布局与绘制，直接把新图层交给合成器。绝大部分「动画优化」技巧，本质上都是在争取「只走合成」这条路。
            
            ```html
            <!doctype html>
            <html lang="zh-CN">
              <head>
                <meta charset="utf-8" />
                <title>关键渲染路径</title>
                <!-- CSS 会阻塞渲染：先拿到它，才能绘制首屏 -->
                <link rel="stylesheet" href="/style.css" />
                <!-- 脚本默认阻塞解析：加上 defer 让它不挡 HTML 解析 -->
                <script defer src="/app.js"></script>
              </head>
              <body>
                <h1>首屏内容</h1>
                <img src="/hero.avif" width="1200" height="600" alt="" />
              </body>
            </html>
            ```
            
            `<script>` 默认是同步执行的：浏览器遇到它必须停下解析、下载并执行完，才继续构建 DOM。`defer` 让脚本在解析完成后、`DOMContentLoaded` 之前按顺序执行；`async` 则下载完立即执行，与解析顺序无关。首屏关键路径上，脚本阻塞得越久，首次绘制就越晚。
            
            DOM 的规模同样影响整条流水线。节点越多，样式匹配、布局树构建与绘制指令生成的成本越高；嵌套越深，布局的计算量越大。上万节点的长列表会让每次布局都明显变慢，这也是虚拟列表存在的原因。评价 DOM 规模不必追求某个数字，关键看交互时 `Recalculate Style` 与 `Layout` 的耗时占比是否随内容增长而线性上升。
            
            样式改动的影响面也有规律：修改根节点的字号会导致整棵树重新计算样式，修改一个叶子的颜色通常只影响局部。排查「改一处、卡全局」的问题时，先在 Performance 面板里看 `Recalculate Style` 覆盖的节点数量，再决定是否把大范围的样式变更收敛到更小的容器上。
            
            ## 重排与重绘：哪些修改会触发全链路
            
            修改 CSS 属性，触发的范围并不相同。可以按「是否改变几何」与「是否改变外观」分三类：
            
            | 修改类型 | 触发链路 | 典型属性 |
            | --- | --- | --- |
            | 重排类 | 重排+重绘 | `width`、`height`、`margin`、`padding`、`top`、`font-size`、`display` |
            | 外观变化 | 绘制、合成 | `color`、`background`、`border-radius`、`box-shadow`、`visibility` |
            | 合成变化 | 仅合成 | `transform`、`opacity`、`filter`（部分情况） |
            
            重排（layout）之所以昂贵，是因为布局具有「传染性」：改动一个元素可能让它后面的兄弟元素、父容器甚至整页重新计算。重绘（paint）只重画受影响区域，但在大面积渐变、阴影、毛玻璃效果下同样不便宜。
            
            `transform` 与 `opacity` 能走合成层，是因为它们的作用可以被表达为一个变换矩阵或透明度，合成器线程持有图层纹理，可以直接在 GPU 上完成，主线程即使正忙，动画也不会卡住。这也是「用 `transform: translate` 做位移动画、而不是改 `left/top`」的完整理由，不只是「性能更好」四个字。
            
            图层不是越多越好。每个图层都是一份独立的纹理，占用显存，合成时也要逐层上传与混合。浏览器会按 `will-change`、`transform`、`opacity` 动画、`position: fixed`、`filter` 等条件自动创建图层，开发者只需要在必要时「临时提示」。另一个常见现象是「层爆炸」：一个列表里每个项都加了 `will-change: transform`，滚动时显存瞬间飙升，表现反而是卡顿与崩溃。
            
            合成的另一项收益是「滚动与惯性滚动不依赖主线程」。页面滚动本身由合成器推进，只要没有监听 `scroll` 并在回调里修改布局，滚动可以在主线程繁忙时继续流畅进行。反过来，一旦 `scroll` 监听里读写 DOM，滚动就会退化成「跟主线程走」，卡顿立刻显现。
            
            合成层还带来了「异步滚动」：用户滚动时合成器可以先按旧内容平移画面，等主线程空闲时再补齐新区域的内容，这在首屏之后的快速滑动中尤其明显。代价是主线程跟不上时，用户会看到短暂空白或旧内容残留，因此滚动驱动的固定顶栏、吸顶元素应尽量用 `position: sticky` 这类合成友好方案，而不是每帧用脚本修改位置。
            
            ```css
            .panel {
              /* 交给合成器：不触发布局与绘制 */
              transform: translate3d(0, 0, 0);
              transition: transform 200ms ease, opacity 200ms ease;
            }
            
            .panel.is-open {
              transform: translate3d(0, 0, 0) scale(1);
              opacity: 1;
            }
            
            /* 避免的同时：left 会触发重排 */
            .legacy-panel {
              position: absolute;
              left: 0;
              transition: left 200ms ease;
            }
            ```
            
            除了属性选择，还有一个常被忽视的手段是 `contain`。给容器声明 `contain: layout` 或 `contain: paint`，等于告诉浏览器「这个容器的内部布局与外部无关」，局部变化就只需要在容器内重排与重绘。列表、卡片、图表这类独立区块加上 `contain` 之后，滚动时的重绘范围会明显收窄；若更激进地使用 `content-visibility: auto`，屏幕外的内容连渲染都会被跳过。风险在于这些属性会改变布局的边界条件，使用前要确认容器内部的定位与溢出行为没有被依赖。
            
            ::: warn will-change 不是越多越好
            `will-change: transform` 会提前提示浏览器创建图层，看似能让动画更顺滑，但每个图层都占用显存与 GPU 时间。大量元素常驻 `will-change`，在移动端会明显增加内存压力，反而造成掉帧与崩溃。正确用法是「即将动画时加上，动画结束后移除」，或者只在少数关键元素上使用。
            :::
            
            ## 强制同步布局：读写交替的代价
            
            浏览器是「惰性布局」的：写操作只标记脏标记，等真正需要读取布局信息或到达渲染帧时才统一计算。这个设计让连续的写操作可以批量合并，代价是**一旦读取布局信息，浏览器就必须立刻把脏标记处理完**再返回准确结果。如果代码在循环里「写、读、写、读」，每一轮都会触发一次完整的同步布局，这就是 layout thrashing。
            
            ```js
            const items = document.querySelectorAll('.item');
            
            // 反例：每轮都先写宽度、再读高度，读操作强制同步布局
            items.forEach((el) => {
              el.style.width = el.parentElement.clientWidth / 3 + 'px';
              console.log(el.offsetHeight);      // 每次读取都触发一次布局
            });
            
            // 正例：先集中读，再集中写
            const widths = Array.from(items, (el) => el.parentElement.clientWidth / 3);
            items.forEach((el, i) => {
              el.style.width = widths[i] + 'px';
            });
            ```
            
            识别方式很简单：在 DevTools 的 Performance 录制里搜索 `Recalculate Style` 与 `Layout` 的次数，若在动画或滚动中频繁出现，且多个 `Layout` 之间夹着脚本，基本可以确定是读写交替。另一个高频来源是在 `requestAnimationFrame` 回调里修改样式后又立即读取尺寸，正确做法是把「读」放在帧的早期或 `MutationObserver` 回调里，把「写」集中到最后一处。
            
            在 Performance 面板里定位时，可以按任务聚合、按类型过滤，把「脚本」与「渲染」的耗时分开看。若一次任务里出现了 `Layout` 且它的上方直接挂着某个脚本函数，调用栈会告诉你是哪一行触发了它；Chrome 还会在帧视图里给超预算的帧标红。比起逐行读代码去猜哪里写了布局读取，这个证据链要可靠得多。
            
            ::: key 一个判断口诀
            凡是名称里带 `offset`、`client`、`scroll` 的读取，以及 `getBoundingClientRect`、`getComputedStyle`，都会强制布局计算。把它们从循环里拿出来，或改用不依赖布局的方式（`transform`、`IntersectionObserver`），就能避开大部分 thrashing。
            :::
            
            滚动监听是最容易触发 thrashing 的场景：用户滚动时浏览器已经在准备下一帧的布局，若脚本在 `scroll` 回调里读取位置并立刻修改样式，等于在每帧布局完成前又插了一次布局。稳妥的做法是回调里只记下 `scrollTop`，在 `requestAnimationFrame` 中统一计算并写入样式；如果只是判断「元素是否进入视口」，直接交给 `IntersectionObserver`，连读取都不需要。
            
            ## Core Web Vitals：把体感变成数字
            
            Core Web Vitals 用三个指标概括用户对加载、交互与视觉稳定性的感受。它们的取值口径会随版本调整，使用时以官方文档为准，重点是理解含义与常见手段：
            
            | 指标 | 衡量什么 | 常见问题 | 优化手段 |
            | --- | --- | --- | --- |
            | LCP | 最大内容绘制时间 | 首图过大、字体慢 | 预加载、压缩、SSR |
            | INP | 用户交互到页面响应的延迟 | 长任务占满主线程 | 拆分长任务、让出主线程、Worker |
            | CLS | 布局偏移累计 | 图片无尺寸、插入广告 | 预留尺寸、占位骨架 |
            
            三个指标对应的优化各有侧重。LCP 的关键在于「让关键资源更早到达」：首图用 `<img>` 而不是 CSS 背景图，交给预扫描器优先发现；服务端渲染首屏 HTML 减少客户端等待；字体用 `size-adjust` 或系统字体栈避免换字导致的重绘。INP 的关键在于「不要一次占住主线程超过 50ms」：把长任务切片，用 `scheduler.yield()` 或 `setTimeout` 让出，输入处理只做必要工作，把重计算移入 Worker。CLS 的关键在于「预留空间」：所有 `<img>` 与 `<iframe>` 都写 `width` 与 `height`，动态插入内容用 `min-height` 占位，字体加载期间用 `font-display: swap` 配合尺寸匹配。
            
            以 INP 为例，一次交互的耗时由三段组成：输入事件从产生到回调开始执行的排队时间、回调本身的处理时间、以及处理完成后到下一次渲染呈现的延迟。长任务只会拉长第一段与第三段，而糟糕的手写逻辑则同时拉长三段。优化的优先级由此确定：先拆长任务，再减少回调里的同步工作，最后才是把渲染的提交时间提前。三者顺序颠倒，往往改完看不出效果。
            
            度量之外还需要关注预算的分配。一次页面加载里，网络、解析、执行、渲染各自都要花时间，把其中一项压到极致、其余不变，整体提升往往有限。合理的做法是先给每一段设定心理预算（例如首屏资源到达不超过 1 秒、脚本执行不超过 300 毫秒），逐项对照，哪一段超得最多就先改哪一段。
            
            还要区分「交互是否可感知」。指标统计只采纳有用户输入的交互，程序触发的变更不计入 INP，但同样会影响页面流畅度。一个由定时器触发的重渲染如果耗时过长，用户会在下一次交互时感受到排队，指标最终仍会把它算进去。因此优化不能只盯着「被统计到的那几次交互」。
            
            对 LCP 来说，还要区分元素类型：文本型 LCP 取决于字体与首次绘制阻塞，图片型 LCP 取决于资源到达与解码时间，视频型则取决于封面帧。排查时先用 Lighthouse 的「LCP 元素」定位具体是哪一个，再针对性地预加载或调整渲染策略。
            
            衡量指标时要明确数据来源。实验室数据用于验证「修改是否起作用」，真实用户数据用于验证「是否值得修改」。两者缺一不可：只做实验室数据，可能优化了开发机的代表性样本；只看字段数据，又无法知道具体改哪一行代码。
            
            采集端还要防两类干扰：一是采样率，上报量过大时按比例采样是必要的，但要保证每次会话完整上报，否则第 75 百分位会被截断失真；二是异常值，弱网与低端机会制造极长的耗时，直接取平均会把噪声当成趋势，所以业界统一用百分位而不是平均值来评估。
            
            ```js
            // 图片必须声明宽高比，否则加载完成后会撑开布局
            const img = new Image();
            img.src = '/card.avif';
            img.width = 640;
            img.height = 360;
            img.alt = '卡片封面';
            
            // 动态插入的内容先占位，再填充
            const container = document.createElement('div');
            container.style.minHeight = '120px';
            container.textContent = '加载中…';
            
            // 字体加载完成后只影响文本，不推动整体布局
            document.fonts.ready.then(() => {
              console.log('字体可用', document.fonts.size);
            });
            ```
            
            ::: warn 指标要在真实用户侧采集
            实验室数据（Lighthouse、Performance 面板）能发现问题，但不能代表真实分布。Core Web Vitals 的评估基于真实用户的第 75 百分位数据，因此采集时要用 `PerformanceObserver` 上报字段数据，并按用户分桶，而不是只盯着本地机器的漂亮分数。
            :::
            
            ## 用观察器与标记度量
            
            `PerformanceObserver` 可以在指标产生时被动接收，不需要轮询。配合 `performance.mark` 与 `performance.measure`，可以在自己的代码里标记关键阶段，把「业务意义上的一段耗时」与浏览器的原生条目放在同一条时间线上。
            
            ```js
            // 采集 LCP：注意只在页面不可见后取最终值
            let lcp = 0;
            new PerformanceObserver((list) => {
              const entries = list.getEntries();
              lcp = entries[entries.length - 1].startTime;
            }).observe({ type: 'largest-contentful-paint', buffered: true });
            
            // 采集布局偏移：累加每次偏移
            let cls = 0;
            new PerformanceObserver((list) => {
              for (const entry of list.getEntries()) {
                if (!entry.hadRecentInput) cls += entry.value;
              }
            }).observe({ type: 'layout-shift', buffered: true });
            
            // 采集长任务：超过 50ms 视为阻塞主线程
            new PerformanceObserver((list) => {
              for (const t of list.getEntries()) {
                console.warn('长任务', Math.round(t.duration), t.name);
              }
            }).observe({ type: 'longtask' });
            
            // 自定义标记：把业务阶段放进性能时间线
            performance.mark('render-start');
            requestAnimationFrame(() => {
              performance.mark('render-end');
              const m = performance.measure('列表首帧', 'render-start', 'render-end');
              console.log('首帧耗时', m.duration, 'LCP', lcp, 'CLS', cls);
            });
            ```
            
            INP 的采集更复杂：它由交互延迟、处理时长、呈现延迟三者组成，浏览器会为每个交互产生 `event` 与 `first-input` 条目。实践中通常只采集最差的那几次交互，并在上报里带上交互目标与脚本位置，否则拿到一个数字也无法定位问题。
            
            ## 资源加载：优先级才是一切
            
            浏览器加载资源不是「照顺序来」，而是按优先级调度。几个声明式提示能显著影响优先级：
            
            | 手段 | 作用 | 使用场景 |
            | --- | --- | --- |
            | `rel="preload"` | 提前以高优先级下载 | 首屏图片、关键字体、关键脚本 |
            | `rel="prefetch"` | 空闲时低优先级预取 | 下一页可能用到的资源 |
            | `rel="preconnect"` | 提前建立连接 | 第三方域名、CDN |
            | `fetchpriority="high"` | 提升单个资源优先级 | 首屏大图、LCP 元素 |
            | `loading="lazy"` | 视口附近才加载 | 首屏之外的图片与 iframe |
            
            ```html
            <link rel="preconnect" href="https://cdn.example.com" crossorigin />
            <link rel="preload" as="image" href="/hero.avif"
                  fetchpriority="high" />
            <link rel="prefetch" href="/next-page.js" as="script" />
            
            <!-- 首屏图片：不要懒加载，反而要提优先级 -->
            <img src="/hero.avif" width="1200" height="630"
                 fetchpriority="high" alt="首屏主图" />
            
            <!-- 首屏之外：懒加载 + 明确尺寸 -->
            <img src="/card-1.avif" width="320" height="200"
                 loading="lazy" decoding="async" alt="卡片一" />
            ```
            
            ::: danger 这些误区很常见
            把首屏图片写成 `loading="lazy"`，会延迟 LCP；`preload` 了用不上的资源，会抢走带宽并触发「未使用预加载」警告；对每个第三方域名都 `preconnect`，连接数反而拖慢；`prefetch` 了体积巨大的整页包，会让用户在切页前就耗尽流量。提示是给浏览器的建议，滥用会变成干扰。
            :::
            
            ### HTTP 缓存与压缩
            
            缓存策略决定了「第二次访问还要不要下载」。区分两类资源最简单：带内容哈希的静态资源可以长期强缓存，HTML 入口则必须每次校验，否则用户永远看不到新版本。
            
            ```text
            # 带哈希的静态资源：一年强缓存，内容变了文件名就变
            Cache-Control: public, max-age=31536000, immutable
            
            # HTML：每次请求都重新校验
            Cache-Control: no-cache
            ETag: "a1b2c3"
            
            # 接口数据：短缓存 + 后台刷新
            Cache-Control: private, max-age=60, stale-while-revalidate=300
            ```
            
            `ETag` 与 `Last-Modified` 配合 304 响应，能在内容未变时省掉响应体；`immutable` 告诉浏览器在有效期内连校验都不要做。压缩层面，文本资源优先使用 Brotli，图片则要按场景选择格式：
            
            | 图片格式 | 特点 | 适用场景 |
            | --- | --- | --- |
            | WebP | 兼容性好，压缩率优于 JPEG | 通用照片与插画 |
            | AVIF | 压缩率最高，编码较慢 | 高质量大图、首屏主图 |
            | SVG | 矢量、体积极小 | 图标、简单插画 |
            | PNG | 无损、体积大 | 需要透明与锐利边缘的场景 |
            
            图片优化的收益通常最大，但要点不只是换格式：**按实际展示尺寸出图**才是第一原则。一张 4000px 宽的图放进 400px 的卡片，再多压缩也浪费；用 `srcset` 加 `sizes` 让浏览器按视口选择合适尺寸，配合 CDN 的按需裁剪，效果远好于盲目压缩。
            
            字体是另一个容易被低估的体积来源。中文字体动辄几 MB，直接加载会让首屏文本长时间不可见。可行的办法是子集化：按页面实际用到的字符裁剪字体，或对常用字符做首屏子集、其余字符延迟加载；同时用 `font-display: swap` 保证文本先以回退字体呈现，再用尺寸匹配的回退字体减少换字时的位移。图标则优先使用 SVG，避免为几十个图标加载一套整套图标字体。
            
            图像之外的资源同样存在「该不该现在加载」的问题。第三方脚本是最难控制的一类：统计、客服、广告往往体积不小且无法修改，最佳策略是延迟到首屏渲染完成后再注入，或用 `async` 加 `defer` 保证它们不阻塞关键路径；能托管到自有域名或使用 `preconnect` 降低连接成本的地方就降低连接成本。任何第三方脚本都要评估「不为它付出首屏代价」是否可行。
            
            ```html
            <!-- 浏览器按视口宽度与 DPR 选择最合适的文件 -->
            <img
              src="/img/hero-800.avif"
              srcset="/img/hero-400.avif 400w, /img/hero-800.avif 800w,
                      /img/hero-1600.avif 1600w"
              sizes="(max-width: 600px) 100vw, 50vw"
              width="1600" height="800" alt="产品主图"
              fetchpriority="high" />
            ```
            
            `srcset` 的 `w` 描述符与 `sizes` 配合，浏览器自己完成选择，不需要脚本。`sizes` 写错会直接导致选错文件，表现为移动端加载了超大图或桌面端图片发虚，是图片优化里最常见也最容易忽略的错误。
            
            缓存策略还与「用户如何拿到新版本」直接相关。强缓存很长的资源必须靠文件名里的内容哈希来失效，而 HTML 入口不能强缓存，否则新版本永远发布不出去。用 Service Worker 做离线缓存时，同样要设计版本切换：新的缓存名生效后，旧缓存要主动清理，并配合「更新后提示用户刷新」的交互，避免用户长期停留在旧版本。
            
            一条实用的自检清单：打开 DevTools 的 Network 面板，勾选 Disable cache 前后各刷新一次，对比传输字节与请求数的差异；再切到「Slow 3G」与「低端设备」节流，观察首屏需要多久才能出现可交互的按钮。这两个视角能快速暴露「本地很快、线上很慢」的典型问题，比只看 Lighthouse 分数更接近真实体验。
            
            ## requestAnimationFrame 与 requestIdleCallback
            
            动画的标准做法是在 `requestAnimationFrame` 回调里更新属性，用 `performance.now()` 计算进度，而不是累加固定值。这样即使掉帧，动画的总时长也不会漂移，位置始终由时间决定。
            
            之所以强调「由时间决定位置」，是因为连续动画的每一帧间隔并不相等：设备刷新率可能是 60Hz、120Hz 甚至 90Hz，后台标签页会让帧率降下来，主线程的波动也会让两帧之间相差十几毫秒。用「每帧固定增加 2px」的写法，在不同设备上速度完全不同；用时间比例插值，则能保持一致的观感。
            
            用 `requestAnimationFrame` 做动画还有一个好处：页面切到后台时回调会暂停，不需要额外处理「后台继续跑动画」的问题；用户开启「减少动态效果」偏好时，也可以通过 `matchMedia('(prefers-reduced-motion: reduce)')` 判断后直接跳到结束状态，这也是无障碍要求的一部分。
            
            `requestAnimationFrame` 回调的执行时机在样式计算之前，因此可以在回调里读取布局、之后写入样式，但同一帧内的读取与写入依然要分开：先读完所有需要的信息，再统一写入，避免在同一回调里交替读写造成强制布局。
            
            ```js
            function animateTo(el, toX, duration = 300) {
              const start = performance.now();
              const from = 0;
              let raf = 0;
            
              function step(now) {
                const p = Math.min(1, (now - start) / duration);
                const eased = 1 - Math.pow(1 - p, 3); // easeOutCubic
                const x = from + (toX - from) * eased;
                el.style.transform = `translate3d(${x}px, 0, 0)`;
                if (p < 1) raf = requestAnimationFrame(step);
              }
            
              raf = requestAnimationFrame(step);
              return () => cancelAnimationFrame(raf);   // 返回取消函数便于清理
            }
            
            const box = document.createElement('div');
            const stop = animateTo(box, 240, 500);
            setTimeout(stop, 800);
            ```
            
            `requestIdleCallback` 则用于「不着急、但要做」的低优先级工作：把统计上报、预计算、清理缓存这类任务放进空闲时间，一帧有剩余预算时才执行。它的回调会收到 `timeRemaining()`，据此决定这一轮做多少工作，做不完就再排一次。兼容性上，Safari 支持较晚，生产代码应当做特性检测并回退到 `setTimeout`。
            
            两者并不是替代关系。动画与任何「必须在这一帧看到结果」的更新用 `requestAnimationFrame`，因为延迟一帧就是一次肉眼可见的卡顿；日志上报、缓存预热、离线数据的增量同步这类「晚一点没关系」的工作用 `requestIdleCallback`，因为它会让出主线程，即使页面正忙也不会抢占。把低优先级工作放进 rAF，会在每一帧与动画争夺预算；把动画放进 idle，就会出现「没有空闲就不动」的怪现象。
            
            ```js
            const tasks = Array.from({ length: 20 }, (_, i) => () => i);
            let index = 0;
            
            // 环境支持时用空闲回调，否则回退到定时器
            const schedule = typeof requestIdleCallback === 'function'
              ? requestIdleCallback
              : (fn) => setTimeout(() => fn({ timeRemaining: () => 8 }), 16);
            
            function runIdle(deadline) {
              while (index < tasks.length && deadline.timeRemaining() > 2) {
                tasks[index++]();
              }
              if (index < tasks.length) schedule(runIdle);
              else console.log('空闲任务全部完成', index);
            }
            
            schedule(runIdle);
            ```
            
            ## Web Worker：把计算搬出主线程
            
            主线程要负责渲染、输入响应与脚本执行，任何超过 50ms 的计算都会表现为「点击没反应」。Web Worker 在独立线程里运行脚本，与主线程通过消息通信，是卸载计算最直接的手段。
            
            ```js
            const worker = new Worker('/worker.js', { type: 'module' });
            
            worker.addEventListener('message', (e) => {
              const { id, result } = e.data;
              console.log('收到结果', id, result.length);
            });
            
            worker.addEventListener('error', (e) => {
              console.error('Worker 出错', e.message);
            });
            
            // 传一个可转移对象：所有权转移，不复制
            const buffer = new Float64Array(1 << 20);
            worker.postMessage({ id: 1, buffer: buffer.buffer }, [buffer.buffer]);
            console.log('转移后主线程长度', buffer.byteLength); // 0
            ```
            
            ```js
            // Worker 内没有 window 与 document，但可以做计算与调用 fetch
            self.addEventListener('message', (e) => {
              const { id, buffer } = e.data;
              const arr = new Float64Array(buffer);
              const total = arr.reduce((sum, v) => sum + v, 0);
              self.postMessage({ id, result: `总和 ${total}` });
            });
            
            setTimeout(() => {
              const buf = new Float64Array(4).fill(2);
              self.postMessage({ id: 0, buffer: buf.buffer }, [buf.buffer]);
            }, 0);
            ```
            
            几条必须知道的限制：Worker 里不能直接操作 DOM；`postMessage` 默认使用结构化克隆，复制成本随数据量增长，大数组应使用可转移对象（`transfer`）把所有权交出去；`SharedArrayBuffer` 可以让双方共享内存，但需要跨源隔离响应头（`COOP` 与 `COEP`），并且必须自行处理竞态。
            
            适合：大型 JSON 解析、图像像素处理、加解密、复杂排序与统计、语法高亮。不适合：需要频繁访问 DOM 的操作、数据量很小但调用极频繁的任务（通信开销会盖过计算本身）。判断标准是「单次计算是否超过 5ms」与「数据是否适合转移」。
            
            工程上有两个细节会决定 Worker 是否真的有用。第一是通信频率：每帧给 Worker 发一次几十 KB 的结构化对象，克隆成本可能超过计算收益，应当改为批量发送、或在 Worker 内维护累积状态。第二是 Worker 的创建成本：每个 Worker 都会占用一个线程与内存，列表里每行都创建一个 Worker 很快就会耗尽资源，正确做法是建一个固定数量的线程池，由主线程分发任务。
            
            对于内联代码或动态生成的脚本，可以用 `Blob` 加 `URL.createObjectURL` 创建 Worker，省去额外的网络请求：
            
            ```js
            const source = `
              self.onmessage = (e) => {
                let sum = 0;
                for (let i = 0; i < e.data; i++) sum += i;
                self.postMessage(sum);
              };
            `;
            const url = URL.createObjectURL(
              new Blob([source], { type: 'text/javascript' }),
            );
            const worker = new Worker(url);
            worker.onmessage = (e) => {
              console.log('求和结果', e.data);
              worker.terminate();                 // 用完即终止，释放线程
              URL.revokeObjectURL(url);           // 对象 URL 也要释放
            };
            worker.postMessage(100000);
            ```
            
            `terminate()` 会立刻中断 Worker 的当前任务，适合「结果不再需要」的场景；若需要优雅收尾，则通过 `postMessage` 发送一条取消指令，让 Worker 自己退出循环。两种方式对应不同的语义，选择前先确认取消是否要求清理中间状态。
            
            线程池的组织方式与第 09 章的请求池同构：创建固定数量 Worker，用队列分发任务，任务完成后再取下一个。区别在于 Worker 的生命周期更长，需要处理「某个任务意外抛错导致 Worker 无法继续」的情况，做法是监听 `error` 事件后 `terminate()` 并补充一个新 Worker，同时把该任务标记为失败，避免队列永久卡住。
            
            ## 虚拟列表与批量 DOM
            
            一次渲染一万条数据，瓶颈通常不在 JavaScript，而在 DOM 节点数量与随之而来的样式计算。虚拟列表只渲染可见区域加上少量缓冲，用「占位高度」维持滚动条长度。
            
            ```js
            function createVirtualList({ container, itemHeight, total, render }) {
              container.style.overflowY = 'auto';
              container.style.position = 'relative';
            
              const spacer = document.createElement('div');
              spacer.style.height = total * itemHeight + 'px';
              container.appendChild(spacer);
            
              const content = document.createElement('div');
              content.style.position = 'absolute';
              content.style.top = '0';
              content.style.left = '0';
              content.style.right = '0';
              container.appendChild(content);
            
              let lastStart = -1;
              const paint = () => {
                const { scrollTop, clientHeight } = container;
                const start = Math.max(0, Math.floor(scrollTop / itemHeight) - 3);
                const end = Math.min(
                  total,
                  start + Math.ceil(clientHeight / itemHeight) + 6,
                );
                if (start === lastStart) return;
                lastStart = start;
                const frag = document.createDocumentFragment();
                for (let i = start; i < end; i++) {
                  const row = document.createElement('div');
                  row.style.position = 'absolute';
                  row.style.height = itemHeight + 'px';
                  row.style.top = i * itemHeight + 'px';
                  row.textContent = render(i);
                  frag.appendChild(row);
                }
                content.replaceChildren(frag);        // 一次性替换，避免逐条重排
              };
            
              container.addEventListener('scroll', paint, { passive: true });
              paint();
            }
            
            const container = document.createElement('div');
            container.style.height = '400px';
            createVirtualList({
              container,
              itemHeight: 36,
              total: 10000,
              render: (i) => `第 ${i + 1} 行`,
            });
            console.log(container.children.length);
            ```
            
            `DocumentFragment` 与 `replaceChildren` 的价值在于「只产生一次 DOM 变更」：先离线构建，再一次性插入，避免每插入一个节点都触发一次样式与布局计算。分页渲染是同一思路的另一种形态：先渲染首屏，用户滚动到边界再追加下一批，并配合 `IntersectionObserver` 触发加载。
            
            虚拟列表的难点在高度不固定的场景。等高的行可以用「序号乘行高」直接算出位置，一旦某一行高度不同，就必须维护累积高度表，并在行内图片加载完成、文本换行变化时重新测量。此时滚动位置的稳定性变得重要：重新测量后若总高度变化，浏览器会按比例调整滚动偏移，表现为「滚动条跳动」。稳妥的解法是给行预留最小高度，或使用 `content-visibility: auto` 让浏览器跳过屏幕外内容的渲染，而不必自己管理测量。
            
            分页与虚拟列表的取舍取决于数据是否需要保持完整。需要「搜索高亮并保留全部命中」的场景，虚拟列表更合适；只是「滚动加载更多」的场景，分页加 `IntersectionObserver` 实现简单、对 SEO 也更友好。
            
            批量 DOM 还有一层容易忽略的成本：每次插入节点都可能触发样式与布局计算，而节点的 `innerHTML` 重新解析同样昂贵。对于需要反复更新的区域，优先复用现有节点、只改文本与属性，而不是整体重建；必须重建时，先离线构建 fragment，再一次性替换，并确保替换时没有正在进行的过渡动画，否则动画会因节点消失而中断。
            
            ## 内存泄漏排查
            
            性能问题有时并非计算太多，而是内存控制不住。排查手法按顺序使用：先用 Performance 面板录制一段时间，观察 JS 堆曲线是否持续上升；再用堆快照对比，找出「本该被回收」却没有消失的对象。
            
            ```js
            // performance.memory 只在 Chromium 系浏览器中可用，且精度受限
            const mem = performance.memory;
            if (mem) console.log('已用堆', Math.round(mem.usedJSHeapSize / 1e6), 'MB');
            
            // 主动触发一次 GC 后再快照，才能看到真实的可回收量
            function snapshotAfterGC() {
              if (typeof gc !== 'function') {
                console.info('需要 --expose-gc 或 GC 按钮');
                return;
              }
              gc();
              return performance.memory?.usedJSHeapSize;
            }
            
            setTimeout(() => console.log(snapshotAfterGC()), 100);
            ```
            
            堆快照的读法：对比两次快照的「对象数」与「浅层大小」差值，按构造函数排序，重点看 `Detached HTMLElement`、不断增长的数组、意外保留的 `DOMNode`。展开某个可疑对象，沿着 retainers 路径向上追溯到根，就能找到「谁在抓着它不放」。第 10 章列出的五类泄漏场景在快照里都有对应特征，这张表可以直接对照。
            
            一套可复用的排查流程大致是这样：先打开 Performance 面板录制「进入页面、操作三次、离开页面」，看内存曲线是否在每次操作后阶梯式上升；再在操作前后各拍一张堆快照，切到比较视图，按「分配数」排序；对可疑构造函数展开，看它的 retained size 与 retainers，如果根路径经过某个事件监听、定时器或数组，就找到了源头。许多泄漏会在修复后立刻表现为「稳定平台」而非「持续上升」，这就是可验证的证据。
            
            另一个容易忽略的排查面是「堆外的内存」。WebGL 纹理、`ArrayBuffer`、Blob 与 DOM 节点本身并不总在 JS 堆里统计，仅在快照中观察 JS 对象可能看不到增长，却仍会出现卡顿甚至崩溃。这时要结合浏览器的内存面板与任务管理器观察整体占用，并主动检查资源的显式释放：`ImageBitmap.close()`、`revokeObjectURL`、`terminate()` 都应当在用完后立即调用。
            
            ::: danger 性能优化的顺序
            先测量，再改代码。靠直觉优化最常见的结果是「把 CPU 时间换成了内存泄漏」。正确的顺序是：用 Performance 面板找到最长的任务与最频繁的布局，用字段数据确认这是真实用户的问题，再做单点修改，最后用同样的方法复测。没有测量基线的「优化」无法证明有效，也无法防止回退。
            :::
            
            ## 小结
            
            - 关键渲染路径是「解析、样式、布局→绘制→合成」的流水线，任何阶段的输入变化都会让它之后的阶段重做，优化就是争取让改动只走合成。
            - 重排会被传染、重绘有面积成本，`transform` 与 `opacity` 能交给合成器；`will-change` 应临时使用而非常驻，否则换来显存压力。
            - 名称带 `offset`、`client`、`scroll` 的读取与 `getBoundingClientRect` 都会强制同步布局，循环里必须把读写分离、集中批量执行。
            - LCP 靠关键资源更早到达，INP 靠不占住主线程，CLS 靠预留尺寸与稳定的字体加载，三者都要用真实用户的字段数据评估。
            - `PerformanceObserver` 与 `performance.mark/measure` 是量化手段，自行采集时要区分实验室环境与真实分布，长任务与布局偏移都要单独立项。
            - 资源提示要有节制：首屏图不要懒加载、关键资源才 preload、第三方域名才 preconnect；缓存按「带哈希的静态资源」与「HTML 入口」分别设置。
            - `requestAnimationFrame` 负责动画与帧内读写，`requestIdleCallback` 负责低优先级后台任务，两者都不能用来保证某段代码按时执行。
            - 计算密集任务交给 Web Worker 并优先使用可转移对象，列表用虚拟列表与分片渲染，内存问题先用 Performance 面板与堆快照定位再改代码。
            
            ## 本关速查
            - 凡是名称里带 offset、client、scroll 的读取，以及 getBoundingClientRect、getComputedStyle，都会强制布局…
            
            > 本关改编自《JavaScript 学习手册》第 12 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            const tasks = Array.from({ length: 20 }, (_, i) => () => i);
            let index = 0;
            
            // 环境支持时用空闲回调，否则回退到定时器
            const schedule = typeof requestIdleCallback === 'function'
              ? requestIdleCallback
              : (fn) => setTimeout(() => fn({ timeRemaining: () => 8 }), 16);
            
            function runIdle(deadline) {
              while (index < tasks.length && deadline.timeRemaining() > 2) {
                tasks[index++]();
              }
              if (index < tasks.length) schedule(runIdle);
              else console.log('空闲任务全部完成', index);
            }
            
            schedule(runIdle);
            """,
            DemoExpected: "空闲任务全部完成 20",
            DemoSource: "auto:block10",
            Diagram: "js-render",
            Sources:
            [
                new("https://web.dev/articles/rendering-performance", "web.dev：渲染性能", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/Performance", "MDN：Web 性能", "事实核对"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 13,
            Key: "javascript/13-testing",
            Title: "测试",
            Summary: "Vitest 与 Jest 的取舍、断言与匹配器、mock/spy/定时器伪造、异步测试、组件测试、端到端（Playwright）、覆盖率与测试策略。",
            BodyMd: """
            > 导读：Vitest 与 Jest 的取舍、断言与匹配器、mock/spy/定时器伪造、异步测试、组件测试、端到端（Playwright）、覆盖率与测试策略。
            
            ![客栈小剧场 · 测试](course/javascript/13-testing.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            测试在前端经常被跳过，理由是「界面改得快，测了也白测」。实际情况相反：正是改得快，才更需要测试告诉你哪些行为被改坏了。这一章讲配置、写法、打桩这几件最实用的事。
            
            ## 先搭起来
            
            Vitest 与 Vite 共用配置，启动快，是目前新项目的默认选择；Jest 生态最成熟，老项目多。
            
            ```bash
            npm i -D vitest @vitest/coverage-v8 jsdom
            ```
            
            ```js
            import { defineConfig } from "vitest/config";
            
            export default defineConfig({
              test: {
                environment: "jsdom",
                globals: true,
                include: ["src/**/*.test.js"],
                coverage: {
                  provider: "v8",
                  reporter: ["text", "html"],
                  exclude: ["**/*.config.js", "src/main.js"],
                },
              },
            });
            ```
            
            ```json
            {
              "scripts": {
                "test": "vitest",
                "test:run": "vitest run",
                "test:cov": "vitest run --coverage"
              }
            }
            ```
            
            | 对比 | Vitest | Jest |
            | --- | --- | --- |
            | 与构建工具的关系 | 复用 Vite 配置与转换 | 自带 transformer |
            | ESM 支持 | 原生 | 需配置 |
            | 速度 | 快 | 中等 |
            | 生态 | 正在成熟 | 非常成熟 |
            
            ::: tip 测试环境选 jsdom 还是 happy-dom
            `jsdom` 兼容性更好、更接近规范；`happy-dom` 快很多但不完整。组件测试用 `jsdom`，纯逻辑测试根本不需要 DOM 环境，去掉 `environment` 会更快。
            :::
            
            ## 断言
            
            ```js
            import { describe, expect, it } from "vitest";
            import { sum, average } from "./sum.js";
            
            describe("sum", () => {
              it("累加数字", () => {
                expect(sum([1, 2, 3])).toBe(6);
              });
            
              it("空数组为 0", () => {
                expect(sum([])).toBe(0);
              });
            
              it("忽略非数字", () => {
                expect(sum([1, "2", 3, null])).toBe(4);
              });
            });
            
            describe("average", () => {
              it("浮点用近似比较", () => {
                expect(average([0.1, 0.2])).toBeCloseTo(0.15, 10);
              });
            
              it("空数组抛错", () => {
                expect(() => average([])).toThrow(RangeError);
              });
            });
            ```
            
            | 匹配器 | 用途 |
            | --- | --- |
            | `toBe` | `Object.is` 严格相等（值类型） |
            | `toEqual` | 深比较，忽略 `undefined` 属性 |
            | `toStrictEqual` | 深比较，连原型与 `undefined` 也比 |
            | `toContain` / `toContainEqual` | 数组 / 可迭代对象包含 |
            | `toBeCloseTo` | 浮点近似 |
            | `toThrow` / `rejects` | 同步 / 异步抛错 |
            | `toBeNull` / `toBeUndefined` | 特定空值 |
            | `toMatchObject` | 部分字段匹配 |
            | `toMatchInlineSnapshot` | 快照写到源码里 |
            
            ::: warn `toBe` 与 `toEqual` 混用
            对象用 `toBe` 永远失败（比较的是引用），数组用 `toBe` 也永远失败。记住：**原始值用 `toBe`，对象与数组用 `toEqual`**。
            :::
            
            ## 打桩：vi.fn 与 vi.mock
            
            ```js
            import { vi, expect, it } from "vitest";
            import { applyDiscount, total } from "./price.js";
            
            it("记录调用参数", () => {
              const fn = vi.fn((x) => x * 2);
              total([1, 2], fn);
              expect(fn).toHaveBeenCalledTimes(2);
              expect(fn).toHaveBeenCalledWith(1);
              expect(fn.mock.results[0].value).toBe(2);
            });
            
            it("依次返回不同值", () => {
              const fn = vi.fn()
                .mockReturnValueOnce(10)
                .mockReturnValueOnce(20);
              expect(fn()).toBe(10);
              expect(fn()).toBe(20);
            });
            
            it("模拟抛错", () => {
              const fn = vi.fn(() => {
                throw new Error("网络错误");
              });
              expect(() => applyDiscount(100, fn)).toThrow("网络错误");
            });
            ```
            
            ```js
            import { vi, beforeEach, it, expect } from "vitest";
            
            // 工厂函数里的实现会被提升到文件顶部
            vi.mock("./api.js", () => ({
              fetchUser: vi.fn(async (id) => ({ id, name: "ann" })),
            }));
            
            import { fetchUser } from "./api.js";
            import { getUserName } from "./user.js";
            
            beforeEach(() => {
              vi.clearAllMocks();
            });
            
            it("拿到用户名", async () => {
              const name = await getUserName(1);
              expect(name).toBe("ann");
              expect(fetchUser).toHaveBeenCalledWith(1);
            });
            ```
            
            ::: danger vi.mock 的路径是「使用方视角」
            `vi.mock("./api.js")` 里的相对路径相对于**当前测试文件**，而不是被 mock 的文件。路径写错时 mock 不生效，测试会真的请求网络，然后偶发失败——这是最隐蔽的坑之一。
            :::
            
            ## 伪造时间
            
            ```js
            import { vi, it, expect, beforeEach, afterEach } from "vitest";
            import { debounce } from "./debounce.js";
            
            beforeEach(() => {
              vi.useFakeTimers();
            });
            
            afterEach(() => {
              vi.useRealTimers();
            });
            
            it("防抖只在停止后执行一次", () => {
              const fn = vi.fn();
              const debounced = debounce(fn, 300);
            
              debounced();
              debounced();
              vi.advanceTimersByTime(299);
              expect(fn).not.toHaveBeenCalled();
            
              vi.advanceTimersByTime(1);
              expect(fn).toHaveBeenCalledTimes(1);
            });
            ```
            
            ```js
            import { vi, it, expect } from "vitest";
            
            it("按固定时间计算", () => {
              vi.setSystemTime(new Date("2026-02-01T00:00:00Z"));
              expect(new Date().getUTCFullYear()).toBe(2026);
              vi.useRealTimers();
            });
            ```
            
            ## 异步测试
            
            ```js
            import { it, expect } from "vitest";
            import { delay, fetchOrder } from "./order.js";
            
            it("等待完成后断言", async () => {
              const value = await delay(10).then(() => "done");
              expect(value).toBe("done");
            });
            
            it("断言 Promise 被拒绝", async () => {
              await expect(fetchOrder(-1)).rejects.toThrow("订单号非法");
            });
            
            it("轮询等待条件成立", async () => {
              await vi.waitFor(() => {
                expect(document.querySelector(".toast")).not.toBeNull();
              });
            });
            ```
            
            ::: note 测试要快，定时器要假
            真实等待 300ms 的防抖测试，跑一千次就是五分钟。用 `vi.useFakeTimers()` 把时间快进，让整个测试文件在毫秒级完成。
            :::
            
            ## 组件与 DOM 测试
            
            ```js
            import { describe, it, expect, beforeEach } from "vitest";
            import { mountCounter } from "./counter.js";
            
            beforeEach(() => {
              document.body.innerHTML = "";
            });
            
            describe("counter 组件", () => {
              it("点击后数字加一", () => {
                mountCounter(document.body);
                const btn = document.querySelector("[data-inc]");
            
                btn.click();
                btn.click();
            
                expect(document.querySelector("[data-count]").textContent)
                  .toBe("2");
              });
            
              it("卸载后不再响应", () => {
                const { destroy } = mountCounter(document.body);
                destroy();
                document.querySelector("[data-inc]").click();
                expect(document.querySelector("[data-count]").textContent)
                  .toBe("0");
              });
            });
            ```
            
            | 测试方式 | 测什么 | 稳定性 |
            | --- | --- | --- |
            | 单元测试 | 纯函数、工具方法 | 最稳 |
            | 组件测试 | 渲染与交互 | 较稳 |
            | 快照测试 | 结构不变 | 容易变成噪音 |
            | 端到端测试 | 真实用户流程 | 慢，易受环境影响 |
            
            ## 端到端
            
            ```js
            // tests/e2e/login.spec.js
            import { test, expect } from "@playwright/test";
            
            test("登录成功进入主页", async ({ page }) => {
              await page.goto("/login");
              await page.getByLabel("邮箱").fill("ann@example.com");
              await page.getByLabel("密码").fill("secret123");
              await page.getByRole("button", { name: "登录" }).click();
            
              await expect(page).toHaveURL("/dashboard");
              await expect(
                page.getByRole("heading", { name: "欢迎回来" })
              ).toBeVisible();
            });
            ```
            
            ```bash
            npx playwright install      # 首次安装浏览器
            npx playwright test         # 无头运行
            npx playwright test --ui    # 可视化调试
            npx playwright codegen /    # 录制脚本
            ```
            
            ::: tip 选择器优先级
            优先用 `getByRole` / `getByLabel` / `getByText`，它们贴近用户视角，也更稳定。避免用 `.css-class-x > div:nth-child(2)` 这类与样式实现绑定的选择器。
            :::
            
            ## 覆盖率与测试策略
            
            ```bash
            npx vitest run --coverage
            ```
            
            | 指标 | 含义 |
            | --- | --- |
            | Statements | 语句执行率 |
            | Branches | 分支（`if/else`、三元）覆盖 |
            | Functions | 函数调用率 |
            | Lines | 行覆盖 |
            
            ::: warn 覆盖率不是目标
            80% 的覆盖率说明大部分代码「跑过一遍」，不代表断言写对了。写成 `expect(true).toBe(true)` 也能刷到 100%。优先覆盖**分支、边界值、错误路径**，而不是追数字。
            :::
            
            值得写的测试，按收益排序：
            
            1. 纯函数与工具方法（`formatDate`、`parseMoney`）——收益最高，成本最低。
            2. 边界与错误路径——空数组、`null`、超时、非法输入。
            3. 有状态的业务逻辑——购物车计算、表单校验规则。
            4. 关键用户流程的端到端——登录、下单、支付。
            
            ## 小结
            
            - Vitest 适合新项目、与 Vite 无缝衔接；Jest 生态成熟，老项目沿用即可。
            - 原始值用 `toBe`，对象与数组用 `toEqual`，浮点用 `toBeCloseTo`。
            - `vi.fn` 记录调用、`vi.mock` 替换模块，注意 mock 路径是相对于测试文件。
            - 定时器相关逻辑必须用假定时器，否则测试会跑得很慢。
            - 异步测试三条路：`await` 后断言、`rejects` 断言拒绝、`waitFor` 轮询 DOM。
            - 组件测试重点看交互结果与卸载清理，不要依赖 CSS 选择器。
            - 端到端测试只覆盖关键流程，选择器优先用角色与文本。
            - 覆盖率是参考不是 KPI，先保证纯函数与错误路径被覆盖。
            
            ## 本关速查
            - 先搭起来
            - 断言
            - 打桩：vi.fn 与 vi.mock
            - 伪造时间
            
            > 本关改编自《JavaScript 学习手册》第 13 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            const assert = require("node:assert/strict");
            
            function add(a, b) {
              return a + b;
            }
            
            assert.equal(add(2, 3), 5);
            assert.deepEqual([1, 2].map((n) => n * 2), [2, 4]);
            assert.throws(() => JSON.parse("{"), /JSON/);
            console.log("3 tests passed");
            """,
            DemoExpected: "3 tests passed",
            DemoSource: "fallback",
            Diagram: null,
            Sources:
            [
                new("https://vitest.dev/guide/", "Vitest 官方指南", "讲法参考"),
                new("https://nodejs.org/api/test.html", "Node.js：test 模块", "事实核对"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 14,
            Key: "javascript/14-engineering",
            Title: "工程化与构建",
            Summary: "package.json 与语义化版本、Vite/Rollup/esbuild 的构建流程、打包体积分析、代码分割、环境变量、TypeScript 工程配置、CI 与发布。",
            BodyMd: """
            > 导读：package.json 与语义化版本、Vite/Rollup/esbuild 的构建流程、打包体积分析、代码分割、环境变量、TypeScript 工程配置、CI 与发布。
            
            ![客栈小剧场 · 工程化与构建](course/javascript/14-engineering.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            项目从「能跑」到「能交付」，中间隔着一整套工程化：依赖怎么锁、构建怎么配、产物多大、环境变量怎么管、CI 怎么跑。这一章把这套东西理顺。
            
            ## package.json 要点
            
            ```json
            {
              "name": "shop-web",
              "version": "1.4.2",
              "type": "module",
              "private": true,
              "engines": { "node": ">=20" },
              "scripts": {
                "dev": "vite",
                "build": "vite build",
                "preview": "vite preview",
                "lint": "eslint .",
                "test": "vitest run",
                "check": "npm run lint && npm run test && npm run build"
              },
              "dependencies": {
                "date-fns": "^3.6.0"
              },
              "devDependencies": {
                "vite": "^5.4.0",
                "vitest": "^2.0.0",
                "eslint": "^9.9.0"
              }
            }
            ```
            
            | 字段 | 作用 |
            | --- | --- |
            | `type` | `module` 让 `.js` 按 ESM 解析 |
            | `private` | 防止误发布到 npm |
            | `engines` | 声明 Node 版本要求 |
            | `exports` | 定义包的入口与外露路径（发布库时必需） |
            | `sideEffects` | 告诉打包器哪些文件有副作用（影响 Tree-shaking） |
            
            ::: warn 依赖放错分组代价很高
            `dependencies` 会被装到生产环境，`devDependencies` 不会。把 `axios` 放进 `devDependencies` 会让线上构建失败或运行时找不到模块；把构建工具放进 `dependencies` 会让镜像变大。
            :::
            
            ### 语义化版本
            
            ```text
            1  .  4  .  2
            │     │     └── patch：修 bug，向下兼容
            │     └──────── minor：加功能，向下兼容
            └────────────── major：破坏性变更
            
            ^1.4.2   允许 1.x.x 的最新版（默认）
            ~1.4.2   只允许 1.4.x
            1.4.2    精确锁定
            >=1.4 <2 范围语法
            *        任意（不要用）
            ```
            
            ::: tip 应用锁精确，库放宽范围
            业务应用靠 lock 文件锁定，版本范围写宽一点方便升级；发布的库要放宽下界，避免和用户的其他依赖冲突。
            :::
            
            ## 构建工具
            
            | 工具 | 定位 | 特点 |
            | --- | --- | --- |
            | Vite | 开发服务器 + 打包 | 开发极快，生产用 Rollup |
            | Rollup | 库打包 | 产物干净，Tree-shaking 好 |
            | esbuild | 极快转译与打包 | Go 写的，速度快但插件生态弱 |
            | Webpack | 老牌全能 | 配置复杂，老项目多 |
            | Rspack / Turbopack | Webpack 替代 | 兼容 API，速度大幅提升 |
            
            ```js
            import { defineConfig } from "vite";
            
            export default defineConfig({
              base: "/app/",                    // 部署在子路径时必填
              build: {
                target: "es2022",
                sourcemap: false,
                assetsInlineLimit: 4096,        // 小文件内联成 base64
                rollupOptions: {
                  output: {
                    manualChunks: {
                      vendor: ["date-fns"],
                    },
                  },
                },
              },
              server: {
                port: 5173,
                proxy: {
                  "/api": {
                    target: "http://localhost:8080",
                    changeOrigin: true,
                  },
                },
              },
            });
            ```
            
            ::: note 为什么开发要拆成两套
            开发时 Vite 按需把模块实时转成 ESM 交给浏览器，所以启动几乎不用等；生产时才做完整打包与压缩。理解这一点，就不会困惑「开发能跑但构建失败」——两者走的不是同一条路径。
            :::
            
            ## 产物分析与代码分割
            
            ```bash
            npx vite-bundle-visualizer
            npx source-map-explorer dist/assets/*.js
            du -sh dist/assets/*
            ```
            
            ```js
            // 路由级分割：只有进入这个页面才下载
            async function openReport() {
              const { renderReport } = await import("./report.js");
              renderReport(document.querySelector("#app"));
            }
            
            // 大依赖按需加载
            async function exportExcel(rows) {
              const { utils, writeFile } = await import("xlsx");
              const wb = utils.book_new();
              utils.book_append_sheet(wb, utils.json_to_sheet(rows), "data");
              writeFile(wb, "report.xlsx");
            }
            ```
            
            | 优化手段 | 效果 |
            | --- | --- |
            | 动态 `import()` | 首屏只加载必要代码 |
            | `manualChunks` | 第三方库单独成块，利于缓存 |
            | Tree-shaking | 去掉未使用的导出 |
            | 图片压缩 / 现代格式 | 通常是体积最大的一块 |
            | 关闭不必要的 polyfill | `target` 设合理版本 |
            
            ::: warn 动态导入不是免费的
            把一个 3KB 的模块拆出去，会多一次网络请求。经验值：只对**首屏不需要且体积大于 20KB** 的模块做拆分。
            :::
            
            ## 环境变量
            
            ```bash
            # .env            所有环境共用
            # .env.local      本地覆盖，不提交
            # .env.production 生产环境
            VITE_API_BASE=https://api.example.com
            VITE_FEATURE_NEW_CART=true
            ```
            
            ```js
            const base = import.meta.env.VITE_API_BASE;
            const isProd = import.meta.env.PROD;
            
            if (import.meta.env.VITE_FEATURE_NEW_CART === "true") {
              // 新功能开关
            }
            
            // 暴露给 client 的类型提示
            // src/env.d.ts
            // interface ImportMetaEnv {
            //   readonly VITE_API_BASE: string;
            // }
            ```
            
            ::: danger 环境变量会被打进产物
            只有 `VITE_` 前缀的变量会暴露给浏览器，而且**是明文打进 JS 里的**。数据库密码、私钥、第三方密钥绝不能放前端环境变量；它们应该放在服务端，前端通过接口访问。
            :::
            
            ## 路径别名与 TypeScript
            
            ```js
            import { fileURLToPath, URL } from "node:url";
            
            export default {
              resolve: {
                alias: {
                  "@": fileURLToPath(new URL("./src", import.meta.url)),
                },
              },
            };
            ```
            
            ```json
            {
              "compilerOptions": {
                "baseUrl": ".",
                "paths": {
                  "@/*": ["src/*"]
                }
              }
            }
            ```
            
            ::: tip 别名要两处都配
            打包器（`resolve.alias`）和 TS（`paths`）是两套配置，只配一处会出现「编辑器能跳转、构建却报错」或相反的情况。
            :::
            
            ## CI 流水线
            
            ```yaml
            name: CI
            on: [push, pull_request]
            
            jobs:
              build:
                runs-on: ubuntu-latest
                steps:
                  - uses: actions/checkout@v4
            
                  - uses: actions/setup-node@v4
                    with:
                      node-version: 22
                      cache: npm
            
                  - run: npm ci
                  - run: npm run lint
                  - run: npx tsc --noEmit
                  - run: npm run test -- --run
                  - run: npm run build
            
                  - uses: actions/upload-artifact@v4
                    with:
                      name: dist
                      path: dist
            ```
            
            | 步骤 | 目的 |
            | --- | --- |
            | `npm ci` | 按 lock 文件精确安装，失败快 |
            | lint | 拦住风格与常见错误 |
            | `tsc --noEmit` | 类型检查（构建工具通常不查类型） |
            | test | 行为正确性 |
            | build | 确保能产出 |
            | upload-artifact | 保存产物供部署使用 |
            
            ::: note 前端必须自己跑类型检查
            Vite / esbuild 转译 TypeScript 时只是**擦除类型**，不做类型检查。CI 里少了 `tsc --noEmit`，类型错误会一路带到线上。
            :::
            
            ## 打包体积预算
            
            ```js
            // scripts/size-check.mjs
            import { readdirSync, statSync } from "node:fs";
            import { join } from "node:path";
            
            const LIMIT_KB = 300;
            const dir = "dist/assets";
            const total = readdirSync(dir)
              .filter((f) => f.endsWith(".js"))
              .reduce((sum, f) => sum + statSync(join(dir, f)).size, 0);
            
            const kb = Math.round(total / 1024);
            console.log(`js total: ${kb} KB`);
            
            if (kb > LIMIT_KB) {
              console.error(`超出预算 ${LIMIT_KB} KB`);
              process.exit(1);
            }
            ```
            
            ::: tip 从第一天就设预算
            没有预算的项目，包会以每月几十 KB 的速度膨胀。设一个上限放进 CI，每次超标都会在 PR 里被拦下来，比半年后做一次大重构便宜得多。
            :::
            
            ## 小结
            
            - `dependencies` 与 `devDependencies` 的分组直接影响生产构建，别放错。
            - 语义化版本里 `^` 允许 minor 升级，`~` 只允许 patch；应用靠 lock 文件锁定。
            - Vite 开发时按需转换、生产时才打包，两者路径不同，构建失败要先跑 `npm run build`。
            - 动态 `import()` 是代码分割的主力，只对首屏不需要的大模块使用。
            - 环境变量会明文进产物，密钥一律留在服务端。
            - 路径别名要在打包器和 TypeScript 两处同时配置。
            - CI 里必须单独跑 `tsc --noEmit`，打包器不会做类型检查。
            - 给打包体积设预算并放进 CI，是控制膨胀最有效的办法。
            
            ## 本关速查
            - package.json 要点
            - 构建工具
            - 产物分析与代码分割
            - 环境变量
            
            > 本关改编自《JavaScript 学习手册》第 14 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            const pkg = JSON.parse(
              '{"name":"hongji-inn","version":"0.8.0","scripts":{"start":"node main.js"}}',
            );
            console.log(pkg.name, pkg.version);
            console.log("start script:", pkg.scripts.start);
            """,
            DemoExpected: """
            hongji-inn 0.8.0
            start script: node main.js
            """,
            DemoSource: "fallback",
            Diagram: null,
            Sources:
            [
                new("https://docs.npmjs.com/cli/v11/configuring-npm/package-json", "npm：package.json", "事实核对"),
                new("https://vite.dev/guide/", "Vite 官方指南", "讲法参考"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 15,
            Key: "javascript/15-typescript",
            Title: "TypeScript 与类型系统",
            Summary: "类型注解与推断、interface 与 type、泛型、联合与交叉、类型收窄与守卫、工具类型、条件类型与映射类型、声明文件与 tsconfig。",
            BodyMd: """
            > 导读：类型注解与推断、interface 与 type、泛型、联合与交叉、类型收窄与守卫、工具类型、条件类型与映射类型、声明文件与 tsconfig。
            
            ![客栈小剧场 · TypeScript 与类型系统](course/javascript/15-typescript.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            写了几万行 JavaScript 会得出一个共识：真正难的不是语法，而是「这个值到底可能是什么」。类型系统把这件事从运行时提前到了编辑器和 CI。这一章讲 TypeScript 的主干，以及怎么用得值。
            
            ## 类型从哪来
            
            ```ts
            // 推断：绝大多数情况不需要手写类型
            const count = 3;                 // 3（字面量类型）
            let total = 0;                   // number
            const names = ["a", "b"];        // string[]
            
            // 注解：函数参数、返回值、复杂对象
            function add(a: number, b: number): number {
              return a + b;
            }
            
            // 返回值通常让它推断，写注解的场景是「想固定对外契约」
            function pick<T>(list: T[]): T | undefined {
              return list[0];
            }
            ```
            
            ::: tip 什么时候该写类型注解
            三条规则：**函数参数必写**；**公共 API 的返回值建议写**（固定契约，防止实现变化破坏调用方）；**局部变量几乎不用写**（推断已经够了）。到处写类型只会让代码变啰嗦。
            :::
            
            ## 对象类型：interface 与 type
            
            ```ts
            interface User {
              readonly id: number;
              name: string;
              email?: string;            // 可选
              tags: string[];
            }
            
            type Status = "idle" | "loading" | "done";
            type UserMap = Record<string, User>;
            type Callback = (err: Error | null, data?: User) => void;
            
            // interface 可以声明合并，type 不行
            interface User {
              createdAt: Date;
            }
            ```
            
            | 对比 | `interface` | `type` |
            | --- | --- | --- |
            | 对象形状 | 支持 | 支持 |
            | 联合 / 交叉 / 元组 | 不支持 | 支持 |
            | 声明合并 | 支持 | 不支持 |
            | 性能 | 稍快（可缓存） | 条件类型时较慢 |
            | 推荐场景 | 对象契约、可扩展 | 联合、工具类型 |
            
            ::: note 项目里怎么选
            对象结构用 `interface`，联合类型、函数类型、工具类型用 `type`。两者功能高度重叠，团队统一一种也可以——重要的是一致。
            :::
            
            ## 联合、交叉与收窄
            
            ```ts
            type Shape =
              | { kind: "circle"; r: number }
              | { kind: "rect"; w: number; h: number };
            
            function area(s: Shape): number {
              switch (s.kind) {
                case "circle":
                  return Math.PI * s.r ** 2;
                case "rect":
                  return s.w * s.h;
              }
            }
            ```
            
            ```ts
            interface Cat { meow(): void }
            interface Dog { bark(): void }
            
            function isCat(pet: Cat | Dog): pet is Cat {
              return "meow" in pet;
            }
            
            function speak(pet: Cat | Dog) {
              if (isCat(pet)) {
                pet.meow();          // 收窄为 Cat
              } else {
                pet.bark();          // 收窄为 Dog
              }
            }
            
            // 内置守卫
            function len(x: string | string[] | null) {
              if (x == null) return 0;          // null | undefined 被排除
              if (typeof x === "string") return x.length;
              return x.length;
            }
            ```
            
            | 收窄方式 | 作用 |
            | --- | --- |
            | `typeof x === "string"` | 原始类型 |
            | `x instanceof Date` | 类实例 |
            | `"key" in obj` | 属性存在 |
            | `Array.isArray(x)` | 数组 |
            | `x.kind === "a"` | 可辨识联合 |
            | 自定义 `x is T` | 任意条件 |
            
            ::: warn 收窄只在同一作用域有效
            把变量传进函数或放进回调后，之前的收窄会失效，因为编译器无法保证期间它没被修改。需要时把收窄结果存进新常量。
            :::
            
            ## 泛型
            
            ```ts
            function getKey<K extends keyof T, T>(
              obj: T,
              key: K
            ): T[K] {
              return obj[key];
            }
            
            const user = { id: 1, name: "ann" };
            const name = getKey(user, "name");    // string
            
            // 默认类型参数
            type Result<T, E = Error> =
              | { ok: true; value: T }
              | { ok: false; error: E };
            
            function unwrap<T>(r: Result<T>): T {
              if (!r.ok) throw r.error;
              return r.value;
            }
            ```
            
            ::: tip 泛型别写成 T 越多越好
            一个函数如果出现四个以上类型参数，通常意味着该拆分或用重载。泛型的目标是「让调用方少写注解」，写到最后调用方不得不显式传类型参数，说明设计有问题。
            :::
            
            ## 工具类型
            
            ```ts
            interface Article {
              id: number;
              title: string;
              body: string;
              draft: boolean;
            }
            
            type PartialArticle = Partial<Article>;   // 全可选
            type RequiredArticle = Required<Article>; // 全必填
            type Preview = Pick<Article, "id" | "title">;
            type NoBody = Omit<Article, "body">;
            type ReadonlyArticle = Readonly<Article>;
            
            type Keys = keyof Article;                // 联合字面量
            type ValueOf<T> = T[keyof T];
            
            // 从常量派生类型
            const roles = ["admin", "editor"] as const;
            type Role = (typeof roles)[number];       // "admin" | "editor"
            ```
            
            | 工具类型 | 作用 |
            | --- | --- |
            | `Partial` / `Required` | 全部可选 / 必填 |
            | `Readonly` | 只读 |
            | `Pick` / `Omit` | 挑字段 / 去字段 |
            | `Record<K, V>` | 构造字典类型 |
            | `Exclude` / `Extract` | 从联合里剔除 / 提取 |
            | `NonNullable` | 去掉 `null` 与 `undefined` |
            | `ReturnType` / `Parameters` | 从函数类型取返回值 / 参数 |
            
            ## 条件类型与映射类型
            
            ```ts
            type IsString<T> = T extends string ? true : false;
            type A = IsString<"a">;       // true
            type B = IsString<1>;         // false
            
            // 分布式条件类型：联合会被逐个处理
            type ToArray<T> = T extends unknown ? T[] : never;
            type C = ToArray<string | number>;  // string[] | number[]
            
            // 阻止分布
            type ToArray2<T> = [T] extends [unknown] ? T[] : never;
            ```
            
            ```ts
            type Mutable<T> = {
              -readonly [K in keyof T]: T[K];
            };
            
            type Nullable<T> = {
              [K in keyof T]: T[K] | null;
            };
            
            // 把深层属性都变成可选
            type DeepPartial<T> = {
              [K in keyof T]?: T[K] extends object
                ? DeepPartial<T[K]>
                : T[K];
            };
            ```
            
            ::: warn 类型体操要有上限
            条件类型与映射类型能表达非常复杂的逻辑，但也会让错误信息难以阅读、编译变慢。业务代码里建议只用 `Partial`/`Pick`/`Omit` 这类常规工具，复杂类型放在独立文件并加注释。
            :::
            
            ## any / unknown / never
            
            ```ts
            let a: any = 1;
            a.foo.bar();          // 编译通过，运行时崩
            
            let u: unknown = 1;
            // u.foo;             // 编译报错，必须先收窄
            if (typeof u === "number") {
              u.toFixed(2);       // 合法
            }
            
            function fail(): never {
              throw new Error("unreachable");
            }
            ```
            
            | 类型 | 含义 | 用途 |
            | --- | --- | --- |
            | `any` | 放弃检查 | 只在迁移期临时使用 |
            | `unknown` | 未知但安全 | 外部输入、`catch` 参数 |
            | `never` | 不可能有值 | 穷尽检查、永不返回的函数 |
            
            ```ts
            type Action = { type: "add" } | { type: "remove" };
            
            function reduce(action: Action) {
              switch (action.type) {
                case "add":
                  return 1;
                case "remove":
                  return -1;
                default: {
                  const _exhaustive: never = action;
                  return _exhaustive;
                }
              }
            }
            ```
            
            ::: danger `any` 会传染
            一个 `any` 传进函数后，里面的所有属性访问都失去检查，错误会一路传到很远的地方。开启 `noImplicitAny` 并优先用 `unknown` 收窄，是保持类型系统有效的底线。
            :::
            
            ## 声明文件与第三方类型
            
            ```ts
            // env.d.ts
            declare const __BUILD_TIME__: string;
            
            declare module "*.svg" {
              const content: string;
              export default content;
            }
            
            interface ImportMetaEnv {
              readonly VITE_API_BASE: string;
            }
            ```
            
            ```bash
            npm i -D @types/lodash        # 官方 DefinitelyTyped 包
            ```
            
            ```ts
            // types/legacy-lib.d.ts
            declare module "legacy-lib" {
              export function init(options: { url: string }): void;
              export const version: string;
            }
            ```
            
            ## tsconfig 关键项
            
            ```json
            {
              "compilerOptions": {
                "target": "ES2022",
                "module": "ESNext",
                "moduleResolution": "bundler",
                "lib": ["ES2023", "DOM"],
                "strict": true,
                "noUncheckedIndexedAccess": true,
                "noImplicitOverride": true,
                "exactOptionalPropertyTypes": true,
                "verbatimModuleSyntax": true,
                "skipLibCheck": true,
                "noEmit": true
              }
            }
            ```
            
            | 选项 | 效果 |
            | --- | --- |
            | `strict` | 打开 `strictNullChecks` 等一整套检查 |
            | `noUncheckedIndexedAccess` | `arr[i]` 返回 `T \| undefined` |
            | `exactOptionalPropertyTypes` | 可选属性不能显式传 `undefined` |
            | `verbatimModuleSyntax` | 强制 `import type`，保证类型可被擦除 |
            | `skipLibCheck` | 跳过 `node_modules` 里的类型检查 |
            
            ::: tip 存量项目怎么逐步上 strict
            先开 `noImplicitAny`，再开 `strictNullChecks`，一次一个；或者按目录拆分，先给新代码加 `// @ts-strict` 相关的隔离配置。一次性全开会导致几百个错误，最后通常被整体关闭。
            :::
            
            ## 小结
            
            - 类型主要靠推断，函数参数必写，公共返回值建议写，局部变量不写。
            - 对象用 `interface`，联合与工具类型用 `type`，团队内保持一致更重要。
            - 可辨识联合加 `switch` 是最实用的建模方式，`never` 能做穷尽检查。
            - 泛型不是越多越好，出现四个以上类型参数说明该重新设计。
            - `Partial`/`Pick`/`Omit`/`Record` 覆盖了大部分日常需求，复杂类型体操要克制。
            - `any` 会传染，外部输入用 `unknown` 收窄；迁移期才允许少量 `any`。
            - 第三方包缺类型时装 `@types/*` 或手写 `.d.ts`，类型声明也是代码。
            - 新项目开 `strict`，存量项目逐个选项推进，别一次全开。
            
            ## 本关速查
            - 类型从哪来
            - 对象类型：interface 与 type
            - 联合、交叉与收窄
            - 泛型
            
            > 本关改编自《JavaScript 学习手册》第 15 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            const ts = require("typescript");
            
            const source = "const n: number = 2; console.log(n * 21);";
            const output = ts.transpileModule(source, {
              compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
            }).outputText;
            new Function(output)();
            console.log("transpiled by TypeScript");
            """,
            DemoExpected: """
            42
            transpiled by TypeScript
            """,
            DemoSource: "fallback",
            Diagram: null,
            Sources:
            [
                new("https://www.typescriptlang.org/docs/handbook/intro.html", "TypeScript 手册", "讲法参考"),
                new("https://www.typescriptlang.org/tsconfig/", "TypeScript：tsconfig", "事实核对"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 16,
            Key: "javascript/16-nodejs",
            Title: "Node.js 服务端",
            Summary: "Node 的运行时与模块系统、fs/path/process 核心 API、HTTP 服务与 Express/Fastify、流与 Buffer、数据库访问、Node 中的异步与并发模型、部署。",
            BodyMd: """
            > 导读：Node 的运行时与模块系统、fs/path/process 核心 API、HTTP 服务与 Express/Fastify、流与 Buffer、数据库访问、Node 中的异步与并发模型、部署。
            
            ![客栈小剧场 · Node.js 服务端](course/javascript/16-nodejs.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            浏览器之外，JavaScript 最主要的落脚点是 Node.js。同样一门语言，在服务端要面对文件、网络、进程、并发和部署。这一章讲清 Node 的运行时特性和最常用的那套 API。
            
            ## 运行时组成
            
            ```text
            ┌──────────────────────────────┐
            │      你的 JavaScript 代码      │
            ├──────────────────────────────┤
            │  Node 标准库（fs、http、net…） │
            ├──────────────────────────────┤
            │  V8 引擎        libuv         │
            │  （执行 JS）  （事件循环、IO）  │
            └──────────────────────────────┘
            ```
            
            Node 的异步来自 libuv 的线程池与事件循环：文件、DNS、加密等操作在线程池里完成，网络 IO 由操作系统通知，结果通过回调/`Promise` 交回主线程。
            
            | 能力 | 浏览器 | Node |
            | --- | --- | --- |
            | DOM / `window` | 有 | 无 |
            | 文件系统 | 无 | `fs` |
            | 原生 TCP/UDP | 无（WebSocket 除外） | `net`、`dgram` |
            | 全局对象 | `window` | `globalThis` |
            | 进程控制 | 无 | `process`、`child_process` |
            | 模块系统 | ESM | ESM + CommonJS |
            
            ## 模块系统
            
            ```js
            // math.js
            export function add(a, b) {
              return a + b;
            }
            export default function sum(list) {
              return list.reduce(add, 0);
            }
            
            // app.js
            import sum, { add } from "./math.js";
            console.log(sum([1, 2, 3]));
            ```
            
            ```js
            // math.cjs
            function add(a, b) {
              return a + b;
            }
            module.exports = { add };
            
            // app.cjs
            const { add } = require("./math.cjs");
            ```
            
            ```json
            {
              "type": "module"
            }
            ```
            
            写上 `"type": "module"` 后，`.js` 文件按 ESM 解析。
            
            ::: warn 相对路径必须带扩展名
            ESM 里 `import "./math"` 在 Node 中会报错，必须写 `./math.js`。浏览器也一样。打包器会自动补全，这也是「打包能跑、Node 直跑失败」的常见原因。
            :::
            
            ## fs 与 path
            
            ```js
            import { readFileSync, promises as fs } from "node:fs";
            import { join } from "node:path";
            
            // 1. 同步：只在启动脚本、CLI 里用
            const text = readFileSync("config.json", "utf8");
            
            // 2. Promise：业务代码默认
            const data = await fs.readFile("config.json", "utf8");
            
            // 3. 回调：老代码里还有，新代码不用
            import { readFile } from "node:fs";
            readFile("config.json", "utf8", (err, content) => {
              if (err) throw err;
              console.log(content);
            });
            ```
            
            ```js
            import path from "node:path";
            import { fileURLToPath } from "node:url";
            
            const __dirname = path.dirname(fileURLToPath(import.meta.url));
            const file = path.join(__dirname, "data", "users.json");
            
            path.extname(file);        // .json
            path.basename(file);       // users.json
            path.resolve("a", "../b"); // 基于当前目录的绝对路径
            
            // 递归遍历（Node 20+）
            import { glob } from "node:fs/promises";
            for await (const f of glob("src/**/*.js")) {
              console.log(f);
            }
            ```
            
            | 场景 | 用什么 |
            | --- | --- |
            | 读小文件 | `fs/promises.readFile` |
            | 读大文件 | `createReadStream` 或 `readline` |
            | 逐行处理 | `readline.createInterface` |
            | 写日志 | `createWriteStream` 追加 |
            | 路径拼接 | 一律 `node:path`，别手拼 `/` |
            
            ## 进程与环境
            
            ```js
            console.log(process.argv);          // [node, script, ...args]
            console.log(process.env.NODE_ENV);
            console.log(process.cwd());         // 当前工作目录
            
            process.env.LOG_LEVEL = "debug";    // 只能在当前进程内生效
            
            // 优雅退出：先清理再退出
            process.on("SIGTERM", async () => {
              await server.close();
              process.exit(0);
            });
            
            // 未捕获异常兜底（记录后退出）
            process.on("uncaughtException", (err) => {
              console.error("未捕获异常", err);
              process.exit(1);
            });
            ```
            
            ::: danger 命令行参数别手写解析
            `process.argv` 是字符串数组，还要处理 `--flag=value`、短选项、必填校验、`--help`。用 `node:util` 的 `parseArgs` 或 `commander`，手写解析迟早出 bug。
            :::
            
            ```js
            import { parseArgs } from "node:util";
            
            const { values } = parseArgs({
              options: {
                port: { type: "string", default: "3000" },
                verbose: { type: "boolean", short: "v" },
                env: { type: "string", default: "dev" },
              },
            });
            
            console.log(values.port, values.verbose, values.env);
            ```
            
            ## 起一个 HTTP 服务
            
            ```js
            import { createServer } from "node:http";
            
            const server = createServer(async (req, res) => {
              if (req.method === "GET" && req.url === "/health") {
                res.writeHead(200, { "content-type": "application/json" });
                res.end(JSON.stringify({ ok: true }));
                return;
              }
            
              // 读请求体
              const chunks = [];
              for await (const chunk of req) chunks.push(chunk);
              const body = Buffer.concat(chunks).toString("utf8");
            
              res.writeHead(404, { "content-type": "application/json" });
              res.end(JSON.stringify({ error: "not found", size: body.length }));
            });
            
            server.listen(3000, () => console.log("http://localhost:3000"));
            ```
            
            ```js
            import Fastify from "fastify";
            
            const app = Fastify({ logger: true });
            
            app.get("/health", async () => ({ ok: true }));
            
            app.post("/users", {
              schema: {
                body: {
                  type: "object",
                  required: ["name"],
                  properties: { name: { type: "string", minLength: 1 } },
                },
              },
            }, async (req, reply) => {
              reply.code(201);
              return { id: 1, name: req.body.name };
            });
            
            await app.listen({ port: 3000 });
            ```
            
            | 框架 | 特点 |
            | --- | --- |
            | 原生 `http` | 无依赖，什么都得自己写 |
            | Express | 生态最大，异步错误需自己捕获 |
            | Fastify | 快、内置 JSON Schema 校验、日志 |
            | Koa | 洋葱中间件模型 |
            | Hono | 多运行时（Node/Deno/Bun/边缘） |
            
            ::: tip Express 5 之后异步错误能自动捕获
            Express 4 里 `async` 路由抛出的错误不会进错误中间件，要包一层 `try/catch` 或 `asyncHandler`。Express 5 修了这个问题；用 4 的项目务必检查漏网的 `async` 路由。
            :::
            
            ## 流与 Buffer
            
            ```js
            import { createReadStream, createWriteStream } from "node:fs";
            import { createGzip } from "node:zlib";
            import { pipeline } from "node:stream/promises";
            
            await pipeline(
              createReadStream("big.log"),
              createGzip(),
              createWriteStream("big.log.gz")
            );
            ```
            
            ```js
            const buf = Buffer.from("你好", "utf8");
            console.log(buf.length);              // 6（每个汉字 3 字节）
            console.log(buf.toString("hex"));
            console.log(Buffer.byteLength("中文", "utf8"));   // 6
            
            // 注意：字符串长度 ≠ 字节长度
            "你好".length;                        // 2
            ```
            
            | 场景 | 方案 |
            | --- | --- |
            | 大文件读写 | 流 + `pipeline` |
            | 二进制协议 | `Buffer` / `Uint8Array` |
            | 背压控制 | `highWaterMark` + `pipeline` 自动处理 |
            | 错误处理 | 一律 `pipeline`，别手写 `.pipe()` |
            
            ::: warn 手写 `.pipe()` 不会转发错误
            `a.pipe(b)` 只在数据上连起来，`a` 出错时不会关闭 `b`，也不会有 rejection。用 `stream/promises` 的 `pipeline`，它在任意一环出错时清理全部流。
            :::
            
            ## 数据库访问
            
            ```js
            import pg from "pg";
            
            const pool = new pg.Pool({ connectionString: process.env.DATABASE_URL });
            
            async function findUser(id) {
              const { rows } = await pool.query(
                "select id, name from users where id = $1",
                [id]
              );
              return rows[0] ?? null;
            }
            
            await pool.end();
            ```
            
            ```js
            import { PrismaClient } from "@prisma/client";
            
            const prisma = new PrismaClient();
            
            const user = await prisma.user.findUnique({
              where: { id: 1 },
              include: { orders: true },
            });
            
            await prisma.$disconnect();
            ```
            
            ::: danger 永远用参数化查询
            拼接字符串生成 SQL 就是 SQL 注入：`"select * from users where id = " + id`。参数化（`$1`）或 ORM 是唯一正确的写法，没有例外。
            :::
            
            ## Node 的并发模型
            
            ```js
            import { readFile } from "node:fs/promises";
            
            const files = ["a.txt", "b.txt", "c.txt"];
            
            // 并发发起，总耗时约等于最慢的一个
            const contents = await Promise.all(
              files.map((f) => readFile(f, "utf8"))
            );
            
            // CPU 密集任务：用 worker_threads，不要用 Promise 假装并行
            import { Worker } from "node:worker_threads";
            
            function runInWorker(file, data) {
              return new Promise((resolve, reject) => {
                const w = new Worker(file, { workerData: data });
                w.once("message", resolve);
                w.once("error", reject);
              });
            }
            ```
            
            | 任务类型 | 方案 |
            | --- | --- |
            | IO 密集（数据库、HTTP） | 普通 `async/await`，天然并发 |
            | CPU 密集（图片、加密、解析） | `worker_threads` |
            | 多核利用 | `cluster` 或多进程管理器（PM2） |
            | 定时任务 | `node-cron` 或系统 cron |
            
            ::: warn 一个慢 CPU 任务会卡住所有请求
            Node 是单线程执行 JS 的，一个 200ms 的同步计算会让所有并发请求一起等 200ms。看到「QPS 上不去、CPU 却只跑满一个核」，就是这个问题。
            :::
            
            ## 部署
            
            ```bash
            FROM node:22-alpine AS build
            WORKDIR /app
            COPY package*.json ./
            RUN npm ci
            COPY . .
            RUN npm run build
            
            FROM node:22-alpine
            WORKDIR /app
            ENV NODE_ENV=production
            COPY package*.json ./
            RUN npm ci --omit=dev
            COPY --from=build /app/dist ./dist
            USER node
            EXPOSE 3000
            CMD ["node", "dist/server.js"]
            ```
            
            | 检查项 | 说明 |
            | --- | --- |
            | `NODE_ENV=production` | 关闭开发期检查，减小开销 |
            | `--omit=dev` | 不装开发依赖 |
            | 非 root 用户 | 容器安全线 |
            | 健康检查 | `/health` 端点 |
            | 优雅退出 | 监听 `SIGTERM`，等待在途请求 |
            | 内存上限 | 容器内 `--max-old-space-size` |
            
            ```bash
            node --watch server.js          # 开发自动重启
            pm2 start dist/server.js -i max # 多核 cluster
            node --heap-prof app.js         # 生成堆分析文件
            ```
            
            ## 小结
            
            - Node 由 V8 执行 JS、libuv 负责事件循环与 IO，因此 IO 天然并发，CPU 密集任务会阻塞全局。
            - ESM 里相对导入必须带扩展名，`"type": "module"` 决定 Node 如何解析。
            - 文件读写优先 `fs/promises`，大文件用流和 `pipeline`，错误才能正确传播。
            - 参数解析用 `parseArgs`，别手写。
            - 新项目用 Fastify 或 Hono，Express 4 的异步错误要手动兜底。
            - 数据库一律参数化查询或 ORM，字符串拼接 SQL 就是注入漏洞。
            - CPU 密集任务交给 `worker_threads` 或 `cluster`，不要在事件循环里硬算。
            - 镜像用多阶段构建、非 root 用户、监听 `SIGTERM` 优雅退出。
            
            ## 本关速查
            - 运行时组成
            - 模块系统
            - fs 与 path
            - 进程与环境
            
            > 本关改编自《JavaScript 学习手册》第 16 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            console.log(process.argv.length >= 2);
            console.log(process.env.NODE_ENV);
            process.env.LOG_LEVEL = "debug";
            console.log(process.env.LOG_LEVEL);
            console.log(typeof process.on, typeof process.cwd());
            """,
            DemoExpected: """
            true
            undefined
            debug
            function string
            """,
            DemoSource: "override:path-free",
            Diagram: null,
            Sources:
            [
                new("https://nodejs.org/api/", "Node.js API 文档", "讲法参考"),
                new("https://expressjs.com/", "Express 官方文档", "事实核对"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 17,
            Key: "javascript/17-patterns",
            Title: "常见设计模式与代码风格",
            Summary: "模块模式、观察者与发布订阅、工厂与单例、策略与状态、装饰器与中间件、函数式组合（curry/pipe）、不可变数据与纯函数。",
            BodyMd: """
            > 导读：模块模式、观察者与发布订阅、工厂与单例、策略与状态、装饰器与中间件、函数式组合（curry/pipe）、不可变数据与纯函数。
            
            ![客栈小剧场 · 常见设计模式与代码风格](course/javascript/17-patterns.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            设计模式在 JavaScript 里的形态和其他语言不同：没有接口约束、函数是一等公民、对象可以随时扩展。所以这里讲的都是**在这个语言里真正会出现**的模式，而不是从 C++ 照搬的二十三种。
            
            ## 模块模式与命名空间
            
            ESM 出现之前，防止全局污染靠 IIFE 包一层；现在直接用模块，但「只暴露必要接口」的思路没变。
            
            ```js
            let store = new Map();
            
            export function get(key) {
              return store.get(key);
            }
            
            export function set(key, value) {
              store.set(key, value);
            }
            
            export function clear() {
              store = new Map();
            }
            ```
            
            ```js
            export class Counter {
              #count = 0;
            
              inc() {
                this.#count += 1;
                return this.#count;
              }
            
              get value() {
                return this.#count;
              }
            }
            ```
            
            ::: tip 模块就是天然的单例
            ESM 模块只会求值一次，模块级的变量在所有导入方之间共享。以前需要单例模式干的事，现在导出一个实例就够了。
            :::
            
            ## 观察者与发布订阅
            
            两者常被混用，差别在「谁持有谁」：观察者模式里被观察者持有观察者列表，发布订阅中间多了个事件中心。
            
            ```js
            export function createEmitter() {
              const listeners = new Map();
            
              return {
                on(event, fn) {
                  if (!listeners.has(event)) listeners.set(event, new Set());
                  listeners.get(event).add(fn);
                  // 返回取消订阅函数，比要求调用方记住引用更安全
                  return () => listeners.get(event)?.delete(fn);
                },
                emit(event, payload) {
                  for (const fn of listeners.get(event) ?? []) {
                    try {
                      fn(payload);
                    } catch (e) {
                      console.error(`listener failed: ${event}`, e);
                    }
                  }
                },
                clear() {
                  listeners.clear();
                },
              };
            }
            ```
            
            ```js
            const bus = createEmitter();
            const off = bus.on("order:paid", (order) => {
              console.log("发货", order.id);
            });
            
            bus.emit("order:paid", { id: 7 });
            off();
            bus.emit("order:paid", { id: 8 });    // 不再触发
            ```
            
            ::: warn 监听器一定要能取消
            订阅了却无法取消，就会造成内存泄漏和「一个事件触发十次」的诡异现象。所有 `on` 都返回取消函数，是成本最低的约定。
            :::
            
            ## 工厂与单例
            
            ```js
            function createLogger({ level = "info", sink = console } = {}) {
              const levels = ["debug", "info", "warn", "error"];
              const min = levels.indexOf(level);
            
              return {
                log(lv, msg, meta) {
                  if (levels.indexOf(lv) < min) return;
                  sinklv === "debug" ? "log" : lv;
                },
              };
            }
            
            const log = createLogger({ level: "warn" });
            log.log("info", "不会输出");
            log.log("error", "会输出");
            ```
            
            ```js
            let client = null;
            
            export function getDb() {
              if (!client) {
                client = createClient(process.env.DATABASE_URL);
              }
              return client;
            }
            ```
            
            | 模式 | 解决什么 | 常用替代 |
            | --- | --- | --- |
            | 工厂函数 | 创建过程复杂、配置多样 | 直接 `new` |
            | 单例 | 全局唯一资源（连接、配置） | 模块级变量 |
            | 建造者 | 参数特别多的对象 | 配置对象 |
            | 原型 | 大量相似对象共享方法 | class |
            
            ## 策略与状态
            
            ```js
            const pricing = {
              normal: (cents) => cents,
              vip: (cents) => Math.round(cents * 0.9),
              svip: (cents) => Math.round(cents * 0.8),
            };
            
            function pay(cents, level = "normal") {
              const strategy = pricing[level];
              if (!strategy) throw new Error(`未知会员等级: ${level}`);
              return strategy(cents);
            }
            
            pay(10000, "vip");    // 9000
            ```
            
            ```js
            const transitions = {
              created: ["paid", "cancelled"],
              paid: ["shipped", "refunded"],
              shipped: ["delivered"],
              delivered: ["refunded"],
              cancelled: [],
              refunded: [],
            };
            
            function canTransition(from, to) {
              return (transitions[from] ?? []).includes(to);
            }
            
            canTransition("created", "shipped");   // false
            canTransition("paid", "shipped");      // true
            ```
            
            ::: key 状态表比嵌套 if 好维护
            订单、工单、审批流这类对象，状态一多 `if/else` 就会失控。把「合法转换」写成数据表，加状态就是加一行，校验函数只有一份。
            :::
            
            ## 装饰器与中间件
            
            ```js
            function withTiming(fn, label) {
              return async (...args) => {
                const start = performance.now();
                try {
                  return await fn(...args);
                } finally {
                  console.log(`${label}: ${(performance.now() - start).toFixed(1)}ms`);
                }
              };
            }
            
            const loadUsers = withTiming(async () => {
              const res = await fetch("/api/users");
              return res.json();
            }, "loadUsers");
            ```
            
            ```js
            function compose(middlewares) {
              return (ctx, next = async () => {}) => {
                let i = -1;
                const dispatch = (n) => {
                  if (n <= i) return Promise.reject(new Error("next 被重复调用"));
                  i = n;
                  const fn = middlewares[n];
                  if (!fn) return Promise.resolve();
                  return Promise.resolve(fn(ctx, () => dispatch(n + 1)));
                };
                return dispatch(0);
              };
            }
            
            const run = compose([
              async (ctx, next) => {
                ctx.t0 = performance.now();
                await next();
                ctx.ms = performance.now() - ctx.t0;
              },
              async (ctx, next) => {
                ctx.body = "hello";
                await next();
              },
            ]);
            
            const ctx = {};
            await run(ctx);
            console.log(ctx.body, Math.round(ctx.ms));
            ```
            
            ::: note 装饰器在 JS 里的现状
            标准装饰器语法（`@decorator`）已经进入 Stage 3，TypeScript 5 与部分打包器支持，但浏览器和 Node 尚未原生支持。生产代码里通常仍以高阶函数或中间件的方式实现同样的效果。
            :::
            
            ## 函数式组合
            
            ```js
            const pipe = (...fns) => (x) => fns.reduce((acc, f) => f(acc), x);
            const compose = (...fns) => pipe(...fns.reverse());
            
            const trim = (s) => s.trim();
            const lower = (s) => s.toLowerCase();
            const dashes = (s) => s.replace(/\s+/g, "-");
            
            const slugify = pipe(trim, lower, dashes);
            slugify("  Hello World  ");        // "hello-world"
            
            const curry = (fn) => {
              const arity = fn.length;
              const collect = (args) => (...more) =>
                args.length + more.length >= arity
                  ? fn(...args, ...more)
                  : collect([...args, ...more]);
              return collect([]);
            };
            
            const add3 = curry((a, b, c) => a + b + c);
            add3(1)(2)(3);                     // 6
            add3(1, 2)(3);                     // 6
            ```
            
            | 概念 | 作用 |
            | --- | --- |
            | 纯函数 | 同样输入必然同样输出，无副作用，易于测试 |
            | 不可变数据 | 不原地修改，便于追踪变化 |
            | 高阶函数 | 接收或返回函数 |
            | 函数组合 | 用小函数拼出复杂逻辑 |
            
            ::: warn 别为了函数式而函数式
            `pipe` 到第十二个函数、`curry` 到调用方看不懂参数顺序，就该考虑拆开。**可读性优先于纯度**，尤其在业务代码里。
            :::
            
            ## 不可变数据与纯函数
            
            ```js
            const state = [
              { id: 1, done: false, title: "写测试" },
              { id: 2, done: false, title: "改文档" },
            ];
            
            // 翻转某一项
            const next = state.map((t) =>
              t.id === 1 ? { ...t, done: true } : t
            );
            
            // 不可变地写入嵌套路径
            function setIn(obj, keys, value) {
              if (keys.length === 0) return value;
              const [k, ...rest] = keys;
              return { ...obj, [k]: setIn(obj[k] ?? {}, rest, value) };
            }
            
            setIn({ a: { b: 1 } }, ["a", "b"], 2);   // { a: { b: 2 } }
            ```
            
            ::: tip reduce 是最长的函数
            90% 的「需要循环加临时变量」都能写成 `reduce`、`map`、`filter` 的组合。写的时候先想「数据从什么变成什么」，再选方法，比先写 `for` 快得多。
            :::
            
            ## 反模式
            
            | 反模式 | 后果 | 改法 |
            | --- | --- | --- |
            | 全局可变状态 | 任何地方都能改，问题无法复现 | 模块内私有 + 显式接口 |
            | 过深嵌套回调 | 可读性崩塌 | `async/await` |
            | `new` 但忘了 `new` | 污染全局、`this` 指向错误 | 用工厂函数 |
            | 到处 `try/catch` 吞错 | 问题藏起来 | 边界处理 + 上报 |
            | 隐式类型转换 | 偶发 bug | `===`、显式 `Number()` |
            | 把配置写死在逻辑里 | 改一处要动十处 | 配置上提为参数 |
            
            ## 小结
            
            - 模块就是天然的单例，私有状态用闭包或 `#` 私有字段。
            - 事件中心要返回取消订阅函数，否则必然泄漏和重复触发。
            - 工厂函数比复杂构造函数更可控，配置对象替代长参数列表。
            - 策略表和状态表能替代大部分 `if/else` 链，且易于扩展。
            - 中间件本质是 `compose` 出来的洋葱模型，`next` 只能调用一次。
            - 函数式组合让小函数可测、可复用，但可读性优先于纯度。
            - 不可变更新用展开与 `map`，深层更新要写工具函数或引入库。
            - 全局可变状态、吞错、隐式转换是三个最该避免的反模式。
            
            ## 本关速查
            - 订单、工单、审批流这类对象，状态一多 if/else 就会失控。
            
            > 本关改编自《JavaScript 学习手册》第 17 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            function compose(middlewares) {
              return (ctx, next = async () => {}) => {
                let i = -1;
                const dispatch = (n) => {
                  if (n <= i) return Promise.reject(new Error("next 被重复调用"));
                  i = n;
                  const fn = middlewares[n];
                  if (!fn) return Promise.resolve();
                  return Promise.resolve(fn(ctx, () => dispatch(n + 1)));
                };
                return dispatch(0);
              };
            }
            
            const run = compose([
              async (ctx, next) => {
                ctx.t0 = performance.now();
                await next();
                ctx.ms = performance.now() - ctx.t0;
              },
              async (ctx, next) => {
                ctx.body = "hello";
                await next();
              },
            ]);
            
            const ctx = {};
            await run(ctx);
            console.log(ctx.body, Math.round(ctx.ms));
            """,
            DemoExpected: "hello 0",
            DemoSource: "auto:block10",
            Diagram: null,
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Guide/Modules", "MDN：模块化", "讲法参考"),
                new("https://nodejs.org/api/modules.html", "Node.js：模块系统", "事实核对"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 18,
            Key: "javascript/18-storage-network",
            Title: "数据存储与网络通信",
            Summary: "Cookie 与同源策略、CORS 与预检、WebSocket、Server-Sent Events、IndexedDB、Service Worker 与离线缓存、鉴权方案（JWT/Session）与安全防护（XSS/CSRF）。",
            BodyMd: """
            > 导读：Cookie 与同源策略、CORS 与预检、WebSocket、Server-Sent Events、IndexedDB、Service Worker 与离线缓存、鉴权方案（JWT/Session）与安全防护（XSS/CSRF）。
            
            ![客栈小剧场 · 数据存储与网络通信](course/javascript/18-storage-network.png)
            
            ![概念图解](course/diagrams/js-network.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            前端代码能跑起来，不等于数据是安全的。Cookie 怎么带、跨域为什么被拦、令牌存哪里、XSS 怎么防——这些问题一旦搞错，就是线上事故。这一章把存储与网络通信讲透。
            
            ## 存储方案对比
            
            | 方案 | 容量 | 生命周期 | 同步 | 会随请求发送 |
            | --- | --- | --- | --- | --- |
            | Cookie | 4KB | 可设过期 | 是 | 是（同源请求自动带） |
            | localStorage | 5–10MB | 永久，手动清除 | 是 | 否 |
            | sessionStorage | 5–10MB | 标签页关闭即清 | 是 | 否 |
            | IndexedDB | 几百 MB+ | 永久 | 否（异步） | 否 |
            | Cache API | 按配额 | 由代码管理 | 否 | 否 |
            
            ```js
            // 只存字符串，对象要先序列化
            const KEY = "cart:v1";
            
            function saveCart(cart) {
              try {
                localStorage.setItem(KEY, JSON.stringify(cart));
              } catch (e) {
                // 配额超限或隐私模式禁用
                console.warn("保存失败", e.name);
              }
            }
            
            function loadCart() {
              try {
                const raw = localStorage.getItem(KEY);
                return raw ? JSON.parse(raw) : [];
              } catch {
                return [];
              }
            }
            
            // 跨标签页同步
            window.addEventListener("storage", (e) => {
              if (e.key === KEY) render(JSON.parse(e.newValue));
            });
            ```
            
            ::: warn localStorage 是同步阻塞的
            `localStorage` 读写会阻塞主线程，读写大 JSON 时页面会卡。存储超过 100KB 的数据应该用 IndexedDB。另外它**不加密**，任何 XSS 都能读走，绝不能存令牌。
            :::
            
            ## IndexedDB
            
            ```js
            function openDb() {
              return new Promise((resolve, reject) => {
                const req = indexedDB.open("shop", 1);
            
                req.onupgradeneeded = () => {
                  const db = req.result;
                  if (!db.objectStoreNames.contains("orders")) {
                    const store = db.createObjectStore("orders", {
                      keyPath: "id",
                    });
                    store.createIndex("byDate", "createdAt");
                  }
                };
            
                req.onsuccess = () => resolve(req.result);
                req.onerror = () => reject(req.error);
              });
            }
            ```
            
            ```js
            async function addOrder(order) {
              const db = await openDb();
              return new Promise((resolve, reject) => {
                const tx = db.transaction("orders", "readwrite");
                tx.objectStore("orders").put(order);
                tx.oncomplete = () => resolve(order.id);
                tx.onerror = () => reject(tx.error);
              });
            }
            
            async function ordersSince(date) {
              const db = await openDb();
              return new Promise((resolve, reject) => {
                const range = IDBKeyRange.lowerBound(date);
                const idx = db
                  .transaction("orders")
                  .objectStore("orders")
                  .index("byDate");
                const req = idx.getAll(range);
                req.onsuccess = () => resolve(req.result);
                req.onerror = () => reject(req.error);
              });
            }
            ```
            
            ::: tip 用 idb 库省掉样板代码
            原生 IndexedDB 是回调式的，样板很长。`idb` 这个库把请求包成 Promise，体积只有几 KB，几乎是这类需求的默认选择。
            :::
            
            ## Cookie 与同源策略
            
            ```js
            document.cookie = "theme=dark; path=/; max-age=86400; SameSite=Lax";
            
            // 读取
            const getCookie = (name) =>
              document.cookie
                .split("; ")
                .find((row) => row.startsWith(`${name}=`))
                ?.split("=")[1];
            ```
            
            | 属性 | 作用 |
            | --- | --- |
            | `Path` | 哪些路径的请求会带上 |
            | `Domain` | 哪些域名共享 |
            | `Max-Age` / `Expires` | 过期时间 |
            | `Secure` | 只在 HTTPS 下发送 |
            | `HttpOnly` | JS 读不到（防 XSS 窃取，服务端设置） |
            | `SameSite=Lax` | 跨站请求默认不带（CSRF 首道防线） |
            
            ::: note 同源的定义
            协议、域名、端口三者完全相同才算同源。`https://a.com` 与 `http://a.com` 不同源，`https://a.com:8080` 与 `https://a.com` 也不同源。同源策略限制的是**读取**，跨域请求本身能发出去，只是响应被浏览器拦住。
            :::
            
            ## CORS
            
            CORS 是服务端「白名单」声明，告诉浏览器哪些来源可以读响应。
            
            ```js
            // 简单请求：GET/POST + 安全首部 + 简单 content-type
            // —— 直接发送，浏览器检查响应头
            
            // 预检请求：会先发 OPTIONS
            fetch("https://api.example.com/data", {
              method: "PUT",
              headers: {
                "Content-Type": "application/json",
                "X-Token": "abc",
              },
              body: JSON.stringify({ a: 1 }),
            });
            ```
            
            ```text
            Access-Control-Allow-Origin: https://app.example.com
            Access-Control-Allow-Methods: GET, POST, PUT
            Access-Control-Allow-Headers: Content-Type, X-Token
            Access-Control-Allow-Credentials: true
            Access-Control-Max-Age: 600
            ```
            
            ::: danger 两个最常见的 CORS 误解
            一，`Access-Control-Allow-Origin: *` 与 `Allow-Credentials: true` **不能同时用**。二，带 cookie 的跨域请求，服务端必须回具体来源，不能回 `*`。遇到 CORS 报错应该改服务端配置或用同域代理，而不是关浏览器安全策略。
            :::
            
            ## WebSocket
            
            HTTP 是「请求-响应」，服务端没法主动推送。WebSocket 是全双工长连接。
            
            ```js
            export function connect(url, { onMessage, onOpen } = {}) {
              let ws;
              let retry = 0;
              let closedByUser = false;
            
              const open = () => {
                ws = new WebSocket(url);
            
                ws.addEventListener("open", () => {
                  retry = 0;
                  onOpen?.();
                });
            
                ws.addEventListener("message", (e) => {
                  onMessage?.(JSON.parse(e.data));
                });
            
                ws.addEventListener("close", () => {
                  if (closedByUser) return;
                  // 指数退避，最多 30 秒
                  const wait = Math.min(1000 * 2 ** retry++, 30000);
                  setTimeout(open, wait);
                });
              };
            
              open();
            
              return {
                send: (data) => ws.send(JSON.stringify(data)),
                close: () => {
                  closedByUser = true;
                  ws.close();
                },
              };
            }
            ```
            
            | 方案 | 方向 | 适用 |
            | --- | --- | --- |
            | HTTP 轮询 | 客户端拉 | 简单、低频 |
            | 长轮询 | 客户端拉 | 兼容性最好 |
            | SSE | 服务端推 | 单向通知、进度 |
            | WebSocket | 双向 | 聊天、协同编辑、行情 |
            
            ## SSE
            
            ```js
            const es = new EventSource("/api/notifications");
            
            es.onmessage = (e) => {
              const data = JSON.parse(e.data);
              console.log("通知", data.title);
            };
            
            es.addEventListener("order", (e) => {
              console.log("订单更新", e.data);
            });
            
            es.onerror = () => {
              // EventSource 会自动重连，无需手动处理
            };
            
            // 关闭
            // es.close();
            ```
            
            ::: tip SSE 比 WebSocket 简单得多
            只需要服务端单向推数据（进度、通知、流式文本）时用 SSE：基于普通 HTTP、自动重连、不用额外协议。代价是只能服务端到客户端，且浏览器对同域并发连接数有限制。
            :::
            
            ## 鉴权方案
            
            ```js
            // 方案 A：HttpOnly Cookie（推荐）
            // 服务端 Set-Cookie: token=...; HttpOnly; Secure; SameSite=Lax
            fetch("/api/me", { credentials: "include" });
            
            // 方案 B：内存 + 刷新令牌（SPA 常见）
            let accessToken = null;
            
            async function login(username, password) {
              const res = await fetch("/api/login", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ username, password }),
              });
              const data = await res.json();
              accessToken = data.accessToken;   // 只在内存里
            }
            
            function authFetch(url, options = {}) {
              return fetch(url, {
                ...options,
                headers: {
                  ...options.headers,
                  Authorization: `Bearer ${accessToken}`,
                },
              });
            }
            ```
            
            | 方案 | XSS 风险 | CSRF 风险 | 说明 |
            | --- | --- | --- | --- |
            | localStorage 存 token | 高 | 低 | XSS 可直接读取，不推荐 |
            | 内存变量存 token | 中 | 低 | 刷新页面丢失，需配合刷新令牌 |
            | HttpOnly Cookie | 低 | 中 | 配 `SameSite` 与 CSRF token |
            
            ::: danger 绝对不要把令牌放 localStorage
            这是最常见的安全事故来源：任何一个 XSS 都能拿到完整令牌并长期使用。`HttpOnly` Cookie 加 `SameSite=Lax` 是当前更稳妥的默认方案。
            :::
            
            ## XSS 与 CSRF 防护
            
            ```js
            // 1. 插入文本用 textContent，不要 innerHTML
            el.textContent = userInput;
            
            // 2. 富文本用成熟库清洗
            import DOMPurify from "dompurify";
            el.innerHTML = DOMPurify.sanitize(html);
            
            // 3. 避免把不可信数据拼进 URL 或内联脚本
            const url = `/search?q=${encodeURIComponent(q)}`;
            ```
            
            ```js
            // 服务端下发，前端读 Cookie 后放进请求头
            const csrf = getCookie("csrf_token");
            
            fetch("/api/transfer", {
              method: "POST",
              credentials: "include",
              headers: {
                "X-CSRF-Token": csrf,
                "Content-Type": "application/json",
              },
              body: JSON.stringify({ to: "bob", amount: 100 }),
            });
            ```
            
            | 攻击 | 原理 | 防御 |
            | --- | --- | --- |
            | XSS | 注入脚本在页面执行 | 转义、`textContent`、CSP |
            | CSRF | 借用用户已登录状态伪造请求 | `SameSite`、CSRF token、校验 `Origin` |
            | 点击劫持 | 透明 iframe 覆盖 | `X-Frame-Options` / CSP `frame-ancestors` |
            | 中间人 | 明文传输被截 | 全站 HTTPS、HSTS |
            
            ::: key 安全响应头写几行就能挡一大片
            `Content-Security-Policy` 限制脚本来源、`X-Content-Type-Options: nosniff`、`Referrer-Policy: strict-origin-when-cross-origin`、`Strict-Transport-Security`。这些通常在网关或服务端统一配置。
            :::
            
            ## 小结
            
            - Cookie 会随请求自动发送且容量只有 4KB，localStorage 同步阻塞且不加密，大结构化数据用 IndexedDB。
            - localStorage 存不了令牌，`HttpOnly` + `SameSite` 的 Cookie 是更安全的默认。
            - 同源策略限制的是读响应，CORS 是服务端白名单；改服务端或走同域代理，别关浏览器安全策略。
            - 通配来源不能带凭证。
            - WebSocket 适合双向实时，SSE 适合单向推送且更简单，轮询适合低频场景。
            - 长连接必须做指数退避重连和主动关闭标记。
            - 防 XSS 靠 `textContent` 与成熟清洗库，防 CSRF 靠 `SameSite` 与 token 校验。
            - 安全响应头（CSP、HSTS、nosniff）成本极低、收益很大，应该在网关统一加上。
            
            ## 本关速查
            - Policy 限制脚本来源、X-Content-Type-Options: nosniff、Referrer-Policy: strict-origin-whe…
            
            > 本关改编自《JavaScript 学习手册》第 18 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            const http = require("node:http");
            
            const server = http.createServer((req, res) => {
              res.writeHead(200, {
                "content-type": "application/json",
                "access-control-allow-origin": "*",
              });
              res.end(JSON.stringify({ ok: true }));
            });
            
            server.listen(0, "127.0.0.1", async () => {
              const { port } = server.address();
              const response = await fetch(`http://127.0.0.1:${port}/config`);
              console.log(response.status, response.headers.get("access-control-allow-origin"));
              console.log(JSON.stringify(await response.json()));
              server.close();
            });
            """,
            DemoExpected: """
            200 *
            {"ok":true}
            """,
            DemoSource: "fallback",
            Diagram: "js-network",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/HTTP/CORS", "MDN：CORS", "事实核对"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/API/WebSocket", "MDN：WebSocket", "讲法参考"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 19,
            Key: "javascript/19-pitfalls",
            Title: "经典陷阱与面试题",
            Summary: "this 丢失、闭包循环变量、浮点精度、sort 的字典序、对象比较、数组空洞、类型转换怪癖、JSON 丢失、内存泄漏，以及高频面试题。",
            BodyMd: """
            > 导读：this 丢失、闭包循环变量、浮点精度、sort 的字典序、对象比较、数组空洞、类型转换怪癖、JSON 丢失、内存泄漏，以及高频面试题。
            
            ![客栈小剧场 · 经典陷阱与面试题](course/javascript/19-pitfalls.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            JavaScript 的坑有个共同点：代码不报错，结果却不对。这一章把最常见的几十个坑和面试高频题列出来，每条都给现象、原因和改法。
            
            ## this 相关的坑
            
            ```js
            const user = {
              name: "ann",
              greet() {
                return `hi ${this.name}`;
              },
            };
            
            const fn = user.greet;
            fn();                        // "hi undefined"
            user.greet();                // "hi ann"
            
            setTimeout(user.greet, 0);   // "hi undefined"
            ```
            
            三种改法：箭头函数绑定外层 `this`、`bind`、或者包一层箭头函数。
            
            ```js
            const bound = user.greet.bind(user);
            
            const obj2 = {
              name: "bob",
              greet() {
                setTimeout(() => console.log(this.name), 0);
              },
            };
            ```
            
            ::: warn 回调里用箭头函数要看清外层
            箭头函数不会创建自己的 `this`，用的是**定义位置**的 `this`。在对象方法里写箭头函数正常，在普通回调里写箭头函数也可能拿错——关键看它定义在哪儿，而不是调用在哪儿。
            :::
            
            ## 循环与闭包
            
            ```js
            for (var i = 0; i < 3; i++) {
              setTimeout(() => console.log(i), 0);   // 3 3 3
            }
            
            for (let i = 0; i < 3; i++) {
              setTimeout(() => console.log(i), 0);   // 0 1 2
            }
            ```
            
            ::: note 为什么 let 每次迭代是新绑定
            `for (let i ...)` 每轮迭代都会创建新的词法环境并复制当前值，所以闭包各捕获各的。`var` 只有函数作用域，三个回调共享同一个 `i`。
            :::
            
            ## 数组与对象
            
            ```js
            [10, 9, 1].sort();                  // [1, 10, 9]
            [10, 9, 1].sort((a, b) => a - b);   // [1, 9, 10]
            
            // 对象数组排序要显式取字段
            users.sort((a, b) => a.age - b.age);
            ```
            
            ```js
            console.log({} === {});              // false
            console.log(NaN === NaN);            // false
            console.log(Object.is(NaN, NaN));    // true
            
            const a = { x: 1, nested: { y: 2 } };
            const b = { ...a };                  // 浅拷贝
            b.nested.y = 99;
            console.log(a.nested.y);             // 99，内层共享
            
            const c = structuredClone(a);        // 深拷贝，支持循环引用
            c.nested.y = 1;
            console.log(a.nested.y);             // 99
            ```
            
            | 拷贝方式 | 层级 | 限制 |
            | --- | --- | --- |
            | `{ ...a }` / `Object.assign` | 一层 | 内层共享 |
            | `JSON.parse(JSON.stringify(a))` | 全层 | 丢 `undefined`、函数、`Date` 变字符串 |
            | `structuredClone` | 全层 | 不支持函数与原型方法 |
            | `lodash.cloneDeep` | 全层 | 引入依赖 |
            
            ```js
            const arr = [1, , 3];
            arr.length;              // 3
            arr.map((x) => x * 2);   // [2, <1 empty item>, 6]，空位被跳过
            arr.forEach(() => {});   // 只执行 2 次
            
            [].every(() => false);   // true，空数组永真
            ```
            
            ## 类型转换
            
            ```js
            [] + [];            // ""
            [] + {};            // "[object Object]"
            [] == false;        // true
            null == undefined;  // true
            null === undefined; // false
            typeof null;        // "object"（历史遗留）
            "5" - 2;            // 3
            "5" + 2;            // "52"
            +"";                // 0
            +"abc";             // NaN
            ```
            
            ```js
            Number("5");              // 5
            Number.parseInt("12px");  // 12
            Number.isFinite("5");     // false，不做转换
            isNaN("5");               // true（会先转换，别用）
            Number.isNaN("5");        // false
            
            // 比较用 ===，只有 null/undefined 判断可以宽松
            if (value == null) { }    // 同时排除 null 与 undefined
            ```
            
            ::: danger 别在对 number 判 `undefined` 时用 `typeof`
            `typeof null === "object"` 是语言 bug，无法修复。判断 `null` 用 `=== null`，判断「不存在」用 `value === undefined || value === null` 或 `value == null`。
            :::
            
            ## 数值与精度
            
            ```js
            0.1 + 0.2;                    // 0.30000000000000004
            0.1 + 0.2 === 0.3;            // false
            Math.abs(0.1 + 0.2 - 0.3) < 1e-9;   // true
            
            // 金额用整数分
            const price = 1999;           // 19.99 元
            price / 100;                  // 19.99
            
            // 大整数用 BigInt
            9007199254740993n + 1n;       // 9007199254740994n
            Number.MAX_SAFE_INTEGER;      // 9007199254740991
            ```
            
            ## 异步与顺序
            
            ```js
            console.log(1);
            
            setTimeout(() => console.log(2), 0);
            
            Promise.resolve().then(() => console.log(3));
            
            queueMicrotask(() => console.log(4));
            
            console.log(5);
            
            // 依次输出：1 5 3 4 2
            ```
            
            ::: tip 记住这个顺序
            同步代码 → 微任务队列（`Promise.then`、`queueMicrotask`、`await` 后半段）→ 渲染 → 下一个宏任务（`setTimeout`、事件回调）。这就是为什么「Promise 比 setTimeout 先执行」。
            :::
            
            ```js
            async function a() {
              await null;          // 产生一次微任务
              return 1;
            }
            
            // 等价于
            function b() {
              return Promise.resolve(null).then(() => 1);
            }
            ```
            
            ## 相等与引用
            
            ```js
            Object.is(0, -0);        // false
            0 === -0;                // true
            Object.is(NaN, NaN);     // true
            NaN === NaN;             // false
            
            // 判断数组包含 NaN
            [NaN].indexOf(NaN);      // -1
            [NaN].includes(NaN);     // true
            ```
            
            ## JSON 的坑
            
            ```js
            const data = {
              id: 1,
              when: new Date("2026-01-01"),
              fn: () => {},
              undef: undefined,
              nested: { arr: [() => {}] },
            };
            
            JSON.stringify(data);
            // {"id":1,"when":"2026-01-01T00:00:00.000Z","nested":{"arr":[null]}}
            
            // 循环引用会抛 TypeError
            const a = {};
            a.self = a;
            // JSON.stringify(a);   // TypeError: Converting circular structure
            ```
            
            | 值 | `JSON.stringify` 结果 |
            | --- | --- |
            | `undefined` / 函数 / `Symbol` | 对象里省略，数组里变 `null` |
            | `Date` | ISO 字符串 |
            | `NaN` / `Infinity` | `null` |
            | `Map` / `Set` | `{}` |
            | BigInt | 抛 `TypeError` |
            
            ## 内存泄漏
            
            ```js
            // 1. 忘记解绑监听
            el.addEventListener("scroll", onScroll);
            // 卸载组件时
            // el.removeEventListener("scroll", onScroll);
            
            // 2. 定时器没清
            const id = setInterval(tick, 1000);
            // clearInterval(id);
            
            // 3. 闭包持有大对象
            const cache = new Map();
            function remember(key, hugeData) {
              cache.set(key, hugeData);   // 永不删除
            }
            
            // 4. 全局缓存无限增长
            const registry = {};
            function register(name, value) {
              registry[name] = value;     // 用 WeakMap 或设上限
            }
            ```
            
            ::: note 怎么查泄漏
            Chrome 的 Memory 面板：录两次 Heap Snapshot 做对比（Comparison），看哪些对象「进了却没出来」；Performance 面板录制时开 Memory 复选框，观察 JS Heap 的锯齿曲线是否持续上升。
            :::
            
            ## 高频面试题
            
            ```js
            function debounce(fn, wait = 300) {
              let timer = null;
              return function (...args) {
                clearTimeout(timer);
                timer = setTimeout(() => fn.apply(this, args), wait);
              };
            }
            ```
            
            ```js
            function throttle(fn, interval = 300) {
              let last = 0;
              return function (...args) {
                const now = Date.now();
                if (now - last < interval) return;
                last = now;
                fn.apply(this, args);
              };
            }
            ```
            
            ```js
            function all(promises) {
              return new Promise((resolve, reject) => {
                const results = [];
                let done = 0;
                if (promises.length === 0) return resolve(results);
            
                promises.forEach((p, i) => {
                  Promise.resolve(p).then((v) => {
                    results[i] = v;
                    if (++done === promises.length) resolve(results);
                  }, reject);
                });
              });
            }
            ```
            
            ```js
            function myNew(Ctor, ...args) {
              if (typeof Ctor !== "function") {
                throw new TypeError("不是函数");
              }
              const obj = Object.create(Ctor.prototype);
              const ret = Ctor.apply(obj, args);
              return ret !== null && typeof ret === "object" ? ret : obj;
            }
            ```
            
            ```js
            Function.prototype.myCall = function (ctx, ...args) {
              const key = Symbol("fn");
              ctx = ctx == null ? globalThis : Object(ctx);
              ctx[key] = this;
              const result = ctxkey;
              delete ctx[key];
              return result;
            };
            ```
            
            ```js
            function deepClone(value, seen = new WeakMap()) {
              if (value === null || typeof value !== "object") {
                return value;
              }
              if (seen.has(value)) return seen.get(value);
            
              const out = Array.isArray(value)
                ? []
                : Object.create(Object.getPrototypeOf(value));
            
              seen.set(value, out);
              for (const key of Reflect.ownKeys(value)) {
                const desc = Object.getOwnPropertyDescriptor(value, key);
                if (!desc) continue;
                if ("value" in desc) {
                  desc.value = deepClone(desc.value, seen);
                }
                Object.defineProperty(out, key, desc);
              }
              return out;
            }
            ```
            
            ```js
            function toTree(list, idKey = "id", pidKey = "pid") {
              const map = new Map(list.map((n) => [n[idKey], { ...n, children: [] }]));
              const roots = [];
            
              for (const node of map.values()) {
                const parent = map.get(node[pidKey]);
                if (parent) parent.children.push(node);
                else roots.push(node);
              }
              return roots;
            }
            ```
            
            ::: key 面试题的价值在于「说清原理」
            手写实现时把关键点讲出来比写完更重要：防抖讲「每次重置定时器」，节流讲「固定节流点」，`Promise.all` 讲「结果保序 + 计数收敛」，`new` 讲「四步：建对象、连原型、执行、返回判断」。
            :::
            
            ## 小结
            
            - 方法被传递或解构后 `this` 会丢失，用 `bind` 或箭头函数修复。
            - `var` 在循环里共享同一个变量，`let` 每轮迭代都创建新绑定。
            - `sort` 默认按字符串比较，数字和对象数组必须传比较函数。
            - 对象比较比的是引用，深拷贝用 `structuredClone`，`JSON` 方式会丢信息。
            - 浮点比较用容差或整数分，超大整数用 `BigInt`。
            - 执行顺序是同步 → 微任务 → 宏任务，`Promise` 永远比 `setTimeout` 先跑。
            - `typeof null` 是历史 bug，判断空值用 `=== null` 或 `== null`。
            - 内存泄漏四大来源：未解绑的监听、未清理的定时器、闭包持有大对象、无限增长的缓存。
            
            ## 本关速查
            - 手写实现时把关键点讲出来比写完更重要：防抖讲「每次重置定时器」，节流讲「固定节流点」，Promise.all 讲「结果保序 + 计数收敛」，new 讲「四步：建…
            
            > 本关改编自《JavaScript 学习手册》第 19 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            for (var i = 0; i < 3; i++) {
              setTimeout(() => console.log(i), 0);   // 3 3 3
            }
            
            for (let i = 0; i < 3; i++) {
              setTimeout(() => console.log(i), 0);   // 0 1 2
            }
            """,
            DemoExpected: """
            3
            3
            3
            0
            1
            2
            """,
            DemoSource: "auto:block3",
            Diagram: null,
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Operators/this", "MDN：this 绑定", "事实核对"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Global_Objects/Number", "MDN：Number", "讲法参考"),
            ]),
        new(
            Lang: "javascript",
            ChapterId: "js",
            Prefix: "js",
            Index: 20,
            Key: "javascript/20-summary",
            Title: "避坑与速查",
            Summary: "一页纸速查：语言要点、内置对象方法、ES 版本对应特性、浏览器 API、Node 常用模块与命令，用来查漏补缺。",
            BodyMd: """
            > 导读：一页纸速查：语言要点、内置对象方法、ES 版本对应特性、浏览器 API、Node 常用模块与命令，用来查漏补缺。
            
            ![客栈小剧场 · 避坑与速查](course/javascript/20-summary.png)
            
            ::: note 本关怎么学
            先读正文（长文，建议 20–40 分钟），再跑下面的「动手实验」，最后用「本关速查」复习。
            :::
            
            这一章是查漏补缺用的：左侧是语言要点，中间是 API 速查，最后是一张 ES 版本对照表。读不懂的词回前面章节查。
            
            ## 类型与值
            
            | 概念 | 要点 |
            | --- | --- |
            | 原始类型 | `string`、`number`、`boolean`、`null`、`undefined`、`symbol`、`bigint` |
            | 引用类型 | `object`（含数组、函数、`Date`、`Map`…） |
            | 假值 | `false`、`0`、`-0`、`0n`、`""`、`null`、`undefined`、`NaN` |
            | 判断类型 | `typeof`（原始）、`Array.isArray`、`instanceof`、`Object.prototype.toString.call` |
            | 判断空值 | `x == null` 同时排除 `null` 与 `undefined` |
            | 严格相等 | `===`，`Object.is` 处理 `NaN` 与 `-0` |
            
            ```js
            const type = (v) =>
              Object.prototype.toString
                .call(v)
                .slice(8, -1)
                .toLowerCase();
            
            type([]);           // "array"
            type(null);         // "null"
            type(new Date());   // "date"
            type(async () => {}); // "asyncfunction"
            ```
            
            ## 声明与作用域
            
            | 关键字 | 作用域 | 提升 | 重复声明 | 可变 |
            | --- | --- | --- | --- | --- |
            | `var` | 函数 | 提升为 `undefined` | 允许 | 是 |
            | `let` | 块 | TDZ，不能提前访问 | 报错 | 是 |
            | `const` | 块 | TDZ | 报错 | 否（绑定不可改） |
            
            ```js
            // console.log(x);   // ReferenceError: Cannot access 'x'
            let x = 1;
            
            const obj = { a: 1 };
            obj.a = 2;           // 可以，修改内容
            // obj = {};         // 报错，重新绑定
            
            const arr = [1, 2];
            arr.push(3);         // 可以
            ```
            
            ## 数组方法速查
            
            | 方法 | 作用 | 返回 |
            | --- | --- | --- |
            | `map` | 映射 | 新数组 |
            | `filter` | 过滤 | 新数组 |
            | `reduce` | 归约 | 累积值 |
            | `find` / `findLast` | 找第一个 / 最后一个 | 元素或 `undefined` |
            | `findIndex` | 找索引 | 数字 |
            | `some` / `every` | 存在 / 全部 | 布尔 |
            | `flat(depth)` | 展平 | 新数组 |
            | `flatMap` | 映射后展平 | 新数组 |
            | `sort` | 排序（原地） | 原数组 |
            | `toSorted` | 排序（不原地） | 新数组 |
            | `at(i)` | 支持负索引 | 元素 |
            | `with(i, v)` | 替换某位 | 新数组 |
            | `slice` / `splice` | 截取 / 原地增删 | 新数组 / 被删元素 |
            | `Array.from` | 可迭代或类数组转数组 | 新数组 |
            | `join` / `split` | 拼接 / 切分 | 字符串 / 数组 |
            
            ```js
            const orders = [
              { city: "北京", amount: 120 },
              { city: "上海", amount: 80 },
              { city: "北京", amount: 200 },
            ];
            
            const byCity = Object.groupBy(orders, (o) => o.city);
            const total = orders.reduce((s, o) => s + o.amount, 0);
            const revenue = Object.fromEntries(
              Object.entries(byCity).map(([city, list]) => [
                city,
                list.reduce((s, o) => s + o.amount, 0),
              ])
            );
            ```
            
            ## 对象与集合
            
            | API | 作用 |
            | --- | --- |
            | `Object.keys` / `values` / `entries` | 遍历 |
            | `Object.fromEntries` | 键值对转对象 |
            | `Object.assign` | 浅合并 |
            | `Object.freeze` | 冻结（浅） |
            | `Object.hasOwn` | 自有属性判断 |
            | `Object.groupBy` | 分组（ES2024） |
            | `new Set(arr)` | 去重 |
            | `new Map([[k, v]])` | 任意键映射 |
            | `WeakMap` / `WeakRef` | 不阻止 GC |
            
            ```js
            const a = new Set([1, 2, 3]);
            const b = new Set([2, 3, 4]);
            
            [...a.union(b)];                 // [1,2,3,4]
            [...a.intersection(b)];          // [2,3]
            [...a.difference(b)];            // [1]
            a.isSubsetOf(new Set([1, 2, 3, 4])); // true
            ```
            
            ## 字符串方法
            
            | 方法 | 说明 |
            | --- | --- |
            | `padStart` / `padEnd` | 补位 |
            | `startsWith` / `endsWith` / `includes` | 判断包含 |
            | `replace` / `replaceAll` | 替换（前者只替第一个字符串） |
            | `slice` / `substring` | 截取（负索引只有 `slice` 支持） |
            | `trim` / `trimStart` / `trimEnd` | 去空白 |
            | `split` / `join` | 与数组互转 |
            | `at` | 负索引取字符 |
            | `matchAll` | 迭代匹配结果 |
            
            ```js
            const name = "世界";
            `hello ${name}`;
            
            function html(strings, ...values) {
              const escaped = values.map((v) =>
                String(v).replace(/[&<>"']/g, (c) => ({
                  "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;",
                })[c])
              );
              return strings.reduce(
                (out, s, i) => out + s + (escaped[i] ?? ""),
                ""
              );
            }
            
            html`<p>${'<script>'}</p>`;   // 标签被转义
            ```
            
            ## 函数
            
            | 概念 | 要点 |
            | --- | --- |
            | 箭头函数 | 无 `this`、无 `arguments`、不能 `new` |
            | 默认参数 | 只在传 `undefined` 时生效 |
            | 剩余参数 | `...args` 是真数组 |
            | 闭包 | 函数 + 它引用的外层变量 |
            | 柯里化 | 多参拆成单参 |
            | 高阶函数 | 接收或返回函数 |
            
            ```js
            function createUser(name, { age = 18, roles = [] } = {}) {
              return { name, age, roles };
            }
            
            createUser("ann");                    // age 18
            createUser("bob", { age: 20 });       // age 20
            ```
            
            ## 类与原型
            
            ```js
            class Animal {
              static kingdom = "animalia";
              #name;
              #secret() { return "hi"; }
            
              constructor(name) {
                this.#name = name;
              }
            
              get name() { return this.#name; }
              set name(v) { this.#name = String(v).trim(); }
            
              speak() { return `${this.#name} makes a sound`; }
              static create(n) { return new this(n); }
            }
            
            class Dog extends Animal {
              constructor(name) {
                super(name);
                this.kind = "dog";
              }
              speak() { return `${super.speak()} (woof)`; }
              static { /* 静态初始化块 */ }
            }
            ```
            
            | 机制 | 说明 |
            | --- | --- |
            | `super()` | 必须在访问 `this` 之前调用 |
            | `static` | 挂在构造函数上而非原型 |
            | `#field` | 真正私有，类外无法访问 |
            | `instanceof` | 沿原型链查找 |
            
            ## 异步
            
            | 概念 | 要点 |
            | --- | --- |
            | 宏任务 | `setTimeout`、事件回调、IO |
            | 微任务 | `Promise.then`、`queueMicrotask`、`await` 后半段 |
            | 执行顺序 | 同步 → 微任务清空 → 渲染 → 下一个宏任务 |
            | `Promise.all` | 全部成功，任一失败即拒绝 |
            | `Promise.allSettled` | 等全部结束，不拒绝 |
            | `Promise.race` | 第一个结束的（不论成败） |
            | `Promise.any` | 第一个成功的，全失败才拒绝 |
            
            ```js
            async function pool(tasks, limit = 5) {
              const results = [];
              let cursor = 0;
            
              async function worker() {
                while (cursor < tasks.length) {
                  const i = cursor++;
                  results[i] = await tasks[i]();
                }
              }
            
              await Promise.all(
                Array.from({ length: Math.min(limit, tasks.length) }, worker)
              );
              return results;
            }
            ```
            
            ## 模块
            
            ```js
            // 命名导出
            export const a = 1;
            export function b() {}
            
            // 默认导出
            export default function main() {}
            
            // 改名与整体导出
            export { a as alpha };
            export * from "./other.js";
            
            // 导入
            import main from "./mod.js";
            import { a, b as bee } from "./mod.js";
            import * as ns from "./mod.js";
            import "./side-effect.css";
            const { x } = await import("./dynamic.js");
            ```
            
            ## DOM 与事件
            
            | API | 用途 |
            | --- | --- |
            | `querySelector` / `querySelectorAll` | 选择元素 |
            | `textContent` | 读写文本（安全） |
            | `innerHTML` | 读写 HTML（需清洗） |
            | `createElement` / `append` | 创建与插入 |
            | `classList` / `dataset` | 类名与自定义属性 |
            | `addEventListener(type, fn, opts)` | 绑定事件 |
            | `getBoundingClientRect` | 位置与尺寸 |
            | `closest` | 向上找祖先 |
            | `matches` | 是否匹配选择器 |
            
            ```js
            list.addEventListener("click", (e) => {
              const btn = e.target.closest("[data-action]");
              if (!btn) return;
              handle(btn.dataset.action);
            });
            ```
            
            ## fetch 速查
            
            ```js
            const res = await fetch("/api/items", {
              method: "POST",
              headers: { "Content-Type": "application/json" },
              body: JSON.stringify({ name: "a" }),
              credentials: "include",
              signal: AbortSignal.timeout(5000),
            });
            
            if (!res.ok) {
              throw new Error(`HTTP ${res.status}`);
            }
            const data = await res.json();
            ```
            
            ::: warn fetch 只在网络层失败时才 reject
            404、500 都算「成功拿到响应」，不会自动进入 `catch`。必须手动检查 `res.ok` 或 `res.status`。
            :::
            
            ## Node 常用
            
            | 模块 | 用途 |
            | --- | --- |
            | `node:fs/promises` | 文件读写 |
            | `node:path` | 路径 |
            | `node:process` | 环境变量、退出 |
            | `node:http` | HTTP 服务 |
            | `node:child_process` | 子进程 |
            | `node:crypto` | 哈希、随机数 |
            | `node:stream/promises` | 流式处理 |
            | `node:util` | `parseArgs`、`promisify` |
            
            ```js
            node --watch app.js
            node --env-file=.env app.js
            node --experimental-strip-types a.ts
            npm ci                # 按 lock 安装
            npm run build
            npx vite
            npx tsc --noEmit
            ```
            
            ## ES 版本对照
            
            | 版本 | 特性 |
            | --- | --- |
            | ES2015 | `let`/`const`、箭头函数、`class`、`Promise`、模块、解构、`Set`/`Map`、模板字符串 |
            | ES2016 | `includes`、`**` |
            | ES2017 | `async/await`、`Object.values`/`entries`、`padStart` |
            | ES2018 | 异步迭代、对象展开、正则命名分组 |
            | ES2019 | `flat`/`flatMap`、`fromEntries`、可选 `catch` 绑定 |
            | ES2020 | `?.`、`??`、`BigInt`、动态 `import`、`matchAll` |
            | ES2021 | `replaceAll`、逻辑赋值、`Promise.any`、`WeakRef` |
            | ES2022 | 顶层 `await`、`#private`、`at()`、`Object.hasOwn` |
            | ES2023 | `findLast`、`toSorted`/`toReversed`/`with` |
            | ES2024 | `Object.groupBy`、`Promise.withResolvers`、正则 `v` 标志 |
            | ES2025 | `Set` 集合运算、迭代器帮助方法、`import` 属性、正则转义 |
            
            ## 一页速记
            
            ```text
            typeof null === "object"         历史 bug，判断用 === null
            [] + [] === ""                   都转成字符串再拼
            [10, 9, 1].sort()                → [1, 10, 9]，按字符串比
            NaN === NaN                      false，用 Object.is
            0.1 + 0.2 !== 0.3                浮点，用容差
            "5" + 2 → "52"，"5" - 2 → 3      加号会字符串拼接
            for (var i) 里的闭包             全是最后一个值
            方法传递后 this 丢失             bind 或箭头函数
            fetch 404 不会 reject           必须判断 res.ok
            JSON.parse(undefined)            抛 SyntaxError
            ```
            
            ::: key 学 JavaScript 的终点
            不是背完 API，而是能预测一段代码**会输出什么、会不会崩、哪里慢**。这三件事分别对应执行模型（第 9–10 章）、类型与错误（第 3、11 章）、渲染与内存（第 12 章）。把这三块串起来，剩下都是查文档。
            :::
            
            ## 小结
            
            - 七个原始类型加对象；假值表、`typeof null`、`NaN` 是必须记住的例外。
            - `const`/`let` 是块级作用域且有 TDZ，`var` 只在新代码里不该再出现。
            - 数组的 `map`/`filter`/`reduce` 加 `Object.groupBy` 覆盖大部分数据处理。
            - `Set` 有集合运算、`Map` 支持任意键、`WeakMap` 不阻止回收。
            - 异步执行顺序：同步 → 微任务 → 渲染 → 宏任务。
            - `fetch` 只对网络错误 reject，业务错误必须自己判断状态码。
            - 事件委托用 `closest` + `dataset`，比给每个子节点绑监听省心。
            - 判断一段代码的行为看三件事：执行模型、类型与错误、渲染与内存。
            
            ## 本关速查
            - 不是背完 API，而是能预测一段代码会输出什么、会不会崩、哪里慢。
            
            > 本关改编自《JavaScript 学习手册》第 20 章，保留原知识结构，补充漫画、图解与可运行实验；来源 2 条见文末。
            """,
            DemoCode: """
            const text = "  HongJi Inn  ";
            console.log(text.trim().toLowerCase());
            console.log([3, 1, 2].sort((a, b) => a - b).join("-"));
            console.log(Object.entries({ a: 1, b: 2 }).map(([k, v]) => k + "=" + v).join("&"));
            """,
            DemoExpected: """
            hongji inn
            1-2-3
            a=1&b=2
            """,
            DemoSource: "fallback",
            Diagram: null,
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference", "MDN：JavaScript 参考", "事实核对"),
                new("https://nodejs.org/api/", "Node.js API 文档", "讲法参考"),
            ]),
    ];

    public static string LevelId(Chapter chapter) =>
        $"v8.{chapter.Prefix}.{chapter.Index:00}";

    /// <summary>level.runnable_json 的形状：{lang, code, expected_output}。</summary>
    public static string RunnableJson(Chapter chapter) =>
        JsonSerializer.Serialize(new { lang = chapter.Lang, code = chapter.DemoCode, expected_output = chapter.DemoExpected });
}
