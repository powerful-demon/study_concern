App Router 的核心规则只有一句：**文件夹定义路由，文件名定义行为**。理解这条规则，路由部分就没什么可猜的了。

## 约定文件一览

`app/` 目录下的每一个特殊文件名都有固定含义：

| 文件 | 作用 | 是否必须有 |
| --- | --- | --- |
| `page.tsx` | 路由的页面（可访问的 URL） | 是，否则该段不可访问 |
| `layout.tsx` | 共享布局，包裹子路由，导航时不重渲染 | 根布局必须有 |
| `template.tsx` | 类似 layout，但导航时重新挂载 | 否 |
| `loading.tsx` | 该段的加载态（基于 Suspense） | 否 |
| `error.tsx` | 该段的错误边界（必须是 Client Component） | 否 |
| `not-found.tsx` | `notFound()` 或未匹配路由时展示 | 否 |
| `route.ts` | Route Handler（API 端点） | 否 |
| `default.tsx` | 平行路由的兜底内容 | 平行路由时需要 |
| `global-error.tsx` | 根级错误边界（替代根布局） | 否 |

```text title="路由与文件的关系"
app/
├── layout.tsx              →  /（根布局）
├── page.tsx                →  /
├── about/page.tsx          →  /about
├── blog/
│   ├── layout.tsx          →  /blog/* 共用布局
│   ├── page.tsx            →  /blog
│   └── [slug]/page.tsx     →  /blog/:slug
└── dashboard/
    ├── layout.tsx          →  /dashboard/* 共用
    └── page.tsx            →  /dashboard
```

**只有 `page.tsx` 才会生成可访问的 URL。** 一个文件夹里可以只有 `layout.tsx` 和若干子文件夹，这很常见（比如 `app/(marketing)/`）。

## 动态段

方括号表示动态参数：

```tsx title="app/blog/[slug]/page.tsx"
export default async function BlogPost({
  params,
}: {
  params: Promise<{ slug: string }>;
}) {
  const { slug } = await params;
  const post = await getPost(slug);
  return <article>{post.title}</article>;
}
```

注意两点：

1. `params` 是 **Promise**（Next 15 起异步化，16 起强制），必须 `await`；
2. 路径参数永远是 **字符串**，需要数字时自己 `Number()` 并校验。

### 捕获所有段

```tsx title="app/docs/[...slug]/page.tsx"
export default async function Docs({
  params,
}: {
  params: Promise<{ slug: string[] }>;
}) {
  const { slug } = await params;
  // /docs/a/b/c → slug = ['a', 'b', 'c']
  return <pre>{slug.join(' / ')}</pre>;
}
```

`[...slug]` 要求至少一段；`[[...slug]]` 是可选捕获，连 `/docs` 本身也匹配（此时 `slug` 是 `undefined`）。

### 平行路由与拦截路由

这两个是进阶能力，用的时候再查即可，先知道它们存在：

| 语法 | 含义 | 典型场景 |
| --- | --- | --- |
| `@modal` | 平行路由（具名插槽） | 同一页面同时渲染多个独立区域 |
| `(.)folder` | 拦截同层路由 | 点开图片用弹窗显示，刷新后是独立页 |
| `(..)folder` | 拦截上一层 | 列表页里弹详情 |
| `(...)folder` | 拦截根层 | 从任何页面弹出同一个模态框 |

```tsx title="app/layout.tsx（平行路由插槽）"
export default function Layout({
  children,
  modal,
}: {
  children: React.ReactNode;
  modal: React.ReactNode;
}) {
  return (
    <>
      {children}
      {modal}
    </>
  );
}
```

## 布局与嵌套

`layout.tsx` 的特点是：**同一路由段内导航时，布局不会重新渲染**，状态会保留。

```tsx title="app/dashboard/layout.tsx"
import Sidebar from '@/components/sidebar';

export default function DashboardLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return (
    <div className="grid grid-cols-[240px_1fr]">
      <Sidebar />
      <section>{children}</section>
    </div>
  );
}
```

嵌套关系：

```text title="布局的嵌套"
app/layout.tsx                  ← 根布局（<html><body>）
└── app/dashboard/layout.tsx    ← 仪表盘布局（侧边栏）
    └── app/dashboard/page.tsx  ← 最终页面
```

