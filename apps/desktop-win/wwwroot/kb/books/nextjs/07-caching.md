一个商品详情页，价格改了，但用户刷新十次还是旧价——这种事在 Next.js 项目里反复上演。原因不是「有缓存」，而是「不知道哪里有缓存、又不知道什么时候会失效」。Next.js 花了三个大版本，把这件事从一个隐式的默认行为，改成了一套显式的、必须自己声明的机制。

Next.js 16 的答案是 **Cache Components**：默认不缓存，要缓存就写 `"use cache"`，要失效就打标签或按路径处理。心智负担从「猜」变成了「写」。

## 为什么要改：三段缓存史

理解历史，才能看懂现在为什么是这个形状。

- **Next.js 13**：App Router 推出时，`fetch` 在服务端默认缓存，静态渲染默认进行，`revalidate` 有一套隐式继承规则。好处是「不做配置也能很快」，坏处是「为什么是旧数据」几乎人人踩过，排查需要理解一整棵配置继承树。
- **Next.js 15**：把 `fetch` 的默认改成不缓存，`GET` 路由处理器默认也不再缓存，路由段配置被明确化。方向对了，但开发者仍然要判断「这个页面到底有没有被缓存」。
- **Next.js 16**：引入 Cache Components，走「显式缓存」路线。`"use cache"` 指令标记哪些东西该缓存，`cacheLife` 说明缓存多久，`cacheTag` 说明怎么失效。开启后，动态代码必须放进 Suspense，否则构建失败——问题在构建期暴露，而不是上线后靠用户投诉发现。

这样的取舍是：短期多写几个指令，长期换来「读代码就能知道缓存行为」。

::: key 默认不缓存
Next.js 16 的默认是**不缓存**：`fetch` 不缓存，没有 `"use cache"` 的函数每次调用都重新执行。性能不再是「白送」的，但也不会再出现「我明明改了数据」之后的困惑。
:::

## 四层缓存

在 Next.js 里说「缓存」，其实说的是四个位置截然不同的缓存。分清它们，排查问题就有方向。

| 层级 | 位置 | 生命周期 | 生效条件 |
| --- | --- | --- | --- |
| 请求内去重 | 服务端内存，单次渲染 | 一次请求 | 用 React `cache` 包住函数 |
| 持久化数据缓存 | 服务端（自托管时磁盘） | 跨请求，受 `cacheLife` 控制 | 用 `"use cache"` 或保留的 fetch 配置 |
| 全路由缓存 | 服务端 | 跨请求，整段 HTML 与 RSC payload | 路由被完全预渲染 |
| 客户端 Router Cache | 浏览器内存 | 会话内、导航时 | 客户端路由跳转与预取 |

四层是叠加的。用户点击链接时首先命中 Router Cache，没有再去请求全路由缓存，没有才执行服务端渲染，渲染过程中函数级缓存再拦一层。

### 请求内去重：React `cache`

`cache` 只保证「同一次渲染里同一个参数只执行一次」，请求结束就丢弃。它不跨请求，也不会让用户看到旧数据，所以永远不会带来「数据过期」类问题。开启 Cache Components 时它同样可用，无需额外配置。

```ts title="lib/products.ts"
import { cache } from "react";
import { prisma } from "@/lib/prisma";

export const getProduct = cache(async (slug: string) => {
  return prisma.product.findUnique({
    where: { slug },
    include: { reviews: true },
  });
});
```

页面、`generateMetadata`、面包屑组件都调用 `getProduct(slug)`，数据库只查一次。

### 持久化数据缓存：`"use cache"`

这是 Next.js 16 的主舞台，需要 `cacheComponents: true`。被标注的函数或组件，其结果会被序列化保存，后续请求直接复用，直到超过 `cacheLife` 声明的时长或被 `revalidateTag` / `revalidatePath` 失效。

::: warn 需要显式开启
`"use cache"`、`cacheLife()`、`cacheTag()` 属于 Cache Components 的一部分，必须在 `next.config.ts` 里设置 `cacheComponents: true` 才能使用。未开启时写 `"use cache"` 要么不生效，要么直接报错。React `cache`、`revalidatePath`、`revalidateTag`、`updateTag` 不依赖这个开关。
:::

### 全路由缓存

当一个路由的整棵组件树都能在构建期渲染（没有动态 API、没有未缓存的数据），Next.js 会在构建时生成它的 HTML 与 RSC payload，请求到来时直接返回。开启 Cache Components 后，这条路和「静态外壳 + 动态洞」统一成 PPR：能静态的部分预渲染，不能的部分流式填充。

### 客户端 Router Cache

