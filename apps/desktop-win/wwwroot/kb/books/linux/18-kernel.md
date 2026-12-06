## 从通电到提示符

机器按电源键到出现登录提示符，中间要穿过四道关：固件（UEFI 或 BIOS）、引导加载器（GRUB2）、内核与 initramfs、init 进程（systemd）。绝大多数「开不了机」的问题都能定位到这四道关中的某一关，只是屏幕上的表现往往模棱两可——同样是黑屏，可能是 GRUB 没找到内核，也可能是内核起来了但根文件系统挂不上。

这篇按这条链路走一遍，每一步都说清「谁在做、在哪配置、坏了长什么样」。Ubuntu 24.04 LTS 装的是内核 6.8，Ubuntu 26.04 LTS（Resolute Raccoon）用 7.0 并换上了 Rust 重写的 coreutils 组件；Debian 13 是 6.12，Rocky Linux 10 是 6.12（RHEL 10 系）。长期支持内核 6.18 是 2026 年的最新 longterm。版本差异主要影响模块名和工具名，流程是一致的。

## 启动链路的六个阶段

| 阶段 | 执行者 | 做什么 | 出问题看哪 |
| --- | --- | --- | --- |
| 上电自检 | 主板固件 | 初始化硬件，POST 检查 | 无显示/报警声，查内存、显卡 |
| UEFI / BIOS | 固件 | 按启动顺序找到 EFI 分区上的 `grubx64.efi` | `efibootmgr -v`、固件启动菜单 |
| GRUB2 | `/boot/grub/grub.cfg` | 显示菜单，加载内核与 initramfs | GRUB 菜单、`grub>` 提示符 |
| 内核 | vmlinuz | 解压自身、探测硬件、挂载 initramfs | 内核 panic、`dmesg` |
| initramfs | 临时根文件系统 | 加载磁盘/加密驱动、挂载真正的 `/` | `(initramfs)` 提示符 |
| systemd | PID 1 | 挂载 fstab、并行启动 unit、进入 target | `emergency mode`、`--failed` |

**固件阶段**：UEFI 模式下内核由固件直接执行 EFI 应用；传统 BIOS 模式读 MBR 里的 446 字节引导代码，再链式加载 GRUB。这是为什么「BIOS 装的系统换成 UEFI 启动」会直接失败——两者找引导器的方式根本不同。UEFI 下的启动项存在 NVRAM 里，用 `efibootmgr -v` 能看到顺序和每个条目的实际路径，`efibootmgr -o 0001,0002` 可以调顺序。

**GRUB 阶段**：GRUB 最重要的工作是把 `vmlinuz` 和 `initrd.img` 从 `/boot` 读进内存，并把内核命令行传过去。它自己的配置在 `/boot/grub/grub.cfg`，但这个文件由脚本生成，**不要手改**。

**内核阶段**：内核解压、初始化驱动、挂载 initramfs 作为临时根，然后执行其中的 `/init`。真正的根分区这时还不一定挂得上——尤其根在 LVM、RAID、加密卷或 NVMe 上时，就要靠 initramfs。

**initramfs 阶段**：一个压缩过的内存文件系统，里面装着挂载根分区所需的驱动和工具。它找到 `/` 后执行 `switch_root` 切过去，把控制权交给 systemd。

**systemd 阶段**：读取 fstab 挂载其余文件系统，按依赖并行拉起服务，最终到达 `multi-user.target` 或 `graphical.target`。

## GRUB：配置与内核参数

GRUB 的持久化配置写在 `/etc/default/grub` 和 `/etc/grub.d/` 里，由工具生成 `grub.cfg`。Debian 系的生成命令叫 `update-grub`（是 `grub-mkconfig -o /boot/grub/grub.cfg` 的包装），RHEL 系直接调 `grub2-mkconfig`。

