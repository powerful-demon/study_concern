项目从「能跑」到「能交付」，中间隔着一整套工程化：依赖怎么锁、构建怎么配、产物多大、环境变量怎么管、CI 怎么跑。这一章把这套东西理顺。

## package.json 要点

```json title="package.json"
{
  "name": "shop-web",
  "version": "1.4.2",
  "type": "module",
  "private": true,
  "engines": { "node": ">=20" },
  "scripts": {
    "dev": "vite",
    "build": "vite build",
    "preview": "vite preview",
    "lint": "eslint .",
    "test": "vitest run",
    "check": "npm run lint && npm run test && npm run build"
  },
  "dependencies": {
    "date-fns": "^3.6.0"
  },
  "devDependencies": {
    "vite": "^5.4.0",
    "vitest": "^2.0.0",
    "eslint": "^9.9.0"
  }
}
```

| 字段 | 作用 |
| --- | --- |
| `type` | `module` 让 `.js` 按 ESM 解析 |
| `private` | 防止误发布到 npm |
| `engines` | 声明 Node 版本要求 |
| `exports` | 定义包的入口与外露路径（发布库时必需） |
| `sideEffects` | 告诉打包器哪些文件有副作用（影响 Tree-shaking） |

::: warn 依赖放错分组代价很高
`dependencies` 会被装到生产环境，`devDependencies` 不会。把 `axios` 放进 `devDependencies` 会让线上构建失败或运行时找不到模块；把构建工具放进 `dependencies` 会让镜像变大。
:::

### 语义化版本

```text title="版本号的含义"
1  .  4  .  2
│     │     └── patch：修 bug，向下兼容
│     └──────── minor：加功能，向下兼容
└────────────── major：破坏性变更

^1.4.2   允许 1.x.x 的最新版（默认）
~1.4.2   只允许 1.4.x
1.4.2    精确锁定
>=1.4 <2 范围语法
*        任意（不要用）
```

::: tip 应用锁精确，库放宽范围
业务应用靠 lock 文件锁定，版本范围写宽一点方便升级；发布的库要放宽下界，避免和用户的其他依赖冲突。
:::

## 构建工具

| 工具 | 定位 | 特点 |
| --- | --- | --- |
| Vite | 开发服务器 + 打包 | 开发极快，生产用 Rollup |
| Rollup | 库打包 | 产物干净，Tree-shaking 好 |
| esbuild | 极快转译与打包 | Go 写的，速度快但插件生态弱 |
| Webpack | 老牌全能 | 配置复杂，老项目多 |
| Rspack / Turbopack | Webpack 替代 | 兼容 API，速度大幅提升 |

```js title="vite.config.js"
import { defineConfig } from "vite";

export default defineConfig({
  base: "/app/",                    // 部署在子路径时必填
  build: {
    target: "es2022",
    sourcemap: false,
    assetsInlineLimit: 4096,        // 小文件内联成 base64
    rollupOptions: {
      output: {
        manualChunks: {
          vendor: ["date-fns"],
        },
      },
    },
  },
  server: {
    port: 5173,
    proxy: {
      "/api": {
        target: "http://localhost:8080",
        changeOrigin: true,
      },
    },
  },
});
```

::: note 为什么开发要拆成两套
开发时 Vite 按需把模块实时转成 ESM 交给浏览器，所以启动几乎不用等；生产时才做完整打包与压缩。理解这一点，就不会困惑「开发能跑但构建失败」——两者走的不是同一条路径。
:::

## 产物分析与代码分割

```bash title="看看包有多大"
npx vite-bundle-visualizer
npx source-map-explorer dist/assets/*.js
du -sh dist/assets/*
```

```js title="动态导入做分割"
// 路由级分割：只有进入这个页面才下载
async function openReport() {
  const { renderReport } = await import("./report.js");
  renderReport(document.querySelector("#app"));
}

// 大依赖按需加载
async function exportExcel(rows) {
  const { utils, writeFile } = await import("xlsx");
  const wb = utils.book_new();
  utils.book_append_sheet(wb, utils.json_to_sheet(rows), "data");
  writeFile(wb, "report.xlsx");
}
```

