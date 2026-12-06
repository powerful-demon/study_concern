组件测试经常被跳过，理由是「UI 改得快」。但真正容易坏的不是样式，而是「点了按钮请求有没有发出去」「props 传错时有没有提示」「卸载后还会不会更新状态」——这些恰恰是最适合测试的部分。

## 先搭起来

```bash title="安装"
npm i -D vitest @vue/test-utils jsdom
```

```js title="vitest.config.js"
import { fileURLToPath } from "node:url";
import { defineConfig } from "vitest/config";
import vue from "@vitejs/plugin-vue";

export default defineConfig({
  plugins: [vue()],
  resolve: {
    alias: { "@": fileURLToPath(new URL("./src", import.meta.url)) },
  },
  test: {
    environment: "jsdom",
    globals: true,
    include: ["src/**/*.spec.js", "tests/**/*.spec.js"],
    setupFiles: ["./tests/setup.js"],
  },
});
```

```js title="tests/setup.js"
// 全局清理，避免用例互相污染
import { afterEach } from "vitest";

afterEach(() => {
  document.body.innerHTML = "";
});
```

| 工具 | 职责 |
| --- | --- |
| Vitest | 测试运行器，与 Vite 共用配置 |
| `@vue/test-utils` | `mount` / `shallowMount`、查找元素、触发事件 |
| `jsdom` / `happy-dom` | 提供 DOM 环境 |
| `@testing-library/vue` | 更贴近用户视角的查询方式（可选） |

::: tip 单元测试不一定要 DOM 环境
测 composable、工具函数、store 时把 `environment` 设为 `node`，会快很多。只给组件测试文件配 jsdom。
:::

## 第一个组件测试

```vue title="src/components/Counter.vue"
<script setup>
import { ref } from "vue";

const props = defineProps({
  initial: { type: Number, default: 0 },
  step: { type: Number, default: 1 },
});

const count = ref(props.initial);
</script>

<template>
  <div>
    <p data-test="count">{{ count }}</p>
    <button data-test="inc" @click="count += step">+{{ step }}</button>
  </div>
</template>
```

```js title="src/components/Counter.spec.js"
import { describe, expect, it } from "vitest";
import { mount } from "@vue/test-utils";
import Counter from "./Counter.vue";

describe("Counter", () => {
  it("默认从 0 开始", () => {
    const wrapper = mount(Counter);
    expect(wrapper.get('[data-test="count"]').text()).toBe("0");
  });

  it("每次点击增加 step", async () => {
    const wrapper = mount(Counter, { props: { initial: 5, step: 2 } });
    await wrapper.get('[data-test="inc"]').trigger("click");
    expect(wrapper.get('[data-test="count"]').text()).toBe("7");
  });
});
```

::: warn 触发事件后必须 await
`trigger("click")` 返回 Promise，因为它会等待 Vue 的异步更新队列。漏掉 `await`，断言时 DOM 还是旧的，测试忽而通过忽而失败。
:::

## 断言 props 与事件

```js title="子组件"
// src/components/SearchBox.vue
<script setup>
import { ref } from "vue";

const emit = defineEmits(["search"]);
const keyword = ref("");

function submit() {
  if (!keyword.value.trim()) return;
  emit("search", keyword.value.trim());
}
</script>

<template>
  <input v-model="keyword" data-test="input" />
  <button data-test="submit" @click="submit">搜索</button>
</template>
```

```js title="测试事件与载荷"
import { mount } from "@vue/test-utils";
import SearchBox from "./SearchBox.vue";

it("非空才派发 search", async () => {
  const wrapper = mount(SearchBox);
  const input = wrapper.get('[data-test="input"]');

  await input.setValue("  vue  ");
  await wrapper.get('[data-test="submit"]').trigger("click");

  const events = wrapper.emitted("search");
  expect(events).toHaveLength(1);
  expect(events[0]).toEqual(["vue"]);
});

it("空字符串不派发", async () => {
  const wrapper = mount(SearchBox);
  await wrapper.get('[data-test="submit"]').trigger("click");
  expect(wrapper.emitted("search")).toBeUndefined();
});
```

| API | 用途 |
| --- | --- |
| `wrapper.get(sel)` | 取第一个匹配元素，找不到就失败 |
| `wrapper.findAll(sel)` | 取所有匹配 |
| `wrapper.emitted(event)` | 已派发的事件与载荷 |
| `setValue` | 设置表单值并触发 `input` |
| `setProps` | 更新 props，验证响应 |
| `wrapper.findComponent(C)` | 查找子组件实例 |
| `trigger("click")` | 派发事件 |

::: note `data-test` 属性是稳定选择器
用类名查元素，样式一改测试就红；用文本查，文案一改测试就红。给关键交互元素加 `data-test`，测试与实现解耦，成本最低。
:::

## 桩与 mock

```js title="shallowMount：子组件替换成空壳"
import { shallowMount } from "@vue/test-utils";
import Page from "./Page.vue";

it("只渲染自己，不渲染子组件", () => {
  const wrapper = shallowMount(Page);
  expect(wrapper.find("heavy-chart").exists()).toBe(false);
});
```

