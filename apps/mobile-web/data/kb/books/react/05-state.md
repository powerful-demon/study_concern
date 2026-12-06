写一个计数器，点击按钮三次，页面上始终显示 1。控制台也试过：在 `onClick` 里加 `console.log(count)`，打印出来的三次都是 0。于是开始怀疑 React 的更新失灵，或者按钮被点击了多次却被去重。这两个猜测都不对——按钮确实被点了三次，`count + 1` 也确实算出了 1，只是三次都基于同一份旧数据，写回了同一个新值。搞不清这一点，之后写的每一个列表、每一个表单都会间歇性地「少更新一次」。

## 渲染是纯函数，状态是快照

React 每次渲染，都是调用一次组件函数：给定相同的 `props` 与 `state`，就应当返回相同的 JSX。这就是「纯函数」的含义，也是理解一切状态谜题的前提。

渲染期间声明在函数体里的变量，是这次渲染的局部变量。它的生命周期只到这次渲染结束，下一次渲染会重新执行整个函数体，得到一批全新的局部变量。React 用一次渲染时看到的状态值去生成界面，那个值在这次渲染里就是**常量**，不会因为之后 `setCount` 被调用而改变。

```jsx title="Snapshot.jsx"
function Counter() {
  const [count, setCount] = useState(0);

  const handleClick = () => {
    console.log("点击时看到的 count =", count); // 每次都是 0
    setCount(count + 1);
  };

  console.log("渲染时 count =", count);
  return <button onClick={handleClick}>点了 {count} 次</button>;
}
```

点击三次的真实顺序是：第一次点击时 `handleClick` 是渲染 1 创建的闭包，它看到 `count = 0`，算出 1；React 用它重新渲染，于是第二次渲染里 `count` 是 1，新的 `handleClick` 看到 1，算出 2；然后再渲染一次。

为什么第一次点击后 `console.log` 打印的仍然是 0？因为 `handleClick` 里读的 `count` 来自它被创建时的那次渲染，后续渲染不会修改这个闭包变量。**事件处理函数捕获的是它所在那次渲染的快照**。

::: key 一句话心智模型
状态不是「一个随时读写的变量」，而是「本次渲染的一份快照」。`setState` 不修改快照，它只是请求 React 用新的快照再渲染一次。
:::

## 惰性初始化

`useState` 可以接收一个初始值，也可以接收一个函数。区别在于计算成本。

```jsx title="LazyInit.jsx"
// 每次渲染都会求值这个表达式，结果只被用来做初始状态
const [settings, setSettings] = useState(readFromStorage());

// 惰性初始化：把计算放进函数，只在首次挂载时执行一次
const [settings2, setSettings2] = useState(() => readFromStorage());

// 常见：从 localStorage 恢复、大数组初始化、复杂默认对象
const [rows] = useState(() => buildRows(10000));
```

第一种写法的问题在于，`readFromStorage()` 在每次渲染时都被调用一次，返回值再被 React 丢掉（只有第一次有用）。第二种把计算放进函数里，React 只在初次挂载时调用。判断标准很简单：初始化逻辑要么昂贵、要么有副作用（读存储、生成随机值），就用函数形式。

::: warn 不要用惰性初始化做副作用
`useState(() => localStorage.setItem(...))` 这种写法看似只执行一次，实际上违反了渲染的纯函数约定：在 React 18+ 严格模式下，初始化函数在开发环境会被调用两次以帮助发现副作用。要写存储请放进 effect 或事件处理函数。
:::

## 为什么 count++ 无效

```jsx title="WhyNot.jsx"
const [count, setCount] = useState(0);

// ① 直接改：React 完全不知道，也不会重渲染
count++;

// ② 改了但没通知：同样不重渲染（state 快照是只读的）
const next = count;
next++;

// ③ 正确：通知 React 用新值重渲染
setCount(count + 1);
```

原因有两层。第一层是 React 不监听变量，它只监听 `setState` 调用，没有调用就没有重新渲染。第二层是即便渲染了，`count` 也会在组件函数重新执行时被重新赋值，上次的 `count++` 结果根本不存在。

同样的道理，`setCount(count + 1)` 在同一个事件里连写三次，最终只会加 1。因为三次都用同一个快照里的 `count`，都算出同一个新值。

