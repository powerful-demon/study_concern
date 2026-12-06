模块系统是 Node.js 里最容易「看起来懂了、实际一直踩坑」的部分。`require` 和 `import` 不只是写法不同，它们的加载时机、缓存规则、路径解析、循环依赖行为都不一样。

这一章的目标：拿到任何一份 Node.js 代码，都能判断它是哪种模块、模块怎么被解析到、出问题去哪查。

## 两套模块系统

| 维度 | CommonJS（CJS） | ES Module（ESM） |
| --- | --- | --- |
| 语法 | `require()` / `module.exports` | `import` / `export` |
| 加载方式 | 运行时同步加载 | 静态解析，加载前就知道依赖图 |
| 导出绑定 | 值的拷贝（对象是引用） | 实时绑定（live binding） |
| 顶层 `await` | 不支持 | 支持 |
| `this` | `module.exports` | `undefined` |
| 加载顺序 | 同步，阻塞直到加载完 | 异步，支持动态 `import()` |
| 适用 | 大量存量包、工具脚本 | 新项目、浏览器同构代码 |

Node.js 早期只有 CommonJS，ESM 从 12 版本开始支持，之后一路走向主流。**新项目直接用 ESM**，老项目不必急着迁移，但要清楚两者的边界。

## 怎么决定一个文件是哪种模块

判断顺序是有明确规则的：

1. 文件扩展名是 `.mjs` → ESM；`.cjs` → CommonJS；
2. 最近的 `package.json` 里 `"type": "module"` → `.js` 按 ESM 解析；
3. 否则 `.js` 按 CommonJS 解析。

```json title="package.json"
{
  "type": "module"
}
```

推荐新项目直接写 `"type": "module"`，全项目统一用 `import`。如果某个依赖不兼容，再用 `.cjs` 单独处理个别文件。

## CommonJS 的细节

```js title="lib/math.cjs"
const PI = 3.14159;

function area(r) {
  return PI * r * r;
}

module.exports = { area, PI };
// 或者逐项挂载
// exports.area = area;
// exports.PI = PI;
```

```js title="index.cjs"
const { area } = require('./lib/math.cjs');
console.log(area(2));

// 只加载模块、不要返回值
require('./lib/side-effect.cjs');
```

几个必须知道的点：

**`exports` 是 `module.exports` 的引用。** 重新赋值 `exports = {...}` 不会生效，因为模块返回的始终是 `module.exports`：

```js title="错误示范"
// 模块里
exports = { area };          // ✗ 外部拿到的是空对象

// 正确写法之一
module.exports = { area };   // ✓
```

**模块在第一次 `require` 时执行，结果缓存。** 之后所有 `require` 都拿到同一个对象。所以模块级的可变量会被所有使用者共享，这是很多「串数据」bug 的来源。

**`require` 是同步的。** 顶层 `require` 一个大文件会阻塞启动。请求处理里不要动态 `require` 大模块。

**`require.cache` 可以手动清理**，热更新工具和测试隔离时会用到：

```js title="清理缓存（谨慎使用）"
delete require.cache[require.resolve('./config.cjs')];
```

## ES Module 的细节

```js title="lib/math.mjs"
export const PI = 3.14159;
export function area(r) {
  return PI * r * r;
}
export default { area, PI };
```

```js title="index.mjs"
import { area, PI } from './lib/math.mjs';
import math from './lib/math.mjs';          // 默认导出
import * as all from './lib/math.mjs';      // 命名空间对象
import { area as circleArea } from './lib/math.mjs';

console.log(circleArea(2), PI, math.area(3), all.PI);
```

**ESM 的导入是静态的**：`import` 语句必须写在顶层，路径必须是字符串字面量。这换来了几个好处：构建工具能静态分析依赖树、可以提前发现拼错的路径、支持 tree shaking。

**导出是实时绑定。** CJS 里拿到的是拷贝，ESM 里拿到的是「指向原变量的活引用」：

