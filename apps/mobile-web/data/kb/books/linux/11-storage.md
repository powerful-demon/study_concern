## 先认清设备名

Linux 里磁盘是 `/dev` 下的块设备文件，命名规则决定了你怎么找到它。

| 路径 | 含义 |
| --- | --- |
| `/dev/sda` | 第一块 SATA/SCSI/USB 盘 |
| `/dev/sdb`、`/dev/sdc` | 第二、第三块 |
| `/dev/sda1` | `sda` 的第一个分区 |
| `/dev/vda` | KVM 的 virtio 块设备 |
| `/dev/vdb` | 云盘挂的第二块盘，常见于阿里云/腾讯云 |
| `/dev/nvme0n1` | 第一块 NVMe SSD（控制器 0，命名空间 1） |
| `/dev/nvme0n1p1` | NVMe 盘的第 1 个分区，注意多了个 `p` |

`sda1` 和 `nvme0n1p1` 的差别不是玄学：NVMe 设备名里本身带数字，所以必须用 `p` 分隔分区号，否则 `nvme0n11` 无法解析。数字还会随设备增长，第二块 NVMe 是 `nvme0n2`，挂到另一个控制器则变成 `nvme1n1`——这是「设备名不固定」最典型的例子，也是必须用 UUID 的理由。

```bash title="识别磁盘与分区"
lsblk -f                       # 设备、文件系统、UUID、挂载点
lsblk -o NAME,SIZE,TYPE,FSTYPE,MOUNTPOINT,UUID
sudo fdisk -l                  # 分区表详情
sudo blkid                      # 各分区的 UUID 和文件系统
sudo df -hT                    # 已挂载文件系统与使用率
sudo parted -l                 # 分区表类型（gpt/mbr）
```

`lsblk -f` 是日常最有用的一条：一次看清设备、文件系统、UUID、挂载点。输出里 `MOUNTPOINT` 为空说明这块盘还没用上——云盘加完发现「没生效」，先看这里。

## 分区：GPT 与 MBR

现代系统用 GPT。MBR（主引导记录）是 1980 年代的遗产，4 个主分区、2TB 上限、靠 512 字节里的引导代码；GPT（GUID 分区表）支持 128 个分区、理论上 9.4 ZiB、每个分区有独立 GUID，并在磁盘末尾留一份备份表。UEFI 固件只认 GPT（CSM 兼容模式下可读 MBR）。

| 维度 | MBR | GPT |
| --- | --- | --- |
| 引导方式 | 传统 BIOS | UEFI（推荐）或 BIOS+GPT |
| 最大磁盘 | 2 TiB | 9.4 ZiB（理论） |
| 分区数 | 4 个主分区 | 128 个（Linux 默认） |
| 分区标识 | 无，靠分区号 | 每分区有独立 GUID |
| 表损坏恢复 | 难 | 磁盘末尾有备份表 |
| 适用 | 老机器、老 U 盘 | 新装系统一律 GPT |

```bash title="用 fdisk 创建 GPT 分区"
sudo fdisk /dev/vdb        # g 建 GPT，n 建分区，w 写入
sudo partx -u /dev/vdb     # 通知内核重读分区表
sudo partprobe /dev/vdb
lsblk /dev/vdb
```

进入交互界面后依次敲：`g` 新建 GPT 分区表，`n` 新建分区（起止扇区回车用默认值），`p` 预览，`w` 写入并退出。`fdisk` 对 GPT 是首选，交互式、能预览。`gdisk` 是 GPT 专用工具，命令风格一样（`n`、`p`、`w`），差别是它对分区类型 GUID 更讲究。写完必须通知内核重读分区表，否则 `/dev/vdb1` 这个路径还不存在。

```bash title="parted 一条命令分区并格式化"
sudo parted -s /dev/vdb mklabel gpt
sudo parted -s /dev/vdb mkpart primary ext4 0% 100%
sudo partprobe /dev/vdb
sudo mkfs.ext4 -L data /dev/vdb1
```

`parted` 适合脚本。没有 `partprobe` / `partx -u` 这一步，`mkfs` 会对不存在的分区路径报 `No such file`。**改分区表会让内核里的旧分区号失效**，务必确认这块盘没被挂载、没在 RAID 或 LVM 里。

::: warn 写分区表之前多做一步
`lsblk -f` 确认目标盘上没有 `LVM2_member`、`linux_raid_member`、`crypto_LUKS` 这些标记，有的话说明它属于卷组、RAID 或加密容器。直接分区会把上层结构拆掉，丢掉的不只是这块盘的数据。
:::

## 文件系统与挂载

ext4 稳定、成熟、支持在线扩容和缩容（缩容要卸载），是 Ubuntu 的默认；XFS 在大文件和高并发写上有优势，Rocky / RHEL 默认，支持在线扩容但**不支持缩容**。选择依据不是「谁新」，而是团队是否需要缩容、备份工具是否支持。

