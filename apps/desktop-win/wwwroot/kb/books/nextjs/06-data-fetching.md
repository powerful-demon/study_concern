一个 `app/orders/page.tsx` 里，从「拿到用户 ID」到「渲染出订单列表」之间藏着三段可以用 `useEffect` 加 `setState` 写完，也可以完全不写前端代码的逻辑。Next.js 16 给的答案是后者：页面本身就是 async 函数，服务端组件直接 `await` 数据，然后返回 HTML。

但「直接 await」不等于「随便 await」。哪里串行、哪里并行、哪里该拆到 Suspense 里、哪里出错该抛 `error.tsx`，决定了用户看到第一屏需要几百毫秒还是三秒。

## Server Component 里直接取数

在 App Router 中，Server Component 默认运行在服务端，可以直接访问数据库、读取环境变量、调用内部服务。没有 `useEffect`，没有 loading 状态，也没有「数据到了再 setState」这一轮。

```tsx title="app/orders/page.tsx"
import { prisma } from "@/lib/prisma";
import { auth } from "@/lib/auth";

export default async function OrdersPage() {
  const session = await auth();
  const orders = await prisma.order.findMany({
    where: { userId: session.user.id },
    orderBy: { createdAt: "desc" },
    take: 20,
  });

  return (
    <ul>
      {orders.map((o) => (
        <li key={o.id}>
          {o.id} · {o.status} · {o.total.toFixed(2)}
        </li>
      ))}
    </ul>
  );
}
```

这个组件在服务端跑完、生成 HTML 就结束了，随之发出的 JS 包里**不包含** Prisma 客户端、数据库驱动和这段查询代码。客户端组件的取舍留在第 04 章，这里只需要记住一个推论：取数逻辑尽量往下沉到 Server Component，而不是取完再当 props 传给客户端。

::: tip 组件就是数据获取层
不需要额外的 `getServerSideProps` 之类的钩子。把「一块数据加它对应的 UI」写成一个 async 组件，再在页面里拼起来，就是最简单的组织方式。
:::

## fetch 的 Next.js 扩展

Next.js 在标准 `fetch` 之上加了几个选项。最关键的变化：**从 Next.js 16 起，`fetch` 默认不缓存**，任何缓存都要显式声明。

- `cache: "force-cache"`：复用同一请求的结果，参与数据缓存。
- `next: { revalidate: 60 }`：结果缓存 60 秒，之后在后台重新验证。
- `next: { tags: ["products"] }`：给这次请求打标签，方便之后按标签批量失效（第 07 章详述）。

```ts title="lib/api.ts"
export async function getProducts() {
  const res = await fetch("https://api.example.com/products", {
    next: { revalidate: 300, tags: ["products"] },
  });
  if (!res.ok) throw new Error(`products ${res.status}`);
  return res.json() as Promise<Product[]>;
}
```

这不是「已经过时的老写法」：在没有开启 Cache Components 的项目里，`next.revalidate` 和 `next.tags` 仍然沿用并通过 `revalidateTag` 失效。开启 `cacheComponents: true` 之后，这些路由段级别的缓存配置被 `"use cache"` 取代，`next.tags` 这类 fetch 级配置也应改写成函数级缓存（见第 07 章）。

::: note 自动去重已经没有了
Next.js 16 不再给 `fetch` 做默认去重。同一页面里两个组件各自 `fetch` 同一个 URL，会发出两次请求，除非你显式启用缓存，或用 React `cache` 包一层（下一节）。升级项目时最容易漏掉的就是这一点。
:::

## params 与 searchParams 是 Promise

Next.js 16 彻底移除了「同步访问 `params`、`searchParams`、`cookies()`、`headers()`、`draftMode()`」的兼容层。它们现在是 Promise，必须 `await`。

```tsx title="app/search/page.tsx"
import type { PageProps } from "next";

export default async function SearchPage({
  searchParams,
}: PageProps<"/search">) {
  const sp = await searchParams;
  const q = typeof sp.q === "string" ? sp.q : "";
  const raw = Number(sp.page ?? 1);
  const page = Number.isFinite(raw) ? raw : 1;

  // 读取 searchParams 会让路由变为动态渲染
  return <SearchResults query={q} page={page} />;
}
```

