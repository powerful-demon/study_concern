用户在 `/blog` 列表点了第 3 篇文章，浏览器没有转圈，整页也没有白闪一下才慢慢长出来，而是正文区域几乎立刻换成了新内容，左边的侧栏、顶部的搜索框、滚动的进度条全都原地不动。这不是黑魔法，只是 `<Link>` 触发了软导航（soft navigation）：Next.js 只重新请求变化的那一段 RSC Payload（服务端组件序列化后的渲染结果），外壳布局沿用现有的 DOM 与 React 状态。

反面例子同样常见。有人在服务端组件里写了 `router.push()`，构建时直接报错；有人把读 `useSearchParams` 的客户端组件从 `<Suspense>` 里挪了出去，`next build` 立刻提示这是阻塞构建的动态数据；还有人给每个链接都加了预取，结果首屏一口气预取了二十个页面，TTFB（首字节时间）被自己拖慢。这一章把这些边界的来龙去脉讲清楚。

## `<Link>`：软导航的默认入口

`next/link` 导出的 `Link` 是 App Router 里所有站内跳转的首选。它渲染成一个真正的 `<a>`，所以右键新开、复制链接、被爬虫抓取都照常工作。区别只在于左键点击时，React 会拦截默认的整页刷新，改为客户端路由切换。`href` 也可以直接传对象形式，省得手拼查询串时漏掉编码。

```tsx title="app/blog/page.tsx"
import Link from "next/link";

export default async function BlogIndex() {
  const posts = await getPosts();

  return (
    <ul>
      {posts.map((post) => (
        <li key={post.slug}>
          <Link href={`/blog/${post.slug}`}>{post.title}</Link>
        </li>
      ))}
      <li>
        <Link href={{ pathname: "/blog", query: { tag: "react" } }}>
          只看 React
        </Link>
      </li>
    </ul>
  );
}

async function getPosts() {
  return [{ slug: "hello-nextjs", title: "Hello Next.js" }];
}
```

### prefetch：默认会预取，但不是无脑预取

`Link` 进入视口时，Next.js 会对目标路由做一次预取。服务端的 RSC Payload 会被拉进客户端 Router Cache（客户端路由缓存），点击时直接命中，几乎零等待。预取策略按路由类型区分：静态路由整段预取；动态路由默认只预取到最近的 `loading.tsx` 边界，也就是先拿到骨架屏。

坑在这里：预取在 `next dev` 下默认不生效，所以「本地看着没预取效果」不是配置错了，而是开发模式刻意关掉，避免每次改文件都触发一堆无谓请求。要看真实效果，跑 `next build && next start`。

不需要预取时就显式关掉。最典型的场景是页面按用户身份渲染、同一 URL 对访客没意义，或者链接太多、预取预算撑不住。

```tsx title="app/components/account-link.tsx"
import Link from "next/link";

export function AccountLink() {
  return (
    <Link href="/account/orders" prefetch={false}>
      我的订单
    </Link>
  );
}
```

### replace、scroll 与激活态

`replace` 对应 `router.replace` 的语义：新地址替换当前历史记录，用户按返回键不会回到刚才那一页。典型场景是「登录成功后跳回首页」「表单提交成功后跳到详情页」，你不想让用户退回一个已经完成的表单。`scroll` 默认是 `true`，导航后滚到顶部；想保留当前位置就写 `scroll={false}`。

激活态没法用 `Link` 自身判断，它的渲染结果里没有「我是不是当前路由」这个信息。正确做法是把导航条写成 Client Component，用 `usePathname()` 拿当前路径，再自己比较前缀。

```tsx title="app/components/site-nav.tsx"
"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";

const items = [
  { href: "/", label: "首页" },
  { href: "/blog", label: "博客" },
  { href: "/about", label: "关于" },
];

export function SiteNav() {
  const pathname = usePathname();

  return (
    <nav>
      {items.map((item) => {
        const active =
          item.href === "/"
            ? pathname === "/"
            : pathname.startsWith(item.href);
        return (
          <Link
            key={item.href}
            href={item.href}
            aria-current={active ? "page" : undefined}
          >
            {item.label}
          </Link>
        );
      })}
    </nav>
  );
}
```

