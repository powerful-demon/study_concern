购物车里的数量改了，右上角角标没变；刷新页面后登录状态丢了，每次都得重新登录；同一个用户信息，在三个组件里各存了一份、各请求了一次。这些问题的共同点是「同一份状态被放在了多个地方」。

组件间通信解决的是父子、兄弟之间的传递，但有些状态天然属于整个应用：登录用户、购物车、主题、权限。它们需要被任何组件读写，并在写入后通知所有使用者。这就是状态管理层要解决的问题，Vue 3 的官方答案是 Pinia。

## 为什么 Pinia 取代了 Vuex

Vuex 曾经是官方方案，它在 Vue 3 时代逐渐退出主流，原因不在于功能少，而在于它把简单问题复杂化了。

| 维度 | Vuex | Pinia |
| --- | --- | --- |
| 修改入口 | 必须提交 mutation 再调 action | 直接改 state 或调 action |
| TypeScript | 类型推导需要额外配置 | 天生类型完整，几乎无需标注 |
| 代码组织 | 单个 store 配 modules | 一个 `defineStore` 即一个模块 |
| 嵌套与注册 | 需要 modules 与命名空间 | 按需引入，互不干扰 |
| 体积 | 较大 | 约 1KB 级别，可 tree-shaking |

去掉 mutation 是关键一步。Vuex 要求「只能通过 mutation 同步修改」，本意是让变更可追踪，代价是任何一行改动都要写两遍。Pinia 用 `$subscribe` 与 Devtools 直接记录状态变化，追踪能力没丢，样板代码没了。类型推导之所以好，是因为 store 就是一个函数返回的对象，TypeScript 能直接从返回值推出每个字段。

## 安装与挂载

```js title="src/main.js"
import { createApp } from 'vue'
import { createPinia } from 'pinia'
import App from './App.vue'
import { router } from './router'

const app = createApp(App)
const pinia = createPinia()

app.use(pinia)
app.use(router)
app.mount('#app')

// 需要在外层脚本里使用 store 时，把实例显式传进去
export { pinia }
```

顺序有讲究：`app.use(pinia)` 必须在任何 `useXxxStore()` 调用之前执行，否则会报「没有活动的 Pinia」。在导航守卫里用 store、在测试里单独使用 store，都要遵循这条。

## 两种写法：setup 与 options

`defineStore` 提供两种定义方式。setup 写法用组合式 API 的直觉写 store，options 写法接近 Vuex 的结构，两种都能完整使用。

```js title="src/stores/cart.js"
import { defineStore } from 'pinia'

// options 写法：state / getters / actions 三段分明
export const useCartStore = defineStore('cart', {
  state: () => ({ items: [], coupon: 0, loading: false }),
  getters: {
    subtotal: (state) =>
      state.items.reduce((s, i) => s + i.price * i.qty, 0),
    // 需要用到其他 getter 时，用普通函数并访问 this
    payable() { return Math.max(this.subtotal - this.coupon, 0) },
  },
  actions: {
    add(item) {
      const hit = this.items.find((i) => i.id === item.id)
      hit ? hit.qty++ : this.items.push({ ...item, qty: 1 })
    },
    async checkout() {
      this.loading = true
      try {
        return await api.createOrder({ items: this.items })
      } finally {
        this.loading = false       // 无论成败都要收尾
      }
    },
  },
})
```

```js title="src/stores/user.js"
import { defineStore } from 'pinia'
import { ref, computed } from 'vue'
import { getProfile, login as apiLogin } from '@/api/user'

// setup 写法：像写 composable 一样写 store
export const useUserStore = defineStore('user', () => {
  const profile = ref(null)
  const token = ref(localStorage.getItem('token') ?? '')
  const isLoggedIn = computed(() => Boolean(token.value))

  async function login(name, password) {
    token.value = await apiLogin({ name, password })
    localStorage.setItem('token', token.value)
    profile.value = await getProfile()
  }
  function logout() {
    token.value = ''
    profile.value = null
    localStorage.removeItem('token')
  }

  return { profile, token, isLoggedIn, login, logout }
})
```

| 对比点 | setup 写法 | options 写法 |
| --- | --- | --- |
| 代码形态 | 函数体里 `ref` / `computed` | 三个具名区块 |
| 逻辑复用 | 直接调 `useOtherStore()` | 在 action 内调用 |
| 与 composable 混用 | 自然，抽取成本低 | 需要转换 |
| 调试面板 | 显示为组合式结构 | 结构更直观 |

::: ok 选择建议
新项目优先 setup 写法，它和 `<script setup>` 的心智一致，拆分与抽取逻辑都顺手。既有 Vuex 项目迁移、或团队更熟悉三段式结构时用 options 写法。两者可以在同一项目里共存，不必强行统一。
:::

## state、getters、actions 的边界

