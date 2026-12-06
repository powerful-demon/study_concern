「服务端组件」这个词在 2023 年之后频繁出现，很多人分不清它和 SSR 的区别。这一章讲清楚 RSC 到底解决什么问题、边界在哪里，以及 Next.js App Router 的约定。

## 先分清三个概念

| 概念 | 运行位置 | 解决什么 |
| --- | --- | --- |
| SSR（服务端渲染） | 服务端渲染出 HTML | 首屏更快、SEO |
| RSC（服务端组件） | 服务端执行组件，只把结果发给客户端 | 减少客户端 JS、直接访问数据库 |
| SSG（静态生成） | 构建时生成 HTML | 极致速度、可静态托管 |

```text title="传统 SSR 与 RSC 的差别"
传统 SSR
  服务端：渲染 HTML  →  客户端：下载全部组件 JS  →  注水（hydration）

RSC
  服务端：渲染组件，直接查库  →  客户端：只下载交互组件 JS
  没有注水，因为服务端组件根本不进入客户端 bundle
```

::: key RSC 的核心收益是「少发 JS」，不是「渲染更快」
服务端组件在服务端执行完，客户端只收到序列化的 UI 描述。组件依赖的库（Markdown 渲染、日期处理、数据库驱动）都不会进客户端 bundle。这是它和 SSR 最本质的区别。
:::

## 两种组件

```tsx title="Server Component（默认）"
// app/products/page.tsx
import { db } from "@/lib/db";

export default async function ProductsPage() {
  const products = await db.query("select * from products");

  return (
    <ul>
      {products.map((p) => (
        <li key={p.id}>{p.name}</li>
      ))}
    </ul>
  );
}
```

```tsx title="Client Component（需要交互时）"
// components/AddToCart.tsx
"use client";

import { useState } from "react";

export function AddToCart({ id }: { id: number }) {
  const [count, setCount] = useState(0);

  return (
    <button onClick={() => setCount((c) => c + 1)}>
      加入购物车 {count}
    </button>
  );
}
```

| 能做什么 | Server Component | Client Component |
| --- | --- | --- |
| 直接用 `async/await` | 可以 | 不可以 |
| 访问数据库 / 密钥 | 可以 | 不可以 |
| `useState` / `useEffect` | 不可以 | 可以 |
| 事件处理函数 | 不可以 | 可以 |
| 浏览器 API | 不可以 | 可以 |
| 进入客户端 bundle | 不进入 | 进入 |

::: warn 边界只能单向跨越
服务端组件可以渲染客户端组件，客户端组件不能直接导入服务端组件。要在客户端里嵌服务端内容，只能通过 `children` 传进去：

```tsx
// ClientWrapper 是客户端组件
<ClientWrapper>
  <ServerChart />   {/* 作为 children 传入，合法 */}
</ClientWrapper>
```

:::

## 数据获取与缓存

```tsx title="服务端直接取数"
async function getUser(id: string) {
  const res = await fetch(`https://api.example.com/users/${id}`, {
    next: { revalidate: 60 },       // 60 秒后重新验证
  });
  if (!res.ok) throw new Error("加载失败");
  return res.json();
}

export default async function UserPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = await params;
  const user = await getUser(id);
  return <h1>{user.name}</h1>;
}
```

| 缓存选项 | 含义 |
| --- | --- |
| `{ cache: "force-cache" }` | 永远用缓存（默认） |
| `{ cache: "no-store" }` | 每次请求都取新数据 |
| `next: { revalidate: 60 }` | 60 秒内用缓存，之后后台刷新 |
| `revalidatePath("/")` | 手动让某个路径失效 |

::: tip 并行取数避免瀑布
多个 `await` 串行会让首屏时间叠加。用 `Promise.all` 并行，或把取数下沉到对应的子组件让 React 并行渲染。
:::

```tsx title="并行而不是串行"
const [user, orders] = await Promise.all([
  getUser(id),
  getOrders(id),
]);
```

## Server Actions

```tsx title="app/actions.ts"
"use server";

