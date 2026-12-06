一个列表页写得好好的，想加个「表格模式」切换，于是给列表组件加了个 `layout` 属性；接下来是 `showAvatar`、`showFooter`、`emptyText`、`headerAction`，两个月后这个组件的签名有十几个布尔属性，组合阅读成本比读 React 源码还高。另一种写法是把这些内容直接当子节点传进去，组件只负责「怎么摆」，不关心「摆什么」。这套思路叫组合，`props` 与 `children` 是它的全部原料。

## props 是只读的

props 是父组件递给子组件的参数，单向流动，从父到子。子组件读它、用它渲染，但不该改它。

```jsx title="Card.jsx"
function Card(props) {
  // 错误：直接修改入参
  // props.title = props.title ?? "未命名";

  // 正确：派生一个新变量
  const title = props.title ?? "未命名";
  return <h3>{title}</h3>;
}
```

为什么不能改：props 是父组件渲染时创建的对象，同一个对象可能还喂给别的子节点，也可能就是父组件状态里的一块数据。就地修改它，等于绕过 `setState` 直接篡改另一份数据，React 无从得知，界面和状态就对不上了。

::: warn 开发模式下 props 与 state 被冻结
React 在开发模式会给 props 和 state 对象调用 `Object.freeze`，修改会直接抛错；生产模式下不会抛错，但会静默造成数据不一致，更难排查。不要指望「线上跑得通」说明写法没问题。
:::

派生值一律新建：`const { title } = props`、`const label = title.trim()`、展开成新对象 `const merged = { ...defaults, ...props }`。

## 默认值与解构

在参数位置解构是最常用的写法，顺带把默认值写在同一行。

```jsx title="Button.jsx"
function Button({ variant = "primary", size = "md", children, ...rest }) {
  return (
    <button className={`btn btn-${variant} btn-${size}`} {...rest}>
      {children}
    </button>
  );
}
```

默认值只在属性为 `undefined` 时生效，传 `null` 不会触发。对象型默认值要小心：`items = []` 每次渲染都生成新数组，放进依赖数组会反复触发（第 09 章细讲），应提到模块级。

```jsx title="Defaults.jsx"
const NO_ITEMS = []; // 模块级常量，引用稳定

function List({ items = NO_ITEMS, onPick }) {
  return items.map((it) => (
    <li key={it.id} onClick={() => onPick(it)}>{it.text}</li>
  ));
}
```

`children` 也是 props 的一个键，可以直接解构；`...rest` 收集剩下所有属性，是透传原生属性的标准做法，下一节展开。

## 展开传参与属性透传

`{...obj}` 是把对象的可枚举属性摊成 JSX 属性。它适合两种情况：透传剩余属性，以及把一份配置整体转发。

```jsx title="Spread.jsx"
// 透传：把 className、onClick、aria-* 全部交给原生 input
function TextField({ label, ...inputProps }) {
  return (
    <label className="field">
      <span>{label}</span>
      <input {...inputProps} />
    </label>
  );
}
```

::: tip 事件合并要显式写
展开语法遇到同名属性是整体覆盖而不是合并。`{...props}` 之后写 `onClick={handler}`，调用方传进来的 `onClick` 就丢了。两个都要时，手动包一层：`onClick={(e) => { handler(e); props.onClick?.(e); }}`。
:::

| 写法 | 结果 | 适用 |
| --- | --- | --- |
| `<X {...props} />` | 原样透传 | 包装原生元素 |
| `<X {...props} className="a" />` | 强制覆盖 `className` | 语义化封装 |
| `<X className="a" {...props} />` | 调用方可覆盖默认值 | 默认样式可替换 |
| 手写合并函数 | 保留两侧 | 事件、style 合并 |

## children 到底是什么

`children` 是 props 里特殊的一个键，值是父组件标签中间写的内容。它可以是字符串、数字、单个元素、数组、`null`、甚至一个函数。

```jsx title="Children.jsx"
// 一段文字成为 children
<Panel>一段文字</Panel>

// 多个节点是数组
<Panel><h2>标题</h2><p>正文</p></Panel>

// 组件里直接渲染：React 会处理数组、null 与文本
function Panel({ title, children }) {
  return (
    <section className="panel">
      <header>{title}</header>
      <div className="panel-body">{children}</div>
    </section>
  );
}

// 需要统计或遍历子树时，用 Children 工具
const items = Children.toArray(children); // 滤掉 null、压平数组
```

`Children.toArray` 还会给每个元素补上带前缀的 key，所以此时拿索引当 key 也不会错位。这是少数允许索引 key 的场景。

## 组合优于配置

配置式 API 的问题在于：每多一种内容形态，就要多一个布尔属性和一段内部 `if`。组合式 API 把这些决定交给调用方，组件本身只需定义「容器」和「位置」。