## 批量更新与函数式更新

React 会把同一个事件里的多次 `setState` 合并成一次渲染，这个行为叫批量更新。得益于它，连续调用不会造成多余渲染，但也意味着「后一次计算基于前一次结果」不能靠直接传值实现，而要传函数。

```jsx title="Functional.jsx"
const [count, setCount] = useState(0); // 当前快照 count === 0

// 错误：三次都基于 0，结果是 1
setCount(count + 1);
setCount(count + 1);
setCount(count + 1);

// 正确：每次基于最新的待定值，结果是 3
setCount((c) => c + 1);
setCount((c) => c + 1);
setCount((c) => c + 1);
```

传函数时，React 把「上一次更新后的值」作为参数传入，逐条执行。这也解释了为什么**在 React 19 的自动批处理下，任何更新函数都能拿到正确的累积结果**：即便是异步回调、定时器、`await` 之后，只要有多次更新，都应该使用函数式写法。

```jsx title="AsyncUpdate.jsx"
async function save() {
  setBusy(true);
  await api.save(form);
  // 这里读到的 busy 仍是 false，但函数式更新不依赖它
  setBusy(false);
  setCount((c) => c + 1);
}
```

何时该用函数式写法？只要新值依赖旧值，就用函数式更新，典型场景是计数器、切换、追加列表、累加错误数量。「新值由事件参数决定」时（如 `setName(e.target.value)`），传值即可。

| 写法 | 基于什么计算 | 连续调用结果 |
| --- | --- | --- |
| `setCount(count + 1)` | 本次渲染的快照 | 只加 1 |
| `setCount((c) => c + 1)` | 待定队列里最新值 | 加 N |
| `setCount(0)` | 与旧值无关 | 直接为 0 |
| `setUser({ ...user, name })` | 快照里的对象 | 多次会互相覆盖 |

## 状态不可变地更新

React 判断「状态是否变化」用的是 `Object.is` 比较引用，不是深度比较。所以只要改的是同一份对象、数组，即便内容变了，引用没变，React 也认为没有变化，不会重新渲染。正确做法是每次都创建一个新对象或新数组。

```jsx title="ImmutableArray.jsx"
const [items, setItems] = useState([]);

// 增：追加与插入到指定位置
setItems([...items, newItem]);
setItems([...items.slice(0, i), newItem, ...items.slice(i)]);

// 删
setItems(items.filter((it) => it.id !== id));

// 改某一项
setItems(items.map((it) => (it.id === id ? { ...it, done: true } : it)));

// 排序（先复制，别对原数组 mutate）
setItems([...items].sort((a, b) => a.order - b.order));
```

`push`、`splice`、`sort` 都会就地修改数组并返回它本身。凡是「返回同一个引用」的方法，都不能用在状态更新里，可以直接对照下表。

| 操作 | 可以 | 不可以 |
| --- | --- | --- |
| 追加 | `[...arr, x]`、`concat` | `arr.push(x)` |
| 删除 | `filter`、`toSpliced` | `splice` |
| 修改 | `map` 返回新对象 | `arr[i].done = true` |
| 排序 | `toSorted`、`[...arr].sort` | `arr.sort()` |
| 对象改字段 | `{ ...obj, k: v }` | `obj.k = v` |

```jsx title="ImmutableObject.jsx"
const [user, setUser] = useState({ name: "Ada" });

// 浅层修改
setUser({ ...user, name: "Grace" });

// 嵌套修改：每一层都要新建，漏掉一层就是原地修改
const [doc, setDoc] = useState({ meta: { views: 0 } });
setDoc({ ...doc, meta: { ...doc.meta, views: doc.meta.views + 1 } });

// 或使用 useImmer，写法接近直接修改，但产出新对象
import { useImmer } from "use-immer";
const [draft, setDraft] = useImmer({ items: [] });
setDraft((d) => {
  d.items.push({ id: 1 });
});
```

`useImmer` 底层是 Proxy，把「看起来在修改」的写法翻译成不可变更新，适合层级深、更新逻辑复杂的对象。代价是新依赖（约 4KB）、调试时对象是 Proxy、以及可能被误用在渲染期间。简单结构仍是手写展开更透明。

