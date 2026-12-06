React 项目的构建流程和 Vue 差不多，配置项也大都通用；差别主要在「SSR 选型」与「包里塞了什么」这两件事上。这一章按「配置 → 分析 → 部署 → CI」走一遍。

## vite.config.ts 常用项

```ts title="vite.config.ts"
import { fileURLToPath, URL } from "node:url";
import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

export default defineConfig({
  base: "/app/",
  plugins: [react()],
  resolve: {
    alias: { "@": fileURLToPath(new URL("./src", import.meta.url)) },
  },
  build: {
    target: "es2020",
    outDir: "dist",
    sourcemap: false,
    rollupOptions: {
      output: {
        manualChunks: {
          vendor: ["react", "react-dom", "react-router-dom"],
        },
      },
    },
  },
});
```

| 配置 | 作用 |
| --- | --- |
| `base` | 部署在子路径时必须改，否则静态资源 404 |
| `plugins` | `@vitejs/plugin-react`（Babel）或 `-react-swc`（SWC，更快） |
| `build.target` | 编译目标，决定是否降级语法 |
| `build.rollupOptions` | 入口、外部依赖、分包 |
| `server.proxy` | 开发期跨域代理 |

::: tip React 插件有两个版本
`@vitejs/plugin-react` 用 Babel，插件生态与调试更成熟；`@vitejs/plugin-react-swc` 用 SWC，构建快很多但少数 Babel 插件不兼容。新项目默认用 SWC 也可以。
:::

::: warn `base` 写错是最常见的上线事故
部署在 `https://example.com/app/` 而 `base` 还是 `/`，页面能打开但 JS/CSS 全 404。Nginx 子路径部署时两处必须一致。
:::

## 环境变量

```bash title=".env 文件"
# .env              所有环境共用
# .env.local        本地覆盖（不提交）
# .env.production   生产环境
VITE_API_BASE=/api
VITE_APP_TITLE=控制台
```

```ts title="使用与类型"
console.log(import.meta.env.MODE);
console.log(import.meta.env.DEV, import.meta.env.PROD);
console.log(import.meta.env.VITE_API_BASE);

// src/vite-env.d.ts
interface ImportMetaEnv {
  readonly VITE_API_BASE: string;
}
```

::: danger 变量会明文进产物
只有 `VITE_` 前缀的变量会暴露给浏览器，而且直接打进 JS。数据库密码、私钥、第三方密钥绝不能放前端环境变量。
:::

## SSR 与静态导出选型

| 需求 | 方案 |
| --- | --- |
| 后台系统、内部工具 | Vite SPA |
| 内容站、SEO、首屏速度 | Next.js（SSR/SSG） |
| 纯静态站点、无需服务端 | Vite + 预渲染插件 |
| 需要服务端接口与鉴权 | Next.js + Route Handlers |

```bash title="Next.js 构建输出"
npm run build       # 输出各路由的类型（静态 / 动态）
npm run start       # 生产服务器
next build && next export   # 旧版静态导出
```

```js title="next.config.mjs：静态导出"
/** @type {import('next').NextConfig} */
export default {
  output: "export",     // 纯静态，产物是 html 文件
  images: { unoptimized: true },
};
```

::: note SPA 与 SSR 的成本差别
SPA 只需要静态托管（Nginx / OSS / CDN），SSR 需要 Node 常驻进程或平台托管，还要处理缓存与扩容。没有 SEO 与首屏指标要求时，SPA 的运维成本低一个量级。
:::

## 产物分析

```bash title="看看包有多大"
npm run build
npx vite-bundle-visualizer
du -sh dist/assets/*
```

```jsx title="按需加载重组件"
import { lazy, Suspense } from "react";

const Editor = lazy(() => import("@/components/Editor"));

export function DocumentPage() {
  return (
    <Suspense fallback={<Skeleton />}>
      <Editor />
    </Suspense>
  );
}
```

| 优化 | 收益 |
| --- | --- |
| 路由级 `lazy` | 首屏只加载当前页面 |
| UI 库按需引入 | 通常省几百 KB |
| 换掉大依赖（moment → date-fns） | 立竿见影 |
| gzip / brotli | 文本资源降到 30% 左右 |
| 图片转 WebP / AVIF | 图片常占一半体积 |

