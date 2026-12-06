## 「一切皆文件」到底在说什么

打开文件、磁盘、终端、内核参数，用的都是同一套系统调用：`open` / `read` / `write` / `close`。设备、管道、套接字、`/proc` 里的运行时状态，都以文件描述符交给程序。理解这点，`cat /dev/urandom`、`echo 1 > /proc/...`、`ls -l /proc/$$/fd` 这些写法就不再奇怪。

具体说，`ls -l` 第一列的第一个字符标出了文件类型：

| 首字符 | 类型 | 例子 | 读写它意味着什么 |
| --- | --- | --- | --- |
| `-` | 普通文件 | `/etc/hosts` | 读字节 |
| `d` | 目录 | `/usr/bin` | 读目录项列表 |
| `b` | 块设备 | `/dev/sda` | 按块读写磁盘 |
| `c` | 字符设备 | `/dev/tty0`、`/dev/null` | 逐字符 I/O，跳过缓存 |
| `l` | 符号链接 | `/bin -> usr/bin` | 读到的是目标路径 |
| `s` | socket | `/run/systemd/notify` | 进程间通信端点 |
| `p` | 命名管道 | git 钩子、日志采集常用 | 只能顺序读，写入即被读出 |

```bash title="看文件类型"
ls -l /dev/sda /dev/tty /dev/null /run/systemd/notify
stat -c '%F %n' /etc/hosts /dev/null /proc/cpuinfo
file /bin/ls
```

## FHS：目录为什么长这样

文件系统层次标准（FHS）规定了各目录放什么。脚本、软件包、备份策略都依赖这些约定，发行版不会随意改目录。

| 目录 | 放什么 | 关键点 |
| --- | --- | --- |
| `/` | 根，所有路径的起点 | 挂载后先出现；单独分区时要留足空间 |
| `/bin`、`/sbin` | 符号链接，指向 `/usr/bin`、`/usr/sbin` | usrmerge 之后不再是独立目录 |
| `/usr` | 用户级程序、库、只读数据（`/usr/bin`、`/usr/lib`、`/usr/share`） | 系统最大的一棵子树，可只读挂载 |
| `/etc` | 全机配置文件 | 只放配置，不放二进制；改名方便，删了要重装 |
| `/var` | 会变化的数据：日志、缓存、数据库、邮件队列 | 单独分区最合适，写满不会拖死根分区 |
| `/home` | 用户家目录 | 重装系统时能保留 |
| `/root` | root 的家目录 | 和 `/home` 不同分区，救援模式下也能进 |
| `/tmp` | 临时文件，系统重启时按策略清理 | 有粘滞位，所有用户可写 |
| `/opt` | 第三方独立安装的软件（整包放一个目录） | 手动装的商业软件常用 |
| `/srv` | 本机对外提供的服务数据 | 用得少，nginx 站点常放 `/var/www` |
| `/run` | 本次启动以来的运行时数据（pid、socket） | tmpfs，重启即清空 |
| `/proc` | 内核与进程的虚拟文件系统 | 不占磁盘，写入即调内核参数 |
| `/sys` | 设备、驱动与内核对象（sysfs） | 排查硬件、调节能参数都用它 |
| `/dev` | 设备节点 | systemd 用 devtmpfs 动态创建 |
| `/lib` | 符号链接，指向 `/usr/lib` | 动态链接器的库路径 |

usrmerge 从 Debian 12 / Ubuntu 22.04 起强制：`/bin`、`/sbin`、`/lib` 都变成指向 `/usr` 下同名目录的符号链接。用一条命令确认：

```bash title="确认 usrmerge"
ls -ld /bin /sbin /lib
readlink -f /bin
```

Debian 13、Rocky 10 同样默认 usrmerge。写死 `/bin/bash` 的旧脚本照样能跑；但写 `/lib/modules` 时要知道它实际在 `/usr/lib/modules`。

::: note /proc 与 /sys 不是真的文件
`/proc` 的内容由内核按需生成：`ls -l /proc/cpuinfo` 显示 0 字节，读出来有几十 KB。用 `tee` 写入 `.../ip_forward` 只改运行中的值，重启丢失；永久生效写 `/etc/sysctl.d/` 下的 conf（第 18 章）。
:::

