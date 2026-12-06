React 项目的环境配置比 Vue 简单一些（没有官方脚手架约束），但选择也更多：Vite 还是 Next、TypeScript 怎么配、StrictMode 开着还是关掉。这一章把这些问题一次说清。

## 创建项目

```bash title="Vite：纯前端 SPA"
npm create vite@latest my-app -- --template react-ts
cd my-app
npm install
npm run dev        # http://localhost:5173
npm run build      # 产物在 dist/
```

```bash title="Next.js：需要 SSR / SSG / 全栈"
npx create-next-app@latest my-app
# 会询问 TypeScript、ESLint、Tailwind、App Router、src 目录
cd my-app
npm run dev        # http://localhost:3000
```

| 脚手架 | 适合 |
| --- | --- |
| Vite（react-ts） | 后台系统、内部工具、纯前端 SPA |
| Next.js | 需要 SEO、首屏速度、服务端接口 |
| React Router 模板 | 数据式路由的中大型 SPA |
| 手动搭建 | 学习原理、特殊约束 |

::: tip 先 Vite 后 Next
刚开始学 React 时用 Vite：启动快、改件少、报错清楚。等需要 SEO 或服务端能力时再换 Next，否则会被「Server Component / Client Component」的边界困住，分不清哪些是 React 本身的问题。
:::

## 目录结构

```text title="Vite 版常见布局"
my-app/
├── index.html          # Vite 入口
├── vite.config.ts
├── tsconfig.json
├── src/
│   ├── main.tsx        # createRoot 挂载
│   ├── App.tsx
│   ├── components/     # 通用组件
│   ├── pages/          # 路由页面
│   ├── hooks/          # 自定义 Hook
│   ├── api/            # 接口与请求封装
│   ├── stores/         # 全局状态
│   ├── utils/
│   └── styles/
└── public/
```

```tsx title="src/main.tsx"
import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import App from "./App";
import "./styles/index.css";

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <App />
  </StrictMode>
);
```

::: warn `StrictMode` 不要为了「少口请求」而关掉
它刻意双调用 render 与 effect，目的是暴露不纯的副作用。关掉之后这类 bug 会在生产环境以「偶发、无法复现」的形式出现。正确做法是把 effect 写成可重复执行（见第 6 章）。
:::

## 单文件组件、命名与扩展名

React 没有 `.vue` 这种专用格式，组件就是普通函数，扩展名按内容决定。

| 扩展名 | 何时用 |
| --- | --- |
| `.tsx` | 含 JSX 的 TypeScript 文件 |
| `.ts` | 不含 JSX 的 TypeScript 文件 |
| `.jsx` | 含 JSX 的 JavaScript 文件 |
| `.js` | 纯逻辑 |

```tsx title="组件文件约定"
// ✅ 文件夹 + index：便于分组
// components/Button/index.tsx
export function Button() { ... }

// ✅ 一个文件一个组件，文件名与组件名一致
// components/UserCard.tsx
export function UserCard() { ... }
```

::: note 组件名必须大写
JSX 编译器按首字母区分「组件」与「HTML 标签」。`<button />` 是小写开始的原生标签，`<Button />` 是引用变量。写成 `<button />` 却想渲染组件，会得到一个空的 HTML 元素——这类问题不会报错，界面只是「什么都没有」。
:::

## vite.config.ts

```ts title="vite.config.ts"
import { fileURLToPath, URL } from "node:url";
import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

export default defineConfig({
  plugins: [react()],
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

```json title="tsconfig.json 中配合别名"
{
  "compilerOptions": {
    "baseUrl": ".",
    "paths": { "@/*": ["./src/*"] }
  }
}
```

::: warn 别名要两处都配
`resolve.alias` 给打包器，`paths` 给 TypeScript。只配一处会出现「编辑器能跳转、构建报错」或相反的情况。
:::

## React DevTools

浏览器安装 React DevTools 扩展，两个面板最关键。

| 面板 | 用途 |
| --- | --- |
| Components | 组件树、props/state 实时查看与修改、定位是哪个组件渲染的 |
| Profiler | 录制一次交互，看每个组件渲染了几次、耗时多少 |

```tsx title="代码里的 Profiler"
import { Profiler } from "react";

function onRender(id, phase, actualDuration) {
  console.log(id, phase, actualDuration.toFixed(1), "ms");
}

