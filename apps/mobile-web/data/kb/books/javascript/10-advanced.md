```js title="closure-basics.js"
function makeCounter() {
  let count = 0;
  return () => ++count;
}

const c1 = makeCounter();
const c2 = makeCounter();
console.log(c1(), c1(), c2());   // 1 2 1
```

同一个函数返回了两个互不干扰的计数器，说明每次调用都在创建一套新的环境，而不是共享一份状态。再看另一段代码：

```js title="hoist-quiz.js"
console.log(typeof x, typeof f);   // undefined、function
var x = 1;
function f() {}

try {
  console.log(y);                  // 抛 ReferenceError（暂时性死区）
} catch (e) {
  console.log('TDZ', e.name);
}
let y = 2;

// 函数表达式按赋值时机生效：此时 g 是 undefined
console.log(typeof g);             // undefined
var g = function () {};
```

变量在这一行才能访问，意味着引擎在「执行」之前就已经做了一轮「准备」。执行上下文与作用域就是这套准备工作的产物，而内存管理、代理、生成器、迭代器这些进阶特性，全都建立在同一套对象模型与运行机制之上。下面从执行上下文开始，逐层推进到正则表达式的细枝末节。

## 执行上下文：创建阶段与执行阶段

每进入一段可执行代码，引擎都会创建一个执行上下文，压入执行上下文栈。全局代码、每个函数调用、每个模块都有各自的上下文。一个上下文可以拆成三个部分：

| 组成 | 存放什么 | 何时建立 |
| --- | --- | --- |
| 词法环境 | `let`、`const`、`class` 绑定，块级作用域链 | 创建阶段 |
| 变量环境 | `var` 绑定、函数声明 | 创建阶段 |
| `this` 绑定 | 当前调用的 `this` 值、`super` 引用 | 创建阶段 |

上下文的生命周期分两个阶段，这个划分是理解很多现象的关键：

1. **创建阶段**：扫描代码，先建立绑定并确定作用域链，再确定 `this`。此时函数声明被完整初始化，`var` 被初始化为 `undefined`，而 `let`、`const` 只「注册」了名字、没有赋值，直到执行到声明那一行才完成初始化。
2. **执行阶段**：逐行执行代码，完成赋值、调用、求值。

所谓「变量提升」，精确的说法是：**声明在创建阶段就被处理，初始化与赋值发生在各自的位置**。`var`、函数声明、`let`、`const`、`class` 之间的差异全部来自这一条。

作用域链同样在创建阶段建立：函数在定义时就把外层词法环境记在内部槽里，而不是在调用时按调用者查找。这带来两个直接结论：一是闭包能访问定义处的外层变量，哪怕函数在千里之外被调用；二是「遮蔽」是静态的，内层声明了同名变量，整个内层作用域都看不到外层那个，连声明之前的行也一样（TDZ 的来源之一）。

块级作用域是 ES2015 引入的新一层环境：`{}`、`if`、`for` 循环体都会创建词法环境，`let` 与 `const` 绑定在其中；`var` 则穿过块级作用域，直接绑定到最近的函数或全局环境。同一个块里用 `var` 与 `let` 声明同名变量会直接语法错误，而同名的 `let` 出现在嵌套块中只是遮蔽。模块顶层又是另一层环境：模块内的 `var` 不会成为全局对象属性，`this` 为 `undefined`，这是模块与传统脚本最容易被忽略的差异。

### 提升的精确描述

```js title="hoisting.js"
console.log(a);        // undefined：var 已初始化为 undefined
var a = 1;

console.log(typeof b); // 'function'：函数声明整体被初始化
function b() {}

if (false) {
  var c = 3;           // 声明照常提升，赋值不执行
}
console.log(c);        // undefined

// 块内的函数声明在严格模式下不会漏到块外
console.log(typeof d); // 'undefined'
{
  function d() {}
}

// let 在 TDZ 中访问会抛错
try {
  console.log(e);
} catch (err) {
  console.log('let 在 TDZ 中', err.name);
}
let e = 4;
```

暂时性死区（TDZ）不是一个额外的语法机制，而是「已经注册但尚未初始化」这个状态的自然结果：在初始化前访问，引擎只能抛出 `ReferenceError`。这也解释了为什么 `typeof` 对普通未声明变量返回 `'undefined'`，对 TDZ 中的变量却会抛错——前者根本没有绑定，后者有绑定但没有值。

::: warn 不要用「提升」来解释闭包
闭包捕获的是**绑定**而不是值。`var` 在循环里只有一个绑定，所有回调共享它；`let` 每轮循环创建一个新绑定，回调各自持有。这不是「提升」的差别，而是绑定数量的差别。把这一点想清楚，循环里的事件监听、定时器，以及 React 里「闭包拿到了旧状态」的问题就有了统一解释。
:::

## this 绑定在创建阶段确定

