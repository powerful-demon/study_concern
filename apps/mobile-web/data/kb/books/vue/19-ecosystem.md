Vue 本身只解决视图层，真正做项目时还有一整套周边：组件库、服务端渲染、跨端、桌面端。选错了周边，返工成本比选错框架高得多。

## UI 组件库选型

| 库 | 定位 | 特点 |
| --- | --- | --- |
| Element Plus | 中后台 | 组件最全、中文文档、生态成熟 |
| Naive UI | 中后台 | TS 支持最好、主题定制灵活、无内置样式侵入 |
| Vant | 移动端 | 移动组件齐全、体积可控 |
| Ant Design Vue | 中后台 | 遵循 Ant Design 规范 |
| PrimeVue | 全场景 | 主题体系强大、组件数量多 |
| Varlet | 移动端 | Material 风格 |

```bash title="Element Plus 按需引入"
npm i element-plus
npm i -D unplugin-vue-components unplugin-auto-import
```

```js title="vite.config.js"
import AutoImport from "unplugin-auto-import/vite";
import Components from "unplugin-vue-components/vite";
import { ElementPlusResolver } from "unplugin-vue-components/resolvers";

export default {
  plugins: [
    AutoImport({ resolvers: [ElementPlusResolver()] }),
    Components({ resolvers: [ElementPlusResolver()] }),
  ],
};
```

```vue title="使用"
<template>
  <el-form :model="form" label-width="80px">
    <el-form-item label="名称">
      <el-input v-model="form.name" />
    </el-form-item>
    <el-upload :auto-upload="false" />
    <el-date-picker v-model="form.date" type="date" />
  </el-form>
</template>
```

::: tip 选库先看三件事
组件是否覆盖你的核心场景（表格、表单、树）；主题定制是否够用（CSS 变量优于覆写选择器）；移动端与桌面端是否需要同一套。中后台首选 Element Plus 或 Naive UI，移动端选 Vant。
:::

::: warn 按需引入是必做项
整包引入 Element Plus 会增加几百 KB。`unplugin-vue-components` 会在编译时自动引入用到的组件样式，是体积优化的第一步。
:::

## 内容型站点：Nuxt 3

需要 SEO、首屏速度、内容管理时，纯 SPA 不够用，Nuxt 3 是官方推荐的全栈方案。

```text title="Nuxt 的核心约定"
pages/        文件即路由，index.vue → /
layouts/      布局
components/   自动导入的组件
composables/  自动导入的组合式函数
server/api/   服务端接口（Nitro）
plugins/      插件
middleware/   路由中间件
```

```vue title="pages/orders/[id].vue"
<script setup>
const route = useRoute();
const { data: order } = await useFetch(
  `/api/orders/${route.params.id}`
);
</script>

<template>
  <div v-if="order">
    <h1>订单 {{ order.id }}</h1>
    <p>{{ order.amount }}</p>
  </div>
</template>
```

```vue title="server/api/orders/[id].get.ts"
export default defineEventHandler(async (event) => {
  const id = getRouterParam(event, "id");
  return { id, amount: 100, status: "paid" };
});
```

```bash title="渲染模式"
# 每个页面可选
nitro.prerender     # 构建时预渲染（SSG）
ssr: true           # 服务端渲染
ssr: false          # 客户端渲染（SEO 不重要时）
```

| 场景 | 渲染方式 |
| --- | --- |
| 内容站、博客、电商商品页 | SSG / SSR |
| 后台管理系统 | SPA（`ssr: false`） |
| 混合（营销页 + 后台） | 路由级配置 |

::: note SSR 不是免费的
服务端渲染要求所有代码都不依赖 `window`（或用 `onMounted` 包裹），第三方库要检查 SSR 兼容性，还需要 Node 服务托管。SEO 不重要的后台系统没有理由上 SSR。
:::

## Web Components 互操作

```js title="把 Vue 组件导出为自定义元素"
// vite.config.js
import vue from "@vitejs/plugin-vue";

export default {
  plugins: [
    vue({
      template: {
        compilerOptions: {
          isCustomElement: (tag) => tag.startsWith("my-"),
        },
      },
    }),
  ],
};
```

```js title="defineCustomElement"
import { defineCustomElement } from "vue";
import Counter from "./Counter.ce.vue";

const El = defineCustomElement(Counter);
customElements.define("my-counter", El);
```

```vue title="在任意页面里使用"
<script src="/my-counter.js" type="module"></script>

<my-counter initial="3"></my-counter>
```

