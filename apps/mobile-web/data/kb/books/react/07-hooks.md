给一个搜索框加「自动补全」，代码写完后报了两个错：一个是 `React has detected a change in the order of Hooks called by Search`，另一个是在某个回调里读 `user.name` 时抛出的 `Cannot read properties of null`。两处都跟 Hooks 有关，根因却不同：前者是调用顺序变了，后者是拿到了上一次渲染的闭包。Hooks 的 API 很短，难的是每条规则背后的约束。

## 两条规则，以及它们为什么存在

React 对 Hooks 只有两条硬性规则，`eslint-plugin-react-hooks` 会静态检查。

1. **只在顶层调用**：不要在 `if`、`for`、`while`、`try` 或嵌套函数里调用，也不要在提前 `return` 之后调用。
2. **只在 React 函数中调用**：在函数组件或自定义 Hook 中调用，不要在普通 JavaScript 函数里调用。

原因不在于代码风格，而在于实现。函数组件被调用时没有任何结构可以让 React 识别某个 Hook，它只能按调用的先后依次记录：第 1 次调用对应第 1 个槽位，第 2 次对应第 2 个。于是**调用顺序就是身份**。如果某次渲染在中间跳过一个 Hook，后面所有 Hook 拿到的状态都会整体错位。

```jsx title="order-breaks.jsx"
function Search({ enabled }) {
  // 条件调用：enabled 为 false 时少调用一个 Hook
  if (enabled) {
    const [keyword, setKeyword] = useState('');
  }
  // 下一次渲染它对应第几个槽位？React 无从得知
  const [items, setItems] = useState([]);
  return <ul>{items.length}</ul>;
}
```

`enabled` 从 `true` 翻成 `false` 时，`useState([])` 会读到原本属于 `keyword` 的槽位，类型也可能对不上。React 只能抛错打断，而不是给出一个错误结果。

::: tip 逻辑确实需要条件执行
把条件移到 Hook 内部，或移到子组件上：拆成 `<Search enabled={enabled} />`，让 Hook 的数量与顺序恒定，条件变成「组件是否渲染」。
:::

## 规则背后的实现：每个 Fiber 一条链表

React 为每个函数组件保存一条链表，节点形如 `{ memoizedState, queue, next }`。首次渲染时依次分配节点，更新时把指针复位到开头，按同样的顺序逐个读取。开发环境还会检查「本次调用的 Hook 类型是否和上次一致」——所以自定义 Hook 本质上只是**复用一段调用序列**。链表的完整结构留给「源码机制与原理」一章。

```text title="hook-chain.txt"
fiber.memoizedState
  -> { memoizedState: 'keyword', queue, next }
  -> { memoizedState: false,     queue, next }
  -> { memoizedState: {...},     effect, next }
  -> null
```

## useMemo 与 useCallback：该用的时候才用

这两个 Hook 只做一件事：**在依赖不变时复用上一次的值**。`useMemo` 复用结果，`useCallback` 复用函数。它们不阻止组件渲染，只改变传给下游的值**是否具有相同引用**。

```jsx title="sortable-list.jsx"
import { useMemo, useCallback, useState } from 'react';

function ProductList({ items, onSelect }) {
  const [sortBy, setSortBy] = useState('price');
  const sorted = useMemo(
    () => [...items].sort((a, b) => a[sortBy] - b[sortBy]),
    [items, sortBy],
  );
  const handleClick = useCallback((id) => onSelect(id), [onSelect]);
  // 下面两个回调都没有 memo 子组件消费，缓存没有意义
  const onScroll = useCallback(() => {}, []);
  const onFocus = useCallback(() => {}, []);
  return <ul onClick={() => handleClick(1)}>{sorted.length}</ul>;
}
```

React 官方明确说过：`useMemo` 是优化手段，**不是语义保证**。React 有权丢弃缓存（例如开发环境下的回收策略），所以不要指望它「只执行一次」——需要这种保证时应该用 `useRef`。

