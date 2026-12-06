设计模式在 JavaScript 里的形态和其他语言不同：没有接口约束、函数是一等公民、对象可以随时扩展。所以这里讲的都是**在这个语言里真正会出现**的模式，而不是从 C++ 照搬的二十三种。

## 模块模式与命名空间

ESM 出现之前，防止全局污染靠 IIFE 包一层；现在直接用模块，但「只暴露必要接口」的思路没变。

```js title="cache.js：闭包做私有状态"
let store = new Map();

export function get(key) {
  return store.get(key);
}

export function set(key, value) {
  store.set(key, value);
}

export function clear() {
  store = new Map();
}
```

```js title="用 class 私有字段代替闭包"
export class Counter {
  #count = 0;

  inc() {
    this.#count += 1;
    return this.#count;
  }

  get value() {
    return this.#count;
  }
}
```

::: tip 模块就是天然的单例
ESM 模块只会求值一次，模块级的变量在所有导入方之间共享。以前需要单例模式干的事，现在导出一个实例就够了。
:::

## 观察者与发布订阅

两者常被混用，差别在「谁持有谁」：观察者模式里被观察者持有观察者列表，发布订阅中间多了个事件中心。

```js title="事件中心（发布订阅）"
export function createEmitter() {
  const listeners = new Map();

  return {
    on(event, fn) {
      if (!listeners.has(event)) listeners.set(event, new Set());
      listeners.get(event).add(fn);
      // 返回取消订阅函数，比要求调用方记住引用更安全
      return () => listeners.get(event)?.delete(fn);
    },
    emit(event, payload) {
      for (const fn of listeners.get(event) ?? []) {
        try {
          fn(payload);
        } catch (e) {
          console.error(`listener failed: ${event}`, e);
        }
      }
    },
    clear() {
      listeners.clear();
    },
  };
}
```

```js title="使用"
const bus = createEmitter();
const off = bus.on("order:paid", (order) => {
  console.log("发货", order.id);
});

bus.emit("order:paid", { id: 7 });
off();
bus.emit("order:paid", { id: 8 });    // 不再触发
```

::: warn 监听器一定要能取消
订阅了却无法取消，就会造成内存泄漏和「一个事件触发十次」的诡异现象。所有 `on` 都返回取消函数，是成本最低的约定。
:::

## 工厂与单例

```js title="工厂函数：返回能力不同的对象"
function createLogger({ level = "info", sink = console } = {}) {
  const levels = ["debug", "info", "warn", "error"];
  const min = levels.indexOf(level);

  return {
    log(lv, msg, meta) {
      if (levels.indexOf(lv) < min) return;
      sink[lv === "debug" ? "log" : lv](msg, meta ?? "");
    },
  };
}

const log = createLogger({ level: "warn" });
log.log("info", "不会输出");
log.log("error", "会输出");
```

```js title="惰性单例"
let client = null;

export function getDb() {
  if (!client) {
    client = createClient(process.env.DATABASE_URL);
  }
  return client;
}
```

| 模式 | 解决什么 | 常用替代 |
| --- | --- | --- |
| 工厂函数 | 创建过程复杂、配置多样 | 直接 `new` |
| 单例 | 全局唯一资源（连接、配置） | 模块级变量 |
| 建造者 | 参数特别多的对象 | 配置对象 |
| 原型 | 大量相似对象共享方法 | class |

## 策略与状态

```js title="策略：用表替代 if-else 链"
const pricing = {
  normal: (cents) => cents,
  vip: (cents) => Math.round(cents * 0.9),
  svip: (cents) => Math.round(cents * 0.8),
};

function pay(cents, level = "normal") {
  const strategy = pricing[level];
  if (!strategy) throw new Error(`未知会员等级: ${level}`);
  return strategy(cents);
}

pay(10000, "vip");    // 9000
```

```js title="状态机：把非法状态转换变成数据"
const transitions = {
  created: ["paid", "cancelled"],
  paid: ["shipped", "refunded"],
  shipped: ["delivered"],
  delivered: ["refunded"],
  cancelled: [],
  refunded: [],
};

function canTransition(from, to) {
  return (transitions[from] ?? []).includes(to);
}

canTransition("created", "shipped");   // false
canTransition("paid", "shipped");      // true
```

::: key 状态表比嵌套 if 好维护
订单、工单、审批流这类对象，状态一多 `if/else` 就会失控。把「合法转换」写成数据表，加状态就是加一行，校验函数只有一份。
:::

## 装饰器与中间件

```js title="函数装饰器"
function withTiming(fn, label) {
  return async (...args) => {
    const start = performance.now();
    try {
      return await fn(...args);
    } finally {
      console.log(`${label}: ${(performance.now() - start).toFixed(1)}ms`);
    }
  };
}

const loadUsers = withTiming(async () => {
  const res = await fetch("/api/users");
  return res.json();
}, "loadUsers");
```

