写 Dockerfile 的门槛很低，写好却不容易。同一份能跑通的 Dockerfile，可以让镜像 1.2 GB、每次改一行代码缓存全部失效、以 root 运行、收到 `SIGTERM` 后硬扛 10 秒才被 `SIGKILL`；也可以只有 80 MB、改代码只重建最后一层、非 root 启动、秒级退出。差别几乎全部来自对「每条指令是一层」和「信号由谁接收」这两件事的理解。

下面按指令、缓存、两门语言的生产样例、通用优化、常见错误五个部分展开。基准是 Docker Engine 29 与默认开启的 BuildKit；带 `--mount` 的高级写法放到第 06 章。

## 指令一条条过

### FROM 与基础镜像

`FROM` 是唯一必须出现的指令（`ARG` 之前可以例外）。生产镜像请固定发行版与版本号，不要用漂移的 `latest`。

```dockerfile title="Dockerfile"
# 固定版本，便于复现；多阶段各阶段可以有不同基础镜像
FROM node:22.12-alpine3.21 AS build
FROM gcr.io/distroless/nodejs22-debian12:nonroot AS runtime
```

给阶段起别名（`AS build`）是多阶段构建的基础，后面可以用 `COPY --from=build` 精确取产物。也可以用 `COPY --from=0` 按序号引用，但序号一旦插阶段就会错位，别名更安全。跨仓库拷贝可以直接写镜像名，例如 `COPY --from=nginx:1.27 /etc/nginx/nginx.conf /`。

`FROM --platform=$BUILDPLATFORM` 表示「这一阶段用构建机自身的架构执行」，交叉编译时很有用，见第 06 章。

### ARG 与 ENV 的区别

**`ARG` 只在构建期存在，不进入运行时**；**`ENV` 会写进镜像配置，容器启动时仍然存在**。这是两者最根本的差异。

```dockerfile title="Dockerfile"
# ARG：构建期变量，不落盘；可在 build-arg 中覆盖
ARG NODE_VERSION=22.12
FROM node:${NODE_VERSION}-alpine

# ENV：运行时环境变量，会写进镜像 config，docker inspect 可见
ENV NODE_ENV=production \
    PORT=3000

# 内置代理变量：只在 FROM/RUN 期间生效，不会写进镜像
ARG HTTP_PROXY
ARG HTTPS_PROXY
```

几个坑在这里：

- `ARG` 在 `FROM` 之前的声明只在阶段外部有效，在阶段内使用前必须重新声明。
- `ARG` 里的秘密会留在构建历史和镜像元数据里，`docker history` 能看见。密钥请用 BuildKit 的 secret 挂载，不要用 `ARG`。
- `ENV` 在镜像里可见，不要放密码；改 `ENV` 会让该层及之后的层全部失效。

### WORKDIR

`WORKDIR` 会创建工作目录并作为后续 `COPY`、`RUN`、`CMD` 的基准目录。它比 `RUN cd /app && ...` 更可靠，因为后者只在当前指令内生效。

```dockerfile title="Dockerfile"
WORKDIR /app
# 相对路径基于上一个 WORKDIR，结果是 /app/sub
WORKDIR sub
```

### COPY 与 ADD

`COPY` 只做一件事：把本地文件（或 `--from` 阶段产物）复制进镜像。`ADD` 额外支持自动解压本地 tar 包和远程 URL 下载。**规则很简单：能用 `COPY` 就用 `COPY`。**

```dockerfile title="Dockerfile"
# 先复制依赖清单，利用缓存
COPY package.json package-lock.json ./
# 再复制源码
COPY . /app
# 只复制指定文件，并保持属主
COPY --chown=node:node --chmod=0644 ./config.yaml /app/config.yaml
# 从其他阶段取产物
COPY --from=build /app/dist /app/dist
```

`ADD` 的问题：远程 URL 下载不走缓存校验、不支持私有仓库认证、解压行为隐式。要下载文件就用 `RUN curl -fsSL ...`，这样内容和校验都在你手里。

`COPY` 找不到文件通常不是路径写错，而是 `.dockerignore` 把它排除了，或者构建上下文根本不是你以为的目录。

### RUN：shell 形式与 exec 形式

`RUN` 有两种形式：

- shell 形式 `RUN npm ci`：等价于 `/bin/sh -c "npm ci"`，可以使用管道、变量、通配符。
- exec 形式 `RUN ["npm", "ci"]`：不经过 shell，可直接执行，不解析变量与管道。