```js title="stubs 精细控制"
import { mount } from "@vue/test-utils";

const wrapper = mount(Form, {
  global: {
    stubs: {
      RouterLink: true,
      FancyInput: { template: "<input />" },
    },
  },
});
```

```js title="替换模块（接口）"
import { vi } from "vitest";

vi.mock("@/api/user", () => ({
  fetchUser: vi.fn(async () => ({ id: 1, name: "ann" })),
}));

import { fetchUser } from "@/api/user";
import UserCard from "./UserCard.vue";

it("渲染接口返回的名字", async () => {
  const wrapper = mount(UserCard);
  await flushPromises();
  expect(wrapper.text()).toContain("ann");
  expect(fetchUser).toHaveBeenCalledTimes(1);
});
```

## 带 Pinia 与路由的测试

```js title="注入 Pinia"
import { createPinia, setActivePinia } from "pinia";
import { mount } from "@vue/test-utils";
import Cart from "./Cart.vue";
import { useCartStore } from "@/stores/cart";

it("显示购物车总数", () => {
  const pinia = createPinia();
  setActivePinia(pinia);

  const cart = useCartStore();
  cart.items = [{ id: 1, price: 10, qty: 2 }];

  const wrapper = mount(Cart, { global: { plugins: [pinia] } });
  expect(wrapper.text()).toContain("20");
});
```

```js title="注入测试路由"
import { createRouter, createMemoryHistory } from "vue-router";

const router = createRouter({
  history: createMemoryHistory(),
  routes: [{ path: "/", component: { template: "<div />" } }],
});

const wrapper = mount(App, { global: { plugins: [router] } });
await router.isReady();
```

::: danger 不要用真实网络
测试里任何未 mock 的 `fetch` / `axios` 都会真的发请求，导致慢、不稳定、偶发失败。在 `tests/setup.js` 里全局 mock 掉 HTTP 客户端，或者用 MSW 统一拦截。
:::

## 异步与定时器

```js title="等待所有微任务"
import { flushPromises } from "@vue/test-utils";

it("加载完成后显示数据", async () => {
  const wrapper = mount(List);
  expect(wrapper.text()).toContain("加载中");

  await flushPromises();

  expect(wrapper.text()).toContain("共 3 条");
});
```

```js title="伪造定时器"
import { vi } from "vitest";
import { mount } from "@vue/test-utils";

it("三秒后隐藏提示", async () => {
  vi.useFakeTimers();
  const wrapper = mount(Toast, { props: { text: "保存成功" } });

  await vi.advanceTimersByTimeAsync(3000);

  expect(wrapper.find(".toast").exists()).toBe(false);
  vi.useRealTimers();
});
```

## 端到端测试

```js title="tests/e2e/login.spec.js"
import { test, expect } from "@playwright/test";

test("登录后进入工作台", async ({ page }) => {
  await page.goto("/login");
  await page.getByLabel("邮箱").fill("ann@example.com");
  await page.getByLabel("密码").fill("secret123");
  await page.getByRole("button", { name: "登录" }).click();

  await expect(page).toHaveURL("/workspace");
  await expect(
    page.getByRole("heading", { name: "工作台" })
  ).toBeVisible();
});
```

| 测试层级 | 覆盖什么 | 数量建议 |
| --- | --- | --- |
| 纯函数 / composable | 业务计算、状态逻辑 | 最多 |
| 组件 | 交互、事件、条件渲染 | 适中 |
| 端到端 | 登录、下单等关键链路 | 少而精 |

::: tip 端到端只测「用户真的会走的路」
每个端到端用例都要起浏览器、跑真实流程，成本最高。只覆盖付费、注册、核心操作这类不能坏的路径，其余交给组件测试。
:::

## 覆盖率与策略

```bash title="覆盖率"
npm i -D @vitest/coverage-v8
npx vitest run --coverage
```

值得优先写测试的地方：

1. **composable**：`usePagination`、`useForm`、`useRequest` 这类纯逻辑，收益最高。
2. **store**：购物车计算、权限判断。
3. **边界与错误**：空列表、加载失败、无权限。
4. **关键交互**：提交、取消、二次确认。

::: warn 覆盖率不是目标
组件测试写到 60–70% 通常就够；继续冲高多半是在测「模板里的某个 div 存不存在」，收益很低。真正该测的是分支逻辑与错误路径。
:::

## 小结

- Vitest + `@vue/test-utils` 是 Vue 3 的标准组合，配置与 Vite 共用。
- `trigger` 与 `setValue` 之后必须 `await`，否则断言的是旧 DOM。
- 用 `data-test` 属性做选择器，避免与样式和文案耦合。
- `wrapper.emitted()` 能拿到事件载荷，是验证组件契约最直接的方式。
- 测带 Pinia 的组件要传 `createPinia()`，测带路由的组件要传测试路由并 `await router.isReady()`。
- 任何真实网络请求都要 mock，否则测试会变慢且不稳定。
- 异步用它 `flushPromises`，定时器用假定时器把时间快进。
- 端到端只覆盖关键链路，纯逻辑与分支用单元测试覆盖。
