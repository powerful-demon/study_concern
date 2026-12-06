JavaScript 用了三十年，从「给网页加点交互」的小脚本变成了全栈语言：浏览器里跑、服务器上跑、桌面和移动端也在跑。这一章讲清楚它是什么、在哪跑、这十几年发生了什么变化，以及该怎么学。

## 语言的三个身份

同一个语言标准（ECMAScript）落在不同环境里，能做的事情完全不同。

| 环境 | 运行时 | 有什么 | 没有什么 |
| --- | --- | --- | --- |
| 浏览器 | V8、SpiderMonkey 等 | DOM、事件、fetch | 文件读写、TCP |
| Node.js | V8 + libuv | fs、http、npm 生态 | DOM、`window` |
| Deno / Bun | V8 / JSCore | 上两者 + 内置 TS | 生态成熟度不一 |
| 小程序 | 各家引擎 | 宿主注入的 API | 标准浏览器 API |

所以「`document` 未定义」「`require` 未定义」这类报错，本质上是在错误的环境里用了不存在的 API。

```js title="判断当前环境"
const isBrowser = typeof window !== "undefined";
const isNode = typeof process !== "undefined"
  && process.versions?.node != null;

// 只在浏览器里访问 DOM
if (isBrowser) {
  document.title = "ready";
}
```

::: tip 为什么用 `typeof` 判断而不是 `window.x`
直接写 `window` 在 Node 里会抛 `ReferenceError`（变量根本没有声明），而 `typeof 未声明变量` 是唯一不会抛错的写法。判断 Node 时用 `process.versions.node` 而不是 `process`，因为打包器可能注入同名的 polyfill。
:::

## 语言的核心特征

JavaScript 的几个设计决定，解释了它大部分「怪」的地方。

**单线程 + 事件循环。** 主线程只有一个调用栈，异步靠事件循环调度。这带来简明的并发模型，也带来「一个长任务卡住整个页面」的问题。

**原型继承。** 对象直接从另一个对象继承，`class` 只是语法糖，底层仍是原型链。所以 `instanceof` 会失效、运行时改原型能生效。

**函数是一等公民。** 函数可以赋值、传参、返回，这撑起了回调、闭包、高阶函数、以及 Promise 的一切写法。

**动态类型 + 自动转换。** `"1" + 1` 得到 `"11"`，`"1" - 1` 得到 `0`。灵活，也是绝大多数 bug 的来源——这就是 `===` 和 TypeScript 存在的理由。

**垃圾回收。** 不需要手动释放，但闭包、事件监听、定时器忘记清理照样泄漏。

## 版本：从 ES5 到 ES2025

```text title="ES 版本与代表特性"
ES5    2009  strict mode、JSON、Array 高阶方法、defineProperty
ES6    2015  let/const、箭头函数、class、Promise、模块、解构、Set/Map
ES2016       includes、**
ES2017       async/await、Object.values/entries
ES2018       异步迭代、对象展开、正则命名分组
ES2019       flat、Object.fromEntries、可选 catch 绑定
ES2020       可选链 ?.、空值合并 ??、BigInt、动态 import
ES2021       逻辑赋值、replaceAll、Promise.any、数字分隔符
ES2022       顶层 await、class 私有字段、at()、Object.hasOwn
ES2023       findLast、toSorted/toReversed/with、Hashbang
ES2024       Object.groupBy、Promise.withResolvers、正则 v 标志
ES2025       Set 集合运算、迭代器辅助方法、正则转义、import 属性
```

::: note 提案流程有五个阶段
Stage 0 设想 → Stage 1 提案 → Stage 2 草案 → Stage 3 候选（引擎开始实现，Babel/TS 可用了）→ Stage 4 完成，进入下一年规范。日常开发只依赖 Stage 3 及以上、且目标浏览器支持的特性；查兼容性用 caniuse 或 MDN 的 Baseline 标记。
:::

## 现代 JS 的写法基准

ES2015 之前的写法很多已经不该再用。下面是今天写新代码的默认选择。

| 旧写法 | 现在怎么写 |
| --- | --- |
| `var x = 1` | `const` / `let` |
| `.bind(this)` | 箭头函数 |
| `+new Date()` | `Date.now()` |
| `indexOf(x) > -1` | `includes(x)` |
| `a && a.b && a.b.c` | `a?.b?.c` |
| `x \|\| y` | `x ?? y` |
| `Object.assign` | 展开语法 |
| `arguments` | 剩余参数 |
| 回调嵌套 | `async/await` |
| `require()` | ESM `import` |

