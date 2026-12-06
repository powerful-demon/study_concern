列表页里的每一行都要显示状态、按钮、行内编辑，于是有人把几百行代码塞进一个 `.vue` 文件；后来另一个页面也要同样的行，复制出去改了三个月，两边渐渐长成两个东西。再后来，子组件发现数据不对，直接在内部改了传进来的 props，父组件的数据跟着变，问题传到第三个页面时谁都说不清是谁改的。

组件是 Vue 里唯一的复用单元，它同时承担四件事：结构（模板）、状态（`ref`）、接口（props 与 emit）、内容定制（插槽）。把这四件事的边界定清楚，后面的复用、测试、维护才有基础。

## SFC 三段结构与 script setup

一个单文件组件由 `<script>`、`<template>`、`<style>` 三块组成，`<style>` 可以有多块。使用 `<script setup>` 时，脚本里的顶层绑定会自动暴露给模板，不需要 `return`。

```vue title="Badge.vue"
<template>
  <span :class="['badge', tone]">{{ text }}</span>
</template>

<script setup>
import { computed } from 'vue'

// 编译后等价于：把模板放进 setup() 的返回里
const props = defineProps({
  text: { type: String, default: '' },
  tone: { type: String, default: 'info' },
})
const label = computed(() => props.text || '未命名')
</script>

<style scoped>
.badge { padding: 2px 8px; border-radius: 999px; }
</style>
```

编译结果大致是：模板被编译成 `render` 函数，与 `<script setup>` 合并成一个 `setup()`，顶层绑定通过闭包直接可见；如果没有其他 `<script>` 块，组件就只导出这个 `setup`，配合 `render` 组成组件对象。实际产物里还包括 `__name`、`__scopeId`、`inheritAttrs` 等若干字段。

::: note 与 Options API 的关系
Options API 仍然可用，`data`、`methods`、`computed` 都是围绕 `setup()` 的语法糖，它们在同一个 `setup` 里被转换。新项目以 `<script setup>` 为主，读到老项目时知道二者共用一套响应式与生命周期即可。
:::

`<script setup>` 里不能写 `export default`，需要额外导出时写一个普通的 `<script>` 块。`defineProps`、`defineEmits`、`defineExpose`、`defineModel` 这类宏只在 `<script setup>` 中可用，不是运行时函数，编译时会被替换掉。

## props：入口与单向数据流

```vue title="UserCard.vue"
<template>
  <p>{{ name }} - {{ role }} - {{ age }}</p>
</template>

<script setup>
const props = defineProps({
  name: { type: String, required: true },
  role: { type: String, default: 'member' },
  age: {
    type: Number,
    default: 0,
    validator: v => v >= 0 && v < 150,
  },
  tags: { type: Array, default: () => [] },
})
</script>
```

运行时写法支持 `type`、`required`、`default`、`validator`。`type` 只做类型检查，数组与对象类型的 `default` 必须是工厂函数，否则所有实例共享同一个引用。校验失败只在开发环境打印警告，不会抛错，也不会阻断渲染，业务校验仍要自己做。

props 是单向的：父组件可以修改传给子组件的值，子组件不能改 props。子组件直接改 props，开发环境会警告，更麻烦的是数据流向变得不可追踪，父组件根本不知道是谁改的。

::: danger 直接改 props 在运行时是「成功」的
`props.name = 'x'` 不会抛错，只是被拦截并给出警告；`props.list.push(x)` 连警告都不一定有，因为它改的是对象内部。父层的 `computed` 缓存、`watch` 回调、开发者工具里的快照都会因此难以理解。
:::

正确的做法是让子组件只负责「提出修改」，由父组件决定是否接受：

```vue title="EditName.vue"
<template>
  <!-- 正确：用本地副本承接编辑，提交时通知父组件 -->
  <input v-model="draft" />
  <button @click="$emit('update:name', draft)">保存</button>
</template>

<script setup>
import { ref, watch } from 'vue'

const props = defineProps({ name: { type: String, default: '' } })
const emit = defineEmits(['update:name'])

const draft = ref(props.name)
// 父组件从外部改值时同步副本
watch(() => props.name, v => { draft.value = v })
</script>
```

::: warn 不要直接修改数组与对象的 props
`props.list.push(x)` 在运行时是允许的，因为拿到的是父组件同一个对象的引用，但它依然是反模式：父层的 `computed` 缓存、`watch` 回调、开发者工具里的数据快照都会因此变得难以理解。需要修改时从父组件传一个函数进来，或者用 `v-model` 形式的双向绑定。
:::

