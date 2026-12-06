线上服务突然每隔几秒就卡顿一次，`p99` 延迟从 40ms 跳到 2s，重启就好了，过一会儿又复发。多数时候这不是内存问题，而是某一个同步操作把 event loop（事件循环）堵住了——整个 JavaScript 主线程都在等它，其余请求只能排队。

Node.js 的并发模型并不神秘：一条 JavaScript 主线程、一个 event loop、一个由 libuv 管理的线程池，再加上操作系统提供的事件通知机制。搞懂这四者的分工，你就能解释绝大多数「为什么慢」「为什么顺序不对」「为什么没能用满 CPU」的问题。

## 一条主线：调用栈、libuv、线程池与回调队列

先建立一张全景图。左侧是你写的 JavaScript，中间是 libuv（一个跨平台的异步 IO 库，Node.js 的底层依赖），右侧是真正干活的地方。

```text title="runtime-model.txt"
  JS 主线程             libuv              操作系统 / 线程池
+-------------+                        +-------------+
| 你的代码     |  submit    +---------+ | 线程池(默认4)|
| call stack  | ---------> | 事件循环 | | fs / dns    |
|  parse /    |            | 六个阶段 | | crypto/zlib |
|  execute    | <--------- | 回调队列 | +-------------+
+-------------+  回调入队   +---------+       ^
      ^                        |              |
      |                        +-------------> 文件 IO
      |  每个阶段切换前：先清空 nextTick 队列，再清空微任务
      +-----------------------------------------------
```

一句话：JavaScript 只在主线程里执行，而且一次只执行一个任务；所有会等待的事情（读文件、查 DNS、加密、网络收发）都交给 libuv 或内核，等结果就绪后，libuv 把回调塞进队列，主线程空了就取出来执行。所谓「非阻塞」，指的是主线程不去等，而不是事情不用等。

## event loop 的六个阶段

libuv 的一轮循环（tick）按固定顺序经过六个阶段。每个阶段有自己的回调队列，队列空或达到数量上限就进入下一个阶段。

```text title="phases.txt"
  ┌───────────────────────────┐
  │         timers            │  setTimeout / setInterval 到期的回调
  ├───────────────────────────┤
  │     pending callbacks     │  上一轮延迟的系统回调，如 TCP 错误 EREFUSED
  ├───────────────────────────┤
  │      idle / prepare       │  仅内部使用，不直接暴露给用户代码
  ├───────────────────────────┤
  │           poll            │  收网络 IO、执行 IO 回调，没有定时器时会在这里等
  ├───────────────────────────┤
  │           check           │  setImmediate 的回调
  ├───────────────────────────┤
  │      close callbacks      │  socket.on('close') 之类的关闭回调
  └───────────────────────────┘
```

- timers：执行到期的 `setTimeout`、`setInterval` 回调。注意毫秒数只是下限，不是精确时间；到了这里也要等前一个阶段的回调跑完。
- pending callbacks：处理上一轮被推迟的系统级回调，比如 TCP 连接被拒时的 `ECONNREFUSED` 错误回调。平时很少感知到它。
- idle / prepare：libuv 内部使用的钩子阶段，没有用户 API。名字里带 idle，但并不是「空闲时才执行」。
- poll：整个模型的心脏。它先计算该等多久，然后等待新的事件（新连接、可读数据）；有新事件就把回调执行完；同时检查有没有到期的定时器。
- check：执行 `setImmediate` 的回调。放在这里是为了让 IO 回调之后能立即插入任务。
- close callbacks：执行 `close` 事件对应的回调，比如 `socket.destroy()` 之后触发的那次。

「什么时候会阻塞」的答案，对每个阶段都一样：**该阶段里的回调只要执行时间过长，整个循环就停在那里**。没有哪个阶段能并行执行两段用户代码。

::: key 每轮循环的固定顺序
一轮的顺序可以粗略记成：timers → pending → idle/prepare → poll → check → close → 回到 timers。但在每个回调执行完、以及每个阶段切换之前，运行时都会插入两件事：先清空 `process.nextTick` 队列，再清空微任务队列。
:::

