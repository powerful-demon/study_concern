写 JavaScript 的体验很大程度取决于环境：在浏览器里靠 DevTools，在 Node 里靠命令行工具。这一章把两条路都走一遍，目标是「装好、跑通、能调试、格式统一」。

## 浏览器：先打开 DevTools

现代浏览器自带完整的开发和调试能力，这是学 JS 最方便的沙盒。

| 面板 | 用途 |
| --- | --- |
| Elements | 看 DOM 结构、改样式、看盒模型 |
| Console | 执行代码、看日志、`$0` 引用选中元素 |
| Sources | 断点调试、看调用栈、给请求打条件断点 |
| Network | 看请求、耗时、瀑布图、缓存命中 |
| Performance | 录一段运行时，找长任务与重排 |
| Memory | 堆快照、找内存泄漏 |
| Application | localStorage、Cookie、Service Worker、缓存 |

```js title="Console 里常用的快捷操作"
// $0 是 Elements 面板里当前选中的元素
$0.tagName;

// 用 CSS 选择器快捷取元素
$$("a.link").map((a) => a.href);

// 复制对象到剪贴板（Chrome）
copy(performance.getEntriesByType("resource"));

// 以表格形式展示数组
console.table([{ a: 1 }, { a: 2 }]);
```

::: tip Console 的超能力
`console.table` 看数组、`console.time/timeEnd` 计时、`monitor(fn)` 监听函数调用、`getEventListeners(el)` 列出监听器、`debug(fn)` 在函数首行下断点。这些都不需要装任何东西。
:::

## Node.js 安装与版本管理

Node 每年发两个大版本，长期维护版（LTS）才是生产选择。多个项目要求不同版本时，用版本管理器切换。

```bash title="安装与切换"
# 用 fnm（跨平台，快）
fnm install --lts
fnm use --lts

# 或 nvm（macOS / Linux 常见）
nvm install --lts
nvm use --lts

node -v          # 确认版本，建议 >= 20 LTS
npm -v
```

| 工具 | 平台 | 特点 |
| --- | --- | --- |
| `fnm` | 全平台 | Rust 写的，快，支持 `.nvmrc` / `.node-version` |
| `nvm` | macOS / Linux | 老牌，脚本式 |
| `nvm-windows` | Windows | 图形化 |
| `volta` | 全平台 | 按项目自动切版本 |

::: warn 不要用系统包管理器装 Node
`apt install nodejs` 装到的往往是很旧的版本，还会和 nvm 抢 PATH。用版本管理器，或者用官方安装包。
:::

## 包管理器：npm / pnpm / yarn / bun

```bash title="常用命令对照"
npm install                 pnpm install
npm install lodash          pnpm add lodash
npm i -D vitest             pnpm add -D vitest
npm run dev                 pnpm dev
npm test                    pnpm test
npx vitest                  pnpm dlx vitest
npm outdated                pnpm outdated
```

| 包管理器 | 优点 | 适用 |
| --- | --- | --- |
| npm | 自带、兼容性最好 | 默认选择 |
| pnpm | 硬链接省磁盘、安装快、依赖严格 | 多项目、monorepo |
| yarn (berry) | Plug'n'Play | 已有生态 |
| bun | 极快、内置 TS/测试/打包 | 追求速度、新项目 |

::: note lock 文件必须提交
`package-lock.json` / `pnpm-lock.yaml` 记录了整棵依赖树的精确版本与哈希。提交它，`npm ci` 才能在 CI 里装出完全一致的环境；同项目里不要混用多个包管理器。
:::

## 第一个 Vite 项目

现代前端基本都走「构建工具 + 开发服务器」的路子，Vite 是目前的默认选项。

```bash title="创建项目"
npm create vite@latest my-app -- --template vanilla
cd my-app
npm install
npm run dev        # 开发服务器，默认 http://localhost:5173
npm run build      # 产出 dist/
npm run preview    # 本地预览构建结果
```

```text title="目录结构"
my-app/
├── index.html          # 入口 HTML，引用 /src/main.js
├── package.json
├── vite.config.js
├── public/             # 原样拷贝的静态资源
└── src/
    ├── main.js
    ├── style.css
    └── counter.js
```

::: tip 为什么不用 Live Server 就行
直接开 `file://` 页面时，ESM 的 `import` 会被 CORS 拦住、`fetch` 读不了本地文件、模块路径也没有解析。哪怕不打包，开发时也要跑一个本地服务器——Vite 同时解决了这一点和热更新。
:::

## ESLint 与 Prettier

两个工具分工明确：ESLint 找**问题**（未定义变量、错误的写法），Prettier 统一**格式**（缩进、引号、换行）。

```bash title="初始化"
npm i -D eslint @eslint/js prettier eslint-config-prettier
npx eslint --init
```

