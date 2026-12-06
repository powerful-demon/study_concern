一次系统调用是用户程序和内核之间唯一被允许的通道。理解它，能解释为什么 `ls` 比 `cat` 快、为什么 `fork` 有开销、为什么容器只是「隔离得更好的进程」。

## 用户态与内核态

CPU 有两种运行级别：用户态只能执行受限指令、访问自己的地址空间；内核态可以操作硬件、管理内存。程序想读文件、发网络包，必须**穿过系统调用接口**，让内核代劳。

```text title="一次 read() 的路径"
应用调用 read(fd, buf, n)
  → 切换进内核态（syscall 指令）
  → 内核 VFS 找到文件
  → 文件系统驱动读取数据块
  → 数据拷贝到用户缓冲区
  → 返回用户态，返回读到的字节数
```

每次切换都有成本（约几百纳秒到几微秒）。所以高频 IO 的最后优化往往是「少调用几次」，比如批量读写、`sendfile` 零拷贝、`io_uring` 异步提交。

## 常见系统调用

| 类别 | 系统调用 | 对应命令/场景 |
| --- | --- | --- |
| 文件 | `open` `read` `write` `close` `stat` `lseek` | `cat`、读写文件 |
| 目录 | `getdents64` `mkdir` `unlink` | `ls`、`mkdir`、`rm` |
| 链接 | `link` `symlink` `readlink` | `ln` |
| 进程 | `fork` `clone` `execve` `exit_group` `wait4` | 启动程序 |
| 信号 | `kill` `rt_sigaction` `rt_sigreturn` | `kill` |
| 内存 | `mmap` `munmap` `brk` `mprotect` | 内存分配 |
| 网络 | `socket` `bind` `listen` `accept` `connect` `sendto` `recvfrom` | 网络通信 |
| IO 多路复用 | `epoll_create1` `epoll_wait` `poll` | nginx、Redis |
| 时间 | `clock_gettime` `nanosleep` | 计时、sleep |
| 进程信息 | `getpid` `getuid` `prctl` | 获取身份 |

看一个命令到底调用了什么：

```bash title="strace 观察"
strace -c ls /tmp                     # 统计各类系统调用次数
strace -f -e trace=openat ls /tmp     # 只看文件打开
strace -T -e trace=read cat /etc/hostname
```

`strace -c` 的结果能解释很多「为什么慢」：`openat` 次数特别多，说明在反复打开文件；`read` 调用次数远大于 1，说明没做缓冲。

## 文件描述符

内核给每个进程维护一张文件描述符表，`fd` 是索引。打开文件、创建 socket、建立管道，都会占用一个 fd：

```text title="标准 fd"
0  stdin
1  stdout
2  stderr
3+ 程序自己打开的
```

```bash title="查看一个进程打开了什么"
ls -l /proc/<pid>/fd
sudo lsof -p <pid>
ulimit -n                      # 当前 shell 的文件数上限
cat /proc/<pid>/limits | grep "open files"
```

「Too many open files」的根源是 fd 泄漏：程序打开文件或连接后没有关闭。排查步骤：`ls /proc/<pid>/fd | wc -l` 看数量、`lsof -p <pid>` 看是什么类型、结合代码找没关闭的路径。

```bash title="常见上限调整"
# 临时
ulimit -n 65535
# systemd 服务
# 在 [Service] 里写 LimitNOFILE=65535
# 系统级
# /etc/security/limits.d/99-nofile.conf
```

注意：`ulimit` 只影响当前 shell 及其子进程，systemd 托管的服务要改 unit 文件。

## /proc：内核的窗口

`/proc` 是一个虚拟文件系统，内容是内核实时生成的，不占磁盘：

| 路径 | 内容 |
| --- | --- |
| `/proc/cpuinfo` | CPU 型号、核数 |
| `/proc/meminfo` | 内存与缓存统计 |
| `/proc/loadavg` | 负载 |
| `/proc/uptime` | 运行时长 |
| `/proc/mounts` | 当前挂载 |
| `/proc/<pid>/` | 进程的一切（cmdline、environ、fd、status） |
| `/proc/sys/` | 内核参数（可读写，对应 sysctl） |
| `/proc/filesystems` | 支持的文件系统 |

```bash title="读几个常见项"
cat /proc/sys/net/ipv4/ip_forward       # 是否转发（路由/容器需要）
cat /proc/sys/vm/swappiness
cat /proc/1/cmdline | tr '\0' ' '
```

`/proc/sys` 下的路径对应 `sysctl` 的点分写法：`/proc/sys/net/ipv4/ip_forward` 就是 `net.ipv4.ip_forward`。

## /sys：设备与内核对象

`/sys` 是 sysfs，描述设备树、驱动、电源等对象：

```bash title="/sys 常用"
cat /sys/block/nvme0n1/queue/scheduler
cat /sys/class/net/eth0/statistics/rx_bytes
echo powersave | sudo tee /sys/devices/system/cpu/cpu*/cpufreq/scaling_governor
```

读 `/sys` 是安全的，写之前要确认含义。

## 一切皆文件

| 类型 | 例子 | 读写方式 |
| --- | --- | --- |
| 普通文件 | `/etc/passwd` | 常规文件 API |
| 目录 | `/var/log` | `ls`、`getdents` |
| 块设备 | `/dev/sda` | 块 IO，`dd` |
| 字符设备 | `/dev/tty` | 流式读写 |
| 管道 | `|` 产生的 | `read` / `write` |
| socket | 网络、`/run/xxx.sock` | socket API |
| 符号链接 | `ln -s` | `readlink` |

这个抽象的威力在于：命令不关心数据来自哪个设备。`cat /proc/net/dev` 读的是内核的统计数据，`dd if=/dev/zero of=/dev/null` 能把 CPU 和内存带宽压满，它们都只是「文件」。

## 从命令到系统调用

```bash title="同一件事的不同写法"
# 1. 多种写法，系统调用数不同
cp big.iso /data/               # 读+写，数据经过用户态
cat big.iso > /data/big.iso     # 效果相同，缓冲区大小不同
install -m644 a b               # 多做了元数据设置

# 2. 零拷贝思路（应用层）
# 把文件发到网络时尽量用 sendfile / splice，避免用户态拷贝
```

理解这些之后，再看「为什么 Bash 脚本里循环 10000 次 `cat` 很慢」就明白了：每次都是一次 `fork + execve + open + read + write + exit`。

## 小结

- 用户程序通过系统调用访问内核，每次切换有成本；
- `strace -c` 能统计系统调用次数，解释性能问题的来源；
- fd 是进程打开资源的句柄，泄漏会导致 `Too many open files`；
- `/proc` 是内核的实时窗口，`/proc/sys` 对应 `sysctl`；
- `/sys` 描述设备与内核对象；
- 「一切皆文件」把设备、socket、管道统一成文件接口；
- `fork + execve` 是每一次启动程序的主路径。

下一章讲内存管理：程序用的那片「虚拟内存」到底是什么。
