装 Node.js 本身只要一分钟，但「装对」需要一点规划：版本怎么切、包管理器选哪个、依赖锁不锁、项目骨架长什么样。这几件事一旦形成习惯，后面几年都省心。

## 装哪个版本，装在哪

三种安装方式，按项目复杂度选：

| 方式 | 适合 | 缺点 |
| --- | --- | --- |
| 官方安装包（.msi / .pkg） | 只用一个版本，不折腾 | 切换版本要重装 |
| nvm / fnm / n（版本管理器） | 同时维护多个项目 | 多一层 shell 配置 |
| Docker | CI 和部署 | 本地开发体验一般（配合挂载也可以） |

**推荐用版本管理器**，理由很实际：老项目锁在 Node 18，新项目用 Node 24，没有版本管理器你得来回重装。Windows 上用 nvm-windows 或 fnm，macOS / Linux 上用 nvm 或 fnm（fnm 是用 Rust 写的，启动更快）。

```bash title="用 fnm 安装并切换版本"
# 安装 fnm 后（macOS: brew install fnm / Windows: winget install Schniz.fnm）
eval "$(fnm env --use-on-cd)"     # zsh/bash；PowerShell 见官方文档

fnm install 24
fnm install 22
fnm use 24
fnm default 24
node -v                          # v24.x.x
```

```bash title="用 nvm 安装并切换版本"
nvm install 24
nvm use 24
nvm alias default 24
```

在项目目录放一个 `.nvmrc`，切换到该目录时自动用对应版本：

```text title=".nvmrc"
24
```

团队约定好「大版本一致、小版本用最新的」就够了。把 `engines` 字段写进 `package.json`，让不合适的版本至少有一个明确的报错：

```json title="package.json（片段）"
{
  "engines": {
    "node": ">=24.0.0",
    "npm": ">=11.0.0"
  }
}
```

::: warn 注意 npm 是跟着 Node 走的
每个 Node 大版本自带一个 npm 大版本，Node 24 自带 npm 11。不要在全局随便 `npm i -g npm`，容易出现版本错位。想统一 npm 版本，用 `corepack` 或在项目里用 pnpm/yarn。
:::

## npm、pnpm、yarn 怎么选

三个包管理器都能装包，差别在磁盘占用、依赖结构和锁文件：

| 维度 | npm | pnpm | yarn（Berry） |
| --- | --- | --- | --- |
| 随 Node 自带 | 是 | 否 | 否 |
| 磁盘占用 | 每个项目一份 `node_modules` | 全局内容寻址仓库 + 硬链接，最省 | 视配置 |
| 幽灵依赖 | 有（扁平提升） | 没有（严格结构） | 没有 |
| 安装速度 | 中 | 快 | 中 |
| lockfile | `package-lock.json` | `pnpm-lock.yaml` | `yarn.lock` |
| monorepo | workspaces（基础可用） | workspaces（体验最好） | workspaces |

**建议**：个人项目和小团队用 npm 就够了，零配置；有 monorepo 需求、磁盘紧张、或者踩过幽灵依赖的坑，用 pnpm。**一个项目只用一个包管理器**，别混着装，否则 `node_modules` 会变成两种结构的缝合怪。

pnpm 也支持 corepack 启用，不用全局安装：

```bash title="启用 pnpm"
corepack enable
corepack use pnpm@latest
# 之后统一用 pnpm 命令
pnpm install
pnpm add zod
pnpm add -D typescript
```

## registry 与镜像

国内网络直接连 `registry.npmjs.org` 经常超时。配置镜像最省事：

```bash title="全局配置镜像"
npm config get registry                       # 先看当前值
npm config set registry https://registry.npmmirror.com
npm config get registry
```

pnpm 同理：`pnpm config set registry https://registry.npmmirror.com`。

更好的做法是**只在本机配置**，不要写进项目的 `.npmrc` 提交，否则会把镜像地址带给所有协作者和 CI。

::: warn 私有包和镜像
如果公司有私有 registry，镜像可能同步不到私有包。用 scoped registry 分别指定：`@company:registry=https://npm.company.com`，其他包继续走公共镜像。
:::

## 一个能长期用的项目骨架

```text title="目录结构"
my-service/
├── src/
│   ├── index.js            # 入口：只负责启动
│   ├── app.js              # 组装应用（便于测试）
│   ├── routes/
│   ├── services/
│   ├── lib/                # 工具：日志、配置、错误类
│   └── db/
├── test/
├── .env.example
├── .gitignore
├── .nvmrc
├── package.json
└── README.md
```

特点：入口和组装分离。`index.js` 只做三件事——读配置、建应用、启动；`app.js` 导出可测试的应用对象。测试时直接 import `app.js`，不用真的监听端口。

```js title="src/app.js"
import express from 'express';

export function createApp() {
  const app = express();
  app.use(express.json({ limit: '1mb' }));

  app.get('/healthz', (req, res) => {
    res.json({ ok: true });
  });

  app.use((req, res) => {
    res.status(404).json({ error: 'not_found' });
  });

  return app;
}
```