```js title="洋葱中间件"
function compose(middlewares) {
  return (ctx, next = async () => {}) => {
    let i = -1;
    const dispatch = (n) => {
      if (n <= i) return Promise.reject(new Error("next 被重复调用"));
      i = n;
      const fn = middlewares[n];
      if (!fn) return Promise.resolve();
      return Promise.resolve(fn(ctx, () => dispatch(n + 1)));
    };
    return dispatch(0);
  };
}

const run = compose([
  async (ctx, next) => {
    ctx.t0 = performance.now();
    await next();
    ctx.ms = performance.now() - ctx.t0;
  },
  async (ctx, next) => {
    ctx.body = "hello";
    await next();
  },
]);

const ctx = {};
await run(ctx);
console.log(ctx.body, Math.round(ctx.ms));
```

::: note 装饰器在 JS 里的现状
标准装饰器语法（`@decorator`）已经进入 Stage 3，TypeScript 5 与部分打包器支持，但浏览器和 Node 尚未原生支持。生产代码里通常仍以高阶函数或中间件的方式实现同样的效果。
:::

## 函数式组合

```js title="pipe / compose / curry"
const pipe = (...fns) => (x) => fns.reduce((acc, f) => f(acc), x);
const compose = (...fns) => pipe(...fns.reverse());

const trim = (s) => s.trim();
const lower = (s) => s.toLowerCase();
const dashes = (s) => s.replace(/\s+/g, "-");

const slugify = pipe(trim, lower, dashes);
slugify("  Hello World  ");        // "hello-world"

const curry = (fn) => {
  const arity = fn.length;
  const collect = (args) => (...more) =>
    args.length + more.length >= arity
      ? fn(...args, ...more)
      : collect([...args, ...more]);
  return collect([]);
};

const add3 = curry((a, b, c) => a + b + c);
add3(1)(2)(3);                     // 6
add3(1, 2)(3);                     // 6
```

| 概念 | 作用 |
| --- | --- |
| 纯函数 | 同样输入必然同样输出，无副作用，易于测试 |
| 不可变数据 | 不原地修改，便于追踪变化 |
| 高阶函数 | 接收或返回函数 |
| 函数组合 | 用小函数拼出复杂逻辑 |

::: warn 别为了函数式而函数式
`pipe` 到第十二个函数、`curry` 到调用方看不懂参数顺序，就该考虑拆开。**可读性优先于纯度**，尤其在业务代码里。
:::

## 不可变数据与纯函数

```js title="更新的几种写法"
const state = [
  { id: 1, done: false, title: "写测试" },
  { id: 2, done: false, title: "改文档" },
];

// 翻转某一项
const next = state.map((t) =>
  t.id === 1 ? { ...t, done: true } : t
);

// 不可变地写入嵌套路径
function setIn(obj, keys, value) {
  if (keys.length === 0) return value;
  const [k, ...rest] = keys;
  return { ...obj, [k]: setIn(obj[k] ?? {}, rest, value) };
}

setIn({ a: { b: 1 } }, ["a", "b"], 2);   // { a: { b: 2 } }
```

::: tip reduce 是最长的函数
90% 的「需要循环加临时变量」都能写成 `reduce`、`map`、`filter` 的组合。写的时候先想「数据从什么变成什么」，再选方法，比先写 `for` 快得多。
:::

## 反模式

| 反模式 | 后果 | 改法 |
| --- | --- | --- |
| 全局可变状态 | 任何地方都能改，问题无法复现 | 模块内私有 + 显式接口 |
| 过深嵌套回调 | 可读性崩塌 | `async/await` |
| `new` 但忘了 `new` | 污染全局、`this` 指向错误 | 用工厂函数 |
| 到处 `try/catch` 吞错 | 问题藏起来 | 边界处理 + 上报 |
| 隐式类型转换 | 偶发 bug | `===`、显式 `Number()` |
| 把配置写死在逻辑里 | 改一处要动十处 | 配置上提为参数 |

## 小结

- 模块就是天然的单例，私有状态用闭包或 `#` 私有字段。
- 事件中心要返回取消订阅函数，否则必然泄漏和重复触发。
- 工厂函数比复杂构造函数更可控，配置对象替代长参数列表。
- 策略表和状态表能替代大部分 `if/else` 链，且易于扩展。
- 中间件本质是 `compose` 出来的洋葱模型，`next` 只能调用一次。
- 函数式组合让小函数可测、可复用，但可读性优先于纯度。
- 不可变更新用展开与 `map`，深层更新要写工具函数或引入库。
- 全局可变状态、吞错、隐式转换是三个最该避免的反模式。
