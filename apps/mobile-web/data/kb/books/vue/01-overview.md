Vue 的定位很特别：既能当十几行的脚本引进来给老页面加交互，也能撑起上百个页面的中后台系统。这种「同一个框架覆盖从玩具到生产」的能力，来自它「渐进式」的设计。这一章讲清楚它是什么、Vue 3 变了什么、什么时候该用它。

## 渐进式到底是什么意思

Vue 不要求你一次性接受整套技术栈。它把能力拆成一层层，用多少拿多少。

```text title="可以逐层引入的五个层次"
第 1 层  用 CDN 引入，data + 模板，给老页面加交互
第 2 层  单文件组件（SFC），组件化拆分
第 3 层  路由 + 状态管理（Vue Router + Pinia）
第 4 层  构建工具与工程化（Vite、TS、测试、CI）
第 5 层  服务端渲染与全栈（Nuxt 3）
```

```html title="第 1 层：不用构建工具"
<div id="app">
  <p>{{ message }}</p>
  <button @click="count++">{{ count }}</button>
</div>

<script type="module">
  import { createApp, ref } from "vue";

  createApp({
    setup() {
      const message = ref("hello");
      const count = ref(0);
      return { message, count };
    },
  }).mount("#app");
</script>
```

::: tip 渐进式的真实价值
「能只加一个 script 标签」意味着 Vue 可以进入那些不可能重构的老项目。而同一个框架又能长成完整工程，这让团队不必在「小项目用轻量库、大项目换框架」之间反复迁移。
:::

## 两个核心设计

**响应式驱动视图。** 数据变了，视图自动更新，不需要手动找 DOM 改内容。

**组件化 + 单文件组件。** 一个组件的模板、逻辑、样式写在一个 `.vue` 文件里，就近维护。

```vue title="TodoItem.vue"
<script setup>
const props = defineProps({
  todo: { type: Object, required: true },
});

const emit = defineEmits(["toggle"]);
</script>

<template>
  <label class="item" :class="{ done: todo.done }">
    <input
      type="checkbox"
      :checked="todo.done"
      @change="emit('toggle', todo.id)"
    />
    <span>{{ todo.text }}</span>
  </label>
</template>

<style scoped>
.item { display: flex; gap: 8px; }
.done span { text-decoration: line-through; }
</style>
```

## Vue 3 相对 Vue 2 变了什么

| 方面 | Vue 2 | Vue 3 |
| --- | --- | --- |
| 响应式实现 | `Object.defineProperty` | `Proxy` |
| 新增属性 | `Vue.set` 才能响应 | 直接赋值即可 |
| 数组索引/长度 | 部分不响应 | 全部响应 |
| 逻辑复用 | mixin（来源不清、易冲突） | 组合式函数 |
| 类型支持 | 需要 `vue-class-component` 等 | 原生 TS 友好 |
| 打包体积 | 运行时约 22KB | 约 13KB（gzip） |
| 性能 | 全量 diff | 编译期优化 + patchFlag |
| 多根节点 | 不支持 | 支持 Fragment |
| 生态 | Vuex 3、Vue Router 3 | Pinia、Vue Router 4 |

```js title="Proxy 带来的直接差别"
import { reactive } from "vue";

const state = reactive({ list: [] });

// Vue 2 里这两行不会触发更新
state.added = true;
state.list[0] = "x";

// Vue 3 里全都响应
```

::: note Vue 2 已停止维护
Vue 2 于 2023 年底结束官方支持。存量项目可以选择继续用（有社区维护分支），但新项目一律 Vue 3。迁移用官方的 `@vue/compat` 迁移构建逐步过渡。
:::

## 关键新特性：`<script setup>`

Vue 3 推荐的组件写法，编译期语法糖，代码量比 Options API 少三成。

```vue title="同一组件的两种写法"
<!-- Options API -->
<script>
export default {
  props: { title: String },
  data() {
    return { count: 0 };
  },
  computed: {
    doubled() {
      return this.count * 2;
    },
  },
  methods: {
    inc() {
      this.count += 1;
    },
  },
};
</script>

<!-- <script setup> -->
<script setup>
import { computed, ref } from "vue";

const props = defineProps({ title: String });
const count = ref(0);
const doubled = computed(() => count.value * 2);
function inc() {
  count.value += 1;
}
</script>
```

| 对比 | Options API | `<script setup>` |
| --- | --- | --- |
| 逻辑组织 | 按选项分组（data/computed/methods） | 按功能聚合 |
| `this` | 到处都是 | 没有 |
| 类型推断 | 较弱 | 完整 |
| 逻辑复用 | mixin | composable |
| 编译产物 | 运行时解析 | 编译期展开，性能更好 |

::: warn 不要混着写
一个组件里 `<script setup>` 与 Options API 的 `export default` 可以共存，但会让人搞不清数据从哪来。要么全用 `<script setup>`，要么为了 `inheritAttrs: false` 这类少数配置用 `<script>` 配合 `defineOptions`。
:::

## 适合与不适合

| 场景 | 适合度 | 说明 |
| --- | --- | --- |
| 中后台管理系统 | 极高 | 生态成熟，开发效率高 |
| 营销页 / 官网 | 高 | 配合 SSG 效果好 |
| 移动端 H5 | 高 | Vant + 小程序方案成熟 |
| 老项目渐进增强 | 高 | 可以只引一个 script |
| 内容型站点 / SEO 要求高 | 高 | 用 Nuxt 3 做 SSR/SSG |
| 桌面端应用 | 中高 | Electron / Tauri 都能用 |
| 超大规模复杂表格 | 中 | 需要专门优化或虚拟滚动 |
| 强依赖原生能力的场景 | 低 | 用原生或 Flutter |

## 学习路线

```text title="按投入产出排序"
第 1 周  脚手架、响应式、模板指令 ─────────── 第 2-4 章
第 2 周  组件通信、插槽、样式隔离 ─────────── 第 5-6 章
第 3 周  组合式 API、生命周期、进阶特性 ───── 第 7-8 章
第 4 周  路由、Pinia、接口层 ─────────────── 第 10-12 章
第 5 周  工程化、测试、TypeScript ────────── 第 13-15 章
第 6 周  渲染性能、源码原理 ──────────────── 第 9、16 章
长期     架构模式、生态选型、坑与速查 ────── 第 17-20 章
```

三条建议：

1. **先不用 UI 库。** 用原生写两个页面，再上 Element Plus。否则遇到问题分不清是自己的逻辑还是组件库的配置。
2. **理解 ref 与 reactive 的边界。** 前两周的 bug 有一半来自「响应式丢了」。
3. **读一遍编译产物。** 在 Vue SFC Playground 里看 `<script setup>` 编译出的代码，很多「为什么不能那样写」立刻有答案。

## 小结

- 渐进式意味着同一个框架能覆盖「加个交互」到「整站开发」，按需引入。
- 两个核心是响应式驱动视图和单文件组件，逻辑、模板、样式就近维护。
- Vue 3 用 Proxy 重写响应式，新增属性、数组索引都能自动追踪。
- `<script setup>` 是推荐写法，代码更少、类型更好、逻辑按功能聚合。
- 组合式函数取代了 mixin，解决了命名冲突与来源不清的问题。
- 新项目一律 Vue 3；Vue 2 已停止维护，迁移用 `@vue/compat`。
- 中后台、H5、营销页、SEO 站点都合适，强原生能力场景不合适。
- 学的时候先用原生写页面，别一上来就套组件库。
