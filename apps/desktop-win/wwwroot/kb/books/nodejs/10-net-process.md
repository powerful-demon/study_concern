## 一个进程如何跟世界打交道

Node.js 进程对外只有几种东西：套接字、文件描述符、子进程、线程，以及环境变量和工作目录。HTTP 服务出问题时，90% 的排查最后会落在这一层——连接没关、子进程没回收、CPU 打满、DNS 慢了一秒。这一章把 `net`、`dgram`、`dns`、`child_process`、`cluster`、`worker_threads`、`os`、`process`、`crypto` 串起来，重点不是 API 列表，而是每样东西**什么时候该用、什么时候绝不能用**。

:::
note 环境说明
示例为 ESM（`.mjs`），全部基于 Node.js 24 LTS。`net`、`dgram`、`dns` 都有回调与 Promise 两套接口，下文统一用 `node:dns/promises` 与 `node:net` 的回调，保持一致。
:::

## TCP：粘包与拆包

`node:net` 是原始 TCP。它给你字节流，不给你消息。很多人第一次写 TCP 协议时都会踩同一个坑：客户端连着发两条 `hello`、`world`，服务端可能一次收到 `helloworld`，也可能分三次收到 `hel`、`low`、`orld`。**TCP 是字节流，不是消息流**，这是协议本身决定的，不是 Node 的问题。

解决方式只有两种：给每条消息加长度前缀（二进制友好，protobuf、Redis 协议都这么做），或者用分隔符（文本友好，`\n`、`\r\n`）。

```js title="tcp-server.mjs"
import { createServer } from 'node:net';

const server = createServer((socket) => {
  socket.setNoDelay(true);   // 小包频繁交互时关掉 Nagle
  socket.setTimeout(30_000); // 空闲 30 秒断开

  let buf = Buffer.alloc(0);
  socket.on('data', (chunk) => {
    buf = Buffer.concat([buf, chunk]);
    // 协议：4 字节大端长度 + UTF-8 正文
    while (buf.length >= 4) {
      const len = buf.readUInt32BE(0);
      if (buf.length < 4 + len) break; // 半包，等下一块
      const payload = buf.subarray(4, 4 + len).toString('utf8');
      buf = buf.subarray(4 + len);     // 注意：subarray 是视图不是拷贝
      handleMessage(socket, payload);
    }
  });

  socket.on('timeout', () => socket.destroy());
  socket.on('error', () => socket.destroy()); // 不监听 error 会直接崩进程
});

function handleMessage(socket, text) {
  socket.write(frame(`echo:${text}`));
}

function frame(text) {
  const body = Buffer.from(text, 'utf8');
  const head = Buffer.alloc(4);
  head.writeUInt32BE(body.length, 0);
  return Buffer.concat([head, body]);
}

server.listen(4000, () => console.log('tcp://localhost:4000'));
```

坑在这里：上面代码每次 `data` 都 `Buffer.concat`，长连接上大消息会不断拷贝，**缓冲区必须设上限**（比如 1MB 或协议规定最大帧长），否则一个慢速发大包的客户端能让进程内存线性增长。`buf.subarray` 返回的是原 Buffer 的视图，原 Buffer 被保留住不释放，如果消息大小不比缓冲区小，改用 `Buffer.from()` 拷贝更安全。

客户端与重连策略：

```js title="tcp-client.mjs"
import { connect } from 'node:net';

let conn;
let attempt = 0;

function start() {
  conn = connect({ host: '127.0.0.1', port: 4000, timeout: 2000 });
  conn.on('connect', () => {
    attempt = 0;           // 成功后退避归零
    conn.write('ping');
  });
  conn.on('data', (d) => console.log('recv', d.toString()));
  conn.on('timeout', () => conn.destroy());
  conn.on('error', () => {});
  conn.on('close', scheduleRetry);
}

// 指数退避 + 抖动，避免服务恢复时所有客户端同时重连
function scheduleRetry() {
  const base = Math.min(30_000, 500 * 2 ** attempt++);
  const delay = base / 2 + Math.random() * (base / 2);
  setTimeout(start, delay);
}

start();
```

重连必须满足三点：**指数退避**（别 100ms 重试一次）、**随机抖动**（避免惊群）、**可取消**（进程要退出时 `clearTimeout` 并跳过重连）。直接 `setInterval(reconnect, 1000)` 的代码在服务宕机十分钟后会产生几百个并发连接和一堆重复日志。

