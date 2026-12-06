命令看起来又多又杂，但真正每天用到的就那么几十个。这一章按「解决什么问题」组织，把最高频的命令集中讲一遍，并给出常见组合。

## 文件与目录

```bash title="目录操作"
pwd                        # 当前目录
ls -lah                    # 详细列表，含隐藏文件、人类可读大小
ls -lt                     # 按修改时间排序
cd /var/log && cd -        # 进入目录，再回到上一个
mkdir -p a/b/c             # 递归创建
cp -a src dst              # 递归复制并保留属性
mv old new                 # 移动或重命名
rm -rf build               # 递归强制删除（危险）
touch file                 # 创建空文件或更新时间戳
```

几个容易忽略的选项：

| 命令 | 选项 | 作用 |
| --- | --- | --- |
| `ls` | `-h` | 大小显示为 K/M/G |
| `ls` | `-i` | 显示 inode 号 |
| `cp` | `-a` | 保留权限、时间、链接 |
| `cp` | `-u` | 只复制更新的文件 |
| `mv` | 无 | 同分区内是重命名，跨分区才是复制 |
| `rm` | `-i` | 逐个确认（`alias rm='rm -i'` 可以兜底） |

::: danger rm 没有回收站
`rm -rf /data/` 打错一个空格就没了。生产环境建议 `alias rm='rm -i'`，或者用 `trash-cli`；删除前用 `ls` 确认，重要目录先备份。
:::

## 查看文件

```bash title="读文件"
cat file.log               # 全文输出
less file.log              # 分页阅读，/ 搜索，q 退出
head -n 20 file.log        # 前 20 行
tail -n 50 file.log        # 后 50 行
tail -f file.log           # 持续跟踪，Ctrl+C 退出
tail -F file.log           # 文件被轮转后仍能跟踪
wc -l file.log             # 行数
```

`less` 里常用键：`/` 搜索、`n` 下一个、`G` 到末尾、`g` 到开头、`F` 进入跟踪模式。看日志首选 `less`。

## 查找文件

```bash title="find 常用组合"
find . -name "*.log"                          # 按名字
find /var -type f -mtime -1                   # 24 小时内修改过的普通文件
find . -type f -size +100M                    # 大于 100M
find . -name "*.tmp" -delete                  # 找到并删除
find . -type f -print0 | xargs -0 du -h | sort -h | tail
find / -xdev -type f -perm -4000 2>/dev/null  # 查 SUID 文件
```

`-print0` + `xargs -0` 是处理带空格文件名的标准写法。

**按内容查找**用 `grep -r`（见第 7 章），**按命令位置**用 `which` / `type` / `command -v`：

```bash title="命令在哪"
which python3              # 可执行文件路径
type ls                    # 是别名、函数还是外部命令
command -v nginx           # 脚本里判断命令是否存在
```

## 压缩与打包

Linux 里「打包」和「压缩」是两件事：`tar` 打包，`gzip`/`xz`/`zstd` 压缩。

```bash title="tar 的三种常用形态"
tar -czf logs.tar.gz /var/log/app            # 打包并 gzip 压缩
tar -xzf logs.tar.gz -C /tmp                 # 解到 /tmp
tar -tzf logs.tar.gz | head                  # 只看内容不解压
tar -xzf pkg.tar.gz --wildcards '*.conf'     # 只解出部分文件
```

| 后缀 | 命令 | 说明 |
| --- | --- | --- |
| `.tar.gz` / `.tgz` | `tar -czf` / `-xzf` | 最通用 |
| `.tar.xz` | `tar -cJf` / `-xJf` | 压缩率高，慢 |
| `.tar.zst` | `tar --zstd -cf` | 快且压缩率高，新系统常见 |
| `.zip` | `zip -r` / `unzip` | 跨平台交换 |
| `.gz` | `gzip -k` / `gunzip` | 单文件压缩 |

::: warn 解压前先看内容
`tar -tzf` 先列出文件再解压，避免往当前目录倒一堆文件；`tar` 解压绝对路径会覆盖系统文件，遇到以 `/` 开头的路径要警惕。
:::

## 进程

```bash title="查进程"
ps aux | grep nginx              # 按名字找
ps -ef --forest                  # 父子关系树
pgrep -af nginx                  # 直接按名字找，带完整命令行
top -o %CPU                      # 按 CPU 排序
htop                             # 更好用的交互式版本
ss -lntp                         # 监听端口与进程
```

