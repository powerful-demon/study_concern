测试和调试是同一件事的两面：测试告诉你「哪坏了」，调试告诉你是「为什么坏」。这一章把 Node.js 原生的测试能力、常用测试库、以及真实的排查流程讲清楚。

## 先用内置的 node:test

Node.js 18+ 自带 `node:test` 和 `node:assert`，24 里已经相当够用，不引入任何依赖就能写单元测试和接口测试。

```js title="test/sum.test.js"
import test from 'node:test';
import assert from 'node:assert/strict';

import { sum } from '../src/sum.js';

test('sum 能正常相加', () => {
  assert.equal(sum(1, 2), 3);
});

test('sum 处理非数字时报错', () => {
  assert.throws(() => sum('a', 1), /not a number/);
});
```

```bash title="运行"
node --test                  # 自动发现 test/ 下 *.test.js
node --test --watch          # 开发时监听
node --test --experimental-test-coverage   # 覆盖率
```

测试文件命名约定：`*.test.js`、`*-test.js`、`test/**/*.js` 都会被自动发现。用 `--test-name-pattern` 只跑部分用例：

```bash title="只跑名字匹配的用例"
node --test --test-name-pattern="sum"
```

### 接口测试：真实启动 HTTP 服务

```js title="test/health.test.js"
import test from 'node:test';
import assert from 'node:assert/strict';

import { createApp } from '../src/app.js';

test('GET /healthz 返回 ok', async () => {
  // 监听 0 端口，让系统分配空闲端口，避免测试互相抢端口
  const server = createApp().listen(0);
  await new Promise((resolve) => server.once('listening', resolve));
  const { port } = server.address();

  try {
    const res = await fetch(`http://127.0.0.1:${port}/healthz`);
    assert.equal(res.status, 200);
    assert.deepEqual(await res.json(), { ok: true });
  } finally {
    await new Promise((resolve) => server.close(resolve));
  }
});
```

内置 `fetch` 让接口测试不需要任何 HTTP 测试库。想测更复杂的场景（Cookie 管理、超时、模拟网络错误），可以上 `undici` 或 `supertest`。

## 什么时候该换 Jest / Vitest

内置 runner 适合大多数服务端项目。以下情况考虑换：

| 需求 | 建议 |
| --- | --- |
| 组件 / Vue / React 测试 | Vitest（Vite 生态）或 Jest |
| 富 mock 体系（模块级 mock、定时器 mock） | Jest / Vitest |
| 快照测试 | Jest / Vitest |
| 单纯的 Node 后端 | `node:test` 就够 |
| 需要和现有前端测试统一 | 跟随前端选 Vitest |

```js title="vitest 风格示例（test/user.test.ts）"
import { describe, it, expect, vi } from 'vitest';
import { getUser } from '../src/services/user';

vi.mock('../src/db.js', () => ({
  findUser: vi.fn().mockResolvedValue({ id: 1, name: 'Ada' }),
}));

describe('getUser', () => {
  it('把数据库行转成 DTO', async () => {
    await expect(getUser(1)).resolves.toMatchObject({ id: 1, name: 'Ada' });
  });
});
```

## mock：别让测试依赖外部世界

真实项目里单测最难的部分是「把数据库、外部接口、时间」隔离掉。

**依赖注入是最干净的 mock 方式**：业务函数接收依赖，测试时传假对象。

```js title="src/services/report.js"
export function createReportService({ db, clock = () => new Date() }) {
  return {
    async daily(userId) {
      const rows = await db.query('SELECT amount FROM orders WHERE user_id = ?', [userId]);
      return { date: clock().toISOString().slice(0, 10), total: rows.length };
    },
  };
}
```

```js title="test/report.test.js"
const fakeDb = { query: async () => [{}, {}, {}] };
const service = createReportService({
  db: fakeDb,
  clock: () => new Date('2026-12-05T00:00:00Z'),
});

assert.deepEqual(await service.daily(1), { date: '2026-12-05', total: 3 });
```

**不用 DI 时**用 `node:test` 的 `mock.method`：

```js title="部分 mock"
import { mock } from 'node:test';

