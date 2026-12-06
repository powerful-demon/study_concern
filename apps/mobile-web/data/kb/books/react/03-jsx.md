打开浏览器开发者工具，把构建产物翻到组件所在的那一段，经常会看到这样一行：`return jsx("button", { className: "btn", children: "保存" })`。源码里写的明明是 `<button className="btn">保存</button>`，`import` 列表里也找不到 `jsx` 这个名字。这类困惑大多来自同一个误解——把 JSX 当成 React 提供的模板语言。它更像编译器扩展出来的语法糖，渲染成函数调用，和 `React.createElement` 属于同一类东西（React 19 之后构建工具默认使用自动运行时的 `jsx()`）。

## JSX 到底是什么

浏览器不认识 JSX，打包器在转译阶段就把它改写成函数调用。理解这一层，很多规则会从「必须记住」变成「自然推导」。

```jsx title="Compiled.jsx"
// 源码
const Title = () => <h1 className="t">你好</h1>;

// 经典运行时：显式依赖 React 变量
import React from "react";
const Title1 = () =>
  React.createElement("h1", { className: "t" }, "你好");

// 自动运行时（React 17+ 默认）：从 react/jsx-runtime 引入
import { jsx as _jsx } from "react/jsx-runtime";
const Title2 = () => _jsx("h1", { className: "t", children: "你好" });
```

产物结构几乎一致，第一个参数是类型，分三种情况：`<div />` 传字符串 `"div"`；`<Title />` 传变量 `Title`；`<A.B />` 传成员访问的结果。第二参数也不是原样照搬：`className` 会被保留（React 自己认识这个键），`style` 传进去的是对象，`key` 在创建元素时就被 React 抽走，运行时 `props` 里读不到。

| 源码写法 | 第一参数 | 说明 |
| --- | --- | --- |
| `<div />` | `"div"` 字符串 | 原生标签，小写开头 |
| `<Title />` | 变量 `Title` | 自定义组件，大写开头 |
| `<A.B />` | `A.B` | 成员访问，取到的就是变量 |

::: tip 为什么能直接在 JSX 里写变量
既然 JSX 会被编译成参数列表，花括号里的表达式就是函数参数位置的普通 JavaScript，能访问当前作用域的一切（闭包），也能随意嵌套 `map`、三元、模板字符串。没有模板引擎那种独立作用域的概念。
:::

## 表达式插值：花括号里能放什么

花括号里只放得下**表达式**，放不下**语句**。表达式有值，语句没有值，这个区别决定了 `if`、`for`、`switch` 都不能直接写进去。

```jsx title="Expr.jsx"
const name = "Ada";
const user = { age: 36, tags: ["a", "b"] };

// 可以：调用、运算、成员访问、三元、逻辑、模板字符串
const v1 = <p>{name.toUpperCase()}</p>;
const v2 = <p>{user.age * 2}</p>;
const v3 = <p>{user.tags.length ? "有标签" : "无标签"}</p>;
const v4 = <p>{`${name} (${user.age})`}</p>;

// 不行：这些是语句，没有值
// { if (user.age > 18) return <p>成年</p>; }
// { for (const t of user.tags) { ... } }
```

需要语句时，把它挪到 JSX 外面：在函数体里先算好，再把结果放进花括号。这是 React 中最常见的「提前算好」习惯。还有几条容易踩的细节：花括号里放 `null`、`undefined`、`false`、`true` 什么都不渲染，这正是 `&&` 与三元能工作的原因，但 `0` 和 `""` 会原样显示；对象不能直接渲染（会抛错），数组可以，并会被自动展开；JSX 文本里的换行与缩进会被压缩，想保留空格就写 `{" "}` 或 `&nbsp;`；属性用双引号时是字面字符串，要传变量就写 `className={x}`。

| 写进花括号的值 | 渲染结果 |
| --- | --- |
| 字符串、数字 | 原样显示（数字 `0` 会显示 `0`） |
| `null`、`undefined`、`false`、`true` | 什么都不显示 |
| 元素、元素数组 | 渲染成对应的 DOM 节点 |
| 普通对象 | 抛错 Objects are not valid as a React child |
| 函数 | 不渲染，容易静默漏掉内容 |

## 常见陷阱清单

