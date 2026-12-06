这一章讲三件日常工具：文件、路径、URL 与二进制。看起来简单，但路径穿越、大文件 OOM、编码错误这三类事故，几乎都出在这里。

先给结论：**新代码一律用 `node:fs/promises`，路径一律用 `node:path`，URL 一律用全局 `URL` 类，二进制一律用 `Buffer` / Stream，不要拿字符串硬拼。**

## fs 的三种风格

`node:fs` 提供三种 API，别混着用：

| 风格 | 写法 | 什么时候用 |
| --- | --- | --- |
| 回调 | `fs.readFile(path, cb)` | 老代码、极少数需要手写回调的场景 |
| Promise | `fs/promises`（`import { readFile } from 'node:fs/promises'`） | **默认选择** |
| 同步 | `readFileSync` | 启动时读配置、一次性脚本；**绝不在请求链路里用** |

```js title="三种读文件方式"
import fs from 'node:fs';
import { readFile } from 'node:fs/promises';

// 回调风格（老写法）
fs.readFile('package.json', 'utf8', (err, data) => {
  if (err) return console.error(err);
  console.log(JSON.parse(data).name);
});

// Promise 风格（推荐）
const data = await readFile('package.json', 'utf8');
console.log(JSON.parse(data).name);
```

::: warn 同步 API 是事件循环的杀手
`readFileSync` 在服务里被调用一次，所有并发请求都会被卡住，读盘有多慢就卡多久。只有两种情况可以用：进程启动阶段、`node:xxx.mjs` 这样的一次性脚本。
:::

## 常用文件操作

```js title="read-write.mjs"
import { readFile, writeFile, appendFile, copyFile, rename, rm } from 'node:fs/promises';

// 读：不传编码拿到 Buffer，传 'utf8' 拿到字符串
const buf = await readFile('input.png');
const text = await readFile('notes.md', 'utf8');

// 写：默认覆盖，flag 可改
await writeFile('out.md', 'hello', 'utf8');
await appendFile('out.md', '\nworld\n');       // 追加

// 复制 / 重命名（同盘时是原子的）
await copyFile('a.txt', 'b.txt');
await rename('b.txt', 'c.txt');

// 删除：默认不递归，recursive 才会删目录
await rm('tmp', { recursive: true, force: true });
```

新建目录用 `mkdir`，加 `recursive: true` 就等价于 `mkdir -p`：

```js title="确保目录存在"
import { mkdir } from 'node:fs/promises';
await mkdir('uploads/2026/12', { recursive: true });
```

判断文件是否存在，**不要用 `existsSync` 然后去操作**，存在性和后续操作之间有竞态。直接操作并捕获错误更可靠：

```js title="正确判断文件是否存在"
async function exists(p) {
  try {
    await access(p);
    return true;
  } catch {
    return false;
  }
}
```

## 读写 JSON 与文本

```js title="json.mjs"
import { readFile, writeFile, rename } from 'node:fs/promises';

export async function readJson(p) {
  return JSON.parse(await readFile(p, 'utf8'));
}

// 先写临时文件再重命名，避免写到一半进程挂掉留下坏文件
export async function writeJsonAtomic(p, value) {
  const tmp = `${p}.${process.pid}.tmp`;
  await writeFile(tmp, JSON.stringify(value, null, 2), 'utf8');
  await rename(tmp, p);
}
```

原子写入是个很实用的习惯：配置文件、导出文件、缓存文件都建议这么做。

## 路径：`path` 模块

路径拼接**永远不要用字符串加 `/`**，Windows 上会出问题，而且多一个斜杠、少一个斜杠的 bug 很难排查。

```js title="path.mjs"
import path from 'node:path';

path.join('src', 'lib', 'log.js');        // src\lib\log.js（Windows）
path.resolve('src', 'index.js');          // 基于 cwd 解析成绝对路径
path.dirname('/app/src/index.js');        // /app/src
path.basename('/app/src/index.js');       // index.js
path.basename('/a/index.js', '.js');      // index
path.extname('/app/src/index.js');        // .js

path.parse('/app/src/index.js');
// { root: '/', dir: '/app/src', base: 'index.js', ext: '.js', name: 'index' }
```

