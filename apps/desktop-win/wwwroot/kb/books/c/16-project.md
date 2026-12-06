能编译的 C 和能维护的 C 是两回事。这一章讲工程化：头文件怎么分、接口怎么设计、错误怎么传、日志与断言怎么写、静态分析与 CI 怎么配。

## 目录结构

```text title="一个可维护的 C 项目"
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

```c title="include/project/list.h"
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

```c title="配置结构体避免参数爆炸"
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

```c title="返回错误码 + 出参"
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

```c title="统一清理"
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

```c title="log.h：分级日志宏"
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

```ini title=".clang-format"
BasedOnStyle: LLVM
IndentWidth: 4
ColumnLimit: 80
AllowShortFunctionsOnASingleLine: Empty
PointerAlignment: Right
```

CI 里至少要跑：编译（全警告）、静态分析、单元测试、ASan 版本测试。

## CI 配置

```text title=".github/workflows/ci.yml"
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
