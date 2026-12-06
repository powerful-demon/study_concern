## 容器安全

容器的隔离强度远不如虚拟机。容器里的进程和宿主共享同一个内核，内核只有一个。这意味着：一个内核提权漏洞、或者配置上多给了一项不该给的能力，逃逸出去拿到的就是宿主的 root。

威胁模型可以拆成三条线：

- **镜像供应链**：基础镜像带后门、构建时混入恶意包、镜像被篡改后仍被拉取。
- **运行时提权**：容器以 root 运行、开 `--privileged`、多给 capability，从容器一路提到宿主。
- **横向移动**：拿到一个容器后，通过网络、挂载的 socket、共享卷摸到别的服务。

下面按「最小权限 → 镜像 → 运行时」的顺序给能直接落地的配置，最后是一份可对照执行的基线清单。

### 最小权限：非 root、只读、去能力

```dockerfile title="Dockerfile"
FROM node:22-bookworm-slim

WORKDIR /app
COPY package*.json ./
RUN npm ci --omit=dev && npm cache clean --force
COPY --chown=10001:10001 . .

# 数字 UID 最稳妥，K8s 的 runAsNonRoot 认不出用户名
USER 10001:10001

EXPOSE 3000
ENTRYPOINT ["node", "server.js"]
```

```bash title="terminal"
docker run -d --name api \
  --read-only \
  --tmpfs /tmp:rw,noexec,nosuid,size=64m \
  --cap-drop ALL \
  --cap-add NET_BIND_SERVICE \
  --security-opt no-new-privileges \
  --memory 512m \
  --cpus 1.0 \
  --pids-limit 200 \
  --network shop-back \
  registry.example.com/shop/api:1.4.2
```

逐项解释：

- `--read-only`：根文件系统只读。要写临时文件就挂 `--tmpfs`，要持久化就挂卷。很多应用起不来是因为它往 `/app` 写缓存，这是该改代码的问题，别用开写权限糊过去。
- `--cap-drop ALL` 再 `--cap-add` 加回：白名单思路，比黑名单可靠。
- `no-new-privileges`：禁止 `setuid` 程序提权，堵住「容器内普通用户借 su/sudo 变 root」的路径。
- `--pids-limit`：限制进程数，防 fork 炸弹；`--memory`、`--cpus` 防单个容器拖垮整机。

### Linux capabilities

容器里的 root 并不是「什么都能做」，Docker 默认只授予一组能力。常见项如下：

| 能力 | 作用 | 建议 |
| --- | --- | --- |
| `CHOWN` | 修改文件属主 | 启动脚本要改属主才保留，否则去掉 |
| `DAC_OVERRIDE` | 绕过文件读写权限检查 | 默认包含，风险高，多数服务不需要 |
| `FOWNER` | 绕过属主检查操作文件 | 默认包含，按需保留 |
| `SETUID` / `SETGID` | 切换进程 UID / GID | 默认包含，配 `USER` 后可去掉 |
| `NET_BIND_SERVICE` | 绑定 1024 以下端口 | 要监听 80/443 时加回，否则改用高位端口 |
| `NET_RAW` | 原始套接字，可伪造数据包 | 默认包含，多数服务不需要 |
| `SYS_CHROOT` | 使用 chroot | 默认包含，一般不需要 |
| `SYS_ADMIN` | 挂载、命名空间等大量特权操作 | **危险**，近似半个 root |
| `SYS_PTRACE` | 跟踪其他进程，可注入代码 | **危险**，只在调试时临时加 |
| `NET_ADMIN` | 修改网络配置、抓包 | **危险**，仅网络类工具需要 |

```bash title="terminal"
# 看容器进程实际持有的能力位
docker run --rm --entrypoint cat alpine:3.20 /proc/1/status | grep -i cap
docker inspect api --format '{{.HostConfig.CapDrop}} {{.HostConfig.CapAdd}}'
```

::: warn SYS_ADMIN 不等于「管理员」
`SYS_ADMIN` 允许挂载文件系统、操作命名空间，历史上大量容器逃逸都靠它配合其它配置实现。除非你在写容器运行时本身，否则不要加。
:::

### seccomp 与 AppArmor / SELinux

