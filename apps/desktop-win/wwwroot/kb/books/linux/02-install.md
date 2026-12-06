## 先选一台能折腾的机器

最怕两件事：没机器可练，或者练的时候把生产服务器搞坏。正确的顺序是先弄一台「坏了也不心疼」的环境，把命令、权限、systemd、网络配置都跑一遍，再碰真机器。

从四种上手方式里选一种，把系统装好，再按首次登录清单把它变成一台能长期使用的开发 / 运维机。版本基准是 **Ubuntu 24.04 LTS**（Noble Numbat，内核 6.8）和 **Ubuntu 26.04 LTS**（Resolute Raccoon，2026 年 4 月发布，默认 Wayland + GNOME 50 + 内核 7.0）。Debian 13（trixie，内核 6.12）和 Rocky Linux 10（RHEL 10 系，内核 6.12）的命令差异会单独标注。

## 四种上手方式

| 方式 | 适合谁 | 优点 | 坑在这里 | 典型成本 |
| --- | --- | --- | --- | --- |
| 云服务器 | 新手首选 | 一台上线即用的干净远端机器，学 SSH 天然顺手 | 忘了安全组放行端口就连不上；欠费会回收 | 轻量 2C4G 约 30–60 元/月 |
| 虚拟机 | 想练分区、GRUB、快照回滚 | 可做快照，装坏了 10 秒回滚，能模拟多台机器 | 需要宿主机内存 ≥ 8G，桥接网络配错会没网 | 免费（VirtualBox / VMware Workstation Pro 免费 / UTM） |
| WSL2 | Windows 用户日常开发 | 启动快、和 VS Code 集成好、能和 Windows 互访文件 | 本机文件在 `/mnt/c` 上极慢，权限位不全生效 | 免费 |
| Docker 容器 | 临时试命令、跑一次性环境 | 秒级启动，用完即删 | 没有 systemd、没有开机流程，不适合学系统管理 | 免费 |

### 云服务器

买完机器后，厂商给你的是 IP、root 密码（或密钥）。第一件事不是装软件，而是确认安全组（防火墙）放行了 22 端口，否则 `ssh` 会卡在 `Connection timed out`。登录后立刻走后面「首次登录清单」。

```bash title="从本机登录云服务器"
ssh root@203.0.113.10
```

### 虚拟机

用 VirtualBox、VMware Workstation Pro 或 macOS 的 UTM 建一台虚拟机：2 vCPU、4G 内存、40G 磁盘、UEFI 固件，挂 Ubuntu 24.04 / 26.04 的 ISO。安装前打个快照，之后每次「改 GRUB」「调分区」前再打一个。桥接模式虚拟机拿局域网 IP，NAT 模式要配端口转发才能从外部访问。

### WSL2

Windows 用户首选。打开 PowerShell（管理员），一条命令装完并重启：

```bash title="Windows PowerShell"
wsl --install -d Ubuntu
```

装好后默认不带 systemd，`systemctl` 会报 `System has not been booted with systemd`。启用方式是修改发行版内部的 `/etc/wsl.conf`：

```ini title="/etc/wsl.conf（WSL 内部）"
[boot]
systemd=true
```

改完回到 PowerShell 执行 `wsl --shutdown`，等几秒重新打开发行版。验证：

```bash title="WSL 内"
ps -p 1 -o comm=
```

