这一章是查漏补缺用的：左侧是语言要点，中间是 API 速查，最后是一张 ES 版本对照表。读不懂的词回前面章节查。

## 类型与值

| 概念 | 要点 |
| --- | --- |
| 原始类型 | `string`、`number`、`boolean`、`null`、`undefined`、`symbol`、`bigint` |
| 引用类型 | `object`（含数组、函数、`Date`、`Map`…） |
| 假值 | `false`、`0`、`-0`、`0n`、`""`、`null`、`undefined`、`NaN` |
| 判断类型 | `typeof`（原始）、`Array.isArray`、`instanceof`、`Object.prototype.toString.call` |
| 判断空值 | `x == null` 同时排除 `null` 与 `undefined` |
| 严格相等 | `===`，`Object.is` 处理 `NaN` 与 `-0` |

```js title="万能类型判断"
const type = (v) =>
  Object.prototype.toString
    .call(v)
    .slice(8, -1)
    .toLowerCase();

type([]);           // "array"
type(null);         // "null"
type(new Date());   // "date"
type(async () => {}); // "asyncfunction"
```

## 声明与作用域

| 关键字 | 作用域 | 提升 | 重复声明 | 可变 |
| --- | --- | --- | --- | --- |
| `var` | 函数 | 提升为 `undefined` | 允许 | 是 |
| `let` | 块 | TDZ，不能提前访问 | 报错 | 是 |
| `const` | 块 | TDZ | 报错 | 否（绑定不可改） |

```js title="TDZ 与 const"
// console.log(x);   // ReferenceError: Cannot access 'x'
let x = 1;

const obj = { a: 1 };
obj.a = 2;           // 可以，修改内容
// obj = {};         // 报错，重新绑定

const arr = [1, 2];
arr.push(3);         // 可以
```

## 数组方法速查

| 方法 | 作用 | 返回 |
| --- | --- | --- |
| `map` | 映射 | 新数组 |
| `filter` | 过滤 | 新数组 |
| `reduce` | 归约 | 累积值 |
| `find` / `findLast` | 找第一个 / 最后一个 | 元素或 `undefined` |
| `findIndex` | 找索引 | 数字 |
| `some` / `every` | 存在 / 全部 | 布尔 |
| `flat(depth)` | 展平 | 新数组 |
| `flatMap` | 映射后展平 | 新数组 |
| `sort` | 排序（原地） | 原数组 |
| `toSorted` | 排序（不原地） | 新数组 |
| `at(i)` | 支持负索引 | 元素 |
| `with(i, v)` | 替换某位 | 新数组 |
| `slice` / `splice` | 截取 / 原地增删 | 新数组 / 被删元素 |
| `Array.from` | 可迭代或类数组转数组 | 新数组 |
| `join` / `split` | 拼接 / 切分 | 字符串 / 数组 |

```js title="常用组合"
const orders = [
  { city: "北京", amount: 120 },
  { city: "上海", amount: 80 },
  { city: "北京", amount: 200 },
];

const byCity = Object.groupBy(orders, (o) => o.city);
const total = orders.reduce((s, o) => s + o.amount, 0);
const revenue = Object.fromEntries(
  Object.entries(byCity).map(([city, list]) => [
    city,
    list.reduce((s, o) => s + o.amount, 0),
  ])
);
```

## 对象与集合

| API | 作用 |
| --- | --- |
| `Object.keys` / `values` / `entries` | 遍历 |
| `Object.fromEntries` | 键值对转对象 |
| `Object.assign` | 浅合并 |
| `Object.freeze` | 冻结（浅） |
| `Object.hasOwn` | 自有属性判断 |
| `Object.groupBy` | 分组（ES2024） |
| `new Set(arr)` | 去重 |
| `new Map([[k, v]])` | 任意键映射 |
| `WeakMap` / `WeakRef` | 不阻止 GC |

```js title="Set 集合运算（ES2025）"
const a = new Set([1, 2, 3]);
const b = new Set([2, 3, 4]);

[...a.union(b)];                 // [1,2,3,4]
[...a.intersection(b)];          // [2,3]
[...a.difference(b)];            // [1]
a.isSubsetOf(new Set([1, 2, 3, 4])); // true
```

## 字符串方法

