接口偶尔重启一次，日志里没有报错，只有一行 `FATAL ERROR: Reached heap limit Allocation failed - JavaScript heap out of memory`。查下来是一个导出接口用了 `readFile` 把 2GB 的日志读进内存，再拼字符串返回——十个并发就顶到默认的约 4GB 堆上限。

处理大文件、大请求、大批量数据的正确姿势是**流式处理**：数据分块进来、分块处理、分块出去，任何时刻内存里只留一小段。这一章先讲承载二进制的 Buffer，再讲流、背压和几个实战套路。

## Buffer：Node.js 里的字节数组

`Buffer` 是 `Uint8Array` 的子类，表示一段固定的字节序列。字符串到磁盘、到网络都要先变成字节，中间的载体就是 Buffer。

```js title="buffer-basics.mjs"
import { Buffer } from 'node:buffer';

const fromStr = Buffer.from('你好', 'utf8');     // 6 字节，UTF-8 每个汉字 3 字节
const fromHex = Buffer.from('48656c6c6f', 'hex'); // H e l l o
const fromB64 = Buffer.from('5L2g5aW9', 'base64');
const empty = Buffer.alloc(4);                    // 全 0，安全

console.log(fromStr.length, fromHex.toString(), fromB64.toString());
console.log(fromStr.subarray(0, 3).toString()); // 半个汉字解码会得到替换字符

// Buffer.from(arrayBuffer, offset, length) 共享内存，改一个另一个也变
const shared = new Uint8Array(4);
const view = Buffer.from(shared.buffer);
view[0] = 0x41;
console.log(shared[0]); // 65
```

创建方式只有几个，区别都在「是否初始化」上：

| 写法 | 内存是否清零 | 用途 |
| --- | --- | --- |
| `Buffer.alloc(n)` | 是，全 0 | 默认选择，写敏感数据 |
| `Buffer.allocUnsafe(n)` | 否，可能残留旧内存 | 能保证立刻写满时追求性能 |
| `Buffer.allocUnsafeSlow(n)` | 否 | 小对象长期持有，避免占池子 |
| `Buffer.from(str, enc)` | 新建 | 字符串转字节 |
| `Buffer.from(buffer)` | 新建并拷贝 | 复制一份 |
| `Buffer.concat(list, total)` | 新建 | 合并多个块 |

**安全点在这里**：`Buffer.allocUnsafe` 会从共享的 8KB 内存池里切一块，不清零。切出来的字节可能是同进程里其他请求的残留数据。曾经有服务用 `allocUnsafe` 读用户头像没读满就返回，导致内存里别的用户数据泄漏。

`subarray` 和 `slice` 名字不同，行为在 Buffer 上完全一样：**都是视图，不复制**，改一个会影响另一个。要真正复制用 `Buffer.from(buf)` 或 `Buffer.copy`。

```js title="subarray-vs-copy.mjs"
import { Buffer } from 'node:buffer';

const source = Buffer.from('hello world');
const view = source.subarray(0, 5);
view[0] = 0x48; // 'H'
console.log(source.toString()); // Hello world，原 Buffer 被改了

const copy = Buffer.from(source.subarray(0, 5));
copy[0] = 0x68;
console.log(source.toString(), copy.toString()); // Hello world hello
```

一个高频 bug：按字节长度截断字符串。`buf.subarray(0, 100).toString()` 如果正好切在多字节字符中间，末尾会出现乱码。正确做法是用 `StringDecoder`，它会缓存不完整的字节等下一块补齐。

```js title="safe-truncate.mjs"
import { StringDecoder } from 'node:string_decoder';
import { Buffer } from 'node:buffer';

// 模拟网络分块：每 2 字节来一块，正好切在每个汉字的中间
const decoder = new StringDecoder('utf8');
const raw = Buffer.from('中文测试');
let out = '';
for (let i = 0; i < raw.length; i += 2) {
  out += decoder.write(raw.subarray(i, i + 2));
}
out += decoder.end();
console.log(out); // 中文测试
```

::: warn 字符串处理二进制是个低级错误
用 `latin1` 读二进制再用 `utf8` 写回、把 Buffer 拼成字符串再 `Buffer.from`，都会在遇到 `0x80` 以上的字节时损坏数据。二进制就整条链路用 Buffer 或流，只在真正需要文本时解码。
:::

## 为什么需要流

