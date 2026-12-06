用户点开一条商品详情链接，刷新页面后得到 404；从列表进入详情，再切到另一件商品，页面上显示的却还是上一件的标题；退出登录后按浏览器「后退」，需要登录的订单页又能看到了。这三个现象都落在同一个位置：路由。页面从哪里来、参数变了组件为什么不更新、哪些路径必须拦下，路由配置一旦写歪，表现就集中在这一层。

Vue 3 项目里用的是 Vue Router 4。和组件响应式一样，它的 API 大多返回 Promise，守卫也用返回值表达流程，习惯 Vue Router 3 的人最容易在 `next` 参数上踩坑。

## 两种历史模式：从刷新 404 说起

最直接的定位方法是看地址栏。路径是 `https://shop.dev/orders/42`，还是 `https://shop.dev/#/orders/42`？前者由 `createWebHistory` 创建，后者由 `createWebHashHistory` 创建。

```js title="src/router/index.js"
import { createRouter, createWebHistory } from 'vue-router'
import HomeView from '@/views/HomeView.vue'

const routes = [
  { path: '/', name: 'home', component: HomeView },
  {
    path: '/orders/:id',
    name: 'order-detail',
    // 懒加载：构建时切成独立 chunk
    component: () => import('@/views/OrderDetailView.vue'),
  },
  // 404 兜底必须放最后
  {
    path: '/:pathMatch(.*)*',
    name: 'not-found',
    component: () => import('@/views/NotFoundView.vue'),
  },
]

export const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes,
  scrollBehavior(to, from, savedPosition) {
    return savedPosition ?? { top: 0 }
  },
})
```

刷新 404 的原因很简单：`/orders/42` 这个地址也被发给了服务器，而服务器的静态目录里没有这样一个文件。hash 模式不发送 `#` 之后的部分，所以刷新永远不会 404，代价是地址不好看、也不利于 SEO。

| 对比项 | history 模式 | hash 模式 |
| --- | --- | --- |
| 地址形态 | `/orders/42` | `/#/orders/42` |
| 刷新与直链 | 需服务器回退到 index.html | 天然可用 |
| 分享与统计 | 路径干净，便于分析 | 统计工具需额外处理 |
| 适用场景 | 有服务端配置权的正式项目 | 纯静态托管、内嵌页面、旧系统 |

::: note 服务器要怎么配
history 模式的关键只有一句：真实文件不存在的路径一律返回 `index.html`。Nginx 用 `try_files $uri $uri/ /index.html;`，Vite 的开发服务器与 `vite preview` 默认已处理，所以本地看不出问题，一部署到静态托管就暴露。
:::

## 路由表：路径、命名与 meta

路由表就是一组描述对象。`path` 决定匹配规则，`component` 决定渲染什么，`name` 与 `meta` 是给代码用的元信息。

```js title="src/router/routes.js（路由元信息）"
export const routes = [
  {
    path: '/user/:id(\\d+)',        // 自定义正则：只接受数字
    name: 'user-profile',
    component: () => import('@/views/UserProfileView.vue'),
    props: true,                    // params 作为 props 传入组件
    meta: { title: '用户主页', requiresAuth: false },
  },
  {
    path: '/admin',
    component: () => import('@/layouts/AdminLayout.vue'),
    meta: { requiresAuth: true, roles: ['admin'] },
    children: [
      { path: '', name: 'admin-home', component: AdminHome },
      { path: 'users', name: 'admin-users', component: AdminUsers },
    ],
  },
]
```

命名路由的价值在于解耦：跳转时写 `{ name: 'user-profile', params: { id } }`，以后把路径从 `/user/:id` 改成 `/u/:id`，所有 `push` 都不用动。`meta` 则是最常被低估的字段，它承载「这条路由额外的业务属性」：标题、权限、是否需要缓存、进入动画名。守卫读它，权限与标题逻辑就能集中到一处。

## 嵌套路由与多级 router-view

后台系统几乎都是「左侧菜单固定、右侧内容切换」的结构，这正对应嵌套路由：父路由渲染布局组件，布局里的 `<RouterView>` 承接子路由。

