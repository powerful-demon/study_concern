容器化真正省事的地方不在「会跑」，而在「每次跑出来都一样」。这一章把从提交代码到上线部署的整条镜像流水线串起来，包括缓存、版本、安全与回滚。

## 一条完整的流水线

```text title="从提交到上线"
提交代码
  → CI：lint / 测试
  → docker build（带缓存）
  → 扫描漏洞
  → 推送到私有仓库（不可变 tag + digest）
  → 部署环境拉取镜像
  → 滚动更新 / 回滚
```

每一步都值得自动化，但最容易出问题的是**构建缓存**和**版本标识**。

## CI 里跑 Docker 的两种方式

| 方式 | 说明 | 优缺点 |
| --- | --- | --- |
| Docker-in-Docker（DinD） | 在容器里启动 dockerd | 隔离好，但需要 privileged，慢 |
| 宿主 Docker Socket 挂载 | 把宿主 socket 挂进 CI 容器 | 快，但共享宿主 daemon |
| Kaniko / Buildah | 无 daemon 构建 | 不需要 privileged，适合安全要求高的环境 |

```yaml title="GitHub Actions：用 buildx 构建缓存"
name: build

on:
  push:
    branches: [main]
    tags: ["v*"]

jobs:
  image:
    runs-on: ubuntu-latest
    permissions:
      contents: read
      packages: write
    steps:
      - uses: actions/checkout@v4

      - uses: docker/setup-buildx-action@v3

      - uses: docker/login-action@v3
        with:
          registry: ghcr.io
          username: ${{ github.actor }}
          password: ${{ secrets.GITHUB_TOKEN }}

      - id: meta
        uses: docker/metadata-action@v5
        with:
          images: ghcr.io/${{ github.repository }}
          tags: |
            type=sha
            type=semver,pattern={{version}}

      - uses: docker/build-push-action@v6
        with:
          push: true
          tags: ${{ steps.meta.outputs.tags }}
          labels: ${{ steps.meta.outputs.labels }}
          cache-from: type=gha
          cache-to: type=gha,mode=max
```

上面的关键点：

- `setup-buildx-action` 创建专用 builder，才能真正用缓存导出；
- `metadata-action` 自动生成 `sha-xxxx` 与语义化版本 tag；
- `cache-from/to: type=gha` 用 GitHub 的缓存，CI 之间共享层。

## 把 git commit 写进镜像

出问题时最想知道「这个镜像是哪次提交」。最省事的方式是构建参数 + OCI label：

```dockerfile title="Dockerfile"
ARG GIT_SHA=unknown
ARG BUILD_TIME=unknown
LABEL org.opencontainers.image.revision="${GIT_SHA}" \
      org.opencontainers.image.created="${BUILD_TIME}"
```

```bash title="构建时传入"
docker build \
  --build-arg GIT_SHA=$(git rev-parse --short HEAD) \
  --build-arg BUILD_TIME=$(date -u +%FT%TZ) \
  -t registry.example.com/team/api:sha-$(git rev-parse --short HEAD) .
```

## 镜像版本策略

| 策略 | 例子 | 优点 | 缺点 |
| --- | --- | --- | --- |
| latest | `api:latest` | 简单 | 不可追溯，回滚困难 |
| 语义化 | `api:1.4.0` | 可读 | 需要约定与维护 |
| commit sha | `api:sha-3f9a1c2` | 唯一、可追溯 | 不可读 |
| digest | `api@sha256:...` | 绝对不可变 | 难记 |
| 日期 + 序号 | `api:2026.12.05-3` | 按发布排序 | 需要自动化 |

**推荐**：每次构建打一个 `sha-xxxx` tag，正式发布同时打语义化 tag，部署时用 digest 固定。

## 多阶段构建在 CI 中的收益

```dockerfile title="一份典型的多阶段 Dockerfile"
FROM node:24-alpine AS deps
WORKDIR /app
COPY package*.json ./
RUN npm ci --omit=dev

FROM node:24-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM node:24-alpine AS runtime
ENV NODE_ENV=production
WORKDIR /app
COPY --from=deps /app/node_modules ./node_modules
COPY --from=build /app/dist ./dist
USER node
CMD ["node", "dist/main.js"]
```

CI 侧只要 `docker build` 一次，所有阶段都会被解析；缓存命中时跳过 deps 与 npm ci，直接做最后一次 `COPY` 与 `RUN build`。

## 从构建到部署

```bash title="部署侧拉取"
docker pull registry.example.com/team/api@sha256:...
docker compose up -d --no-build api
```

`--no-build` 很关键：保证部署用的是仓库里的镜像，而不是现场构建出来的「差不多」的镜像。

滚动更新（Swarm 或 compose 的 `update_config`）：

```yaml title="compose 的更新策略"
services:
  api:
    image: registry.example.com/team/api:1.4.0
    deploy:
      replicas: 3
      update_config:
        parallelism: 1
        delay: 10s
        failure_action: rollback
```

## 回滚

| 层级 | 方式 |
| --- | --- |
| 镜像 | 部署上一个 tag/digest |
| 应用配置 | 配置中心或 compose 文件回退 |
| 数据库 | 迁移必须向后兼容，回滚时保留旧列 |

回滚的前提是：**镜像不可变、数据库迁移可兼容**。这两条没做到，所谓「一键回滚」都是假的。

## 安全与合规

```bash title="构建产物里要带 SBOM 与来源"
docker buildx build \
  --provenance=true \
  --sbom=true \
  --push -t registry.example.com/team/api:1.4.0 .
```

| 检查 | 工具 |
| --- | --- |
| 镜像漏洞扫描 | `docker scout`、Trivy、Grype |
| 基础镜像过期 | 定期重建、依赖更新 |
| 密钥泄露 | 不在 Dockerfile 里放密钥，用 build secret |
| 许可证 | 扫描 `SPDX` 清单 |
| 准入 | 仓库里只允许通过扫描的镜像 |

```bash title="扫描示例"
docker scout cves registry.example.com/team/api:1.4.0
trivy image --severity HIGH,CRITICAL registry.example.com/team/api:1.4.0
```

CI 里把高危漏洞设为阻断条件，修复靠定期重建镜像（基础镜像打补丁）。

## 小结

- 流水线：测试 → 构建（带缓存）→ 扫描 → 推送 → 部署；
- CI 里用 buildx + 缓存导出，跨流水线复用层；
- git sha 与 OCI label 让镜像可追溯到提交；
- 版本策略：每次构建打 sha tag，部署时用 digest 固定；
- 部署用 `--no-build`，保证用仓库镜像；
- 回滚依赖不可变镜像 + 向后兼容的迁移；
- 构建时产出 SBOM 与 provenance，扫描高危漏洞并阻断。

下一章讲生产化实践：镜像与容器的十二条规范。
