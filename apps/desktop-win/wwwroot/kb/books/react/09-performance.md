一个后台管理页，右上角有一个实时更新的「在线人数」小数字。它每两秒变化一次，而每次变化，页面正中的一张两万行数据表格都会整体闪烁一下。表格数据、筛选条件、折叠状态全都没变。开发者认为是表格太慢，接入虚拟滚动后闪烁依旧——问题根本不在表格的渲染耗时，而在于**它被渲染了**。

## 先诊断，再动手

性能问题分两类，对应的手段完全不同：

- **渲染得慢**：某次渲染本身耗时过长，例如一次性渲染两万行、在渲染中做同步的深拷贝。
- **渲染得太多**：渲染本身不慢，但发生了太多不必要的渲染，例如上面每两秒一次的全局重渲染。

React DevTools 的 Profiler 面板可以录制一段交互，给出每次提交的火焰图。打开「设置 → Profiler → Record why each component rendered while profiling」，每个组件旁会显示重渲染原因：`Props changed`、`State changed`、`Context changed`、`Parent rendered`。这一栏通常比耗时更有价值。

```jsx title="measured-panel.jsx"
import { Profiler, useCallback, useState } from 'react';

// 在组件树中放一个 Profiler，收集真实用户交互的耗时
function onRender(id, phase, actualDuration, baseDuration) {
  if (import.meta.env.DEV && actualDuration > 16) {
    console.warn(`[${phase}] ${id} 耗时 ${actualDuration.toFixed(1)}ms` +
      `，基线 ${baseDuration.toFixed(1)}ms`);
  }
}

export function MeasuredPanel({ rows }) {
  const [filter, setFilter] = useState('');
  const onFilter = useCallback((e) => setFilter(e.target.value), []);
  return (
    <Profiler id="panel" onRender={onRender}>
      <input value={filter} onChange={onFilter} />
      <Table rows={rows} filter={filter} />
    </Profiler>
  );
}
```

`actualDuration` 是本次提交实际耗时，`baseDuration` 是不带缓存时的估算值。两者差距很大，说明记忆化生效了；两者都很大，说明计算本身重。开发环境与生产构建的耗时差别巨大，所有结论都应在生产构建下复核。

::: tip 先量再改
优化前先回答三个问题：卡顿发生在哪个交互上？是每次交互都慢，还是只在数据量大时慢？Profiler 里火焰图最宽的是哪个组件？回答不了这三个问题就开始加 `memo`，是在用代码复杂度换心理安慰。
:::

## 重渲染的三个来源

组件重渲染只有三种触发原因，对照 Profiler 给出的原因逐一定位：

| 来源 | 表现 | 典型对策 |
| --- | --- | --- |
| 自身状态变化 | 用户操作后该组件自身耗时 | 拆小状态、`startTransition` |
| 父组件重渲染 | 父组件状态变化，子树全部重渲 | `memo`、下沉状态、children |
| Context 变化 | 所有消费该 Context 的组件重渲 | 拆分 Provider、选择器式状态库 |

第三种最容易误判：消费组件离 Provider 很远，代码里也看不到 props 变化，但 `value` 一变，所有 `useContext` 的组件都会重渲染。尤其当 `value` 写成内联对象 `<C.Provider value={{ user, setUser }}>` 时，父组件每次渲染都会产生新对象，消费方就跟着重渲染。

## React.memo 的条件与失效原因

`React.memo` 让组件在 props **浅比较**相等时跳过渲染：比较的是每个 prop 的引用，而不是内容。所以对象、数组、函数只要引用变了，比较就失败。

```jsx title="memo-broken.jsx"
import { memo } from 'react';

// 即便包了 memo，这个组件的对比仍然会失败
const Row = memo(function Row({ item, onSelect }) {
  return <li onClick={() => onSelect(item.id)}>{item.name}</li>;
});

function List({ items, onSelect }) {
  // 每次渲染都新建的数组，传入后浅比较必然不等
  const visible = items.filter((i) => i.visible);
  return (
    <ul>
      {visible.map((item) => (
        // onSelect 稳定，但下面三处都会让 memo 失效
        <Row
          key={item.id}
          item={item}
          onSelect={(id) => onSelect(id)}
          style={{ padding: 8 }}
        />
      ))}
    </ul>
  );
}
```

失效原因可以归为四类，排查时逐个过一遍：

