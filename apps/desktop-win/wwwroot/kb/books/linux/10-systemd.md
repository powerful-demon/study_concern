## 开机之后服务是怎么起来的

服务器重启后，网络、SSH、数据库先后就位，接收到的第一条连接却总能正常处理。这中间有个总调度：systemd。它是内核启动完成后第一个用户态进程（PID 1），负责按依赖关系并行拉起所有服务、接管日志、在服务挂掉时重启它。理解 systemd 不是背命令，而是知道「一个服务为什么没起来」该往哪个方向找。

Ubuntu 24.04 LTS 与 Debian 13 用 systemd 255，Rocky Linux 10 / RHEL 10 是 systemd 257 左右，核心模型一致。SysV init 时代靠 `/etc/rc.d/` 里编号脚本串行执行，启动慢、依赖靠序号硬编码；systemd 用「声明依赖 + 并行启动 + 事件触发」，把启动过程变成一张有向图。

## unit 类型一览
systemd 把「要管理的东西」统一叫 unit，每种类型后缀不同，这是 systemd 最重要的抽象。

| 后缀 | 作用 | 典型例子 |
| --- | --- | --- |
| `.service` | 一个后台服务或一次性任务 | `nginx.service` |
| `.socket` | 监听套接字，有连接才拉起服务 | `docker.socket` |
| `.timer` | 定时器，替代 cron | `logrotate.timer` |
| `.target` | 一组 unit 的集合，等同运行级别 | `multi-user.target` |
| `.mount` | 文件系统挂载点 | `-.mount`（根） |
| `.path` | 监视文件或目录变化后触发 | `systemd-ask-password.path` |
| `.slice` | 资源分组（cgroup 层级） | `user.slice` |
| `.device` | 内核暴露的设备节点 | `dev-sda.device` |
| `.swap` | swap 分区或文件 | `swap.img.swap` |

socket 激活是 systemd 最实用的特性之一：`xxx.socket` 先占住端口，真正的服务在第一个连接到来时才启动。这同时解决了两件事——启动顺序依赖，以及访问频率极低的常驻进程太占内存。

```ini title="/etc/systemd/system/app.socket"
[Unit]
Description=App socket activation

[Socket]
ListenStream=8080
Accept=no

[Install]
WantedBy=sockets.target
```

配套的 `app.service` 里不要 `[Install]` 段，也不需要 `enable` 它——由 socket 拉起的服务只要 enable socket 即可。`Accept=no` 表示 systemd 把监听套接字直接交给服务进程，这是常规做法；`Accept=yes` 是每个连接起一个进程，老式 inetd 模型。

## 常用命令
```bash title="systemctl 日常操作"
systemctl start nginx             # 现在启动
systemctl stop nginx              # 停止
systemctl restart nginx           # 重启
systemctl reload nginx            # 只重载配置，不断连接
sudo systemctl enable --now nginx # 开机自启 + 立即启动
sudo systemctl disable nginx      # 取消自启（不停止当前进程）
systemctl is-enabled nginx        # enabled / disabled / masked
systemctl is-active nginx         # active / inactive / failed
systemctl status nginx            # 状态、最近日志、进程树
```

`start` 与 `enable` 是两件独立的事：前者管当前，后者管下次开机。新人最常见的错误是只 `start` 没 `enable`，重启机器后服务没了。`enable --now` 一步到位，写部署文档就用这一条。

`status` 的输出里，`Loaded:` 行说明 unit 文件来自哪个路径、是否 enabled；`Active:` 行给出状态和已运行时长；`Main PID:` 是主进程。`systemctl status` 还会从 journal 里带出最近 10 行日志，等于顺手做了一次 journalctl。

```bash title="查看全局状态与 unit 内容"
systemctl list-units --type=service --state=running
systemctl list-unit-files --state=enabled
systemctl --failed                     # 只列失败的
systemctl cat nginx                    # 所有生效的 unit 片段
systemctl show nginx -p MainPID        # 取单个属性
systemctl edit nginx                   # 生成 drop-in 覆盖片段
```

`systemctl edit` 是改第三方 unit 的正确方式：它生成 `/etc/systemd/system/xxx.service.d/override.conf` 片段，与包自带的 unit 合并生效，升级时不会被覆盖。`list-dependencies` 则用来看一个 unit 拉起了谁、又被谁拉起。

`list-unit-files` 看的是磁盘上有哪些 unit 和它们的自启状态，`list-units` 看的是当前内存里已加载的 unit，两者不是一回事。`systemctl show` 的 `-p` 参数适合写脚本，比 `status` 的文本解析可靠得多。