`this` 的值属于执行上下文的一部分，在创建阶段就被确定，而非在调用时才「查找」。确定规则按优先级排列：

| 写法 | `this` 指向 | 示例 |
| --- | --- | --- |
| 箭头函数 | 外层上下文，无法改变 | `() => this` |
| `new` 调用 | 新创建的对象 | `new F()` |
| 显式绑定 | `call`、`apply`、`bind` 的第一个参数 | `f.call(obj)` |
| 方法调用 | 点号前的对象 | `obj.f()` |
| 普通函数调用 | 严格模式为 `undefined`，否则为全局对象 | `f()` |
| 类字段箭头函数 | 实例本身 | 类中 `onClick = () => {}` |

箭头函数没有自己的 `this`，它在创建时把外层上下文的 `this` 捕获下来。这也是它在回调里不丢失 `this` 的根本原因，而不是某种语法糖。

```js title="this-rules.js"
'use strict';
const obj = {
  name: 'obj',
  normal() { return this?.name; },
  arrow: () => this?.name,     // 捕获模块顶层的 this
};

console.log(obj.normal());     // obj
console.log(obj.arrow());      // undefined，模块顶层 this 为 undefined

const detached = obj.normal;
console.log(detached());       // undefined：点号前的对象丢了
console.log(obj.normal.call({ name: 'x' })); // x

function Ctor() { this.v = 1; }
console.log(new Ctor().v);     // 1
```

`this` 的完整规则在第 05 章已经系统展开，这里只强调与执行上下文的关系：它是「创建时确定」的，所以 `bind` 之后再调用不会被 `call` 覆盖，类中作为字段定义的箭头函数也总能拿到实例。这种确定性与前面提到的作用域链、变量环境一样，都是先建立、后执行的产物。

还有一个细节值得记住：`this` 在创建阶段确定，指的是上下文创建时绑定值被写入内部属性，而箭头函数是在**定义时**捕获外层 `this`，两者时间点略有不同。这解释了为什么类字段箭头函数无论被谁调用都能拿到实例，也解释了为什么在原型方法里返回箭头函数、再把它传给事件回调，`this` 仍然指向实例；但如果返回的是普通函数，`this` 就取决于调用方，会丢失。


::: danger 三种最常见的 this 丢失
回调传给 `setTimeout`、`addEventListener` 处理函数、`Promise.then` 回调，并且在其中使用 `this`，是最常见的丢失场景。要么写成箭头函数，要么在调用处 `bind`，要么使用类字段箭头函数，三者选一，不要混用。
:::

## 内存：可达性与标记清除

内存管理在 JavaScript 里是引擎的工作，开发者需要理解的是**判定回收的依据**。现代引擎普遍采用标记清除：从一组根（全局对象、当前调用栈、闭包）出发，沿着引用关系遍历，能到达的对象是存活的，到不了的就是垃圾。引用计数早已退出主流实现，因为它无法处理循环引用。

可达性有一个常被误解的推论：只要某个对象还能从根出发被访问到，它就一定不会被回收；反过来，一个对象即使「逻辑上已经废弃」，只要还挂在某个可达的位置上，就会一直占内存。绝大多数内存泄漏都源于此。
引擎不会每创建几个对象就回收一次，而是按分配量动态选择时机，同时把回收拆成增量或并发标记，避免长时间停顿。年轻的、存活时间短的对象集中放在新生代，回收成本低；熬过几轮回收后晋升到老生代，那里的回收更昂贵。理解这一分层可以推出两条实践：处理大数组时尽快释放引用，让它停在新生代；长期存活的大缓存应当有上限与淘汰策略，否则会一直占用老生代空间。


常见泄漏场景与成因如下：

| 场景 | 成因 | 典型表现 |
| --- | --- | --- |
| 未解绑的监听 | 监听器持有回调，回调闭包持有节点或大对象 | 反复进入页面后堆内存持续增长 |
| 定时器 | `setInterval` 未被清除，回调闭包持续存活 | 组件卸载后仍在执行、请求重复发出 |
| 闭包持有大对象 | 闭包引用了整份大数组或大响应 | 单次操作后内存不回落 |
| 全局缓存 | 以对象为键的 `Map` 只增不减 | 缓存本身成为根，永不释放 |
| 游离 DOM 引用 | 变量持有已从文档移除的节点 | Detached DOM 树在快照中可见 |

```js title="leak-examples.js"
// 1) 全局缓存：键是 DOM 节点，节点永远无法回收
const cache = new Map();
function remember(node) {
  cache.set(node, node.innerHTML);
}

// 2) 定时器：切换页面后仍持续运行
function startPolling() {
  return setInterval(() => {
    console.log('轮询中');
  }, 1000);
}
const timerId = startPolling();
// 正确的清理：离开页面时 clearInterval(timerId)

// 3) 游离节点：从文档移除后仍被变量引用
function forgetPanel(doc) {
  const removed = doc.querySelector('#old-panel');
  removed?.remove();
  // 只要 removed 这个变量还在，对应子树就不可回收
  return removed;
}

// 4) 监听器：每次渲染都新增，卸载时没有移除
function bindClicks(button) {
  button.addEventListener('click', function onClick() {
    console.log('点击', this.dataset.id);
  });
  // 缺少 removeEventListener，元素与回调互相持有
}

console.log(typeof remember, typeof forgetPanel, typeof bindClicks);
```

