同一个功能，两个人写出来的 React 代码结构可能完全不同：一个人拆出十二个小组件，另一个人写在一个文件里。哪种对？取决于项目规模与团队约定。这一章讲实战中反复验证过的模式。

## 目录与拆分

```text title="按职责分层"
src/
├── components/          # 通用组件（无业务含义）
│   ├── ui/              # 最基础：按钮、输入框、弹窗
│   └── layout/          # 布局：Header、Sidebar
├── features/            # 按业务域组织
│   └── orders/
│       ├── api.ts       # 该域的请求
│       ├── hooks.ts     # 该域的 Hook
│       ├── OrderList.tsx
│       └── OrderForm.tsx
├── hooks/               # 跨域复用的 Hook
├── stores/              # 全局状态
├── lib/                 # 工具函数
└── App.tsx
```

| 组织方式 | 适合 | 问题 |
| --- | --- | --- |
| 按类型（components/hooks/utils） | 小项目 | 大项目里找不到同一个功能的代码 |
| 按业务域（features/orders） | 中大型 | 需要提前划分领域 |
| 混合（feature + 通用分层） | 多数项目 | 约定要写清楚 |

::: tip 先按类型起步，超过 30 个组件再按域拆
过早按域拆分，会在领域还没想清楚时造成频繁搬迁。等出现「改一个功能要开四个目录」时再拆，成本最低。
:::

## 容器与展示分离

```tsx title="展示组件：只接收数据与回调"
interface OrderCardProps {
  order: Order;
  onCancel: (id: string) => void;
  cancelling: boolean;
}

export function OrderCard({ order, onCancel, cancelling }: OrderCardProps) {
  return (
    <div className="card">
      <h3>订单 {order.id}</h3>
      <p>金额 {order.amount}</p>
      <button
        disabled={cancelling}
        onClick={() => onCancel(order.id)}
      >
        取消订单
      </button>
    </div>
  );
}
```

```tsx title="容器组件：负责数据与副作用"
export function OrderListContainer() {
  const { data = [], isPending } = useQuery({
    queryKey: ["orders"],
    queryFn: fetchOrders,
  });

  const cancel = useMutation({
    mutationFn: cancelOrder,
    onSuccess: () => qc.invalidateQueries({ queryKey: ["orders"] }),
  });

  if (isPending) return <Skeleton />;

  return (
    <div>
      {data.map((o) => (
        <OrderCard
          key={o.id}
          order={o}
          onCancel={(id) => cancel.mutate(id)}
          cancelling={cancel.isPending}
        />
      ))}
    </div>
  );
}
```

::: note 展示组件容易测，容器组件难以测
展示组件是纯函数式的：给定 props 就一定有固定输出，测试时不需要 mock 任何东西。把数据逻辑集中在容器里，测试成本会集中在少数几个地方。
:::

## 组合优于配置

```tsx title="用 children 代替一堆布尔开关"
// ❌ 开关越加越多
<Modal title="编辑" hasCancelButton hasFooterDivider />

// ✅ 内容由调用方决定
<Modal title="编辑">
  <Modal.Body>
    <UserForm />
  </Modal.Body>
  <Modal.Footer>
    <Button variant="ghost">取消</Button>
    <Button>保存</Button>
  </Modal.Footer>
</Modal>
```

```tsx title="复合组件的实现"
interface ModalProps {
  title: string;
  children: React.ReactNode;
}

function ModalRoot({ title, children }: ModalProps) {
  return (
    <div role="dialog" aria-label={title}>
      <header>{title}</header>
      {children}
    </div>
  );
}

function Body({ children }: { children: React.ReactNode }) {
  return <div className="modal-body">{children}</div>;
}

function Footer({ children }: { children: React.ReactNode }) {
  return <div className="modal-footer">{children}</div>;
}

export const Modal = Object.assign(ModalRoot, { Body, Footer });
```

## 弹窗的两种写法

```tsx title="声明式：由父组件用 state 控制"
function OrderPage() {
  const [open, setOpen] = useState(false);

  return (
    <>
      <button onClick={() => setOpen(true)}>新建订单</button>
      <Modal open={open} onClose={() => setOpen(false)}>
        <OrderForm onDone={() => setOpen(false)} />
      </Modal>
    </>
  );
}
```

```tsx title="命令式：需要从任意位置唤起"
// hooks/useConfirm.tsx
export function useConfirm() {
  const [config, setConfig] = useState<ConfirmConfig | null>(null);

  const confirm = useCallback((cfg: ConfirmConfig) => {
    setConfig(cfg);
  }, []);

  const element = config ? (
    <ConfirmDialog
      {...config}
      onClose={() => setConfig(null)}
    />
  ) : null;

  return { confirm, element };
}

// 使用
function DeleteButton() {
  const { confirm, element } = useConfirm();

  return (
    <>
      <button onClick={() => confirm({ title: "确认删除？" })}>
        删除
      </button>
      {element}
    </>
  );
}
```

