日志是排障的第一现场。会用 `journalctl`、知道日志放在哪、懂 logrotate 怎么轮转，能在几分钟内定位「服务为什么挂了」；不懂的话，只能重启了事。

## 日志体系

现代 Linux 上有两套日志并存：

| 体系 | 位置 | 谁写 | 适合 |
| --- | --- | --- | --- |
| journald | `/var/log/journal/`（二进制） | systemd 服务、syslog 转发 | 按服务/时间/优先级检索 |
| rsyslog | `/var/log/syslog`、`/var/log/auth.log`（文本） | 内核、认证、应用 | grep、归档、接日志平台 |

```bash title="两套日志并存"
journalctl -u nginx -n 50          # 从二进制日志看
grep "error" /var/log/nginx/error.log   # 从文本日志看
```

服务自己也往往写日志文件（nginx、mysql、应用），位置由配置决定。排查时**先确认日志在哪**，不要只盯着 `/var/log/syslog`。

## journalctl 常用

```bash title="journalctl"
journalctl -u nginx                    # 某个服务的日志
journalctl -u nginx -f                 # 持续跟踪
journalctl -u nginx -n 100 --no-pager  # 最近 100 行
journalctl --since "10 min ago"
journalctl --since "2026-12-05 09:00" --until "2026-12-05 10:00"
journalctl -p err -b                   # 本次启动的错误级别（3=err）
journalctl -b -1                       # 上一次启动（排查重启原因）
journalctl -k                          # 只看内核消息（等价 dmesg）
journalctl --disk-usage                # 日志占多大
```

| 选项 | 含义 |
| --- | --- |
| `-b` | 本次启动；`-b -1` 是上一次 |
| `-p err` | 优先级（err=3，crit=2，alert=1，emerg=0） |
| `-k` | 内核消息 |
| `<服务名>` | 直接写名字等价 `-u` |
| `--no-pager` | 不进入分页，适合管道 |

持久化：默认 Ubuntu 日志存在内存（`Storage=auto` 但 `/var/log/journal` 可能不存在），重启就丢。要保留历史：

```ini title="/etc/systemd/journald.conf"
[Journal]
Storage=persistent
SystemMaxUse=2G
MaxRetentionSec=30day
```

改完 `systemctl restart systemd-journald`。

## 日志轮转

logrotate 按大小或时间切分日志，避免日志把磁盘写满：

```ini title="/etc/logrotate.d/myapp"
/var/log/myapp/*.log {
    daily
    rotate 14
    compress
    delaycompress
    missingok
    notifempty
    create 0640 app app
    postrotate
        systemctl reload myapp >/dev/null 2>&1 || true
    endscript
}
```

| 参数 | 作用 |
| --- | --- |
| `daily` / `weekly` / `size 100M` | 触发条件 |
| `rotate 14` | 保留 14 份 |
| `compress` | gzip 旧日志 |
| `create 0640 app app` | 新文件权限 |
| `postrotate` | 切换后通知应用重新打开日志文件 |

```bash title="测试与强制轮转"
sudo logrotate -d /etc/logrotate.d/myapp   # dry run 看会做什么
sudo logrotate -f /etc/logrotate.d/myapp   # 立即执行一次
```

应用必须处理「日志文件被切走后重新打开」的信号（通常 `SIGHUP`），否则会继续写向已被删除的旧 inode，磁盘空间不释放——这是「日志删了但磁盘没降」的常见原因。

## 按现象排查

### 端口被占用

```bash title="ss + lsof"
ss -lntp | grep ':8080'
sudo lsof -i :8080
```

### 服务起不来

```bash title="四步定位"
systemctl status demo --no-pager -l
journalctl -u demo -n 80 --no-pager
systemd-analyze verify /etc/systemd/system/demo.service
# 手动以服务用户执行 ExecStart，看真实报错
sudo -u app /usr/bin/node /opt/demo/server.js
```

### 磁盘满了

```bash title="找空间去哪了"
df -h                                  # 哪个分区满
du -x -h --max-depth=1 / 2>/dev/null | sort -rh | head
sudo lsof +L1 | head                   # 已删除但仍被占用的文件
find /var/log -name "*.gz" -mtime +30  # 陈年归档日志
```

`lsof +L1` 输出里的进程，重启它即可释放被占用的已删除文件。

### 内存不足 / OOM

```bash title="找 OOM 记录"
dmesg -T | grep -i "out of memory"
journalctl -k | grep -i oom
journalctl -k --since "1 hour ago" | grep -i "Killed process"
```

OOM Killer 会在 `dmesg` 里记录被杀的进程和当时的 `total-vm`、`rss`。找到被杀的服务，再查它为什么内存暴涨。

### CPU 100%

```bash title="定位到进程和线程"
top -o %CPU
ps -eLo pid,tid,comm,%cpu --sort=-%cpu | head
# 找到 CPU 高的线程后看它在干什么
strace -p <pid> -f
```

### 机器突然重启

```bash title="看上一次启动前的日志"
last -x | head -20                    # 关机/重启记录
last reboot
journalctl -b -1 -n 100              # 上一次启动末尾
dmesg -T | grep -i -E "panic|oom|hardware"
```

## 内核信息

```bash title="dmesg"
dmesg -T | tail -100                 # 带时间戳的最近内核消息
dmesg -Tw | grep -i error            # 实时跟踪
dmesg -T | grep -i -E "usb|disk|ata|nvme" | tail
```

`dmesg` 输出保留在环形缓冲区，重启可能丢失；`journalctl -k` 能拿到持久化的内核日志。

## 启动失败的恢复

| 症状 | 处理 |
| --- | --- |
| 卡在 GRUB | 按 `e` 编辑启动项，加 `systemd.unit=rescue.target` |
| `Failed to mount /etc/fstab` | 进 rescue 后 `mount -o remount,rw /`，注释 fstab 里的错误行 |
| 进入 emergency mode | 输入 root 密码，`journalctl -xb` 看哪一步失败 |
| 根文件系统只读 | `mount -o remount,rw /` 后检查磁盘与 fstab |
| 上次没正常关机 | `fsck` 对应分区（先卸载） |

```bash title="rescue 里最常用的两条"
mount -o remount,rw /
journalctl -xb -p err
```

## 小结

- journald 与 rsyslog 并存，`journalctl -u` 与 `grep /var/log` 都要会；
- 用 `-b -1` 看上次启动、`-p err` 看错误级别；
- 开启持久化日志，否则重启后什么也查不到；
- logrotate 负责轮转，应用必须在 postrotate 里被通知重新打开日志；
- 磁盘满先 `df` 再 `du -x`，最后 `lsof +L1` 找被占用的已删除文件；
- OOM、panic、硬件错误都在 `dmesg` / `journalctl -k` 里；
- 启动故障先 `magic sysrq` 或 rescue target，`mount -o remount,rw /` 是第一步。

最后一章讲内核启动、安全加固与容器，把整本书收口。
