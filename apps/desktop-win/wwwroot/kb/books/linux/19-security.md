服务器被入侵、误执行 `rm -rf`、服务被提权——收尾时都会问同一个问题：**怎么让它不再发生，以及我现在漏了什么**。这一章给一套可执行的加固清单，并把容器和内核隔离能力讲清楚。

## 最小权限原则

| 层面 | 做法 |
| --- | --- |
| 账号 | 每���服务一个专用用户，禁止 root 跑应用 |
| sudo | 只授权必要的命令，不要随便给 `ALL` |
| 文件 | 配置 640、密钥 600、目录 750 |
| 端口 | 只监听需要的地址与端口 |
| 进程 | systemd unit 里用 `User=`、`ProtectSystem=` |

```ini title="systemd 的服务沙箱"
[Service]
User=app
Group=app
NoNewPrivileges=true
ProtectSystem=strict
ProtectHome=read-only
PrivateTmp=true
PrivateDevices=true
ReadWritePaths=/var/lib/demo
```

`ProtectSystem=strict` 让整个文件系统只读（除了 `ReadWritePaths` 指定的目录），即使服务被攻破也改不了配置。

## 账号与 SSH 加固

```bash title="账号安全"
sudo passwd -l root                # 锁定 root 密码（sudo 仍可用）
sudo usermod -L olduser            # 禁用离职账号
sudo chage -l app                  # 看密码策略
sudo grep -E ':0:' /etc/passwd     # 查 uid 为 0 的账号（除了 root）
```

第 15 章已经讲过 SSH 加固，这里补充检查项：

```bash title="SSH 基线检查"
grep -Ev '^#|^$' /etc/ssh/sshd_config /etc/ssh/sshd_config.d/*.conf | sort
sshd -T | grep -E 'permitroot|passwordauth|pubkeyauth'
sudo last                          # 最近登录
sudo lastb | head                  # 失败的登录尝试
```

## SELinux 与 AppArmor

两者都是强制访问控制（MAC）：在传统权限之外，再规定「这个进程能碰哪些文件、端口、能力」。

| | SELinux | AppArmor |
| --- | --- | --- |
| 发行版 | RHEL / Rocky / Fedora | Ubuntu / Debian / SUSE |
| 配置方式 | 策略、布尔值、标签 | 按路径的 profile 文件 |
| 模式 | enforcing / permissive / disabled | enforce / complain / disabled |
| 常见动作 | `getenforce`、`setenforce 0`（临时） | `aa-status`、`aa-complain` |

```bash title="SELinux 常用"
getenforce
sudo ausearch -m AVC -ts recent      # 看被拒绝的操作
sudo ls -Z /var/www/html             # 看文件的安全上下文
sudo chcon -t httpd_sys_content_t /var/www/html/index.html
sudo semanage fcontext -a -t httpd_sys_content_t "/srv/www(/.*)?"
sudo restorecon -Rv /srv/www
```

```bash title="AppArmor 常用"
sudo aa-status
sudo journalctl -k | grep apparmor | tail
sudo aa-complain /usr/sbin/nginx     # 切到投诉模式（只记日志不拦截）
```

::: warn 别用关闭来「解决问题」
生产环境一律不要 `setenforce 0` 或 `systemctl disable apparmor`。看到 `Permission denied` 时先用 `ausearch` / `journalctl -k | grep apparmor` 找到被拒的规则，再用 `semanage` 或 profile 放行。
:::

## 审计

`auditd` 能记录「谁在什么时候改了什么」：

```bash title="文件审计规则"
sudo apt install auditd
sudo auditctl -w /etc/passwd -p wa -k passwd_change
sudo auditctl -w /etc/ssh/sshd_config -p wa -k sshd_change
sudo ausearch -k passwd_change -ts today
sudo aureport --failed
```

配合 `last`、`lastb`、`/var/log/auth.log` 可以拼出完整活动轨迹。审计日志要写到远端或防篡改存储。

## 防火墙与传输安全

```bash title="防火墙默认策略"
# ufw
sudo ufw default deny incoming
sudo ufw default allow outgoing
sudo ufw allow 22/tcp
sudo ufw allow 443/tcp
sudo ufw enable && sudo ufw status verbose
```