坑在这里：`searchParams` 只是一个 Promise 包装，读取它的**值**（`await`）才让页面变动态。`await params` 本身并不算，因为 `[slug]` 这类路径参数可以在构建期枚举出来；而查询参数每组请求都不同，没有静态版本可用。

## 请求去重与并行

React 提供了一个 `cache` 函数，用来在一次请求的渲染过程中给函数结果做 memo。它只在服务端组件树里对同一次请求有效，跟跨请求的数据缓存不是一回事。

```ts title="lib/user.ts"
import { cache } from "react";
import { prisma } from "@/lib/prisma";

export const getUser = cache(async (id: string) => {
  return prisma.user.findUnique({ where: { id } });
});
```

页面、布局、`generateMetadata` 里各自调用 `getUser(id)` 时，实际只查一次库。注意 `cache` 用的是 `Object.is` 判断参数，传对象字面量会让每次调用都 miss。

独立请求之间，用 `Promise.all` 并行。下面两个版本对比最明显：

```tsx title="app/dashboard/page.tsx"
export default async function Dashboard() {
  // 串行：总耗时 = 三个接口耗时之和
  const user = await getUserProfile();
  const stats = await getStats();
  const notices = await getNotices();

  // 并行：总耗时 ≈ 最慢的那个
  const [profile, overview, feed] = await Promise.all([
    getUserProfile(),
    getStats(),
    getNotices(),
  ]);

  const data = { user, stats, notices, profile, overview, feed };
  return <DashboardView data={data} />;
}
```

`Promise.all` 的问题是：只要有一个失败，整段一起 reject，之前拿到的结果也没机会渲染。需要部分成功时，用 `Promise.allSettled`，或者干脆把三块各自拆进 Suspense 边界——后者才是 App Router 更推荐的做法。

## 依赖查询：链式还是拆到子组件

真实场景里常常是「先查 A，再用 A 的字段查 B」。两种写法：

- **链式**：在同一个函数里 `await` 两次。简单直接，但第二步必须等第一步完成，而且整页都要等第二步。
- **拆子组件**：父组件只取 A，把 B 的查询放进接收 A.id 的 async 子组件，单独用 Suspense 包住。

```tsx title="app/users/[id]/page.tsx"
import { Suspense } from "react";
import type { PageProps } from "next";
import { prisma } from "@/lib/prisma";
import { RecentOrders } from "./recent-orders";

async function getUser(id: string) {
  return prisma.user.findUniqueOrThrow({ where: { id } });
}

export default async function UserPage({
  params,
}: PageProps<"/users/[id]">) {
  const { id } = await params;
  const user = await getUser(id);

  return (
    <article>
      <h1>{user.name}</h1>
      <p>{user.bio}</p>
      <Suspense fallback={<p>订单加载中…</p>}>
        <RecentOrders userId={user.id} />
      </Suspense>
    </article>
  );
}
```

```tsx title="app/users/[id]/recent-orders.tsx"
import { prisma } from "@/lib/prisma";

export async function RecentOrders({ userId }: { userId: string }) {
  const orders = await prisma.order.findMany({
    where: { userId },
    orderBy: { createdAt: "desc" },
    take: 5,
  });

  return (
    <ol>
      {orders.map((o) => (
        <li key={o.id}>{o.status}</li>
      ))}
    </ol>
  );
}
```

另外，也可以把「A」用 React `cache` 包起来，父子组件各自调用，命中同一次请求的 memo：

```tsx title="app/users/[id]/recent-orders.tsx（改用 cache）"
import { Suspense } from "react";
import { cache } from "react";
import { prisma } from "@/lib/prisma";

const getUser = cache((id: string) =>
  prisma.user.findUniqueOrThrow({ where: { id } }),
);

async function Latest({ userId }: { userId: string }) {
  const orders = await prisma.order.findMany({ where: { userId } });
  return (
    <ol>
      {orders.map((o) => <li key={o.id}>{o.status}</li>)}
    </ol>
  );
}

export async function RecentOrders({ id }: { id: string }) {
  const user = await getUser(id);
  return (
    <Suspense fallback={<p>订单加载中…</p>}>
      <Latest userId={user.id} />
    </Suspense>
  );
}
```