三个概念对应「数据、派生数据、方法」，真正容易出错的是 getters 里怎么引用其他 getter。

- 只用 state：`total: (state) => state.items.length`，直接收窄类型。
- 要用其他 getter：写成普通函数 `payable() { return ... }`，`this` 指向 store 实例。
- 两者不能混用：箭头函数里的 `this` 不是 store，会拿到 `undefined`。

::: warn getters 里不要写副作用
getters 本质是计算属性，会被缓存，也会在任意组件读取时被计算。在里面发请求、写 localStorage、改其他 store，会导致不可预期的重复执行和循环依赖。需要副作用就放进 actions。
:::

## 在组件里正确使用 store

组件里最常见的事故是解构 state：

```vue title="src/components/CartBadge.vue"
<script setup>
import { storeToRefs } from 'pinia'
import { useCartStore } from '@/stores/cart'

const cart = useCartStore()

// 正确：storeToRefs 保留响应性，getters 也能解构
const { items, payable } = storeToRefs(cart)
// 错误：const { items } = cart，拿到的是读取时的快照，之后不再更新

// actions 是函数，可以直接解构
const { checkout } = cart
</script>

<template>
  <span class="badge">{{ items.length }} 件 / ￥{{ payable }}</span>
  <button @click="checkout">结算</button>
</template>
```

为什么直接解构会失联？store 是一个响应式代理，读取 `cart.items` 得到的是**当时的那个值**（通常是一个数组），这个普通数组并不追踪后续变化；而 `storeToRefs` 对每个 state 与 getter 生成一个 `toRef`，ref 会持续指向 store 上的最新值。函数没有这个问题，所以 actions 不需要转换。这是线上最常见的一类隐蔽 bug：解构出来的数据只在首次渲染时正确。

## 跨 store 互调

store 之间可以互相调用，关键是在函数体内部调用，而不是模块顶层：

```js title="src/stores/order.js"
import { defineStore } from 'pinia'
import { useCartStore } from './cart'
import { useUserStore } from './user'

export const useOrderStore = defineStore('order', () => {
  const orders = ref([])

  async function submit() {
    // 在 action 内调用，此时 pinia 一定已安装
    const cart = useCartStore()
    const user = useUserStore()
    const order = await cart.checkout()
    orders.value.unshift({ ...order, userId: user.profile?.id })
    cart.$patch({ items: [] })
    return order
  }

  return { orders, submit }
})
```

::: danger 模块顶层不要调用 useXxxStore()
`const cart = useCartStore()` 写在模块顶层，会在 `import` 阶段执行，那时 pinia 还没被 `app.use()` 安装，测试环境里也没有活动实例。正确位置是 action 函数体内。两个 store 互相引用时同理，只要都在函数体内调用，就不会在模块初始化阶段陷入死锁。
:::

## 内置方法：$patch、$reset、$subscribe、$onAction

- `$patch`：一次修改多个字段，只触发一次更新通知，适合批量改动。
- `$reset`：把 state 恢复为初始值。options 写法自带，setup 写法需要自己实现。
- `$subscribe`：订阅 state 变化，用于持久化或埋点，比 `watch` 更贴近 store 语义。
- `$onAction`：拦截 action 调用，统一处理 loading、日志与错误上报。

```js title="src/stores/hooks.js（订阅与拦截）"
import { useCartStore } from './cart'

export function setupStoreHooks(pinia) {
  const cart = useCartStore(pinia)

  cart.$subscribe((mutation, state) => {
    // mutation.type 为 direct 或 patch，可区分改动来源
    localStorage.setItem('cart', JSON.stringify(state.items))
  })

  cart.$onAction(({ name, after, onError }) => {
    after(() => console.log('action 完成', name))
    onError((err) => console.error('action 失败', name, err))
  })
}
```

`$subscribe` 只在通过 store 触发的变更时回调，直接修改底层对象不会触发。它返回取消订阅的函数，在组件外订阅时要记得调用；在组件内订阅会随组件卸载自动清理。`$onAction` 的 `after` 在 action 返回后执行，异步 action 则在 resolve 之后触发。

## 一个完整购物车

把 state、getters、actions 串成一条能跑通的链路：

```vue title="src/views/CartView.vue"
<script setup>
import { useRouter } from 'vue-router'
import { storeToRefs } from 'pinia'
import { useCartStore } from '@/stores/cart'

const router = useRouter()
const cart = useCartStore()
// 这里用 storeToRefs 解构，与模板中直接取用 cart 等价
const { items, payable } = storeToRefs(cart)

async function pay() {
  const order = await cart.checkout()
  router.push({ name: 'order-done', params: { id: order.id } })
}
</script>

<template>
  <ul>
    <li v-for="it in items" :key="it.id">
      {{ it.name }} × {{ it.qty }} = ￥{{ it.price * it.qty }}
    </li>
  </ul>
  <p>共 {{ items.length }} 种，应付 ￥{{ payable }}</p>
  <button :disabled="cart.loading" @click="pay">去结算</button>
</template>
```