capability 管「能做什么」，seccomp 管「能调哪些系统调用」。Docker 默认加载一个 seccomp 白名单，拦住危险的一批调用（如部分 `mount`、`reboot`、非常规 `ptrace` 组合）。

```json title="seccomp-web.json"
{
  "defaultAction": "SCMP_ACT_ERRNO",
  "architectures": ["SCMP_ARCH_X86_64", "SCMP_ARCH_AARCH64"],
  "syscalls": [
    {
      "names": [
        "read", "write", "exit", "exit_group", "futex",
        "epoll_create1", "epoll_wait", "socket", "connect",
        "bind", "listen", "accept4", "recvfrom", "sendto",
        "openat", "close", "mmap", "mprotect", "clone"
      ],
      "action": "SCMP_ACT_ALLOW"
    }
  ]
}
```

```bash title="terminal"
# 默认 profile 已能满足绝大多数服务
docker run --rm --security-opt seccomp=default alpine:3.20 true

# 自定义白名单：只放行列出的系统调用
docker run -d --name api \
  --security-opt seccomp=./seccomp-web.json \
  registry.example.com/shop/api:1.4.2

# 临时关掉 seccomp 排查兼容性，不要留在生产配置里
docker run --rm --security-opt seccomp=unconfined alpine:3.20 true
```

坑在这里：手写白名单几乎一定会拦掉 Python、JVM、Node 启动时用到的调用。先把 `defaultAction` 设为 `SCMP_ACT_LOG` 跑一轮采集，再收敛成 `SCMP_ACT_ERRNO`，不要凭想象写名单。

AppArmor（Debian / Ubuntu）与 SELinux（RHEL 系）在内核 LSM 层做强制访问控制。Docker 在支持的平台上默认给容器套一个受限的 `docker-default` profile，限制写宿主敏感路径、禁止挂载等。

```bash title="terminal"
docker run -d --name api \
  --security-opt apparmor=docker-default \
  registry.example.com/shop/api:1.4.2

docker run -d --name api \
  --security-opt label=type:container_t \
  --security-opt label=level:s0:c100,c200 \
  registry.example.com/shop/api:1.4.2
```

自定义规则一句话：从默认 profile 出发，按审计日志（`aa-logprof`、`ausearch`）逐步放行被拒的操作，而不是从全放行往下删。

### 镜像层面

| 措施 | 工具 / 做法 | 目标 |
| --- | --- | --- |
| 基础镜像最小化 | `alpine`、`slim`、`distroless` | 减少攻击面与漏洞数量 |
| 多阶段构建 | `FROM ... AS build` 只拷产物 | 不带编译器与包缓存 |
| 及时打补丁 | 定期重建基础镜像 | 消化新 CVE |
| 漏扫 | `docker scout cves`、`trivy image` | 发布前拦住高危漏洞 |
| SBOM | `docker scout sbom`、`trivy fs` | 依赖清单可追溯 |
| 签名 | `cosign sign` 配合 `cosign verify` | 防篡改 |
| 固定 digest | 镜像名后接 `@sha256:...` | tag 会被覆盖，digest 不会 |

```bash title="terminal"
# 扫描镜像，只看高危与严重
docker scout cves registry.example.com/shop/api:1.4.2 \
  --only-severity critical,high

# Trivy 扫描并输出 SPDX 格式的 SBOM
trivy image --severity HIGH,CRITICAL \
  registry.example.com/shop/api:1.4.2
trivy image --format spdx-json -o api.spdx.json \
  registry.example.com/shop/api:1.4.2

# 生成密钥、签名、验证
cosign generate-key-pair
cosign sign --key cosign.key \
  registry.example.com/shop/api:1.4.2
cosign verify --key cosign.pub \
  registry.example.com/shop/api:1.4.2
```

```bash title="terminal"
# 拿到 digest，在部署配置里用 digest 代替 tag
docker inspect --format '{{index .RepoDigests 0}}' \
  registry.example.com/shop/api:1.4.2
```

::: danger 密钥不要写进 Dockerfile
`ARG`、`ENV`、`COPY` 写进去的密钥都会留在镜像层里，`docker history` 一查就是明文。用 BuildKit 的 secret 挂载，只在构建时可见，不进任何层：

