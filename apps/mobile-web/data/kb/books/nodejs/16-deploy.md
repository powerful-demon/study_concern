`node app.js` 能让服务跑起来，但离「上线后不半夜被叫醒」还有距离。部署阶段的多数事故不写在业务代码里，而在进程模型、反向代理、健康检查和发布顺序上。

这一章按一次真实上线走的顺序排：进程怎么开、镜像怎么打、代理怎么写、探针查什么、日志和指标往哪送。

## 进程模型：生产环境怎么跑

| 方式 | 适合 | 说明 |
| --- | --- | --- |
| `node dist/index.js` 单进程 | 容器 + 多副本 | **云上首选**，扩缩容交给编排 |
| PM2（cluster 模式） | 传统虚拟机、单机部署 | 自动重启、日志切割、进程管理 |
| `cluster` 模块 | 自己写进程管理 | 见第 10 章 |
| `--watch` | 仅开发 | 生产绝对不能开 |

容器里别塞满进程：一个 Pod 一个 Node 进程、多副本，是现在最省心的做法。PM2 仍然适合「一台机器跑一个服务」的传统部署。

```bash title="PM2 常用命令"
npm i -g pm2
pm2 start ecosystem.config.cjs            # 用配置文件启动
pm2 logs app --lines 100
pm2 reload app                           # 零停机重载（逐个 worker）
pm2 save && pm2 startup                  # 开机自启
```

```js title="ecosystem.config.cjs"
module.exports = {
  apps: [
    {
      name: 'api',
      script: 'dist/index.js',
      instances: 'max',       // 或填具体数字
      exec_mode: 'cluster',
      max_memory_restart: '512M',
      env: { NODE_ENV: 'production', PORT: 3000 },
      kill_timeout: 10000,    // 给优雅退出留时间
    },
  ],
};
```

## 优雅退出是硬要求

滚动更新、缩容、`docker stop` 都会给进程发 `SIGTERM`。默认行为是立即退出，正在处理的请求会被截断，用户看到 502。

```js title="src/server.js"
import { createApp } from './app.js';
import { pool } from './db.js';

const server = createApp().listen(process.env.PORT ?? 3000);

let closing = false;

async function shutdown(signal) {
  if (closing) return;
  closing = true;
  console.log(`收到 ${signal}，开始优雅退出`);

  // 1. 停止接收新连接
  server.close();

  // 2. 等现有请求完成，最多等 10 秒
  const timeout = setTimeout(() => {
    console.error('等待超时，强制退出');
    process.exit(1);
  }, 10_000);
  timeout.unref();

  try {
    await new Promise((resolve) => server.once('close', resolve));
    await pool.end();          // 3. 释放数据库连接
    console.log('清理完成');
    process.exit(0);
  } catch (err) {
    console.error('退出时出错', err);
    process.exit(1);
  }
}

for (const sig of ['SIGTERM', 'SIGINT']) {
  process.on(sig, () => void shutdown(sig));
}
```

::: danger SIGTERM 的处理必须注册在最外层入口
如果注册在某个业务模块里、且该模块在出错时没被加载，信号就没人接，进程会被直接杀掉。放在 `index.js` 顶部，且只放一次。
:::

## Dockerfile：多阶段 + 非 root

```dockerfile title="Dockerfile"
# syntax=docker/dockerfile:1.7
FROM node:24-slim AS deps
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci --omit=dev && npm cache clean --force

FROM node:24-slim AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY tsconfig.json ./
COPY src ./src
RUN npm run build

FROM node:24-slim AS runtime
ENV NODE_ENV=production
WORKDIR /app
RUN groupadd -r app && useradd -r -g app app
COPY --from=deps  /app/node_modules ./node_modules
COPY --from=build /app/dist         ./dist
COPY package.json ./
USER app
EXPOSE 3000
HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
  CMD node -e "fetch('http://127.0.0.1:3000/healthz') \
    .then(r => process.exit(r.ok ? 0 : 1)) \
    .catch(() => process.exit(1))"
CMD ["node", "dist/index.js"]
```

几个关键点：

- **依赖层和代码层分开**：改代码不会触发重新装包，构建快很多；
- **只装生产依赖**：`npm ci --omit=dev`；
- **非 root 用户**：容器逃逸时攻击者拿到的不是 root；
- **`CMD` 用 exec 形式**：`["node", "dist/index.js"]` 能让 Node 直接收到 `SIGTERM`，否则信号发给 shell，优雅退出失效；
- **HEALTHCHECK** 用内置 `fetch`，不额外装 curl。

```text title=".dockerignore"
.git
node_modules
dist
coverage
.env
.env.*
*.log
test
docs
```

## Nginx 反向代理

Node 服务前面挂 Nginx 是标准做法：TLS 终止、静态文件、限流、缓冲都在 Nginx 做。