```vue title="src/layouts/AdminLayout.vue"
<template>
  <div class="admin">
    <aside class="admin-side">
      <RouterLink to="/admin">概览</RouterLink>
      <RouterLink to="/admin/users">用户</RouterLink>
    </aside>
    <!-- 子路由在这里渲染 -->
    <main class="admin-main"><RouterView /></main>
  </div>
</template>
```

子路由渲染在**最近一层**父组件的 `<RouterView>` 里；子路由自己再写 `<RouterView>`，才形成第三级。子路径以 `/` 开头表示绝对路径，需要写全前缀；子路由 `path: ''` 表示父路径的默认页。

同屏要并存多个路由区域时，用命名视图：路由对象上把 `component` 换成 `components`，`<RouterView>` 加 `name` 属性，未命名的那个是 `default`。它的适用场景比想象中窄——多数「多个区域」其实是布局里的普通组件，只有这些区域的内容需要**各自随路由切换**时才值得用。

## 参数：props 传参，以及 params 与 query

组件里随处可用的 `$route.params` 让组件隐式依赖路由，不利于测试与复用。`props: true` 把参数改成显式入参后，组件对路由几乎无感：

```vue title="src/views/UserProfileView.vue"
<script setup>
const props = defineProps({
  id: { type: String, required: true },
})
const userId = computed(() => Number(props.id))
</script>
```

需要注意，`props: true` 只解决「参数怎么进来」，不解决「参数变了组件要不要重建」：同一个路由换 `id` 时组件仍然会被复用，`props` 会更新，但 `setup` 里只执行一次的代码不会重新跑。

参数分两类，混用是常见错误来源：

| 维度 | params（`/orders/:id`） | query（`/orders?status=paid`） |
| --- | --- | --- |
| 是否参与匹配 | 是，缺失会导致匹配失败 | 否，不影响匹配 |
| 跳转时是否必填 | 严格模式下必须给 | 可选 |
| 典型用途 | 资源标识：详情 ID | 筛选、排序、分页、tab |
| 项目内约定 | 只通过 `name` 传递 | 可直接拼在地址栏 |

query 还有一个实用做法：让 query 成为筛选状态的唯一来源，而不是切换时只同步一次。否则用户分享链接、刷新或前进后退时，筛选条件都会丢失。读取用 `computed(() => ({ ...defaults, ...route.query }))`，更新则对合并后的对象整体 `router.replace`。

## 编程式导航与 RouterLink

声明式跳转用 `<RouterLink>`，需要先判断、后跳转时用 `router.push`。

```vue title="src/components/OrderActions.vue"
<script setup>
import { useRouter, useRoute } from 'vue-router'

const router = useRouter()
const route = useRoute()

async function goEdit() {
  try {
    // 同一位置重复 push 会被判定为导航失败
    await router.push({
      name: 'order-edit',
      params: { id: route.params.id },
    })
  } catch (err) {
    if (err.name !== 'NavigationDuplicated') throw err
  }
}
function back() { router.go(-1) }
</script>
```

`router.push` 返回 Promise：被守卫拦截、重复跳转到同一地址、目标路由出错，都会让它 rejected。控制台里成片的「重复导航」未捕获报错，以及跳转之后 `await` 后面那行代码偶发不执行，都是没处理它的返回值。`replace` 与 `push` 只差一条历史记录：支付成功页、登录重定向这类不该后退返回的场景用 `replace`。

`<RouterLink>` 有三套状态类名：`router-link-active` 是前缀匹配命中的祖先前缀，`router-link-exact-active` 是精确命中。希望「用户」菜单在 `/admin/users/42` 时也高亮，用 active 类；只在 `/admin/users` 本身高亮，用 exact 类。类名可以在创建路由时用 `linkActiveClass` 与 `linkExactActiveClass` 全局替换；要接管整个渲染结构时，加 `custom` 用插槽拿回 `href`、`navigate`、`isActive`。

## 导航守卫：三种粒度与执行顺序

守卫回答的是「这次导航能不能进、进去之前要不要先做点事」。粒度分三层：

- 全局：`beforeEach`、`beforeResolve`、`afterEach`。负责登录校验、标题设置、埋点、进度条。
- 路由独享 `beforeEnter`：只有这条路由关心的前置条件，比如必须已发布、必须属于该组织。
- 组件内 `onBeforeRouteLeave`、`onBeforeRouteUpdate`：离开时提示未保存，参数变化时重新拉数据。

