一个搜索框，输入关键词后自动请求接口，结果列表刷新。功能当天就写完了，回归测试时却发现：快速输入「react」五个字母，列表最后展示的可能是「re」那一次的结果——先发出去的请求后回来，把新结果覆盖了。另有一个更诡异的现象：在开发环境里给某个组件加了 `console.log`，挂载时它打印了两次，清理函数也执行了一次，一度以为是组件被渲染了两次导致的 bug。这两个现象分别指向 `useEffect` 的两个核心问题：什么时候该用副作用，以及副作用的生命周期如何与组件绑定。

## useEffect 的用途边界

`useEffect` 的定位是「让组件与外部系统同步」。外部系统指一切 React 管不到的东西：网络、浏览器 API、第三方库实例、定时器、订阅、`document.title`。判断要不要用它，按顺序问三个问题：

```text title="Decision"
这段逻辑的产出，能由当前 props / state 直接算出来吗？
├─ 能 → 渲染期直接算，不用 effect
└─ 不能 → 是由用户操作触发的吗？
    ├─ 是 → 写在事件处理函数里，不用 effect
    └─ 否，必须和「挂载 / 更新」这个时机对齐 → 用 useEffect
```

最常见的错误是把能算的东西放进 effect，再 `setState`，白白多一次渲染。

```jsx title="NoEffectNeeded.jsx"
// 不必要：多一次渲染，还会闪一下「0 条」
const [count, setCount] = useState(0);
useEffect(() => {
  setCount(items.length);
}, [items]);

// 正确：渲染期直接算
const count = items.length;
```

另一类高频误用是把「用户点了提交」放进 effect，用 `state` 当触发器。事件处理函数本身就有精确的触发时机，绕道 effect 只会让顺序难以预测。

```jsx title="EventNotEffect.jsx"
// 不必要：submitted 复位时机一错就重复提交
useEffect(() => {
  if (submitted) api.submit(form);
}, [submitted, form]);

// 事件归事件
const onSubmit = (e) => {
  e.preventDefault();
  api.submit(form);
};
```

::: key effect 只做「同步」，不做「计算」
只要一段逻辑的产出完全由当前渲染的 props / state 决定，它就属于渲染本身。effect 的意义在于那些「React 渲染不了、只能交给浏览器或第三方去做」的事。
:::

## 依赖数组的三种形态

依赖数组决定 effect 什么时候重跑。三种形态的语义完全不同，再加上「不写数组」这一种，一共四种情况，最容易混淆的是最后一种。

```jsx title="Deps.jsx"
// ① 不写：每次渲染后都执行
useEffect(() => {
  document.title = `${count} 条消息`;
});

// ② 空数组：只在挂载后执行一次（开发环境严格模式会执行两次）
useEffect(() => {
  const id = setInterval(tick, 1000);
  return () => clearInterval(id);
}, []);

// ③ 有依赖：挂载后执行，依赖变化后再次执行
useEffect(() => {
  const socket = connect(roomId);
  return () => socket.close();
}, [roomId]);
```

| 写法 | 何时执行 | 何时清理 | 典型用途 |
| --- | --- | --- | --- |
| 无依赖数组 | 每次渲染后 | 每次重新执行前 | 少用，容易引发循环 |
| `[]` | 挂载后一次 | 卸载时 | 订阅、初始化第三方库 |
| `[a, b]` | 挂载后 + a/b 变化后 | 变化前、卸载时 | 跟随参数重新拉取 |
| `[obj]` | obj 引用变化就执行 | 变化前、卸载时 | 小心，引用常变 |

依赖数组里的东西叫「响应值」，指 effect 内部读到的、来自渲染的变量。规则是：**effect 里读了哪些外部值，数组里就写哪些**。漏写会让 effect 一直看到旧值，这正是 ESLint 的 `react-hooks/exhaustive-deps` 规则要解决的问题。

## 清理函数

