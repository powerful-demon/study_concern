按钮绑定事件时不小心写成 `setTimeout(this.count++, 1000)`，控制台不报错，计数却完全没更新；把对象方法赋给变量之后再调用，报「无法读取 undefined 的属性」。两种故障背后是同一个原因：`this` 的值不取决于函数在哪定义，而取决于它在哪被调用、用什么方式调用。

```js title="lost-this.js"
const counter = {
  n: 0,
  inc() { setTimeout(this.add, 10); },   // 传递函数时 this 丢失
  add() { this.n += 1; },
};
counter.inc();
console.log(counter.n);          // 0
```

`setTimeout` 拿到的是函数本身，调用它时没有接收者，`this.add` 里的 `this` 在非严格模式下指向全局对象，`this.n` 加到的是无关对象。把回调换成箭头函数，或者提前 `bind` 好，问题才会消失。闭包让函数记住定义时的环境，`this` 让函数拿到调用时的上下文，本章把函数形态、作用域、闭包、`this` 和高阶函数拆开讲，最后落到几个每天都用的工具函数上。

## 声明、表达式与箭头函数的差异

三种写法语法上平起平坐，行为上却有明确分工。函数声明整体提升，可以在定义之前调用；函数表达式按变量声明的规则处理，`const` 版本在定义前处于暂时性死区；箭头函数没有自己的 `this`、`arguments` 与 `prototype`，也不能用 `new` 调用。

| 特性 | 函数声明 | 函数表达式 | 箭头函数 |
| --- | --- | --- | --- |
| 是否提升 | 整体提升，可直接调用 | 不提升取值 | 不提升取值 |
| 自有 `this` | 有 | 有 | 无，取外层 |
| `arguments` | 有 | 有 | 无 |
| 可否 `new` | 可以 | 可以 | 不可以 |
| `prototype` 属性 | 有 | 有 | 无 |
| 典型用途 | 具名逻辑 | 回调、条件定义 | 短回调、保留外层 `this` |

```js title="forms.js"
console.log(hoisted());   // 'ok'，函数声明整体提升
function hoisted() { return 'ok'; }
const expr = function named() { return typeof named; };
console.log(expr());      // 'function'，具名表达式内部可递归
console.log(typeof (() => 1).prototype); // 'undefined'，不能当构造器
```

具名函数表达式的好处是调用栈里看得见名字，调试时栈帧不会显示成一串 anonymous。箭头函数适合一行回调，但一旦需要动态 `this`，或者要作为构造器使用，就必须换回普通函数。

## 参数：默认值、剩余参数与 arguments

现代参数列表有三种写法：默认参数、剩余参数和解构参数。`arguments` 是旧时代留下的类数组对象，有 `length` 和下标却没有数组方法，需要 `Array.from(arguments)` 转换；箭头函数里根本拿不到 `arguments`。

```js title="params.js"
function legacy(a, b) {
  console.log(arguments instanceof Array, arguments.length); // false 3
  return a + b;
}
legacy(1, 2, 3);
function modern(a = 1, ...rest) { return [a, rest.length, rest]; }
console.log(modern(undefined, 2, 3)); // [1, 2, [2, 3]]
function range(from, to = from + 9) { return [from, to]; }
console.log(range(5), range.length);  // [5, 14] 1
```

默认值只在实参为 `undefined` 时生效，传 `null` 会照原样成为参数值。默认值表达式在调用时求值，每次调用都会重新执行，所以默认值写成对象时不会在不同调用之间共享；有默认值的参数也不计入 `Function.length`。

## 变量提升、函数提升与块内函数

`var` 声明被提升到函数顶部并初始化为 `undefined`，函数声明被整体提升；`let` 与 `const` 也被提升但不初始化，声明语句执行前访问会抛错。函数声明写在块内时，严格模式下属块级作用域，块外不可见。

```js title="hoisting.js"
console.log(typeof fnDecl);     // 'function'，整体提升
console.log(typeof varValue);   // 'undefined'，只提升声明
function fnDecl() {}
var varValue = 1;
if (true) {
  function inner() { return 'block'; }  // 严格模式下属于块作用域
  console.log(inner());        // 'block'
}
try {
  inner();
} catch (e) {
  console.log(e.name);          // 'ReferenceError'，块外不可见
}
```

::: tip 类数组与可迭代对象
`[...arguments]` 与 `Array.from(arguments)` 都能得到真数组，但现代代码直接用剩余参数代替它：参数数量和类型更直观，也不会在箭头函数里失效。
:::

## 作用域链与闭包

函数在定义时记录外层词法环境，形成作用域链。执行时查找变量先找局部环境，再沿作用域链往外找，直到全局。闭包指函数持有对外层变量的引用，即使外层函数已经返回，这些变量也不会被回收。

```js title="closure.js"
const createCounter = (start = 0) => {
  let count = start;            // 外层函数的局部变量，被闭包持有
  return {
    inc: () => ++count,
    get value() { return count; },
  };
};
const c1 = createCounter();
const c2 = createCounter(10);
c1.inc();
c2.inc();
console.log(c1.value, c2.value); // 1 11，各自独立
```