假设要把 1GB 文件从 A 搬到 B。用 `readFile`，内存瞬间多出 1GB；十个并发就是 10GB，进程必然被打爆，而且其中大部分时间是空闲等磁盘。

流把这件事拆成小块：读 64KB → 写 64KB → 继续，任何时刻内存占用只有几块数据的大小。同时，**背压**（backpressure，下游处理不过来时让上游减速）让快慢两边自动匹配。没有背压，读盘速度快过写网络，数据还是会在内存里堆积。

::: key 流的两条铁律
一，数据必须是分块、可中断的；二，生产者的速度要能被消费者的速度调节。背压就是把第二条落地的机制。
:::

## 四种流类型

- Readable：只能读，例如 `fs.createReadStream`、`process.stdin`、HTTP 请求体。
- Writable：只能写，例如 `fs.createWriteStream`、`process.stdout`、HTTP 响应。
- Duplex：既读又写，但两者独立，例如 TCP socket、`net.Socket`。
- Transform：读写两端相接，写进去的数据经过变换再读出来，例如 `zlib.createGzip()`。

`Readable.from` 能把任意可迭代对象（数组、生成器、异步生成器）变成可读流，写小工具时非常好用。

```js title="readable-from.mjs"
import { Readable } from 'node:stream';

async function* rows() {
  for (let i = 1; i <= 3; i++) {
    await new Promise((r) => setTimeout(r, 10));
    yield `row ${i}\n`;
  }
}

const stream = Readable.from(rows());
stream.setEncoding('utf8');
for await (const chunk of stream) process.stdout.write(chunk);
```

这些 API 属于「传统流」(`node:stream`)。Node.js 还有一套 Web Streams 标准（`ReadableStream`、`WritableStream`、`TransformStream`），浏览器和运行时通用，下游再说。

## 背压：write 返回 false 与 drain

`writable.write(chunk)` 有返回值：`true` 表示还能接受，`false` 表示内部缓冲区已经超过 `highWaterMark`（高水位线，默认 16KB 对普通流，16 个对象对 `objectMode`），此时生产者应该停下，等 `'drain'` 事件再继续。

```js title="manual-backpressure.mjs"
import { createWriteStream } from 'node:fs';
import { once } from 'node:events';

const out = createWriteStream('./big.txt');

async function writeAll() {
  for (let i = 0; i < 100_000; i++) {
    const ok = out.write(`line ${i}\n`);
    if (!ok) {
      // 缓冲满了：等内核把数据冲刷掉再继续，这就是背压
      await once(out, 'drain');
    }
  }
  out.end();
  await once(out, 'finish');
  console.log('done');
}

await writeAll();
```

注意 `highWaterMark` 不是「最大内存上限」，而是「生产者暂停的阈值」。缓冲区可能略微超出，它只是提示线。

手写这套逻辑容易漏：错误没接、`drain` 等错了流、结束后忘了 `finish`。所以官方给了 `pipeline`。

```js title="pipeline.mjs"
import { createReadStream, createWriteStream } from 'node:fs';
import { createGzip } from 'node:zlib';
import { pipeline } from 'node:stream/promises';

try {
  await pipeline(
    createReadStream('./big.txt'),
    createGzip({ level: 6 }),
    createWriteStream('./big.txt.gz'),
  );
  console.log('compressed');
} catch (err) {
  // 任何一环出错都会：销毁所有流、清理临时文件、把第一个错误抛到这
  console.error('compress failed:', err.code, err.message);
}
```

`pipeline` 做了三件事：回压自动串联、任一环节出错时销毁所有流、结束后返回 Promise。**用 `pipeline` 代替 `.pipe()`**，除非你真的需要在中间插入监听或分叉。`finished(stream)` 用于等待单个流收尾，也支持传 `AbortSignal`。

::: tip 什么时候调 highWaterMark
默认 16KB 对本地磁盘和大多数网络都合适。吞吐量优先的场景（例如大文件拷贝）调到 1MB 左右能减少系统调用次数；内存敏感的场景（例如大量小连接）调低。`createReadStream(path, { highWaterMark: 1024 * 1024 })`。
:::

## 实战一：大文件拷贝与逐行读取

不要 `readFile` 再 `writeFile`。直接 `copyFile` 最快；需要中间处理就用 `pipeline`。

