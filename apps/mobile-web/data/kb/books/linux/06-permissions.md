## 权限是 Linux 安全模型的地基

「明明能改却改不了」「服务起不来读不到配置」，多半出在 UID、GID 和那 10 个权限位上。这章从身份标识讲到 sudo 与 ACL，最后用两个经典故障收尾。

系统记住每个用户的方式只有数字：UID（用户 ID）和 GID（组 ID）。名字只是给人看的。内核做权限判断时只看 UID / GID，不看用户名。

## 用户与组

三个文件构成账本。`/etc/passwd` 每行七个字段：

```text title="/etc/passwd 字段"
dev:x:1000:1000:Dev User:/home/dev:/bin/bash
│   │ │    │    │        │          └─ 登录 shell
│   │ │    │    │        └─ 家目录
│   │ │    │    └─ GECOS 备注（可用于存联系方式）
│   │ │    └─ 主组 GID
│   │ └─ 密码占位符，真正密码在 /etc/shadow
│   └─ 用户名
└─ 首字段起点
```

| 文件 | 字段 | 权限 | 说明 |
| --- | --- | --- | --- |
| `/etc/passwd` | 用户、UID、GID、备注、家目录、shell | 644 | 全机可读，不能放密码 |
| `/etc/shadow` | 用户、加密密码、最后改密日、最短/最长天数、警告期、失效日 | 640 root:shadow | 只有 root 可读 |
| `/etc/group` | 组名、组密码占位、GID、成员列表 | 644 | 成员列表是**附加成员** |

root 的 UID 固定为 0。Debian / Ubuntu 的 1–999、Rocky 的 0–999 是系统账户，1000 起是普通用户。`id` 一次看全：

```bash title="身份与账户管理"
id
id dev
getent passwd dev
getent group sudo
sudo adduser ops                 # Debian/Ubuntu 交互式，建家目录
sudo useradd -m -s /bin/bash ops # 底层命令，-m 才会建家目录
sudo usermod -aG sudo ops        # 追加组，必须带 -a
sudo passwd -l ops               # 锁定账户（保留但禁止登录）
sudo deluser --remove-home ops   # 连同家目录删除
```

`adduser` 是 Debian / Ubuntu 的封装：交互式设密码、建家目录与同名组。`useradd` 是底层命令，默认**不建家目录**，要加 `-m`。Rocky 没有封装，统一 `useradd -m`。

`-a` 是 append：不加它等于「附加组只留 sudo」，原有的 `docker`、`adm` 全丢。组变更要重新登录生效，组信息在登录时已固定进进程。

::: tip 用 groups 与 sudo -l 自检
`groups` 看当前进程的组；`sudo -l -U dev` 看某用户能 sudo 什么。改了没生效，先确认是不是还在旧会话里。
:::

## rwx 对文件和目录是两套含义

这是最容易搞混的一张表。文件上的 `x` 表示可执行，目录上的 `x` 表示「能进入、能穿过它访问里面的路径」。

| 权限 | 对文件 | 对目录 |
| --- | --- | --- |
| `r` | 能读取内容（`cat`） | 能列出条目名（`ls`） |
| `w` | 能修改内容 | 能在里面**增删改名**文件（与文件自身权限无关） |
| `x` | 能作为程序执行 | 能进入（`cd`）与访问里面已知的文件名 |

推论：`cat /dir/file` 要对 `/dir` 有 `x`、对 `file` 有 `r`；`rm /dir/file` 只要求 `/dir` 有 `w` + `x`。目录有 `r` 无 `x` 时 `ls` 有名字、`stat` 报错。

`ls -l` 最左边那一列 10 个字符：第 1 个是类型，之后三组三位分别是属主、属组、其他人的 `rwx`。

## chmod、chown 与 umask

