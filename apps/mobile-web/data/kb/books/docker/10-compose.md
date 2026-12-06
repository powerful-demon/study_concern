## Docker Compose

一个 Web、一个 API、一个数据库、一个缓存，四条 `docker run` 越来越长：端口映射、网络名字、环境变量全靠手工对齐，换台机器就从头再来。Compose 把多容器应用的全部描述写进一份 `compose.yaml`，一条命令拉起、停止、重建，再换机器只需要带上这几个文件。

它的定位是**单机多容器编排**：一个项目对应一台宿主机上的一组容器。开发环境几乎人人用，小规模生产部署也常见。边界一句话说清：需要跨多台机器调度、节点故障自动迁移时，该上 Swarm 或 Kubernetes，Compose 管不了机器之外的调度。

### 版本与叫法

| 项目 | 现状 |
| --- | --- |
| 命令 | `docker compose`（Compose v2/v5，Docker CLI 插件） |
| 旧命令 | `docker-compose`（v1）已停止支持，别再写进脚本 |
| 文件 | 默认 `compose.yaml`，也认 `compose.yml` |
| 顶层字段 | `services`、`networks`、`volumes`、`configs`、`secrets`、`name` |
| 构建 | `build:` 走 BuildKit，由 buildx 完成 |
| 与 Swarm | `deploy:` 在 `docker stack deploy` 下生效，单机 `up` 只取资源限制 |

坑在这里：网上大量教程仍是 v1 语法（顶层 `version: "3"`、`docker-compose up`）。新版本里 `version:` 已废弃，写了只会看到警告。

::: note Compose v2 与 v5
`docker compose version` 显示的是插件版本。v2 起 Compose 是独立的 Go 项目，v5 沿用同一命令形态，配置字段向后兼容。脚本里统一写 `docker compose`。
:::

### compose.yaml 顶层结构

```yaml title="compose.yaml（骨架）"
name: shop

services:
  web:
    image: nginx:stable-alpine
    ports:
      - "8080:80"
    networks:
      - front

  api:
    build:
      context: ./api
    networks:
      - front
      - back

networks:
  front:
  back:
    internal: true

volumes:
  pgdata:

configs:
  nginx_conf:
    file: ./nginx/default.conf

secrets:
  db_password:
    file: ./secrets/db_password.txt
```

每个顶层字段各自负责一件事：

- `name`：项目名，决定容器、网络、卷的名字前缀。默认取目录名，`COMPOSE_PROJECT_NAME` 可以覆盖。
- `services`：必填，一个服务对应一组用同一份配置启动的容器。
- `networks`：自定义网络。不声明也有一个默认网络，所有服务自动加入；想要分区就得显式声明。
- `volumes`：命名卷（named volume），由 Docker 管理，容器重建后数据还在。
- `configs`：非敏感配置文件，只读挂进容器，默认在 `/run/configs/<名字>`。
- `secrets`：敏感数据，挂进容器 `/run/secrets/<名字>`，不进镜像层，也不出现在 `inspect` 的环境变量里。

```bash title="terminal"
cd shop
docker compose config --quiet   # 语法与变量插值校验，无输出即通过
docker compose config           # 打印插值、合并后的最终配置
```

排查配置问题先跑 `config`，比 `up` 失败后回头猜快得多。

### 常用服务字段