```bash title="结束进程"
kill 12345            # 发 SIGTERM，礼貌退出
kill -9 12345         # 发 SIGKILL，强杀，进程没机会清理
kill -0 12345         # 只检查进程是否存在
pkill -f "python app" # 按命令行模式结束
```

`kill -9` 是最后手段：进程不会执行清理逻辑，可能留下锁文件、半截写入。先试 `SIGTERM`。

## 磁盘与系统状态

```bash title="系统概况"
df -h              # 各分区使用率
du -sh *           # 当前目录各项大小
free -h            # 内存与 swap
uptime             # 负载与运行时长
uname -a           # 内核版本
lsb_release -a     # 发行版版本（或 cat /etc/os-release）
nproc              # CPU 核数
lscpu              # CPU 详情
```

## 网络

```bash title="网络工具"
ip -br addr                 # 网卡与 IP（替代 ifconfig）
ip route                    # 路由表
ss -lntp                    # 监听端口（替代 netstat）
ping -c 4 example.com       # 连通性
curl -I https://example.com # 看响应头
curl -sSL -o out.tar.gz URL # 下载
dig +short example.com      # DNS 解析（或 nslookup）
traceroute example.com      # 路由路径
nc -zv 10.0.0.5 3306        # 探测端口是否开放
```

## 权限与用户

```bash title="权限速查"
ls -l file            # 看权限
chmod 644 file        # rw-r--r--
chmod +x script.sh    # 加执行权限
chown app:app file    # 改属主与属组
chmod 1777 /tmp       # 粘滞位（只有属主能删自己的文件）
sudo -l               # 当前用户能执行哪些 sudo 命令
id                    # 自己的 uid/gid 与附加组
```

详见第 6 章。

## 组合技

单条命令只是零件，Linux 的能力在组合：

```bash title="十个常用组合"
# 1. 找出当前目录最大的 10 个文件
du -ah . | sort -rh | head -10

# 2. 统计日志里每种状态码的数量
awk '{print $9}' access.log | sort | uniq -c | sort -rn

# 3. 找出占用 80 端口的进程
ss -lntp | grep ':80 '

# 4. 持续观察哪个进程在吃 CPU
watch -n 1 'ps -eo pid,comm,%cpu --sort=-%cpu | head -6'

# 5. 找出昨天修改过的配置文件
find /etc -type f -mtime -1

# 6. 批量把日志里的 IP 取出来去重
grep -oE '([0-9]{1,3}\.){3}[0-9]{1,3}' access.log | sort -u

# 7. 大文件里搜索关键字并显示行号
grep -n "ERROR" app.log | head

# 8. 删除 7 天前的归档日志
find /var/log -name "*.gz" -mtime +7 -delete

# 9. 把命令输出同时写入文件和屏幕
ls -l /data 2>&1 | tee listing.txt

# 10. 一遍找出磁盘大目录（不跨文件系统）
du -x -h --max-depth=1 / 2>/dev/null | sort -rh | head
```

## 命令怎么学

| 阶段 | 目标 |
| --- | --- |
| 第 1 周 | `ls cd cat grep find tail` 用熟，会用管道 |
| 第 1 个月 | 会写小脚本，会用 `ps`、`ss`、`df`、`du` 排查 |
| 第 3 个月 | 熟悉 `systemctl journalctl`、`ip`、`rsync`、`tar` 组合 |
| 半年以上 | 看 man 手册就能学会新命令，能用 `strace` 看程序在干嘛 |

学新命令的三步：`--help` 看概要 → `man` 看细节 → 在自己的机器上试破坏性小的参数。

::: tip 别忘了 man
`man 5 fstab`（第 5 节是文件格式）、`man 8 mount`（第 8 节是管理命令）、`man systemd.service`。查不到时 `man -k 关键词` 搜所有手册。
:::

## 小结

- 文件操作记住 `ls -lah`、`cp -a`、`rm -rf` 的风险；
- 看日志用 `less` 和 `tail -F`，找文件用 `find`；
- `tar -czf` 打包、`-xzf` 解压，先 `-tzf` 看内容；
- 结束进程先 `SIGTERM` 再 `SIGKILL`；
- `ip` 替代 `ifconfig`，`ss` 替代 `netstat`；
- 真正的能力在组合：`find | xargs`、`awk | sort | uniq`、`tee`；
- 学命令靠 `--help` + `man` + 动手试。

下一章把 Shell 从「敲命令」升级到「写程序」。
