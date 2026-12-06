一个列表页有筛选、分页、加载态、错误重试与空状态。它们分散在 `data`、`methods`、`computed`、`mounted` 里，看起来都在一个组件内；第二个页面也需要同样一套逻辑时，只能整段复制，连带着把与页面无关的字段一起搬过去。半年后两个页面各改各的，同一个加载态在两处长得不一样。

Options API 的组织维度是「选项」，而真实功能的组织维度是「关注点」。组合式 API 把同一功能的代码放在一起，也把这段逻辑抽出来变成可复用的函数。代价是：抽得对不对、边界划在哪，全由使用的人决定。

## setup 与 script setup 的执行时机

```js title="order.js"
import { onMounted } from 'vue'

// 等价于 <script setup> 编译后的结果
export default {
  props: { id: { type: String, required: true } },
  setup(props, { emit, attrs, slots, expose }) {
    // 此时 props 已经初始化，可以直接读
    console.log(props.id)
    onMounted(() => console.log('之后才会执行'))
    return {}
  },
}
```

`setup()` 在所有选项之前执行，早于 `created`，晚于 props 解析。此时组件实例还没有挂载，`this` 不可用（在 `<script setup>` 里也拿不到 `this`），DOM 也还不存在，因此不能在其中访问 `$refs`。`setup` 接收两个参数：`props`（只读的响应式对象）、`context`（包含 `emit`、`attrs`、`slots`、`expose`）。

`<script setup>` 的代码就写在这个位置，顶层绑定自动暴露给模板；`defineProps` 读到的值与 `setup(props)` 完全一致，`defineExpose` 对应 `context.expose`。

### 顶层 await 与 Suspense

`<script setup>` 支持顶层 `await`，组件因此变成异步组件，它的 `async setup()` 在首个 `await` 处返回一个 Promise。此时如果父组件用 `<Suspense>` 包裹，加载期间显示 `#fallback`；没有包裹，父组件会因为拿到 Promise 而在渲染上出错。

```vue title="UserProfile.vue"
<template>
  <p>{{ user.name }}</p>
</template>

<script setup>
import { fetchUser } from '@/api/user'

const userId = 'u-1'
// 顶层 await：组件变成异步组件，需要 Suspense 兜底
const user = await fetchUser(userId)
</script>
```

::: warn 顶层 await 只在 Suspense 下安全
异步 setup 让组件从「同步返回 vnode」变成「返回 Promise」，父级渲染器必须能等待它。路由懒加载、`defineAsyncComponent` 与 `<Suspense>` 都能处理，但两者混用时要注意嵌套顺序，否则会出现白屏。
:::

## 生命周期钩子与 Options API 对照

生命周期钩子在 `setup` 的同步执行栈里注册，最终时机由 Vue 调度。多数场景用不到全部，真正需要记住的是「什么时候能拿 DOM」「切换缓存时触发什么」。

| Options API | 组合式 API | 时机与用途 |
| --- | --- | --- |
| `beforeCreate` / `created` | `setup()` 本身 | 数据初始化，早于挂载 |
| `beforeMount` | `onBeforeMount` | 挂载前，DOM 未生成 |
| `mounted` | `onMounted` | 首次挂载后，可访问 DOM |
| `beforeUpdate` | `onBeforeUpdate` | 数据已改，DOM 未更新 |
| `updated` | `onUpdated` | DOM 已更新，慎做副作用 |
| `beforeUnmount` | `onBeforeUnmount` | 卸载前，适合解绑 |
| `unmounted` | `onUnmounted` | 卸载后，清理定时器与监听 |
| `activated` / `deactivated` | `onActivated` / `onDeactivated` | `KeepAlive` 缓存进出 |
| `errorCaptured` | `onErrorCaptured` | 捕获后代组件的错误 |

```js title="error-scope.js"
import { onErrorCaptured, onMounted, onUnmounted, ref } from 'vue'

export function usePageGuard() {
  const failed = ref(false)
  onMounted(() => window.addEventListener('resize', onResize))
  onUnmounted(() => window.removeEventListener('resize', onResize))
  function onResize() {}
  // 返回 false 阻止错误继续向上冒泡
  onErrorCaptured(err => {
    failed.value = true
    return false
  })
  return { failed }
}
```

`onErrorCaptured` 只捕获后代组件的错误，不捕获自身的；返回 `false` 表示已处理，`false` 之外的值会继续向上抛给全局 `app.config.errorHandler`。它适合给页面模块加一层兜底，不适合用来吞掉所有错误。

## defineExpose 与模板 ref

`<script setup>` 下的组件默认是「关闭」的：父组件通过模板 ref 拿到的实例上，只有显式 `defineExpose` 过的成员。

