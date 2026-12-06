这一章用来查漏补缺：Hooks 速查、渲染模型、常用模式与版本对照。写代码时能直接对照。

## Hooks 速查

| Hook | 用途 | 何时用 |
| --- | --- | --- |
| `useState` | 组件状态 | 需要触发渲染的可变值 |
| `useReducer` | 复杂状态迁移 | 多个相关字段、下一个状态依赖旧状态 |
| `useRef` | 跨渲染保存值 / DOM 引用 | 不需要触发渲染 |
| `useEffect` | 副作用 | 与外部系统同步 |
| `useLayoutEffect` | 绘制前同步副作用 | 需要读取布局避免闪烁 |
| `useMemo` | 缓存计算 | 计算昂贵或作为依赖 |
| `useCallback` | 缓存函数 | 传给 memo 子组件或进依赖 |
| `useContext` | 读上下文 | 跨层级传值 |
| `useId` | 稳定唯一 id | 表单 label、SSR |
| `useTransition` | 标记低优先级更新 | 输入不卡顿 |
| `useDeferredValue` | 延迟某个值 | 搜索结果渲染慢 |
| `useSyncExternalStore` | 订阅外部 store | 接入第三方状态 |
| `useImperativeHandle` | 定制暴露给 ref 的接口 | 需要命令式方法 |
| `use` | 读取 Promise / Context | React 19，配合 Suspense |
| `useActionState` | 表单提交状态 | React 19 Action |
| `useOptimistic` | 乐观更新 | React 19 |

```jsx title="最常用的四件套"
function UserPanel({ id }: { id: string }) {
  const [open, setOpen] = useState(false);
  const btnRef = useRef(null);
  const { data } = useQuery({
    queryKey: ["user", id],
    queryFn: () => fetchUser(id),
  });
  const name = useMemo(() => data?.name ?? "未登录", [data]);

  useEffect(() => {
    console.log("user changed", id);
  }, [id]);

  return (
    <button ref={btnRef} onClick={() => setOpen(!open)}>
      {name}
    </button>
  );
}
```

::: warn 不要把 useEffect 当 watch 用
「数据变了就 setState」这类逻辑，能用渲染期计算替代的就别放 effect。effect 是「与外部系统同步」（请求、订阅、DOM 操作），不是万能胶水。
:::

## 渲染模型

| 问题 | 答案 |
| --- | --- |
| 什么时候渲染 | 自身 state 变化、父组件渲染、Context 变化 |
| 渲染做什么 | 执行组件函数，返回新的元素树 |
| 渲染后做什么 | 对比并提交到 DOM |
| 为什么可能渲染两次 | 严格模式开发期双调用 |
| 怎么减少渲染 | 状态下沉、memo、稳定引用、虚拟化 |

```jsx title="判定重渲染来源"
// 1. 自身状态
const [a, setA] = useState(0);

// 2. 父组件渲染（即使 props 没变）
<Child />                     // 父渲染，Child 就会渲染

// 3. Context 变化
const theme = useContext(ThemeCtx);
```

## 常见写法对照

```jsx title="条件渲染"
// 三元
{isLoading ? <Spinner /> : <List />}

// 短路（注意 0）
{count > 0 && <Badge n={count} />}

// 提前返回
if (!user) return <Login />;

// 变量
let content;
if (x) content = <A />; else content = <B />;
```

```jsx title="列表"
{todos.map((t) => (
  <TodoItem key={t.id} todo={t} />
))}

// 需要下标时
{rows.map((r, i) => (
  <Row key={r.id} index={i} />
))}
```

```jsx title="事件与传参"
<button onClick={() => del(id)}>删除</button>
<button onClick={(e) => handle(e, id)}>处理</button>
<form onSubmit={onSubmit}>
```

## 数据请求速查

```jsx title="TanStack Query"
const { data, isPending, isError, error } = useQuery({
  queryKey: ["orders", { page }],
  queryFn: () => fetchOrders({ page }),
  staleTime: 30_000,
});

const create = useMutation({
  mutationFn: postOrder,
  onSuccess: () => qc.invalidateQueries({ queryKey: ["orders"] }),
});
```