闭包最常见的用途有三个：私有变量（外部无法直接读到 `count`）、状态持有（多次调用共享同一份数据）、函数工厂（预设参数后返回新函数）。闭包也是内存泄漏的常见来源，当它挂在大对象、定时器或 DOM 监听器上时，被引用的数据会一直存活，下面 `attach` 里的 `data` 就无法被回收。

```js title="closure-leak.js"
let cache = null;
function attach() {
  const data = new Array(1e5).fill('x');
  cache = () => data.length;    // 闭包持有 data，无法释放
}
attach();
console.log(cache());           // 100000
cache = null;                   // 解除引用，data 才可能被回收
```

::: warn 定时器与监听器
`setInterval` 回调里引用的外部变量在 `clearInterval` 之前永远不会被回收。SPA 路由切换时忘记清理定时器与事件监听，是内存曲线持续上涨的最常见原因。
:::

## this 的五种绑定规则

`this` 的判定按优先级依次检查：`new` 调用新建的对象、`call`/`apply`/`bind` 显式指定的对象、`obj.method()` 的隐式绑定、默认绑定（严格模式为 `undefined`，非严格模式为全局对象）。箭头函数跳过全部规则，直接取外层 `this`。

```js title="this.js"
'use strict';
function who() { return this && this.name; }
const obj = { name: 'obj', who };
const other = { name: 'other' };
console.log(who());               // undefined，默认绑定
console.log(obj.who());           // 'obj'，隐式绑定
console.log(who.call(other));     // 'other'，显式绑定
console.log(who.bind(other)());   // 'other'，永久绑定
```

箭头函数没有自己的 `this`，`call` 与 `bind` 都无法改变它，这使它特别适合放在回调里，也意味着不该把箭头函数当成对象方法或构造器。

```js title="arrow-this.js"
const team = {
  name: 'core',
  members: ['a', 'b'],
  list() {
    return this.members.map((m) => `${this.name}/${m}`);
  },
  listBroken() {
    return this.members.map(function (m) {  // this 是 undefined
      return `${this.name}/${m}`;
    });
  },
};
console.log(team.list());     // ['core/a', 'core/b']
try {
  team.listBroken();
} catch (e) {
  console.log(e.name);        // 'TypeError'
}
function Person(name) { this.name = name; } // new 绑定，this 是新对象
console.log(new Person('p').name);  // 'p'
```

## 丢失 this 的三类典型场景

三种写法最容易丢 `this`：把方法当回调传出去、把方法赋值给变量、用解构从对象上取方法。三者本质一致，都是把「有接收者的调用」变成了「裸函数调用」。

```js title="method-lost.js"
'use strict';
const printer = {
  prefix: '>',
  print(text) { return `${this.prefix} ${text}`; },
};
const { print } = printer;
try {
  print('hi');                  // 解构后丢失接收者
} catch (e) {
  console.log(e.name);          // 'TypeError'
}
console.log(printer.print.bind(printer)('hi'));  // '> hi'
```

`setTimeout(obj.method, 0)` 与 `arr.forEach(obj.method)` 属于同一类问题：库只拿到函数，不知道它属于谁。修复方式只有三种：箭头包装成 `() => obj.method()`、预先 `bind`、或改用类字段形式的箭头函数。React 早期在构造函数里 `bind`、Vue 选项式 API 自动绑定方法，都是针对这条规则的工程化规避。

## call、apply、bind 与纯函数

`call` 与 `apply` 的区别只在参数形式：前者逐个传参，后者传数组或类数组。`bind` 返回新函数并永久固定 `this`，同时可以预设部分参数，这就是部分应用；但它绑定的 `this` 无法被后续 `call` 覆盖，这叫硬绑定。

```js title="bind.js"
function greet(greeting, name) { return `${greeting} ${this.role}`; }
const ctx = { role: 'admin' };
console.log(greet.call(ctx, 'hi', 'Ada'));    // 'hi admin'
console.log(greet.apply(ctx, ['hi', 'Ada'])); // 'hi admin'
const helloAdmin = greet.bind(ctx, 'hello');  // 预设第一个参数
console.log(helloAdmin('Lee'));               // 'hello admin'
```

纯函数满足两个条件：相同输入永远得到相同输出，且不修改任何外部状态。它让测试变简单，也让缓存变得可行——只有纯函数的结果才能安全复用。副作用包括写日志、发请求、改 DOM、修改传入对象。业务代码不必追求完全无副作用，但要让数据处理保持纯函数，把 I/O 收敛到边缘层。

```js title="pure.js"
const addMutable = (list, item) => {
  list.push(item);                // 副作用：改动了入参
  return list;
};
const addPure = (list, item) => [...list, item];
const base = [1, 2];
console.log(addPure(base, 3), base);  // [1, 2, 3] [1, 2]
const memo = (fn, cache = new Map()) => (n) => {
  if (!cache.has(n)) cache.set(n, fn(n));
  return cache.get(n);
};
console.log(memo((n) => n * 2)(21)); // 42，纯函数才能安全缓存
```

