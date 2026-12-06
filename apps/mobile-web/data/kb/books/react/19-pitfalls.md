React 的 bug 有个共同特征：**界面不报错，数据就是旧的**。根因几乎都能追到「这次渲染拿到的是什么时候的值」。这一章把这些问题和面试高频题一起列清。

## 闭包与过期值

```jsx title="经典：定时器里拿到旧值"
function Counter() {
  const [count, setCount] = useState(0);

  useEffect(() => {
    const timer = setInterval(() => {
      console.log(count);      // 永远是 0
    }, 1000);
    return () => clearInterval(timer);
  }, []);                      // 依赖数组为空，闭包捕获了首次的值

  return <button onClick={() => setCount(count + 1)}>+1</button>;
}
```

```jsx title="三种修法"
// 1. 函数式更新：不依赖外部值
setCount((c) => c + 1);

// 2. 把值放进依赖数组
useEffect(() => {
  const t = setInterval(() => console.log(count), 1000);
  return () => clearInterval(t);
}, [count]);

// 3. 用 ref 保存最新值
const countRef = useRef(count);
useEffect(() => {
  countRef.current = count;
});
```

::: key 每次渲染都是一个快照
函数组件执行一次，就固定了那次渲染的 props、state 与闭包。事件处理、定时器、Promise 回调里看到的都是「它们被创建时那次渲染」的值。理解这一点，绝大多数的「数据旧了」都能解释。
:::

## 直接改 state

```jsx title="错误与正确"
const [items, setItems] = useState([{ done: false }]);

// ❌ 原地修改：引用没变，不会重渲染
items[0].done = true;
setItems(items);

// ✅ 新对象
setItems((prev) =>
  prev.map((it, i) => (i === 0 ? { ...it, done: true } : it))
);
```

| 操作 | 错误写法 | 正确写法 |
| --- | --- | --- |
| 数组添加 | `arr.push(x)` | `[...arr, x]` |
| 数组删除 | `arr.splice(i, 1)` | `arr.filter((_, j) => j !== i)` |
| 数组修改 | `arr[i] = x` | `arr.map(...)` |
| 对象修改 | `obj.k = v` | `{ ...obj, k: v }` |
| 嵌套修改 | `obj.a.b = v` | `{ ...obj, a: { ...obj.a, b: v } }` |

::: warn 深层嵌套用 immer
三层以上嵌套手写展开很难读，用 `useImmer` 或 `createReducer` 让「看起来是原地修改」的写法产出不可变结果。项目里统一一种方式，别混着来。
:::

## 列表 key

```jsx title="索引 key 导致状态串位"
<ul>
  {todos.map((t, i) => (
    <li key={i}>
      <input defaultValue={t.title} />
    </li>
  ))}
</ul>
```

删除中间一项后，索引 0 对应的仍是同一个 DOM 节点，但绑定的数据换人了：输入框里的内容会「跳到」另一行。

```jsx title="正确：稳定 id"
<li key={t.id}>
```

::: note 只有三种情况能用索引
列表完全静态、不会增删排序；列表只用于展示、内部没有状态；顺序变化时不需要保留状态。只要有一条不满足，就必须用业务 id。
:::

## 依赖数组抖动

```jsx title="每次渲染都新建对象"
const options = { page: 1, size: 20 };     // 每次渲染都是新引用

useEffect(() => {
  fetchList(options);
}, [options]);                              // 无限重跑
```

```jsx title="三种处理方式"
// 1. 提到组件外（真正不变的常量）
const OPTIONS = { page: 1, size: 20 };

// 2. useMemo 稳定引用
const options = useMemo(() => ({ page, size }), [page, size]);

// 3. 依赖放到最小粒度
useEffect(() => {
  fetchList({ page, size });
}, [page, size]);
```

::: tip `useEffect` 里传函数也会抖动
父组件传下来的内联函数每次都是新引用。要么在子组件里用 ref 保存最新回调，要么在父组件用 `useCallback`，要么干脆把逻辑搬到 effect 内部。
:::

## 卸载后更新

```jsx title="过期响应覆盖新数据"
useEffect(() => {
  let ignore = false;

  fetch(`/api/user/${id}`)
    .then((r) => r.json())
    .then((data) => {
      if (!ignore) setUser(data);
    });

  return () => {
    ignore = true;
  };
}, [id]);
```

| 方式 | 说明 |
| --- | --- |
| `ignore` 标记 | 通用、简单 |
| `AbortController` | 真正取消请求 |
| TanStack Query | 库内部已处理竞态 |

## Context 全量重渲染

```jsx title="一个 Provider 放太多东西"
<UserContext.Provider value={{ user, setUser, theme, setTheme }}>
```

每次 `theme` 变化都会让所有 `useContext(UserContext)` 的组件重渲染，哪怕它们只关心 `user`。

```jsx title="拆分或改用选择器"
// 1. 拆成两个 Provider
<ThemeProvider>
  <UserProvider>{children}</UserProvider>
</ThemeProvider>

// 2. 高频数据改用 Zustand（按选择器订阅）
const theme = useTheme((s) => s.theme);
```

::: warn Context 的 value 不要写内联对象
`value={{ user }}` 每次渲染都是新对象，Provider 之下的所有消费者会一起重渲染。用 `useMemo` 稳定它，或者把值拆得更细。
:::

## 条件调用 Hook

```jsx title="Hooks 顺序必须稳定"
// ❌ 违反规则
function Bad({ hasData }) {
  if (hasData) {
    const [x] = useState(0);
  }
  const [y] = useState(1);
}
```