1. 传了内联函数 `onClick={() => ...}`：每次渲染都是新函数。
2. 传了内联的对象或数组 props。
3. 传了每次重新计算的结果 `items.filter(...).map(...)`，没有 `useMemo`。
4. 传了 `children`，而父组件在渲染时创建了新的元素——元素对象每次都是新的。

::: warn memo 不是免费的
`memo` 会在每次父组件渲染时增加一次浅比较；如果组件只渲染几个 DOM 节点，比较的成本可能高于渲染本身。它真正的战场是「渲染昂贵」或「数量众多」的组件：图表、富文本、长列表的行。
:::

## useMemo 与 useCallback 配合 memo 的正确姿势

正确的顺序是：**先确认子组件被 `memo` 包裹，再确保传给它的每个 prop 引用稳定**。除此之外的 `useCallback` 大多没有收益。

```jsx title="memo-correct.jsx"
import { memo, useCallback, useMemo, useState } from 'react';

const Row = memo(function Row({ item, onSelect }) {
  return <li onClick={() => onSelect(item.id)}>{item.name}</li>;
});

const rowStyle = { padding: 8 };   // 模块级常量，引用天然稳定

export function List({ items, tags }) {
  const [activeTag, setActiveTag] = useState('all');
  // 计算结果是 memo 子组件的 prop，值得缓存
  const visible = useMemo(
    () => items.filter((i) => activeTag === 'all' || i.tag === activeTag),
    [items, activeTag],
  );
  // 同样被 memo 子组件消费，值得缓存
  const onSelect = useCallback((id) => console.log('选中', id), []);
  const tagList = useMemo(() => tags.join(' / '), [tags]);

  return (
    <>
      <p>{tagList}</p>
      <ul>
        {visible.map((item) => (
          <Row key={item.id} item={item} onSelect={onSelect} />
        ))}
      </ul>
    </>
  );
}
```

这里每个缓存都有明确的下游：`visible` 是 `.map` 的输入；`onSelect` 与 `rowStyle` 是 `Row` 的 prop；`tagList` 是字符串（缓存它其实没必要，这里只是说明书写的对称性——真正的原则是「不为缓存而缓存」）。若把 `onSelect` 改成 `rowStyle`，把 `useCallback` 去掉，效果完全一样。

还有一个容易被忽略的事实：`setState` 的更新函数形式 `setX((v) => v + 1)` 不依赖外部变量，可以放心省略依赖；而 `setX(x + 1)` 依赖 `x`，必须写进依赖数组。

## 用组合阻断重渲染

比 `memo` 更根本的手段是调整组件结构：让频繁变化的状态**不包裹**昂贵的子树。

**状态下沉**：把 `count` 放到真正使用它的子组件里，父组件不再因为 `count` 而重渲染。

**children 作为 props**：父组件重渲染时，`children` 的元素对象虽然会重新创建，但只要它作为 prop 传给一个 `memo` 组件，且引用稳定，子树就不会重渲染。更稳妥的做法是把昂贵子树作为 props 从更高层传下来：

```jsx title="children-as-props.jsx"
import { memo, useState } from 'react';

const ExpensiveChart = memo(function ExpensiveChart({ data }) {
  console.log('图表渲染');
  return <Chart data={data} />;
});

function LayoutShell({ header, children }) {
  const [sidebarOpen, setSidebarOpen] = useState(false);
  return (
    <div className="shell">
      <button onClick={() => setSidebarOpen((v) => !v)}>目录</button>
      {sidebarOpen && <nav>{header}</nav>}
      {/* Shell 重渲染时，children 是外部创建的元素 */}
      <main>{children}</main>
    </div>
  );
}

export function App({ data }) {
  // 由 App 创建，Shell 的重渲染不会重新创建这棵树
  const chart = <ExpensiveChart data={data} />;
  return (
    <LayoutShell header={<h1>报表</h1>}>
      {chart}
    </LayoutShell>
  );
}
```

在上面的结构里，切换侧边栏只会让 `LayoutShell` 重渲染，`chart` 元素由 `App` 创建并原样传入，引用没变；`ExpensiveChart` 又包了 `memo`，因此完全跳过。这种「组件作为 props 传递」的模式，比在每个组件外面套 `memo` 更治本。

## 列表：key 与虚拟滚动

列表是最常见的性能热点，两条规则几乎覆盖全部：

