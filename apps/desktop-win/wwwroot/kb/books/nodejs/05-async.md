一个读文件的函数，十年前写成回调，五年前包成 Promise，现在写进业务代码只用 `await`。写法变了三代，但真正变的只有一件事：**错误和「还没完成」的状态，终于有了统一的表达方式**。

这一章按「为什么会演进」讲写法，最后落到 Node.js 内置的 Promise 化 API、并发控制和异步上下文。所有示例基于 Node.js 24 LTS，ESM 为主，`.cjs` 场景单独标注。

## 从回调到 async/await：解决的是什么问题

回调时代的问题不是「不好看」，而是三个实际问题。

```js title="callback-hell.cjs"
const fs = require('node:fs');

// 读配置文件 → 读数据库配置 → 写日志，三层回调
fs.readFile('./config.json', 'utf8', (err, conf) => {
  if (err) return console.error('config failed', err);
  const { dbPath } = JSON.parse(conf);
  fs.readFile(dbPath, 'utf8', (err2, db) => {
    if (err2) return console.error('db failed', err2);
    fs.appendFile('./boot.log', `db loaded ${db.length} bytes\n`, (err3) => {
      if (err3) console.error('log failed', err3);
      console.log('ready');
    });
  });
});
```

- 错误处理不统一：每个回调都要 `if (err)`，漏掉一个就是静默失败。
- 控制流丢失：想加一个「两个文件都读完再继续」，得手写计数器。
- 栈断裂：出错时调用栈里只剩回调那一帧，排查现场全靠日志。

Promise 把「未来会有一个值或一个错误」变成一等公民，可以传递、组合、等待。async/await 又在这之上补回了同步写法的顺序感。**一句话**：回调只解决了「不阻塞」，Promise 解决了「可组合和可统一处理错误」。

::: key 演进没有取消回调
事件监听（`socket.on('data')`）、流、定时器这类「可能发生多次」的场景，天然是回调或事件模型，不该硬套成 Promise。Promise 只适合「最终成功一次或失败一次」的操作。
:::

## 把回调风格 API 变成 Promise

Node.js 的历史 API 是「回调优先、错误在前」（error-first callback）：第一个参数是 `err` 或者 `null`，第二个是结果。改造有三种方式。

第一种，尽量用官方提供的 Promise 版本。

| 回调 API | Promise 版本 |
| --- | --- |
| `node:fs` | `node:fs/promises` |
| `setTimeout` / `setImmediate` | `node:timers/promises` 的 `setTimeout` / `setImmediate` |
| `node:dns` | `dns.promises.resolve` 等 |
| `node:readline` | `readline/promises` |
| `node:stream` 的 `pipeline` / `finished` | `node:stream/promises` |
| 事件「触发一次」 | `events.once` |

第二种，`util.promisify` 包第三方回调 API。

```js title="promisify.mjs"
import { promisify } from 'node:util';
import { exec } from 'node:child_process';

const execAsync = promisify(exec);

try {
  const { stdout, stderr } = await execAsync('git rev-parse --short HEAD');
  console.log('commit', stdout.trim(), stderr ? `(warn: ${stderr})` : '');
} catch (err) {
  // promisify 出来的错误会带上 stdout / stderr，原样保留
  console.error('git failed:', err.code, err.stdout ?? '');
}
```

`promisify` 要求函数满足两个约定：最后一个参数是回调，回调的第一个参数是错误。`promisify.custom` 可以给函数自定义 Promise 版本（`exec` 已经这么做了，所以拿得到 `stdout`）。

第三种，给的事件或老接口手写封装，别为了一个函数装一整个库。

```js title="once-from-callback.mjs"
import { once } from 'node:events';

// 等一个只会触发一次的回调式操作，同时还能挂超时
import net from 'node:net';

const socket = new net.Socket();
socket.setTimeout(2000);
socket.once('timeout', () => socket.destroy(new Error('connect timeout')));

await once(socket, 'connect');
console.log('connected to', socket.remoteAddress);
socket.end();
```

## Promise 的基础

