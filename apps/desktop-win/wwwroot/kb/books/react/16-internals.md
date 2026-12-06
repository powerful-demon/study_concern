一段在开发者看来「明明已经改过」的代码，在控制台里打印出的却始终是旧值：

```jsx title="stale-closure.jsx"
function Counter() {
  const [count, setCount] = useState(0);
  useEffect(() => {
    const id = setInterval(() => {
      setCount(count + 1); // 永远读到第一次渲染时的 count = 0
    }, 1000);
    return () => clearInterval(id);
  }, []);                  // 依赖为空，闭包不会重建
  return <p>{count}</p>;
}
```

屏幕上的数字停在 1。这不是 bug，而是 React 渲染模型与 Hooks 实现共同的结果。要解释它，需要从「为什么需要 Fiber」开始。

## 为什么需要 Fiber

React 16 之前的协调器递归遍历虚拟 DOM 树，一次递归一旦开始就不能中断。一棵大树的协调可能持续几十毫秒，浏览器无法在这段时间内响应用户输入或绘制动画，于是输入卡顿、动画掉帧。

Fiber 的核心改造是把递归改成**可中断的遍历**：每个组件对应一个 Fiber 节点，遍历过程被拆成一个个「工作单元」，React 掌握着当前做到哪、下一步去哪，随时可以把控制权交还浏览器，再在下一个时间片从断点继续。

要做到「随时暂停、随时恢复、暂停后还能丢弃结果」，必须满足两个条件：

1. **状态与 UI 分离**：Fiber 既记录组件实例的状态（如 Hooks 链表），也记录待完成的工作；被打断的工作可以直接丢弃，不影响已经提交到屏幕上的结果。
2. **分层的优先级**：用户输入、动画、数据加载的紧急程度不同，高优先级工作可以插队并打断低优先级工作。

```text title="fiber-node.txt"
Fiber {
  tag, type, key,          # 节点类型与身份
  stateNode,               # 宿主实例（DOM 节点）或类实例
  child, sibling, return,  # 树结构：用链表表达子树与兄弟
  memoizedState,           # Hooks 链表（函数组件）
  updateQueue,             # 待处理的更新
  pendingProps,            # 本次渲染的输入
  memoizedProps,           # 上次渲染提交后的输入
  flags, lanes, alternate  # 副作用标记、优先级、另一棵树的节点
}
```

注意 `child` / `sibling` / `return`：Fiber 树不是递归嵌套的对象，而是一组带指针的节点，这让遍历可以在任意节点停下并恢复。

## ReactElement 与 Fiber

两者常被混为一谈，职责完全不同。

| 维度 | ReactElement | Fiber |
| --- | --- | --- |
| 产生方式 | `createElement` / JSX 编译结果 | `createFiberFromElement` |
| 内容 | 纯数据：type、key、props | 可变对象：状态、工作、指针 |
| 生命周期 | 一次性，每次渲染都会新建 | 在多次渲染之间持续存在 |
| 创建频率 | 每次父组件渲染都会新建 | 每个组件实例一棵树 |
| 是否可改 | 不可变（`Object.freeze`） | 可随时修改 |

```jsx title="two-shapes.jsx"
// JSX 只是一次函数调用，返回一个普通的不可变对象
const el = <button className="btn">确定</button>;

console.log(el.type);      // 'button'
console.log(el.props);     // { className: 'btn', children: '确定' }
console.log(Object.isFrozen(el)); // true

// 同一个元素对象复用在两处，得到的是两个不同的 Fiber
function App() {
  return (
    <section>
      {el}
      {el}
    </section>
  );
}
```

`<App />` 本身也是一个元素：`{ type: App, key: null, props: {} }`。React 在协调时根据它调用组件函数，得到一个「组件 Fiber」，其 `child` 是组件返回的子元素对应的 Fiber。

## 双缓存树

屏幕上当前显示的那棵树叫 `current`，正在计算的那棵叫 `workInProgress`。每个节点通过 `alternate` 指向另一棵树中对应的节点，两者构成一组双缓存。

- 渲染开始时，React 复用 `current` 节点创建 `workInProgress`，**不需要**重新分配整棵树的节点。
- 所有计算都在 `workInProgress` 上进行，`current` 保持不动，因此可以随时中断而屏幕不闪。
- 工作完成后进入提交阶段，一次性把 `root.current` 指向 `workInProgress`，原来的树变成后备缓存。