::: tip 什么时候用自定义元素
需要在非 Vue 项目（老站点、CMS、其他框架）里嵌入 Vue 组件时用。纯 Vue 项目内部没必要多绕一层。
:::

## 跨端方案

| 方案 | 目标平台 | 说明 |
| --- | --- | --- |
| uni-app | App、小程序、H5 | 生态最大，一套代码多端 |
| Taro | 小程序、H5、RN | 支持 React 与 Vue |
| Capacitor | iOS / Android | 把 Vue 应用包成原生壳 |
| NativeScript-Vue | 原生 App | 直接调原生 API |
| Vue + Tauri | 桌面应用 | 体积小，用系统 WebView |

```vue title="uni-app 页面示例"
<template>
  <view class="page">
    <text>{{ title }}</text>
    <button @click="goDetail">查看详情</button>
  </view>
</template>

<script setup>
import { ref } from "vue";
import { onLoad } from "@dcloudio/uni-app";

const title = ref("");

onLoad((query) => {
  title.value = query.name ?? "首页";
});

function goDetail() {
  uni.navigateTo({ url: "/pages/detail/index?id=1" });
}
</script>

<style>
.page { padding: 24rpx; }
</style>
```

::: warn 跨端框架有天花板
uni-app / Taro 解决的是「80% 的常规页面」，复杂动画、原生能力、性能敏感场景仍要写原生插件或分别开发。选型前先确认目标平台是否真的需要一套代码。
:::

## 桌面端

| 方案 | 体积 | 特点 |
| --- | --- | --- |
| Electron | 100MB+ | 生态最成熟，自带 Chromium |
| Tauri | 3–10MB | 用系统 WebView，Rust 后端 |

```bash title="Tauri + Vue"
npm create tauri-app@latest
# 选择 Vue + TypeScript
cd my-app
npm run tauri dev
npm run tauri build
```

::: note 体积敏感就选 Tauri
Electron 把整个 Chromium 打进安装包，Tauri 复用系统 WebView。代价是不同系统的 WebView 版本不一致，需要测试浏览器差异。
:::

## 其他常用周边

| 类别 | 常用包 |
| --- | --- |
| 图标 | `@iconify/vue`、`unocss` icons |
| 工具函数 | `lodash-es`、`vueuse` |
| 表单校验 | `vee-validate`、`zod` |
| 图表 | `echarts`、`chart.js` |
| 拖拽 | `vue-draggable-plus`、`sortablejs` |
| 富文本 | `tiptap`、`wangeditor` |
| 国际化 | `vue-i18n` |
| 打印导出 | `html2canvas`、`xlsx` |
| 动画 | `@vueuse/motion`、`gsap` |

```js title="VueUse 一分钟上手"
import { useDebounceFn, useLocalStorage } from "@vueuse/core";

const keyword = useLocalStorage("keyword", "");
const search = useDebounceFn((kw) => query(kw), 300);
```

::: tip 先搜 VueUse 再自己写
VueUse 有 200 多个组合式函数，覆盖剪贴板、观察器、持久化、防抖节流、媒体设备。先查它再手写，能省下大量重复代码与边界处理。
:::

## 选型决策表

| 需求 | 推荐 |
| --- | --- |
| 中后台管理 | Vue 3 + Element Plus + Pinia + Vue Router |
| 移动端 H5 | Vue 3 + Vant |
| 内容站 / SEO | Nuxt 3（SSG 优先） |
| 微信小程序 | uni-app |
| 桌面应用 | Tauri（体积敏感）/ Electron（生态优先） |
| 老站点局部增强 | CDN 引入 Vue，不打包 |
| 组件库对外发布 | Vite library mode + `defineCustomElement` 可选 |

::: key 选型看三年后的维护成本
周边库的更新频率、breaking change 策略、社区活跃度比「功能多少」更重要。选之前看一眼前一年的发版记录。
:::

## 小结

- 中后台选 Element Plus 或 Naive UI，移动端选 Vant，都要做按需引入。
- 需要 SEO 与首屏速度用 Nuxt 3，渲染模式可以按页面区分。
- SSR 要求代码不依赖 `window`，后台系统没必要上。
- 需要在非 Vue 环境嵌入组件时用 `defineCustomElement`。
- uni-app / Taro 覆盖常规多端场景，复杂原生能力仍需单独开发。
- 桌面端体积敏感选 Tauri，生态优先选 Electron。
- VueUse、VeeValidate、ECharts、vue-i18n 是最高频的周边包。
- 选库时看维护活跃度与升级策略，比看功能列表更重要。
