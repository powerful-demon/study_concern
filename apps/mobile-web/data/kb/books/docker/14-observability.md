容器跑起来只是第一步，能在生产里活下去靠的是日志、指标与调试手段。这一章给一套「出问题时从哪看」的方法，所有命令都能直接敲。

## 日志

Docker 默认把容器的 stdout/stderr 收集到 `json-file` 驱动（`/var/lib/docker/containers/<id>/<id>-json.log`）。

```bash title="查看日志"
docker logs web                      # 全部
docker logs -f --tail 100 web        # 跟踪最后 100 行
docker logs --since 10m --until 5m web
docker logs -t web                   # 带时间戳
```

::: danger 不配轮转会撑爆磁盘
`json-file` 默认**无限增长**。一条打印很密的日志能在几天内把 `/var/lib/docker` 写满，进而让 Docker 无法创建新容器。生产上必须配轮转。
:::

```ini title="/etc/docker/daemon.json"
{
  "log-driver": "json-file",
  "log-opts": { "max-size": "50m", "max-file": "3" }
}
```

```bash title="单个容器覆盖"
docker run -d --log-opt max-size=20m --log-opt max-file=3 nginx
```

### 日志驱动

| 驱动 | 输出到 | 适合 |
| --- | --- | --- |
| `json-file` | 本地文件 | 默认，配轮转 |
| `local` | 本地压缩文件 | 推荐，比 json-file 省空间 |
| `journald` | systemd journal | 宿主统一用 journald |
| `syslog` / `fluentd` / `gelf` | 远程 | 集中采集 |
| `none` | 丢弃 | 明确不需要日志的高频容器 |

**最推荐的做法**：应用日志写 stdout（JSON 格式），容器用 `local` 或 `json-file`，再由 Fluent Bit / Vector / Promtail 采集到 ELK、Loki。

```bash title="容器日志文件有多大"
sudo du -sh /var/lib/docker/containers/*/*-json.log | sort -h | tail
```

## 指标

```bash title="实时资源"
docker stats                         # 所有运行中容器
docker stats --no-stream --format \
  'table {{.Name}}\t{{.CPUPerc}}\t{{.MemUsage}}\t{{.NetIO}}'
```

| 指标 | 含义 | 关注 |
| --- | --- | --- |
| CPU % | 相对一个核的百分比 | 接近上限说明要扩容或调限制 |
| MemUsage | 已用 / 限额 | 接近限额会 OOM |
| NetIO | 入/出流量 | 异常大说明流量或攻击 |
| BlockIO | 磁盘读写 | 高说明 IO 瓶颈 |

要长期监控，用 cAdvisor + Prometheus + Grafana：cAdvisor 采集容器的 cgroup 指标，Prometheus 拉取，Grafana 出图。

```yaml title="compose 里加监控（精简）"
services:
  cadvisor:
    image: gcr.io/cadvisor/cadvisor:latest
    volumes:
      - /:/rootfs:ro
      - /var/run:/var/run:ro
      - /sys:/sys:ro
      - /var/lib/docker/:/var/lib/docker:ro
    ports: ["8080:8080"]
```

## 调试容器内的问题

```bash title="按场景选工具"
docker exec -it web sh              # 有 shell 的镜像
docker exec -it web ls -l /app      # 单条命令
docker diff web                     # 可写层改了什么
docker inspect web | less           # 完整配置与状态
docker top web                      # 进程
docker cp web:/app/error.log .      # 拷文件出来
```

没有 shell 的镜像（distroless、scratch）：

```bash title="临时容器共享命名空间"
# 共享目标容器的进程与网络命名空间
docker run --rm -it \
  --pid=container:web \
  --network=container:web \
  --target web \
  nicolaka/netshoot
```

```bash title="宿主机上排查容器进程"
# 找到容器内某进程的宿主机 PID
docker inspect web --format '{{.State.Pid}}'
ps -ef --forest | grep <pid>
cat /proc/<pid>/status | grep -E 'VmRSS|Threads'
```

## 事件与历史

```bash title="看容器发生了什么"
docker events --since 1h --filter container=web
docker events --filter type=container --filter event=die
```

`docker events` 能看到容器的 start/stop/die/oom 等事件，配合 `--filter event=oom` 可以直接定位内存溢出。

```bash title="统计命令"
docker system df -v          # 各镜像/容器/卷占用明细
docker ps -a --filter status=exited
```

## 结构化日志示例

应用侧输出 JSON，采集侧不用解析：

```json title="应用输出的日志行"
{"ts":"2026-12-05T10:21:33Z","level":"error",
 "msg":"db timeout","req":"a1b2","ms":3001}
```

采集端（如 Fluent Bit）直接按 `level`、`req` 字段索引。这样「只看 error」「按请求 ID 串起来」都能一键做到。

::: tip 日志里不要打印敏感信息
token、密码、Cookie 一律脱敏。容器日志常常直接落到第三方日志平台，泄露面比想象的大。
:::

## debug 模式和故障现场

```bash title="保留现场"
# 容器崩溃后保留、查看
docker run --name bad myapp
docker logs bad
docker inspect bad --format '{{json .State}}'

# 以覆盖命令的方式进入一个跑不起来的容器
docker run -it --entrypoint sh myapp
```

`--entrypoint sh` 是最实用的一招：镜像入口有问题、启动就退出时，用 shell 直接进去看文件、试命令。

## 小结

- 应用日志写 stdout，容器日志必须配轮转；
- `local` 驱动比 `json-file` 省空间，集中采集用 Fluent Bit/Promtail；
- `docker stats` 看实时资源，长期监控用 cAdvisor + Prometheus；
- `docker diff` 看可写层改动，`docker inspect` 看完整状态；
- 没有 shell 的镜像用 `--target` 共享命名空间排查；
- `docker events` 能定位 OOM 与异常退出；
- `--entrypoint sh` 是启动失败时最有效的进入方式。

下一章讲资源限制：为什么容器会「慢」和「被杀」。