这个变体只说明「父子都能拿到同一份 A」。实际项目优先选显式传 props 的写法：数据流向清楚，不依赖 `cache` 的调用顺序。想让第二步查询提前启动，父组件可以先**不 await** 地创建 promise，再作为 props 传下去用 `use()` 解包——进阶写法，收益取决于耗时分布。

业务代码里常见的折中，是让「列表页」先出列表、详情数据按需填充。列表本身走 `Promise.all` 并行取齐，详情面板包在 Suspense 里，用户滚到哪加载哪。判断标准只有一个：**用户能先看到什么**，而不是技术上能不能并行。

## 认证数据：cookies() 在服务端读

会话信息只应该存在于 Cookie 中（通常是 HttpOnly + Secure），由服务端读取并校验，绝不要把 token 存进 `localStorage` 再在客户端读取——那样任何一次 XSS 都会直接泄露凭据。

```ts title="lib/session.ts"
import { cookies } from "next/headers";
import { cache } from "react";
import { verifySessionToken } from "./jwt";

export const getSession = cache(async () => {
  const token = (await cookies()).get("session")?.value;
  if (!token) return null;
  return verifySessionToken(token);
});
```

同一次渲染里，页面、布局、`generateMetadata` 都可能调用 `getSession`，用 `cache` 包一层就只验证一次。它内部读了 `cookies()`，所以任何调用它的页面都是动态渲染——个性化内容本来就不该被静态缓存，这是正确行为。要保护路由，放到 `proxy.ts`（第 11、12 章）或直接在页面里判空并 `redirect("/login")`。

::: warn 服务端校验才是校验
`proxy.ts` 能做第一道拦截，但它只适合粗粒度判断（有没有 cookie、路径前缀）。真正的权限校验必须放在页面或 Route Handler 里，因为 proxy 跑在另一层，早于数据库查询与业务逻辑，不能作为唯一防线。
:::

## 客户端取数：SWR 与 TanStack Query

服务端取数负责「首屏」，客户端取数负责「交互之后」。典型分界：

- 首次渲染需要的、SEO 相关的、可以由服务端缓存的数据 → Server Component。
- 轮询、无限滚动、乐观更新、依赖用户操作才触发的请求 → 客户端缓存库。

```tsx title="app/inbox/inbox-list.tsx"
"use client";

import useSWR from "swr";

const fetcher = (url: string) => fetch(url).then((r) => r.json());

export function InboxList({ initial }: { initial: Item[] }) {
  const { data, mutate } = useSWR<Item[]>("/api/inbox", fetcher, {
    fallbackData: initial,
    refreshInterval: 15_000,
  });

  return (
    <button type="button" onClick={() => mutate()}>
      刷新（共 {data?.length ?? 0} 条）
    </button>
  );
}
```

关键在 `fallbackData`：首屏数据由 Server Component 传来，客户端缓存库接管后续轮询，不会出现「先渲染空列表再闪一下」。TanStack Query 的等价写法是把 `initialData` 传给 `useQuery`，并在根布局挂 `QueryClientProvider`。

::: key 边界判断
「这份数据在用户点第一下之前就已经存在」→ 服务端取；「这份数据每次变化都来自用户操作或定时器」→ 客户端库。两边都缓存同一份数据时，记得让 Server Action 提交后调用 `revalidatePath`，否则客户端缓存和服务端缓存会对不上。
:::

那条分界线也不是绝对的。用户点击「下一页」后，地址栏变了的页面导航（soft navigation）依然会走服务端渲染，只是结果从路由缓存里取。真正需要客户端库的，是「不改变路由、在组件内部刷新的一片数据」。

::: note 别用客户端 hooks 拼首屏
在 Client Component 里 `useQuery` 拉取首屏数据，会让首屏经历「骨架 → 数据」两跳，还会把取数逻辑暴露成公开 API。首屏数据一律从服务端传下来，客户端库只接管后续变化。
:::

## 错误处理的三层