从普通 HTML 迁移过来的人，第一小时几乎必然撞上其中一条。它们的共同原点都是「JSX 是 JS 表达式，不是 HTML」。

```jsx title="Pitfalls.jsx"
// 1. class 是保留字 → className
<div className="field" />

// 2. for 是保留字 → htmlFor
<label htmlFor="email">邮箱</label>

// 3. style 必须是对象，且键名用驼峰
<div style={{ background: "#eee", fontSize: 14 }} />

// 4. 没有子元素的自定义组件也要闭合
<Icon name="x" />

// 5. 必须只有一层根节点，或者用 Fragment 包起来
<>
  <h2>标题</h2>
  <p>正文</p>
</>

// 6. 注解写在花括号里的块注释中
<div>
  {/* 这里是一段注释 */}
  <span>{/* 也可以放在这里 */}</span>
</div>
```

| HTML 写法 | JSX 写法 | 原因 |
| --- | --- | --- |
| `class="a"` | `className="a"` | `class` 是 JS 保留字 |
| `for="id"` | `htmlFor="id"` | `for` 是 JS 保留字 |
| `style="..."` | `style={{...}}` | 对象便于合并与类型检查 |
| `<br>` | `<br />` | 解析器无法靠上下文猜闭合 |
| `onclick="f()"` | `onClick={f}` | 事件值是函数不是字符串 |
| `tabindex` | `tabIndex` | JSX 属性统一驼峰 |
| `<!-- 注释 -->` | `{/* 注释 */}` | HTML 注释不是 JS 表达式 |

<></> React 16 之后，未知属性会被原样透传到 DOM，所以 `data-*`、`aria-*` 一直可用；React 19 又允许任意字符串值属性直接通过，但 `class`、`for` 这类保留字仍然必须换成 `className`、`htmlFor`。

## 条件渲染的四种写法

四种写法都能跑，差别在可读性与边界行为。判断标准不是「哪种更高级」，而是这一屏里条件有多复杂。

```jsx title="Conditional.jsx"
function Status({ user, loading }) {
  // ① 提前返回：分支互斥、条件简单时最清楚
  if (loading) return <p>加载中…</p>;
  if (!user) return <p>请先登录</p>;

  // ② 变量：多分支、需要复用同一个结果
  let badge;
  if (user.role === "admin") badge = "管理员";
  else if (user.role === "editor") badge = "编辑";
  else badge = "访客";

  return (
    <div>
      {/* ③ &&：有就渲染，适合单个可选元素 */}
      {user.avatar && <img src={user.avatar} alt="" />}
      {/* ④ 三元：二选一，两边都是元素 */}
      {user.online ? <Dot color="green" /> : <Dot color="gray" />}
      <span>{badge}</span>
    </div>
  );
}
```

| 写法 | 适合 | 不适合 |
| --- | --- | --- |
| 提前返回 `if` | 整块内容互斥、分支超过两个 | 返回结构不同导致重复布局 |
| 变量 + `if/else` | 分支多、只决定一段文字或类名 | 逻辑散落在 JSX 中间 |
| `&&` | 可选元素出现或不出现 | 左侧可能是 `0` 或 `""` |
| 三元 | 两边都是元素、二选一 | 嵌套两层以上，可读性骤降 |

`&&` 的那个坑值得单独说。它的规则是「左侧真则返回右侧」，所以左侧为 `0` 时返回 `0` 本身，React 会把 `0` 当成文本渲染出来。`""` 更隐蔽，它什么都不渲染，但依赖其他条件掩盖。

```jsx title="ZeroTrap.jsx"
const list = [];
// 想表达「有数据就显示条数」，实际渲染出一个 0
<p>{list.length && `共 ${list.length} 条`}</p>

// 三种修法，任选其一
<p>{list.length > 0 && `共 ${list.length} 条`}</p>
<p>{list.length ? `共 ${list.length} 条` : null}</p>
<p>{Boolean(list.length) && `共 ${list.length} 条`}</p>
```

::: danger 判断条件先想清楚空值
`undefined`、`null`、`false`、`NaN` 都不会渲染，`0` 和 `""` 会。凡是 `&&` 左侧是 `.length`、`?.` 链式取值或数值运算的地方，都要停下来问一句：这个表达式可能为 `0` 吗。
:::

## 列表与 key