import { revalidatePath } from "next/cache";

export async function createTodo(formData: FormData) {
  const title = String(formData.get("title") ?? "");
  if (!title) return { error: "标题不能为空" };

  await db.insert({ title });
  revalidatePath("/todos");
  return { ok: true };
}
```

```tsx title="客户端直接调用"
import { createTodo } from "@/app/actions";

export function TodoForm() {
  return (
    <form action={createTodo}>
      <input name="title" />
      <button>添加</button>
    </form>
  );
}
```

::: danger Server Action 等于公开的接口
任何 `"use server"` 的函数都能被客户端调用，必须在里面做鉴权与入参校验。不要以为「没有暴露接口路径」就安全。
:::

## 流式渲染与 Suspense

```tsx title="慢的部分单独流式返回"
import { Suspense } from "react";

export default function Dashboard() {
  return (
    <div>
      <h1>工作台</h1>

      <Suspense fallback={<StatsSkeleton />}>
        <Stats />
      </Suspense>

      <Suspense fallback={<TableSkeleton />}>
        <RecentOrders />
      </Suspense>
    </div>
  );
}
```

::: note 流式渲染改变的是「感知性能」
页面骨架先到，慢数据随后补上。真实耗时没变，但用户不再盯着白屏。慢接口包进 `Suspense`，快的先渲染，是 App Router 最省力的性能优化。
:::

## App Router 文件约定

```text title="目录约定"
app/
├── layout.tsx         # 根布局（必须含 <html><body>）
├── page.tsx           # 路由页面
├── loading.tsx        # 加载时的骨架（自动包 Suspense）
├── error.tsx          # 错误边界（必须是客户端组件）
├── not-found.tsx      # 404
├── route.ts           # 接口（GET/POST 导出函数）
└── blog/
    ├── layout.tsx
    └── [slug]/page.tsx
```

```tsx title="app/products/error.tsx"
"use client";

export default function Error({
  error,
  reset,
}: {
  error: Error;
  reset: () => void;
}) {
  return (
    <div role="alert">
      <p>出错了：{error.message}</p>
      <button onClick={reset}>重试</button>
    </div>
  );
}
```

## 选型建议

| 场景 | 推荐 |
| --- | --- |
| 后台管理、内部工具 | Vite SPA（不需要 RSC） |
| 内容站、电商、对外产品 | Next.js App Router |
| 已用 Pages Router 的项目 | 逐步迁移，不必强改 |
| 只需要 SSR 不需要 RSC | 传统 SSR 框架也可 |

::: warn 别为了用 RSC 而用 RSC
RSC 带来的是「服务端与客户端分离」的心智成本：要判断每段代码在哪执行、什么不能传过边界、缓存如何失效。后台系统收益有限，SPA 更简单。
:::

## 迁移清单

1. 先把纯展示组件改成服务端组件（去掉 `useState`/`useEffect`）。
2. 给真正需要交互的组件加 `"use client"`。
3. 把数据请求从 `useEffect` 搬到服务端组件。
4. 用 `Suspense` 包住慢接口。
5. 把写操作迁移到 Server Actions 并加鉴权。
6. 检查是否有浏览器 API 泄漏到服务端组件。

## 小结

- RSC 与 SSR 解决的不是同一件事：RSC 减少客户端 JS，SSR 改善首屏与 SEO。
- 服务端组件默认可 `async`、能访问数据库，但不能用 Hooks 与事件。
- 客户端组件用 `"use client"` 声明，进入 bundle，可以用所有浏览器能力。
- 边界单向：客户端只能通过 `children` 接收服务端内容。
- `revalidate` 控制缓存，写操作后用 `revalidatePath` 让页面失效。
- Server Action 是公开可调用的函数，必须自己做鉴权与校验。
- `Suspense` 让慢接口流式返回，改善的是感知性能。
- 后台系统用 SPA 更简单，RSC 的收益主要在内容型产品。
