一个列表页面上线后，运营调整了数据顺序：原来的第一项被拖到末尾。列表本身是对的，但每行输入框里填的内容错位了一行，勾选状态也跟着串了。排查下来，`v-for` 没有写 `key`，或者写成了 `:key="index"`。

模板语法看起来是「写 HTML 加一点语法糖」，实际上每一处都在和编译器、渲染器打交道：表达式在怎样的作用域里求值、`v-if` 与 `v-for` 的优先级、`key` 决定复用还是移动、事件修饰符的先后顺序。这些细节决定了页面是「能跑」还是「稳定」。

## 插值与表达式边界

```vue title="Interpolation.vue"
<template>
  <!-- 表达式：能取属性、调方法、做三元判断 -->
  <p>{{ user.name.toUpperCase() }}</p>
  <p>{{ list.length > 0 ? '有数据' : '空列表' }}</p>
  <p>{{ format(price) }}</p>
  <!-- 语句、全局对象都不行 -->
  <p>{{ if (ok) { return 1 } }}</p>
  <p>{{ window.location.href }}</p>
</template>

<script setup>
import { ref } from 'vue'

const user = ref({ name: 'ann' })
const list = ref([])
const price = ref(99)
const ok = ref(true)
const format = v => `¥${v.toFixed(2)}`
</script>
```

模板表达式运行在受限作用域里：只有组件实例上能访问到的属性、少量全局白名单（`Math`、`Date`、`JSON`）以及 `$` 开头的内置属性；`window`、`document` 都不能直接用，需要在 `<script setup>` 里包一层函数或计算属性。

| 写法 | 是否允许 | 说明 |
| --- | --- | --- |
| `{{ a + b }}` | 允许 | 单个表达式 |
| `{{ a ? 'x' : 'y' }}` | 允许 | 三元表达式 |
| `{{ fn() }}` | 允许 | 调用组件内的方法 |
| `{{ let x = 1 }}` | 不允许 | 这是语句，不是表达式 |
| `{{ window.alert(1) }}` | 不允许 | 全局对象不在白名单 |

## v-bind 与 class/style

```vue title="Bind.vue"
<template>
  <img :src="cover" :alt="title" />
  <button :disabled="loading">提交</button>
  <input v-bind="{ id: 'name', placeholder: '姓名', required }" />
  <div :[attrName]="attrValue">动态属性</div>
</template>

<script setup>
import { ref } from 'vue'

const cover = ref('/a.png')
const title = ref('封面')
const loading = ref(false)
const attrName = ref('title')
const attrValue = ref('提示')
</script>
```

布尔属性在值为 `null` 或 `undefined` 时会被移除，所以 `:disabled="false"` 不会写出 `disabled="false"`；动态参数不能含空格和引号；`v-bind="obj"` 里值为 `undefined` 的键会被跳过。`class` 与 `style` 做了特殊处理：值可以是字符串、对象或数组，多个同类绑定会合并而不是覆盖，对象语法里键名带连字符必须加引号，例如 `'is-large'`。

```vue title="ClassBind.vue"
<template>
  <p :class="['base', isActive && 'active', { error }]">拼接</p>
  <p :class="{ active: isActive, 'is-large': size === 'lg' }">对象</p>
  <p :style="{ color: textColor, fontSize: sizeValue }">对象</p>
  <p :style="[baseStyle, { marginTop: '8px' }]">数组</p>
</template>

<script setup>
import { ref } from 'vue'

const isActive = ref(true)
const error = ref(false)
const size = ref('lg')
const sizeValue = ref('16px')
const textColor = ref('#2f6f4f')
const baseStyle = { fontWeight: 600 }
</script>
```

## v-if、v-show 与 v-for

`v-if` 是真正的分支：条件为假时元素不渲染，DOM 里没有它，组件会创建与销毁。`v-show` 始终渲染，只切换 `display`。

| 对比 | `v-if` | `v-show` |
| --- | --- | --- |
| 初始成本 | 为假时几乎为零 | 无论真假都渲染 |
| 切换成本 | 销毁或重建整棵子树 | 只改 `display` |
| 适合 | 低频切换、大块内容 | 高频切换、简单结构 |

按「切换频率」和「子树大小」两个维度判断：很少切换、内容很重（图表、富文本）用 `v-if`；频繁切换、内容很轻（提示气泡）用 `v-show`。

`v-if` 与 `v-for` 不宜写在同一个元素上。Vue 3 里 `v-if` 的优先级高于 `v-for`，条件表达式在 `v-for` 的作用域之外求值，访问不到迭代项，轻则报错，重则漏渲染。

```vue title="UserList.vue"
<template>
  <!-- 错误：v-if 拿不到 user -->
  <li v-for="user in users" v-if="user.active" :key="user.id">
    {{ user.name }}
  </li>
  <!-- 正确一：外层 template 承担条件 -->
  <template v-for="user in users" :key="user.id">
    <li v-if="user.active">{{ user.name }}</li>
  </template>
  <!-- 正确二：数据先过滤，模板只负责渲染 -->
  <li v-for="user in activeUsers" :key="user.id">{{ user.name }}</li>
</template>

<script setup>
import { computed, ref } from 'vue'

const users = ref([
  { id: 1, name: 'ann', active: true },
  { id: 2, name: 'bob', active: false },
])
const activeUsers = computed(() => users.value.filter(u => u.active))
</script>
```