浏览器里保存最近访问过的路由结果，用户点「后退」或再次点击同一链接时瞬间显示。它影响的是**导航体验**，不是页面内容的正确性，但会让「已经失效的页面」在你的浏览器里看起来仍是旧的。调试时先试无痕窗口，能排除一半的困惑。

## `"use cache"` 的三种位置

指令可以写在文件顶部、函数或组件内部。位置决定缓存的范围。

### 文件级

写在文件第一行，该文件导出的所有 async 函数与组件都参与缓存。适合一个模块里的数据访问函数都需要缓存的情况。

```ts title="lib/posts.ts"
"use cache";

import { cacheLife, cacheTag } from "next/cache";
import { prisma } from "@/lib/prisma";

export async function getPostList() {
  cacheLife("hours");
  cacheTag("posts");
  return prisma.post.findMany({ orderBy: { createdAt: "desc" } });
}

export async function getPostBySlug(slug: string) {
  cacheLife("days");
  cacheTag("posts", `post-${slug}`);
  return prisma.post.findUnique({ where: { slug } });
}
```

### 组件级

写在 async 组件的函数体第一行，只缓存这个组件渲染出的结果（HTML 或 RSC 输出）。这是最少惊喜的用法：缓存边界和组件边界完全重合。

```tsx title="app/shop/sidebar.tsx"
import { cacheLife, cacheTag } from "next/cache";
import { getCategories } from "@/lib/catalog";

export async function CategorySidebar() {
  "use cache";
  cacheLife("days");
  cacheTag("categories");

  const categories = await getCategories();
  return (
    <nav>
      {categories.map((c) => (
        <a key={c.id} href={`/c/${c.slug}`}>{c.name}</a>
      ))}
    </nav>
  );
}
```

### 函数级

把指令写在普通 async 函数内部，就是上面 `lib/posts.ts` 里各个函数的粒度，只是不写在文件顶部。通常和文件级二选一。

```ts title="lib/stats.ts"
import { cacheLife } from "next/cache";

export async function getVisits() {
  "use cache";
  cacheLife("minutes");
  // ...
}
```

坑在这里：指令**必须写在函数体的第一行**，前面不能有 `const`、`import` 或其他语句，注释可以保留。写在第二行不会生效，也不一定报错，只是看起来缓存了、实际每次都在执行。

::: tip 边界要小
「整个页面组件加 `"use cache"`」是很常见的误用。页面里往往混着用户相关信息，一缓就把别人的数据缓存进去了。把缓存边界画到「同一份输出对所有用户都相同」的最小单元上。
:::

## 缓存多久：cacheLife

`cacheLife()` 需要开启 Cache Components。它接受一个预设名，或者一个定义刷新窗口的对象。

| 预设 | 大致含义 |
| --- | --- |
| `seconds` | 以秒计的短缓存，接近实时但能吸收突发流量 |
| `minutes` | 分钟级，适合聚合指标、排行榜 |
| `hours` | 小时级，适合内容列表、分类 |
| `days` | 天级，适合更新不频繁的配置与静态内容 |
| `weeks` | 周级，适合几乎不变的数据 |
| `max` | 尽可能久，只靠显式失效更新 |

预设的具体时长由 Next.js 内置定义，也可以在 `next.config.ts` 里通过 `cacheLife` 配置覆盖。自定义配置则需要自己定义一组 `stale`、`revalidate`、`expire`：

```ts title="next.config.ts"
import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  cacheComponents: true,
  cacheLife: {
    blog: {
      stale: 300, // 5 分钟内直接用缓存
      revalidate: 3600, // 之后后台刷新
      expire: 86400, // 一天后必须重新生成
    },
  },
};

export default nextConfig;
```

```ts title="lib/posts.ts（自定义 profile）"
import { cacheLife } from "next/cache";

export async function getBlogIndex() {
  "use cache";
  cacheLife("blog");
  // ...
}
```

三个字段的语义值得记牢：`stale` 是「可以容忍多旧」的窗口，`revalidate` 是「多久后在后台刷新」，`expire` 是「超过多久必须重新生成」。选 profile 时问自己：数据晚一小时会出什么事？

## 打标签：cacheTag

`cacheTag()` 同样需要开启 Cache Components，可传一个或多个字符串。它只建立「这份缓存属于这些标签」的索引，真正失效靠后面的 API。

```ts title="lib/orders.ts"
import { cacheLife, cacheTag } from "next/cache";

export async function getOrderSummary(userId: string) {
  "use cache";
  cacheLife("minutes");
  cacheTag("orders", `orders-${userId}`);
  // ...
}
```

有了标签，就能按业务事件失效：商品改价时失效 `products`，用户下单时失效 `orders-${userId}`。