Hooks 按调用顺序存在链表上，条件调用会让后续 Hook 对不上号，React 会直接报「Rendered fewer hooks than expected」。

```jsx title="正确：把条件放到 Hook 内部"
function Good({ hasData }) {
  const [x] = useState(0);          // 永远调用
  return hasData ? <A x={x} /> : null;
}
```

## 渲染期副作用

```jsx title="渲染函数里不能做的事"
function Bad({ items }) {
  // ❌ 渲染期发请求 / 改 state / 操作 DOM
  setTotal(items.length);

  // ✅ 能算出来的直接用
  const total = items.reduce((s, i) => s + i.price, 0);
  return <span>{total}</span>;
}
```

::: danger 渲染必须纯粹
渲染期 setState 会触发无限循环或额外的重渲染；改 DOM 会被 React 覆盖；发请求会在严格模式下请求两次。渲染只做「根据当前数据算出界面」。
:::

## 其他高频问题

```jsx title="v-if 式的常见写法陷阱"
// ❌ 渲染出 0
{list.length && <List data={list} />}

// ✅ 显式比较
{list.length > 0 && <List data={list} />}
```

```jsx title="表单受控切换"
// ❌ value 从 undefined 变成有值
<input value={user?.name} onChange={...} />

// ✅ 固定类型
<input value={user?.name ?? ""} onChange={...} />
```

| 现象 | 原因 | 修法 |
| --- | --- | --- |
| 数据更新但界面不变 | 原地修改 state | 不可变更新 |
| 列表输入框内容串位 | 索引 key | 用业务 id |
| effect 无限循环 | 依赖是新引用 | 依赖粒度、`useMemo` |
| 请求发出两次 | 严格模式或重复挂载 | 修正为可重复执行 |
| 弹窗关闭后内容还在 | 组件未卸载、状态未重置 | `key` 或 `reset()` |
| Context 变化导致全页闪 | value 内联对象 | 拆 Provider / 选择器 |

## 高频面试题

```text title="1. React 渲染流程"
触发（setState / 父组件渲染 / Context 变化）
→ 调度（优先级，并发模式下可中断）
→ Render：执行组件函数，生成新 Fiber 树（纯计算）
→ Reconciliation：对比新旧 Fiber，标记变更
→ Commit：一次性提交 DOM 变更、执行 layout effect、passive effect
```

```text title="2. 为什么 setState 之后不能立刻拿到新值"
setState 是「安排一次更新」，不是同步赋值
同一事件里多次调用会被批处理合并
要基于旧值计算，用 setState(prev => next)
要在 DOM 更新后读，用 useEffect 或下一个微任务
```

```text title="3. useEffect 与 useLayoutEffect"
useEffect      在浏览器绘制之后异步执行，不阻塞绘制
useLayoutEffect 在 DOM 变更后、绘制之前同步执行
绝大多数场景用 useEffect
需要读取布局并避免闪烁（测量、滚动定位）用 useLayoutEffect
SSR 环境下 useLayoutEffect 会报警告
```

```text title="4. useMemo 与 useCallback"
useMemo(fn, deps)         缓存计算结果，返回 fn() 的值
useCallback(fn, deps)     缓存函数本身，等价于 useMemo(() => fn, deps)
只有传给 memo 子组件、或作为依赖数组元素时才有收益
给「每个组件都加」而没有性能问题，会增加复杂度
```

```text title="5. React.memo 为什么有时无效"
浅比较 props 失败：传了内联对象、内联函数、内联 children
父组件重新渲染时，无状态的子组件也会跟着渲染
修法：稳定引用、把状态下沉、用 children 阻断
```

```text title="6. key 的作用"
用于同一层级的节点复用判断
key 相同 → 复用节点与状态；不同 → 销毁重建
不要用索引（增删排序会错位）；不要用随机数（每次都重建）
```

```text title="7. 受控与非受控组件"
受控：值由 state 驱动（value + onChange）
非受控：值由 DOM 维护（defaultValue + ref）
受控便于联动、校验、动态格式化
非受控性能更好、写法更少，适合简单表单与文件上传
```

```text title="8. Context 的代价"
Context 的值变化会让所有消费者重渲染
value 是内联对象时，子树每次渲染都视为变化
拆成多个 Provider、配合 useMemo、或改用选择器式状态库
```

```text title="9. 为什么需要 Fiber"
React 16 之前递归渲染不可中断，长任务会卡住主线程
Fiber 把渲染拆成可中断的工作单元
配合优先级调度，让高优先级更新（输入）插队
代价是实现复杂度大幅提高
```

```text title="10. React 19 的主要变化"
Actions + useActionState 统一表单提交状态
useOptimistic 简化乐观更新
use 读取 Promise 与 Context
Server Components 减少客户端 JS
React Compiler 编译期自动 memo
ref 可以直接作为 prop
```

## 小结

- 每次渲染都是一个快照，闭包里的值永远属于创建它的那次渲染。
- 修改 state 必须产出新对象，原地修改引用不变，界面不会更新。
- 列表 key 用业务 id，索引 key 会让输入内容与动画状态串位。
- 依赖数组里出现新对象或新函数会让 effect 无限重跑。
- 异步回调要防过期响应，用 `ignore` 标记或 `AbortController`。
- Context 的 value 内联对象会让所有消费者一起重渲染。
- Hooks 必须无条件调用，顺序决定它们对应链表上的哪一格。
- 渲染函数必须纯粹，渲染期不能发请求、改 state 或操作 DOM。
