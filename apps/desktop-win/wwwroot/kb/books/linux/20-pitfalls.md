这一章是查漏补缺用的。前半部分是真实运维里反复出现的坑，中间是面试常问的问题，最后一页是速查表。

## 20 个高频坑

### 文件与权限

**1. `rm -rf` 打错空格。** `rm -rf /data /tmp` 少一个空格就删了两个目录。删之前用 `ls` 确认，重要目录先备份，`alias rm='rm -i'`。

**2. `chown -R` 误伤系统。** 在 `/` 或 `/usr` 下执行会毁掉整个系统。递归前一定 `pwd` 确认当前目录。

**3. 文件删了但 `df` 没降。** 进程还持有已删除的文件，`lsof +L1` 找到进程重启。

**4. `usermod -G` 没加 `-a`。** 把用户从其他附加组里踢出去，`sudo` 组没了就再也提不了权。

**5. 只给文件 `x` 不给目录 `x`。** 进不去目录，路径上任何一级目录缺 `x` 都会 `Permission denied`。

### 磁盘与存储

**6. 把业务日志写进 `/tmp`。** 重启清空、`tmpwatch` 会删、大小受限。日志写 `/var/log/服务名/`。

**7. fstab 写错导致开机失败。** 用 UUID 而不是 `/dev/sdX`，改完 `mount -a` 验证，`nofail` 选项能避免单个盘挂不上就进不了系统。

**8. inode 耗尽。** 小文件太多时 `df -h` 显示还有空间但写不进去，`df -i` 一看 100%。

**9. swap 配太小或太大。** 太小 OOM，太大拖慢。4–8G 内存配 4G swap 是常见起点。

### 进程与服务

**10. 用 `nohup ... &` 跑生产服务。** 重启就没了，崩溃不拉起，日志不轮转。托管给 systemd。

**11. 直接 `kill -9`。** 进程没机会清理，可能留下锁、半截文件。先 `SIGTERM`。

**12. 改完 unit 文件忘了 `daemon-reload`。** `systemctl start` 用的还是旧配置。

**13. 服务启动失败只重启。** 没有看 `systemctl status` 和 `journalctl`，问题永远不解决。

### 网络

**14. 服务只监听 `127.0.0.1`。** 本机 curl 通，外部连不上。看 `ss -lntp` 的地址列。

**15. 云安全组和系统防火墙只放行了一层。** 两层都要放行。

**16. 内存足够却 OOM。** 容器或 cgroup 的 `MemoryMax` 太小，看 `dmesg` 里被杀进程是不是就在那个 cgroup。

**17. 改动网络配置把自己断网。** 远程操作用 `netplan try`，并保留一个已连接会话。

### 运维

**18. 日志不轮转把磁盘写满。** 配好 logrotate，应用在 `postrotate` 里重新打开日志。

**19. 生产环境关掉 SELinux / AppArmor。** 用 `ausearch` 找到被拒的规则再放行。

**20. 用 `--privileged` 跑容器。** 容器内进程等价于宿主机 root，逃逸风险极高。按需给 `--cap-add`。

::: tip 怎么避免这些坑
靠纪律和工具：`rm -i` 别名、`bash -n` + `shellcheck`、`systemctl status` 先看状态、`journalctl` 先看日志、改配置先备份、重要操作开 `screen`/`tmux`。
:::

## 面试题

### 基础

**Q：Linux 内核和发行版的区别？**

内核负责进程、内存、文件系统、网络与驱动；发行版把内核与 GNU 工具、包管理器、服务打包成完整系统。日常命令大多来自发行版的用户空间工具。

**Q：硬链接和软链接的区别？**

硬链接指向 inode，不能跨分区、不能指向目录，删源文件后仍可用；软链接是存路径的特殊文件，可跨分区、可指向目录，源删除后失效。`ls -l` 里软链接显示 `l` 与 `->`。

**Q：inode 是什么？**

文件系统中描述文件元数据的结构，包含权限、时间、大小、数据块位置等，不含文件名。目录本质是「文件名 → inode 号」的映射。`df -i` 看 inode 使用量。

**Q：`/proc` 是干什么的？**

虚拟文件系统，内核实时生成，用于读取进程信息、内核参数与系统统计；`/proc/sys` 对应 `sysctl` 参数。

### 进程与内存

**Q：进程状态 `D` 和 `Z` 分别是什么？**

`D` 是不可中断睡眠，通常等在磁盘 IO，`kill -9` 也杀不掉；`Z` 是僵尸进程，已退出但父进程没回收，要处理父进程。

**Q：`SIGTERM` 和 `SIGKILL` 的区别？**

`SIGTERM` 可被进程捕获做清理；`SIGKILL` 由内核强制执行，不���捕获。先 `TERM` 后 `KILL`。

**Q：`free` 显示内存快满了正常吗？**

正常，`buff/cache` 是可回收缓存。看 `available` 和 `swap` 使用，`si`/`so` 持续非零才是压力。

