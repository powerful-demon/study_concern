C 没有「标准框架」，只有 C 标准库。它很克制：不提供网络、线程（C11 才加）、容器与 JSON，但提供了所有底层积木。这一章讲系统编程里最常用的 POSIX 接口，以及嵌入式里需要特别注意的地方。

## 文件描述符

Unix 的「一切皆文件」体现在文件描述符（fd）上：一个非负整数，代表打开的文件、管道、socket 或设备。

```text title="进程默认的三个 fd"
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

```c title="用系统调用读文件"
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

```c title="fork + wait"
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

```c title="pthreads：互斥锁与条件变量"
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

```bash title="链接线程库"
gcc -std=c23 -Wall -Wextra -pthread main.c -o app
```

条件变量用于「等某个条件成立」，必须配合互斥锁，且用 `while` 而不是 `if` 判断条件（防止虚假唤醒）：

```c title="条件变量标准写法"
pthread_mutex_lock(&mu);
while (!ready) {
    pthread_cond_wait(&cv, &mu);
}
/* 条件成立，做事情 */
pthread_mutex_unlock(&mu);
```

## Socket 最小骨架

```c title="tcp_server.c（只接受连接）"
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

```c title="嵌入式常见写法：寄存器操作与 volatile"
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

```c title="不用动态内存的环形缓冲区"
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
