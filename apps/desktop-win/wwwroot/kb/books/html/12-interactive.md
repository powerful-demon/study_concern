给"常见问题"栏写折叠面板时，很多人第一反应是引入组件库，或者自己维护 `isOpen` 状态、监听点击、切换 `hidden`、再补键盘事件。其实浏览器在十多年前就把这些都做完了：`<details>` 自带展开收起、键盘支持和读屏播报，一行脚本都不用。同样被忽略的还有 `<dialog>` 与 `popover`——模态框、backdrop、Esc 关闭、焦点陷阱，原生元素一次给全。代价是必须接受它的默认行为，以及知道它做不了什么。

## details 与 summary

`<details>` 是原生折叠容器，`<summary>` 是它唯一可见的那一行标题。点击 `summary` 展开或收起，键盘上按 Enter 或 Space 也能切换，读屏会播报"已展开/已折叠"和它的可访问名称。

```html title="faq.html"
<details>
  <summary>支持哪些浏览器？</summary>
  <p>支持近两年内发布的所有主流浏览器。</p>
</details>

<details open>
  <summary>数据保存在哪里？</summary>
  <p>可选本地存储或自建服务器。</p>
</details>
```

`open` 是布尔属性，写了就默认展开，它同时也是当前状态：脚本里用 `details.open = true` 直接改动，界面立刻响应。别把它写成 `open="false"`——有 `open` 属性就是展开。

### toggle 事件

展开或收起会派发 `toggle` 事件，`event.newState` 的值为 `'open'` 或 `'closed'`，它不冒泡，需要自己在 `details` 元素上监听。

```js title="faq.js"
const details = document.querySelectorAll('details');

details.forEach((el) => {
  el.addEventListener('toggle', (event) => {
    if (!el.open) return;
    console.log('展开：', el.querySelector('summary').textContent);
  });
});
```

`toggle` 与 `click` 的差别在于触发源：`details.open = true` 也会触发 `toggle`，而 `click` 不会。需要"无论从哪改状态都同步"的逻辑放在 `toggle` 里，只在用户操作时做事的逻辑放在 `click` 里。`toggle` 在 `open` 已经改变之后才派发，读 `el.open` 比读 `newState` 更稳妥。

### name 属性做手风琴

同一组 `<details>` 共享同一个 `name` 时，浏览器自动保证组内最多只有一个展开——这就是手风琴，不需要任何脚本。

```html title="accordion.html"
<div class="faq">
  <details name="faq">
    <summary>服务如何计费？</summary>
    <p>按调用次数计费，每月首 1000 次免费。</p>
  </details>
  <details name="faq">
    <summary>能否离线使用？</summary>
    <p>可以，桌面端支持离线缓存。</p>
  </details>
</div>
```

近两年的 Chrome、Edge、Safari、Firefox 都已支持 `name` 分组；更老的浏览器只是忽略它，多个面板可以同时展开，功能不会坏，这是可接受的渐进增强。必须支持旧浏览器时，才需要在 `toggle` 里手动关闭同组其它面板。

::: tip 折叠面板的标题写在哪
`<summary>` 的内容就是可访问名称，它本身也是可焦点元素。不要把标题写成 `<h3>` 而让 `summary` 只剩一个图标——键盘用户看到的是图标，读屏读到的也是图标。
:::

## dialog

`<dialog>` 是原生对话框容器，默认隐藏。`show()` 以非模态方式打开，`showModal()` 以模态方式打开——后者带来焦点陷阱、背景不可交互、`Esc` 关闭这一整套行为。

```html title="confirm.html"
<dialog id="confirmDialog" aria-labelledby="dlgTitle">
  <h2 id="dlgTitle">删除这条记录？</h2>
  <p>删除后无法恢复，确定继续吗？</p>
  <form method="dialog">
    <button value="cancel">取消</button>
    <button value="confirm">删除</button>
  </form>
</dialog>

<button type="button" id="askDelete">删除记录</button>
```

```js title="confirm.js"
const dialog = document.querySelector('#confirmDialog');

document.querySelector('#askDelete').addEventListener('click', () => {
  dialog.showModal();
});

dialog.addEventListener('close', () => {
  // returnValue 是被点按钮的 value
  if (dialog.returnValue === 'confirm') deleteRecord();
});
```

`<form method="dialog">` 是 `<dialog>` 专用写法：提交时**不发起请求**，而是关闭对话框，并把被点按钮的 `value` 写进 `dialog.returnValue`。`close` 事件无论通过按钮、`Esc` 还是脚本 `close()` 关闭都会触发，`Esc` 之前还会先派发 `cancel`；`dialog.close('ok')` 的参数同样会写进 `returnValue`。

