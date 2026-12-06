React 组件测试的关键是「像用户那样测」：找元素用角色与文本，找交互用点击与输入，断言看得见的结果。这一章讲 Testing Library 的用法、异步等待与网络打桩。

## 先搭起来

```bash title="安装"
npm i -D vitest @testing-library/react \
  @testing-library/dom @testing-library/jest-dom \
  @testing-library/user-event jsdom msw
```

```ts title="vitest.config.ts"
import { fileURLToPath } from "node:url";
import { defineConfig } from "vitest/config";
import react from "@vitejs/plugin-react";

export default defineConfig({
  plugins: [react()],
  resolve: {
    alias: { "@": fileURLToPath(new URL("./src", import.meta.url)) },
  },
  test: {
    environment: "jsdom",
    globals: true,
    setupFiles: ["./src/test/setup.ts"],
    include: ["src/**/*.test.{ts,tsx}"],
  },
});
```

```ts title="src/test/setup.ts"
import "@testing-library/jest-dom/vitest";
import { cleanup } from "@testing-library/react";
import { afterEach } from "vitest";

afterEach(() => {
  cleanup();
});
```

| 包 | 职责 |
| --- | --- |
| Vitest | 测试运行器，与 Vite 共用配置 |
| `@testing-library/react` | `render` / `screen` / 查询 |
| `user-event` | 模拟真实用户操作 |
| `jest-dom` | `toBeInTheDocument` 等断言 |
| MSW | 在网络层拦截请求 |

::: tip 查询优先级
`getByRole` > `getByLabelText` > `getByText` > `getByTestId`。前三者贴近用户视角，重构样式或改结构都不会让测试失效；`data-testid` 是最后的保底手段。
:::

## 第一个组件测试

```tsx title="src/Counter.tsx"
import { useState } from "react";

export function Counter({ step = 1 }: { step?: number }) {
  const [count, setCount] = useState(0);

  return (
    <div>
      <p>当前：{count}</p>
      <button onClick={() => setCount((c) => c + step)}>
        增加 {step}
      </button>
    </div>
  );
}
```

```tsx title="src/Counter.test.tsx"
import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Counter } from "./Counter";

test("点击后数字增加", async () => {
  const user = userEvent.setup();
  render(<Counter step={2} />);

  expect(screen.getByText("当前：0")).toBeInTheDocument();

  await user.click(screen.getByRole("button", { name: "增加 2" }));

  expect(screen.getByText("当前：2")).toBeInTheDocument();
});
```

::: warn 用 `user-event` 而不是 `fireEvent`
`fireEvent.click` 只派发一次事件，不会触发 focus、hover、键盘行为；`userEvent` 模拟完整的用户操作序列，能暴露「只在真实交互时才失败」的问题。
:::

## 查询与断言

| 查询 | 找不到时 |
| --- | --- |
| `getByRole` | 直接抛错 |
| `queryByRole` | 返回 `null`（用于断言不存在） |
| `findByRole` | 返回 Promise，等待出现 |
| `getAllByRole` | 返回数组 |

```tsx title="条件渲染与不存在断言"
test("加载中不显示列表", () => {
  render(<UserList />);

  expect(screen.getByRole("progressbar")).toBeInTheDocument();
  expect(screen.queryByRole("list")).not.toBeInTheDocument();
});
```

```tsx title="表单交互"
test("输入后提交回调拿到值", async () => {
  const user = userEvent.setup();
  const onSubmit = vi.fn();

  render(<SearchBox onSubmit={onSubmit} />);

  await user.type(screen.getByLabelText("关键词"), "react");
  await user.click(screen.getByRole("button", { name: "搜索" }));

  expect(onSubmit).toHaveBeenCalledWith("react");
});
```

::: note `getByLabelText` 需要正确的可访问性
如果 `<input>` 没有关联 `<label htmlFor>`，这个查询就会失败。测试失败常常是因为组件对屏幕阅读器不友好——修复组件比换 `data-testid` 更有价值。
:::

## 异步等待

```tsx title="等待接口返回"
import { findByText } from "@testing-library/react";

test("加载完成后显示数据", async () => {
  render(<UserList />);

  expect(screen.getByText("加载中")).toBeInTheDocument();
  expect(await screen.findByText("ann")).toBeInTheDocument();
  expect(screen.queryByText("加载中")).not.toBeInTheDocument();
});
```

```tsx title="waitFor 处理多步更新"
import { waitFor } from "@testing-library/react";

test("保存后提示成功", async () => {
  const user = userEvent.setup();
  render(<ProfileForm />);

  await user.click(screen.getByRole("button", { name: "保存" }));

  await waitFor(() => {
    expect(screen.getByRole("status")).toHaveTextContent("已保存");
  });
});
```