```bash title="创建与挂载文件系统"
sudo mkfs.ext4 -L data /dev/vdb1
sudo mkfs.xfs -L data /dev/vdb1        # XFS，已有签名时加 -f
sudo mkdir -p /data
sudo mount /dev/vdb1 /data
sudo mount -o remount,rw /data
sudo findmnt /data
```

`mount` 选项平时用得最多的是这几个：`defaults` 是 `rw,suid,dev,exec,auto,nouser,async` 的组合，`noatime` 减少写放大，`discard` 让 SSD 立即 trim（也可以交给 `fstrim.timer` 定期做），`nofail` 表示设备不存在也不要卡住开机，`x-systemd.automount` 做按需挂载。`mount -t` 一般不用写，`blkid` 认得出的文件系统 `mount` 自己就认得。

### fstab：六列与 UUID

`/etc/fstab` 决定开机自动挂载。六列依次是：设备、挂载点、文件系统类型、挂载选项、dump 位（几乎总是 0）、fsck 顺序（根填 1，其他填 2，不检查填 0）。

```conf title="/etc/fstab"
# <device>          <mount>  <type> <options>          <dump> <pass>
UUID=8f3a1c02-...   /        ext4   errors=remount-ro  0      1
UUID=a1b2c3d4-...   /boot    ext4   defaults           0      2
UUID=b2c3d4e5-...   /data    ext4   defaults,noatime   0      2
UUID=c3d4e5f6-...   none     swap   sw                 0      0
/swap.img           none     swap   sw                 0      0
```

设备列用 `UUID=` 而不是 `/dev/sdb1`：设备名随插拔顺序、云盘挂载顺序变化，UUID 是文件系统创建时生成的，不会变。查 UUID 用 `lsblk -f` 或 `sudo blkid`。`errors=remount-ro` 的意思是「出错了就把文件系统重挂成只读」，比带错往外写更安全，根文件系统用这一项配合后台 journal 恢复。

```bash title="改完 fstab 的验证姿势"
sudo systemctl daemon-reload          # 生成新的 mount unit
sudo mount -a                         # 立即挂载所有 fstab 项
sudo systemctl restart data.mount     # 或单独重启某个 mount
sudo findmnt --verify --verbose       # 检查语法与可挂载性
```

`mount -a` 出任何错都**不要重启**——那正是开机失败的直接原因。systemd 会把 fstab 里每一项转换成一个 `xxx.mount` unit，所以新增挂载项后必须 `daemon-reload` 才会生成对应的 unit。

::: danger fstab 写错导致起不来怎么救
现象是开机卡在 `A start job is running for /data (1min 30s)` 然后进 emergency mode。处理顺序：登录 root → `mount -o remount,rw /` → `vim /etc/fstab` 把出错那行开头加 `#` 注释掉 → 保存 → `systemctl daemon-reload` → 确认后 `systemctl reboot`。修完先 `mount -a` 验证。根都挂不上时用 `emergency.target` 启动。
:::

## LVM：把容量变成可调项

LVM（逻辑卷管理）在磁盘和文件系统之间加了一层，把「分区多大」从创建时的一次性决定变成随时可调的参数。云盘扩容、给根分区腾空间、把多块盘合成一个大目录，都靠它。

| 概念 | 物理实体 | 说明 |
| --- | --- | --- |
| PV（物理卷） | 分区或整块盘 | `pvcreate /dev/vdb`，最底层 |
| VG（卷组） | 一组 PV | 容量池，`vgcreate vg0 /dev/vdb /dev/vdc` |
| LV（逻辑卷） | 从 VG 切出的虚拟分区 | `lvcreate -L 20G -n data vg0` |

```bash title="从空盘到可挂载逻辑卷"
sudo pvcreate /dev/vdb /dev/vdc
sudo vgcreate vg0 /dev/vdb /dev/vdc
sudo lvcreate -L 20G -n data vg0
sudo mkfs.ext4 /dev/vg0/data
sudo mount /dev/vg0/data /data
sudo lvdisplay /dev/vg0/data
```

设备路径是 `/dev/vg0/data`，同时有 `/dev/mapper/vg0-data` 这个别名，两者等价。`lvcreate -l 100%FREE -n data vg0` 用百分比分配剩余空间，比写死 GiB 数更灵活。

### 在线扩容

扩容是 LVM 真正的卖点，全程不停机。**`-r` 是必须带的参数**，它让 `lvextend` 扩容后自动调用 `resize2fs` / `xfs_growfs` 扩文件系统；不带 `-r` 就只扩了逻辑卷，`df` 不会变。