```js title="同一段逻辑的三种写法"
// ES5 时代
var self = this;
items.forEach(function (item) {
  if (item && item.active) {
    self.picked.push(item.id);
  }
});

// ES2015
const picked = items
  .filter((item) => item && item.active)
  .map((item) => item.id);

// 更安全：可选链 + 空值合并
const pickedIds = items
  .filter((item) => item?.active)
  .map((item) => item.id ?? -1);
```

## 要不要用 TypeScript

| 场景 | 建议 |
| --- | --- |
| 团队协作、中大型项目 | 用 TS，收益随规模线性增长 |
| 公共库 / 开源包 | 用 TS，并发布类型声明 |
| 一次性脚本、快速原型 | 纯 JS，但开 `// @ts-check` |
| 遗留代码库 | 先开 `checkJs`，逐文件迁移 |

TypeScript 是 JS 的超集：类型在编译期擦除，运行时还是纯 JS。它不改变运行时行为，也不能替代测试——类型描述的是「形状对不对」，不是「逻辑对不对」。第 15 章会完整展开。

## 适合与不适合

| 场景 | 适合度 | 说明 |
| --- | --- | --- |
| Web 前端 | 极高 | 唯一选择 |
| Node/Bun 后端服务 | 高 | 生态成熟，CPU 密集不擅长 |
| 桌面应用 | 高 | Electron、Tauri |
| 移动端跨平台 | 中高 | React Native、Capacitor（非原生性能） |
| 小程序 | 高 | 各家都是 JS 系 DSL |
| CLI 工具 | 中高 | Node/Bun 可打包成单文件 |
| 科学计算 / 机器学习 | 中 | 有生态，但不如 Python |
| 大型数值计算 | 低 | 用 WASM / 原生扩展 |
| 系统底层 | 低 | 用 Rust / C++ |

::: warn 前端最大的坑不是语言
新手学 JS 常常卡住，原因往往不是语法，而是**同时面对语言、框架、构建工具、浏览器 API、CSS 五套东西**。建议的顺序：先把语言本身（本手册 3–11 章）打牢，再学框架；否则框架报错时根本分不清是 JS 还是框架的问题。
:::

## 学习路线

```text title="按投入产出排序"
第 1 周  语法、类型、相等比较、数组方法 ────── 第 3-4 章
第 2 周  函数、this、闭包、原型与 class ────── 第 5-6 章
第 3 周  模块、DOM、事件、fetch ───────────── 第 7-8 章
第 4 周  异步：事件循环、Promise、async ───── 第 9 章
第 5 周  执行机制、Proxy、生成器、内存 ────── 第 10-11 章
第 6 周  渲染性能、测试、工程化、TypeScript ─ 第 12-15 章
第 7 周  Node 服务端、模式、存储与网络 ────── 第 16-18 章
长期     坑与速查表，持续实践 ────────────── 第 19-20 章
```

三条建议：

1. **在控制台里验证每个结论。** 本书每段代码都可以直接在 DevTools Console 里跑一遍，特别是题目问「输出顺序是什么」的例子。
2. **读懂报错，而不是猜。** `TypeError: Cannot read properties of undefined` 意味着某处返回值是 `undefined`，往上找那一层，而不是到处加 `?.`。
3. **别急着学框架。** 把第 9 章的事件循环和第 10 章的原型机制看懂，React/Vue 的很多「魔法」都会变得平凡。

## 小结

- JavaScript 的语言标准是 ECMAScript，浏览器、Node、Deno/Bun 是不同的运行环境，可用 API 不同。
- 单线程加事件循环、原型继承、函数一等公民、动态类型、自动 GC，这五点解释了语言的大部分设计。
- `const` / `let`、箭头函数、`includes`、`?.`、`??`、展开语法、`async/await` 已经是今天的默认写法。
- ES 提案分五个阶段，日常只看 Stage 3 以上且浏览器实际支持的特性。
- TypeScript 是编译期类型检查，不改变运行时，也不替代测试。
- JS 适合前端、Node 服务、桌面与跨平台应用；不适合系统底层和重度数值计算。
- 学习顺序要先打语言基础再学框架，否则排错时分不清是谁的问题。
- 所有结论都应该在 DevTools 里跑一遍验证。
