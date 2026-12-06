在 App Router 里，「状态管理」这个问题的答案变了。以前所有数据都放 Redux，现在大部分数据根本不需要进客户端。

先建立一个判断：**你要管的是哪一种状态？**

| 类型 | 例子 | 放哪 |
| --- | --- | --- |
| 服务端数据 | 文章列表、用户信息、订单 | 服务端组件直接取，不需要客户端状态库 |
| URL 状态 | 搜索词、分页、筛选、标签页 | URL 参数（`searchParams`） |
| 局部 UI 状态 | 展开/收起、输入框内容、焦点 | 组件内部 `useState` |
| 跨组件 UI 状态 | 主题、购物车、全局弹窗 | Context 或轻量状态库 |
| 需要交互式的服务端数据 | 无限滚动、轮询、乐观更新 | TanStack Query |

::: key 核心原则
**能在服务端取的就不进客户端。** 在 App Router 里，把数据塞进全局 store 再在组件里读，往往是把一个本来免费的方案换成了要发 JS、要水合、还要同步的方案。
:::

## 第一层：URL 就是状态

搜索、筛选、分页这类「刷新后应该还在」的状态，最合适的载体是 URL。

```tsx title="服务端组件读取 searchParams"
export default async function ProductsPage({
  searchParams,
}: {
  searchParams: Promise<{ q?: string; page?: string }>;
}) {
  const { q = '', page = '1' } = await searchParams;
  const products = await getProducts({ q, page: Number(page) });

  return <ProductList products={products} />;
}
```

```tsx title="客户端筛选组件只改 URL"
'use client';

import { useRouter, useSearchParams } from 'next/navigation';
import { useState } from 'react';

export function SearchBox() {
  const router = useRouter();
  const params = useSearchParams();
  const [value, setValue] = useState(params.get('q') ?? '');

  function submit(e: React.FormEvent) {
    e.preventDefault();
    const next = new URLSearchParams(params.toString());
    next.set('q', value);
    next.delete('page');
    router.push(`?${next.toString()}`);
  }

  return (
    <form onSubmit={submit}>
      <input value={value} onChange={(e) => setValue(e.target.value)} />
      <button>搜索</button>
    </form>
  );
}
```

用 URL 的好处：可分享、可后退、服务端可以直接按参数查库、不用客户端状态库。`useSearchParams` 必须放在 `<Suspense>` 里，否则静态生成时会报错。

## 第二层：Context 管跨组件的 UI 状态

主题、弹窗开关、Toast 栈这类只在客户端存在的状态，用 Context 就够：

```tsx title="app/providers.tsx"
'use client';

import { createContext, useCallback, useContext, useMemo, useState } from 'react';

type Toast = { id: number; text: string };

const ToastContext = createContext<{
  toast: (text: string) => void;
  toasts: Toast[];
}>({ toast: () => {}, toasts: [] });

export function ToastProvider({ children }: { children: React.ReactNode }) {
  const [toasts, setToasts] = useState<Toast[]>([]);

  const toast = useCallback((text: string) => {
    const id = Date.now();
    setToasts((prev) => [...prev, { id, text }]);
    setTimeout(() => {
      setToasts((prev) => prev.filter((t) => t.id !== id));
    }, 3000);
  }, []);

  const value = useMemo(() => ({ toast, toasts }), [toast, toasts]);

  return (
    <ToastContext.Provider value={value}>
      {children}
      <div className="toasts">
        {toasts.map((t) => (
          <div key={t.id}>{t.text}</div>
        ))}
      </div>
    </ToastContext.Provider>
  );
}

export const useToast = () => useContext(ToastContext);
```

Context 的代价：Provider 的值变化会让所有消费者重渲染。状态频繁变化（比如鼠标位置、滚动进度）时，用 Zustand 这类订阅式的库更合适。

## 第三层：Zustand 管高频客户端状态