```vue title="InlineForm.vue"
<template>
  <input v-model="value" />
</template>

<script setup>
import { ref } from 'vue'

const value = ref('')
function reset() {
  value.value = ''
}
function submit() {
  return value.value
}

defineExpose({ reset, submit })
</script>
```

```vue title="FormPage.vue"
<template>
  <InlineForm ref="form" />
  <button @click="formRef?.reset()">清空</button>
</template>

<script setup>
import { useTemplateRef } from 'vue'
import InlineForm from './InlineForm.vue'

// 3.5+ 推荐写法：按模板里的 ref 名取值
const formRef = useTemplateRef('form')
</script>
```

Vue 3.5 起提供 `useTemplateRef('名字')`，写在模板里的 `ref="form"` 与脚本里的变量名解耦，避免同名冲突。3.5 之前用 `const formRef = ref(null)` 配合名字相同的模板 ref，二者必须一致才能绑定。

::: tip 模板 ref 是命令式的逃生口
`reset()`、`focus()`、`validate()` 这类「一次性的主动动作」适合通过 `defineExpose` 暴露。状态与数据不要用模板 ref 传递，那会让父子耦合，也绕开了 props 与事件的可追踪性。
:::

## composable 的写法

composable 是一个以 `use` 开头的函数，内部只使用响应式 API 与生命周期钩子，返回一组可被组件消费的值。

```js title="useToggle.js"
import { readonly, ref } from 'vue'

// 参数：初始值可以是布尔或布尔工厂函数
export function useToggle(initial = false) {
  const state = ref(
    typeof initial === 'function' ? initial() : initial
  )
  const set = value => {
    state.value = value
  }
  const toggle = () => {
    state.value = !state.value
  }
  const on = () => set(true)
  const off = () => set(false)
  // 对外暴露只读状态 + 修改函数
  return { state: readonly(state), toggle, on, off }
}
```

围绕返回值有几条约定：**返回 `ref` 而不是 `reactive`**，因为 `ref` 可以被解构、可以重新赋值，而 `reactive` 解构即失联；需要多个值就返回对象，让调用方按需解构；需要打包成一个整体时返回 `reactive` 会导致上面的问题，因此宁可多写几层。参数设计上，尽量让 composable 接收原始值或 `ref`，而不是整个组件实例，这样它才能在别处复用。

| 设计点 | 推荐 | 原因 |
| --- | --- | --- |
| 返回值 | 对象里放 `ref` 与函数 | 可解构、可重命名、语义清晰 |
| 状态 | 内部 `ref`，外部 `readonly` | 调用方不能随意改 |
| 参数 | 原始值或 `ref` | 便于在任意上下文复用 |
| 副作用 | 用 `onMounted` / `onUnmounted` 配对 | 随组件生命周期释放 |
| 命名 | `useXxx` | 便于识别与统一查找 |

### 生命周期的注册限制

`onMounted`、`onUnmounted`、`inject`、`provide` 都依赖当前的活动组件实例，只能在组件的 `setup` 同步执行栈内调用，即组件初始化时直接或经 composable 同步调用链到达；写在 `setTimeout`、`await` 之后或事件回调里，都会报「找不到当前组件实例」，钩子静默失效。需要延迟清理时用 `onScopeDispose`，它绑定作用域而非组件实例，`await` 之后仍然有效。

```js title="useIntersect.js"
import { onMounted, onUnmounted, shallowRef } from 'vue'

export function useIntersect(target) {
  const visible = shallowRef(false)
  let observer = null

  // 正确：在 setup 同步栈里调用，随组件挂载与卸载
  onMounted(() => {
    observer = new IntersectionObserver(([entry]) => {
      visible.value = entry.isIntersecting
    })
    if (target.value) observer.observe(target.value)
  })
  onUnmounted(() => observer?.disconnect())

  return { visible }
}

// 错误：钩子在异步回调里注册，不会生效
export function useBadHook() {
  setTimeout(() => {
    onMounted(() => console.log('永远不会执行'))
  }, 0)
}
```

如果确实需要在延迟执行的逻辑里做清理，可以用 `onScopeDispose`：它绑定当前作用域而不是组件实例，在 `await` 之后仍然有效，前提是仍在同一个作用域里执行。

### provide 与 inject 的响应式传递

```js title="useCart.js"
import { inject, provide, readonly, ref } from 'vue'

const CartKey = Symbol('cart')

export function provideCart() {
  const items = ref([])
  const total = ref(0)
  const add = item => {
    items.value = [...items.value, item]
    total.value += item.price
  }
  provide(CartKey, { items: readonly(items), total, add })
}

export function useCart() {
  const ctx = inject(CartKey, null)
  if (!ctx) throw new Error('useCart 需要在 provideCart 之下使用')
  return ctx
}
```