`aria-current="page"` 不只是给屏幕阅读器看的，也能直接在 CSS 里当选择器。注意根路径 `/` 要单独判断，否则所有路径都 `startsWith("/")`，首页会永远高亮；而 `/blog/hello-nextjs` 符合 `startsWith("/blog")`，父级菜单会保持激活。

## 编程式导航：`useRouter`

有些跳转不是点击链接触发的：提交成功后、轮询到状态变化后、调完某个客户端 API 后。这时用 `next/navigation` 的 `useRouter`。它只能在 Client Component 里调用——服务端不存在「浏览器历史栈」这个概念。

| 方法 | 作用 | 典型场景 | 注意 |
| --- | --- | --- | --- |
| `push(href)` | 追加一条历史记录并跳转 | 用户点击「跳到列表」按钮 | 会新增历史项，返回键能回到原页 |
| `replace(href)` | 替换当前历史记录 | 登录后跳首页、向导步骤切换 | 返回键不会回到被替换的页面 |
| `back()` | 浏览器后退一格 | 移动端的「返回」按钮 | 新标签页打开时没有上一页 |
| `refresh()` | 重新拉取当前路由的服务端数据 | 完成路由不变的写操作 | 保留客户端状态与滚动位置 |

`refresh()` 经常被误解成整页刷新。它不会重载 HTML，只是重新请求当前路由的 RSC Payload，让 Server Component 重新执行。如果你在 Route Handler 里写了数据库，客户端调用完往往要补一个 `router.refresh()` 才能看到新数据。

```tsx title="app/components/refresh-button.tsx"
"use client";

import { useRouter } from "next/navigation";
import { useTransition } from "react";

export function RefreshButton() {
  const router = useRouter();
  const [isPending, startTransition] = useTransition();

  return (
    <button
      type="button"
      disabled={isPending}
      onClick={() => startTransition(() => router.refresh())}
    >
      {isPending ? "刷新中…" : "刷新数据"}
    </button>
  );
}
```

把 `router.refresh()` 包进 `startTransition` 是有原因的：它是一次不带导航的过渡，包起来 React 才知道这是可打断的更新，pending 期间旧 UI 继续可交互，也不会闪出骨架屏。

::: warn `useRouter` 来自哪个包
Next.js 里有两个同名的 `useRouter`：`next/navigation` 是 App Router 用的，`next/router` 是 Pages Router 遗留的。看到 `import { useRouter } from "next/link"` 基本可以判定是旧代码，在 App Router 下行为并不一样。
:::

## 服务端跳转：`redirect()` 与 `permanentRedirect()`

服务端组件、Server Action、Route Handler 都能调 `redirect()`，但「什么时候跳、怎么跳」三处都不一样。它的实现方式是抛出一个特殊异常，由 Next.js 在边界处捕获并转换成跳转指令。由此推出两条规则：写在 `try/catch` 里的 `redirect()` 会被吞掉，跳转失效；写在它后面的代码不会执行。

- Server Component（渲染期间）：中断渲染并发出跳转响应，默认 307。
- Server Action（调用期间）：带 303 让浏览器跟随，最终落到目标页，客户端路由器同步更新。
- Route Handler（`route.ts`）：返回带 `Location` 头的重定向响应，状态码同样由 `RedirectType` 决定。

`RedirectType` 只接受两个值：`replace`（默认，307）和 `push`（303）。Server Action 里最常用 `push`，因为 303 的语义是「改用 GET 去访问另一个资源」，正好对应「表单 POST 完成后跳到结果页」，浏览器前进后退栈也更符合直觉。

```ts title="app/posts/actions.ts"
"use server";

import { redirect, RedirectType } from "next/navigation";
import { revalidatePath } from "next/cache";

export async function createPost(formData: FormData) {
  const title = String(formData.get("title") ?? "").trim();
  if (!title) {
    throw new Error("标题不能为空");
  }

  const post = await db.post.create({ data: { title } });
  revalidatePath("/posts");
  redirect(`/posts/${post.id}`, RedirectType.push);
}
```