```js title="copy-file.mjs"
import { copyFile, stat } from 'node:fs/promises';
import { createReadStream, createWriteStream } from 'node:fs';
import { pipeline } from 'node:stream/promises';

async function copy(src, dest) {
  const { size } = await stat(src);
  if (size < 4 * 1024 * 1024) {
    // 小文件直接交给系统调用，内部走 sendfile / copy_file_range
    await copyFile(src, dest);
    return size;
  }
  await pipeline(createReadStream(src), createWriteStream(dest));
  return size;
}

console.log('copied', await copy('./big.txt', './big.copy.txt'), 'bytes');
```

逐行处理用 `readline`，它基于流实现，内存占用只和单行长度有关（超长行要配 `crlfDelay` 和合适的 `highWaterMark`）。

```js title="read-lines.mjs"
import { createReadStream } from 'node:fs';
import { createInterface } from 'node:readline';

const rl = createInterface({
  input: createReadStream('./access.log', 'utf8'),
  crlfDelay: Infinity,
});

let total = 0;
let errors = 0;
for await (const line of rl) {
  if (!line.trim()) continue;
  total++;
  try {
    const rec = JSON.parse(line);
    if (rec.level === 'error') errors++;
  } catch {
    // 坏行跳过，不要让一条脏数据中断整个文件
    continue;
  }
}
console.log({ total, errors });
```

## 实战二：CSV 转 JSON 的 Transform 流

Transform 流的关键是「不假设每个 chunk 是一条完整记录」：网络分块可能在一行中间切断，必须自己维护残留缓冲，等拼齐一条再 push。

```js title="csv-to-json.mjs"
import { createReadStream, createWriteStream } from 'node:fs';
import { Transform } from 'node:stream';
import { pipeline } from 'node:stream/promises';

class CsvToJson extends Transform {
  #rest = '';
  #header = null;

  constructor(csvHeader) {
    super({ objectMode: true });
    this.#header = csvHeader;
  }

  _transform(chunk, _enc, cb) {
    const text = this.#rest + chunk.toString('utf8');
    const lines = text.split('\n');
    // 最后一段可能是不完整的行，留到下一块
    this.#rest = lines.pop() ?? '';
    try {
      for (const line of lines) {
        if (!line.trim()) continue;
        const cells = line.split(',');
        const row = {};
        this.#header.forEach((key, i) => (row[key] = cells[i]?.trim() ?? ''));
        this.push(JSON.stringify(row) + '\n');
      }
      cb();
    } catch (err) {
      cb(err); // 错误交给 pipeline 统一销毁
    }
  }

  _flush(cb) {
    if (this.#rest.trim()) {
      const cell = this.#rest.split(',');
      const row = Object.fromEntries(this.#header.map((k, i) => [k, cell[i] ?? '']));
      this.push(JSON.stringify(row) + '\n');
    }
    cb();
  }
}

const header = ['id', 'name', 'score'];
await pipeline(
  createReadStream('./scores.csv', { encoding: 'utf8' }),
  new CsvToJson(header),
  createWriteStream('./scores.ndjson'),
);
console.log('converted to ndjson');
```

## 实战三：上传落盘、gzip、Web Streams 互通

上传文件时，请求体本身就是可读流。**直接 `pipeline(req, writeStream)`**，不要 `for await` 拼成字符串，否则又回到吃内存的老路。客户端中途断开时 `req` 会报错，`pipeline` 会把半截文件删掉。

```js title="upload.mjs"
import { createWriteStream } from 'node:fs';
import { pipeline } from 'node:stream/promises';
import { createServer } from 'node:http';
import { randomUUID } from 'node:crypto';
import { unlink } from 'node:fs/promises';

const MAX = 512 * 1024 * 1024; // 限制单文件 512MB

createServer(async (req, res) => {
  if (req.method !== 'POST' || req.url !== '/upload') {
    return res.writeHead(404).end();
  }
  const size = Number(req.headers['content-length'] ?? 0);
  if (size > MAX) {
    req.resume();
    return res.writeHead(413).end('too large');
  }

  const file = `./uploads/${randomUUID()}.bin`;
  try {
    await pipeline(req, createWriteStream(file));
    res.writeHead(201, { 'content-type': 'application/json' });
    res.end(JSON.stringify({ saved: file, bytes: size }));
  } catch (err) {
    await unlink(file).catch(() => {});
    res.writeHead(err.code === 'ERR_STREAM_PREMATURE_CLOSE' ? 400 : 500);
    res.end('upload failed');
  }
}).listen(3000);
```