```js title="counter.mjs"
export let count = 0;
export function inc() {
  count += 1;
}
```

```js title="main.mjs"
import { count, inc } from './counter.mjs';
inc();
console.log(count);   // 1：ESM 里能读到更新后的值
```

同样的代码用 CJS 写，外部拿到的 `count` 永远是 0。

**顶层 `await` 可用**，但只在 ESM 里：

```js title="config.mjs"
const res = await fetch('https://api.example.com/config');
export const config = await res.json();
```

这在加载配置文件、初始化数据库连接时很方便，但要小心：会拖慢一切依赖它的模块。

**动态导入**两边都能用，返回 Promise：

```js title="按需加载"
const { heavy } = await import('./heavy.mjs');
heavy();
```

## 文件扩展名必须写全

ESM 里相对路径**必须带扩展名**，这是很多人第一个坑：

```js title="index.mjs"
import { area } from './lib/math';       // ✗ ERR_MODULE_NOT_FOUND
import { area } from './lib/math.js';    // ✓
```

注意 `.mjs` 文件之间互相导入时也要写 `.mjs`，不能省略。Node.js 不会帮你猜扩展名，也不支持省略目录下的 `index.js`（`./lib` 不会自动找 `lib/index.js`）。

CommonJS 这一点更宽容：`require('./lib')` 会依次尝试 `lib.js`、`lib.json`、`lib/index.js`。

## 路径解析：`node:` 前缀和包内导入

**内置模块加 `node:` 前缀**是官方推荐写法，明确区分内置模块和 npm 包：

```js title="导入内置模块"
import { readFile } from 'node:fs/promises';
import { join } from 'node:path';
import { randomUUID } from 'node:crypto';
```

好处是：如果哪天有人发了一个叫 `fs` 的恶意包，你的 `node:fs` 也不会被劫持。

**包内导入映射（subpath imports）** 用 `#` 前缀把深层相对路径变成别名，定义在 `package.json` 的 `imports` 字段：

```json title="package.json"
{
  "imports": {
    "#lib/*": "./src/lib/*.js",
    "#config": "./src/config.js"
  }
}
```

```js title="src/routes/users.js"
import { logger } from '#lib/logger.js';
import { config } from '#config';
```

它在包内外都有效，比 `../../../lib/logger.js` 好维护得多。

## 包的入口：`main`、`exports`、条件导出

发布 npm 包时，`package.json` 的入口字段决定了别人 `import` 或 `require` 时拿到什么：

```json title="package.json（一个同时支持 CJS 和 ESM 的包）"
{
  "name": "my-lib",
  "type": "module",
  "exports": {
    ".": {
      "types": "./dist/index.d.ts",
      "import": "./dist/index.js",
      "require": "./dist/index.cjs"
    },
    "./utils": {
      "import": "./dist/utils.js",
      "require": "./dist/utils.cjs"
    },
    "./package.json": "./package.json"
  },
  "main": "./dist/index.cjs",
  "module": "./dist/index.js"
}
```

要点：

- `exports` 一旦定义，**包内其他路径就不能被外部直接访问**（未列出的路径会报错），这是封装边界；
- 条件顺序很重要，`types` 要放最前，`import` / `require` 各给一份；
- 建议保留 `./package.json` 的导出，很多工具会读它；
- `main` 和 `module` 是给老工具兜底的，`exports` 才是现代解析器的依据。

::: warn 双包陷阱
同时提供 ESM 和 CJS 两份入口时，如果包里有模块级状态（比如缓存、单例连接），两个入口各加载一份，状态会分叉。要么只用一套（推荐 ESM），要么把状态放到外部（如 Redis），别在包里存。
:::

## 循环依赖

```text title="循环依赖"
a.js ──import──▶ b.js
  ▲                 │
  └──import─────────┘
```