输出 `systemd` 就对了。但 WSL2 里 `systemctl` 只是「能用」而不是「都正常」：依赖硬件时钟、网络栈开机顺序的单元经常失败，别在 WSL 里练开机自启。跨系统路径：Windows 的 `C:\` 在 WSL 里是 `/mnt/c`，WSL 家目录在 Windows 里是 `\\wsl.localhost\Ubuntu\home\<user>`。坑在这里：在 `/mnt/c` 下跑 `git`、`npm`、编译会慢一个数量级，因为每个文件操作都要跨 9P 协议；代码放 Linux 侧，用 VS Code 的 Remote-WSL 打开。另外 `/mnt/c` 上 `chmod` 基本无效，学习权限时要在家目录 `/home/<user>` 下做。

::: warn WSL 的 systemd 与网络
WSL2 是轻量虚拟机，`systemd` 默认关闭，`ufw` 在 WSL 里也不控制 Windows 主机端口。想让 Windows 访问 WSL 里的服务用 `localhost` 即可；反过来用 `cat /etc/resolv.conf` 拿到的宿主机 IP。不要在 WSL 里练「开机自启」和「GRUB」——这两块它没有。
:::

### Docker 容器

临时试命令最快：`docker run -it --rm ubuntu:24.04 bash`，退出即销毁。但它没有 init、没有 systemd、没有内核参数可调，只能学命令和文件系统，学不了服务管理和启动流程。

## 怎么把系统弄进硬盘

装 Ubuntu / Debian 时有「手动分区」一页。现代发行版默认用 GPT 分区表 + UEFI 启动，需要 EFI 系统分区（ESP）。服务器镜像一般预先规划好分区，桌面镜像默认「整盘一个 `/` + ESP」。下面是服务器 / 学习机的典型方案：

| 挂载点 | 大小 | 文件系统 | 说明 |
| --- | --- | --- | --- |
| `/boot/efi` | 512M | vfat | UEFI 必需，引导器从这里启动 |
| `/boot` | 1G | ext4 | 内核与 initramfs，LVM 时放 LVM 之外 |
| swap | 4G | swap | 内存 ≤ 8G 时给 4–8G，32G 以上可用 swapfile |
| `/` | 30G | ext4 或 XFS | 根文件系统 |
| `/home` | 余下 | ext4 | 用户数据，重装时可保留 |

新手装 24.04 桌面版直接勾「擦除磁盘并安装 Ubuntu」即可，会自动建 ESP 加一个大 `/`。服务器场景建议用 LVM，步骤是：`pvcreate` 建物理卷，`vgcreate` 建卷组，`lvcreate -L 30G -n root vg0` 建逻辑卷，再 `mkfs.ext4 /dev/vg0/root`。LVM（Logical Volume Manager，逻辑卷管理）的好处：根分区不够能在线 `lvextend` 加空间；能打快照再升级软件；多块盘可拼成一个卷组。代价是多一层抽象，恢复分区表时要多想一步。

swap 分两种：swap 分区性能略好、必须提前规划；swapfile 灵活，随时能加减。	ouch /swapfile && chmod 600 /swapfile 建并收紧权限，allocate -l 4G /swapfile 分配大小，`mkswap` 格式化，`swapon` 启用，最后把 `/swapfile none swap sw 0 0` 写进 `/etc/fstab` 才能开机自动挂。

::: tip 26.04 的安装默认值
Ubuntu 26.04 LTS 安装器默认 Wayland 会话、ext4 根分区，服务器镜像默认提供 LVM 与全盘加密选项。要练 XFS 与 Btrfs（第 03 章），装完后挂一块新盘手动 `mkfs.xfs` 练习更安全。
:::

## 首次登录必做清单

以下命令假设你是安装时创建的普通用户（默认已在 `sudo` 组），或云服务器的 `root`。以 root 登录时先去跑第 2 步建普通用户。

### 1. 更新系统

```bash title="更新与升级"
sudo apt update && sudo apt -y upgrade
sudo apt -y dist-upgrade
sudo reboot
```

Rocky / RHEL 10 上是 `sudo dnf upgrade -y`。用 `grep VERSION_ID /etc/os-release` 确认版本：`cat /etc/os-release`，Ubuntu 应为 `24.04` 或 `26.04`，Debian 13 为 `13`，Rocky 为 `10.x`。

### 2. 创建普通用户并给 sudo

```bash title="建用户"
sudo adduser dev
sudo adduser dev sudo
```

`adduser` 是 Debian / Ubuntu 的交互式封装，会顺带建家目录、设密码、建同名组；`useradd` 是底层命令，默认连家目录都不建（第 06 章细讲）。以 root 登录的云服务器做完这步后，验证 `ssh dev@<ip>` + `sudo -l` 可用，再禁 root 登录。

### 3. 设置时区与主机名

```bash title="时区与主机名"
sudo timedatectl set-timezone Asia/Shanghai
timedatectl
sudo hostnamectl set-hostname web-01
```

### 4. 配置 SSH 密钥登录

```bash title="本机：生成并上传公钥"
ssh-keygen -t ed25519 -C "dev@laptop"
ssh-copy-id dev@203.0.113.10
ssh dev@203.0.113.10
```

确认密钥能登录后，再改 `/etc/ssh/sshd_config`：`PasswordAuthentication no`、`PermitRootLogin no`，然后 `sudo systemctl restart ssh`。改之前**保持一个已登录会话不关**，改坏了还能救。

### 5. 启用防火墙

ufw（Uncomplicated Firewall）是 nftables 的前端。顺序很重要：先放行 22 再 enable，否则会把自己锁在门外。

```bash title="防火墙"
sudo ufw allow 22/tcp
sudo ufw default deny incoming
sudo ufw default allow outgoing
sudo ufw enable
sudo ufw status verbose
```

Rocky / RHEL 用 firewalld，等价操作是 `sudo firewall-cmd --add-service=ssh --permanent` 加 `sudo firewall-cmd --reload`，查状态用 `sudo firewall-cmd --list-all`。

### 6. 安装常用工具

```bash title="基础工具"
sudo apt -y install vim curl htop tree unzip git bash-completion
```

### 7. 检查主机名、DNS 与时间同步

```bash title="基础体检"
hostname -f
resolvectl status
timedatectl show -p NTPSynchronized
```

`hostname -f` 很慢或不返回，多半是 `/etc/hosts` 缺本机主机名解析，加一行 `127.0.1.1 <主机名>`。时间不同步会让 SSH 密钥、TLS 证书、systemd timer 全部出问题，`NTPSynchronized=yes` 才是正常状态。

::: key 首次登录的验收标准
`sudo` 可用、时区与时间同步正常、SSH 密钥能登录且密码登录已关闭、ufw 已启用且只放行必要端口、`apt update` 无报错。五条都过，再谈装服务和写脚本。
:::

## 常见安装问题

| 现象 | 常见原因 | 处理 |
| --- | --- | --- |
| 安装程序卡在「安装 GRUB」 | GRUB 写入了错误磁盘 / ESP 挂载点没设对 | 手动分区时确认 `/boot/efi` 是 ESP 类型，且 GRUB 目标设备选系统盘而不是移动盘 |
| 装完重启黑屏，只有光标 | `nouveau` 开源驱动和 N 卡不兼容 | GRUB 菜单按 `e` 在 `linux` 行末加 `nomodeset` 进系统，再装闭源驱动 |
| 装完没有网络 | Netplan 配置没写对或网卡名变了 | 看 `/etc/netplan/*.yaml`，`ip a` 确认接口名，改完 `sudo netplan apply` |
| UEFI 机器上装出 legacy 系统 | 固件里开了 CSM / Legacy | 关掉 CSM，重装时确认 `/sys/firmware/efi` 存在 |
| 双系统后 Windows 时区不对 | Windows 按本地时间写 RTC，Linux 按 UTC | `timedatectl set-local-rtc 1`（不推荐），或改 Windows 注册表 |

进入 GRUB 救援：在 GRUB 菜单高亮 Ubuntu 项按 `e` 编辑，找到 `linux /boot/vmlinuz-...` 一行，在行尾追加参数并按 `Ctrl+X` 启动。`nomodeset` 屏蔽显卡 KMS，`single` 或 `systemd.unit=rescue.target` 进单用户模式。

Netplan 是 Ubuntu 17.10 起的网络配置方式，配置文件在 `/etc/netplan/`，YAML 格式，两种常见写法是 DHCP 和静态 IP：

```yaml title="/etc/netplan/01-netcfg.yaml"
network:
  version: 2
  ethernets:
    enp3s0:
      dhcp4: false
      addresses: [192.168.1.50/24]
      routes:
        - to: default
          via: 192.168.1.1
      nameservers:
        addresses: [223.5.5.5, 119.29.29.29]
```

改完必须 `sudo netplan apply`，且 YAML 缩进只能用空格，用 Tab 会报 `Invalid YAML`。Debian 13 和 Rocky 10 不用 Netplan：Debian 写 `/etc/network/interfaces` 或 NetworkManager，Rocky 用 `nmcli`。

::: danger 不要在远程会话里直接删 / 改网络配置
在 SSH 里改 `sshd_config`、防火墙、Netplan 前，先确认云厂商的 VNC 控制台能用。SSH 断了只能从控制台救，没有控制台的机器上改网络等于自锁。
:::

## 小结

- 新手先用云服务器或虚拟机：前者练习远程管理，后者能快照回滚、随便折腾分区和启动。
- Windows 用户首选 WSL2，但它默认没有 systemd（要写 `/etc/wsl.conf` 的 `[boot] systemd=true` 再 `wsl --shutdown`），`/mnt/c` 性能差、权限位不全生效。
- Docker 容器只适合临时试命，学不了服务管理与启动流程。
- UEFI 机器必须有 ESP（`/boot/efi`，vfat）；用 LVM 时 `/boot` 要放 LVM 之外；swap 可用分区或 swapfile。
- 首次登录的五件事：更新系统、建普通用户并给 sudo、设置时区与主机名、密钥登录并关闭密码登录、先放行 22 再启用 ufw。
- 黑屏先试 `nomodeset`，没网先看 Netplan 的 YAML 缩进，装完先确认 `/sys/firmware/efi` 是否存在以判断启动方式。
- 远程改任何网络 / SSH 配置前，先确认有带外控制台可用。