| 方法 | 说明 |
| --- | --- |
| `padStart` / `padEnd` | 补位 |
| `startsWith` / `endsWith` / `includes` | 判断包含 |
| `replace` / `replaceAll` | 替换（前者只替第一个字符串） |
| `slice` / `substring` | 截取（负索引只有 `slice` 支持） |
| `trim` / `trimStart` / `trimEnd` | 去空白 |
| `split` / `join` | 与数组互转 |
| `at` | 负索引取字符 |
| `matchAll` | 迭代匹配结果 |

```js title="模板与标签模板"
const name = "世界";
`hello ${name}`;

function html(strings, ...values) {
  const escaped = values.map((v) =>
    String(v).replace(/[&<>"']/g, (c) => ({
      "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;",
    })[c])
  );
  return strings.reduce(
    (out, s, i) => out + s + (escaped[i] ?? ""),
    ""
  );
}

html`<p>${'<script>'}</p>`;   // 标签被转义
```

## 函数

| 概念 | 要点 |
| --- | --- |
| 箭头函数 | 无 `this`、无 `arguments`、不能 `new` |
| 默认参数 | 只在传 `undefined` 时生效 |
| 剩余参数 | `...args` 是真数组 |
| 闭包 | 函数 + 它引用的外层变量 |
| 柯里化 | 多参拆成单参 |
| 高阶函数 | 接收或返回函数 |

```js title="参数与解构"
function createUser(name, { age = 18, roles = [] } = {}) {
  return { name, age, roles };
}

createUser("ann");                    // age 18
createUser("bob", { age: 20 });       // age 20
```

## 类与原型

```js title="class 要点"
class Animal {
  static kingdom = "animalia";
  #name;
  #secret() { return "hi"; }

  constructor(name) {
    this.#name = name;
  }

  get name() { return this.#name; }
  set name(v) { this.#name = String(v).trim(); }

  speak() { return `${this.#name} makes a sound`; }
  static create(n) { return new this(n); }
}

class Dog extends Animal {
  constructor(name) {
    super(name);
    this.kind = "dog";
  }
  speak() { return `${super.speak()} (woof)`; }
  static { /* 静态初始化块 */ }
}
```

| 机制 | 说明 |
| --- | --- |
| `super()` | 必须在访问 `this` 之前调用 |
| `static` | 挂在构造函数上而非原型 |
| `#field` | 真正私有，类外无法访问 |
| `instanceof` | 沿原型链查找 |

## 异步

| 概念 | 要点 |
| --- | --- |
| 宏任务 | `setTimeout`、事件回调、IO |
| 微任务 | `Promise.then`、`queueMicrotask`、`await` 后半段 |
| 执行顺序 | 同步 → 微任务清空 → 渲染 → 下一个宏任务 |
| `Promise.all` | 全部成功，任一失败即拒绝 |
| `Promise.allSettled` | 等全部结束，不拒绝 |
| `Promise.race` | 第一个结束的（不论成败） |
| `Promise.any` | 第一个成功的，全失败才拒绝 |

```js title="并发控制"
async function pool(tasks, limit = 5) {
  const results = [];
  let cursor = 0;

  async function worker() {
    while (cursor < tasks.length) {
      const i = cursor++;
      results[i] = await tasks[i]();
    }
  }

  await Promise.all(
    Array.from({ length: Math.min(limit, tasks.length) }, worker)
  );
  return results;
}
```

## 模块

```js title="ESM 速查"
// 命名导出
export const a = 1;
export function b() {}

// 默认导出
export default function main() {}

// 改名与整体导出
export { a as alpha };
export * from "./other.js";

// 导入
import main from "./mod.js";
import { a, b as bee } from "./mod.js";
import * as ns from "./mod.js";
import "./side-effect.css";
const { x } = await import("./dynamic.js");
```

## DOM 与事件

| API | 用途 |
| --- | --- |
| `querySelector` / `querySelectorAll` | 选择元素 |
| `textContent` | 读写文本（安全） |
| `innerHTML` | 读写 HTML（需清洗） |
| `createElement` / `append` | 创建与插入 |
| `classList` / `dataset` | 类名与自定义属性 |
| `addEventListener(type, fn, opts)` | 绑定事件 |
| `getBoundingClientRect` | 位置与尺寸 |
| `closest` | 向上找祖先 |
| `matches` | 是否匹配选择器 |

