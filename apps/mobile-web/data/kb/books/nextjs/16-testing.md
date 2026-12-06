Next.js 应用的测试有一道独特的门槛：**代码分在服务端和客户端两侧**，前者在水合前就能出 HTML，后者需要浏览器环境。测试策略要跟着这个「两侧」来设计。

## 分层策略

| 层 | 测什么 | 工具 | 跑在哪 |
| --- | --- | --- | --- |
| 单元 | 工具函数、Schema、格式化 | Vitest | Node（快） |
| 组件 | 客户端组件的交互与状态 | Vitest + jsdom + Testing Library | jsdom |
| 页面 / 路由 | 服务端渲染结果、元数据 | Vitest + 渲染页面组件 | Node |
| 端到端 | 真实链路：导航、表单、鉴权、SEO | Playwright | 浏览器 + 真实服务器 |

大多数项目把 70% 的精力放在前两层，20% 放在端到端，剩下 10% 给真机/多浏览器检查。

## 单元测试

```bash title="安装"
npm i -D vitest @vitejs/plugin-react jsdom
```

```ts title="vitest.config.ts"
import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';
import path from 'node:path';

export default defineConfig({
  plugins: [react()],
  test: {
    environment: 'jsdom',
    globals: true,
    include: ['src/**/*.test.{ts,tsx}'],
  },
  resolve: {
    alias: { '@': path.resolve(__dirname, './src') },
  },
});
```

```ts title="src/lib/format.test.ts"
import { describe, expect, it } from 'vitest';
import { formatPrice } from './format';

describe('formatPrice', () => {
  it('保留两位小数', () => {
    expect(formatPrice(12.5)).toBe('¥12.50');
  });

  it('拒绝非数字', () => {
    expect(() => formatPrice(Number.NaN)).toThrow();
  });
});
```

## 组件测试

```tsx title="src/components/counter.test.tsx"
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, test } from 'vitest';
import { AddToCart } from './add-to-cart';

test('点击后显示已加入', async () => {
  const user = userEvent.setup();
  render(<AddToCart id="p1" />);

  await user.click(screen.getByRole('button', { name: '加入购物车' }));
  expect(screen.getByText('已加入')).toBeInTheDocument();
});
```

组件测试的三条原则：

1. **按用户能看到的东西查询**（`getByRole`、`getByText`），而不是按 className；
2. **用 `userEvent` 而不是 `fireEvent`**，前者更接近真实交互；
3. **异步断言用 `findBy*` 和 `waitFor`**，不要用 `setTimeout` 硬等。

## 测试带 Server Action 的组件

`useActionState` 依赖真实的 action，组件测试里替换掉它：

```tsx title="登录表单组件测试"
import { vi } from 'vitest';

// 用真实组件，只 mock 服务端模块
vi.mock('@/app/(auth)/login/actions', () => ({
  login: vi.fn(async () => ({ error: '邮箱或密码错误' })),
}));
```

如果组件用 `useRouter` 或 `usePathname`，也要 mock：

```tsx title="mock next/navigation"
vi.mock('next/navigation', () => ({
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn() }),
  usePathname: () => '/products',
  useSearchParams: () => new URLSearchParams('q=book'),
}));
```

## 服务端组件的测试

服务端组件本质上是 async 函数，可以像普通函数一样测：

```tsx title="服务端页面的渲染测试"
import { render, screen } from '@testing-library/react';
import { vi } from 'vitest';
import Page from '@/app/products/page';

vi.mock('@/lib/db', () => ({
  db: {
    product: {
      findMany: vi.fn(async () => [{ id: '1', name: '键盘' }]),
    },
  },
}));

test('渲染产品列表', async () => {
  const ui = await Page({ searchParams: Promise.resolve({}) });
  render(ui);
  expect(screen.getByText('键盘')).toBeInTheDocument();
});
```

注意 `Page` 返回的是 JSX 而不是 Promise（`await` 之后已是元素），且 `params` / `searchParams` 要传 Promise。

## 端到端：Playwright

```bash title="安装"
npm i -D @playwright/test
npx playwright install --with-deps
```

```ts title="playwright.config.ts"
import { defineConfig, devices } from '@playwright/test';

export default defineConfig({
  testDir: './e2e',
  use: { baseURL: 'http://localhost:3000', trace: 'on-first-retry' },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
  webServer: {
    command: 'npm run build && npm run start',
    url: 'http://localhost:3000',
    reuseExistingServer: !process.env.CI,
    timeout: 120_000,
  },
});
```

```ts title="e2e/login.spec.ts"
import { expect, test } from '@playwright/test';

test('登录后进入仪表盘', async ({ page }) => {
  await page.goto('/login');
  await page.getByLabel('邮箱').fill('ada@example.com');
  await page.getByLabel('密码').fill('correct-password');
  await page.getByRole('button', { name: '登录' }).click();

  await expect(page).toHaveURL('/dashboard');
  await expect(page.getByRole('heading', { name: '仪表盘' })).toBeVisible();
});

test('未登录访问后台会跳转登录页', async ({ page }) => {
  await page.goto('/dashboard');
  await expect(page).toHaveURL(/\/login/);
});
```

端到端测试的可靠性靠三点：**用角色/文本定位、用 `expect(...).toHaveURL` 这类自动等待、不要在测试里 sleep**。

### 端到端测什么

| 优先级 | 用例 |
| --- | --- |
| 高 | 登录、注册、支付等主流程 |
| 高 | 关键页面的 SEO（title、h1、canonical） |
| 中 | 表单校验与错误提示 |
| 中 | 语言切换、深色模式 |
| 低 | 纯样式细节 |

## 调试

### React DevTools

浏览器装 React DevTools，在 Components 面板里可以看组件树，并区分 Server / Client（RSC 面板）。排查「为什么这个组件在水合」时最有用。

### 服务端日志

服务端组件、Server Action 里的 `console.log` 会出现在运行 `next dev` / `next start` 的终端，**不会出现在浏览器控制台**。这经常让人以为日志丢了。

### 构建期排查

```bash title="构建与诊断"
next build                    # 打印每个路由的 Static / Dynamic / PPR
next build --debug-prerender  # 排查预渲染失败
```

构建输出的路由表是排查「页面为什么变慢」的第一手资料：标了 Dynamic 的页面每次请求都要渲染。

### 缓存问题排查

数据不更新的问题，按这个顺序查：

1. 这个读取用了 `"use cache"` 吗？带 `cacheTag` 吗？
2. 写操作后调用了 `revalidateTag` / `revalidatePath` 吗？
3. 用户的浏览器是否命中了客户端 Router Cache？`router.refresh()` 能否复现？
4. 生产环境用 `next start` 验证，`next dev` 的缓存行为和生产不完全一致。

## 小结

- 分层策略：单元 → 组件 → 服务端页面 → 端到端；
- 组件测试用 Testing Library，按角色和文本查询；
- 带 Action 的组件 mock 服务端模块，而不是 mock React；
- 服务端组件可以直接 `await` 后渲染，`params` 传 Promise；
- Playwright 用自动等待和角色定位，别 sleep；
- 服务端日志在终端，不在浏览器；
- 排查数据问题先看缓存标签与重验证，再用 `router.refresh()` 验证。

下一章讲构建与部署。