```dockerfile title="Dockerfile"
# shell 形式：需要 shell 展开时用
RUN apt-get update && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

# exec 形式：参数确定、不需要 shell 时用
RUN ["python", "-m", "compileall", "-q", "/app"]
```

`RUN` 里同一个逻辑最好合并成一条指令：`apt-get update` 单独一层的话，下次构建可能命中旧的索引，装着装着就 404。

### CMD 与 ENTRYPOINT

这是新手最容易混淆的一对：

- **`ENTRYPOINT` 是容器的主命令，`docker run` 后面的参数会追加到它后面。**
- **`CMD` 是默认参数，一旦 `docker run` 给了参数，`CMD` 整条被替换掉。**

```dockerfile title="Dockerfile"
# exec 形式；ENTRYPOINT 固定命令，CMD 提供默认参数
ENTRYPOINT ["node", "server.js"]
CMD ["--port", "3000"]
```

此时 `docker run myapp --port 8080` 实际执行 `node server.js --port 8080`，实现了「参数穿透」。如果写 `CMD ["node", "server.js"]` 而不写 `ENTRYPOINT`，那么 `docker run myapp --port 8080` 会去把 `node server.js` 整条换成 `--port 8080`，容器直接报错退出。

再看 shell 形式：`CMD node server.js` 等价于 `/bin/sh -c "node server.js"`，PID 1 是 shell，`node` 只是子进程。`docker stop` 发出的 `SIGTERM` 落在 shell 上，很多 shell 不会转发，于是 10 秒后被 `SIGKILL`。**CMD 与 ENTRYPOINT 一律优先写 exec 形式**，信号处理在第 17 章细讲。

覆盖 ENTRYPOINT：`docker run --entrypoint /bin/sh myapp`，调试时非常有用。

### EXPOSE 只是文档

`EXPOSE 3000` 不发布任何端口，它只是元数据加注释，给 `docker run -P` 和镜像使用者看。真正发布端口靠 `docker run -p 8080:3000` 或 compose 的 `ports`。不写 `EXPOSE` 容器一样能对外提供服务。

### VOLUME

`VOLUME ["/data"]` 声明该目录是数据卷。Docker 会为它建立匿名卷，容器删除后数据仍留在宿主机上（除非 `docker rm -v`）。它主要用来提示使用者「这里的数据不随容器走」，但副作用是：**声明 `VOLUME` 之后，同一条 `RUN` 里对它的写入在后续层里看不见**，因为挂载点会遮蔽镜像里的内容。

```dockerfile title="Dockerfile"
# 数据目录，运行时建议用命名卷覆盖
VOLUME ["/app/data"]
```

### USER

`USER` 控制 `RUN`、`CMD`、`ENTRYPOINT` 以哪个 UID/GID 运行。默认是 root。生产镜像应在最后切换为非 root。

```dockerfile title="Dockerfile"
RUN addgroup -S app && adduser -S app -G app
USER app
```

注意：`USER` 之后 `apt-get` 之类的需要 root 的操作会失败，所以安装与建用户在切换之前完成；`COPY --chown` 也要放在需要的位置。

### LABEL

`LABEL` 写镜像元数据，用于追溯来源、负责人、提交号。它本身不增加运行开销，但每改一次就会让该层失效，所以放在 Dockerfile 靠后位置，或用 `--label` 在构建命令行传入。

```dockerfile title="Dockerfile"
LABEL org.opencontainers.image.source="https://git.example.com/team/api" \
      org.opencontainers.image.version="1.4.2" \
      org.opencontainers.image.revision="a1b2c3d"
```

### HEALTHCHECK

`HEALTHCHECK` 让容器有健康状态，`docker ps` 会显示 `healthy` / `unhealthy`。

```dockerfile title="Dockerfile"
HEALTHCHECK --interval=30s --timeout=3s --start-period=20s \
            --retries=3 \
  CMD wget -qO- http://127.0.0.1:3000/healthz || exit 1
```

- `--start-period`：启动宽限期，这段时间内的失败不计入 `--retries`，给慢启动应用用。
- `HEALTHCHECK` 不会自动重启容器，`unhealthy` 只是一个状态；自动重启要配合 Compose 健康和编排平台（Swarm/Kubernetes）的探测。
- 探针本身必须轻，别在健康检查里做重查询。

### STOPSIGNAL