::: danger 原地修改不会触发渲染
`items.push(x); setItems(items);` 看起来更新了，实际上引用没变，React 认为状态相等，直接跳过渲染。这类 bug 在开发时最容易表现为「第一次有效、第二次没反应」。
:::

## 状态提升与单一数据源

当两个组件需要读写同一份数据时，把状态放到它们最近的共同父组件里，通过 props 下发、通过回调上报。这就是状态提升，也是「单一数据源」的落地方式。

```jsx title="LiftState.jsx"
function App() {
  const [value, setValue] = useState("");
  return (
    <>
      <Input value={value} onChange={setValue} />
      <Preview value={value} />
    </>
  );
}
```

`Input` 只负责把输入写回父组件，`Preview` 只负责展示，两者读的是同一份状态。

状态提升的收益是数据只有一个来源，任何修改都经过同一个 `setValue`，预览与输入永远一致。代价是父组件每次变化都重新渲染，以及 props 逐层传递。如果提升后层级太深，考虑 Context（第 04 章提过）或状态管理器（第 10 章），但不要为了省一层 props 提前上状态库。

## 不要存能算出来的值

推导值（derived state）应当现场计算，而不是另外存一份。存两份必然要同步，同步必然有遗漏。

```jsx title="Derived.jsx"
const [items, setItems] = useState([]);
const [selectedId, setSelectedId] = useState(null);

// 不要：每次增删都要记得同步总数，迟早漏一次
// const [count, setCount] = useState(0);

// 渲染时算：这几个值永远和 items 一致
const count = items.length;
const done = items.filter((it) => it.done).length;
const isSelected = (id) => id === selectedId;
```

什么时候确实需要一份 state？只有当这个值**不从现有数据推导**，而是独立来源时。比如选中行的 id 是用户点击的结果，会独立变化，所以它是 state；而「这一行是否选中」可以由 `selectedId === row.id` 算出来，它就不该是 state。列表长度、通过数量、过滤后的列表同理，全部现场算；从接口拉回的数据是外部来源，也只能是 state。

需要避免的反模式：用 `useEffect` 监听一个 state，把它拷贝进另一个 state。这既多一次渲染，又可能短暂不同步。正确写法是 `const fullName = \`${first} ${last}\`;`，在渲染期间直接算。

## useRef 与 state 的区别

`useRef` 返回一个可变的 `.current` 对象，读写它不会触发渲染，但它在组件的整个生命周期内保持同一个引用。

```jsx title="RefVsState.jsx"
const [count, setCount] = useState(0);
const countRef = useRef(0);

const onClick = () => {
  countRef.current += 1; // 不渲染，值已变
  setCount((c) => c + 1); // 渲染，界面更新
};
```

两者本质区别：

| 维度 | `useState` | `useRef` |
| --- | --- | --- |
| 修改是否触发渲染 | 是 | 否 |
| 跨渲染是否保持 | 是，以快照形式 | 是，同一个对象 |
| 渲染中读到的是 | 本次快照 | 最新值 |
| 适合存 | 要显示在界面上的数据 | 定时器 id、DOM 节点、计数、最新回调 |
| 修改时机要求 | 事件处理 / effect | 任意时机（渲染期间需谨慎） |

`useRef` 的典型用途：保存定时器句柄、保存上一次的值、保存不需要界面展示的标记。它的好处是修改不触发渲染，页面数字不会因为 `countRef.current` 变化而更新；这是设计使然。若需要两者同步展示，用 state 存界面值，用 ref 存一份最新的镜像给异步逻辑读，这种组合在 06 章的「读最新值」技巧里会用到。定时器与取消请求的完整写法见第 07 章。

## 合并还是拆分状态

新手常把一切塞进一个大对象：`{ user, loading, error, page, filter }`。这样写的问题不是「大」，而是一部分变化会牵动所有消费它的组件，且每次都要展开整个对象。

原则：**一起变的放一起，不一起变的拆开**。

```jsx title="SplitState.jsx"
// 一起变化：请求状态天然是一组
const [request, setRequest] = useState({
  loading: false,
  error: null,
  data: null,
});

// 拆开：页码与筛选互不影响
const [page, setPage] = useState(1);
const [filter, setFilter] = useState("");
```