`path.sep` 是当前系统的分隔符。但注意：**URL 路径、HTTP 路径永远用 `/`**，和文件系统路径不是一回事。

### 当前文件所在目录

ESM 里没有 `__dirname`，用 `import.meta`：

```js title="导入路径"
import { fileURLToPath } from 'node:url';
import { dirname, join } from 'node:path';

const here = dirname(fileURLToPath(import.meta.url));
const dataDir = join(here, '..', 'data');

// Node 20.11+ / 24 可以直接用
const again = join(import.meta.dirname, '..', 'data');
```

### 判断一个路径是否在允许的目录内

这是文件上传、下载接口必须做的检查，防目录穿越：

```js title="safe-join.mjs"
import path from 'node:path';

export function safeJoin(root, userPath) {
  const target = path.resolve(root, '.' + path.sep + userPath);
  const normalizedRoot = path.resolve(root) + path.sep;
  if (!target.startsWith(normalizedRoot)) {
    throw new Error(`非法路径: ${userPath}`);
  }
  return target;
}

// safeJoin('/srv/uploads', '../etc/passwd') → 抛错
// safeJoin('/srv/uploads', 'a/b.png')       → /srv/uploads/a/b.png
```

`path.resolve` 会把 `..` 归一化，`startsWith` 再确认结果没跑出根目录。`file:///` 约定的 URL 路径用 `decodeURIComponent` 解码后也要过这一关。

## URL 与查询参数

全局 `URL` 类是 WHATWG 标准，浏览器和 Node 都支持，比老的 `url.parse()` 更好用：

```js title="url.mjs"
const u = new URL('/users/42?tab=orders&limit=10', 'http://localhost:3000');

u.pathname;                          // /users/42
u.searchParams.get('tab');           // orders
u.searchParams.get('limit');         // '10'
u.searchParams.getAll('tag');        // 数组
u.searchParams.set('page', '2');
u.searchParams.delete('tab');
u.toString();                        // http://localhost:3000/users/42?...

// 路径参数
const parts = u.pathname.split('/').filter(Boolean);   // ['users', '42']
```

```js title="构件查询串"
const qs = new URLSearchParams({ q: 'node js', page: '2' });
qs.toString();                       // q=node+js&page=2
```

`URLSearchParams` 会自动编码中文和特殊字符，**手拼 `?a=中文` 是最常见的低码率错误**。

::: tip URL 与文件路径的转换
`fileURLToPath(new URL('./a.txt', import.meta.url))` 可以把 `import.meta.url` 转成文件路径，反过来用 `pathToFileURL`。处理含空格或中文的路径时，直接当字符串拼会踩编码坑。
:::

## 二进制：编码与 Buffer

文件读写默认返回 `Buffer`，它是 Node.js 处理二进制的方式（详见第 6 章）。这里只说文件场景常用的几个点：

```js title="编码"
import { readFile } from 'node:fs/promises';

const utf8 = await readFile('a.txt', 'utf8');           // 按 UTF-8 解成字符串
const gbk = await readFile('legacy.txt');
console.log(gbk.toString('latin1'));                    // 别的编码要显式指定

// 读 csv 时常见：BOM 头
const text = (await readFile('data.csv', 'utf8')).replace(/^\uFEFF/, '');
```

Excel 导出的 UTF-8 CSV 常带 BOM（`\uFEFF`），不去掉的话第一个列名会多一个不可见字符，`data.id` 变成 `undefined`。这是很常见的坑。

## 大文件：不要 readFile

`readFile` 会把整个文件读进内存。一个 2GB 的日志文件会直接触发 OOM。大于几 MB 的文件都应该用流：