Node 20+ 也提供了 Web Streams 的原生格式，`node:http` 的 `req` 是 Web ReadableStream。两套流可以互转：`Readable.fromWeb(webStream)` 转成 Node 流，`Readable.toWeb(nodeStream)` 转回 Web 流。

```js title="web-streams.mjs"
import { Readable } from 'node:stream';
import { createWriteStream } from 'node:fs';
import { pipeline } from 'node:stream/promises';

const web = new ReadableStream({
  start(controller) {
    controller.enqueue(new TextEncoder().encode('chunk a\n'));
    controller.enqueue(new TextEncoder().encode('chunk b\n'));
    controller.close();
  },
});

// Web ReadableStream → Node Readable → 磁盘
await pipeline(Readable.fromWeb(web), createWriteStream('./web.txt'));

// Node Readable → Web ReadableStream，可以交给 fetch 的 body 或 Web API 消费
const nodeStream = Readable.from(['x', 'y', 'z']);
for await (const part of Readable.toWeb(nodeStream)) {
  process.stdout.write(part);
}
```

## objectMode：流不只能传字节

`{ objectMode: true }` 之后，每个 chunk 可以是任意 JavaScript 值（对象、数组、数字），`highWaterMark` 的计数单位也从字节变成「个数」。做数据管道（读数据库 → 转换 → 批量写库）时非常顺手。

```js title="object-mode.mjs"
import { Readable, Transform } from 'node:stream';
import { pipeline } from 'node:stream/promises';

const source = Readable.from([{ n: 1 }, { n: 2 }, { n: 3 }], { objectMode: true });

const double = new Transform({
  objectMode: true,
  highWaterMark: 2, // 这里指的是 2 个对象，不是 2 字节
  transform({ n }, _enc, cb) {
    cb(null, { n, d: n * 2 });
  },
});

let sum = 0;
const sink = new Transform({
  objectMode: true,
  transform(item, _enc, cb) {
    sum += item.d;
    cb();
  },
});

await pipeline(source, double, sink);
console.log('sum', sum); // 12
```

## 常见的流坑

- **忘记监听 error**：可读流出错时如果没有任何 `error` 监听器，会变成未捕获异常让进程崩溃。`pipeline` 自动处理；手写 `.pipe()` 必须自己接。
- **`.pipe()` 的源不会销毁**：用 `pipe` 时下游报错，上游还在读，导致句柄泄漏。这是 `pipeline` 存在的主要原因。
- **`data` 与 `readable` 混用**：挂 `data` 会切到流动模式（flowing mode），此时你还没处理完上一个 chunk，下一个就来了，还要注意 `pause` / `resume`。要么全程 `data` 事件，要么全程 `for await`，别混。
- **用字符串处理二进制**：前面说的 `latin1` / `utf8` 乱转，是解压、图片、协议解析里最常见的损坏原因。
- **`_transform` 里同步抛异常**：要用 `cb(err)` 传错误，直接 `throw` 在部分场景下会变成未捕获异常。
- **`pipeline` 里塞可迭代对象**：`pipeline(readable, async function* () { ... }, writable)` 这种直接传生成器的写法支持得并不完整，要包一层 `Readable.from`。

::: danger 流回调不要同步触发两次
`_transform` 或 `write` 的回调只能调用一次。`cb()` 之后再 `cb(err)` 会触发 `ERR_MULTIPLE_CALLBACK` 并让流进入不可恢复的混乱状态。所有异步分支都要保证只走一次回调，通常用 `try/catch + return` 控制。
:::

## 小结

- `Buffer` 是字节数组：`alloc` 清零安全、`allocUnsafe` 不清、`subarray` 是视图不复制、`concat` 才合并。
- 截断多字节字符要交给 `StringDecoder`，二进制链路里不要混用字符串。
- 流的价值在于恒定内存与背压，`write` 返回 `false` 就等 `drain`，`highWaterMark` 是暂停阈值不是内存上限。
- 四种流类型各有用途，`Readable.from` 快速造流，`pipeline` 一气呵成处理错误、销毁和背压。
- 大文件用 `copyFile` 或流，逐行用 `readline`，上传直接 `pipeline(req, ws)`，gzip 用 `createGzip` 串进 pipeline。
- `objectMode` 让流承载任意对象，计数单位从字节变成个数。
- 最常出事的四件事：不接 `error`、用 `.pipe()` 不销毁源、`data` 与 `readable` 混用、用字符串处理二进制。