```text title="double-buffer.txt"
提交前：  root.current -> (A1) current 树
                         (A2) workInProgress 树  <- 正在计算

提交后：  root.current -> (A2)   屏幕切换到 A2
                         (A1)    A1 保留，下次复用作备板
```

这个切换是一次赋值，因此提交阶段在「整体可见」这一点上是原子的：用户不会看到一半新、一半旧的界面。

## Render 阶段：可中断的纯计算

Render 阶段（也叫协调阶段）自顶向下遍历 `workInProgress` 树，分为两个动作：

- `beginWork`：根据 Fiber 类型分派。函数组件会执行组件函数、构建 Hooks 链表；宿主组件会对子元素做 diff 并生成子 Fiber。
- `completeWork`：自底向上，创建或更新宿主实例（DOM 节点属性），把需要执行的副作用打上 `flags` 标记。

这一阶段必须**纯**：不修改 DOM、不发起可见的副作用、不写入非 React 管理的全局状态。原因很直接——工作可能被执行多次、被丢弃、被重来。函数组件在开发环境被调用两次（StrictMode），在并发渲染中被打断重算，都依赖这个纯度。

## Commit 阶段：不可中断

Commit 阶段把结果应用到屏幕上，绝不能被中断，否则界面会处于不一致状态。它分三个子阶段：

1. **mutation**：执行 DOM 插入、删除、更新，调用 `useLayoutEffect` 之前的 DOM 变更。
2. **layout**：DOM 更新后执行 `useLayoutEffect` 与类组件的 `componentDidMount`/`componentDidUpdate`，此时浏览器尚未绘制，读取布局是同步准确的。
3. **passive**：异步执行 `useEffect`，通常在浏览器绘制之后，适合发起请求、订阅事件。

| 子阶段 | 时机 | 典型内容 | 能否阻塞绘制 |
| --- | --- | --- | --- |
| mutation | 提交开始 | DOM 增删改 | 能 |
| layout | DOM 更新后、绘制前 | `useLayoutEffect`、ref 赋值 | 能 |
| passive | 绘制后异步 | `useEffect`、清理函数 | 不阻塞 |

`useLayoutEffect` 与 `useEffect` 的区别正是源于这两个时点：需要「测量并立刻修正布局」时用前者，其余一律用后者。

## 调度器与优先级

`Scheduler` 是一个独立的包，与 React 本身解耦。它维护一个按优先级排序的任务队列，用 `MessageChannel` 把宏任务切碎执行，每个时间片默认约 5ms，超时就让出主线程。

- **任务优先级**：`Immediate`、`UserBlocking`、`Normal`、`Low`、`Idle`，分别对应过期时间 100ms、250ms、5s、10s、无限。
- **lane 模型**（React 18 起）：把 `expirationTime` 换成了 31 个二进制位的优先级集合。`SyncLane`、`InputContinuousLane`、`DefaultLane`、`TransitionLanes`、`IdleLane` 等，便于用位运算合并与判断「是否包含更高优先级」。
- **打断与重基**：高优先级更新到来时，正在进行的低优先级 `workInProgress` 可能被丢弃或保留，已提交的 `current` 不受影响。

```text title="lane-defs.txt"
SyncLane              0b000...00000010  点击、离散输入
InputContinuousLane   0b000...00001000  拖拽等连续输入
DefaultLane           0b000...00100000  普通 setState
TransitionLane1       0b...10 开头的若干位  startTransition
IdleLane              0b010...00000000  最低优先级后台任务
```

优先级不是「越快执行越好」，而是**在正确的时候执行**：输入引起的回显必须同步完成，否则光标会跳；后台的数据准备可以延后。

## Hooks 的链表实现

函数组件 Fiber 的 `memoizedState` 指向一个链表，每个节点对应一个 Hook 调用，大致结构如下：

```text title="hook-node.txt"
{
  memoizedState: null,  // 缓存的值
  baseState: null,      // 基础状态（用于重放更新）
  baseQueue: null,      // 基础队列
  queue: null,          // 更新队列（useState/useReducer）
  next: null,           // 下一个 Hook 节点
}
```

调用 `useState` 时，React 从当前正在渲染的 Fiber 节点上取出 `memoizedState` 链表头，按 `next` 指针逐个前进，同时维护一个游标 `hookIndex`。