| 字段 | 作用 | 常见坑 |
| --- | --- | --- |
| `image` | 拉取或复用镜像，尽量固定 tag | 用 `latest` 会让重跑结果不一致 |
| `build` | 从源码构建，`context` 配 `dockerfile` | 上下文写成 `.` 会把依赖目录一起发过去 |
| `ports` | 宿主端口映射，写成 `宿主:容器` | 端口被占，`up` 直接报 bind 失败 |
| `expose` | 只在服务网络内可见，不占宿主端口 | 写了 `expose` 也不能从宿主访问 |
| `environment` | 直接写变量，支持 `K=V` 与只写 `K` | 只写 `K` 时从宿主环境或 `.env` 取值 |
| `env_file` | 从一个或多个文件批量注入变量 | 文件不存在时容器起不来 |
| `volumes` | 命名卷或 bind mount | 路径写错会静默新建一个空目录 |
| `depends_on` | 启动顺序依赖 | 默认只保证**先启动**，不保证就绪 |
| `healthcheck` | 健康检查，含 `test`、`interval` | `test` 要写成数组或 `CMD` 形式 |
| `restart` | `no`、`on-failure`、`unless-stopped`、`always` | 开发时用它容易掩盖崩溃 |
| `command` / `entrypoint` | 覆盖镜像默认命令 | 覆盖 `entrypoint` 会丢掉镜像初始化脚本 |
| `deploy.resources` | 限制与预留的 CPU、内存 | 单机 `up` 只应用 `limits` 部分 |

`command` 与 `entrypoint` 记住一条：Dockerfile 里 `ENTRYPOINT` 是入口程序，`CMD` 是默认参数。Compose 覆盖 `entrypoint` 是**替换**入口，只想追加参数就只写 `command`。

### 完整示例：web + api + postgres + redis

```ini title=".env"
# 主机端口与镜像版本，compose.yaml 里用 ${变量} 插值
WEB_PORT=8080
API_TAG=1.4.2
POSTGRES_DB=shop
POSTGRES_USER=shop
POSTGRES_PASSWORD=change-me-in-real-deploy
REDIS_PASSWORD=redis-local-pass
```

```yaml title="compose.yaml"
name: shop

services:
  web:
    image: nginx:stable-alpine
    ports:
      - "${WEB_PORT:-8080}:80"
    volumes:
      - ./nginx/default.conf:/etc/nginx/conf.d/default.conf:ro
    networks:
      - front
    depends_on:
      api:
        condition: service_healthy
    restart: unless-stopped
    deploy:
      resources:
        limits:
          cpus: "0.50"
          memory: 128M

  api:
    build:
      context: ./api
      dockerfile: Dockerfile
    image: registry.example.com/shop/api:${API_TAG}
    environment:
      APP_ENV: prod
      DATABASE_HOST: db
      DATABASE_NAME: ${POSTGRES_DB}
      DATABASE_USER: ${POSTGRES_USER}
      DATABASE_PASSWORD_FILE: /run/secrets/db_password
      REDIS_PASSWORD: ${REDIS_PASSWORD}
    env_file:
      - ./api/app.env
    expose:
      - "3000"
    networks:
      - front
      - back
    depends_on:
      db:
        condition: service_healthy
      cache:
        condition: service_healthy
    healthcheck:
      test: ["CMD", "curl", "-fsS", "http://127.0.0.1:3000/healthz"]
      interval: 10s
      timeout: 3s
      retries: 5
      start_period: 20s
    secrets:
      - db_password
    restart: unless-stopped

  db:
    image: postgres:16-alpine
    environment:
      POSTGRES_DB: ${POSTGRES_DB}
      POSTGRES_USER: ${POSTGRES_USER}
      POSTGRES_PASSWORD_FILE: /run/secrets/db_password
    secrets:
      - db_password
    volumes:
      - pgdata:/var/lib/postgresql/data
    networks:
      - back
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U ${POSTGRES_USER} -d ${POSTGRES_DB}"]
      interval: 5s
      timeout: 3s
      retries: 10
    restart: unless-stopped

  cache:
    image: redis:7-alpine
    command: ["redis-server", "--requirepass", "${REDIS_PASSWORD}"]
    volumes:
      - redisdata:/data
    networks:
      - back
    healthcheck:
      test: ["CMD-SHELL", "redis-cli -a $$REDIS_PASSWORD ping | grep PONG"]
      interval: 5s
      timeout: 3s
      retries: 10
    restart: unless-stopped

networks:
  front:
  back:
    internal: true

volumes:
  pgdata:
  redisdata:

secrets:
  db_password:
    file: ./secrets/db_password.txt
```

