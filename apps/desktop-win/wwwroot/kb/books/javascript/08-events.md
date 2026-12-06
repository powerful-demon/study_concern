一个列表页放了两千条数据，每条都挂一个点击监听，滚动时页面明显发涩。排查后发现问题不在渲染数量，而在于每次滚动触发重新渲染时，监听器只增不减：旧节点被移除，事件对象仍握着对它的引用，内存一路上涨，第二次进入这个页面时旧监听还在响应点击。这类问题几乎都指向同一组知识：事件在 DOM 树里到底怎么流动，监听器与节点的生命周期是什么关系，浏览器 API 的边界又在哪里。

下面以一次真实点击为线索，依次拆开事件流、事件委托、自定义事件、输入事件、网络请求、存储与路由，最后落到观察器与坐标系统这些高频使用却常被误解的接口。每个接口都会给出可运行的示例与边界条件，因为浏览器 API 的坑几乎都藏在边界上。

一个反复出现的前提值得先说清楚：JavaScript 在浏览器里并不是孤立的语言实现，它运行在一个由规范的 HTML 事件循环与渲染管线驱动的宿主中。`document`、`window`、`fetch`、`localStorage` 都不是语言标准的一部分，而是 Web 平台（WHATWG 与 W3C 一系列规范）提供的宿主对象。语言本身只规定了对象、函数、原型与错误，至于「点击时先派发给谁」「Promise 回调在什么时候执行」「布局在什么时候计算」，全部由平台规范描述。许多被认为「JavaScript 很奇怪」的现象，其实是被规范精确规定的行为，理解了规范给出的顺序，这些现象就不再是玄学。规范还保证了可预测性：不同浏览器实现之间，事件顺序、微任务清空时机、渲染提交时刻都对得上，差异主要集中在布局与滚动的像素级结果上。

同样的思路也适用于「为什么这段代码在我的浏览器里正常、在别的环境里报错」。浏览器全局对象并不是所有环境都有：服务端渲染时页面里没有 `window` 与 `document`，Web Worker 里没有 `document` 但也没有 `localStorage`，小节脚本里连 `fetch` 都要经过 CORS 校验。编写通用模块时，先判断能力再调用，比到处用 `try/catch` 掩盖问题更可靠。


这也解释了为什么同类 bug 总是成群出现：DOM 操作、事件、网络、存储、路由共享同一套宿主语义，任何一处用错都会沿着调用链放大。例如把 `fetch` 放进渲染循环、在重复渲染时叠加监听、在 `scroll` 事件里交替读写布局，这三类问题表面互不相干，实际根源都是没有分清「同步代码在什么时刻运行」与「浏览器在什么时刻提交结果」。下文介绍每个 API 时会标注它的执行时机与失败模式，这些标注比签名更值得记住。

示例默认运行在现代浏览器中。`document`、`window`、`fetch`、`localStorage` 这些全局对象在 Node.js 里并不存在，在浏览器控制台或页面的模块脚本里粘贴运行才能看到完整效果；涉及网络请求的示例假定存在同源接口，只验证事件与 DOM 时用本地静态页面即可。第 02 章介绍过 DevTools，本章会反复用到 Console 与 Network 面板，建议边读边试。

## 一次点击在 DOM 树里走了多远

在页面上点一下，浏览器并不会只通知被点中的那个元素。事件从 `Window` 出发，沿祖先链一路向下到达目标，再原路返回，这就是事件流的三个阶段：捕获（capture）、目标（target）、冒泡（bubble）。假设页面里有这样一层结构：

```html title="事件冒泡示例结构"
<div id="outer">
  <button id="inner">
    <span id="label">提交</span>
  </button>
</div>
```

给两层容器各挂捕获与冒泡监听，打印 `eventPhase`（1 捕获、2 目标、3 冒泡），点击 `span`：

```js title="event-phase.js"
const outer = document.getElementById('outer');
const inner = document.getElementById('inner');
const log = (tag) => (e) => {
  console.log(tag, e.eventPhase, e.target.tagName);
};

outer.addEventListener('click', log('outer-捕获'), true);
outer.addEventListener('click', log('outer-冒泡'));
inner.addEventListener('click', log('inner-捕获'), true);
inner.addEventListener('click', log('inner-冒泡'));

// 输出顺序（目标元素是 SPAN）：
// outer-捕获 1  从 window 向下，先经过外层容器的捕获阶段
// inner-捕获 1  到达 button 的捕获阶段
// inner-冒泡 2  目标本身，捕获与冒泡监听都按注册顺序触发
// outer-冒泡 3  沿祖先链向上冒泡
```

几个容易记错的细节：

