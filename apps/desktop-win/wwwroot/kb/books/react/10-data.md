请求、缓存、竞态、乐观更新——这些事每写一个列表页都要重复一遍。自己用 `useEffect` 拼，最后都会变成一堆 `loading`、`error`、`data` 三件套。这一章讲清楚什么时候该用请求库、什么时候该上状态库。

## 先分清两种「状态」

| 类型 | 例子 | 特点 |
| --- | --- | --- |
| 服务端状态 | 用户列表、订单详情、配置项 | 存在别处，会过期，需要同步 |
| 客户端状态 | 弹窗开关、当前 tab、草稿 | 只在本端，自己说了算 |

::: key 大部分「状态管理难题」其实是服务端状态
把接口数据塞进 Redux 之后，要自己处理缓存失效、重复请求、错误重试、分页拼接，这些正是请求库的强项。先分清类型，再选工具。
:::

## 原生 fetch 的问题

```jsx title="手写 loading / error 三件套"
function UserList() {
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);

  useEffect(() => {
    let ignore = false;

    async function run() {
      setLoading(true);
      try {
        const res = await fetch("/api/users");
        if (!res.ok) throw new Error(`HTTP ${res.status}`);
        const json = await res.json();
        if (!ignore) {
          setData(json);
          setError(null);
        }
      } catch (e) {
        if (!ignore) setError(e);
      } finally {
        if (!ignore) setLoading(false);
      }
    }

    run();
    return () => {
      ignore = true;      // 避免过期响应覆盖新结果
    };
  }, []);

  if (loading) return <Spinner />;
  if (error) return <ErrorBox error={error} />;
  return <ul>{data.map((u) => <li key={u.id}>{u.name}</li>)}</ul>;
}
```

这段代码能跑，但它只解决了「一次请求」：没有缓存、没有重试、没有窗口聚焦重拉、切换页面回来又要重来一遍。

## TanStack Query

```bash title="安装"
npm i @tanstack/react-query
```

```tsx title="main.tsx 挂载 Provider"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,        // 30 秒内视为新鲜，不重复请求
      retry: 2,
      refetchOnWindowFocus: false,
    },
  },
});

createRoot(root).render(
  <QueryClientProvider client={queryClient}>
    <App />
  </QueryClientProvider>
);
```

```tsx title="useQuery：读数据"
import { useQuery } from "@tanstack/react-query";

function UserList() {
  const { data, isPending, isError, error } = useQuery({
    queryKey: ["users"],
    queryFn: () => fetchJson<User[]>("/api/users"),
  });

  if (isPending) return <Spinner />;
  if (isError) return <ErrorBox error={error} />;

  return (
    <ul>
      {data.map((u) => (
        <li key={u.id}>{u.name}</li>
      ))}
    </ul>
  );
}
```

```tsx title="useMutation：改数据并让缓存失效"
import { useMutation, useQueryClient } from "@tanstack/react-query";

function CreateUser() {
  const qc = useQueryClient();

  const mutation = useMutation({
    mutationFn: (payload: NewUser) =>
      postJson("/api/users", payload),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ["users"] });
    },
  });

  return (
    <button
      onClick={() => mutation.mutate({ name: "ann" })}
      disabled={mutation.isPending}
    >
      {mutation.isPending ? "保存中" : "新建"}
    </button>
  );
}
```

| 能力 | 手写 fetch | TanStack Query |
| --- | --- | --- |
| 缓存与失效 | 自己实现 | 内置 |
| 重复请求去重 | 自己实现 | 内置 |
| 重试与退避 | 自己实现 | 配置即可 |
| 窗口聚焦重拉 | 无 | 内置 |
| 分页与无限滚动 | 自己拼 | `useInfiniteQuery` |
| 乐观更新 | 手写回滚 | `onMutate` 内置 |

::: warn `queryKey` 是缓存的主键
`["users"]` 与 `["users", { page: 2 }]` 是两个独立缓存。参数没进 key，翻页就会拿到同一个缓存；参数进了 key 但对象每次新建，又会因为引用不同一直重拉。把参数展开成扁平结构最稳。
:::

```ts title="queryKey 的组织方式"
// 推荐：扁平、可预测
const userKeys = {
  all: ["users"] as const,
  list: (filters: Filters) => ["users", "list", filters],
  detail: (id: number) => ["users", "detail", id],
};

useQuery({ queryKey: userKeys.detail(42), queryFn: ... });
```

## 乐观更新