排查这些问题的正规路径在渲染优化一章会详细展开：用 Memory 面板的堆快照对比两次操作前后的对象数量，按构造函数排序，重点看 `Detached HTMLElement` 与不断增长的数组。日常防护则是把「谁创建、谁清理」写进组件生命周期：监听、定时器、缓存、订阅都要有对应的销毁函数。

有一种泄漏特别隐蔽：闭包捕获了整个对象，而实际只需要其中一个字段。把对象整体传给闭包，等于让引擎保留对象的全部引用，包括已经用不到的大数组与缓存。解决方式是在创建闭包前先解构出需要的字段，或传值而不是传引用：

```js title="closure-capture.js"
function createHandler(order) {
  // 只保留需要的字段，不把整个 order 带进闭包
  const { id, total } = order;
  return () => console.log('提交订单', id, total);
}

const big = { id: 7, total: 99, lines: new Array(1e6).fill('x') };
const handler = createHandler(big);
handler();                       // 闭包里只有 id 与 total 两个原始值

// 反例：闭包持有整个对象，lines 无法被回收
const leaky = () => console.log('订单', big.id);
console.log(typeof leaky);
```

这也解释了调试面板里一处常见的误判：快照显示某个对象「被闭包引用」，但看不出是哪一行代码，真正的原因往往只是回调里顺手用了整个对象，而调用方以为它已经用完。


## WeakMap、WeakRef 与 FinalizationRegistry

弱引用集合给出了一条与可达性配套的工具：**被弱引用引用的对象，不会因为被引用而存活**。`WeakMap` 的键、`WeakSet` 的成员都是弱引用，键被回收时对应条目自动消失。这正好解决了「用对象做缓存键」造成的泄漏。

```js title="weak-collections.js"
// 给元素附加元数据，元素被回收时条目自动消失
const metaStore = new WeakMap();

function renderMeta(el, meta) {
  metaStore.set(el, meta);
}

// WeakSet：记录「已处理过」的对象，不阻止其回收
const visited = new WeakSet();
function once(obj) {
  if (visited.has(obj)) return false;
  visited.add(obj);
  return true;
}

const obj = { id: 1 };
console.log(once(obj), once(obj));   // true false
console.log(metaStore.has(obj));     // false，从未登记
renderMeta(obj, { dirty: true });
console.log(metaStore.get(obj));     // { dirty: true }
```

弱引用集合有三条硬限制：`WeakMap` 的键、`WeakSet` 的值必须是对象；不可枚举、不可迭代，拿不到「所有条目」，因此不能用来统计、遍历或序列化；没有 `size` 属性。这些限制不是缺陷，而是为了保证垃圾回收的实现效率。需要遍历的缓存就该用 `Map`，并搭配淘汰策略（如 LRU）。
在原生私有字段 `#x` 出现之前，`WeakMap` 是模拟私有状态的常用手段：模块内部持有一个 `WeakMap`，对外只暴露方法，实例被回收时状态条目自动清除。今天声明私有字段已有语法支持，`WeakMap` 更适合「需要附加在第三方对象上、又不希望污染它们」的元数据场景，例如给 DOM 节点记录虚拟滚动的位置、给事件目标记录防抖计时器。


`WeakRef` 与 `FinalizationRegistry` 提供更细粒度的控制：前者用来「可选地」引用一个可能很大的对象，后者在对象被回收后收到通知。它们的 GC 时机完全由引擎决定，不可预测，所以只能用于优化（例如重建耗时资源的缓存），不能用于业务逻辑的正确性。

使用 `WeakRef` 与 `FinalizationRegistry` 时有两处需要特别小心。第一，`deref()` 返回的对象必须在当前同步代码内使用完，因为一旦引用被保存到别处，它就不再是「弱」的，GC 便不会回收它。第二，`FinalizationRegistry` 的回调运行在独立的微任务里，执行时机不确定，甚至可能在页面卸载前都不触发；依赖它做资源释放，会导致「看起来泄漏了」的误报。正确心态是把它们当作可选的优化，而不是资源管理的唯一依赖。

```js title="weakref.js"
const registry = new FinalizationRegistry((label) => {
  console.log('已回收', label);
});

function createPanel() {
  const panel = { title: '大面板', data: new Array(1e5).fill(0) };
  registry.register(panel, panel.title);
  return new WeakRef(panel);
}

let ref = createPanel();
console.log(ref.deref()?.title);   // 可能拿到对象
setTimeout(() => {
  console.log(ref.deref()?.title); // 可能已被回收，返回 undefined
  // 需要对象时重新创建，而不是强行留住
}, 2000);
```