effect 返回的函数就是清理函数，它的执行时机有三处：组件卸载时、依赖变化导致 effect 即将重新执行之前、开发环境严格模式模拟卸载时。

```jsx title="Cleanup.jsx"
useEffect(() => {
  console.log("开始订阅 room", roomId);
  const socket = connect(roomId);

  return () => {
    console.log("清理 room", roomId);
    socket.close();
  };
}, [roomId]);
```

切换 `roomId` 时日志顺序是：清理旧 room、订阅新 room。所以清理函数必须能独立处理「上一次的订阅」，而不是只处理「最后一个」。这也就要求每次 effect 创建属于自己的资源，并在清理里释放它。

忘写清理的后果很具体：定时器叠加导致刷新越来越快、事件监听重复绑定导致一次点击执行多次、WebSocket 连接泄漏、不取消的请求堆积。

```jsx title="CommonLeaks.jsx"
// 定时器：必须清
useEffect(() => {
  const id = setInterval(() => setNow(Date.now()), 1000);
  return () => clearInterval(id);
}, []);

// 监听器：必须解绑，且解绑的必须是同一个函数引用
useEffect(() => {
  const onResize = () => setW(window.innerWidth);
  window.addEventListener("resize", onResize);
  return () => window.removeEventListener("resize", onResize);
}, []);
```

::: warn 清理里读到的是旧值
清理函数读取的也是它创建时那次渲染的值。如果清理需要「最新值」，把它存在 `useRef` 里，在 effect 中同步写入，清理时读 `ref.current`。
:::

## 严格模式下挂载执行两次

React 18 起，开发环境的 `StrictMode` 会对每个 effect 做「挂载 → 卸载 → 再挂载」的模拟，因此初始化代码执行两次，清理函数执行一次。生产环境不会这样。

这个行为不是 bug，而是刻意设计的检测器：它模拟「用户离开页面又回来」的情况，暴露那些没有正确清理、或初始化逻辑不幂等的代码。控制台的日志顺序固定是「run → cleanup → run」，重复出现的请求、被加了两次的计数、两份互相覆盖的图表实例，都是在提醒：这里缺少配对清理。

正确应对方式不是去掉 `StrictMode`，而是让 effect 本身可重复执行：成对地创建与销毁、初始化代码幂等、把「只该做一次」的逻辑放到模块级或事件里。

```jsx title="StrictSafe.jsx"
useEffect(() => {
  const el = ref.current;
  const chart = new Chart(el, { type: "line" }); // 每次新建
  return () => chart.destroy(); // 每次销毁，配对且幂等
}, []);
```

如果某个第三方库确实无法销毁，可以用「实例存在就跳过」的标记，但必须在清理里还原标记，否则严格模式下的第二次挂载会误判。

```jsx title="SingletonGuard.jsx"
const inited = useRef(false);
useEffect(() => {
  if (inited.current) return;
  inited.current = true;
  const inst = initLegacyWidget();
  return () => {
    inited.current = false; // 关键：还原，让下一次挂载重新初始化
    inst.dispose();
  };
}, []);
```

::: danger 别用 ref 标记掩盖问题
常见的偷懒写法是用 `useRef(false)` 让 effect 在第二次挂载时直接 `return`，却不在清理里还原。这样虽然消掉了开发环境的重复执行，线上却留下了「卸载后没有清理」的真实泄漏。标记可以加，但必须成对撤销。
:::

## useLayoutEffect 与 useEffect 的时机差别

两者写法相同，差别只在「什么时候执行」。`useLayoutEffect` 在 DOM 变更完成、浏览器绘制之前同步执行；`useEffect` 在绘制之后异步执行。

```jsx title="Timing.jsx"
useLayoutEffect(() => {
  // 绘制前执行：测量 DOM 并在用户看到之前修正尺寸
  const h = ref.current.getBoundingClientRect().height;
  setHeight(h);
}, []);

useEffect(() => {
  // 绘制后执行：不阻塞首屏绘制
  logRender("component painted");
}, []);
```

