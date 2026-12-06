新人接手一个 Vue 项目，最先卡住的往往不是语法，而是「这个文件该放哪」。同一个弹窗，在 A 页面用 `v-if` 写死，在 B 页面包成组件，在 C 页面又用 `ElMessageBox` 调了一次；表单校验规则在三处各写一遍，改的时候漏掉一处。这些都是结构问题，不是 API 问题。结构和风格没有唯一正确答案，但有明确的取舍标准，下面从目录开始，逐层落到组件、弹窗、表单、错误处理、权限与环境配置。

## 目录结构约定

目录的价值在于让「按名字就能猜到位置」成立。一个中等规模项目的常见形态：

```text title="src 目录"
src/
  views/           页面级组件，与路由一一对应
  components/      通用组件，不含业务请求
  composables/     组合式函数，useXxx
  stores/          pinia store
  api/             接口函数
  utils/           纯函数工具
  types/           TS 类型定义
  layouts/         布局组件（侧栏 + router-view）
  router/          路由表与守卫
  assets/          图片、字体
  directives/      自定义指令
```

| 目录 | 放什么 | 不该放什么 |
| --- | --- | --- |
| `views/` | 路由对应的页面 | 可复用的小组件 |
| `components/` | 无业务请求的通用组件 | 直接调 api 的组件 |
| `composables/` | 可复用的响应式逻辑 | 纯函数（放 utils） |
| `stores/` | 跨页面共享状态 | 只给单个页面用的状态 |
| `api/` | 请求函数 | 页面逻辑与 UI 代码 |
| `utils/` | 无副作用的工具函数 | 依赖组件实例的代码 |
| `types/` | 接口类型、DTO、枚举 | 组件 props 类型 |

::: key 判断归属的一条规则
依赖组件实例、依赖路由、依赖 DOM 的代码写在组件或 composable 里；不依赖这些、给定输入就确定输出的，写进 `utils/`。`views/` 只做「组织」，具体逻辑下沉到 composable 或 store，页面文件通常不该超过两三百行。
:::

## 容器组件与展示组件

把一个页面拆成两层：容器组件负责取数、处理事件、管理状态；展示组件只接收 props、发出事件，不关心数据从哪来。

```vue title="src/components/OrderCard.vue"
<template>
  <article class="card">
    <h3>{{ order.title }}</h3>
    <span :class="`badge badge--${order.status}`">{{ order.status }}</span>
    <button type="button" @click="emit('pay', order.id)">去支付</button>
  </article>
</template>

<script setup>
const props = defineProps({ order: { type: Object, required: true } })
const emit = defineEmits({ pay: (id) => typeof id === 'number' })
</script>
```

```vue title="src/views/OrderListView.vue"
<script setup>
const emit = defineEmits(['pay'])
const { data, loading, error } = useRequest(getOrders, { immediate: true })
const onPay = (id) => payOrder(id).then(
  () => router.push({ name: 'order-done', params: { id } })
)
</script>

<template>
  <p v-if="loading">加载中…</p>
  <p v-else-if="error">{{ error }}</p>
  <OrderCard v-for="o in data?.list ?? []" :key="o.id" :order="o"
    @pay="onPay" />
</template>
```

注意展示组件里 `emit` 必须在 `setup` 中定义：`defineEmits` 的返回值如果不赋给变量，模板里的 `emit('pay', ...)` 就找不到目标，点击按钮什么也不会发生。这个错误在控制台里表现得很安静，正是它最容易漏过评审的原因。

这样拆的好处很具体：`OrderCard` 可以在别处复用，可以在测试里只传 props 就直接渲染，样式改动也不会波及取数逻辑。反过来，如果把 `fetch` 写进卡片里，它就无法脱离接口存在了。

## 页面级组件的数据流

页面组件的职责可以归纳成一条单向链路：**路由参数与 query 进入 → 调用 api 或 store → 结果分发给展示组件 → 用户事件回到页面处理**。所有状态变更都发生在页面这一层，展示组件不直接改 props。需要刻意避免的有三件事：把页面状态重复存进 store，两边各一份、改一处忘另一处；在多个子组件里各自请求同一份数据；在模板里写复杂表达式，比如 `v-if="data && data.list && data.list.length"`，应当收进 computed。

## 可复用的弹窗

弹窗有两种实现路线，分别适合不同的调用场景。

### 方式一：v-model:visible 组件

组件树内、位置固定、内容由父级控制的弹窗，用受控组件最清楚。

```vue title="src/components/BaseModal.vue"
<template>
  <Teleport to="body">
    <Transition name="fade">
      <div v-if="visible" class="mask" @click.self="close">
        <div class="dialog" role="dialog" aria-modal="true">
          <header>
            <slot name="title" />
            <button @click="close">×</button>
          </header>
          <slot />
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup>
defineProps({ visible: Boolean })
const emit = defineEmits(['update:visible'])
const close = () => emit('update:visible', false)
</script>
```