CommonJS 里，循环依赖会拿到「执行到一半」的模块：先加载 `a`，执行到 `require('./b')` 时开始加载 `b`，`b` 又 `require('./a')`，此时 `a` 还没执行完，`module.exports` 可能只是空对象。

```js title="a.cjs"
const b = require('./b.cjs');
exports.name = 'a';
console.log(b.name);   // 可能 undefined
```

```js title="b.cjs"
const a = require('./a.cjs');
exports.name = 'b';
console.log(a.name);   // 可能 undefined
```

ESM 的循环依赖用「提升 + 实时绑定」处理，函数声明能正常用，但如果一个模块在初始化阶段就读另一个模块的 `const` 值，会报 `Cannot access before initialization`。

**解法比理解机制更重要**：

- 把共享的常量、类型、工具函数抽到第三个模块；
- 用依赖注入（构造函数传参）代替模块级互相引用；
- 确实需要延迟执行时，用动态 `import()` 放在函数内部。

## CommonJS 和 ESM 互操作

这是迁移过程中绕不开的。规则可以记成一句：**ESM 可以导入 CJS，CJS 不能同步 require ESM**。

**ESM 导入 CJS**：`import` 把 CJS 的 `module.exports` 当成默认导出，命名导出靠静态分析猜（`cjs-module-lexer`），不一定全：

```js title="main.mjs"
import express from 'express';          // 默认导出 = module.exports
import { Router } from 'express';       // 常见命名导出能被识别
```

**CJS 导入 ESM**：只能用动态 `import()`，返回 Promise：

```js title="main.cjs"
(async () => {
  const { area } = await import('./math.mjs');
  console.log(area(1));
})();
```

在 Node 20.19+ / 22.12+ / 24 里，`require(esm)` 已经可用（前提是被 require 的 ESM 不含顶层 await），这缓解了很多场景，但新代码还是优先用 `import()`。

::: tip 识别「这是个 ESM-only 包」的报错
`Error [ERR_REQUIRE_ESM]: require() of ES Module ... not supported`，或者 `Cannot use import statement outside a module`。前者说明包是 ESM-only，要用 `import()`；后者说明你的项目没开 `"type": "module"` 或文件没用 `.mjs`。
:::

## 用 `import.meta` 拿模块信息

ESM 里的「当前文件路径」要用 `import.meta.url`，而不是 `__dirname`：

```js title="路径工具"
import { fileURLToPath } from 'node:url';
import { dirname, join } from 'node:path';

const __filename = fileURLToPath(import.meta.url);
const __dirname = dirname(__filename);

const configPath = join(__dirname, '../config.json');
```

Node 20.11+ 也可以直接用 `import.meta.dirname` 和 `import.meta.filename`，省掉两行转换。

## 选型建议

| 场景 | 建议 |
| --- | --- |
| 新项目、新库 | ESM，`"type": "module"` |
| 老 CommonJS 项目 | 保持现状，新文件可逐步改 ESM，入口用动态 `import()` |
| 需要被他人 `require` 的库 | 双导出（`exports` 里同时给 `import` / `require`） |
| 需要在浏览器和 Node 同构的代码 | ESM |
| 纯脚本、一次性工具 | 都行，ESM 更现代 |

## 小结

- `"type": "module"` 决定 `.js` 按 ESM 还是 CJS 解析，`.mjs` / `.cjs` 可单独指定；
- CJS 同步加载、导出值拷贝、`exports` 不能重新赋值；
- ESM 静态解析、导出实时绑定、支持顶层 `await`；
- ESM 相对路径必须写扩展名和完整文件名；
- 内置模块用 `node:` 前缀，包内路径用 `imports` 的 `#` 别名；
- 包作者用 `exports` 定义入口和子路径，注意双包状态分叉；
- ESM 可以导入 CJS，CJS 只能动态 `import()` ESM；
- 循环依赖靠「抽公共模块」和「依赖注入」解决，而不是硬读机制。

下一章进入 Node.js 最核心的部分：事件循环。
