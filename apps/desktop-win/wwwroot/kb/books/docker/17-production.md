本地 `docker run` 跑得起来，和能在生产环境稳定跑住，是两件事。开发机上没人 `SIGKILL` 你的进程、没人和你抢内存、日志写文件也没人管；生产上这些全都是问题。一个容器映像上线后才暴露的毛病，绝大多数不是 Docker 不会用，而是应用没按「容器友好」的方式写。

这一章按「让应用适合跑在容器里 → 镜像选型 → 进程与信号 → 退出与健康 → 瘦身 → 发布与资源 → 检查清单」的顺序展开，前面几点属于开发，后面属于运维。

## 容器友好应用的十二条

来自 12-Factor App 的实践，挑出容器环境里真正会踩的十二条：

1. **配置来自环境变量**：数据库地址、密钥、密钥轮换都走环境变量，不写进镜像；镜像一次构建，多环境运行。
2. **日志写 stdout/stderr**：不要自己写文件、切日志，交给 `docker logs` 或日志驱动统一采集。
3. **无状态**：会话、上传文件、缓存不落在容器本地文件系统，容器随时可替换。
4. **快速启动**：冷启动控制在几秒内，健康检查的 `--start-period` 才有意义。
5. **优雅退出**：收到 `SIGTERM` 后停止接新请求，处理完在途请求再退出。
6. **健康检查**：提供 `/healthz` 或类似探针，反映真实可用性。
7. **可水平扩展**：不依赖固定本机端口、文件锁、单例内存状态。
8. **依赖显式声明**：版本锁定在 `package-lock.json`、`uv.lock`、`poetry.lock` 里。
9. **构建与运行分离**：编译工具链留在构建阶段，运行镜像只有运行时依赖。
10. **数据外部化**：数据库、队列、对象存储在容器之外，容器只做无状态计算。
11. **一次只做一件事**：一个容器一个主进程，不要用 supervisor 塞多个服务。
12. **声明环境差异**：开发、预发、生产的差异收敛到环境变量与配置文件挂载。

其中 1、2、3、5 是上线事故的四个主要来源，下面几节围绕它们。

## 基础镜像选型

选基础镜像本质上是在「体积、兼容性、可调试性、安全更新」之间取舍。

| 基础镜像 | 体积量级 | 有 shell | libc | 安全更新 | 适合场景 |
| --- | --- | --- | --- | --- | --- |
| `scratch` | 最小 | 无 | 取决于静态链接 | 自行负责 | Go/Rust 静态编译产物 |
| `distroless` | 小 | 无 | glibc | Google 维护 | Java、Node、Go 生产运行 |
| `alpine` | 小 | 有 busybox | musl | Alpine 安全团队 | 小型服务、体积敏感 |
| `debian:slim` | 中 | 有 bash | glibc | Debian 安全团队 | 通用、需要兼容 glibc |
| `ubuntu` | 大 | 有 bash | glibc | Ubuntu 安全团队 | 需要系统包、库版本丰富 |

几个关键取舍：

- **`scratch` 与 `distroless` 没有 shell，进不去容器排查**，调试要靠 `docker debug` 或临时加一个 debug 阶段。
- **Alpine 用 musl**，不是 glibc。编译型 Python 轮子、部分 Java 原生库、老版本 Node 原生模块在 musl 下可能失败或性能下降。坑在这里：报错通常发生在运行阶段，而不是构建阶段。
- **`distroless` 按语言分**，如 `gcr.io/distroless/nodejs22-debian12`、`gcr.io/distroless/java21`，内置该语言运行时，但没有包管理器。
- **体积不是唯一目标**。`debian:slim` 比 Alpine 大 30 MB，但省下大量兼容性调试时间，很多团队直接用 slim。

::: note 更新策略
基础镜像要定期重建。`ubuntu:22.04` 这类标签会随安全更新滚动，但只有重新 `docker build` 才会带上新的补丁层。建议在 CI 里设置每周定时重建，把基础镜像更新当成常规发布，而不是等出事了再说。
:::

## 时区与 locale

容器默认时区是 UTC。日志时间戳全是 UTC 会让排查时算时差，中文业务常需要东八区。

```dockerfile title="Dockerfile"
# Debian/Ubuntu：安装 tzdata 并链接时区文件
ENV TZ=Asia/Shanghai \
    LANG=C.UTF-8 \
    LC_ALL=C.UTF-8
RUN apt-get update \
    && DEBIAN_FRONTEND=noninteractive \
       apt-get install -y --no-install-recommends tzdata \
    && ln -snf /usr/share/zoneinfo/$TZ /etc/localtime \
    && echo $TZ > /etc/timezone \
    && rm -rf /var/lib/apt/lists/*
```