## UDP 与 DNS

`node:dgram` 是无连接的数据报：一次 `send` 对应一个完整数据包，没有粘包，但可能丢、可能乱序、没有流控。适合日志采集、指标上报、局域网发现、DNS 这类「丢一条无所谓」的场景。用 TCP 做这些等于给自己找麻烦。

```js title="udp.mjs"
import { createSocket } from 'node:dgram';

const server = createSocket('udp4');
server.on('message', (msg, rinfo) => {
  console.log(`from ${rinfo.address}:${rinfo.port} ->`, msg.toString());
  server.send('pong', rinfo.port, rinfo.address); // 发回给来源
});
server.bind(41234, () => console.log('udp://0.0.0.0:41234'));
```

```js title="udp-client.mjs"
import { createSocket } from 'node:dgram';

const client = createSocket('udp4');
client.send('ping', 41234, '127.0.0.1', (err) => {
  if (err) throw err;
});
client.on('message', (msg) => {
  console.log('reply', msg.toString());
  client.close();
});
// 注意：UDP send 不保证送达，要有超时兜底
setTimeout(() => client.close(), 1000).unref();
```

`node:dns` 里最容易混淆的是 `lookup` 与 `resolve`：

| 方法 | 实际走什么 | 返回什么 | 适用场景 |
| --- | --- | --- | --- |
| `dns.lookup` | 操作系统解析器（`getaddrinfo`），在 libuv 线程池里跑 | 单个地址 + `family` | 连接服务器，与 `curl`、浏览器行为一致 |
| `dns.resolve` | 直接发 DNS 查询给配置的解析器 | 记录数组（A/AAAA/MX/TXT…） | 查 MX、TXT、验证域名归属 |
| `dns.resolve4` | 同上，只查 A 记录 | `['1.2.3.4']` | 需要全部 IP、自己做负载均衡或健康检查 |
| `dns.reverse` | PTR 查询 | 主机名数组 | 日志里把 IP 反查成域名 |

差别在于行为：`lookup` 走 `/etc/hosts` 与 nsswitch 配置（容器里会读 CoreDNS），`resolve` 不走。`lookup` 会占线程池线程（默认 `UV_THREADPOOL_SIZE=4`），高并发连接域名时会和文件 IO 抢线程，**连接数很高的服务应该用 `resolve` 拿到 IP 再传给 `net.connect` 的 `lookup` 选项**，或者直接用 `undici` 的 `Agent` 预热连接。

```js title="dns-example.mjs"
import dns from 'node:dns/promises';
import { lookup as osLookup } from 'node:dns/promises';

const { address, family } = await osLookup('example.com'); // getaddrinfo
console.log(address, family);

const ips = await dns.resolve4('example.com'); // 纯 DNS 查询
console.log(ips);

const mx = await dns.resolveMx('gmail.com');
console.log(mx.map((m) => `${m.priority} ${m.exchange}`).join('\n'));
```

DNS 默认没有超时控制，`resolve` 会按系统的 `resolv.conf` 重试，最坏能拖上十几秒。稳妥的写法是 `dns.resolve4(host, { ttl: true })` 加自己的 `Promise.race` 超时，并把结果缓存起来（进程内 LRU 或本地 `dnsmasq`）。

## child_process：四种方式选一个

| API | 是否走 shell | 输入输出 | 适合 |
| --- | --- | --- | --- |
| `exec` | 是 | 缓冲成字符串，有 `maxBuffer` 上限 | 执行简单命令并拿输出，**不要拼用户输入** |
| `execFile` | 否 | 参数数组，缓冲输出 | 调用单个可执行文件，参数由数组传入 |
| `spawn` | 默认否 | 流式 stdout/stderr/stdin | 长输出、长时间运行、需要背压 |
| `fork` | 否（起 Node） | 额外提供 IPC 通道 | 起另一个 Node 进程并用 `send()` 通信 |

命令行工具、图片压缩、`ffmpeg` 转码一律用 `spawn` 或 `execFile`。`exec` 的致命问题是它把字符串交给 `/bin/sh -c`，用户输入里任何一个 `;`、`&&`、`$(...)` 都变成命令。