`daemon-reload` 的时机必须记牢：**只要改了 `.service` / `.timer` 等 unit 文件，就必须 `systemctl daemon-reload`**，否则新配置不会生效，有时还会报「Unit file changed on disk」。改服务进程自己的配置文件（比如 `nginx.conf`）则不需要，那属于 `reload` 或 `restart`。

```bash title="修改 unit 后的标准动作"
sudo vim /etc/systemd/system/app.service
sudo systemctl daemon-reload
sudo systemctl restart app
systemctl status app --no-pager
```

::: note mask 比 disable 更彻底
`disable` 只是去掉 `multi-user.target.wants` 里的软链接，别人总能再 `enable`，被依赖时 systemd 还能把它拉起来。`mask` 把 unit 软链到 `/dev/null`，任何方式都启动不了，适合彻底禁用一个服务。
:::

## 动手写一个 service
unit 文件按目录优先级生效：`/etc/systemd/system/`（管理员，最高）> `/run/systemd/system/`（临时）> `/usr/lib/systemd/system/`（发行版包，别改）。自己写的服务永远放 `/etc/systemd/system/`，不要改包自带的文件——升级时会被覆盖。

```ini title="/etc/systemd/system/app.service"
[Unit]
Description=Example API service
Documentation=https://example.com/docs
After=network-online.target postgresql.service
Wants=network-online.target

[Service]
Type=simple
User=appuser
Group=appuser
WorkingDirectory=/opt/app
EnvironmentFile=/etc/app/app.env
ExecStart=/opt/app/bin/server --config /etc/app/config.yaml
ExecReload=/bin/kill -HUP $MAINPID
Restart=on-failure
RestartSec=3
LimitNOFILE=65535
StandardOutput=journal
StandardError=journal
SyslogIdentifier=app

[Install]
WantedBy=multi-user.target
```

### 三个段落各管什么

`[Unit]` 描述元信息与依赖。`Description` 是 `systemctl status` 和日志里出现的名字。`After=` 只保证**启动顺序**，不保证对方启动成功；`Wants=` 是「尽量拉起，起不来我也继续」；`Requires=` 才是硬依赖，被依赖的 unit 停了它也跟着停。最容易写错的就是把 `After` 当成依赖——服务真的需要数据库可用时，`Requires=` 和 `After=` 要一起写。

`[Service]` 描述怎么跑进程。`Type=simple` 要求程序在前台运行（不要自己 daemonize），systemd 拉起后立刻认为它就绪；`Type=forking` 用于老式自己 `daemon()` 的程序，此时最好配 `PIDFile=`；`Type=notify` 要求程序支持 `sd_notify`，systemd 会等它报告就绪；`Type=oneshot` 适合一次性脚本，配 `RemainAfterExit=yes` 可以让它跑完仍显示 active。

`Restart=on-failure` 只对异常退出重启（退出码非 0、被信号杀死、超时），`RestartSec=3` 拉开间隔，别让它一秒内崩十次。`LimitNOFILE` 是 systemd 下改资源限制的唯一正确位置——在 `/etc/security/limits.conf` 里改对由 systemd 拉起的服务无效。

`[Install]` 只有 `enable` 时才被读取。`WantedBy=multi-user.target` 表示 `enable` 时把软链接放进 `multi-user.target.wants/`。没有 `[Install]` 段的 unit（常被称为 static）无法 `enable`，只能被别的 unit 拉起。

`EnvironmentFile` 指向的文件的权限放开到 `0640` 且属主为 root，里面放密码、连接串这类敏感值，不要写进 unit 本身（`systemctl cat` 谁都能看）。

```conf title="/etc/app/app.env"
DATABASE_URL=postgres://app:secret@127.0.0.1:5432/app
LOG_LEVEL=info
```

注意 `EnvironmentFile` 的格式是 `KEY=value`，**不要写 `export`**，也不要加引号包住整行；unit 里的 `Environment=` 同理。变量值里有空格要加引号。

::: tip 用 `systemd-analyze verify` 先查一遍语法
`sudo systemd-analyze verify /etc/systemd/system/app.service` 会报出未知字段、路径不存在等问题，比反复 `restart` 看得快。`systemd-analyze blame` 按耗时排序看开机都花在哪。
:::