| 需求 | 做法 |
| --- | --- |
| 缓存 | `queryKey` + `staleTime` |
| 手动刷新 | `refetch()` / `invalidateQueries` |
| 分页 | 参数进 `queryKey` |
| 无限滚动 | `useInfiniteQuery` |
| 乐观更新 | `onMutate` + 回滚 |

## 状态管理选型

| 场景 | 方案 |
| --- | --- |
| 两三层内 | `useState` + 状态提升 |
| 低频全局（主题、用户） | Context |
| 应用状态（购物车、筛选） | Zustand |
| 大型团队、严格数据流 | Redux Toolkit |
| 大量细粒度状态 | Jotai |
| 服务端数据 | TanStack Query / SWR |

```js title="zustand 最小用法"
import { create } from "zustand";

export const useStore = create((set) => ({
  count: 0,
  inc: () => set((s) => ({ count: s.count + 1 })),
}));

// 组件里按需订阅
const count = useStore((s) => s.count);
```

## 性能优化清单

```text title="按优先级"
1. 先测量：DevTools Profiler，找出渲染次数与耗时的热点
2. 减少渲染次数：
   - 状态下沉到真正需要它的组件
   - children 作为 props 阻断重渲染
   - React.memo 包住昂贵且 props 稳定的组件
3. 减少单次渲染成本：
   - 长列表虚拟化
   - 大计算用 useMemo
4. 减少首屏体积：
   - 路由级 lazy + Suspense
   - 按需引入 UI 库
5. 输入不卡：
   - useDeferredValue / useTransition
```

::: note React Compiler 改变了「要不要手写 memo」
2025 年起编译器稳定，能在编译期自动做 memo 化，手写 `useMemo`/`useCallback` 的收益大幅下降。但编译器依赖「组件是纯函数」这个前提，违反规则的代码不会得到优化。
:::

## React 18 到 19 的变化

| 方面 | React 18 | React 19 |
| --- | --- | --- |
| 表单提交 | 手动管理 pending | `action` + `useActionState` |
| 乐观更新 | 手写回滚 | `useOptimistic` |
| 读取 Promise | 需 `useEffect` | `use()` |
| ref 传递 | `forwardRef` | ref 直接作为 prop |
| 文档元数据 | react-helmet 等 | 组件内 `<title>` `<meta>` |
| Context 写法 | `<Ctx.Provider>` | `<Ctx>` |
| 服务端 | Server Components 实验 | 官方支持 |
| 优化 | 手写 memo | React Compiler |

## 一页速记

```text title="容易忘的点"
每次渲染都是快照             闭包里的值属于那次渲染
state 必须不可变更新         原地改不触发渲染
列表 key 用 id               索引 key 会串位
依赖数组里的新对象           导致 effect 无限重跑
条件调用 Hook                顺序错乱直接报错
渲染函数必须纯粹             不能 setState / 发请求 / 改 DOM
{count && <X/>} 渲染 0       改成 count > 0
受控输入不能 undefined       用 ?? "" 兜底
Context value 内联对象       所有消费者一起重渲染
卸载前标记 ignore            防过期响应覆盖
```

::: key 学 React 的终点
不是背完 Hooks，而是能预测三件事：**这次更新会不会重新渲染**、**渲染函数里拿到的是哪个时刻的值**、**一次交互会连带渲染多少组件**。分别对应第 5、6、9 章。
:::

## 小结

- Hooks 的核心是 `useState`/`useEffect`/`useRef`/`useMemo` 四个，其余按需。
- 渲染由三件事触发：自身状态、父组件渲染、Context 变化。
- 条件渲染优先提前返回，短路写法要防 `0`。
- 服务端数据用请求库，客户端状态用 `useState` 或 Zustand。
- 性能优化先测量，再减少渲染次数，最后才考虑单次成本。
- React Compiler 降低手写 memo 的必要性，但仍要求组件是纯函数。
- React 19 的重头是 Actions、`use`、RSC 与 ref 直传。
- 判断行为看三件事：会不会重渲染、拿到哪个快照、连带渲染多少组件。
