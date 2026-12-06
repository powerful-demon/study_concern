用一个包管理器和一条命令就能起一个能跑 Vue 项目，但要把它调成「改代码即时生效、报错清楚、类型检查跟上、能直接上线」，还需要几项配置。这一章把环境一次配好。

## 创建项目

```bash title="create-vue（官方推荐）"
npm create vue@latest my-app
cd my-app
npm install
npm run dev
```

创建时会交互式选择：TypeScript、JSX、Vue Router、Pinia、Vitest、E2E、ESLint、Prettier。不确定的可以后续再加。

```bash title="结果检查"
npm run dev        # 开发服务器，默认 http://localhost:5173
npm run build      # 产物输出到 dist/
npm run preview    # 本地预览构建结果
```

| 方式 | 适合 |
| --- | --- |
| `create-vue` | 官方脚手架，配置贴合官方推荐 |
| `npm create vite@latest -- --template vue` | 更精简，只含 Vue + Vite |
| Nuxt 3 | 需要 SSR / SSG / 文件路由 |
| 手动搭建 | 学习原理或特殊约束 |

::: tip 为什么是 Vite 而不是 Webpack
Vite 开发时按需转换模块，启动几乎不用等；生产构建用 Rollup。Vue 3 官方脚手架已经全面转向 Vite，Webpack 项目多出现在 Vue 2 时代。
:::

## 目录结构

```text title="create-vue 生成的布局"
my-app/
├── index.html          # Vite 的入口 HTML
├── vite.config.js
├── package.json
├── public/             # 原样拷贝，不经过打包
├── src/
│   ├── main.js         # 应用入口，createApp
│   ├── App.vue         # 根组件
│   ├── assets/         # 参与打包的静态资源
│   ├── components/     # 通用组件
│   ├── views/          # 路由页面组件
│   ├── router/         # 路由配置
│   ├── stores/         # Pinia store
│   ├── composables/    # 组合式函数
│   └── api/            # 接口定义
└── tests/
```

```js title="src/main.js"
import { createApp } from "vue";
import { createPinia } from "pinia";
import App from "./App.vue";
import router from "./router";
import "./assets/main.css";

const app = createApp(App);

app.use(createPinia());
app.use(router);
app.mount("#app");
```

::: note public 与 assets 的区别
`public/` 里的文件按原路径直接拷贝，引用时要写绝对路径 `/logo.png`；`src/assets/` 里的文件参与打包，小图会被转成 base64，图片会带哈希便于缓存，引用用 `import` 或相对路径。
:::

## 单文件组件与 SFC Playground

`.vue` 文件由 Vite 的 Vue 插件编译。想快速验证编译结果，用官方的 SFC Playground（play.vuejs.org）：左边写代码，右边看渲染，还能切到「输出」面板看编译后的 JS。

```vue title="App.vue 最小结构"
<script setup>
import { ref } from "vue";

const count = ref(0);
</script>

<template>
  <button @click="count++">点了 {{ count }} 次</button>
</template>

<style scoped>
button { padding: 6px 12px; }
</style>
```

## vite.config.js

```js title="vite.config.js"
import { fileURLToPath, URL } from "node:url";
import { defineConfig } from "vite";
import vue from "@vitejs/plugin-vue";

export default defineConfig({
  plugins: [vue()],
  resolve: {
    alias: {
      "@": fileURLToPath(new URL("./src", import.meta.url)),
    },
  },
  server: {
    port: 5173,
    proxy: {
      "/api": {
        target: "http://localhost:8080",
        changeOrigin: true,
        rewrite: (p) => p.replace(/^\/api/, ""),
      },
    },
  },
});
```

::: warn 别名要两处都配
`resolve.alias` 是给 Vite 用的，TypeScript 还需要在 `tsconfig.json` 的 `paths` 里配同样的映射，否则编辑器会报找不到模块。两边不一致是最常见的新手配置问题。
:::

## Vue Devtools

浏览器装上 Vue Devtools 扩展，它提供四个面板。

