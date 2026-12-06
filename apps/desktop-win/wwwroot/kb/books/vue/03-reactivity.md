点按钮数字会变、勾选后合计更新，这些都不奇怪。奇怪的是另一类现象：只改了一个属性，页面却纹丝不动；控制台打印出最新值，界面还是旧值；对象传进函数、在里面改了它，父组件毫无反应。三者背后是同一个问题：被改的那个东西，还是不是响应式的那个引用。

响应式系统只做两件事：读的时候记下「谁读了」，写的时候通知「读它的人」。Vue 3 用 `Proxy` 拦截读写，读取时收集依赖，写入时触发依赖。凡是绕开 `Proxy` 的读写，系统就看不见，于是丢失。

## ref 与 reactive：两种入口

```vue title="Basics.vue"
<template>
  <p>count: {{ count }}</p>
  <p>user: {{ user.name }}</p>
  <button @click="count++">+</button>
  <button @click="user.name = 'lynn'">改名</button>
</template>

<script setup>
import { reactive, ref } from 'vue'

const count = ref(0) // 什么都能装
console.log(count.value) // JS 里必须带 .value

const user = reactive({ name: 'ann', age: 20 })
user.name = 'bob' // 只接受对象类型
</script>
```

`ref` 返回带 `value` 的容器，`value` 被赋成对象时再套一层 `reactive`。这解释了两个困惑：给 `ref` 赋新对象会更新，因为写的是 `value`；`reactive` 对象整体替换后，变量指向新的普通对象，旧 `Proxy` 没人用了。

| 维度 | `ref` | `reactive` |
| --- | --- | --- |
| 可装的数据 | 任意类型 | 仅对象、数组、`Map`、`Set` |
| JS 中读写 | 必须 `.value` | 直接读写属性 |
| 整体替换 | 支持，触发更新 | 替换即丢失响应式 |
| 解构 | 解构后失去响应 | 属性取出后失去响应 |
| 推荐场景 | 默认选择 | 属性紧密相关的表单对象 |

### 模板解包的边界

拿不准就用 `ref`。模板里的 `{{ count }}` 能拿到数字，是编译器补上了 `.value`；解包只发生在模板与 `reactive` 对象的顶层属性，下面几处不生效：塞进数组后 `list[0]` 是 `ref` 对象，打印出来是 `{ value: 0 }`；`Map` 的值不解包；传进 `map`、`setTimeout` 这类原生回调时也要手动补 `.value`。从 `reactive` 里解构出的属性同样是普通值，不再是 `ref`。

### reactive 装不下原始值

`reactive(1)` 在开发环境给出警告，且不可追踪。数组、`Map`、`Set` 可以包裹，但写法有差异：

| 集合类型 | 常用写法 | 注意点 |
| --- | --- | --- |
| 数组 | `push`、`splice`、下标赋值 | 下标赋值会被拦截，无需 `Vue.set` |
| `Map` | `get`、`set`、`has`、`size` | 调用被拦截，读值即收集依赖 |
| `Set` | `add`、`delete`、`has`、`size` | 遍历与 `size` 都能触发更新 |

::: warn 整体替换是第一个坑

```js title="replace.js"
const user = reactive({ name: 'a' })
user = { name: 'b' } // 变量指向新对象，原 Proxy 被丢弃
```

正确做法是逐属性赋值、`Object.assign` 到原对象，或者改用 `ref`。
:::

## 响应式丢失的三种场景

```vue title="CartPanel.vue"
<template>
  <p>共 {{ count }} 件</p>
  <button @click="addOne">加一件</button>
</template>

<script setup>
import { reactive, ref, toRef, toRefs } from 'vue'

// 场景一：整体替换
let cart = reactive({ count: 1, price: 9 })
function resetCart() {
  cart = { count: 0, price: 9 } // 页面不会变
}
// 场景二：解构
const raw = ref({ count: 1 })
const { count } = raw.value // 数字，不是 ref
// 正确：toRef 保留到源属性的连接
const countRef = toRef(cart, 'count')
const { price } = toRefs(cart) // 所有属性都变成 ref
function addOne() {
  cart.count += 1
}
</script>
```

第三个场景更隐蔽：对象传进函数，函数内部重建了一份数据。

```js title="lost-pass-arg.js"
import { reactive } from 'vue'

const form = reactive({ name: '', tags: [] })
// 正确：只做属性级写入
function ensureTags(target) {
  target.tags = target.tags || []
}
// 错误：返回的是普通对象
function withDefaults(target) {
  return Object.assign({}, target, { tags: [] })
}
const next = withDefaults(form) // 改动它不会触发渲染
```

判断标准可以压成一句话：变量不再指向那个 `Proxy`，或者取出的值不再是 `ref`，链路就断了。