| 优化手段 | 效果 |
| --- | --- |
| 动态 `import()` | 首屏只加载必要代码 |
| `manualChunks` | 第三方库单独成块，利于缓存 |
| Tree-shaking | 去掉未使用的导出 |
| 图片压缩 / 现代格式 | 通常是体积最大的一块 |
| 关闭不必要的 polyfill | `target` 设合理版本 |

::: warn 动态导入不是免费的
把一个 3KB 的模块拆出去，会多一次网络请求。经验值：只对**首屏不需要且体积大于 20KB** 的模块做拆分。
:::

## 环境变量

```bash title=".env 文件"
# .env            所有环境共用
# .env.local      本地覆盖，不提交
# .env.production 生产环境
VITE_API_BASE=https://api.example.com
VITE_FEATURE_NEW_CART=true
```

```js title="使用方式"
const base = import.meta.env.VITE_API_BASE;
const isProd = import.meta.env.PROD;

if (import.meta.env.VITE_FEATURE_NEW_CART === "true") {
  // 新功能开关
}

// 暴露给 client 的类型提示
// src/env.d.ts
// interface ImportMetaEnv {
//   readonly VITE_API_BASE: string;
// }
```

::: danger 环境变量会被打进产物
只有 `VITE_` 前缀的变量会暴露给浏览器，而且**是明文打进 JS 里的**。数据库密码、私钥、第三方密钥绝不能放前端环境变量；它们应该放在服务端，前端通过接口访问。
:::

## 路径别名与 TypeScript

```js title="vite.config.js 别名"
import { fileURLToPath, URL } from "node:url";

export default {
  resolve: {
    alias: {
      "@": fileURLToPath(new URL("./src", import.meta.url)),
    },
  },
};
```

```json title="tsconfig.json 对应配置"
{
  "compilerOptions": {
    "baseUrl": ".",
    "paths": {
      "@/*": ["src/*"]
    }
  }
}
```

::: tip 别名要两处都配
打包器（`resolve.alias`）和 TS（`paths`）是两套配置，只配一处会出现「编辑器能跳转、构建却报错」或相反的情况。
:::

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

| 步骤 | 目的 |
| --- | --- |
| `npm ci` | 按 lock 文件精确安装，失败快 |
| lint | 拦住风格与常见错误 |
| `tsc --noEmit` | 类型检查（构建工具通常不查类型） |
| test | 行为正确性 |
| build | 确保能产出 |
| upload-artifact | 保存产物供部署使用 |

::: note 前端必须自己跑类型检查
Vite / esbuild 转译 TypeScript 时只是**擦除类型**，不做类型检查。CI 里少了 `tsc --noEmit`，类型错误会一路带到线上。
:::

## 打包体积预算

```js title="在 CI 里守住体积"
// scripts/size-check.mjs
import { readdirSync, statSync } from "node:fs";
import { join } from "node:path";

const LIMIT_KB = 300;
const dir = "dist/assets";
const total = readdirSync(dir)
  .filter((f) => f.endsWith(".js"))
  .reduce((sum, f) => sum + statSync(join(dir, f)).size, 0);

const kb = Math.round(total / 1024);
console.log(`js total: ${kb} KB`);

if (kb > LIMIT_KB) {
  console.error(`超出预算 ${LIMIT_KB} KB`);
  process.exit(1);
}
```

::: tip 从第一天就设预算
没有预算的项目，包会以每月几十 KB 的速度膨胀。设一个上限放进 CI，每次超标都会在 PR 里被拦下来，比半年后做一次大重构便宜得多。
:::

## 小结

- `dependencies` 与 `devDependencies` 的分组直接影响生产构建，别放错。
- 语义化版本里 `^` 允许 minor 升级，`~` 只允许 patch；应用靠 lock 文件锁定。
- Vite 开发时按需转换、生产时才打包，两者路径不同，构建失败要先跑 `npm run build`。
- 动态 `import()` 是代码分割的主力，只对首屏不需要的大模块使用。
- 环境变量会明文进产物，密钥一律留在服务端。
- 路径别名要在打包器和 TypeScript 两处同时配置。
- CI 里必须单独跑 `tsc --noEmit`，打包器不会做类型检查。
- 给打包体积设预算并放进 CI，是控制膨胀最有效的办法。