```jsx title="next-hook.jsx"
// 从 ReactFiberHooks 中简化的取节点逻辑
function updateWorkInProgressHook() {
  // 游标只前进，不回退：第 n 次调用必然对应第 n 个节点
  if (currentHook === null) {
    workInProgressHook = fiber.memoizedState;
  } else {
    workInProgressHook = currentHook.next;
  }
  return workInProgressHook;
}
```

`mount` 与 `update` 两种情况会绑定不同的 `dispatch`，这也是同一个 API 在首次渲染与后续渲染表现出不同行为的原因。链表节点的个数、顺序必须与调用次数、顺序严格对应。

```jsx title="hook-order.jsx"
function Profile({ id }) {
  // 节点 0：useState
  const [name, setName] = useState('');
  // 节点 1：useEffect
  useEffect(() => { load(id); }, [id]);
  // 节点 2：useRef
  const ref = useRef(null);
  // 节点 3：自定义 Hook 内部展开为若干节点
  const { data } = useFetch('/api/' + id);
  return null;
}
```

如果第二次渲染在中间多了一个条件分支的 Hook，节点 1 就变成了 `useState`，节点 2 变成了 `useEffect`——React 会检测到「Hook 类型不一致」并抛出错误。这是开发环境主动做的保护，生产环境如果不报错，结果就是更难排查的状态错乱。调用顺序之所以必须稳定，根因就在这里。

::: key 状态存在 Fiber 上，不在组件函数里
组件函数每次渲染都会被重新调用，局部变量会被重新创建；状态之所以能延续，是因为它被存放在 Fiber 的 `memoizedState` 链表上。组件函数本身不保存任何东西，它只是「根据当前状态生成 UI」的纯函数。
:::

## useState 的更新队列与 dispatchAction

调用 `setCount(1)` 时，React 实际执行的是 `dispatchAction`：创建一个更新对象 `{ action: 1, lane, next }`，以环形链表的形式挂到当前 Hook 节点的 `queue.pending` 上，然后请求调度。

更新对象进入队列时，会加入一个跳转表（eager state）的优化：如果队列为空，React 会尝试在派发时直接算出下一个状态；若结果与当前值相同，就直接放弃调度。这也是为什么 `setState` 传入相同值不会引发重渲染。

```js title="eager-bailout.js"
// 简化后的 dispatchAction：先入队，再决定是否调度
function dispatchAction(fiber, queue, action) {
  const update = { action, lane: requestLane(), next: null };
  // 环形链表：pending 指向最后一个更新，pending.next 是最早的
  const pending = queue.pending;
  if (pending === null) {
    update.next = update;
  } else {
    update.next = pending.next;
    pending.next = update;
  }
  queue.pending = update;

  // 队列原本为空时，可尝试在派发时直接算出新状态
  if (pending === null) {
    const eager = basicStateReducer(queue.lastRenderedState, action);
    if (Object.is(eager, queue.lastRenderedState)) {
      return; // 值没变，不调度
    }
  }
  scheduleUpdateOnFiber(fiber, update.lane);
}
```

后续渲染时，React 取出队列中的所有 update 顺序执行，得到新的 `memoizedState`。函数式更新 `setCount(c => c + 1)` 之所以可靠，就在于每个 update 的 `action` 是函数，执行时才读取当前值；而 `setCount(count + 1)` 在派发时就把值算死了，多次连续调用会互相覆盖。

## 手写 30 行 useState

下面的迷你实现用「每个组件一棵 Fiber、每个 Fiber 一条 Hook 链表、每个 Hook 一个 update 队列」复现了核心思路：

```js title="mini-use-state.js"
let wipFiber = null;
let hookIndex = 0;
let rerender = () => {};

export function init(renderFn, container) {
  rerender = () => {
    wipFiber = { hooks: [], container };
    hookIndex = 0;
    container.innerHTML = renderFn();
  };
  rerender();
}

export function useState(initial) {
  const fiber = wipFiber;
  const i = hookIndex++;
  const hook = fiber.hooks[i] ?? { state: initial, queue: [] };
  fiber.hooks[i] = hook;

  // 处理上次派发累积的更新
  while (hook.queue.length) {
    const action = hook.queue.shift();
    hook.state = typeof action === 'function'
      ? action(hook.state) : action;
  }

  const setState = (action) => {
    hook.queue.push(action);
    rerender();
  };
  return [hook.state, setState];
}
```

