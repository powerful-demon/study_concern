一个 Node.js 项目跑三个月之后，真正决定它好维护的往往不是业务代码，而是这些「周边」：命令行怎么用、日志怎么查、配置怎么注入、多个包怎么管理、库怎么发出去。

## 环境变量与配置

Node 20.6+ 支持 `--env-file`，不用再装 `dotenv`：

```bash title="用 env 文件启动"
node --env-file=.env --env-file=.env.local src/index.js
```

后面的文件会覆盖前面的，方便「默认值 + 本机覆盖」。配置集中在一个文件里读取、校验，其他模块只 import 它：

```js title="src/config.js"
import { z } from 'zod';

const schema = z.object({
  NODE_ENV: z.enum(['development', 'production', 'test']).default('development'),
  PORT: z.coerce.number().default(3000),
  DATABASE_URL: z.string().url(),
  LOG_LEVEL: z.enum(['debug', 'info', 'warn', 'error']).default('info'),
});

export const config = schema.parse(process.env);
```

业务代码里**不要直接读 `process.env`**，统一从 `config` 取。这样配置缺失会在启动时炸掉，而不是在某个凌晨的请求里才暴露。

## 日志

日志的目标不是「打得多」，而是「出问题时能查到」。三条原则：

1. **结构化**：JSON 一行一条，字段固定，方便采集；
2. **带请求上下文**：每个请求一个 `requestId`；
3. **可分级**：生产默认 `info`，debug 靠环境变量打开。

```js title="src/lib/logger.js"
import pino from 'pino';
import { config } from '../config.js';

export const logger = pino({
  level: config.LOG_LEVEL,
  base: { service: 'api', version: process.env.APP_VERSION ?? 'dev' },
  redact: {
    paths: ['req.headers.authorization', 'req.headers.cookie', 'password', '*.password'],
    censor: '[redacted]',
  },
});
```

用 `AsyncLocalStorage` 把 `requestId` 传到业务代码里，不必层层传参：

```js title="src/lib/context.js"
import { AsyncLocalStorage } from 'node:async_hooks';

export const ctx = new AsyncLocalStorage();

export function currentRequestId() {
  return ctx.getStore()?.requestId;
}
```

```js title="src/middleware/request-id.js"
import { randomUUID } from 'node:crypto';
import { ctx } from '../lib/context.js';

export function requestId(req, res, next) {
  const id = req.get('x-request-id') ?? randomUUID();
  res.setHeader('x-request-id', id);
  ctx.run({ requestId: id }, next);
}
```

日志输出示例，一眼就能看出这是哪个请求的哪一步：

```json title="日志行"
{"level":30,"time":1765000000000,"service":"api",
 "requestId":"9f2c…","method":"GET","path":"/api/items",
 "status":200,"ms":12}
```

## 命令行工具（CLI）

CLI 最简单也最容易被忽略。第三方库 `commander`、`yargs` 都可以，Node 20.12+ 还能直接用内置的 `util.parseArgs`，零依赖：

```js title="bin/cli.js"
#!/usr/bin/env node
import { parseArgs } from 'node:util';

const { values, positionals } = parseArgs({
  allowPositionals: true,
  options: {
    out: { type: 'string', short: 'o', default: 'dist' },
    verbose: { type: 'boolean', short: 'v', default: false },
    help: { type: 'boolean', short: 'h', default: false },
  },
});

if (values.help) {
  console.log(`用法: cli [options] <input>
  -o, --out <dir>   输出目录（默认 dist）
  -v, --verbose     输出详细日志
  -h, --help        显示帮助`);
  process.exit(0);
}

const [input] = positionals;
if (!input) {
  console.error('缺少参数 <input>');
  process.exit(1);
}

if (values.verbose) console.error(`处理 ${input} → ${values.out}`);
```

```json title="package.json"
{
  "bin": { "mycli": "bin/cli.js" },
  "files": ["bin", "lib"]
}
```

要点：

- 首行 `#!/usr/bin/env node`，文件要有执行权限；
- 帮助信息写到 stdout，错误信息写到 stderr；
- 出错时用 `process.exitCode = 1` 或 `process.exit(1)`，让 shell 能判断；
- 交互用 `node:readline/promises`，进度可以用 `process.stderr.write('\r…')` 刷新。

## 多个包：workspaces 与 monorepo

仓库里有 `apps/api`、`apps/web`、`packages/shared` 时，用 npm / pnpm 的 workspaces：

```json title="package.json（根）"
{
  "name": "monorepo",
  "private": true,
  "workspaces": ["apps/*", "packages/*"],
  "scripts": {
    "build": "npm run build --workspaces --if-present",
    "test": "npm run test --workspaces --if-present"
  }
}
```

pnpm 的版本更省心（严格依赖、加速安装）：

```yaml title="pnpm-workspace.yaml"
packages:
  - apps/*
  - packages/*
```