Promise 有且只有三种状态：pending（进行中）、fulfilled（已成功）、rejected（已失败）。状态一旦改变就锁定，之后再调 `resolve` 或 `reject` 都没用。

`then(onFulfilled, onRejected)` 返回一个新的 Promise；`catch` 等价于 `then(undefined, onRejected)`；`finally` 无论成败都会执行，且不改变结果。

```js title="then-catch-finally.mjs"
fetch('https://example.com/api/health')
  .then((res) => {
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    return res.json();
  })
  .catch((err) => ({ status: 'down', reason: err.message }))
  .finally(() => console.log('health check finished'))
  .then((report) => console.log(report));
```

四个组合器各有明确语义，选错就会踩坑：

| API | 结果 | 第一个失败时 |
| --- | --- | --- |
| `Promise.all` | 全部成功的结果数组 | 立即 reject |
| `Promise.allSettled` | 每项的 `{ status, value 或 reason }` | 永不 reject |
| `Promise.any` | 第一个成功的结果 | 全部失败时 reject `AggregateError` |
| `Promise.race` | 最先结束的那一个 | 最先结束的是失败就 reject |

`Promise.withResolvers()` 是 ES2024 的新能力，Node.js 22 起稳定支持，把「把 resolve / reject 暴露出去」的模板代码收成一行。

```js title="with-resolvers.mjs"
// 以前要这样写：
let resolve;
const pending = new Promise((r) => (resolve = r));

// 现在：
const { promise, resolve: done, reject: fail } = Promise.withResolvers();

setTimeout(() => done('payload'), 50);
promise.then((v) => console.log('got', v)).catch(fail);
```

## async/await：顺序、并发与循环

`await` 的作用是「暂停当前函数，等 Promise 落定」，它本身不会阻塞事件循环——暂停期间其他任务照常执行。

最常见的问题是**在循环里串行 await**，本来能并发的操作被排成队。

```js title="serial-vs-parallel.mjs"
const ids = Array.from({ length: 10 }, (_, i) => i + 1);
const fetchOne = (id) => fetch(`https://example.com/items/${id}`).then((r) => r.json());

// 串行：10 次请求一个接一个，总耗时是 10 倍
const serial = [];
for (const id of ids) serial.push(await fetchOne(id));

// 并发：同时发出，总耗时约等于最慢那一个
const parallel = await Promise.all(ids.map(fetchOne));
```

但「全并发」在批量很大时会打爆下游，真实项目里用「限流并发」或分批处理。`for await...of` 用来消费异步可迭代对象（流、异步生成器），它天然串行——这恰好是处理大文件时想要的。

```js title="for-await.mjs"
import { createReadStream } from 'node:fs';
import { createInterface } from 'node:readline';

const input = createInterface({
  input: createReadStream('./access.log', 'utf8'),
  crlfDelay: Infinity,
});

for await (const line of input) {
  if (!line) continue;
  const record = JSON.parse(line);
  if (record.status >= 500) console.log('server error on', record.path);
}
```

::: warn await 只对 Promise 有效
`await` 一个普通值会立即继续执行。把 `[a(), b()]` 写成 `await Promise.all([a(), b()])` 和写成 `const a1 = await a(); const b1 = await b();` 的差别只在顺序，前者才是并发。检查代码时盯着 `await` 在不在循环体内，就能抓住大部分性能问题。
:::

## 错误传播：try/catch 与部分失败

`await` 之后，Promise 被 reject 会变成 `try/catch` 能捕获的异常，这是 async/await 最大的便利。但在 `Promise.all` 里，只要一个失败，其他都已经发出的请求不会因此取消，而结果你也拿不到。

```js title="partial-failure.mjs"
const tasks = [
  () => Promise.resolve({ id: 1, ok: true }),
  () => Promise.reject(Object.assign(new Error('timeout'), { code: 'ETIMEDOUT' })),
  () => Promise.resolve({ id: 3, ok: true }),
];

try {
  const all = await Promise.all(tasks.map((t) => t()));
  console.log('never reached', all.length);
} catch (err) {
  // 只知道第 2 个失败了，拿不到第 1、3 个的结果
  console.error('batch failed:', err.code);
}