::: warn 不要为了「省内存」而滥用 WeakRef
`WeakRef` 的回收时机受引擎启发式策略影响，同一段代码在不同压力下表现不同。正确的做法是把它当作「缓存可能失效」的信号：`deref()` 返回 `undefined` 时重建对象即可。若用 `WeakRef` 实现引用计数式的资源管理，几乎一定会遇到「明显没用了却迟迟不回收」的问题。
:::

### 弱引用集合的 GC 语义

把三者的回收语义放在一起对照，边界就清楚了：

| 结构 | 谁不影响回收 | 可遍历 | 典型用途 |
| --- | --- | --- | --- |
| `WeakMap` | 键对象 | 否 | 给对象附加元数据与缓存 |
| `WeakSet` | 成员对象 | 否 | 标记去重、循环引用检测 |
| `WeakRef` | `deref()` 返回的对象 | 否 | 可选的大对象缓存 |
| `Map` / `Set` | 都不影响 | 是 | 需要统计、清理与遍历 |

需要特别注意「弱」只作用于特定位置：`WeakMap` 的值、`WeakRef` 被赋值到普通变量之后，都是强引用。常见的错误是让 `WeakRef` 的目标被存进数组做缓存，结果目标永远可达，回收永远不发生。判断是否真正弱引用，看的是「目标对象是否存在除弱引用之外的路径能从根到达」。

## Proxy 与 Reflect：拦截对象行为

`Proxy` 允许为一个目标对象挂上「处理器」，拦截 13 种内部操作（trap），其中最常见的六个是 `get`、`set`、`has`、`deleteProperty`、`apply`、`construct`。

| trap | 拦截的语法 | 典型用途 |
| --- | --- | --- |
| `get` | 读取属性 `obj.x` | 响应式依赖收集、默认值、私有字段 |
| `set` | 赋值 `obj.x = v` | 校验、变更通知、不可变封装 |
| `has` | `'x' in obj` | 白名单字段、虚拟字段 |
| `deleteProperty` | `delete obj.x` | 禁止删除、记录变更 |
| `apply` | 调用函数 `fn()` | 函数包装、参数日志、缓存 |
| `construct` | `new Ctor()` | 构造参数校验、实例缓存 |

`Reflect` 提供与这些 trap 一一对应的方法，语义与默认行为一致。在 trap 内部使用 `Reflect` 而不是手工实现，可以避免遗漏边角情况，同时保留类继承中原型的正确行为。

```js title="proxy-basic.js"
const target = { name: '手册', count: 0 };

const proxy = new Proxy(target, {
  get(t, key, receiver) {
    if (key === 'label') return `${t.name} v${t.count}`;
    return Reflect.get(t, key, receiver);
  },
  set(t, key, value, receiver) {
    if (key === 'count' && typeof value !== 'number') {
      throw new TypeError('count 必须是数字');
    }
    return Reflect.set(t, key, value, receiver);
  },
  has(t, key) {
    return Reflect.has(t, key) || key === 'label';
  },
  deleteProperty(t, key) {
    if (key === 'name') {
      console.warn('name 不允许删除');
      return false;
    }
    return Reflect.deleteProperty(t, key);
  },
});

proxy.count = 1;
console.log(proxy.label, 'label' in proxy);  // 手册 v1 true
try {
  delete proxy.name;                          // 被 trap 拒绝，抛错
} catch (e) {
  console.log('删除被阻止', e.name);
}
console.log(proxy.name);                      // 手册
try {
  proxy.count = 'x';
} catch (e) {
  console.log(e.message);
}
```

trap 还有两条不可违反的不变式：如果目标对象的属性是不可配置、不可写的，`get` 必须返回真实值；`set` 不能让它变成另一个值，否则直接抛 `TypeError`。这也是用 `Proxy` 做校验时，要注意目标对象本身的属性描述符的原因。

一个相关且常见的选择题是「对象可迭代要不要用 `Proxy` 拦截 `Symbol.iterator`」。拦截之后，同一个对象可以按上下文呈现不同的迭代顺序，但 `for...of`、展开运算符、解构都会走同一条 trap，调试时很难看出实际遍历了哪里。除非在做可视化或调试工具，否则不要拦截迭代行为。

::: danger Proxy 的代价
每个被拦截的属性访问都会多一层函数调用，在高频路径（动画循环、大数组遍历）里开销可观；`Proxy` 也无法被 `structuredClone` 复制，`JSON.stringify` 走的是 `get` trap，行为可能被改变。在需要极致性能的渲染循环里，避免让响应式代理对象参与每帧计算，读取普通值后再参与运算。
:::

### 手写一个响应式