一次导航从发起到结束的顺序是：
```text title="导航解析顺序"
离开组件的 onBeforeRouteLeave
复用的组件 onBeforeRouteUpdate（参数变化时）
全局 beforeEach
路由配置 beforeEnter
解析异步组件 → 全局 beforeResolve
导航确认 → DOM 更新 → 全局 afterEach
onBeforeRouteEnter 的传入回调（此时才有组件实例）
```

守卫的返回值约定很干净：返回 `false` 取消导航；返回路由位置表示重定向；返回 `undefined` 或 `true` 放行；返回 Promise 时等它 resolve。

```js title="src/router/guards.js"
import { useAuthStore } from '@/stores/auth'

export function setupGuards(router) {
  router.beforeEach((to) => {
    const auth = useAuthStore()       // 进入守卫时 pinia 已安装
    if (to.meta.requiresAuth && !auth.isLoggedIn) {
      // 记住来路，登录后跳回原页面
      return { name: 'login', query: { redirect: to.fullPath } }
    }
    if (to.name === 'login' && auth.isLoggedIn) {
      return { name: 'home' }
    }
  })

  router.afterEach((to) => {
    document.title = to.meta.title
      ? `${to.meta.title} · Shop`
      : 'Shop'
  })
}
```

浏览器前进后退触发的导航同样走守卫，所以 `requiresAuth` 必须写进路由的 `meta`，而不是只在按钮上做判断。另外，`to.fullPath` 保留的是用户真正想去的地方，登录成功后要读它跳回，直接 `push('/')` 会让用户重走一遍入口。

::: warn 不要在守卫里「先 push 再 return true」
在 `beforeEach` 里调用 `router.push(...)` 再返回 `true`，会再进入一次导航流程，日志里出现成对的重复导航和重定向循环。守卫只负责**返回目标**，跳转本身由 Router 完成。
:::

### 组件内守卫

```vue title="src/views/OrderEditView.vue"
<script setup>
import { reactive, ref } from 'vue'
import { onBeforeRouteLeave, onBeforeRouteUpdate } from 'vue-router'
import { getOrder } from '@/api/order'

const form = reactive({ note: '' })
const dirty = ref(false)

onBeforeRouteLeave(() => {
  if (!dirty.value) return true
  return window.confirm('有未保存的修改，确定离开？')
})

// 从 /orders/1/edit 切到 /orders/2/edit 会复用同一个实例
onBeforeRouteUpdate(async (to) => {
  Object.assign(form, await getOrder(to.params.id))
})
</script>
```

以上就是开头第二个现象的答案。同一个路由的不同参数命中同一个组件实例，Vue 会复用它，`setup` 不会再执行。解决办法有两种：用 `onBeforeRouteUpdate`，或者在组件里 `watch(() => route.params.id, reload, { immediate: true })`；也可以给 `<RouterView>` 加 `:key="route.fullPath"` 强制重建。前者保留组件内已有状态，后者简单粗暴但会把一切重置回初值。

::: danger next 参数在 Vue Router 4 中已不推荐
`beforeEach((to, from, next) => { ... next() })` 仍然能跑，但混用 `next` 与返回值会引入难查的问题：`next` 被调用多次、忘记调用导致导航一直挂起、`next('/login')` 与 `return '/login'` 语义重叠。统一改成返回值写法后，守卫就是一个普通的同步或异步函数，能直接 `await`，也可以用 ESLint 规则禁用 `next`。
:::

## 懒加载与 scrollBehavior

路由级懒加载把每个页面切成独立 chunk，首屏只下载首页需要的那一份。效果要看 `npm run build` 的产物判断：应该出现 `OrderDetailView-xxxx.js` 这类独立文件，而不是全部挤进一个 JS。

`:hover` 预取是另一个提升感知速度的手段：菜单项 `mouseenter` 时提前调用一次 `import()`，让浏览器缓存这个 chunk，真正点击时就省掉下载等待。`scrollBehavior` 决定导航后的滚动位置：`{ top, left }` 滚到指定位置，`false` 不动，`savedPosition` 用于前进后退恢复原位，也可以返回 Promise 等数据渲染完再滚。配合 `to.hash` 还能做锚点跳转，用 `top: 80` 让出固定顶栏的高度。