const results = await Promise.allSettled(tasks.map((t) => t()));
for (const r of results) {
  if (r.status === 'fulfilled') console.log('ok', r.value.id);
  else console.log('failed', r.reason.code);
}
```

需要部分成功时用 `allSettled`；需要「全部成功才继续」时用 `all`，但要在每一层自己把可忽略的错误吃掉，比如单个请求的 404。`Promise.any` 适合「多个镜像里谁先响应就用谁」，全部失败时抛出的 `AggregateError.errors` 里存着所有原因。

## 并发控制：手写 mapLimit 与取消

数量一多就要限流。思路是维护一个游标，固定开 `limit` 个 worker 从队列里取任务，直到取空。这也是 `p-limit` 的核心。

```js title="map-limit.mjs"
async function mapLimit(items, limit, mapper) {
  const results = new Array(items.length);
  let next = 0;

  async function worker() {
    while (next < items.length) {
      const i = next++;
      results[i] = await mapper(items[i], i);
    }
  }

  const workers = Array.from({ length: Math.min(limit, items.length) }, worker);
  await Promise.all(workers);
  return results;
}

const urls = Array.from({ length: 50 }, (_, i) => `https://example.com/p/${i}`);
const bodies = await mapLimit(urls, 5, async (url) => {
  const res = await fetch(url);
  if (!res.ok) throw new Error(`${url} -> ${res.status}`);
  return res.text();
});
console.log('fetched', bodies.length);
```

取消用 `AbortController`。`fetch` 支持通过 `signal` 中止请求，`AbortSignal.timeout(ms)` 是最省事的超时写法。注意它默认在定时器到期时把底层请求断掉，不需要自己 `clearTimeout`。

```js title="abort.mjs"
const controller = new AbortController();
const timer = setTimeout(() => controller.abort(new Error('user cancelled')), 3000);

try {
  // 两种取消来源合并：外部取消 + 5s 硬超时
  const signal = AbortSignal.any([controller.signal, AbortSignal.timeout(5000)]);
  const res = await fetch('https://example.com/slow', { signal });
  console.log(await res.text());
} catch (err) {
  // 超时抛 TimeoutError，主动 abort 抛传入的 reason
  console.error('request aborted:', err.name, err.message);
} finally {
  clearTimeout(timer);
}
```

服务端收到客户端断开时也应该中止下游请求，这样能省掉大量无效工作。`req.signal` 在 Node.js 的 http 请求对象上存在，可以直接透传。

```js title="passthrough-abort.mjs"
import { createServer } from 'node:http';

createServer(async (req, res) => {
  try {
    const upstream = await fetch('https://example.com/data', { signal: req.signal });
    res.writeHead(200, { 'content-type': 'application/json' });
    res.end(await upstream.text());
  } catch (err) {
    if (req.signal.aborted) return; // 客户端已断开，不用回响应
    res.writeHead(502, { 'content-type': 'text/plain' });
    res.end(`upstream error: ${err.message}`);
  }
}).listen(3000);
```

## Node.js 内置的 Promise API

不需要装任何库，标准库已经把常用异步接口 Promise 化。

- `node:fs/promises`：`readFile`、`writeFile`、`mkdir({ recursive: true })`、`rm`、`copyFile`。文件句柄用 `fs.open()` 拿到后 `await fileHandle.readFile()`、`await fileHandle.write()`，**记得 `await fh.close()`**，否则文件句柄泄漏。
- `node:timers/promises`：`setTimeout(ms)` 返回 Promise，可以配 `AbortSignal` 提前取消；还有 `setInterval` 的异步迭代器。
- `node:events` 的 `once`：等一次事件，返回参数数组，可以绑定中止信号。
- `node:stream/promises` 的 `pipeline`、`finished`：流的异步组合与完成等待，第 06 章细讲。

```js title="builtin-promises.mjs"
import { open, mkdir, readFile } from 'node:fs/promises';
import { createWriteStream } from 'node:fs';
import { setTimeout as sleep } from 'node:timers/promises';
import { once } from 'node:events';

