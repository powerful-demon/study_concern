测试在前端经常被跳过，理由是「界面改得快，测了也白测」。实际情况相反：正是改得快，才更需要测试告诉你哪些行为被改坏了。这一章讲配置、写法、打桩这几件最实用的事。

## 先搭起来

Vitest 与 Vite 共用配置，启动快，是目前新项目的默认选择；Jest 生态最成熟，老项目多。

```bash title="Vitest"
npm i -D vitest @vitest/coverage-v8 jsdom
```

```js title="vitest.config.js"
import { defineConfig } from "vitest/config";

export default defineConfig({
  test: {
    environment: "jsdom",
    globals: true,
    include: ["src/**/*.test.js"],
    coverage: {
      provider: "v8",
      reporter: ["text", "html"],
      exclude: ["**/*.config.js", "src/main.js"],
    },
  },
});
```

```json title="package.json 片段"
{
  "scripts": {
    "test": "vitest",
    "test:run": "vitest run",
    "test:cov": "vitest run --coverage"
  }
}
```

| 对比 | Vitest | Jest |
| --- | --- | --- |
| 与构建工具的关系 | 复用 Vite 配置与转换 | 自带 transformer |
| ESM 支持 | 原生 | 需配置 |
| 速度 | 快 | 中等 |
| 生态 | 正在成熟 | 非常成熟 |

::: tip 测试环境选 jsdom 还是 happy-dom
`jsdom` 兼容性更好、更接近规范；`happy-dom` 快很多但不完整。组件测试用 `jsdom`，纯逻辑测试根本不需要 DOM 环境，去掉 `environment` 会更快。
:::

## 断言

```js title="src/sum.test.js"
import { describe, expect, it } from "vitest";
import { sum, average } from "./sum.js";

describe("sum", () => {
  it("累加数字", () => {
    expect(sum([1, 2, 3])).toBe(6);
  });

  it("空数组为 0", () => {
    expect(sum([])).toBe(0);
  });

  it("忽略非数字", () => {
    expect(sum([1, "2", 3, null])).toBe(4);
  });
});

describe("average", () => {
  it("浮点用近似比较", () => {
    expect(average([0.1, 0.2])).toBeCloseTo(0.15, 10);
  });

  it("空数组抛错", () => {
    expect(() => average([])).toThrow(RangeError);
  });
});
```

| 匹配器 | 用途 |
| --- | --- |
| `toBe` | `Object.is` 严格相等（值类型） |
| `toEqual` | 深比较，忽略 `undefined` 属性 |
| `toStrictEqual` | 深比较，连原型与 `undefined` 也比 |
| `toContain` / `toContainEqual` | 数组 / 可迭代对象包含 |
| `toBeCloseTo` | 浮点近似 |
| `toThrow` / `rejects` | 同步 / 异步抛错 |
| `toBeNull` / `toBeUndefined` | 特定空值 |
| `toMatchObject` | 部分字段匹配 |
| `toMatchInlineSnapshot` | 快照写到源码里 |

::: warn `toBe` 与 `toEqual` 混用
对象用 `toBe` 永远失败（比较的是引用），数组用 `toBe` 也永远失败。记住：**原始值用 `toBe`，对象与数组用 `toEqual`**。
:::

## 打桩：vi.fn 与 vi.mock

```js title="mock 函数"
import { vi, expect, it } from "vitest";
import { applyDiscount, total } from "./price.js";

it("记录调用参数", () => {
  const fn = vi.fn((x) => x * 2);
  total([1, 2], fn);
  expect(fn).toHaveBeenCalledTimes(2);
  expect(fn).toHaveBeenCalledWith(1);
  expect(fn.mock.results[0].value).toBe(2);
});

it("依次返回不同值", () => {
  const fn = vi.fn()
    .mockReturnValueOnce(10)
    .mockReturnValueOnce(20);
  expect(fn()).toBe(10);
  expect(fn()).toBe(20);
});

it("模拟抛错", () => {
  const fn = vi.fn(() => {
    throw new Error("网络错误");
  });
  expect(() => applyDiscount(100, fn)).toThrow("网络错误");
});
```

```js title="模块级 mock"
import { vi, beforeEach, it, expect } from "vitest";

// 工厂函数里的实现会被提升到文件顶部
vi.mock("./api.js", () => ({
  fetchUser: vi.fn(async (id) => ({ id, name: "ann" })),
}));

import { fetchUser } from "./api.js";
import { getUserName } from "./user.js";

beforeEach(() => {
  vi.clearAllMocks();
});

it("拿到用户名", async () => {
  const name = await getUserName(1);
  expect(name).toBe("ann");
  expect(fetchUser).toHaveBeenCalledWith(1);
});
```

::: danger vi.mock 的路径是「使用方视角」
`vi.mock("./api.js")` 里的相对路径相对于**当前测试文件**，而不是被 mock 的文件。路径写错时 mock 不生效，测试会真的请求网络，然后偶发失败——这是最隐蔽的坑之一。
:::

## 伪造时间