```dockerfile title="Dockerfile（安全传密钥）"
# syntax=docker/dockerfile:1
FROM python:3.13-slim
COPY requirements.txt .
RUN --mount=type=secret,id=pip_conf \
    PIP_CONFIG_FILE=/run/secrets/pip_conf \
    pip install -r requirements.txt
USER 10001:10001
CMD ["python", "app.py"]
```

构建命令：`docker buildx build --secret id=pip_conf,src=pip.conf .`
:::

### 供应链与准入

- **只用官方或受信镜像**：优先 Docker Official Images 与 Verified Publisher。
- **镜像只经私有仓库分发**：外部镜像先进自己的 Harbor / Registry，扫描通过后再分发到生产。
- **镜像准入**：部署前校验签名与扫描结果，未签名或有严重漏洞的镜像直接拒绝。纯 Docker 环境在 CI 里把关，K8s 侧用准入控制器配合 `cosign verify` 策略。

```bash title="terminal"
docker login registry.example.com
docker tag app:latest registry.example.com/shop/app:1.4.2
docker push registry.example.com/shop/app:1.4.2
```

CI 里的最小把关脚本，扫描不过就不推生产镜像：

```bash title="scripts/scan-gate.sh"
#!/usr/bin/env bash
set -euo pipefail

IMAGE="registry.example.com/shop/api:${TAG:?需要设置 TAG}"

echo "扫描 ${IMAGE}"
trivy image --exit-code 1 --severity CRITICAL \
  --ignore-unfixed "${IMAGE}"

echo "校验签名"
cosign verify --key cosign.pub "${IMAGE}"

docker push "${IMAGE}"
```

坑在这里：`--exit-code 1` 只在命中条件时返回非零，没有它 Trivy 永远返回 0，脚本会「看起来一直在通过」。`--ignore-unfixed` 过滤掉上游还没修复的条目，否则告警会长期挂红、被大家忽略。

### 编排配置中的安全字段

```yaml title="compose.yaml（安全相关片段）"
services:
  api:
    image: registry.example.com/shop/api:1.4.2
    user: "10001:10001"
    read_only: true
    tmpfs:
      - /tmp:noexec,nosuid,size=64m
    cap_drop:
      - ALL
    security_opt:
      - no-new-privileges:true
      - seccomp=default
    pids_limit: 200
    networks:
      - back
    deploy:
      resources:
        limits:
          cpus: "1.0"
          memory: 512M
```

```yaml title="k8s-security-context.yaml"
apiVersion: v1
kind: Pod
metadata:
  name: api
spec:
  automountServiceAccountToken: false
  securityContext:
    runAsNonRoot: true
    runAsUser: 10001
    seccompProfile:
      type: RuntimeDefault
  containers:
    - name: api
      image: registry.example.com/shop/api:1.4.2
      securityContext:
        allowPrivilegeEscalation: false
        readOnlyRootFilesystem: true
        capabilities:
          drop: ["ALL"]
      resources:
        limits:
          cpu: "1"
          memory: 512Mi
```

编排层还有两条和网络安全直接相关：

- **网络隔离**：用自定义 bridge 或 overlay 网络，别用 `--network host`。host 网络下容器与宿主共享网络栈，端口冲突只是表象，真正的问题是容器能直接访问宿主监听在 `127.0.0.1` 的服务。
- **不要在容器里跑 SSH**：`docker exec`、`kubectl exec` 已经够用，多装一个 sshd 只是多出一个可爆破入口，还带来密钥管理负担。

### 逃逸风险清单

| 配置 | 风险 | 结论 |
| --- | --- | --- |
| `--privileged` | 几乎全部能力，可访问所有设备 | 生产禁用，需要时按能力逐项加 |
| 挂载 `/var/run/docker.sock` | 拿到 socket 等于宿主 root | 禁用，改用受限的远程 API |
| 挂载宿主敏感目录 | 直接读写宿主文件系统 | 只挂业务所需目录，并加 `:ro` |
| `--cap-add SYS_ADMIN` | 可挂载、可操作命名空间 | 禁用 |
| `--pid=host` 或 `--ipc=host` | 可观察、操作宿主进程间资源 | 除调试外禁用 |
| `--device` 暴露设备块 | 可直接访问磁盘、网卡 | 只暴露必要设备 |
| 容器内 root 加宿主写挂载 | 改写宿主文件后借服务提权 | 非 root 运行，卷设只读 |
| 宿主内核未打补丁 | 内核提权漏洞直接逃逸 | 定期更新内核与运行时 |