`Proxy` 最广为人知的应用是框架的响应式系统。核心只有三件事：读取时收集依赖，赋值时触发依赖，以及嵌套对象也要被代理。下面是一个能把原理讲清的简化版：

```js title="reactivity.js"
const targetMap = new WeakMap(); // 对象 → 属性 → 依赖集合
let activeEffect = null;

function track(target, key) {
  if (!activeEffect) return;
  let deps = targetMap.get(target);
  if (!deps) targetMap.set(target, (deps = new Map()));
  let set = deps.get(key);
  if (!set) deps.set(key, (set = new Set()));
  set.add(activeEffect);
}

function trigger(target, key) {
  const deps = targetMap.get(target)?.get(key);
  deps?.forEach((effect) => effect());
}

const isObject = (v) => v !== null && typeof v === 'object';

function reactive(raw) {
  return new Proxy(raw, {
    get(t, key, receiver) {
      const value = Reflect.get(t, key, receiver);
      track(t, key);
      return isObject(value) ? reactive(value) : value;
    },
    set(t, key, value, receiver) {
      const ok = Reflect.set(t, key, value, receiver);
      trigger(t, key);
      return ok;
    },
  });
}

function effect(fn) {
  activeEffect = fn;
  fn();                       // 首次执行，顺便收集依赖
  activeEffect = null;
}

const state = reactive({ count: 0, user: { name: '李雷' } });
effect(() => console.log('渲染', state.count));
state.count += 1;             // 触发一次
state.user.name = '韩梅梅';    // 嵌套对象同样被追踪
effect(() => console.log('用户', state.user.name));
state.user.name = '王五';
```

真实的框架还要解决分支依赖的清理（`if` 分支切换后旧依赖需要移除）、`Map`/`Set` 的拦截、数组方法与长度、批量更新去重与调度队列。但所有复杂度都建立在上面这三步之上，理解了它，再去读框架源码就不会迷路。

手写版本有一个容易忽略的缺陷：副作用函数里如果访问了会变的属性，依赖集合会不断膨胀。例如 `effect(() => console.log(state.a ? state.b : state.c))`，首次访问 `a` 与 `b`，之后 `a` 变成 `false` 访问 `c`，依赖里同时留着 `a`、`b`、`c`，`b` 变化时回调会被无意义地再执行一次。真实实现会在每次执行前清空该副作用收集到的依赖，再重新收集，这套「清扫与重收集」的机制是响应式系统的关键一环。

## Symbol 与 well-known symbols

`Symbol` 是原始类型，每次调用都返回唯一值，常用作对象上的「内部键」：不会被 `for...in`、`Object.keys`、`JSON.stringify` 发现，适合存放元数据或约定接口，避免与用户属性冲突。`Symbol.for('key')` 则从全局注册表取值，同样的描述返回同一个 Symbol。

真正让 Symbol 有力量的是内置的 well-known symbols，它们定义了 ECMAScript 的扩展协议：

内置 Symbol 的共同特点是「不会出现在普通枚举里」，所以给对象挂上它们不会影响 `Object.keys`、`JSON.stringify` 的结果，也不会与用户数据冲突。这一点让库作者可以把扩展点直接住在对象上，而不必维护一张外部注册表。


| Symbol | 作用 | 使用方 |
| --- | --- | --- |
| `Symbol.iterator` | 定义如何被 `for...of`、展开、解构遍历 | 同步迭代协议 |
| `Symbol.asyncIterator` | 定义如何被 `for await...of` 遍历 | 异步迭代协议 |
| `Symbol.toPrimitive` | 定义对象转原始值的规则 | `+`、比较、模板字符串 |
| `Symbol.toStringTag` | 定义 `Object.prototype.toString` 的标签 | 类型判断、日志 |
| `Symbol.hasInstance` | 定义 `instanceof` 的行为 | 鸭子类型检测 |
| `Symbol.dispose` | 配合 `using` 声明做资源清理 | 显式资源管理提案 |

```js title="well-known.js"
class Money {
  constructor(cents) { this.cents = cents; }

  // 决定转字符串、转数字分别走哪条路
  [Symbol.toPrimitive](hint) {
    if (hint === 'string') return `¥${(this.cents / 100).toFixed(2)}`;
    return this.cents / 100;
  }

  get [Symbol.toStringTag]() {
    return 'Money';
  }

  static [Symbol.hasInstance](obj) {
    return typeof obj?.cents === 'number';
  }
}

const m = new Money(1299);
console.log(`${m}`, m + 1);                          // ¥12.99 13.99
console.log(Object.prototype.toString.call(m));      // [object Money]
console.log({ cents: 5 } instanceof Money);          // true
```

自定义 `Symbol.toPrimitive` 时要留意 `hint` 的三种取值：`'string'`（模板字符串、`String()`）、`'number'`（算术、比较）、`'default'`（`+` 与 `==` 的宽松比较）。只写一个分支时，另外两种会回落到默认逻辑，这往往是隐式转换异常的来源。

