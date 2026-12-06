## 从 createServer 开始的真相

很多人第一次用 Node.js 写接口，是从 `app.get('/users')` 开始的。框架替你做掉的事远比你看到的多：解析 URL、读 body、设置 `Content-Type`、处理超时、兜底 404。一旦这些地方出问题——接口卡住、内存被一条请求打爆、Nginx 返回 502——能定位问题的，是懂 `node:http` 的人。

`node:http` 提供的东西很少：一个服务器、一对 request/response 对象、一个 HTTP/1.1 解析器（llhttp）。它不读 body，不做路由，不设超时之外的任何保护，也不替你分线程。反过来，它把这些都交给你，意味着每一个行为你都能控制。这一章就从零写一个足够用的 HTTP 服务，再逐个补上生产缺口。

:::
note 环境说明
本章示例一律 `.mjs`（ESM），可直接 `node server.mjs` 运行，不需要打包。`node:http` 没有默认导出，要 `import { createServer } from 'node:http'`，不要写成 `import http from 'node:http'`。
:::

## request 与 response

`createServer(handler)` 里的 `handler` 在**每个请求头解析完成时**被调用一次。此时你拿到的是 `IncomingMessage` 和 `ServerResponse`：

- `req.method`：`'GET'`、`'POST'`，大写。
- `req.url`：**只有路径和查询串**，形如 `/users/7?x=1`，不含 `http://host`。它是相对路径，所以必须用 `new URL(req.url, origin)` 解析。
- `req.headers`：全小写键名的对象，同名字段被合并成逗号分隔的字符串；要用原始数组时取 `req.rawHeaders`。
- `req.httpVersion`：`'1.1'` 或 `'1.0'`，影响你是否能发 `Transfer-Encoding: chunked`。

响应对象 `res` 更简单：写状态码与头，写 body，结束。坑全在「只写一次」这条规则上。

```js title="server.mjs"
import { createServer } from 'node:http';

const server = createServer((req, res) => {
  console.log(req.method, req.url, req.httpVersion);
  console.log(req.headers['user-agent']);

  // writeHead 必须在第一次 write 之前调用，之后头就锁死了
  res.writeHead(200, { 'content-type': 'text/plain; charset=utf-8' });
  res.write('hello ');
  res.write('world');
  res.end('\n');
  // 注意：end 之后再 write / end 会抛 ERR_STREAM_WRITE_AFTER_END
});

server.listen(3000, () => console.log('http://localhost:3000'));
```

`res.writeHead(200)`（不传第二个参数）时，Node 会保留你之前用 `res.setHeader()` 设的头；一旦传了对象，那些手动设的头**全部被丢弃**。`res.statusCode = 200` 则只是设默认值，之后的 `writeHead` 会覆盖它。

::: warn 状态码与头只能定一次
`writeHead` 调用第二次会抛 `ERR_HTTP_HEADERS_SENT`，`end` 以后的 `write` 会抛 `ERR_STREAM_WRITE_AFTER_END`。异步 handler 里最常见的翻车现场是：Promise 已经失败返回 500，另一个分支又 `res.end()` 了一次。写法上把「响应」收拢到一个函数里，调用前先判断 `res.headersSent` 或 `res.writableEnded`。
:::

## body 是流，不是字符串

`req` 是一个可读流。不读完它，连接就不会进入下一次请求；读了但不设上限，一个 10GB 的 POST 能把内存吃光。两种正确的读法：

```js title="body.mjs"
// 写法一：for await —— 最推荐，自动处理暂停与恢复
async function readBody(req, limit = 1024 * 1024) {
  const chunks = [];
  let size = 0;
  for await (const chunk of req) {
    size += chunk.length;
    if (size > limit) {
      const err = new Error('PAYLOAD_TOO_LARGE');
      err.status = 413;
      err.destroy = true;
      throw err; // 抛出后 for await 会 destroy 流，释放连接
    }
    chunks.push(chunk);
  }
  return Buffer.concat(chunks).toString('utf8');
}

// 写法二：显式 setEncoding，拿到的是字符串，拼接时注意多字节字符
function readBodyText(req) {
  return new Promise((resolve, reject) => {
    let data = '';
    req.setEncoding('utf8');
    req.on('data', (s) => { data += s; });
    req.on('end', () => resolve(data));
    req.on('error', reject);
  });
}
```