父组件直接 `v-model:visible="show"` 即可。`Teleport` 把弹窗挂到 `body`，避免被父级 `overflow: hidden` 或 `transform` 裁切；`@click.self` 只点遮罩才关闭，点内容区不会误关。

### 方式二：命令式 useDialog

需要「点一下按钮就弹一个确认框、拿到结果再继续」时，写模板状态的侵入性太强。命令式封装让它用起来像一个 `await`。

```js title="src/composables/useConfirm.js"
import { createApp, h, ref } from 'vue'
import ConfirmDialog from './ConfirmDialog.vue'

export function useConfirm() {
  const visible = ref(false)
  let resolveRef = null
  const app = createApp({
    setup: () => () => h(ConfirmDialog, {
      visible: visible.value,
      'onUpdate:visible': (v) => { visible.value = v },
      onConfirm: () => resolveRef?.(true),
      onCancel: () => resolveRef?.(false),
    }),
  })
  app.mount(document.body.appendChild(document.createElement('div')))

  return () => {
    visible.value = true
    return new Promise((r) => { resolveRef = r })
  }
}
```

两种方式的取舍很清晰：

| 方式 | 调用形态 | 适合场景 | 注意点 |
| --- | --- | --- | --- |
| `v-model:visible` | 模板里写组件，绑一个布尔值 | 表单弹窗、详情弹窗 | 状态在父组件手里 |
| `useConfirm` | `await confirm()` | 删除确认、离开提示 | 要手动卸载，避免内存泄漏 |

::: warn 命令式弹窗记得卸载
`createApp(...).mount(host)` 创建的实例不归任何组件管理，弹窗关闭后应当 `app.unmount()` 并移除 `host`，否则每次调用都会在 DOM 里留下一个空容器，多次操作后表现为内存与节点数持续增长。
:::

## 表单封装

表单的痛点集中在三处：字段多、校验规则重复、错误展示分散。配置驱动能把它们收拢成一份 schema。

```vue title="src/components/FormField.vue"
<template>
  <label class="field">
    <span>{{ label }}<em v-if="required">*</em></span>
    <input :value="modelValue" :type="type" @blur="emit('blur')"
      @input="emit('update:modelValue', $event.target.value)">
    <small v-if="error" class="error">{{ error }}</small>
  </label>
</template>

<script setup>
defineProps({
  label: String,
  modelValue: String,
  error: String,
  type: { type: String, default: 'text' },
  required: Boolean,
})
const emit = defineEmits(['update:modelValue', 'blur'])
</script>
```

```js title="src/schemas/loginForm.js"
export const loginSchema = [
  {
    key: 'email',
    label: '邮箱',
    rules: [
      (v) => Boolean(v) || '请输入邮箱',
      (v) => /^\S+@\S+\.\S+$/.test(v) || '邮箱格式不正确',
    ],
  },
  {
    key: 'password',
    label: '密码',
    rules: [(v) => v.length >= 8 || '密码至少 8 位'],
  },
]
```

对应的 `useForm(schema)` 只需维护 `model` 与 `errors` 两个响应式对象：`validate()` 清空旧错误、逐字段逐条规则执行，第一条不通过就写入 `errors[key]`，最后返回 `errors` 是否为空。提交前一句 `if (!(await validate())) return` 即可。

使用 Element Plus 的项目可以直接用它自带的 `el-form` 与 `rules`，思路一致：规则与字段分离、错误信息挂在字段上。原生表单要自己处理校验时机——建议提交时全量校验，输入后再实时校验，而不是一进页面就标红。

## 全局错误处理

组件里漏写的 `try/catch`、渲染过程中的异常，默认只会打到控制台，用户毫无感知。`app.config.errorHandler` 是最后一道兜底。

```js title="src/main.js（全局错误处理）"
import { reportError } from '@/utils/report'

app.config.errorHandler = (err, instance, info) => {
  // info 形如 "render" / "setup function" / "click handler"
  console.error('[vue error]', info, err)
  reportError({ message: err?.message, info, stack: err?.stack })
}

window.addEventListener('unhandledrejection', (e) => {
  console.error('[unhandled promise]', e.reason)
  reportError({ message: String(e.reason) })
})
```

注意它的边界：`errorHandler` 能接住渲染、生命周期、事件处理中的同步异常，也能接住被 Vue 包装过的异步回调；但**不会被调用的地方**恰恰是最多的——`setTimeout` 里抛出的错、以及没有 `await` 的 promise rejection。所以 `unhandledrejection` 的监听不能省，两者配合才能覆盖完整。

::: danger 别把 errorHandler 当业务错误出口
接口 4xx 已经被请求层（见第 12 章）统一处理成提示，如果又把它们冒泡到 `errorHandler`，同一句错误会被上报两次、提示两次。`errorHandler` 只负责「意外」，业务错误在请求层消化。
:::

## 权限控制组件

界面上的权限有两种粒度：只能点一下的按钮（指令更自然），以及成块的区域（组件更自然）。