```js title="事件委托"
list.addEventListener("click", (e) => {
  const btn = e.target.closest("[data-action]");
  if (!btn) return;
  handle(btn.dataset.action);
});
```

## fetch 速查

```js title="常用请求"
const res = await fetch("/api/items", {
  method: "POST",
  headers: { "Content-Type": "application/json" },
  body: JSON.stringify({ name: "a" }),
  credentials: "include",
  signal: AbortSignal.timeout(5000),
});

if (!res.ok) {
  throw new Error(`HTTP ${res.status}`);
}
const data = await res.json();
```

::: warn fetch 只在网络层失败时才 reject
404、500 都算「成功拿到响应」，不会自动进入 `catch`。必须手动检查 `res.ok` 或 `res.status`。
:::

## Node 常用

| 模块 | 用途 |
| --- | --- |
| `node:fs/promises` | 文件读写 |
| `node:path` | 路径 |
| `node:process` | 环境变量、退出 |
| `node:http` | HTTP 服务 |
| `node:child_process` | 子进程 |
| `node:crypto` | 哈希、随机数 |
| `node:stream/promises` | 流式处理 |
| `node:util` | `parseArgs`、`promisify` |

```js title="常用命令"
node --watch app.js
node --env-file=.env app.js
node --experimental-strip-types a.ts
npm ci                # 按 lock 安装
npm run build
npx vite
npx tsc --noEmit
```

## ES 版本对照

| 版本 | 特性 |
| --- | --- |
| ES2015 | `let`/`const`、箭头函数、`class`、`Promise`、模块、解构、`Set`/`Map`、模板字符串 |
| ES2016 | `includes`、`**` |
| ES2017 | `async/await`、`Object.values`/`entries`、`padStart` |
| ES2018 | 异步迭代、对象展开、正则命名分组 |
| ES2019 | `flat`/`flatMap`、`fromEntries`、可选 `catch` 绑定 |
| ES2020 | `?.`、`??`、`BigInt`、动态 `import`、`matchAll` |
| ES2021 | `replaceAll`、逻辑赋值、`Promise.any`、`WeakRef` |
| ES2022 | 顶层 `await`、`#private`、`at()`、`Object.hasOwn` |
| ES2023 | `findLast`、`toSorted`/`toReversed`/`with` |
| ES2024 | `Object.groupBy`、`Promise.withResolvers`、正则 `v` 标志 |
| ES2025 | `Set` 集合运算、迭代器帮助方法、`import` 属性、正则转义 |

## 一页速记

```text title="容易忘的点"
typeof null === "object"         历史 bug，判断用 === null
[] + [] === ""                   都转成字符串再拼
[10, 9, 1].sort()                → [1, 10, 9]，按字符串比
NaN === NaN                      false，用 Object.is
0.1 + 0.2 !== 0.3                浮点，用容差
"5" + 2 → "52"，"5" - 2 → 3      加号会字符串拼接
for (var i) 里的闭包             全是最后一个值
方法传递后 this 丢失             bind 或箭头函数
fetch 404 不会 reject           必须判断 res.ok
JSON.parse(undefined)            抛 SyntaxError
```

::: key 学 JavaScript 的终点
不是背完 API，而是能预测一段代码**会输出什么、会不会崩、哪里慢**。这三件事分别对应执行模型（第 9–10 章）、类型与错误（第 3、11 章）、渲染与内存（第 12 章）。把这三块串起来，剩下都是查文档。
:::

## 小结

- 七个原始类型加对象；假值表、`typeof null`、`NaN` 是必须记住的例外。
- `const`/`let` 是块级作用域且有 TDZ，`var` 只在新代码里不该再出现。
- 数组的 `map`/`filter`/`reduce` 加 `Object.groupBy` 覆盖大部分数据处理。
- `Set` 有集合运算、`Map` 支持任意键、`WeakMap` 不阻止回收。
- 异步执行顺序：同步 → 微任务 → 渲染 → 宏任务。
- `fetch` 只对网络错误 reject，业务错误必须自己判断状态码。
- 事件委托用 `closest` + `dataset`，比给每个子节点绑监听省心。
- 判断一段代码的行为看三件事：执行模型、类型与错误、渲染与内存。