对外服务一律走 TLS，证书用 Let's Encrypt 自动续期（`certbot`）。命令行里不要裸传密码：用 `~/.pgpass`、`~/.my.cnf`、`--password-stdin` 等机制。

## 内核级隔离：namespace 与 cgroup

容器不是「轻量虚拟机」，它就是普通进程，只是用了两组内核特性：

| 特性 | 作用 |
| --- | --- |
| namespace | 隔离看到的东西（PID、网络、挂载、UTS、IPC、用户、cgroup） |
| cgroup | 限制用到的资源（CPU、内存、IO、进程数） |
| capabilities | 限制能做的特权操作 |
| seccomp | 限制能调用的系统调用 |

```bash title="手动体验一次隔离"
sudo unshare --pid --fork --mount-proc ps aux   # 只看得到自己
sudo unshare --uts hostname isolated           # 独立的 hostname
sudo unshare --net --map-root-user ip addr     # 只有 lo
```

```bash title="Docker 与这些特性的关系"
docker run --rm -it --memory=256m --cpus=0.5 \
  --pids-limit 128 --cap-drop ALL ubuntu:24.04 bash
```

这些参数分别对应 cgroup 限制与 capability 裁剪。**容器逃逸的常见原因**就是：`--privileged`、挂载了宿主机的 docker.sock、capabilities 没裁剪、内核有未修补漏洞。

```bash title="容器安全检查"
docker inspect --format '{{.HostConfig.Privileged}}' <容器>
docker inspect --format '{{json .HostConfig.Binds}}' <容器>
capsh --print | head -5          # 当前进程的 capabilities
```

## 基线检查清单

| 项目 | 检查命令 |
| --- | --- |
| 系统更新 | `apt list --upgradable` 或 `dnf check-update` |
| 运行中的服务 | `systemctl list-units --type=service --state=running` |
| 监听端口 | `ss -lntup` |
| 登录用户 | `who`、`last` |
| 异常定时任务 | `crontab -l`、`ls /etc/cron.*`、`systemctl list-timers` |
| SUID 文件 | `find / -xdev -perm -4000 -type f 2>/dev/null` |
| 最近修改的配置 | `find /etc -mtime -3 -type f` |
| 内核参数 | `sysctl -a | grep -E 'forward|rp_filter'` |
| 审计与日志 | `auditctl -l`、`journalctl -p err -b` |
| 容器与特权 | `docker ps --format '{{.Names}}'` |

```bash title="一次巡检脚本骨架"
#!/usr/bin/env bash
set -uo pipefail

echo "== 更新 =="; apt list --upgradable 2>/dev/null | tail -n +2 | head
echo "== 端口 =="; ss -lntup | awk 'NR>1 {print $1, $5}'
echo "== 失败登录 =="; lastb 2>/dev/null | head -5
echo "== SUID =="; find / -xdev -perm -4000 -type f 2>/dev/null | head
echo "== 最近改动 =="; find /etc -mtime -2 -type f 2>/dev/null | head
```

## 应急响应

| 阶段 | 动作 |
| --- | --- |
| 隔离 | 拔掉公网访问或加防火墙规则，**先保存现场再重启** |
| 取证 | 复制 `/var/log`、`last`、`ps`、`/proc/<可疑pid>`、`netstat`/`ss` 输出 |
| 定位 | 查异常进程、异常定时任务、异常账号、异常网络连接 |
| 清除 | 删除后门与异常账号，轮换所有密钥与密码 |
| 复盘 | 为什么能进来、为什么没被发现、加什么监控与规则 |

## 小结

- 最小权限是根基：专用用户、精确 sudo、systemd 沙箱；
- SELinux / AppArmor 用策略控制「进程能碰什么」，不要直接关闭；
- auditd 记录关键文件的改动，用于事后追溯；
- 防火墙默认拒绝，对外一律 TLS；
- 容器 = namespace + cgroup + capabilities + seccomp，`--privileged` 是风险点；
- 定期跑基线检查，出事后先保存现场再处理。

最后一章做一次全面收口：避坑、面试与速查。