- 目标元素上，捕获与冒泡两种监听都会触发，顺序只取决于**注册顺序**，与 `capture` 参数无关，此时 `eventPhase` 都是 2。
- 冒泡的终点是 `document`，再往上是 `window`，所以挂在 `window` 上的冒泡监听能收到页面上几乎全部事件。
- 不是所有事件都冒泡：`focus`、`blur`、`mouseenter`、`mouseleave`、`load` 都不冒泡，元素上的 `scroll` 也不冒泡。需要委托时改用 `focusin`、`focusout`、`pointerover` 这些可冒泡的近亲。
- 阴影 DOM 内的事件默认止步于组件边界，加上 `composed: true` 才会穿透到宿主之外。

### addEventListener 的三个选项

`addEventListener(type, listener, options)` 的第三个参数可以是布尔值（等价于 `{ capture }`），也可以是选项对象：

```js title="listener-options.js"
const btn = document.querySelector('#save');

// capture：在捕获阶段触发，适合拦截面板外的点击
btn.addEventListener('click', onSave, { capture: true });

// once：触发一次后自动移除，省去手写 removeEventListener
document.getElementById('agree').addEventListener('click', () => {
  console.log('协议已确认');
}, { once: true });

// passive：承诺不在回调里调用 preventDefault，浏览器立即滚动
window.addEventListener('touchmove', onMove, { passive: true });

// signal：一个 AbortController 统一移除一组监听
const ac = new AbortController();
document.addEventListener('keydown', onKey, { signal: ac.signal });

function destroy() {
  ac.abort(); // 绑定在 ac.signal 上的所有监听一次性失效
}
```

::: warn passive 与 preventDefault 互斥
在 `passive: true` 的监听里调用 `preventDefault()` 不生效，控制台会给出警告，滚动照常发生。需要阻止滚动时，要么去掉 `passive`，要么改用 CSS 的 `touch-action` 或 `overscroll-behavior`，后者不参与主线程判断，效果更稳定。
:::

### target 与 currentTarget 不是一回事

`event.target` 是最初被点中的元素，事件流全程不变；`event.currentTarget` 是当前正在执行监听的那一层，等同于普通函数回调里的 `this`。箭头函数没有自己的 `this`，所以回调一旦写成箭头函数，就只能依靠 `currentTarget` 判断归属。它在事件分发结束后会被置为 `null`，想在异步里使用必须提前保存。

```js title="target-vs-current.js"
const list = document.querySelector('#list');

list.addEventListener('click', function (e) {
  // 只有点到 list 的空白区域时两者才相等
  console.log(e.target === e.currentTarget);
  const btn = e.target.closest('button[data-id]');
  if (!btn || !this.contains(btn)) return; // 过滤越界点击
  requestAnimationFrame(() => {
    // 此刻 e.currentTarget 已是 null，提前捕获的 btn 才可靠
    btn.textContent = '已选';
  });
});
```

## preventDefault 与 stopPropagation 是两种不同的意图

这是最容易混淆的一对方法。它们作用在完全不同的对象上：一个管浏览器默认行为，一个管事件传播路径。

| 方法 | 作用对象 | 效果 | 典型场景 |
| --- | --- | --- | --- |
| `preventDefault()` | 浏览器默认行为 | 取消默认行为 | 表单提交、跳转 |
| `stopPropagation()` | 事件传播路径 | 默认行为照常执行，传播到此为止 | 弹窗内部点击不触发遮罩关闭 |
| `stopImmediatePropagation()` | 传播路径与同元素监听队列 | 后续监听一并跳过 | 插件抢占同一事件 |

`preventDefault()` 并非总能成功：在 `passive` 监听里、在事件分发完成后再调用，都会被忽略。判断是否已被取消应当读 `e.defaultPrevented`，而不是靠自己的局部变量猜测。

`stopImmediatePropagation()` 往往意味着设计出了问题。它让代码之间形成隐式依赖：别人在你之后注册的监听永远不会执行，且没有任何提示。需要表达「这块区域由我处理」，更清晰的做法是在委托回调里判断职责归属，或用自定义事件做内部通信，而不是把事件流掐断。

::: key 两个方法的默认行为速查
`preventDefault` 只影响浏览器动作，不影响任何监听；`stopPropagation` 只截断后续传播，不影响默认动作。需要同时做到两件事（例如在 SPA 中接管链接点击并阻止跳转）时必须两个都调用，漏掉任一个都会得到看似奇怪的结果：页面跳走了，或者弹窗没有关闭。
:::