```bash title="terminal"
# 访问 Docker 用最小权限的 socket proxy，而不是直接挂 socket
docker run -d --name docker-proxy \
  -v /var/run/docker.sock:/var/run/docker.sock:ro \
  -p 127.0.0.1:2375:2375 \
  -e CONTAINERS=1 -e IMAGES=1 \
  tecnativa/docker-socket-proxy:latest

# 批量检查现有容器的危险配置
docker ps -q | xargs docker inspect --format \
  '{{.Name}} priv={{.HostConfig.Privileged}} caps={{.HostConfig.CapAdd}}'
```

坑在这里：socket proxy 本身仍握着宿主控制权，价值在于把权限收敛成只读加部分 API。开了 `CONTAINERS` 之后调用方还能通过 exec 进入其他容器，按实际需要开关。

### 安全基线检查清单

| 项目 | 检查方式 | 期望结果 |
| --- | --- | --- |
| 容器非 root | `docker inspect -f '{{.Config.User}}' 容器` | 非空且不是 `root` 或 `0` |
| 去掉多余能力 | `docker inspect -f '{{.HostConfig.CapDrop}}' 容器` | 含 `[ALL]`，再显式加回 |
| 禁止提权 | `HostConfig.SecurityOpt` | 含 `no-new-privileges` |
| 根文件系统只读 | `HostConfig.ReadonlyRootfs` | true，写入用 tmpfs 或卷 |
| 资源限制 | `HostConfig.Memory`、`NanoCpus` | 均大于 0 |
| 进程数限制 | `HostConfig.PidsLimit` | 非 0 |
| 不用 host 网络 | `HostConfig.NetworkMode` | 自定义网络名 |
| 不挂 docker.sock | `HostConfig.Binds` | 不含 `docker.sock` |
| 非 privileged | `HostConfig.Privileged` | false |
| 镜像最小化 | `docker image history --no-trunc` | 无编译器与调试工具 |
| 漏洞扫描通过 | `docker scout cves`、`trivy image` | 无 critical，high 可解释 |
| 镜像固定 digest | 部署配置中的 image | 带 `@sha256:` |
| 镜像已签名 | `cosign verify` | 验证通过 |
| 密钥不进镜像 | `docker history --no-trunc` | 无明文密钥 |

```bash title="terminal"
# 一条命令打印项目内所有容器的关键安全字段
for c in $(docker compose ps -q); do
  docker inspect "$c" --format \
    '{{.Name}} user={{.Config.User}} priv={{.HostConfig.Privileged}}'
done
```

::: tip 时间有限先做三条
优先落地**非 root 用户**、**`--cap-drop ALL`**、**`no-new-privileges`**。这三条不改代码、不花钱，就能挡掉大部分常见的提权路径。
:::

### 小结

- 容器共享宿主内核，安全边界比虚拟机薄得多，一次逃逸就意味着宿主失守。
- 最小权限三件套：`USER` 非 root、`--read-only` 配 tmpfs、`--cap-drop ALL` 逐步加回，再配 `no-new-privileges`。
- 默认能力集里 `DAC_OVERRIDE`、`NET_RAW` 对多数服务无用；白名单思路比黑名单可靠。
- seccomp 管系统调用，AppArmor / SELinux 管文件与路径访问，默认 profile 已覆盖大部分场景，自定义规则从审计日志出发。
- 镜像治理：最小基础镜像、及时打补丁、Trivy / scout 扫描、SBOM、cosign 签名、部署用 digest。
- 供应链：镜像只经私有仓库分发，部署前准入校验签名与扫描结果，构建时用 BuildKit secret 而不是 `ENV`。
- 运行时：资源与进程数限制防 DoS，自定义网络替代 host 网络，不要在容器里跑 sshd。
- `--privileged`、挂 docker.sock、挂宿主目录、`SYS_ADMIN`、未打补丁的内核是逃逸高发配置，基线清单要定期对照执行。