布局**只能通过 `children` 接收子内容**，不能把数据传给子组件（要共享数据，用 Server Component 里的 fetch 去重或 Context）。

### layout 与 template 的区别

| | `layout.tsx` | `template.tsx` |
| --- | --- | --- |
| 导航时重新挂载 | 否 | **是** |
| 状态保留 | 保留 | 每次重置 |
| 适用 | 绝大多数场景 | 需要每次进页面重置状态、做进入动画 |

```tsx title="app/template.tsx"
'use client';

export default function Template({ children }: { children: React.ReactNode }) {
  return <div className="page-enter">{children}</div>;
}
```

## 路由组：(folder)

括号包裹的文件夹**不参与 URL**，只用于组织代码、给一组路由共享布局：

```text title="路由组"
app/
├── (marketing)/
│   ├── layout.tsx          ← 只作用于下面两组
│   ├── about/page.tsx      →  /about
│   └── pricing/page.tsx    →  /pricing
└── (shop)/
    ├── layout.tsx          ← 商城自己的布局
    ├── cart/page.tsx       →  /cart
    └── products/page.tsx   →  /products
```

典型用途：营销页和后台用两套完全不同的布局；给 `(marketing)` 和 `(shop)` 各自挂不同的 metadata 和字体。

::: warn 路由冲突
两个路由组里出现同一个路径（比如两个 `about/page.tsx`）会构建报错。路由组只是不显示在 URL 里，路径冲突依然存在。
:::

## 路由段配置

每个 `page.tsx` / `layout.tsx` / `route.ts` 可以导出一些配置：

```tsx title="app/products/page.tsx"
// 强制动态渲染（每次请求都渲染）
export const dynamic = 'force-dynamic';

// 或者：强制静态
// export const dynamic = 'force-static'

// 重新验证时间（秒），与"use cache"并存时以缓存模型为准
export const revalidate = 60;
```

| 配置 | 可选值 | 说明 |
| --- | --- | --- |
| `dynamic` | `'auto'` / `'force-dynamic'` / `'force-static'` / `'error'` | 控制静态与动态 |
| `revalidate` | `number` / `false` | 重新验证周期 |
| `runtime` | `'nodejs'` / `'edge'` | 运行时 |
| `fetchCache` | 多个值 | 仅 Pages Router 遗留，App Router 用缓存 API |
| `preferredRegion` | 区域 | 部署到 Vercel 时指定区域 |

::: note Next.js 16 的 Cache Components
如果项目开启了 `cacheComponents: true`，上面这些路由段配置会被 `"use cache"` + `cacheLife()` + `cacheTag()` 取代（见第 7 章）。两种模型不能混用，选一种贯穿整个项目。
:::

## 页面参数的类型

Next.js 16 会生成类型安全的页面 props。推荐写法：

```tsx title="app/blog/[slug]/page.tsx"
import type { PageProps } from 'next';

type Props = PageProps<'/blog/[slug]'>;

export default async function Page({ params, searchParams }: Props) {
  const { slug } = await params;
  const sp = await searchParams;
  return (
    <div>
      <h1>{slug}</h1>
      <p>page={String(sp?.page ?? '1')}</p>
    </div>
  );
}
```

如果没有开启类型插件，也可以手写：

```tsx title="手写 props 类型"
type Props = {
  params: Promise<{ slug: string }>;
  searchParams: Promise<Record<string, string | string[] | undefined>>;
};
```

## 小结

- 文件夹定义路由，`page.tsx` 才会生成可访问的 URL；
- `params` 是 Promise，Next.js 16 必须 `await`，且值永远是字符串；
- `[...slug]` 捕获多段，`[[...slug]]` 是可选的；
- 布局在导航时不重新渲染，`template.tsx` 每次都会重新挂载；
- 路由组 `(folder)` 不进入 URL，用于共享布局和组织代码；
- 平行路由 `@slot` 和拦截路由 `(.)` 用于模态框、多区域渲染；
- `dynamic` / `revalidate` 是路由段配置，开启 Cache Components 后改用 `"use cache"`。

下一章进入 Next.js 16 最重要的部分：服务端组件与客户端组件的边界。
