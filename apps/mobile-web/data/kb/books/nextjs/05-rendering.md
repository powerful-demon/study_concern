一个 `/dashboard` 页面里同时有「当前用户名」「90 天销售曲线」「实时订单流」三块内容。它们的数据新鲜度要求完全不同，却常常被放进同一个组件里，结果整页被迫等到最慢的那次查询结束才一起吐出来。Next.js 16 的渲染模型就是围绕这个问题设计的：每一块内容各自决定自己什么时候渲染、慢的那块怎么不拖累其他部分。

选错了渲染模式，后面所有优化都在白费力气：把静态页面写成动态，CDN 就永远命不中；把动态页面写成静态，用户就一直在看旧数据。这一章把 Next.js 16 的判定规则、流式和 PPR 的心智，以及运行时的选择讲清楚。

## 四种渲染方式对照

在讨论 App Router 之前，先把四种经典渲染方式摆在一起。它们不是互斥的产品功能，而是同一根时间轴上的四个点：HTML 在什么时候生成、数据在什么时候读取。

- **CSR**（客户端渲染）：服务端只返回空壳 HTML，浏览器下载 JS 后自己取数、自己拼 DOM。
- **SSR**（服务端渲染）：每次请求都在服务端生成完整 HTML，首屏带着内容到达，同时附带 hydration（水合，让静态 HTML 变成可交互组件）所需的 JS。
- **SSG**（静态生成）：构建时生成一次 HTML，之后所有请求都拿同一份。
- **ISR**（增量静态再生成）：本质是 SSG，但可以在后台按时间或按事件重新生成，旧页面继续对外服务。

| 维度 | CSR | SSR | SSG | ISR |
| --- | --- | --- | --- | --- |
| 首屏速度 | 慢，要等 JS 和水源 | 快，HTML 即内容 | 最快，直接命中 CDN | 快，命中缓存 |
| SEO | 差，爬虫需要执行 JS | 好 | 好 | 好 |
| 数据新鲜度 | 实时，取决于客户端 | 实时，每次请求 | 构建那一刻 | 在再生成的间隔内可能是旧数据 |
| 适合场景 | 后台工具、强交互面板 | 个性化页面、登录后内容 | 博客、文档、营销页 | 商品列表、内容站 |

表格里的「快」只是渲染层的快。SSR 快不代表整页快：如果服务端在渲染时串行查了五个接口，用户看到的还是白屏加转圈。所以真正的分界线在 App Router 里是另一组规则。

判断一个页面会不会「白屏到最后一刻」，看的是每一次 `await` 会不会阻塞首字节。下面这个写法最容易踩到：

```tsx title="app/products/page.tsx（反例）"
export default async function ProductsPage() {
  const list = await getProducts(); // 800ms
  const stock = await getStock(list.map((p) => p.id)); // 再 600ms
  return <ProductGrid list={list} stock={stock} />;
}
```

两次 `await` 串行，服务端在 1.4 秒后才开始写第一块 HTML。同一份数据换成下面的写法，骨架立刻可见，逐步填充。

## 静态还是动态：Next.js 怎么判定

App Router 不再让你手写 `getStaticProps` / `getServerSideProps`。一个路由是静态还是动态，由**它在渲染时读了什么**决定。从 Next.js 16 起，`fetch` 默认不缓存，所以「读数据」本身不再自动把页面变成动态，真正起决定作用的是那些只能按请求取值的东西：

- 调用 `cookies()`、`headers()`、`draftMode()`，它们只能在请求期读到值。
- `await searchParams`，查询参数天然随请求变化。
- 直接查询数据库（Prisma、Drizzle 等），Next.js 无法把它当静态数据处理。
- 调用 `connection()`，显式声明「我需要请求上下文」。
- 使用其他动态 API，比如 `after()` 需要等待的内容。

没有以上任何一项的页面，构建时就能渲染成静态 HTML。下面这段代码看起来只是「读一个参数」，实际上把整个路由变成了动态：