```js title="eslint.config.js（扁平配置）"
import js from "@eslint/js";
import prettier from "eslint-config-prettier";

export default [
  js.configs.recommended,
  {
    languageOptions: {
      ecmaVersion: "latest",
      sourceType: "module",
      globals: { window: "readonly", document: "readonly" },
    },
    rules: {
      "no-unused-vars": ["warn", { argsIgnorePattern: "^_" }],
      "no-console": "off",
      eqeqeq: ["error", "smart"],
      "prefer-const": "error",
    },
  },
  prettier,
];
```

```json title=".prettierrc.json"
{
  "semi": true,
  "singleQuote": false,
  "printWidth": 80,
  "trailingComma": "es5"
}
```

| 配置文件 | 作用 |
| --- | --- |
| `eslint.config.js` | ESLint 扁平配置（旧版是 `.eslintrc.*`） |
| `.prettierrc.json` | Prettier 格式规则 |
| `.editorconfig` | 缩进、换行符等编辑器级约定 |
| `.gitignore` | 忽略 `node_modules`、`dist` |

::: warn 让 ESLint 不要管格式
装了 Prettier 之后，ESLint 里那些缩进、分号、引号的规则全部关掉（`eslint-config-prettier` 就是干这个的）。两边同时管格式，一定会互相打架。
:::

## 调试：断点比 console.log 强

```js title="几种断点方式"
// 1. 代码里写 debugger，运行时自动停下
function buggy(n) {
  const half = n / 2;
  debugger;            // 打开 DevTools 时会停在这里
  return half * 2;
}

// 2. 条件断点：只在 n > 100 时停（在 Sources 面板设置）
// 3. 日志断点：不暂停，只打印表达式

// 4. Node 里用 --inspect 调试
// node --inspect-brk app.js
```

| 操作 | 快捷键（Chrome） |
| --- | --- |
| 继续 / 暂停 | F8 |
| 单步跳过 | F10 |
| 单步进入 | F11 |
| 跳出 | Shift + F11 |
| 在 Console 里用当前作用域变量 | 暂停时直接输入变量名 |

```bash title="Node 侧调试"
node --inspect-brk app.js        # 断在首行，连 DevTools
node --watch app.js              # 文件变化自动重启（Node 18.11+）
node -e "console.log('hi')"      # 执行一行
node --experimental-strip-types a.ts   # 直接跑 TS（Node 22.6+）
```

::: note 打包后的代码怎么调
开发环境一般生成 sourcemap，DevTools 会把压缩代码映射回源码。生产环境要不要暴露 sourcemap 需要权衡：暴露便于定位线上错误，但也公开了源码，通常改为把 sourcemap 上传到监控平台而不随包发布。
:::

## TypeScript 的最小配置

```bash title="在现有项目里加 TS"
npm i -D typescript
npx tsc --init
```

```json title="tsconfig.json"
{
  "compilerOptions": {
    "target": "ES2022",
    "module": "ESNext",
    "moduleResolution": "bundler",
    "strict": true,
    "noUncheckedIndexedAccess": true,
    "skipLibCheck": true,
    "noEmit": true,
    "types": ["node"]
  },
  "include": ["src"]
}
```

| 选项 | 建议值 | 说明 |
| --- | --- | --- |
| `strict` | `true` | 打开所有严格检查，新项目必须 |
| `noUncheckedIndexedAccess` | `true` | 下标访问返回 `T \| undefined` |
| `moduleResolution` | `bundler` | 配合 Vite / 现代打包器 |
| `noEmit` | `true` | 只做类型检查，编译交给 Vite |
| `skipLibCheck` | `true` | 跳过依赖包的类型检查，加快速度 |

::: tip 纯 JS 项目也能享受类型检查
在文件头加 `// @ts-check`，或用 `jsconfig.json` 开 `checkJs: true`，就能在不迁移 TypeScript 的情况下获得大部分类型提示。JSDoc 注解 `@param`、`@returns` 会被识别。
:::

## 小结

- 浏览器 DevTools 是学 JS 最好的沙盒，Console、Sources、Network、Performance 四个面板要熟练。
- Node 用版本管理器安装，生产跟 LTS 版本走。
- npm 是默认包管理器，pnpm 省磁盘、依赖更严格；lock 文件必须提交。
- Vite 提供开发服务器与热更新，`file://` 直接打开跑不了 ESM。
- ESLint 管问题、Prettier 管格式，两者必须分工，否则规则会打架。
- 断点加 `--watch` 比到处 `console.log` 高效得多；生产环境 sourcemap 要权衡暴露风险。
- TypeScript 新项目应开 `strict`；纯 JS 项目用 `// @ts-check` 也能获得类型检查。
- 环境装好、能调试、格式统一，再开始学语言本身，后面的坑会少一半。