```jsx title="ConfigVsComposition.jsx"
// 配置式：内容形态每增加一种，组件就膨一层
<Card title="标题" showIcon showFooter footerText="说明" actions="..." />

// 组合式：结构由调用方拼，Card 只负责外观
<Card>
  <Card.Header icon={<Icon name="doc" />}>标题</Card.Header>
  <Card.Body>正文内容</Card.Body>
  <Card.Footer>
    <Button>取消</Button>
    <Button variant="primary">确定</Button>
  </Card.Footer>
</Card>
```

组合式写法的代码量不一定更少，但边界清晰：`Card` 不关心里面放什么，只负责边框、间距、层级。新增内容形态时不用改 `Card`。

| 维度 | 配置式 | 组合式 |
| --- | --- | --- |
| 新增内容形态 | 改组件加属性 | 调用方直接拼 |
| 组件内部逻辑 | 多个条件分支 | 几乎为零 |
| 文档阅读量 | 属性表越来越长 | 一次看懂结构 |
| 适用 | 内容高度固定 | 内容开放、可变 |

## 复合组件的雏形

把「容器 + 若干子部件」挂在同一个命名空间下，就是复合组件。它和组合式一起用，调用方看到的是像 HTML 一样好读的结构。

```jsx title="Tabs.jsx"
import { createContext, useContext, useState } from "react";

const TabsCtx = createContext(null);

function Tabs({ defaultValue, children }) {
  const [active, setActive] = useState(defaultValue);
  return <TabsCtx value={{ active, setActive }}>{children}</TabsCtx>;
}

function Item({ value, children }) {
  const ctx = useContext(TabsCtx);
  return (
    <button
      role="tab"
      aria-selected={ctx.active === value}
      onClick={() => ctx.setActive(value)}
    >
      {children}
    </button>
  );
}

Tabs.Item = Item;
Tabs.Panel = Panel; // 实现同为 useContext + 条件渲染
export default Tabs;
```

```jsx title="App.jsx"
// 调用处是声明式的，结构一眼可读
<Tabs defaultValue="code">
  <Tabs.Item value="code">代码</Tabs.Item>
  <Tabs.Item value="preview">预览</Tabs.Item>
  <Tabs.Panel value="code">...</Tabs.Panel>
  <Tabs.Panel value="preview">...</Tabs.Panel>
</Tabs>
```

`Tabs.Panel` 与 `Tabs.Item` 结构相同，都是 `useContext` 之后按 `active` 决定是否渲染；它也不必是 `Tabs.Item` 的直接子节点。若要求结构严格相邻，可以改用 `Children.map` 给子节点注入属性，代价是配合更死。第 18 章会给出生产级的复合组件写法。
::: note 复合组件的隐式约定
`Tabs.Item` 必须在 `<Tabs>` 内部才能拿到 Context，脱离父组件就会报错。可以在 `Item` 里判断 `ctx` 是否为 `null` 并抛出清晰错误，而不是让它崩在一行看不懂的空指针上。
:::

## 插槽式具名 props

`children` 只有一个，但页面常常有好几个独立区域，比如左栏、主区、右栏。这时用具名 props 传 ReactNode，它就是「插槽」。

```jsx title="Layout.jsx"
function Layout({ sidebar, header, children }) {
  return (
    <div className="layout">
      <aside>{sidebar}</aside>
      <main>
        <header>{header}</header>
        {children}
      </main>
    </div>
  );
}
```

调用处可以写成 `<Layout sidebar={<Nav />} header={<SearchBar />}><Article /></Layout>`，一眼能看出每段内容去哪。插槽不需要任何新机制，因为 ReactNode 本身就能装元素、字符串、数组。

| 传内容方式 | 键名 | 适合 |
| --- | --- | --- |
| `children` | 固定 | 单一主内容区 |
| 具名 ReactNode prop | 自定义 | 多个固定区域 |
| 复合组件 | 结构 | 需要在兄弟节点间共享状态 |
| render prop | 函数 | 内容依赖父组件内部状态 |

## 函数作为 children

ReactNode 不限于元素，函数也可以当子节点。父组件调用它，并把关心的状态当作参数传进去，这种模式叫 render props。

```jsx title="MouseTracker.jsx"
function MouseTracker({ children }) {
  const [pos, setPos] = useState({ x: 0, y: 0 });
  const onMove = (e) => {
    const r = e.currentTarget.getBoundingClientRect();
    setPos({ x: e.clientX - r.left, y: e.clientY - r.top });
  };
  return (
    <div style={{ height: 200 }} onMouseMove={onMove}>
      {children(pos)}
    </div>
  );
}
```

用法是 `<MouseTracker>{({ x, y }) => <p>{x}, {y}</p>}</MouseTracker>`：子节点是个函数，由父组件调用并传入坐标。它的价值在于「逻辑复用 + 渲染自由」。这个思路后来演变成自定义 Hook：把状态和逻辑抽进 `useMouse()`，调用方在自己组件里渲染，少一层嵌套、也不污染组件树。现代代码里 render props 主要出现在「必须控制子树渲染时机」的场合，例如某些虚拟化列表或动画库。