### 模态框的行为与样式

`showModal()` 之后：焦点自动移入框内第一个可聚焦元素（有 `autofocus` 时移过去），Tab 循环被限制在框内，其余内容被 `::backdrop` 覆盖且不可交互。这些正是自定义模态框最常写错的部分。

```css title="dialog.css"
dialog::backdrop {
  background: rgb(15 23 42 / 55%);
  backdrop-filter: blur(2px);
}

dialog {
  max-width: min(32rem, calc(100vw - 2rem));
  border: 0;
  border-radius: 12px;
  padding: 1.5rem;
}
```

`::backdrop` 只在 `showModal()` 时出现，`show()` 打开时既没有遮罩也不阻止页面交互。`<dialog>` 默认不居中，需要 `margin: auto`；`width` 随内容撑开，`max-width` 要显式限制，否则窄屏上会溢出。

::: warn 关闭后记得归还焦点
原生对话框关闭后焦点通常回到打开它的按钮，但路由切换、按钮在关闭过程中被移除等情况会让焦点掉回 `<body>`。稳妥做法是打开前记住 `document.activeElement`，关闭时显式调 `trigger.focus()`。
:::

## popover 属性

`popover` 是把元素变成弹出层的全局属性：带 `popover` 的元素默认隐藏，由带 `popovertarget` 的按钮控制显隐，不需要脚本；层级自动位于页面顶层，不会被 `overflow: hidden` 或 `z-index` 裁掉。

```html title="popover.html"
<button type="button" popovertarget="helpCard">帮助</button>
<div id="helpCard" popover>
  <h3>快捷操作</h3>
  <p>按 <kbd>Ctrl</kbd> + <kbd>K</kbd> 打开命令面板。</p>
</div>

<button type="button" popovertarget="palette">命令面板</button>
<div id="palette" popover="manual">面板内容</div>
```

再次点击按钮会关闭弹层，点击页面其它位置（"轻点外部"）也会关闭，`aria-expanded` 的同步与焦点归还都由浏览器完成。`popover="auto"` 是默认值，特征是互斥：打开第二个 `auto` 弹层会关闭第一个，`Esc` 关闭、点外部关闭；`popover="manual"` 则两者都不会自动发生，生命周期完全交给脚本，适合按键才关闭的命令面板、拖拽中的浮层。

### 事件与定位

`beforetoggle` 与 `toggle` 成对出现：前者在状态改变之前、后者在之后，`event.newState` 与 `event.oldState` 可取 `'open'` 与 `'closed'`。需要拦截打开时用 `beforetoggle` 并调用 `preventDefault()`。

```js title="popover-events.js"
const card = document.querySelector('#helpCard');

card.addEventListener('beforetoggle', (event) => {
  if (event.newState !== 'open') return;
  if (!isSignedIn()) event.preventDefault(); // 未登录不弹
});
```

`popover` 只解决"在最上层显示"，不解决"贴着按钮显示"。定位要么在打开后读取按钮的 `getBoundingClientRect()` 再设置弹层的 `left`、`top`，要么使用定位锚点（anchor positioning），后者浏览器支持仍有限。

`popover` 与 `dialog` 的定位完全不同，语义也不一样：

| 对比项 | `<dialog>` + `showModal()` | `popover="auto"` |
| --- | --- | --- |
| 背景是否可交互 | 否，被遮罩隔开 | 是，点外部即关闭 |
| 焦点 | 进入并被限制在框内 | 是否移入由自己决定 |
| `Esc` 关闭 | 是，先 `cancel` 再 `close` | 是 |
| 是否互斥 | 否，可叠加多层模态 | 是，打开新的即关闭旧的 |
| 典型用途 | 确认、表单、登录 | 菜单、提示、气泡卡片 |

用 `popover="manual"` 去模拟模态框会丢掉焦点陷阱与背景隔离，这是常见误用；需要阻断页面其余操作时，只能选 `<dialog>`。

## data-* 与 dataset

`data-*` 是自定义数据的命名空间：`data-` 后接全小写、用连字符分隔的名字，脚本里通过 `dataset` 读写，连字符自动转驼峰。

```html title="cart.html"
<ul id="cart">
  <li data-sku="A-100" data-qty="2" data-price="99">键盘</li>
  <li data-sku="B-200" data-qty="1" data-price="199">鼠标</li>
</ul>
```