永久跳转用 `permanentRedirect()`，它发出 308。浏览器与搜索引擎都会记住这个映射，所以只用于 URL 结构真正定型的情况：域名迁移、文章 slug 改名、旧的 `/p/123` 改成 `/posts/hello`。改错了没法撤回。

::: note 为什么永久跳转是 308
308 会保留请求方法，而 301 在很多客户端上会把 POST 退化成 GET。对 GET 两者几乎等价，但 308 在语义上更准确，也不会悄悄改变后续请求的行为。
:::

## `notFound()` 与 `not-found.tsx`

不是所有走不通都需要跳转。访问一篇不存在的文章，正确反应是返回 404，而不是重定向到一个「文章不存在」页面——后者对搜索引擎是重复内容，对用户按返回键也别扭。`notFound()` 同样是抛异常，Next.js 会找到最近的 `not-found.tsx` 渲染，同时把响应状态码设为 404。

```tsx title="app/posts/[slug]/page.tsx"
import { notFound } from "next/navigation";

export default async function PostPage({
  params,
}: {
  params: Promise<{ slug: string }>;
}) {
  const { slug } = await params;
  const post = await db.post.findUnique({ where: { slug } });

  if (!post) {
    notFound();
  }

  return <article>{post.title}</article>;
}
```

坑在这里：`not-found.tsx` 拿不到动态段的值，它不知道用户访问的是哪一个 slug，因为路由匹配已经失败了。提示里要带原始地址，只能由页面自己传信息，或者在客户端组件里读 `usePathname()`。

同一套机制还有两个扩展：`forbidden()` 渲染最近的 `forbidden.tsx` 并返回 403，`unauthorized()` 渲染 `unauthorized.tsx` 并返回 401，分别对应「已登录但无权限」和「未登录」。它们依赖实验性的 `authInterrupts` 配置项，是否可用以你的版本官方文档为准。

## `useSearchParams` 与 `usePathname` 的边界

`usePathname()` 只返回路径，`/blog?tag=react` 拿到的永远是 `/blog`。要读查询参数，客户端用 `useSearchParams()`。问题出在静态预渲染：查询串只有到浏览器里才知道，如果服务端渲染期就依赖它，同一份 HTML 会渲染出不同结果。所以读它的 Client Component 必须被 `<Suspense>` 包住，否则 `next build` 会报错要求补边界。

```tsx title="app/blog/search-box.tsx"
"use client";

import { useSearchParams, usePathname } from "next/navigation";

export function SearchBox() {
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const q = searchParams.get("q") ?? "";

  return (
    <form action={pathname} role="search">
      <input name="q" defaultValue={q} placeholder="搜索文章" />
      <button type="submit">搜索</button>
    </form>
  );
}
```

上面这个组件刻意用 `<form action={pathname}>` 而不是 `router.push`：原生表单提交会把 `q` 拼成 GET 查询串，JS 没加载完也能用，还省掉一段客户端路由逻辑。在页面里给它包一层 Suspense 即可。

```tsx title="app/blog/page.tsx"
import { Suspense } from "react";
import { SearchBox } from "./search-box";

export default function BlogPage() {
  return (
    <>
      <Suspense fallback={<p>加载搜索框…</p>}>
        <SearchBox />
      </Suspense>
      <PostList />
    </>
  );
}
```

如果只是想拿参数做筛选、渲染列表，更好的选择是根本不进客户端。服务端页面的 `searchParams` 是 Promise，`await` 之后就是 `Record<string, string | string[] | undefined>`。筛选逻辑留在服务端，数据不用先发到浏览器。

```tsx title="app/blog/page.tsx"
export default async function BlogPage({
  searchParams,
}: {
  searchParams: Promise<{ q?: string }>;
}) {
  const { q = "" } = await searchParams;
  const posts = await getPosts({ q });

  return (
    <ul>
      {posts.map((post) => (
        <li key={post.slug}>{post.title}</li>
      ))}
    </ul>
  );
}
```

在 Next.js 16 里，`params`、`searchParams`、`cookies()`、`headers()` 一律返回 Promise，只能 `await`。旧版本那种直接当对象用的同步兼容层已经移除，从 15 迁过来的代码不加 `await` 会得到明确的运行时错误，而不是静默降级。