- **key 必须稳定且唯一**：用业务 id，不要用数组下标（插入、删除、排序时会导致状态错位与多余重建），更不要用 `Math.random()`（每次都重建整个列表）。
- **长列表要虚拟化**：只渲染可视区域内的行。

虚拟化的原理很朴素：拿到容器高度与每行高度，换算出可视区间 `[start, end]`，只渲染这个区间（加几行缓冲），用绝对定位把行放到正确的位置，再用一个高度等于 `总行数 × 行高` 的占位元素撑开滚动条。

```jsx title="key-matters.jsx"
// 数组渲染用 id 作为 key：不要用 index
export function Members({ list }) {
  return (
    <ul>
      {list.map((m) => (
        <li key={m.id}>{m.name}</li>
      ))}
    </ul>
  );
}

// 可编辑列表：key 必须跟随数据本身，否则输入框状态会串行
export function Editable({ rows, onEdit }) {
  return rows.map((row) => (
    <input key={row.id} defaultValue={row.title}
      onChange={(e) => onEdit(row.id, e.target.value)} />
  ));
}
```

可编辑列表里，输入框的内部 DOM 值由 `defaultValue` 管理。把 key 换成 `index` 后，删除第一行时，第二个输入框会「继承」第一个输入框的 DOM 实例与其中已输入的内容，用户看到的是自己刚写的文字忽然跳到了别人身上。这类问题在开发环境不一定报错，但一定会在生产环境中被用户遇到。

```jsx title="virtual-list.jsx"
import { FixedSizeList } from 'react-window';

// 两万行数据，只挂载可视约 20 行
export function VirtualTable({ rows }) {
  return (
    <FixedSizeList
      height={600}
      itemCount={rows.length}
      itemSize={40}
      width="100%"
      overscanCount={5}
    >
      {({ index, style }) => (
        <div style={style} role="row">
          {rows[index].name}
        </div>
      )}
    </FixedSizeList>
  );
}
```

`react-window` 把上述换算封装好，`overscanCount` 决定缓冲行数（滚动时提前渲染，避免白边）。虚拟化的代价是：行高必须可预测、行内不能做依赖布局的异步测量、行组件会被频繁复用因而必须无状态（状态需要提到列表外层按 id 索引）。另外，浏览器自带的 Ctrl+F 查找、打印、全选都只能看到已挂载的行，需要额外处理。

最近两年更常见的做法是配合 TanStack Virtual 或框架内置的列表组件，思想相同：**让 DOM 节点的数量与可视区域相关，而与数据总量无关**。

::: tip 先看列表规模
几百行以内，普通的 `.map` 通常完全够用，虚拟化带来的复杂度不划算。判断阈值可以看单行渲染成本：每行含图片或复杂子组件时，一两百行就值得虚拟化；纯文本行则几千行也没问题。
:::

## Context 拆分与选择器式状态

当 Context 的值频繁变化时，所有消费方都会重渲染，无论是否用到变化的字段。处理方式按侵入性从小到大排列：

1. **拆成多个 Provider**：`UserContext`、`ThemeContext`、`CartContext` 分开，变化互不影响。
2. **把 value 稳定化**：用 `useMemo` 包裹 value 对象，避免因父组件重渲染而产生新对象。
3. **拆成「状态 Context」与「动作 Context」**：读取动作的组件不随状态变化重渲染。
4. **改用选择器式状态库**：Zustand 的 `useStore(s => s.count)` 只在选中的切片变化时重渲染。

```jsx title="split-context.jsx"
import { createContext, use, useMemo, useState } from 'react';

const ThemeContext = createContext('light');
const ThemeActions = createContext(null);

export function ThemeShell({ children }) {
  const [theme, setTheme] = useState('light');
  const actions = useMemo(() => ({
    toggle: () => setTheme((t) => (t === 'light' ? 'dark' : 'light')),
    set: setTheme,
  }), []);
  // actions 恒定，消费它的组件不随 theme 重渲染
  return (
    <ThemeActions value={actions}>
      <ThemeContext value={theme}>{children}</ThemeContext>
    </ThemeActions>
  );
}

// 只读动作、不关心主题的组件：theme 变化时不会重渲染
function ThemeToggle() {
  const { toggle } = use(ThemeActions);
  return <button onClick={toggle}>切换主题</button>;
}

// 只读主题的组件：随 theme 变化重渲染，但不会多做其他事
function Preview() {
  const theme = use(ThemeContext);
  return <div className={`preview ${theme}`} />;
}
```