`provide` 的值本身可以是 `ref` 或含 `ref` 的对象，后代 `inject` 拿到的是同一份引用，因此响应式可以跨越任意层级。`readonly` 包一层后，后代只能读不能写，写操作统一走 `add` 这类函数。第二个参数是默认值，传入 `undefined` 表示「没有默认值」，若希望缺失时直接报错，就在拿到后判断并抛出。key 用 `Symbol` 可以避免不同库、不同模块之间的命名冲突。

## 三个可用的 composable

下面三个例子覆盖最常见的三类需求：返回值设计（`useToggle`）、与浏览器存储同步（`useLocalStorage`）、带清理的副作用（`useIntersect`，见上）。

```js title="useLocalStorage.js"
import { ref, watch } from 'vue'

export function useLocalStorage(key, defaultValue) {
  const stored = localStorage.getItem(key)
  const state = ref(stored ? safeParse(stored) : defaultValue)

  // 任意组件改动都会同步回存储
  watch(state, value => {
    localStorage.setItem(key, JSON.stringify(value))
  }, { deep: true })

  function reset() {
    state.value = defaultValue
    localStorage.removeItem(key)
  }

  return { state, reset }
}

function safeParse(text) {
  try {
    return JSON.parse(text)
  } catch {
    return null
  }
}
```

`useLocalStorage` 的坑都在细节里：解析失败要兜底、`defaultValue` 为对象时要避免共享引用、跨标签页同步要监听 `storage` 事件、敏感数据不应放进本地存储；复杂状态交给 Pinia 的持久化插件更稳。

```js title="useToggle.js"
import { readonly, ref } from 'vue'

export function useToggle(initialValue = false) {
  const value = ref(initialValue)
  const toggle = () => {
    value.value = !value.value
  }
  const setTrue = () => {
    value.value = true
  }
  const setFalse = () => {
    value.value = false
  }
  return { value: readonly(value), toggle, setTrue, setFalse }
}
```

`useToggle` 短到几乎不需要抽出来，但它在弹窗、抽屉、折叠面板里反复出现，抽出来之后组件顶部只剩一行 `const { value: open, toggle } = useToggle()`。

## 逻辑抽取的边界

不是所有重复代码都值得抽，判断标准落在三件事上：是否被两处以上使用、是否包含副作用、是否拥有独立状态。同样的 `ref` 加 `watch` 加 `onMounted` 组合出现在多个组件、逻辑与 DOM 或业务数据强相关、需要单独测试、状态只在局部有效，就值得抽成 composable；多个页面或多个路由要读写同一份数据、需要持久化、有全局订阅与轮询，则应该交给 store，第 11 章的 Pinia 正是为这类场景设计。

::: danger 过度抽象的代价
把 `useXxx` 拆成十几个参数、五个 optional 配置、三种预设模式，使用者必须先读源码才能知道怎么调，这是「抽象的税」。抽象应该降低理解成本，而不是把复杂度从一处转移到另一处。默认从「只抽重复了三遍、且确实同一语义」的部分开始。
:::

| 判断问题 | 倾向 composable | 倾向 store |
| --- | --- | --- |
| 状态需要跨页面共享吗 | 否 | 是 |
| 是否需要持久化或全局监听 | 否 | 是 |
| 逻辑是否与具体组件强相关 | 是 | 否 |
| 是否已被两处以上复用 | 是 | 视情况 |
| 是否需要单测 | 是 | 是 |

::: key 抽取的止损信号
当 composable 需要传入「是否启用某种模式的布尔参数」「回调函数的回调函数」，或者开始按组件名分支时，说明它不是通用逻辑。回到组件里直接写，通常比维护一个半通用函数更划算。
:::

## 小结

- `setup()` 早于 `created`、晚于 props 初始化，组件实例未挂载，`this` 不可用；`<script setup>` 的代码就运行在这个位置。
- 顶层 `await` 让组件变成异步组件，必须配合 `<Suspense>` 或异步组件包装，否则父级渲染会出错。
- 生命周期钩子在 `setup` 同步栈内注册，`onMounted`/`onUnmounted` 负责 DOM 与资源，`onActivated`/`onDeactivated` 只服务于 `KeepAlive` 缓存组件。
- `<script setup>` 组件默认关闭，需要用 `defineExpose` 暴露命令式方法：只暴露动作，不暴露状态；3.5 起可用 `useTemplateRef`。
- composable 以 `use` 命名、返回 `ref` 与函数、内部状态用 `readonly` 包装；参数接收原始值或 `ref`，避免依赖整个组件实例。
- `onMounted`、`inject`、`provide` 必须在 setup 同步调用链内注册，延迟场景改用 `onScopeDispose`。
- `provide`/`inject` 的值可以是 `ref`，响应式跨层级有效；用 `Symbol` 作 key、`readonly` 保护、缺失时显式报错。
- 抽取的边界看三点：复用次数、副作用、状态归属。跨页面共享状态交给 store，局部逻辑留在组件，宁可少抽也不要过度抽象。
