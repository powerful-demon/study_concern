## 为什么要用框架

用 `node:http` 写接口没问题，写到第三个路由你就会开始复制粘贴：读 body、校验参数、拼 JSON、处理 404。Express 在 2010 年把这几件事抽象成了**中间件**，至今仍是 Node.js 生态里被用得最多的 Web 框架。Koa 晚它两年，由 Express 原班人马重写，核心只剩 `ctx` + `async` 中间件，风格更克制。

2024 年 Express 5 正式发布（5.x），在 5.1 起成为 `npm install express` 的默认版本。**很多老教程和脚手架还停在 4.x**，两个版本在路由语法和错误处理上的差别会直接导致 404 或崩溃，所以这一章从差异讲起。

:::
note 模块类型
Express 与 Koa 都同时支持 CommonJS 与 ESM。本章按官方文档最常见的写法给出：Express 用 ESM（`import express from 'express'` 在 5.x 里可用），Koa 2 的官方示例是 CommonJS，标注 `package.json` 里的 `"type"`。混用一个项目时，保持入口模块类型一致即可。
:::

## Express 5 与 4 的差异

Express 5 的基础 API 没变，但底层换成了 `path-to-regexp@8`，路由字符串语法有一批破坏性变更。维护已有项目时，这是升级最疼的地方。

```js title="routes-v5.mjs"
import express from 'express';

const app = express();

// 1. 通配符改名：* 不再合法，要用命名通配 *splat
app.get('/files/*splat', (req, res) => {
  res.json({ path: req.params.splat }); // /files/a/b -> ['a', 'b']
});

// 2. 可选参数从 `:id?` 改成花括号
app.get('/users{/:id}', (req, res) => {
  res.json({ id: req.params.id ?? null }); // 能匹配 /users 和 /users/7
});

// 3. 正则参数不再用 (regex) 内联，改用自定义模式或中间件校验
app.get('/reports/:date', (req, res) => {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(req.params.date)) {
    return res.status(400).json({ error: 'invalid date' });
  }
  res.json({ date: req.params.date });
});
```

`req.query` 在 5.x 里默认用 `simple` 解析器，返回的是**普通对象**，而不是 `querystring` 模块的结果；嵌套查询 `?filter[a]=1` 不再自动展开，需要显式设置 `app.set('query parser', 'extended')`。`res.status()` 在 5.x 里会校验参数，传 `200.5` 或字符串直接抛 `RangeError`，而 4.x 会悄悄接受。`res.sendStatus(204)` 在 5.x 里不再发送 body，符合规范。

内置 body 解析在 4.x 就已经是 `express.json()` / `express.urlencoded()`，5.x 没有新增名字，但默认值更严格（`urlencoded` 默认 `extended: false`）。真正的「新东西」是错误处理：4.x 中 async handler 抛出的 Promise rejection 不会被捕获，进程会崩；5.x 起 **async handler 的 rejection 会自动进入 `next(err)`**。

::: warn 升级 5.x 的检查清单
- 搜一遍 `'*'` 路由，全部改成 `/*splat` 或 `{*splat}`。
- 搜 `:param?`，改成 `{/:param}`。
- 搜 `res.sendStatus(204)`、`res.status(undefined)`，确认行为变化无影响。
- 第三方中间件要升级到支持 5.x 的版本，`path-to-regexp` 直接依赖的中间件尤其容易崩。
:::

## 中间件：一切的基础

中间件就是一个 `(req, res, next)` 函数。`app.use` 把函数放进一条栈里，按注册顺序执行；调用 `next()` 进入下一个，不调用就停在原地（请求挂起），调用 `next(err)` 则跳到错误中间件。

```js title="middleware-order.mjs"
import express from 'express';

const app = express();

app.use((req, res, next) => {
  req.startedAt = Date.now();
  console.log('1 全局：开始', req.method, req.path);
  next();
});

app.use(express.json({ limit: '100kb' }));

app.use('/api', (req, res, next) => {
  console.log('2 前缀中间件：只对 /api 生效');
  next();
});

app.get('/api/users', (req, res) => {
  console.log('3 路由处理');
  res.json({ ok: true });
});

// 4 个参数的才是错误中间件，必须注册在所有路由之后
app.use((err, req, res, next) => {
  console.error('4 出错', err);
  if (res.headersSent) return next(err);
  res.status(err.status || 500).json({ error: err.message });
});

app.listen(3000);
```

