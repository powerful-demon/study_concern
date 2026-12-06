Docker 29 里 `docker build` 背后默认就是 BuildKit，`DOCKER_BUILDKIT=0` 那套旧构建器已经不在讨论范围。很多人日常只用到了它的构建引擎，却没用到它真正省时间的能力：缓存挂载、密钥挂载、多平台构建、结果导出。这些是 Dockerfile 里写 `ARG` 和 `RUN` 装不出来的东西。

这一章按「构建器是对象」这个视角来组织：先管构建器，再用它的挂载与输出能力，最后是 CI 里的缓存放哪、失败怎么查。

## BuildKit 是什么

BuildKit 是 Docker 的下一代构建器，与传统构建器相比：

- **并行构建**：没有依赖关系的阶段同时跑，多阶段构建明显更快。
- **更好的缓存**：基于文件内容的校验和而不是修改时间来决定缓存，并且能跨构建器、跨机器传输缓存。
- **`--mount` 挂载**：`RUN` 指令可以挂载缓存目录、密钥、SSH 代理，密钥不落进镜像层。
- **lazy pull**：依赖远程快照的镜像，能在拉取全部层之前就开始构建，缩短首次构建等待。

`docker build` 是 `docker buildx build` 的别名（在默认构建器上运行时），两者参数一致。要使用完整能力（多平台、多输出、缓存导出），显式用 `docker buildx build`。

和旧构建器的对比，用一张表说清差异：

| 能力 | 传统构建器 | BuildKit |
| --- | --- | --- |
| 默认状态 | 已移除 | Docker 29 默认 |
| 阶段并行 | 不支持 | 支持 |
| 缓存键依据 | 文件修改时间 | 文件内容校验和 |
| 缓存导出到仓库 | 不支持 | `--cache-to type=registry` |
| 密钥挂载 | 只能用 ARG 或 COPY | `--mount=type=secret` |
| 多平台单次构建 | 不支持 | `--platform` 多个值 |
| 非镜像输出 | 不支持 | `--output type=local/tar/oci` |
| 构建日志 | 简单行输出 | `--progress=plain` 或 tty |

旧版 `DOCKER_BUILDKIT=0` 的环境变量已经不再影响默认行为，遇到构建报错先怀疑 Dockerfile 本身，而不是切换构建器。

坑在这里：BuildKit 的缓存默认存在构建器自己的存储里，`docker system prune` 不一定清掉它，后面单独讲 `docker buildx du`。

## 构建器管理

BuildKit 构建器是一个独立对象，「默认构建器」随 Docker 守护进程提供，也可以创建额外的容器化构建器。

```bash title="builder.sh"
# 看有哪些构建器
docker buildx ls

# 创建一个 docker-container 驱动的构建器，支持多平台与缓存导出
docker buildx create --name mybuilder --driver docker-container \
  --driver-opt network=host --use

# 查看某个构建器的详情（驱动、平台、节点）
docker buildx inspect --bootstrap mybuilder

# 切换当前构建器 / 指定某次构建用哪个
docker buildx use default
docker buildx build --builder mybuilder -t app:dev .
```

驱动对比：

| 驱动 | 说明 | 适用 |
| --- | --- | --- |
| `docker` | 默认，内嵌在守护进程里 | 本机日常构建 |
| `docker-container` | 独立容器运行 BuildKit 守护进程 | 多平台、缓存导出、`--load` 多次 |
| `kubernetes` | 构建任务跑在 K8s 集群里 | 集群内大型构建 |
| `remote` | 连接远程 `buildkitd`（`docker buildx create --driver remote --name ci --node ci-buildkit --endpoint tcp://10.0.0.5:1234`） | 团队共享构建缓存 |

`docker` 驱动不支持 `--cache-to type=registry` 和部分 `--output` 组合，需要这些能力就换成 `docker-container`。另外 `docker` 驱动构建完镜像自动进本地镜像库，`docker-container` 驱动的产物必须 `--load` 或 `--push` 才算完成。

## 缓存挂载

`RUN --mount=type=cache` 把一个宿主机（构建器侧）的目录挂进这一步，`RUN` 产生的缓存文件不写进镜像层，下一次构建还能复用。

