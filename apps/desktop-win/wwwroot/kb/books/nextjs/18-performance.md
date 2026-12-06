Next.js 的页面性能，三分靠框架优化，七分靠「别把该在服务端做的东西塞到客户端」。这一章从指标出发，讲可控的优化手段和测量方法。

## 先定指标

| 指标 | 含义 | 好 / 差 |
| --- | --- | --- |
| LCP | 最大内容渲染时间 | ≤ 2.5s / > 4s |
| INP | 交互到下次绘制的延迟 | ≤ 200ms / > 500ms |
| CLS | 布局偏移 | ≤ 0.1 / > 0.25 |
| TTFB | 首字节时间 | ≤ 0.8s |
| FCP | 首次内容绘制 | ≤ 1.8s |

Next.js 应用最常出问题的两个：

- **LCP 慢**：首屏图没加 `priority`、字体阻塞、服务端渲染慢；
- **INP 差**：客户端组件太多、首屏发送的 JS 太大、水合时间长。

## 服务器端：减少渲染时间

```bash title="看构建产物"
next build
```

关注三件事：

1. **路由里有多少 ƒ（Dynamic）**：动态页面每次请求都渲染，TTFB 取决于你的数据库和外部接口；
2. **静态页面是否被意外变成动态**：在页面里读了 `cookies()` 或 `searchParams`，哪怕只是打印日志，也会让它变动态；
3. **打包体积**：构建输出里的 `First Load JS`，超过 200 kB 就要看一眼。

```tsx title="把动态部分拆进 Suspense，保住静态外壳"
import { Suspense } from 'react';

export default function Page() {
  return (
    <main>
      <h1>商品列表</h1>
      <Suspense fallback={<Skeleton />}>
        <Recommended />   {/* 这个组件里读 cookies，是动态的 */}
      </Suspense>
    </main>
  );
}
```

## 并行取数，消灭瀑布

```tsx title="串行：两次请求叠加"
const user = await getUser(id);
const orders = await getOrders(user.id);
```

当两次请求没有依赖时，必须并行：

```tsx title="并行"
const [user, posts] = await Promise.all([getUser(id), getPosts(id)]);
```

有依赖时，把第二步拆到子组件里，让它被 Suspense 流式渲染，而不是阻塞第一屏：

```tsx title="父组件先出，子组件后补"
export default async function Page({ params }: PageProps) {
  const { id } = await params;
  const user = await getUser(id);

  return (
    <>
      <UserHeader user={user} />
      <Suspense fallback={<OrdersSkeleton />}>
        <Orders userId={user.id} />
      </Suspense>
    </>
  );
}

async function Orders({ userId }: { userId: string }) {
  const orders = await getOrders(userId);
  return <OrderTable orders={orders} />;
}
```

## 包体积：把代码留在服务端

```tsx title="错误：把大库带进客户端"
'use client';

import { parse } from 'some-heavy-parser';   // 打进浏览器包
```

如果解析只在服务端用，把它移到 Server Component 或 Server Action 里，客户端只接收解析结果。查询类的大依赖（格式化库、日期库、图表库）按需 `import()`：

```tsx title="按需加载图表"
'use client';

import dynamic from 'next/dynamic';

const Chart = dynamic(() => import('./chart'), {
  ssr: false,
  loading: () => <div className="h-64 animate-pulse" />,
});
```

`ssr: false` 只对客户端组件生效，用于「必须依赖浏览器 API」的组件。

## 图片

```tsx title="首屏大图加 priority"
import Image from 'next/image';

<Image
  src="/hero.jpg"
  alt="产品主图"
  width={1200}
  height={600}
  priority           // LCP 元素必须加
  sizes="(max-width: 768px) 100vw, 1200px"
/>
```

几个规则：

- **LCP 图片必须 `priority`**，否则会被懒加载推迟；
- `sizes` 写对，否则会下载过大的图；
- 远程图要在 `images.remotePatterns` 白名单里；
- 不确定尺寸时用 `fill` + 父容器 `relative`；
- SVG、图标优先用内联组件，不占图片优化名额。

## 字体

