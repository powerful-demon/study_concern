凌晨两点，服务停止接收请求，Kubernetes 连发三次 SIGTERM 都没等到退出，最后被 SIGKILL 杀掉，正在处理的几十个订单请求全部丢失。日志翻过去，只有一个处理器打印了「收到信号」，之后就没了动静——它在等一个永远不会结束的连接池。

Node.js 的错误处理不只是 `try/catch`。它分布在同步抛错、回调参数、Promise reject、EventEmitter 的 `error` 事件四条通道上；而进程的生死，又跟信号、退出码、stdout 缓冲绑在一起。这一章把这两件事说清楚。

## 错误对象长什么样

JavaScript 的 `Error` 有 `message`、`stack`，Node.js 又在上面加了 `code`、`cause`、`errno`、`syscall` 等字段。**判断错误种类要看 `code`，不要看 `message` 文本**——消息会因为平台和版本变。

```js title="error-shape.mjs"
import { readFile } from 'node:fs/promises';

try {
  await readFile('./nope.txt');
} catch (err) {
  console.log(err.name);           // Error
  console.log(err.code);           // ENOENT
  console.log(err.errno);          // -2
  console.log(err.syscall);        // open
  console.log(err.path);           // ./nope.txt
  console.log(err instanceof Error); // true
}

import { connect } from 'node:net';
connect(1, '127.0.0.1')
  .on('error', (err) => console.log('net:', err.code)); // ECONNREFUSED
```

不同子类覆盖不同场景，写业务代码时可以直接用：

| 类型 | 典型场景 |
| --- | --- |
| `TypeError` / `RangeError` | 参数类型或数值不合法，属于程序 bug |
| `AggregateError` | `Promise.any` 全部失败、`AbortSignal.any` 多原因 |
| `SystemError`（带 `code`） | fs、net、dns 等系统调用失败，如 `ENOENT`、`EACCES` |
| `AbortError` / `TimeoutError` | `AbortController` 取消、`AbortSignal.timeout` 超时 |
| `AssertionError` | `node:assert` 断言失败 |

自定义错误类要带上 `name`、`code` 和 `cause`。`cause` 是 ES2022 的标准字段，会把「根本原因」串成链，既不丢失原始错误，也不用把原始错误拼进消息。

```js title="app-error.mjs"
export class AppError extends Error {
  constructor(message, { code = 'APP_ERROR', status = 500, cause } = {}) {
    super(message, { cause }); // 把底层错误挂到 cause 上
    this.name = 'AppError';
    this.code = code;
    this.status = status;
  }
}

export class NotFoundError extends AppError {
  constructor(resource, id, cause) {
    super(`${resource} not found`, { code: 'NOT_FOUND', status: 404, cause });
    this.name = 'NotFoundError';
    this.meta = { resource, id };
  }
}
```

```js title="use-app-error.mjs"
import { NotFoundError } from './app-error.mjs';
import { readFile } from 'node:fs/promises';

async function loadUserJson(id) {
  try {
    return JSON.parse(await readFile(`./data/users/${id}.json`, 'utf8'));
  } catch (err) {
    if (err.code === 'ENOENT') {
      throw new NotFoundError('user', id, err); // 原始 ENOENT 保留在 cause
    }
    throw err; // 其他错误原样抛出，交给上层判断
  }
}

try {
  await loadUserJson('u_1');
} catch (err) {
  console.error(err.name, err.code, err.status);
  console.error('caused by:', err.cause?.code ?? 'unknown');
}
```

::: tip 用 cause 而不是拼接字符串
`new Error('failed: ' + err.message)` 会丢掉 `stack` 和 `code`。写成 `new Error('failed', { cause: err })` 之后，上报层可以沿 `cause` 链一路取到最底层的系统错误。
:::

## 四条错误通道

错误会从四种位置冒出来，它们的处理方式完全不同，混用就会漏。

| 通道 | 例子 | 处理方式 | 漏掉会怎样 |
| --- | --- | --- | --- |
| 同步 throw | `JSON.parse('{')` | 就近 `try/catch` | 同步调用栈直接崩 |
| 回调 err | `fs.readFile(path, cb)` | 回调首参判断 | 静默失败 |
| Promise reject | `await fetch(...)` | `try/catch` 或 `.catch` | 未处理的 rejection |
| `error` 事件 | `stream.on('error')`、`socket` | 挂 `once('error')` | **进程崩溃** |

