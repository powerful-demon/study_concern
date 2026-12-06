`uvicorn app.main:app` 能让应用跑起来，但离「上线后不半夜被叫醒」还有一段距离。部署阶段的多数事故不在业务代码里，而在进程模型、代理转发、健康检查和发布顺序上。

这一章按一次真实上线要走的路排：进程怎么开、镜像怎么打、容器怎么编排、代理怎么写、探针查什么、日志和指标往哪送。

## 进程模型：一个 worker 到底能扛多少

一个 Uvicorn 进程就是一个事件循环。所有请求在这个循环里排队，任何一处同步阻塞（同步驱动、`time.sleep`、大文件读进内存）都会卡住整个进程。多 worker 就是多个进程，能吃满多核，代价是内存翻倍、进程间不共享任何状态。

| 方案 | 命令 | 适用 |
| --- | --- | --- |
| Uvicorn 单进程 | `uvicorn app.main:app` | 开发；K8s 里每个 Pod 一个进程 |
| Uvicorn 多进程 | `uvicorn app.main:app --workers 4` | 单机简单部署，Windows 上支持有限 |
| Gunicorn + UvicornWorker | `gunicorn -k uvicorn_worker.UvicornWorker -w 4` | 需要平滑重启、进程管理的传统部署 |
| 多副本 | 编排层扩 `replicas` | 云上首选，滚动更新和故障转移都免费 |

worker 数没有魔法公式。经验值：CPU 密集型取核数的 1–2 倍，I/O 密集型可以到 4 倍，但先算两个上限——数据库连接数是 `workers × (pool_size + max_overflow)`，内存是 `workers × 单进程 RSS`。4 个 worker、每进程 30 个连接就是 120 个，很多云数据库的默认 `max_connections` 只有 100。容器里更推荐 1–2 个 worker 加多个副本，扩缩容交给编排层，别让一个 Pod 里塞 16 个进程。

::: tip 先压测，再定 worker 数
worker 数和 QPS 不是线性关系。用 `wrk` 或 `k6` 对着真实接口压一轮，观察 CPU、P99 和数据库连接数，再决定是加 worker、加副本还是加缓存。压测要连真实数据库，SQLite 或 mock 出来的数字没有参考价值。
:::

::: warn 多 worker 之后，内存状态就不可信了
进程内缓存、限流计数器、WebSocket 连接表、`asyncio.Lock` 都只属于当前 worker。用内存字典做限流，4 个 worker 的实际阈值就是配置值的 4 倍；WebSocket 广播只在连到同一 worker 的客户端之间生效。这些状态要么挪到 Redis，要么改成「每个副本独立可接受」的语义。
:::

## 启动命令与反向代理的关系

```bash title="启动命令"
# 开发：改代码自动重载
fastapi dev app/main.py

# 生产：fastapi-cli 的生产入口，默认不开 reload
fastapi run app/main.py

# 生产：单进程，适合容器里 1 个 worker，或临时排查
uvicorn app.main:app --host 0.0.0.0 --port 8000 \
  --proxy-headers --forwarded-allow-ips="127.0.0.1"

# 生产：多进程，平滑重启
gunicorn app.main:app \
  -k uvicorn_worker.UvicornWorker \
  -w 4 -b 0.0.0.0:8000 \
  --timeout 60 --graceful-timeout 30 \
  --access-logfile -
```

`fastapi run` 是 `fastapi-cli` 的生产入口，默认不开 reload，适合不想记 Uvicorn 参数的小服务；要精细控制超时、worker 数、日志，还是显式写命令。`uvicorn.workers.UvicornWorker` 已被弃用，装 `uvicorn-worker` 包，用 `uvicorn_worker.UvicornWorker`。

三个和代理有关的参数，配错了会出现「本地好好的，线上登录一直跳回登录页」：

- `--proxy-headers`：让 `request.url`、`request.client` 采用 `X-Forwarded-*`。不配的话，应用以为自己跑在 HTTP 上，生成的 https 回跳地址全错。
- `--forwarded-allow-ips`：只填代理的地址（`127.0.0.1` 或内网网段），填 `*` 等于允许任何人伪造来源 IP。
- `--root-path /api`：代理把前缀剥掉再转发时用，让 OpenAPI 里的路径和 `url_for` 补回前缀。

## Dockerfile：镜像越小，事故越少

多阶段构建的目的不是「显得专业」，而是让运行镜像里没有编译器、没有测试依赖、没有 `.git`。层顺序也很关键：依赖装在代码之前，改业务代码不会触发重新装包。

