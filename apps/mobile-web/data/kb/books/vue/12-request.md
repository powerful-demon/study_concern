接口返回 401，用户被踢出系统却没有跳到登录页；列表页快速切换筛选条件，最后显示的是上一次请求的结果；离开页面后，控制台冒出一串「组件已卸载仍被更新」的警告。这三个现象分别对应请求层的三个责任：统一鉴权、错误处理、请求生命周期。

把请求散落在各个组件里，每一处都要自己处理 token、错误码、加载状态和取消逻辑，任何一处漏掉就会出现上述问题。接口层的意义就是把它们收拢到一处。

## fetch 与 axios 的取舍

原生 `fetch` 足够轻，`axios` 足够顺手，选哪个取决于项目对拦截、取消、兼容性的需求。

| 维度 | fetch | axios |
| --- | --- | --- |
| 拦截器 | 没有，需自己包一层 | 内置请求与响应拦截 |
| 超时 | 需配合 `AbortSignal.timeout` | `timeout` 配置项 |
| 取消 | 原生 `AbortController` | 支持 `AbortController` 与 `CancelToken` |
| 自动解析 JSON | 需手动 `res.json()` | 自动 |
| 4xx / 5xx | 不 reject，需自己判断 | 默认 reject |
| 体积与依赖 | 零依赖 | 约 13KB |

`fetch` 的「404 不报错」是最常被忽略的差异：`fetch` 只在网络中断时 reject，HTTP 错误码仍然算成功响应，必须自己判断 `res.ok`。愿意写一层薄封装的话，`fetch` 完全够用：用 `AbortSignal.timeout(10000)` 补上超时，合并调用方传入的 `signal`，再统一 `res.json()`。需要拦截器链、上传进度、更细的错误信息时，`axios` 省很多事。

## axios 实例与基础配置

把 `baseURL`、超时、响应格式集中在一个实例里，页面只关心业务函数。

```js title="src/api/http.js"
import axios from 'axios'

export const http = axios.create({
  baseURL: import.meta.env.VITE_API_BASE,
  timeout: 10000,
  headers: { 'Content-Type': 'application/json' },
})
```

`baseURL` 从环境变量读，不要在代码里硬编码域名：开发、测试、生产三个环境域名不同，硬编码会让构建产物无法跨环境复用。`timeout` 是必要的，默认不超时，网络慢时请求会一直挂着，用户只能看到 spinner 转不停。

## 拦截器：注入 token 与统一处理

请求拦截器负责「发出去之前加东西」，响应拦截器负责「收回来之后统一提炼」。

```js title="src/api/http.js（拦截器）"
import axios from 'axios'
import { useUserStore } from '@/stores/user'
import { router } from '@/router'
import { showError } from '@/utils/toast'
import { describeError } from './error'

export const http = axios.create({
  baseURL: import.meta.env.VITE_API_BASE,
  timeout: 10000,
  headers: { 'Content-Type': 'application/json' },
})

http.interceptors.request.use((config) => {
  const user = useUserStore()
  if (user.token) {
    config.headers.Authorization = `Bearer ${user.token}`
  }
  return config
})

http.interceptors.response.use(
  (res) => {
    const body = res.data
    // 业务码约定：0 或 200 表示成功
    if (body.code !== 0) {
      return Promise.reject(Object.assign(new Error(body.message), {
        code: body.code,
        silent: true,        // 交给调用方处理，不弹全局提示
      }))
    }
    return body.data          // 直接把 data 交给页面
  },
  (error) => {
    if (error.response?.status === 401) {
      useUserStore().logout()
      router.replace({ name: 'login' })
    }
    return Promise.reject(error)
  }
)
```

::: warn 不要在拦截器里调用 useXxxStore 于模块顶层
`http.js` 在 `main.js` 早期就被引入，如果拦截器外层的模块顶层直接 `const user = useUserStore()`，pinia 可能还没安装。把调用放进回调函数体内，执行时机自然就对了。
:::

## 错误分类与统一提示

用户看到的应该是一句人话，而不是 `AxiosError: timeout of 10000ms exceeded`。错误至少要分四类，每一类的处理方式都不同。

| 错误类型 | 判断依据 | 处理建议 |
| --- | --- | --- |
| 网络中断 | `error.code === 'ERR_NETWORK'` | 提示检查网络，允许重试 |
| 超时 | `error.code === 'ECONNABORTED'` | 提示稍后重试，考虑自动重试一次 |
| HTTP 状态码 | `error.response.status` | 按 401 / 403 / 404 / 5xx 分别处理 |
| 业务错误码 | 响应体 `code !== 0` | 展示后端 `message`，或按码做特殊跳转 |

