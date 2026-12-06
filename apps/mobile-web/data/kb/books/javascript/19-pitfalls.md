JavaScript 的坑有个共同点：代码不报错，结果却不对。这一章把最常见的几十个坑和面试高频题列出来，每条都给现象、原因和改法。

## this 相关的坑

```js title="方法被「拆下来」就丢了 this"
const user = {
  name: "ann",
  greet() {
    return `hi ${this.name}`;
  },
};

const fn = user.greet;
fn();                        // "hi undefined"
user.greet();                // "hi ann"

setTimeout(user.greet, 0);   // "hi undefined"
```

三种改法：箭头函数绑定外层 `this`、`bind`、或者包一层箭头函数。

```js title="三种修法"
const bound = user.greet.bind(user);

const obj2 = {
  name: "bob",
  greet() {
    setTimeout(() => console.log(this.name), 0);
  },
};
```

::: warn 回调里用箭头函数要看清外层
箭头函数不会创建自己的 `this`，用的是**定义位置**的 `this`。在对象方法里写箭头函数正常，在普通回调里写箭头函数也可能拿错——关键看它定义在哪儿，而不是调用在哪儿。
:::

## 循环与闭包

```js title="var 循环捕获同一个变量"
for (var i = 0; i < 3; i++) {
  setTimeout(() => console.log(i), 0);   // 3 3 3
}

for (let i = 0; i < 3; i++) {
  setTimeout(() => console.log(i), 0);   // 0 1 2
}
```

::: note 为什么 let 每次迭代是新绑定
`for (let i ...)` 每轮迭代都会创建新的词法环境并复制当前值，所以闭包各捕获各的。`var` 只有函数作用域，三个回调共享同一个 `i`。
:::

## 数组与对象

```js title="sort 默认按字符串比较"
[10, 9, 1].sort();                  // [1, 10, 9]
[10, 9, 1].sort((a, b) => a - b);   // [1, 9, 10]

// 对象数组排序要显式取字段
users.sort((a, b) => a.age - b.age);
```

```js title="对象比较与拷贝"
console.log({} === {});              // false
console.log(NaN === NaN);            // false
console.log(Object.is(NaN, NaN));    // true

const a = { x: 1, nested: { y: 2 } };
const b = { ...a };                  // 浅拷贝
b.nested.y = 99;
console.log(a.nested.y);             // 99，内层共享

const c = structuredClone(a);        // 深拷贝，支持循环引用
c.nested.y = 1;
console.log(a.nested.y);             // 99
```

| 拷贝方式 | 层级 | 限制 |
| --- | --- | --- |
| `{ ...a }` / `Object.assign` | 一层 | 内层共享 |
| `JSON.parse(JSON.stringify(a))` | 全层 | 丢 `undefined`、函数、`Date` 变字符串 |
| `structuredClone` | 全层 | 不支持函数与原型方法 |
| `lodash.cloneDeep` | 全层 | 引入依赖 |

```js title="稀疏数组与空位的陷阱"
const arr = [1, , 3];
arr.length;              // 3
arr.map((x) => x * 2);   // [2, <1 empty item>, 6]，空位被跳过
arr.forEach(() => {});   // 只执行 2 次

[].every(() => false);   // true，空数组永真
```

## 类型转换

```js title="经典怪癖"
[] + [];            // ""
[] + {};            // "[object Object]"
[] == false;        // true
null == undefined;  // true
null === undefined; // false
typeof null;        // "object"（历史遗留）
"5" - 2;            // 3
"5" + 2;            // "52"
+"";                // 0
+"abc";             // NaN
```

```js title="安全的写法"
Number("5");              // 5
Number.parseInt("12px");  // 12
Number.isFinite("5");     // false，不做转换
isNaN("5");               // true（会先转换，别用）
Number.isNaN("5");        // false

// 比较用 ===，只有 null/undefined 判断可以宽松
if (value == null) { }    // 同时排除 null 与 undefined
```

::: danger 别在对 number 判 `undefined` 时用 `typeof`
`typeof null === "object"` 是语言 bug，无法修复。判断 `null` 用 `=== null`，判断「不存在」用 `value === undefined || value === null` 或 `value == null`。
:::

## 数值与精度

```js title="浮点"
0.1 + 0.2;                    // 0.30000000000000004
0.1 + 0.2 === 0.3;            // false
Math.abs(0.1 + 0.2 - 0.3) < 1e-9;   // true

// 金额用整数分
const price = 1999;           // 19.99 元
price / 100;                  // 19.99

// 大整数用 BigInt
9007199254740993n + 1n;       // 9007199254740994n
Number.MAX_SAFE_INTEGER;      // 9007199254740991
```

## 异步与顺序

```js title="输出顺序面试题"
console.log(1);

setTimeout(() => console.log(2), 0);

Promise.resolve().then(() => console.log(3));

queueMicrotask(() => console.log(4));

console.log(5);

// 依次输出：1 5 3 4 2
```

::: tip 记住这个顺序
同步代码 → 微任务队列（`Promise.then`、`queueMicrotask`、`await` 后半段）→ 渲染 → 下一个宏任务（`setTimeout`、事件回调）。这就是为什么「Promise 比 setTimeout 先执行」。
:::

```js title="await 的位置影响很大"
async function a() {
  await null;          // 产生一次微任务
  return 1;
}

// 等价于
function b() {
  return Promise.resolve(null).then(() => 1);
}
```

## 相等与引用