## 微任务与 process.nextTick

微任务（microtask）在同步代码执行完之后、以及每个宏任务（timers、IO、`setImmediate` 等）执行完之后立即清空。`process.nextTick` 是 Node.js 独有的队列，优先级比微任务还高。

```js title="order-nexttick.mjs"
console.log('1 script');

queueMicrotask(() => console.log('4 microtask'));
Promise.resolve().then(() => console.log('5 promise'));

process.nextTick(() => console.log('2 nextTick'));
process.nextTick(() => {
  console.log('3 nextTick nested');
  process.nextTick(() => console.log('6 nextTick from nextTick'));
});

setTimeout(() => console.log('7 timeout'), 0);

// 输出：1 2 3 6 4 5 7
```

`nextTick` 队列被清空时，如果在里面又调用了 `process.nextTick`，新任务会被直接插到当前队列尾部，本轮继续执行，不会排队到下一轮。**坑在这里**：无限递归地调用 `process.nextTick` 会让事件循环永远进不了 poll 阶段，IO 和定时器全部饿死，而 `setImmediate` 的递归调用至少还能让出控制权。

## 三组经典题：输出顺序

题一：`setTimeout(fn, 0)` 和 `setImmediate(fn)` 在顶层谁先？

```js title="order-top.mjs"
setTimeout(() => console.log('timeout'), 0);
setImmediate(() => console.log('immediate'));

// 这里的结果不确定，取决于进程启动耗时是否超过 1ms：
// 初始化慢时是 immediate → timeout，快时是 timeout → immediate。
```

原因：`setTimeout` 的 0 实际会被夹到 1ms。进入 timers 阶段时，如果这 1ms 已经过去，定时器就先执行；否则 timers 阶段直接跳过，去 check 阶段执行 `setImmediate`。所以脚本顶层的对比本身就是个陷阱，**别拿它判断顺序**。

题二：放进 IO 回调里，结果就是确定的。

```js title="order-in-io.mjs"
import { readFile } from 'node:fs';

readFile(import.meta.filename, () => {
  setTimeout(() => console.log('timeout'), 0);
  setImmediate(() => console.log('immediate'));
});

// 稳定输出：immediate → timeout
```

IO 回调在 poll 阶段执行，执行完这一轮必然先到 check 阶段（`setImmediate`），才在下一轮回到 timers 阶段。这就是「在 IO 之后再插队」的含义，也是 `setImmediate` 的设计初衷。

题三：`nextTick` 与 Promise 混在一起。

```js title="order-mixed.mjs"
setImmediate(() => {
  console.log('immediate');
  process.nextTick(() => console.log('immediate: nextTick'));
  Promise.resolve().then(() => console.log('immediate: promise'));
});

setTimeout(() => console.log('timeout'), 0);

// 输出：timeout → immediate → immediate: nextTick → immediate: promise
```

`setImmediate` 回调结束后，先清 `nextTick` 队列，再清微任务队列，然后才进入 close callbacks。记住「同步 → nextTick → 微任务 → 下一个宏任务」这条线，绝大多数顺序题都能推出来。

## libuv 线程池：谁在真正并行

libuv 自带一个线程池，默认 **4** 个线程，可以用环境变量 `UV_THREADPOOL_SIZE` 调整（一般设到 CPU 核数和 64 之间，最大 1024）。它负责那些在大多数平台上没有「非阻塞版本」的系统调用：

- 文件系统：`fs.readFile`、`fs.writeFile`、`fs.stat` 等（它们在回调接口背后走的就是线程池）。
- `dns.lookup`：调用 `getaddrinfo`，这是阻塞的；而 `dns.resolve*` 走网络，不进线程池。
- `crypto`：`pbkdf2`、`scrypt`、`randomBytes`、`generateKeyPair` 等 CPU 密集的加密操作。
- `zlib`：`zlib.gzip` 等压缩解压。