| 面板 | 用途 |
| --- | --- |
| Components | 查看组件树、实时修改 props 与 data |
| Pinia | 查看 store 状态并手动触发 action |
| Router | 查看路由表与当前路由 |
| Timeline | 回顾事件与性能事件 |

```js title="开发期调试入口"
// 组件实例上的常用字段（模板 ref 拿到组件后）
const el = templateRef.value.$el;      // 根 DOM
templateRef.value.$props;              // props
templateRef.value.$emit("custom");     // 触发事件
```

## 代码规范：ESLint 与 Prettier

```js title="eslint.config.js（扁平配置）"
import pluginVue from "eslint-plugin-vue";
import js from "@eslint/js";

export default [
  js.configs.recommended,
  ...pluginVue.configs["flat/recommended"],
  {
    rules: {
      "vue/multi-word-component-names": "off",
      "vue/component-name-in-template-casing": ["warn", "PascalCase"],
      "vue/define-macros-order": "warn",
      "no-console": ["warn", { allow: ["warn", "error"] }],
    },
  },
];
```

| 工具 | 负责 |
| --- | --- |
| `eslint-plugin-vue` | 模板与 SFC 的写法问题 |
| Prettier | 缩进、引号、换行 |
| `eslint-config-prettier` | 关掉与 Prettier 冲突的 ESLint 规则 |
| `vue-tsc` | `.vue` 文件的类型检查 |

::: danger 提交前才跑检查等于没跑
配好 `lint-staged` + `husky`，提交时只检查改动文件；CI 里再全量跑一遍。留到发布前统一修，通常是几百个错误一起爆发。
:::

## TypeScript 工程

```bash title="给已有项目加 TS"
npm i -D typescript vue-tsc
npx vue-tsc --init
```

```json title="tsconfig.app.json 关键项"
{
  "compilerOptions": {
    "target": "ES2022",
    "module": "ESNext",
    "moduleResolution": "bundler",
    "jsx": "preserve",
    "strict": true,
    "noUncheckedIndexedAccess": true,
    "verbatimModuleSyntax": true,
    "types": ["vite/client"],
    "paths": { "@/*": ["./src/*"] }
  },
  "include": ["src/**/*.ts", "src/**/*.vue"],
  "exclude": ["src/**/__tests__/*"]
}
```

```json title="package.json 脚本"
{
  "scripts": {
    "type-check": "vue-tsc --build"
  }
}
```

::: key vue-tsc 才是 .vue 的类型检查器
`tsc` 不认识 `.vue` 文件，模板里的类型错误它查不出来。`vue-tsc` 会先解析 SFC 再做类型检查，包括模板表达式。CI 里跑 `vue-tsc --build` 是 Vue 项目的标配。
:::

## 编辑器配置

```json title=".vscode/extensions.json"
{
  "recommendations": [
    "Vue.volar",
    "dbaeumer.vscode-eslint",
    "esbenp.prettier-vscode"
  ],
  "unwantedRecommendations": ["octref.vetur"]
}
```

::: warn Vetur 已经废弃
Vue 3 要用 Volar（现在叫 Vue - Official）。两个插件同时启用会导致类型提示错乱、模板补全失效。迁移时把 Vetur 禁用掉。
:::

## 小结

- `create-vue` 是官方脚手架，交互式选择 TS、路由、Pinia、测试等模块。
- `public/` 里的文件原样拷贝，`src/assets/` 里的文件参与打包并可以哈希缓存。
- `vite.config.js` 里配别名、代理、端口；别名要在 Vite 与 TypeScript 两处同时配。
- Vue Devtools 的组件、Pinia、路由、Timeline 面板是最主要的排查工具。
- ESLint 管问题、Prettier 管格式，两者用 `eslint-config-prettier` 解冲突。
- TypeScript 项目必须用 `vue-tsc` 做类型检查，`tsc` 不认 `.vue` 文件。
- 编辑器只装 Volar，Vetur 与 Vue 3 不兼容。
- 提交前用 `lint-staged` 检查改动文件，CI 里全量检查。