| 场景 | 错误做法 | 正确做法 |
| --- | --- | --- |
| 子组件要「改值」 | 直接给 prop 赋值 | 触发事件让父组件改 |
| 子组件要编辑副本 | 无副本直接写回 | 本地 `ref` 副本 + 提交事件 |
| 父组件传数组 | 子组件 `push` | 传回调，由父组件更新 |
| 需要默认对象 | `default: {}` | `default: () => ({})` |
| 非 prop 属性 | 写在 props 里 | 让它落到根元素 |

## 事件与 v-model

`defineEmits` 声明事件并返回 `emit` 函数。声明不是为了运行时拦截，而是为了类型、文档与校验：没声明就触发的事件，在开发环境会给出警告。

```vue title="SearchBar.vue"
<template>
  <button @click="onClick">搜索</button>
</template>

<script setup>
const emit = defineEmits({
  search: query => typeof query === 'string',
  clear: null,
})

function onClick() {
  emit('search', 'vue')
  emit('clear')
}
</script>
```

Vue 3 的事件名区分大小写，模板里推荐用 kebab-case 监听（`@update:value`），脚本里用 `emit('update:value')` 触发；同一项目里混用大小写会导致「明明触发了却收不到」。

组件的 `v-model` 就是 `modelValue` 属性加上 `update:modelValue` 事件的组合：

```vue title="BaseInput.vue"
<template>
  <input :value="modelValue" @input="onInput" />
</template>

<script setup>
const props = defineProps({ modelValue: { type: String, default: '' } })
const emit = defineEmits(['update:modelValue'])

function onInput(e) {
  emit('update:modelValue', e.target.value)
}
</script>
```

父组件写 `<BaseInput v-model="text" />`，等价于 `:model-value="text" @update:model-value="text = $event"`。想同时绑定多个维度，就传参数名：`v-model:title`、`v-model:count`，子组件分别声明 `title` 与 `count` 两个 props，并触发 `update:title`、`update:count`。Vue 3.4 之后可以用 `defineModel()` 宏，把 `props` 声明与 `emit` 合成一行，且同样支持参数与修饰符。

子组件不要在触发 `update:modelValue` 的同时偷偷改别的 prop、发请求或写 store，否则父组件看到的是「值变了但外面也变了」。输入框类组件应保持纯函数式：输入什么就传出什么，格式化交给父层或 `computed`。

## 插槽：默认、具名与作用域

插槽让父组件决定子组件内部的一部分内容。默认插槽是最常见的形式，具名插槽按名字分发，作用域插槽把子组件内部的数据传回给父组件的模板使用。

```vue title="Card.vue"
<template>
  <section class="card">
    <!-- 具名插槽，带默认内容 -->
    <header>
      <slot name="header">默认标题</slot>
    </header>
    <!-- 默认插槽 -->
    <slot />
    <!-- 作用域插槽：把内部数据传给父模板 -->
    <footer>
      <slot name="footer" :count="count" :total="total" />
    </footer>
  </section>
</template>

<script setup>
import { ref } from 'vue'

const list = ref([1, 2, 3])
const count = list.value.length
const total = 100
</script>
```

```vue title="ListPage.vue"
<template>
  <Card>
    <template #header>
      <h3>订单列表</h3>
    </template>
    <p>正文内容走默认插槽</p>
    <template #footer="{ count, total }">
      <span>共 {{ count }} 条，合计 {{ total }} 元</span>
    </template>
  </Card>
</template>

<script setup>
import Card from './Card.vue'
</script>
```

具名插槽的简写是 `<template #header>`，等价于 `<template v-slot:header>`。作用域插槽的关键在于：`slot` 上的属性构成一个对象，父模板通过 `#footer="{ count, total }"` 解构它，`slot` 上没写的名字父模板就拿不到。

| 形态 | 子组件写法 | 父组件写法 | 适用 |
| --- | --- | --- | --- |
| 默认插槽 | `<slot />` | 直接写在标签之间 | 弹窗主体、卡片内容 |
| 具名插槽 | `<slot name="footer" />` | `<template #footer>` | 头部、底部操作区 |
| 作用域插槽 | `<slot :row="row" />` | `<template #default="{ row }">` | 表格、列表的行渲染 |

## provide 与 inject 简介

组件层级比较深时，逐层传 props 会把无关的中间组件也拖进来。`provide` 在祖先组件声明数据，任意深度的后代都能 `inject`。

```js title="theme-context.js"
import { inject, provide, readonly, ref } from 'vue'

const THEME_KEY = Symbol('theme')

export function provideTheme() {
  const theme = ref('light')
  const toggle = () => {
    theme.value = theme.value === 'light' ? 'dark' : 'light'
  }
  // 用 readonly 暴露状态，只把修改函数传下去
  provide(THEME_KEY, { theme: readonly(theme), toggle })
}

export function useTheme() {
  const ctx = inject(THEME_KEY)
  if (!ctx) throw new Error('useTheme 必须在 provideTheme 内部使用')
  return ctx
}
```

