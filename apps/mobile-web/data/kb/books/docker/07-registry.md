镜像构建出来只是半成品，它要能被别人拉到、被 CI 校验、被生产环境按确定版本部署。这中间的所有环节都依赖一个东西：镜像仓库（Registry）。仓库配置错、tag 用错、认证过期，是上线时最常见的三类阻塞。

以下从仓库概念讲到 tag 与 digest、推送拉取、分发优化、供应链安全，最后给出私有仓库的几个典型报错。

## Registry 与地址格式

Registry 是存放镜像的服务器，按 OCI Distribution 规范提供 HTTP API。镜像地址的标准格式是：

```text title="addr.txt"
[registry主机[:端口]/]仓库路径[:tag][@sha256:digest]
```

- 不写主机就是 Docker Hub，即 `nginx:1.27` 等价于 `docker.io/library/nginx:1.27`。
- 不写 tag 默认 `latest`，生产不要用。
- 仓库路径可以多级，如 `team/web/api`；tag 合法字符是字母、数字、下划线、点、横线，最长 128 字符。

```bash title="pull.sh"
# 完整地址
docker pull docker.io/library/nginx:1.27
# 省略 registry，等价形式
docker pull nginx:1.27
# 指定 digest，精确到内容
DIGEST=sha256:6f4b6b8e2c1e0f2d8f2f0f5b3f0e2a1c9d8e7f6a5b4c3d2e1f0a9b8c7d6e5f4a
docker pull nginx@$DIGEST
# 查看镜像完整的 digest
docker image inspect nginx:1.27 --format '{{index .RepoDigests 0}}'
```

私有仓库地址带端口是常态，`registry.example.com:5000/team/web:1.0.0`。如果用 443 端口，可以省略端口号。

## 公共仓库怎么选

| 仓库 | 特点 | 适用 |
| --- | --- | --- |
| Docker Hub | 默认、生态最广，匿名拉取有速率限制 | 开源镜像、个人项目 |
| GitHub Container Registry | `ghcr.io`，与 Actions 权限打通，公开镜像免费 | 开源项目、GitHub 工作流 |
| 阿里云 ACR | 国内网络快，个人版免费，企业版含扫描与同步 | 国内团队 |
| 腾讯云 TCR | 与腾讯云 K8s 集成方便，支持镜像同步与安全扫描 | 腾讯云环境 |
| AWS ECR | 与 IAM 深度集成，仓库级策略 | AWS 环境 |

一句话比较：生态与公开镜像看 Docker Hub，开源协作看 `ghcr.io`，国内加速与合规看云厂商，云内权限统一看对应云的仓库。

从国内拉 Docker Hub 经常超时，可以在 `/etc/docker/daemon.json` 配置镜像加速器（个人账号可用的加速地址以各云厂商当前公告为准）：

```json title="/etc/docker/daemon.json"
{
  "registry-mirrors": ["https://registry-1.example.cn"],
  "insecure-registries": []
}
```

改完 `systemctl restart docker` 生效，然后 `docker info` 里能看到 `Registry Mirrors` 一行。

## 私有仓库：快速部署

轻量方案是官方的 `registry:2`，几分钟就能跑起来。

```bash title="registry-run.sh"
docker run -d --name registry \
  --restart always \
  -p 5000:5000 \
  -v /srv/registry:/var/lib/registry \
  registry:2
docker run --rm -it --network host curlimages/curl:8.11 \
  -s http://127.0.0.1:5000/v2/_catalog
```

生产至少要加 TLS 与认证。TLS 用反向代理终止：

```nginx title="/etc/nginx/conf.d/registry.conf"
server {
    listen 443 ssl;
    server_name registry.example.com;

    ssl_certificate     /etc/nginx/certs/registry.crt;
    ssl_certificate_key /etc/nginx/certs/registry.key;

    client_max_body_size 0;
    chunked_transfer_encoding on;

    location / {
        auth_basic           "registry";
        auth_basic_user_file /etc/nginx/registry.htpasswd;
        proxy_pass http://127.0.0.1:5000;
        proxy_set_header Host $http_host;
    }
}
```