这条链路里，`items` 是唯一数据源，`payable` 从它的 `subtotal` 派生，`checkout` 负责异步动作并维护 `loading`。组件只做展示与触发，不保存业务状态，所以角标、列表和结算按钮永远一致。`it.qty++` 这类直接修改会自动同步到所有读取它的组件，不需要额外的通知机制。

## 持久化

刷新就丢的状态需要持久化。手写方式用 `$subscribe`（或 `watch`）写入 localStorage，恢复时读回来并 `JSON.parse`，要额外处理两件事：版本号不匹配时丢弃旧数据，损坏的 JSON 要清掉而不是让页面白屏。

```js title="src/stores/user.js（使用插件）"
import { defineStore } from 'pinia'

export const useUserStore = defineStore('user', {
  state: () => ({ token: '', profile: null }),
  persist: {
    key: 'shop-user',
    storage: localStorage,
    pick: ['token'],          // 只持久化需要的字段
  },
})
```

```js title="src/main.js（注册持久化插件）"
const pinia = createPinia()
pinia.use(piniaPluginPersistedstate)
app.use(pinia)
```

插件方案省去序列化与订阅代码，还支持 `pick`、`omit` 与自定义序列化。无论用哪种，都只持久化真正需要跨会话保留的字段：`loading`、`error` 这类瞬时状态一旦落盘，下次进入页面就会卡在「加载中」。

## 与组件本地状态的分工

判断标准只有一个：这份数据是否会被多个不相关的组件读写，是否需要跨页面存活。

| 数据 | 放在哪里 | 理由 |
| --- | --- | --- |
| 登录信息、权限 | Pinia | 全局使用，守卫也要读 |
| 购物车 | Pinia | 多个页面与角标共享 |
| 表单输入中 | 组件内 `ref` | 只对当前表单有效 |
| 弹窗开关 | 组件内 `ref` | 生命周期跟着组件 |
| 列表筛选条件 | 组件内或路由 query | 刷新要可还原时选 query |
| 服务端列表缓存 | Pinia 或请求层 | 需要跨页面复用 |

::: tip 别让 store 变成垃圾桶
把「不知道放哪」的状态都塞进 store，最终会得到一个谁都能改的巨大对象，出了问题无法定位是谁写坏的。默认放组件内，确认需要共享时再提升，比事后清理容易得多。
:::

## 测试与 SSR 中的 createPinia

测试里每个用例都应拿到干净的 store，否则用例之间会互相污染。

```js title="tests/cart.spec.js"
import { beforeEach, expect, test } from 'vitest'
import { setActivePinia, createPinia } from 'pinia'
import { useCartStore } from '@/stores/cart'

beforeEach(() => {
  // 每个用例前重置，保证 store 是新的
  setActivePinia(createPinia())
})

test('同一商品合并数量', () => {
  const cart = useCartStore()
  cart.add({ id: 1, name: '杯', price: 10 })
  cart.add({ id: 1, name: '杯', price: 10 })
  expect(cart.items[0].qty).toBe(2)
  expect(cart.payable).toBe(20)
})
```

SSR 场景下问题更大：服务端进程会被所有请求复用，如果把 store 挂在模块级，A 用户的数据会串到 B 用户的响应里。正确做法是在每个请求内部 `createPinia()`，并通过 `app.use(pinia)` 挂到该请求的应用实例上。

::: danger SSR 中不要在模块顶层创建 store
`const store = useCartStore()` 写在模块顶层，在 SSR 中等于所有请求共用一个实例，状态会跨用户泄露。这是本地很难复现、后果又非常严重的问题。要么每个请求新建 pinia，要么把状态挂在 `useState` 这类请求级容器上。
:::

## 小结

- Pinia 去掉 mutation，直接改 state 或调 action，类型推导完整，按需引入且体积小。
- `app.use(pinia)` 必须先于任何 `useXxxStore()`，否则报「没有活动的 Pinia」。
- setup 写法贴近组件逻辑、便于抽取；options 写法结构直观，两者可以在同一项目共存。
- 只依赖 state 的 getter 用箭头函数，需要其他 getter 时改用普通函数并访问 `this`。
- 解构 state 与 getters 必须经过 `storeToRefs`，直接解构拿到的是首次渲染时的快照。
- 跨 store 调用写在 action 函数体内，不要放模块顶层，避免时机问题与循环引用。
- 持久化只存需要跨会话保留的字段，`loading`、`error` 这类瞬时状态不要落盘。
- 测试与 SSR 每个用例或每个请求都要 `createPinia()`，模块顶层建 store 会导致串号。