它省略了优先级、批处理、双缓存、Fiber 遍历、清理与记忆化，但「为什么 Hooks 只能在顶层调用」「为什么函数式更新更可靠」在这 30 行里都能找到答案：前者因为状态按调用下标存放在 `hooks[i]`，后者因为队列里的每个更新都延迟到渲染时求值。

## 批量更新

React 18 起，批处理不再局限于 React 事件处理器，而是扩展到**所有**更新来源：

```jsx title="batching.jsx"
function handleClick() {
  setA(1);
  setB(2);   // 同一次事件内，合并为一次渲染
}

async function load() {
  const res = await fetch('/api');
  const data = await res.json();
  setA(data.a);
  setB(data.b); // React 18 起同样被合并，一次渲染
}

setTimeout(() => {
  setA(3);
  setB(4);     // 也被合并
}, 0);
```

批处理的实现依赖微任务：原生事件处理函数被包裹在 `batchedUpdates` 中执行，`setState` 只入队并标记 dirty，等当前同步任务结束（微任务）后统一调度一次渲染。React 17 的 `setTimeout` 与 Promise 回调中之所以不批处理，是因为那些代码不在 React 的包装层内；React 18 的自动批处理抹平了差异。

需要「立即渲染」的特殊场景（如测量前必须先让新 DOM 就位）可用 `flushSync` 强制同步刷新，但它会打断批处理并放弃并发收益，应当尽量避免。

## setState 之后发生了什么

把一次点击到屏幕更新的路径串起来：

1. `dispatchAction` 把 update 入队，计算 lane，调用 `scheduleUpdateOnFiber`。
2. 标记根节点的 `childLanes`，若当前正在渲染则复用当前 `workInProgress`，否则请求调度。
3. 调度器在空闲时间片内开始 `performConcurrentWorkOnRoot`，从根节点向下执行 `beginWork` / `completeWork`。
4. 渲染完成进入 Commit：mutation 改 DOM，layout 执行 `useLayoutEffect`，passive 队列等待浏览器空闲后执行 `useEffect`。
5. `root.current` 切换，屏幕显示新树。

这条路径解释了为什么 `setState` 之后立刻读 state 拿到的是旧值：读取发生在调度之前，新的值要到下一次组件函数执行时才可见。

这条路径也解释了「页面看起来什么都没发生」的情形：如果新状态与旧状态 `Object.is` 相等，调度被跳过，组件不会重渲染。

## diff 的启发式规则

完整的树 diff 时间复杂度是 O(n³)，React 用三条启发式规则把它降到 O(n)：

- **只做同层比较**：不跨层级移动节点，跨层移动会按「删除 + 新建」处理。
- **类型不同直接替换**：`<div>` 变成 `<span>` 或组件类型变化，整棵子树销毁重建，状态丢失。
- **靠 key 判断同一性**：列表中有 `key` 时按 key 匹配；没有 key 时按下标依次比较。

```jsx title="diff-rules.jsx"
function Editor({ isEdit, id, items }) {
  return (
    <>
      {/* 类型变化：整棵子树重建，内部输入状态丢失 */}
      {isEdit ? <Form /> : <Display />}

      {/* 同类型不同 key：组件被销毁重建 */}
      {id === 1 ? <Row key="a" /> : <Row key="b" />}

      {/* 顺序变化：有 key 的节点被移动复用，无 key 的按位置比较 */}
      {items.map((it) => <Row key={it.id} item={it} />)}
    </>
  );
}
```

因此在条件渲染中，如果两个分支需要保留相同状态，应该让它们共享同一个组件类型与 key，而不是用三元切换不同的组件。

## 闭包陷阱的根因

组件函数每次渲染都会产生一份新的词法环境：这一轮的 `props`、`state` 与局部变量都是**快照**，被当次渲染中创建的函数闭包捕获。问题出在「当次创建、以后才执行」的回调上：

```jsx title="snapshot-closure.jsx"
function Counter() {
  const [count, setCount] = useState(0);

  useEffect(() => {
    const id = setInterval(() => {
      // 这里的 count 永远是首次渲染时的 0
      console.log('当前 count', count);
    }, 1000);
    return () => clearInterval(id);
  }, []); // 依赖为空：Effect 只跑一次，闭包也只建一次

  return <button onClick={() => setCount(count + 1)}>{count}</button>;
}
```

屏幕上的数字在涨，日志里的 `count` 却始终是 0。原因不是 React「把值存旧了」，而是这个定时器只创建过一次，它闭包里那份 `count` 就是首次渲染的快照，永远不会被替换。修法有三种，差异很直接：