```tsx title="app/posts/[slug]/page.tsx"
import { cookies } from "next/headers";
import type { PageProps } from "next";

// PageProps 由 Next.js 16 按路由自动生成，
// 传入路由字面量即可拿到类型安全的 params / searchParams
export default async function PostPage({
  params,
  searchParams,
}: PageProps<"/posts/[slug]">) {
  const { slug } = await params;
  const { ref } = await searchParams; // 读取即动态
  const theme = (await cookies()).get("theme")?.value ?? "light";

  return <pre>{JSON.stringify({ slug, ref, theme })}</pre>;
}
```

在 `next.config.ts` 里打开 `typedRoutes`，路由字面量会在类型层面被校验，拼错路径会在 `tsc` 阶段报错：

```ts title="next.config.ts"
import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  typedRoutes: true,
};

export default nextConfig;
```

坑在这里：`cookies()` 只需要「读一下」就生效，即使你读到的值根本没用在渲染上。常见于主题、语言、A/B 分组这类全局读取，它们会把本该静态的页面全部拖成动态。

::: note 动态不等于慢
动态只意味着 HTML 要在请求期生成。如果动态部分被 `<Suspense>` 包住、且外层数据走缓存，用户照样能立刻看到静态外壳。下一页会讲这个组合。
:::

## 流式渲染：HTML 边生成边发

传统 SSR 要等整页 HTML 拼完才发第一个字节。流式渲染（streaming）把页面切成若干块：立即发送的部分先到浏览器，慢的部分在服务端继续生成，完成后再补发一段 HTML 和一小段内联脚本，把占位替换成真实内容。

App Router 把这件事做成了默认行为，只要你给出边界：

- 根布局一旦开始渲染，就能先行 flush。
- `<Suspense fallback={...}>` 划出一个边界，边界外的先走，边界内的等数据。
- `loading.tsx` 本质是「自动给整段路由子树的 children 包一层 Suspense」，fallback 就是它导出的组件。

```tsx title="app/dashboard/loading.tsx"
export default function Loading() {
  return (
    <div className="skeleton-grid" aria-busy="true">
      <div className="skeleton h-40" />
      <div className="skeleton h-64" />
    </div>
  );
}
```

### Suspense 的位置决定填充顺序

同一个页面，Suspense 包在不同层级，用户体验完全不同。下面是「快内容先出、慢内容后补」的写法：布局和标题在边界外，立刻可见；两块数据各自包在自己的边界里，谁先查完谁先出现。

```tsx title="app/dashboard/page.tsx"
import { Suspense } from "react";
import { SalesChart } from "./sales-chart";
import { LiveOrders } from "./live-orders";

export default function DashboardPage() {
  return (
    <section>
      <h1>本周运营概览</h1>
      <p>数据每 5 分钟同步一次，页面加载不会因为慢接口而白屏。</p>

      <div className="grid">
        <Suspense fallback={<div className="h-64">图表加载中…</div>}>
          <SalesChart />
        </Suspense>
        <Suspense fallback={<ul className="h-64">订单加载中…</ul>}>
          <LiveOrders />
        </Suspense>
      </div>
    </section>
  );
}
```

```tsx title="app/dashboard/sales-chart.tsx"
import { getSalesSeries } from "@/lib/stats";

export async function SalesChart() {
  const series = await getSalesSeries(90); // 约 800ms
  const total = series.reduce((sum, p) => sum + p.value, 0);

  return (
    <div className="panel">
      <strong>{total.toLocaleString()}</strong>
      <span>近 90 天销售额</span>
    </div>
  );
}
```

注意 `SalesChart` 自己就是一个 async Server Component，取数写在组件内部。父页面**不要**先 `await` 再把结果传下去，那样两个组件就变成了串行，Suspense 也失去了意义。

