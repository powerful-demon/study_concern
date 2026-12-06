Vue 项目上线前，Vite 的默认配置能应付大部分场景；但环境变量、代理、产物体积、部署路径这几件事迟早要自己动手。这一章把从构建到上线的流程走一遍。

## vite.config.js 常用项

```js title="vite.config.js"
import { fileURLToPath, URL } from "node:url";
import { defineConfig } from "vite";
import vue from "@vitejs/plugin-vue";

export default defineConfig({
  base: "/shop/",
  plugins: [vue()],
  resolve: {
    alias: { "@": fileURLToPath(new URL("./src", import.meta.url)) },
  },
  build: {
    target: "es2020",
    outDir: "dist",
    assetsDir: "static",
    sourcemap: false,
    chunkSizeWarningLimit: 600,
    rollupOptions: {
      output: {
        manualChunks: {
          vendor: ["vue", "vue-router", "pinia"],
        },
      },
    },
  },
});
```

| 配置 | 作用 |
| --- | --- |
| `base` | 部署在子路径时必须改，否则静态资源 404 |
| `build.target` | 编译目标，决定要不要降级语法 |
| `build.sourcemap` | 生产是否生成 sourcemap |
| `build.outDir` | 产物目录 |
| `build.rollupOptions` | 入口、外部依赖、分包 |
| `server.proxy` | 开发期跨域代理 |

::: warn `base` 写错是最常见的上线事故
部署在 `https://example.com/shop/` 而 `base` 还是 `/` 时，页面能打开但 JS/CSS 全 404。用 Nginx 部署子路径时这两处必须一致。
:::

## 环境变量

```bash title=".env 文件"
# .env            所有环境
# .env.local      本地覆盖（不提交）
# .env.development / .env.production
VITE_API_BASE=/api
VITE_APP_TITLE=商城
```

```js title="使用与区分"
console.log(import.meta.env.MODE);        // development / production
console.log(import.meta.env.DEV);         // 布尔
console.log(import.meta.env.PROD);        // 布尔
console.log(import.meta.env.VITE_API_BASE);
```

```ts title="src/env.d.ts 补类型"
/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_API_BASE: string;
  readonly VITE_APP_TITLE: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
```

::: danger 变量会明文进产物
只有 `VITE_` 前缀的变量会暴露给浏览器，而且直接打进 JS。密钥、数据库密码绝不能放这里，它们属于服务端。
:::

## 开发期代理与跨域

```js title="代理配置"
server: {
  proxy: {
    "/api": {
      target: "http://localhost:8080",
      changeOrigin: true,
      rewrite: (path) => path.replace(/^\/api/, ""),
    },
    "/upload": {
      target: "http://localhost:9000",
      changeOrigin: true,
    },
  },
}
```

```js title="接口层统一走相对路径"
import axios from "axios";

const http = axios.create({
  baseURL: import.meta.env.VITE_API_BASE,   // 开发是 /api，生产换成正式域名
  timeout: 10000,
});
```

::: note 为什么开发用代理、线上不改
浏览器同源策略限制读响应，代理让请求看起来是同源的。生产环境把 `VITE_API_BASE` 配成真实地址，或由 Nginx 反向代理转发，代码不用改。
:::

## 产物分析与体积控制

```bash title="分析"
npx vite build
npx vite-bundle-visualizer
npx source-map-explorer dist/static/*.js
du -sh dist/static/*
```

```js title="按需引入 Element Plus"
// vite.config.js
import AutoImport from "unplugin-auto-import/vite";
import Components from "unplugin-vue-components/vite";
import { ElementPlusResolver } from "unplugin-vue-components/resolvers";

export default {
  plugins: [
    AutoImport({ resolvers: [ElementPlusResolver()] }),
    Components({ resolvers: [ElementPlusResolver()] }),
  ],
};
```

| 优化 | 收益 |
| --- | --- |
| UI 库按需引入 | 通常省几百 KB |
| 路由级动态导入 | 首屏只加载当前页面 |
| gzip / brotli | 文本资源降到 30% 左右 |
| CDN 加速静态资源 | 减少首屏 RTT |
| 图片压缩与 WebP | 图片往往占一半体积 |

::: tip 设一个体积预算
在 CI 里比较 `dist` 总大小，超过阈值就让构建失败。没有预算的项目，包体积会以每月几十 KB 稳定增长。
:::

## 本地预览构建产物

```bash
npm run build
npm run preview        # 用生产产物起本地服务器，验证 base 与路由
```

::: warn 别用 dev server 验证部署问题
`base`、`public` 路径、路由模式这些问题只在构建产物里才会暴露。上线前必须 `build` + `preview` 走一遍。
:::

## Nginx 部署

```bash title="nginx.conf"
server {
  listen 80;
  server_name example.com;
  root /usr/share/nginx/html;
  index index.html;

  # 静态资源长缓存（文件名带哈希）
  location /static/ {
    expires 1y;
    add_header Cache-Control "public, immutable";
    try_files $uri =404;
  }

  # 接口反向代理
  location /api/ {
    proxy_pass http://backend:8080/;
    proxy_set_header Host $host;
    proxy_set_header X-Real-IP $remote_addr;
  }

  # SPA 路由回退
  location / {
    try_files $uri $uri/ /index.html;
  }

  gzip on;
  gzip_types text/css application/javascript image/svg+xml;
}
```

::: danger SPA 一定要配 try_files
history 模式下刷新 `/orders/42` 时，服务器上并不存在这个文件，没有回退到 `index.html` 就会 404。用 hash 模式可以绕过，但不建议为了省这一行配置改路由模式。
:::

## Docker 部署

```bash title="Dockerfile"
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

```yaml title="docker-compose.yml"
services:
  web:
    build: .
    ports:
      - "8080:80"
    restart: unless-stopped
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
      - run: npm run type-check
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
| lint | 拦截写法问题 |
| `type-check`（`vue-tsc`） | 查 `.vue` 里的类型错误 |
| test | 组件与逻辑测试 |
| build | 确保能产出 |
| artifact | 供部署或回滚 |

::: note 前端必须自己跑类型检查
Vite 转译 TypeScript 只擦除类型，不做检查。CI 里少了 `vue-tsc`，类型错误会一路到线上。
:::

## 发布与回滚

```bash title="基于目录的发布策略"
# 每次构建产物放到带版本号的目录
rsync -av dist/ host:/data/www/shop-20260201/
# 切换软链，回滚只需改回上一个
ln -sfn /data/www/shop-20260201 /data/www/shop
```

::: tip 软链发布比覆盖发布安全
直接覆盖正在服务的目录，会出现「部分用户拿到新 JS、部分拿到旧 HTML」的资源不匹配。带版本的目录加软链切换，回滚是一个命令。
:::

## 小结

- `base` 与部署路径必须一致，子路径部署时写错会让静态资源全部 404。
- 环境变量中只有 `VITE_` 前缀会进产物，密钥永远不进前端。
- 开发期用 `server.proxy` 解决跨域，生产用反向代理或真实域名。
- UI 库按需引入是减小产物体积收益最大的一步。
- 上线前必须 `build` + `preview` 验证，dev server 测不出部署问题。
- Nginx 部署 SPA 必须配 `try_files` 回退，静态资源要长缓存。
- CI 里跑 lint、`vue-tsc`、测试、构建四件事，缺一不可。
- 用带版本号目录加软链发布，回滚成本最低。