`Symbol.toStringTag` 的用途不止日志：一些类型判断工具会读取 `Object.prototype.toString.call(x)` 的结果，给自定义类设置标签之后，这类工具就能正确识别。`Symbol.hasInstance` 则把 `instanceof` 从「原型链判断」改成可自定义的语义，适合鸭子类型（只关心有没有某个方法），但也意味着 `instanceof` 不再保证原型链信息，跨模块使用时要想清楚哪一侧更可信。


## 迭代器与生成器协议

迭代协议规定：一个对象只要有 `[Symbol.iterator]()` 方法，该方法返回一个带 `next()` 的迭代器，它就是可迭代的。`next()` 返回 `{ value, done }`。数组、字符串、`Map`、`Set`、`NodeList` 默认都实现了它，所以能直接 `for...of`。

生成器函数（`function*`）是用**暂停**来产出值的函数：每次 `yield` 挂起并把值交给调用方，下次 `next()` 从挂起点继续。返回值形态已经符合迭代器协议，因此生成器天然就是「惰性序列」的载体。

```js title="generator.js"
// 惰性序列：不提前生成全部元素
function* naturals(start = 1) {
  let n = start;
  while (true) yield n++;
}

function* take(iterable, count) {
  if (count <= 0) return;
  let i = 0;
  for (const v of iterable) {
    yield v;
    if (++i >= count) return;
  }
}

console.log([...take(naturals(10), 5)]);   // [10, 11, 12, 13, 14]

// yield* 委托另一个迭代器，并传递其返回值
function* flatten(list) {
  for (const item of list) {
    if (Array.isArray(item)) yield* flatten(item);
    else yield item;
  }
}
console.log([...flatten([1, [2, [3, 4]], 5])]);

// 双向通信：next 传入的值成为 yield 表达式的结果
function* dialogue() {
  const name = yield '你叫什么？';
  const mood = yield `你好，${name}，心情如何？`;
  return `${name}：${mood}`;
}
const d = dialogue();
console.log(d.next().value);
console.log(d.next('小明').value);
console.log(d.next('不错').value);
```

生成器的两个额外能力值得了解。`return()` 与 `throw()` 可以从外部提前结束或注入异常，`for...of` 在 `break` 时会自动调用 `return()`，这正是资源清理可以挂在 `finally` 里的原因。

这一特性可以直接用来做「资源管理」：把打开、使用、清理写在同一个生成器里，调用方只需 `for...of` 遍历，`break` 或抛错时生成器内部的 `finally` 总会执行。

```js title="generator-resource.js"
function* withResource(path) {
  console.log('打开', path);
  try {
    yield `内容来自 ${path}`;
    yield '第二条内容';
  } finally {
    console.log('关闭', path);     // 无论正常结束还是提前 break 都会执行
  }
}

for (const line of withResource('/a.txt')) {
  console.log(line);
  break;                          // 触发 return()，finally 被执行
}
```
异步生成器（`async function*`）与 `for await...of` 则把惰性序列扩展到了异步数据源，适合处理分页接口、流式响应。

::: note 生成器与 async 的关系
`async` 函数最早就是用生成器加自动执行器模拟出来的：`co` 库把 `yield promise` 改写为等待并回注。理解「生成器暂停、执行器驱动」这个结构，也就理解了 `await` 的暂停点为什么等价于微任务。今天不再需要手写执行器，但这一层认识在解释调试器行为时仍然有用。
:::

生成器还有一个与性能相关的特性：`for...of` 遍历生成器时，每次 `next()` 都是一次函数调用与栈帧切换，在元素量很大、又只是做简单映射的场景下，性能不如直接的 `for` 循环。惰性序列的价值在于「不需要的部分根本不计算」，例如从海量日志中找出前 10 条符合条件的记录；若最终仍要遍历全部元素，普通数组往往更快，代码也更直观。选择时要看数据规模与是否真的只需要前缀。

## defineProperty 与访问器：比字面量更细的控制

对象属性有四个特征：可写（`writable`）、可枚举（`enumerable`）、可配置（`configurable`）、值或访问器。字面量创建的属性四个特征默认都为真，`Object.defineProperty` 则可以逐项指定，不指定的默认为 `false`，这是最容易踩的一个坑。

描述符里最容易被低估的是 `enumerable`：它决定属性是否参与 `for...in`、`Object.keys`、展开运算符、`JSON.stringify` 与 `Object.assign`。内置对象上的方法几乎都是不可枚举的，所以 `for...in` 数组时不会拿到 `map` 和 `filter`，这就解释了「为什么 `for...in` 遍历数组只出下标」；而自定义对象上用 `defineProperty` 定义的方法默认也不可枚举，同样是这个原因。另一个与属性有关的细节是键的顺序：整数键按数值升序，字符串键按插入顺序，Symbol 键永远排在最后。依赖键顺序做序列化时，应当显式排序，而不是赌引擎的枚举顺序。