```dockerfile title="Dockerfile.alpine"
# Alpine：先装 tzdata，再设 TZ
RUN apk add --no-cache tzdata
ENV TZ=Asia/Shanghai
```

locale 只在应用依赖区域格式（数字千分位、日期格式、中文排序）时才重要。大多数服务端程序不需要完整 locale，`LANG=C.UTF-8` 就够了；但要注意 `LC_ALL=C` 会让中文按字节比较，排序和大小写转换都会出问题，需要 UTF-8 处理时明确写 `C.UTF-8`。

验证：

```bash title="tz-check.sh"
docker run --rm image date
docker run --rm -e TZ=America/New_York image date
```

第一条输出不是 CST/UTC+8，就说明 tzdata 或链接有问题。

## PID 1 与信号

PID 1 是 Linux 的特殊进程：内核不会给它发送未显式处理的信号，也不会自动回收它的僵尸子进程。容器里 `ENTRYPOINT` 启动的就是 PID 1。

问题在于大多数应用并不是为 PID 1 写的：

- 应用没处理 `SIGTERM` 时，信号被忽略，进程不会退出。
- shell 形式的 `CMD node server.js` 让 `/bin/sh` 成为 PID 1，`node` 是子进程；`SIGTERM` 发给 shell，shell 不转发，10 秒后整个容器被 `SIGKILL`。
- 应用 fork 了子进程但没有回收，僵尸进程堆积。

解法是一个「轻量 init」做 PID 1，负责转发信号与收割子进程。

```bash title="init.sh"
# 方式一：Docker 注入 init（/dev/init 指向 docker-init，基于 tini）
docker run --init -d --name api registry.example.com/team/api:1.4.2

# 方式二：镜像自带 tini 作为 ENTRYPOINT（推荐，跨运行时一致）
docker run -d --name api registry.example.com/team/api:1.4.2
```

```dockerfile title="Dockerfile"
# Alpine 用 apk 装 tini，Debian 用 apt
RUN apk add --no-cache tini
ENTRYPOINT ["/sbin/tini", "--"]
CMD ["node", "dist/server.js"]
```

判断容器里 PID 1 是谁：

```bash title="pid1.sh"
docker exec api ps -o pid,ppid,comm -p 1
# 输出应为主程序名或 tini，不应是 sh
```

Exec 形式 + 应用自己处理 `SIGTERM`，其实也能正常工作，不一定要 tini。**必须写 exec 形式**，这是第一优先级；tini 是第二道保险，主要解决兜底与僵尸进程。

::: warn shell 形式 CMD 的隐蔽代价
`docker stop api` 要等 10 秒才返回，多半就是这个原因。它不是「停得慢」，而是 `SIGTERM` 根本没送到应用。改成 exec 形式通常立刻恢复秒级退出。
:::

## 优雅退出

`docker stop` 的流程：向 PID 1 发 `STOPSIGNAL`（默认 `SIGTERM`），等待 10 秒，仍未退出则 `SIGKILL`。

各参数在哪里设置：

| 控制项 | 设置位置 | 默认 |
| --- | --- | --- |
| 停止信号 | `STOPSIGNAL` 或 `docker run --stop-signal` | `SIGTERM` |
| 等待时长 | `docker stop -t 30` 或 compose `stop_grace_period` | 10 秒 |
| 应用退出码 | 应用自身 | 0 正常 |

应用侧要做的事：收到 `SIGTERM` 后停止接受新连接，等待在途请求完成，关闭数据库连接与消息消费者，最后退出。等待时间必须小于 Docker 的宽限时间，否则还是会被 `SIGKILL`。

```js title="server.js"
const server = app.listen(port);

async function shutdown(signal) {
  console.log(`received ${signal}, draining`);
  server.close(() => process.exit(0));      // 停止监听，等在途请求
  await db.close();                          // 关闭连接池
  await mq.disconnect();                     // 注销消费者
  setTimeout(() => process.exit(1), 8000).unref(); // 兜底
}
process.once("SIGTERM", () => shutdown("SIGTERM"));
process.once("SIGINT", () => shutdown("SIGINT"));
```