```js title="cart.js"
const item = document.querySelector('#cart li');
item.dataset.qty = '3';           // 写：生成 data-qty="3"
console.log(item.dataset.sku);    // 读：'A-100'

const rows = [...document.querySelectorAll('#cart li')].map((el) => ({
  sku: el.dataset.sku,
  qty: Number(el.dataset.qty),
}));
```

`data-user-id` 对应 `dataset.userId`：连字符后的字母大写，其余保持原样；属性名统一小写，`data-SKU` 在 `dataset` 里读不到预期结果。`dataset` 的值永远是字符串，读数字要自己 `Number()`。

把对象塞进一个 `data-*` 属性得序列化成 JSON，这不是它的设计用途：属性值会完整出现在 HTML 里，被开发者工具与爬虫读到，体积也白白撑大文档。大量结构化数据应放在页面内的一段 JSON（如 `<script type="application/json">`）里，用 `id` 关联。`data-*` 适合"样式或脚本需要知道的一两个标记"，不应承载业务数据，更不该成为被外部依赖的接口契约。

## template 与 slot

`<template>` 里的内容在加载时不会被解析执行、不会被渲染、图片也不会下载，直到脚本把它取出来克隆到文档。它是"存一段待用 HTML"的标准位置。

```html title="list-template.html"
<ul id="users"></ul>
<template id="userRow">
  <li class="user">
    <img class="avatar" alt="" width="32" height="32">
    <span class="name"></span>
  </li>
</template>

<user-card>
  <template shadowrootmode="open">
    <slot name="title"></slot>
    <slot></slot>
  </template>
  <h2 slot="title">卡片标题</h2>
  <p>来自宿主的内容。</p>
</user-card>
```

```js title="list-template.js"
const tpl = document.querySelector('#userRow');
const list = document.querySelector('#users');

for (const user of [{ name: '林一', avatar: '/a1.png' }]) {
  const node = tpl.content.cloneNode(true);
  node.querySelector('.name').textContent = user.name;
  node.querySelector('.avatar').src = user.avatar;
  list.append(node);
}
```

`tpl.content` 是 `DocumentFragment`，克隆得到副本，模板本身保持原样；用 `textContent` 填数据而不是拼字符串，能避免 XSS。`<script type="text/template">` 也常被使用，但那只是"浏览器不认识这个 type 所以不执行"，没有 `content` 与惰性加载的保证。

`<slot>` 与 `shadowrootmode` 属于原生 Web Components：影子 DOM 里用 `<slot>` 声明"外部内容放在哪"，宿主元素上的子节点会被投影进去。`shadowrootmode="open"` 的 `<template>` 会被浏览器直接"提升"成声明式影子根，不需要脚本创建；具名插槽用 `slot="名字"` 匹配，未命名的子节点进入默认插槽。样式被影子 DOM 隔离，`::slotted()` 只能选中直接投影的子节点，这是组件封装的核心机制。

::: key 交互元素的通用原则
原生元素之所以值得优先使用，就在于"状态由浏览器维护、键盘行为与读屏播报自动同步"。`<details>`、`<dialog>`、`popover` 都遵循这条规则：能用属性表达的，就不要用脚本模拟。
:::

## 可聚焦元素与 tabindex

能被 Tab 到达的元素有固定名单：`<a href>`、`<button>`、`<input>`、`<select>`、`<textarea>`、`<summary>`、带 `contenteditable` 的元素，以及设置了 `tabindex` 的元素；带 `disabled` 的元素会退出这个序列。

| 写法 | 效果 | 是否推荐 |
| --- | --- | --- |
| 不写 | 按元素默认的可聚焦性 | 推荐 |
| `tabindex="0"` | 按 DOM 顺序加入序列 | 推荐 |
| `tabindex="-1"` | 可被 `.focus()` 聚焦，不在 Tab 序列里 | 推荐 |
| `tabindex="1"` 及以上 | 插到正整数序列最前面 | 强烈不推荐 |

正数 `tabindex` 是反模式：它把元素提到"正整数队列"，按值从小到大优先访问，走完这些才回到按 DOM 顺序访问的 `tabindex="0"` 元素。页面里出现一个 `tabindex="1"`，Tab 顺序就与视觉顺序脱节，而后续新增元素几乎不可能维护这个队列。

`tabindex="-1"` 的正确用途是"用脚本把焦点移过去"，例如路由切换后的标题、错误摘要、跳转锚点，它们需要承接焦点但不必被 Tab 遍历。三种写法的差别如下：

