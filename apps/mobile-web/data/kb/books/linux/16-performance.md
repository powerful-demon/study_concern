有经验的运维不是「知道更多命令」，而是「看到症状能快速分层定位」。这一章把常见观测工具按资源分类讲清楚，最后给一套排查流程。

## 先看全局：负载与 uptime

```bash title="uptime 与负载"
$ uptime
 10:21:33 up 12 days,  3:41,  2 users,  load average: 2.15, 1.80, 0.95
```

三个数字分别是 1、5、15 分钟的平均负载。**负载不是 CPU 使用率**，它是「正在跑 + 等待运行 + 等待 IO 的进程数」。判断标准：

| 负载 | 判断 |
| --- | --- |
| 负载 < 核数 | 通常健康 |
| 负载 ≈ 核数 × 1.5 | 偏忙，尚可 |
| 负载远大于核数 | 排队严重，需要看是 CPU 还是 IO |

关键是分清「CPU 排队」还是「IO 等待」：`vmstat` 的 `r` 列大 = CPU 排队；`b` 列大 = 阻塞在 IO。

```bash title="vmstat 秒级采样"
$ vmstat 1
procs -----------memory---------- ---swap-- -----io---- -system-- ------cpu-----
 r  b   swpd   free   buff  cache   si   so    bi    bo   in   cs us sy id wa st
 2  0      0 812344 108236 2415320    0    0    12    40  521  903  6  2 91  1  0
```

| 列 | 含义 | 异常 |
| --- | --- | --- |
| `r` | 等待 CPU 的进程数 | 持续 > 核数 |
| `b` | 阻塞（多为 IO）的进程数 | 持续 > 0 |
| `si` / `so` | swap 换入/换出 | 非 0 且持续，内存不足 |
| `wa` | IO 等待占比 | 高说明磁盘瓶颈 |
| `cs` | 每秒上下文切换 | 过高说明进程/线程太多 |

## CPU

```bash title="按进程看 CPU"
top -o %CPU
ps -eo pid,comm,%cpu,%mem --sort=-%cpu | head
pidstat -u 1 5              # 每进程 CPU（sysstat 包）
mpstat -P ALL 1 5           # 每个核的使用率
```

`top` 里几个关键列：

| 列 | 含义 |
| --- | --- |
| `us` | 用户态 CPU |
| `sy` | 内核态 CPU（系统调用多时高） |
| `wa` | IO 等待 |
| `si` / `hi` | 软中断 / 硬中断（网络流量大时常高） |
| `st` | 被宿主机抢走的时间（虚拟机/容器共享核时才有） |

`sy` 高：大量系统调用、锁竞争；`wa` 高：磁盘慢；`st` 高：云主机被邻居影响。

## 内存

```bash title="free 的正确读法"
$ free -h
               total        used        free      shared  buff/cache   available
Mem:            15Gi       6.2Gi       1.1Gi       210Mi       8.6Gi       8.9Gi
Swap:          4.0Gi       120Mi       3.9Gi
```

很多人看到 `free` 只有 1.1G 就以为内存不够，其实要看 **available**：`buff/cache` 是可回收的缓存，Linux 会尽量用满内存做缓存，这是设计。真正要担心的是：

- `available` 小于总内存 10%；
- `si`/`so` 持续非零（在换页）。

```bash title="按进程看内存"
ps -eo pid,comm,rss,vsz --sort=-rss | head
pidstat -r 1 5
cat /proc/meminfo | head -20
```

## 磁盘 IO

```bash title="iostat"
$ iostat -x 1 3
Device  r/s   rkB/s  w/s  wkB/s  await  %util
nvme0n1 12.4  620.1  80.2 3120.2  0.42   3.2
```

| 列 | 含义 | 关注 |
| --- | --- | --- |
| `await` | 平均 IO 等待（毫秒） | 超过 20ms 偏慢，机械盘更慢 |
| `%util` | 设备忙的时间比例 | 接近 100% 说明饱和 |
| `r/s` `w/s` | 每秒读写次数 | 随机 IO 高会拖慢 |