```bash title="htpasswd.sh"
docker run --rm --entrypoint htpasswd httpd:2.4 \
  -Bbn admin 'S3curePass' > /etc/nginx/registry.htpasswd
```

Harbor 是 CNCF 孵化项目，能力比 `registry:2` 完整得多：

- **项目管理**：按项目隔离仓库与成员权限（RBAC）。
- **镜像复制**：多个 Harbor 实例之间同步，支持双向与按策略过滤。
- **漏洞扫描**：集成 Trivy，推送时自动扫描，可按等级拦截拉取。
- **垃圾回收**：`docker registry garbage-collect` 逻辑删除后才回收空间，Harbor 提供 UI 与 API 触发。
- **签名与内容信任**：支持 cosign/Notation、不可变 tag 规则。

Harbor 本身也是容器，最小可用部署：

```bash title="harbor.sh"
# 下载官方离线安装包，解压后编辑 harbor.yml 主机名与证书路径
tar -xzf harbor-offline-installer-v2.13.0.tgz
cd harbor
cp harbor.yml.tmpl harbor.yml
./install.sh --with-trivy
docker compose -f docker-compose.yml ps
```

安装完成后浏览器访问 `https://registry.example.com`，默认账号 `admin`，初始密码在 `harbor.yml` 里配置。生产要改掉默认密码、配置 `external_url` 与 `harbor_admin_password_file`，并把 `data_volume` 指到独立磁盘。

::: note registry:2 只做存储
`registry:2` 没有认证、UI、复制、扫描，也不做垃圾回收调度。团队超过三五个人或需要权限分级，直接上 Harbor，否则后面会为了补功能再迁一次。
:::

## tag 与 digest

**tag 是可变指针，digest 是不可变的内容哈希。** 同一个 tag 今天和明天可以指向完全不同的镜像，digest 永远不会变。

```bash title="digest.sh"
# 拿到某个 tag 当前指向的 digest
docker image inspect --format \
  '{{index .RepoDigests 0}}' registry.example.com/team/web:latest

# 按 digest 拉取，锁定内容
docker pull registry.example.com/team/web@sha256:1a2b3c...

# compose 文件里直接写 digest
grep image docker-compose.prod.yml
```

生产做法有两条，选一条即可，最好都用：

- **不可变 tag**：tag 名称本身带版本与提交号，如 `1.4.2` 或 `1.4.2-a1b2c3d`，并在仓库里开启「禁止覆盖同名 tag」策略（Harbor 的 immutable tag 规则、ECR 的 tag immutability）。
- **digest 锁定**：部署清单（K8s manifest、compose 文件）里写 `image: repo@sha256:...`，拉到的一定是那次验证过的镜像。

为什么不能用 `latest`：`latest` 只是 tag 的一个名字，不代表最新；多节点部署时不同节点可能拉到不同内容；回滚时无从得知上一版是哪个 digest。

::: tip 在 CI 里打出可追溯的 tag
推荐同时打三个 tag：`1.4.2`（语义版本，对外）、`1.4.2-a1b2c3d`（含提交号，可追溯）、`sha-a1b2c3d`（内部用）。部署只用语义版本或 digest，避免 `latest` 带来的漂移。
:::

## 推送与拉取流程

```bash title="push.sh"
# 1. 登录（密码建议用访问令牌，不要用账号密码）
docker login registry.example.com -u ci-bot

# 2. 本地构建或打 tag
docker buildx build -t registry.example.com/team/web:a1b2c3d .
docker tag web:a1b2c3d registry.example.com/team/web:1.4.2

# 3. 推送
docker push registry.example.com/team/web:1.4.2
docker push registry.example.com/team/web:a1b2c3d

# 4. 查看远程 tag
docker buildx imagetools inspect registry.example.com/team/web:1.4.2
```