## 柯里化、compose 与 pipe

柯里化把多参数函数改造成一次一个参数的函数序列，组合与管道把单参数函数串起来，两者都是函数式编程的基础零件。

```js title="curry.js"
function curry(fn) {
  return function curried(...args) {
    if (args.length >= fn.length) return fn.apply(this, args);
    return (...next) => curried.apply(this, [...args, ...next]);
  };
}
const curried = curry((a, b, c) => a + b + c);
console.log(curried(1)(2)(3), curried(1, 2)(3)); // 6 6
const pipe = (...fns) => (x) => fns.reduce((v, f) => f(v), x);
const exclaim = (s) => `${s}!`;
console.log(pipe((s) => s.trim(), (s) => s.toUpperCase(), exclaim)(' hi '));
```

`compose` 与 `pipe` 只差求值方向：前者从右到左，后者从左到右，`reduceRight` 天然适合实现 `compose`。组合的价值在于让数据流一眼可见，调试时也能逐层插入日志函数而不改原逻辑。

::: note 柯里化不等于部分应用
部分应用固定已有参数、返回等待剩余参数的函数；柯里化要求严格一次一个参数。`bind` 实现的是部分应用，`curry` 实现的才是柯里化，两者常被混用称呼。
:::

## once、debounce 与递归

`once` 保证函数只执行一次，适合初始化与埋点去重；`debounce` 在停止触发一段时间后才执行，适合搜索框与窗口尺寸变化。`once` 内部的 `done` 在返回的函数之间共享，正是闭包最朴素的用法；节流与防抖的区别（是否允许期间执行）放到事件章节展开。

```js title="once-debounce.js"
const once = (fn) => {
  let done = false;
  let result;
  return (...args) => {
    if (!done) { done = true; result = fn(...args); }
    return result;
  };
};
const init = once((x) => `init ${x}`);
console.log(init(1), init(2));          // 'init 1' 'init 1'
const debounce = (fn, ms) => {          // 停止触发 ms 毫秒后才执行
  let timer = null;
  return (...args) => {
    clearTimeout(timer);
    timer = setTimeout(() => fn(...args), ms);
  };
};
console.log(typeof debounce((q) => q, 300)); // 'function'，稍后才执行
```

递归处理 DOM 树、目录、评论回复这类天然分层的结构最直观，但深度受限于调用栈，超过约一万层就会抛 `RangeError`。尾调用优化（TCO）写在规范里，V8 却没有实现，浏览器与 Node 都别指望递归自动变成循环。

```js title="recursion.js"
const tree = {
  name: 'root',
  children: [
    { name: 'a', children: [] },
    { name: 'b', children: [{ name: 'b1', children: [] }] },
  ],
};
function walk(node, depth = 0, out = []) {
  out.push(`${depth}:${node.name}`);
  for (const c of node.children) walk(c, depth + 1, out);
  return out;
}
console.log(walk(tree).join(' '));  // '0:root 1:a 1:b 2:b1'
// 深度不可控时改成显式栈，避免爆栈
function iterative(root) {
  const out = [];
  const stack = [[root, 0]];
  while (stack.length) {
    const [node, depth] = stack.pop();
    out.push(`${depth}:${node.name}`);
    [...node.children].reverse()          // 保持从左到右
      .forEach((c) => stack.push([c, depth + 1]));
  }
  return out;
}
console.log(iterative(tree).join(' '));
```

::: danger 不要指望尾递归优化
`f(n - 1, acc + n)` 这样的尾递归写完优雅，在 V8 里依然是普通递归。深度可能过千时请改写为循环或显式栈；需要分治处理超大数组时，用分块循环配合小规模递归。
:::

## 小结

- 函数声明整体提升，函数表达式与箭头函数按变量规则处理；箭头函数没有 `this`、`arguments`、`prototype`，不能 `new`，适合回调而不适合当方法。
- 默认参数与剩余参数已经可以完全替代 `arguments`，默认值按参数顺序在调用时求值，有默认值的参数不计入 `Function.length`。
- 块内函数声明在严格模式下属块级作用域，块外不可见；用 `const` 加函数表达式写工具函数，行为最可预测。
- 闭包让函数持有外层变量，适合做私有状态与函数工厂，也会延长变量生命周期；挂在定时器与监听器上的闭包是内存上涨的常见原因。
- `this` 的优先级是：`new` 绑定、显式 `call`/`apply`/`bind`、隐式调用者、默认绑定；箭头函数跳过全部规则，取定义处的 `this`。
- 方法被当回调传递、赋给变量、解构取出时都会丢失 `this`，修复手段是箭头包装、`bind` 或类字段箭头函数。
- `bind` 是硬绑定并可做部分应用；柯里化、`pipe`、`once`、`debounce` 都用闭包实现，是函数式组合的基础零件。
- 递归深度不可控时改写为循环或显式栈；纯函数让结果可以被安全缓存，副作用应收敛到 I/O 边缘层。
