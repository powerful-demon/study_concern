页面卡顿的原因通常就那几个：一次性渲染了上千个节点、一个属性变化触发了全量更新、或者首屏加载了几百 KB 用不到的代码。这一章讲 Vue 3 的优化手段，以及怎么找到真正的瓶颈。

## 先测量，再优化

```bash title="先定位瓶颈"
# 1. 浏览器 Performance 面板录制交互过程
# 2. Vue Devtools 的 Timeline 看组件渲染次数
# 3. 给组件加渲染日志
```

```vue title="统计组件渲染次数"
<script setup>
import { onUpdated } from "vue";

let renders = 0;

onUpdated(() => {
  renders += 1;
  console.log("render #", renders);
});
</script>
```

::: warn 不要凭直觉优化
「加个 v-memo」「拆成两个组件」听起来都有道理，但没有测量就不知道是否命中热点。先看 Performance 的长任务，再决定改哪。
:::

## 编译期优化

Vue 3 的模板编译会做静态分析，把「哪些节点永远不会变」提前告诉运行时。

```vue title="写模板的方式会影响产物的优化能力"
<!-- 好：静态内容被提升，diff 时跳过 -->
<template>
  <h1>商品列表</h1>
  <p>共 {{ total }} 件</p>
</template>

<!-- 差：整个结构都依赖 data，全部进入动态分支 -->
<template>
  <div v-html="headerHtml"></div>
  <div :class="cls">{{ total }}</div>
</template>
```

| 优化 | 含义 |
| --- | --- |
| 静态提升 | 不变的节点只创建一次，后续复用 |
| 补丁标记（patchFlag） | 标记该节点只更新文本 / 只更新 class |
| 静态节点缓存 | 编译期直接生成字符串 |
| 事件缓存 | 事件处理函数不再每次重渲染重新绑定 |
| Block Tree | 只遍历动态节点的层级结构 |

::: tip 优化不只在运行时
把 `<div class="card">` 这类静态结构写死在模板里，编译器能做更多事；把整个页面交给 `v-html` 或 `render` 函数，优化基本就失效了。
:::

## 减少不必要的响应式

```vue title="三种降级手段"
<script setup>
import { shallowRef, markRaw, computed } from "vue";

// 1. 大数据列表不需要深层响应式
import { shallowRef } from "vue";
const rows = shallowRef([]);

// 2. 第三方实例永远不该变成响应式
const chart = markRaw(echarts.init(el));

// 3. 只读派生值用 computed，别在模板里写计算
const totalPrice = computed(() =>
  cart.value.reduce((s, i) => s + i.price * i.qty, 0)
);
</script>
```

```vue title="computed 与方法在模板里的差别"
<!-- 好：total 只在依赖变化时重新计算 -->
<p>{{ total }}</p>
<p>{{ total }}</p>

<!-- 差：每次渲染都会重新执行两次 -->
<p>{{ calcTotal() }}</p>
<p>{{ calcTotal() }}</p>
```

| 方案 | 适用 |
| --- | --- |
| `ref` / `reactive` | 需要深层追踪的常规状态 |
| `shallowRef` | 大数组、整体替换的对象 |
| `markRaw` | 类实例、图表、编辑器、地图 |
| `computed` | 派生值、模板中的计算 |

::: note markRaw 是必做项
把 ECharts、Monaco、地图实例放进 `ref`，Vue 会尝试代理它们内部成百上千个属性，交互立刻变卡。这些库的实例一律 `markRaw` 或放在 `shallowRef` 里。
:::

## 列表与长页面

```vue title="v-memo 跳过不必要的子树更新"
<template>
  <div v-for="row in rows" :key="row.id" v-memo="[row.id, row.selected]">
    <!-- 只有 id 或选中状态变化时才重新渲染 -->
    <Cell :row="row" />
  </div>
</template>
```

| 手段 | 效果 | 代价 |
| --- | --- | --- |
| `v-memo` | 依赖不变则跳过整个子树 | 需要手写依赖数组 |
| `v-once` | 只渲染一次 | 数据不会再更新 |
| 分页 / 下拉加载 | 减少首屏节点数 | 交互方式变化 |
| 虚拟滚动 | 只渲染可视区 | 需要引入库，行高要固定 |
| 图片懒加载 | 减少首屏请求 | 需要占位 |