```bash title="在线扩容 LVM 逻辑卷"
sudo lvextend -r -L +10G /dev/vg0/data
sudo lvextend -r -l +100%FREE /dev/vg0/data
df -h /data
```

卷组本身没空间了，先给 VG 加一块新盘再扩 LV：

```bash title="扩展卷组后再扩容逻辑卷"
sudo pvcreate /dev/vdd
sudo vgextend vg0 /dev/vdd
sudo lvextend -r -l +100%FREE /dev/vg0/data
sudo pvs && sudo vgs && sudo lvs
```

XFS 只能扩不能缩，缩容必须备份、重建、恢复；ext4 能缩但必须先 `umount`。这一点在规划时就该考虑清楚。`lvs`、`vgs`、`pvs` 三条命令是三个层次的概览，比 `lvdisplay` 的冗长输出更适合日常看。

::: key LVM 值得用的三个真实理由
第一，云盘扩容后不用停机重建分区；第二，多块盘能拼成一个逻辑卷，避免「/data 满了但另一块盘空着」；第三，`pvmove` 能在不停机的情况下把数据从一块快坏的盘迁走。代价是多了几层抽象，`lsblk` 里结构变复杂，排障时得会读 LV/VG/PV 三层。
:::

## RAID：用 mdadm 做软 RAID

RAID 是用多块盘的冗余换可用性。软 RAID 由内核 `md` 驱动实现，`mdadm` 是标准工具。硬件 RAID 卡和云厂商的「云盘冗余」属于另一层，系统里看到的只是普通块设备。

| 级别 | 最少盘数 | 可用容量 | 冗余 | 读写性能 | 典型场景 |
| --- | --- | --- | --- | --- | --- |
| RAID 0 | 2 | 100% | 无 | 读快写快 | 临时数据、缓存 |
| RAID 1 | 2 | 50% | 单盘 | 读快写一样 | 系统盘、小数据 |
| RAID 5 | 3 | (n-1) 盘 | 单盘 | 读快写慢 | 归档、大文件 |
| RAID 10 | 4 | 50% | 每组单盘 | 都很快 | 数据库、虚拟机盘 |

RAID 5 的「写慢」不只是性能问题：一块 16TB 盘重建要好几个小时，期间第二块盘出错的概率不低，写入放大还会拖慢数据库。生产环境更推荐 RAID 10——性能好、重建快；成本敏感的大容量存储考虑 RAID 6。

```bash title="创建 RAID 1 并记录配置"
sudo mdadm --create /dev/md0 --level=1 --raid-devices=2 \
  /dev/vdc /dev/vdd
sudo mkfs.ext4 /dev/md0
sudo mdadm --detail --scan | sudo tee -a /etc/mdadm/mdadm.conf
sudo update-initramfs -u
cat /proc/mdstat
```

`mdadm.conf` 决定开机时能否自动组装阵列，改完必须 `update-initramfs -u`（Debian 系）或 `dracut -f`（RHEL 系），否则新阵列在 initramfs 里可能组装不起来。`/proc/mdstat` 是最快看状态的地方，`_` 代表正在同步。

### 坏盘替换

```bash title="替换 RAID 1 中的故障盘"
cat /proc/mdstat                        # 确认 degraded
sudo mdadm /dev/md0 --fail /dev/vdc     # 标记故障盘
sudo mdadm /dev/md0 --remove /dev/vdc   # 从阵列移除
lsblk                                   # 确认新盘的真实设备名
sudo mdadm /dev/md0 --add /dev/vdc      # 加入，自动重建
watch -n 5 cat /proc/mdstat             # 盯着重建进度
```

物理换盘后新盘的设备名可能不是 `/dev/vdc`，按 `lsblk` 的实际结果填。重建期间不要做重负载操作，进度在 `/proc/mdstat` 的 `[==>...]` 和 `recovery =` 里：`[2/1]` 表示 2 块盘里 1 块在线，`(F)` 标的是故障盘，`[>....]` 是最新的重建百分比。若重建的是根分区所在阵列，重启前务必确认 `mdadm.conf` 已包含新阵列，并且 initramfs 已重建。

## swap：什么时候该有，什么时候不该

swap 的作用是「内存不够时把冷页换出去」，让进程不至于立刻被 OOM killer 杀。现代服务器上它不该承载热数据，但完全关掉会在内存突刺时直接杀进程。

```bash title="用 swapfile 增加 swap"
sudo fallocate -l 2G /swapfile
sudo chmod 600 /swapfile
sudo mkswap /swapfile
sudo swapon /swapfile
swapon -s && free -h
```

swapfile 比 swap 分区灵活，但放在 XFS 上时 `fallocate` 出来的文件不能直接用作 swap，必须让文件块实际分配，否则 `swapon` 报 `Invalid argument`。这时用 `dd` 创建：