::: danger 三种高频误用
其一，全局拦截 `click` 并 `preventDefault` 来接管 SPA 链接，结果 `Ctrl+Click` 新开标签、中键点击全部失效，应先判断修饰键再放行。其二，用 `stopPropagation` 解决「点弹窗内部却关掉了弹窗」，其实遮罩的关闭逻辑只需判断 `e.target === e.currentTarget`。其三，在委托回调里对任意目标 `preventDefault`，把复选框和输入框一起变哑，应先 `closest` 判断再决定。
:::

## 事件委托：一个监听管一片区域

事件委托利用冒泡，把监听挂在稳定的父容器上，靠 `target` 反查真实来源。它解决三个问题：动态插入的节点无需重新绑定；监听数量从 N 降到 1，内存与注册开销同时下降；统一入口让埋点、权限判断等横切逻辑更集中。

```js title="delegate.js"
function delegate(root, selector, type, handler) {
  const onEvent = (e) => {
    const origin = e.target.closest(selector);
    if (!origin || !root.contains(origin)) return; // 已被移出或越界
    handler.call(origin, e, origin);
  };
  root.addEventListener(type, onEvent);
  return () => root.removeEventListener(type, onEvent); // 交给调用方回收
}

const table = document.querySelector('#orders');
const off = delegate(table, 'button[data-action]', 'click', (e, btn) => {
  const id = btn.closest('tr').dataset.id;
  console.log('订单', id, '操作', btn.dataset.action);
});

// 之后用 innerHTML 整体替换表格内容，监听依然有效
```

委托也有边界，硬用会带来新问题：

- `closest` 每次触发都要沿祖先链查找，深层嵌套配合高频事件（`pointermove`、`input`）时开销不可忽略。
- 不冒泡的事件无法委托，`focus`、`blur`、`mouseenter` 需要换用可冒泡变体，或直接绑定在目标上。
- 带明显生命周期与状态的交互（拖拽、文件上传）更适合在元素上成对绑定与清理，改成委托反而让「谁在监听」变得隐蔽。
- 委托挂在 `document` 上最容易被别人 `stopPropagation` 打断，优先挂在离元素最近的稳定祖先。
- 事件频繁重建缓存时，在委托回调里做 DOM 查询并不比直接绑定便宜。

### 委托的生命周期要自己管

委托把「绑定」集中了，却不自动解决「何时解绑」。单页应用切换路由时，如果容器本身被复用到另一个页面，旧页面的委托回调仍然挂着，新页面再挂一次，就变成同一操作执行两遍。可靠的做法是让每个页面模块返回自己的卸载函数，并在路由切换时统一调用：

```js title="delegate-lifecycle.js"
function mountPage(root) {
  const aborter = new AbortController();
  const { signal } = aborter;

  root.addEventListener('click', onRowClick, { signal });
  root.addEventListener('change', onFilter, { signal });
  return () => aborter.abort();     // 路由离开时调用，一次性清理
}

function onRowClick(e) {
  const row = e.target.closest('tr[data-id]');
  if (!row) return;
  console.log('点击行', row.dataset.id);
}

function onFilter(e) {
  console.log('筛选条件变化', e.target.name, e.target.value);
}
```

::: note 性能上真正值钱的是委托哪个事件
把两千个 `click` 合并成一个监听，收益主要在内存与注册开销；但真正拖慢滚动的是 `scroll`、`pointermove` 这类高频事件。高频事件不要委托到 `document`，更不要在里面 `closest` 查找，而是用 `{ passive: true }` 加节流，在回调里只记录坐标，把 DOM 读写推迟到 `requestAnimationFrame` 中统一处理。
:::

### 委托与 Shadow DOM

现代组件库大量使用 Shadow DOM。事件从组件内部冒泡到宿主时，`event.target` 会被**重定向**为宿主元素，外部代码的 `closest` 找不到内部节点，`currentTarget` 也随之固定在宿主上。要穿透边界，事件需要带 `composed: true`，并经由 `event.composedPath()` 取完整路径再判断。跨到 `document` 做委托时，拿到的事件目标往往只是宿主，而非组件里的按钮；此时要么在组件内部完成委托，要么用 `composedPath()` 配合 `contains` 过滤。

## 自定义事件：让模块之间只靠事件说话

`CustomEvent` 把业务语义写进 DOM 事件。它适合跨组件的松耦合通知：发送方不必知道谁在接收，接收方也不必知道是谁发起的。

