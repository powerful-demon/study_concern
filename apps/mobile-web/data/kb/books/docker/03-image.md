镜像不是「一个打包好的文件」，而是**一组只读层的叠加**。每一条会改动文件系统的 Dockerfile 指令都会产生一层。理解分层，就能解释构建缓存、镜像体积、「为什么删了文件镜像还那么大」这些现象。

## 分层模型

```text title="一个镜像的层"
应用层   COPY dist/ /app/dist        （改动代码时只有这层变）
依赖层   RUN npm ci --omit=dev      （改依赖时才变）
基础层   FROM node:24-alpine        （几乎不变）
```

- 每层是**只读**的，有自己的内容摘要（digest）；
- 多个镜像可以共享同一层，所以第二个镜像拉取很快；
- 容器启动时在最上面加一个**可写层**，所有写操作都落在那里。

```text title="容器的一生"
镜像层（只读，共享）
  └── 可写层（每个容器独立，删除容器即消失）
       └── 进程看到的合并视图（union mount）
```

存储驱动（Linux 上默认 overlay2）负责把这些层「合并」成一个看起来完整的文件系统。

## 查看镜像的分层

```bash title="看镜像信息与层"
docker image inspect nginx:alpine | head -40
docker history nginx:alpine
```

`docker history` 里的 `CREATED BY` 就是每一层的来源指令，`SIZE` 是该层的大小。**看到某条 `RUN` 特别大，就是该优化它的地方。**

## 删除文件不会减小镜像

这是最经典的误区：

```dockerfile title="错误：两个 RUN"
RUN apt-get update && apt-get install -y curl
RUN apt-get clean && rm -rf /var/lib/apt/lists/*
```

第二行删掉的文件，**其实还存在于第一层**里。删除只是在上面加了一层「白障」，底层数据仍然在镜像里。

```dockerfile title="正确：合并到同一条 RUN"
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl \
 && rm -rf /var/lib/apt/lists/*
```

同理，`npm install` 留下的缓存、编译工具的中间产物，都要在**同一个 RUN 里**清理掉。

## 构建缓存

构建时，每条指令都会算一个缓存键（基于指令内容 + 父层的摘要）。**一旦某层的缓存未命中，后面所有层都会失效**。

```text title="缓存失效的方向"
FROM node:24-alpine          ← 命中
WORKDIR /app                 ← 命中
COPY package*.json ./        ← 命中（package.json 没变）
RUN npm ci                   ← 命中
COPY . .                     ← 未命中（源码变了）
RUN npm run build            ← 失效，重新执行
```

所以规律是：**把不常变的东西放前面，常变的东西放后面**。

```dockerfile title="顺序决定缓存命中率"
COPY package.json package-lock.json ./
RUN npm ci
COPY src ./src
RUN npm run build
```

反面写法 `COPY . .` 放在 `RUN npm ci` 之前，改一行前端代码就会重装全部依赖。

| 让缓存失效的写法 | 后果 |
| --- | --- |
| `COPY . .` 太早 | 改任何文件都重装依赖 |
| `RUN apt-get update` 单独一行 | 镜像里缓存过期但不会更新 |
| `ARG VERSION` 放在最前面 | 每次改版本号全部重建 |
| `--no-cache` 滥用 | 构建变慢很多 |

## 镜像地址、tag 与 digest

```text title="镜像名的完整形式"
[docker.io/][library/]nginx:1.29-alpine
└─注册表──┘ └─命名空间┘└─仓库┘└─标签──┘
```

| 写法 | 含义 |
| --- | --- |
| `nginx` | 等价于 `docker.io/library/nginx:latest` |
| `nginx:alpine` | tag 是 `alpine` |
| `ghcr.io/acme/api:1.4.0` | 私有注册表 + 命名空间 |
| `nginx@sha256:abc...` | 固定到 digest，内容不可变 |

::: warn 不要用 latest 部署
`latest` 只是一个普通 tag，会随推送而变化，多台机器上可能拉到不同内容。生产用版本号或 digest，回滚才可控。
:::

## 镜像仓库

| 类型 | 例子 | 说明 |
| --- | --- | --- |
| 公共 | Docker Hub、GHCR、Quay | 免费额度有限制 |
| 云厂商 | 阿里云 ACR、腾讯云 TCR、AWS ECR | 速度快、带扫描与权限控制 |
| 自建 | `registry:2`、Harbor | 内网离线部署，Harbor 能力更完整 |

```bash title="推送镜像"
docker tag myapp:1.0 registry.example.com/team/myapp:1.0
docker login registry.example.com
docker push registry.example.com/team/myapp:1.0
```

仓库与 tag 的完整策略见第 7 章。

## 镜像体积优化

| 手段 | 收益 | 注意 |
| --- | --- | --- |
| 换更小的基础镜像 | 几十到几百 MB | alpine 用 musl，某些原生依赖不兼容 |
| 多阶段构建 | 只保留运行时产物 | 见第 5 章 |
| 合并 RUN 并清理 | 减少无用层 | 清理必须在同一层 |
| `.dockerignore` | 减小构建上下文 | 别把 `node_modules`、`.git` 发过去 |
| 去掉文档与测试 | 几十 MB | 用 `--no-install-recommends` |
| 静态编译 + scratch | 极小 | Go/Rust 常见 |

```bash title="看镜像构成"
docker image inspect myapp:1.0 --format '{{.Size}}'
docker history --human --no-trunc myapp:1.0 | head
```

## 清理磁盘

```bash title="按需清理"
docker system df                      # 镜像/容器/卷/缓存各占多少
docker image prune -f                 # 删悬空镜像（<none>）
docker image prune -a -f              # 删所有没被容器使用的镜像
docker container prune -f
docker builder prune -f               # 清构建缓存
docker system prune -a --volumes -f   # 全清（连同卷，慎用）
```

::: danger 别顺手 system prune --volumes
`--volumes` 会删除所有未被使用的数据卷，数据库数据可能就在里面。生产机器上清理前先 `docker system df` 看清楚。
:::

## 小结

- 镜像是只读层的叠加，容器在顶层加一个可写层；
- 删除文件不会减小镜像，清理必须和安装写在同一个 `RUN` 里；
- 构建缓存从上往下失效，不常变的东西放前面；
- 镜像地址由注册表、命名空间、仓库、tag 组成，生产别用 `latest`；
- 体积优化优先换基础镜像、多阶段构建、清理缓存；
- 清理磁盘前先 `docker system df`，小心 `--volumes`。

下一章讲容器的完整生命周期。