| 方法 | 用途 |
| --- | --- |
| `findBy*` | 等一个元素出现（内部就是 `waitFor`） |
| `waitFor` | 等一个断言成立 |
| `waitForElementToBeRemoved` | 等元素消失 |

::: danger 不要用 `setTimeout` 睡眠
`await new Promise(r => setTimeout(r, 100))` 会让测试变慢且随机失败。用 `findBy*` / `waitFor`，它在超时前轮询，条件满足就立刻继续。
:::

## 网络打桩：MSW

```ts title="src/test/server.ts"
import { http, HttpResponse } from "msw";
import { setupServer } from "msw/node";

export const server = setupServer(
  http.get("/api/users", () =>
    HttpResponse.json([{ id: 1, name: "ann" }])
  )
);
```

```ts title="src/test/setup.ts 追加"
import { server } from "./server";
import { beforeAll, afterAll, afterEach } from "vitest";

beforeAll(() => server.listen({ onUnhandledRequest: "error" }));
afterEach(() => server.resetHandlers());
afterAll(() => server.close());
```

```tsx title="针对单个用例改响应"
import { http, HttpResponse } from "msw";
import { server } from "@/test/server";

test("接口失败时显示错误", async () => {
  server.use(
    http.get("/api/users", () =>
      HttpResponse.json({ message: "炸了" }, { status: 500 })
    )
  );

  render(<UserList />);

  expect(await screen.findByRole("alert")).toHaveTextContent("炸了");
});
```

::: tip MSW 比 mock 掉 fetch 更接近真实
在 `fetch` 层拦截意味着组件里的请求代码不用改，`useEffect`、请求库、拦截器都能真实跑一遍。`onUnhandledRequest: "error"` 能让漏 mock 的请求立刻失败，而不是偷偷发到外网。
:::

## 依赖注入式测试

```tsx title="用 Provider 包装"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter } from "react-router-dom";

function renderApp(ui: React.ReactNode) {
  const qc = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });

  return render(
    <QueryClientProvider client={qc}>
      <MemoryRouter>{ui}</MemoryRouter>
    </QueryClientProvider>
  );
}
```

| 依赖 | 测试里怎么办 |
| --- | --- |
| TanStack Query | 新建 `QueryClient`，关掉重试 |
| React Router | `MemoryRouter`，可指定初始路径 |
| Context | 用真实 Provider + 测试值 |
| 全局 store（Zustand） | 每个测试前 `useStore.setState(初始值)` |

::: warn 关掉请求重试
默认重试会让失败用例多跑几秒并输出噪音日志。测试环境统一把 `retry` 设为 `false`。
:::

## 端到端

```ts title="e2e/login.spec.ts"
import { test, expect } from "@playwright/test";

test("登录后进入控制台", async ({ page }) => {
  await page.goto("/login");
  await page.getByLabel("邮箱").fill("ann@example.com");
  await page.getByLabel("密码").fill("secret123");
  await page.getByRole("button", { name: "登录" }).click();

  await expect(page).toHaveURL("/workspace");
  await expect(page.getByRole("heading", { name: "工作台" }))
    .toBeVisible();
});
```

| 层级 | 覆盖什么 | 数量 |
| --- | --- | --- |
| 纯函数 / Hook | 计算逻辑、状态机 | 最多 |
| 组件 | 交互与条件渲染 | 适中 |
| 端到端 | 登录、下单等关键链路 | 少而精 |

## 测试策略

值得优先写的测试：

1. **自定义 Hook**：用 `renderHook` 测纯逻辑。
2. **条件渲染分支**：加载、空、错误、无权限。
3. **表单校验**：空值、格式错、服务端字段错误回填。
4. **关键交互**：提交、取消、二次确认。

::: note 覆盖率是参考不是 KPI
组件测试做到 60–70% 通常够用。继续冲高多半是在测「某个 div 存不存在」，收益很低。真正该保障的是分支逻辑与错误路径。
:::

## 小结

- 组件测试用 Testing Library，查询优先 `getByRole` 与 `getByLabelText`。
- 交互用 `user-event` 模拟真实操作，`fireEvent` 覆盖面不够。
- 异步用 `findBy*` / `waitFor`，绝不用固定 `setTimeout` 睡眠。
- 网络拦截用 MSW，在 fetch 层工作，组件代码不用为测试改动。
- 需要 Provider 的组件要封装一个 `renderApp` 工具，并关掉请求重试。
- `queryBy` 用于断言不存在，`getBy` 找不到会直接失败。
- 端到端只覆盖关键链路，选择器优先角色与文本。
- 覆盖率当参考，优先保障分支与错误路径。
