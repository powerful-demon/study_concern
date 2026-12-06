2016 到 2023 年之间写的 Next.js 项目，基本都是 Pages Router：`pages/` 目录、`getServerSideProps`、`getStaticProps`。这套东西仍然能用，但新能力——服务端组件、Server Actions、`"use cache"`、流式渲染——只在 App Router 里。

这一章讲两件事：**Pages Router 的概念在 App Router 里对应什么**，以及**怎么渐进式迁移而不大爆炸**。

## 概念对照表

| Pages Router | App Router | 说明 |
| --- | --- | --- |
| `pages/index.tsx` | `app/page.tsx` | 首页 |
| `pages/about.tsx` | `app/about/page.tsx` | 静态页 |
| `pages/users/[id].tsx` | `app/users/[id]/page.tsx` | 动态路由 |
| `pages/_app.tsx` | `app/layout.tsx` | 全局包裹与 Provider |
| `pages/_document.tsx` | `app/layout.tsx` | `<html>` / `<body>` 现在写在布局里 |
| `pages/api/*.ts` | `app/api/*/route.ts` | API 路由 |
| `getServerSideProps` | 在 Server Component 里直接 `await` | 不再需要单独的导出 |
| `getStaticProps` | 在 Server Component 里 `await` + 缓存 | 静态生成默认行为 |
| `getStaticPaths` | `generateStaticParams` | 返回参数数组 |
| `useRouter`（`next/router`） | `useRouter`（`next/navigation`） | 包不一样，API 也不同 |
| `next/head` | `export const metadata` / `generateMetadata` | 声明式 |
| `middleware.ts` | `proxy.ts`（16 起改名） | 逻辑基本一致 |

::: warn 两个 useRouter 不是同一个
`next/router`（Pages）和 `next/navigation`（App）不兼容。迁移后如果 import 没改，运行时会直接报错或跳转失效。搜索 `from 'next/router'` 是迁移的第一步。
:::

## 数据获取的迁移

### getServerSideProps → 直接 await

```tsx title="pages/products/[id].tsx（旧）"
import type { GetServerSideProps } from 'next';

export const getServerSideProps: GetServerSideProps = async ({ params }) => {
  const product = await getProduct(String(params?.id));
  return { props: { product } };
};

export default function ProductPage({ product }: { product: Product }) {
  return <h1>{product.name}</h1>;
}
```

```tsx title="app/products/[id]/page.tsx（新）"
export default async function ProductPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = await params;
  const product = await getProduct(id);
  return <h1>{product.name}</h1>;
}
```

数据获取从「一个导出函数」变成了「组件本身」，这正是收益所在：一个页面里可以取多次数据、可以把慢的那部分用 Suspense 包起来。

### getStaticProps → 默认静态 + 显式缓存

```tsx title="旧：静态生成 + 60 秒重验证"
export async function getStaticProps() {
  const posts = await getPosts();
  return { props: { posts }, revalidate: 60 };
}
```

```tsx title="新：默认静态；要缓存就加 use cache"
async function getCachedPosts() {
  'use cache';
  return getPosts();
}

export default async function PostsPage() {
  const posts = await getCachedPosts();
  return <PostList posts={posts} />;
}
```

不开启 Cache Components 的项目也可以继续用 `export const revalidate = 60`，但官方方向是 `"use cache"`。

### getStaticPaths → generateStaticParams

```tsx title="app/blog/[slug]/page.tsx"
export async function generateStaticParams() {
  const posts = await getPublishedPosts();
  return posts.map((post) => ({ slug: post.slug }));
}
```

## _app.tsx 与 _document.tsx

```tsx title="旧：pages/_app.tsx"
export default function App({ Component, pageProps }) {
  return (
    <ThemeProvider>
      <Component {...pageProps} />
    </ThemeProvider>
  );
}
```

```tsx title="新：app/layout.tsx"
import { ThemeProvider } from './providers';

export default function RootLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return (
    <html lang="zh-CN">
      <body>
        <ThemeProvider>{children}</ThemeProvider>
      </body>
    </html>
  );
}
```

`_document.tsx` 里的 `<Html>`、`<Head>`、`<Body>`、`<Main>` 都不需要了，`<html>` / `<body>` 直接写在根布局。

## next/head → metadata

