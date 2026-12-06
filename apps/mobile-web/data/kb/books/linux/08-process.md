程序跑起来之后，就是一个**进程**。Linux 里所有资源最终都归进程使用，所以「服务挂了」「CPU 飙高」「端口被占」这类问题，最后都要落到进程上。

## 进程模型

每创建一个进程，内核都要做一次 `fork`（复制父进程）再 `execve`（换成新程序）。所以每个进程都有：

| 属性 | 说明 | 查看方式 |
| --- | --- | --- |
| PID | 进程号，唯一 | `ps -o pid= -p $$` |
| PPID | 父进程号 | `ps -ef` |
| UID/GID | 以哪个身份运行 | `ps -o user` |
| 状态 | R / S / D / Z 等 | `ps aux` 的 STAT |
| 优先级 | nice 值 -20 到 19 | `ps -o ni` |
| 控制终端 | 前台进程绑定的 tty | `ps -o tty` |

进程状态（`STAT` 列）是排查问题的关键：

| 状态 | 含义 | 说明 |
| --- | --- | --- |
| `R` | 正在运行或排队 | 正常 |
| `S` | 可中断睡眠 | 等事件，最普遍 |
| `D` | 不可中断睡眠 | **等在磁盘 IO，杀不掉** |
| `Z` | 僵尸 | 已退出但父进程没回收 |
| `T` | 停止 | 被 `SIGSTOP` 或 Ctrl+Z 挂起 |

`D` 状态进程多，通常说明磁盘 IO 有问题；`Z` 进程多，说明父进程没有调用 `wait()` 回收子进程。

## 查看进程

```bash title="ps 常用形式"
ps aux                      # BSD 风格：所有用户、详细 CPU/内存
ps -ef                      # System V 风格：带 PPID
ps -eo pid,ppid,user,stat,ni,%cpu,%mem,etime,cmd
ps -ef --forest             # 树状显示父子关系
ps -eo pid,cmd --sort=-%cpu | head -5
```

```bash title="按条件找"
pgrep -a nginx              # 按名字，带命令行
pgrep -u www-data -a php    # 指定用户
pstree -p 1                 # 以树查看所有进程
```

交互式的 `top` / `htop` 更适合实时观察：`top` 里按 `P` 按 CPU 排序、`M` 按内存排序、`c` 显示完整命令、`1` 展开每个核。

### 进程树与父子关系

```bash title="进程树"
systemd(1)
 ├─ sshd(812)
 │   └─ bash(2044) ── vim(2100)
 └─ nginx(1421)
     ├─ nginx(1422)   worker
     └─ nginx(1423)   worker
```

父进程退出后，子进程会被 PID 1（systemd）接管，这叫「孤儿进程」。

## 信号

信号是进程间最轻量的通知机制：

| 信号 | 编号 | 默认行为 | 场景 |
| --- | --- | --- | --- |
| `SIGTERM` | 15 | 终止 | **默认的退出方式**，进程可捕获做清理 |
| `SIGKILL` | 9 | 立即终止 | 无法捕获，最后手段 |
| `SIGINT` | 2 | 终止 | Ctrl+C |
| `SIGQUIT` | 3 | 终止并 core dump | Ctrl+\ |
| `SIGHUP` | 1 | 终止 | 终���断开；服务里常用来「重载配置」 |
| `SIGSTOP` | 19 | 暂停 | 无法捕获 |
| `SIGCONT` | 18 | 继续 | 配合 STOP |
| `SIGCHLD` | 17 | 忽略 | 子进程退出通知父进程 |
| `SIGPIPE` | 13 | 终止 | 写入已关闭的管道 |

```bash title="发信号"
kill 12345                 # 等价 kill -15，礼貌退出
kill -TERM 12345
kill -9 12345              # 强杀
kill -HUP $(cat /run/nginx.pid)   # 让 nginx 重载配置
kill -0 12345              # 不发信号，只测进程是否存在
```

::: warn 先 TERM 再 KILL
`kill -9` 会让进程失去执行清理逻辑的机会：临时文件不删、锁不释放、数据库事务不回滚、日志不刷新。只有在 `SIGTERM` 无效时（比如进程卡死在 `D` 状态或代码没处理信号）才用 `-9`。
:::