::: warn 三件会毁掉流式的事
第一，在边界外用 `await` 取数据，等于把边界一路往上挪。第二，用隐藏容器之类的技巧「提前启动」数据，官方为此废弃了早期的 Suspense 预加载方案。第三，`generateMetadata` 里读动态数据，它会拖住整个流的开始。
:::

如果要观察流式效果，用 `curl` 打开 `--no-buffer`，直接看数据包到达的顺序：

```bash title="观察流式输出"
curl --http1.1 --no-buffer http://localhost:3000/dashboard |
  grep -o '<h1>[^<]*</h1>'
```

## PPR 与 Cache Components 的心智

部分预渲染（PPR，Partial Prerendering）把「静态外壳 + 动态洞」做成了一等公民。构建时 Next.js 只预渲染静态部分，并把它连同动态边界一起写进同一份 HTML：静态外壳可以立刻从 CDN 送出，动态洞在流式到达时被补上。

从 Next.js 16 开始，这套能力通过 `cacheComponents: true` 打开。开启后：

- 用 `"use cache"` 指令显式声明哪段代码的结果应该被缓存（详见第 07 章）。
- 动态代码（读 `cookies()`、`headers()`、未缓存的 fetch、直接查库）必须放在 `<Suspense>` 边界内，否则 **构建直接失败**。
- `export const dynamic`、`export const revalidate`、`export const fetchCache` 这些路由段配置不再生效，由 `"use cache"` 和 `cacheLife()` 取代。

```ts title="next.config.ts"
import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  cacheComponents: true,
};

export default nextConfig;
```

开启后，「导航是否即时」成为构建期的硬性校验。每个会被路由访问到的页面，要么能立刻产出静态外壳，要么必须明确声明动态边界。Cache Components 计划在 Next.js 17 成为默认行为，所以早点按这个模型组织代码，迁移成本最低。

下面是最小可行的 PPR 写法。外壳部分用 `"use cache"` 并设定较长的 `cacheLife`，用户相关的部分用 Suspense 包起来：

```tsx title="app/shop/page.tsx"
import { Suspense } from "react";
import { cacheLife } from "next/cache";
import { getCatalog } from "@/lib/catalog";
import { CartBadge } from "./cart-badge";

async function Catalog() {
  "use cache";
  cacheLife("hours");
  const items = await getCatalog();
  return <ul>{items.map((i) => <li key={i.id}>{i.name}</li>)}</ul>;
}

export default function ShopPage() {
  return (
    <main>
      <Catalog />
      <Suspense fallback={<span>购物车…</span>}>
        <CartBadge />
      </Suspense>
    </main>
  );
}
```

::: key 一句话心智
把每个路由想成一个骨架 + 若干洞。骨架是 `"use cache"` 过的、能在构建期算出来的 HTML；洞是 `<Suspense>` 包住的动态部分，运行期才填。构建器的工作就是验证骨架里没有漏出动态代码。
:::

## 运行时选择：Node.js 与 Edge

路由段可以声明 `export const runtime = "nodejs"` 或 `"edge"`，前者是默认值。大多数项目其实不需要改它，但知道差异能帮你避坑。

| 维度 | Node.js 运行时 | Edge 运行时 |
| --- | --- | --- |
| 可用 API | 完整 Node.js 标准库、`fs`、`net`、原生依赖 | Web 标准 API（`fetch`、`Request`、`Response`、`crypto`） |
| 冷启动 | 容器启动，通常 100ms 到数百 ms | 毫秒级，贴近用户分发 |
| 数据库连接 | 可维持 TCP 长连接池 | 无 TCP 长连接，需要 HTTP 驱动或连接池代理 |
| 适用场景 | ORM 查询、文件处理、图片生成、绝大多数页面 | 轻量鉴权、地理就近改写、A/B 分流、简单代理 |