| 场景 | 建议 | 理由 |
| --- | --- | --- |
| 昂贵计算（排序、过滤大数组） | 用 `useMemo` | 计算本身耗时 |
| 结果作为其他 Hook 的依赖 | 用 `useMemo`/`useCallback` | 稳定引用，避免依赖抖动 |
| 传给 `React.memo` 子组件 | 用 `useCallback`/`useMemo` | 否则浅比较必然失败 |
| 普通事件处理函数 | 不加 | 开销大于收益 |
| 廉价字面量（`{ a: 1 }`） | 不加 | 每帧创建的代价可忽略 |

过度使用的代价很具体：每个 `useCallback` 都要登记依赖、参与比较、占用内存；依赖写漏会引入「用到旧值」的 bug，依赖写全之后，又往往发现它根本没有传进 memo 子组件，缓存纯属摆设。上例中的 `onScroll` 与 `onFocus` 就属于这一类：它们被创建、被比较、被登记，却没有任何下游为此受益。

另一个常见误区是把 `useMemo` 当成「预防性措施」加在每一处 JSX 上。渲染期创建的对象和数组，只有在**数量级很大**或**位于每个条目内部**时才值得关注；一个列表项里的 `style={{ color: 'red' }}` 比任何缓存都便宜。

::: warn 依赖数组不是「让函数变稳定的开关」
`useCallback(fn, [])` 里的 `fn` 依然捕获首次渲染时的 props 与 state。删掉依赖不会让它更新，只会让它永远读到旧值。
:::

## useReducer：状态转移复杂时用它

当多个字段互相牵连、更新规则能写成「动作 → 新状态」时，`useReducer` 比一堆 `useState` 清晰：更新逻辑集中为纯函数，组件只负责派发。

```jsx title="counter-reducer.jsx"
import { useReducer } from 'react';

const initialState = { count: 0, step: 1 };

function reducer(state, action) {
  switch (action.type) {
    case 'inc':
      return { ...state, count: state.count + state.step };
    case 'setStep':
      return { ...state, step: action.step };
    case 'reset':
      return initialState;
    default:
      throw new Error(`Unknown action: ${action.type}`);
  }
}

function Counter() {
  const [state, dispatch] = useReducer(reducer, initialState);
  return (
    <button onClick={() => dispatch({ type: 'inc' })}>
      加一：{state.count}
    </button>
  );
}
```

`dispatch` 的身份在组件生命周期内**稳定**：它内部读取的是最新的 reducer 与状态，引用却不会变。所以把 `dispatch` 放进依赖数组、传给 memo 子组件都安全。需要根据当前状态算下一步时，在 reducer 里读，不要在派发处读。

需要跨渲染保存最新值时，`useReducer` 常与 `useRef` 搭配：把最新状态写入 ref，事件监听器或 `requestAnimationFrame` 回调里读 `ref.current`，就不会拿到旧闭包。

## useRef：跨渲染保存可变值

`useRef` 返回形如 `{ current }` 的对象，这个对象在渲染之间保持不变，修改 `.current` 不触发重渲染。常见用法有三种。

```jsx title="use-ref-cases.jsx"
import { useEffect, useRef, useState } from 'react';

function SearchBox() {
  const inputRef = useRef(null);   // 1. DOM 引用
  const timerRef = useRef(null);   // 3. 定时器 id
  const [text, setText] = useState('');
  const latestText = useRef(text); // 2. 跨渲染保存最新值
  latestText.current = text;

  useEffect(() => {
    inputRef.current?.focus();
    return () => clearTimeout(timerRef.current);
  }, []);

  const onChange = (e) => {
    setText(e.target.value);
    clearTimeout(timerRef.current);
    timerRef.current = setTimeout(() => {
      console.log('搜索：', latestText.current);
    }, 300);
  };

  return <input ref={inputRef} value={text} onChange={onChange} />;
}
```

三种用途的边界要分清：

- **DOM 引用**：提交之后才有值，`useEffect` 执行时已指向真实节点，事件回调里也一定可用。
- **跨渲染保存值**：记录上一次的 props 或最新的回调，供定时器等异步回调读取，避开闭包。
- **存定时器 / 请求 id**：清理时要用，放进 state 会引发不必要的重渲染。