第四条最容易出事：EventEmitter 约定 `error` 事件没有监听器时，会抛出该错误；如果它在异步边界之后触发，就变成了未捕获异常。对一个流挂 `data` 而忘记 `error`，一个磁盘错误就能让整个进程退出。

```js title="error-event.mjs"
import { EventEmitter, once } from 'node:events';

const bus = new EventEmitter();
// 只要有这一个兜底，错误就不会变成未捕获异常
bus.on('error', (err) => console.error('bus error:', err.message));

bus.emit('error', new Error('disk full'));

// Promise 化的事件等待：用 once 等待时，内部会替你挂 error 监听
const socket = new EventEmitter();
const waiting = once(socket, 'ready');
socket.emit('error', Object.assign(new Error('refused'), { code: 'ECONNREFUSED' }));
try {
  await waiting;
} catch (err) {
  console.error('caught via once:', err.code);
}
```

注意 `events.once` 在等待某个事件时，会自动把 `error` 事件转成 Promise 的 reject。所以用 `once`、`pipeline`、`finished` 的地方天然安全；自己手写 `new Promise` 包事件的地方不是。

## uncaughtException 与 unhandledRejection

进程级有两个兜底钩子，都极其容易被误用。

- `uncaughtException`：同步代码或事件回调里抛出的、没人接的异常。触发时进程状态已经**不可信**——可能半个事务没提交、半个响应没写、内部队列处于中间态。
- `unhandledRejection`：某个 Promise 被 reject 后没人处理。Node.js 15 起，默认行为是把它当作未捕获异常终止进程（`--unhandled-rejections=throw` 是默认值），不再只是打印警告。

所以正确的用法只有一个：**记录现场，然后尽快退出，交给进程管理器重启**。

```js title="crash-handler.mjs"
import { closeLogger, flushAll } from './logger.mjs';

function fatal(kind, err) {
  // 只做同步的、最快能完成的记录，然后退出
  console.error(JSON.stringify({
    at: new Date().toISOString(),
    pid: process.pid,
    kind,
    message: err?.message,
    stack: err?.stack,
  }));
  // 先用 exitCode 标出异常，再给一个短暂的窗口把日志刷出去
  process.exitCode = 1;
  const timer = setTimeout(() => process.exit(1), 1000);
  timer.unref();
  closeLogger().finally(() => {
    clearTimeout(timer);
    process.exit(1);
  });
}

process.on('uncaughtException', (err) => fatal('uncaughtException', err));
process.on('unhandledRejection', (reason) => fatal('unhandledRejection', reason));

// 示例：故意抛出一个没人接的 Promise 拒绝
Promise.reject(new Error('db connection lost'));
```

::: danger 不要在 uncaughtException 里「恢复服务」
把 `uncaughtException` 当 `try/catch` 用、打印之后继续接请求，是生产事故的常见来源：内存可能已经不一致，锁可能没释放，定时器可能重复。渲染进程可以这样苟住，服务端不行。唯一的例外是「记录完就退出」或者「在这里做最后的清理」。
:::

在开发环境用 `--trace-warnings` 能看清警告来源，用 `--throw-deprecation` 让废弃 API 的警告直接抛错，逼自己尽早修掉。

```bash title="dev-flags.sh"
# 警告带上完整调用栈，方便定位是谁在调过时 API
node --trace-warnings server.mjs

# 使用废弃 API 直接抛错，适合在 CI 里跑一遍
node --throw-deprecation server.mjs
```

## 优雅退出：把 SIGTERM 变成一次干净的交接

容器编排平台发 SIGTERM，意思是「我要停你了，请自己收尾」；SIGINT 是 Ctrl+C。默认行为是立即退出，在途请求和数据库事务全部腰斩。正确顺序是：

1. 停止接收新请求（`server.close()`）。
2. 等已经在处理的请求完成，给一个截止时间。
3. 关闭连接池、消息队列消费者、缓存客户端。
4. 退出；超时则强制退出。

