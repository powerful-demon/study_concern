两个页面的列表都要「加载中 / 失败重试 / 翻页」三件套，代码复制了两份；第三个人接手后改好了其中的 `AbortController`，另一份没改，于是老页面在快速切换时会报「对已卸载组件更新状态」。这类横向重复正是自定义 Hook 的用武之地——但如果把所有东西都塞进 Hook，三个月后没人说得清一个请求是从哪里发出去的。

## 什么该抽成 Hook，什么不该

自定义 Hook 的本质是一个**以 `use` 开头的普通函数**，它调用内置 Hook 获得状态与副作用，把「一组相关的状态行为」打包复用。判断标准有两条，缺一不可：

- 含有**状态**或**副作用**（调用了 `useState`、`useEffect`、`useReducer` 等）。
- 会被**两个以上不同组件**使用，或者足够复杂、值得单独命名和测试。

反过来说，判断「不该抽」也有明确信号：没有状态与副作用的纯计算、只是把 JSX 搬了个地方、以及只有一个页面会用到的流程。

```jsx title="not-a-hook.js"
// 不该抽：纯函数，没有状态和副作用
function formatPrice(cents) {
  return `¥${(cents / 100).toFixed(2)}`;
}

// 同样不该：包装一下只是让调用方看起来「更整齐」
function useFormatPrice() {
  return formatPrice;
}

// 该抽：有状态、副作用与取消逻辑，被多处复用
// 完整实现见后文 useFetch、useLocalStorage、useDebounce
export function useMediaQuery(query) {
  const [matches, setMatches] = useState(false);
  useEffect(() => {
    const mql = window.matchMedia(query);
    const onChange = () => setMatches(mql.matches);
    onChange();
    mql.addEventListener('change', onChange);
    return () => mql.removeEventListener('change', onChange);
  }, [query]);
  return matches;
}
```

不该抽的还有这几类：只是把一段 JSX 包成 Hook（Hook 不返回 UI）；只是转手一层 `useContext` 却没有任何额外逻辑；以及某个页面独有的流程——那种逻辑留在组件里，用注释说明即可。

::: note 规则同样适用于自定义 Hook
自定义 Hook 内部同样不能条件调用内置 Hook，而且它只能被函数组件或其他自定义 Hook 调用。ESLint 依靠 `use` 前缀识别哪些函数属于 Hook，因此命名不是风格问题，而是工具链能否生效的前提。
:::

## 命名、返回值形态与参数设计

命名只要求一件事：以 `use` 开头，接下来描述它提供的东西，如 `useFetch`、`useLocalStorage`、`useIntersection`。不要用 `useWithUser` 这类说明不了用途的名字，也不要为了「统一」给纯函数加 `use` 前缀——那会让 ESLint 误判，也会误导读者以为它有生命周期。

返回值有两种形态，各有代价：

| 形态 | 示例 | 优点 | 风险 |
| --- | --- | --- | --- |
| 元组解构 | `const [a, b] = useX()` | 重命名方便 | 增删顺序影响调用方 |
| 对象 | `const { data, error } = useX()` | 自描述、可扩展 | 每次返回新对象 |

对象形态的风险在与 `useEffect` 或 `React.memo` 结合时最明显：

```jsx title="return-shape.jsx"
// 反例：每次渲染都返回新对象
function useBadCounter() {
  const [n, setN] = useState(0);
  return { n, inc: () => setN((v) => v + 1) };
}

function Form() {
  const counter = useBadCounter();
  useEffect(() => {
    // counter 每次都是新对象 → 每次都执行
    console.log(counter.n);
  }, [counter]);
  return <button onClick={counter.inc}>{counter.n}</button>;
}
```

修正方式有三种，按推荐顺序排列：调用方改为依赖 `counter.n`；Hook 内部用 `useMemo` 稳定返回对象；或者直接改为元组。在 Hook 内部把返回对象 `useMemo` 起来是最省事的：

```jsx title="return-memo.jsx"
function useCounter(initial = 0) {
  const [n, setN] = useState(initial);
  const inc = useCallback((step = 1) => setN((v) => v + step), []);
  return useMemo(() => ({ n, inc }), [n, inc]);
}
```

参数设计有一条原则：**接收稳定的 primitive、ref 或 callback，而不是每次都新建的对象**。`useFetch({ url, page })` 这样的写法会让 Hook 无法安全地写依赖数组，因为 `{ url, page }` 每次渲染都是新引用。改为分别接收 `url` 与 `page`，或者接收 `optionsRef`，问题就消失了。

## 实战一：useFetch

需要满足：切换地址自动重新请求；组件卸载或地址变化时中断旧请求；保留上一次的数据用于避免闪烁；错误可重试。