在渲染期写 `ref.current` 属于「读取后立即使用的缓存」这类受限写法。如果只是为了在异步回调里取最新值，也可以直接把当时的参数传进回调，或把同步逻辑放进 `useEffect`。

`useLabel` 这类自定义 Hook 里，DevTools 会显示 `labelId: ":r3:"`。

## useId 与服务端渲染的一致性

服务端渲染时生成 HTML，浏览器再执行一次渲染完成水合。`Math.random()` 或模块级计数器在两边结果必然不同，`<label htmlFor>` 与输入框的关联就会断开。`useId` 基于组件树位置生成稳定标识，两端一致。

```jsx title="labeled-field.jsx"
import { useId } from 'react';

function Field({ label }) {
  const id = useId(); // 形如 ":r1a:"
  return (
    <div>
      <label htmlFor={`${id}-input`}>{label}</label>
      <input id={`${id}-input`} aria-describedby={`${id}-hint`} />
      <p id={`${id}-hint`}>最多 20 个字符</p>
    </div>
  );
}

function Form() {
  // 同一组件内的多次调用需要各自生成 id
  const nameId = useId();
  const nickId = useId();
  return (
    <form>
      <input id={nameId} aria-label="姓名" />
      <input id={nickId} aria-label="昵称" />
    </form>
  );
}
```

`useId` 的字符串只保证在同一个 React 树中唯一，**不能**用于 CSS 选择器（含冒号），也不要拿来做列表的 `key`。

## useTransition 与 useDeferredValue

两者都建立在并发渲染之上，解决的问题不同：

- `useTransition` 主动把**某次更新**标记为过渡：先渲染紧急更新（输入框回显），过渡部分在后台计算，算完再切换。
- `useDeferredValue` 拿到一个**值的延迟版本**：先用新值渲染一次，再用旧值立即渲染，然后后台补上新值。

```jsx title="deferred-search.jsx"
import { useDeferredValue, useState } from 'react';

function Search({ allItems }) {
  const [query, setQuery] = useState('');
  const deferredQuery = useDeferredValue(query);
  const isStale = query !== deferredQuery;
  const results = allItems.filter((it) => it.includes(deferredQuery));
  return (
    <>
      <input value={query} onChange={(e) => setQuery(e.target.value)} />
      <ul style={{ opacity: isStale ? 0.6 : 1 }}>
        {results.map((r) => <li key={r}>{r}</li>)}
      </ul>
    </>
  );
}
```

```jsx title="transition-tabs.jsx"
import { useState, useTransition } from 'react';

function Tabs() {
  const [tab, setTab] = useState('desc');
  const [value, setValue] = useState('desc');
  // React 19 中 useTransition 支持 async 函数
  const [isPending, startTransition] = useTransition();

  const switchTab = (next) => {
    setTab(next);              // 紧急：高亮立即切换
    startTransition(() => {
      setValue(next);          // 过渡：允许被中断
    });
  };

  return (
    <div aria-busy={isPending}>
      <TabBar active={tab} onChange={switchTab} />
      {isPending ? <Spinner /> : <Panel value={value} />}
    </div>
  );
}
```

| 维度 | `useTransition` | `useDeferredValue` |
| --- | --- | --- |
| 控制对象 | 一次具体的状态更新 | 一个已有的值 |
| 是否改动数据流 | 需要，把更新包进回调 | 不需要，包在读取处 |
| 典型场景 | 切换页签、提交后换列表 | 输入过滤、较重的结果预览 |
| 提供的状态 | `isPending` | 比较新旧值自行判断 |

::: warn 过渡不会让代码变快
过渡只是让 React 可以**中断**低优先级渲染，把主线程让给紧急更新。单次渲染的耗时不会缩短；渲染函数里仍然不能有同步的、会让页面卡死的工作。
:::

## useSyncExternalStore：接入外部状态

`useSyncExternalStore` 让 React 订阅外部存储，并保证读到的是「当前」快照。

