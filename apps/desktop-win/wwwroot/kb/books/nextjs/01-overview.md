Next.js 是 React 官方生态里最成熟的全栈框架。很多人对它的印象停在「React 加个路由」，但从 13 版本引入 App Router 之后，它改的是更底层的东西：**组件在哪里渲染、数据在哪里获取、缓存由谁决定**。

Next.js 16（2025 年 10 月发布）把这三件事又往前推了一步。这一章先把它的定位、心智模型和版本变化讲清楚，后面的 19 章都建立在这几个概念上。

## 它解决的真实问题

只用 React + Vite 写一个应用，你会遇到这些事，而且每一件都要自己搭：

| 问题 | 自己搭的代价 | Next.js 的答案 |
| --- | --- | --- |
| 路由 | 装 React Router，手写路由表 | 文件夹即路由，嵌套布局免费 |
| 首屏与 SEO | 纯 CSR 首屏白屏，爬虫看不到内容 | 服务端渲染、静态生成开箱可用 |
| 数据获取 | 客户端 `useEffect` 请求，瀑布明显 | 服务端组件里直接 `await` |
| 图片与字体 | 手动压缩、自托管、处理 CLS | `next/image`、`next/font` |
| 代码分割 | 配打包器、手动 `React.lazy` | 按路由自动分割 |
| 构建 | 自己配 Vite / webpack | Turbopack 默认开箱即用 |

它提供的是一个**约定优于配置的全栈骨架**：路由、渲染、数据、缓存、资源优化全都在框架里有默认答案，你只需要写页面和业务逻辑。

## 三个必须先建立的心智模型

**第一，组件分两种。** App Router 里默认所有组件都是 **Server Component**：它们在服务器上渲染，产物是 HTML，**不发送 JavaScript 到浏览器**。需要交互（`useState`、事件处理、浏览器 API）时，文件顶部加 `'use client'` 变成 **Client Component**。

```tsx title="app/posts/[slug]/page.tsx"
import { db } from '@/lib/db';

// 服务端组件：async 函数，可以直接 await 数据库
export default async function PostPage({
  params,
}: {
  params: Promise<{ slug: string }>;
}) {
  const { slug } = await params;        // Next 16 必须 await
  const post = await db.post.findUnique({ where: { slug } });

  if (!post) return <p>文章不存在</p>;

  return (
    <article>
      <h1>{post.title}</h1>
      <p>{post.content}</p>
      <LikeButton postId={post.id} />   {/* 客户端组件 */}
    </article>
  );
}
```

**第二，渲染模式是按页面自动选的。** 一个页面如果只读静态数据，构建时就生成 HTML；一旦读了 `cookies()`、`searchParams`、或用了未缓存的 `fetch`，它就变成「每个请求都渲染」。你不需要手动声明 `SSR` 或 `SSG`，框架根据代码推断。

**第三，缓存要显式开启。** Next.js 16 把缓存改成了 opt-in：`"use cache"` 指令 + `cacheLife` / `cacheTag` 才能缓存，只有被缓存的东西才会被重验证。这取代了 13–14 里那套「默认全缓存、哪里不对关哪里」的隐式模型。

::: key 一句话概括
**服务端组件负责「取数 + 出 HTML」，客户端组件负责「交互」，缓存用手写 `"use cache"` 声明，动态部分用 `<Suspense>` 流式补上。**
:::

## Next.js 16 的几个关键变化

如果你看过 14 或 15 的教程，下面这些是最容易踩的差异：

| 变化 | 15 及以前 | 16 |
| --- | --- | --- |
| `params` / `searchParams` | 同步可读，异步写法兼容 | **只能 `await`**，同步访问已移除 |
| `cookies()` / `headers()` | 兼容同步 | **只能 `await`** |
| 中间件 | `middleware.ts` | 改名 **`proxy.ts`**，导出 `proxy` 函数 |
| `next lint` | 内置命令 | **已移除**，改用 ESLint CLI |
| 打包器 | webpack 默认 | **Turbopack 默认**，构建快 2–5 倍 |
| `fetch` 缓存 | 默认缓存（13）/ 默认不缓存（15） | 默认不缓存，缓存要显式声明 |
| 缓存模型 | 路由段配置 `dynamic` / `revalidate` | **Cache Components**（`cacheComponents: true`），由 `"use cache"` 取代 |

```tsx title="app/posts/page.tsx（异步 searchParams）"
export default async function PostsPage({
  searchParams,
}: {
  searchParams: Promise<{ q?: string }>;
}) {
  const { q } = await searchParams;
  const posts = await searchPosts(q ?? '');
  return <PostList posts={posts} />;
}
```

```ts title="proxy.ts（原 middleware.ts）"
import { NextResponse, type NextRequest } from 'next/server';

export function proxy(request: NextRequest) {
  const token = request.cookies.get('session')?.value;
  if (!token && request.nextUrl.pathname.startsWith('/dashboard')) {
    return NextResponse.redirect(new URL('/login', request.url));
  }
  return NextResponse.next();
}

export const config = {
  matcher: ['/dashboard/:path*', '/login'],
};
```