这里只做简介：`provide`/`inject` 的响应式传递、`Symbol` key、默认值与协作者之间的边界，会在第 07 章展开。使用上先记住两点：只传 `readonly` 数据加修改函数，避免后代随意改；key 用 `Symbol`，避免字符串命名冲突。

## 动态组件、KeepAlive 与异步组件

```vue title="TabSwitch.vue"
<template>
  <!-- 动态组件：is 可以是组件对象，也可以是已注册的名字 -->
  <component :is="current" :data="data" @change="onChange" />

  <!-- KeepAlive 缓存切换过的组件实例 -->
  <KeepAlive :include="['ProfileTab', 'SettingTab']" :max="6">
    <component :is="current" />
  </KeepAlive>

  <!-- 异步组件 + Suspense 兜底 -->
  <Suspense>
    <template #default>
      <AsyncChart />
    </template>
    <template #fallback>
      <p>加载中…</p>
    </template>
  </Suspense>
</template>

<script setup>
import { defineAsyncComponent, shallowRef } from 'vue'

const current = shallowRef('ProfileTab')
const data = shallowRef({})
function onChange() {}

const AsyncChart = defineAsyncComponent(() =>
  import('./HeavyChart.vue')
)
</script>
```

`<component :is>` 切换时会销毁旧组件、创建新组件，组件内部状态与滚动位置都会丢失；`<KeepAlive>` 用缓存避免这个问题，`include`/`exclude` 按组件名匹配，`max` 限制最多缓存几个实例，超出时按 LRU 淘汰。被缓存的组件切走时触发 `onDeactivated`，切回时触发 `onActivated`，是从缓存取回而不是重新挂载。`defineAsyncComponent` 把动态 `import()` 包成组件，支持 `loadingComponent`、`errorComponent`、`delay`、`timeout` 与 `onError`；配合 `<Suspense>` 时，异步组件的 `async setup` 完成前显示 `#fallback` 内容。

::: note 缓存也不是免费的
`KeepAlive` 保存的是整个组件实例，内部的大数组、图表、定时器都会一直占着内存。缓存页签类组件时，记得在 `onDeactivated` 里暂停轮询与动画，避免后台页签持续消耗。
:::

## 命名与自闭合标签

组件名统一用 PascalCase（`UserCard.vue`），在模板里也用 PascalCase 引用，与原生 HTML 标签能一眼区分。kebab-case 写法在 DOM 模板（直接用 HTML 写页面）里是必须的，因为 HTML 不区分大小写；SFC 里两种都可以，但混用会降低可读性。三类情况容易踩坑：组件名与原生标签冲突（如 `menu`、`header`、`switch`）；SFC 里自闭合 `<Comp />` 没问题，但写进 `.html` 文件时浏览器不认，必须写成 `<comp></comp>`；递归组件要 `defineOptions({ name: 'TreeNode' })` 显式命名，否则无法在模板里引用自己。

| 规则 | 推荐 | 说明 |
| --- | --- | --- |
| 文件与注册名 | PascalCase | `UserCard.vue` 注册为 `UserCard` |
| 模板内引用 | PascalCase | `<UserCard />` 与原生标签区分 |
| DOM 内模板 | kebab-case | `<user-card></user-card>` 带闭合标签 |
| 递归组件 | 显式 `name` | 用 `defineOptions({ name })` |
| 与原生冲突 | 加前缀 | `BaseHeader`、`AppMenu` |

## 小结

- SFC 由 `<script setup>`、`<template>`、`<style>` 组成，`<script setup>` 顶层绑定自动暴露给模板，编译后与 `render` 合并为一个组件。
- props 是单向数据流：子组件不能直接修改，需要改值时触发事件或本地副本加提交事件，数组与对象尤其不能就地改。
- `defineProps` 的运行时校验只在开发环境生效，对象与数组的默认值必须用工厂函数，业务校验仍要自己写。
- 事件的 `kebab-case` 命名要统一，组件 `v-model` 是 `modelValue` 加 `update:modelValue`，多个维度用 `v-model:name` 参数形式。
- 插槽分默认、具名、作用域三种：具名用于结构分区，作用域插槽把子组件内部数据交给父模板渲染。
- 深层传参可用 `provide`/`inject`，只暴露 `readonly` 数据加修改函数，key 用 `Symbol` 避免命名冲突。
- `<component :is>` 切换会重建实例，`<KeepAlive>` 用 `include`/`exclude`/`max` 控制缓存，缓存组件记得处理 `onDeactivated` 里的后台任务。
- 组件名用 PascalCase，DOM 内模板用 kebab-case 并闭合标签，递归组件必须显式声明 `name`。
