「容器里的服务比裸机慢」这个说法，多数时候是资源配置与参数没调对。这一章讲清楚 cgroup 如何限制 CPU、内存、IO 与进程数，以及每种限制对应的现象。

## 资源限制来自 cgroup

Docker 的所有资源限制最终都落到 cgroup（Linux 控制组）上：

```text title="从 Docker 参数到 cgroup"
docker run --cpus 2 --memory 1g --pids-limit 200 myapp
        │
        └──► /sys/fs/cgroup/.../<容器 id>/cpu.max
                                        memory.max
                                        pids.max
```

## CPU

```bash title="CPU 限制与优先级"
docker run --cpus 1.5 myapp          # 最多用 1.5 个核
docker run --cpu-shares 512 myapp    # 相对权重，默认 1024
docker run --cpuset-cpus "0,1" myapp # 绑定到指定核心
docker run --cpu-quota 50000 --cpu-period 100000 myapp  # 底层写法
```

| 参数 | 语义 | 适用 |
| --- | --- | --- |
| `--cpus` | 硬上限，超过被限流 | 防止单容器吃满 CPU |
| `--cpu-shares` | 相对权重，仅在竞争时生效 | 多容器争抢时分配 |
| `--cpuset-cpus` | 绑定核心 | 降低上下文切换、NUMA 场景 |

::: warn `--cpus` 是限流不是配额
设为 `0.5` 时，容器在一个 100ms 周期里只用 50ms，剩下的 50ms 会被**强制暂停**。CPU 密集型程序会因此变慢；而 `--cpu-shares` 只在有竞争时才影响分配。选错参数会出现「明明有核却跑不快」。
:::

## 内存

```bash title="内存限制"
docker run --memory 512m myapp                 # 硬上限
docker run --memory 512m --memory-swap 1g myapp # 总内存 + swap
docker run --memory-reservation 384m myapp      # 软限制
```

| 参数 | 行为 |
| --- | --- |
| `--memory` | 超过就触发 OOM Killer 杀容器 |
| `--memory-swap` | 内存 + swap 的总上限，`-1` 表示不限 |
| `--memory-reservation` | 软限制，内存紧张时才生效 |

内存超限的表现：

```bash title="确认是不是被 OOM 杀了"
docker inspect myapp --format '{{.State.OOMKilled}} {{.State.ExitCode}}'
# true 137
docker events --filter event=oom --since 1h
dmesg -T | grep -i "killed process"
```

Java、Node.js 这类运行时有自己的堆上限，**必须小于容器内存限制**，否则运行时以为还有内存，触发 OOM 前就被杀：

```bash title="JVM 与 Node 的堆设置"
docker run -e JAVA_TOOL_OPTIONS="-XX:MaxRAMPercentage=75" myjava
docker run -e NODE_OPTIONS="--max-old-space-size=384" -m 512m mynode
```

## 磁盘 IO 与进程数

```bash title="IO 与进程限制"
docker run --device-read-bps /dev/sda:10mb myapp
docker run --device-write-iops /dev/sda:100 myapp
docker run --blkio-weight 300 myapp     # 相对权重（10–1000）
docker run --pids-limit 100 myapp       # 防 fork 炸弹
docker run --ulimit nofile=65535:65535 myapp
```

| 参数 | 防什么 |
| --- | --- |
| `--pids-limit` | fork 炸弹、进程泄漏 |
| `--ulimit nofile` | 文件描述符耗尽 |
| `--blkio-weight` | 多个容器争抢磁盘时按权重分配 |

## 与宿主机、编排层的关系

| 场景 | 注意事项 |
| --- | --- |
| Docker（cgroup v2） | `/sys/fs/cgroup/.../cpu.max`、`memory.max` |
| Docker Desktop | 先受 Desktop VM 总资源限制，再受单容器限制 |
| Swarm | `deploy.resources.limits` |
| K8s | `resources.limits` / `requests` |
| 云厂商托管 | 额度由实例规格决定 |

容器里的 `nproc`、`free` 默认看到的是**宿主机**的资源，不理解 cgroup 限制。需要应用自适应时：

```text title="让运行时感知 cgroup"
# Java：容器感知（-XX:+UseContainerSupport 默认开启）
# Node.js：读取 /sys/fs/cgroup/memory.max 自行计算
# 很多语言在 cgroup v2 下已支持自动感知
```

::: tip cgroup v1 与 v2
新发行版大多默认 cgroup v2（`docker info` 里的 `Cgroup Version: 2`）。v2 的接口更统一，但一些老工具还需要额外适配；排查时看 `/sys/fs/cgroup/` 下是 `memory.max` 还是 `memory/memory.limit_in_bytes`。
:::

## 资源核算

| 计算 | 公式 |
| --- | --- |
| 一台机器能跑多少容器 | 宿主机总资源 / 每容器 limits 之和，留 20% 余量 |
| 内存预算 | 每容器 `--memory` + 基础进程开销 |
| CPU 预算 | Σ `--cpus` 不超过核数 × 1.2 |

**不要把所有容器的 limits 配满**，否则一次流量高峰会全在互相抢。

## 常见问题

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| 容器被 OOM 杀 | 内存限制太小或运行时堆太大 | 调大限制、减小堆、查泄漏 |
| CPU 跑不满 | 配额限流或 cpuset 绑定错 | 改用 `--cpu-shares` 或调高 `--cpus` |
| 启动就超时 | 启动期内存/CPU 限制太紧 | 启动阶段放宽，稳定后再收紧 |
| `fork: cannot allocate memory` | `--pids-limit` 太小 | 调高或排查进程泄漏 |
| 写文件很慢 | IO 限速或存储驱动问题 | 检查 `--device-*-bps` |

## 小结

- 资源限制都由 cgroup 实现，参数最终映射到 `cpu.max`、`memory.max` 等；
- `--cpus` 是限流，`--cpu-shares` 是竞争时的权重；
- 内存超限触发 OOM，运行时要让堆上限低于容器限制；
- `--pids-limit` 防 fork 炸弹，`--ulimit` 调文件描述符；
- 容器默认看不到 cgroup 限制，需要应用侧自适应；
- 资源规划要留余量，别把所有 limits 配满。

下一章讲 CI/CD：把构建与部署串成流水线。
