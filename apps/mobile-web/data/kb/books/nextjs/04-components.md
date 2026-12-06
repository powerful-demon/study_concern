React Server Components（RSC）是 React 19 和 Next.js App Router 的基础。它不是一个新 API，而是一种**新的组件类型**：在服务器上执行，产物是序列化后的 UI 描述，没有对应的 JavaScript 发送到浏览器。

理解 RSC 的边界，是写好 Next.js 的前提。很多人用 App Router 踩的坑，本质都是「不知道这段代码在哪跑」。

## 两种组件的本质区别

| 维度 | Server Component（默认） | Client Component（`'use client'`） |
| --- | --- | --- |
| 在哪执行 | 服务器（构建时或请求时） | 服务器预渲染 + 浏览器水合 |
| 能否 `async` | 能，可直接 `await` | 不能 |
| 能否读数据库 / 密钥 | 能 | 不能 |
| 能否用 `useState` / `useEffect` | 不能 | 能 |
| 能否用浏览器 API | 不能 | 能 |
| 发送 JS 吗 | 不发送 | 发送 |
| 结果 | 序列化的 React 树 | 预渲染 HTML + JS |

```tsx title="服务端组件（默认）"
// 不用写任何指令，app/ 下默认就是服务端组件
export default async function ProductList() {
  const products = await db.product.findMany({ take: 20 });

  return (
    <ul>
      {products.map((p) => (
        <li key={p.id}>
          {p.name} — {p.price}
          <AddToCartButton id={p.id} />
        </li>
      ))}
    </ul>
  );
}
```

```tsx title="客户端组件"
'use client';

import { useState } from 'react';

export function AddToCartButton({ id }: { id: string }) {
  const [pending, setPending] = useState(false);

  return (
    <button onClick={() => setPending(true)} disabled={pending}>
      加入购物车
    </button>
  );
}
```

注意 `'use client'` 写在**文件顶部第一行**，它标记的是「这个文件及其 import 的模块属于客户端边界」，而不是「这个组件只能用一次」。

::: key 边界的规则
`'use client'` 是**边界**不是标签：一个文件被标记后，它 import 的模块也跟着变成客户端模块。所以要把 `'use client'` 写在尽可能小的叶子文件上，而不是整个页面或布局。
:::

## 什么时候该用客户端组件

判断标准很简单：**需要浏览器或 React 交互能力时**。

| 需求 | 客户端组件 |
| --- | --- |
| `useState`、`useReducer` | 是 |
| `useEffect`、`useLayoutEffect` | 是 |
| 事件处理（onClick、onChange） | 是 |
| 浏览器 API（window、localStorage、IntersectionObserver） | 是 |
| 自定义 hooks（依赖上面这些） | 是 |
| Context Provider | 是 |
| 纯展示、取数、拼接字符串 | 否 |

反过来，**不需要交互的都要留在服务端**。一个页面里只有按钮需要交互，就让按钮单独成为客户端组件，其余全部是服务端组件。

## 组件树里的边界

```text title="边界的位置很重要"
app/page.tsx                ← 服务端组件
├── <Header />              ← 服务端（只读数据）
├── <ProductList />         ← 服务端（查数据库）
│   ├── <ProductCard />     ← 服务端
│   │   └── <AddToCart />   ← 客户端（'use client'）
└── <Footer />              ← 服务端
```

规律：**服务端组件可以渲染客户端组件，但反过来不行**。客户端组件不能 import 服务端组件，只能通过 `children` 把它「塞进去」。

```tsx title="客户端组件接收服务端组件作为 children"
'use client';

import { useState } from 'react';

export function Collapsible({ children }: { children: React.ReactNode }) {
  const [open, setOpen] = useState(false);
  return (
    <div>
      <button onClick={() => setOpen((v) => !v)}>切换</button>
      {open && children}
    </div>
  );
}
```

```tsx title="服务端页面里使用"
import { Collapsible } from '@/components/collapsible';
import { ExpensiveChart } from '@/components/expensive-chart';

export default function DashboardPage() {
  return (
    <Collapsible>
      {/* ExpensiveChart 是服务端组件，在服务器渲染 */}
      <ExpensiveChart />
    </Collapsible>
  );
}
```

这就是所谓的「服务端组件作为 children 穿过客户端组件」，是 App Router 里最常用的组合技巧。

## 服务端组件与客户端组件之间传数据

从服务端往客户端传 props 时，只有**可序列化的值**能传：

| 允许 | 不允许 |
| --- | --- |
| 字符串、数字、布尔、null | 函数 |
| 数组、普通对象、Date、Map、Set | class 实例 |
| Promise（客户端用 `use()` 读取） | Symbol、undefined 属性 |
| 服务端生成的 JSX（`children`） | 回调函数（除非是 Server Action） |

```tsx title="可传与不可传"
<ClientCard
  title={post.title}          // ok
  createdAt={post.createdAt}  // ok（Date 会被序列化）
  onSelect={() => {}}         // ✗ 普通函数不能传
  onSubmit={createPost}       // ok：Server Action 是"引用"，可以传
/>;
```

::: warn 常见报错
`Functions cannot be passed directly to Client Components`、`Only plain objects can be passed to Client Components`。看到这两条，说明把不可序列化的东西传过去了：要么改成客户端处理，要么把函数定义成 Server Action（第 9 章）。
:::

