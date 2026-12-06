TypeScript 在 Node.js 项目里已经不是「可选项」了。它真正解决的问题只有一个：**在代码跑到线上之前，发现字段名写错、参数类型不对、返回值可能为 `undefined`**。

这一章不教 TypeScript 语法，只讲它在 Node.js 项目里的落地点：怎么配、怎么写声明、怎么做运行时校验、以及 2025 年之后 Node.js 原生跑 TS 的新方式。

## 两种运行方式

| 方式 | 命令 | 适合 |
| --- | --- | --- |
| 先编译后运行 | `tsc` 输出到 `dist/`，再 `node dist/index.js` | 生产部署，最稳妥 |
| 运行时剥离类型 | `node src/index.ts`（Node 22.18+ / 24 默认支持，无需 flag） | 开发、脚本、内部工具 |
| 运行时 transform | `tsx`、`ts-node` | 尚不支持的新语法、需要路径别名 |

Node.js 24 的**类型剥离（type stripping）**机制：Node 只是把类型标注去掉再执行，不做类型检查。所以：

- 语法上必须是「可擦除的」：不能用 `enum`、`namespace`、参数属性（`constructor(private x: number)`）；
- 类型检查仍然要单独跑 `tsc --noEmit`；
- `.ts` 文件里 import 的路径要写 `.ts` 还是 `.js`？取决于编译目标，见下文。

::: warn 类型剥离不是编译
`node app.ts` 能跑，但它不知道类型对不对。CI 里必须单独跑一次 `npx tsc --noEmit`，否则类型错误全漏。
:::

## tsconfig 的关键选项

```json title="tsconfig.json"
{
  "compilerOptions": {
    "target": "ES2023",
    "lib": ["ES2023"],
    "module": "nodenext",
    "moduleResolution": "nodenext",
    "types": ["node"],

    "strict": true,
    "noUncheckedIndexedAccess": true,
    "exactOptionalPropertyTypes": true,

    "rootDir": "src",
    "outDir": "dist",
    "sourceMap": true,
    "declaration": false,
    "skipLibCheck": true,

    "verbatimModuleSyntax": true,
    "erasableSyntaxOnly": true,
    "allowImportingTsExtensions": true,
    "rewriteRelativeImportExtensions": true
  },
  "include": ["src"]
}
```

| 选项 | 作用 | 为什么建议开 |
| --- | --- | --- |
| `module: "nodenext"` | 按 Node 的真实解析规则处理 ESM/CJS | 避免「编译能过、运行时找不到模块」 |
| `strict` | 打开全部严格检查 | 关掉等于白用 TS |
| `noUncheckedIndexedAccess` | `arr[0]` 类型含 `undefined` | 数组越界、字典取值是高频 bug |
| `verbatimModuleSyntax` | 只删类型导入，不改变 import 形态 | 让编译产物和源码的模块语义一致 |
| `erasableSyntaxOnly` | 禁止不可擦除的 TS 语法 | 保证 `node app.ts` 能直接跑 |
| `rewriteRelativeImportExtensions` | 源码写 `.ts`，产物自动改成 `.js` | 配合类型剥离使用，开发生产两不误 |

`skipLibCheck: true` 跳过对 `node_modules` 里 `.d.ts` 的类型检查，能明显加快编译；如果自己的库类型出问题，再临时关掉。

## ESM 项目里的 import 路径

这里有个长期让人头疼的点：TypeScript 源码里写 `import './lib/a.js'`，但文件其实是 `a.ts`。

两种做法：

**做法一（推荐，Node 24 + tsc）**：源码写 `.ts`，用 `allowImportingTsExtensions` + `rewriteRelativeImportExtensions`，编译后自动变成 `.js`：

```ts title="src/index.ts"
import { createApp } from './app.ts';
import { logger } from './lib/logger.ts';
```

开发时 `node src/index.ts` 直接跑，构建时 `tsc` 产出 `dist/index.js` 且 import 已被改写成 `.js`。

**做法二（传统）**：源码就写 `.ts` 的相对导入，但文件名保留 `.ts` 的写法会报错，所以只能写 `.js` 后缀，依赖 `moduleResolution: nodenext` 自动映射到 `.ts` 源文件。两种方式二选一，别混着。

## 类型声明文件

三个来源：

1. 包自带 `types` / `exports.types` 字段 → 直接就能用；
2. 社区维护的 `@types/*` 包（如 `@types/node`、`@types/express`）；
3. 自己写 `.d.ts` 声明。

```bash title="安装 Node 类型"
npm install -D @types/node
```

自己声明一个没有类型的模块：

```ts title="src/types/qrcode.d.ts"
declare module 'some-untyped-lib' {
  export function encode(text: string, size?: number): Buffer;
}
```

**扩展全局类型**（比如给 `process.env` 加业务变量、给 Express 的 `Request` 加 `user`）：

```ts title="src/types/global.d.ts"
export {};

declare global {
  namespace NodeJS {
    interface ProcessEnv {
      NODE_ENV: 'development' | 'production' | 'test';
      DATABASE_URL: string;
      PORT?: string;
    }
  }

  interface Request {
    user?: { id: number; role: string };
  }
}
```

