这一章用来查漏补缺：左栏是 API 速查，右栏是版本对照与容易忘的点。写代码时能直接对照。

## 响应式 API

| API | 用途 |
| --- | --- |
| `ref(v)` | 任意类型，访问 `.value` |
| `reactive(obj)` | 对象深层代理 |
| `shallowRef` / `shallowReactive` | 只追踪第一层 |
| `computed(get/set)` | 派生值，有缓存 |
| `toRefs(obj)` | 拆成一组 ref，保持响应 |
| `toRef(obj, key)` | 取单个属性为 ref |
| `watch` / `watchEffect` | 副作用监听 |
| `readonly` / `markRaw` | 只读代理 / 标记不可代理 |
| `effectScope` | 批量管理副作用 |
| `nextTick` | 等 DOM 更新 |
| `unref` / `isRef` | 取 ref 值 / 判断 |

```js title="常用组合"
import {
  computed, reactive, ref, toRefs, watch, watchEffect, nextTick,
} from "vue";

const state = reactive({ items: [], picked: null });
const { items, picked } = toRefs(state);

const total = computed(() =>
  items.value.reduce((s, i) => s + i.price, 0)
);

watch(picked, (val, old) => console.log("pick", old, "→", val));

watchEffect(() => {
  // 自动追踪依赖
  document.title = `共 ${total.value} 元`;
});

items.value.push({ price: 10 });
await nextTick();
```

::: warn `watch` 直接传 `reactive` 对象不会触发
`watch(state, cb)` 里的 `state` 是代理对象，引用不变，所以永远不会执行。要么用 getter `() => state.a`，要么加 `{ deep: true }` 并传 getter。
:::

## 组件 API

| API | 用途 |
| --- | --- |
| `defineProps` | 声明 props |
| `defineEmits` | 声明事件 |
| `defineModel` | `v-model` 双向绑定（3.4+） |
| `defineExpose` | 暴露给父组件 |
| `defineOptions` | 声明 name、inheritAttrs 等 |
| `defineSlots` | 插槽类型（TS） |
| `useTemplateRef` | 模板 ref（3.5+） |

```vue title="一个完整的子组件"
<script setup>
import { useTemplateRef } from "vue";

defineOptions({ name: "SearchBox" });

const props = defineProps({
  placeholder: { type: String, default: "搜索" },
  loading: Boolean,
});

const emit = defineEmits(["search", "clear"]);

const model = defineModel({ type: String, default: "" });
const inputEl = useTemplateRef("input");

function focus() {
  inputEl.value?.focus();
}

defineExpose({ focus });
</script>

<template>
  <input ref="input" v-model="model" :placeholder="props.placeholder" />
  <button :disabled="loading" @click="emit('search', model)">搜索</button>
</template>
```

## 模板指令

| 指令 | 作用 |
| --- | --- |
| `v-text` / `v-html` | 插入文本 / HTML（注意 XSS） |
| `v-show` | 切换 `display` |
| `v-if` / `v-else-if` / `v-else` | 条件渲染 |
| `v-for` | 列表渲染，配 `:key` |
| `v-on` / `@` | 事件绑定 |
| `v-bind` / `:` | 属性绑定 |
| `v-model` | 双向绑定 |
| `v-slot` / `#` | 插槽 |
| `v-pre` | 跳过编译 |
| `v-once` | 只渲染一次 |
| `v-memo` | 依赖不变则跳过更新 |
| `v-cloak` | 渲染前隐藏 |

```vue title="修饰符速查"
<template>
  <form @submit.prevent="onSubmit">
    <input v-model.trim="name" />
    <input v-model.number="age" type="number" />
    <input v-model.lazy="note" />
    <button @click.stop="close">关闭</button>
    <div @click.self="onOuter">只在自身点击时触发</div>
    <div @scroll.passive="onScroll">滚动</div>
    <input @keyup.enter.exact="submit" />
  </form>
</template>
```

| 修饰符 | 作用 |
| --- | --- |
| `.prevent` | `preventDefault()` |
| `.stop` | `stopPropagation()` |
| `.self` | 只处理自身触发 |
| `.once` | 只触发一次 |
| `.passive` | 提升滚动性能 |
| `.lazy` / `.number` / `.trim` | `v-model` 行为 |

## 生命周期

| Composition API | 时机 |
| --- | --- |
| `onBeforeMount` | 挂载前，无 DOM |
| `onMounted` | 挂载后，有 DOM |
| `onBeforeUpdate` | 数据变、DOM 未更 |
| `onUpdated` | DOM 已更新 |
| `onBeforeUnmount` | 卸载前，DOM 还在 |
| `onUnmounted` | 卸载后，做清理 |
| `onActivated` / `onDeactivated` | KeepAlive 激活 / 停用 |
| `onErrorCaptured` | 捕获后代错误 |

```js title="清理清单"
import { onMounted, onUnmounted } from "vue";

onMounted(() => {
  const timer = setInterval(tick, 1000);
  window.addEventListener("resize", onResize);
  onUnmounted(() => {
    clearInterval(timer);
    window.removeEventListener("resize", onResize);
  });
});
```

## Vue Router 速查