## 失效的三个 API

| API | 效果 | 典型场景 |
| --- | --- | --- |
| `revalidateTag(tag, profile?)` | 标记该标签下的缓存为过期，下次访问时后台重新生成 | 后台改价、内容编辑发布 |
| `revalidatePath(path)` | 失效某个路径及其关联的路由缓存 | 表单提交后回到列表页 |
| `updateTag(tag)` | 立即失效，并让调用方在本次响应里读到新数据 | 用户自己的操作后立刻看到变化 |

### revalidateTag：先过期，再刷新

`revalidateTag` 采用 stale-while-revalidate 语义：标记过期后，用户立刻拿到旧内容，同时后台重新生成，下一位用户看到新的。它接受第二个参数指定 profile，可传 `"max"` 表示按最长的过期策略处理。

```ts title="app/admin/products/actions.ts（标记过期）"
"use server";

import { revalidateTag, revalidatePath } from "next/cache";
import { prisma } from "@/lib/prisma";

export async function updatePrice(id: string, price: number) {
  await prisma.product.update({ where: { id }, data: { price } });
  revalidateTag("products");
  revalidatePath(`/products/${id}`);
}
```

这样做的好处是响应快，坏处是发帖人可能刷新后还看到旧价。需要「我改了我立刻看到」时，用下一个。

### updateTag：写后即读

`updateTag` 在 Next.js 16 中提供，用在 Server Actions 里，让本次请求的后续渲染直接拿到新数据，而不是旧值。官方的说法是「read-your-own-writes」：

```ts title="app/admin/products/actions.ts（改价）"
"use server";

import { updateTag, revalidatePath } from "next/cache";
import { prisma } from "@/lib/prisma";

export async function updatePriceNow(id: string, price: number) {
  await prisma.product.update({ where: { id }, data: { price } });
  updateTag("products");
  revalidatePath("/admin/products");
}
```

### revalidatePath：按路径

`revalidatePath("/products")` 失效该路径的整路由缓存；传 `"layout"` 作为第二个参数时，会一并失效依赖它的布局下的所有页面。适合「我懒得想标签」的场景，但范围大、精度低，修改范围失控时容易把整个站点的缓存刷掉。

::: danger 只能在这些地方调用
三个失效 API 都是服务端 API：在 Server Component 的事件处理里不能调，在 Client Component 里不能调，在 `proxy.ts` 里也不能调。合法的位置是 Server Action 与 Route Handler。放在别处要么报错，要么静默无效。
:::

一个典型的组合：标签负责「按数据」失效，路径负责「按页面」失效。数据变了，标签失效影响所有引用它的页面；某个页面结构变了，路径失效只影响那一页。

```ts title="app/admin/cache-actions.ts"
"use server";

import { revalidatePath, revalidateTag } from "next/cache";

export async function publishPost(slug: string) {
  await saveDraftAsPublished(slug); // 省略实现
  revalidateTag("posts"); // 所有引用文章列表的页面
  revalidateTag(`post-${slug}`); // 这一篇的详情
  revalidatePath(`/blog/${slug}`); // 该路径的路由缓存
}
```

这段代码同时用了三种手段，各自覆盖不同范围。实际项目里很少需要三个一起写，通常是「标签优先，必要时补路径」。路径失效的成本更高，因为它按字面路径匹配，无法覆盖动态生成的全部变体。

## 什么时候不要缓存

缓存不是越多越好。以下几类数据，不加缓存才是对的：

- **个性化内容**：当前用户的余额、未读数、购物车。「缓存了但忘了带用户维度」是这个体系里最危险的错误。
- **带用户维度的查询**：如果确实要缓存，缓存键必须包含用户维度，比如参数里带上 `userId`，同时用 `cacheTag("orders", \`orders-${userId}\`)` 打上对应标签。
- **毫秒级一致性要求**：库存扣减、支付状态。这些应当直接读，或者依赖数据库事务，而不是靠缓存。
- **一次性输出**：`cookies()`、`headers()`、`draftMode()` 读到的值，天然动态，加缓存只会制造 bug。

::: warn 参数就是缓存键
`"use cache"` 函数的所有参数都会被自动纳入缓存键。所以 `getOrders(userId)` 只要 `userId` 不同就不会串数据；而一个**没有参数**的函数，缓存键对所有用户都一样——如果它内部读了 `cookies()`，后果就是 A 用户看到 B 用户的数据。这也是 Cache Components 必须把动态 API 放进 Suspense 的原因：它不会让你悄悄缓存动态数据。
:::

真正要缓存的，是「对所有人一致、且更新可以滞后」的那部分：分类树、内容列表、商品详情、公共统计数据。