几个必须记住的规则：

- 错误中间件有**四个参数**，少一个 Express 就当成普通中间件处理，永远收不到 `err`。
- `app.use('/api', fn)` 匹配 `/api`、`/api/users`，也会匹配 `/apix`（前缀匹配，边界不严格），严格匹配用 `app.use('/api', ...)` 加内部判断，或直接挂在路由上。
- 路由级中间件 `app.get('/x', mw, handler)` 只在命中的方法和路径上执行，适合鉴权、参数校验。
- Express 4 的 async handler 报错要手动 `next(err)`；5.x 自动接住，但仍建议显式 `next` 以保持对 4.x 的兼容。

## 常用中间件

Express 核心只有路由和少量内置中间件，其他都得装。下面是一套够用的组合：

```bash title="bash"
npm i express cors helmet morgan express-rate-limit zod
```

```js title="app.mjs"
import express from 'express';
import cors from 'cors';
import helmet from 'helmet';
import morgan from 'morgan';
import rateLimit from 'express-rate-limit';

const app = express();

app.disable('x-powered-by'); // 不暴露技术栈
app.set('trust proxy', 1);   // 在 Nginx 后面时，用 X-Forwarded-For 取真实 IP

app.use(helmet());           // 设置以 CSP 为首的一整套安全响应头
app.use(cors({ origin: ['https://app.example.com'], credentials: true }));
app.use(morgan('combined', { skip: (req) => req.path === '/healthz' }));
app.use(rateLimit({ windowMs: 60_000, limit: 120, standardHeaders: 'draft-8' }));

app.use(express.json({ limit: '100kb' }));
app.use(express.urlencoded({ extended: false, limit: '100kb' }));
app.use('/public', express.static('public', { maxAge: '1h', index: false }));
app.use('/healthz', (req, res) => res.json({ ok: true }));
```

| 中间件 | 官方 / 第三方 | 作用 | 关键参数 |
| --- | --- | --- | --- |
| `express.json` | 内置 | 解析 JSON body | `limit`、`strict` |
| `express.urlencoded` | 内置 | 解析表单 body | `extended`、`limit` |
| `express.static` | 内置 | 静态文件服务 | `maxAge`、`index`、`dotfiles` |
| `helmet` | 第三方 | 一整套安全响应头 | `contentSecurityPolicy`、`crossOriginEmbedderPolicy` |
| `cors` | 第三方 | 处理跨源预检与响应头 | `origin`、`credentials` |
| `morgan` | 第三方 | 访问日志 | 格式、`skip` |
| `express-rate-limit` | 第三方 | 限流 | `windowMs`、`limit`、`keyGenerator` |

为什么需要 helmet：Express 默认**一个安全头都不加**。浏览器没有 CSP 时，任何 XSS 都能直接执行脚本；没有 `X-Content-Type-Options`，上传的文件可能被当成 HTML 执行。helmet 本质上是十来行 `res.setHeader` 的集合，自己写也行，但它会跟随浏览器标准更新默认值，比自己维护更省心。注意它默认的 CSP 会阻止内联脚本和外部 CDN，前后端一体部署时要按实际资源配置 `directives`。

`trust proxy` 值得单独说：不设置的话，`req.ip` 拿到的是代理的 IP，所有客户端看起来都是同一个，限流会误伤所有人，日志也没法排查。

## 路由模块化与校验

一个文件里写二十个路由就开始失控了。`express.Router` 是挂载用的小应用，有独立的中间件栈：

