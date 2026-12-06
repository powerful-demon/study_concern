「内存不够」是服务器上最常见也最容易被误解的故障。`free -h` 显示内存用满不等于出问题，OOM Killer 杀进程也不一定是「有内存泄漏」。这一章把虚拟内存、交换、OOM 和 cgroup 限制讲清楚。

## 虚拟内存

每个进程看到的地址都是**虚拟的**，由内核映射到物理内存。这样做的好处：

| 好处 | 说明 |
| --- | --- |
| 隔离 | 一个进程读不到另一个进程的内存 |
| 简化分配 | 进程不用关心物理内存碎片 |
| 按需加载 | 只在访问时把数据从磁盘读进内存（缺页） |
| 共享 | 多个进程可以共享同一份只读库 |

```text title="地址转换"
虚拟地址 --页表--> 物理地址
页大小通常 4KB（x86_64 也支持大页 2MB/1GB）
```

进程访问一个尚未映射或不在内存的页，会触发**缺页异常（page fault）**：内核要么分配新页，要么从磁盘（swap 或文件）读回来。缺页次数可以从 `/proc/<pid>/stat` 看（字段 10–13）。

```bash title="看进程的内存构成"
cat /proc/<pid>/status | grep -E 'VmRSS|VmSize|VmSwap|Threads'
ps -eo pid,comm,vsz,rss --sort=-rss | head
```

| 指标 | 含义 |
| --- | --- |
| VSZ | 虚拟地址空间大小（包含未使用的映射） |
| RSS | 实际驻留在物理内存的部分 |
| PSS | 按共享页比例分摊后的 RSS（更接近真实占用） |

看进程到底吃多少内存，用 **RSS 或 PSS**，VSZ 常常大得吓人但没有意义。

## free 的正确读法

```bash title="free -h"
$ free -h
               total        used        free      shared  buff/cache   available
Mem:            15Gi       6.2Gi       1.1Gi       210Mi       8.6Gi       8.9Gi
Swap:          4.0Gi       120Mi       3.9Gi
```

| 列 | 含义 |
| --- | --- |
| used | 已使用（不含可回收缓存） |
| buff/cache | 块设备缓存与文件缓存，可回收 |
| available | **估算的可用内存**，这才是要关注的 |
| shared | tmpfs 等共享内存 |
| Swap used | 已换出到磁盘的部分 |

Linux 会把空闲内存尽量用作文件缓存来加速读盘，这是正常设计。**available 长期低于 10%、或者 swap 用量持续增长，才是内存压力的信号。**

## swap

swap 是磁盘上的「虚拟内存扩展」，把不常访问的页换出去，给热数据腾地方。

```bash title="创建 swapfile"
sudo fallocate -l 4G /swapfile
sudo chmod 600 /swapfile
sudo mkswap /swapfile
sudo swapon /swapfile
# 写进 fstab 持久化
echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab
```

```bash title="查看与调整"
swapon --show
free -h
cat /proc/sys/vm/swappiness          # 默认 60
```

| swappiness | 行为 |
| --- | --- |
| 0 | 尽量不换出匿名页（数据库服务器常用） |
| 10–30 | 倾向保留内存中的缓存 |
| 60 | 默认 |
| 100 | 积极使用 swap |

::: warn 用了 SSD 不代表 swap 可以随便用
swap 在 SSD 上很快，但频繁换页仍然是性能杀手：一次换页是几毫秒到几十毫秒，比内存访问慢几个数量级。`vmstat` 的 `si`/`so` 持续非零就是警报。
:::

## OOM Killer

当内存真正耗尽、swap 也满时，内核会挑一个进程杀掉，日志在 `dmesg`：

```bash title="找 OOM 记录"
dmesg -T | grep -i -E "out of memory|oom-kill"
journalctl -k | grep -i oom
```

典型的记录会写 `Out of memory: Killed process 12345 (java) total-vm:..., anon-rss:...`。被杀的通常是**oom_score 最高**的进程，或者内存占用最大的进程。

```bash title="调整 OOM 优先级"
cat /proc/<pid>/oom_score
echo -1000 | sudo tee /proc/<pid>/oom_score_adj   # 尽量不被杀（-1000 到 1000）
# systemd 服务里
# OOMScoreAdjust=-500
```

给关键服务（sshd、监控 agent）一个负的 `oom_score_adj`，避免内存事故时连登录都进不去。

## cgroup 内存限制

容器和 systemd 用 cgroup 给进程组设内存上限，超限时同样触发 OOM，但只杀这个 cgroup 里的进程：

```bash title="systemd 服务限制内存"
sudo systemctl edit demo
# 在 [Service] 里写：
# MemoryMax=1G
# MemoryHigh=800M
# TasksMax=512
```

```text title="查看 cgroup 用量"
/sys/fs/cgroup/<group>/memory.current
/sys/fs/cgroup/<group>/memory.max
```

容器（Docker、K8s）的 `--memory` 就是设 cgroup 上限。排查容器被 OOM 杀：`dmesg` 里看进程名，`docker inspect` 看 `OOMKilled` 字段。

## 内存泄漏与增长分析

```bash title="判断是不是真泄漏"
# 1. 看 RSS 趋势
ps -o rss= -p <pid>; sleep 60; ps -o rss= -p <pid>
# 2. 看堆分配（语言相关工具）
# 3. 看 /proc/<pid>/smaps_rollup
sudo cat /proc/<pid>/smaps_rollup | grep -E 'Rss|Pss'
```

典型泄漏来源：连接没有关闭、缓存没有上限、事件监听器不断累积、大对象被全局变量持有。**「RSS 缓慢增长」比「瞬间涨满」更典型**，建议定时采样并画趋势。

## 常见误区

| 误区 | 实际 |
| --- | --- |
| `free` 里 free 少就是内存不足 | 看 available，缓存是正常的 |
| 有 swap 就说明内存不够 | 少量 swap 使用正常，持续换页才异常 |
| OOM 一定是应用泄漏 | 也可能是 cgroup 限制太小、宿主机超卖 |
| 加内存就能解决问题 | 没有定位到增长源，加内存只是推迟事故 |
| VSZ 很大就是内存爆炸 | VSZ 包含虚拟映射，看 RSS / PSS |

## 小结

- 虚拟内存提供隔离与按需加载，看 RSS / PSS 而不是 VSZ；
- `free` 关注 available，`buff/cache` 可回收；
- swap 能缓解但不能替代内存，`si`/`so` 持续非零是警告；
- OOM Killer 依据 oom_score 选择牺牲者，关键服务设负值；
- 容器与 systemd 用 cgroup 限制内存，超限同样 OOM；
- 内存问题看趋势，缓慢增长比突然爆掉更常见。

下一章讲网络配置与诊断。
