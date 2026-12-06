React 的 TS 写法有一套固定套路：Props 怎么声明、children 怎么标、事件对象怎么接、`useRef` 怎么给初值。这些写对了，剩下的类型问题基本都能自己解决。

## 组件与 Props

```tsx title="interface 声明 Props"
interface ButtonProps {
  label: string;
  variant?: "primary" | "ghost";
  disabled?: boolean;
  onClick?: () => void;
}

export function Button({
  label,
  variant = "primary",
  disabled,
  onClick,
}: ButtonProps) {
  return (
    <button
      className={`btn btn-${variant}`}
      disabled={disabled}
      onClick={onClick}
    >
      {label}
    </button>
  );
}
```

```tsx title="type 与 interface 都能用"
type CardProps = {
  title: string;
  children: React.ReactNode;
};

// 需要扩展原生属性时用 interface + extends
interface InputProps
  extends React.InputHTMLAttributes<HTMLInputElement> {
  label: string;
}
```

| 写法 | 适合 |
| --- | --- |
| `interface` | 需要扩展、声明合并 |
| `type` | 联合、交叉、映射类型 |
| `React.ComponentProps<"input">` | 直接取原生元素属性 |
| `React.HTMLAttributes<T>` | 通用 HTML 属性 |

::: note 不写 `React.FC`
`React.FC` 会给组件加上隐式的 `children`（React 17 之前），还有泛型推断上的限制。直接给参数标类型更清晰，也更符合现在的社区习惯。
:::

## children 与组合

```tsx title="子节点类型"
type Props = {
  children: React.ReactNode;        // 任意可渲染内容
  fallback?: React.ReactElement;    // 只接受单个元素
  render?: () => React.ReactNode;   // 函数式渲染
};

export function Panel({ children, fallback, render }: Props) {
  if (fallback) return fallback;
  return <section>{render ? render() : children}</section>;
}
```

```tsx title="复合组件的类型"
interface TabsProps {
  value: string;
  children: React.ReactNode;
}

function TabsRoot({ value, children }: TabsProps) {
  return <div data-value={value}>{children}</div>;
}

function Tab({ children }: { children: React.ReactNode }) {
  return <button>{children}</button>;
}

export const Tabs = Object.assign(TabsRoot, { Tab });
```

## 事件类型

```tsx title="常见事件对象"
function Form() {
  function onChange(e: React.ChangeEvent<HTMLInputElement>) {
    console.log(e.target.value);
  }

  function onSubmit(e: React.FormEvent<HTMLFormElement>) {
    e.preventDefault();
  }

  function onKey(e: React.KeyboardEvent<HTMLInputElement>) {
    if (e.key === "Enter") submit();
  }

  function onClick(e: React.MouseEvent<HTMLButtonElement>) {
    console.log(e.currentTarget.value);
  }

  return (
    <form onSubmit={onSubmit}>
      <input onChange={onChange} onKeyDown={onKey} />
      <button onClick={onClick}>提交</button>
    </form>
  );
}
```

| 类型 | 用在 |
| --- | --- |
| `React.ChangeEvent<T>` | 输入框、选择器 |
| `React.FormEvent<T>` | 表单提交 |
| `React.MouseEvent<T>` | 点击、悬停 |
| `React.KeyboardEvent<T>` | 键盘 |
| `React.FocusEvent<T>` | 聚焦失焦 |

::: warn `e.target` 与 `e.currentTarget` 的类型不同
`currentTarget` 是绑定了处理函数的那个元素，类型准确；`target` 是实际触发事件的元素，可能是一个子元素，类型更宽。拿值一般用 `currentTarget`。
:::

## State 与 Ref

```tsx title="标注规则"
// 有初始值时自动推断
const [count, setCount] = useState(0);

// 初始为 null 或空数组时显式标注
const [user, setUser] = useState<User | null>(null);
const [rows, setRows] = useState<Row[]>([]);

// 延迟初始化函数
const [state, setState] = useState<Filters>(() => readFromUrl());

// useRef：DOM 引用要允许 null
const inputRef = useRef<HTMLInputElement>(null);

// useRef：存任意可变值，用 current 的类型
const timerRef = useRef<number | null>(null);
```

