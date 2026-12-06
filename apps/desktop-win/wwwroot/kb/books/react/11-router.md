React 没有官方路由。项目里用的不是 React Router 就是 Next.js 的文件路由，两者思路差别很大。这一章把 React Router 的数据式路由讲清楚，最后对比 Next 的文件路由。

## 路由模式

```bash title="安装"
npm i react-router-dom
```

```tsx title="配置式路由（v6/v7 的 createBrowserRouter）"
import { createBrowserRouter, RouterProvider } from "react-router-dom";
import RootLayout from "./layouts/RootLayout";
import Home from "./pages/Home";

const router = createBrowserRouter([
  {
    path: "/",
    element: <RootLayout />,
    errorElement: <ErrorPage />,
    children: [
      { index: true, element: <Home /> },
      {
        path: "orders",
        lazy: () => import("./pages/Orders"),
      },
      {
        path: "orders/:id",
        element: <OrderDetail />,
        loader: orderLoader,
      },
    ],
  },
]);

createRoot(root).render(<RouterProvider router={router} />);
```

| 模式 | 特点 |
| --- | --- |
| `<BrowserRouter>` + `<Routes>` | JSX 声明式，适合简单场景 |
| `createBrowserRouter` | 数据式：loader、action、错误边界、懒加载 |
| `createHashRouter` | 部署在静态托管、无法配置回退时 |
| Next.js 文件路由 | 目录即路由，服务端渲染天然支持 |

::: note v6 与 v7 的差异
`react-router-dom` v7 与 v6 的 API 基本兼容，主要变化是把 `remix` 的数据 API 合并进来（loader/action 更完整），并支持 React Server Components 场景。熟悉 v6 的话可以直接用 v7。
:::

## 嵌套路由与布局

```tsx title="RootLayout.tsx"
import { Outlet, NavLink } from "react-router-dom";

export default function RootLayout() {
  return (
    <div className="app">
      <nav>
        <NavLink to="/" end>首页</NavLink>
        <NavLink to="/orders">订单</NavLink>
      </nav>

      <main>
        <Outlet />
      </main>
    </div>
  );
}
```

```text title="目录到界面的映射"
/                  → RootLayout
/  (index)         → Home          在 Outlet 位置渲染
/orders            → Orders
/orders/42         → OrderDetail
```

::: tip `<Outlet />` 是嵌套路由的核心
父路由负责布局（导航、侧边栏），子路由渲染在 `<Outlet />` 的位置。切换子路由时只有那一块重渲染，布局状态（滚动、展开项）得以保留。
:::

## 参数、查询与编程式导航

```tsx title="URL 参数与查询串"
import { useParams, useSearchParams } from "react-router-dom";

export function OrderList() {
  // 路径参数 /orders/:id
  const { id } = useParams<{ id: string }>();

  // 查询串 ?page=2&status=paid
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") ?? 1);

  return (
    <button onClick={() => setParams({ page: String(page + 1) })}>
      下一页（当前 {page}）
    </button>
  );
}
```

```tsx title="编程式导航"
import { useNavigate } from "react-router-dom";

function SearchBox() {
  const navigate = useNavigate();

  function submit(keyword: string) {
    // 用 replace 避免用户点返回又回到搜索结果页
    navigate(`/search?q=${encodeURIComponent(keyword)}`, {
      replace: true,
    });
  }

  return (
    <input
      onKeyDown={(e) =>
        e.key === "Enter" && submit(e.currentTarget.value)
      }
    />
  );
}
```

| Hook | 用途 |
| --- | --- |
| `useParams` | 读路径参数 |
| `useSearchParams` | 读写查询串 |
| `useNavigate` | 命令式跳转 |
| `useLocation` | 当前地址与 state |
| `useOutletContext` | 父路由向下传递上下文 |

## 数据加载：loader

```tsx title="loader 在渲染前取数据"
import { useLoaderData } from "react-router-dom";

export async function orderLoader({ params }: LoaderFunctionArgs) {
  const res = await fetch(`/api/orders/${params.id}`);
  if (!res.ok) throw new Response("未找到", { status: 404 });
  return res.json();
}

export function OrderDetail() {
  const order = useLoaderData() as Order;
  return <h1>订单 {order.id}</h1>;
}
```

| 能力 | 手写 `useEffect` 请求 | loader |
| --- | --- | --- |
| 加载态 | 自己维护 | 框架处理（`useNavigation`） |
| 错误边界 | 自己写 | `errorElement` |
| 参数变化重载 | 自己监听 | 自动重跑 |
| 首屏阻塞 | 先渲染再请求 | 数据就绪才渲染 |