const spy = mock.method(console, 'log', () => {});
doSomething();
assert.equal(spy.mock.callCount(), 1);
spy.mock.restore();
```

::: warn 测试数据库别用生产数据
接口测试可以连一个**专用测试库**，每个用例前清表或用事务回滚。绝不要在你本机的开发库上跑「删除全部数据」的用例。
:::

## 覆盖率

```bash title="覆盖率报告"
node --test --experimental-test-coverage
```

输出包含每一行的命中情况。经验值：

- 核心业务逻辑（金额、权限、状态流转）保 80% 以上；
- 工具函数、参数校验可以到 90%；
- 不要为了覆盖率写「只调用不断言」的测试，那只是数字好看。

## 调试：node --inspect

```bash title="两种启动方式"
node --inspect src/index.js        # 启动并等待调试器
node --inspect-brk src/index.js    # 在第一行就停住
node --watch --inspect src/index.js
```

启动后打开 Chrome，地址栏输入 `chrome://inspect`，点 `Open dedicated DevTools for Node`，就能打断点、看调用栈、看 `console`。这和调试浏览器代码完全一样，比 `console.log` 高效得多。

VS Code 里配置 `launch.json` 更直接：

```json title=".vscode/launch.json"
{
  "version": "0.2.0",
  "configurations": [
    {
      "type": "node",
      "request": "launch",
      "name": "调试当前文件",
      "program": "${file}",
      "skipFiles": ["<node_internals>/**"]
    },
    {
      "type": "node",
      "request": "launch",
      "name": "调试入口",
      "program": "${workspaceFolder}/src/index.js",
      "envFile": "${workspaceFolder}/.env"
    }
  ]
}
```

`skipFiles` 跳过 `node_modules` 和内部代码，断点不会被库里的代码抢走。

## 排查线上问题的三板斧

**第一：看日志和错误码。** `err.code`（`ECONNREFUSED`、`ETIMEDOUT`、`ENOMEM`）往往直接指向原因，比 `err.message` 更准。打印时要带上 `req.id`、用户 ID、关键参数。

**第二：看进程状态。** 内存涨了看 `process.memoryUsage()`，句柄泄漏看 `process._getActiveHandles?.()`，CPU 100% 用 `--cpu-prof` 采样：

```bash title="抓 CPU profile"
node --cpu-prof --cpu-prof-dir=./profiles src/index.js
```

生成 `.cpuprofile` 文件后，在 Chrome DevTools 的 Performance 面板里打开，就能看到热点函数。

**第三：内存泄漏抓堆快照。** 见第 18 章，这里先记住命令：

```bash title="内存快照"
node --inspect src/index.js
# 在 chrome://inspect 里抓 Heap snapshot，间隔 5 分钟抓两张对比
```

## 偶发失败：为什么测试有时过有时不过

| 现象 | 常见原因 |
| --- | --- |
| 端口被占用 | 测试固定了端口、上次没关干净；用 `listen(0)` |
| 顺序依赖 | 用例之间共享状态；每个用例独立准备数据 |
| 时间相关 | 依赖真实时间；注入 clock |
| 异步未等待 | 漏了 `await`，测试提前结束 |
| 并发竞争 | 多个用例同时写同一行；用独立数据或串行 |

`:only` 和固定 `seed` 很有用，但**别把 `.only` 提交进仓库**，会让 CI 跳过其他用例。可以加个 lint 规则或 pre-commit 检查。

## 小结

- `node:test` 内置可用，服务端项目不必非上 Jest；
- 接口测试用 `listen(0)` + 内置 `fetch`，不依赖任何库；
- 依赖注入是最干净的 mock 方式，其次才是模块级 mock；
- 覆盖率看核心业务，不追求数字；
- 调试用 `--inspect` + Chrome DevTools，比 `console.log` 强得多；
- 排查线上问题按「日志 -> 进程状态 -> profile / 堆快照」的顺序；
- 偶发失败大多来自共享状态、真实时间和漏掉的 `await`。

下一章把服务部署上去。