网络 IO 不进线程池：在 Linux 上用 epoll、macOS 上用 kqueue、Windows 上用 IOCP，都是内核的事件通知机制，由 libuv 的一个 IO 线程轮询。

::: warn 线程池不是越大越好
线程池 4 个线程被 4 个慢任务占满时，第 5 个 `fs.readFile` 会一直排队，看起来像是「异步变同步」了。常见场景是一个接口并发做 10 次 `crypto.pbkdf2`，注册和登录一起被打慢。排查时用 `UV_THREADPOOL_SIZE=8` 对比一下就很明显。
:::

用一个实验直观感受一下：并发发起 8 个 `crypto.pbkdf2`，然后打印先后完成顺序。

```js title="pool-demo.mjs"
import { pbkdf2 } from 'node:crypto';

// 每个异步 pbkdf2 都会占用一个线程池线程，跑满 4 个后新的只能排队
const started = Date.now();
const jobs = Array.from({ length: 8 }, (_, i) =>
  new Promise((resolve) => {
    pbkdf2('password', 'salt', 310000, 32, 'sha256', () =>
      resolve({ i, ms: Date.now() - started }),
    );
  }),
);

for (const { i, ms } of await Promise.all(jobs)) {
  console.log(`task ${i} done at ${ms}ms`);
}
// 前 4 个大约同时完成，后 4 个又晚一个批次
```

::: tip 什么时候该动 UV_THREADPOOL_SIZE
先测：如果大量 `fs` 或 `crypto` 操作的耗时随并发线性变长而 CPU 没跑满，就是线程池排队。再改：`UV_THREADPOOL_SIZE=8 node server.mjs` 重新跑压测对比。网络服务本身用不到线程池，调它只对文件、加密、压缩类负载有效。
:::

## 什么在阻塞事件循环

写 Node.js 服务最值钱的一条经验：**主线程上不做事，只调度事**。下面几类是线上最常见的堵塞来源，以及各自的替代方案。

| 阻塞来源 | 症状 | 替代方案 |
| --- | --- | --- |
| 同步 fs（readFileSync、existsSync） | 请求期间磁盘 IO 越长越慢 | `node:fs/promises`，或启动时一次性加载 |
| 同步计算（大数组 map、加解密、图片处理） | CPU 打满、事件循环延迟升高 | worker_threads 或 child_process |
| 巨型 `JSON.parse` | 单次卡顿几十到几百毫秒 | 流式解析（`stream-json`）、拆批、放 worker |
| 正则灾难性回溯 | 特定输入下无限卡死 | 收紧正则、用 `re2` 等线性引擎、限制输入长度 |
| 日志同步写（`writeSync`、同步 `console.log`） | 每次写日志都卡一下 | 异步 logger（pino）或写 stdout 交给进程管理器 |
| 同步 `dns.lookup` 循环 | 批量解析域名时缓慢 | `dns.promises.resolve`、批量并发加限流 |

最隐蔽的是「同步计算」：一段 200ms 的 `for` 循环，在单核上看起来没什么，在高并发下会让每秒本来能处理 5000 个请求的服务降到 5 个。

```js title="measure-lag.mjs"
// 用 setInterval 的漂移量估算事件循环的阻塞程度
let last = Date.now();
setInterval(() => {
  const now = Date.now();
  const drift = now - last - 100;
  last = now;
  if (drift > 20) console.log(`event loop lag: ${drift}ms`);
}, 100).unref();

// 一次 150ms 的同步计算，会立刻被这条监控抓出来
const until = Date.now() + 150;
while (Date.now() < until) {}
```

