本地跑一周不重启也没事，上线第二天容器挂了三次：一次内存超限被系统杀掉，一次日志写满 30G 撑爆磁盘，还有一次定时任务根本没跑，因为上一轮还卡着没结束。

本地与服务器的差别不在代码，而在「没人看着」。部署这一层的目标是让进程自己活下来、自己重启、自己限制资源，并且在出问题时留下足够的证据。

## 用 Docker 把环境固定下来

镜像的价值是把 Python 版本、系统依赖、时区、目录结构一次性固定，避免「本地能跑，服务器报错」。

```dockerfile title="Dockerfile"
FROM python:3.12-slim

ENV TZ=Asia/Shanghai \
    PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends tzdata \
    && rm -rf /var/lib/apt/lists/*

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY . .
RUN useradd -m -u 1000 crawler && chown -R crawler:crawler /app
USER crawler

HEALTHCHECK --interval=30s --timeout=5s --retries=3 \
    CMD ["python", "/app/health.py", "--check"]

CMD ["python", "-m", "spider.main"]
```

几处是刻意写的：`requirements.txt` 先拷贝再安装，改业务代码不会让依赖层失效；`TZ` 配上 `tzdata`，否则日志时间是 UTC；最后切到非 root 用户，容器被攻破时影响范围小一些；`PYTHONUNBUFFERED=1` 让日志实时输出，不然 `docker logs` 会延迟几十秒。

## 用 docker-compose 组合多个服务

爬虫很少单独存在，通常还要 Redis 和 MySQL。把这些写进一个文件，启动和停止都只有一条命令。

```yaml title="docker-compose.yml"
services:
  spider:
    image: spider:current
    env_file: .env
    restart: unless-stopped
    depends_on:
      redis:
        condition: service_healthy

  redis:
    image: redis:7-alpine
    command: ["redis-server", "--appendonly", "yes"]
    volumes: ["redis-data:/data"]
    healthcheck:
      test: ["CMD", "redis-cli", "ping"]
      interval: 10s
      retries: 5

  mysql:
    image: mysql:8
    env_file: .env
    volumes: ["mysql-data:/var/lib/mysql"]

volumes:
  redis-data:
  mysql-data:
```

`depends_on` 配合 `condition: service_healthy`，等的是健康检查通过，而不是容器启动。数据卷不能少：容器随时重建，卷里的数据要留下来。数据库端口不要映射到宿主机公网，爬虫和数据库在同一个网络里，用服务名连接即可。

仓库根目录还需要配一份 `.dockerignore`，把 `.git`、`.venv`、`__pycache__`、`data/`、`logs/` 与 `.env` 排除在构建上下文之外。`.env` 不进镜像这件事，写进文件比靠人记住更可靠。

## 定时任务的三种方式

定时任务决定「什么时候跑」，三种方式解决的问题不同。

| 方式 | 触发机制 | 适用 |
| --- | --- | --- |
| 系统 cron | 操作系统定时器 | 单机、脚本简单、分钟级即可 |
| APScheduler | 进程内调度器 | 需要动态增删任务、查执行记录 |
| K8s CronJob | 集群调度器 | 多副本、要失败重试与观测 |

最省事的是 cron，写一行就完事。

```bash title="crontab.txt"
5 2 * * * /srv/spider/run_daily.sh >> /var/log/spider/cron.log 2>&1
```

cron 的坑在于环境变量：它不读 `.env`，也不加载 shell 配置。稳妥的做法是把命令封进脚本，脚本里 `export` 需要的变量，再调用解释器。

任务之间要互相知道对方在不在跑，用文件锁最简单，`flock -n /tmp/spider.lock` 拿不到锁就直接退出，避免上一轮没结束时重复启动。需要动态加任务、需要从代码里增删、需要看到下次执行时间，就换 APScheduler。

```python title="scheduler.py"
from apscheduler.schedulers.blocking import BlockingScheduler
from apscheduler.triggers.cron import CronTrigger


def daily():
    print("每天 02:05 执行")


scheduler = BlockingScheduler(timezone="Asia/Shanghai")
scheduler.add_job(
    daily,
    CronTrigger(hour=2, minute=5),
    max_instances=1,
    coalesce=True,
)
scheduler.start()
```

`max_instances=1` 防止重复执行，`coalesce=True` 表示如果错过了多次触发，只补跑一次。`BlockingScheduler` 是进程内调度器，进程挂了任务就停，所以它必须跑在一个被守护的进程里。

多机环境用 K8s 的 CronJob，调度与重试交给集群：`schedule` 写 cron 表达式，`restartPolicy: Never` 配合 `backoffLimit` 控制重试次数，镜像与环境变量从 Secret 注入。它的 `schedule` 同样按 UTC 解释，除非集群改过时区，这点和 cron 的坑一样。