| 关注点 | 不写 | `tabindex="0"` | `tabindex="-1"` |
| --- | --- | --- | --- |
| Tab 是否到达 | 按元素默认 | 是 | 否 |
| 能否被脚本聚焦 | 视元素而定 | 是 | 是 |

`autofocus` 则相反：它在登录页这类"打开就是为了输入"的场景里很合适，但在长页面里会把用户刚滚到的位置拽回顶部，对读屏用户则是"一进页面就被打断"，一个页面只应有一个。

```html title="tabindex.html"
<h1 id="pageTitle" tabindex="-1">订单详情</h1>

<!-- 错误汇总：脚本把焦点移到这里 -->
<div id="errorSummary" tabindex="-1" role="alert">
  请修正 2 处错误
</div>
```

## contenteditable

`contenteditable="true"` 让元素成为可直接编辑的区域，浏览器提供光标、输入、选区等完整行为，富文本编辑器的雏形就是它。但它的边界必须说清楚：粘贴进来的内容可能带着源页面的 `<span>`、`<font>`、内联样式甚至脚本；用户输入的 HTML 会被当作标记渲染，脚本用 `innerHTML` 取值就引入了 XSS；`maxlength` 无效；它不受 `<form>` 管理，值不会进入请求。

```js title="plain-paste.js"
const editor = document.querySelector('#editor');

// 粘贴时只插入纯文本，丢掉一切标签与样式
editor.addEventListener('paste', (event) => {
  event.preventDefault();
  const text = event.clipboardData.getData('text/plain');
  document.execCommand('insertText', false, text);
});

// 只提交文本时用 textContent 取值，提交前仍需服务端转义
editor.addEventListener('input', () => {
  console.log(editor.textContent.length);
});
```

纯文本场景可以这样处理；富文本场景要么对粘贴内容做白名单清洗，要么直接用成熟编辑器（它们已把这套清理封装好）。`document.execCommand` 已标为废弃但仍被广泛支持，过渡期它仍是"插入纯文本"最省事的做法。无论用哪种，注入风险只会转移不会消失，最终落库的内容仍要转义。

::: danger contenteditable 不是输入框
`<div contenteditable>` 没有 `value`、不受表单管理、不参与原生校验、不被 `label` 关联。用它在表单里替代 `<textarea>`，就必须手动接管提交、校验、错误提示与可访问名称，这几件事几乎总是缺一。
:::

::: ok 选择原生元素的检查表
动手写组件前先问三句：浏览器是否已有同名语义的元素？它是否已自带键盘行为与状态播报？默认行为能否用属性或 CSS 调整？三个答案都是"是"，就不该再用 `div` 加脚本重写一遍。
:::

## iframe 的懒加载

`<iframe>` 的 `loading="lazy"` 让浏览器把"是否加载这个内嵌文档"推迟到它接近视口时，与图片懒加载是同一套机制；`sandbox`、`allow` 等安全属性见第 9 章。懒加载只是省流量，不改变 iframe 的安全边界。

```html title="embed.html"
<iframe src="https://example.com/map" title="门店位置地图"
        loading="lazy" width="600" height="400"></iframe>
```

## 小结

- `<details>` + `<summary>` 原生提供折叠、键盘与读屏播报，`open` 属性既是初始状态也是当前状态。
- `toggle` 事件带 `newState`，任何来源的状态变化都会触发；同组 `<details>` 用相同 `name` 即成为互斥手风琴。
- `<dialog>` 用 `showModal()` 打开才有焦点陷阱、背景隔离与 `Esc` 关闭，`<form method="dialog">` 会把按钮的 `value` 写入 `returnValue`。
- `popover` 与 `popovertarget` 不需要脚本：`auto` 自动互斥与点外部关闭，`manual` 完全由脚本控制，二者都自动放置到顶层。
- `data-*` 只用于少量标记数据，`dataset` 的值永远是字符串，属性名全小写、连字符转驼峰；大量数据不要塞进属性。
- `<template>` 惰性存在，配合 `content.cloneNode(true)` 生成节点；`<slot>` 与 `shadowrootmode` 是声明式影子 DOM 的插入点。
- `tabindex` 只用 `0` 与 `-1`，正数会打乱 Tab 顺序；`autofocus` 一页最多一个；`contenteditable` 必须手动处理粘贴、转义与提交。
- 判断标准始终是"浏览器是否已经实现了它"：能交给原生的交互，就不要用 `div` 加脚本重写一遍。
