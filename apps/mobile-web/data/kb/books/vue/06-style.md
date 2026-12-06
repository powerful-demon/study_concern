组件样式看起来是小事，直到你发现改一个类的颜色影响了三个页面、或者第三方组件的弹层挂到了 `body` 上导致 scoped 样式失效。这一章讲清楚隔离机制、穿透方式与工程组织。

## scoped 是怎么实现的

给组件加 `scoped` 后，Vue 会给这个组件渲染出的每个元素加上一个唯一属性（`data-v-xxxxxx`），并把样式选择器改写成带该属性的形式。

```vue title="Button.vue"
<template>
  <button class="btn">点我</button>
</template>

<style scoped>
.btn { color: #42b883; }
</style>

<!-- 编译后大致等价于 -->
<!-- <button class="btn" data-v-7ba5bd90>点我</button> -->
<!-- .btn[data-v-7ba5bd90] { color: #42b883; } -->
```

| 写法 | 隔离效果 |
| --- | --- |
| 无 `scoped` | 全局生效 |
| `scoped` | 只作用于当前组件渲染的元素 |
| `module` | 生成唯一类名，通过 `$style` 访问 |
| 全局 CSS 文件 | 全局生效，靠命名约定避免冲突 |

::: note scoped 有三个作用不到的地方
一，**子组件的根元素**会同时受父组件 scoped 样式影响（这是故意的，方便父组件控制布局）。二，**插槽内容**来自父组件，用的是父组件的作用域。三，**Teleport 到 body 的元素**仍带自身作用域属性，但父组件选择器可能匹配不到。
:::

## 深度选择器

子组件内部的元素拿不到父组件的 `data-v`，普通 scoped 选择器写不进去，需要用 `:deep()`。

```vue title="父组件改子组件内部样式"
<template>
  <el-input class="search" />
</template>

<style scoped>
/* 作用于 el-input 根元素 */
.search { width: 240px; }

/* 穿透到子组件内部 */
.search :deep(.el-input__inner) {
  border-radius: 8px;
}

/* 也可以写成 */
:deep(.el-input__inner) {
  font-size: 14px;
}
</style>
```

| 写法 | 作用 |
| --- | --- |
| `:deep(sel)` | 选择器里的后代元素 |
| `:slotted(sel)` | 插槽内容 |
| `:global(sel)` | 不做任何改写，全局生效 |

::: warn 穿透是最后的办法
`:deep()` 越多，组件与组件库的内部实现耦合越紧。优先看组件库是否提供了 CSS 变量或 `popper-class` 之类的接口，能用变量改就不要穿透。
:::

## 弹层样式失效怎么办

组件库的弹层（下拉、日期选择器、对话框）默认挂到 `body` 上，脱离组件的作用域，scoped 样式必然失效。

```vue title="三种解决办法"
<template>
  <!-- 1. 给弹层加自定义类名，把样式写到全局 -->
  <el-select popper-class="my-select-popper" />

  <!-- 2. 用 teleport 目标，让弹层挂在组件附近 -->
  <el-dialog append-to-body={false} />

  <!-- 3. 覆写组件库的 CSS 变量 -->
  <el-button class="brand-btn" />
</template>

<style>
/* 全局作用域，注意命名前缀防止冲突 */
.my-select-popper .el-select-dropdown__item {
  font-size: 14px;
}
</style>

<style scoped>
.brand-btn {
  --el-color-primary: #42b883;
}
</style>
```

::: tip CSS 变量是现代组件库的首选改法
Element Plus、Naive UI 都用 CSS 变量暴露主题色、圆角、间距。改变量比覆写选择器稳定，升级组件库时不容易坏。
:::

## CSS Modules

不想依赖 `data-v` 属性、又想拿到真正唯一的类名时用 CSS Modules。

```vue title="CSS Modules"
<template>
  <p :class="$style.title">标题</p>
</template>

<style module>
.title {
  font-size: 18px;
  font-weight: 600;
}
</style>
```

```vue title="自定义注入名"
<template>
  <p :class="styles.title">标题</p>
</template>

<style module="styles">
.title { color: red; }
</style>
```

