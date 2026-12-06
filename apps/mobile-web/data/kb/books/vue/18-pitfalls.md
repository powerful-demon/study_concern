Vue 的坑有个共同模式：代码不报错，界面就是不更新。这一章把这类问题连同面试高频题一起列清楚，每条都给现象、原因和改法。

## 响应式丢失

```js title="四种失联方式"
import { reactive, ref } from "vue";

const state = reactive({ user: { name: "ann" }, list: [1, 2] });

// 1. 解构：拿到的是普通值
const { user } = state;
// user.name = "bob";     界面不会更新

// 2. 整体替换：引用断了
let s = reactive({ n: 0 });
s = { n: 1 };             // 新对象不是响应式的

// 3. 传给函数后被普通赋值
function reset(obj) {
  obj = { n: 0 };         // 只改了形参
}

// 4. 用 reactive 包原始值
const bad = reactive(1);  // 无效，返回 1
```

| 场景 | 正确做法 |
| --- | --- |
| 解构对象 | `const { user } = toRefs(state)` |
| 整体替换 | 用 `ref`，改 `state.value = {...}` |
| 传参修改 | 传 `ref` 或返回新值 |
| 原始值 | 一律用 `ref` |

::: warn `ref` 包对象也别解构
`const user = ref({ name: "a" })` 之后 `const { name } = user.value` 同样失联。要解构就用 `toRefs(user.value)`，或干脆不解构，写 `user.value.name`。
:::

## v-if 与 v-for

```vue title="同一个元素上禁止同用"
<!-- Vue 3 里 v-if 优先级高于 v-for -->
<!-- 此时 v-if 访问不到 item，直接报错 -->
<li v-for="item in list" v-if="item.active" :key="item.id">
  {{ item.name }}
</li>

<!-- 正确：把判断包到外层 -->
<template v-for="item in list" :key="item.id">
  <li v-if="item.active">{{ item.name }}</li>
</template>

<!-- 或者用 computed 先过滤 -->
<ul>
  <li v-for="item in activeList" :key="item.id">{{ item.name }}</li>
</ul>
```

::: note Vue 2 与 Vue 3 的优先级相反
Vue 2 里 `v-for` 优先级更高，所以写法能跑但语义不清；Vue 3 改成 `v-if` 更高，旧代码升级后会直接报错。统一改成外层 `template` 过滤，两边都安全。
:::

## key 的三种误用

```vue title="列表 key"
<!-- 错：索引用作 key，删除中间项后状态串位 -->
<li v-for="(row, i) in rows" :key="i">

<!-- 错：每次渲染都生成新 key，节点全部重建 -->
<li v-for="row in rows" :key="Math.random()">

<!-- 对：稳定的业务 id -->
<li v-for="row in rows" :key="row.id">
```

```vue title="强制重建组件的写法"
<!-- 需要「换一个用户就彻底重置表单」时 -->
<UserForm :key="userId" />

<!-- 也可以 -->
<RouterView :key="$route.fullPath" />
```

::: warn `:key="$route.fullPath"` 会让页面完全不缓存
这行代码让路由变化时整个页面重建，等于关掉了组件复用。适合「不同页面要完全隔离」的场景，不适合带 KeepAlive 的后台系统。
:::

## watch 不触发

```js title="五种不触发的情况"
const state = reactive({ user: { name: "a" }, list: [] });
const obj = ref({ n: 1 });

// 1. 监听 reactive 的整体：不会触发
watch(state, () => console.log("never"));

// 2. 监听对象的子属性但没有 deep
watch(() => state.user, () => console.log("x"));
state.user.name = "b";       // 不触发（引用没变）

// 3. 监听 ref 却忘了 .value 的语义
watch(obj, () => console.log("whole"));   // 只有整体替换才触发

// 4. 对象被 isReactive 包了一层原样返回
const same = reactive(state);
watch(same, () => console.log("same"));   // 与第 1 条同理

// 5. 副作用组件已卸载后修改
```

```js title="正确写法"
// 监听深层字段：用 getter + deep
watch(
  () => state.user,
  (val) => console.log("changed", val.name),
  { deep: true }
);

// 监听具体字段最精确
watch(() => state.user.name, (v) => console.log(v));
```

## 更新顺序与 nextTick

```vue title="改完数据立刻读 DOM"
<script setup>
import { nextTick, ref } from "vue";

const visible = ref(false);
const box = ref(null);

async function show() {
  visible.value = true;
  console.log(box.value);        // null，DOM 还没更新
  await nextTick();
  console.log(box.value);        // 拿到元素
}
</script>

<template>
  <div v-if="visible" ref="box">内容</div>
  <button @click="show">显示</button>
</template>
```

| 时序 | 说明 |
| --- | --- |
| 同步修改数据 | 只是把渲染任务放进队列 |
| `nextTick` 前 | DOM 仍是旧的 |
| `await nextTick()` 后 | DOM 已更新 |
| `onUpdated` | 组件更新完后调用 |

## 组件缓存带来的副作用

```vue title="KeepAlive 下的常见问题"
<!-- 列表页被缓存：从详情返回时数据是旧的 -->
<KeepAlive :include="['OrderList']">
  <component :is="current" />
</KeepAlive>

<!-- 修法：在 onActivated 里按需刷新 -->
<script setup>
import { onActivated } from "vue";

onActivated(() => {
  if (needRefresh.value) refetch();
});
</script>
```

::: danger 缓存组件里的定时器与 WebSocket
组件被缓存后不会卸载，`onUnmounted` 不执行。轮询、长连接、动画都要在 `onDeactivated` 里暂停，否则离开页面后还在消耗资源。
:::