```python title="main.py"
import signal
import sys

def handle(signum, frame):
    print(f"received signal {signum}, draining", flush=True)
    server.stop_accepting()
    db.close()
    mq.disconnect()
    sys.exit(0)

signal.signal(signal.SIGTERM, handle)
signal.signal(signal.SIGINT, handle)
```

坑在这里：Python 默认不处理 `SIGTERM`，进程会被直接终止；加了上面的 handler 才有机会优雅退出。Node 默认对 `SIGTERM` 的默认行为就是终止进程，所以「能退出」不代表「优雅退出」，在途请求照样会失败。

如果应用需要 30 秒才处理完，就要同时放宽两侧：

```yaml title="compose.yaml"
services:
  api:
    image: registry.example.com/team/api:1.4.2
    stop_grace_period: 30s
```

::: tip 编排平台的宽限期同样要配
Kubernetes 的 `terminationGracePeriodSeconds`、Swarm 的 `stop-grace-period` 都是同一个概念。应用内等待时间 < 平台宽限期 < 负载均衡摘流等待时间，三者要对齐，否则滚动更新时仍会有 502。
:::

## 健康检查

容器层面用 `HEALTHCHECK`，编排层用探测（compose 的 `healthcheck`、K8s 的 `livenessProbe` 与 `readinessProbe`）。它们的目标不同：

- **liveness**：进程是否还活着。失败会被重启，不适合放依赖检查。
- **readiness**：现在能不能接流量。失败从负载均衡摘除，但不重启。
- **启动探针**：给慢启动应用更长的宽限期，K8s 用 `startupProbe`，Docker 用 `--start-period`。

```dockerfile title="Dockerfile"
HEALTHCHECK --interval=30s --timeout=3s --start-period=20s \
            --retries=3 \
  CMD curl -fsS http://127.0.0.1:3000/healthz || exit 1
```

```yaml title="compose.yaml"
services:
  api:
    image: registry.example.com/team/api:1.4.2
    healthcheck:
      test: ["CMD", "curl", "-fsS", "http://127.0.0.1:3000/healthz"]
      interval: 30s
      timeout: 3s
      retries: 3
      start_period: 20s
  web:
    depends_on:
      api:
        condition: service_healthy
```

要点：

- 探针端点要轻，只检查进程与关键依赖的连接状态，别在探针里做全表扫描。
- 依赖数据库的检查放 readiness，不放 liveness，否则数据库抖动会重启所有应用实例，把局部故障放大成全局雪崩。
- Docker 的 `HEALTHCHECK` 本身不触发重启，`docker run` 不会因为 unhealthy 自动重启容器；要在编排层做决策。

## 镜像瘦身

瘦身优先级从高到低：

1. **多阶段构建**：编译工具链只留在构建阶段，运行阶段只复制产物。
2. **清理包管理器缓存**：apt/apk/pip/npm 的缓存与索引，在同一条 `RUN` 里删除。
3. **`.dockerignore`**：把 `.git`、测试、文档挡在上下文外，防止误 `COPY`。
4. **去掉编译器与头文件**：`build-essential`、`gcc`、`*-dev` 只出现在 build 阶段。
5. **只装生产依赖**：`npm ci --omit=dev`、`uv sync --no-dev`。
6. **选对基础镜像**：运行阶段换 `distroless` 或 `slim`。

不要用 `--squash`。它把所有层压成一层，构建时看不到中间层、不能复用缓存、也没法定位是哪一步变大；体积并不会比多阶段构建小多少，代价却很高。`docker buildx build --squash` 仍然存在，但只适合极个别的遗留场景。

查看哪一层最大：

```bash title="size.sh"
docker history --human --no-trunc registry.example.com/team/api:1.4.2
docker image ls --format '{{.Repository}}:{{.Tag}}\t{{.Size}}'
```

```bash title="dive-check.sh"
# 逐层分析镜像内容，找到大文件在哪一层
dive registry.example.com/team/api:1.4.2 \
  --ci --highestWastedBytes 10MB
```

## 版本与升级策略

- **不可变 tag + digest 部署**：`image: api@sha256:...`，回滚就是换回上一个 digest，秒级完成。
- **单向前进**：数据库迁移只做向前兼容（先加列后弃用），保证旧版本代码能在新 schema 上运行，回滚才有意义。
- **蓝绿或滚动**：滚动更新要求新旧版本能共存，读流量切换只依赖负载均衡。
- **发布前验证**：镜像扫描、启动冒烟测试、健康检查就绪，三者全绿才放流量。
- **保留 N 个版本**：仓库里保留最近 5 到 10 个版本，更早的在仓库策略里自动清理。