```js title="custom-event.js"
const card = document.querySelector('#card-42');

// 派发方：detail 存放业务数据
card.dispatchEvent(new CustomEvent('cart:add', {
  bubbles: true,    // 允许祖先通过委托接收
  composed: true,   // 能穿透 Shadow DOM 边界
  cancelable: true, // 允许监听方阻止后续动作
  detail: { id: 42, price: 199 },
}));

// 接收方
document.addEventListener('cart:add', (e) => {
  if (e.detail.price > 500) {
    e.preventDefault(); // 配合 cancelable 形成「能否添加」表决
    return;
  }
  console.log('加入购物车', e.detail);
});
```

::: tip 命名与边界
自定义事件名用「命名空间:动作」形式（如 `cart:add`），避免与原生事件撞车。构造时统一用 `new CustomEvent(...)`，不要用已废弃的 `document.createEvent('CustomEvent')`。`detail` 对象会跨模块传递引用，不要在 `detail` 里放可变的共享状态，否则会被监听方意外改写。
:::

## 鼠标、键盘与指针：用对那一个 API

老式代码里 `mousedown` 与 `touchstart` 并存，同一手势会触发两次逻辑。现代实现统一使用 Pointer Events：它把鼠标、触摸、手写笔合并成一套接口，还附带压力、指针类型等属性。拖拽用 `pointerdown` 配合 `setPointerCapture`，捕获指针后即使移出元素也仍能收到后续事件，不再需要全局监听兜底。

`event.keyCode` 已经废弃，它返回与物理键位相关的数字，在不同键盘布局和移动输入法上都不可靠。判断按键一律使用 `event.key`，回车、方向键、字母都有明确的字符串值。输入法问题则是表单最常见的坑：用拼音打「你好」时按回车是在选字，而 `keydown` 会先收到这次回车，如果直接提交，用户永远选不出字；`input` 事件在组字期间也会持续触发，搜索联想会发出无意义的请求。因此 `keydown` 与 `input` 两个入口都要检查 `isComposing`。

```js title="keyboard.js"
const input = document.querySelector('#search');

input.addEventListener('keydown', (e) => {
  if (e.isComposing) return;        // 组字中，回车属于输入法
  if (e.key === 'Enter') {
    e.preventDefault();
    submit(input.value);
  }
  if (e.key === 'Escape') input.blur();
});

input.addEventListener('compositionstart', () => {
  input.dataset.composing = 'true';
});

input.addEventListener('compositionend', () => {
  delete input.dataset.composing;
  submit(input.value);              // 组字结束才算一次有效输入
});

function submit(v) { console.log('submit', v); }
```

::: warn 输入的三个入口
`keydown` 负责快捷键与回车提交，`input` 负责值变化（含粘贴、拖动、语音输入），`change` 只在值确实改变且失去焦点时触发。只监听 `keydown` 会漏掉粘贴；只监听 `input` 又会在组字中途触发。上层逻辑最好统一收敛到 `input`，并过滤 `isComposing`。
:::

## 防抖与节流：控制处理频率

`resize`、`scroll`、`input`、`pointermove` 的触发频率远高于业务需要。防抖（debounce）是「停下来之后才执行」，节流（throttle）是「固定间隔最多执行一次」，两者解决的问题不同。

```js title="debounce.js"
function debounce(fn, wait = 200, opts = {}) {
  const { leading = false, trailing = true } = opts;
  let timer = null;
  let lastArgs = null;
  const debounced = function (...args) {
    lastArgs = [this, args];
    const atStart = leading && timer === null;
    clearTimeout(timer);              // 每次触发都重新计时
    timer = setTimeout(() => {
      timer = null;
      if (trailing && !atStart) fn.apply(...lastArgs);
    }, wait);
    if (atStart) fn.apply(this, args);
  };
  debounced.cancel = () => {
    clearTimeout(timer);
    timer = null;
  };
  debounced.flush = () => {
    if (lastArgs) fn.apply(...lastArgs);
    debounced.cancel();
  };
  return debounced;
}

const search = debounce((kw) => console.log('request', kw), 300);
search('j');
search('js');
search('js ');
// 只有 300ms 后的最后一次会真正发起请求
```

```js title="throttle.js"
function throttle(fn, interval = 100, { leading = true } = {}) {
  let last = 0;
  let timer = null;
  return function (...args) {
    const now = Date.now();
    if (!last) last = leading ? now - interval : now;
    const remain = interval - (now - last);
    if (remain <= 0) {
      clearTimeout(timer);            // 立即执行时取消待补的尾次
      timer = null;
      last = now;
      fn.apply(this, args);
    } else if (!timer) {
      timer = setTimeout(() => {      // 补一次尾部执行
        last = Date.now();
        timer = null;
        fn.apply(this, args);
      }, remain);
    }
  };
}

const onScroll = throttle(() => console.log('scroll'), 100);
window.addEventListener('scroll', onScroll, { passive: true });
```