```dockerfile title="Dockerfile"
# syntax=docker/dockerfile:1.7
FROM python:3.12-slim AS builder
WORKDIR /build
RUN python -m venv /venv
ENV PATH="/venv/bin:$PATH" PIP_NO_CACHE_DIR=1
COPY requirements.txt .
RUN pip install --upgrade pip && pip install -r requirements.txt

FROM python:3.12-slim AS runtime
ENV PYTHONUNBUFFERED=1 PYTHONDONTWRITEBYTECODE=1 PATH="/venv/bin:$PATH"
RUN useradd --system --create-home --uid 10001 app
WORKDIR /app
COPY --from=builder /venv /venv
COPY --chown=app:app app ./app
COPY --chown=app:app alembic ./alembic
COPY --chown=app:app alembic.ini ./
USER app
EXPOSE 8000
HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
  CMD python -c "import urllib.request as u;u.urlopen('http://localhost:8000/healthz')"
CMD exec gunicorn app.main:app \
    -k uvicorn_worker.UvicornWorker \
    -w 4 \
    -b 0.0.0.0:8000 \
    --graceful-timeout 30 \
    --access-logfile -
```

`USER app` 不是可选项：容器默认以 root 运行，一旦应用有文件写入漏洞，攻击者拿到的就是容器内的 root。`HEALTHCHECK` 让 Docker 自己知道容器是否可用，`docker ps` 里会显示 `healthy`；K8s 不用它，K8s 有自己的 probe。

```text title=".dockerignore"
.git
.venv
__pycache__
*.pyc
.env
.env.*
tests
docs
*.md
.mypy_cache
.ruff_cache
```

镜像里永远不要出现 `.env`。`ENV` 写进去也不行——`docker history` 能看到每一层的值。

## docker-compose：本地就能复现生产

compose 的价值是让新同事一条命令跑起整套依赖，并且和生产用同样的连接方式。`depends_on` 只保证启动顺序，不保证对方「能用了」；要等数据库真正接受连接，必须配 `healthcheck` 加 `condition: service_healthy`。

```yaml title="docker-compose.yml"
services:
  app:
    build: .
    env_file: [.env]
    ports: ["8000:8000"]
    depends_on:
      db: {condition: service_healthy}
      redis: {condition: service_healthy}
    healthcheck:
      test:
        - CMD-SHELL
        - >-
          python -c "import urllib.request as u;
          u.urlopen('http://127.0.0.1:8000/readyz')"
      interval: 15s
      timeout: 3s
      retries: 5
  db:
    image: postgres:16-alpine
    environment: {POSTGRES_USER: app, POSTGRES_PASSWORD: app, POSTGRES_DB: app}
    volumes: ["pgdata:/var/lib/postgresql/data"]
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U app -d app"]
      interval: 5s
      timeout: 3s
      retries: 10
  redis:
    image: redis:7-alpine
    healthcheck:
      test: ["CMD", "redis-cli", "ping"]
      interval: 5s
      timeout: 3s
      retries: 10
  nginx:
    image: nginx:1.27-alpine
    ports: ["80:80"]
    volumes: ["./deploy/nginx.conf:/etc/nginx/conf.d/default.conf:ro"]
    depends_on:
      app: {condition: service_healthy}
volumes:
  pgdata:
```

`env_file` 只是本地的便利。生产环境用编排层的 secret 或密钥管理服务注入环境变量，不要把一个带真实密码的 `.env` 打进任何镜像或提交到仓库。

## Nginx：把该它做的事交给它

TLS 终止、限流、压缩、静态文件、请求体大小限制，都该在 Nginx 或云负载均衡上做完，应用只处理业务。这样应用重启不会影响证书，换语言也不用重写这些。

```nginx title="deploy/nginx.conf"
upstream api {
    server app:8000;
    keepalive 32;
}

server {
    listen 80;
    server_name api.example.com;
    client_max_body_size 20m;

    gzip on;
    gzip_min_length 1024;
    gzip_types application/json text/css application/javascript;

    location / {
        proxy_pass http://api;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_set_header Connection "";
        proxy_connect_timeout 5s;
        proxy_read_timeout 60s;
    }

    location /ws/ {
        proxy_pass http://api;
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection "upgrade";
        proxy_read_timeout 3600s;
    }
}
```

`proxy_pass http://api;` 不带 URI，路径原样转发；写成 `proxy_pass http://api/;` 会把匹配到的前缀替换掉，`/api/orders` 变成 `/orders`，应用里所有路由都对不上。`Connection ""` 配合 upstream 的 `keepalive` 复用长连接，少了它每个请求都重新握手。WebSocket 必须单独 `location`，`proxy_read_timeout` 要大于应用的心跳间隔，否则连接会被代理静默掐断。