::: ok render props 与 children 函数等价
`<X render={(v) => ...} />` 和 `<X>{(v) => ...}</X>` 是同一个模式，只是取值位置不同。用 `children` 传函数时要记得它不再是 ReactNode，渲染时写 `{children(value)}`。
:::

## Context 入门

props 一层层往下传，遇到「很多层以后才用得上」的数据，中间每一层都得做一次纯转发，这种代码被叫 prop drilling。Context 提供了一条绕过中间层的通道。

```jsx title="ThemeContext.jsx"
import { createContext, useContext, useState } from "react";

// 默认值只在「没有 Provider 包裹」时生效
const ThemeContext = createContext("light");

function App() {
  const [theme, setTheme] = useState("light");
  const toggle = () => {
    setTheme((t) => (t === "light" ? "dark" : "light"));
  };
  // React 19：直接把 Context 当组件用并传 value
  return (
    <ThemeContext value={theme}>
      <Toolbar onToggle={toggle} />
    </ThemeContext>
  );
}

function Toolbar() {
  const theme = useContext(ThemeContext);
  return <div className={`toolbar ${theme}`}>工具栏</div>;
}
```

React 19 之前必须包一层 `<ThemeContext.Provider value={...}>`，现在可以直接把 `<ThemeContext>` 当组件用并传 `value`。两种写法都能跑，旧写法在过渡期仍然支持。

默认值陷阱是高频问题：`createContext(null)` 之后，如果忘记包 Provider，`useContext` 拿到的是 `null`，组件不会报错，只会静默显示错误内容或直接崩在解构上。

```jsx title="NoProvider.jsx"
const UserCtx = createContext(null);

// 更稳妥：Hook 在上下文缺失时立刻抛出可读的错误
function useUser() {
  const ctx = useContext(UserCtx);
  // 否则下游会崩在 TypeError: Cannot read 'name' of null
  if (!ctx) throw new Error("useUser 必须在 <UserProvider> 内部使用");
  return ctx;
}

// 或者用 Symbol 当哨兵默认值，任何真实值都不会等于它
const MISSING = Symbol("missing");
const UserCtxSafe = createContext(MISSING);
```

何时不该用 Context：它是「跨层级共享」的工具，不是「状态管理」的工具。把组件私有的状态、单个子组件的回调统统塞进去，会让数据流变模糊，任何一处更新都可能触发所有消费组件重渲染，因为 Context 的 value 一换，所有 `useContext` 的组件都会失效。性能细节和拆分策略留给第 09 章。

| 场景 | 用什么 |
| --- | --- |
| 父传子，一层 | 普通 props |
| 父传到几层以后 | 逐层透传或 Context，视深度权衡 |
| 同一份数据多个不相邻区域用 | Context |
| 需要频繁更新的大对象 | Context + 拆分 value 或用状态库（第 10 章） |

## 高阶组件与 Render Props 的现代定位

高阶组件（HOC）是「吃一个组件、吐一个新组件」的函数，Render Props 是把渲染委托给函数。两者都是类组件时代的产物，核心目标在 Hooks 出现前后一致：横向复用逻辑。

```jsx title="withLoading.jsx"
// HOC：返回新组件，并向它注入 loading 属性
function withLoading(Component) {
  return function Wrapped(props) {
    if (props.loading) return <Spinner />;
    return <Component {...props} />;
  };
}

const UserListWithLoading = withLoading(UserList);
```

Hooks 不需要额外嵌套一层组件，也不会因为顺序调整而丢失身份，所以新代码里应优先用 Hook。但有两类场合仍然会遇到 HOC 与 Render Props：一是路由或鉴权库的「包裹式」API，二是维护旧代码。阅读时需要的知识是它们的基本形状，而不是再写新的。

::: tip HOC 的静态属性会丢
`withLoading(UserList)` 返回的是一个新组件，原组件上的 `displayName`、静态方法、`forwardRef` 转发都不会自动带过去。旧代码里常见手写的 `Wrapped.displayName = ...`，这是 HOC 的固有代价，也是它退出主流的原因之一。
:::

## 小结

- props 只读、单向流动，就地修改会绕过 React 的状态机制；开发模式下会被冻结并抛错。
- 默认值只在 `undefined` 时生效，对象型默认值应提成模块级常量，避免每次渲染产生新引用。
- `{...rest}` 是透传原生属性的标准做法，展开顺序决定覆盖方向；同名事件属性是整体覆盖而非合并。
- `children` 是特殊 props，可以是元素、数组、字符串或函数；`Children.toArray` 适合统计与压平。
- 配置式 API 每加一种内容形态就要多一个分支，组合式把结构交给调用方，组件只定义外形。
- 具名 ReactNode prop 就是插槽；函数作为 `children` 是 render props，现代实现更常改用自定义 Hook。
- Context 解决跨层传值，默认值是 `null` 时容易静默出错；它是共享工具，不该承载组件私有状态。
- HOC 与 Render Props 已被 Hooks 取代，但读旧代码仍需认识它们的基本形状。
