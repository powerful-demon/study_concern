`create-next-app` 几秒钟就能生成一个能跑的项目，但生成的每一个文件、每一个选项都会影响后面几个月的开发体验。这一章把脚手架、目录约定、配置文件讲清楚。

## 环境要求

Next.js 16 的最低要求：

| 依赖 | 最低版本 | 说明 |
| --- | --- | --- |
| Node.js | **20.9+** | 推荐 24 LTS（见 Node.js 手册） |
| React | **19** | Next 16 已不支持 React 18 |
| TypeScript | 5.1+ | 建议 5.x 最新 |
| 包管理器 | npm / pnpm / yarn / bun | 任选一个，别混用 |

```bash title="确认版本"
node -v        # v20.9.0 以上
npx create-next-app@latest --version
```

## 创建项目

```bash title="交互式创建（推荐）"
npx create-next-app@latest my-app
```

会依次问你几个问题，每个都值得理解：

```text title="create-next-app 的选项"
✔ Would you like to use TypeScript?        → 是
✔ Which linter would you like to use?      → ESLint
✔ Would you like to use Tailwind CSS?      → 是（不用就选否）
✔ Would you like your code inside src/?    → 是（团队协作推荐）
✔ Would you like to use App Router?        → 是
✔ Would you like to use Turbopack?         → 是（16 默认）
✔ Would you like to customize the import alias? → 否（默认 @/*）
```

也可以一次性通过参数创建，适合脚本和 CI：

```bash title="非交互创建"
npx create-next-app@latest my-app \
  --ts --eslint --tailwind --src-dir \
  --app --use-npm --import-alias "@/*" --no-turbopack=false
```

参数含义：

| 参数 | 作用 | 建议 |
| --- | --- | --- |
| `--ts` / `--js` | 语言 | 新项目一律 TS |
| `--eslint` / `--biome` | 代码检查 | 用 ESLint（生态最全） |
| `--tailwind` / `--no-tailwind` | 样式方案 | 新项目建议 yes，也可用 CSS Modules |
| `--src-dir` | 代码放进 `src/` | 有 `app/`、`public/`、配置文件的仓库更清爽 |
| `--app` / `--pages` | 路由模式 | 新项目用 App Router |
| `--import-alias` | 路径别名 | `@/*` 是默认且最好记的 |

::: tip 为什么不建议 `--js`
Next.js 16 里 Server Actions、`params` 都是异步的，返回类型、表单状态、缓存标签这些地方，没有类型提示极容易写错。TS 的收益在 App Router 里比在纯 React 项目里更大。
:::

## 生成的项目长什么样

```text title="默认目录结构"
my-app/
├── src/
│   ├── app/
│   │   ├── layout.tsx        # 根布局（必须有）
│   │   ├── page.tsx          # 首页
│   │   ├── globals.css       # 全局样式
│   │   └── favicon.ico
│   └── ...
├── public/                   # 静态资源（原样提供服务）
├── next.config.ts
├── tsconfig.json
├── eslint.config.mjs
├── postcss.config.mjs
├── package.json
└── .gitignore
```

`app/` 文件夹下每个子文件夹是一个路由段。`app/layout.tsx` 是根布局，必须包含 `<html>` 和 `<body>`：

```tsx title="src/app/layout.tsx"
import type { Metadata } from 'next';
import { Inter } from 'next/font/google';
import './globals.css';

const inter = Inter({ subsets: ['latin'], variable: '--font-sans' });

export const metadata: Metadata = {
  title: 'My App',
  description: '用 Next.js 16 构建',
};

export default function RootLayout({
  children,
}: Readonly<{ children: React.ReactNode }>) {
  return (
    <html lang="zh-CN">
      <body className={inter.variable}>{children}</body>
    </html>
  );
}
```

```tsx title="src/app/page.tsx"
export default function HomePage() {
  return (
    <main>
      <h1>你好，Next.js</h1>
    </main>
  );
}
```

```bash title="本地开发"
npm run dev          # http://localhost:3000
```

## package.json 里的脚本

```json title="package.json"
{
  "scripts": {
    "dev": "next dev",
    "build": "next build",
    "start": "next start",
    "lint": "eslint ."
  }
}
```

| 命令 | 作用 | 注意 |
| --- | --- | --- |
| `next dev` | 开发服务器，热更新 | 16 默认 Turbopack |
| `next build` | 生产构建，输出 `.next/` | 会打印路由的静态/动态表 |
| `next start` | 用构建产物启动 | 必须先 `build`；**不适合部署到 Vercel 以外的静态托管就开这个** |
| `next lint` | 已在 16 移除 | 直接用 `eslint` |
| `next build --debug-prerender` | 排查预渲染问题 | 构建失败时很有用 |

::: warn `next start` 不是万能的
它要求 Node.js 服务器常驻。如果要部署到纯静态托管的 CDN（不支持 Node），需要 `output: 'export'`，代价是失去动态渲染、Server Actions、Route Handler 等能力。第 17 章会详细对比。
:::

## next.config.ts 的常用配置

Next.js 16 的配置文件是 TypeScript 的 `next.config.ts`（也支持 `.mjs` / `.js`）：

```ts title="next.config.ts"
import type { NextConfig } from 'next';

const nextConfig: NextConfig = {
  // 生产构建产物更小，适合 Docker 部署
  output: 'standalone',

  // 开发时允许通过局域网 / 代理访问
  allowedDevOrigins: ['192.168.1.20'],

  images: {
    // 远程图片域名白名单
    remotePatterns: [
      { protocol: 'https', hostname: 'images.example.com' },
    ],
  },

  experimental: {
    // 只在你确认要用的实验特性上打开
  },
};

export default nextConfig;
```

常用配置项：