两者都附带 `cancel` 语义：组件卸载时必须调用，否则待触发的定时器仍会执行，访问到已经移除的节点。若不便返回控制函数，可让内部改用 `AbortSignal` 能感知的写法，或把定时器 id 记在实例字段上，在 `disconnectedCallback` 之类的生命周期钩子里统一清理。

选择哪一个，取决于「忽略中间触发是否会破坏结果」：搜索联想、表单校验用防抖 300–500ms，等用户停止输入再发请求；滚动定位、吸顶判断用节流 100–200ms 并配合 `passive`，让过程中持续跟随；窗口尺寸调整因重排昂贵宜用防抖；按钮防重复提交则必须同时加禁用态，防抖无法代替幂等。

实践中还有一个容易被忽略的组合：滚动事件里读取布局。`scroll` 本身已经在主线程执行，若回调里调用 `getBoundingClientRect` 再写 DOM，就会形成「读—写—读—写」的模式，触发多次强制同步布局。正确姿势是回调里只记录最新的 `scrollY`，把真正的计算放进 `requestAnimationFrame`，让浏览器先把该做的事情做完；在只需要知道「元素是否可见」的场景下，干脆交给 `IntersectionObserver`。

```js title="debounce-race.js"
function debouncedSearch(request, wait = 300) {
  let timer = null;
  let controller = null;
  const run = (...args) => {
    controller?.abort();            // 新输入到来，取消旧请求
    controller = new AbortController();
    request(args).catch((err) => {
      if (err.name !== 'AbortError') console.error(err);
    });
  };
  return (...args) => {
    clearTimeout(timer);
    timer = setTimeout(() => run(...args), wait);
  };
}

const search = debouncedSearch(([kw]) => {
  console.log('发起请求', kw);
  return Promise.resolve();
});
search('vue');
search('vue 3');
// 只有 300ms 后的一次请求会真正发出
```

防抖解决「输入太密」，取消解决「结果过期」，两者结合才是完整的搜索框体验；缺少取消时，用户快速输入会留下一串无意义的请求，服务端日志也会因此被污染。

::: key 容易被忽视的一点
很多防抖库默认 `trailing: true` 却没有 `flush()`，组件卸载前最后一次输入永远不会提交。此外，请求类场景如果能取消，优先用 `AbortController` 取消旧请求，比用延迟赌「用户已经输完」更可靠。
:::

## 表单校验：让浏览器做一部分工作

表单事件各有精确语义：`input` 在值每次变化时触发，`change` 在值确实改变且失去焦点或回车确认时触发，`submit` 在表单提交时触发。现代表单 API 让校验不再散落成手写 if：`checkValidity()` 触发约束校验，`validity` 给出具体原因，`reportValidity()` 展示原生提示，`setCustomValidity()` 注入自定义错误。

```js title="form-validation.js"
const form = document.querySelector('#signup');
const email = form.elements.email;   // 用 elements 命名访问更稳
const tip = document.querySelector('#email-tip');

email.addEventListener('blur', () => {
  const ok = email.checkValidity();  // 依赖 required、type="email"
  tip.textContent = ok ? '' : '邮箱格式不正确';
  email.setAttribute('aria-invalid', String(!ok));
});

form.addEventListener('submit', (e) => {
  e.preventDefault();                // 接管流程，改走 fetch 而非整页刷新
  const data = new FormData(form);   // 按 name 收集，支持文件字段
  const payload = Object.fromEntries(data);
  console.log(payload, data.get('avatar'));
});
```

::: warn 程序化提交绕开监听
`form.submit()` 不会触发 `submit` 事件，因此监听 `submit` 只能拦截用户触发的提交，拦不住脚本提交。需要统一入口时，把提交逻辑封装成一个 `handleSubmit()`，让按钮与脚本都走它。另外，单输入框表单里回车即提交，多行文本框里回车是换行，这是规范行为而非缺陷。
:::

## fetch：错误不会自动 reject

`fetch` 是本章讨论度最高、误解也最多的接口。只有**网络层失败**（断网、DNS 失败、CORS 被拦截）才让返回的 Promise 拒绝；HTTP 4xx 与 5xx 都会正常 resolve，只是 `response.ok` 为 `false`。也就是说，一个 500 响应默认会被当成成功。

```js title="fetch-basic.js"
async function getUser(id) {
  const res = await fetch(`/api/users/${id}`, {
    headers: { Accept: 'application/json' },
  });
  if (!res.ok) {                     // 必须手动判断状态码
    throw new Error(`HTTP ${res.status}: ${await res.text()}`);
  }
  return res.json();
}
```