```jsx title="use-fetch.jsx"
import { useCallback, useEffect, useRef, useState } from 'react';

export function useFetch(url, { initialData = null } = {}) {
  const [data, setData] = useState(initialData);
  const [error, setError] = useState(null);
  const [loading, setLoading] = useState(Boolean(url));
  const [tick, setTick] = useState(0);
  // 每个请求一个防抖标记，避免过期响应覆盖新响应
  const requestId = useRef(0);

  useEffect(() => {
    if (!url) return;
    const controller = new AbortController();
    const id = ++requestId.current;
    setLoading(true);
    setError(null);

    fetch(url, { signal: controller.signal })
      .then((res) => {
        if (!res.ok) throw new Error(`HTTP ${res.status}`);
        return res.json();
      })
      .then((json) => {
        if (id === requestId.current) setData(json);
      })
      .catch((err) => {
        if (err.name === 'AbortError') return;
        if (id === requestId.current) setError(err);
      })
      .finally(() => {
        if (id === requestId.current) setLoading(false);
      });

    return () => controller.abort();
  }, [url, tick]);

  const refetch = useCallback(() => setTick((t) => t + 1), []);
  return { data, error, loading, refetch };
}
```

这里有两个细节值得注意。第一，清理函数 `controller.abort()` 同时处理了「地址变化」和「组件卸载」两种情况，因为 `useEffect` 的清理在两种情况下都会执行。第二，`requestId` 之所以必要，是因为 `abort` 到 `fetch` 拒绝之间有异步间隙，极端情况下旧响应仍可能先到达。两者一起用，才彻底杜绝「慢请求覆盖快请求」。

::: warn 这类 Hook 在实际项目中通常不必手写
数据请求的真实需求往往包括缓存、去重、后台重新验证、窗口聚焦时刷新、分页与无限滚动，手写 `useFetch` 很快就会补成一个小型缓存层。生产项目里更常见的做法是使用 TanStack Query 或框架自带的数据层，详见「数据请求与状态管理」一章。`useFetch` 仍是理解「依赖 + 取消 + 竞态」这三件事的最佳练习。
:::

## 实战二：useLocalStorage

需要满足：读写 `localStorage` 像读写 state；首次渲染用已存值初始化；**跨标签页同步**——用户在 A 标签页改了值，B 标签页应该更新。

```jsx title="use-local-storage.js"
import { useCallback, useEffect, useState } from 'react';

function read(key, fallback) {
  try {
    const raw = window.localStorage.getItem(key);
    return raw === null ? fallback : JSON.parse(raw);
  } catch {
    return fallback;
  }
}

export function useLocalStorage(key, initialValue) {
  const [value, setValue] = useState(() => read(key, initialValue));

  // 写入 + 派发同页自定义事件，让同一页面的其他 Hook 实例也更新
  const update = useCallback((next) => {
    setValue((prev) => {
      const resolved = typeof next === 'function' ? next(prev) : next;
      window.localStorage.setItem(key, JSON.stringify(resolved));
      window.dispatchEvent(new CustomEvent('ls', { detail: key }));
      return resolved;
    });
  }, [key]);

  useEffect(() => {
    const onStorage = (e) => {
      if (e.key === key) setValue(read(key, initialValue));
    };
    const onLocal = (e) => {
      if (e.detail === key) setValue(read(key, initialValue));
    };
    window.addEventListener('storage', onStorage);
    window.addEventListener('ls', onLocal);
    return () => {
      window.removeEventListener('storage', onStorage);
      window.removeEventListener('ls', onLocal);
    };
  }, [key, initialValue]);

  return [value, update];
}
```

两个容易踩的坑：

1. `storage` 事件**不会**在修改值的那个标签页触发，只在其他标签页触发。同一页面里若有多个 Hook 实例，需要自己派发事件同步。
2. `initialValue` 若是对象字面量，每次渲染都是新引用，会让 `useEffect` 反复重建监听。传入时要么在外层用常量，要么在 Hook 内部用 `useRef` 固定首次值。

另外，`useState(() => read(...))` 的惰性初始化保证了读取只发生在首次渲染，避免每次渲染都访问磁盘（`localStorage` 在部分实现上是同步阻塞的）。

## 实战三：useDebounce

需要满足：值变化后等待一段时间才产出新值；输入期间不要触发下游请求；组件卸载时不留下定时器。

```jsx title="use-debounce.js"
import { useEffect, useState } from 'react';

export function useDebounce(value, delay = 300) {
  const [debounced, setDebounced] = useState(value);

  useEffect(() => {
    const timer = setTimeout(() => setDebounced(value), delay);
    // 值或延迟变化时清掉旧定时器，保证「最后一次输入」胜出
    return () => clearTimeout(timer);
  }, [value, delay]);

  return debounced;
}
```