```js title="graceful.mjs"
import { createServer } from 'node:http';
import { setTimeout as sleep } from 'node:timers/promises';

const SHUTDOWN_TIMEOUT = 15_000;
let shuttingDown = false;

const server = createServer(async (req, res) => {
  if (shuttingDown) {
    res.writeHead(503, { 'retry-after': '5' }).end('shutting down');
    return;
  }
  if (req.url === '/slow') await sleep(1200);
  res.writeHead(200, { 'content-type': 'text/plain' }).end('ok');
});

server.listen(3000, () => console.log('listening on 3000'));

// 模拟两个需要收尾的资源
const resources = {
  async closeDb() {
    await sleep(50);
    console.log('db pool closed');
  },
  async closeQueue() {
    await sleep(50);
    console.log('queue consumer stopped');
  },
};

async function shutdown(signal) {
  if (shuttingDown) return;
  shuttingDown = true;
  console.log(`${signal} received, draining...`);

  // 兜底：15 秒还没退干净就强制退出，避免被 SIGKILL 打断
  const forceTimer = setTimeout(() => {
    console.error('graceful shutdown timed out, forcing exit');
    process.exit(1);
  }, SHUTDOWN_TIMEOUT);
  forceTimer.unref();

  try {
    // 停止接受新连接，等所有在途请求结束（含 keep-alive 空闲连接）
    await new Promise((resolve, reject) => {
      server.close((err) => (err ? reject(err) : resolve()));
      // Node 18.2+：主动断开空闲的 keep-alive 连接，否则 close 会一直等
      server.closeIdleConnections();
    });
    console.log('http server closed');
    await Promise.all(Object.values(resources).map((fn) => fn()));
    console.log('shutdown complete');
    process.exit(0);
  } catch (err) {
    console.error('shutdown error:', err);
    process.exit(1);
  }
}

process.on('SIGTERM', () => shutdown('SIGTERM'));
process.on('SIGINT', () => shutdown('SIGINT'));
```

两个关键细节：一是 `server.close()` 只停止监听新连接，**已有的 keep-alive 连接不会自己断开**，不调 `closeIdleConnections()` 就可能一直等到编排平台的 `terminationGracePeriodSeconds` 结束；二是必须有个 `unref()` 的超时定时器兜底，否则某个资源卡死，你会被 SIGKILL，日志来不及写。

`server.closeAllConnections()` 更激进，会直接断掉正在处理的连接，通常只在关闭流程最后才用，或者用于立即下线场景（配合返回 503）。

::: warn 信号监听会覆盖默认行为
一旦给 SIGTERM 挂了处理器，进程就不会再自动退出了，退出完全由你的代码负责。忘了调用 `process.exit` 或让事件循环自然结束，结果就是「发了信号没反应」，只能等 SIGKILL。测试时务必跑一遍。
:::

## process.exit 与退出码

`process.exit(code)` 是**立即终止**，不等待任何待执行的 I/O。它最常惹的祸是截断 stdout：`console.log` 写到管道时是异步的，`process.exit()` 会在数据真正写出去之前杀掉进程，容器日志里就少了最后几行。

```js title="exit-vs-exitCode.mjs"
import { createServer } from 'node:http';

const server = createServer((req, res) => res.end('ok')).listen(3000);

// 坏：exit 会立即终止，写到管道里的日志可能还没落地
console.log('shutting down...');
process.exit(0);

// 好：只设置退出码，让事件循环自然结束，输出会完整 flush
// console.log('shutting down...');
// server.close();
// process.exitCode = 0;
```

规则很简单：**大部分情况用 `process.exitCode`**，让 Node.js 在事件循环空掉后自己退出；只有确定同步的收尾已经写完、或者需要从信号处理器里退出时，才用 `process.exit()`，并且尽量在 `process.stdout.write(..., cb)` 的回调之后。

退出码是有约定的：`0` 成功，`1` 未捕获异常或一般失败，`2` 命令行用法错误，`128 + 信号编号` 表示被信号杀死（SIGTERM 是 143，SIGINT 是 130）。把 `0` 和 `1` 分清楚，编排平台和 CI 才知道该不该重启或重跑。