`Response` 上最常打交道的成员是 `ok`、`status`、`statusText`，读取与转换则用 `json()`、`text()`、`blob()`、`formData()` 与 `arrayBuffer()`。这组读取方法都消耗 body 流，只能成功调用一次；需要读两次时先 `res.clone()`，处理流式响应时直接消费 `res.body`。状态码为 0 通常表示请求被跨域策略拦截。

::: danger 一次响应只能读一次 body
调用过 `res.json()` 之后再调用 `res.text()` 会抛出 `TypeError: body used already`。要在日志里打印原始文本又要解析，必须在第一次读取前 `res.clone()`。这个错误在开发环境常被吞掉，上线后才暴露。
:::

### 用 AbortController 做超时

`fetch` 本身没有超时参数。常见的「3 秒超时」需要用 `AbortController` 主动 abort：

```js title="fetch-timeout.js"
async function fetchWithTimeout(url, { timeout = 5000, ...init } = {}) {
  const ac = new AbortController();
  const timer = setTimeout(() => ac.abort(new Error('超时')), timeout);
  try {
    const res = await fetch(url, { ...init, signal: ac.signal });
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    return res;
  } finally {
    clearTimeout(timer);            // 成功时也要清理，否则定时器泄漏
  }
}

// 内置替代：超时信号与用户取消信号可合并
const signal = AbortSignal.any([
  AbortSignal.timeout(5000),
  ac.signal,
]);
```

`AbortSignal` 一旦被 abort 就不能重置，复用超时逻辑必须每次新建。`AbortSignal.timeout(ms)` 在超时后以 `TimeoutError` 拒绝，`AbortSignal.any([...])` 则能把多个取消源合并成一个。更细的一点是错误类型：区分「用户主动取消」与「超时」时，读 `signal.reason` 自行判断，不要只看错误信息文本。很多项目把取消包装成统一的业务错误码，但取消本质上不是失败，上层的错误上报应当把它过滤掉，否则用户每次切页都会产生一条假告警。另一个细节是响应体不会因为 `ok` 而自动消费，若只关心状态码就返回 `fetch` 的结果而不解析，能让后续逻辑自行决定读取方式。

### 并发请求与取消

顺序 `await` 会让请求排队，本来 200ms 能完成的三个请求要花 600ms。彼此独立的请求应当同时发出：

```js title="fetch-parallel.js"
const ac = new AbortController();
const urls = ['/api/user', '/api/orders', '/api/coupons'];

// 三个请求同时发出，全部完成后拿到结果数组
const results = await Promise.all(
  urls.map((u) => fetch(u, { signal: ac.signal }).then((r) => r.json())),
);

// 任一项失败即整体失败，其余请求不会自动取消
try {
  await Promise.all(urls.map((u) => fetch(u).then(check)));
} catch (err) {
  ac.abort();                        // 失败时手动取消其余请求
}
```

部分失败也要用结果时选 `Promise.allSettled`；需要限制并发数时不能一把梭，要手写请求池或使用成熟的限流库，具体实现放在异步编程一章。同一页面重复请求同一接口时，把进行中的 Promise 按 URL 缓存几帧，能让并发请求自然合并。

## 存储：localStorage 与 sessionStorage 的真实约束

Web Storage 提供同步键值存储，API 简单，但用之前必须接受三条硬约束：

- **同步阻塞**：读写发生在主线程，数据越多、越大，阻塞越明显，循环里反复 `getItem` 是常见的卡顿源。
- **只能存字符串**：数字、布尔、对象都要序列化，`JSON.stringify` 会丢掉 `undefined`、函数与 `Symbol`，`Map`、`Set` 会变成 `{}`。
- **容量约 5MB**：超出会抛 `QuotaExceededError`，隐私模式下写入也可能直接抛错，必须 try/catch。

在 Web Storage 与 Cookie 之间做选择时，记住几个关键差异即可：`localStorage` 永久保存但同源共享，`sessionStorage` 只在当前标签页存活，Cookie 容量约 4KB 且会随每个请求发送。三者都是同步接口，`localStorage` 与 `sessionStorage` 在主线程上读写，数据量大时会直接拖慢交互。

```js title="storage.js"
const KEY = 'handbook:settings';

function readSettings(fallback) {
  try {
    const raw = localStorage.getItem(KEY);
    // JSON 被改坏或版本迁移后格式不符，都要兜底
    return raw ? JSON.parse(raw) : fallback;
  } catch {
    return fallback;
  }
}

function writeSettings(value) {
  try {
    localStorage.setItem(KEY, JSON.stringify(value));
  } catch (err) {
    console.warn('写入失败，可能超出配额', err.name);
  }
}

console.log(readSettings({ theme: 'light' }));
```