```js title="src/api/error.js"
const MESSAGES = {
  ERR_NETWORK: '网络连接异常，请检查网络后重试',
  ECONNABORTED: '请求超时，请稍后重试',
  403: '没有权限执行该操作',
  404: '请求的资源不存在',
  500: '服务开小差了，请稍后重试',
}

export function describeError(error) {
  if (error.code === 'ERR_CANCELED') return null    // 主动取消不提示
  if (error.code === 'ERR_NETWORK') return MESSAGES.ERR_NETWORK
  if (error.code === 'ECONNABORTED') return MESSAGES.ECONNABORTED
  const status = error.response?.status
  if (status && MESSAGES[status]) return MESSAGES[status]
  if (status && status >= 500) return MESSAGES[500]
  return error.message || '操作失败'
}
```

把 `describeError` 接到响应拦截器的错误分支里统一弹提示，同时保留一个 `silent` 开关：表单校验失败、需要就地展示错误的场景，不应再弹一次 toast，否则用户会在 toast 和表单下方看到两句不同的话。

```js title="src/api/http.js（错误分支补全）"
http.interceptors.response.use(undefined, (error) => {
  const status = error.response?.status
  // 401 已在上面单独处理；主动取消静默交给调用方
  if (error.code === 'ERR_CANCELED' || status === 401) {
    return Promise.reject(error)
  }
  // 没走到这里时才是需要提示用户的错误
  if (!error.silent) showError(describeError(error))
  return Promise.reject(error)
})
```

## 用 AbortController 取消请求

页面卸载、搜索输入防抖、重复提交，都需要取消正在进行的请求。`axios` 支持标准 `AbortSignal`，把它传给请求配置的 `signal` 字段即可；调用 `abort()` 后，`axios` 抛出 `ERR_CANCELED`。务必把它与真实错误区分开：用户切走了页面，界面不该再弹一次「请求失败」。取消还有一个天然好处——它顺带解决了竞态。

固定的收口位置有两个：在 `onScopeDispose` 里 abort，页面卸载时自动取消；在新的请求发出前先 abort 旧的，再换一个新的 `AbortController`。这两处在后面的列表组件与 `useRequest` 里各出现一次。

## 接口模块化与函数签名

页面不应该知道 URL、参数拼接和响应结构，这些都应该收在 `api/` 目录里。

```text title="src/api 目录"
src/api/
  http.js          axios 实例与拦截器
  error.js         错误文案与分类
  user.js          用户相关：登录、资料、权限
  order.js         订单：列表、详情、创建
  product.js       商品：列表、详情、搜索
  index.js         统一导出，便于按模块引用
```

```js title="src/api/order.js"
import { http } from './http'

// 列表：返回 { list, total }，参数对象带默认值
export function getOrders({ page = 1, size = 20, status } = {}, signal) {
  return http.get('/orders', { params: { page, size, status }, signal })
}

// 详情：id 必填，返回单个对象
export function getOrder(id, signal) {
  return http.get(`/orders/${id}`, { signal })
}

// 创建：显式声明 payload 结构，方便类型推导
export function createOrder(payload) {
  return http.post('/orders', payload)
}
```

签名上统一三件事：参数用**对象**而不是位置参数，增删字段不影响调用方；取消信号作为**最后一个可选参数**，与 axios 习惯一致；函数名用动词开头，`getXxx` 返回数据、`createXxx` / `updateXxx` 返回结果，语义与 HTTP 方法对应。

## mock 数据

后端接口还没就绪时，前端需要一个可控的数据源。`vite-plugin-mock` 在开发服务器上拦截请求，`MSW` 则在 Service Worker 层拦截，两者都能让代码零改动。

```js title="mock/order.js"
export default [
  {
    url: '/api/orders',
    method: 'get',
    response: ({ query }) => {
      const page = Number(query.page) || 1
      const list = Array.from({ length: 20 }, (_, i) => ({
        id: (page - 1) * 20 + i + 1,
        status: i % 3 === 0 ? 'paid' : 'pending',
        amount: 100 + i * 5,
      }))
      return { code: 0, data: { list, total: 200 } }
    },
  },
]
```

```js title="vite.config.js（开发环境启用 mock）"
import { viteMockServe } from 'vite-plugin-mock'

export default defineConfig({
  plugins: [
    vue(),
    viteMockServe({
      mockPath: 'mock',
      enable: command === 'serve',   // 只在开发时启用
    }),
  ],
})
```

::: tip mock 要能制造错误
只返回成功数据的 mock 会让错误分支永远得不到验证。给 mock 加一个可控开关，比如根据 query 参数返回 500 或超时，联调前就把 loading、空态、错误态都跑一遍，远比等上线后才发现容易排查。
:::