| 维度 | `useLayoutEffect` | `useEffect` |
| --- | --- | --- |
| 执行时机 | DOM 更新后、绘制前 | 绘制后（异步） |
| 是否阻塞绘制 | 会 | 不会 |
| 适合 | 读取布局、同步修正视觉 | 订阅、请求、日志、第三方实例 |
| 服务端渲染 | 会触发警告 | 不影响 |

绝大多数场景用 `useEffect`。只有「必须测量 DOM 并在用户看到之前修正」时才需要 `useLayoutEffect`，比如 tooltip 定位、按内容高度调整容器、避免闪烁地滚动到指定位置。拿不准就先写 `useEffect`，看到视觉闪烁再换。

## effect 中发请求的竞态

回到开头的搜索框。竞态的本质是「响应到达顺序」与「请求发出顺序」不一致。解决办法有两种：取消不再需要的请求，或者忽略已经过期的响应。

```jsx title="RaceFixed.jsx"
useEffect(() => {
  const ctrl = new AbortController();

  async function run() {
    try {
      setLoading(true);
      const res = await fetch(`/api/search?q=${q}`, {
        signal: ctrl.signal,
      });
      const data = await res.json();
      setResults(data);
    } catch (err) {
      if (err.name !== "AbortError") setError(err);
    } finally {
      setLoading(false);
    }
  }

  run();
  return () => ctrl.abort(); // 关键词变了就取消上一次
}, [q]);
```

`AbortController` 的好处是资源真正被释放，服务端也能感知连接已断。如果接口封装层不接受 `signal`，就用「忽略过期响应」的写法：effect 内放一个局部标记，清理时置为 `false`，回调里检查它。

```jsx title="IgnoreStale.jsx"
useEffect(() => {
  let ignore = false;

  api.search(q).then((data) => {
    if (!ignore) setResults(data); // 只有最新那次能写入
  });

  return () => {
    ignore = true;
  };
}, [q]);
```

这个思路值得记住：**每个 effect 认领自己发起的请求，清理时作废**。它同时解决了「组件卸载后 setState」的警告。更完整的请求管理与缓存策略见第 10 章。

## 常见误用清单

| 误用 | 症状 | 正确做法 |
| --- | --- | --- |
| 把 effect 当 watch 用 | 多一次渲染、短暂不同步 | 能算的渲染期算，事件触发的放事件里 |
| 漏写依赖 | 闭包读到旧值、行为时好时坏 | 补全依赖，或改用最新值 ref |
| effect 内部 setState | 额外渲染，严重时死循环 | 改为条件判断，或干脆不要这个 state |
| 依赖里放对象/数组字面量 | effect 每次渲染都重跑 | 提到模块级、`useMemo`，或只依赖字段 |
| 清理函数不对称 | 定时器叠加、监听重复触发 | 每个 effect 自己创建、自己释放 |

依赖里放字面量是新手的头号坑：`useEffect(() => send(options), [{ page, size }])` 里那个对象每次渲染都是新引用，effect 每次都执行。应改成依赖具体的基本类型字段 `[page, size]`。数组同理，`items.map(...)`、`items.filter(...)` 的结果每次都是新数组，要么包进 `useMemo`，要么只依赖原始数据。

::: ok 用 ESLint 兜住依赖问题
把 `eslint-plugin-react-hooks` 打开，`exhaustive-deps` 会在漏依赖或多余依赖时报错。确实要故意跳过某个依赖时，用注释说明原因，而不是默默删掉规则。
:::

## 读取最新值：useRef 与 useEffectEvent

有些 effect 需要一个「最新的」值，但不希望这个值变化时重跑 effect。典型例子：定时器里要显示最新计数，但不能因为计数变化就重建定时器。