## journald：日志去哪儿了
systemd 接管 stdout/stderr 后，日志统一写进 journald，位置是 `/run/log/journal`（内存，重启即丢）或 `/var/log/journal`（磁盘，持久化）。Ubuntu Server 默认是内存模式，重启后查不到上次的日志——排障前先确认日志是否持久化。

```bash title="journalctl 常用姿势"
journalctl -u app -f                     # 跟日志
journalctl -u app -n 100                 # 最近 100 行
journalctl -u app --since "10 min ago"   # 按时间
journalctl -u app --since "2026-12-01"   # 从某天起
journalctl -p err -b                     # 本次开机 error 及以上
journalctl -b                            # 本次开机
journalctl -b -1                         # 上一次开机
journalctl -k                            # 只看内核消息（= dmesg）
journalctl --disk-usage                  # 日志占了多大
```

`--since` 与 `--until` 能配合任意时间字符串，也接受 `yesterday`、`today`、`2026-12-01 09:00:00`。`-p` 的优先级从 0 到 7：emerg、alert、crit、err、warning、notice、info、debug，`-p err` 表示 err 及更严重的。`-b -1`、`-b -2` 能翻历史开机，前提是日志持久化了并且没被轮转掉。

`-o` 的输出格式里，`short-iso` 带完整时间戳，适合粘进工单；`json-pretty` 适合程序解析。还有一种比 grep 更精确的过滤方式：`journalctl _PID=1234` 按进程号，`journalctl -u nginx.service -u php-fpm.service` 同时看多个服务，`_COMM`、`_UID` 这类大写下划线字段是 journald 的「可信字段」，不会和日志正文混淆。

### 持久化与容量限制

```bash title="开启持久化"
sudo mkdir -p /var/log/journal
sudo systemd-tmpfiles --create --prefix /var/log/journal
sudo systemctl restart systemd-journald
journalctl --list-boots | tail -n 5
```

`systemd-tmpfiles --create` 会按 `/usr/lib/tmpfiles.d/systemd.conf` 补上正确的属主和权限，比手工 `mkdir` 更可靠。日志无限增长会撑满 `/var`，必须在配置里限上限。同时装了 rsyslog 时日志会既进 journal 又落 `/var/log/syslog`，体积翻倍，要么让 rsyslog 从 journal 读（imjournal），要么关掉 `ForwardToSyslog`，别两边各配一套。

```ini title="/etc/systemd/journald.conf"
[Journal]
Storage=persistent
SystemMaxUse=2G
SystemKeepFree=4G
SystemMaxFileSize=256M
MaxRetentionSec=30day
```

`SystemMaxUse` 是总上限，`SystemKeepFree` 保证盘上至少留这么多空闲；改完 `sudo systemctl restart systemd-journald`。想立刻瘦身用 `sudo journalctl --vacuum-size=500M` 或 `--vacuum-time=7d`。

## timer：更可控的 cron
timer 替代 cron 的核心优势：能拿 journal 看历史、能处理「机器关机错过了这次任务」、能限制资源、能依赖网络就绪。写法也简单——一个 service 加一个 timer。

```ini title="/etc/systemd/system/backup.service"
[Unit]
Description=Nightly database backup

[Service]
Type=oneshot
User=backup
ExecStart=/usr/local/bin/backup.sh
```

```ini title="/etc/systemd/system/backup.timer"
[Unit]
Description=Run backup every night at 03:00

[Timer]
OnCalendar=*-*-* 03:00:00
Persistent=true
RandomizedDelaySec=300

[Install]
WantedBy=timers.target
```

```bash title="启用与检查 timer"
sudo systemctl daemon-reload
sudo systemctl enable --now backup.timer
systemctl list-timers --all
journalctl -u backup.service -n 50
```

`OnCalendar=` 语法形如 `DayOfWeek Year-Month-Day Hour:Minute:Second`，`*` 表示任意：`OnCalendar=daily` 等价 `*-*-* 00:00:00`，`OnCalendar=Mon..Fri 09:00` 是工作日。`Persistent=true` 记录上次触发时间，开机后如果发现错过了会立刻补跑一次——这是 cron 没有的能力。`RandomizedDelaySec` 打散同时启动的任务，避免整点风暴。`list-timers` 的 `NEXT` 显示 `-` 说明 timer 没 enable 或表达式写错了。

### timer 与 cron 对比