**Q：OOM Killer 怎么选进程？**

按 `oom_score`（主要与内存占用相关）选择，可通过 `oom_score_adj` 调整；cgroup 限制下的 OOM 只在对应 cgroup 内选择。

**Q：负载高和 CPU 使用率高是一回事吗？**

不是。负载包含等待 CPU 和等待 IO 的进程数；要用 `vmstat` 的 `r`/`b`/`wa` 区分是 CPU 排队还是 IO 阻塞。

### 系统与服务

**Q：systemd 相比 SysV init 的优势？**

并行启动、按依赖关系排序、服务自动重启、统一日志（journald）、socket 激活、可配置沙箱。unit 文件声明式描述服务。

**Q：开机启动流程？**

UEFI/BIOS → GRUB2 → 内核 + initramfs → systemd（PID 1）→ 各 target → 服务。

**Q：日志被删了修复磁盘时怎么找被占用的空间？**

`lsof +L1` 或 `ls -l /proc/*/fd | grep deleted` 找持有已删除文件的进程，重启它。

**Q：怎么排查「磁盘满」？**

`df -h` 找分区 → `du -x -h --max-depth=1` 找目录 → `lsof +L1` 找被占用的已删除文件 → 检查日志轮转。

### 网络与安全

**Q：`ss` 输出里 `0.0.0.0:80` 和 `127.0.0.1:80` 有什么区别？**

前者监听所有网卡，外部可访问；后者只接受本机连接。

**Q：怎么判断一个端口从外网连不上？**

按顺序：`ip addr`/`ip route` → `ping` → `nc -zv host port` → 目标 `ss -lntp` → 防火墙与安全组 → `tcpdump` 看 SYN/RST → 应用日志。

**Q：容器是什么？**

使用 namespace 做资源隔离、cgroup 做资源限制的普通进程，共享宿主内核。`--privileged` 会大幅削弱隔离。

**Q：如何加固一台新服务器？**

更新系统、创建普通用户并配置 sudo、密钥登录、禁用 root 与密码登录、防火墙默认拒绝、开启日志与审计、最小权限运行服务。

## 速查表

### 文件与目录

| 命令 | 作用 |
| --- | --- |
| `ls -lah` | 详细列表 |
| `find . -name "*.log"` | 按名查找 |
| `du -sh *` | 目录大小 |
| `df -h` / `df -i` | 空间 / inode |
| `ln -s a b` | 软链接 |
| `tar -czf x.tar.gz dir` | 打包压缩 |

### 进程与信号

| 命令 | 作用 |
| --- | --- |
| `ps aux` / `top` | 查进程 |
| `ss -lntp` | 监听端口 |
| `kill -TERM pid` | 礼貌结束 |
| `kill -9 pid` | 强杀 |
| `nohup cmd &` | 后台运行 |
| `systemctl status svc` | 服务状态 |

### 权限

| 权限 | 文件 | 目录 |
| --- | --- | --- |
| r | 读内容 | 列名字 |
| w | 改内容 | 增删改名 |
| x | 执行 | 进入 |
| 600 | 私钥 | — |
| 644 | 配置 | — |
| 755 | 脚本 | 目录 |

### 系统与网络

| 命令 | 作用 |
| --- | --- |
| `ip -br addr` | IP |
| `ip route` | 路由 |
| `getent hosts h` | 解析 |
| `nc -zv h p` | 测端口 |
| `curl -v url` | 看 HTTP 过程 |
| `journalctl -u svc -f` | 跟踪服务日志 |

### 排障顺序

```text title="坏了先看这里"
磁盘满 → df -h → du -x → lsof +L1
CPU 高 → uptime → vmstat 1 → top → pidstat
内存高 → free -h → ps -o rss → dmesg | grep -i oom
服务挂 → systemctl status → journalctl -u
连不上 → ip/route → ping → getent → nc → ss → 防火墙
起不来 → GRUB e → rescue → journalctl -xb
```

### 常用配置文件

| 文件 | 作用 |
| --- | --- |
| `/etc/fstab` | 开机挂载 |
| `/etc/ssh/sshd_config` | SSH 服务 |
| `/etc/sysctl.d/*.conf` | 内核参数 |
| `/etc/systemd/system/*.service` | 自定义服务 |
| `/etc/logrotate.d/*` | 日志轮转 |
| `/etc/security/limits.d/*` | 资源限制 |

## 写在最后

Linux 知识看着零散，其实围绕一条主线：**资源（文件、进程、内存、网络）怎么被分配、被限制、被观测。**

如果你能独立完成下面这件事，这本手册的内容就算真正掌握了：

> 从一台空白服务器开始，装好系统与常用服务、配好用户权限与 SSH、托管 systemd 服务、配 LVM 与防火墙、写脚本做日志分析，并且在出现「磁盘满、CPU 飙高、内存 OOM、ssh 连不上」时能按流程定位到根因。

从第 1 章读到这里，你已经有了全部素材。剩下的就是动手。
