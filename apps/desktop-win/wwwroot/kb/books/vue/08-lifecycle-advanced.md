生命周期讲的是「什么时候能拿到 DOM」「什么时候该清理副作用」这类具体问题。答错了就会遇到 `ref` 为 `null`、监听器没解绑、定时器泄漏。这一章把时机和场景对上。

## 完整顺序

```text title="一个组件的生命周期"
创建 ──► beforeCreate（Options API）
      ──► setup()                   脚本执行，响应式变量就绪
      ──► props / 事件初始化
      ──► onBeforeMount            此时还没有 DOM
      ──► 首次渲染，插入 DOM
      ──► onMounted                可以访问 $el 与模板 ref
          ──► 响应式数据变化 ──► onBeforeUpdate
          ──► 重新渲染
          ──► onUpdated
      ──► 卸载开始 ──► onBeforeUnmount
      ──► 移除 DOM ──► onUnmounted
```

| Options API | Composition API | 时机 |
| --- | --- | --- |
| `beforeCreate` | 不需要（`setup` 本身） | 实例创建前 |
| `created` | 不需要（`setup` 本身） | 实例创建后 |
| `beforeMount` | `onBeforeMount` | 挂载前，无 DOM |
| `mounted` | `onMounted` | 挂载后，有 DOM |
| `beforeUpdate` | `onBeforeUpdate` | 数据变了、DOM 未更新 |
| `updated` | `onUpdated` | DOM 已更新 |
| `beforeUnmount` | `onBeforeUnmount` | 卸载前，DOM 还在 |
| `unmounted` | `onUnmounted` | 卸载后，可做清理 |
| `activated` / `deactivated` | `onActivated` / `onDeactivated` | 被 KeepAlive 缓存时 |
| `errorCaptured` | `onErrorCaptured` | 捕获后代错误 |

::: warn setup 里拿不到 DOM
`setup()` 执行时组件还没渲染，任何模板 ref 都是 `null`，查询 DOM 也查不到本组件。要碰 DOM 一律放 `onMounted`。
:::

## 拿到 DOM：五类时机

```vue title="onMounted 与 nextTick"
<script setup>
import { onMounted, ref, nextTick } from "vue";

const box = ref(null);
const visible = ref(false);

onMounted(() => {
  console.log(box.value?.offsetHeight);   // 有值
});

async function show() {
  visible.value = true;
  // 此刻 DOM 还没更新，查不到刚渲染的元素
  await nextTick();
  console.log(document.querySelector(".panel")?.offsetHeight);
}
</script>

<template>
  <div ref="box">内容</div>
  <div v-if="visible" class="panel">面板</div>
  <button @click="show">显示</button>
</template>
```

| 场景 | 正确时机 |
| --- | --- |
| 初始化第三方库（图表、地图） | `onMounted` |
| 读取元素尺寸 / 定位 | `onMounted` 或 `nextTick` 之后 |
| 依赖数据渲染后的 DOM | `await nextTick()` |
| 录制曝光 / 埋点 | `onMounted` 或 `onActivated` |
| 访问父组件方法 | `onMounted`（父组件可能还没挂载完，慎用） |

::: tip 子组件的 mounted 早于父组件
Vue 的挂载顺序是「先子后父」：子组件的 `onMounted` 先执行，父组件的后执行。依赖顺序的初始化要放在父组件的 `onMounted`，或者用事件/`provide` 传信号。
:::

## 清理：卸载时一定要做的事

```vue title="onUnmounted 清理清单"
<script setup>
import { onMounted, onUnmounted } from "vue";

let timer = null;
let observer = null;
let controller = null;

function onResize() {
  console.log(window.innerWidth);
}

onMounted(() => {
  timer = setInterval(poll, 5000);
  observer = new IntersectionObserver(onVisible);
  observer.observe(document.querySelector(".target"));
  window.addEventListener("resize", onResize);
  controller = new AbortController();
  fetchData(controller.signal);
});

onUnmounted(() => {
  clearInterval(timer);
  observer?.disconnect();
  window.removeEventListener("resize", onResize);
  controller?.abort();
});
</script>
```

::: danger 忘了清理的四种代价
定时器继续跑、事件监听累积、WebSocket 不断线、请求回来后往已卸载组件写状态。前三种是内存泄漏，第四种会触发 `Cannot read properties of null` 或「幽灵更新」——数据看起来更新了但页面上什么都没有。
:::

## KeepAlive 下的 activated / deactivated

被 `<KeepAlive>` 缓存的组件不会真的卸载，`onUnmounted` 不会触发，`onMounted` 也只会执行一次。

```vue title="缓存页面的刷新时机"
<script setup>
import { onActivated } from "vue";

onActivated(() => {
  // 每次切回这个页面都重新拉一次数据
  refetch();
});
</script>
```

| 钩子 | 首次 | 切走 | 切回 |
| --- | --- | --- | --- |
| `onMounted` | 执行 | 不执行 | 不执行 |
| `onUnmounted` | 不执行 | 不执行 | 不执行 |
| `onActivated` | 执行 | 不执行 | 执行 |
| `onDeactivated` | 不执行 | 执行 | 不执行 |