```vue title="虚拟滚动（vue-virtual-scroller 思路）"
<template>
  <RecycleScroller
    class="list"
    :items="bigList"
    :item-size="56"
    key-field="id"
  >
    <template #default="{ item }">
      <div class="row">{{ item.name }}</div>
    </template>
  </RecycleScroller>
</template>

<style scoped>
.list { height: 480px; }
.row { height: 56px; line-height: 56px; }
</style>
```

::: warn 一千个节点是条经验线
超过这个量级就要考虑虚拟滚动或分页。节点本身不是唯一成本，每个节点带的响应式与事件监听才是。
:::

## 代码分割与懒加载

```js title="路由级分割"
const routes = [
  {
    path: "/dashboard",
    component: () => import("@/views/Dashboard.vue"),
  },
];
```

```js title="组件级分割"
import { defineAsyncComponent } from "vue";

const HeavyChart = defineAsyncComponent({
  loader: () => import("@/components/HeavyChart.vue"),
  loadingComponent: Spinner,
  delay: 200,
  timeout: 5000,
});
```

```vue title="Suspense 处理异步依赖"
<template>
  <Suspense>
    <template #default>
      <Dashboard />
    </template>
    <template #fallback>
      <Skeleton />
    </template>
  </Suspense>
</template>
```

::: tip 拆分看首屏
只对「首屏用不到」的模块做动态导入。把首屏组件也拆出去，反而多一次请求、多一段白屏。
:::

## 大表格与滚动性能

```vue title="滚动里别做重活"
<script setup>
import { ref } from "vue";

const scrollTop = ref(0);
let ticking = false;

function onScroll(e) {
  if (ticking) return;
  ticking = true;
  requestAnimationFrame(() => {
    scrollTop.value = e.target.scrollTop;
    ticking = false;
  });
}
</script>

<template>
  <div class="wrap" @scroll.passive="onScroll">...</div>
</template>
```

| 问题 | 手段 |
| --- | --- |
| 滚动卡顿 | `requestAnimationFrame` 节流、`@scroll.passive` |
| 大量 v-for 节点 | 虚拟滚动、`v-memo` |
| 复杂行组件 | 拆成轻量展示组件、减少 props 层数 |
| 表格排序筛选慢 | 后端分页，前端只做展示 |

## 包体积

```bash title="分析产物"
npm i -D rollup-plugin-visualizer
node -e "console.log(require('fs').readdirSync('dist/assets'))"
du -sh dist/assets/*
```

```js title="手动分包"
export default {
  build: {
    rollupOptions: {
      output: {
        manualChunks: {
          vendor: ["vue", "vue-router", "pinia"],
          ui: ["element-plus"],
        },
      },
    },
  },
};
```

::: note 按需引入与整包引入
Element Plus 支持按需自动引入（`unplugin-vue-components`），能把几百 KB 降到几十 KB。UI 库占了首屏体积的大头，先从这里下手。
:::

## 排障清单

| 现象 | 优先怀疑 |
| --- | --- |
| 输入框打字卡顿 | 输入触发大范围重渲染、过度 `computed` 依赖 |
| 切页面慢 | 路由组件没用动态导入、首屏拉了大依赖 |
| 内存持续上涨 | 监听器/定时器没清理、KeepAlive 缓存过多 |
| 列表滚动掉帧 | 节点太多、图片没设置尺寸 |
| 首次白屏长 | 包太大、接口串行、字体阻塞 |

## 小结

- 优化前先用 Performance 面板与 Devtools Timeline 找到真正的热点。
- Vue 3 的编译期优化依赖模板的可静态分析程度，`v-html` 与渲染函数会削弱它。
- 大数组用 `shallowRef`，第三方实例用 `markRaw`，避免无谓的深层代理。
- 派生值用 `computed`，不要在模板里反复调用方法。
- 列表超过千级考虑虚拟滚动或分页，`v-memo` 能跳过未变化的子树。
- 代码分割只针对首屏用不到的模块，首屏组件拆出去反而更慢。
- 滚动事件用 `requestAnimationFrame` 节流并加 `.passive`。
- UI 库按需引入是减小包体积最有效的一步。