```tsx title="next/font 自动自托管"
import { Noto_Sans_SC } from 'next/font/google';

const notoSans = Noto_Sans_SC({
  subsets: ['latin'],
  display: 'swap',
  variable: '--font-noto',
});
```

`next/font` 会把字体文件下载到本域，避免额外 DNS 与连接；`display: 'swap'` 防止字体阻塞渲染；用 `variable` 挂 CSS 变量，避免为每个字重单独加载。

## 导航：预取与过渡

```tsx title="链接预取"
<Link href="/products/42" prefetch>
  查看详情
</Link>
```

`Link` 默认会在视口内预取路由（生产环境），进页更快。动态路由页面则可以通过在悬停时预取：

```tsx title="悬停预取"
'use client';

import { useRouter } from 'next/navigation';

export function ProductLink({ id }: { id: string }) {
  const router = useRouter();
  return (
    <a
      href={`/products/${id}`}
      onMouseEnter={() => router.prefetch(`/products/${id}`)}
    >
      查看详情
    </a>
  );
}
```

页面切换时用 `startTransition` 保持旧内容，避免白屏：

```tsx title="过渡保持"
'use client';

import { useRouter } from 'next/navigation';
import { useTransition } from 'react';

export function Filter({ value }: { value: string }) {
  const router = useRouter();
  const [pending, startTransition] = useTransition();

  return (
    <select
      value={value}
      onChange={(e) => {
        const sort = e.target.value;
        startTransition(() => router.push(`?sort=${sort}`));
      }}
      aria-busy={pending}
    >
      <option value="new">最新</option>
      <option value="hot">最热</option>
    </select>
  );
}
```

## 缓存放对位置

| 手段 | 效果 | 代价 |
| --- | --- | --- |
| `"use cache"` 缓存页面/组件 | TTFB 显著降低 | 数据有延迟，需要标签失效 |
| CDN 缓存静态页 | 全局加速 | 需要清理策略 |
| 数据库索引 | 查询变快 | 写入稍慢 |
| 进程内缓存 | 最快 | 多实例不一致 |

缓存是投入产出比最高的优化，但要注意「缓存键是否包含用户维度」（第 7 章）。

## 怎么量

```bash title="本地与线上测量"
npx lighthouse https://example.com --only-categories=performance
npx @next/bundle-analyzer        # 需在 next.config 中配置
```

bundle 分析器的配置：

```js title="next.config.mjs（分析模式）"
import bundleAnalyzer from '@next/bundle-analyzer';

const withAnalyzer = bundleAnalyzer({ enabled: process.env.ANALYZE === 'true' });

export default withAnalyzer({});
```

```bash
ANALYZE=true npm run build
```

浏览器的 Performance 面板看三件事：**首屏主线程是否被 JS 占满、水合耗时、字体是否阻塞渲染**。

## 常见性能问题对照

| 现象 | 原因 | 解决 |
| --- | --- | --- |
| LCP 很慢，图片明明很小 | 没加 `priority`，懒加载推迟 | 给 LCP 图加 `priority` |
| TTFB 高 | 页面是 Dynamic，且查库慢 | 加 `"use cache"`、优化查询、并行请求 |
| 点击无响应 | 客户端组件太多、水合慢 | 减少 `'use client'` 范围、按需加载重组件 |
| 布局跳动 | 图片没写尺寸、字体加载晚 | `width`/`height` 或 `fill`，`next/font` |
| 切页白屏 | 每次都用 `router.push` 无过渡 | `startTransition` + `loading.tsx` |
| 首屏 JS 巨大 | 引入了只在服务端用的库 | 移到服务端或 `dynamic()` 加载 |

## 小结

- 指标以 LCP / INP / CLS 为准，构建产物先看路由是不是意外变成 Dynamic；
- 并行取数、有依赖的用 Suspense 流式补，别串行；
- 能在服务端用的库不要带进客户端，重组件用 `dynamic()`；
- LCP 图加 `priority`，`sizes` 写对；字体用 `next/font`；
- 预取 + `startTransition` 改善导航体验；
- 缓存是性价比最高的优化，但要带用户维度过期；
- 用 Lighthouse 和 bundle analyzer 量，别凭感觉。

下一章讲从 Pages Router 迁移。
