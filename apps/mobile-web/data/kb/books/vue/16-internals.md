面试问「Vue 的响应式原理」，答「用 Proxy 包一层」只能过第一轮。真正考察的是依赖收集的时机、调度器怎么合并更新、模板编译成了什么。这一章按源码的主干顺序讲。

## 整体结构

```text title="Vue 3 的三个包"
@vue/reactivity   ref / reactive / effect / computed / watch
@vue/compiler-dom 模板 → render 函数
@vue/runtime-dom  createApp / patch / 组件实例 / 事件
vue              把上面三个打包在一起
```

| 包 | 职责 |
| --- | --- |
| `reactivity` | 纯响应式系统，不依赖 DOM |
| `compiler-core` / `compiler-dom` | 编译模板为渲染函数 |
| `runtime-core` | 组件实例、虚拟 DOM、diff 与调度 |
| `runtime-dom` | DOM 操作、属性/事件更新、`createApp` |

::: note 响应式可以单独用
`@vue/reactivity` 不依赖 Vue 运行时，可以单独拿来做状态管理库。理解这一点就明白：响应式和视图层是解耦的两层。
:::

## 依赖收集：手写一个简化版

核心只有三个东西：`effect`（副作用）、`track`（收集）、`trigger`（触发）。

```js title="简化版响应式（约 40 行）"
const targetMap = new WeakMap();
let activeEffect = null;

function effect(fn) {
  activeEffect = fn;
  fn();
  activeEffect = null;
}

function track(target, key) {
  if (!activeEffect) return;
  let depsMap = targetMap.get(target);
  if (!depsMap) targetMap.set(target, (depsMap = new Map()));
  let deps = depsMap.get(key);
  if (!deps) depsMap.set(key, (deps = new Set()));
  deps.add(activeEffect);
}

function trigger(target, key) {
  const deps = targetMap.get(target)?.get(key);
  if (!deps) return;
  [...deps].forEach((fn) => fn());
}

function reactive(obj) {
  return new Proxy(obj, {
    get(target, key, receiver) {
      track(target, key);
      return Reflect.get(target, key, receiver);
    },
    set(target, key, value, receiver) {
      const ok = Reflect.set(target, key, value, receiver);
      trigger(target, key);
      return ok;
    },
  });
}
```

```js title="验证"
const state = reactive({ count: 0, other: 1 });

effect(() => console.log("count is", state.count));

state.count += 1;    // 只触发一次
state.other += 1;    // 不触发
```

## 真实实现里的四个加强

真实的 `@vue/reactivity` 在上面基础上做了几件事：

| 机制 | 解决的问题 |
| --- | --- |
| 嵌套 effect 用栈管理 | `activeEffect` 需要恢复外层 |
| `cleanup` 移除旧依赖 | 分支切换后旧依赖还在，导致多余触发 |
| `Ref` 的依赖挂在 `dep` 上 | `ref` 不是对象，没法用 Proxy |
| 调度器 `scheduler` | 更新不立即执行，交给队列合并 |

```js title="分支切换的依赖清理"
const state = reactive({ ok: true, a: 1, b: 2 });

effect(() => {
  // 第一次只依赖 ok 和 a
  console.log(state.ok ? state.a : state.b);
});

// 若不清理旧依赖，改 b 也会触发（错误）
// cleanup 后：ok 变成 false，依赖变成 ok 和 b
```

::: key 依赖不是「记录一次」，而是「每次重新收集」
effect 每次执行前先清空自己加入过的所有依赖集合，运行时重新收集。这就是 `v-if` 切换分支后，另一分支的数据变化不会再触发的原因。
:::

## 调度器与批量更新

```js title="调度器把同步更新变成异步批处理"
let queue = new Set();
let isFlushing = false;

function queueJob(job) {
  queue.add(job);
  if (!isFlushing) {
    isFlushing = true;
    Promise.resolve().then(flushJobs);
  }
}

function flushJobs() {
  try {
    queue.forEach((job) => job());
  } finally {
    queue.clear();
    isFlushing = false;
  }
}
```

```js title="同一次同步修改只渲染一次"
import { nextTick, ref } from "vue";

const count = ref(0);
let renders = 0;

watchEffect(() => {
  renders += 1;
  console.log("render", count.value);
});

count.value = 1;
count.value = 2;
count.value = 3;

// 只打印 render 3
```