```js title="safe-exec.mjs"
import { execFile, spawn } from 'node:child_process';
import { promisify } from 'node:util';

const execFileP = promisify(execFile);

// 反例：exec(`convert ${userInput} out.png`)  —— userInput 里可以写 "; rm -rf /"
// 正例：参数走数组，shell 根本不参与
const { stdout } = await execFileP('git', ['rev-parse', 'HEAD'], {
  shell: false,
  cwd: '/srv/app',
  timeout: 5000,
  maxBuffer: 1024 * 1024,
  env: { PATH: process.env.PATH }, // 只给必要的环境变量
});

// 长输出 / 需要流式处理：spawn + 管道
async function thumbnail(src, dst) {
  const ff = spawn('ffmpeg', ['-i', src, '-vf', 'scale=320:-1', dst], {
    stdio: ['ignore', 'ignore', 'pipe'],
  });
  let stderr = '';
  for await (const chunk of ff.stderr) stderr += chunk;
  const code = await new Promise((resolve) => ff.on('close', resolve));
  if (code !== 0) throw new Error(`ffmpeg 退出码 ${code}: ${stderr.slice(-400)}`);
}
```

`close` 与 `exit` 不一样：`exit` 在进程退出时触发，`close` 在所有 stdio 流都关闭后才触发，拿全部输出就用 `close`。另外，`spawn` 的 `stdio: 'inherit'` 会把子进程输出直接接到父进程，适合 CLI，不适合服务。

::: danger 三个必设的子进程参数
`timeout`（超时后发 SIGTERM，`killSignal` 之后升级 SIGKILL）、`maxBuffer`（`exec`/`execFile` 的输出上限，默认 1MB，超了直接杀）、`env`（默认继承全部环境变量，会把 `AWS_SECRET_ACCESS_KEY` 之类的秘密传给第三方工具）。还有一个：在容器里执行外部命令前确认该二进制存在，`ENOENT` 错误要捕获。
:::

## cluster：共享端口的多进程

Node 单线程，想用满多核，`cluster` 是最早的答案。主进程 `fork` 出多个 worker，都 `listen` 同一个端口——内核通过 `SO_REUSEPORT` 或主进程转发来分发连接。

```js title="cluster.mjs"
import cluster from 'node:cluster';
import { createServer } from 'node:http';
import os from 'node:os';

if (cluster.isPrimary) {
  const count = Number(process.env.WEB_CONCURRENCY) || os.availableParallelism();
  for (let i = 0; i < count; i++) cluster.fork();

  // 重启策略：短时间反复崩溃说明有系统性问题，不要无限重启
  const crashTimes = [];
  cluster.on('exit', (worker, code) => {
    crashTimes.push(Date.now());
    const recent = crashTimes.filter((t) => Date.now() - t < 60_000);
    if (recent.length > 10) {
      console.error('worker 崩溃过于频繁，退出主进程交给编排器重启');
      process.exit(1);
    }
    cluster.fork();
  });

  for (const sig of ['SIGTERM', 'SIGINT']) {
    process.on(sig, () => {
      for (const w of Object.values(cluster.workers)) w.disconnect();
    });
  }
} else {
  createServer((req, res) => {
    res.end(`pid=${process.pid}\n`);
  }).listen(3000);
}
```

调度策略：`cluster.schedulingPolicy` 有 `cluster.SCHED_RR`（默认，主进程轮流分发，Linux 上就是它）和 `cluster.SCHED_NONE`（各 worker 自己抢，靠 `SO_REUSEPORT`）。RR 更均衡，但连接要经过主进程转发；SCHED_NONE 少一层转发，负载可能不均。

坑在这里：**容器部署时不要用 cluster**。Kubernetes、Docker Compose、ECS 给的 CPU 限额是 cgroup 级别，`os.cpus()` 返回的是宿主机核数（Node 会在较新版本里做 cgroup 感知，但限额与核数的换算仍然容易出错），起 64 个 worker 跑在 1 核限额上，只会让 CPU 调度抖动。容器里的正确做法是 **一个容器一个进程，用 `replicas` 扩副本**，让编排器负责滚动升级和健康检查。cluster 留给没有编排器的传统部署（裸机 + PM2 也行，PM2 的 cluster mode 底层就是 cluster）。

## worker_threads：把 CPU 计算搬走