```js title="defines-property.js"
const config = {};
Object.defineProperty(config, 'version', {
  value: '1.0.0',
  writable: false,      // 不能改
  enumerable: false,    // 不出现在 keys / for...in / JSON 中
  configurable: false,  // 不能再次定义或删除
});

console.log(Object.keys(config));      // []
console.log(config.version);           // 1.0.0
try {
  config.version = '2.0.0';            // 严格模式下抛错
} catch (e) {
  console.log(e.name);                 // TypeError
}

// 访问器：自定义读取与写入的逻辑
const temperatures = new WeakMap();
const sensor = {};
Object.defineProperty(sensor, 'celsius', {
  get() { return temperatures.get(this) ?? 25; },
  set(v) {
    if (typeof v !== 'number') throw new TypeError('需要数字');
    temperatures.set(this, v);
  },
  enumerable: true,
  configurable: true,
});
sensor.celsius = 30;
console.log(sensor.celsius, Object.keys(sensor));
```

访问器与类中的 `get`/`set` 本质相同，区别只在定义位置：前者可以定义在任意对象上，也可以对已有对象后期「改造」；后者在类体里声明，走的是同一条内部机制。需要区分的是「默认不可枚举」这个细节：用 `defineProperty` 定义的方法在 `for...in` 与 `Object.assign` 中都会消失，排查「数据序列化后字段不见了」时先检查属性描述符，往往三分钟就能定位。

## structuredClone 与深拷贝

深拷贝的实现方式有好几种，行为差异很大：

| 方式 | 循环引用 | 函数与原型 | `Date` / `Map` / `Set` | 适用场景 |
| --- | --- | --- | --- | --- |
| 展开运算符 | 不支持 | 函数丢失 | 不保留类型 | 一层浅拷贝 |
| `JSON.parse(JSON.stringify())` | 抛错 | 全部丢失 | 退化为字符串或空对象 | 纯数据、无日期 |
| 手写递归 | 加 `WeakMap` 可支持 | 自行处理 | 需逐一判断 | 有特殊需求 |
| `structuredClone` | 支持 | 抛错 | 正确保留 | 绝大多数场景 |

`structuredClone` 是浏览器与 Node 都内置的标准方案，支持循环引用、`Date`、`Map`、`Set`、`ArrayBuffer`、`Blob`、`Error` 等类型，但无法克隆函数、`Symbol`、`WeakMap`、DOM 节点，遇到会直接抛 `DataCloneError`。

```js title="deep-clone.js"
const original = {
  name: '订单',
  created: new Date('2026-01-01'),
  tags: new Set(['新客']),
  meta: new Map([['source', 'web']]),
};
original.self = original;              // 循环引用

const cloned = structuredClone(original);
console.log(cloned.created instanceof Date, cloned.self === cloned);

// 拷贝时转换：可以传入 transfer 列表转移所有权
const buf = new ArrayBuffer(8);
const copy = structuredClone({ buf }, { transfer: [buf] });
console.log(copy.buf.byteLength, buf.byteLength);  // 8 0

// 需要保留函数与原型时，使用自定义递归
function deepClone(value, seen = new WeakMap()) {
  if (value === null || typeof value !== 'object') return value;
  if (seen.has(value)) return seen.get(value);     // 处理循环引用
  const out = Array.isArray(value)
    ? []
    : Object.create(Object.getPrototypeOf(value));
  seen.set(value, out);
  for (const key of Reflect.ownKeys(value)) {
    out[key] = deepClone(value[key], seen);
  }
  return out;
}

const obj = { fn() { return 1; } };
const manual = deepClone(obj);
console.log(manual.fn());                                    // 1
console.log(Object.getPrototypeOf(manual) === Object.prototype);
```

选择顺序很简单：能用 `structuredClone` 就用它，遇到函数或原型需求再考虑手写递归，`JSON` 往返只适合确定无日期、无 `undefined`、无嵌套特殊结构的纯数据。

手写递归还有两处容易遗漏。其一，复制对象时要保留原型，否则类的实例会退化为普通对象，方法全部丢失；上面用 `Object.create(Object.getPrototypeOf(value))` 解决了这一点。其二，`Object.keys` 会漏掉不可枚举属性与 Symbol 键，需要完整复制时应当用 `Reflect.ownKeys`，并按属性描述符逐一复制，否则获取器和只读属性会在拷贝后变成普通值。这两点决定了「深拷贝」到底是复制数据还是复制对象。

## 正则表达式进阶

正则的功能早已超出「匹配字符串」，但用好它需要分清「语法糖」与「真正的陷阱」。
分析正则时先区分两种目标：验证（判断整个字符串是否符合格式）与提取（从文本中找出所有匹配）。验证应该用 `^` 与 `$` 锚定两端，并且优先使用「排除特定字符」的字符类；提取则往往需要 `g` 标志与 `exec`/`matchAll`，并注意多行文本要加 `m` 标志。混用两者是许多正则 bug 的起点：没有锚定的验证正则在长文本里会匹配到中间片段，看上去「有时对有时错」。