```jsx title="LatestRef.jsx"
function Counter() {
  const [count, setCount] = useState(0);
  const latest = useRef(count);

  // 每次渲染后把最新值写进 ref
  useEffect(() => {
    latest.current = count;
  });

  useEffect(() => {
    const id = setInterval(() => log(latest.current), 1000);
    return () => clearInterval(id);
  }, []); // 定时器只建一次，读到的却总是最新值

  return <button onClick={() => setCount((c) => c + 1)}>{count}</button>;
}
```

React 19 实验性地提供了 `useEffectEvent`，把这个模式显式化：事件函数总能读到最新 props / state，且它的身份变化不会让 effect 重跑。

```jsx title="EffectEvent.jsx"
import { experimental_useEffectEvent as useEffectEvent } from "react";

function ThemeSwitcher({ theme }) {
  const onTick = useEffectEvent(() => {
    // 总能读到最新的 theme，但不会让下面的 effect 重跑
    log(`主题变为 ${theme}`);
  });

  useEffect(() => {
    const id = setInterval(onTick, 5000);
    return () => clearInterval(id);
  }, []);

  return <div className={theme}>当前主题：{theme}</div>;
}
```

::: note useEffectEvent 还是实验特性
目前的导出名带 `experimental_` 前缀，API 可能变动，不适合在生产代码里大面积使用。在没有它的版本里，`useRef` 加 effect 同步的写法完全等价，也是现有代码库里最常见的替代方案。
:::

## 类组件生命周期与 Hooks 的对应

维护旧项目时会遇到 `componentDidMount`、`componentDidUpdate`、`componentWillUnmount`。它们的常用能力都可以映射到 Hooks，对照关系如下。

| 类组件 | 函数组件对应 | 说明 |
| --- | --- | --- |
| `constructor` | `useState` 初始化 | 只在首次渲染前执行一次 |
| `componentDidMount` | `useEffect(..., [])` | 挂载后执行，严格模式两次 |
| `componentDidUpdate` | `useEffect(..., [deps])` | 条件执行请把依赖写准 |
| `componentWillUnmount` | effect 的返回函数 | 清理资源 |
| `shouldComponentUpdate` | `React.memo` | 浅比较 props |
| `getSnapshotBeforeUpdate` | `useLayoutEffect` | 读取 DOM 后同步修正 |

```jsx title="Timer.jsx"
// 类组件：生命周期方法里手写挂载与清理
class Timer extends React.Component {
  state = { count: 0 };
  componentDidMount() {
    this.id = setInterval(() => this.tick(), 1000);
  }
  componentWillUnmount() {
    clearInterval(this.id);
  }
  tick() {
    this.setState({ count: this.state.count + 1 });
  }
  render() {
    return <p>{this.state.count}</p>;
  }
}
```

值得注意的是，函数组件并没有「生命周期」这个概念本身，只有「依赖变化导致 effect 重新执行」。所以不要试图把类组件的「更新前后」精确搬过来，而是先想清楚：这段逻辑跟着哪个依赖走，应当在什么时候被清理。

## 小结

- `useEffect` 只用于同步外部系统；能算的渲染期算，事件触发的放事件处理函数里。
- 依赖数组三种形态：不写是每次渲染、`[]` 是挂载一次、`[a, b]` 是随依赖重跑；读了什么就写什么。
- 清理函数在依赖变化前和卸载时执行；每个 effect 创建资源，并在自己的清理里释放。
- 严格模式下挂载会执行两次，目的是暴露缺失的清理；应对方式是让 effect 可重复执行，而不是关掉 `StrictMode`。
- `useLayoutEffect` 在绘制前执行，只用于测量 DOM 后同步修正；平常场景用 `useEffect`。
- 请求的竞态用 `AbortController` 取消，或用局部 `ignore` 标记忽略过期响应。
- 依赖里别放对象或数组字面量；effect 里 `setState`、当 watch 用、漏依赖是最高频的误用。
- 需要读最新值又不重跑 effect 时，用 `useRef` 镜像或 `useEffectEvent`；类组件的生命周期方法都能对应到一个 effect 或清理函数。