几处细节单独说明：

- `environment` 里的值优先于 `env_file`，同名变量以 `environment` 为准。
- `${WEB_PORT:-8080}` 带默认值；`${API_TAG:?需要设置}` 在值缺失时直接报错退出，适合必填项。
- `POSTGRES_PASSWORD_FILE` 让官方镜像从文件读密码，配合 `secrets` 避免密码落在环境变量里。
- 健康检查里的 `$$` 是转义：Compose 先做插值，`$$` 才会把 `$REDIS_PASSWORD` 原样交给 shell。
- `db` 与 `cache` 只挂 `back` 网络，`front` 上的 `web` 根本解析不到它们，这就是最小的网络隔离。

::: warn 数据库大版本别直接换镜像
`postgres` 跨大版本升级时数据目录格式不兼容。先 `docker compose exec db pg_dump -U shop shop > shop.sql` 导出，再换镜像。直接改 tag 再 `up`，容器会反复崩溃重启。
:::

### 日常命令

```bash title="terminal"
docker compose up -d                    # 后台拉起全部服务
docker compose up -d --build            # 先重建镜像再启动
docker compose -f compose.yaml -f compose.prod.yaml up -d
docker compose ps                       # 列出本项目的容器与端口
docker compose logs -f api              # 跟踪单个服务日志
docker compose exec api sh              # 在运行中的容器里开 shell
docker compose run --rm api npm test    # 一次性任务容器，退出即删
docker compose restart api              # 只重启，不重建
docker compose down                     # 停止并删除容器与网络
docker compose down -v                  # 再删命名卷，数据一起清掉
```

几个容易混淆的边界：

- `up` 会按配置变更重建容器；只改了镜像内容时要加 `--build`。
- `exec` 要求容器正在运行；`run` 会另起一个一次性容器，`--rm` 跑完即删。
- `down` 默认保留命名卷，这就是「删了容器数据还在」的原因，也是 `down -v` 危险的原因。

::: danger down -v 不可逆
`docker compose down -v` 会删除项目下所有命名卷，本地数据库、缓存、上传文件全部消失。生产机上把这条命令写进脚本前，先确认备份链路是通的。
:::

### compose watch：开发热更新

改一行代码就要 `--build` 重建，迭代太慢。`watch` 在源码变化时按规则同步文件或自动重建。

```yaml title="compose.yaml（只截 services.api）"
services:
  api:
    build:
      context: ./api
    develop:
      watch:
        - action: sync
          path: ./api/src
          target: /app/src
          ignore:
            - node_modules/
        - action: rebuild
          path: ./api/package.json
```

```bash title="terminal"
docker compose watch
docker compose up --watch
```

`sync` 把改动文件直接拷进容器，适合解释型语言；`rebuild` 只在依赖清单变化时重建镜像。两个动作别写反，把 `rebuild` 挂在源码目录上会让你等到怀疑人生。

### profiles 与多环境

调试要的 adminer、mailhog，生产不该出现。`profiles` 给服务打标签，不指定 profile 时这类服务根本不创建。

```yaml title="compose.yaml（调试服务片段）"
services:
  api:
    image: registry.example.com/shop/api:${API_TAG}

  adminer:
    image: adminer:latest
    profiles: ["debug"]
    ports:
      - "8081:8080"
    networks:
      - back

  mailhog:
    image: mailhog/mailhog:latest
    profiles: ["debug"]
    ports:
      - "8025:8025"
```

```bash title="terminal"
docker compose up -d                     # 不启动 adminer、mailhog
docker compose --profile debug up -d     # 带上调试服务
docker compose --profile debug down
```

多环境两种做法，通常混用：