| 写法 | 适合 |
| --- | --- |
| `open` + `onClose` 受控 | 弹窗与页面状态强相关 |
| 命令式 `useConfirm` | 二次确认、全局提示 |
| Portal + 全局 store | 跨模块统一管理 |

::: warn 命令式弹窗要清理状态
`setConfig(null)` 没做，关闭后组件仍挂在树上，下次打开会看到上一次的内容。弹窗的状态必须跟着关闭一起重置。
:::

## 错误边界

```tsx title="类组件实现错误边界"
import { Component, type ReactNode } from "react";

interface Props {
  fallback: ReactNode;
  children: ReactNode;
}

interface State {
  hasError: boolean;
}

export class ErrorBoundary extends Component<Props, State> {
  state: State = { hasError: false };

  static getDerivedStateFromError(): State {
    return { hasError: true };
  }

  componentDidCatch(error: Error, info: React.ErrorInfo) {
    reportError(error, info.componentStack);
  }

  render() {
    if (this.state.hasError) return this.props.fallback;
    return this.props.children;
  }
}
```

```tsx title="按区域包裹"
<ErrorBoundary fallback={<p>侧边栏加载失败</p>}>
  <Sidebar />
</ErrorBoundary>
```

::: danger 错误边界抓不到什么
事件处理函数里的异常、异步回调（`setTimeout`、Promise）、服务端渲染的错误都不在捕获范围内。全局兜底要配合 `window.onerror` 与 `unhandledrejection`。
:::

## 权限控制

```tsx title="组件级权限"
export function Can({
  role,
  children,
}: {
  role: string;
  children: React.ReactNode;
}) {
  const user = useUser();
  return user?.roles.includes(role) ? <>{children}</> : null;
}

<Can role="admin">
  <DeleteButton />
</Can>
```

```tsx title="路由级权限"
function RequireAuth({ children }: { children: React.ReactNode }) {
  const user = useUser();
  const location = useLocation();

  if (!user) {
    return <Navigate to={`/login?redirect=${location.pathname}`} replace />;
  }
  return <>{children}</>;
}
```

::: warn 前端权限只是体验层
`<Can>` 与 `RequireAuth` 只决定「界面显不显示」，接口仍然能被直接调用。真正的权限必须在服务端每个接口上校验。
:::

## 全局错误与监控

```tsx title="统一上报"
useEffect(() => {
  function onError(e: ErrorEvent) {
    report({ type: "error", message: e.message, stack: e.error?.stack });
  }

  function onRejection(e: PromiseRejectionEvent) {
    report({ type: "rejection", reason: String(e.reason) });
  }

  window.addEventListener("error", onError);
  window.addEventListener("unhandledrejection", onRejection);

  return () => {
    window.removeEventListener("error", onError);
    window.removeEventListener("unhandledrejection", onRejection);
  };
}, []);
```

## 代码规范

| 约定 | 理由 |
| --- | --- |
| 组件文件名与组件名一致（PascalCase） | 便于查找 |
| 一个文件一个主组件 | 避免千行文件 |
| Hook 以 `use` 开头 | 规则可被 ESLint 识别 |
| Props 用 `interface` 且导出 | 便于复用与测试 |
| 事件回调命名 `onXxx` | 与 DOM 习惯一致 |
| 不在渲染中做副作用 | 严格模式会立刻暴露 |
| 条件渲染用提前返回 | 减少嵌套层级 |

```tsx title="提前返回减少嵌套"
function Profile({ user }: { user: User | null }) {
  if (!user) return <Empty />;
  if (user.banned) return <Banned />;

  return <ProfileCard user={user} />;
}
```

## 小结

- 小项目按类型分层，超过 30 个组件再按业务域拆分。
- 容器负责数据与副作用，展示组件只接收 props，测试成本低得多。
- 用 children 组合代替不断增加的布尔开关。
- 弹窗受控写法适合页面内状态，命令式适合任意位置唤起，注意关闭时重置。
- 错误边界必须用类组件，只捕获渲染期错误，事件与异步错误需要全局兜底。
- 前端权限只管界面，接口权限必须在服务端校验。
- 统一上报 `error` 与 `unhandledrejection`，并做去重限流。
- 代码规范的核心是「渲染不做副作用」和「提前返回减少嵌套」。