```js title="copy-stream.mjs"
import { createReadStream, createWriteStream } from 'node:fs';
import { pipeline } from 'node:stream/promises';

await pipeline(
  createReadStream('big.log'),
  createWriteStream('big.copy.log'),
);
```

`pipeline` 会自动处理背压和错误传播，比 `readStream.pipe(writeStream)` 安全得多。

逐行处理大文件用 `readline`：

```js title="read-lines.mjs"
import { createReadStream } from 'node:fs';
import { createInterface } from 'node:readline';

const rl = createInterface({
  input: createReadStream('access.log'),
  crlfDelay: Infinity,
});

let count = 0;
for await (const line of rl) {
  if (line.includes(' 500 ')) count += 1;
}
console.log(`5xx 行数：${count}`);
```

## 文件监听：fs.watch 与 fs.watchFile

开发工具、配置文件热加载会用到：

```js title="watch.mjs"
import { watch } from 'node:fs';

const watcher = watch('./config', { recursive: true }, (eventType, filename) => {
  console.log(eventType, filename);
});

// 记得在退出时关闭
process.on('SIGINT', () => watcher.close());
```

`watch` 在不同平台的行为不完全一致（递归监听在 Linux 上也不总可靠），事件也可能重复触发。生产环境不要依赖文件监听做业务逻辑；需要可靠的文件变更通知，用 inotify 封装的库或消息系统。

更现代的写法是异步迭代：

```js title="watch-async.mjs"
import { watch } from 'node:fs/promises';

const watcher = watch('./src', { recursive: true });
for await (const event of watcher) {
  console.log(event.eventType, event.filename);
}
```

## 临时目录与权限

```js title="tmp.mjs"
import { mkdtemp, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const dir = await mkdtemp(join(tmpdir(), 'upload-'));
try {
  // 在这个目录里做事
} finally {
  await rm(dir, { recursive: true, force: true });
}
```

`mkdtemp` 会生成唯一的临时目录，`finally` 里清理，避免磁盘被临时文件撑满。

权限相关的关键点：

- 上传文件的目录**不要**给执行权限，写死 `0o644`（文件）和 `0o755`（目录）；
- 敏感文件（`.env`、密钥）权限用 `0o600`；
- 以容器非 root 用户运行时，注意挂载目录的所有者。

## 常见错误码

| 错误码 | 含义 | 常见原因 |
| --- | --- | --- |
| `ENOENT` | 文件或目录不存在 | 路径写错、没用 `--env-file` |
| `EACCES` | 权限不足 | 容器非 root、目录属主不对 |
| `EISDIR` | 把目录当文件读 | 路径拼错 |
| `ENOTEMPTY` | 目录非空 | `rm` 没加 `recursive` |
| `EMFILE` | 打开的文件过多 | 文件句柄泄漏，检查循环里的 `open` |
| `ENOSPC` | 磁盘满 | 日志或临时文件没清理 |
| `EROFS` | 只读文件系统 | 容器里挂载了只读卷 |

遇到 `EMFILE`，去查是不是在循环里 `open` 了文件却没 `close`；遇到 `ENOENT`，先 `console.log(process.cwd())` 和 `path.resolve(p)` 打印真实路径。

## 小结

- 新代码用 `node:fs/promises`，同步 API 只用于启动和脚本；
- 路径用 `path.join` / `path.resolve`，不要字符串拼 `/`；
- ESM 用 `import.meta.dirname` 或 `fileURLToPath(import.meta.url)` 拿当前目录；
- 处理用户传入的路径必须先 `resolve` + `startsWith` 校验根目录；
- URL 和查询参数用 `URL` 与 `URLSearchParams`，自动编码；
- 大文件用 `pipeline` + 流，逐行用 `readline`；
- 写文件先写临时文件再 `rename`，避免半截文件；
- 记住几个高频错误码，排查快一半。

下一章开始写服务：不依赖框架，用 `node:http` 手写一个能跑的服务。