```tsx title="旧：每个页面写 Head"
import Head from 'next/head';

export default function About() {
  return (
    <>
      <Head>
        <title>关于我们</title>
        <meta name="description" content="团队介绍" />
        <link rel="canonical" href="https://example.com/about" />
      </Head>
      <h1>关于我们</h1>
    </>
  );
}
```

```tsx title="新：导出 metadata"
import type { Metadata } from 'next';

export const metadata: Metadata = {
  title: '关于我们',
  description: '团队介绍',
  alternates: { canonical: 'https://example.com/about' },
};

export default function AboutPage() {
  return <h1>关于我们</h1>;
}
```

动态页面用 `generateMetadata(params)`。另外 Open Graph 的 `og:image` 如果需要在运行时生成，可以用 `opengraph-image.tsx`（`ImageResponse`）。

## 渐进迁移的五步

不要一次性搬家。推荐按下面的顺序：

```text title="渐进迁移路径"
1. 升级到 Next.js 16（保留 pages/，先让老代码在新版本上跑通）
2. 搭 app/ 骨架：app/layout.tsx + app/page.tsx，把 _app 的 Provider 搬过来
3. 新建页面一律写到 app/，老页面留在 pages/
4. 按「访问量 × 改造收益」排序，逐个把 pages/ 迁到 app/
5. 最后一个页面迁完，删除 pages/，移除 middleware
```

第 1 步是很多团队卡住的地方：先升级、别同时改架构，出问题时能清楚是升级引起的还是迁移引起的。

## 新旧并存的注意点

| 问题 | 处理 |
| --- | --- |
| 两个 `_app` / `layout` 的 Provider 重复 | 公共 Provider 提取成组件，两边各包一次 |
| 全局 CSS 只能在 App 的 `layout.tsx` 引入 | Pages 里的全局样式挪到 `pages/_app.tsx` 或按需 import |
| `next/router` 与 `next/navigation` 混用 | 按目录区分，逐步替换 |
| 路径冲突 | 同一个 URL 不能同时在 `pages/` 和 `app/` 里出现，构建会报错 |
| 中间件只有一份 | 统一放根目录的 `proxy.ts` |

## 迁移的常见故障

**`searchParams` 是 undefined。** App Router 里 `searchParams` 是 Promise，必须 `await`；而且读它会让页面变动态。

**`useRouter` 的 `push` 行为变了。** `next/navigation` 的 `router.push` 不再返回 Promise，滚动行为也不同；需要等待导航完成用 `startTransition`。

**`fallback: true` 的手写骨架没了。** 改成 `loading.tsx` 和 `<Suspense fallback>`。

**CSS 顺序变了。** App Router 里 `layout.tsx` import 的全局样式始终排最前，覆盖顺序可能和 Pages 不同，检查关键组件的优先级。

**路由组重名的 `page.tsx` 冲突。** 迁移时要确认 `pages/a.tsx` 和 `app/(group)/a/page.tsx` 不会同时存在。

## 迁移收益评估

| 收益 | 是否值得 |
| --- | --- |
| 服务端组件减少 JS 体积 | 首屏重的页面收益明显 |
| 直接查库、少一层接口 | 全栈项目收益大 |
| 流式渲染与 Suspense | 有慢数据源的页面收益大 |
| Server Actions | 表单多的后台收益大 |
| `"use cache"` 显式缓存 | 缓存行为难以捉摸的项目收益大 |
| 新特性（图片、字体、metadata） | 本来就该用，迁移后更顺 |

如果项目以静态内容为主、几乎不改，迁移的紧迫性不高；如果在持续迭代、首屏性能是痛点，早迁早受益。

## 小结

- Pages Router 的概念在 App Router 里都有对应，最大的变化是数据获取从导出函数变成组件内 `await`；
- `two useRouter` 不兼容，迁移先搜 `from 'next/router'`；
- `_app` / `_document` 合并成 `layout.tsx`，`next/head` 换成 `metadata`；
- 渐进迁移：先升级版本，再搭骨架，然后按收益排序逐个搬；
- 新旧并存时注意 Provider 重复、全局 CSS、路径冲突；
- 收益取决于页面是否重、是否全栈、是否有慢数据源。

最后一章做一次全面收口：避坑、面试与速查。