::: tip nextTick 就是等这个队列清空
`nextTick(cb)` 把回调推到微任务队列末尾，等渲染任务执行完再跑。所以修改数据后想读到最新 DOM，就必须 `await nextTick()`。
:::

## 模板编译产物

```vue title="输入"
<template>
  <div class="box">
    <p>静态文本</p>
    <span>{{ count }}</span>
  </div>
</template>
```

```js title="输出（简化）"
import { createElementVNode as _createElementVNode,
  toDisplayString as _toDisplayString, openBlock as _openBlock,
  createElementBlock as _createElementBlock } from "vue";

const _hoisted_1 = { class: "box" };
const _hoisted_2 = _createElementVNode("p", null, "静态文本", -1);

export function render(_ctx, _cache) {
  return (_openBlock(), _createElementBlock("div", _hoisted_1, [
    _hoisted_2,
    _createElementVNode("span", null, _toDisplayString(_ctx.count), 1),
  ]));
}
```

| 现象 | 含义 |
| --- | --- |
| `_hoisted_1` | 静态节点被提升，只创建一次 |
| 末尾的 `1` | patchFlag，表示只需更新文本 |
| `-1` | 该节点没有动态部分，diff 直接跳过 |
| `_openBlock()` / `Block` | 只收集动态子节点，形成扁平列表 |

::: note 从 Block 到 diff
开了 Block 之后，diff 时不需要遍历整棵树，只看动态节点列表。这就是 Vue 3 比 Vue 2 快的主要来源之一——把「找变化」的成本从渲染搬到了编译期。
:::

## 虚拟 DOM 与 patch

```js title="patch 的核心分支"
function patch(n1, n2, container) {
  if (n1 && n1.type !== n2.type) {
    unmount(n1);
    n1 = null;
  }

  const { type, shapeFlag } = n2;

  if (typeof type === "string") {
    processElement(n1, n2, container);
  } else if (shapeFlag & ShapeFlags.COMPONENT) {
    processComponent(n1, n2, container);
  }
}
```

**同层比较 + key 复用**是 diff 的两个前提：只比较同一层，不跨层移动；同层用 key 判断「是不是同一个节点」。所以 `key` 用索引在插入删除时会错位，因为顺序变了但 key 没变。

```js title="key 为什么影响复用"
// 列表项用索引作 key：删除第一项后
// 索引 0 对应的是原来的第二项，但 DOM 被复用
// → 内部状态（输入框内容、动画）串位

<li v-for="(item, i) in list" :key="i">...</li>
// 改成
<li v-for="item in list" :key="item.id">...</li>
```

## KeepAlive 的实现思路

```js title="核心就是一个缓存 Map"
const cache = new Map();

function keepAliveHook(vnode) {
  const key = vnode.key ?? vnode.type;
  if (cache.has(key)) {
    return cache.get(key);      // 命中：直接复用旧的 vnode
  }
  cache.set(key, vnode);
  return vnode;
}
```

真实实现还要处理：`max` 超出时按 LRU 淘汰、`include`/`exclude` 的正则匹配、`activated`/`deactivated` 钩子在内部 `vnode` 移动时的派发。

## 一个组件从创建到卸载

```text title="粗略的执行链路"
createApp(App).mount('#app')
  └─ createVNode(App) ─► patch(null, vnode) ─► processComponent
       ├─ createComponentInstance  创建组件实例
       ├─ setupComponent           执行 setup、处理 props
       ├─ setupRenderEffect        建立渲染 effect
       │    └─ render() → vnode → patch(旧, 新)
       └─ 数据变化 → scheduler → 重新执行渲染 effect
  └─ unmount ─► 执行 unmounted 钩子、清理依赖
```

## 小结

- Vue 3 拆成 reactivity、compiler、runtime 三层，响应式可以独立使用。
- 依赖收集靠 `effect` 记录 `activeEffect`，代理的 `get` 里 `track`、`set` 里 `trigger`。
- 每次执行前清理旧依赖，才能正确处理分支切换。
- 调度器把同步修改合并到一个微任务里批量执行，所以一次同步改多次只渲染一次。
- `nextTick` 就是在等这个微任务队列清空。
- 编译期静态提升与 patchFlag 让 diff 只看动态节点，这是性能提升的主因。
- diff 只在同层比较，`key` 决定复用，用索引作 key 会串位。
- `KeepAlive` 本质是组件 vnode 的缓存表加 LRU 淘汰。