export function App() {
  return (
    <Profiler id="App" onRender={onRender}>
      <Dashboard />
    </Profiler>
  );
}
```

::: tip 排查「为什么渲染这么多次」
DevTools 的 Components 面板打开齿轮里的「Highlight updates when components render」，操作时会看到重渲染的组件闪烁。先定位范围，再看是状态、父组件还是 Context 触发。
:::

## ESLint 与格式化

```bash title="安装"
npm i -D eslint @eslint/js typescript-eslint \
  eslint-plugin-react-hooks eslint-plugin-react-refresh prettier
```

```js title="eslint.config.js"
import js from "@eslint/js";
import tseslint from "typescript-eslint";
import reactHooks from "eslint-plugin-react-hooks";
import prettier from "eslint-config-prettier";

export default [
  js.configs.recommended,
  ...tseslint.configs.recommended,
  {
    plugins: { "react-hooks": reactHooks },
    rules: {
      ...reactHooks.configs.recommended.rules,
      "no-console": ["warn", { allow: ["warn", "error"] }],
    },
  },
  prettier,
];
```

| 插件 | 检查什么 |
| --- | --- |
| `eslint-plugin-react-hooks` | Hooks 调用规则、依赖数组缺失 |
| `typescript-eslint` | 类型相关的写法问题 |
| `eslint-plugin-react` | JSX 约定（按需开启） |
| Prettier | 缩进、引号、换行 |

::: danger 别关掉 `react-hooks/exhaustive-deps`
这条规则报「缺少依赖」时，几乎每次都是真问题（闭包过期值）。与其加注释屏蔽，不如重构：把函数搬进 effect、用 `useCallback` 稳定引用，或用函数式更新消除依赖。
:::

## TypeScript 配置

```json title="tsconfig.json"
{
  "compilerOptions": {
    "target": "ES2022",
    "lib": ["ES2023", "DOM", "DOM.Iterable"],
    "module": "ESNext",
    "moduleResolution": "bundler",
    "jsx": "react-jsx",
    "strict": true,
    "noUncheckedIndexedAccess": true,
    "noUnusedLocals": true,
    "verbatimModuleSyntax": true,
    "types": ["vite/client"],
    "skipLibCheck": true,
    "noEmit": true
  },
  "include": ["src"]
}
```

| 选项 | 说明 |
| --- | --- |
| `jsx: "react-jsx"` | 新 JSX 转换，文件里不用 `import React` |
| `strict: true` | 打开全部严格检查 |
| `noUncheckedIndexedAccess` | 下标访问返回 `T \| undefined` |
| `verbatimModuleSyntax` | 强制 `import type`，类型可被擦除 |

::: note 新 JSX 转换之后不需要 import React
React 17 起 JSX 会被编译成 `jsx()` 调用而不是 `React.createElement`，所以文件顶部不再需要 `import React from "react"`。老教程里写的那一行现在只会被 ESLint 报未使用。
:::

## 常用依赖一览

| 类别 | 常用包 |
| --- | --- |
| 路由 | `react-router-dom`、Next.js |
| 数据请求 | `@tanstack/react-query`、`swr`、`axios` |
| 状态 | `zustand`、`jotai`、`@reduxjs/toolkit` |
| 表单 | `react-hook-form` + `zod` |
| UI 库 | `antd`、MUI、`shadcn/ui`、`radix-ui` |
| 样式 | `tailwindcss`、CSS Modules |
| 工具 | `clsx`、`date-fns`、`lodash-es` |
| 测试 | `vitest`、`@testing-library/react`、`msw` |

## 小结

- 学 React 先用 Vite，需要 SEO 或服务端能力再上 Next.js。
- `StrictMode` 要一直开着，它暴露的正是生产环境才发作的副作用问题。
- 组件名必须大写，否则会被当成原生标签渲染，而且不报错。
- 别名要在 Vite 与 TypeScript 两处同时配置。
- React DevTools 的 Components 与 Profiler 是排查重渲染的主要工具。
- `react-hooks/exhaustive-deps` 报错基本都是真问题，改代码而不是屏蔽。
- 新 JSX 转换之后不需要 `import React`。
- React 生态需要自己选型，路由、请求、状态、表单各挑一个即可。