::: note 会话级数据的正确去处
`sessionStorage` 不会跨标签页共享，适合存放「一次操作流程」的草稿与步骤状态；需要跨标签页同步的偏好放到 `localStorage` 并配合 `storage` 事件；超过 100KB 的结构化数据应交给 IndexedDB，那里原生支持结构化克隆，不经过字符串序列化。
:::

## URL 与 History：SPA 路由的全部原理

`URL` 与 `URLSearchParams` 把过去手写正则的解析工作变成了声明式操作，它们也是路由解析的基础。

```js title="url-api.js"
const u = new URL('https://shop.example.com/goods/42?tab=spec#reviews');
console.log(u.pathname);                  // /goods/42
console.log(u.searchParams.get('tab'));   // spec

u.searchParams.set('page', '2');
u.searchParams.delete('tab');
u.hash = '';                              // 去掉锚点

const params = new URLSearchParams('a=1&a=2&b=%E4%B8%AD');
console.log(params.getAll('a'));          // 重复参数
console.log(params.get('b'));             // 中文自动解码

// 对象与 URLSearchParams 可以直接互转
const qs = new URLSearchParams({ page: 1, size: 20 }).toString();
console.log(u.origin + u.pathname + '?' + qs);
```

单页应用的路由本质只有两个 API：`history.pushState` 改地址栏而不刷新，`popstate` 监听浏览器前进后退，首次加载时再按当前路径主动渲染一次。

```js title="history-router.js"
const app = document.querySelector('#app');

const routes = [
  [/^\/$/, () => (app.textContent = '首页')],
  [/^\/list$/, () => (app.textContent = '列表')],
  [/^\/detail\/(\d+)$/, (m) => (app.textContent = `详情 ${m[1]}`)],
];

function rerender() {
  for (const [re, view] of routes) {
    const m = location.pathname.match(re);
    if (m) return view(m);
  }
  app.textContent = '404';
}

function go(to, replace = false) {
  const state = { scroll: scrollY };
  if (replace) history.replaceState(state, '', to);
  else history.pushState(state, '', to);
  rerender();
}

rerender(); // 首次进入时按当前地址渲染

window.addEventListener('popstate', (e) => {
  rerender();
  if (e.state?.scroll != null) scrollTo(0, e.state.scroll);
});
```

::: warn 拦截链接的三个条件
在委托中接管链接点击时，必须同时满足同源、无修饰键、左键，否则 `Ctrl+Click`、`Shift+Click`、中键点击打开新标签的能力会被破坏。另外，`history` 路由要求服务端把未知路径回退到入口 HTML，否则直接访问或刷新会 404；无法改服务端的静态托管更适合 `hash` 路由。
:::

## 观察器：把「何时判断」交给浏览器

三个观察器共同的意义是取代轮询与反复测量：浏览器在渲染管线的合适节点通知，而不是让脚本抢在布局前计算。

| 观察器 | 解决的问题 | 关键回调参数 |
| --- | --- | --- |
| `IntersectionObserver` | 元素是否进入视口或某个祖先区域 | `isIntersecting`、`intersectionRatio` |
| `ResizeObserver` | 元素自身尺寸变化 | `contentRect`、`borderBoxSize` |
| `MutationObserver` | DOM 结构、属性、文本变化 | `type`、`target`、`addedNodes` |

`IntersectionObserver` 的经典用途是图片懒加载与无限滚动。相比监听 `scroll` 后反复调用 `getBoundingClientRect`，它由渲染管线直接驱动，不会每帧触发强制布局。

```js title="observers.js"
// 懒加载：元素进入视口前 200px 就替换真实地址
const io = new IntersectionObserver((entries) => {
  for (const entry of entries) {
    if (!entry.isIntersecting) continue;
    const img = entry.target;
    img.src = img.dataset.src;
    io.unobserve(img);              // 加载后立即停止观察
  }
}, { rootMargin: '200px 0px', threshold: 0.01 });

document.querySelectorAll('img[data-src]')
  .forEach((img) => io.observe(img));

// 尺寸变化：图表容器自适应
const ro = new ResizeObserver(([{ contentRect }]) => {
  console.log('容器宽度', contentRect.width);
});
ro.observe(document.querySelector('#chart'));

// DOM 变化：监控第三方脚本注入的节点
const mo = new MutationObserver((records) => {
  const added = records.flatMap((r) => [...r.addedNodes]);
  console.log('新增节点', added.length);
});
mo.observe(document.body, { childList: true, subtree: true });
```