## 挂载：把另一块磁盘接到目录树上

Windows 用盘符（`C:`、`D:`），Linux 用一棵树，所有分区都「挂」在某个目录上。挂载点只是普通目录，挂上后原目录内容被隐藏（不删除）。

```bash title="查看与挂载"
findmnt -T /var
lsblk -f
sudo mount /dev/sdb1 /mnt/data
sudo umount /mnt/data
```

`findmnt -T <路径>` 直接给出该路径所属文件系统、来源设备与挂载选项，比 `mount` 裸输出好用。`umount` 报 `target is busy` 时用 `sudo lsof +D /mnt/data` 找占用进程，硬要卸用 `umount -l`（延迟卸载，有风险）。

`mount --bind` 把一个目录挂到另一个位置，两侧指向同一份数据，常用于把容器、chroot 需要的目录拼进来：

```bash title="bind mount"
sudo mkdir -p /srv/website
sudo mount --bind /home/app/public /srv/website
findmnt /srv/website
sudo umount /srv/website
```

开机自动挂载靠 `/etc/fstab`，六列分别是：设备、挂载点、文件系统类型、挂载选项、dump 备份开关、fsck 检查顺序。

```ini title="/etc/fstab"
# <device>          <mountpoint>  <type>  <options>        <dump> <pass>
UUID=1b2c3d4e-...   /             ext4    defaults          0      1
UUID=5f6a7b8c-...   /boot/efi     vfat    umask=0077        0      1
/swapfile           none          swap    sw                0      0
192.168.1.20:/data  /data         nfs     defaults,_netdev  0      0
```

::: danger fstab 写错会开不了机
设备用 `blkid` 查到的 UUID，别写 `/dev/sdb1`（重启后可能变号）。改完先 `sudo mount -a` 验证，报错立刻改回，否则下次启动卡在 emergency mode。根分区 `pass` 写 1，其他本地盘 0 或 2，网络盘必须 0。
:::

systemd 会把 fstab 每条记录转成 `.mount` 单元；也可以绕过 fstab，直接写 `/etc/systemd/system/data.mount` 再 `systemctl enable --now data.mount`。两条路选一条，别同时维护。

## 硬链接、软链接与 inode

文件由 **inode**（索引节点：权限、属主、大小、时间、数据块位置）和**目录项**（名字到 inode 号的映射）组成。硬链接就是再加一个目录项指向同一 inode，链接数不为零，数据就不释放。

```bash title="ln 与 inode 观察"
echo 'hello' > a.txt
ln a.txt hard.txt
ln -s a.txt soft.txt
ls -li a.txt hard.txt soft.txt
stat -c '%i %h %n' a.txt hard.txt
rm a.txt && cat hard.txt && cat soft.txt
```

最后一条命令里 `hard.txt` 照常输出 `hello`，而 `soft.txt` 报 `No such file or directory`。

| 维度 | 硬链接 | 软链接（符号链接） |
| --- | --- | --- |
| 本质 | 另一个目录项，同一 inode | 一个独立文件，内容是目标路径字符串 |
| inode | 与被链接文件相同 | 自己一个新的 inode |
| 跨分区 | 不允许 | 允许 |
| 指向目录 | 普通用户不允许 | 允许 |
| 源文件删除后 | 仍可用，链接数减一 | 变成断链，报 ENOENT |
| `ls -l` 显示 | 与普通文件一样 | `l` 类型，带 `->` 箭头 |
| 大小 | 与目标相同（`stat` 里一样） | 等于目标路径字符串长度 |

坑在这里：很多脚本用 `-e` 判断软链接「存在」，断链时 `-e` 返回假；要判断链接本身是否存在得用 `-L`。

## inode 与「磁盘没满却写不进去」

inode 存类型与权限、UID / GID、大小、各种时间戳、链接数、数据块指针，**不存文件名**。目录就是一张「名字 → inode 号」的表，文件名只能在目录里找到。

inode 总数在格式化时确定（ext4 默认每 16K 空间一个，可用 `mke2fs -N` 调整）。几十万个小文件会先耗尽 inode：`df -h` 还有空间，写入却报 `No space left on device`。

```bash title="inode 排查"
df -i
df -h /var
find /var -xdev -type f 2>/dev/null | wc -l
stat -c '%i %h %s %n' /etc/hostname
```

