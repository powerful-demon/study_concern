这一章是查漏补缺用的。前半部分是真实项目里反复出现的坑，中间是面试常问的问题，最后一页是速查表。

## 20 个高频坑

### 服务端 / 客户端边界

**1. 为了用 `useState` 把整页加上 `'use client'`。** 整个页面都进了客户端包，首屏变慢。应该只把交互部分抽成叶子组件。

**2. 在服务端组件里写 `onClick`。** 报 `Event handlers cannot be passed to Client Component props`。事件处理只能在客户端组件里。

**3. 把函数当 props 传给客户端组件。** 报 `Functions cannot be passed directly`。要么改成 Server Action，要么在客户端内部定义。

**4. 在渲染期间用 `Date.now()` / `Math.random()` / `window`。** 服务端与客户端渲染结果不一致，水合报错。放到 `useEffect` 里。

**5. 把数据库客户端 import 到客户端文件。** 要么构建失败，要么把连接串打进浏览器包。

### 数据与缓存

**6. 忘了 `await params`。** Next.js 16 里 `params` 是 Promise，直接 `params.id` 会报 `undefined`。

**7. 页面莫名其妙变慢。** 在页面里读了 `cookies()` 或 `searchParams`，页面从静态变成每次请求渲染。检查构建输出的 ƒ 标记。

**8. 写了数据页面不更新。** 用了 `"use cache"` 但写操作后没调 `revalidateTag` / `revalidatePath`。

**9. 缓存了带用户维度的数据却没有用户 ID。** 不同用户看到同一个人的数据，这是安全事故。缓存键必须包含用户或租户维度。

**10. 在 `next dev` 里验证缓存。** 开发模式的缓存行为和生产不完全一致，缓存问题一定要用 `next start` 验证。

### 渲染与请求

**11. 串行请求形成瀑布。** 两个不相关的请求写了两个 `await`。用 `Promise.all`。

**12. 慢数据阻塞整个页面。** 没有用 Suspense 包住慢部分，首屏要等最慢的接口。用 `<Suspense fallback>` + `loading.tsx`。

**13. `useSearchParams` 没包 Suspense。** 静态生成时报错。要么包 `<Suspense>`，要么在服务端读 `searchParams`。

**14. 客户端的 `useRouter` 从 `next/router` 导入。** 那是 Pages Router 的包，App Router 必须用 `next/navigation`。

### 工程与部署

**15. `NEXT_PUBLIC_` 里放密钥。** 会被打进浏览器包，任何人都能看到。

**16. 把动态路由改成 `output: 'export'`。** 构建直接失败——Server Actions、Route Handler、动态渲染全都不能用。

**17. Prisma 在开发里连接数爆炸。** 热更新每次都 new 一个 client。用全局单例。

**18. 容器部署时 `HOSTNAME` 没设成 `0.0.0.0`。** 容器外访问不到服务。

**19. Nginx 没关 `proxy_buffering`。** 流式渲染被攒成一个包，用户看不到渐进加载。

**20. 生产环境 `next start` 前没 `next build`。** 启动的是旧产物，改了代码也没生效。

::: tip 怎么避免这些坑
靠工具：ESLint 的 `core-web-vitals` 规则能抓一部分、`tsc --noEmit` 抓类型、`next build` 抓边界问题、Playwright 抓行为问题。把检查放进 CI，比背清单有效。
:::

## 面试题

### 基础与原理

**Q：Next.js 和 React 是什么关系？**

React 是 UI 库，负责组件与渲染；Next.js 是建立在 React 之上的全栈框架，提供路由、渲染模式、数据获取、缓存、资源优化和部署能力。

**Q：Next.js 16 相比 15 有哪些破坏性变化？**

`params` / `searchParams` / `cookies()` / `headers()` 只能异步访问；`middleware.ts` 改名为 `proxy.ts`；`next lint` 移除；Turbopack 成为默认打包器；fetch 默认不缓存；引入 Cache Components 的显式缓存模型。

**Q：App Router 和 Pages Router 的区别？**

App Router 基于文件夹约定路由，默认使用服务端组件，支持嵌套布局、流式渲染、Server Actions、`"use cache"`；Pages Router 使用 `pages/` 与 `getServerSideProps` / `getStaticProps`，整个组件树都在客户端。

**Q：为什么 Next.js 16 把 middleware 改名为 proxy？**

它做的是网络边界的请求拦截与转发，不是应用内中间件；改名是为了避免把它当成可以随意发请求、查库的「中间件」。

### 服务端组件

**Q：Server Component 和 Client Component 的区别？**