```bash title="XFS 上用 dd 创建 swapfile"
sudo dd if=/dev/zero of=/swapfile bs=1M count=2048 status=progress
sudo chmod 600 /swapfile && sudo mkswap /swapfile && sudo swapon /swapfile
```

写完别忘了在 `/etc/fstab` 追加一行 `/swapfile none swap sw 0 0`，否则重启就没了。

`vm.swappiness` 控制内核多愿意把匿名页换出去，范围 0–200，默认 60。数据库服务器常调低到 `1`–`10`（尽量用内存），普通服务器保持默认即可。设为 `0` 不等于禁用 swap，只是「除非真的没内存否则不换出」。这个参数的永久配置见第 18 章的 sysctl。

::: note zram 与 zswap 是更现代的选择
内存小的机器（比如 2G 的云主机）用 zram 做压缩内存交换，比磁盘 swap 快一个数量级；Ubuntu 桌面默认就开着 `systemd-zram-setup`。服务器上用不用看场景，但知道它存在能省掉不少扩容。
:::

## df 和 du 对不上怎么办

这是最经典的「空间去哪了」问题。`df` 报 `/` 用了 95%，`du -shx /*` 加起来只有 60%，差的那 35% 不是你算错了，而是两种统计口径不同。

```bash title="排查磁盘空间"
sudo df -h && sudo df -i
sudo du -xsh /var/* | sort -h | tail -n 10
sudo du -xh --max-depth=1 / | sort -h
sudo lsof +L1                      # 已删但仍被占用的文件
sudo find / -xdev -type f -size +1G -exec ls -lh {} \;
```

**原因一：被删除但仍被占用的文件。** 进程打开着文件，有人 `rm` 掉了，目录项没了但 inode 和磁盘块还在，直到进程关闭句柄才释放。`lsof +L1` 直接列出这些文件。`du` 看不到它们（目录里没有），`df` 算得到。修复方式：重启对应进程，或对日志用 `> /var/log/app.log` 截断而不是 `rm`。

**原因二：挂载点覆盖。** 目录 `/data` 上又挂了一块盘，原来 `/data` 里的内容被盖住，`df /data` 统计的是新盘。`du -x` 限制在同一文件系统内统计，跨挂载点会跳过——`-x` 就是为此存在。反过来，要找「藏起来的空间」先 `sudo umount /data` 看看下面有什么。

**原因三：inode 耗尽。** 小文件太多，`df -h` 显示空间还有，但 `df -i` 的 `IUse%` 是 100%，此时创建任何文件都报 `No space left on device`。`sudo du --inodes -xsh /var/spool/* | sort -h | tail` 能定位到是哪个目录塞了几百万个小文件。

`ncdu` 是排查时的效率工具：`ncdu -x /var` 进交互界面，方向键导航、`d` 删除、`n` 按名字排序、`g` 显示百分比。装一次就能省下几十条 `du | sort` 的时间。容器环境里磁盘爆满时，往往还得看 `/var/lib/docker` 与 `journalctl --disk-usage` 这两个大户，前者可以用 `docker system prune` 清理不用的镜像和停止的容器。

```bash title="常见空间大户清理"
sudo journalctl --vacuum-size=500M
sudo apt clean
sudo du -sh /var/log/* | sort -h | tail
sudo find /var/log -type f -name "*.gz" -mtime +30 -delete
```

::: tip 监控阈值比事后抢救划算
在 80% 使用率时就告警，比 100% 时通宵救火划算得多。`df` 和 `df -i` 都要监控，两个阈值都别省——一个脚本足以避免绝大多数「磁盘满导致服务挂掉」的故障。
:::

## 小结

- NVMe 盘的分区名多一个 `p`（`nvme0n1p1`），云盘和 USB 盘设备名会变，fstab 一律用 `UUID=`。
- 新装系统一律 GPT：UEFI 要求它，128 个分区、9.4 ZiB、末尾有备份表。
- ext4 能缩能扩，XFS 只能扩；选型时先问要不要缩容。
- 改完 fstab 用 `mount -a` 和 `findmnt --verify` 验证再重启；出问题进 emergency mode 后 remount 读写再注释错误行。
- LVM 三层 PV/VG/LV，在线扩容必须 `lvextend -r`，否则文件系统不会跟着变大。
- 生产 RAID 优先 RAID 10；RAID 5 大容量盘重建风险高；换盘后要重建 `mdadm.conf` 并更新 initramfs。
- swapfile 在 XFS 上不能用 `fallocate`，要 `dd`；`vm.swappiness` 按内存压力调。
- `df` 与 `du` 对不上先查 `lsof +L1`、挂载点覆盖和 `df -i`，日常用 `du -x` 和 `ncdu`。