## 常驻进程要有人看着

定时任务跑完就退出，常驻的 worker 必须有人负责重启。`systemd` 是系统自带的选择。

```ini title="spider.service"
[Unit]
Description=Book spider worker
After=network.target

[Service]
Type=simple
User=crawler
WorkingDirectory=/srv/spider
EnvironmentFile=/srv/spider/.env
ExecStart=/srv/spider/.venv/bin/python -m spider.worker
Restart=always
RestartSec=10
StandardOutput=append:/var/log/spider/worker.log
StandardError=append:/var/log/spider/worker.log

[Install]
WantedBy=multi-user.target
```

`Restart=always` 保证进程退出就拉起，`RestartSec=10` 避免崩溃后反复重启。放到 `/etc/systemd/system/` 之后 `systemctl enable --now spider` 即可。

不用 systemd 的话，`supervisor` 是同一套思路：配置文件里写命令、自动重启、日志重定向。容器里更简单，记住 `restart: unless-stopped`，比 `always` 好在手动停掉之后不会自己起来。

## 资源限制

不设上限的爬虫会把整台机器吃干，尤其是内存：去重集合、缓存、未处理的响应都在涨。

```bash title="run-limited.sh"
docker run -d \
  --memory 512m --memory-swap 512m \
  --cpus 1.0 --pids-limit 256 \
  --ulimit nofile=1024:1024 \
  --restart unless-stopped \
  spider:1.0.0
```

| 参数 | 作用 | 取值建议 |
| --- | --- | --- |
| `--memory` | 内存上限，超出被 OOM kill | 实测峰值乘 1.5 |
| `--cpus` | CPU 配额 | IO 密集任务 1 核够用 |
| `--pids-limit` | 进程数上限 | 按并发线程数留余量 |
| `--ulimit nofile` | 文件描述符上限 | 高并发时调大 |

`--memory-swap` 与 `--memory` 相等表示禁用 swap，宁可被杀也别被换到磁盘上拖垮机器。容器内还有一种做法是 `ulimit -n 65535` 写进启动命令，但容器重启后会丢，写在编排配置里更稳妥。

## 日志轮转

日志无限增长是部署后最常见的事故。容器里用 `RotatingFileHandler` 按大小切分。

```python title="log_config.py"
import logging
from logging.handlers import RotatingFileHandler


def setup(path="spider.log"):
    handler = RotatingFileHandler(
        path, maxBytes=50 * 1024 * 1024,
        backupCount=5, encoding="utf-8",
    )
    fmt = "%(asctime)s %(levelname)s %(message)s"
    handler.setFormatter(logging.Formatter(fmt))
    logger = logging.getLogger("spider")
    logger.setLevel(logging.INFO)
    if not logger.handlers:
        logger.addHandler(handler)
    return logger
```

`maxBytes` 乘以 `backupCount` 就是单个任务日志的上限，这里约 300 MB。容器里更推荐把日志打到 stdout，由 Docker 统一收集，并在启动参数上加 `--log-opt max-size=50m --log-opt max-file=3`。不设这两个参数时默认不限大小，一个卡在报错循环里的进程一晚就能把磁盘写满。

::: warn 磁盘满会拖垮所有任务
日志写满磁盘之后，连数据库的写入都会失败。上线前就把轮转配好，比出事之后清理可靠。
:::

## 多环境配置

开发、测试、生产三套环境，只差几个变量。做法是配置与代码分离，用 `.env` 提供默认值，用环境变量覆盖。

```ini title=".env.example"
SPIDER_ENV=prod
REDIS_URL=redis://redis:6379/0
MYSQL_DSN=mysql+pymysql://spider:pass@mysql:3306/spider
MYSQL_ROOT_PASSWORD=change-me
MYSQL_DATABASE=spider
LOG_LEVEL=INFO
```

读取用 `pydantic-settings`，缺字段会直接报错，不会带着空配置跑起来。

```python title="settings.py"
from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    model_config = SettingsConfigDict(
        env_file=".env", extra="ignore"
    )
    spider_env: str = "dev"
    redis_url: str = "redis://localhost:6379/0"
    mysql_dsn: str = "mysql+pymysql://spider:pw@localhost/spider"
    log_level: str = "INFO"


settings = Settings()
```

`extra="ignore"` 让 `.env` 里多出来的变量不报错，环境变量优先于 `.env` 文件，这样容器编排里注入的同名变量能覆盖文件里的值。

## 密钥管理