::: key 服务端读参数优先
能在服务端读就别在客户端读：服务端 `searchParams` 不需要 Suspense 边界，也不需要把逻辑发到浏览器。客户端 `useSearchParams` 只留给确实依赖交互的组件，例如输入框回填、分页按钮。混着用常常是「页面一闪、列表跳一下」的根源。
:::

## 导航体验：`loading.tsx`、`<Suspense>` 与 `startTransition`

软导航的等待来自两处：目标路由的服务端渲染，以及客户端的数据请求。Next.js 用 `<Suspense>` 边界把它们变成可流式输出的片段，`loading.tsx` 只是路由自动包裹的一层 Suspense 边界。

- `app/posts/loading.tsx` 作用于 `posts` 下所有子路由，是整页级骨架屏。
- 页面内部想细粒度控制，就手写 `<Suspense fallback={...}>`，只有那一段显示占位。
- 导航在 React `startTransition` 里发起时，旧页面保持可见可交互，直到新内容准备好才切换。

`loading.tsx` 出现得太频繁，往往意味着边界画得太粗。把慢查询挪进独立子组件、单独包 Suspense，页头、导航、标题就能立刻出来，只剩列表在流式填充。

```tsx title="app/posts/page.tsx"
import { Suspense } from "react";

async function PostList() {
  const posts = await getSlowPosts();
  return (
    <ul>
      {posts.map((post) => (
        <li key={post.id}>{post.title}</li>
      ))}
    </ul>
  );
}

export default function PostsPage() {
  return (
    <section>
      <h1>文章</h1>
      <Suspense fallback={<p>正在加载列表…</p>}>
        <PostList />
      </Suspense>
    </section>
  );
}
```

开启了 Cache Components（`cacheComponents: true`）之后，这条规则变成强制的：任何动态代码，比如读 `cookies()`、用未缓存的 fetch、访问数据库，都必须待在 `<Suspense>` 里，否则构建直接失败。这是 Next.js 16 的新模型——默认静态、显式缓存，用 `"use cache"` 声明可缓存的部分，用 Suspense 声明可流式的部分。

导航卡顿的排查顺序大致是：先看 DevTools Network 里点击后那条 RSC 请求的耗时（服务端慢）；再看是否触发了整页刷新（说明链接不是 `Link`，或表单用了原生提交）；然后看目标页是否在客户端串行请求数据（把请求挪回服务端组件）；最后确认目标路由是动态路由、预取只到 loading 边界。瓶颈在客户端水合时，把首屏用不到的重组件改成懒加载，比优化路由本身更有效。

::: tip 用 Profiler 判断瓶颈
React DevTools 的 Profiler 录下一次导航：如果时间花在等 Suspense fallback 上，那是服务端慢；如果花在 commit 阶段，那是客户端水合或渲染慢。两者的优化手段完全不同。
:::

## 小结

- `<Link>` 触发软导航，只替换 RSC Payload；预取在生产环境生效、开发环境默认关闭，`prefetch={false}` 用于不适合预取的页面。
- `replace` 避免污染历史栈，`scroll={false}` 保留滚动位置；激活态在 Client Component 里用 `usePathname()` 判断，根路径要单独比较。
- `useRouter` 的 `push`、`replace`、`back`、`refresh` 只能在客户端用；`refresh()` 包进 `startTransition` 更顺滑。
- `redirect()` 靠抛异常实现，别写进会吞异常的 `try/catch`；它在 Server Component、Server Action、Route Handler 里状态码不同，`RedirectType` 控制 307 还是 303。
- `permanentRedirect()` 是 308，只用于 URL 结构定型的场景；`notFound()` 配合 `not-found.tsx` 返回 404，比跳转更正确。
- 客户端读查询串要用 `useSearchParams` 并包 `<Suspense>`；能服务端读就服务端读，`searchParams` 在 Next.js 16 里必须 `await`。
- 用 `<Suspense>` 把慢查询切出来做流式渲染，`loading.tsx` 只是粗粒度兜底；开启 Cache Components 后，动态代码必须进 Suspense。