```jsx title="use-online.jsx"
import { useSyncExternalStore } from 'react';

function subscribe(callback) {
  window.addEventListener('online', callback);
  window.addEventListener('offline', callback);
  return () => {
    window.removeEventListener('online', callback);
    window.removeEventListener('offline', callback);
  };
}

const getSnapshot = () => navigator.onLine;
const getServerSnapshot = () => true;

export function useOnline() {
  return useSyncExternalStore(subscribe, getSnapshot, getServerSnapshot);
}

export function OfflineBanner() {
  const online = useOnline();
  return online ? null : <div role="status">网络已断开</div>;
}
```

`subscribe` 必须是稳定引用，否则每次渲染都会重新订阅；`getSnapshot` 必须返回缓存过的同一个值（不能每次 `return { a }`），否则 React 认为状态一直在变，会反复渲染。

## useImperativeHandle 与 ref 传递

默认情况下，父组件拿到的 ref 指向子组件的 DOM 节点。当子组件需要暴露的是「行为」而不是节点时，用 `useImperativeHandle` 定义暴露面。React 19 中 `ref` 已是普通 prop，函数组件可以直接接收，`forwardRef` 只在兼容旧代码时需要。

```jsx title="video-player.jsx"
import { useRef, useImperativeHandle } from 'react';

export function VideoPlayer({ ref, src, label }) {
  const videoRef = useRef(null);
  useImperativeHandle(ref, () => ({
    play: () => videoRef.current?.play(),
    pause: () => videoRef.current?.pause(),
    seek: (s) => { videoRef.current.currentTime = s; },
  }), []);
  return <video ref={videoRef} src={src} aria-label={label} />;
}

export function App() {
  const player = useRef(null);
  return (
    <>
      <VideoPlayer ref={player} src="/demo.mp4" label="演示" />
      <button onClick={() => player.current?.play()}>播放</button>
    </>
  );
}
```

这属于逃生舱：能用 props 传递状态解决的场景，不要用命令式句柄，否则父子之间的数据流会被切断，测试也更难写。

## use：读取 Promise 与 Context

`use` 是 React 19 新增的 API，特殊之处在于可以在条件分支中调用（它不靠调用顺序绑定状态）。它读取两种东西：

- **Promise**：配合 `<Suspense>`，挂起后解决再重渲染读取结果。
- **Context**：等价于 `useContext`，可以写在 `if` 之后。

```jsx title="subscribe-card.jsx"
import { createContext, Suspense, use } from 'react';

const UserContext = createContext(null);

// 父组件提前发起请求，并持有同一个 Promise
function SubscribeCard({ userPromise }) {
  return (
    <Suspense fallback={<p>加载中…</p>}>
      <Profile userPromise={userPromise} />
      <Theme />
    </Suspense>
  );
}

function Profile({ userPromise }) {
  const user = use(userPromise);  // 挂起直到 promise 完成
  if (!user) return <p>未登录</p>;
  return <h2>{user.name}</h2>;
}

function Theme() {
  const theme = use(UserContext);  // 等价于 useContext
  return <span>{theme}</span>;
}
```

服务端组件中，`use` 可以在 `await` 之后读取 Promise；客户端组件则会挂起，由最近的 `<Suspense>` 接住。这让「在条件分支里读取」成为可能——`if (user.isAdmin) { const admin = use(adminPromise) }` 是合法的，而 `useContext` 做不到这一点。

Promise 是数据还是状态，取决于创建时机：在渲染函数里新建 Promise 会导致每次渲染都重新挂起。常见做法是在父组件用 `useState` 或 `useMemo` 持有它，或者干脆交给框架的数据层处理。

::: danger 不要用 try/catch 包裹 use
`use` 挂起时抛出的是特殊的 thenable，不是普通错误。用 `try/catch` 包住会捕获它并破坏 Suspense 机制，错误应交给 `ErrorBoundary` 处理。
:::

## React 19 的表单与调试 Hook

以下三个 Hook 与表单提交相关，详细用法在「表单与交互」一章展开，这里只建立整体印象。