```js title="src/directives/permission.js"
import { useUserStore } from '@/stores/user'

export const vPermission = {
  mounted(el, { value, modifiers }) {
    const { permissions } = useUserStore()
    const ok = [].concat(value).some((p) => permissions.includes(p))
    if (ok) return
    if (modifiers.disable) {
      el.disabled = true
      el.classList.add('is-disabled')
    } else {
      el.parentNode?.removeChild(el)
    }
  },
}
```

```text title="两种用法的对比"
<button v-permission="'order:pay'">支付</button>
<button v-permission.disable="'order:pay'">支付</button>
<Auth code="admin:user">
  <UserTable />
</Auth>
```

`<Auth>` 组件同样读取 `user.permissions`，命中时渲染当前区域，否则渲染 `fallback` 插槽。`v-permission` 默认直接把元素从 DOM 移除，而不是 `v-show` 隐藏——隐藏的元素在开发者工具里改一下就回来了；需要「可见但禁用」的体验时加 `.disable` 修饰符。前端控制只是体验层，真正的鉴权仍在后端。

## 多环境配置的组织

环境相关的值只有两类：可以进代码的（非敏感的、需要参与构建的），和绝对不能进代码的（密钥、私有 key）。

| 环境 | 文件 | 典型内容 |
| --- | --- | --- |
| 开发 | `.env.development` | 本地/测试接口地址，mock 开关 |
| 预发 | `.env.staging` | 预发域名，埋点上报地址 |
| 生产 | `.env.production` | 生产域名，关闭 mock |

```js title="src/config/env.js"
const required = ['VITE_API_BASE']
for (const key of required) {
  if (!import.meta.env[key]) throw new Error(`缺少环境变量 ${key}`)
}
export const config = {
  apiBase: import.meta.env.VITE_API_BASE,
  mock: import.meta.env.VITE_ENABLE_MOCK === 'true',
}
```

```bash title="按环境构建"
npm run build                   # 默认读 .env.production
npm run build -- --mode staging # 指定预发模式
```

启动时校验必填变量的价值在于失败得早：缺配置的构建产物一打开就白屏，而错误堆栈会直接指出缺了哪一项，比生产环境里请求打到错误域名好排查得多。

## 命名与代码规范

命名上的约定不需要讨论得多高深，关键是全项目一致：组件文件名用大驼峰多单词（`OrderCard.vue`，而非 `card.vue`），目录名用小写复数或短横线（`stores`、`order-detail`），props 用小驼峰（`maxCount`），事件用动词或 `update:modelValue`（`submit`，而非 `onSubmit`），composable 以 `use` 开头（`useOrderList`），store 用 `use` + 名词 + `Store`（`useCartStore`）。

`props` 用 `type: Object` 这种泛泛的类型声明是常见的减分项，应当写明形状或改用 TS 接口。事件名在 Vue 3 里推荐小驼峰，模板中写成 `@update:modelValue` 也能匹配，但 emit 时必须用 `update:modelValue`。

::: ok 一个组件的单一职责检验
读一遍组件的 `script setup`：如果取数、格式化、权限判断、拖拽排序都挤在一起，它就承担了太多职责。拆分标准不是行数，而是「能否用一句话说明它在做什么」。说不清，就该拆。
:::

## 代码评审清单

评审时逐项对照，能覆盖大部分常见问题：

- 组件名是多单词吗，`props` 是否都声明了类型与默认值？
- 有没有直接解构 store 的 state（应当用 `storeToRefs`），是否在模块顶层调用了 `useXxxStore()`？
- 请求是否有取消或竞态保护，组件卸载后还会更新状态吗？
- `v-for` 的 `key` 用的是索引还是稳定 id？列表增删时有没有异常？
- 弹窗、定时器、全局事件监听是否在卸载时清理？
- 接口错误是否被吞掉，用户看得到提示吗？
- 硬编码的域名、路由路径、权限码是否应收进配置或常量？
- 是否存在 `v-html`，内容是否来自用户输入？

评审的价值在于把「约定」变成可执行的检查项。把这八条列入 PR 模板，比写在文档里更有约束力。

## 小结

- 目录划分的标准是「按名字能猜到位置」，依赖组件实例或路由的逻辑放 composable 或组件里。
- 容器组件负责取数与事件，展示组件只收 props、发事件，拆分后两者都能独立测试。
- 页面数据流保持单向：参数进、接口或 store 取数、结果分发、事件回到页面处理。
- 弹窗按场景二选一：受控用 `v-model:visible`，临时确认用命令式的 `await confirm()`。
- 命令式弹窗必须手动 `unmount` 并移除宿主节点，否则每调用一次都会残留 DOM。
- 表单把字段与规则写成 schema，提交时全量校验、输入后再实时校验，错误挂在字段上。
- `app.config.errorHandler` 只兜底意外错误，未处理的 promise rejection 要额外监听。
- 权限用指令管按钮、用 `<Auth>` 管区域，前端控制展示，真正的鉴权仍在后端。