::: warn loader 里抛错误要用 Response
组件里 `throw error` 会被 `errorElement` 捕获，loader 里同理。但要区分「业务 404」与「代码异常」：前者抛 `new Response(..., { status: 404 })`，后者直接让异常冒泡，错误页才会显示完整堆栈。
:::

## 鉴权与守卫

```tsx title="用 loader 做路由级拦截"
import { redirect } from "react-router-dom";

export function requireAuth({ request }: LoaderFunctionArgs) {
  const token = getToken();
  if (!token) {
    const url = new URL(request.url);
    throw redirect(`/login?redirect=${encodeURIComponent(url.pathname)}`);
  }
  return null;
}

const router = createBrowserRouter([
  {
    path: "/",
    loader: requireAuth,          // 作用于整棵子树
    children: [/* 受保护页面 */],
  },
  { path: "/login", element: <Login /> },
]);
```

```tsx title="组件级权限"
function Can({ role, children }: CanProps) {
  const user = useUser();
  if (!user.roles.includes(role)) return null;
  return <>{children}</>;
}

<Can role="admin">
  <DeleteButton />
</Can>
```

::: danger 前端路由守卫不能当权限
loader 与组件里的判断只是「让界面不显示」，接口仍然可以被直接调用。真正的权限校验必须在服务端每个接口上做，前端守卫只负责体验。
:::

## 路由懒加载

```tsx title="路由级代码分割"
const router = createBrowserRouter([
  {
    path: "/reports",
    lazy: async () => {
      const mod = await import("./pages/Reports");
      return { Component: mod.default };
    },
  },
]);
```

```tsx title="组件级分割"
import { lazy, Suspense } from "react";

const Chart = lazy(() => import("./components/Chart"));

export function Dashboard() {
  return (
    <Suspense fallback={<Skeleton />}>
      <Chart />
    </Suspense>
  );
}
```

## 滚动与过渡

```tsx title="路由切换滚动复位"
function ScrollReset() {
  const { pathname } = useLocation();

  useEffect(() => {
    window.scrollTo(0, 0);
  }, [pathname]);

  return null;
}
```

::: note 浏览器的滚动恢复
用 `window.scrollTo(0, 0)` 能解决大部分场景，但「返回上一页时恢复位置」需要配合 `history.scrollRestoration = "manual"` 或 Next 的 `scroll` 选项。两者冲突时会出现「返回后位置乱跳」。
:::

## Next.js App Router 对比

```text title="目录即路由"
app/
├── layout.tsx          # 根布局，所有页面共用
├── page.tsx            # /
├── about/page.tsx      # /about
├── orders/
│   ├── page.tsx        # /orders
│   └── [id]/page.tsx   # /orders/:id
└── api/users/route.ts  # /api/users 接口
```

```tsx title="app/orders/[id]/page.tsx"
export default async function OrderPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = await params;
  const order = await getOrder(id);
  return <h1>订单 {order.id}</h1>;
}
```

| 对比 | React Router | Next App Router |
| --- | --- | --- |
| 路由定义 | 代码里配置 | 目录结构 |
| 数据加载 | loader | 服务端组件里 `await` |
| 渲染 | 客户端 SPA | 默认服务端渲染 |
| 布局 | 嵌套 `element` + `Outlet` | 每层 `layout.tsx` |
| 适用 | 后台、内部工具 | 内容站、对外产品 |

::: tip 后台系统用 React Router，内容站用 Next
后台页面大多在登录后使用，SEO 无所谓，SPA 的交互与部署更简单；内容站需要首屏速度与搜索引擎收录，服务端渲染收益明显。第 17 章会专门讲 RSC。
:::

## 小结

- React 没有官方路由，SPA 用 React Router，内容站用 Next.js。
- `createBrowserRouter` 支持 loader、action、错误边界与懒加载，是数据式路由的入口。
- `<Outlet />` 决定子路由渲染位置，切换子路由时布局状态会保留。
- 路径参数用 `useParams`，查询串用 `useSearchParams`，跳转用 `useNavigate`。
- loader 在渲染前取数据，参数变化自动重跑，错误由 `errorElement` 承接。
- 鉴权用 loader 里的 `redirect` 实现，但接口权限必须在服务端校验。
- 路由级懒加载是首屏体积优化的第一手段。
- Next 用目录定义路由、用服务端组件加载数据，与 React Router 是两套思路。