## 配置与密钥

12-Factor 的核心一句话：**配置存在环境里，镜像不分环境**。同一个镜像从测试 promote 到生产，只换注入的环境变量，才能保证测过的就是上线的。

::: key 密钥的生命周期
密钥有三个时刻必须管：注入（只从 secret 管理服务或编排层来）、使用（`SecretStr`，不进日志）、轮换（有明确周期和回滚方案）。`.env` 只用于本地开发，且必须在 `.gitignore` 里；提交过一次就当作泄露，立刻轮换。
:::

## 健康检查：活着和能干活是两件事

存活探针回答「进程还活着吗」，就绪探针回答「能接流量吗」。混用会放大故障：liveness 查数据库，数据库抖一下，所有 Pod 被重启，重启中的实例又加重数据库压力。

| 探针 | 端点 | 回答的问题 | 失败后果 |
| --- | --- | --- | --- |
| liveness | `/healthz` | 进程是否卡死 | 重启容器 |
| readiness | `/readyz` | 依赖是否就绪 | 从 Service 摘流量，不重启 |
| startup | `/healthz` | 启动是否完成 | 暂停其余探针，超时才重启 |

```python title="app/api/health.py"
from fastapi import APIRouter
from fastapi.responses import JSONResponse
from sqlalchemy import text

from app.db.session import engine

router = APIRouter()


@router.get("/healthz", include_in_schema=False)
async def healthz() -> dict[str, str]:
    return {"status": "ok"}


@router.get("/readyz", include_in_schema=False)
async def readyz() -> JSONResponse:
    checks: dict[str, str] = {}
    try:
        async with engine.connect() as conn:
            await conn.execute(text("SELECT 1"))
        checks["db"] = "ok"
    except Exception:
        checks["db"] = "fail"
    healthy = all(v == "ok" for v in checks.values())
    return JSONResponse(status_code=200 if healthy else 503, content={"checks": checks})
```

```yaml title="deploy/deployment.yaml（片段）"
containers:
  - name: api
    image: registry.example.com/orders-api:1.4.0
    livenessProbe:
      httpGet: {path: /healthz, port: 8000}
      periodSeconds: 10
      failureThreshold: 3
    readinessProbe:
      httpGet: {path: /readyz, port: 8000}
      periodSeconds: 5
      timeoutSeconds: 2
    startupProbe:
      httpGet: {path: /healthz, port: 8000}
      failureThreshold: 30
      periodSeconds: 2
    terminationGracePeriodSeconds: 45
```

readiness 要在 1 秒内返回，别在探针里做全表统计或调第三方接口，否则探针本身会变成故障源。启动慢（要等迁移、要预热模型）就用 `startupProbe`，别把 `initialDelaySeconds` 调得很大。

## 优雅关闭

收到 SIGTERM 后，正确的顺序是：停止接受新连接 → 等在途请求结束 → 关闭连接池和外部客户端。Uvicorn 用 `--timeout-graceful-shutdown 30`，Gunicorn 用 `--graceful-timeout 30`，K8s 的 `terminationGracePeriodSeconds` 要比它大几秒，否则进程还没退干净就被 SIGKILL。

```python title="app/main.py（lifespan 片段）"
@asynccontextmanager
async def lifespan(app: FastAPI) -> AsyncIterator[None]:
    app.state.http = httpx.AsyncClient(timeout=10)
    yield
    await app.state.http.aclose()
    await engine.dispose()
    await redis.aclose()
```

坑在启动阶段：迁移、一次性数据修复、缓存预热都不要放进 `lifespan`。多 worker 会各执行一次，滚动发布时新旧版本同时跑，迁移和代码的兼容窗口会被放大。

## 可观测性

三件套各有分工：日志回答「发生了什么」，指标回答「整体是否变差」，链路回答「慢在哪个调用」。日志沿用第 13 章的 JSON 格式和 `request_id`，采集端按字段建索引即可；指标先上 RED（Rate、Errors、Duration），比堆几十个业务指标有用。

```python title="app/main.py（可观测性片段）"
import sentry_sdk
from prometheus_fastapi_instrumentator import Instrumentator

Instrumentator(
    should_group_status_codes=False,
    excluded_handlers=["/healthz", "/readyz", "/metrics"],
).instrument(app).expose(app, endpoint="/metrics", include_in_schema=False)

if settings.sentry_dsn:
    sentry_sdk.init(
        dsn=settings.sentry_dsn.get_secret_value(),
        environment=settings.env,
        traces_sample_rate=0.1,
        send_default_pii=False,
    )
```

