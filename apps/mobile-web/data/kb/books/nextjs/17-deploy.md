Next.js 的部署比普通前端复杂，因为构建产物里混着「静态 HTML」「服务端函数」「图片优化器」三类东西。选错部署方式，要么功能缺失，要么成本翻倍。

## 先看构建产物

```bash title="生产构建"
npm run build
```

构建完成会打印一张路由表：

```text title="路由表（示例）"
Route (app)                       Size     First Load JS
┌ ○ /                             1.2 kB   95 kB
├ ● /blog/[slug]                  2.1 kB   98 kB
├   └ /blog/hello-world
├ ƒ /dashboard                    3.4 kB   101 kB
└ ƒ /api/todos                    0 B      0 B

○  (Static)            预渲染为静态 HTML
●  (SSG)               构建时生成参数对应的页面
ƒ  (Dynamic)           每次请求渲染
```

这张表决定了一切：

| 标记 | 含义 | 部署要求 |
| --- | --- | --- |
| Static / SSG | 构建产物是 HTML | CDN 即可 |
| Dynamic | 每次请求渲染 | 需要 Node.js 服务器 |
| Server Actions / Route Handler | 需要 Node 运行时 | 需要 Node.js 服务器 |

只要有 ƒ 的行，就不能用纯静态托管。

## 三种 output 模式

```ts title="next.config.ts"
import type { NextConfig } from 'next';

const nextConfig: NextConfig = {
  // 方案 A：纯静态导出（没有任何服务端能力）
  // output: 'export',

  // 方案 B：独立部署包（Docker / 自建服务器推荐）
  output: 'standalone',

  // 方案 C：不配置 = Node 服务器（Vercel 默认走这个）
};

export default nextConfig;
```

| 模式 | 产物 | 能用的功能 | 适合 |
| --- | --- | --- | --- |
| `export` | `out/` 静态文件 | 只有预渲染页面，**不能用** Server Actions、Route Handler、动态渲染、图片优化 | 纯营销站、GitHub Pages |
| `standalone` | `.next/standalone` 独立包 | 全部 | Docker、自建服务器 |
| 默认 | `.next/` | 全部 | Vercel、Node 平台 |

::: warn `output: 'export'` 最容易踩的坑
改成静态导出后，`dynamic = 'force-dynamic'`、`cookies()`、Server Action 全部不能用，`next/image` 也需要 `unoptimized` 或自定义 loader。它在构建时就会报错，别等到部署后才发现。
:::

## Docker 部署（standalone）

```dockerfile title="Dockerfile"
FROM node:24-slim AS deps
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci

FROM node:24-slim AS build
WORKDIR /app
COPY --from=deps /app/node_modules ./node_modules
COPY . .
ENV NEXT_TELEMETRY_DISABLED=1
RUN npm run build

FROM node:24-slim AS runtime
WORKDIR /app
ENV NODE_ENV=production
ENV NEXT_TELEMETRY_DISABLED=1
ENV PORT=3000
ENV HOSTNAME=0.0.0.0
RUN groupadd -r app && useradd -r -g app app
COPY --from=build /app/public ./public
COPY --from=build --chown=app:app /app/.next/standalone ./
COPY --from=build --chown=app:app /app/.next/static ./.next/static
USER app
EXPOSE 3000
CMD ["node", "server.js"]
```

要点：

- `standalone` 会生成一个 `server.js`，直接用 `node server.js` 启动；
- `.next/static` 和 `public` **不在** standalone 目录里，要单独拷贝；
- 必须设置 `HOSTNAME=0.0.0.0`，否则容器外访问不到；
- 镜像里不放 `.env`，环境变量在运行时注入。

```text title=".dockerignore"
node_modules
.next
.git
.env*
Dockerfile
```

## 环境变量与构建时间

这里有个非常容易踩的坑：**`NEXT_PUBLIC_` 变量在构建时被内联进产物**。

| 变量 | 什么时候读 | 换环境要不要重新构建 |
| --- | --- | --- |
| 普通变量（`DATABASE_URL`） | 运行时 | 不用 |
| `NEXT_PUBLIC_*` | 构建时 | **要** |

所以「一份镜像部署到多个环境」时，所有 `NEXT_PUBLIC_` 值必须在构建时就确定，或者在运行时通过接口下发。

```ts title="运行时读取配置的变通方案"
// app/api/config/route.ts
export function GET() {
  return Response.json({
    apiBaseUrl: process.env.API_BASE_URL,
  });
}
```