## 调试缓存

### 开发环境：即时导航校验

开启 Cache Components 后，开发环境下未包裹在 Suspense 里的动态代码会抛出错误，提示大意是「这个组件在访问动态数据，需要放在 Suspense 边界内，否则导航无法即时完成」。

读懂它需要两步：看报错里的组件名与调用栈，定位到具体哪个组件读了 `cookies()` 或执行了未缓存的查询；然后决定是把它包进 Suspense，还是把它改成 `"use cache"`。很多时候答案不是「加缓存」，而是「这块本来就该是动态的，包起来就好」。

```text
Error: Route "/cart" used `cookies().get('session')`.
`cookies()` should be awaited and the component that reads it
should be wrapped in a <Suspense> boundary.
```

### 生产环境：看路由表

`next build` 结束时打印的路由表，是判断缓存状态最可靠的依据。开启 Cache Components 后，常见标记有：

- `○ (Static)`：构建期完全预渲染，整路由缓存。
- `● (SSG)`：带 `generateStaticParams` 预生成的静态页面。
- `◐ (Partial Prerender)`：部分预渲染，静态外壳加动态洞。
- `ƒ (Dynamic)`：请求期渲染，没有静态部分。

```bash title="构建并查看路由表"
pnpm build
```

真实输出大致如下，最后一列是路由：

```text title="next build 输出节选"
Route (app)                        Size   First Load JS
○ /                              1.2 kB          102 kB
● /blog/[slug]                   1.4 kB          104 kB
◐ /shop                          2.1 kB          110 kB
ƒ /cart                          3.0 kB          112 kB
```

如果某个你期望是 `◐` 的页面变成了 `ƒ`，通常是外壳里混进了一次动态调用，或者一个上层布局读了 `cookies()`，把整棵子树拖成了动态。

::: tip 先查最上层
动态性会沿着组件树向上传染：一个布局读了 `cookies()`，它下面所有页面都无法完全静态。排查时从根布局开始往下找，比从页面往上找快得多。
:::

## 一个完整的例子

把上面的元素串起来：商品列表走标签缓存、后台改价触发失效，用户端在 stale 窗口内仍能拿到快速响应。

```tsx title="app/products/page.tsx"
import { cacheLife, cacheTag } from "next/cache";
import { prisma } from "@/lib/prisma";

async function ProductList() {
  "use cache";
  cacheLife("hours");
  cacheTag("products");

  const items = await prisma.product.findMany({ take: 24 });
  return (
    <ul>
      {items.map((p) => (
        <li key={p.id}>
          {p.name} · {p.price.toFixed(2)}
        </li>
      ))}
    </ul>
  );
}

export default function ProductsPage() {
  return (
    <main>
      <h1>全部商品</h1>
      <ProductList />
    </main>
  );
}
```

```ts title="app/admin/products/actions.ts"
"use server";

import { revalidateTag } from "next/cache";
import { prisma } from "@/lib/prisma";

export async function editProduct(formData: FormData) {
  const id = String(formData.get("id"));
  const name = String(formData.get("name"));
  await prisma.product.update({ where: { id }, data: { name } });
  revalidateTag("products", "max");
}
```

流程很清楚：列表在第一次访问后进入数据缓存，之后两小时的访问都直接命中；管理员改名后调用 `revalidateTag`，下一次访问在后台重新查询，期间用户看到的仍是旧列表但不至于报错。

## 小结

- Next.js 的缓存经历了「13 隐式全缓存 → 15 fetch 不缓存 → 16 显式 Cache Components」，方向是从隐式继承走向显式声明。
- 四层缓存分别是请求内去重（React `cache`）、持久化数据缓存（`"use cache"`）、全路由缓存、客户端 Router Cache。
- `"use cache"` 可写在文件级、组件级或函数级，必须位于函数体第一行，所有参数自动成为缓存键。
- `cacheLife()` 用 `seconds` 到 `max` 的预设或自定义 `stale` / `revalidate` / `expire` 控制新鲜度，`cacheTag()` 给缓存打上可检索的标签。
- `revalidateTag` 走 stale-while-revalidate，可传 profile；`updateTag` 保证发起方立即读到新数据；`revalidatePath` 按路径失效。
- 失效 API 只能在 Server Action 或 Route Handler 里调用，Client Component 与 `proxy.ts` 中无效。
- 个性化数据与带用户维度的查询不要裸缓存；必须缓存时让用户维度进入参数与标签。
- 开发环境靠即时导航报错定位动态调用，生产环境靠 `next build` 路由表中的 Static / Partial Prerender / Dynamic 标记核对预期。