## 内存泄漏

```js title="四个最常见来源"
// 1. 监听器未解绑
onMounted(() => window.addEventListener("scroll", onScroll));
// onUnmounted(() => window.removeEventListener("scroll", onScroll));

// 2. 定时器未清理
const t = setInterval(poll, 1000);
// onUnmounted(() => clearInterval(t));

// 3. 全局事件总线累积
bus.on("order", handler);       // 没有 off

// 4. 第三方实例未销毁
const chart = markRaw(echarts.init(el));
// onUnmounted(() => chart.dispose());
```

```js title="怎么查"
// Chrome DevTools → Memory
// 1. 录两次 Heap Snapshot，切到 Comparison 看新增对象
// 2. Performance 面板勾 Memory，反复进出页面看 JS Heap 是否持续上升
// 3. Vue Devtools 看 KeepAlive 缓存了多少组件实例
```

## 其他高频问题

```js title="props 直接修改"
// 反模式：子组件改父组件的数据
props.user.name = "x";        // 警告 + 难以追踪

// 正解一：emit 让父组件改
emit("update:name", "x");

// 正解二：本地副本
const local = ref(props.user.name);
```

```js title="v-model 在自定义组件上的失联"
// 子组件里直接改 props 无效
const props = defineProps({ modelValue: String });
// props.modelValue = "x";     报错

// 用 defineModel 或 emit
const model = defineModel();
model.value = "x";
```

| 现象 | 原因 | 修法 |
| --- | --- | --- |
| 改了数组不更新 | 整体替换了 `reactive` 变量 | 用 `ref` 或改元素 |
| 弹窗样式不生效 | 弹层挂到了 body | `popper-class` 或全局样式 |
| 路由参数变了组件没更新 | 复用了同一组件 | 监听 route 或用 `:key` |
| 图标/图片打包后 404 | 动态拼接路径 | `import` 或 `new URL` |
| 打包后白屏 | `base` 配错 | 与部署子路径一致 |

## 高频面试题

```text title="1. ref 和 reactive 的区别"
ref       包装任意类型，通过 .value 访问
reactive  只接受对象，深层代理

模板中 ref 自动解包，不需要 .value
reactive 解构会丢失响应式，需 toRefs
ref 整体替换仍响应，reactive 不行
推荐：基础类型用 ref，对象两者皆可，团队统一
```

```text title="2. computed 与 watch 的区别"
computed  有返回值、有缓存，用于派生数据
watch     无返回值，用于副作用（请求、日志、操作 DOM）
注意：computed 的 getter 里不要做副作用
```

```text title="3. Vue 3 为什么用 Proxy"
Object.defineProperty 需要预先遍历属性
不能监听新增属性、数组索引与长度

Proxy 可以拦截整个对象的 get/set/delete/has
新增属性、数组下标、Map/Set 都能追踪
代价：不支持 IE，无法 polyfill
```

```text title="4. 为什么需要 key"
diff 只在同层比较，靠 key 判断是否复用同一节点
没有 key：按位置复用，插入删除时状态错位
索引 key：顺序变化后仍错位
业务 id：稳定，能最小移动
```

```text title="5. nextTick 是做什么的"
Vue 更新是异步批量的，数据改了 DOM 还没变
nextTick 把回调放进微任务队列末尾
等本次渲染完成后执行，所以能读到新 DOM
实现：Promise.then 兜底 MutationObserver/setTimeout
```

```text title="6. v-if 与 v-show"
v-if   条件为假时销毁节点，切换成本高、首次成本低
v-show 只是 display: none，切换便宜、首次一定渲染
频繁切换用 v-show，运行时很少变用 v-if
```

```text title="7. 组件通信方式"
父 → 子：props
子 → 父：emit
双向：v-model / defineModel
跨层级：provide / inject
全局：Pinia
插槽：作用域插槽传数据
模板 ref：直接调子组件方法
```

```text title="8. 为什么不建议用 index 作 key"
删除、排序、插入都会改变位置
复用错误的节点 → 输入框内容、动画、组件内部状态串位
只有列表静态、不增删排序时才可以接受
```

```text title="9. KeepAlive 的作用与坑"
缓存组件实例，切回时保留状态（表单、滚动位置）
坑：不会卸载，onUnmounted 不执行
     定时器、请求、长连接要在 deactivated 暂停
     用 max 限制数量，避免内存堆积
```

```text title="10. Vue 3 比 Vue 2 快在哪"
编译期：静态提升、patchFlag、Block Tree
运行时：Proxy 响应式、更细的 diff
体积：Tree-shaking 友好，按需引入
数据：Array/Set/Map 与新增属性都能响应
```

## 小结

- 响应式丢失的四个来源：解构、整体替换、传参赋值、用 `reactive` 包原始值。
- `v-if` 与 `v-for` 不能同元素使用，Vue 3 里 `v-if` 优先级更高会直接报错。
- `key` 用业务 id，索引与随机值都会导致状态串位。
- 监听深层对象要写 getter 加 `deep: true`，`watch` 直接传 `reactive` 对象不会触发。
- 修改数据后要读 DOM，用 `nextTick`。
- KeepAlive 缓存的组件不会触发 `onUnmounted`，副作用要在 `onDeactivated` 停掉。
- 监听器、定时器、第三方实例不清理就是内存泄漏，用 Heap Snapshot 对比定位。
- props 单向数据流不能破坏，改数据通过 emit 或 `defineModel`。