处理：删无用小文件，或备份后用 `mkfs.ext4 -N <更大数量>` 重建。XFS 是动态分配 inode 的，不会出现这个问题（但超大目录仍是问题）。

## 文件系统：ext4、XFS、Btrfs

| 特性 | ext4 | XFS |
| --- | --- | --- |
| 默认使用方 | Ubuntu / Debian 根分区 | Rocky / RHEL 10 全系、Ubuntu 服务器数据盘可选 |
| 在线扩容 | 支持（`resize2fs`） | 支持（`xfs_growfs`，只能扩不能缩） |
| 缩容 | 支持（需先卸载） | 不支持 |
| 最大文件 | 16 TiB | 8 EiB |
| 元数据性能 | 一般，海量小文件时目录变慢 | 延迟分配与 B 树索引，大目录、并行写更好 |
| 修复工具 | `e2fsck` | `xfs_repair`（必须卸载） |
| 适用场景 | 根分区、小而多的文件、需要缩容 | 数据库目录、大文件、日志盘、RHEL 系默认 |

Btrfs 一句话：快照、子卷、在线压缩都有，适合桌面与容器存储，但 RAID5/6 不可靠，数据库慎用。

```bash title="建文件系统与检查"
sudo mkfs.ext4 -L data /dev/sdb1
sudo mkfs.xfs  -L data /dev/sdc1
sudo tune2fs -l /dev/sdb1
sudo e2fsck -f -p /dev/sdb1
sudo xfs_check /dev/sdc1
```

`tune2fs -l` 列出 inode 总量与用量、卷标、挂载次数，**不能**用于 XFS。`fsck` 只有一条原则：**先卸载再修**。在线检查读到的是自相矛盾的元数据，可能把能救的数据搞坏。

::: warn 别在生产上随手 fsck -y
`e2fsck -y` 对所有提问自动回答「是」，严重损坏时可能删掉整棵目录树。先只读检查：`sudo e2fsck -n /dev/sdb1`；真要修，先给 LVM 卷打快照。
:::

## 查看磁盘与空间

```bash title="磁盘空间六件套"
df -h
df -hT -x tmpfs -x devtmpfs
du -sh /var/* 2>/dev/null | sort -h | tail -n 5
du -x -d1 / 2>/dev/null | sort -h
lsblk -o NAME,SIZE,FSTYPE,MOUNTPOINTS
blkid
findmnt -t ext4,xfs -o TARGET,SOURCE,FSTYPE,OPTIONS
```

`df` 看文件系统级空间，`du` 累加目录里文件的实际占用，两者常对不上，原因见第 06 章。`-x` 让 `du` 不跨文件系统边界，`du -x -d1 /` 只统计根分区第一层目录。`blkid` 给出的 UUID 正是 fstab 该用的形式。

::: tip du 和 df 对不上时先想三件事
一是已删除仍被打开的文件（`lsof +L1`）；二是 ext4 默认给 root 留 5% 保留块；三是稀疏文件与压缩，用 `du -h --apparent-size` 对比。
:::

## 小结

- 一切皆文件：设备是 `/dev` 下的节点，内核状态是 `/proc` / `/sys` 的虚拟文件，目录和 socket 也参与同一套 `open` / `read` / `write`。
- FHS 是约定不是法律，但 `/etc` 只放配置、`/var` 放可变数据、`/usr` 放只读程序这条线务必遵守。
- usrmerge 之后 `/bin`、`/sbin`、`/lib` 都是指向 `/usr` 下同名目录的符号链接，`ls -ld /bin` 一眼可见。
- 挂载点只是目录；`findmnt -T` 定位文件系统最方便；`/etc/fstab` 用 UUID，改完先 `mount -a` 验证。
- 硬链接共享 inode、不能跨分区、不能指向目录；软链接是独立文件，断链后 `-e` 判断为假。
- 目录是「名字 → inode」的表，inode 数格式时固定，`df -i` 耗尽时会出现「有空闲却写不进」。
- ext4 通用、能缩容；XFS 适合大文件与高并发元数据、只能扩；`fsck` 一定要先卸载。
- `df` 与 `du` 不一致，多半是已删除但被进程持有的文件，或用错了 `-x`。
