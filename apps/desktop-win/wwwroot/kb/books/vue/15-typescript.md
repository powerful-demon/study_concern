`<script setup>` 写 TypeScript 的体验比 Options API 好很多，但有几个固定套路必须掌握：props 怎么写、emit 怎么带类型、ref 存 DOM 怎么写、组件类型怎么引用。这一章把这些全部理清。

## 语言配置

```bash title="创建时选 TypeScript"
npm create vue@latest my-app
# 或给已有项目加
npm i -D typescript vue-tsc
```

```json title="tsconfig.app.json"
{
  "compilerOptions": {
    "target": "ES2022",
    "module": "ESNext",
    "moduleResolution": "bundler",
    "strict": true,
    "jsx": "preserve",
    "verbatimModuleSyntax": true,
    "types": ["vite/client"],
    "paths": { "@/*": ["./src/*"] }
  },
  "include": ["src/**/*.ts", "src/**/*.d.ts", "src/**/*.vue"]
}
```

```json title="package.json"
{
  "scripts": {
    "type-check": "vue-tsc --build --force"
  }
}
```

::: warn `tsc` 查不了 .vue
原生的 `tsc` 不认识单文件组件，模板里的类型错误完全查不出来。用 `vue-tsc`，它内置了 SFC 解析与模板类型推断。
:::

## 基础标注

```vue title="ref 与 computed 的类型"
<script setup lang="ts">
import { computed, ref } from "vue";

const count = ref(0);                 // Ref<number>
const name = ref("");                 // Ref<string>
const list = ref<string[]>([]);       // 空数组要显式标注
const selected = ref<User | null>(null);

interface User {
  id: number;
  name: string;
}

const total = computed(() => count.value * 2);   // ComputedRef<number>
</script>
```

::: tip ref 的类型推断
`ref(0)` 推断为 `Ref<number>`，但 `ref(null)` 是 `Ref<null>`，赋值别的类型会报错。要允许换类型就写 `ref<User | null>(null)`。空数组 `ref([])` 同理。
:::

## props 与默认值

```vue title="类型声明写法（推荐）"
<script setup lang="ts">
interface Props {
  title: string;
  count?: number;
  tags?: string[];
  status: "idle" | "loading" | "done";
}

const props = withDefaults(defineProps<Props>(), {
  count: 0,
  tags: () => [],
});
</script>
```

```vue title="运行时校验写法（需要校验规则时）"
<script setup lang="ts">
const props = defineProps({
  title: { type: String, required: true },
  count: { type: Number, default: 0 },
  status: {
    type: String as () => "idle" | "done",
    default: "idle",
  },
});
</script>
```

| 写法 | 优点 | 适合 |
| --- | --- | --- |
| `defineProps<Props>()` | 简洁、类型推导完整 | 大部分场景 |
| `withDefaults` | 给可选 props 补默认值 | 需要默认值 |
| 运行时对象写法 | 能做类型校验与必填检查 | 需要运行时保护 |
| 两者混用 | 少见，容易不一致 | 不建议 |

::: danger 数组与对象的默认值要用工厂函数
`withDefaults` 里写 `tags: () => []` 而不是 `tags: []`。直接写对象字面量会让所有实例共享同一个引用，改一个影响全部——这和 Vue 2 的 `data` 必须返回函数是同一个道理。
:::

## emit 类型

```vue title="三种写法"
<script setup lang="ts">
// 1. 类型声明（推荐）
const emit = defineEmits<{
  change: [id: number];
  update: [value: string];
  close: [];
}>();

emit("change", 1);
// emit("change", "1");   // 类型错误

// 2. 命名元组以外的旧写法
const emit2 = defineEmits<{
  (e: "change", id: number): void;
}>();

// 3. v-model 的类型
const model = defineModel<string>({ required: true });
</script>
```

## 模板 ref 与组件实例

```vue title="DOM 与子组件的类型"
<script setup lang="ts">
import { ref, onMounted } from "vue";
import MyForm from "./MyForm.vue";

const inputEl = ref<HTMLInputElement | null>(null);
const formRef = ref<InstanceType<typeof MyForm> | null>(null);

onMounted(() => {
  inputEl.value?.focus();
  formRef.value?.validate();
});
</script>

<template>
  <input ref="inputEl" />
  <MyForm ref="formRef" />
</template>
```

::: note 用 InstanceType 取组件类型
`InstanceType<typeof MyForm>` 会推断出组件暴露的方法与属性。前提是子组件用了 `defineExpose`，否则只能访问 `$el`、`$props` 这些内置字段。
:::

## 泛型组件

```vue title="列表组件支持任意数据类型"
<script setup lang="ts" generic="T extends { id: number }">
const props = defineProps<{
  items: T[];
  selected?: T;
}>();

const emit = defineEmits<{ pick: [item: T] }>();
</script>

<template>
  <ul>
    <li
      v-for="item in items"
      :key="item.id"
      @click="emit('pick', item)"
    >
      <slot :item="item" />
    </li>
  </ul>
</template>
```