::: note 缓存页面的副作用要收在 deactivated 里
离开页面但组件被缓存时，轮询、动画、WebSocket 应该暂停。写在 `onDeactivated` 里，`onActivated` 里恢复，比全部堆在 `onMounted` 干净。
:::

## Teleport：把弹层挂到 body

```vue title="Modal.vue"
<script setup>
import { watch } from "vue";

const props = defineProps({ open: Boolean });

// 打开时锁滚动，关闭时恢复
watch(
  () => props.open,
  (open) => {
    document.body.style.overflow = open ? "hidden" : "";
  }
);
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="mask">
      <div class="dialog"><slot /></div>
    </div>
  </Teleport>
</template>
```

| 用法 | 说明 |
| --- | --- |
| `to="body"` | 挂到 body 下，避免父级 `overflow: hidden` 裁剪 |
| `to="#app"` | 挂到指定容器 |
| `disabled` | 为 `true` 时留在原位置 |
| 多个 Teleport 同一目标 | 按挂载顺序追加 |

::: warn Teleport 之后样式与祖先都变了
元素脱离了原组件的 DOM 层级，依赖祖先选择器（`.card .dialog`）的样式会失效，scoped 样式也可能匹配不到。弹层组件应该自己带齐样式。
:::

## Transition 与 TransitionGroup

```vue title="列表动画"
<template>
  <button @click="add">添加</button>

  <TransitionGroup name="list" tag="ul">
    <li v-for="item in items" :key="item.id">
      {{ item.text }}
    </li>
  </TransitionGroup>
</template>

<style scoped>
.list-enter-active,
.list-leave-active {
  transition: all 0.3s ease;
}

.list-enter-from,
.list-leave-to {
  opacity: 0;
  transform: translateX(20px);
}

/* 让离开的元素脱离文档流，避免跳动 */
.list-leave-active {
  position: absolute;
}
</style>
```

```vue title="过渡的六个类名"
<template>
  <Transition name="fade" mode="out-in" appear>
    <p v-if="show" :key="tab">内容</p>
  </Transition>
</template>

<!-- v-enter-from → v-enter-to → 移除 -->
<!-- v-leave-from → v-leave-to → 移除 -->
```

| 属性 | 作用 |
| --- | --- |
| `name` | 类名前缀 |
| `mode="out-in"` | 先离场再进场，避免重叠 |
| `appear` | 初次渲染也执行 |
| `duration` | 显式指定时长 |
| `css="false"` | 关闭 CSS，用 JS 钩子自己控制 |

## defineExpose 与模板 ref

```vue title="父组件调子组件方法"
// 子组件 Form.vue
<script setup>
import { ref } from "vue";

const name = ref("");

function validate() {
  return name.value.length > 0;
}

defineExpose({ validate, reset: () => (name.value = "") });
</script>

<template>
  <input v-model="name" />
</template>

// 父组件
<script setup>
import { ref } from "vue";
import Form from "./Form.vue";

const formRef = ref(null);

async function submit() {
  if (formRef.value.validate()) {
    console.log("通过");
  }
}
</script>

<template>
  <Form ref="formRef" />
  <button @click="submit">提交</button>
</template>
```

::: warn `<script setup>` 默认全封闭
不写 `defineExpose` 时，父组件拿到的子组件实例上什么都没有。这是有意的封装——暴露什么由子组件决定，别为了方便在父组件里乱改子组件内部状态。
:::

## 多组件双向绑定进阶

```vue title="多个 v-model"
// 子组件 SearchForm.vue
<script setup>
const keyword = defineModel("keyword", { type: String });
const page = defineModel("page", { type: Number, default: 1 });
</script>

<template>
  <input v-model="keyword" />
  <button @click="page--">上一页</button>
  <button @click="page++">下一页</button>
</template>

// 父组件
<SearchForm v-model:keyword="kw" v-model:page="pg" />
```

::: tip defineModel 是 Vue 3.4 起稳定的语法糖
早期要写 `props.modelValue` + `emit('update:modelValue')` 两段代码，现在 `defineModel()` 一行就能拿到可读可写的 ref，多个 `v-model` 参数也不再啰嗦。
:::

## 小结

- `setup` 执行时还没有 DOM，`onMounted` 才是能碰 DOM 的第一个时机。
- 数据变化后 DOM 是异步更新的，要立刻读到新 DOM 就 `await nextTick()`。
- 挂载顺序是先子后父，依赖顺序的初始化要放在父组件的 `onMounted`。
- 定时器、监听器、WebSocket、进行中的请求都必须在 `onUnmounted` 里清理。
- KeepAlive 缓存的组件只触发 `onActivated`/`onDeactivated`，不会触发 `onMounted`。
- Teleport 解决弹层被祖先裁剪的问题，但元素脱离层级后样式与祖先选择器都失效。
- `Transition` 用六个类名控制入场离场，`TransitionGroup` 处理列表动画。
- `<script setup>` 默认不暴露任何东西，要父组件调用方法必须 `defineExpose`。