```conf title="/etc/default/grub"
GRUB_DEFAULT=0
GRUB_TIMEOUT=5
GRUB_TIMEOUT_STYLE=menu
GRUB_DISTRIBUTOR=`lsb_release -i -s 2> /dev/null || echo Debian`
GRUB_CMDLINE_LINUX_DEFAULT="quiet splash"
GRUB_CMDLINE_LINUX="console=ttyS0,115200n8"
```

`GRUB_CMDLINE_LINUX_DEFAULT` 是给**默认启动项**的内核参数，`quiet splash` 让开机少输出点东西；`GRUB_CMDLINE_LINUX` 则对所有菜单项生效，放「必须始终带」的项，比如串口控制台 `console=ttyS0,115200n8`。`GRUB_DEFAULT=0` 表示默认选第一项，也可以写 `saved` 配合 `grub-set-default` 记住上次选择。排障时把 `quiet splash` 去掉，内核消息直接打到屏幕上，省去进系统再翻 journal。

```bash title="修改 GRUB 参数并生效"
sudo cp /etc/default/grub /etc/default/grub.bak
sudo vim /etc/default/grub
sudo update-grub                       # Debian / Ubuntu
sudo grub2-mkconfig -o /boot/grub2/grub.cfg   # RHEL / Rocky
grep -n "vmlinuz" /boot/grub/grub.cfg | head
```

RHEL 系的配置文件路径是 `/boot/grub2/grub.cfg`，UEFI 机器上还有一份 `/boot/efi/EFI/rocky/grub.cfg` 作为引导链的第一跳，两处都要更新（`grub2-mkconfig -o` 只写前者，`grub2-install` 会同步后者）。写错的 GRUB 配置会让机器直接起不来，所以改之前先备份，改完用 `grep` 确认生成的 `grub.cfg` 里那一行 `linux` 带上了新参数。

### 启动时按 e 临时改参数

排障时改内核参数的正确方式是进 GRUB 菜单按 `e` 编辑当前启动项，找到以 `linux` 或 `linuxefi` 开头的那一行，在末尾追加参数，`Ctrl+X` 启动。改的是内存里的临时项，**不落盘**，重启即失效——这恰好是你需要的：试出正确参数后，再写进 `/etc/default/grub`。

```text title="GRUB 编辑界面（linux 行示意）"
linux /boot/vmlinuz-6.8.0-45-generic root=UUID=xxxx ro quiet \
  splash rd.debug systemd.unit=rescue.target
initrd /boot/initrd.img-6.8.0-45-generic
```

注意行尾的 `\` 是显示折行，实际是一行。`rd.debug`、`rd.shell` 让 initramfs 阶段打开调试并在失败时给 shell；`systemd.unit=rescue.target` 直接进救援模式；`single` 是老写法，在新 systemd 上仍可识别为 `rescue.target`。

`grub-install` 只在「重装/修复 GRUB 本身」时用，日常改参数不需要它。重装引导器要指定设备，UEFI 和 BIOS 写法不同：

```bash title="重装 GRUB 引导器"
sudo grub-install /dev/sda                 # BIOS 模式，写磁盘 MBR
sudo grub-install --target=x86_64-efi \
  --efi-directory=/boot/efi --bootloader-id=ubuntu   # UEFI 模式