```js title="src/router/users.mjs"
import { Router } from 'express';
import { z } from 'zod';

export const usersRouter = Router();

const createSchema = z.object({
  name: z.string().min(1).max(50),
  email: z.string().email(),
  age: z.number().int().min(0).max(150).optional(),
});

const idSchema = z.coerce.number().int().positive();

usersRouter.get('/:id', async (req, res) => {
  const parsed = idSchema.safeParse(req.params.id);
  if (!parsed.success) {
    return res.status(400).json({ error: 'id 必须是正整数' });
  }
  res.json({ id: parsed.data });
});

usersRouter.post('/', async (req, res) => {
  const parsed = createSchema.safeParse(req.body);
  if (!parsed.success) {
    const issues = parsed.error.issues.map((i) => ({
      path: i.path.join('.'), message: i.message,
    }));
    return res.status(422).json({ error: 'validation_failed', issues });
  }
  res.status(201).json({ id: 1, ...parsed.data });
});
```

```js title="src/app.mjs"
import express from 'express';
import { usersRouter } from './router/users.mjs';

const app = express();
app.use(express.json({ limit: '100kb' }));
app.use('/api/users', usersRouter);

// 404 兜底：放在所有路由之后
app.use((req, res) => {
  res.status(404).json({ error: 'not_found', path: req.path });
});

// 统一错误处理：放在 404 之后、又是 4 个参数
app.use((err, req, res, next) => {
  if (err.type === 'entity.too.large') {
    return res.status(413).json({ error: 'payload_too_large' });
  }
  if (err.type === 'entity.parse.failed') {
    return res.status(400).json({ error: 'bad_json' });
  }
  console.error(err);
  res.status(500).json({ error: 'internal_error' });
});

app.listen(3000, () => console.log('http://localhost:3000'));
```

顺序不能乱：`express.json()` 要在路由前，404 兜底要在路由后，错误中间件必须在**最后一个**——放前面的话，它之前注册的中间件出错它收不到。`express-validator` 是另一套思路，校验规则链式写在中间件位置（`body('email').isEmail()`），错误通过 `validationResult(req)` 收集，与 Express 绑定更紧；Zod 的好处是类型推导与前后端共用 schema。

## Koa 2 的洋葱模型

Koa 的核心只有一个 `ctx` 和一条中间件链，没有 `res.send`、没有路由、没有 body 解析——插件自己选。它的中间件是 `async (ctx, next) => {}`，`await next()` 表示「等后面的中间件全部跑完再回来」。

```js title="src/app.cjs"
const Koa = require('koa');
const Router = require('@koa/router');
const bodyParser = require('koa-bodyparser');

const app = new Koa();

// 洋葱模型：请求进入时从上到下，响应返回时从下到上
app.use(async (ctx, next) => {
  const start = Date.now();
  console.log('in 1');
  await next();                       // 进入下一层
  console.log('out 1', ctx.status, `${Date.now() - start}ms`);
  ctx.set('x-response-time', `${Date.now() - start}ms`);
});

app.use(async (ctx, next) => {
  console.log('in 2');
  await next();
  console.log('out 2');
});

// 统一的错误捕获：放在最外层，才能接住内层的 throw
app.use(async (ctx, next) => {
  try {
    await next();
  } catch (err) {
    ctx.status = err.status || 500;
    ctx.body = { error: err.message, code: err.code || 'internal_error' };
    ctx.app.emit('error', err, ctx); // 交给 app.on('error') 记日志
  }
});

app.on('error', (err, ctx) => console.error('server error', ctx.path, err));

app.use(bodyParser({ jsonLimit: '100kb' }));

const router = new Router();
router.get('/users/:id', async (ctx) => {
  const id = Number(ctx.params.id);
  if (!Number.isInteger(id)) ctx.throw(400, 'invalid id'); // 抛出即进入错误中间件
  ctx.body = { id };   // 自动 JSON.stringify 并设置 application/json
});
router.post('/users', async (ctx) => {
  ctx.status = 201;
  ctx.body = { id: 1, ...ctx.request.body };
});

app.use(router.routes()).use(router.allowedMethods()); // allowedMethods 负责 405

app.listen(3000);
```

执行顺序：`in 1 → in 2 → 路由 → out 2 → out 1`。这正是洋葱模型的价值——计时、日志、事务、错误捕获这类「前后都要做事」的逻辑，天然适合放在外层，不需要靠 `res.on('finish')` 补。