## Node 与 Edge 运行时

```ts title="按路由指定运行时"
export const runtime = 'nodejs';   // 默认
// export const runtime = 'edge';
```

| | Node.js | Edge |
| --- | --- | --- |
| 数据库直连 | 支持 | 不支持 |
| 冷启动 | 略慢 | 快 |
| 可部署平台 | 几乎所有 | Cloudflare、Vercel 等 |
| 适合 | 业务主力 | 鉴权、A/B、地理位置 |

大多数项目的正确做法是：**主体用 Node.js 运行时，只有 proxy 和极少数轻接口用 Edge。**

## Nginx 反向代理

```nginx title="nginx.conf（片段）"
upstream next_app {
    server 127.0.0.1:3000;
    keepalive 16;
}

server {
    listen 443 ssl http2;
    server_name example.com;

    ssl_certificate     /etc/ssl/example.crt;
    ssl_certificate_key /etc/ssl/example.key;

    # 构建产物带内容哈希，可以长期缓存
    location /_next/static/ {
        proxy_pass http://next_app;
        add_header Cache-Control "public, max-age=31536000, immutable";
    }

    location / {
        proxy_pass http://next_app;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_set_header Connection "";
        proxy_buffering off;          # 流式响应必须关
        proxy_read_timeout 60s;
    }
}
```

`proxy_buffering off` 是流式渲染（Suspense、SSE）的关键，否则 Nginx 会攒满缓冲才发给浏览器，用户看不到「边加载边显示」。

## 缓存头策略

| 路径 | 缓存策略 |
| --- | --- |
| `/_next/static/*` | `immutable`，一年 |
| `/_next/image*` | 长缓存（URL 带参数） |
| 静态页面 HTML | `s-maxage`，配合 revalidate |
| 动态页面 | `no-store` 或短缓存 |
| API | 按业务定 |

Next.js 会给带哈希的静态资源自动加长缓存头，其余靠你或 CDN 配置。

## 数据库迁移

构建和迁移是两个步骤，顺序很重要：

```bash title="发布流程"
1. npm ci
2. npx prisma migrate deploy     # 先迁移，且要向后兼容
3. npm run build
4. 滚动更新新镜像
5. 观察错误率与慢请求
```

迁移必须**向后兼容**：先加列（可空）、再发代码、最后删旧列。否则新旧两个版本的实例同时在线时会互相报错。

## 部署平台对照

| 平台 | 适合 | 注意 |
| --- | --- | --- |
| Vercel | 全功能、零配置 | 成本随流量涨，Region 选择影响延迟 |
| 自建 Docker + K8s | 有运维能力、要可控 | 图片优化、ISR 都要自己兜住 |
| 云函数（Serverless） | 流量波动大 | 数据库必须走连接池代理 |
| 静态托管 | `output: 'export'` | 没有服务端能力 |

## 发布前检查清单

| 项目 | 检查 |
| --- | --- |
| 构建 | `next build` 无错误，路由表符合预期 |
| 类型 | `tsc --noEmit` 通过 |
| Lint | `eslint .` 通过 |
| 测试 | 单测与关键 e2e 通过 |
| 环境变量 | 生产环境已配置，无 `NEXT_PUBLIC_` 泄密 |
| 安全头 | `next.config.ts` 的 headers 生效 |
| Sitemap / robots | 可访问且内容正确 |
| 404 | 访问不存在路径看到 `not-found.tsx` |
| 错误边界 | 抛错的页面显示 `error.tsx` 而不是白屏 |

```bash title="上线后自检"
# 看缓存头（哈希资源应为 immutable）
curl -I "https://example.com/_next/static/chunks/main.js"

# 看站点地图
curl -s "https://example.com/sitemap.xml" | head

# 健康检查
curl -sI "https://example.com/healthz"
```

## 小结

- 先看 `next build` 的路由表，有 Dynamic 路由就必须有 Node 服务器；
- `standalone` 是自建部署首选，记得单独拷贝 `public` 与 `.next/static`；
- `NEXT_PUBLIC_*` 在构建时内联，换环境要重新构建；
- 主体用 Node 运行时，Edge 只做轻逻辑；
- Nginx 对流式响应要 `proxy_buffering off`；
- 迁移要向后兼容、先于构建执行；
- 上线前逐项过检查清单，上线后 curl 验证缓存头与 sitemap。

下一章讲性能优化。