```jsx title="search-page.jsx"
import { useEffect } from 'react';
import { useDebounce } from './use-debounce';
import { useFetch } from './use-fetch';

export function SearchPage() {
  const [q, setQ] = useState('');
  const debounced = useDebounce(q, 300);
  const { data, loading } = useFetch(
    debounced ? `/api/search?q=${encodeURIComponent(debounced)}` : null,
  );
  return (
    <>
      <input value={q} onChange={(e) => setQ(e.target.value)} />
      {loading && <p>搜索中…</p>}
      <List items={data ?? []} />
    </>
  );
}
```

把两个 Hook 组合起来，页面组件只剩下「输入框 + 列表」。注意 `useFetch` 接收 `null` 时直接返回不发起请求，这让「空关键词不发请求」成为使用方的自然表达，而不是在 Hook 里加一堆特殊分支。

「防抖值」与「防抖回调」是两个不同的东西。`useDebounce` 延迟的是**值**，同一份延迟值可以被多个下游使用；如果需要的是「稳定的事件处理函数」，就写 `useDebouncedCallback`，内部用 `useRef` 存最新的回调，可以避免调用方每次都要 `useCallback`。

## 在 Hook 内使用 Context 与组合

Hook 是消费 Context 的最佳位置：组件直接拿到「当前用户 + 权限判断」，而不必关心 Provider 在哪一层。

```jsx title="use-auth.jsx"
import { createContext, use, useCallback } from 'react';

const AuthContext = createContext(null);

export function AuthProvider({ value, children }) {
  return <AuthContext value={value}>{children}</AuthContext>;
}

export function useAuth() {
  const ctx = use(AuthContext);
  if (!ctx) throw new Error('useAuth 必须在 AuthProvider 内使用');
  const can = useCallback(
    (perm) => ctx.user?.permissions?.includes(perm) ?? false,
    [ctx.user],
  );
  return { ...ctx, can };
}
```

这段代码里有两处设计值得说明。`useAuth` 在缺失 Provider 时直接抛错，把「忘记包裹 Provider」的错误定位到调用点，而不是让 `ctx.user` 变成 `undefined` 后在更深的地方炸开。`can` 依赖 `ctx.user`，随着用户切换而更新，不会停留在旧权限上。

组合的常见层次是：底层 Hook 处理浏览器或网络（`useEventListener`、`useFetch`），中层 Hook 组合底层（`useInfiniteList` 里用 `useFetch` + `useIntersection`），页面只使用中层。层次越往上，越贴近业务，可复用的范围越小——到页面层就别再抽了。

## 依赖数组里的函数与对象

「依赖数组里放函数 / 对象」是 Hook 相关 bug 的高发区：被依赖的引用每次渲染都变，于是 Effect 每次渲染都执行，形成死循环；或者依赖被故意省略，闭包读到旧值。处理方式有三种，按场景选择：

```jsx title="latest-ref.jsx"
// 反例：依赖里放的是每次新建的对象，Effect 每次渲染都重跑
function useTrackPage({ path, userId }) {
  useEffect(() => {
    track('pageview', { path, userId });
  }, [{ path, userId }]);
}

// 正例一：依赖写成 primitive
function useTrackFlat(path, userId) {
  useEffect(() => {
    track('pageview', { path, userId });
  }, [path, userId]);
}

// 正例二：对象确实需要保留时，在 Hook 边界内拆解依赖
function useTrackSafe(options) {
  const path = options.path;
  const userId = options.userId;
  useEffect(() => {
    track('pageview', { path, userId });
  }, [path, userId]);
}
```

```jsx title="dependency-strategies.jsx"
// 1. useRef 保存最新回调：监听器只注册一次，却能读到最新值
function useKeyPress(handler) {
  const ref = useRef(handler);
  useEffect(() => { ref.current = handler; });
  useEffect(() => {
    const onKey = (e) => ref.current(e);
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);
}

// 2. useCallback 稳定引用：让依赖确实不变
function Toolbar({ onSave, form }) {
  const save = useCallback(() => onSave(form), [onSave, form]);
  useEffect(() => { registerHotkey('mod+s', save); }, [save]);
  return <button onClick={save}>保存</button>;
}

// 3. 把逻辑搬进 Hook 内部：依赖消失在 Hook 边界
function useAutoSave(form) {
  const latest = useRef(form);
  latest.current = form;
  useEffect(() => {
    const id = setInterval(() => api.save(latest.current), 5000);
    return () => clearInterval(id);
  }, []);
}
```