`cluster` 解决吞吐，`worker_threads` 解决**单个请求把事件循环堵死**的问题。图像处理、加密、大 JSON 解析、PDF 生成这些同步计算，会让同一进程里所有并发请求排队。

```js title="fib-worker.mjs"
import { parentPort } from 'node:worker_threads';

parentPort.on('message', ({ id, n }) => {
  parentPort.postMessage({ id, result: fib(n) });
});

function fib(n) {
  return n < 2 ? n : fib(n - 1) + fib(n - 2);
}
```

```js title="worker-pool.mjs"
import { Worker } from 'node:worker_threads';
import { availableParallelism } from 'node:os';

const FILE = new URL('./fib-worker.mjs', import.meta.url);
const size = Math.max(1, availableParallelism() - 1);

// 一个极简线程池：任务排队，线程空闲就派活
const workers = [];
const queue = [];
let nextId = 0;

for (let i = 0; i < size; i++) {
  const w = new Worker(FILE);
  w.busy = false;
  w.on('message', ({ id, result }) => {
    const job = w.job;
    w.job = null;
    w.busy = false;
    job.resolve(result);
    drain();
  });
  w.on('error', (err) => w.job?.reject(err));
  workers.push(w);
}

function drain() {
  const w = workers.find((x) => !x.busy);
  if (!w || !queue.length) return;
  const job = queue.shift();
  w.busy = true;
  w.job = job;
  w.postMessage({ id: nextId++, n: job.n });
}

export function computeHeavy(n) {
  return new Promise((resolve, reject) => {
    queue.push({ n, resolve, reject });
    drain();
  });
}

export function shutdown() {
  return Promise.all(workers.map((w) => w.terminate()));
}
```

```js title="main.mjs"
import { createServer } from 'node:http';
import { computeHeavy } from './worker-pool.mjs';

createServer(async (req, res) => {
  const n = Number(new URL(req.url, 'http://x').searchParams.get('n') || 35);
  const result = await computeHeavy(n); // 事件循环不被阻塞
  res.end(String(result));
}).listen(3000);
```

线程之间的通信有两套：

- `postMessage` + `parentPort` / `MessageChannel`：结构化克隆，能传对象、`ArrayBuffer`，传 `ArrayBuffer` 时是转移所有权（零拷贝）。
- `SharedArrayBuffer` + `Atomics`：多个线程共享同一块内存，`Atomics.wait/notify/add` 保证原子性。适合大数组并行计算，但需要自己设计同步，普通业务用不上。

`MessageChannel` 让你在非父子关系之间建通道，常用于把 `MessagePort` 传给另一个 Worker，形成 Worker 之间的直连。

::: warn Worker 不是免费的
启动一个 Worker 大约要几十毫秒和几 MB 内存，每个 Worker 有独立的 V8 isolate 与堆。不要在请求里 `new Worker()` 然后 `terminate()`，用池。也不要为 IO 操作建 Worker——IO 已经在线程池里异步跑了，Worker 只解决同步 CPU 计算。
:::

## os 与 process：进程的自我认知

```js title="system.mjs"
import os from 'node:os';

console.log(os.platform(), os.arch(), os.release());
console.log('cpus()', os.cpus().length);                 // 宿主机核数
console.log('availableParallelism()', os.availableParallelism()); // 更可靠的默认并发数
console.log('loadavg', os.loadavg());                   // Linux/macOS 才有意义
console.log('freemem', os.freemem(), 'totalmem', os.totalmem());

const mem = process.memoryUsage();
console.log({
  rss: `${(mem.rss / 1024 / 1024).toFixed(1)} MB`,        // 进程占用的物理内存
  heapUsed: `${(mem.heapUsed / 1024 / 1024).toFixed(1)} MB`, // V8 已用堆
  external: `${(mem.external / 1024 / 1024).toFixed(1)} MB`, // Buffer 等堆外内存
});

console.log(process.env.NODE_ENV); // 环境变量，值一定是字符串
console.log(process.cwd());        // 工作目录，启动时决定，不随文件所在目录变
console.log(process.uptime(), process.pid, process.version);
```