坑在这里：`chunks.push(chunk)` 存的是 Buffer 的引用。老写法里 `let body = ''; req.on('data', c => body += c)` 在没 `setEncoding` 时会对 Buffer 调用 `toString()`，中文或者任意二进制被切在 chunk 边界上就会变成乱码。要么 `setEncoding('utf8')` 让流自己处理边界，要么收集 Buffer 最后一次性 `Buffer.concat`。

`Content-Type: application/json` 的请求体按 [RFC 8259](https://www.rfc-editor.org/rfc/rfc8259) 规定是 UTF-8，别的地方声明了别的 charset 就得按声明解码，`TextDecoder` 可以把 `charset` 转成编码名。

## 手写最小路由

路由的本质只有三件事：解析路径、匹配模式、拿参数。`URL` 的 `pathname` 是已经百分号解码？不是——`url.pathname` 保留 `%2F` 这种编码，所以路径参数要单独 `decodeURIComponent`，并且要捕获它抛出的 `URIError`（畸形编码会抛）。

```js title="router.mjs"
const routes = [];
const add = (method, pattern, handler) => routes.push({ method, pattern, handler });

// /users/:id/files/:name -> 正则 + 参数名
function compile(pattern) {
  const keys = [];
  const source = pattern.replace(/\/:(\w+)/g, (_, key) => {
    keys.push(key);
    return '/([^/]+)';
  });
  return { regex: new RegExp(`^${source}/?$`), keys };
}

export function on(method, pattern, handler) {
  add(method.toUpperCase(), compile(pattern), handler);
}

export async function dispatch(req, res) {
  const url = new URL(req.url, 'http://localhost');
  const pathname = url.pathname;
  const allowed = new Set();
  for (const route of routes) {
    const hit = route.pattern.regex.exec(pathname);
    if (!hit) continue;
    allowed.add(route.method);
    if (route.method !== req.method && req.method !== 'HEAD') continue;
    const params = {};
    route.pattern.keys.forEach((k, i) => {
      params[k] = decodeURIComponent(hit[i + 1]);
    });
    return route.handler({ req, res, params, query: url.searchParams });
  }
  // 路径存在但方法不对 -> 405 并告诉客户端支持哪些方法
  if (allowed.size) {
    res.writeHead(405, { allow: [...allowed].join(', ') });
    return res.end();
  }
  res.writeHead(404, { 'content-type': 'text/plain; charset=utf-8' });
  res.end('Not Found');
}
```

注意两处细节：`HEAD` 请求应当命中 `GET` 路由（由 Node 自动丢弃 body，见下文）；405 必须带 `Allow` 响应头，否则客户端和网关都不知道该试哪个方法。

## JSON 与请求大小的边界

读 JSON 要做三件事：查 `Content-Type`、限大小、捕获 `JSON.parse` 的异常。把路由、body 解析、错误响应拼起来就是一个能跑的 `server.mjs`：

```js title="server.mjs"
import { createServer } from 'node:http';
import { dispatch, on } from './router.mjs';

const json = (res, status, data) => {
  const body = JSON.stringify(data);
  res.writeHead(status, {
    'content-type': 'application/json; charset=utf-8',
    'content-length': Buffer.byteLength(body),
  });
  res.end(body);
};

async function readJson(req, limit = 64 * 1024) {
  const type = (req.headers['content-type'] || '').split(';')[0].trim();
  if (type !== 'application/json') {
    throw Object.assign(new Error('UNSUPPORTED_MEDIA_TYPE'), { status: 415 });
  }
  const chunks = [];
  let size = 0;
  for await (const chunk of req) {
    size += chunk.length;
    if (size > limit) {
      throw Object.assign(new Error('PAYLOAD_TOO_LARGE'), { status: 413 });
    }
    chunks.push(chunk);
  }
  try {
    return JSON.parse(Buffer.concat(chunks).toString('utf8'));
  } catch {
    throw Object.assign(new Error('BAD_JSON'), { status: 400 });
  }
}

on('POST', '/users', async ({ req, res }) => {
  const payload = await readJson(req);
  if (typeof payload.name !== 'string') {
    return json(res, 422, { error: 'name is required' });
  }
  json(res, 201, { id: 1, name: payload.name });
});

on('GET', '/users/:id', ({ res, params }) => {
  json(res, 200, { id: params.id });
});

const server = createServer(async (req, res) => {
  try {
    await dispatch(req, res);
  } catch (err) {
    if (err.destroy) return req.destroy(); // body 超限：直接掐连接
    if (res.headersSent) return res.destroy();
    json(res, err.status || 500, { error: err.message });
  }
});

server.listen(3000, () => console.log('listening on 3000'));
```

`Content-Length` 用 `Buffer.byteLength` 算，不要用 `body.length`——那是 UTF-16 码元数，中文字符会算少，客户端会报「响应体被截断」。同理，UTF-8 输出必须带 `charset=utf-8`，否则浏览器可能按 Latin-1 渲染。

::: danger 为什么不设 body 上限很危险
HTTP 响应由你控制，但请求由对手控制。Node 默认对请求头有大小限制（约 16KB），对 body 没有。一个只读前 1MB 就把剩余数据丢掉的实现，会让攻击者用几个并发连接占满带宽；一个不设上限的实现，会在 `Buffer.concat` 时让 RSS 暴涨。上限按业务给：登录 8KB、普通 JSON 1MB、上传走 multipart 单独处理，并把网关的 `client_max_body_size` 设成同一量级。
:::

## keep-alive、超时与 502

HTTP/1.1 默认 keep-alive：一条 TCP 连接上跑多个请求。这对延迟极好，对部署是陷阱。Node 的三个超时各自管一段：

| 选项 | 默认值（Node 24） | 管什么 |
| --- | --- | --- |
| `server.headersTimeout` | 60000 ms | 从连接建立到请求头收完；必须大于 `requestTimeout` |
| `server.requestTimeout` | 300000 ms | 从连接建立到整个请求（含 body）收完 |
| `server.keepAliveTimeout` | 5000 ms | 一次响应结束后，等下一个请求的时间 |
| `server.timeout` | 0（关闭） | 连接空闲的 socket 超时，`0` 表示永不超时 |
| `server.maxHeadersCount` | 2000 | 请求头数量上限 |

坑在这里：Node 的 `keepAliveTimeout` 默认 5 秒，而 Nginx 的 `keepalive_timeout` 默认 60 秒。Nginx 会在第 60 秒复用一条 Node 早已关掉的连接，浏览器收到的是 **502 Bad Gateway**。反过来，如果 Node 的超时比代理长，代理已经放弃的连接会被 Node 继续占用。业界通行的做法是让 Node 比上游短，给自己留出发 FIN 的时间窗口：

```nginx title="nginx.conf（只摘相关片段）"
upstream nodejs {
    server 127.0.0.1:3000;
    keepalive 64;          # 到上游的连接池
    keepalive_timeout 60s; # 空闲超过 60s 的连接不再复用
}

server {
    listen 80;
    proxy_http_version 1.1;
    proxy_set_header Connection "";
    proxy_keepalive_timeout kept;
    proxy_connect_timeout 3s;
    proxy_read_timeout 30s;
}
```

```js title="server.mjs（超时设置，永远显式写出来）"
const server = createServer(handler);

server.keepAliveTimeout = 60_000; // 比 Nginx 的 keepalive_timeout(60s) 短
server.headersTimeout = 66_000;   // 必须大于 keepAliveTimeout 与 requestTimeout
server.requestTimeout = 30_000;   // 和 Nginx 的 proxy_read_timeout 对齐

server.listen(3000);
```

网关层还应设 `proxy_next_upstream error timeout`，让 Nginx 在连接已被对端关闭时自动重试一次，用户就看不到 502 了——前提是这次请求是幂等的。

::: tip 优雅关闭要从 keep-alive 开始
`server.close()` 只停止接受新连接，已存在的 keep-alive 连接会一直挂着直到空闲超时。配合 `server.closeIdleConnections()` 立即关掉空闲连接，再给正在处理的请求留一个截止时间（`server.closeAllConnections()` 或 `res` 上的 `close` 事件），才是真正能滚动发布的关闭流程。
:::

## 客户端断开与大文件

用户关掉标签页、代理超时、移动网络切换，都在服务端表现为 `res` 或 `req` 上的 `close`。检测它是为了两件事：停止没意义的计算、释放数据库连接。

```js title="stream.mjs"
import { createReadStream } from 'node:fs';
import { stat } from 'node:fs/promises';
import { pipeline } from 'node:stream/promises';

export async function sendFile(res, filePath) {
  const info = await stat(filePath);
  res.writeHead(200, {
    'content-type': 'application/octet-stream',
    'content-length': info.size,
    'accept-ranges': 'bytes',
  });

  // 客户端断开：aborted 的标志位让下游能提前停下
  let aborted = false;
  res.on('close', () => {
    if (!res.writableFinished) aborted = true;
  });

  const source = createReadStream(filePath);
  source.on('error', (err) => res.destroy(err));

  // pipeline 负责背压：res 写不下时暂停 source，写完后自动恢复
  await pipeline(source, res).catch((err) => {
    if (!aborted) throw err;
  });
  return aborted;
}
```

`Readable.pipe(res)` 也会处理背压（`pipe` 内部监听 `drain`），差别是 `pipe` 出错时不会替你销毁另一侧，容易泄漏文件描述符。Node 24 里用 `stream/promises` 的 `pipeline` 更省心，`for await` 配合 `res.write` 返回的布尔值判断是否 `await once(res, 'drain')` 也可以，但代码更长。

大文件不要一次性 `readFile` 再 `res.end(buf)`：单个 2GB 文件就是 2GB 堆内存，两个并发就 OOM。流式发送时 `writableHighWaterMark` 默认只有 16KB，通过 `pipeline` 传输不会有内存堆积问题。

## 静态文件：路径穿越与 Range

框架和 Nginx 之外，确实会遇到「只要发一个文件」的场景。手写静态服务最容易死在一行代码上：

```js title="static.mjs"
import { createReadStream } from 'node:fs';
import { stat } from 'node:fs/promises';
import { extname, resolve, sep } from 'node:path';

const TYPES = {
  '.html': 'text/html; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.png': 'image/png',
};

export async function serveStatic(req, res, rootDir, urlPath) {
  // URL 解码后再 resolve，才能捕获 %2e%2e 这类编码
  let decoded;
  try {
    decoded = decodeURIComponent(urlPath);
  } catch {
    return send(res, 400, 'Bad Request');
  }
  if (decoded.includes('\0')) return send(res, 400, 'Bad Request');

  const root = resolve(rootDir);
  const target = resolve(root, '.' + decoded); // 加 '.' 让它成为相对路径
  // 关键：校验解引用 `..` 与符号链接之后的真实路径仍在 root 之内
  if (target !== root && !target.startsWith(root + sep)) {
    return send(res, 403, 'Forbidden');
  }

  const info = await stat(target).catch(() => null);
  if (!info || !info.isFile()) return send(res, 404, 'Not Found');

  const etag = `W/"${info.size.toString(16)}-${info.mtimeMs.toString(36)}"`;
  if (req.headers['if-none-match'] === etag) {
    res.writeHead(304, { etag });
    return res.end();
  }

  const range = parseRange(req.headers.range, info.size);
  const type = TYPES[extname(target)] || 'application/octet-stream';

  if (range) {
    res.writeHead(206, {
      'content-type': type,
      'content-range': `bytes ${range.start}-${range.end}/${info.size}`,
      'accept-ranges': 'bytes',
      'content-length': range.end - range.start + 1,
    });
    return createReadStream(target, range).pipe(res);
  }

  res.writeHead(200, {
    'content-type': type,
    'content-length': info.size,
    'accept-ranges': 'bytes',
    etag,
  });
  createReadStream(target).pipe(res);
}

// 只支持单段 range，够 99% 的视频拖拽与断点续传使用
function parseRange(header, size) {
  const m = /^bytes=(\d*)-(\d*)$/.exec(header || '');
  if (!m) return null;
  const [, rawStart, rawEnd] = m;
  if (rawStart === '' && rawEnd === '') return null;
  let start = rawStart === '' ? size - Number(rawEnd) : Number(rawStart);
  let end = rawEnd === '' ? size - 1 : Number(rawEnd);
  start = Math.max(0, start);
  end = Math.min(size - 1, end);
  if (start > end) return null;
  return { start, end };
}

function send(res, status, text) {
  res.writeHead(status, { 'content-type': 'text/plain; charset=utf-8' });
  res.end(text);
}
```

路径穿越有四种常见写法：`../../etc/passwd`、`..%2f..%2fetc/passwd`、`....//`（某些解析器把它归一成 `../`），以及符号链接指向目录外。所以校验必须发生在 **decode + resolve 之后**，比的是真实路径之间是否有公共前缀。`target.startsWith(root + sep)` 比 `startsWith(root)` 安全，后者会把 `/srv/www-evil` 当成 `/srv/www` 的子路径。

::: warn 生产环境不要自己发静态文件
Nginx 的 `sendfile`、`open_file_cache`、压缩、HTTP/2 与边缘缓存，手写实现都追不上；`express.static` 也只是够开发和中小流量。静态资源交给 CDN 或 Nginx，Node 只管接口，是最省事的架构选择。手写版本的价值在于读懂 `..`、`ETag`、`Range` 到底是怎么回事。
:::

## 安全响应头与 CORS

默认情况下 Node 不设任何安全头。最少要加这几条：

```js title="security-headers.mjs"
export function applySecurityHeaders(res) {
  res.setHeader('x-content-type-options', 'nosniff'); // 禁止浏览器猜 MIME
  res.setHeader('x-frame-options', 'DENY');          // 禁止被 iframe 嵌入，防点击劫持
  res.setHeader('referrer-policy', 'strict-origin-when-cross-origin');
  res.setHeader('strict-transport-security', 'max-age=31536000; includeSubDomains');
  const csp = [
    "default-src 'self'",
    'img-src \'self\' data:',
    "object-src 'none'",
    "frame-ancestors 'none'",
  ].join('; ');
  res.setHeader('content-security-policy', csp);
  res.setHeader('cross-origin-opener-policy', 'same-origin');
}
```

CSP 是 XSS 的最后一道防线：它规定页面能加载哪些来源的脚本。`nosniff` 让浏览器不把 `text/plain` 当 HTML 执行。这些头要么每处响应都设，要么统一在 `createServer` 的入口处套一次——所以「全局中间件」这个概念值得存在。

CORS（跨源资源共享）的原理不复杂：浏览器在发出跨源请求前，会按目标接口的响应头判断是否放行。

1. 简单请求（GET/POST + 安全 Content-Type）直接发出，浏览器检查响应里的 `Access-Control-Allow-Origin` 是否与来源匹配。
2. 其他请求（`PUT`、`Content-Type: application/json`、自定义头）先发 `OPTIONS` **预检**，服务端返回允许的方法与头，浏览器确认后才发真实请求。
3. `Access-Control-Allow-Credentials: true` 时，`Allow-Origin` 不能是 `*`，必须是精确的源字符串；`Allow-Headers` 里也不能写 `*`（部分浏览器拒绝）。
4. 预检结果由 `Access-Control-Max-Age` 决定缓存多久，默认 0（每次都预检）。

```js title="cors.mjs"
const ALLOWED = new Set(['https://app.example.com', 'http://localhost:5173']);

export function cors(req, res) {
  const origin = req.headers.origin;
  if (!origin || !ALLOWED.has(origin)) return; // 不回 CORS 头，浏览器自然拒绝
  res.setHeader('access-control-allow-origin', origin);
  res.setHeader('vary', 'Origin'); // 关键：CDN 不能把 A 站的响应缓存给 B 站
  if (req.method === 'OPTIONS') {
    res.setHeader('access-control-allow-methods', 'GET,POST,PUT,DELETE');
    res.setHeader('access-control-allow-headers', 'content-type,authorization');
    res.setHeader('access-control-allow-credentials', 'true');
    res.setHeader('access-control-max-age', '600');
    res.writeHead(204);
    res.end();
    return true; // 预检已处理
  }
}
```

坑在这里：CORS 只保护浏览器，`curl` 和任何服务端请求都不受它约束。它也不是鉴权——攻击者的页面依然可以发请求（只要不带 cookie 就「成功」一半）。真正的防线是鉴权、CSRF token 与来源校验。另一点：漏了 `Vary: Origin` 时，走 CDN 的 API 会把第一次的 `Allow-Origin` 缓存给所有人，跨域时好时坏。

## HTTPS 与代理

`https.createServer(options, handler)` 与 `createServer` 的接口完全一样，只是多传 `key` 与 `cert`：

```bash title="bash"
# 本地自签证书，仅供开发调通 https 用
openssl req -x509 -newkey rsa:2048 -nodes -days 365 \
  -keyout key.pem -out cert.pem -subj "/CN=localhost"
```

```js title="https-server.mjs"
import { createServer } from 'node:https';
import { readFileSync } from 'node:fs';

const server = createServer(
  {
    key: readFileSync('./key.pem'),
    cert: readFileSync('./cert.pem'),
    minVersion: 'TLSv1.2',       // 显式拒绝老协议
    dhparam: undefined,          // 非 DH 套件无需提供
  },
  (req, res) => {
    res.writeHead(200, { 'content-type': 'text/plain; charset=utf-8' });
    res.end('secure\n');
  },
);

server.listen(3443);
```

生产上更常见的形态是：Node 只监听内网 HTTP，TLS 由 Nginx、负载均衡器或云厂商的 CDN 终止。理由不是 Node 做不了，而是证书轮换、OCSP、HTTP/2、慢速攻击防护都是网关更擅长的事；Node 管好业务即可。如果确实要让 Node 直连 HTTPS，记得启用 `server.setSecureContext()` 做证书热更新，别重启进程。

## 内置 fetch 与 WebSocket 客户端

Node 18 起有全局 `fetch`（基于 undici），Node 21 起有全局 `WebSocket` 客户端，Node 24 上都是稳定 API。做服务端调用外部 API，不装 axios 也能开工。

```js title="client.mjs"
// fetch：超时要自己用 AbortSignal 控制，没有 timeout 选项
const ctrl = AbortSignal.timeout(3000);
try {
  const res = await fetch('https://httpbin.org/post', {
    method: 'POST',
    headers: { 'content-type': 'application/json' },
    body: JSON.stringify({ hi: 'node' }),
    signal: ctrl,
  });
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  const data = await res.json(); // 也可以 res.body 当流用
  console.log(data.json);
} catch (err) {
  if (err.name === 'TimeoutError') console.error('请求超时');
  else throw err;
}

// WebSocket：全局构造器，事件风格与浏览器一致
const ws = new WebSocket('wss://echo.websocket.events');
ws.addEventListener('open', () => ws.send('hello'));
ws.addEventListener('message', (ev) => {
  console.log('收到', ev.data);
  ws.close();
});
ws.addEventListener('close', (ev) => console.log('关闭', ev.code));
```

服务端主动重试（含指数退避）时，`AbortSignal.timeout` 与 `AbortSignal.any` 组合很好用：

```js title="retry.mjs"
export async function fetchJson(url, { retries = 2, timeout = 2000 } = {}) {
  for (let attempt = 0; ; attempt++) {
    try {
      const res = await fetch(url, { signal: AbortSignal.timeout(timeout) });
      if (res.status >= 500 && attempt < retries) throw new Error('5xx');
      if (!res.ok) throw Object.assign(new Error('HTTP error'), { status: res.status });
      return await res.json();
    } catch (err) {
      if (attempt >= retries || (err.status && err.status < 500)) throw err;
      await new Promise((r) => setTimeout(r, 200 * 2 ** attempt));
    }
  }
}
```

`node:sqlite` 在 Node 24 已可直接 `import { DatabaseSync } from 'node:sqlite'` 使用（稳定度仍标注为实验性，API 可能变），`--env-file=.env` 让配置也不必装 `dotenv`。这两个功能足以支撑一个小型服务从「零依赖」跑起来。

## 小结

- `req.url` 只是路径，必须 `new URL(req.url, origin)` 解析；路径参数要 `decodeURIComponent` 并捕获 `URIError`。
- 请求 body 是流：用 `for await` 或 `setEncoding` 读取，并且必须设大小上限；超限时直接 `req.destroy()`。
- `writeHead` 与 `end` 都只能一次，之后调用会抛错；异步 handler 用统一的 `json()` 响应函数收拢分支。
- `Content-Length` 用 `Buffer.byteLength`，文本响应带 `charset=utf-8`。
- `headersTimeout / requestTimeout / keepAliveTimeout` 要显式设置，并且比反向代理的超时短，否则会出现间歇性 502。
- 大文件用 `pipeline` 流式发送；监听 `res` 的 `close` 判断客户端断开，及时停止下游计算。
- 手写静态服务必须「decode 之后 resolve，再校验前缀」；生产环境把静态资源交给 Nginx 或 CDN。
- CORS 是浏览器机制，凭据模式下 `Allow-Origin` 不能为 `*`，而且别忘了 `Vary: Origin`。
- HTTPS 在 Node 里只有一行配置，但生产通常交给网关终止；`fetch`、`WebSocket` 已经是内置能力。