| 场景 | 出错写法 | 修复方式 |
| --- | --- | --- |
| 整体替换 | `state = {...}` | 改用 `ref`，或逐属性赋值 |
| 解构 | `const { a, b } = state` | `toRefs(state)` 后再解构 |
| 函数内重建 | `Object.assign({}, state)` | 直接改原对象的属性 |

::: key 传参的正确姿势
`toRef` 不复制值，而是保存 `getter`/`setter`，改 `countRef.value` 等于改 `cart.count`；`toRefs` 是批量化版本，返回对象的每个属性都是 `ref`，因此可以安全解构、可以展开。需要派生新数据时，从 `ref` 取 `.value` 做完变换再包一层 `ref`，不要返回裸对象。
:::

## 浅追踪与只读

```js title="shallow.js"
import { markRaw, shallowRef, triggerRef } from 'vue'
const tree = shallowRef({ list: [1, 2, 3] })
tree.value.list.push(4) // 不触发更新
triggerRef(tree) // 手动通知依赖更新
const chart = markRaw({ resize() {}, destroy() {} })
const state = shallowRef({ chart })
```

图表实例、上万节点的树、第三方库对象都不需要深层代理，`shallowReactive` 则只让顶层属性响应式。`readonly` 创建只读代理，写入在开发环境警告，读取仍收集依赖，常用来向下层组件传只读状态；`shallowReadonly` 让顶层只读、内部可写。嵌图表时通常把 `markRaw` 与 `shallowRef` 一起用：一个挡住实例被误包，一个挡住内部被递归代理。

| API | 追踪深度 | 典型用途 |
| --- | --- | --- |
| `shallowRef` | 仅 `.value` | 大数组、第三方实例 |
| `shallowReactive` | 仅顶层属性 | 大对象的浅层配置 |
| `markRaw` | 不追踪 | 类实例、地图、编辑器 |

## computed：带缓存的派生值

```vue title="TodoStats.vue"
<template>
  <p>待办 {{ pending.length }} 项</p>
  <p>完成率 {{ rate }}%</p>
</template>

<script setup>
import { computed, ref } from 'vue'

const list = ref([
  { text: '响应式', done: true },
  { text: '模板', done: false },
])

const pending = computed(() => list.value.filter(x => !x.done))
const rate = computed(() => {
  const done = list.value.filter(x => x.done).length
  return Math.round((done / list.value.length) * 100)
})
</script>
```

模板里写 `{{ list.filter(x => x.done).length }}` 能跑，但每次渲染都重算；`computed` 依赖不变时不重算，依赖变化时标记为脏，下次读取再算。

::: danger getter 必须是纯函数
在 getter 里发请求、写别的 `ref`、读写存储，会带来三个问题：缓存不保证执行次数，副作用重复；被别的 computed 引用时形成隐式耦合；开发环境可能提示「在计算过程中写入属性」。需要「值变化后做事」时，用 `watch` 监听这个 computed。
:::

### 可写 computed

```js title="full-name.js"
import { computed, ref } from 'vue'

const first = ref('Ada')
const last = ref('Lovelace')

const fullName = computed({
  get: () => `${first.value} ${last.value}`,
  set(value) {
    const [f, l] = value.split(' ')
    first.value = f
    last.value = l || ''
  },
})
fullName.value = 'Grace Hopper'
```

可写 `computed` 适合把内部状态暴露成另一种形态：区间值、开关、页码，也能直接挂在 `v-model` 上，省掉手写的 `emit`。与普通方法相比，`computed` 依赖不变时只算一次，方法每次渲染都执行；带参数或有动作的逻辑写成方法。

## watch 与 watchEffect

`computed` 负责展示结果，`watch` 负责值变化之后的动作，`watchEffect` 则自动收集依赖并在创建时立即执行一次。

```vue title="SearchBox.vue"
<template>
  <input v-model="keyword" />
  <p>{{ loading ? '查询中…' : result }}</p>
</template>

<script setup>
import { ref, watch } from 'vue'

const keyword = ref('')
const result = ref('')
const loading = ref(false)
watch(keyword, async (value, oldValue, onCleanup) => {
  if (!value.trim()) return
  const ctrl = new AbortController()
  onCleanup(() => ctrl.abort()) // 新输入打断旧请求
  loading.value = true
  try {
    const res = await fetch(`/api/search?q=${value}`, {
      signal: ctrl.signal,
    })
    result.value = (await res.json()).title
  } finally {
    loading.value = false
  }
})
</script>
```

```js title="watch-effect.js"
import { ref, watchEffect } from 'vue'
const a = ref(1)
const b = ref(2)

// 不指定源：创建时立即执行，读到谁就依赖谁
const stop = watchEffect(onCleanup => {
  console.log('a + b =', a.value + b.value)
  onCleanup(() => console.log('准备重算'))
})
b.value = 3
stop() // 手动停止，之后的修改不再触发
```