```vue title="使用时自动推断"
<script setup lang="ts">
interface Order { id: number; amount: number }

const orders: Order[] = [{ id: 1, amount: 100 }];

function onPick(order: Order) {
  console.log(order.amount);
}
</script>

<template>
  <MyList :items="orders" @pick="onPick" />
</template>
```

## Pinia 与 Router 的类型

```ts title="stores/cart.ts"
import { defineStore } from "pinia";
import { computed, ref } from "vue";

export interface CartItem {
  id: number;
  price: number;
  qty: number;
}

export const useCartStore = defineStore("cart", () => {
  const items = ref<CartItem[]>([]);

  const total = computed(() =>
    items.value.reduce((s, i) => s + i.price * i.qty, 0)
  );

  function add(item: CartItem) {
    const hit = items.value.find((i) => i.id === item.id);
    if (hit) hit.qty += item.qty;
    else items.value.push(item);
  }

  return { items, total, add };
});
```

```ts title="composables/useParams.ts"
import { computed } from "vue";
import { useRoute } from "vue-router";

export function useOrderId() {
  const route = useRoute();
  return computed(() => Number(route.params.id));
}
```

::: tip 类型可以只写一次
setup 式 store 的返回值就是类型来源，组件里 `const cart = useCartStore()` 直接得到完整类型，不需要额外定义一份接口。选项式 store 才需要显式标注。
:::

## composable 的类型设计

```ts title="composables/useRequest.ts"
import { ref } from "vue";

export function useRequest<T>(fn: () => Promise<T>) {
  const data = ref<T | null>(null);
  const error = ref<Error | null>(null);
  const loading = ref(false);

  async function run() {
    loading.value = true;
    error.value = null;
    try {
      data.value = await fn();
    } catch (e) {
      error.value = e instanceof Error ? e : new Error(String(e));
    } finally {
      loading.value = false;
    }
  }

  return { data, error, loading, run };
}
```

```js title="使用时自动得到类型"
const { data, error } = useRequest(fetchUser);
// data: Ref<User | null>
```

## 声明文件

```ts title="src/types/global.d.ts"
// 静态资源
declare module "*.vue" {
  import type { DefineComponent } from "vue";
  const component: DefineComponent<object, object, unknown>;
  export default component;
}

// 自定义指令
declare module "vue" {
  interface ComponentCustomProperties {
    $formatDate: (value: Date) => string;
  }
}
```

```ts title="环境变量与导入元信息"
interface ImportMetaEnv {
  readonly VITE_API_BASE: string;
}

declare module "*.svg?raw" {
  const content: string;
  export default content;
}
```

::: warn 有 vue-tsc 时不需要手写 *.vue 声明
现代模板（`@vue/language-tools`）已经能直接解析 `.vue`，手写 `declare module "*.vue"` 反而会覆盖真实类型，让模板里的 props 变成 `any`。只在老版本工具链里才需要它。
:::

## 常见类型坑

```vue title="模板中常见报错与修法"
<script setup lang="ts">
import { ref } from "vue";

interface Row { id: number; name?: string }

const rows = ref<Row[]>([]);
const current = ref<Row | null>(null);

// 1. 可选属性访问
rows.value[0]?.name?.toUpperCase();

// 2. 数组下标可能越界
const first = rows.value[0];   // 开了 noUncheckedIndexedAccess 时
                               // 类型是 Row | undefined

// 3. 事件对象的类型
function onInput(e: Event) {
  const target = e.target as HTMLInputElement;
  console.log(target.value);
}
</script>
```

| 报错信息 | 原因 | 修法 |
| --- | --- | --- |
| `Object is possibly 'null'` | ref 初始为 null | 判空或改初始值 |
| `Type 'string' is not assignable to...` | 联合类型写错 | 用字面量联合 |
| `Property does not exist on type` | 没导出/没声明 | `defineExpose` 或补类型 |
| `Cannot find module '@/x'` | 路径别名未配 | 两处同时配 |

## 小结

- `.vue` 文件的类型检查必须用 `vue-tsc`，`tsc` 不解析单文件组件。
- `ref(null)` 和 `ref([])` 要显式标注类型，否则推断过窄。
- props 优先用 `defineProps<Props>()`，需要默认值配 `withDefaults`，数组对象默认值要用工厂函数。
- emit 用命名元组写法，参数类型与数量都会检查。
- 模板 ref 的 DOM 用 `HTMLInputElement | null`，子组件用 `InstanceType<typeof Child>`。
- `generic="T"` 可以让组件成为泛型组件，使用时自动推断元素类型。
- setup 式 Pinia store 自带完整类型，不必再定义一份接口。
- 现代工具链不需要手写 `declare module "*.vue"`，写了反而会削弱类型。