::: danger v-else-if 必须紧挨着 v-if
`v-if`、`v-else-if`、`v-else` 之间不允许插入其他元素或注释，隔了一层 `div` 就会断开分支链，多余分支被当成独立渲染。
:::

### key 的作用与索引作 key 的风险

带 `key` 的列表在 diff 时能按 `key` 对上就复用并移动节点，对不上就创建新节点；没有 `key` 时退化为「就地复用」：按位置逐项补丁，位置相同就复用同一个 DOM 与组件实例。

```vue title="KeyDemo.vue"
<template>
  <!-- 风险写法：删除中间项后，后面的输入框会串位 -->
  <TodoItem v-for="(item, index) in list" :key="index" :item="item" />
  <!-- 正确写法：key 与该行数据一一对应 -->
  <TodoItem v-for="item in list" :key="item.id" :item="item" />
</template>

<script setup>
import { ref } from 'vue'
import TodoItem from './TodoItem.vue'

const list = ref([{ id: 'a', text: '响应式' }, { id: 'b', text: '模板' }])
</script>
```

用索引作 `key`，索引会随插入、删除整体变化。删掉第 0 项后，原第 1 项拿到新索引 0，渲染器认为「key 相同」，复用第 0 项的 DOM 与组件实例，只换 props。纯展示行看不出问题，一旦行内有未受控输入框、动画或展开折叠，就会串位。稳定唯一的业务 id 才是合适的 `key`。

## v-on：事件与修饰符

```vue title="Events.vue"
<template>
  <form @submit.prevent="save">
    <!-- .self 只在自身触发时执行 -->
    <div @click.self="closePanel">
      <button type="button" @click.stop="pick">选择</button>
    </div>
    <!-- 只触发一次；.passive 适合滚动等高频事件 -->
    <button type="button" @click.once="trackOnce">只上报一次</button>
    <div @scroll.passive="onScroll">可滚动区域</div>
    <input @keyup.enter="search" @keyup.esc="clear" />
    <input @keyup.ctrl.exact="saveDraft" />
    <button type="button" @[eventName]="handle">动态事件</button>
  </form>
</template>

<script setup>
import { ref } from 'vue'

const eventName = ref('click')
function save() {}
function closePanel() {}
function pick() {}
function trackOnce() {}
function onScroll() {}
function search() {}
function clear() {}
function saveDraft() {}
function handle() {}
</script>
```

修饰符可以串联且顺序有意义：`.self.stop` 只在自身触发时阻止冒泡，`.stop.self` 则无论谁触发都先阻止冒泡、再判断是否自身；`.passive` 与 `.prevent` 不能同时使用，浏览器会警告。

| 修饰符 | 作用 | 典型场景 |
| --- | --- | --- |
| `.stop` | 调用 `stopPropagation` | 卡片内的按钮 |
| `.prevent` | 调用 `preventDefault` | 表单提交、链接跳转 |
| `.once` | 只触发一次 | 埋点上报、首次引导 |
| `.self` | 仅事件源为元素自身 | 遮罩层关闭弹窗 |
| `.passive` | 声明不会阻止默认行为 | 滚动、触摸事件 |
| `.exact` | 组合键精确匹配 | `Ctrl+S` 保存 |

按键修饰符按 `event.key` 匹配，常见的有 `.enter`、`.tab`、`.up` 等。

中文输入法下不要用 `.keyup` 判断字符输入，拼音过程也会触发。

系统修饰键 `.ctrl`、`.shift`、`.alt`、`.meta` 搭配 `.exact`，
可以区分「只按了 Ctrl+S」与「还按着 Shift」。

## v-model 与表单

`v-model` 是语法糖：在输入框上展开为 `:value` 加 `@input`，在复选框上是 `:checked` 加 `@change`，在 `select` 上是 `:value` 加 `@change`。

```vue title="ProfileForm.vue"
<template>
  <!-- .lazy 改为 change 时同步；.trim 去首尾空格 -->
  <input v-model.lazy.trim="email" />
  <!-- .number 自动转数字 -->
  <input v-model.number="age" type="number" />
  <!-- 复选框：多选绑定数组 -->
  <input v-model="roles" type="checkbox" value="admin" />
  <input v-model="roles" type="checkbox" value="editor" />
  <input v-model="plan" type="radio" value="pro" />
  <select v-model="city">
    <option value="bj">北京</option>
    <option value="sh">上海</option>
  </select>
</template>

<script setup>
import { ref } from 'vue'

const email = ref('')
const age = ref(18)
const roles = ref(['editor'])
const plan = ref('free')
const city = ref('bj')
</script>
```

`.number` 只把能转成数字的字符串转成数字，空字符串不会被转成 `0`，输入非数字时原样保留字符串，数值校验仍要自己兜底。`.trim` 在 `change` 或 `blur` 时生效。组件上的 `v-model` 会在第 05 章展开为 `modelValue` 与 `update:modelValue`。