## 加载状态、骨架屏与竞态

加载状态有三种：初次加载（骨架屏）、刷新（保留旧数据 + 局部 loading）、追加（底部 loading）。最危险的是竞态：连续发两次请求，先发的后返回，界面被旧数据覆盖。下面的组件把「卸载取消」与「换筛选条件时取消上一次」两件事都写出来了：

```vue title="src/views/OrderListView.vue"
<script setup>
import { ref, watch, onScopeDispose } from 'vue'
import { getOrders } from '@/api/order'
import { describeError } from '@/api/error'

const status = ref('')
const list = ref([])
const loading = ref(false)
const error = ref('')
let controller = new AbortController()

onScopeDispose(() => controller.abort())

watch(status, async () => {
  controller.abort()                       // 取消上一次请求
  controller = new AbortController()
  loading.value = true
  error.value = ''
  try {
    list.value = (await getOrders({ status: status.value },
      controller.signal)).list
  } catch (err) {
    if (err.code !== 'ERR_CANCELED') error.value = describeError(err)
  } finally {
    // 只有最后一次请求才能结束 loading
    if (!controller.signal.aborted) loading.value = false
  }
}, { immediate: true })
</script>
```

每次新请求前先 abort 旧请求，是同时解决竞态与资源浪费的方式。另一种思路是给每次请求打上递增序号，回来时比较序号，只接受最新的响应。

## 分页、下拉加载与列表缓存

无限滚动要处理三件事：页码推进、结束判断、防止重复触发。`loadMore` 的入口第一行就该是 `if (loading || finished) return`，否则触底事件连续触发会把同一页追加两次；每页返回的条数小于 `size` 时把 `finished` 置为 `true`，避免最后一页之后继续请求空数据。

列表页另一项常见优化是**缓存已加载的页**：从详情页返回时若完全重建，用户会看到位置丢失、又从头滚动一次。把列表、页码与 `finished` 放进 pinia（见第 11 章），请求层只负责取数据、状态层负责缓存，职责就清楚了。

## 封装 useRequest

在已有的 `useFetch` 之外，更适合封装成「带错误与取消语义的请求」：自动管理 loading、错误、取消，并在卸载时 abort。

```js title="src/composables/useRequest.js"
import { ref, onScopeDispose } from 'vue'
import { describeError } from '@/api/error'

export function useRequest(service, { immediate = false } = {}) {
  const data = ref(null)
  const error = ref('')
  const loading = ref(false)
  let controller = new AbortController()

  onScopeDispose(() => controller.abort())

  async function run(...args) {
    controller.abort()                      // 新一轮请求取消旧的
    controller = new AbortController()
    loading.value = true
    error.value = ''
    try {
      data.value = await service(...args, controller.signal)
      return data.value
    } catch (err) {
      if (err.code === 'ERR_CANCELED') return
      error.value = describeError(err)
      return undefined
    } finally {
      if (!controller.signal.aborted) loading.value = false
    }
  }

  if (immediate) run()
  return { data, error, loading, run }
}
```

使用方只关心 `data`、`error`、`loading` 与 `run`，不需要再写 try/catch，也不需要记得在卸载时 abort。`run` 返回 `undefined` 表示失败或被取消，调用方据此决定是否继续后续逻辑。

::: danger 不要把 api 函数和参数顺序写反
`useRequest(getOrder)` 里 service 必须是「业务参数在前、signal 在后」的一致签名。如果某个 api 函数写成 `getOrder(signal, id)`，`run(id)` 会把 id 当信号传进去，错误只在运行时出现。函数签名统一是请求层稳定的前提。
:::

## 小结

- `fetch` 不对 4xx 报错、没有拦截器，`axios` 内置拦截、超时与自动解析，按项目需要取舍。
- `baseURL` 与 `timeout` 集中写在实例上，域名从环境变量读，避免硬编码。
- 请求拦截器注入 token，响应拦截器统一业务码与 401 跳转，并把 `data` 直接交给页面。
- 错误按网络、超时、HTTP 状态码、业务码四类映射成人话，主动取消不应弹提示。
- `AbortController` 在组件卸载与新一轮请求前 abort，既省资源又顺带解决竞态。
- 接口模块化：参数用对象、signal 作为最后一个可选参数、函数名与 HTTP 语义对应。
- 分页与下拉加载要同时维护页码、结束标记与 loading，避免重复触发与重复数据。
- `useRequest` 统一 loading、错误与取消，卸载自动 abort，调用方不再写 try/catch。