| 修法 | 写法 | 结果 |
| --- | --- | --- |
| 补全依赖 | `[count]` | 每秒重建一次定时器与闭包 |
| 函数式更新 | `setCount(c => c + 1)` | 读取队列里的最新基态，不依赖快照 |
| latest ref | `countRef.current = count` | 回调读 `ref.current`，随时取最新值 |

事件处理器同样如此：在 `startTransition`、`setTimeout` 或 Promise 回调中读 `state`，读到的都是「创建这个回调的那次渲染」的值。理解这一点，也就理解了为什么 React 场景下更常用函数式更新与 ref 处理异步逻辑。

## 并发渲染与 Suspense 的协调

并发渲染不是「多线程渲染」，而是**让渲染过程可被打断、被重排、被丢弃**。它带来几个可见行为：

- 输入引起的更新同步渲染，其余更新在后台进行。
- `startTransition` 标记的更新可被更高优先级打断。
- 输入引起的更新同步渲染；`startTransition` 标记的更新可被更高优先级打断；过渡更新中的 `<Suspense>` 可以等新内容就绪再切换，而不是立刻显示 fallback。

Suspense 的协调方式是：组件挂起时抛出一个带 `then` 方法的对象，最近的边界捕获它，向下显示 fallback；Promise 解决后，边界被通知并重新渲染该子树。如果该更新是过渡更新，React 可以**等到新内容准备好再切换**，从而避免闪一下 fallback。

| 机制 | 本质 | 效果 |
| --- | --- | --- |
| 时间切片 | 渲染分片，5ms 让出主线程 | 长时间渲染不阻塞交互 |
| lane 优先级 | 位掩码表达紧急程度 | 高优先级插队 |
| 双缓存 | current / workInProgress | 中断时屏幕稳定 |
| Suspense | 挂起 + 重试 | 渐进式展示、保持旧内容 |

::: note 并发特性是 opt-in
不调用 `startTransition`、不使用 `useDeferredValue`、不使用框架级 Suspense 时，React 19 的应用行为和同步渲染基本一致；只有主动选择并发特性的地方才会有「可被打断」的语义。
:::

| 现象 | 根本原因 | 相关章节 |
| --- | --- | --- |
| 闭包读到旧值 | 渲染快照被回调捕获 | 状态与渲染模型 |
| 条件调用 Hook 报错 | 链表按顺序取节点 | Hooks 全解 |
| 列表状态错位 | key 用下标 | JSX 与渲染 |
| 连续调用 setState 只加 1 | 派发时算死了值 | 状态与渲染模型 |
| Suspense 闪烁 fallback | 未使用过渡更新 | 数据请求与状态管理 |

::: danger 不要依赖实现细节
下面提到的字段名与函数名均来自 React 源码，不同大版本之间会变化（例如 `expirationTime` 在 18 中被 lane 取代）。理解机制的目的是写出符合模型约束的代码，而不是在应用代码里访问内部字段。
:::

::: note 延伸阅读
Fiber 的实现细节散落在 `react-reconciler` 包的 `ReactFiberWorkLoop`、`ReactFiberBeginWork`、`ReactFiberHooks` 等文件中；调试时可以在源码里搜索 `beginWork` 与 `dispatchAction` 两个入口，顺着调用栈观察一次更新完整的路径。
:::

## 小结

- 需要 Fiber 的原因是递归渲染无法中断，长时间计算会阻塞输入与绘制；Fiber 把遍历拆成可暂停、可恢复、可丢弃的工作单元。
- `ReactElement` 是一次性的不可变数据描述，Fiber 是跨渲染存在的可变实例，保存状态、指针与优先级。
- 双缓存让计算发生在 `workInProgress` 上，提交时一次切换 `root.current`，保证界面整体更新。
- Render 阶段必须纯并可中断，Commit 阶段不可中断，按 mutation、layout、passive 顺序执行。
- 调度器按优先级与时间片工作，lane 用位掩码表达紧急程度，高优先级更新可以打断低优先级工作。
- Hooks 是挂载在 Fiber `memoizedState` 上的链表，按调用顺序取用，所以不能让顺序变化。
- `setState` 实际是入队并调度，事件处理器、Promise 回调与 `setTimeout` 中的更新都会被自动批处理。
- 闭包陷阱源于每次渲染的状态快照被异步回调捕获，并发渲染的收益来自可中断与优先级，而非多线程并行。