sudo update-grub
```

::: danger 别对分区设备执行 grub-install
`grub-install /dev/sda1` 是错误用法：BIOS 模式必须写到整块盘，UEFI 模式要通过 `--efi-directory` 指定 ESP 挂载点。永远对**整块盘**或 ESP 目录操作，不要对普通分区执行。
:::

## initramfs：为什么改完驱动要重建

initramfs 是个精简到极致的临时系统，它必须包含：能读根分区的存储驱动（NVMe、AHCI、virtio_blk）、文件系统模块（ext4/xfs/btrfs）、LVM/RAID/加密所需的组件（`lvm2`、`mdadm`、`cryptsetup`），以及识别 UUID 的工具。缺了任何一个，内核起得来但挂不上根，屏幕停在 `(initramfs)`。

什么时候必须重建：改了 fstab 里根分区的 UUID、新建或删除 LVM/RAID 后改变了根所在卷、改了加密卷、更新了内核包、修改了 `/etc/mdadm/mdadm.conf`、在 RHEL 系改了 `dracut.conf`。

```bash title="重建 initramfs"
sudo update-initramfs -u             # Debian 系，更新当前内核
sudo update-initramfs -u -k all      # 所有已装内核
sudo lsinitramfs /boot/initrd.img-$(uname -r) | grep lvm
```

```bash title="RHEL 系用 dracut"
sudo dracut -f                       # 重建当前内核
sudo dracut -f --regenerate-all
sudo lsinitrd /boot/initramfs-$(uname -r).img | grep -E "lvm|nvme"
```

`lsinitramfs`（Debian 系）和 `lsinitrd`（RHEL 系）就是用来「确认驱动到底在不在里面」的。排查「新装了一块 LVM 盘但开机挂不上」时，这比反复重启快得多。RHEL 10 默认 `hostonly` 配置，换了机器搬移磁盘可能出现驱动不全，这时要用 `dracut --no-hostonly` 生成通用 initramfs。

根在软 RAID 上还要多一步：先让新阵列进 `mdadm.conf`，再重建 initramfs，否则 initramfs 里没有组装这个阵列所需的信息。加密根同理，`cryptsetup` 和 `/etc/crypttab` 要一起确认。

```bash title="根在软 RAID/加密卷上时的顺序"
sudo mdadm --detail --scan | sudo tee /etc/mdadm/mdadm.conf
sudo update-initramfs -u -k all
sudo lsinitramfs /boot/initrd.img-$(uname -r) | grep mdadm
sudo cat /etc/crypttab
```

::: tip 内核参数 rd.* 是 initramfs 阶段的调试开关
`rd.debug` 打调试日志，`rd.shell` 失败时进 shell，`rd.break` 在 switch_root 前暂停。用 `rd.break` 进 shell 后 `mount -o remount,rw /sysroot` 就能排查根分区挂载问题，不必重装系统。
:::

## 内核模块

内核把功能按需编译成模块，运行时才加载。`lsmod` 看当前加载的，`modinfo` 看模块信息，`modprobe` 加载/卸载。

```bash title="模块的查看与加载"
lsmod | head -n 20
lsmod | grep nvme
modinfo nvme                      # 路径、参数、依赖、许可
sudo modprobe vfio-pci            # 加载模块及依赖
sudo modprobe -r vfio-pci         # 卸载（有引用时失败）
modprobe -n -v vfio-pci           # 只演练不执行
```

用 `modprobe` 而不是 `insmod`：前者会读 `/lib/modules/$(uname -r)/modules.dep` 自动处理依赖。卸载报 `Module ... is in use` 说明有设备或进程引用它，用 `sudo fuser -v` 或 `sudo lsof | grep` 找出使用者。

开机自动加载模块写 `/etc/modules-load.d/`，一文件一模块名；给模块传参数或禁用模块写 `/etc/modprobe.d/`。

```conf title="/etc/modules-load.d/vfio.conf"
vfio
vfio_iommu_type1
vfio_pci
```

```conf title="/etc/modprobe.d/blacklist.conf"
blacklist i2c_hid_acpi
options nf_conntrack hashsize=1048576
```

第一行禁用触控板驱动（笔记本/服务器场景举例），第二行给 conntrack 模块传参数。`blacklist` 只是「不自动加载」，并不能阻止别人手动 `modprobe`，要彻底禁止配 `install xxx /bin/false`。改完 `/etc/modprobe.d/` 要 `sudo update-initramfs -u`（Debian 系）或 `sudo dracut -f`（RHEL 系），否则 initramfs 里用的还是旧配置。

::: note 模块参数与 sysctl 不是一回事
`modules-load.d` / `modprobe.d` 管的是「加载哪个模块、模块怎么配」；`/etc/sysctl.d/` 管的是「运行时内核参数」。很多调优项是双份的（比如 conntrack 表大小先是模块参数 `hashsize`，然后是 `net.netfilter.nf_conntrack_max`），分开放不是设计失误。
:::

## 内核参数：sysctl

`sysctl` 管的是运行时可调的内核参数，写在 `/etc/sysctl.d/*.conf`，按文件名顺序生效（数字越大越靠后，所以约定用 `99-` 开头）。

```conf title="/etc/sysctl.d/99-tuning.conf"
# 文件句柄总上限
fs.file-max = 2097152
# 每个进程可打开的句柄数上限
fs.nr_open = 1048576
# 全连接队列上限，高并发服务必备
net.core.somaxconn = 4096
# 半连接队列上限
net.ipv4.tcp_max_syn_backlog = 8192
# 允许复用 TIME_WAIT 发起新连接（出站场景）
net.ipv4.tcp_tw_reuse = 1
# 更倾向保留内存，减少 swap
vm.swappiness = 10
# 减少脏页堆积，降低突发写造成的 I/O 抖动
vm.dirty_ratio = 10
vm.dirty_background_ratio = 5
```

```bash title="应用与查看 sysctl"
sudo sysctl -p /etc/sysctl.d/99-tuning.conf
sysctl net.core.somaxconn
sysctl -a | grep -E "tcp_tw|somaxconn"
```

`sysctl -p` 不带参数时读 `/etc/sysctl.conf`，带文件名时只读那个文件——`/etc/sysctl.d/` 里的文件则要 `sysctl --system` 才会全部加载。`tcp_tw_reuse` 只作用于**出站**连接，对接受大量短连接的服务器帮助有限，别把它当万能药。`fs.file-max` 是所有进程共享的上限，单个服务打不开文件更常见的原因是 systemd 的 `LimitNOFILE` 或 `ulimit -n` 太小。`vm.swappiness` 与第 11 章的 swap 配置是配套的。

有些参数改不动，`sysctl -p` 会报 `Operation not permitted` 或 `Read-only file system`，那是内核编译期就写死的，不是权限问题。改完用 `sysctl -n` 复读一次确认生效，别只看命令没报错就以为成了。

## 升级与保留内核

内核升级是常规操作，但**升级后起不来**是运维事故里很典型的一类。稳妥做法是保留至少一个旧内核可回退，并在重启前确认新内核条目确实进了 GRUB。

```bash title="查看与安装内核"
uname -r                            # 当前运行的内核
dpkg -l 'linux-image-*' | grep ^ii  # Debian 系已装内核
rpm -qa 'kernel*' | sort            # RHEL 系已装内核
ls -lh /boot/vmlinuz-*              # 对照 /boot 里有哪些
```

```bash title="安装指定版本内核"
sudo apt install linux-image-6.8.0-45-generic
sudo apt install linux-generic-hwe-24.04   # 硬件支持内核
sudo dnf install kernel-6.12.0-55.el10
sudo grubby --default-kernel               # RHEL 系查默认内核
```

`uname -r` 和 `ls /boot/vmlinuz-*` 对照是最快的「装了什么、正在跑什么」检查。升级后 `uname -r` 没变说明还没重启；重启后进的是旧内核，多半是默认项没指向新内核。Ubuntu 在 `/boot` 只保留有限数量的旧内核，`/boot` 只有 512MB 时极易被内核包撑满，导致下次升级失败——`sudo apt autoremove` 清掉不用的旧内核即可。

RHEL 10 / Rocky 10 的 `dnf update kernel` 会连带装对应的 `kernel-modules`、`kernel-core`，`installonly_limit`（默认 3）控制保留几套，可在 `/etc/dnf/dnf.conf` 里改。`grubby --set-default` 可以直接切换默认启动内核，比重跑 `grub2-mkconfig` 精准。

::: warn 新内核跑不起来时怎么回退
`/boot` 空间不够、initramfs 生成失败、驱动模块在新内核里没加载成功，都会表现为重启后停在某个阶段。做法：GRUB 菜单选「Advanced options」里的旧内核进入，然后 `sudo apt install --reinstall linux-image-<新版本>` 重装，或者直接 `sudo apt remove linux-image-<新版本>` 删掉。别在起不来的状态下 `autoremove`，那会连能用的旧内核一起清掉。
:::

## 启动故障对照表

| 现象 | 卡在哪一步 | 排查方向 | 处理 |
| --- | --- | --- | --- |
| 直接进 `grub>` 或 `grub rescue>` | GRUB 找不到配置或模块 | `ls` 看分区，`set root=(hd0,gpt2)` | live USB 挂载后 `grub-install` |
| 菜单里没有新内核 | `grub.cfg` 未更新 | `grep vmlinuz /boot/grub/grub.cfg` | `update-grub` 后重查 |
| `dracut-initqueue timeout` | initramfs 缺驱动或 UUID 变了 | 加 `rd.debug rd.shell` 看日志 | 重建 initramfs，核对 UUID |
| `Failed to mount /etc/fstab` | fstab 有无法挂载的项 | `systemctl --failed`、`findmnt` | 注释错误行，`mount -a` 验证 |
| 根文件系统只读 | 文件系统错误或 fstab 里 ro | `dmesg` 里 ext4/xfs 报错 | `mount -o remount,rw /` 后 fsck |
| `Welcome to emergency mode!` | 关键 mount 失败 | `journalctl -xb` | 按提示修 fstab 或磁盘 |
| `Kernel panic - not syncing` | 内核或根挂载失败 | 屏幕上的 trace | 换旧内核进入再修 |

```bash title="启动故障三件套"
sudo systemctl --failed
sudo journalctl -xb --no-pager | grep -iE "fail|error" | tail -n 40
sudo findmnt --verify --verbose
lsblk -f && sudo blkid
```

`findmnt --verify` 是检查 fstab 是否合法的利器（systemd 230+ 提供），不用等重启就能发现问题。`journalctl -xb` 的 `-x` 会带上修复建议。如果已经进了 emergency mode 且 `/` 是只读的，第一条永远是 `mount -o remount,rw /`。

::: key 排障的铁律：一次只改一个变量
GRUB 里按 `e` 临时加参数试验，成功后再写进 `/etc/default/grub`；emergency mode 里先注释掉 fstab 的可疑行再重启。每次只改一处，改完记下改了什么——否则下次重启变成下一轮猜谜。
:::

## 小结

- 启动链路是 固件 → GRUB2 → 内核 + initramfs → systemd，定位故障先判断卡在哪一段。
- `/boot/grub/grub.cfg` 是生成物，改配置去 `/etc/default/grub`，然后 `update-grub` 或 `grub2-mkconfig`。
- 内核参数分 `GRUB_CMDLINE_LINUX_DEFAULT`（默认项）与 `GRUB_CMDLINE_LINUX`（全部项），临时调试在 GRUB 菜单按 `e`。
- 根分区在 LVM、RAID、加密上时，initramfs 缺一个驱动就起不来；改完相关配置要 `update-initramfs -u` 或 `dracut -f`。
- 模块用 `modprobe` 管理，开机加载写 `/etc/modules-load.d/`，禁用写 `/etc/modprobe.d/`，blacklist 不等于禁止。
- 运行时参数写 `/etc/sysctl.d/99-*.conf`，`sysctl -p` 或 `sysctl --system` 生效，改完复读确认。
- 升级内核要保留旧内核可回退，`uname -r` 与 `ls /boot/vmlinuz-*` 对照，`/boot` 太小是关键隐患。
- 启动故障按对照表定位：GRUB 层重装引导器，initramfs 层重建镜像，systemd 层修 fstab 与 `--failed`。