渲染列表要用 `map`，因为它返回新数组；`forEach` 返回 `undefined`，拿去做子节点会抛错。真正需要动脑的是 `key`。

```jsx title="List.jsx"
function TodoList({ items, onToggle }) {
  return (
    <ul>
      {items.map((it) => (
        <li key={it.id}>
          <label>
            <input
              type="checkbox"
              checked={it.done}
              onChange={() => onToggle(it.id)}
            />
            {it.text}
          </label>
        </li>
      ))}
    </ul>
  );
}
```

`key` 是 React 在「同一层级的兄弟节点之间」做身份匹配的标记。它不属于 props，组件内部读不到；它只在兄弟姐妹之间比较，父节点不同作用域就不同。对账时 React 先按 key 找旧节点，找不到就新建，找到了就复用（保留 DOM 和状态）。

为什么索引不适合当 key：索引只描述位置，不描述身份。在列表头部插入一项时，所有索引整体错位，React 会认为每一行都还是「原来那一行」，于是把旧状态塞给了新内容。输入框里的文字、复选框的勾选、展开状态都会跟错行。

```jsx title="IndexKeyBug.jsx"
// 错误：用索引当 key
{items.map((it, i) => <Row key={i} item={it} />)}

// 正确：用稳定且唯一的业务 id
{items.map((it) => <Row key={it.id} item={it} />)}

// 数据本身没有 id 时，在数据进入前端时补一个
const withId = (text) => ({ id: crypto.randomUUID(), text });
```

列表完全静态（渲染一次再也不变）、或者只渲染纯文本、或者列表会整体重建时，索引 key 没有实际危害。但只要列表项上有 `useState`、`useRef`、输入框、`<details>` 展开状态，就必须换成稳定 id。

另一个和 key 相关的技巧：给组件 `key` 换一个值，React 会把它当成全新组件，卸载重建，状态全部初始化。切换用户时清空表单就靠它，第 05 章会再讲。

```jsx title="ResetByKey.jsx"
// editingId 变了，表单就整体重挂载，输入框自然清空
<ProfileForm key={editingId} userId={editingId} />
```

## 事件绑定

JSX 的事件处理写法和 HTML 属性几乎一样，但本质完全不同：传的是函数值，不是字符串，也没有 `this` 的概念。

```jsx title="Events.jsx"
const save = () => console.log("保存");

// 传函数引用：点击时才调用
<button onClick={save}>保存</button>

// 传箭头函数：需要额外参数时用这个
<button onClick={() => save(user.id)}>保存</button>

// 立刻调用：渲染期间就跑完了，onClick 拿到的是返回值
<button onClick={save()}>保存（错误）</button>
```

`e.preventDefault()` 在 React 里照样有效，因为事件被包装成了合成事件对象。派生值应当从参数里取：`onChange={(e) => setText(e.target.value)}`。

`this` 的问题与 JSX 无关，它来自类组件：类方法要靠 `bind` 或箭头函数字段绑定，写 `onClick={this.handle}` 会丢失 `this`。函数组件里没有 `this`，自然没有这层问题。

关于事件委托，需要纠正一个流传很广的说法：React 16 把事件挂在 `document` 上，React 17 起改成挂在根容器上（`createRoot` 传入的那个元素）。改根容器是为了让多个 React 版本共存、也让事件更容易嵌进微前端。这意味着在 React 根之外的 DOM 上直接调 `stopPropagation()` 依然能阻断冒泡到根。

::: warn 事件函数里读到的是那一次渲染的值
事件处理函数是闭包，它捕获的是当次渲染看到的状态；同一次渲染里的事件函数只会看到那次渲染的状态值。第 05 章的「状态快照」会解释这条规则背后的原因。
:::

## 受控与非受控输入

第一次写输入框，最容易写的是 `defaultValue`，因为它和传统 HTML 的 `value` 感觉一样。这是非受控输入：DOM 自己保存值，React 只在第一次挂载时写入初始值。

```jsx title="Inputs.jsx"
// 非受控：值存在 DOM 里，需要时用 ref 读
const ref = useRef(null);
<input ref={ref} defaultValue="初始值" />; // 读值：ref.current.value

// 受控：值存在 React 状态里，每次输入都 setState
const [text, setText] = useState("初始值");
<input value={text} onChange={(e) => setText(e.target.value)} />;
```