```nginx title="nginx.conf（片段）"
upstream api_backend {
    server 127.0.0.1:3000;
    keepalive 32;
}

server {
    listen 443 ssl http2;
    server_name api.example.com;

    ssl_certificate     /etc/ssl/api.crt;
    ssl_certificate_key /etc/ssl/api.key;

    client_max_body_size 20m;

    location /api/ {
        proxy_pass http://api_backend;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_set_header Connection "";
        proxy_read_timeout 60s;
    }

    location /static/ {
        alias /var/www/static/;
        expires 7d;
    }
}
```

几个容易出错的地方：

- `proxy_set_header X-Forwarded-Proto` 不配，后端生成的跳转链接会是 `http://`；
- `proxy_pass` 末尾带不带 `/` 会改变路径拼接方式；
- `keepalive` 不配，每次请求都新建到后端的连接；
- SSE / WebSocket 要关掉缓冲（`proxy_buffering off`）。

## 应用层的超时配置

反向代理和后端都有自己的超时，**后端必须比代理短**，否则代理先断，后端还在傻等。

```js title="src/server.js（片段）"
server.keepAliveTimeout = 65_000;   // 要大于 Nginx 的 keepalive_timeout
server.headersTimeout = 66_000;     // 要大于 keepAliveTimeout
server.requestTimeout = 30_000;     // 单个请求处理上限
server.timeout = 0;                 // 禁用 socket 空闲超时，交给上面三个
```

Node 默认的 `keepAliveTimeout` 是 5 秒，如果 Nginx 配了 60 秒复用连接，就会出现「复用了一个 Node 已经关掉的连接」导致的 502。

## 健康检查：活着和能干活是两件事

| 探针 | 地址 | 查什么 | 失败后果 |
| --- | --- | --- | --- |
| liveness | `/healthz` | 进程是否还在响应 | 重启容器 |
| readiness | `/readyz` | 依赖（数据库、Redis）是否可用 | 摘掉流量，不重启 |

```js title="src/routes/health.js"
import { pool } from '../db.js';

export async function healthz(req, res) {
  res.json({ ok: true });
}

export async function readyz(req, res) {
  try {
    await pool.query('SELECT 1');
    res.json({ ok: true });
  } catch (err) {
    res.status(503).json({ ok: false, reason: err.code ?? 'db_unavailable' });
  }
}
```

liveness 不能查数据库，否则数据库抖一下，整个服务被批量重启。

## 日志与指标

```js title="src/lib/logger.js"
import pino from 'pino';

export const logger = pino({
  level: process.env.LOG_LEVEL ?? 'info',
  base: { service: 'api', version: process.env.APP_VERSION },
  redact: ['req.headers.authorization', 'req.headers.cookie', 'password'],
});
```

- **结构化日志（JSON）**，方便采集和检索；
- **请求 ID**：每个请求生成一个，贯穿所有日志；
- **脱敏**：`authorization`、`cookie`、`password` 字段直接抹掉；
- 指标：用 `prom-client` 暴露 `/metrics` 给 Prometheus，至少要有请求数、耗时 P95、错误率、事件循环延迟。

```js title="src/lib/metrics.js"
import client from 'prom-client';

client.collectDefaultMetrics();

export const httpDuration = new client.Histogram({
  name: 'http_request_duration_seconds',
  help: 'HTTP 请求耗时',
  labelNames: ['method', 'route', 'status'],
  buckets: [0.01, 0.05, 0.1, 0.3, 1, 3],
});

export function metricsHandler(req, res) {
  res.setHeader('Content-Type', client.register.contentType);
  res.end(client.register.metrics());
}
```

**事件循环延迟**是 Node.js 最该监控的指标，它比 CPU 更能反映「有没有被同步代码卡住」。`collectDefaultMetrics` 里会包含。

## 发布顺序

```text title="一次安全的发布"
1. CI：lint → typecheck → test → build
2. 构建镜像并打上 git sha 标签
3. 执行数据库迁移（先兼容新旧两个版本）
4. 滚动更新，先起新副本，通过 readiness 后再摘旧副本
5. 观察 5xx 比例、P95 耗时、事件循环延迟
6. 异常则回滚镜像（迁移要保证可回滚）
```

**迁移和代码必须能独立工作**：先加列、再发代码、最后删旧列，而不是一条 SQL 同时改表又改逻辑。

## 小结

- 容器部署用单进程多副本，PM2 适合传统单机；
- 必须处理 `SIGTERM`：停接新请求、等在途请求、关连接池、超时兜底；
- Dockerfile 多阶段构建、非 root、`CMD` 用 exec 形式；
- Nginx 配 `X-Forwarded-*` 和 keepalive，`proxy_pass` 的斜杠要看清；
- 后端超时要短于代理超时，否则会出现莫名 502；
- liveness 只查进程，readiness 查依赖；
- 结构化日志 + 请求 ID + 事件循环延迟，是排查问题的三件套；
- 发布顺序里，数据库迁移要独立、可回滚。

下一章讲安全，这一块在 Node.js 里踩坑成本最高。
