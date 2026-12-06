Node.js 的安全问题有个特点：**它不提供任何默认防护**。没有框架自带的安全头，没有默认的参数校验，拼接字符串就是注入，随便一个 `Object.assign` 就可能被原型污染。防线的责任在开发者身上。

这一章按常见攻击面逐条过，每条都给可用的防御写法。

## 注入：SQL 是重灾区

```js title="错误与正确"
// ✗ 拼接——攻击者输入 `' OR '1'='1` 直接绕过登录
const sql = `SELECT * FROM users WHERE email = '${email}'`;

// ✓ 参数化，值永远不当 SQL 解析
await db.query('SELECT * FROM users WHERE email = ?', [email]);
```

ORM 也有注入面。Prisma 的 `$queryRaw` 用模板字符串是安全的，用 `Prisma.sql` 显式拼接参数也是安全的；但用 `Prisma.raw()` 拼用户输入就危险：

```js title="Prisma 原生查询"
// ✓ 模板字符串里的 ${} 会被参数化
await prisma.$queryRaw`SELECT * FROM users WHERE id = ${id}`;

// ✗ Prisma.raw 直接拼接
await prisma.$queryRawUnsafe(`SELECT * FROM users ORDER BY ${sort}`);
```

排序字段这类无法参数化的部分，用白名单映射：

```js title="排序白名单"
const SORT_FIELDS = new Set(['created_at', 'amount', 'id']);
const column = SORT_FIELDS.has(sort) ? sort : 'created_at';
```

## 命令注入

```js title="错误与正确"
// ✗ 用户输入拼进 shell
exec(`git clone ${repoUrl}`);

// ✓ 用 execFile 传参数数组，不经过 shell
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';
const run = promisify(execFile);

await run('git', ['clone', repoUrl]);
```

原则：**任何要执行的命令，参数都用数组传，禁止 `shell: true` + 字符串拼接**。

## 路径穿越

文件下载、读取用户指定的文件的接口必须做根目录校验（第 8 章给了 `safeJoin`）：

```js title="安全路径拼接"
const root = '/srv/uploads';
const target = path.resolve(root, '.' + path.sep + userPath);
if (!target.startsWith(path.resolve(root) + path.sep)) {
  throw new Error('非法路径');
}
```

否则 `../../etc/passwd` 就能读走服务器上的任意文件。

## SSRF：让服务器替你访问内网

用户提交一个 URL，服务端去请求它——这就是 SSRF 的入口。攻击者可以填 `http://169.254.169.254/latest/meta-data/`（云厂商元数据服务）拿到机器凭证。

```js title="允许列表"
const ALLOWED_HOSTS = new Set(['api.example.com', 'cdn.example.com']);

export async function fetchExternal(rawUrl) {
  const url = new URL(rawUrl);
  if (url.protocol !== 'https:' || !ALLOWED_HOSTS.has(url.hostname)) {
    throw new Error('URL 不在允许范围');
  }
  // 还要防 DNS 重绑定：请求时再校验解析后的 IP
  return fetch(url, { signal: AbortSignal.timeout(5000) });
}
```

更完整的做法：只允许访问外部公网 IP 段，拒绝 10/8、172.16/12、192.168/16、127/8、169.254/16。

## 原型污染

```js title="被利用的例子"
const userInput = JSON.parse('{"__proto__": {"admin": true}}');
merge({}, userInput);
({}).admin;           // true —— 所有对象都被污染
```

防御：

- **不要用普通的深合并**处理用户输入，用 `Object.create(null)` 或 Map；
- 校验时拒绝 `__proto__`、`constructor`、`prototype` 字段；
- 用现代库的「防污染」版本（如 `lodash.merge` 有已知问题，改用 `structuredClone` 或手写白名单）。

```js title="简单防御"
function pickFields(obj, allowed) {
  const out = Object.create(null);
  for (const key of allowed) {
    if (Object.hasOwn(obj, key)) out[key] = obj[key];
  }
  return out;
}
```

## 认证与 JWT

**密码哈希：** 用 `bcrypt`、`argon2` 或 Node 内置 `crypto.scrypt`。**永远不要 MD5 / SHA1 / 自己加盐**。

```js title="密码哈希（scrypt）"
import { scrypt, randomBytes, timingSafeEqual } from 'node:crypto';
import { promisify } from 'node:util';

const scryptAsync = promisify(scrypt);

export async function hashPassword(plain) {
  const salt = randomBytes(16).toString('hex');
  const hash = (await scryptAsync(plain, salt, 64)).toString('hex');
  return `${salt}:${hash}`;
}

export async function verifyPassword(plain, stored) {
  const [salt, hash] = stored.split(':');
  const candidate = await scryptAsync(plain, salt, 64);
  return timingSafeEqual(candidate, Buffer.from(hash, 'hex'));
}
```

实际项目更推荐 `argon2` 包，它是当前推荐的算法，参数也由库默认值保证安全。

**JWT 的五个常见错误：**