受控输入是默认姿势，因为值只有一处真相，方便联动校验、格式化、重置。忘记写 `onChange` 时会出现「输入框打不进字」的现象，原因就是 `value` 被钉死在初始值上，每次输入都被 React 改回去。

::: ok 默认选受控，只在不需要联动时用非受控
受控是默认姿势，因为值只有一处真相，方便联动校验、格式化、重置。文件上传、一次性的搜索框这类不需要即时联动的场景，用非受控 + `useRef` 读值反而更省事。第 12 章会系统讲表单。
:::

## 组件命名与文件组织

组件名必须以大写字母开头，这是硬性约束而不是风格偏好。编译器看到小写标签会当成原生标签字符串，于是 `<title />` 生成 `<title>` 元素而不是调用 `Title` 组件。

```text title="Naming"
src/
  components/
    Button.jsx          # 一个文件一个组件，默认导出
    UserCard.jsx
    Tabs.jsx            # 复合组件主体
    tabs/Item.jsx       # 子组件放同名目录
  hooks/
    useToggle.js        # Hook 文件以小写 use 开头
```

约定不必严格统一，但三条要守住：组件文件大写开头；Hook 文件小写 `use` 开头；一个文件默认导出一个组件。

## 注入 HTML、XSS 与 Fragment

有些内容必须作为 HTML 渲染，比如后台富文本。React 默认全部转义：普通花括号里的字符串会被转义，`<` 显示成 `&lt;`。要渲染真实 HTML 就必须显式调用 `dangerouslySetInnerHTML`，名字里的 dangerously 是刻意的提醒。

```jsx title="RichText.jsx"
// React 会转义，页面显示一段标签文本
<div>{userBio}</div>;

// 显式注入 HTML，必须包一层 {{ __html }}
<div dangerouslySetInnerHTML={{ __html: trustedHtml }} />;

// 必须清洗：任何拼进去的变量都携带 XSS 风险
const safe = DOMPurify.sanitize(serverHtml);
return <article dangerouslySetInnerHTML={{ __html: safe }} />;
```

::: danger 注入内容必须可信或经过清洗
`dangerouslySetInnerHTML` 没有内置过滤。用户输入、URL 参数、第三方接口返回的 HTML 都必须先用 DOMPurify 之类的库清洗，也禁止把 `javascript:` 之类的 URL 放进 `href` 或 `src`。
:::

单个根节点的要求来自函数返回值必须是单个元素。多包一层 `<div>` 会引入多余 DOM 层级，影响 Flex/Grid 布局，这时用 Fragment：短语法 `<></>` 不能带任何属性；需要 key 时必须写 `<Fragment key={id}>`，列表循环里成组的元素（比如一对 `<dt>`/`<dd>`）只能这样包。需要分组时先想想有没有现成语义标签可用：列表用 `<ul>`/`<li>`，表格行用 `<tr>`，它们既免了 Fragment，也让无障碍树更完整。

```jsx title="Fragments.jsx"
// 完整语法：需要 key 时必须用它
<dl>
  {pairs.map(([k, v]) => (
    <Fragment key={k}>
      <dt>{k}</dt>
      <dd>{v}</dd>
    </Fragment>
  ))}
</dl>
```

## 小结

- JSX 是语法糖，编译后就是 `jsx()` 或 `React.createElement()` 的函数调用，不是模板引擎。
- 花括号里只能放表达式，语句要提前算好再放进去；`null`/`false` 不渲染，`0`/`""` 会渲染。
- `className`、`htmlFor`、`style` 对象、自闭合、单根节点、`{/* */}` 注释是迁移时的高频坑。
- 条件渲染按复杂度选写法：互斥用提前返回，分支多用变量，可选元素用 `&&`（注意 `0`），二选一用三元。
- `key` 是兄弟节点间的身份标记，只在同层比较，业务 id 优于索引；换 key 可以强制重置组件。
- React 17 起事件委托挂在根容器上；函数组件没有 `this`，要传函数引用而不是调用结果。
- `value` + `onChange` 是受控，`defaultValue` 是非受控；组件名必须大写。
- `dangerouslySetInnerHTML` 只在内容可信或清洗后使用，`<></>` 不能带 key。