```js title="regex-advanced.js"
// 命名分组：比数字下标可读，可直接解构
const date = /(?<year>\d{4})-(?<month>\d{2})-(?<day>\d{2})/u
  .exec('2026-02-14');
console.log(date.groups.year, date.groups.month);

// 后行断言：密码中至少一个大写字母，且前一位不是数字
const safe = /(?<!\d)[A-Z]/u.test('aG');    // true
const unsafe = /(?<!\d)[A-Z]/u.test('1G');  // false

// matchAll 一次拿到全部匹配与分组信息
const text = 'id=1; id=22; id=333';
const ids = [...text.matchAll(/id=(?<id>\d+)/gu)].map((m) => m.groups.id);
console.log(ids);                            // ['1', '22', '333']

// u 标志让 \p{...} 生效；v 标志是 u 的增强，支持集合运算
console.log(/\p{Script=Han}+/u.test('汉字')); // true
const hasDigit = /[\p{L}--\p{ASCII}]/v;       // v 标志下的字符差集
console.log(hasDigit.test('汉'), hasDigit.test('a'));

// 具名分组 + replace 回调
const masked = '13812345678'.replace(
  /^(?<prefix>\d{3})\d{4}(?<suffix>\d{4})$/u,
  '$<prefix>****$<suffix>',
);
console.log(masked);                         // 138****5678
```

::: danger 灾难性回溯
嵌套量词是最危险的结构：`(a+)+$`、`(\w*)*`、`(.*)*` 在长字符串上会让尝试次数呈指数增长。构造一个长度几十的输入就足以让页面卡死几秒。规避方法有三条：避免嵌套量词；用占有量词或原子组（需要引擎支持，或改用其他写法）；对用户输入的长度设上限，并优先使用更具体的字符类（`[^"]*` 优于 `.*`）。
:::

```js title="regex-backtracking.js"
// 危险写法：嵌套量词，输入越长，回溯次数越呈爆炸式增长
const bad = /(a+)+$/;

// 改进一：合并量词，语义相同但只有单层回溯
const good = /a+$/;

// 改进二：用具体的字符类代替「任意字符 + 量词」
const quoted = /"[^"]*"/;

// 带 g 标志的正则会在多次 test 之间保留 lastIndex
const flag = /id=(\d+)/g;
const s = 'id=1; id=2';
console.log(flag.test(s), flag.lastIndex);  // true 4
console.log(flag.test(s), flag.lastIndex);  // true 10
console.log(flag.test(s), flag.lastIndex);  // false 0，绕回起点

const long = 'a'.repeat(22) + 'b';          // 只多 10 个字符
const t0 = performance.now();
console.log(bad.test(long));                 // false
console.log('危险写法耗时', Math.round(performance.now() - t0));

const t1 = performance.now();
console.log(good.test(long), quoted.test('"hello"'));
console.log('改进写法耗时', Math.round(performance.now() - t1));
```

一组实用规则：`^` 与 `$` 在多行模式下要配合 `m` 标志；`g` 标志会让 `test()` 带上 `lastIndex` 状态，同一个正则复用时要小心结果在「命中」与「未命中」之间来回跳；`replace` 的第二个参数用函数时，函数收到的是全部捕获组与偏移量，修改时注意参数个数。正则写得越具体，性能与可读性都越好。

## 小结

- 执行上下文在创建阶段建立词法环境、变量环境与 `this` 绑定，在执行阶段赋值求值；所谓提升就是「声明已处理、赋值未发生」。
- 作用域链由词法环境串联，闭包捕获的是绑定而不是快照，因此 `var` 循环只共享一个绑定，`let` 每轮新建。
- 垃圾回收依据可达性判定，从根出发不可达才会回收；大多数「内存泄漏」都是对象仍被某些引用挂着。
- 未解绑的监听、未清理的定时器、闭包持有大对象、只增不减的全局缓存、游离 DOM 引用是最常见的五类泄漏。
- `WeakMap` 与 `WeakSet` 的弱引用不阻止回收、不可遍历，适合对象键缓存；`WeakRef` 与 `FinalizationRegistry` 的时机不可预测，只能用于优化。
- `Proxy` 拦截内部操作、`Reflect` 提供对应的默认行为，两者配合可以透明地增强对象；响应式系统的核心是读取收集依赖、写入触发依赖。
- 生成器以暂停方式实现惰性序列与双向通信，`yield*` 可委托其他迭代器；well-known symbols 定义了可迭代、转原始值、类型标签等扩展协议。
- `structuredClone` 支持循环引用与多数内置类型，但不支持函数与原型；`JSON` 往返只适合纯数据。正则要避免嵌套量词造成灾难性回溯。