```dockerfile title="Dockerfile"
# npm 缓存：registry 下载的包进缓存目录，不走镜像层
RUN --mount=type=cache,target=/root/.npm \
    npm ci --prefer-offline --no-audit

# pip 缓存
RUN --mount=type=cache,target=/root/.cache/pip \
    pip install --no-cache-dir -r requirements.txt

# apt 缓存：/var/cache/apt 与索引目录都可挂
RUN --mount=type=cache,target=/var/cache/apt,sharing=locked \
    --mount=type=cache,target=/var/lib/apt/lists,sharing=locked \
    apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
```

注意点：

- `sharing=locked` 让并发的两个构建排队使用同一个缓存目录，apt 必须这样，否则会报锁冲突。
- 用了缓存挂载后，镜像里不应再残留缓存目录，所以 apt 那句 `rm -rf` 依然保留；`/root/.npm` 之类因为处于挂载层，`RUN` 结束后自然不在镜像里。
- 缓存目录的 key 由 `target` 与 `id` 决定，`uid`/`gid` 可以指定属主。

## 密钥与 SSH

把 token、私钥放进 `ARG` 或 `COPY` 都会留在镜像历史里。BuildKit 提供两种临时挂载，**只在构建期间可见，不进入任何层**。

```dockerfile title="Dockerfile"
# secret 挂载：默认在 /run/secrets/<id>，可读
RUN --mount=type=secret,id=npmrc,target=/root/.npmrc \
    npm ci --prefer-offline

# ssh 挂载：使用宿主机或 CI 已注册的 SSH 代理，拉私有 git 仓库
RUN --mount=type=ssh \
    git clone git@github.com:org/private-repo.git /src
```

构建时传入：

```bash title="build-with-secrets.sh"
# 从文件提供 secret
docker buildx build \
  --secret id=npmrc,src=$HOME/.npmrc \
  -t app:dev .

# 从环境变量提供（CI 常用，注意别写进日志）
docker buildx build \
  --secret id=npmrc,env=NPMRC \
  -t app:dev .

# 启用 SSH 转发
docker buildx build --ssh default -t app:dev .
```

比把密钥写进 `ARG` 安全在哪：`ARG` 的值会写进构建元数据，`docker history image` 可见；`--mount=type=secret` 的内容只存在于这一步的临时挂载里，层里没有任何痕迹。**唯一要注意的是别在 `RUN` 里把 secret 内容复制到非挂载路径**，比如 `cp /run/secrets/npmrc /root/`，那它就实体化进镜像了。

::: tip CI 里 secret 的常见来源
GitHub Actions 用 `--secret id=npmrc,env=NODE_AUTH_TOKEN` 配合 `env:` 注入；GitLab CI 用文件型变量，`--secret id=npmrc,src=$CI_PROJECT_DIR/.npmrc`。两种都不需要把文件提交进仓库。
:::

## 输出：不只是镜像

传统构建的产物只能变成本地镜像。BuildKit 支持把结果导出成多种格式。

```bash title="output.sh"
# 本地目录，适合编译产物、静态站点
docker buildx build --target build --output type=local,dest=./out .

# tar 包，方便归档或跨环境搬运
docker buildx build --output type=tar,dest=app.tar .

# 导出到本地镜像库（docker-container 驱动必须显式 load）
docker buildx build --load -t app:dev .

# OCI 格式镜像夹，可直接交给签发、扫描工具
docker buildx build --output type=oci,dest=app.oci.tar .

# 推到仓库，不落本地
docker buildx build --push -t registry.example.com/team/app:1.0.0 .
```

`--target` 与 `--output` 组合是 CI 里很实用的模式：多阶段 Dockerfile 里的 `build` 阶段产出静态文件，`--target build --output type=local` 直接拿到目录，不必为「构建产物」单独造镜像。

`type=docker` 是默认值，只在 `docker` 驱动下自动生效；`docker-container` 驱动下必须写 `--load` 或 `--output type=docker`。

输出类型的选择可以按用途记：

| type | 产物 | 典型用途 |
| --- | --- | --- |
| `docker` | 本地镜像库中的镜像 | 本机开发运行 |
| `oci` | OCI 镜像夹 tar | 签名、扫描、离线搬运 |
| `local` | 本地目录树 | 编译产物、静态站点 |
| `tar` | 单文件 tar | 归档与传输 |
| `registry` | 推送的镜像 | CI 发布 |

`--push` 等价于 `--output type=registry`。`--load` 与 `--push` 可以同时用，但多平台时不支持 `--load`。

## 多平台构建

一个镜像要同时跑在 x86 服务器和 Apple Silicon、ARM 服务器上，就要产出多架构镜像。