::: note 中文输入法要处理 composition
直接写 `@input` 时，拼音阶段也会触发更新，如果同时在 `watch` 里做远程搜索，会发出大量中间态请求。`v-model` 已经处理了 `compositionstart`/`compositionend`，自己手写监听时要判断 `event.isComposing`。
:::

## v-html、v-text、v-once 与 v-memo

```vue title="UnsafeHtml.vue"
<template>
  <!-- 安全：纯文本，标签会被转义 -->
  <div v-text="comment"></div>
  <!-- 危险：用户评论里的脚本、事件属性都会成为真实 DOM -->
  <div v-html="comment"></div>
  <!-- 只渲染一次，后续变化不再更新 -->
  <footer v-once>构建版本 {{ version }}</footer>
  <Row v-for="row in rows" :key="row.id" v-memo="[row.selected]" />
</template>

<script setup>
import { ref } from 'vue'
import Row from './Row.vue'

const comment = ref('<img src=x onerror="alert(1)">')
const version = ref('3.5.0')
const rows = ref([{ id: 1, selected: false }])
</script>
```

`v-text` 设置纯文本，等价于 `{{ }}` 但会替换整个子内容；`v-html` 把字符串当 HTML 插入，不经过模板编译，也不绑定数据。

::: danger v-html 的 XSS 风险
来自用户输入、富文本编辑器、后端返回的片段都不可信。必须使用 `v-html` 时，先用 DOMPurify 这类库做白名单过滤，并用 CSP 禁用内联脚本。能用 `{{ }}` 或 `v-text` 的地方绝不使用它。
:::

`v-once` 用于真正静态的内容，比如页脚版权、构建版本号。`v-memo` 接收依赖数组，数组里的值都不变时跳过该子树的更新，适合超长列表里每行只依赖少数几个值的场景；它不是默认优化项，滥用反而增加比较成本。

## 自定义指令

```js title="v-focus.js"
// 在局部组件中注册：以 v 开头命名后直接用
const vFocus = {
  // 首次挂载时调用
  mounted(el, binding) {
    el.focus()
    el.dataset.source = binding.value.from
  },
  // 绑定值变化、所在组件更新时调用
  updated(el, binding) {
    if (binding.value !== binding.oldValue) {
      el.style.borderColor = binding.value.ok ? 'green' : 'red'
    }
  },
  // 卸载时清理
  unmounted(el) {
    delete el.dataset.source
  },
  // SSR 时提供渲染属性
  getSSRProps(binding) {
    return { 'data-focus': String(binding.value?.ok ?? false) }
  },
}

export { vFocus }
```

指令钩子与生命周期对应：`created`、`beforeMount`、`mounted`、`beforeUpdate`、`updated`、`beforeUnmount`、`unmounted`；简写时直接传函数，等于只写 `mounted` 与 `updated`。第二个参数 `binding` 包含 `value`（传入值）、`oldValue`、`arg`（`v-dir:arg` 里的 `arg`）、`modifiers`（`.a.b` 组成的对象）与 `instance`；第三个参数 `vnode` 是当前虚拟节点，第四个是上一个，用来对比两次渲染差异。

```vue title="SearchField.vue"
<template>
  <input v-focus="{ from: 'search', ok: valid }" v-model="text" />
</template>

<script setup>
import { ref } from 'vue'
import { vFocus } from './v-focus'

const text = ref('')
const valid = ref(true)
</script>
```

全局指令用 `app.directive('focus', vFocus)` 注册；带参数的写法 `v-dir:color.red="'red'"` 中，`binding.arg` 是 `'color'`，`binding.modifiers` 是 `{ red: true }`。`getSSRProps` 只在服务端渲染时被调用，返回的普通对象作为属性输出到 HTML 字符串上，浏览器端钩子不会在 SSR 中执行。

## 小结

- 插值只接受单个表达式，不能写语句，也访问不到 `window`、`document`，复杂逻辑应移到 `computed` 或方法里。
- `v-bind` 支持对象语法与动态参数，值为 `null`/`undefined` 时不渲染该属性；`:class` 与 `:style` 支持数组和对象，多个绑定会合并。
- `v-if` 有销毁与重建成本、`v-show` 只切 `display`：低频切换与大块内容用 `v-if`，高频轻量切换用 `v-show`。
- `v-if` 与 `v-for` 不要同层使用，用外层 `template` 包住 `v-if`，或用 `computed` 先过滤数据。
- `key` 决定复用还是移动，稳定唯一 id 是首选；索引起 `key` 会在插入删除时导致状态串位。
- 事件修饰符可串联且顺序有意义，`.passive` 不能与 `.prevent` 同用，中文输入场景自己处理 `input` 时注意 `isComposing`。
- `v-model` 是 `:value` 加事件监听的语法糖，`.lazy`、`.number`、`.trim` 各自只解决一小块问题，数值校验仍要自己兜底。
- `v-html` 有 XSS 风险，能用 `{{ }}` 就不用它；`v-once` 与 `v-memo` 是性能工具；自定义指令用钩子操作 DOM，并写好 `unmounted` 清理。