服务端渲染时还需要注意：`useMemo` 里的对象在两端各创建一次，若参与输出 HTML，需保证两端结果一致。这里只为提供稳定的引用，不参与序列化，因此没有这个顾虑。

两个 Provider 的嵌套顺序无关紧要，但「状态与动作分离」这个思路值得记住：状态变化的频率通常远高于动作本身。

## 代码分割：按路由与交互切分

首屏体积过大造成的「白屏久、可交互晚」，和重渲染是两回事，需要另一套手段：`React.lazy` + `Suspense` 把非首屏代码拆成独立 chunk。

```jsx title="lazy-routes.jsx"
import { lazy, Suspense, useState } from 'react';

const ReportPage = lazy(() => import('./ReportPage'));
const SettingsPage = lazy(() => import('./SettingsPage'));

export function Router({ route }) {
  return (
    <Suspense fallback={<Skeleton />}>
      {route === 'report' && <ReportPage />}
      {route === 'settings' && <SettingsPage />}
    </Suspense>
  );
}

// 在组件外创建一次，避免每次渲染都生成新组件
const ExportDialog = lazy(() => import('./ExportDialog'));
const loadExport = () => import('./ExportDialog');

export function ExportBar() {
  const [open, setOpen] = useState(false);
  return (
    <>
      {/* 悬停时提前发起请求，点击时通常已就绪 */}
      <button onMouseEnter={loadExport} onClick={() => setOpen(true)}>
        导出
      </button>
      {open && (
        <Suspense fallback={<p>加载中…</p>}>
          <ExportDialog onClose={() => setOpen(false)} />
        </Suspense>
      )}
    </>
  );
}
```

切分的粒度判断标准是「用户何时需要它」：路由级几乎总是值得；弹窗、编辑器、图表库这类只在特定交互中出现的重依赖也值得。不要把所有小组件都拆开——过多的 HTTP 请求会让加载瀑布变长。构建产物分析（`rollup-plugin-visualizer` 之类）能直观看出哪个包占了主要体积。

::: note 预加载
`import()` 返回的 Promise 可以缓存，交互前几秒（例如 hover 时）提前触发 `import('./ExportDialog')`，正式点击时模块已在缓存中，感知上几乎无延迟。
:::

## startTransition 让输入不卡

输入框本身总是很轻，但它触发的派生渲染可能很重（过滤大列表、重绘图表）。如果这些重渲染和输入在同一优先级，用户就会感到输入迟滞。`startTransition` 把非紧急更新降级，让输入保持流畅。

```jsx title="urgent-input.jsx"
import { startTransition, useState } from 'react';

export function FilterableTable({ rows }) {
  const [keyword, setKeyword] = useState('');
  const filtered = rows.filter((r) => r.name.includes(keyword));

  // 把产生结果的这次更新标记为过渡，让 React 可以打断它
  const onChange = (e) => {
    const value = e.target.value;
    startTransition(() => setKeyword(value));
  };

  return (
    <>
      <input value={keyword} onChange={onChange} />
      <Table rows={filtered} />
    </>
  );
}
```

这段代码有一个隐藏的缺陷：`keyword` 同时驱动输入框和结果，把 `setKeyword` 包进过渡，输入框的值也一起变成了非紧急更新，光标位置可能跟不上输入。真正稳妥的写法是拆分状态，让紧急更新与过渡更新落在不同的状态上。

```jsx title="split-state.jsx"
import { startTransition, useState } from 'react';

export function SplitTable({ rows }) {
  const [input, setInput] = useState('');     // 紧急：驱动输入框
  const [keyword, setKeyword] = useState(''); // 过渡：驱动结果
  const filtered = rows.filter((r) => r.name.includes(keyword));

  const onChange = (e) => {
    const value = e.target.value;
    setInput(value);
    startTransition(() => setKeyword(value));
  };
  return (
    <>
      <input value={input} onChange={onChange} />
      <Table rows={filtered} />
    </>
  );
}
```

只有当紧急更新与过渡更新是**两个不同的状态**时，优先级才真正分离。`useDeferredValue` 把这一点做得更自然：传入的原始值保持紧急，返回的延迟值自动用于非紧急渲染。

