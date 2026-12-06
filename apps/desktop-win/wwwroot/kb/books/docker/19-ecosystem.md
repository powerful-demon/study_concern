Docker 不是容器世界的唯一答案。2026 年的现实是：**开发机上 Docker 仍然最顺手，服务器上 Podman 与 containerd 越来越常见，编排基本是 Kubernetes 的天下**。了解生态，选型时才有底气。

## 一张对比表

| 工具 | 定位 | 有无 daemon | 兼容 docker 命令 | 适合 |
| --- | --- | --- | --- | --- |
| Docker Engine | 容器平台 | 有（dockerd） | 原生 | 开发、CI、小规模部署 |
| Docker Desktop | 桌面发行版 | 内置 VM | 原生 | 本机开发 |
| Podman | 无守护进程容器引擎 | 无 | `podman` 兼容多数命令 | 服务器、rootless |
| containerd | 底层运行时 | 有（containerd） | `ctr` / `nerdctl` | K8s 节点 |
| nerdctl | containerd 的 Docker 风格 CLI | 无 | 接近 | 替代 docker CLI |
| Buildah | 无 daemon 构建镜像 | 无 | `buildah` | CI、rootless 构建 |
| Kaniko | 在容器内构建镜像 | 无 | 专用 | K8s 里的 CI |
| K3s / K3d | 轻量 K8s | - | `kubectl` | 边缘、开发集群 |
| Dev Containers | 开发环境容器化 | 依赖 Docker/Podman | - | 团队统一开发环境 |

## Podman：最接近的替代

```bash title="命令几乎一样"
podman run -d -p 8080:80 --name web nginx
podman ps
podman build -t app:1.0 .
podman compose up -d        # 调用 compose provider
```

| 差异 | Docker | Podman |
| --- | --- | --- |
| 守护进程 | 常驻 dockerd | 无，每个容器独立 |
| rootless | 需要额外配置 | 默认支持 |
| 别名 | `docker` | `alias docker=podman` 常被使用 |
| systemd | 不直接集成 | `podman generate systemd` |
| 兼容性 | 生态标准 | 少数 API 与卷行为有差异 |

Podman 的 rootless 在生产服务器上更安全：即使容器逃逸，攻击者拿到的也只是普通用户。

## containerd 与 nerdctl

K8s 从 1.24 起不再默认使用 dockershim，节点上的容器运行时基本是 containerd（或 CRI-O）。Docker 本身也在 containerd 之上运行，所以镜像格式是通用的。

```bash title="containerd 侧的命令"
ctr -n k8s.io images ls
nerdctl ps
nerdctl run -d -p 8080:80 nginx
```

`nerdctl` 是给习惯 Docker 的人用的：命令与 docker 高度一致，但直接对 containerd 操作。

## 无 daemon 构建

CI 里经常不允许 privileged，这时用无 daemon 方案：

| 工具 | 用法 |
| --- | --- |
| Buildah | `buildah bud -t app .`，支持 rootless |
| Kaniko | 在 K8s Pod 里执行 `kaniko/executor`，不依赖 daemon |
| BuildKit 独立 | `buildctl` 直连 buildkitd |

```yaml title="Kaniko 构建任务（精简）"
apiVersion: batch/v1
kind: Job
metadata:
  name: kaniko-build
spec:
  template:
    spec:
      containers:
        - name: kaniko
          image: gcr.io/kaniko-project/executor:latest
          args:
            - --context=git://github.com/acme/app.git#refs/heads/main
            - --destination=registry.example.com/team/app:1.4.0
          volumeMounts:
            - name: docker-config
              mountPath: /kaniko/.docker
      volumes:
        - name: docker-config
          configMap:
            name: docker-config
      restartPolicy: Never
```

## 开发环境：Dev Containers

团队统一开发环境最省事的做法是把开发容器写进仓库：

```json title=".devcontainer/devcontainer.json"
{
  "name": "app dev",
  "image": "mcr.microsoft.com/devcontainers/typescript-node:24",
  "features": {
    "ghcr.io/devcontainers/features/docker-in-docker:2": {}
  },
  "postCreateCommand": "npm ci",
  "forwardPorts": [3000],
  "customizations": {
    "vscode": { "extensions": ["dbaeumer.vscode-eslint"] }
  }
}
```

VS Code 或 JetBrains 打开项目时自动进入容器，插件、依赖、版本全都一致。

## 轻量集群：K3s

K3s 是打包好的轻量 K8s，单二进制、适合边缘与开发：

```bash title="本地起一个集群"
curl -sfL https://get.k3s.io | sh -
sudo k3s kubectl get nodes
kubectl apply -f deployment.yaml
```

配合 `k3d` 或 `kind` 可以在 Docker 里跑集群，用于在本地验证 K8s 配置。

## 2026 年的方向

| 趋势 | 表现 |
| --- | --- |
| 运行时标准化 | OCI 镜像与运行时不依赖某一家工具 |
| 供应链安全 | SBOM、签名、准入控制成为标配 |
| 无 daemon 构建 | rootless 与 CI 场景普及 |
| 开发容器化 | Dev Containers、远程开发 |
| 编排收敛 | 中小规模用 Compose / Swarm，大规模用 K8s |

**选型建议**：

- 本机开发：Docker Desktop 或 Colima / Rancher Desktop；
- 单机部署：Docker Compose，安全要求高时用 Podman；
- 多机小规模：Swarm 或 K3s；
- 多机大规模：Kubernetes；
- CI 构建：BuildKit + buildx，受限环境用 Buildah / Kaniko。

## 小结

- Docker、Podman、containerd 都用同一套 OCI 镜像，可以互换；
- Podman 默认 rootless，命令与 docker 高度兼容；
- containerd 是 K8s 节点的标准运行时，`nerdctl` 提供 Docker 风格命令；
- 受限 CI 用无 daemon 构建（Buildah、Kaniko）；
- Dev Containers 统一开发环境，K3s 提供轻量集群；
- 选型跟着规模走，不是越复杂越好。

最后一章做一次全面收口：避坑、面试与速查。