线上一般用 [eventloop-lag](https://github.com/naugtur/node-eventloop-lag) 或 `perf_hooks` 的 `monitorEventLoopDelay()` 做同样的事，把均值、最大值暴露成指标。**坑在这里**：这个监控只能告诉你「堵了多少」，定位到「谁堵的」要靠 `--prof` 或 CPU profile，见第 18 章。

## 单线程不等于只用一个 CPU

「Node.js 是单进程单线程」是个流传很广的误解。准确说法是：**一个 Node.js 进程只有一条 JavaScript 主线程**，但一个进程可以用满多个核心，也可以起多个进程。

| 手段 | 本质 | 适合 |
| --- | --- | --- |
| cluster | 多个进程共享一个端口，每进程独立主线程 | 网络服务横向吃满多核，最简单 |
| worker_threads | 同一进程内的多线程，用 `MessagePort` 通信 | CPU 密集计算、共享少量内存（`SharedArrayBuffer`） |
| child_process | 独立进程，可以是别的语言写的程序 | 调用外部命令、隔离崩溃、跑 Python 脚本 |
| `node --run` + 多实例容器 | 部署层面多副本 | Kubernetes 下的标准做法 |

决策很简单：要处理更多 HTTP 请求，用 cluster 或多副本；要把一段重计算挪出主线程，用 worker_threads；要执行外部程序，用 child_process。三者的 API 细节都在第 10 章。

```js title="lag-worker.mjs"
import { Worker } from 'node:worker_threads';

// 主线程：空转 100ms，worker 同时做重计算，事件循环不受影响
const worker = new Worker(
  `const { parentPort } = require('node:worker_threads');
   let sum = 0;
   for (let i = 0; i < 2e8; i++) sum += i % 7;
   parentPort.postMessage(sum);`,
  { eval: true },
);

worker.once('message', (sum) => console.log('worker result', sum));
worker.once('error', (err) => console.error('worker failed:', err));
let ticks = 0;
const timer = setInterval(() => ticks++, 10);

worker.once('exit', () => {
  clearInterval(timer);
  console.log('main thread kept running, ticks =', ticks);
});
```

## 浏览器事件循环与 Node.js 的差别

同一个 JavaScript，两边的调度规则不一样，这解释了为什么「在浏览器能跑的面试题」搬到 Node.js 上答案会变。

| 对比项 | 浏览器 | Node.js |
| --- | --- | --- |
| 循环结构 | HTML 规范定义的 task 队列 + 渲染步骤 | libuv 的六个阶段 |
| 宏任务概念 | task，每轮取一个并渲染 | 按阶段批量处理回调 |
| `setImmediate` | 只有 IE 有过，可用 `MessageChannel` 模拟 | 原生支持，在 check 阶段 |
| `process.nextTick` | 不存在 | 有，优先级高于微任务 |
| 渲染 | 每帧调用 rAF、样式与布局 | 没有渲染概念 |
| IO 与定时器顺序 | 取决于 task 来源 | 取决于所处阶段（顶层不确定，IO 内确定） |
| 长任务影响 | 掉帧、输入卡顿 | 请求延迟升高、健康检查超时 |

一个最典型的差别是：「微任务里再抛微任务」在浏览器里可能无限延长渲染，在 Node.js 里则会让 poll 阶段饿死。原理一样，后果不同。

## 小结

- JavaScript 只跑在一条主线程上，libuv 负责把等待交给线程池或内核，结果通过回调队列回到主线程。
- 六个阶段依次是 timers、pending callbacks、idle/prepare、poll、check、close callbacks；哪个阶段的回调耗时过长，整个循环就停在那里。
- 每个宏任务结束后、每个阶段切换前，先清 `process.nextTick` 队列，再清微任务队列；同步 → nextTick → 微任务 → 下一个宏任务。
- `setTimeout(0)` 与 `setImmediate` 在顶层顺序不确定，在 IO 回调内一定是 `setImmediate` 先。
- 线程池默认 4 个线程，服务 fs、`dns.lookup`、crypto、zlib；网络 IO 走 epoll / kqueue / IOCP，不占线程池。
- 同步 fs、同步计算、巨型 `JSON.parse`、灾难性回溯、同步日志是五类最常见的阻塞源，各有异步或分离的替代方案。
- 「单线程」只针对一条主线程；吃满 CPU 用 cluster 或多副本，重计算用 worker_threads，跑外部程序用 child_process。