`docker tag` 只是给本地同一镜像加名字，不复制数据。**推送真正上传的是层**：已经存在于仓库的层不会重传，所以同一基础镜像的多个版本推送很快。

推送失败的常见原因列在这里，排查时逐条对：

| 报错片段 | 原因 | 处理 |
| --- | --- | --- |
| `denied: requested access to the resource is denied` | 未登录或账号无权推送该仓库 | `docker login`，确认仓库路径与命名空间 |
| `unauthorized` | token 过期 | 重新登录，CI 里每次构建都登录 |
| `413 Request Entity Too Large` | 反向代理限制请求体 | nginx 加 `client_max_body_size 0` |
| `connection reset by peer` | 大层上传被网络或代理掐断 | 重试，或减少层体积 |

多架构镜像用 `imagetools` 组装，不必本地保留镜像：

```bash title="manifest.sh"
# 直接由两个单平台镜像拼出 manifest list
docker buildx imagetools create \
  --tag registry.example.com/team/web:1.4.2 \
  registry.example.com/team/web:1.4.2-amd64 \
  registry.example.com/team/web:1.4.2-arm64

# 查看 manifest list 的内容（各平台 digest）
docker buildx imagetools inspect registry.example.com/team/web:1.4.2

# 老命令写法，效果类似但不做平台校验
docker manifest create registry.example.com/team/web:1.4.2 \
  registry.example.com/team/web:1.4.2-amd64 \
  registry.example.com/team/web:1.4.2-arm64
docker manifest push registry.example.com/team/web:1.4.2
```

`docker manifest` 依赖 `experimental` 功能的历史包袱，新项目统一用 `docker buildx imagetools`，它与 buildx 构建流程一致，校验更严格。

## 镜像分发优化

拉镜像慢是部署慢的头号原因。几种手段按性价比排序：

1. **分层复用**：基础镜像、依赖层、源码层分开，新版本只传变化层。改动越集中在最上层，拉取越少。
2. **增量拉取**：BuildKit 的 lazy pull 和 containerd 2.x 的镜像加速能力，可以让部分层按需拉取；否则至少做到按层并行下载。
3. **拉取超时**：节点拉大镜像超时，多半是网络或仓库限速。检查 `docker pull` 的实际耗时，必要时在节点配置镜像加速器或本地缓存仓库。
4. **镜像预热**：滚动更新前先把新镜像拉到所有节点，避免扩容时边拉边起——`docker pull` 在每个节点手动执行，或用编排平台的预热手段（DaemonSet 拉取、批量 ssh）。
5. **就近仓库**：跨地域部署时，在目标区域建镜像复制仓库（Harbor 复制、ECR 跨区域复制），别跨海拉镜像。

::: warn 限速与匿名拉取
Docker Hub 对匿名与免费账号有拉取速率限制，CI 里频繁拉取会触发 `toomanyrequests`。解决办法是登录账号、改用 `ghcr.io` 或云厂商仓库、或者部署内网缓存仓库。
:::

## 供应链安全

镜像从构建到部署中间可能被篡改。生产上至少做四件事。

```bash title="supply-chain.sh"
# 构建时生成 SBOM 与 provenance 证明
docker buildx build --sbom=true --provenance=true \
  -t registry.example.com/team/web:1.4.2 --push .

# 查看 attestation 与 SBOM
docker buildx imagetools inspect registry.example.com/team/web:1.4.2
docker buildx imagetools inspect \
  registry.example.com/team/web:1.4.2 --format '{{json .SBOM}}'

# 漏洞扫描
docker scout cves registry.example.com/team/web:1.4.2
docker scout quickview registry.example.com/team/web:1.4.2

# 签名与验签（sigstore/cosign）
cosign sign --key cosign.key registry.example.com/team/web:1.4.2
cosign verify --key cosign.pub registry.example.com/team/web:1.4.2
```