反过来，把 `loading` 与 `data` 拆成两个 state 也有坑：它们可以同时成立，渲染时就得额外写守卫判断「到底显示加载还是显示旧数据」。请求状态天然是一起的，合并成一个对象更不容易出中间态。

| 场景 | 建议 |
| --- | --- |
| `loading` / `error` / `data` | 合并成一个对象，避免中间态 |
| 表单的 `first` / `last` | 合并，提交时整体读取 |
| 互相独立的开关 | 拆开，各自 `useState` |
| 高频更新的坐标 | 拆开并考虑节流，避免连带更新 |

用 `useEffect` 监听某个值再把它同步进 state 的写法，大多说明本该改 `key` 让它重新挂载。

## 组件身份与重挂载

理解了快照，还要理解另一件事：**状态属于组件实例，不属于渲染结果**。只要 React 认为「还是同一个组件、在同一个位置、类型没变」，它就复用这个实例并保留状态；否则就卸载重建，状态清零。

```jsx title="Identity.jsx"
function App({ showA }) {
  // 两个分支位置相同，类型不同 → 状态互相不保留
  return showA ? <A /> : <B />;
}

function App2({ userId }) {
  // 同一类型同一位置 → 只是换 props，A 的状态仍保留
  return <A userId={userId} />;
}
```

改动 JSX 的位置也会重置：把条件从「同级替换」改成「前后插入」，React 对账时的位置序号变了，就可能认为这是不同组件。

```jsx title="PositionReset.jsx"
// 切换时：input 从第一个子节点变成第二个 → 状态丢失
{!isEditing && <span>标题</span>}
<input />

// 稳定写法：用三元保证 input 始终在同一个位置
{isEditing ? <input /> : <span>标题</span>}
```

::: warn 常见误判
`{condition && <X />}` 旁边还有别的内容时，条件切换会让 `X` 的位置序号变化，导致 `X` 内的输入框、展开状态被清空。想保留状态就让 `X` 的位置固定，用条件控制它内部内容，或者放进 CSS 隐藏。

组件函数定义在另一个组件内部也是身份不稳定的来源：每次父组件渲染都会创建新的函数引用，React 视为新类型，子树整体重挂载。组件定义一律放模块顶层。
:::

## 用 key 强制重置

当确实需要在数据变化时清空组件内部状态，最干净的做法是改 `key`。它比手动重置每一个 state 更可靠，也覆盖了第三方组件里看不见的状态。

```jsx title="ResetByKey.jsx"
// 切换用户时，ProfileForm 重新挂载，所有内部状态回到初始值
<ProfileForm key={userId} userId={userId} />;

// 切换「草稿 / 已发布」标签页时重置编辑器
<Editor key={tab} tab={tab} />;
```

`key` 变化对 React 等价于「旧的那个没了，来一个新的」，卸载时运行清理函数，挂载时重新执行初始化。它适用于：切换路由参数后需要清空的表单、切换账号后的会话数据、需要重新播放动画的组件。

::: ok 优先用 key，而不是在 effect 里手动清空
看到「`useEffect` 监听某个值，然后把它同步到 state」这类代码，先想想是不是本该用 `key` 让它重新挂载。重挂载表达的是「这是一份新的数据」，比手动逐项重置更清楚，也不会漏掉子组件里的状态。
:::

## 小结

- 状态是每次渲染的快照，事件处理函数捕获的是它被创建那次渲染的状态值。
- 只在需要时求值带副作用的初始化，用 `useState(() => 初始值)` 惰性初始化，且不要在初始化函数里写副作用。
- `count++` 无效是因为没有调用 setter；连续 `setCount(count + 1)` 无效是因为三次都基于同一份快照。
- 新值依赖旧值时一律用函数式更新 `setN(n => ...)`，它在批处理与异步回调下都能拿到最新值。
- 对象与数组更新必须产出新引用；漏掉任意一层嵌套的展开，都会变成原地修改。
- 共享数据提升到最近公共父组件，保持单一数据源；能从现有数据算出来的值不要另存 state。
- `useRef` 跨渲染保持且修改不触发渲染；相关状态合并、互不相关的状态拆开。
- 位置或类型改变会让组件重挂载、状态清零；需要主动重置时优先改 `key`。
