浏览器之外，JavaScript 最主要的落脚点是 Node.js。同样一门语言，在服务端要面对文件、网络、进程、并发和部署。这一章讲清 Node 的运行时特性和最常用的那套 API。

## 运行时组成

```text title="Node 的构成"
┌──────────────────────────────┐
│      你的 JavaScript 代码      │
├──────────────────────────────┤
│  Node 标准库（fs、http、net…） │
├──────────────────────────────┤
│  V8 引擎        libuv         │
│  （执行 JS）  （事件循环、IO）  │
└──────────────────────────────┘
```

Node 的异步来自 libuv 的线程池与事件循环：文件、DNS、加密等操作在线程池里完成，网络 IO 由操作系统通知，结果通过回调/`Promise` 交回主线程。

| 能力 | 浏览器 | Node |
| --- | --- | --- |
| DOM / `window` | 有 | 无 |
| 文件系统 | 无 | `fs` |
| 原生 TCP/UDP | 无（WebSocket 除外） | `net`、`dgram` |
| 全局对象 | `window` | `globalThis` |
| 进程控制 | 无 | `process`、`child_process` |
| 模块系统 | ESM | ESM + CommonJS |

## 模块系统

```js title="ESM（推荐）"
// math.js
export function add(a, b) {
  return a + b;
}
export default function sum(list) {
  return list.reduce(add, 0);
}

// app.js
import sum, { add } from "./math.js";
console.log(sum([1, 2, 3]));
```

```js title="CommonJS（存量）"
// math.cjs
function add(a, b) {
  return a + b;
}
module.exports = { add };

// app.cjs
const { add } = require("./math.cjs");
```

```json title="package.json"
{
  "type": "module"
}
```

写上 `"type": "module"` 后，`.js` 文件按 ESM 解析。

::: warn 相对路径必须带扩展名
ESM 里 `import "./math"` 在 Node 中会报错，必须写 `./math.js`。浏览器也一样。打包器会自动补全，这也是「打包能跑、Node 直跑失败」的常见原因。
:::

## fs 与 path

```js title="读文件：三套 API"
import { readFileSync, promises as fs } from "node:fs";
import { join } from "node:path";

// 1. 同步：只在启动脚本、CLI 里用
const text = readFileSync("config.json", "utf8");

// 2. Promise：业务代码默认
const data = await fs.readFile("config.json", "utf8");

// 3. 回调：老代码里还有，新代码不用
import { readFile } from "node:fs";
readFile("config.json", "utf8", (err, content) => {
  if (err) throw err;
  console.log(content);
});
```

```js title="path 与目录遍历"
import path from "node:path";
import { fileURLToPath } from "node:url";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const file = path.join(__dirname, "data", "users.json");

path.extname(file);        // .json
path.basename(file);       // users.json
path.resolve("a", "../b"); // 基于当前目录的绝对路径

// 递归遍历（Node 20+）
import { glob } from "node:fs/promises";
for await (const f of glob("src/**/*.js")) {
  console.log(f);
}
```

| 场景 | 用什么 |
| --- | --- |
| 读小文件 | `fs/promises.readFile` |
| 读大文件 | `createReadStream` 或 `readline` |
| 逐行处理 | `readline.createInterface` |
| 写日志 | `createWriteStream` 追加 |
| 路径拼接 | 一律 `node:path`，别手拼 `/` |

## 进程与环境

```js title="process"
console.log(process.argv);          // [node, script, ...args]
console.log(process.env.NODE_ENV);
console.log(process.cwd());         // 当前工作目录

process.env.LOG_LEVEL = "debug";    // 只能在当前进程内生效

// 优雅退出：先清理再退出
process.on("SIGTERM", async () => {
  await server.close();
  process.exit(0);
});

// 未捕获异常兜底（记录后退出）
process.on("uncaughtException", (err) => {
  console.error("未捕获异常", err);
  process.exit(1);
});
```

::: danger 命令行参数别手写解析
`process.argv` 是字符串数组，还要处理 `--flag=value`、短选项、必填校验、`--help`。用 `node:util` 的 `parseArgs` 或 `commander`，手写解析迟早出 bug。
:::

```js title="用 parseArgs 解析参数"
import { parseArgs } from "node:util";

const { values } = parseArgs({
  options: {
    port: { type: "string", default: "3000" },
    verbose: { type: "boolean", short: "v" },
    env: { type: "string", default: "dev" },
  },
});

console.log(values.port, values.verbose, values.env);
```

## 起一个 HTTP 服务

```js title="原生 http 模块"
import { createServer } from "node:http";

const server = createServer(async (req, res) => {
  if (req.method === "GET" && req.url === "/health") {
    res.writeHead(200, { "content-type": "application/json" });
    res.end(JSON.stringify({ ok: true }));
    return;
  }

  // 读请求体
  const chunks = [];
  for await (const chunk of req) chunks.push(chunk);
  const body = Buffer.concat(chunks).toString("utf8");

  res.writeHead(404, { "content-type": "application/json" });
  res.end(JSON.stringify({ error: "not found", size: body.length }));
});

server.listen(3000, () => console.log("http://localhost:3000"));
```

```js title="Fastify（推荐用于新项目）"
import Fastify from "fastify";

const app = Fastify({ logger: true });

app.get("/health", async () => ({ ok: true }));

app.post("/users", {
  schema: {
    body: {
      type: "object",
      required: ["name"],
      properties: { name: { type: "string", minLength: 1 } },
    },
  },
}, async (req, reply) => {
  reply.code(201);
  return { id: 1, name: req.body.name };
});

await app.listen({ port: 3000 });
```