| 错误 | 后果 | 正确做法 |
| --- | --- | --- |
| 密钥硬编码 | 泄露后任何人都能伪造 token | 环境变量 + 至少 32 字节随机串 |
| 不指定算法校验 | `alg: none` 或算法混淆攻击 | `jwt.verify(token, key, { algorithms: ['HS256'] })` |
| 过期时间太长 | token 泄露后影响期极长 | access token 15–30 分钟，配 refresh token |
| payload 里放敏感信息 | payload 只是 Base64，可被解码 | 只放 `sub`、`exp`、`scope` |
| 只校验登录不校验归属 | 越权访问别人的数据 | 每次查询都带 `user_id` 条件 |

```js title="校验 JWT"
import jwt from 'jsonwebtoken';

export function verifyToken(token) {
  return jwt.verify(token, process.env.JWT_SECRET, {
    algorithms: ['HS256'],
    maxAge: '15m',
  });
}
```

## 越权：比 JWT 更常见的漏洞

「用户 A 改一下 URL 里的 ID 就看到了用户 B 的订单」——这类问题在所有框架里都常见。

```js title="正确写法"
// ✗ 只按 id 查
const order = await orders.findById(Number(req.params.id));

// ✓ 把归属写进查询条件
const order = await orders.findOne({
  where: { id: Number(req.params.id), userId: req.user.id },
});
if (!order) return res.status(404).json({ error: 'not_found' });
```

注意：越权时返回 **404** 而不是 403，避免攻击者通过状态码探测资源是否存在。

## HTTP 层防护

**安全响应头**用 `helmet`：

```js title="Express 里的 helmet 与限流"
import helmet from 'helmet';
import rateLimit from 'express-rate-limit';

app.use(helmet());
app.use(rateLimit({
  windowMs: 60_000,
  limit: 120,
  standardHeaders: 'draft-7',
  legacyHeaders: false,
}));
```

**CORS 要精确：**

```js title="CORS"
app.use(cors({
  origin: ['https://app.example.com'],
  credentials: true,
  methods: ['GET', 'POST', 'PUT', 'DELETE'],
}));
```

`origin: '*'` 和 `credentials: true` 不能同时用，浏览器会拒绝。生产环境不要用通配。

**请求体大小限制**，防止大包 DoS：

```js title="限制请求体"
app.use(express.json({ limit: '1mb' }));
```

**CSRF**：纯 Cookie 认证的站点需要防护，用 `SameSite=Lax` + CSRF token；Bearer token 放在 Header 里的 API 天然免疫。

## 依赖供应链

npm 生态的依赖树可能几百个包，任何一个被投毒都会影响你：

```bash title="审计与升级"
npm audit                       # 看已知漏洞
npm audit fix                   # 自动修复兼容版本
npm outdated                    # 看过期包
npx npm-check-updates -i        # 交互式升级
npm i --package-lock-only       # 只更新锁文件
```

建议：

- CI 里跑 `npm audit --audit-level=high`，高危就阻断；
- 开启 lockfile 审查，PR 里 `package-lock.json` 的变动要有人看；
- 少装只用一次的依赖，能用内置 API 就用内置；
- 关注 `postinstall` 脚本执行权限（npm 的 `--ignore-scripts` 可用于精审环境）；
- 依赖版本用 `^` 时定期升级，别几年不动。

::: danger 别在日志里打印敏感数据
`console.log(req.body)` 会把密码打进日志。用结构化日志 + `redact` 配置，把 `password`、`authorization`、`cookie`、`cardNumber` 全部抹掉。
:::

## 反序列化与输入校验

- 不要 `eval` / `new Function` 执行用户输入；
- `JSON.parse` 本身安全，但解析出的数据必须经过 schema 校验（Zod，见第 14 章）；
- XML / YAML 解析器要关掉「自动加载外部实体」（XXE）与危险标签；
- 上传文件要做类型白名单（看 magic number，不看扩展名）、大小限制、服务端生成文件名。

## 安全清单

| 项目 | 检查点 |
| --- | --- |
| 输入 | 所有边界数据有 schema 校验，未知字段拒绝 |
| SQL | 全部参数化或白名单 |
| 文件 | 根目录校验、类型白名单、随机文件名 |
| 外链 | 允许列表 + 超时 + 内网 IP 拒绝 |
| 认证 | 强哈希、短 token、算法固定、归属校验 |
| HTTP | helmet、精确 CORS、限流、body 限制 |
| 依赖 | CI 审计、锁文件审查、定期升级 |
| 日志 | 脱敏、不记请求体、不记 Authorization |

## 小结

- Node.js 没有默认防护，注入、SSRF、原型污染都是「靠自觉」防的；
- SQL 一律参数化，排序字段用白名单；
- 命令一律 `execFile` + 参数数组；
- 用户给的路径必须做根目录校验，用户给的 URL 必须走允许列表；
- 密码用 argon2 / scrypt，JWT 固定算法、短过期、payload 不放敏感信息；
- 越权要靠查询条件防，返回 404 不返回 403；
- helmet + 精确 CORS + 限流 + body 限制是 HTTP 层的基线；
- 依赖审计进 CI，日志必须脱敏。

下一章讲性能，把「为什么慢」拆开看。