```bash title="multiarch.sh"
# 建立支持多平台的构建器（bootstrap 会拉起容器并注册 QEMU）
docker buildx create --name multi --driver docker-container --use
docker buildx inspect --bootstrap

# 一次构建两个平台并推送，生成一个 manifest list
docker buildx build \
  --platform linux/amd64,linux/arm64 \
  -t registry.example.com/team/app:1.0.0 \
  --push .

# 只构建本机架构并加载到本地
docker buildx build --platform linux/amd64 --load -t app:dev .
```

为什么跨平台构建必须 `--push`：多架构结果本身是一个 manifest list，它引用多个子 manifest，本地镜像库没法存放这种「一个名字多个平台」的结构。所以 `--platform` 多值时只能用 `--push`，或 `--output type=oci` 导出成文件。

QEMU 与 builder 配置：非本机构架是在构建器容器里用 QEMU 模拟执行的，慢但不用额外硬件。`docker-container` 驱动在 `--bootstrap` 时自动注册模拟器。构建特别大时，可以在 builder 配置里用 `BUILDKIT_MULTI_PLATFORM` 或直接为每个平台准备原生构建节点：

```ini title="buildkitd.toml"
[worker.oci]
  max-parallelism = 4

[registry."registry.example.com"]
  http = false
  insecure = false
```

```bash title="builder-with-config.sh"
docker buildx create --name multi --driver docker-container \
  --config buildkitd.toml --use
```

## 构建参数与自动注入变量

BuildKit 自动注入一组平台相关变量，可以在 Dockerfile 里直接使用：

| 变量 | 含义 | 示例值 |
| --- | --- | --- |
| `BUILDPLATFORM` | 执行构建的机器平台 | `linux/amd64` |
| `BUILDARCH` | 执行构建的架构 | `amd64` |
| `TARGETPLATFORM` | 目标产物平台 | `linux/arm64` |
| `TARGETOS` | 目标操作系统 | `linux` |
| `TARGETARCH` | 目标架构 | `arm64` |
| `TARGETVARIANT` | 架构变体 | `v7` |

交叉编译的生产写法：编译阶段用构建机架构本地执行，产物输出到目标平台，运行阶段用目标架构的基础镜像。

```dockerfile title="Dockerfile"
# 编译阶段在构建机架构上执行，避免 QEMU 模拟
FROM --platform=$BUILDPLATFORM golang:1.23 AS build
ARG TARGETOS
ARG TARGETARCH
WORKDIR /src
COPY go.mod go.sum ./
RUN go mod download
COPY . .
RUN CGO_ENABLED=0 GOOS=$TARGETOS GOARCH=$TARGETARCH \
    go build -trimpath -ldflags="-s -w" -o /out/app ./cmd/app

# 运行阶段用目标平台的基础镜像
FROM gcr.io/distroless/static-debian12:nonroot
COPY --from=build /out/app /app
ENTRYPOINT ["/app"]
```

普通自定义参数用 `--build-arg` 传入，Dockerfile 里必须有对应 `ARG` 声明，否则被静默忽略。

```bash title="build-arg.sh"
docker buildx build \
  --build-arg NODE_VERSION=22.12 \
  --build-arg APP_VERSION=1.4.2 \
  -t app:1.4.2 .
```

## 构建加速

加速的核心是「让缓存命中，且缓存放能复用的地方」。

1. **分层缓存**：Dockerfile 顺序按第 05 章的规则排，变化少在前。
2. **`--cache-to` / `--cache-from`**：把构建缓存推到镜像仓库，CI 每次跑新的 runner 也能命中上次的缓存。
3. **缓存挂载**：npm/pip/apt 的下载缓存走 `--mount=type=cache`，跨构建复用。
4. **不要把 `node_modules` 复制进去**：宿主机依赖与镜像内平台不一致，`COPY node_modules` 会让缓存失效，还可能带进错误架构的二进制。

```bash title="ci-build.sh"
CACHE=registry.example.com/team/app:buildcache
docker buildx build \
  --builder mybuilder \
  --cache-from type=registry,ref=$CACHE \
  --cache-to type=registry,ref=$CACHE,mode=max \
  --platform linux/amd64,linux/arm64 \
  -t registry.example.com/team/app:${GIT_SHA} \
  --push .
```

`mode=max` 会缓存中间阶段（多阶段构建时各阶段都缓存），`mode=min` 只缓存最终阶段用到的层。CI 里跨流水线缓存用 `max`，代价是缓存对象更大。