```bash title="chmod 与 chown"
chmod u+x deploy.sh          # 符号法：u/g/o/a + r/w/x
chmod g-w,o-rwx config.ini
chmod 644 /etc/hosts         # 八进制：r=4 w=2 x=1，三位相加
chmod 750 /srv/app
chmod -R g+rX /srv/shared    # 大写 X：只对目录补 x
sudo chown dev:dev /srv/app  # 属主:属组
sudo chgrp ops /srv/app
sudo find /var/www -type d -exec chmod 755 {} +
```

八进制：`rwx`=7、`rw-`=6、`r-x`=5、`r--`=4、`-wx`=3。`644` 给文件，`755` 给目录与脚本，`600` 给私钥。

`chmod -R` / `chown -R` 会重写整棵子树，`chown -R www-data:www-data /` 敲错就是整机无法登录。只在明确的小目录上递归，先 `ls -d` 看一眼；用 `find` 分开处理目录和文件更稳。

权限位前面还有一个「特殊位」的位置，`ls -l` 会显示成 `s`、`S`、`t`、`T`：

| 位的名字 | 文件上的作用 | 目录上的作用 | 典型例子 | 大写表示什么 |
| --- | --- | --- | --- | --- |
| SUID（4000） | 以属主身份运行 | 无意义 | `/usr/bin/passwd` | `S`：本该有位但 `x` 没设 |
| SGID（2000） | 以属组身份运行 | 新文件继承目录的组 | 团队共享目录 | `S`：同上 |
| Sticky（1000） | 无意义 | 只能删自己的文件 | `/tmp` | `T`：同上 |

`/usr/bin/passwd` 是 `-rwsr-xr-x`，用户借它写只有 root 可写的 `/etc/shadow`。目录 SGID 让新文件继承目录的组。`/tmp` 是 `drwxrwxrwt`，人人可建、但不能删别人的。

```bash title="设置特殊权限"
sudo chmod 4755 /usr/local/bin/mount-helper   # SUID
sudo chmod 2775 /srv/team                      # 目录 SGID
sudo find / -xdev -perm -4000 -ls              # 盘点所有 SUID 文件
sudo chmod g+s,o+t /srv/upload
```

SUID 是攻击面：定期 `find / -xdev -perm -4000` 与基线比对，发现意外的立即排查；`nosuid` 挂载选项可整盘禁用。

`umask` 决定新建文件和目录的初始权限：文件默认 666、目录默认 777，再与 umask 的补码逐位与运算，近似「777 减 umask」。

```bash title="umask"
umask 022    # 目录 755，文件 644 —— Ubuntu 默认
umask 027    # 目录 750，文件 640 —— 多用户服务器推荐
umask        # 查看当前值
```

精确算法是按位与非（AND NOT）：`666 & ~027` = `640`。写进 `/etc/profile` 或 `~/.bashrc` 才持久，systemd 服务另受 `UMask=` 控制。

## ACL：权限位不够用的时候

经典的 `rwx` 只有属主、属组、其他人三类，当需要「给 alice 单独写权限，但不给同组其他人」时，就得靠 ACL（访问控制列表）。

```bash title="ACL"
sudo apt -y install acl
getfacl /srv/report
sudo setfacl -m u:alice:rw /srv/report/summary.csv
sudo setfacl -m g:audit:r /srv/report
sudo setfacl -d -m u:alice:rwx /srv/report   # 默认 ACL，新文件继承
sudo setfacl -x u:alice /srv/report          # 删某一条
sudo setfacl -b /srv/report                  # 清空全部 ACL
```

`ls -l` 带 `+` 说明有 ACL。设了 ACL 后 `chmod` 实际改 mask，可能挡掉 ACL 项，先 `getfacl` 看清。默认 ACL 只对目录有效，作用于之后新建的子项。

## sudo

`sudo` 让普通用户以 root 身份执行命令，并在 `/var/log/auth.log`（Ubuntu / Debian）或 `/var/log/secure`（Rocky）留审计。配置用 `visudo`，它会做语法检查；手改写错一个字符，谁都 sudo 不了。