::: note 与 useDeferredValue 的取舍
`startTransition` 适合「触发更新的时机明确，且能区分紧急与非紧急状态」的场景，例如切换页签后加载重内容；`useDeferredValue` 适合「已经有一个值，只想让它的消费方慢一点跟上」的场景，例如输入过滤。前者需要改动数据流，后者几乎零改动。
:::

## React Compiler 与手写 memo

React Compiler（2025 年发布稳定版）在构建时静态分析组件，自动插入等价的记忆化。它带来的实际影响是：

- 常规的派生计算、内联回调、内联对象**不再需要**手写 `useMemo`/`useCallback`，编译器会在安全的地方插入缓存。
- `React.memo` 依然有意义：编译器只优化组件**内部**，父组件重渲染时子组件是否跳过仍取决于 `memo`。不过，如果父组件传给子组件的 props 被编译器稳定住了，`memo` 命中率会显著提高。
- 编译器有严格的规则：组件必须是纯的、遵守 Hooks 规则、不在渲染期改外部变量。违反规则时编译器会保守地跳过该组件（可通过 lint 查看）。

迁移策略是渐进式的：先接入编译器并开启 lint，让它报告无法编译的组件；修掉这些违规；然后逐步删除不再必要的 `useMemo`。编译器不是万能药，它无法补救「一次渲染两万行」这类结构性问题。

::: key 优先级高的往往与 API 无关
实践中的收益排序通常是：修掉列表 key 与虚拟化 → 用组合把频繁变化的状态挪到小范围 → 拆分 Context → 代码分割 → 最后才是零散的 `memo` 与 `useMemo`。
:::

## 优化优先级清单

- **第一步：确认瓶颈**。在生产构建下用 Profiler 录制目标交互，记录最耗时的组件与重渲染原因。
- **第二步：结构问题**。状态是否放得太高？长列表是否没有虚拟化？key 是否稳定？页面是否把整个列表塞进一个组件？
- **第三步：重渲染范围**。用 children 作为 props、状态下沉、拆分 Context，而不是先套 `memo`。
- **第四步：必要的记忆化**。在确认「子组件被 memo 包裹且自身昂贵」之后，才为它稳定 props。
- **第五步：加载性能**。路由级代码分割、图片懒加载、分析构建产物。
- **第六步：交互流畅度**。把可中断的重计算交给 `startTransition` 或 `useDeferredValue`。
- **第七步：定期复核**。接入 React Compiler 或删除冗余缓存后，重新录制一次，避免优化随时间失效。

| 优化手段 | 主要解决 | 风险 / 成本 |
| --- | --- | --- |
| 虚拟滚动 | 渲染得慢（长列表） | 行复用、测量与可访问性成本 |
| 状态下沉 / children | 渲染得太多 | 需要重构组件结构 |
| `React.memo` | 父组件引发的重渲染 | 浅比较开销，props 稳定性难保证 |
| Context 拆分 | 全局状态引发的重渲染 | 组件需调整层级 |
| 代码分割 | 首屏与加载性能 | 请求数增加，需要预加载策略 |
| `startTransition` | 输入卡顿 | 只改优先级，不减少计算量 |

::: warn 不要为了「更快」牺牲正确性
最常见的翻车方式是把 `useMemo` 的依赖写漏，导致数据更新后界面不刷新。缓存的前提是依赖完整；如果某个依赖难以表达，通常说明应该把计算挪进 Hook，或改为在事件处理器中计算。
:::

## 小结

- 先分「渲染得慢」还是「渲染得太多」，用 DevTools Profiler 的渲染原因与 `<Profiler>` 的 `actualDuration` 定位，结论在生产构建下复核。
- 重渲染只有三个来源：自身状态、父组件重渲染、Context 变化，逐一对应不同手段。
- `React.memo` 做浅比较，内联函数、内联对象、未缓存的计算结果、新建的 children 都会让它失效。
- `useMemo`/`useCallback` 只在 props 传给 `memo` 子组件或作为其他 Hook 依赖时才有价值，先有 memo 再谈 callback。
- 把频繁变化的状态下沉到小范围，或用 children 作为 props 阻断重渲染，往往比到处包 `memo` 更有效。
- 列表用稳定 key 加虚拟滚动；Context 拆分状态与动作，必要时改用选择器式状态库。
- 代码分割解决加载性能，`startTransition` 解决输入流畅度，两者与重渲染优化互不替代。
- React Compiler 让手写 `useMemo`/`useCallback` 的需求大幅下降，但结构性问题仍须通过设计解决。