`interface Request` 的合并依赖 `@types/express` 已被加载，所以文件里最好不写顶层 `import`，或者用 `export {}` 保持它是模块。

## 运行时校验：类型在运行时会消失

这是新手最容易忽略的一点。TypeScript 类型只在编译期存在，`JSON.parse` 出来的东西运行时可能是任何形状：

```ts title="危险的写法"
interface CreateUser {
  email: string;
  age: number;
}

const body: CreateUser = JSON.parse(raw);   // TS 不报错
body.age.toFixed(2);                        // 运行时 age 可能是字符串
```

正确做法是边界（HTTP 请求体、环境变量、外部 API 响应）都用 schema 校验。**Zod** 是目前最常用的选择：

```bash title="安装"
npm install zod
```

```ts title="src/schemas/user.ts"
import { z } from 'zod';

export const createUserSchema = z.object({
  email: z.string().email(),
  name: z.string().min(1).max(50),
  age: z.number().int().min(0).max(150).optional(),
  role: z.enum(['admin', 'member']).default('member'),
});

export type CreateUser = z.infer<typeof createUserSchema>;
```

```ts title="src/routes/users.ts"
import { createUserSchema } from '../schemas/user.ts';

export async function createUser(req, res) {
  const parsed = createUserSchema.safeParse(req.body);
  if (!parsed.success) {
    return res.status(422).json({
      error: 'validation_failed',
      issues: parsed.error.issues.map((i) => ({
        path: i.path.join('.'),
        message: i.message,
      })),
    });
  }

  // 这里 parsed.data 的类型就是 CreateUser，且已经过运行时校验
  const user = await users.create(parsed.data);
  res.status(201).json(user);
}
```

环境变量同理：

```ts title="src/config.ts"
import { z } from 'zod';

const envSchema = z.object({
  NODE_ENV: z.enum(['development', 'production', 'test']).default('development'),
  PORT: z.coerce.number().int().default(3000),
  DATABASE_URL: z.string().url(),
  JWT_SECRET: z.string().min(32),
});

export const env = envSchema.parse(process.env);
```

`parse` 失败时进程直接启动失败，比跑到一半才发现配置缺失好得多。

::: tip 类型和校验不要重复描述
Zod schema 是「唯一事实来源」，用 `z.infer` 反推 TS 类型。写两遍必然对不上。PR 里见过太多「schema 加了字段，类型没加」的 bug。
:::

## 常用类型技巧

```ts title="src/lib/types.ts"
// 让部分字段变成可选的实体类型
export type PartialBy<T, K extends keyof T> = Omit<T, K> & Partial<Pick<T, K>>;

// 从 API 响应里取字段
type User = { id: number; name: string; email: string };
type PublicUser = Pick<User, 'id' | 'name'>;

// 判别联合：配合 switch 做穷尽检查
type Result =
  | { ok: true; data: User }
  | { ok: false; error: string };

export function unwrap(r: Result) {
  if (r.ok) return r.data;
  throw new Error(r.error);
}
```

函数返回类型显式写出来（导出函数），内部函数让它推断。显式返回类型能在重构时第一时间暴露「我改了返回值但调用方没跟」。

## 给 Express / Koa 加类型

```ts title="src/routes/items.ts"
import { Router, type Request, type Response } from 'express';

const router = Router();

interface Params {
  id: string;
}

router.get('/items/:id', async (req: Request<Params>, res: Response) => {
  const id = Number(req.params.id);
  if (!Number.isInteger(id)) {
    return res.status(400).json({ error: 'invalid_id' });
  }
  const item = await items.findById(id);
  if (!item) return res.status(404).json({ error: 'not_found' });
  res.json(item);
});

export default router;
```

NestJS 的装饰器本身就依赖 TypeScript 的类型元数据（`emitDecoratorMetadata`），见第 12 章。

## 类型检查写进 CI

```bash title="package.json 脚本"
{
  "scripts": {
    "dev": "node --watch src/index.ts",
    "typecheck": "tsc --noEmit",
    "build": "tsc",
    "start": "node dist/index.js",
    "lint": "eslint ."
  }
}
```

CI 里至少跑 `typecheck`、`lint`、`test` 三项。`tsc --noEmit` 在类型剥离模式下也不能省。

## 小结

- Node 24 可以直接 `node app.ts`，但只是剥离类型，仍要 `tsc --noEmit` 做检查；
- `module: "nodenext"` + `verbatimModuleSyntax` 是 ESM 项目的关键配置；
- 源码写 `.ts` 后缀、靠 `rewriteRelativeImportExtensions` 改写，开发生产统一；
- `@types/node` + 全局声明能补上 Node 和 Express 的类型；
- 边界数据（请求体、环境变量、外部响应）必须用 Zod 等做运行时校验；
- 类型从 schema 推出来，别写两遍；
- 类型检查、lint、测试都要进 CI。

下一章把前面写的东西测起来、调试起来。