坑在这里：把 Prisma 直接放进 Edge 会失败，因为 Prisma 引擎依赖原生二进制；换驱动适配器（如 `@prisma/adapter-*`）后可用，但连接管理方式不同，不要照搬 Node 下的连接池。反过来，如果页面只是读一个 cookie 判断跳转，Node 也够快，没必要为了「冷启动」付出更换数据库方案的代价。

运行时是按路由段声明的，不需要全站统一。多数页面留在 Node，只把少数轻逻辑切到 Edge：

```tsx title="app/api/og/route.tsx"
import { ImageResponse } from "next/og";

export const runtime = "edge";
export const size = { width: 1200, height: 630 };

export async function GET() {
  return new ImageResponse(
    (
      <div style={{ fontSize: 64, padding: 48 }}>
        Next.js 16
      </div>
    ),
    { width: size.width, height: size.height },
  );
}
```

## 什么时候该用客户端渲染

服务端渲染不是万能解。以下三类场景应该（或必须）放到客户端：

- **强交互**：拖拽看板、富文本编辑器、图表缩放联动。每次交互都要请求服务端会带来明显延迟。
- **依赖浏览器 API**：`localStorage`、`IntersectionObserver`、`navigator.geolocation`、Canvas / WebGL。
- **个性化严重的局部内容**：比如「推荐给你」的实时排序，服务端缓存无法复用，又不想阻塞页面，可以先渲染占位，客户端再拉取。

客户端组件同样能享受服务端预渲染：它会在服务端渲染一次 HTML，然后在浏览器 hydration。真正避免的是「整页都是 `'use client'`」——那等于退回 CSR，把之前所有渲染能力拱手让出。

::: tip 局部下沉
需要交互的往往只是一个小小的按钮。把 `onClick`、状态、动画收在一个 Client Component 里，外面包着它的 Server Component 可以继续缓存、继续流式。组件树层面的边界，比页面层面的选择更细。
:::

## 决策顺序

遇到新页面时，按下面的顺序问一遍，通常一两分钟就有答案。

| 顺序 | 判断问题 | 结果 |
| --- | --- | --- |
| 1 | 内容取决于登录用户或实时状态 | 动态，放进 Suspense，数据走缓存或直查 |
| 2 | 全站一样、更新频率低（文档、营销页） | 静态，配合 `"use cache"` 与 `cacheLife` |
| 3 | 大部分静态、小部分每个用户不同 | PPR：静态外壳 + 动态洞 |
| 4 | 交互密集、依赖浏览器 API | 该局部转 Client Component |
| 5 | 数据必须最新、又无法等待 | 动态渲染 + 短 `cacheLife` 或显式重验证 |

这张表的实质是把「整页」拆成「每块」。一个页面里可以有静态外壳、缓存的商品列表、按用户查的订单、客户端交互的购物车，它们各走各的路线，用 Suspense 边界拼接在一起。

## 小结

- CSR、SSR、SSG、ISR 是四种经典取舍，App Router 把它们统一成「静态还是动态」的判断，再加上运行期填充动态部分。
- Next.js 16 里 `fetch` 默认不缓存，页面是否动态取决于是否读了 `cookies()`、`headers()`、`searchParams`、数据库或 `connection()`。
- 流式渲染把 HTML 切块发送，`<Suspense>` 的位置决定谁先出、谁后补，`loading.tsx` 是路由子树的自动 Suspense 包装。
- 父组件先 `await` 再传值会把 async 子组件串行化，流式的收益直接归零。
- 开启 `cacheComponents` 后进入 PPR 模型：静态外壳 + 动态洞，动态代码不在 Suspense 内会导致构建失败，`dynamic` / `revalidate` 等旧配置被 `"use cache"` 取代。
- Node.js 运行时是默认选择，Edge 适合轻量、贴近用户的逻辑，但数据库连接需要专门方案。
- 强交互、浏览器 API、高度个性化局部内容交给 Client Component，同时让边界尽可能小。
- 页面按「每块内容」而不是「整页」做渲染决策，是这套模型最大的收益。