```js title="src/index.js"
import { createApp } from './app.js';

const port = Number(process.env.PORT ?? 3000);
const server = createApp().listen(port, () => {
  console.log(`listening on http://localhost:${port}`);
});

for (const signal of ['SIGINT', 'SIGTERM']) {
  process.on(signal, () => {
    server.close(() => process.exit(0));
  });
}
```

## package.json 的关键字段

`npm init -y` 生成的骨架只够跑 demo，真正会用到的是这些字段：

```json title="package.json"
{
  "name": "my-service",
  "version": "0.1.0",
  "private": true,
  "type": "module",
  "main": "src/index.js",
  "engines": { "node": ">=24" },
  "scripts": {
    "start": "node src/index.js",
    "dev": "node --watch --env-file=.env src/index.js",
    "test": "node --test"
  },
  "dependencies": {
    "express": "^5.1.0"
  },
  "devDependencies": {
    "typescript": "^5.9.0"
  },
  "imports": {
    "#lib/*": "./src/lib/*.js"
  }
}
```

| 字段 | 作用 | 注意 |
| --- | --- | --- |
| `type` | `"module"` 让 `.js` 按 ESM 解析 | 不写就是 CommonJS，见第 3 章 |
| `main` / `exports` | 包入口 | 应用项目一般用不到 `exports` |
| `engines` | 声明 Node 版本要求 | 默认只警告，不阻断 |
| `scripts` | 常用命令 | `node --watch` 已能替代 nodemon |
| `dependencies` / `devDependencies` | 运行时依赖 / 开发依赖 | 部署时 `npm ci --omit=dev` |
| `imports` | 包内 `#` 前缀导入 | 避免 `../../..` 相对路径地狱 |

::: tip 用内置功能替代工具
`node --watch` 替代 `nodemon`，`node --env-file=.env` 替代 `dotenv`，`node --test` 替代部分 Jest 场景，`--watch-path` 可以只监听源码目录。少装三个依赖，少三个升级烦恼。
:::

## 依赖版本与锁文件

`package.json` 里写的是版本范围，`package-lock.json` 记录的是实际装上的版本。两者都要提交。

| 写法 | 含义 | 例 |
| --- | --- | --- |
| `^1.2.3` | 允许 1.x 下的新版本 | `1.2.3` → 可升到 `1.9.0` |
| `~1.2.3` | 只允许补丁升级 | `1.2.3` → 可升到 `1.2.9` |
| `1.2.3` | 精确版本 | 不会自动变 |
| `>=1.2.3 <2` | 范围 | 谨慎使用 |

部署和 CI 里用 `npm ci`（或 `pnpm install --frozen-lockfile`），它会严格按锁文件安装，装不上就报错。`npm install` 可能会顺手更新锁文件，不适合在流水线里用。

::: warn 升级依赖要单个来
`npm outdated` 看哪些过期，`npm update 包名` 一次升一个，跑完测试再提交。`npm update` 不带参数会大面积升级，出了问题很难定位是哪个包引起的。
:::

## 开发环境的基本配置

**`.gitignore` 至少包含：**

```text title=".gitignore"
node_modules/
.env
.env.*
!.env.example
*.log
dist/
coverage/
.DS_Store
```

**`.env.example` 写全所有需要的环境变量**，但不写真实值：

```ini title=".env.example"
PORT=3000
NODE_ENV=development
DATABASE_URL=postgres://user:pass@localhost:5432/app
LOG_LEVEL=info
```

**编辑器配置**：`.editorconfig` 统一缩进和换行；项目用 ESLint + Prettier 时把它们装成 devDependencies，用 `npm run lint` 跑，别依赖编辑器插件。

```json title=".editorconfig"
root = true

[*]
charset = utf-8
end_of_line = lf
indent_style = space
indent_size = 2
insert_final_newline = true
trim_trailing_whitespace = true
```

## 第一次跑起来要检查的几件事

```bash title="环境自检"
node -v          # 大版本对不对
npm -v           # 是否和 Node 匹配
npm config get registry
node -e "console.log(process.versions)"   # 看 v8 / uv / openssl
```

`process.versions` 能一次看到 Node、V8、libuv、OpenSSL 的版本。排查「别人的机器能跑我这不能」时，把这四行发出来比什么都快。

## 小结

- 用 nvm / fnm 管理 Node 版本，项目里放 `.nvmrc`，`package.json` 写 `engines`；
- npm 够用就用 npm，monorepo 或在意磁盘用 pnpm，一个项目只用一种；
- 镜像配置放在本机，不要提交进项目；
- 项目骨架把「入口」和「组装」分开，测试才好写；
- `type: "module"`、`--watch`、`--env-file`、`--test` 能替代好几个工具包；
- 锁文件必须提交，CI 用 `npm ci`；
- 自检用 `node -v` 和 `process.versions`。

下一章讲模块系统。它决定了代码怎么组织、依赖怎么解析，也是 Node.js 和历史前端工程差异最大的地方。