| 维度 | `watch` | `watchEffect` |
| --- | --- | --- |
| 依赖来源 | 显式传入源 | 运行时自动收集 |
| 首次执行 | 默认不执行 | 立即执行一次 |
| 旧值 | 能拿到 | 拿不到 |
| 适合 | 顺序比较、请求、存储 | 依赖复杂、首次就要生效 |

### 多源监听与深度监听

```js title="watch-sources.js"
import { reactive, ref, watch } from 'vue'

// 数组形式监听多个源；reactive 天然深监听，ref 包对象要开 deep
const name = ref('')
const age = ref(0)
const profile = reactive({ city: '北京', tags: [] })
watch([name, age], ([n, a], [oldN, oldA]) => {
  console.log(n, a, oldN, oldA)
})
watch(() => profile.city, city => console.log(city))
watch(profile, p => console.log(p.tags.length))
const big = ref({ nested: { n: 1 } })
watch(big, () => console.log('changed'), { deep: true })
```

::: warn deep 的代价
`deep: true` 会遍历整棵对象树建立追踪。给上万行表格数据开深监听，等于每次渲染都遍历一遍。优先监听具体属性，或用取值函数 `() => obj.id`；确实要全量监听时，配合 `shallowRef` 只看整体替换。
:::

### flush 与清理副作用

`flush` 决定回调的执行时机：`'pre'`（默认）在组件更新前，DOM 还是旧的；`'post'` 在更新后，DOM 已是最新；`'sync'` 在数据变化时同步执行，容易重复触发。同一个回调会执行多次，`onCleanup` 在「回调重新执行前」和「侦听器停止时」各调用一次，用来取消上一次的残留工作：搜索取消请求、轮询清定时器、图表销毁旧实例。

```vue title="ScrollFix.vue"
<template>
  <ul ref="listEl">
    <li v-for="item in items" :key="item.id">{{ item.text }}</li>
  </ul>
</template>

<script setup>
import { ref, watch } from 'vue'

const items = ref([{ id: 1, text: 'a' }])
const listEl = ref(null)
watch(items, () => {
  // post 回调里 DOM 已更新，可以直接量高度
  console.log('post:', listEl.value.children.length)
}, { flush: 'post' })
</script>
```

给每次请求打自增序号、回调里比对是否仍是最新值，还能多挡一层乱序返回。

## effectScope 与 nextTick

```js title="scope.js"
import { computed, effectScope, getCurrentScope, ref, watch } from 'vue'
const count = ref(0)
function createTicker() {
  return effectScope(() => {
    const doubled = computed(() => count.value * 2)
    watch(count, () => console.log('scope:', doubled.value))
    return { doubled }
  })
}
const scope = createTicker()
count.value = 1
scope.stop() // 里面的 watch 与 computed 一起停止
console.log(getCurrentScope()) // 当前作用域，没有时为 undefined
```

组件内的 `watch`、`computed` 随卸载释放，但脱离组件创建的副作用没人管。`effectScope` 把效果收进一个作用域，`scope.stop()` 一次释放全部；`onScopeDispose` 注册的清理函数随之调用，在组件之外的 store 里也能用。改完数据立刻读 DOM 则拿到的永远是旧值，更新是异步批量的，读之前用 `await nextTick()`。

需要 `nextTick` 的典型场景：渲染后量尺寸、弹窗打开后聚焦、条件渲染的元素挂载后初始化插件。只是读 `ref.value` 或做纯计算不需要；在 `onUpdated` 里操作 DOM 也不需要，那时已是最新。
## 小结

- `ref` 与 `reactive` 是同一系统的两种入口：`ref` 能装任意类型，JS 中必须 `.value`，模板与 `reactive` 顶层属性自动解包。
- 默认用 `ref`，它避开整体替换与解构两个陷阱；`reactive` 适合属性紧密相关的表单对象。
- 响应式丢失只有三种成因：整体替换、解构、传参后重建。变量不再指向 `Proxy` 或不再是 `ref`，链路就断了。
- `toRefs` / `toRef` 保留到源属性的连接，是解构 `reactive` 数据的标准解法；传参时保持 `ref` 身份即可。
- `shallowRef`、`shallowReactive`、`markRaw`、`readonly` 分别解决浅追踪、免追踪与只读暴露。
- `computed` 带缓存，getter 必须是纯的；可写 `computed` 用 `get`/`set` 把内部状态翻译成另一种形态。
- `watch` 显式声明依赖并能拿旧值，`watchEffect` 自动收集且立即执行；`flush: 'post'` 看到最新 DOM，`onCleanup` 取消残留工作。
- 数据变更到 DOM 更新之间隔着微任务队列，读 DOM 前 `await nextTick()`；`effectScope` 用来成组释放脱离组件的副作用。
