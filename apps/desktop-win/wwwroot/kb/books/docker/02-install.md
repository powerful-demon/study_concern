装 Docker 有三条路线：开发机上用 Docker Desktop，服务器上用 Docker Engine，或者干脆只用 rootless 的 Podman。这一章讲清选哪条、怎么装，以及国内网络、权限与存储这几个绕不开的配置。

## 三种安装方式

| 方式 | 适用 | 说明 |
| --- | --- | --- |
| Docker Desktop | macOS / Windows / Linux 桌面 | 自带 GUI、Compose、K8s 选项，开发最省事 |
| Docker Engine | Linux 服务器 | 只装 daemon 与 CLI，轻量 |
| 第三方发行版 | 生产服务器 | Rancher Desktop、Colima、Podman 等 |

### Docker Desktop

```bash title="安装（示例）"
# macOS：下载 .dmg 或用 Homebrew
brew install --cask docker

# Windows：下载 Docker Desktop Installer.exe
# 需要开启 WSL2（推荐）或 Hyper-V
```

装好后打开 Docker Desktop，等鲸鱼图标变绿，`docker version` 能看到 Client 与 Server 两段输出。

### Docker Engine（Ubuntu / Debian）

```bash title="使用官方脚本（快速，适合测试机）"
curl -fsSL https://get.docker.com -o get-docker.sh
sudo sh get-docker.sh
```

```bash title="使用 apt 仓库（推荐，便于升级）"
sudo install -m 0755 -d /etc/apt/keyrings
curl -fsSL https://download.docker.com/linux/ubuntu/gpg \
  | sudo gpg --dearmor -o /etc/apt/keyrings/docker.gpg
sudo chmod a+r /etc/apt/keyrings/docker.gpg

echo "deb [arch=$(dpkg --print-architecture) \
signed-by=/etc/apt/keyrings/docker.gpg] \
https://download.docker.com/linux/ubuntu $(. /etc/os-release && \
echo $VERSION_CODENAME) stable" \
  | sudo tee /etc/apt/sources.list.d/docker.list > /dev/null

sudo apt update
sudo apt install docker-ce docker-ce-cli containerd.io \
  docker-buildx-plugin docker-compose-plugin
```

RHEL / Rocky 系用 `dnf`，步骤类似，仓库地址换成 `download.docker.com/linux/centos`。

```bash title="验证"
docker --version
docker info | head -20
docker run --rm hello-world
```

## 国内镜像加速

Docker Hub 在国内经常拉取超时。配置镜像加速器是第一步：

```ini title="/etc/docker/daemon.json"
{
  "registry-mirrors": [
    "https://<你的加速器地址>"
  ],
  "log-driver": "json-file",
  "log-opts": {
    "max-size": "50m",
    "max-file": "3"
  },
  "data-root": "/var/lib/docker"
}
```

```bash title="生效"
sudo systemctl daemon-reload
sudo systemctl restart docker
docker info | grep -A3 "Registry Mirrors"
```

`daemon.json` 里还能配置：

| 配置项 | 作用 |
| --- | --- |
| `registry-mirrors` | 镜像加速 |
| `insecure-registries` | 允许 HTTP 私有仓库（仅内网） |
| `data-root` | 镜像与容器的存储目录 |
| `log-driver` / `log-opts` | 日志驱动与轮转 |
| `default-address-pools` | 容器网段（避免与内网冲突） |
| `live-restore` | 重启 daemon 时不杀容器 |

::: warn 加速器地址会变
各云厂商的加速器地址与可用性经常调整，官方与社区也会公告「镜像加速被限制」。配置前以当前可用的地址为准；企业环境建议自建 Registry 或走云厂商的容器镜像服务。
:::

## 非 root 使用 Docker

默认只有 root 能连 `/var/run/docker.sock`。日常开发用普通用户更安全：

```bash title="加入 docker 组"
sudo usermod -aG docker $USER
newgrp docker      # 或重新登录
docker ps
```

::: danger docker 组约等于 root
`socket` 的权限是 `rw`，能连上就能启动特权容器、挂载宿主机根目录，等价于拿到 root。加入 `docker` 组在生产机上要谨慎，多用户服务器更推荐 rootless 模式。
:::

```bash title="rootless 模式（生产推荐）"
dockerd-rootless-setuptool.sh install
systemctl --user enable --now docker
export DOCKER_HOST=unix:///run/user/$(id -u)/docker.sock
```

rootless 的限制：不能绑定 1024 以下的端口（需要 `sysctl net.ipv4.ip_unprivileged_port_start=80`）、不能用 overlay 存储驱动的全部特性、部分网络功能受限。

## 存储驱动与数据目录

```bash title="查看当前驱动"
docker info | grep "Storage Driver"
```

| 驱动 | 说明 |
| --- | --- |
| overlay2 | 默认，推荐，内核支持即可 |
| fuse-overlayfs | rootless 场景 |
| btrfs / zfs | 对应文件系统上性能更好 |
| vfs | 兜底，慢，只在调试时用 |

镜像、容器可写层、卷都在 `data-root` 下。磁盘规划建议：**把 `/var/lib/docker` 放在单独的大盘上**，并定期 `docker system prune`。

## 客户端与守护进程分离

```bash title="远程连接 daemon"
export DOCKER_HOST=tcp://10.0.0.5:2375
docker ps
```

::: danger 不要开无鉴权的 TCP 端口
`2375` 端口暴露到公网等于把 root 交出去，常被挖矿程序盯上。需要远程管理时用 SSH 隧道：`DOCKER_HOST=ssh://user@host`，或开启 TLS 双向认证。
:::

## 常见安装问题

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| `Cannot connect to the Docker daemon` | daemon 没起或权限不足 | `systemctl status docker`、加入 docker 组 |
| `permission denied ... docker.sock` | 当前用户不在 docker 组 | `usermod -aG docker $USER` 后重新登录 |
| 拉取镜像超时 | 国内网络 | 配镜像加速或代理 |
| 磁盘被撑满 | 镜像与容器太多 | `docker system df`、`prune`、迁 `data-root` |
| WSL2 内存占用高 | Docker Desktop 占用 | 在 `.wslconfig` 限制内存 |
| `iptables` 冲突 | 与 firewalld/ufw 规则打架 | 配 `iptables: false` 或调整规则 |

```ini title="~/.wslconfig（Windows 用户限制资源）"
[wsl2]
memory=6GB
processors=4
```

## 小结

- 开发机用 Docker Desktop，服务器用 Docker Engine；
- Ubuntu/Debian 用官方 apt 仓库装，便于升级；
- 国内必须配镜像加速，写进 `daemon.json`；
- 非 root 用 `docker` 组，生产更推荐 rootless；
- 存储驱动默认 overlay2，`data-root` 要放到大盘上；
- 远程 daemon 用 SSH 隧道，绝不开无鉴权的 TCP 端口。

下一章讲镜像与分层，这是理解构建缓存和镜像体积的关键。
