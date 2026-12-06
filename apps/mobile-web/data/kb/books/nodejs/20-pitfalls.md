这一章是查漏补缺用的。前半部分是真实项目里反复出现的坑，中间是面试常问的问题，最后一页是速查表。

## 20 个高频坑

### 事件循环与异步

**1. 在请求里跑同步耗时操作。** 同步 `fs`、大数组排序、`JSON.parse` 几十 MB、正则回溯，都会卡住整个进程。用 profile 找热点，搬到 worker 或异步化。

**2. 以为 `await` 会并行。** 循环里一个个 `await` 是串行的。要并发就 `Promise.all`，要限流就手写 `mapLimit` 或上 `p-limit`。

**3. 忘记 `await`。** 函数返回 Promise 但没等，错误变成 unhandledRejection，顺序也乱了。ESLint 的 `no-floating-promises` 规则能抓这类问题。

**4. `forEach` 里用 async。** `arr.forEach(async (x) => await f(x))` 不会等，外层直接往下执行。改用 `for...of`。

**5. 回调没处理错误。** 回调风格里 `if (err) return cb(err)` 漏写，错误被吞掉。全部改用 `fs/promises` 和 `await`。

### 模块与工程

**6. ESM 里 import 不写扩展名。** `import x from './a'` 在 ESM 里报 `ERR_MODULE_NOT_FOUND`，必须写 `./a.js`。

**7. CommonJS 里 `exports = {...}`。** 重新赋值不会生效，外部拿到空对象。用 `module.exports = ...`。

**8. 循环依赖。** 两个模块互相 import，CommonJS 拿到半成品。抽公共模块或改成依赖注入。

**9. 装了 `type: "module"` 的包却用 require。** 报 `ERR_REQUIRE_ESM`。用动态 `import()`，或者确认 Node 版本支持 `require(esm)`。

### 流与 Buffer

**10. 用 `readFile` 处理大文件。** 内存直接爆炸。用 `createReadStream` + `pipeline`。

**11. 没有监听流上的 `error`。** 一次读失败就变成未捕获异常，进程退出。`pipeline` 会自动处理错误，`pipe` 不会。

**12. 背压没处理。** `write()` 返回 `false` 还继续写，内存堆积。用 `pipeline`，或者监听 `drain`。

### HTTP 与服务

**13. 反向代理后面拿到的是内网 IP。** 要配 `trust proxy`（Express）或读 `X-Forwarded-For`，同时注意 `keepAliveTimeout` 要比代理长。

**14. 优雅退出没做。** `SIGTERM` 来了直接退出，进行中的请求被截断。第 16 章给了完整写法。

**15. 健康检查只查进程。** 数据库挂了还是 200。readiness 要查依赖。

### 数据库

**16. 连接池泄漏。** `getConnection` 后没有 `release`，池子几天后耗尽。用 `try/finally` 保证释放。

**17. SQL 拼接。** 注入漏洞。全部参数化。

**18. N+1 查询。** 列表接口里逐行查关联数据。用批量查询或 ORM 的 `include`。

### 线上

**19. 日志里打出敏感信息。** 密码、token、Cookie 被记录。用 `redact` 脱敏。

**20. 内存泄漏。** 全局 Map 无限增长、`emitter.on` 没移除、定时器没清理。用堆快照对比排查。

::: tip 怎么避免这些坑
靠工具而不是靠记：ESLint（`no-floating-promises`、`no-misused-promises`）、类型检查、接口测试、压测、依赖审计、CI。把检查放进流水线，比背清单有效。
:::

## 面试题

### 基础与原理

**Q：Node.js 为什么说是单线程的？如何利用多核？**

JS 执行是单线程的，但底层有 libuv 线程池处理文件、DNS、加密等；网络 IO 由内核异步通知。利用多核可以起多进程（cluster / 多副本容器），CPU 密集任务用 worker_threads。

**Q：Node.js 适合什么场景，不适合什么？**

适合 I/O 密集：API、BFF、实时通信、构建工具、CLI。不适合 CPU 密集：视频转码、大数据计算，除非拆到 worker 或独立服务。

**Q：CommonJS 和 ESM 的区别？**

CJS 运行时同步加载、导出值拷贝、`require` 可在任意位置；ESM 静态解析、导出实时绑定、支持顶层 await、路径必须带扩展名。ESM 可以导入 CJS，CJS 只能动态 import ESM。

**Q：`process.nextTick` 和 `setImmediate` 的区别？**

`nextTick` 在当前操作结束后、事件循环继续之前执行，优先级最高；`setImmediate` 在 check 阶段执行。`setTimeout(fn, 0)` 和 `setImmediate` 在顶层谁先谁后不确定，在 I/O 回调里 `setImmediate` 一定先执行。

### 事件循环

**Q：事件循环有哪些阶段？**

timers → pending callbacks → idle/prepare → poll → check → close callbacks，每两个阶段之间清空微任务队列（`process.nextTick` 优先于 Promise）。

**Q：微任务和宏任务在 Node 里怎么排？**

每个宏任务（阶段回调）执行完后，先清空 `nextTick` 队列，再清空 Promise 微任务队列，然后进入下一个阶段。