```ini title="/etc/sudoers.d/ops"
# 行格式：用户 主机=(目标用户) 命令
ops    ALL=(root) NOPASSWD: /usr/bin/systemctl restart nginx
ops    ALL=(root) /usr/bin/journalctl -u nginx
%deploy ALL=(root) NOEXEC: /usr/local/bin/rollback.sh
Defaultsenv_keep += "PATH"
```

`/etc/sudoers.d/` 下文件按字母序被包含，权限必须 0440、属主 root，否则静默忽略。最小授权：只列需要的命令，别写 `ALL`；`NOPASSWD` 只用于自动化部署。

```bash title="sudo 自检"
sudo -l
sudo -l -U ops
sudo -v            # 刷新密码缓存时间
sudo visudo -c     # 检查语法
sudo journalctl _COMM=sudo -n 20
sudo grep -i 'sudo:' /var/log/auth.log | tail
```

::: danger 别把自己锁在 sudo 之外
改 sudoers 前留一个 root 终端。改坏了用 `pkexec visudo` 或单用户模式救回。sudo 日志能查到谁、在哪台主机、以什么身份做了什么。
:::

## 两个经典问题

**问题一：`rm` 报 `Permission denied`，文件却可读。** 删文件看的是**父目录**的 `w` + `x`，不是文件本身。先 `ls -ld` 父目录；设了 `chattr +i`（不可变位）时 root 也删不掉。WSL 的 `/mnt/c`、NFS 的 root_squash 同理。

```bash title="排查删除失败"
ls -ld /var/log/myapp
ls -l /var/log/myapp/app.log
sudo lsattr /var/log/myapp/app.log
lsattr -d /var/log/myapp
```

**问题二：文件删了，`df` 还是满。** 链接计数没到零，空间就不释放。最常见是进程还开着它：日志被 `rm` 了，nginx / java 仍在往里写。

```bash title="查找被占用已删除的文件"
sudo lsof +L1
sudo lsof +L1 | grep -i deleted
sudo ls -l /proc/1234/fd | grep deleted
sudo ss -p | grep 1234
```

`+L1` 表示链接数小于 1，即已删除但仍被持有。恢复：重载持有进程（`systemctl reload nginx`、`kill -USR1`），或用 `gdb` 从 `/proc/<pid>/fd/<n>` 拷出。日志改用 `copytruncate` 或 journald 更稳。

::: warn 别用 `> file` 清空别人正在写的日志
`truncate -s 0 file` 立即释放空间、不改 inode，是安全的清空方式。清理前先确认文件归属哪个服务。
:::

## 小结

- 内核只看 UID / GID：`/etc/passwd` 存账户，`/etc/shadow` 存密码，`/etc/group` 存附加成员。
- `adduser` 是封装，`useradd -m` 才会建家目录；`usermod -aG` 的 `-a` 表示追加，漏了会清空其他附加组，改完要重新登录。
- `rwx` 对目录是「列名 / 增删项 / 进入」；删文件只看父目录的写权限。
- `644` 文件、`755` 目录是默认；`chown -R` / `chmod -R` 只在明确的小目录上做。
- SUID / SGID / Sticky 分别是提权、继承组、防误删；`ls -l` 里大写 `S`、`T` 表示本该有的 `x` 位没设。
- `umask 022` 得 755/644，`umask 027` 得 750/640，实际是 `666 & ~umask` 的按位运算。
- ACL 解决「只给某人开权限」，用 `setfacl` / `getfacl`，`-d` 设默认 ACL，`ls -l` 里的 `+` 号是标志。
- sudo 用 `visudo` 改，`/etc/sudoers.d/` 里最小授权，`/var/log/auth.log` 留审计。
- `permission denied` 先看父目录权限与 `chattr +i`；`df` 满而 `du` 少，用 `lsof +L1` 找被删除仍打开的文件。