```js title="fake timers"
import { vi, it, expect, beforeEach, afterEach } from "vitest";
import { debounce } from "./debounce.js";

beforeEach(() => {
  vi.useFakeTimers();
});

afterEach(() => {
  vi.useRealTimers();
});

it("防抖只在停止后执行一次", () => {
  const fn = vi.fn();
  const debounced = debounce(fn, 300);

  debounced();
  debounced();
  vi.advanceTimersByTime(299);
  expect(fn).not.toHaveBeenCalled();

  vi.advanceTimersByTime(1);
  expect(fn).toHaveBeenCalledTimes(1);
});
```

```js title="固定当前时间"
import { vi, it, expect } from "vitest";

it("按固定时间计算", () => {
  vi.setSystemTime(new Date("2026-02-01T00:00:00Z"));
  expect(new Date().getUTCFullYear()).toBe(2026);
  vi.useRealTimers();
});
```

## 异步测试

```js title="三种写法"
import { it, expect } from "vitest";
import { delay, fetchOrder } from "./order.js";

it("等待完成后断言", async () => {
  const value = await delay(10).then(() => "done");
  expect(value).toBe("done");
});

it("断言 Promise 被拒绝", async () => {
  await expect(fetchOrder(-1)).rejects.toThrow("订单号非法");
});

it("轮询等待条件成立", async () => {
  await vi.waitFor(() => {
    expect(document.querySelector(".toast")).not.toBeNull();
  });
});
```

::: note 测试要快，定时器要假
真实等待 300ms 的防抖测试，跑一千次就是五分钟。用 `vi.useFakeTimers()` 把时间快进，让整个测试文件在毫秒级完成。
:::

## 组件与 DOM 测试

```js title="counter.test.js"
import { describe, it, expect, beforeEach } from "vitest";
import { mountCounter } from "./counter.js";

beforeEach(() => {
  document.body.innerHTML = "";
});

describe("counter 组件", () => {
  it("点击后数字加一", () => {
    mountCounter(document.body);
    const btn = document.querySelector("[data-inc]");

    btn.click();
    btn.click();

    expect(document.querySelector("[data-count]").textContent)
      .toBe("2");
  });

  it("卸载后不再响应", () => {
    const { destroy } = mountCounter(document.body);
    destroy();
    document.querySelector("[data-inc]").click();
    expect(document.querySelector("[data-count]").textContent)
      .toBe("0");
  });
});
```

| 测试方式 | 测什么 | 稳定性 |
| --- | --- | --- |
| 单元测试 | 纯函数、工具方法 | 最稳 |
| 组件测试 | 渲染与交互 | 较稳 |
| 快照测试 | 结构不变 | 容易变成噪音 |
| 端到端测试 | 真实用户流程 | 慢，易受环境影响 |

## 端到端

```js title="playwright 测试"
// tests/e2e/login.spec.js
import { test, expect } from "@playwright/test";

test("登录成功进入主页", async ({ page }) => {
  await page.goto("/login");
  await page.getByLabel("邮箱").fill("ann@example.com");
  await page.getByLabel("密码").fill("secret123");
  await page.getByRole("button", { name: "登录" }).click();

  await expect(page).toHaveURL("/dashboard");
  await expect(
    page.getByRole("heading", { name: "欢迎回来" })
  ).toBeVisible();
});
```

```bash title="运行"
npx playwright install      # 首次安装浏览器
npx playwright test         # 无头运行
npx playwright test --ui    # 可视化调试
npx playwright codegen /    # 录制脚本
```

::: tip 选择器优先级
优先用 `getByRole` / `getByLabel` / `getByText`，它们贴近用户视角，也更稳定。避免用 `.css-class-x > div:nth-child(2)` 这类与样式实现绑定的选择器。
:::

## 覆盖率与测试策略

```bash title="覆盖率"
npx vitest run --coverage
```

| 指标 | 含义 |
| --- | --- |
| Statements | 语句执行率 |
| Branches | 分支（`if/else`、三元）覆盖 |
| Functions | 函数调用率 |
| Lines | 行覆盖 |

::: warn 覆盖率不是目标
80% 的覆盖率说明大部分代码「跑过一遍」，不代表断言写对了。写成 `expect(true).toBe(true)` 也能刷到 100%。优先覆盖**分支、边界值、错误路径**，而不是追数字。
:::

值得写的测试，按收益排序：

1. 纯函数与工具方法（`formatDate`、`parseMoney`）——收益最高，成本最低。
2. 边界与错误路径——空数组、`null`、超时、非法输入。
3. 有状态的业务逻辑——购物车计算、表单校验规则。
4. 关键用户流程的端到端——登录、下单、支付。

## 小结

- Vitest 适合新项目、与 Vite 无缝衔接；Jest 生态成熟，老项目沿用即可。
- 原始值用 `toBe`，对象与数组用 `toEqual`，浮点用 `toBeCloseTo`。
- `vi.fn` 记录调用、`vi.mock` 替换模块，注意 mock 路径是相对于测试文件。
- 定时器相关逻辑必须用假定时器，否则测试会跑得很慢。
- 异步测试三条路：`await` 后断言、`rejects` 断言拒绝、`waitFor` 轮询 DOM。
- 组件测试重点看交互结果与卸载清理，不要依赖 CSS 选择器。
- 端到端测试只覆盖关键流程，选择器优先用角色与文本。
- 覆盖率是参考不是 KPI，先保证纯函数与错误路径被覆盖。