| 框架 | 特点 |
| --- | --- |
| 原生 `http` | 无依赖，什么都得自己写 |
| Express | 生态最大，异步错误需自己捕获 |
| Fastify | 快、内置 JSON Schema 校验、日志 |
| Koa | 洋葱中间件模型 |
| Hono | 多运行时（Node/Deno/Bun/边缘） |

::: tip Express 5 之后异步错误能自动捕获
Express 4 里 `async` 路由抛出的错误不会进错误中间件，要包一层 `try/catch` 或 `asyncHandler`。Express 5 修了这个问题；用 4 的项目务必检查漏网的 `async` 路由。
:::

## 流与 Buffer

```js title="流式处理大文件"
import { createReadStream, createWriteStream } from "node:fs";
import { createGzip } from "node:zlib";
import { pipeline } from "node:stream/promises";

await pipeline(
  createReadStream("big.log"),
  createGzip(),
  createWriteStream("big.log.gz")
);
```

```js title="Buffer 与编码"
const buf = Buffer.from("你好", "utf8");
console.log(buf.length);              // 6（每个汉字 3 字节）
console.log(buf.toString("hex"));
console.log(Buffer.byteLength("中文", "utf8"));   // 6

// 注意：字符串长度 ≠ 字节长度
"你好".length;                        // 2
```

| 场景 | 方案 |
| --- | --- |
| 大文件读写 | 流 + `pipeline` |
| 二进制协议 | `Buffer` / `Uint8Array` |
| 背压控制 | `highWaterMark` + `pipeline` 自动处理 |
| 错误处理 | 一律 `pipeline`，别手写 `.pipe()` |

::: warn 手写 `.pipe()` 不会转发错误
`a.pipe(b)` 只在数据上连起来，`a` 出错时不会关闭 `b`，也不会有 rejection。用 `stream/promises` 的 `pipeline`，它在任意一环出错时清理全部流。
:::

## 数据库访问

```js title="PostgreSQL（node-postgres）"
import pg from "pg";

const pool = new pg.Pool({ connectionString: process.env.DATABASE_URL });

async function findUser(id) {
  const { rows } = await pool.query(
    "select id, name from users where id = $1",
    [id]
  );
  return rows[0] ?? null;
}

await pool.end();
```

```js title="Prisma ORM"
import { PrismaClient } from "@prisma/client";

const prisma = new PrismaClient();

const user = await prisma.user.findUnique({
  where: { id: 1 },
  include: { orders: true },
});

await prisma.$disconnect();
```

::: danger 永远用参数化查询
拼接字符串生成 SQL 就是 SQL 注入：`"select * from users where id = " + id`。参数化（`$1`）或 ORM 是唯一正确的写法，没有例外。
:::

## Node 的并发模型

```js title="并发不等于并行"
import { readFile } from "node:fs/promises";

const files = ["a.txt", "b.txt", "c.txt"];

// 并发发起，总耗时约等于最慢的一个
const contents = await Promise.all(
  files.map((f) => readFile(f, "utf8"))
);

// CPU 密集任务：用 worker_threads，不要用 Promise 假装并行
import { Worker } from "node:worker_threads";

function runInWorker(file, data) {
  return new Promise((resolve, reject) => {
    const w = new Worker(file, { workerData: data });
    w.once("message", resolve);
    w.once("error", reject);
  });
}
```

| 任务类型 | 方案 |
| --- | --- |
| IO 密集（数据库、HTTP） | 普通 `async/await`，天然并发 |
| CPU 密集（图片、加密、解析） | `worker_threads` |
| 多核利用 | `cluster` 或多进程管理器（PM2） |
| 定时任务 | `node-cron` 或系统 cron |

::: warn 一个慢 CPU 任务会卡住所有请求
Node 是单线程执行 JS 的，一个 200ms 的同步计算会让所有并发请求一起等 200ms。看到「QPS 上不去、CPU 却只跑满一个核」，就是这个问题。
:::

## 部署

```bash title="Dockerfile"
FROM node:22-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM node:22-alpine
WORKDIR /app
ENV NODE_ENV=production
COPY package*.json ./
RUN npm ci --omit=dev
COPY --from=build /app/dist ./dist
USER node
EXPOSE 3000
CMD ["node", "dist/server.js"]
```

| 检查项 | 说明 |
| --- | --- |
| `NODE_ENV=production` | 关闭开发期检查，减小开销 |
| `--omit=dev` | 不装开发依赖 |
| 非 root 用户 | 容器安全线 |
| 健康检查 | `/health` 端点 |
| 优雅退出 | 监听 `SIGTERM`，等待在途请求 |
| 内存上限 | 容器内 `--max-old-space-size` |

```bash title="常用运维命令"
node --watch server.js          # 开发自动重启
pm2 start dist/server.js -i max # 多核 cluster
node --heap-prof app.js         # 生成堆分析文件
```

## 小结

- Node 由 V8 执行 JS、libuv 负责事件循环与 IO，因此 IO 天然并发，CPU 密集任务会阻塞全局。
- ESM 里相对导入必须带扩展名，`"type": "module"` 决定 Node 如何解析。
- 文件读写优先 `fs/promises`，大文件用流和 `pipeline`，错误才能正确传播。
- 参数解析用 `parseArgs`，别手写。
- 新项目用 Fastify 或 Hono，Express 4 的异步错误要手动兜底。
- 数据库一律参数化查询或 ORM，字符串拼接 SQL 就是注入漏洞。
- CPU 密集任务交给 `worker_threads` 或 `cluster`，不要在事件循环里硬算。
- 镜像用多阶段构建、非 root 用户、监听 `SIGTERM` 优雅退出。