## 客户端组件的水合

服务端组件不水合（没有 JS），客户端组件会：

1. 服务器先把客户端组件**预渲染**成 HTML；
2. 浏览器收到 HTML 后先展示；
3. 下载并执行该组件的 JS；
4. React 把事件绑定上（水合），页面变成可交互。

所以：**客户端组件越多，发送的 JS 越多，水合越慢**。这也是为什么 App Router 默认把组件留在服务端。

水合不匹配（hydration mismatch）是最常见的报错：服务端渲染的 HTML 和客户端第一次渲染的结果不一致。典型原因：

```tsx title="错误：在渲染期间使用不确定的值"
'use client';

export function Timestamp() {
  // ✗ 服务端和客户端的时间不一样，水合必然不匹配
  return <time>{new Date().toLocaleString()}</time>;
}
```

```tsx title="正确：只在客户端更新"
'use client';

import { useEffect, useState } from 'react';

export function Timestamp() {
  const [now, setNow] = useState<string>('');

  useEffect(() => {
    setNow(new Date().toLocaleString());
  }, []);

  return <time>{now || '—'}</time>;
}
```

其他常见原因：`window` / `localStorage` 在渲染期间直接访问、`Math.random()`、按 locale 变化的格式化、浏览器插件改 DOM。

## 服务端组件里能做和不能做的事

**能做：**

- `await` 数据库查询、fetch、读文件；
- 读 `cookies()` / `headers()`（必须 await）；
- 直接 import 服务端专用库；
- 用 `notFound()` / `redirect()` 控制流程。

**不能做：**

- `useState` / `useEffect` / 事件处理；
- 访问 `window`、`document`、`localStorage`；
- 在渲染期间读「不确定」的值（时间、随机数）。

```tsx title="服务端组件里读会话"
import { cookies } from 'next/headers';
import { redirect } from 'next/navigation';
import { getSession } from '@/lib/auth';

export default async function DashboardPage() {
  const session = await getSession(await cookies());

  if (!session) redirect('/login');

  return <p>欢迎回来，{session.user.name}</p>;
}
```

## Context 与 Provider

Context 只能在客户端组件里提供。如果服务端组件也需要读到某个值，不要用 Context——直接把值作为 props 传下去，或者在服务端读出来注入。

```tsx title="app/providers.tsx"
'use client';

import { createContext, useContext, useState } from 'react';

const ThemeContext = createContext<{ theme: string; toggle: () => void }>({
  theme: 'light',
  toggle: () => {},
});

export function ThemeProvider({ children }: { children: React.ReactNode }) {
  const [theme, setTheme] = useState<'light' | 'dark'>('light');

  const toggle = () => setTheme((t) => (t === 'light' ? 'dark' : 'light'));

  return (
    <ThemeContext.Provider value={{ theme, toggle }}>
      {children}
    </ThemeContext.Provider>
  );
}

export const useTheme = () => useContext(ThemeContext);
```

```tsx title="app/layout.tsx"
import { ThemeProvider } from './providers';

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="zh-CN">
      <body>
        <ThemeProvider>{children}</ThemeProvider>
      </body>
    </html>
  );
}
```

Provider 本身是客户端组件，但它的 `children` 可以是服务端组件——所以不会把整棵树拖到客户端。

## 常见错误对照

| 报错 / 现象 | 原因 | 解决 |
| --- | --- | --- |
| `You're importing a component that needs useState…` | 组件里用了 hooks 但没标 `'use client'` | 在该文件顶部加 `'use client'` |
| `window is not defined` | 在服务端渲染期间访问了浏览器 API | 放到 `useEffect` 里，或该组件加 `'use client'` |
| `Functions cannot be passed directly…` | 把普通函数传给了客户端组件 | 改成 Server Action，或在客户端内部定义 |
| `Hydration failed because…` | 服务端与客户端首屏不一致 | 去掉不确定值，改为 `useEffect` 更新 |
| `Event handlers cannot be passed…` | 服务端组件里写了 `onClick` | 抽成客户端组件 |

::: tip `'use client'` 最小化
如果只有一行交互，不必把整个页面改成客户端。把交互抽成一个小组件，页面仍然留在服务端。
:::

## Server Component 与 Client Component 的取舍清单

设计一个页面时，按这个顺序问：

1. 这个区域需要交互吗？不需要 → 服务端组件；
2. 需要交互的话，能不能只把交互部分抽出来？能 → 叶子组件加 `'use client'`；
3. 客户端组件里需要数据吗？能服务端取就服务端取，作为 props 传进去；
4. 需要回调吗？用 Server Action（第 9 章）而不是传函数。

## 小结

- `app/` 下默认是服务端组件，不发送 JS；需要交互才加 `'use client'`；
- `'use client'` 是边界，会把 import 的模块都拉进客户端，所以要写在叶子文件上；
- 服务端组件可以渲染客户端组件，客户端组件不能 import 服务端组件，但可以通过 `children` 传；
- props 必须可序列化，函数不能传（Server Action 除外）；
- 客户端组件会水合，水合不一致常见的来源是时间、随机数、浏览器 API；
- Context 只能由客户端组件提供，`children` 透传可以保留服务端渲染。

下一章讲渲染模式：一个页面到底在什么时候渲染、怎么流式输出。
