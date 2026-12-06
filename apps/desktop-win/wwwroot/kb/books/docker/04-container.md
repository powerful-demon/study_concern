容器的一切行为都由一个原则决定：**容器的主进程活着，容器就活着；主进程退出，容器就退出。** 理解这句话，能解释「容器一启动就退出」「进容器改的配置重启就没了」「容器里的时间不对」这些日常问题。

## 容器里的 PID 1

```text title="容器内看到的进程"
PID 1: node server.js     ← 主进程，容器跟着它生灭
PID 7: sh
```

容器内 PID 1 收到的信号不会自动被别的进程处理，所以：

- `docker stop` 发的是 `SIGTERM` 给 PID 1，如果应用没处理，**10 秒后被 `SIGKILL` 强杀**；
- 如果用 shell 形式写 `CMD npm start`，PID 1 是 `sh`，`npm` 是子进程，信号传不下去；
- 需要 `--init`（内置 `docker-init`，基于 tini）来回收僵尸进程并转发信号。

```dockerfile title="正确的两种写法"
# 写法一：exec 形式，直接让应用当 PID 1
CMD ["node", "server.js"]

# 写法二：需要 shell 特性时用 --init 兜底
CMD ["sh", "-c", "node server.js"]
```

```bash title="运行时加 init"
docker run --init -d myapp
```

## 创建与运行

```bash title="run 的常用参数"
docker run -d --name web \
  -p 8080:80 \
  -e NODE_ENV=production \
  -v app-data:/data \
  --restart unless-stopped \
  --memory 512m --cpus 1 \
  nginx:alpine
```

| 参数 | 作用 |
| --- | --- |
| `-d` | 后台运行 |
| `-it` | 交互式终端（打坑常用） |
| `--rm` | 退出后自动删除容器 |
| `-p 宿主:容器` | 端口映射 |
| `-v 源:目标` | 挂载（第 8 章） |
| `-e` / `--env-file` | 环境变量 |
| `--name` | 指定容器名，便于后续操作 |
| `--restart` | 重启策略 |
| `--network` | 加入哪个网络 |

`docker run` 实际做了：拉镜像（如果没有）→ 创建可写层 → 创建容器 → 启动主进程。

## 生命周期

```text title="容器状态"
created ──start──► running ──stop──► exited
                      │
                      ├── pause ► paused ──unpause──► running
                      └── rm ──► 删除（含可写层）
```

| 命令 | 作用 | 说明 |
| --- | --- | --- |
| `docker create` | 创建但不启动 | 配置改完再 start |
| `docker start` | 启动已停止的容器 | 可写层内容还在 |
| `docker stop` | 发 SIGTERM，10 秒后 SIGKILL | `-t` 改超时 |
| `docker kill` | 直接 SIGKILL | 紧急情况 |
| `docker restart` | 重启 | 常用于「重启试试」 |
| `docker pause` | 冻结进程（cgroup freezer） | 常用于调试 |
| `docker rm` | 删除容器 | `-f` 强删运行中的 |

```bash title="日常操作"
docker ps                  # 运行中的
docker ps -a               # 包括已退出的
docker logs -f web --tail 100
docker exec -it web sh     # 进入正在运行的容器
docker cp web:/app/log.txt ./log.txt
docker inspect web         # 完整配置与状态（JSON）
```

## 退出码与自动重启

容器退出后，`docker ps -a` 的 `STATUS` 会显示 `Exited (code)`：

| 退出码 | 含义 |
| --- | --- |
| 0 | 正常结束 |
| 1 | 应用自身报错 |
| 137 | 被 `SIGKILL`（OOM 或 `docker kill`） |
| 143 | 收到 `SIGTERM` 正常退出 |

重启策略：

| 策略 | 行为 |
| --- | --- |
| `no` | 默认，不重启 |
| `on-failure[:次数]` | 非 0 退出才重启 |
| `always` | 总是重启（包括 daemon 重启后） |
| `unless-stopped` | 除非手动 stop，否则重启 |

```bash title="查看 OOM 是否被杀"
docker inspect web --format '{{.State.OOMKilled}} {{.State.ExitCode}}'
dmesg -T | grep -i "killed process"
```

::: warn 重启策略不是万能药
应用因为配置错误一直崩，`always` 策略会变成无限重启循环。先看 `docker logs`，再看退出码与 OOM 标志。
:::

## 健康检查

`HEALTHCHECK` 让 Docker 知道容器「活着但能不能干活」：

```dockerfile title="Dockerfile 里的健康检查"
HEALTHCHECK --interval=30s --timeout=3s --start-period=20s \
  --retries=3 \
  CMD wget -qO- http://127.0.0.1:8080/healthz || exit 1
```

```bash title="查看健康状态"
docker ps --format '{{.Names}}\t{{.Status}}'
docker inspect web --format '{{json .State.Health}}' | head
```

| 状态 | 含义 |
| --- | --- |
| `starting` | 启动宽限期内 |
| `healthy` | 检查通过 |
| `unhealthy` | 连续失败超过阈值 |
| `none` | 没配健康检查 |

健康检查不健康**不会自动重启**（除非配合 orchestration），它主要给 Compose/K8s/负载均衡用。

## 进入容器排查

```bash title="排查现场的三件套"
docker exec -it web sh          # 有 shell 的镜像
docker logs --since 10m web
docker stats web                # 实时 CPU/内存/IO
docker top web                  # 容器内进程
```

对于 distroless 这类没有 shell 的镜像，用临时容器共享命名空间：

```bash title="临时容器共享命名空间"
docker run --rm -it \
  --pid=container:web \
  --network=container:web \
  --target web \
  nicolaka/netshoot
```

`--target` 可以直接看到目标容器的文件系统。

## 容器写的东西去哪了

- 默认：写进可写层，**删容器就没了**；
- 挂载了 volume/bind mount：写进宿主机，删容器还在；
- `tmpfs`：写进内存，重启容器就没了。

```bash title="看容器的可写层大小"
docker ps -s
docker system df
```

## 小结

- 主进程活着容器才活着，退出码告诉你原因；
- `CMD` 用 exec 形式，`shell` 形式要配 `--init`；
- `docker stop` 是 `SIGTERM` + 10 秒后 `SIGKILL`；
- 重启策略看退出码，`always` 遇持续崩溃会无限循环；
- 健康检查不健康不自动重启，是给编排用的；
- 进容器用 `exec`，没有 shell 用 `--target` 临时容器；
- 可写层里的数据随容器一起消失。

下一章讲 Dockerfile：怎么写出一份又快又小的镜像。