```tsx title="先改界面，失败再回滚"
import { useMutation, useQueryClient } from "@tanstack/react-query";

function TodoItem({ todo }: { todo: Todo }) {
  const qc = useQueryClient();

  const toggle = useMutation({
    mutationFn: () =>
      patchJson(`/api/todos/${todo.id}`, { done: !todo.done }),

    onMutate: async () => {
      await qc.cancelQueries({ queryKey: ["todos"] });
      const prev = qc.getQueryData<Todo[]>(["todos"]);

      qc.setQueryData<Todo[]>(["todos"], (old) =>
        old?.map((t) =>
          t.id === todo.id ? { ...t, done: !t.done } : t
        )
      );
      return { prev };
    },

    onError: (_err, _vars, ctx) => {
      qc.setQueryData(["todos"], ctx?.prev);
    },

    onSettled: () => {
      qc.invalidateQueries({ queryKey: ["todos"] });
    },
  });

  return (
    <input
      type="checkbox"
      checked={todo.done}
      onChange={() => toggle.mutate()}
    />
  );
}
```

::: tip React 19 也可以用 `useOptimistic`
不用请求库时，`useOptimistic` 能表达同样的意图：先把界面上要显示的值改掉，等真实的 action 结束再以服务端结果为准。两者并不冲突，选成本更低的一个。
:::

## SWR 与 TanStack Query 的选择

| 对比 | TanStack Query | SWR |
| --- | --- | --- |
| 生态与功能 | 最全（分页、乐观更新、devtools） | 精简，够用 |
| 学习成本 | 稍高 | 低 |
| 体积 | 更大 | 更小 |
| 适用 | 中大型项目、复杂缓存 | 小型项目、简单读取 |

```jsx title="SWR 的最小用法"
import useSWR from "swr";

const fetcher = (url) => fetch(url).then((r) => r.json());

function Profile() {
  const { data, error, isLoading } = useSWR("/api/me", fetcher);
  if (isLoading) return <Spinner />;
  if (error) return <ErrorBox error={error} />;
  return <p>{data.name}</p>;
}
```

## 全局状态库

服务端状态交给请求库之后，剩下的客户端状态通常不多：登录信息、主题、侧边栏开合、多步表单草稿。

```ts title="zustand：最小可用的全局状态"
import { create } from "zustand";

interface CartState {
  items: { id: number; qty: number }[];
  add: (id: number) => void;
  clear: () => void;
}

export const useCart = create<CartState>((set) => ({
  items: [],
  add: (id) =>
    set((s) => {
      const hit = s.items.find((i) => i.id === id);
      if (hit) {
        return {
          items: s.items.map((i) =>
            i.id === id ? { ...i, qty: i.qty + 1 } : i
          ),
        };
      }
      return { items: [...s.items, { id, qty: 1 }] };
    }),
  clear: () => set({ items: [] }),
}));
```

```jsx title="组件里按需订阅"
function CartBadge() {
  const count = useCart((s) => s.items.length);
  return <span>{count}</span>;
}

function AddButton({ id }: { id: number }) {
  const add = useCart((s) => s.add);
  return <button onClick={() => add(id)}>加入购物车</button>;
}
```

| 方案 | 模型 | 适合 |
| --- | --- | --- |
| `useState` + 状态提升 | 组件树内传递 | 两三层以内 |
| Context | 跨层级传值 | 低频变化（主题、用户） |
| Zustand | 外部 store + 选择器订阅 | 大部分应用状态的默认选择 |
| Redux Toolkit | 单向数据流 + 中间件 | 大型团队、需要时间旅行调试 |
| Jotai / Recoil | 原子化状态 | 大量细粒度独立状态 |

::: warn Context 不是状态管理器
把频繁变化的数据（输入框、拖拽位置）放进 Context，会让所有消费者一起重渲染。低频且全局的数据适合 Context；高频数据用选择器订阅的库。
:::

## 选型决策

```text title="按顺序问四个问题"
1. 这些数据来自服务端吗？ ── 是 → TanStack Query / SWR
2. 只在两三层组件内用吗？ ── 是 → useState + 状态提升
3. 是低频全局配置吗？   ── 是 → Context
4. 其余应用状态         ── Zustand（或团队已有的状态库）
```

::: note 不要同时用两套状态管理
同一个数据既放 Redux 又放 Query 缓存，就会出现「哪边是真的」的问题。定一条规则：**服务端数据只由请求库持有**，全局 store 只放客户端状态。
:::

## 小结

- 先分清服务端状态与客户端状态，前者交给请求库，后者才考虑状态管理。
- 手写 `fetch` 要自己处理缓存、重试、去重、竞态，成本随页面数量线性上升。
- TanStack Query 的 `queryKey` 是缓存主键，参数必须稳定地进 key。
- 改数据用 `useMutation`，成功后在 `onSuccess` / `onSettled` 里让相关缓存失效。
- 乐观更新用 `onMutate` 保存旧值，`onError` 里回滚，`onSettled` 里重新拉取。
- SWR 更轻，TanStack Query 功能更全，按项目复杂度选。
- 客户端状态优先 Zustand 或 `useState`，大型团队再考虑 Redux Toolkit。
- Context 只放低频全局数据，高频数据用选择器订阅避免全量重渲染。