`ctx` 上分三块：`ctx.request`（`method`、`url`、`body`、`header`）、`ctx.response`（`status`、`body`、`set()`）、`ctx.state`（跨中间件传数据，就是普通的对象，例如 `ctx.state.user = user`）。`ctx.body` 的赋值决定 `Content-Type`：对象/数组自动 JSON，字符串自动 `text/plain` 或 `text/html`，流则直接管道输出，`ctx.body = null` 配合 `ctx.status = 204`。

坑在这里：Koa 里如果 `await next()` 之后又 `throw`，错误中间件只能接住它**外层的**，自己这一层写到一半的 `ctx.body` 会残留。还有就是 `ctx.throw(400)` 必须 `await` 或被错误中间件包住，否则在 Node 里就是未处理的 rejection。

## Express、Koa、Fastify 怎么选

| 维度 | Express 5 | Koa 2 | Fastify 5 |
| --- | --- | --- | --- |
| 发布年代与定位 | 2010 起，生态最大 | 2013 起，极简核心 | 2017 起，性能优先生态 |
| 中间件模型 | 回调式 `(req, res, next)` | `async` 洋葱模型 | 钩子（`onRequest`、`preHandler` 等） |
| 路由与校验 | 自带路由，校验靠装库 | 需 `@koa/router`，校验靠装库 | 内置 JSON Schema 校验与序列化 |
| 性能 | 中等 | 中等偏上 | 同类中最高，schema 序列化是主因 |
| TypeScript 体验 | 类型靠 `@types/express` | 类型靠 `@types/koa` | 一等公民，类型内置 |
| 典型场景 | 存量项目、教程、中小服务 | 需要精细控制流程的服务 | 高吞吐 API、注重类型的团队 |

Fastify 的不同点值得记一句：它用 JSON Schema 声明请求和响应结构，校验与**响应序列化**都基于 schema，序列化比 `JSON.stringify` 快；中间件换成了按阶段执行的 hooks，每个 hook 有明确的生命周期位置，可读性比「一路 next」好，但心智模型不同。

选型上：

- **接手存量项目**：继续用 Express，除非有明确性能瓶颈。生态、招聘、AI 生成的代码样本都最多。
- **新项目、想要清晰的异步流程**：Koa 的洋葱模型写复杂中间件最舒服，但路由、body、校验都要自己挑，组合成本高。
- **新项目、追求性能和类型安全**：Fastify，配合 TypeBox 或 Zod 的类型 Provider，schema 就是文档也是校验。
- **需要强约定的团队协作**：直接上 NestJS（第 12 章），Express 与 Fastify 都能作为它的底层 HTTP 适配器。

::: key 判断标准
框架选型的第一因素不是性能，而是团队里「谁会维护它」。基准测试里 Fastify 比 Express 快两三倍，但真实业务的瓶颈通常在数据库和外部 API，先量测再换框架。反过来，如果 QPS 上万、每个请求都只是读写缓存，schema 序列化的收益就真实存在。
:::

## 小结

- Express 5 的破坏性变更集中在路由语法：`*` 改 `*splat`、`:id?` 改 `{/:id}`、正则参数不再内联。
- Express 5 自动把 async handler 的 rejection 交给错误中间件；4.x 必须手动 `next(err)`。
- 中间件按注册顺序执行，错误中间件必须 4 个参数、放在最后；404 兜底放在路由之后。
- `helmet`、`cors`、`morgan`、`express-rate-limit` 都是第三方，Express 默认没有任何安全头。
- 在代理后面部署要 `app.set('trust proxy', ...)`，否则 `req.ip` 与限流都是错的。
- Koa 的 `ctx` 很薄，`await next()` 前后的顺序就是洋葱模型；错误捕获放在最外层，`ctx.body` 自动 JSON。
- 路由、参数校验、404、错误处理这四件事最好一次搭好，后续每加一个接口都只是填空。
- Express 胜在生态，Koa 胜在流程清晰，Fastify 胜在性能与类型，NestJS 胜在约定。