本地包引用用 `workspace:` 协议，发布时会自动替换成真实版本：

```json title="apps/api/package.json"
{
  "dependencies": {
    "@acme/shared": "workspace:*"
  }
}
```

::: tip pnpm 的严格依赖
pnpm 不会把「没写进 package.json 的包」提升到根目录，所以「明明能 import 但没声明」的幽灵依赖会立刻报错。有人嫌麻烦，但它能提前暴露错误，长期看更省事。
:::

## 发布 npm 包

```bash title="发包前检查"
npm login
npm pack --dry-run        # 看看包里到底会带哪些文件
npm version minor         # 自动升版本、打 tag、提交
npm publish --access public
```

`files` 字段是白名单，**只写要发布的目录**；`.npmignore` 是黑名单，容易漏配，推荐用 `files`：

```json title="package.json（库）"
{
  "name": "@acme/utils",
  "version": "1.2.0",
  "type": "module",
  "files": ["dist"],
  "exports": {
    ".": {
      "types": "./dist/index.d.ts",
      "import": "./dist/index.js",
      "require": "./dist/index.cjs"
    }
  },
  "sideEffects": false,
  "engines": { "node": ">=22" }
}
```

- `sideEffects: false` 让打包器可以放心 tree-shaking；
- `exports` 决定外部能访问哪些子路径（见第 3 章）；
- 版本号按语义化：修 bug 用 patch、加功能用 minor、破坏性变更用 major。

## 构建与类型检查

纯 JS 项目不需要构建步骤；TS 项目一般 `tsc` 产出 `dist`。前端或需要打包的库用 `tsup`、`esbuild`、`Rollup`。

```bash title="典型脚本"
{
  "scripts": {
    "dev": "node --watch --env-file=.env src/index.ts",
    "typecheck": "tsc --noEmit",
    "build": "tsc",
    "start": "node dist/index.js",
    "lint": "eslint .",
    "format": "prettier --write .",
    "test": "node --test"
  }
}
```

CI 的固定顺序：`lint → typecheck → test → build`，任何一步失败就停，不要「先发上去再说」。

## Electron 与桌面应用

用 Node.js 写桌面应用，Electron 是最成熟的方案：主进程（Node）负责窗口、文件、系统能力，渲染进程（浏览器）负责界面。

```js title="electron/main.js"
import { app, BrowserWindow } from 'electron';
import path from 'node:path';

function createWindow() {
  const win = new BrowserWindow({
    width: 1200,
    height: 800,
    webPreferences: {
      contextIsolation: true,     // 必须开
      nodeIntegration: false,     // 必须关
      preload: path.join(import.meta.dirname, 'preload.cjs'),
    },
  });
  win.loadFile('renderer/index.html');
}

app.whenReady().then(createWindow);
```

两条底线：`nodeIntegration: false`、`contextIsolation: true`，通过 preload 暴露最小的 API。否则渲染进程一旦被 XSS，攻击者就能直接调用 Node 能力。

## 横向对比：Node.js / Bun / Deno

| 维度 | Node.js 24 | Bun | Deno |
| --- | --- | --- | --- |
| 引擎 | V8 | JavaScriptCore | V8 |
| 包管理 | npm / pnpm / yarn | 内置（兼容 npm） | 内置（npm: 说明符） |
| TypeScript | 24 起类型剥离（不检查） | 原生支持 | 原生支持 |
| 测试 | `node:test` | `bun test` | `deno test` |
| HTTP 性能 | 高 | 很高（内置 HTTP server） | 高（Deno.serve） |
| 权限模型 | 无（靠容器 / 用户隔离） | 无 | 默认关闭，需 `--allow-*` |
| 生态 | 最大 | 兼容大部分 npm | 兼容大部分 npm |
| 适合 | 生产、生态优先 | 脚本、工具、追求速度 | 安全敏感、新项目 |

结论很朴素：**新项目默认 Node.js**，生态和运维经验最厚；Bun 在本地脚本、单测、构建这类「快一点点就明显更爽」的场景值得试；Deno 的权限模型适合跑不可信代码。三者 API 越来越趋同，学过的原理（事件循环、流、错误处理）都通用。

## 小结

- 配置集中读取 + 启动时校验（Zod），业务代码不直接读 `process.env`；
- `--env-file` 替代 `dotenv`；
- 结构化日志 + `requestId`（`AsyncLocalStorage`）+ 敏感字段脱敏；
- CLI 可用内置 `parseArgs`，帮助输出到 stdout，错误输出到 stderr；
- monorepo 用 workspaces，pnpm 的严格依赖能提前暴露幽灵依赖；
- 发 npm 包用 `files` 白名单 + `exports`，注意 `sideEffects`；
- Electron 必须关 `nodeIntegration`、开 `contextIsolation`；
- 新项目默认 Node.js，Bun/Deno 按场景选。

最后一章做一次全面收口：避坑、面试与速查。