1. `compose.override.yaml` 默认叠加，不用加 `-f`，适合开发机上的本地覆盖（挂源码、开端口）。
2. `-f` 显式组合多个文件，后写的覆盖先写的同名字段，适合 `compose.yaml` 加 `compose.prod.yaml`。

```yaml title="compose.prod.yaml"
services:
  api:
    image: registry.example.com/shop/api:${API_TAG}
    restart: always
    deploy:
      resources:
        limits:
          cpus: "2"
          memory: 1G
  db:
    ports: []
```

```bash title="terminal"
docker compose -f compose.yaml -f compose.prod.yaml config
docker compose -f compose.yaml -f compose.prod.yaml up -d
```

合并语义要记牢：列表字段（`ports`、`volumes`）默认**追加**而不是替换，上面的 `ports: []` 就是在主动清空端口。

### 常见问题

| 现象 | 常见原因 | 处理 |
| --- | --- | --- |
| `api` 连不上 `db:5432` | 两个服务不在同一网络，或服务名写错 | 检查 `networks`，互访用服务名而非容器名 |
| `down` 之后数据没了 | bind mount 指向临时目录，或执行了 `down -v` | 数据库用命名卷；`-v` 前先备份 |
| `up` 成功但应用启动即报连接拒绝 | `depends_on` 只保证启动顺序 | 加 `healthcheck` 与 `service_healthy` |
| 报 `address already in use` 3306 | 宿主已装 MySQL，或另一个项目占了端口 | 换宿主端口，或用 `expose` 不外映射 |
| `down` 之后卷还在 | 命名卷默认保留 | 确认无用后再 `down -v` |
| 构建极慢，上下文几百 MB | context 含 `.git`、依赖目录、日志 | 配 `.dockerignore` 收窄上下文 |

`.dockerignore` 是成本最低的优化：

```text title=".dockerignore"
.git
node_modules
dist
.env
*.log
secrets/
```

命中的文件根本不会发给 BuildKit，上传量和缓存失效概率都明显下降。

::: key 项目前缀决定一切
容器、网络、卷的名字都带项目前缀（默认是目录名）。同一份 `compose.yaml` 在 `a/`、`b/` 两个目录里各 `up` 一次，会得到两套完全独立的数据卷。想共用数据，就显式写固定的 `name:`。
:::

```yaml title="compose.yaml（固定项目名与外部网络）"
name: shop-shared

services:
  api:
    image: registry.example.com/shop/api:${API_TAG}
    networks:
      - shared

networks:
  shared:
    name: shop-shared-net
    external: true
```

```bash title="terminal"
docker network create shop-shared-net
docker compose up -d
docker compose ls            # 列出所有 Compose 项目与状态
docker compose ls -a         # 含未运行的项目
```

排查「端口被谁占了」时，先 `docker compose ls -a` 看看有没有另一个项目还挂着。

### 小结

- Compose 用一份 `compose.yaml` 描述单机多容器应用，`docker compose up -d` 拉起；跨机器调度不归它管。
- v1 的 `docker-compose` 已停止支持，配置里别再写 `version:`，统一用 `docker compose` 与 BuildKit。
- 顶层只有 `services`、`networks`、`volumes`、`configs`、`secrets` 加 `name`；项目名决定资源前缀，改目录名等于换一套数据。
- `depends_on` 默认只管启动顺序，要等依赖就绪必须配 `healthcheck` 与 `condition: service_healthy`。
- 密码走 `secrets` 或 `*_FILE` 变量，配置走 `configs`，`environment` 只放非敏感值。
- `profiles` 隔离调试服务，`compose.override.yaml` 与 `-f` 组合处理多环境；列表字段默认追加，需要清空就显式写空。
- `down` 保留命名卷，`down -v` 直接删数据；出问题先跑 `docker compose config` 看插值后的结果。
- `compose watch` 用 `sync` 同步源码、`rebuild` 重建依赖，省掉大部分手工 `--build`。