await mkdir('./tmp', { recursive: true });
// ref: false 表示这个等待不会把进程挂住
await sleep(200, undefined, { ref: false });

const fh = await open('./tmp/data.txt', 'w+');
try {
  await fh.writeFile('hello\n');
  await fh.sync();
  console.log(await readFile('./tmp/data.txt', 'utf8'));
} finally {
  await fh.close();
}

const ws = createWriteStream('./tmp/out.txt');
ws.end('bye\n');
await once(ws, 'finish');
console.log('write stream finished');
```

::: note sleep 的 ref 选项
`timers/promises` 的 `setTimeout` 返回的定时器默认会阻止进程退出。做「等待一下」的辅助函数时传 `{ ref: false }`，否则测试或脚本会多挂几秒。
:::

## 异步上下文：AsyncLocalStorage

一个请求进来，要经过控制器、服务层、数据库层、HTTP 客户端。想在每一层日志里都带上 `traceId`，最差的做法是一路传参。`AsyncLocalStorage` 提供了一个顺着异步调用链自动传递的存储。

```js title="request-context.mjs"
import { AsyncLocalStorage } from 'node:async_hooks';
import { randomUUID } from 'node:crypto';
import { createServer } from 'node:http';

const als = new AsyncLocalStorage();

export function currentContext() {
  return als.getStore();
}

// 哪怕过了好几个 await / setTimeout，store 都在
async function fetchUser(id) {
  await new Promise((r) => setTimeout(r, 5));
  return { id, traceId: currentContext()?.traceId };
}

const server = createServer((req, res) => {
  const traceId = req.headers['x-trace-id'] ?? randomUUID();
  // run 内发起的所有异步操作都共享这个 store
  als.run({ traceId }, async () => {
    try {
      const user = await fetchUser('42');
      res.writeHead(200, { 'content-type': 'application/json' });
      res.end(JSON.stringify(user));
    } catch (err) {
      console.error({ traceId: currentContext()?.traceId, err: err.stack });
      res.writeHead(500).end();
    }
  });
});

server.listen(3000);
```

日志库拿到 `currentContext()` 就能自动补齐 `traceId`，不用改业务签名。**坑在这里**：`als.run` 之外的代码（比如进程级定时器、事件监听器在注册时所在的上下文）拿不到 store；如果回调是在 `als.run` 内注册的，它执行时会沿用注册时的上下文——这是特性也是陷阱，写测试时要留意。

## 常见误区

- 用 `new Promise(async (resolve) => ...)`：构造函数里的异常不会变成 reject，而是未捕获异常。异步逻辑前移，或者在函数里 `try/catch`。
- 以为 `catch` 能接住所有错误：`setTimeout` 里抛的异常、EventEmitter 的 `error` 事件，都不是 Promise 链的失败，`catch` 管不到。
- 在 `Promise.all` 里放「会失败但可以忽略」的操作：一个失败整批丢失，改为 `allSettled` 或单个兜底。
- 忘记 `return`：`try { fetch(...) }` 没有 `await` 也没有 `return`，错误直接逃逸。
- 用 `Promise.race` 做超时：race 结束只代表不再等，底层请求还在跑，要配 `AbortSignal` 真正取消。
- 在循环里 `await` 每个请求：串行执行，性能是并发的几十分之一。

## 小结

- 回调 → Promise → async/await 解决的是错误统一、可组合、控制流清晰，不是语法糖。
- 优先用官方 Promise 版本：`fs/promises`、`timers/promises`、`stream/promises`、`events.once`；第三方回调 API 用 `util.promisify`。
- 四个组合器语义不同：`all` 全成功、`allSettled` 全结果、`any` 先成功、`race` 先结束。
- `await` 放在循环里就是串行；要并发用 `Promise.all` 或手写 `mapLimit` 限流。
- 取消统一用 `AbortController` 与 `AbortSignal.timeout`，超时和主动取消都要让真正的请求停下。
- `AsyncLocalStorage` 让 `traceId` 顺着异步链走，日志层自动取用，不用改函数签名。
- 最常见的三个坑：`new Promise(async ...)`、`catch` 接不住非 Promise 错误、串行 await 拖垮吞吐。