链路追踪不需要改代码，用 OpenTelemetry 的自动注入即可：

```bash title="带链路追踪启动"
opentelemetry-instrument \
  --traces_exporter otlp \
  --service_name orders-api \
  --exporter_otlp_endpoint http://otel-collector:4317 \
  uvicorn app.main:app --host 0.0.0.0 --port 8000
```

指标标签别用用户 ID、订单号这类高基数值，Prometheus 的存储会被打爆。采样率从 0.1 开始，出问题再临时调高；Sentry 的 `send_default_pii=False` 是默认该守的线。

## 静态资源与 TLS

静态文件交给 Nginx 或 CDN，不要用 FastAPI 的 `StaticFiles` 扛生产流量：Python 进程的带宽和并发都远不如前面那层。文件名带内容 hash（`app.3f9c1a.css`），配 `Cache-Control: public, max-age=31536000, immutable`，更新时换文件名，不用清 CDN。

TLS 在负载均衡或 Nginx 终止，应用只处理明文 HTTP。证书续期用 certbot 或云托管证书，别把证书文件拷进镜像。应用侧要相信 `X-Forwarded-Proto`，这又回到启动参数里的 `--proxy-headers`。

## CI/CD

流水线的顺序固定：lint → 类型检查 → 测试 → 构建镜像 → 迁移 → 滚动更新。任何一步失败都不该继续。

```yaml title=".github/workflows/ci.yml"
name: ci
on:
  push: {branches: [main]}
jobs:
  test:
    runs-on: ubuntu-latest
    services:
      postgres:
        image: postgres:16
        env: {POSTGRES_PASSWORD: postgres, POSTGRES_DB: test}
        ports: ["5432:5432"]
        options: >-
          --health-cmd "pg_isready -U postgres"
          --health-interval 5s
          --health-timeout 3s
          --health-retries 10
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-python@v5
        with: {python-version: "3.12", cache: pip}
      - run: pip install -r requirements-dev.txt
      - run: ruff check . && ruff format --check .
      - run: mypy app
      - run: pytest -q --cov=app --cov-fail-under=80
      - run: docker build -t registry.example.com/orders-api:${{ github.sha }} .
```

迁移单独执行，不要塞进应用启动：用 K8s Job、initContainer 或发布脚本里的独立步骤。迁移必须向后兼容——先加列、发一版代码同时读写新旧列、确认稳定后再删旧列。这样代码回滚时不用回滚数据库，否则「回滚」会变成一次数据事故。

::: danger 迁移和代码一起发，就是给回滚挖坑
把 `alembic upgrade head` 写进启动命令，多 worker 会同时跑同一份迁移；更麻烦的是新旧代码同时在线，而 schema 只兼容其中一边。迁移拆成独立 Job，按「先加后删」两阶段发布，代码回滚时数据库不用动。
:::

## 常见事故

| 现象 | 根因 | 对策 |
| --- | --- | --- |
| 扩容后限流失效、广播丢消息 | 状态在进程内存里 | 限流、缓存、pub/sub 挪到 Redis |
| 新版本 Pod 起不来，旧版本也被摘 | 迁移和代码同时上线，且不兼容 | 迁移先行、向后兼容、分两次发布 |
| 数据库抖动，全部 Pod 重启 | liveness 查了数据库 | liveness 只查进程，依赖放 readiness |
| 线上报错查不到是哪个请求 | 日志没有 request ID | 中间件生成并回写 `X-Request-ID` |
| 镜像里出现生产密码 | `COPY .env` 或 `ENV` 写死 | secret 注入，`.dockerignore` 兜底 |

## 小结

- 一个 worker 一个事件循环，同步阻塞会拖垮整个进程；worker 数先算数据库连接和内存上限；
- 多 worker 下进程内存不共享，缓存、限流、WebSocket 广播要么上 Redis，要么改语义；
- `--proxy-headers`、`--forwarded-allow-ips`、`--root-path` 决定反向代理后面 URL 和来源 IP 是否正确；
- 镜像多阶段构建、非 root、依赖层前置，`.env` 永远不进镜像；
- compose 用 healthcheck + `condition: service_healthy`，别指望 `depends_on` 等依赖就绪；
- Nginx 的 `proxy_pass` 尾斜杠会改变路径，WebSocket 和 SSE 各有自己的超时与缓冲设置；
- liveness 只查进程，readiness 查依赖，启动慢用 startupProbe；
- 迁移独立执行且向后兼容，健康检查、指标、request ID 缺一不可。

下一章换方向，讲那些不属于「普通 HTTP 请求」的能力：WebSocket、SSE、流式响应、模板、挂载子应用和 GraphQL。