```js title="Object.is 与 === 的差异"
Object.is(0, -0);        // false
0 === -0;                // true
Object.is(NaN, NaN);     // true
NaN === NaN;             // false

// 判断数组包含 NaN
[NaN].indexOf(NaN);      // -1
[NaN].includes(NaN);     // true
```

## JSON 的坑

```js title="序列化会丢东西"
const data = {
  id: 1,
  when: new Date("2026-01-01"),
  fn: () => {},
  undef: undefined,
  nested: { arr: [() => {}] },
};

JSON.stringify(data);
// {"id":1,"when":"2026-01-01T00:00:00.000Z","nested":{"arr":[null]}}

// 循环引用会抛 TypeError
const a = {};
a.self = a;
// JSON.stringify(a);   // TypeError: Converting circular structure
```

| 值 | `JSON.stringify` 结果 |
| --- | --- |
| `undefined` / 函数 / `Symbol` | 对象里省略，数组里变 `null` |
| `Date` | ISO 字符串 |
| `NaN` / `Infinity` | `null` |
| `Map` / `Set` | `{}` |
| BigInt | 抛 `TypeError` |

## 内存泄漏

```js title="四个最常见的泄漏"
// 1. 忘记解绑监听
el.addEventListener("scroll", onScroll);
// 卸载组件时
// el.removeEventListener("scroll", onScroll);

// 2. 定时器没清
const id = setInterval(tick, 1000);
// clearInterval(id);

// 3. 闭包持有大对象
const cache = new Map();
function remember(key, hugeData) {
  cache.set(key, hugeData);   // 永不删除
}

// 4. 全局缓存无限增长
const registry = {};
function register(name, value) {
  registry[name] = value;     // 用 WeakMap 或设上限
}
```

::: note 怎么查泄漏
Chrome 的 Memory 面板：录两次 Heap Snapshot 做对比（Comparison），看哪些对象「进了却没出来」；Performance 面板录制时开 Memory 复选框，观察 JS Heap 的锯齿曲线是否持续上升。
:::

## 高频面试题

```js title="1. 手写防抖"
function debounce(fn, wait = 300) {
  let timer = null;
  return function (...args) {
    clearTimeout(timer);
    timer = setTimeout(() => fn.apply(this, args), wait);
  };
}
```

```js title="2. 手写节流"
function throttle(fn, interval = 300) {
  let last = 0;
  return function (...args) {
    const now = Date.now();
    if (now - last < interval) return;
    last = now;
    fn.apply(this, args);
  };
}
```

```js title="3. 手写 Promise.all"
function all(promises) {
  return new Promise((resolve, reject) => {
    const results = [];
    let done = 0;
    if (promises.length === 0) return resolve(results);

    promises.forEach((p, i) => {
      Promise.resolve(p).then((v) => {
        results[i] = v;
        if (++done === promises.length) resolve(results);
      }, reject);
    });
  });
}
```

```js title="4. 手写 new"
function myNew(Ctor, ...args) {
  if (typeof Ctor !== "function") {
    throw new TypeError("不是函数");
  }
  const obj = Object.create(Ctor.prototype);
  const ret = Ctor.apply(obj, args);
  return ret !== null && typeof ret === "object" ? ret : obj;
}
```

```js title="5. 手写 call"
Function.prototype.myCall = function (ctx, ...args) {
  const key = Symbol("fn");
  ctx = ctx == null ? globalThis : Object(ctx);
  ctx[key] = this;
  const result = ctx[key](...args);
  delete ctx[key];
  return result;
};
```

```js title="6. 深拷贝（含循环引用）"
function deepClone(value, seen = new WeakMap()) {
  if (value === null || typeof value !== "object") {
    return value;
  }
  if (seen.has(value)) return seen.get(value);

  const out = Array.isArray(value)
    ? []
    : Object.create(Object.getPrototypeOf(value));

  seen.set(value, out);
  for (const key of Reflect.ownKeys(value)) {
    const desc = Object.getOwnPropertyDescriptor(value, key);
    if (!desc) continue;
    if ("value" in desc) {
      desc.value = deepClone(desc.value, seen);
    }
    Object.defineProperty(out, key, desc);
  }
  return out;
}
```

```js title="7. 扁平数组转树"
function toTree(list, idKey = "id", pidKey = "pid") {
  const map = new Map(list.map((n) => [n[idKey], { ...n, children: [] }]));
  const roots = [];

  for (const node of map.values()) {
    const parent = map.get(node[pidKey]);
    if (parent) parent.children.push(node);
    else roots.push(node);
  }
  return roots;
}
```

::: key 面试题的价值在于「说清原理」
手写实现时把关键点讲出来比写完更重要：防抖讲「每次重置定时器」，节流讲「固定节流点」，`Promise.all` 讲「结果保序 + 计数收敛」，`new` 讲「四步：建对象、连原型、执行、返回判断」。
:::

## 小结

- 方法被传递或解构后 `this` 会丢失，用 `bind` 或箭头函数修复。
- `var` 在循环里共享同一个变量，`let` 每轮迭代都创建新绑定。
- `sort` 默认按字符串比较，数字和对象数组必须传比较函数。
- 对象比较比的是引用，深拷贝用 `structuredClone`，`JSON` 方式会丢信息。
- 浮点比较用容差或整数分，超大整数用 `BigInt`。
- 执行顺序是同步 → 微任务 → 宏任务，`Promise` 永远比 `setTimeout` 先跑。
- `typeof null` 是历史 bug，判断空值用 `=== null` 或 `== null`。
- 内存泄漏四大来源：未解绑的监听、未清理的定时器、闭包持有大对象、无限增长的缓存。