`STOPSIGNAL SIGTERM` 是默认值，告诉 Docker 停容器时发哪个信号。若应用原生监听 `SIGINT` 或其它信号，改这里。`docker stop` 默认等待 10 秒后发 `SIGKILL`，可用 `docker stop -t 30` 延长。

### SHELL

`SHELL ["/bin/bash", "-o", "pipefail", "-c"]` 改变后续 shell 形式 `RUN` 使用的 shell。Debian 系默认是 `/bin/sh -c`，Alpine 是 `/bin/sh`（busybox ash）。需要 `pipefail` 防止管道前半段失败被吞掉。

### ONBUILD

`ONBUILD RUN npm install` 记录一条「以本镜像为基础镜像时自动执行」的指令。它隐式执行、难以调试，基础镜像作者才偶尔用，业务镜像不要用。

## 构建缓存规则

构建缓存的逻辑一句话：**每条指令产生一层，某一层失效后，它之后的所有层全部重新构建**。因此规则只有一个——**把变化少的放前面，变化多的放后面**。

| 顺序 | 内容 | 变化频率 | 位置 |
| --- | --- | --- | --- |
| 1 | 基础镜像 | 极低 | 最前 |
| 2 | 系统依赖安装（apt/apk） | 低 | 靠前 |
| 3 | 依赖清单（package.json 等） | 中 | 依赖清单之后立即 |
| 4 | 依赖安装（npm ci） | 中 | 紧跟清单 |
| 5 | 业务源码 | 高 | 最后 |
| 6 | 元数据 LABEL、启动命令 | 高 | 最末 |

坑在这里：`COPY . .` 写得太早，改一个 README 就会让 `npm ci` 整段重跑。先 `COPY package.json package-lock.json ./`，再 `RUN npm ci`，再 `COPY . .`，这才是标准写法。

`ADD` 和 `COPY` 的缓存键包含文件内容（BuildKit 下是文件校验和，不是 mtime），所以同一份内容重复 copy 命中缓存。

## Node.js 生产 Dockerfile

下面这一份分四段：基础参数、依赖、构建、运行。

```dockerfile title="Dockerfile.node"
# ---- 构建参数 ----
ARG NODE_VERSION=22.12

# ---- 依赖阶段：只装生产依赖 ----
FROM node:${NODE_VERSION}-alpine3.21 AS deps
WORKDIR /app
# 只复制清单，最大化复用缓存
COPY package.json package-lock.json ./
# npm ci 严格按 lockfile 安装，不带 node_modules
RUN npm ci --omit=dev && npm cache clean --force

# ---- 构建阶段：带开发依赖编译 ----
FROM node:${NODE_VERSION}-alpine3.21 AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

# ---- 运行阶段 ----
FROM node:${NODE_VERSION}-alpine3.21 AS runtime
# tini 作为 1 号进程，负责信号转发与僵尸回收
RUN apk add --no-cache tini
WORKDIR /app
ENV NODE_ENV=production \
    PORT=3000
# 复用 deps 阶段的 node_modules，并设置属主
COPY --from=deps --chown=node:node /app/node_modules ./node_modules
COPY --from=build --chown=node:node /app/dist ./dist
COPY --chown=node:node package.json ./
USER node
EXPOSE 3000
HEALTHCHECK --interval=30s --timeout=3s --start-period=15s \
            --retries=3 \
  CMD wget -qO- http://127.0.0.1:3000/healthz || exit 1
ENTRYPOINT ["/sbin/tini", "--"]
CMD ["node", "dist/server.js"]
```

配套的 `.dockerignore`（放在构建上下文根目录）：

```text title=".dockerignore"
.git
.github
node_modules
dist
coverage
*.log
.env
.env.*
Dockerfile*
docker-compose*.yml
.dockerignore
README.md
```

`Dockerfile` 被忽略不影响构建，构建器会单独读取它；但 Dockerfile 里需要 `COPY` 的文件一旦被忽略就会失败。

用 `tini` 还是 `--init`？两者等价：`tini` 写在 Dockerfile 里，镜像自带；`docker run --init` 由 Docker 注入一个 `/dev/init` 的 tini。**推荐 Dockerfile 里带 tini**，因为镜像在任何运行时里都行为一致，不依赖启动命令。

构建与运行：

```bash title="build-and-run.sh"
docker build -t registry.example.com/team/web:1.4.2 -f Dockerfile.node .
docker run --rm -p 3000:3000 --read-only --tmpfs /tmp \
  registry.example.com/team/web:1.4.2
```