```ts title="lib/stores/cart.ts"
import { create } from 'zustand';
import { persist } from 'zustand/middleware';

type CartItem = { id: string; qty: number };

type CartState = {
  items: CartItem[];
  add: (id: string) => void;
  remove: (id: string) => void;
};

export const useCart = create<CartState>()(
  persist(
    (set) => ({
      items: [],
      add: (id) =>
        set((state) => {
          const hit = state.items.find((i) => i.id === id);
          if (hit) {
            return {
              items: state.items.map((i) =>
                i.id === id ? { ...i, qty: i.qty + 1 } : i,
              ),
            };
          }
          return { items: [...state.items, { id, qty: 1 }] };
        }),
      remove: (id) => set((s) => ({ items: s.items.filter((i) => i.id !== id) })),
    }),
    { name: 'cart' },
  ),
);
```

要点：

- store 文件必须在 `'use client'` 组件里使用；
- `persist` 会写 `localStorage`，SSR 时读不到，要避免首屏不一致（可以用 `skipHydration` 或 `useEffect` 判断挂载）；
- 购物车这类「需要在服务端结算的数据」，最终可信来源仍是服务端，客户端 store 只做交互态。

## 第四层：TanStack Query 管交互式服务端数据

有些数据确实需要客户端频繁刷新：无限滚动、轮询、乐观更新、离线缓存。这时用 TanStack Query：

```tsx title="app/posts/feed.tsx"
'use client';

import { useInfiniteQuery } from '@tanstack/react-query';

async function fetchFeed({ pageParam = 0 }) {
  const res = await fetch(`/api/feed?cursor=${pageParam}`);
  return res.json();
}

export function Feed() {
  const { data, fetchNextPage, hasNextPage, isFetching } = useInfiniteQuery({
    queryKey: ['feed'],
    queryFn: fetchFeed,
    initialPageParam: 0,
    getNextPageParam: (last) => last.nextCursor ?? undefined,
  });

  return (
    <div>
      {data?.pages.flatMap((p) =>
        p.items.map((item: { id: string; title: string }) => (
          <article key={item.id}>{item.title}</article>
        )),
      )}
      <button onClick={() => fetchNextPage()} disabled={!hasNextPage || isFetching}>
        加载更多
      </button>
    </div>
  );
}
```

首屏数据仍然可以由服务端组件提供，再用 `initialData` 喂给 Query，避免第一次请求闪一下：

```tsx title="hydration 首屏数据"
const initial = await getFeedPage(0);

return (
  <Feed initialData={{ pages: [initial], pageParams: [0] }} />
);
```

## 数据流过边界的三种方式

| 方式 | 适合 | 注意 |
| --- | --- | --- |
| 服务端组件取 → 作为 props 传给客户端组件 | 绝大多数情况 | props 必须可序列化 |
| 客户端组件用 Server Action 请求 | 提交表单、点按钮触发 | Action 里要做鉴权 |
| 客户端自己 fetch API | 高频刷新、无限滚动 | 需要 API 路由与缓存策略 |

## 常见误区

**把用户信息全塞进客户端 store。** 首屏就要水合，还没登录时闪一下「未登录」。应该服务端取、作为 props 传。

**用 Context 管表格筛选条件。** 刷新就丢，也没法分享链接。用 URL。

**用 Redux 管服务端缓存。** 等于自己手写一个 TanStack Query，而且大概率写得更差。

**在客户端组件里读环境变量。** 只有 `NEXT_PUBLIC_` 的能读，而且会被打进包。

## 决策流程

```text title="状态放哪，按这个顺序问"
1. 这个状态需要出现在 URL 里吗？→ 是：用 searchParams
2. 这个状态数据来自服务端，且需要 SEO / 首屏？→ 是：服务端组件取
3. 只在单个组件里用？→ 是：useState
4. 多个客户端组件共享、变化不频繁？→ Context
5. 多个客户端组件共享、变化频繁？→ Zustand
6. 需要分页、轮询、乐观更新？→ TanStack Query
```

## 小结

- 服务端能取的数据不要进客户端状态库；
- URL 参数最适合搜索、筛选、分页，可分享可刷新；
- Context 管低频跨组件状态，Zustand 管高频状态；
- TanStack Query 管需要客户端刷新的服务端数据，首屏用 `initialData`；
- 数据跨边界优先用 props（可序列化）或 Server Action；
- 判断顺序：URL → 服务端 → 局部 → Context → Zustand → TanStack Query。

下一章讲测试与调试，把前面写的东西跑起来验证。