::: tip 给包体积设预算
在 CI 里比较 `dist` 总大小，超过阈值就让构建失败。没有预算的项目，包体积每月都会稳定增长几十 KB。
:::

## 本地预览

```bash
npm run build
npm run preview     # 用生产产物起本地服务器
```

::: warn 别用 dev server 验证部署问题
`base`、`public` 路径、路由回退这些问题只在构建产物里暴露。上线前必须 `build` + `preview` 走一遍。
:::

## Nginx 部署

```bash title="nginx.conf"
server {
  listen 80;
  server_name example.com;
  root /usr/share/nginx/html;
  index index.html;

  location /static/ {
    expires 1y;
    add_header Cache-Control "public, immutable";
    try_files $uri =404;
  }

  location /api/ {
    proxy_pass http://backend:8080/;
    proxy_set_header Host $host;
  }

  location / {
    try_files $uri $uri/ /index.html;
  }

  gzip on;
  gzip_types text/css application/javascript image/svg+xml;
}
```

::: danger SPA 一定要配回退
history 模式下刷新 `/orders/42`，服务器上不存在这个文件，没有 `try_files ... /index.html` 就 404。Next 的 SSR 模式不需要，因为它由 Node 处理路由。
:::

## Docker 部署

```bash title="Dockerfile（SPA）"
FROM node:22-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM nginx:1.27-alpine
COPY --from=build /app/dist /usr/share/nginx/html
COPY nginx.conf /etc/nginx/conf.d/default.conf
EXPOSE 80
```

```bash title="Dockerfile（Next SSR）"
FROM node:22-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM node:22-alpine
WORKDIR /app
ENV NODE_ENV=production
COPY --from=build /app/.next ./.next
COPY --from=build /app/public ./public
COPY --from=build /app/node_modules ./node_modules
COPY package.json ./
EXPOSE 3000
CMD ["npm", "start"]
```

## CI 流水线

```yaml title=".github/workflows/ci.yml"
name: CI
on: [push, pull_request]

jobs:
  build:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-node@v4
        with:
          node-version: 22
          cache: npm
      - run: npm ci
      - run: npm run lint
      - run: npx tsc --noEmit
      - run: npm run test -- --run
      - run: npm run build
      - uses: actions/upload-artifact@v4
        with:
          name: dist
          path: dist
```

| 步骤 | 用途 |
| --- | --- |
| `npm ci` | 按 lock 精确安装 |
| lint | 拦截写法与 Hooks 依赖问题 |
| `tsc --noEmit` | 类型检查（Vite 不做） |
| test | 组件与逻辑测试 |
| build | 确保能产出 |
| artifact | 供部署或回滚 |

::: note 打包器只擦除类型
Vite 与 SWC 转译 TypeScript 时不做类型检查。CI 里少了 `tsc --noEmit`，类型错误会一路到线上。
:::

## 发布与回滚

```bash title="目录 + 软链"
rsync -av dist/ host:/data/www/app-20260201/
ln -sfn /data/www/app-20260201 /data/www/app
```

::: tip 首屏指标上线后再看一次
构建通过不等于体验好。上线后用 Lighthouse 或真实用户监控（RUM）看 LCP、INP，再回头决定先优化哪块。第 9 章有具体的排查手段。
:::

## 小结

- `base` 与部署子路径必须一致，写错会让静态资源全部 404。
- 环境变量里只有 `VITE_` 前缀会进产物，密钥永远不放前端。
- 后台用 Vite SPA，内容站用 Next SSR/SSG，运维成本差一个量级。
- 产物分析先看大依赖，UI 库按需引入与路由懒加载收益最高。
- 上线前必须 `build` + `preview` 验证，dev server 测不出部署问题。
- Nginx 部署 SPA 必须配 `try_files` 回退，静态资源要长缓存。
- CI 里跑 lint、`tsc --noEmit`、测试、构建四件事。
- 用带版本号的目录加软链发布，回滚只需改回上一个链接。
