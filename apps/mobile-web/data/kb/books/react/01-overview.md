React 的定位很明确：只解决视图层，把「界面是状态的函数」这一条做到极致。它不提供路由、请求、状态管理、表单方案，这些都要自己挑。理解这条分界线，才不会到处找「React 官方推荐的 HTTP 库」。

## 核心思想

**`UI = f(state)`。** 界面由状态决定，状态变了 React 重新执行组件的渲染函数，算出新界面再同步到 DOM。你不再手动选择元素、改内容、加类名。

```jsx title="声明式：描述界面应该长什么样"
function Counter() {
  const [count, setCount] = useState(0);

  return (
    <button onClick={() => setCount(count + 1)}>
      点了 {count} 次
    </button>
  );
}
```

对比命令式写法：要自己找按钮、注册事件、改 `textContent`、处理初始值与边界。React 把这些都收进了「重新渲染」这一个动作里。

| 关注点 | 命令式 | 声明式 |
| --- | --- | --- |
| 改文本 | `el.textContent = x` | 重新渲染 |
| 显示/隐藏 | `el.style.display` | 条件渲染 |
| 列表变化 | 手动增删节点 | `map` 出列表 |
| 状态同步 | 多处手动更新 | 单一状态源 |

::: key 主线程之外的一切都由生态提供
React 只做「组件 + 渲染 + 调度」。路由（React Router / Next）、数据（TanStack Query / SWR）、状态（Zustand / Redux / Jotai）、表单（React Hook Form）、样式（CSS Modules / Tailwind / CSS-in-JS）都是独立选择。这是它和 Vue、Angular 最大的体验差别。
:::

## React 19 带来的变化

| 特性 | 解决了什么 |
| --- | --- |
| Actions | 表单提交、异步过渡、乐观更新有了官方写法 |
| `useActionState` | 统一管理提交状态与错误 |
| `useOptimistic` | 乐观更新不用自己回滚 |
| `use` | 在渲染中读取 Promise 与 Context |
| Server Components | 组件在服务端执行，减少客户端 JS |
| Server Actions | 前端直接调用服务端函数 |
| React Compiler | 编译期自动做 memo，减少手写优化 |
| ref 作为 prop | 不再需要 `forwardRef` |
| 文档元数据 | 组件内直接写 `<title>`、`<meta>` |

```jsx title="Actions：表单提交的官方写法"
import { useActionState } from "react";

async function saveName(prevState, formData) {
  const name = formData.get("name");
  if (!name) return { error: "名称不能为空" };
  await api.save({ name });
  return { ok: true };
}

export function NameForm() {
  const [state, formAction, pending] = useActionState(saveName, {});

  return (
    <form action={formAction}>
      <input name="name" />
      <button disabled={pending}>保存</button>
      {state.error && <p role="alert">{state.error}</p>}
    </form>
  );
}
```

::: note 严格模式会执行两次
开发环境下 `<StrictMode>` 会刻意双调用组件的 render、`useState` 的初始化函数和 effect 的挂载/卸载，用来暴露副作用不纯的问题。生产环境不会。看到「请求发了两次」先确认是不是这个原因。
:::

## 与 Vue 的差异

| 方面 | React | Vue |
| --- | --- | --- |
| 模板 | JSX（JavaScript 表达式） | 模板语法（编译指令） |
| 响应式 | 手动调 setter 触发重渲染 | Proxy 自动追踪依赖 |
| 更新粒度 | 组件级重渲染 + 虚拟 DOM | 编译期优化 + 精确依赖 |
| 逻辑复用 | 自定义 Hook | 组合式函数 |
| 样式隔离 | 需方案（CSS Modules 等） | `scoped` 内置 |
| 生态 | 由社区拼装 | 官方提供路由与状态库 |
| 心智负担 | 「为什么又渲染了」 | 「为什么没更新」 |

::: warn 两边的典型 bug 完全不同
Vue 的坑多是「响应式丢了，界面没更新」；React 的坑多是「渲染太多次，或者闭包里拿到旧值」。不要用 Vue 的经验去猜 React 的行为。
:::

## 适合与不适合

| 场景 | 适合度 | 说明 |
| --- | --- | --- |
| 中后台管理系统 | 极高 | 生态最全，招人最容易 |
| 内容站 / SEO 站点 | 高 | Next.js 提供 SSR 与 SSG |
| 大型复杂交互应用 | 极高 | 状态模型清晰、可测试 |
| 跨端（RN） | 高 | React Native 生态成熟 |
| 移动端 H5 | 中高 | 可用，但框架选择更多 |
| 极简页面 / 静态页 | 中 | 上手成本高于纯 HTML |
| 性能极度敏感的计算可视化 | 中 | 需要考虑绕开重渲染 |

## 学习路线

```text title="按投入产出排序"
第 1 周  脚手架、JSX、组件与 props
第 2 周  state、渲染模型、useEffect
第 3 周  Hooks 全解、自定义 Hook
第 4 周  性能优化、数据请求、状态管理
第 5 周  路由、表单
第 6 周  工程化、测试、TypeScript
第 7 周  Fiber 原理、RSC 与 Next
长期     模式、坑与速查
```

三条建议：

1. **先接受「渲染就是重新执行函数」。** 前两周所有困惑（为什么数据是旧的、为什么加个 `console.log` 打印两次）都能用这句话解释。
2. **不要一开始就上状态库。** `useState` + 状态提升能覆盖大多数页面，复杂度上来再引入 Zustand 或 TanStack Query。
3. **读懂每次渲染的快照。** 闭包、依赖数组、`setState` 的批量更新，本质都是「这次渲染拿到了什么值」。

## 小结

- React 只做视图层：组件、渲染、调度，其余交给生态选择。
- 核心是声明式渲染：界面由状态推导，状态变化触发重新渲染。
- React 19 的重头是 Actions、`use`、Server Components 与 React Compiler。
- 严格模式的双调用是开发期特性，用来暴露不纯的副作用。
- 与 Vue 相比，React 手动触发更新、组件级重渲染，坑的形态完全不同。
- 中后台、复杂交互、内容站（配 Next）都合适；纯静态页成本偏高。
- 学习时先建立「渲染即函数执行」的心智模型，再学 Hooks 细节。
- 不要急着引入状态库，`useState` 加状态提升能撑很久。