| 配置 | 作用 |
| --- | --- |
| `output` | `'standalone'` 生成独立部署包；`'export'` 纯静态导出 |
| `cacheComponents` | 开启 Cache Components（`"use cache"` 那一套，第 7 章） |
| `images.remotePatterns` | 允许 `<Image>` 加载哪些远程域名 |
| `basePath` / `assetPrefix` | 部署在子路径或 CDN 前缀时用 |
| `redirects` / `rewrites` | 在代理层之前做跳转与转发 |
| `headers` | 给所有响应加安全头 |
| `env` | 编译期注入环境变量（不建议，优先运行时读） |
| `typedRoutes` | 生成类型安全的路由字符串 |

`headers` 是上线必配的安全基线：

```ts title="next.config.ts（安全响应头）"
const nextConfig: NextConfig = {
  async headers() {
    return [
      {
        source: '/(.*)',
        headers: [
          { key: 'X-Content-Type-Options', value: 'nosniff' },
          { key: 'Referrer-Policy', value: 'strict-origin-when-cross-origin' },
          { key: 'X-Frame-Options', value: 'SAMEORIGIN' },
        ],
      },
    ];
  },
};
```

## 环境变量

Next.js 的环境变量分两类，这个区别是安全边界：

| 变量名 | 在哪能用 | 会不会进客户端包 |
| --- | --- | --- |
| `DATABASE_URL` | 只服务端 | 不会（除非你手动传进去） |
| `NEXT_PUBLIC_API_URL` | 服务端 + 浏览器 | **会**，编译时内联 |

```ini title=".env.local"
DATABASE_URL=postgres://user:pass@localhost:5432/app
NEXT_PUBLIC_SITE_URL=https://example.com
```

```tsx title="使用环境变量"
// 服务端组件 / Server Action 里：任意变量都能读
const dbUrl = process.env.DATABASE_URL;

// 客户端组件里：只能读 NEXT_PUBLIC_ 开头的
const siteUrl = process.env.NEXT_PUBLIC_SITE_URL;
```

::: danger `NEXT_PUBLIC_` 就是公开的
带这个前缀的变量会被打进浏览器 bundle，任何人都能看到。**API Key、数据库密码、密钥一律不要加这个前缀**。需要给客户端用的配置，通过服务端接口或 Server Action 传。
:::

环境变量文件按优先级加载（`.env.local` 最高），`.` 开头的文件默认被 `.gitignore` 忽略，记得提供 `.env.example`。

## TypeScript 与路径别名

`tsconfig.json` 里最关键的是这两项：

```json title="tsconfig.json（关键片段）"
{
  "compilerOptions": {
    "strict": true,
    "moduleResolution": "bundler",
    "jsx": "preserve",
    "plugins": [{ "name": "next" }],
    "paths": {
      "@/*": ["./src/*"]
    }
  }
}
```

- `plugins: [{ "name": "next" }]` 让 VS Code 有 Next.js 的路由类型提示；
- `paths` 让 `@/components/button` 指向 `src/components/button`，避免 `../../../`；
- `moduleResolution: "bundler"` 是 Next 的默认值，别改成 `node`。

类型检查（CI 里必跑）：

```bash title="类型检查"
npx tsc --noEmit
```

## ESLint 配置

Next.js 16 移除了 `next lint`，改用 ESLint CLI。`create-next-app` 已经生成好的配置长这样：

```js title="eslint.config.mjs"
import { defineConfig, globalIgnores } from 'eslint/config';
import nextVitals from 'eslint-config-next/core-web-vitals';
import nextTs from 'eslint-config-next/typescript';

const eslintConfig = defineConfig([
  ...nextVitals,
  ...nextTs,
  globalIgnores([
    '.next/**',
    'out/**',
    'build/**',
    'next-env.d.ts',
  ]),
]);

export default eslintConfig;
```

`core-web-vitals` 会把和 Core Web Vitals 相关的规则提升为 error（比如用了 `<img>` 而不是 `<Image>`、同步脚本），新项目建议保留。

## 推荐的目录组织

项目长大以后，`app/` 里堆满文件是最常见的失控点。推荐按「路由 + 领域」组织：

```text title="中型项目的目录"
src/
├── app/
│   ├── (marketing)/          # 路由组：营销页
│   │   ├── about/page.tsx
│   │   └── pricing/page.tsx
│   ├── (shop)/               # 路由组：商城
│   │   ├── products/[id]/page.tsx
│   │   └── cart/page.tsx
│   ├── dashboard/
│   │   ├── layout.tsx
│   │   └── page.tsx
│   ├── api/                  # Route Handlers
│   │   └── webhook/route.ts
│   ├── layout.tsx
│   └── globals.css
├── components/               # 跨路由复用的 UI
│   ├── ui/                   # 基础组件（按钮、输入框）
│   └── features/             # 按业务域分的组件
├── lib/                      # db、auth、utils
└── types/
```

原则：**`app/` 只放路由相关文件**（page、layout、loading、error、route 等约定文件），可复用的组件、工具、数据访问都放在 `app/` 外面，否则会被误当成路由。

## 小结

- Next.js 16 要求 Node.js 20.9+、React 19；
- `create-next-app` 的选项里，TS、App Router、`src/`、`@/*` 别名是默认选择；
- `app/` 下每个文件夹是一个路由段，根布局必须有 `<html>` 和 `<body>`；
- `next lint` 已移除，用 `eslint .`；构建会顺带做类型检查；
- `output: 'standalone'` 适合 Docker，`'export'` 是纯静态但失去动态能力；
- `NEXT_PUBLIC_` 前缀的变量会进浏览器包，敏感配置不要加前缀；
- `app/` 只放约定文件，组件和工具放在外面。

下一章进入 App Router 的路由规则。