## Python 生产 Dockerfile

Python 的坑是依赖安装慢、虚拟环境、系统级编译器要留在运行镜像里。用 `uv` 装依赖，多阶段把 venv 复制进运行镜像，再用 BuildKit 缓存挂载加速。

```dockerfile title="Dockerfile.py"
ARG PYTHON_VERSION=3.13

# ---- 构建阶段：用 uv 装依赖 ----
FROM python:${PYTHON_VERSION}-slim-bookworm AS build
# uv 官方静态二进制
COPY --from=ghcr.io/astral-sh/uv:0.6 \
     /uv /uvx /bin/
ENV UV_COMPILE_BYTECODE=1 \
    UV_LINK_MODE=copy \
    UV_PYTHON_DOWNLOADS=0
WORKDIR /app
# 先装依赖，依赖清单单独复制
COPY pyproject.toml uv.lock ./
RUN --mount=type=cache,target=/root/.cache/uv \
    uv sync --frozen --no-install-project --no-dev
# 再复制源码并安装项目本身
COPY . .
RUN --mount=type=cache,target=/root/.cache/uv \
    uv sync --frozen --no-dev

# ---- 运行阶段：只要 venv 与源码 ----
FROM python:${PYTHON_VERSION}-slim-bookworm AS runtime
RUN groupadd --system app \
    && useradd --system --gid app --create-home app
WORKDIR /app
ENV PATH="/app/.venv/bin:${PATH}" \
    PYTHONUNBUFFERED=1 \
    PYTHONDONTWRITEBYTECODE=1 \
    TZ=UTC
COPY --from=build --chown=app:app /app/.venv /app/.venv
COPY --from=build --chown=app:app /app/app /app/app
USER app
EXPOSE 8000
ENTRYPOINT ["python", "-m", "app.main"]
CMD ["--host", "0.0.0.0", "--port", "8000"]
```

几个细节：

- `PYTHONUNBUFFERED=1` 让日志立刻写 stdout，不然容器日志会卡在缓冲区里。
- `--no-install-project` 与第二次 `uv sync` 分开，是为了改源码时不必重装依赖。
- `uv` 也可以用 `pip install --no-cache-dir` 替代，但 pip 缓存挂载同样有效：`RUN --mount=type=cache,target=/root/.cache/pip pip install -r requirements.txt`。
- `slim-bookworm` 是 glibc 环境，编译型依赖（Python 轮子大多针对 manylinux）兼容性比 Alpine 的 musl 好。

## 通用优化清单

以下与语言无关，照着做能消掉大部分镜像问题。

1. **合并 RUN**：同一逻辑装包放一条，`apt-get update` 与 `apt-get install` 必须在同一条。
2. **清理 apt 缓存**：`rm -rf /var/lib/apt/lists/*`，放在同一个 `RUN` 末尾；分开写等于没删。
3. **固定版本**：基础镜像、系统包、应用依赖都锁版本；`apt-get install -y --no-install-recommends` 减少无关包。
4. **设置时区**：`ENV TZ=Asia/Shanghai` 并安装 `tzdata`（Alpine 需要 `apk add tzdata`；Debian slim 也常需自己装）。只用 `TZ` 而不装 `tzdata`，glibc 会回落到 UTC。
5. **健康检查**：写 `HEALTHCHECK`，并让探针走内网地址 `127.0.0.1`。
6. **非 root**：最后 `USER` 切到普通用户；文件用 `--chown` 赋权。
7. **只用 COPY**：避免 `ADD` 的隐式行为。
8. **精简上下文**：`.dockerignore` 排除 `.git`、`node_modules`、构建产物、密钥文件。

```dockerfile title="Dockerfile"
# 合并 + 清理，中间不要断开
RUN apt-get update \
    && apt-get install -y --no-install-recommends tzdata curl \
    && ln -snf /usr/share/zoneinfo/$TZ /etc/localtime \
    && echo $TZ > /etc/timezone \
    && rm -rf /var/lib/apt/lists/*
```

::: warn 时区只设一行 ENV 往往不生效
`ENV TZ=Asia/Shanghai` 只有在系统装了 tzdata、并且 `/etc/localtime` 正确指向时区文件时才有效。Alpine 基础镜像默认没有 tzdata；Debian slim 有，但最好显式校验：`docker run --rm image date`，输出不是目标时区就说明没生效。
:::

## .dockerignore