服务端组件在服务器执行，可以 `async`、直接访问数据库和密钥，产物不发送 JS；客户端组件在浏览器水合，支持状态、副作用、事件和浏览器 API，会发送 JS。

**Q：`'use client'` 写在哪里？有什么坑？**

写在文件顶部第一行。它是边界标记，会把这个文件 import 的模块都变成客户端模块，所以要写在尽量小的叶子文件上。

**Q：服务端组件可以把函数传给客户端组件吗？**

普通函数不行（不可序列化）；Server Action 可以，因为它传递的是服务端函数的引用。

**Q：为什么服务端组件不能直接用 `useState`？**

服务端组件只渲染一次（在服务器），没有客户端生命周期，状态与交互必须发生在会水合的客户端组件里。

### 渲染与缓存

**Q：静态渲染和动态渲染怎么判定？**

渲染期间读取了动态 API（`cookies()`、`headers()`、`searchParams`）或未缓存的数据，页面就是动态的；否则在构建时静态生成。

**Q：什么是流式渲染？**

服务端把 HTML 分块发送，先用静态外壳和 Suspense 的 fallback 占位，慢数据就绪后再补上。用户能更早看到内容，TTFB 也更快。

**Q：Page Router 的 ISR 在 App Router 里怎么写？**

默认静态生成 + `"use cache"` 配合 `cacheLife` 控制重验证周期，或用 `revalidatePath` / `revalidateTag` 做按需失效。

**Q：Next.js 的缓存分哪几层？**

请求内去重（React `cache`）、持久化数据缓存（`"use cache"` 或 fetch 缓存）、全路由缓存、客户端 Router Cache。失效策略分别对应不同的 API。

### 全栈能力

**Q：Server Action 和 Route Handler 的区别？**

Server Action 是给页面里表单和按钮用的服务端函数，走同一套 RSC 协议，支持渐进增强；Route Handler 是标准 HTTP 端点，适合第三方和移动端调用。

**Q：在 Next.js 里怎么保证接口安全？**

Action 和 Route Handler 都是公开端点，必须在里面校验登录态与资源归属；不能信任客户端传来的用户标识；敏感逻辑只在服务端执行。

**Q：Next.js 怎么部署？**

按构建产物选：有 Dynamic 路由和 Server Action 就需要 Node 服务器（Vercel、Docker standalone、K8s）；纯静态可以用 `output: 'export'` 部署到 CDN。

## 速查表

### 约定文件

| 文件 | 作用 |
| --- | --- |
| `page.tsx` | 路由页面 |
| `layout.tsx` | 共享布局，导航不重渲染 |
| `template.tsx` | 每次导航重新挂载 |
| `loading.tsx` | 加载态（Suspense） |
| `error.tsx` | 错误边界（客户端组件） |
| `not-found.tsx` | 404 展示 |
| `route.ts` | API 端点 |
| `proxy.ts` | 请求拦截（原 middleware） |

### 常用导入

| 用途 | 导入 |
| --- | --- |
| 导航组件 | `Link` from `next/link` |
| 客户端路由 | `useRouter` / `usePathname` / `useSearchParams` from `next/navigation` |
| 跳转与 404 | `redirect` / `notFound` from `next/navigation` |
| Cookie 与头 | `cookies` / `headers` from `next/headers` |
| 图片 | `Image` from `next/image` |
| 字体 | `next/font/google` 或 `next/font/local` |
| 元数据 | `metadata` / `generateMetadata` |
| 缓存 | `"use cache"`、`cacheLife`、`cacheTag`、`revalidateTag` |

### 常用命令

```bash title="命令速查"
npx create-next-app@latest
npm run dev
npm run build
npm run start
npx tsc --noEmit
npx eslint .
npx @next/codemod@canary next-async-request-api .
ANALYZE=true npm run build
npx playwright test
```

### 目录结构

```text title="推荐结构"
src/
  app/
    (marketing)/
    (shop)/
    api/
    layout.tsx
  components/
    ui/
  lib/
```

## 写在最后

Next.js 的知识点看着多，其实都围绕一条主线：**一次请求进来，怎么用最少的客户端 JS、最快的速度，把正确的内容送到用户面前。**

如果你能独立完成下面这件事，这份手册的内容就算真正掌握了：

> 用 Next.js 16 做一个带 SEO、国际化、登录、数据库、Server Actions、缓存与重验证的站点，并且能说清每个页面为什么是静态还是动态、数据为什么会被缓存、什么时候失效。

从第 1 章读到这里，你已经有了全部素材。剩下的就是动手。