```bash title="谁在 IO"
iotop -o -d 1              # 按进程看 IO
pidstat -d 1 5
```

**磁盘满**和**磁盘慢**要分开：先用 `df -h` 看空间，再 `du -x -h --max-depth=1 / | sort -rh | head` 找大目录，最后 `iostat` 看是否过载。

## 网络

```bash title="网络观测"
sar -n DEV 1 5             # 网卡带宽与包量
ss -s                      # 连接状态汇总
ss -t state time-wait | wc -l
nstat -az | grep -i drop   # 丢包/错误计数
```

连接数过多时，看是不是 TIME_WAIT 堆积或某个客户端大量短连接，再考虑调 `net.ipv4.tcp_tw_reuse` 与 `somaxconn`（第 18 章）。

## 一整套观测流程

```text title="系统变卡时按这个顺序"
1. uptime            → 负载高不高，和核数比
2. vmstat 1          → 是 CPU 排队（r）还是 IO 阻塞（b/wa）
3. top / pidstat     → 哪个进程在吃资源
4. iostat -x 1       → 如果是 IO，看哪块盘、await 多少
5. free -h           → 是否有 swap 换入换出
6. sar -n DEV        → 是否网络打满
7. 该进程的日志与配置
```

常用工具与所属包：

| 工具 | 作用 | 安装包 |
| --- | --- | --- |
| `vmstat` `iostat` `mpstat` `pidstat` `sar` | 系统性能统计 | `sysstat` |
| `iotop` | 进程 IO | `iotop` |
| `htop` | 交互式进程 | `htop` |
| `iftop` / `nethogs` | 按连接/进程看带宽 | `iftop` |
| `strace` | 追踪系统调用 | `strace` |
| `perf` | 性能剖析 | `linux-tools` |

## 定位到进程之后

```bash title="看进程在干什么"
strace -p 12345 -f -T -e trace=network    # 追踪网络系统调用
strace -c -p 12345                        # 统计系统调用耗时
cat /proc/12345/status | grep -E 'VmRSS|Threads'
ls -l /proc/12345/fd | wc -l              # 打开的文件数
```

`strace` 是看「程序卡在哪」的利器：卡在 `read()` 是等数据，卡在 `futex()` 是锁竞争，反复 `epoll_wait` 是空闲。

::: warn 线上别直接 strace 生产进程
`strace -p` 会显著拖慢目标进程。线上排查先用 `perf top`、`pidstat`、日志，确有需要再短时间 strace 并在事后移除。
:::

## 常见瓶颈模式

| 现象 | 大概率原因 |
| --- | --- |
| 负载高、`us` 高 | 业务计算密集，需要扩容或优化算法 |
| 负载高、`sy` 高 | 系统调用/中断多，检查网络与文件操作 |
| 负载高、`wa` 高 | 磁盘慢，查 `iostat` 的 `await` 与 `%util` |
| `si`/`so` 持续 | 内存不足，已开始 swap |
| 连接数上不去、`somaxconn` 满 | 队列太短，调内核参数 |
| TIME_WAIT 堆积 | 短连接太多，考虑连接复用 |
| `st` 高 | 云主机/虚拟机抢占，联系服务商或换规格 |

## 小结

- 负载不是 CPU 使用率，要用 `vmstat` 区分 CPU 排队与 IO 阻塞；
- `free` 看 `available`，`buff/cache` 不是浪费；
- `iostat -x` 看 `%util` 与 `await` 判断磁盘是否饱和；
- `sar`、`pidstat`、`iotop` 分别从系统、进程、IO 维度定位；
- 排查顺序：负载 → CPU/IO 分类 → 定位进程 → 看系统调用与日志；
- 线上慎用 `strace`，优先 `perf` 和日志。

下一章讲日志与故障排查手册。