密码、token、数据库连接串不进镜像，也不进代码仓库。三种方式按安全程度排序：直接写进 `.env`（最低，但比写进代码好）、通过运行平台的 `--env-file` 或环境变量注入、用 `--mount type=file` 挂载成文件由程序读取。K8s 里用 Secret 注入环境变量或挂载成文件，注意 Secret 只做 base64 编码，不等同于加密。

::: danger 别把密钥烘焙进镜像
镜像的每一层都能被 `docker history` 翻出来，`ENV API_TOKEN=xxx` 会让密钥永久留在镜像里，删掉那一行也没用。
:::

## 上线与回滚

每次上线打一个唯一 tag，保留上一个版本，出问题能在三十秒内退回去。

```bash title="release.sh"
set -euo pipefail
TAG="${1:-$(date +%Y%m%d%H%M)}"
docker build -t "spider:$TAG" .
docker tag spider:current spider:previous 2>/dev/null || true
docker tag "spider:$TAG" spider:current
docker compose up -d --no-build spider
```

回滚就是 `docker tag spider:previous spider:current` 再 `docker compose up -d`。`latest` 这种标签不要用于生产，它让「现在跑的是哪个版本」变成一个无法回答的问题。

上线流程里加两步检查：新镜像先在群里或预发环境跑一轮小流量，确认成功率与入库量正常再切全量；切换时保留旧容器，确认新容器健康后再停旧的。

## 健康检查

容器要能被判断「还能不能用」，而不是只看进程在不在。Docker 用 `HEALTHCHECK`，K8s 用 readiness 与 liveness 探针，思路一致：定期请求一个固定地址，返回非 200 就认为不健康。

```python title="health.py"
import sys
import urllib.request
from http.server import BaseHTTPRequestHandler, HTTPServer


class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        if self.path != "/health":
            self.send_response(404)
            self.end_headers()
            return
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.end_headers()
        self.wfile.write(b'{"ok": true}')


def check():
    try:
        url = "http://127.0.0.1:8080/health"
        resp = urllib.request.urlopen(url, timeout=3)
        return resp.status == 200
    except Exception:
        return False


if __name__ == "__main__":
    if "--check" in sys.argv:
        sys.exit(0 if check() else 1)
    HTTPServer(("0.0.0.0", 8080), Handler).serve_forever()
```

Docker 用带 `--check` 的命令形式探测，进程本身则起一个 HTTP 服务对外提供端点。健康检查要真的测依赖：`/health` 的内部实现应该去 ping 一下 Redis 和数据库，连接不上就返回 503。只返回进程存活的话，容器看起来一直健康，实际上一条数据都写不进去。

## 怎么选部署方式

| 部署方式 | 适用规模 | 运维成本 |
| --- | --- | --- |
| 单机 venv 加 systemd | 日抓百万级以内 | 低，升级靠手工 |
| 单机 Docker | 多个任务混部 | 中，要管镜像与卷 |
| Docker Compose | 单机多服务 | 中，配置文件要版本化 |
| K8s | 多机、需要弹性伸缩 | 高，要专人维护 |

规模没到之前，systemd 加 venv 是最省心的：改代码、重启服务、看日志，三步到位。开始有多个服务要一起启停，再上 Compose。真的需要多机调度、自动扩缩、滚动发布，才轮到 K8s，它解决的问题比大多数人当前的规模要大。

::: ok 先让系统跑稳，再谈架构
一个能自动重启、日志轮转、资源受限、密钥安全的单机部署，比一个花哨但没人守的集群更可靠。
:::

## 小结

- Dockerfile 先拷贝 `requirements.txt` 再装依赖，改代码不会让依赖层失效；时区、非 root、实时日志三件事一并配好。
- Compose 里用 `service_healthy` 等依赖就绪，数据卷必须持久化，数据库端口不要暴露到公网。
- cron 不读 `.env`，命令要封进脚本；失败重试要看锁，APScheduler 的 `max_instances=1` 防止重复执行。
- 常驻进程交给 systemd 的 `Restart=always`，容器里用 `restart: unless-stopped`，supervisor 是同一套思路。
- `--memory` 要设，并且用 `--memory-swap` 禁用 swap；CPU 与文件描述符上限按实测留余量。
- 日志必须轮转：文件用 `RotatingFileHandler`，容器用 `max-size` 与 `max-file`，磁盘满会拖垮所有任务。
- 配置与代码分离，`.env` 加 `pydantic-settings`，环境变量覆盖文件；密钥不进镜像，用环境变量或 Secret 注入。
- 每次上线打唯一 tag 并保留上一个版本；健康检查要测依赖，`/health` 返回 503 才算真正有问题。