```js title="配置与使用"
import { createRouter, createWebHistory } from "vue-router";

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    { path: "/", component: () => import("@/views/Home.vue") },
    {
      path: "/orders/:id",
      name: "order",
      component: () => import("@/views/Order.vue"),
      props: true,
      meta: { requiresAuth: true },
    },
    { path: "/:pathMatch(.*)*", component: NotFound },
  ],
});

router.beforeEach((to) => {
  if (to.meta.requiresAuth && !isLogin()) {
    return { name: "login", query: { redirect: to.fullPath } };
  }
});
```

| API | 用途 |
| --- | --- |
| `useRouter()` | 路由实例，`push` / `replace` / `back` |
| `useRoute()` | 当前路由，`params` / `query` / `meta` |
| `RouterLink` | 声明式跳转 |
| `RouterView` | 渲染匹配组件 |
| `beforeEach` / `afterEach` | 全局守卫 |
| `beforeEnter` | 路由独享守卫 |
| `onBeforeRouteLeave` | 组件内守卫 |

## Pinia 速查

```js title="store 定义与使用"
import { defineStore } from "pinia";
import { computed, ref } from "vue";

export const useUserStore = defineStore("user", () => {
  const user = ref(null);
  const isLogin = computed(() => !!user.value);

  async function login(payload) {
    user.value = await api.login(payload);
  }

  function logout() {
    user.value = null;
  }

  return { user, isLogin, login, logout };
});

// 组件里
const store = useUserStore();
const { user } = storeToRefs(store);   // 保持响应
store.login({ name: "ann" });
```

| API | 用途 |
| --- | --- |
| `defineStore(id, setup)` | 定义 store |
| `storeToRefs(store)` | 解构保持响应 |
| `$patch(obj)` | 批量修改 |
| `$reset()` | 重置（选项式写法才有） |
| `$subscribe(cb)` | 监听变化 |
| `$onAction(cb)` | 监听 action |

::: warn setup 式 store 没有 `$reset`
`setup` 写法里 `$reset()` 不存在（3.5 之后部分版本支持），需要自己实现：把 state 抽成一个工厂函数重新赋值。
:::

## Vue 2 到 Vue 3 对照

| Vue 2 | Vue 3 |
| --- | --- |
| `data()` / `methods` | `ref` / `reactive` / 函数 |
| `computed` 选项 | `computed()` |
| `watch` 选项 | `watch` / `watchEffect` |
| `mounted` 等选项 | `onMounted` 等 |
| `this.$emit` | `defineEmits` + `emit` |
| `this.$refs` | 模板 ref |
| `props` 选项 | `defineProps` |
| `Vue.set(obj, k, v)` | 直接赋值 |
| `new Vue({...}).$mount` | `createApp(...).mount` |
| `Vue.use(plugin)` | `app.use(plugin)` |
| `Vue.prototype.x` | `app.config.globalProperties.x` |
| `filters` | 用方法或 `computed` |
| `$children` / `$listeners` | 移除，改用 ref 与 attrs |
| `Vuex` | `Pinia` |
| `Vue Router 3` | `Vue Router 4` |
| `beforeDestroy` | `onBeforeUnmount` |
| `destroyed` | `onUnmounted` |
| 事件总线 `$bus` | 用 mitt 或 Pinia |

```js title="实例方法迁移"
// Vue 2
Vue.prototype.$http = http;

// Vue 3
const app = createApp(App);
app.config.globalProperties.$http = http;

// 组合式里更推荐直接 import
import { http } from "@/utils/http";
```

## 一页速记

```text title="容易忘的点"
ref 在模板中自动解包         脚本里要写 .value
reactive 解构丢响应式        用 toRefs
整体替换 reactive 变量       改用 ref
watch 传 reactive 对象       不触发，用 getter + deep
v-if 与 v-for 同元素          Vue 3 报错
key 用索引                   增删排序会串位
nextTick                     改数据后读 DOM 前必须等
KeepAlive 缓存组件           onUnmounted 不执行
Teleport 到 body             样式要自带或全局
defineModel                  3.4 起替代 modelValue 手写
:deep()                      穿透子组件，尽量少用
vue-tsc                      才能检查 .vue 里的类型
```

::: key 学 Vue 的终点
不是背完 API，而是能预测三件事：**改了数据界面会不会更新**、**组件什么时候创建与销毁**、**一次操作会触发多少渲染**。这三件事分别对应第 3、8、16 章。把这三块吃透，剩下都是查文档。
:::

## 小结

- 响应式 API 的核心是 `ref`/`reactive` 的选择与 `toRefs` 保持响应。
- 组件 API 收敛成 defineProps、defineEmits、defineModel、defineExpose 四件套。
- 模板指令与修饰符记住 `v-memo`、`v-once`、`.passive`、`.exact` 这几个不常用的。
- 生命周期重点是「`onMounted` 才有 DOM」与「`onUnmounted` 必须清理」。
- 路由用 `beforeEach` 返回值做拦截，Pinia 用 `storeToRefs` 解构。
- Vue 2 到 Vue 3 的迁移大头是 `this` 的消失、`Vue.set` 的移除与状态库的更换。
- 判断代码行为看三件事：数据会不会更新、组件何时销毁、一次操作触发多少渲染。