## 前台、后台与作业控制

```bash title="作业控制"
sleep 300 &                # 放后台运行
jobs                       # 查看当前 shell 的作业
fg %1                      # 调回前台
bg %1                      # 让挂起的作业继续在后台跑
Ctrl+Z                     # 挂起前台进程（SIGTSTP）
Ctrl+C                     # 中断前台进程（SIGINT）
```

注意：`&` 启动的进程仍然是当前终端的子进程，**关掉终端（HUP）它会被一起结束**。要脱离终端，用下面两种方式。

```bash title="脱离终端"
nohup ./server > server.log 2>&1 &     # 忽略 HUP，输出重定向
disown -h %1                           # 取消作业
setsid ./server &                      # 新会话，彻底脱离
```

## 守护化与 systemd

老式的守护进程是「fork 两次 + 脱离终端」，现在几乎不用手写了。**用 systemd 托管服务**才是规范做法：

```ini title="/etc/systemd/system/demo.service"
[Unit]
Description=Demo API
After=network.target

[Service]
Type=simple
User=app
WorkingDirectory=/opt/demo
EnvironmentFile=/etc/demo.env
ExecStart=/usr/bin/node /opt/demo/server.js
Restart=on-failure
RestartSec=3
LimitNOFILE=65535

[Install]
WantedBy=multi-user.target
```

```bash title="启用"
sudo systemctl daemon-reload
sudo systemctl enable --now demo
systemctl status demo
journalctl -u demo -f
```

systemd 的细节在第 10 章，这里只要记住：**生产服务不要用 `nohup ... &` 硬撑**，重启不开机、崩溃不自动拉起、日志没轮转。托管到 systemd 一次解决。

## 优先级

```bash title="nice 与 renice"
nice -n 10 ./batch.sh          # 以较低优先级启动
renice -n 5 -p 12345           # 调整已有进程
ionice -c3 -p 12345            # 调整磁盘 IO 优先级（idle）
```

CPU 密集的批处理任务（备份、编译）适合 `nice`，不要和在线服务抢 CPU；磁盘扫描类任务用 `ionice -c3` 避免把 IO 打满。

## 按 PID 看进程的一切

```bash title="/proc 里的进程信息"
ls -l /proc/12345/             # 该进程的所有信息
cat /proc/12345/cmdline        # 完整启动命令
ls -l /proc/12345/cwd          # 工作目录
ls -l /proc/12345/fd           # 打开的文件描述符
cat /proc/12345/environ | tr '\0' '\n'   # 环境变量
cat /proc/12345/status         # 状态、内存、线程数
```

进程打开了哪些文件用 `lsof -p 12345`，哪个进程占了某文件用 `lsof /path`，哪个进程在监听端口用 `ss -lntp`（第 14 章）。

## 常见问题

**进程杀不掉。** 多半是 `D` 状态（等 IO）或僵尸进程。僵尸进程本身杀不掉，要杀父进程；`D` 状态要等 IO 完成或重启。

**端口被占用。** `ss -lntp | grep :8080` 找到 PID 再处理，别用 `fuser -k` 一把梭。

**服务启不起来。** `systemctl status` 看最后几行，`journalctl -u 服务 -n 50` 看完整日志，`systemd-analyze verify` 检查单元文件语法。

**进程数太多。** `ulimit -u`、systemd 的 `TasksMax`、cgroup 限制都可能卡住 fork；`ps -eLf | wc -l` 看线程数。

## 小结

- 进程有 PID、PPID、状态、优先级，`ps aux` 与 `top` 是主要观测工具；
- `D` 状态等 IO 杀不掉，`Z` 僵尸要父进程回收；
- 信号里 `SIGTERM` 是礼貌退出，`SIGKILL` 是最后手段；
- `&`、`Ctrl+Z`、`jobs`、`fg` 组成作业控制；
- 要脱离终端用 `nohup` / `setsid`，但生产服务应该托管给 systemd；
- 批处理任务用 `nice` / `ionice` 让出资源；
- `/proc/<pid>` 和 `lsof` 能看进程的一切。

下一章讲软件包管理：怎么装、怎么升、怎么不把系统搞坏。