| 方案 | 优点 | 代价 |
| --- | --- | --- |
| `scoped` | 写法最自然，模板里直接写类名 | 依赖属性选择器，穿透要靠 `:deep` |
| `module` | 类名彻底唯一，可被 JS 读取 | 模板里要写 `$style.xxx` |
| 原子化 CSS（Tailwind） | 不用起类名，体积可控 | 模板变长，需要团队共识 |

## 在 CSS 里读组件状态

`v-bind()` 可以把 JS 变量接到样式中，免去用行内 style 手动拼字符串。

```vue title="动态主题色"
<script setup>
import { ref } from "vue";

const color = ref("#42b883");
const size = ref(16);
</script>

<template>
  <input v-model="color" type="color" />
  <p class="tip">拖动改变颜色</p>
</template>

<style scoped>
.tip {
  color: v-bind(color);
  font-size: v-bind("size + 'px'");
}
</style>
```

::: note v-bind 在 CSS 中的实现
编译时会把 `v-bind()` 换成组件根元素上的一个 CSS 变量（如 `--7ba5bd90-color`），样式里写 `var(--7ba5bd90-color)`。代价是只在当前组件生效，且变量名带哈希不易调试。
:::

## 样式组织

```text title="推荐的组织方式"
src/assets/
├── base.css          # reset、字体、全局变量
├── tokens.css        # 设计变量（颜色、间距、圆角）
├── utilities.css     # 少量工具类
└── components.css    # 第三方覆盖（加前缀）

src/components/**/*.vue   # 组件自己的 scoped 样式
```

```css title="tokens.css"
:root {
  --brand: #42b883;
  --text: #18181b;
  --muted: #6b7280;
  --radius: 8px;
  --space: 4px;
}

[data-theme="dark"] {
  --text: #f4f4f5;
  --muted: #a1a1aa;
}
```

::: tip 设计变量比 SCSS 变量更适合主题切换
SCSS 变量在编译期就被替换掉了，换主题需要重新编译；CSS 自定义属性是运行时的，切换主题只要改一个属性值。
:::

## Tailwind 集成

```bash title="安装"
npm i -D tailwindcss @tailwindcss/vite
```

```js title="vite.config.js"
import tailwindcss from "@tailwindcss/vite";

export default {
  plugins: [tailwindcss()],
};
```

```css title="src/assets/main.css"
@import "tailwindcss";

@theme {
  --color-brand: #42b883;
  --radius-card: 12px;
}
```

```vue title="使用"
<template>
  <button class="rounded-card bg-brand px-4 py-2 text-white">
    提交
  </button>
</template>
```

::: warn Tailwind 与 scoped 的配合
Tailwind 类写在 `class` 上，scoped 不影响它；但如果要用 `@apply` 写进 `<style scoped>`，需要保证样式块里能访问到 Tailwind（在 Vue SFC 里用 `@reference "../assets/main.css"`）。团队里最好统一选一种：要么全用工具类，要么全写 scoped。
:::

## 资源引用

```vue title="图片与静态资源"
<script setup>
import logo from "@/assets/logo.svg";
</script>

<template>
  <!-- 打包处理，带哈希 -->
  <img :src="logo" alt="logo" />

  <!-- public 目录，原样拷贝 -->
  <img src="/favicon.svg" alt="icon" />

  <!-- 动态路径：用 new URL -->
  <img :src="new URL(`../assets/${name}.png`, import.meta.url).href" />
</template>
```

::: danger 动态拼接的路径打包器看不见
`<img :src="'./assets/' + name + '.png'">` 里的字符串是运行时决定的，打包器无法收集，生产环境会 404。用 `import.meta.glob` 或 `new URL(..., import.meta.url)` 让静态分析能看见。
:::

## 小结

- `scoped` 会给元素加 `data-v-*` 属性并改写选择器，只隔离当前组件渲染的元素。
- 子组件根元素、插槽内容、挂到 body 的弹层这三处需要特别处理。
- `:deep()` 能穿透子组件，但耦合很紧，优先用组件库的 CSS 变量。
- 弹层样式失效的根本原因是元素被挂到了 `body`，用 `popper-class` 或全局样式解决。
- CSS Modules 提供真正唯一的类名，代价是模板里要写 `$style.xxx`。
- `v-bind()` 能把响应式变量接进样式，实现动态主题。
- 主题切换用 CSS 自定义属性，不要用编译器变量。
- 动态图片路径要用 `import`、`new URL` 或 `import.meta.glob`，拼接字符串打包器看不见。