```bash title="rollback.sh"
# 部署前记录当前镜像的 digest
docker inspect --format '{{index .RepoDigests 0}}' api:1.4.2
# 回滚：把部署清单里的 image 换回上一次的 digest
PREV=sha256:9f2c8a1b7e6d5c4b3a2f1e0d9c8b7a6f5e4d3c2b1a0f9e8d7c6b5a4f3e2d1c0b
docker run -d --name api \
  registry.example.com/team/api@$PREV
```

回滚速度取决于镜像是否还在节点本地。滚动更新时别急着清理旧镜像，保留上一个版本是回滚的前提。

## 资源配置

资源限制决定容器被打死的方式，也决定整机是否会被一个容器拖垮。

```bash title="resources.sh"
# 内存硬限制 512MB，CPU 最多 1.5 核，进程数上限
docker run -d --name api \
  --memory 512m --memory-swap 512m \
  --cpus 1.5 \
  --pids-limit 200 \
  registry.example.com/team/api:1.4.2

# 查看实时资源占用
docker stats --no-stream api
```

- `--memory`：超出即触发 OOM Kill（退出码 137），Java、Node 的堆上限要显式配得比它小。
- `--memory-swap`：设为与 `--memory` 相同即禁用交换，行为更可预测。
- `--cpus`：限制 CPU 时间份额；Java 的 `-XX:ActiveProcessorCount`、Node 的 worker 数要跟着调，否则按宿主机核数起线程，反而更慢。
- `--pids-limit`：防止 fork 炸弹把宿主机进程表打满。

cgroup v2、OOM 判断、Seccomp/AppArmor 等细节放在第 15 章讲，这里只列最常用的三个限制。

## 生产检查清单

| 检查项 | 要求 | 验证方式 |
| --- | --- | --- |
| 运行用户 | 非 root，显式 `USER` | `docker exec api id` 输出 uid 非 0 |
| 启动命令 | exec 形式的 `ENTRYPOINT` + `CMD` | `docker exec api ps -o comm 1` |
| 信号处理 | 应用处理 `SIGTERM`，退出小于宽限 | `docker stop -t 30 api` 秒级返回 |
| 健康检查 | 有 `/healthz` 与 `HEALTHCHECK` | `docker inspect` 的 `Health` 字段 |
| 镜像标签 | digest 或不可变 tag | 部署清单中 `image` 含 `@sha256` |
| 时区 | `TZ` 正确且已安装 tzdata | `docker exec api date` |
| 日志 | 写 stdout，不带颜色与缓冲 | `docker logs api` |
| 资源 | 设置内存、CPU、pids 限制 | `docker inspect` 的 `HostConfig` |
| 漏洞扫描 | 高危为 0 或有豁免记录 | `docker scout cves 镜像名` |
| 基础镜像更新 | 每周定时重建 | CI 定时任务记录 |

::: key 上线前的四个命令
`docker exec api id` 看是不是 root；`docker exec api ps -o comm 1` 看 PID 1；`docker stop api` 看退出耗时；`docker exec api date` 看时区。四条全部符合预期，再说部署。
:::

::: danger 别在生产直接 docker run 裸跑
手动 `docker run` 起的容器没有编排、没有重启策略、没有资源约束、发布记录也不存在。至少用 `--restart unless-stopped` 加 compose 管理，跨主机就用编排平台，把「谁在跑哪个 digest」记录下来。
:::

## 小结

- 容器友好十二条里，配置外置、日志 stdout、无状态、优雅退出是上线事故的高频来源。
- 基础镜像按 shell、libc、安全更新取舍：`scratch`/`distroless` 最瘦但难调试，Alpine 用 musl，`debian:slim` 兼容性最好。
- 时区要同时设 `TZ` 并安装 tzdata；locale 用 `C.UTF-8`，别用 `C`。
- PID 1 必须是应用本身（exec 形式）或 tini；shell 形式 `CMD` 会吞掉 `SIGTERM`。
- `docker stop` 默认 10 秒宽限，应用内 `SIGTERM` 处理 + `stop_grace_period` 要与平台宽限期对齐。
- 探针分工：liveness 只管进程，readiness 管依赖与流量，探针端点要轻。
- 瘦身靠多阶段与清理缓存，`--squash` 不推荐。
- 发布用 digest 或不可变 tag，配资源限制，上线前跑四条检查命令。