::: warn 别照抄老教程
中文社区里大量 Next.js 文章写于 13–14 时期，还在用 `const { id } = params`、`middleware.ts`、`getServerSideProps`。这些代码在 16 里会直接报错或语义变了。本手册统一按 16 的写法写，遇到老代码时知道对应关系即可。
:::

## 运行时：Node.js 还是 Edge

Next.js 16 支持两种运行时：

| 维度 | Node.js（默认） | Edge |
| --- | --- | --- |
| 启动 | 常驻进程 | 冷启动更快、离用户更近 |
| 数据库直连 | 支持（TCP、连接池） | 受限，通常要走 HTTP 驱动 |
| 文件系统 | 支持 | 不支持 |
| 原生模块 | 支持 | 不支持 |
| 适合 | 业务主力、查库、图片处理 | 简单的鉴权、A/B、地理位置逻辑 |

默认用 Node.js，只有确实需要「离用户近」或「极快冷启动」时才切到 Edge。

## 什么项目适合 Next.js

**适合：**

- 需要 SEO 的内容型站点：电商、博客、文档、营销页；
- 需要服务端能力和前端一体化的产品：后台 + 前台 + API；
- 中小团队想用一个框架吃下前后端（Server Actions 让「写接口」都能省掉）；
- 已经熟悉 React，想顺手获得 SSR、图片字体优化、路由。

**不太适合：**

- 内部工具、纯管理后台——不做 SEO 的话 Vite + React 更轻快；
- 对「每次请求都动态渲染、缓存行为要精确掌控」要求极高的场景，需要仔细配置 Cache Components；
- 团队不熟悉 React 服务端 / 客户端的心智模型，上线初期容易在 `'use client'` 上踩坑；
- 需要极致的静态站点（可考虑 Astro 等）。

## 和 Vite + React、Remix、Nuxt 的对比

| 维度 | Next.js 16 | Vite + React | Remix | Nuxt |
| --- | --- | --- | --- | --- |
| 定位 | 全栈 React 框架 | 纯前端构建工具 | 全栈 React（Web 标准优先） | 全栈 Vue 框架 |
| 默认渲染 | 服务端组件 + 混合渲染 | CSR | 服务端渲染 | 服务端渲染 |
| 路由 | 文件夹约定 | 自己选 | 文件夹约定 | 文件夹约定 |
| 数据获取 | 服务端组件直接 await | 客户端 fetch | loader / action | `useAsyncData` |
| 缓存 | 显式 `"use cache"` | 自己管 | HTTP 缓存为主 | 自己管 |
| 生态 | 最大 | 最灵活 | 中等 | Vue 生态最大 |

选型上：**要 SEO + 全栈 → Next.js**；**纯 SPA 后台 → Vite + React**；**已经深度使用 Vue → Nuxt**；**认同 Web 标准、喜欢 Form 原生提交 → 可以看 Remix**。

## 这本手册怎么读

全书 20 章，分七个部分：

- **起步（1–3）**：认识框架、装好项目、理解 App Router 的约定；
- **渲染核心（4–7）**：服务端/客户端组件、渲染模式与流式、数据获取、缓存与重验证——这四章是重点；
- **路由与页面（8–10）**：导航、表单与 Server Actions、样式与 UI；
- **数据与缓存（11–13）**：Route Handler 与 proxy、认证、数据库；
- **全栈能力（14–15）**：国际化与 SEO、状态管理；
- **工程与体验（16–18）**：测试、部署、性能；
- **进阶与实战（19–20）**：从 Pages Router 迁移、避坑与面试。

建议先读 4–7 章。Next.js 里 90% 的「玄学问题」——数据不更新、页面莫名变慢、构建报错——根源都在这四章。

::: tip 需要的前置知识
读下去需要：React 基础（组件、props、hooks）、TypeScript、了解 HTTP 与浏览器渲染流程。React Server Components 的概念会在第 4 章从零讲起，不需要提前学。
:::

## 小结

- Next.js 是约定优于配置的全栈 React 框架，解决路由、渲染、数据、缓存、资源优化五件事；
- 组件分服务端（默认）与客户端（`'use client'`），前者不发送 JS；
- 渲染模式按页面自动推断，读动态 API 或未缓存数据就会变成动态渲染；
- Next.js 16 的缓存是显式的：`"use cache"` + `cacheLife` + `cacheTag`；
- 16 的破坏性变化：`params`/`searchParams`/`cookies()` 必须 await、`middleware.ts` 改名 `proxy.ts`、`next lint` 移除、Turbopack 默认；
- 默认用 Node.js 运行时，Edge 只在确实需要时用；
- 适合 SEO + 全栈场景，纯 SPA 后台用 Vite 更轻。

下一章从零建一个 Next.js 16 项目，把每个配置项讲清楚。