```jsx title="newsletter-form.jsx"
import { useActionState } from 'react';
import { useFormStatus } from 'react-dom';

async function subscribe(prevState, formData) {
  const email = formData.get('email');
  if (!email) return { error: '请填写邮箱' };
  await api.subscribe(email);
  return { error: null, ok: true };
}

export function Newsletter() {
  const [state, action, isPending] =
    useActionState(subscribe, { error: null, ok: false });
  return (
    <form action={action}>
      <input name="email" />
      {state.error && <p role="alert">{state.error}</p>}
      <SubmitButton />
    </form>
  );
}

function SubmitButton() {
  // 必须位于 form 的子树中，读取父级表单状态
  const { pending } = useFormStatus();
  return <button disabled={pending}>{pending ? '提交中' : '订阅'}</button>;
}
```

- `useActionState`：把「接收表单数据并返回新状态」的 Action 与状态、pending 标志绑定。
- `useOptimistic`：先展示假设成功的结果，失败后回滚，适合点赞、发消息。
- `useFormStatus`：只能写在 `<form>` 的子孙组件中，读取**父级**表单的提交状态。

另有 `useDebugValue`，只在 React DevTools 中生效，用来给自定义 Hook 加可读标签：

```jsx title="use-scroll-position.jsx"
import { useEffect, useState, useDebugValue } from 'react';

export function useScrollPosition() {
  const [pos, setPos] = useState(window.scrollY);
  useDebugValue(pos, (p) => `滚动位置 ${p}px`);
  useEffect(() => {
    const onScroll = () => setPos(window.scrollY);
    window.addEventListener('scroll', onScroll, { passive: true });
    return () => window.removeEventListener('scroll', onScroll);
  }, []);
  return pos;
}
```

`useDebugValue` 的格式化函数是惰性的：只有 DevTools 打开并选中组件时才执行，放一段较重的计算进去也可以接受。

下表按用途把本章涉及的 Hook 归位，便于日常编码时快速定位：

| 用途 | Hook | 使用要点 |
| --- | --- | --- |
| 组件内部状态 | `useState` / `useReducer` | 转移复杂时用 reducer |
| 派生与缓存 | `useMemo` / `useCallback` | 先证明有必要 |
| 可变值 | `useRef` | 不触发渲染 |
| 并发 | `useTransition` / `useDeferredValue` | 只降优先级，不提速 |
| 外部数据 | `useSyncExternalStore` | 快照必须稳定 |
| 服务端渲染 | `useId` | 不用于选择器与 key |
| React 19 | `use` / `useActionState` | 配合 Suspense 与 Actions |

::: key 记住这一条
Hooks 的调用顺序就是它的身份，规则只有两条但必须严格遵守；其余每个 Hook 都为解决一个可复述的具体问题而存在，答不出「不写它会怎样」时，就先别写。
:::

## 小结

- 只在顶层调用、只在函数组件或自定义 Hook 中调用：React 按调用顺序给 Hook 分配槽位，顺序变了状态就会错位。
- `useMemo`/`useCallback` 只负责在依赖不变时复用引用，不阻止渲染；缓存不是语义保证，需要「只算一次」时用 `useRef`。
- 只有三种情况值得缓存：昂贵计算、作为其他 Hook 的依赖、传给 `React.memo` 子组件，其余默认不加。
- 多个字段互相牵连、更新逻辑需要单独测试时用 `useReducer`，`dispatch` 的引用稳定，可放心放进依赖。
- `useRef` 三类用途：拿 DOM、跨渲染保存最新值、存定时器与请求 id；修改 `.current` 不触发渲染。
- `useId` 生成基于组件树位置的稳定标识，服务端与客户端结果一致；`useTransition` 标记更新优先级，`useDeferredValue` 延迟派生值，都不能让慢代码变快。
- `useSyncExternalStore` 接入外部状态，`useImperativeHandle` 有节制地暴露命令式接口，`use` 可在条件分支读 Promise 与 Context。
- 调用顺序与依赖正确性决定 Hooks 是否可靠，这两点在「源码机制与原理」一章会从实现层面解释。