**Q：什么会让事件循环阻塞？**

同步磁盘 IO、同步计算、`execSync`、大 JSON 处理、正则灾难性回溯、CPU 密集的第三方库。监控事件循环延迟能发现。

### 异步与流

**Q：Promise.all 和 Promise.allSettled 的区别？**

`all` 任一失败立即 reject，其他任务继续跑但结果被丢弃；`allSettled` 等全部结束，返回每一项的状态，适合批量操作部分失败可接受的场景。

**Q：什么是背压？怎么处理？**

生产速度快于消费速度时，内部缓冲会无限增长。`write()` 返回 false 表示缓冲满，要等 `drain` 再写；`stream.pipeline` 会自动处理背压和错误传播。

**Q：Stream 有哪些类型？**

Readable、Writable、Duplex、Transform，另外还有 `objectMode` 的变体。常用操作：`pipeline`、`finished`、`Readable.from`。

### HTTP 与框架

**Q：Express 中间件是什么？错误中间件怎么触发？**

中间件是 `(req, res, next)` 函数，按注册顺序执行。调用 `next(err)` 会跳到下一个 4 参数的错误中间件。

**Q：Koa 的洋葱模型？**

`await next()` 之前的代码按顺序进入，之后的代码按相反顺序执行；异常可以在中间件里 try/catch 统一处理。

**Q：NestJS 的依赖注入原理？**

通过装饰器元数据（`emitDecoratorMetadata`）记录构造函数参数类型，容器在启动时按 token 解析依赖并实例化 provider。

### 性能与部署

**Q：怎么排查 Node 服务内存泄漏？**

堆快照对比（`--inspect` + Chrome DevTools）、看 `process.memoryUsage()` 趋势、排查全局缓存、事件监听器、定时器和闭包。

**Q：多进程部署要注意什么？**

内存状态不共享（缓存、限流、WebSocket 连接），定时任务会重复执行，启动时每个进程都跑一遍初始化。共享状态放 Redis。

**Q：优雅退出怎么做？**

监听 SIGTERM：停止接收新连接（`server.close`）、等待在途请求完成、关闭数据库连接池、超时兜底强制退出。

**Q：Node.js 在生产环境用单进程还是多进程？**

容器化环境用单进程多副本，由编排层扩缩容；传统单机用 PM2 cluster 或 cluster 模块。

## 速查表

### 常用内置模块

| 模块 | 用途 |
| --- | --- |
| `node:fs/promises` | 异步文件操作 |
| `node:path` | 路径拼接与解析 |
| `node:http` / `node:https` | HTTP 服务 |
| `node:stream` / `node:stream/promises` | 流与 `pipeline` |
| `node:events` | EventEmitter、`once` |
| `node:crypto` | 哈希、随机数、UUID |
| `node:child_process` | 子进程 |
| `node:worker_threads` | 工作线程 |
| `node:cluster` | 多进程共享端口 |
| `node:os` | 系统信息 |
| `node:url` | URL 解析、`fileURLToPath` |
| `node:util` | `promisify`、`parseArgs`、`inspect` |
| `node:assert` | 断言（测试） |
| `node:test` | 内置测试运行器 |
| `node:readline` | 逐行读取、交互 |
| `node:perf_hooks` | 性能计时、`monitorEventLoopDelay` |
| `node:async_hooks` | `AsyncLocalStorage` |
| `node:timers/promises` | `setTimeout` 的 Promise 版 |

### 事件循环顺序

| 顺序 | 内容 |
| --- | --- |
| 1 | 同步代码（调用栈） |
| 2 | `process.nextTick` 队列 |
| 3 | Promise 微任务队列 |
| 4 | 进入事件循环阶段：timers → pending → poll → check → close |
| 5 | 每个阶段回调之间再清空 2、3 |

### 常用命令

```bash title="命令速查"
node --version
node --watch app.js
node --env-file=.env app.js
node --inspect app.js
node --test
node --cpu-prof app.js
npm ci
npm run <script>
npm audit
npx <pkg>
```

### 目录结构

```text title="典型结构"
src/
  index.js          入口：启动与信号处理
  app.js            组装应用
  routes/
  services/
  lib/              日志、配置、错误
  db/
test/
.env.example
package.json
```

### 依赖清单（一个中等服务）

```json title="package.json（示例）"
{
  "dependencies": {
    "express": "^5.1.0",
    "pino": "^9.5.0",
    "zod": "^3.24.0",
    "helmet": "^8.0.0",
    "mysql2": "^3.11.0"
  },
  "devDependencies": {
    "typescript": "^5.9.0",
    "@types/node": "^24.0.0",
    "eslint": "^9.0.0"
  }
}
```

## 写在最后

Node.js 的知识点其实不多，难的是把「事件循环 → 异步 → 流 → 错误处理 → 服务 → 部署」这条线贯通。如果你能独立完成下面这件事，这份手册的内容就算真正掌握了：

> 用 Node.js 写一个带数据校验、数据库、认证、日志、接口测试、Docker 部署、优雅退出的服务，并且能说清每个设计选择的理由。

从第 1 章读到这里，你已经有了全部素材。剩下的就是动手。