::: danger 不要观察自己修改的元素
`ResizeObserver` 的回调里若修改被观察元素自身的尺寸，可能触发「ResizeObserver loop」错误。把写操作放进 `requestAnimationFrame`，或改为观察不受写操作影响的祖先元素。`MutationObserver` 同理，回调里再次改 DOM 会形成循环，必须用标志位或比对结果来切断。
:::

## 坐标与尺寸：一次说清

坐标属性容易混用，是因为原点不同，而页面滚动只影响其中一部分。`clientX`、`clientY` 以视口左上角为原点，不受滚动影响，适合固定定位的弹层与指令面板；`pageX`、`pageY` 以文档左上角为原点，已经加上滚动偏移，适合随页面滚动的绘制；`screenX`、`screenY` 以物理屏幕为原点，用于多屏与原生弹窗定位；`offsetX`、`offsetY` 以目标元素的内边距盒为原点，是画板内部绘制的好选择。

换算关系是 `pageX = clientX + scrollX`。在 `position: fixed` 弹层里用 `clientX`，在文档流里用 `pageX`，混用最常见的后果是「滚动后位置偏移」。元素尺寸属性同样有明确归属，而且读取会强制同步布局：

```js title="rect.js"
const el = document.querySelector('#panel');
const rect = el.getBoundingClientRect();
// 视口坐标下的浮点数，包含 transform 的实际渲染结果
console.log(rect.left, rect.top, rect.width);

// 相对滚动容器的位置：两套 rect 相减再加容器的滚动量
function relativeTo(child, container) {
  const a = child.getBoundingClientRect();
  const b = container.getBoundingClientRect();
  return {
    x: a.left - b.left + container.scrollLeft,
    y: a.top - b.top + container.scrollTop,
  };
}

// 边框盒与内容盒的宽度差用于判断滚动条与边框
console.log(el.offsetWidth, el.clientWidth, el.scrollWidth);
```

`offsetWidth` 包含边框与滚动条，`clientWidth` 不含边框但含内边距，`scrollWidth` 是内容实际宽度，内容溢出时用它判断是否出现横向滚动。这些属性只在读取时才计算，读取本身会强制浏览器先把待处理的样式与布局算完，在循环里交替读写是性能问题的源头，渲染优化一章会给出批量读写的写法。

还有两处常见的坐标系问题。其一，`getBoundingClientRect` 返回的是**视觉**位置，元素被 CSS `transform` 缩放或平移时，得到的是变换后的框，而 `offsetLeft` 与 `offsetTop` 相对的是偏移父元素且不含变换，两者在动画场景下会给出不同结果。其二，`position: fixed` 的元素在不同浏览器中对「视口的哪一部分」作为参照存在差异，移动端软键盘弹出、桌面端页面缩放时尤其明显，交互密集的弹层应通过 `VisualViewport` API 读取真实可视区域。

::: tip 一页速查
事件：`target` 找来源、`currentTarget` 找监听层。阻止默认用 `preventDefault`，阻断传播用 `stopPropagation`。委托挂最近祖先，用 `closest` 反查。输入判断按键用 `event.key`，防输入法先看 `isComposing`。请求判状态读 `res.ok`，超时与取消交给 `AbortSignal`。存储用 try/catch 包住，大对象换 IndexedDB。路由靠 `pushState` 加 `popstate`。可见性交给观察器，尺寸读取避免在循环里做。
:::


## 小结

- 事件流分捕获、目标、冒泡三段，目标元素上的两种监听按注册顺序触发；`focus`、`blur`、`mouseenter` 与元素 `scroll` 不冒泡，委托要换用可冒泡变体。
- `capture`、`once`、`passive`、`signal` 分别解决阶段控制、一次性逻辑、滚动性能与批量卸载，`passive` 下 `preventDefault` 无效。
- `preventDefault` 取消默认行为，`stopPropagation` 截断传播路径，`stopImmediatePropagation` 还会吞掉同元素的后续监听。
- 委托适合动态列表与统一入口，不适合高频事件与深层 DOM，应挂在最近的稳定祖先而非 `document`。
- `fetch` 只在网络失败时 reject，4xx 与 5xx 要检查 `res.ok`；body 只能读一次；超时与取消统一交给 `AbortSignal`。
- `localStorage` 同步阻塞、只能存字符串、约 5MB，写入必须 try/catch，大对象交给 IndexedDB。
- SPA 路由的核心是 `pushState` 加 `popstate`，需要服务端回退未知路径，静态托管可改用 `hash` 路由。
- 观察器把时机判断交还给浏览器，比轮询更省；坐标要用对原点，尺寸读取会触发强制同步布局。