取数可能失败，失败的样子应该由你来定义，而不是交给浏览器的白色错误页。

| 手段 | 放在哪里 | 处理什么 |
| --- | --- | --- |
| `try / catch` | 数据函数或组件内部 | 可以降级、可以重试的局部错误 |
| `notFound()` | 查询结果为空时 | 详情页资源不存在，渲染 `not-found.tsx` |
| `error.tsx` | 路由段目录 | 该段子树内未捕获的抛错，提供重试按钮 |

```tsx title="app/products/[id]/page.tsx"
import { notFound } from "next/navigation";
import type { PageProps } from "next";
import { getProduct } from "@/lib/products";

export default async function ProductPage({
  params,
}: PageProps<"/products/[id]">) {
  const { id } = await params;
  const product = await getProduct(id);
  if (!product) notFound();

  return <h1>{product.name}</h1>;
}
```

```tsx title="app/products/[id]/error.tsx"
"use client";

export default function ProductError({
  error,
  reset,
}: {
  error: Error & { digest?: string };
  reset: () => void;
}) {
  console.error(error.digest);
  return (
    <div role="alert">
      <p>商品页暂时打不开，请稍后重试。</p>
      <button type="button" onClick={() => reset()}>
        重试
      </button>
    </div>
  );
}
```

几个细节值得记住：`error.tsx` 必须是客户端组件；`error.digest` 是生产环境里服务端错误的唯一线索，日志里按它检索；`error.tsx` 不能捕获同一层级 `layout.tsx` 的错误，需要往上一层再放一个；`notFound()` 会抛出特殊错误，**不要**把它包在 `try / catch` 里吞掉。

```tsx title="app/products/[id]/recommendations.tsx"
async function Recommendations({ id }: { id: string }) {
  try {
    const recs = await getRecommendations(id);
    return <RecommendationList items={recs} />;
  } catch {
    return <p>推荐暂时不可用。</p>;
  }
}
```

推荐失败不应该让整页 500，所以在这里 `try / catch` 降级。反过来，商品本体查询失败就该让 `error.tsx` 接住。

两种做法的区别在**范围**上，而不只是写法上：

- `try / catch` 降级后，页面照常 200，只是这块内容变成了一句提示。
- 抛给 `error.tsx` 后，整段路由子树被错误界面替换，用户可以用 `reset()` 重试。

| 数据 | 失败时的影响 | 建议 |
| --- | --- | --- |
| 订单明细 | 用户看不到自己的东西，页面没有意义 | 抛错，交给 `error.tsx` |
| 相关推荐 | 少一块内容，主体仍完整 | `try / catch` 降级 |
| 统计数据 | 可以显示占位或缓存值 | `try / catch` + 兜底数据 |
| 权限校验 | 必须中断，不能渲染 | 直接 `redirect` 到登录页 |

另外，`error.tsx` 只在生产环境隐藏真实错误信息；开发环境里它会展示完整堆栈，方便定位。服务端组件抛出的错误在浏览器里只剩 `digest`，完整信息只出现在服务端日志。

## 小结

- Server Component 是 async 组件，直接 `await` fetch 或查库，不需要 `useEffect` 与客户端状态，取数代码也不会进入客户端包。
- Next.js 16 的 `fetch` 默认不缓存；`cache`、`next.revalidate`、`next.tags` 是 opt-in，开启 Cache Components 后改用 `"use cache"`。
- `params`、`searchParams`、`cookies()`、`headers()` 只能 `await`；读 `searchParams` 会让路由变动态。
- 请求内去重用 React `cache`，跨请求缓存是另一套机制；参数用 `Object.is` 比较，别传对象字面量。
- 独立请求用 `Promise.all` 并行，依赖查询把第二步拆到 async 子组件并套 Suspense，避免整页等待。
- 会话只存在 HttpOnly Cookie 里，服务端 `cookies()` 读取并校验，客户端不存 token。
- 客户端缓存库（SWR、TanStack Query）负责交互后的轮询与乐观更新，用 `fallbackData` / `initialData` 承接首屏数据。
- 局部可降级的错误用 `try / catch`，资源缺失用 `notFound()`，子树崩溃用 `error.tsx`。