::: tip `useRef<T>(null)` 与 `useRef<T | null>(null)`
两者的区别在于 `ref.current` 是否可能为 `null`。给 DOM 用必须带 `null` 联合类型，否则挂载前的读取会被标成错误。想存一个确定有值的对象（如定时器 id 包装）就用 `useRef<number>(0)`。
:::

## 泛型组件

```tsx title="列表组件支持任意类型"
type ListProps<T> = {
  items: T[];
  renderItem: (item: T) => React.ReactNode;
  keyOf: (item: T) => string | number;
};

export function List<T>({ items, renderItem, keyOf }: ListProps<T>) {
  return (
    <ul>
      {items.map((item) => (
        <li key={keyOf(item)}>{renderItem(item)}</li>
      ))}
    </ul>
  );
}
```

```tsx title="使用时自动推断"
interface Order {
  id: string;
  amount: number;
}

<List
  items={orders}
  keyOf={(o) => o.id}
  renderItem={(o) => o.amount.toFixed(2)}
/>
```

## Context 类型

```tsx title="带默认值的 Context（不推荐默认值）"
interface AuthValue {
  user: User | null;
  login: (name: string) => Promise<void>;
}

const AuthContext = createContext<AuthValue | null>(null);

export function useAuth(): AuthValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth 必须在 AuthProvider 内使用");
  return ctx;
}
```

```tsx title="Provider 与 children 类型"
export function AuthProvider({
  children,
}: {
  children: React.ReactNode;
}) {
  const [user, setUser] = useState<User | null>(null);

  const value = useMemo<AuthValue>(
    () => ({
      user,
      login: async (name) => setUser({ name }),
    }),
    [user]
  );

  return (
    <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
  );
}
```

::: warn Context 默认值 `null` 一定要在 Hook 里校验
`createContext(null)` 能让「忘记套 Provider」立刻报错，但调用方拿到的是 `null` 类型的宽类型。包一层 `useAuth` 并在里面抛错，类型与运行时都安全。
:::

## 类型工具

```tsx title="常用内置工具"
// 从组件取 Props 类型
function getName(props: React.ComponentProps<typeof UserCard>) {
  return props.user.name;
}

// 从函数取参数类型
type Handler = Parameters<typeof onClick>[0];

// 取返回值
type Result = Awaited<ReturnType<typeof fetchUser>>;

// 去掉某些属性
type ReadonlyUser = Omit<React.ComponentProps<typeof UserCard>, "onEdit">;
```

| 工具 | 用途 |
| --- | --- |
| `React.ComponentProps<typeof C>` | 取组件 Props |
| `React.ReactNode` | 任意可渲染内容 |
| `React.ReactElement` | 单个 JSX 元素 |
| `Partial<T>` / `Required<T>` | 可选 / 必填 |
| `Awaited<T>` | 解包 Promise 类型 |

## 常见报错与修法

| 报错 | 原因 | 修法 |
| --- | --- | --- |
| `Object is possibly 'null'` | 引用可能为空 | 可选链、判空、给初值 |
| `Type 'string' is not assignable to ...` | 联合类型写宽了 | 用字面量联合或 `as const` |
| `Property 'x' does not exist` | 类型推断失败 | 显式传类型参数 |
| `JSX element type does not have any construct` | 返回值类型不对 | 返回元素或 `null` |
| `Cannot find module '@/x'` | 路径别名未配 | tsconfig 的 `paths` |

::: danger 尽量不用 `as any`
遇到类型不通就 `as any`，等于关掉了这一整条链路的检查，错误会跑到运行时。优先用类型守卫、泛型约束、`unknown` + 收窄。
:::

## 小结

- Props 用 `interface` 或 `type` 声明，扩展原生属性时 `extends React.InputHTMLAttributes<T>`。
- `children` 用 `React.ReactNode`，只接受单个元素用 `React.ReactElement`。
- 事件对象用 `React.ChangeEvent<T>` 这类带元素的泛型，取值优先 `currentTarget`。
- `useState` 初始为 `null` 或空数组时要显式标注类型。
- DOM 的 `useRef` 要带元素类型与 `null`。
- 列表类组件写成泛型组件，调用方自动推断元素类型。
- Context 默认 `null` 并在自定义 Hook 里抛错，运行时与类型都安全。
- 不用 `React.FC`，也别用 `as any` 绕过检查。