## 路由过渡

页面切换动画交给 `<Transition>`，与 `<RouterView>` 结合时要用作用域插槽拿到当前组件，才能正确设置 `:key`。

```vue title="src/App.vue（页面过渡）"
<template>
  <RouterView v-slot="{ Component, route }">
    <Transition name="page" mode="out-in">
      <component :is="Component" :key="route.path" />
    </Transition>
  </RouterView>
</template>

<style scoped>
.page-enter-active,
.page-leave-active { transition: opacity 0.18s ease; }
.page-enter-from,
.page-leave-to { opacity: 0; }
</style>
```

`mode="out-in"` 让旧页面先离场，避免两页同时占位引起布局跳动，代价是切换多了一倍时长。`:key` 用 `route.path` 而不是 `route.fullPath`：后者在 query 变化时也会重建组件，筛选类交互会全部失效。

## 在 script setup 中取路由

`useRoute()` 返回当前路由的响应式对象，`useRouter()` 返回实例。两者只能在组件 `setup`、守卫等组件上下文里调用。

```vue title="src/components/SearchBox.vue"
<script setup>
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'

const route = useRoute()
const router = useRouter()
const keyword = ref('')

function submit() {
  router.push({ name: 'search', query: { q: keyword.value } })
}
</script>
```

一个常见错误是在 `setup` 顶层解构：`const { id } = route.params` 拿到的是普通值，参数变化后不会更新。要用 `computed(() => route.params.id)` 或 `toRef`。`useRouter()` 返回的实例不是响应式对象，本身可以安全解构。

## 404 与动态加路由做权限

404 兜底靠通配路径 `/:pathMatch(.*)*`，位置必须放在路由表末尾，否则它会抢先匹配所有路径。项目有多个权限分区时，更稳的做法是先注册公开路由与 404，拿到用户权限后再 `addRoute` 追加业务路由。

```js title="src/router/dynamic.js"
export function registerDynamic(router, permissions) {
  if (!permissions.includes('admin')) return
  router.addRoute({
    path: '/admin',
    component: () => import('@/layouts/AdminLayout.vue'),
    children: [{ path: '', name: 'admin-home', component: AdminHome }],
  })
  // 登出或切换角色时按名字移除
  // router.removeRoute('admin-home')
}
```

`addRoute` 只在**调用之后**的新导航里生效。在 `beforeEach` 里首次拿到用户信息并添加路由后，必须 `return to.fullPath` 重新触发一次匹配，否则这次导航仍然落到 404。开头第三个现象也源于此：守卫只检查了按钮上的权限，受保护的路径却没有注册，后退就能绕过整个流程。

| 权限方案 | 做法 | 优点 | 风险 |
| --- | --- | --- | --- |
| 静态路由加拦截 | 全部注册，守卫查 `meta.roles` | 简单、可追溯 | 路由表暴露所有路径 |
| 动态注册 | 登录后按权限 `addRoute` | 按需加载、不暴露 | 需处理刷新后重新匹配 |
| 后端下发 | 接口返回路由表再转换 | 权限与菜单同一来源 | 需维护组件名映射 |

第三种方案最灵活，但组件名到 `import` 的映射必须显式维护。用 ``import(`@/views/${path}.vue`)`` 这种拼接方式在构建后大概率失败，因为打包器无法静态分析路径。

## 小结

- history 与 hash 的差别在刷新行为，前者要求服务器把未知路径回退到 `index.html`。
- 路由表用 `name` 解耦路径，用 `meta` 承载标题与权限，404 通配必须放最后。
- 嵌套路由靠布局里的 `<RouterView>` 承接，具名视图只用于同屏并存多个路由区域。
- 详情页优先 `props: true` 把参数变成显式入参，params 标识资源，query 承载筛选状态。
- 参数变化时组件会被复用，用 `onBeforeRouteUpdate` 或监听 `route.params` 响应变化。
- 守卫统一用返回值：`false` 取消、返回路由位置重定向、`undefined` 放行，不再使用 `next`。
- 页面级懒加载把每屏切成独立 chunk，`:hover` 预取与 `scrollBehavior` 提升跳转体感。
- 动态路由调用 `addRoute` 之后要 `return to.fullPath` 重新匹配，否则当前导航仍落到 404。