| 维度 | cron | systemd timer |
| --- | --- | --- |
| 配置位置 | crontab、`/etc/cron.d/` | `/etc/systemd/system/*.timer` |
| 错过补跑 | 不支持 | `Persistent=true` |
| 日志 | 需自己重定向 | 进 journal，可直接查 |
| 依赖与顺序 | 无 | `After=`、`Wants=` |
| 环境变量 | 极简，PATH 常不对 | `Environment=`、`EnvironmentFile=` |
| 资源限制 | 无（需 cgroup 手动） | `CPUQuota=`、`MemoryMax=` |
| 调试 | 难 | `systemd-analyze calendar` |

最后一个容易被忽略的差异：systemd 会杀光任务的子进程。cron 里启动的后台脚本可能变成孤儿进程一直挂着；systemd 默认 `KillMode=control-group`，脚本结束时整个 cgroup 里的进程一起被清理。写「启动一个 Java 进程」类的定时任务时，这个行为是关键区别。

## target 与运行级别
target 是 systemd 的「运行级别」。`graphical.target` 对应带图形界面的完整启动，`multi-user.target` 是有网络无图形（服务器默认），`rescue.target` 是单用户但已挂载本地文件系统，`emergency.target` 更极端，根目录只读、几乎只有 `sulogin`。

```bash title="查看与切换默认 target"
systemctl get-default
sudo systemctl set-default multi-user.target   # 服务器关图形界面
systemctl isolate rescue.target                # 临时切到救援模式
```

`set-default` 会修改 `/etc/systemd/system/default.target` 的软链接，永久生效；`isolate` 立刻切换当前会话，不改默认值。服务器上顺手把 `graphical.target` 改成 `multi-user.target`，能省下几百 MB 内存和一堆启动时间。

`multi-user.target` 之外还有 `getty.target`，负责在 tty 上起 `getty@tty1` 这类本地登录服务，与 SSH 无关；容器里看不到它们，是因为容器根本不进 target。

## 开机排障
开机起不来时按「先看失败、再看日志、最后进单用户」的顺序推进，比瞎猜快。

```bash title="开机故障的三板斧"
systemctl --failed
journalctl -xb --no-pager | tail -n 100
journalctl -b -1 -p err --no-pager
```

`systemctl --failed` 列出所有 failed 状态的 unit，通常直接指出是哪个 mount、哪个服务。`journalctl -xb` 是本次开机的全部日志，`-x` 会附上来自 `systemd.catalog` 的解释和修复建议。看 `-b -1` 是因为有时故障发生在上一次启动，本次只是降级启动。

进入救援模式：GRUB 菜单上按 `e`，在 `linux` 那一行末尾加 `systemd.unit=rescue.target`（或 `emergency.target`），`Ctrl+X` 启动。`rescue.target` 会挂载本地文件系统并起少量服务，`emergency.target` 连这些都不起、根目录只读，需要 `mount -o remount,rw /` 之后才能改文件，两者都需要 root 密码。

::: danger fstab 写错是最常见的开机挂起原因
新增的挂载项如果设备不存在或参数写错，systemd 启动时会卡住一分半然后进 emergency mode。修复流程见第 11 章的 fstab 应急处理：remount 读写 → 注释掉错误行 → `systemctl daemon-reload` → `systemctl reboot`。
:::

::: key 服务为什么进 failed 状态
先看 `systemctl status app` 的 `Process: ... status=` 那行拿退出码，再看 `journalctl -u app -n 50` 拿原因。退出码 127 是命令找不到（ExecStart 路径错或解释器缺失）、203 是 ExecStart 可执行位不对、217 是用户不存在。systemd 已经把这些都写进日志了，只是没人读。
:::

## 小结
- systemd 是 PID 1，按依赖并行启动，用 unit 图替代 SysV 的串行编号脚本。
- unit 有 service、socket、timer、target、mount、path、slice、device、swap 九种常见类型。
- `start` 管当前、`enable` 管开机，`enable --now` 一步到位；彻底禁用服务用 `mask`。
- 改了 unit 文件必须 `daemon-reload`；改应用配置则 `reload` 或 `restart`。
- unit 三段要点：`After` 只排序、`Requires` 才算依赖；`Type=simple` 要求程序前台运行；`LimitNOFILE` 只能写在 `[Service]` 里。
- journald 默认只存内存，开 `/var/log/journal` 或 `Storage=persistent` 才能查历史；配好 `SystemMaxUse` 防止撑满磁盘。
- timer 优于 cron 的地方：按 journal 查历史、`Persistent=true` 补跑、可依赖与限资源、会清理整组子进程。
- 开机排障顺序：`systemctl --failed` → `journalctl -xb` → 重启时 GRUB 加 `systemd.unit=rescue.target`。