::: note 缓存挂载与分层缓存是两件事
`--mount=type=cache` 缓存的是 `RUN` 内部的下载物，不进镜像、也不进镜像仓库缓存；`--cache-to type=registry` 缓存的是镜像层，可以跨机器。两者互补：前者省下载，后者省构建。
:::

## 缓存命中率的读法

想知道到底哪一步没命中缓存，光看时长不靠谱，看日志里的 `CACHED` 标记。

```bash title="cache-hit.sh"
# 统计命中与重跑
docker buildx build --progress=plain -t app:dev . > build.log 2>&1
grep -c "CACHED" build.log
grep -c "RUN " build.log

# 把某一步的校验和单独打印出来，对比两次构建是否一致
docker buildx build --progress=plain --target build -o type=local,dest=./out .

# 检查构建上下文大小，上下文越大传输越慢
du -sh . --exclude=node_modules
```

典型症状与原因：

- 第一步 `COPY` 就失效：`.dockerignore` 里混进了会被频繁修改的文件，或 `COPY . .` 拷贝了 `dist`、日志。
- 依赖安装每次都跑：lockfile 没先单独复制，或 `package-lock.json` 没有被 `.dockerignore` 之外的东西干扰。
- 系统依赖每次都装：`apt-get install` 里写了会变动的版本号，或者把 `apt-get update` 拆成了独立层。
- 同一份代码两次构建结果不同：Dockerfile 里用了时变的 `RUN date`、`git clone` 不带固定 commit。

::: tip 用 --target 分段验证
多阶段 Dockerfile 逐段构建比整镜像快得多：`docker buildx build --target deps`、`--target build`，先确认依赖缓存稳定，再看运行阶段。CI 里也可以按阶段并行分发到不同机器。
:::

## 构建失败排查

```bash title="debug.sh"
# 完整日志，不用折叠刷屏
docker buildx build --progress=plain -t app:dev . 2>&1 | tee build.log

# 从失败的那一步开始看
grep -n "ERROR" build.log

# 完全不用缓存，判断是不是缓存污染
docker buildx build --no-cache -t app:dev .

# 指定阶段停住，进入镜像调试
docker buildx build --target build -t app:debug . && \
  docker run --rm -it app:debug sh

# 看构建缓存占了多少，按需清理
docker buildx du
docker buildx prune --filter until=168h
docker buildx prune --all
```

::: warn --no-cache 会清零构建缓存
`--no-cache` 只影响当前这次构建的缓存命中，但配合 `docker buildx prune --all` 会把整个构建器的缓存删掉，CI 上有 registry 缓存还好，本地就是把几十分钟下载重新做一遍。排查时先 `--no-cache`，确认问题再清缓存。
:::

常见失败与判断：

- 某一步 `RUN` 报找不到文件：上一步 `COPY` 没复制进来，或路径相对的是 `WORKDIR` 而不是上下文。
- 多平台构建报 `exec format error`：没启用 QEMU 或没有 `--bootstrap`。
- `--push` 报认证失败：构建器容器内没有凭据，`docker login` 后需 `docker buildx create ... --driver-opt` 或重新登录一次。
- 缓存命中率奇怪：检查 `.dockerignore`，尤其是把 lockfile 忽略掉了。

::: key BuildKit 的四个杠杆
缓存挂载省下载、secret/ssh 挂载省密钥泄漏、`--platform` 出多架构、`--cache-to type=registry` 让 CI 复用缓存。四个都配上，构建时间通常能砍掉一半以上。
:::

## 小结

- Docker 29 的 `docker build` 默认走 BuildKit，`docker buildx build` 提供完整能力。
- 构建器是独立对象：`buildx ls/create/use/inspect`，多平台与缓存导出要用 `docker-container` 驱动。
- `RUN --mount=type=cache` 缓存下载物不进镜像，apt 缓存要加 `sharing=locked`。
- `--mount=type=secret` 与 `--mount=type=ssh` 替代把密钥写进 `ARG`。
- `--output` 支持 local、tar、oci、docker 与 push，`--target` 配合可只产出构建阶段结果。
- 多平台用 `--platform`，多值时只能 `--push` 或导出 OCI；交叉编译靠 `--platform=$BUILDPLATFORM` 与 `TARGETOS/TARGETARCH`。
- CI 里用 `--cache-from/--cache-to type=registry` 跨机器复用缓存，`--progress=plain` 与 `docker buildx du` 用于排查与清理。