要点：`os.cpus().length` 是宿主机信息，`availableParallelism()` 会考虑 CPU 亲和性与部分限制，是「该起几个 worker」的更好默认值；`process.cwd()` 取决于启动命令的位置，用相对路径读文件时最容易出错，代码里一律用 `import.meta.dirname` 拼接绝对路径；`process.env` 里所有值都是字符串，`'0'`、`'false'` 都是真值，比较前要显式转换。

## crypto：哈希、随机数与密码

```js title="crypto-example.mjs"
import {
  randomUUID, randomBytes, createHash, createHmac, scrypt, timingSafeEqual,
} from 'node:crypto';
import { promisify } from 'node:util';

const scryptP = promisify(scrypt);

// 1. 唯一 ID：v4 UUID，密码学随机
console.log(randomUUID());

// 2. token / 盐：随机字节，base64url 便于放进 URL
const token = randomBytes(32).toString('base64url');
console.log(token);

// 3. 校验与缓存键：SHA-256 很快，适合完整性校验，不能用于密码
const digest = createHash('sha256').update('file content').digest('hex');
console.log(digest);

// 4. Webhook 签名：HMAC 带密钥，防止伪造
const sig = createHmac('sha256', process.env.WEBHOOK_SECRET)
  .update(rawBody)
  .digest('hex');
const ok = timingSafeEqual(Buffer.from(sig), Buffer.from(givenSig));

// 5. 密码哈希：scrypt 自带参数与盐，慢哈希才抗离线爆破
async function hashPassword(password) {
  const salt = randomBytes(16);
  const key = await scryptP(password, salt, 64);
  return `scrypt$${salt.toString('base64')}$${key.toString('base64')}`;
}

async function verifyPassword(password, stored) {
  const [, saltB64, keyB64] = stored.split('$');
  const key = await scryptP(password, Buffer.from(saltB64, 'base64'), 64);
  return timingSafeEqual(key, Buffer.from(keyB64, 'base64'));
}
```

坑在这里：`createHash('md5'/'sha1')` 用来存密码是经典事故，GPU 每秒能试上亿次；`scrypt`、`pbkdf2` 的迭代次数与参数选择也容易选错（太低不安全，太高把 CPU 打满）。**实际项目直接用 `argon2` 或 `bcrypt` 库**，它们会按当前年份推荐参数，并在验证时读取存储的参数做兼容升级。另外，比较签名和哈希值要用 `timingSafeEqual`（先确认长度相同，否则会抛错），别用 `===`。

## 选哪个：一张决策表

| 需求 | 选择 | 理由 |
| --- | --- | --- |
| 跑满多核、无编排器 | `cluster` | 共享端口，最少改动 |
| 容器 / K8s 部署 | 单进程 + 多副本 | 编排器负责调度与生命周期 |
| 单个请求里的同步计算 | `worker_threads` | 不阻塞事件循环 |
| 大批量数据并行计算 | `worker_threads` + `SharedArrayBuffer` | 共享内存，零拷贝 |
| 调用外部二进制 | `spawn` / `execFile` | 参数数组，无 shell 注入 |
| 起另一个 Node 进程长期通信 | `fork` + IPC | 自带结构化消息通道 |
| 局域网发现、指标上报 | `dgram` | 无连接、低开销 |
| 服务端调用外部 HTTP | 内置 `fetch` | 无需依赖，配合 `AbortSignal` 超时 |

## 小结

- TCP 是字节流，消息边界得自己定义：长度前缀或分隔符，并且给缓冲区设上限。
- `lookup` 走系统解析器（占用线程池），`resolve` 发真正的 DNS 查询；高并发连接要自己缓存解析结果。
- 外部命令用 `spawn` 或 `execFile` 传参数数组，`shell: false`，并显式设 `timeout`、`maxBuffer`、`env`。
- `cluster` 适合无编排器的多进程部署；容器里用多副本，别在单个容器里 cluster。
- `worker_threads` 只解决同步 CPU 计算，用线程池而不是每次 `new Worker`。
- `os.availableParallelism()` 比 `os.cpus().length` 更适合决定并发度，`process.cwd()` 与相对路径是常见事故源。
- 密码哈希用 `argon2`/`bcrypt` 这类成熟库，比较敏感值用 `timingSafeEqual`，随机数一律 `crypto.randomBytes`。
- 选择通信方式时先问一句：这是 IO 密集、CPU 密集，还是外部进程？答案决定用线程池、Worker 还是子进程。