- **签名**：cosign 做无密钥或密钥签名，验签通过才允许部署；Docker 内容信任（Notary 演进后基于 Notation）提供另一条路线。
- **扫描**：`docker scout` 查 CVE，CI 里设为门禁，高危漏洞阻断发布。
- **SBOM**：`--sbom=true` 随镜像附带软件物料清单，出事后能快速定位受影响的依赖。
- **provenance**：`--attest=type=provenance` 记录构建来源、构建参数、基础镜像 digest，用于回答「这个镜像谁在什么时候用什么代码构建的」。

::: key 生产部署用 digest
`image: registry.example.com/team/web@sha256:...` 是唯一能保证「部署的就是验证过的那个镜像」的写法。tag 只用于人读，机器用 digest。
:::

## 私有仓库的常见问题

| 报错 | 原因 | 处理 |
| --- | --- | --- |
| `http: server gave HTTP response to HTTPS client` | 仓库是 HTTP，客户端走 HTTPS | 配置 `insecure-registries` 或补 TLS |
| `x509: certificate signed by unknown authority` | 自签证书没装到客户端信任链 | 把 CA 放到 `/etc/docker/certs.d/` 的对应目录 |
| `unauthorized: authentication required` | 没登录、token 过期、权限不足 | `docker login`，检查项目成员权限 |
| `no space left on device` | 仓库磁盘满 | 清理旧 tag 后跑垃圾回收 |
| `blob unknown` / `manifest unknown` | 推送中断或 tag 被删 | 重新推送，检查 GC 是否误删 |
| `toomanyrequests` | Docker Hub 限速 | 登录或换仓库 |

配置 `insecure-registries`：

```json title="/etc/docker/daemon.json"
{
  "insecure-registries": ["registry.internal:5000"]
}
```

```bash title="restart.sh"
sudo systemctl restart docker
docker login registry.internal:5000
```

**风险要说清**：`insecure-registries` 走明文 HTTP，中间人可以直接篡改镜像内容，凭证也是明文传输。它只适合内网隔离的实验环境；生产仓库一律上 TLS，自签证书也要把 CA 分发到每台节点的 `/etc/docker/certs.d/`。

自签证书的正确放法：

```bash title="certs.sh"
# 每台节点都要放，文件名必须是 ca.crt
sudo mkdir -p /etc/docker/certs.d/registry.example.com
sudo cp ca.crt /etc/docker/certs.d/registry.example.com/ca.crt
sudo systemctl restart docker
```

仓库磁盘满的处理顺序：先在仓库侧删掉不需要的 tag 和 manifest，再执行垃圾回收，最后扩盘。`registry:2` 的 GC 是逻辑删除，不跑 GC 空间不会释放：

```bash title="gc.sh"
docker exec -it registry \
  registry garbage-collect /etc/docker/registry/config.yml
```

::: danger 别在业务高峰跑垃圾回收
`registry garbage-collect` 执行期间新推送的镜像 blob 可能被误删，导致镜像损坏。必须在仓库停机或只读窗口内执行，Harbor 的 GC 也要在项目不再推送的时间段调度。
:::

## 小结

- 镜像地址是「仓库路径 + tag 或 digest」，不写主机默认 Docker Hub。
- 公共仓库按生态、网络、云内权限三选一；国内拉取慢先配镜像加速器。
- 轻量私有仓库用 `registry:2`，但生产至少要 TLS 与认证；团队规模上来直接选 Harbor。
- tag 可变、digest 不可变；生产部署用 digest 或不可变 tag，`latest` 永远不进部署清单。
- 推送只传缺失的层；多架构用 `docker buildx imagetools create` 拼 manifest list。
- 分发优化靠分层复用、就近仓库、镜像预热；拉取超时先查限速与网络。
- 供应链安全四件事：SBOM、provenance、漏洞扫描、签名验签。
- `insecure-registries` 是内网实验手段，生产一律 TLS；仓库磁盘满要先 GC 再扩盘。