```js title="cli-exit.mjs"
import { readFile } from 'node:fs/promises';

const file = process.argv[2];
if (!file) {
  console.error('用法: node cli-exit.mjs <file>');
  process.exitCode = 2;
} else {
  try {
    const text = await readFile(file, 'utf8');
    process.stdout.write(text);
  } catch (err) {
    console.error(`读取失败: ${err.code} ${file}`);
    process.exitCode = 1;
  }
}
// 函数走到这里，事件循环自然清空，Node.js 以 exitCode 退出
```

子进程这边，`child_process` 的 `error` 事件、`'exit'` 事件和 `'close'` 事件要分清楚：`exit` 在子进程结束时触发，`close` 在标准输入输出全部关闭后触发，通常以 `close` 为准；`spawn` 找不到可执行文件时不走 `exit`，而是直接发 `error`（`ENOENT`）。

```js title="run-child.mjs"
import { spawn } from 'node:child_process';

const child = spawn('node', ['-e', 'process.exit(3)'], { stdio: 'inherit' });

child.on('error', (err) => console.error('spawn failed:', err.code));
child.on('exit', (code, signal) => {
  // code 为 null 表示被信号杀死，此时看 signal
  console.log('child exit', code, signal);
  if (signal) process.exitCode = 128;
  else if (code !== 0) process.exitCode = code;
});
```

## 错误上报与对外暴露

日志和响应是两条线，**日志要全，响应要窄**。

- 日志里记 `name`、`code`、`message`、`stack`、`cause` 链、`traceId`、用户标识、请求路径，这些都是排查用的。
- 响应里只给用户看「出错了」，加一个 `requestId` 方便对日志，绝不把 `stack`、SQL、内部路径返给客户端。
- 业务错误（校验失败、资源不存在、权限不足）用 4xx 且有明确提示；只有真正的意外才是 500。把两者混在一起，监控就失去意义。

```js title="http-error.mjs"
import { createServer } from 'node:http';
import { randomUUID } from 'node:crypto';
import { AppError } from './app-error.mjs';

function sendError(res, err, requestId) {
  if (err instanceof AppError) {
    // 业务错误：状态码与文案都可以告诉用户
    res.writeHead(err.status, { 'content-type': 'application/json' });
    res.end(JSON.stringify({ code: err.code, message: err.message, requestId }));
    return;
  }
  // 未知错误：对外只给通用文案，细节进日志
  res.writeHead(500, { 'content-type': 'application/json' });
  res.end(JSON.stringify({ code: 'INTERNAL', message: '服务器错误', requestId }));
}

createServer(async (req, res) => {
  const requestId = randomUUID();
  const started = Date.now();
  try {
    if (req.url === '/boom') throw new Error('database exploded at /var/db/order.sql');
    res.writeHead(200).end(`ok ${requestId}`);
  } catch (err) {
    // 日志带全量信息，响应带 requestId
    console.error(JSON.stringify({
      requestId,
      path: req.url,
      ms: Date.now() - started,
      name: err.name,
      code: err.code,
      message: err.message,
      stack: err.stack,
    }));
    sendError(res, err, requestId);
  }
}).listen(3000);
```

::: key 500 不是「所有错误」的默认值
客户端传错参数、访问不存在的资源、没有权限，都是 4xx；只有服务自身的 bug 或依赖崩溃才是 5xx。5xx 应该触发告警，4xx 不应该。这个边界画歪了，告警要么天天响要么没人看。
:::

## 小结

- 判断错误要看 `code` 而不是 `message`，自定义错误类带上 `name`、`code`、`status` 和 `cause`。
- 错误有四条通道：同步 throw、回调 err、Promise reject、`error` 事件；最后一条没人监听就会让进程崩溃。
- `uncaughtException` 只用来记录和善后，不要在里面继续服务；`unhandledRejection` 在 Node.js 15 起默认终止进程。
- 优雅退出：停新请求（`server.close` + `closeIdleConnections`）、等清理、关资源、超时强制退出。
- 优先用 `process.exitCode` 让进程自然结束；`process.exit()` 会截断异步写入的 stdout。
- 退出码 0 与 1 的语义要分清楚，子进程看 `exit` 的 `code` 和 `signal`，`spawn` 失败走 `error` 事件。
- 日志记全量（含 stack、cause、traceId），响应只给通用文案和 `requestId`；业务错误是 4xx，意外才是 5xx。