| 策略 | 适用 | 代价 |
| --- | --- | --- |
| `useRef` 保存 | 监听器、定时器等「只注册一次」的场景 | 渲染期写 ref，需理解其时机 |
| `useCallback` | 依赖确实应该随某些值变化 | 依赖链会向下蔓延 |
| 搬进 Hook | 页面组件不该关心实现细节 | Hook 本身更难泛化 |

`useRef` 加 `useEffect` 同步最新值是社区里最广为接受的「latest ref」模式：注册逻辑用空依赖，读取逻辑走 `ref.current`。它的代价是绕过了 React 的数据流，所以只应该用在「外部系统订阅回调」这类确实需要的地方，而不是用来掩盖一个本应随值更新的依赖。

## 常见反模式

- **为了看起来优雅，把页面拆成二十个 Hook**：阅读者需要在多个文件之间来回跳转，才能回答「这个按钮点击后发生了什么」。规则很简单：一个 Hook 对应一个可独立描述的关注点（网络、存储、节奏、媒体查询），而不是一行代码一个 Hook。
- **在 Hook 里隐藏请求等副作用**：`useUser()` 看起来像在读取数据，实际却在后台发请求、写缓存、触发 toast。调用方无从得知副作用何时发生。应把副作用在 Hook 名字和文档里写清（`useFetchUser`、`useTrackPageView`），或在返回对象中显式给出状态。
- **Hook 返回全新的函数与对象，又让调用方把它们写进依赖**：形成每次渲染都重新执行的 Effect。要么在 Hook 内稳定引用，要么把返回对象 memo 化。
- **一个 Hook 返回过多字段**：十几个字段的返回值意味着它承担了多个关注点，应该拆分。
- **根据 props 在 Hook 内 `useEffect` 里同步 state**：多数情况下说明状态放错了位置，应该改用派生值或在渲染期直接计算。

::: danger Hook 名称不是装饰
把普通函数命名为 `useList` 而内部没有 Hook，会让 ESLint 按 Hook 规则检查它，也会让阅读者误以为它能访问副作用的生命周期；反过来，自定义 Hook 不以 `use` 开头，ESLint 不会检查其内部 Hook 的调用顺序，条件调用的 bug 会静默遗留。
:::

## 与状态库的分工

自定义 Hook 擅长封装**与组件生命周期同步的局部逻辑**，它天然是「每个调用点一份实例」的，不适合承担跨组件的共享状态。分工大致如下：

| 需求 | 推荐 | 原因 |
| --- | --- | --- |
| 浏览器能力（媒体查询、在线状态） | 自定义 Hook | 无共享状态 |
| 表单的临时交互状态 | 自定义 Hook | 生命周期跟随组件 |
| 全局用户、主题、购物车 | Context 或状态库 | 多组件消费 |
| 服务端数据缓存 | TanStack Query / SWR | 需要去重、缓存失效 |
| 复杂业务状态流 | Zustand / Redux Toolkit | 需要调试工具与可订阅选择器 |

一个实用的判断：如果两个组件各自调用同一个 Hook，需要看到**同一份数据**并互相影响，那它就不该是自定义 Hook，而该是状态库；如果两个组件各有一份互不干扰的数据，自定义 Hook 正合适。两者也可以叠加：Hook 内部订阅状态库的选择器，对外提供干净的 API。

::: key 复用的是逻辑，不是状态
调用同一个自定义 Hook 的两个组件，各自拥有独立的状态与 Effect。把这一点记牢，绝大多数关于「为什么 Hook 之间数据不同步」的疑惑就迎刃而解。
:::

## 小结

- 自定义 Hook 是以 `use` 开头的普通函数，判定标准是「有状态或副作用」且「值得复用」；纯函数、纯 JSX 包装、一次性流程都不该抽。
- 命名必须以 `use` 开头，因为 ESLint 和工具链依赖它识别 Hook 边界。
- 返回对象时在 Hook 内部 `useMemo`，或让调用方依赖具体字段，避免「每次渲染都是新引用」引发的 Effect 死循环。
- 参数优先接收 primitive、ref 或 callback，避免每次新建的对象让依赖数组失控。
- `useFetch` 的关键在清理函数取消请求加请求 id 防竞态；真实项目优先使用 TanStack Query 这类数据层。
- `useLocalStorage` 需要同时处理其他标签页的 `storage` 事件与同页实例的自定义事件。
- `useDebounce` 用 `useEffect` 的清理函数取消旧定时器，让「最后一次输入」胜出，并与 `useFetch` 组合出干净的搜索页。
- Hook 内部可以消费 Context 并在缺失 Provider 时抛错；依赖里的函数优先用 latest ref 或 `useCallback` 处理，避免把所有逻辑都塞进 Hook。