它决定哪些文件**不进构建上下文**。构建上下文会整包发给构建器，上下文越小，构建越快；被忽略的文件也不可能被 `COPY` 进去。

除了缩小上下文，它还有一个安全作用：`.env`、私钥、`.npmrc` 里有 token，别让它们进镜像。

```text title=".dockerignore"
# 版本库与编辑器
.git
.gitignore
.vscode
.idea

# 依赖与产物（在镜像里重新安装/构建）
node_modules
**/node_modules
dist
build
__pycache__
*.pyc

# 本地配置与秘密
.env
.env.*
*.pem
*.key
.npmrc

# 无需进镜像的文档与测试
README.md
docs
tests
```

`node_modules` 写进 `.dockerignore` 是排除宿主机依赖，镜像内依赖靠 `npm ci` 重新安装。Dockerfile 里漏了安装步骤，运行时就报「module not found」。

::: note .dockerignore 与 .gitignore 是两套规则
语法相近，但互不影响。`.gitignore` 里加的东西不会自动被构建忽略。反过来，`.dockerignore` 排除了某个文件，`COPY` 就会报 `not found`。排查 `COPY` 失败，先看这个文件。
:::

## 常见 Dockerfile 错误

| 现象 | 常见原因 | 修法 |
| --- | --- | --- |
| `COPY failed: ... not found` | 路径基于上下文根目录，不是 Dockerfile 所在目录 | 用相对上下文的路径，检查 `.dockerignore` |
| `COPY` 明明有文件却说找不到 | `.dockerignore` 排除了它，或上下文传错目录 | 去掉忽略规则，确认 `docker build` 的 `.` 正确 |
| 启动命令被覆盖 | 只写了 `CMD`，`docker run image cmd` 把它替换掉了 | 主命令改用 `ENTRYPOINT`，参数放 `CMD` |
| 容器起不来、日志只有一行报错 | `ENTRYPOINT` 拼错（如 `["node","srever.js"]`） | exec 形式逐项核对可执行文件与路径 |
| 镜像 1 GB 以上 | 单阶段、带源码、带编译器和缓存 | 多阶段构建，`--omit=dev`，清理 apt 缓存 |
| 容器以 root 运行 | 没写 `USER` | 建用户并 `USER`，`COPY --chown` |
| 改一行代码全量重建 | `COPY . .` 在 `RUN install` 之前 | 依赖清单先复制，源码后复制 |
| 停容器要等 10 秒 | shell 形式 CMD，没有 init/tini | exec 形式 + `tini` 或 `--init` |
| 时区还是 UTC | 只设 `TZ`，没装 tzdata | 安装 tzdata 并链接 `/etc/localtime` |

排查顺序建议固定：先 `docker build --progress=plain` 看是哪一步失败，再 `docker run --rm -it image sh` 进去看文件，最后 `docker history image` 看哪层胖。

::: danger 把密钥写进 ARG 或 ENV
`ARG NPM_TOKEN=xxx` 会出现在构建历史和 `docker history` 输出中，推送到仓库后任何人都能读到。`.env` 被 `COPY` 进镜像同样危险。用 BuildKit 的 `--mount=type=secret`，或者干脆在 CI 里通过包管理器认证注入，见第 06 章。
:::

::: key 记住三条
一，每条指令是一层，缓存从第一个变化点开始失效。二，`ENTRYPOINT` 定主命令、`CMD` 定默认参数、exec 形式保住信号。三，非 root、固定版本、清缓存、`.dockerignore`，四件事做全就超过大多数镜像。
:::

## 小结

- `FROM` 固定版本并给阶段起别名，`COPY --from` 精确取产物。
- `ARG` 不进入运行时，`ENV` 会写进镜像；两者都不能放秘密。
- `COPY` 优先于 `ADD`；`COPY` 失败先查 `.dockerignore` 和构建上下文。
- `RUN` 优先合并，`apt-get update` 与 `install` 同层，末尾清 `/var/lib/apt/lists`。
- `ENTRYPOINT` 定命令、`CMD` 定参数，都写 exec 形式；shell 形式会吞掉 `SIGTERM`。
- 缓存排序：基础镜像、系统依赖、依赖清单、依赖安装、源码、元数据。
- 生产镜像必须非 root、带健康检查、带 `tini` 或 `--init`、有精简的 `.dockerignore`。
- 固定版本号与镜像 digest，是后续 CI/CD 与回滚的前提。
