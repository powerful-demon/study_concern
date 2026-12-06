打开控制台敲下三行代码，得到的结果很值得玩味：

```js title="console-1.js"
typeof null;          // 'object'，实现缺陷，兼容性约定
[] == false;          // true
'' == 0;              // true
```

第一行是语言诞生初期留下的历史包袱，属于实现缺陷，被当作兼容性约定永久保留；后两行则是规范里写得清清楚楚、有严格推导步骤的规则。把这三条归为「JS 很怪」并不能解决问题，下一行代码照样会出错。真正有效的办法是搞清楚抽象相等比较的推导流程和 `typeof` 的判定逻辑，然后让脑子里对每个表达式都有确定的预期。本章沿声明、转换、比较、运算的顺序，把最底层的规则逐一拆开，它们也是函数、类、模块各章的公共底座。

## 七种原始类型与对象

JavaScript 的运行时类型只有八种：七种原始类型，加上唯一的引用类型 `Object`。ES2020 加入 `BigInt` 后，原始类型列表最终定型。

| 类型 | 字面量示例 | `typeof` 结果 | 说明 |
| --- | --- | --- | --- |
| `string` | `'abc'` 或 `` `abc` `` | `'string'` | 不可变，长度以 UTF-16 码元计 |
| `number` | `42`、`1.5`、`0x1f` | `'number'` | 双精度浮点，无单独整型 |
| `boolean` | `true` 或 `false` | `'boolean'` | 只有两个值 |
| `undefined` | `undefined` | `'undefined'` | 变量已声明但没有值 |
| `null` | `null` | `'object'` | 表示有意置空，见下文 |
| `symbol` | `Symbol('id')` | `'symbol'` | 唯一且不可重复，常作属性键 |
| `bigint` | `9007199254740993n` | `'bigint'` | 任意精度整数，不能混算 |
| `Object` | `{}`、`[]`、函数、`Date` | `'object'` 或 `'function'` | 引用类型，可自由扩展 |

原始类型的共同点是值不可变、按值比较、除 `null` 与 `undefined` 外都能自动装箱出临时对象。`'abc'.toUpperCase()` 能运行，是因为引擎临时把字符串包装成 `String` 对象、调用方法，随后丢弃该对象，原字符串一个字符都没变：

```js title="boxing.js"
const s = 'abc';
console.log(s.toUpperCase());        // 'ABC'
console.log(s);                      // 'abc'，原始值不变
console.log(new String('abc'));      // [String: 'abc']，包装对象
console.log(typeof new String('a')); // 'object'，不是 'string'
```

引用类型按引用比较，两个内容完全相同的对象也不是同一个值，判断内容相等必须自己写比较函数或借助深比较库。`number` 存在精度边界：安全整数上限是 2 的 53 次方减一，超过该范围的整数运算可能悄悄丢精度；需要精确大整数时用 `BigInt`，表示金额时用整数分单位。

::: warn 浮点数不是 JS 的锅
`0.1 + 0.2` 的结果是 0.30000000000000004，原因是 IEEE 754 双精度无法精确表示 0.1。比较结果时用 `Math.abs(a - b) < 1e-10`，展示时交给 `toFixed` 或 `Intl.NumberFormat`，不要指望相等比较。
:::

## typeof 与全部类型判定手段

`typeof` 是最快的判定方式，但有两处不可靠：`typeof null` 返回 `'object'`；对未声明变量返回 `'undefined'` 而不抛错，这一特性反而适合做存在性检查。它也无法区分数组、`Date`、正则与普通对象，这些一律返回 `'object'`。`Object.prototype.toString` 返回形如 `[object Array]` 的标签，标签来自内部槽，不受对象自身属性改写影响，封装成工具函数即可覆盖绝大多数场景：

```js title="typecheck.js"
const toString = Object.prototype.toString;
const getType = (v) => toString.call(v).slice(8, -1).toLowerCase();

console.log(getType(null));         // 'null'
console.log(getType([]));           // 'array'
console.log(getType(new Date()));   // 'date'
console.log(getType(/x/));          // 'regexp'
console.log(getType(new Map()));    // 'map'
console.log(getType(1n));           // 'bigint'
```

数组有专门且更高效的 `Array.isArray()`，它能跨 realm 工作，而 `instanceof Array` 在 iframe 场景下会失效。`Number.isInteger`、`Number.isNaN`、`Number.isFinite` 是检测数值状态的正确入口，它们不做类型转换，比全局的 `isNaN` 与 `isFinite` 安全得多；`typeof` 对函数返回 `'function'`，也是判断可调用的标准方式。

::: tip `null` 的 typeof 为什么改不了
早期实现用类型标签的低位识别原始值，`null` 对应的指针是全零，引擎因此把它当成对象。修正会让依赖 `typeof x === 'object'` 的旧代码集体出错，所以规范选择保留。代码里一律用 `x === null` 判定。
:::

## var、let、const 与暂时性死区

`var` 是函数作用域且带变量提升，`let` 与 `const` 是块级作用域且活在暂时性死区（TDZ）里。TDZ 指的是从块开始到声明语句执行之前的那段时间，此时访问该变量直接抛出 `ReferenceError`，而不是像 `var` 那样得到一个 `undefined`。这个设计让「先使用后声明」的代码立刻暴露问题。

```js title="tdz.js"
try {
  console.log(value);   // 抛 ReferenceError，处于 TDZ
  let value = 1;
} catch (e) {
  console.log(e.name);  // 'ReferenceError'
}

{
  console.log(typeof missing); // 同样抛错，不是 'undefined'
  const missing = 0;
}
console.log(typeof neverDeclared); // 'undefined'，未声明才安全
```

`var` 允许同一作用域内重复声明，后一次静默覆盖前一次，这类 bug 极难排查；`let` 与 `const` 在语法分析阶段就报错。`const` 只约束绑定，不冻结对象内容。`switch` 的所有 `case` 共享一个块，在其中声明 `let` 必须加花括号。

```js title="const-binding.js"
const config = { debug: false };
config.debug = true;          // 合法：改的是对象内容
console.log(config.debug);    // true
// config = {};               // TypeError: Assignment to constant

let a = 10;
{
  let a = 20;                 // 块内新变量，遮蔽外层
  console.log(a);             // 20
}
console.log(a);               // 10

var counter = 0;
// let counter = 1;           // SyntaxError: 同一作用域重复声明
```

## for 循环里的每次迭代绑定

把异步回调放进 `for` 循环是经典陷阱。`var` 版本打印出一串相同的末值，`let` 版本则按预期输出 0、1、2：

```js title="loop-capture.js"
for (var i = 0; i < 3; i++) {
  setTimeout(() => console.log('var:', i)); // 3 3 3
}

for (let j = 0; j < 3; j++) {
  setTimeout(() => console.log('let:', j)); // 0 1 2
}
```

原因在于规范为 `let` 声明的循环变量定义了「每轮迭代创建新的绑定」：进入新一轮时，引擎用上一轮结束时的值初始化一个新绑定，回调捕获的正是这一轮的那个绑定，效果等价于在循环体内部声明 `const`。`for...of` 与 `for...in` 同理，每次迭代都拿到新绑定，所以闭包写入数组时可以放心使用 `const`。`for...of` 遍历迭代器产生的值，`for...in` 遍历可枚举字符串属性名并包含继承链上的属性，两者不能混用；遍历数组下标请用 `for...of` 配 `entries()`，而不是 `for...in`。

## 类型转换：装箱、拆箱与 + 号

显式转换只有三个终点：`Number`、`String`、`Boolean`。隐式转换则散落在比较、拼接、下标访问等位置，核心是规范里的 `ToPrimitive`：对象需要变成原始值时，先调用 `Symbol.toPrimitive`；没有就按「日期默认先字符串、其余默认先数字」的规则，依次尝试 `valueOf` 与 `toString`。

```js title="toprimitive.js"
const price = {
  amount: 99,
  [Symbol.toPrimitive](hint) {
    if (hint === 'number') return this.amount;
    if (hint === 'string') return `${this.amount} CNY`;
    return this.amount;            // default
  },
};

console.log(+price);        // 99，hint 为 number
console.log(`${price}`);    // '99 CNY'，hint 为 string
console.log(price + 1);     // 100，hint 为 default
console.log([1, 2] + '');   // '1,2'，数组 toString 用逗号连接
```

`+` 的规则只有一条：任意一侧经 `ToPrimitive` 得到字符串，就做字符串拼接；否则两边转数字相加。因此 `'5' - 1` 得到 4，`'5' + 1` 得到 `'51'`，`1 + true` 得到 2，而 `[1, 2] + [3]` 得到 `'1,23'`。`-`、`*`、`/`、`%` 只做数值运算，没有歧义。

`parseInt` 与 `Number` 的区别常被面试问到。`Number` 要求整个字符串都是合法数字，首尾空白会被忽略，空串变 0；`parseInt` 从左往右尽可能多地读入数字，遇到非法字符就停，并且应当明确传入十进制基数。

```js title="convert.js"
Number('12px');      // NaN
parseInt('12px');    // 12
Number('');          // 0
parseInt('');        // NaN
Number(' 0x10 ');    // 16
Number(null);        // 0
Number(undefined);   // NaN
String([1, [2, 3]]); // '1,2,3'
Boolean([]);         // true，所有对象都是真值
parseFloat('12.5kg'); // 12.5
```

## 假值表与相等比较

只有 8 个值是假值：`false`、`0`、`-0`、`0n`、`''`、`null`、`undefined`、`NaN`。其余一切，包括空数组、空对象、空函数、字符串 `'0'` 与 `'false'`，都是真值。这张短表解释了为什么 `if ([])` 恒为真，判断数组非空要看 `arr.length`。

| 表达式 | 结果 | 原因 |
| --- | --- | --- |
| `[] == false` | `true` | 布尔先转 0，数组经 `toString` 得空串再转 0 |
| `'' == 0` | `true` | 字符串与数字比较，空串转 0 |
| `null == undefined` | `true` | 规范专门规定二者抽象相等 |
| `null == 0` | `false` | `null` 只等于 `undefined` 和自身 |
| `NaN == NaN` | `false` | `NaN` 不等于任何值，含自身 |
| `'1' == 1` | `true` | 字符串转数字后比较 |
| `[] == {}` | `false` | 前者转空串，后者转 `[object Object]` |
| `Object.is(NaN, NaN)` | `true` | 同值相等，专治 `NaN` |
| `Object.is(0, -0)` | `false` | 同值相等能区分正负零 |

`==` 的推导顺序是：类型相同就直接比较；一侧是 `null` 而另一侧是 `undefined` 时返回 `true`；布尔或字符串与数字比较时先把前者转成数字；一侧是对象、另一侧是原始值时，先做 `ToPrimitive` 再递归比较。`===` 则跳过全部转换，类型不同立即返回 `false`。

`Object.is` 是「同值相等」，只有两点不同于 `===`：`Object.is(NaN, NaN)` 为 `true`，`Object.is(0, -0)` 为 `false`。框架用它判断状态是否真的变化，因为对 `NaN` 用 `===` 会一直认为「没变」，导致渲染不更新。

::: key 日常规则
默认一律写 `===`；唯一值得用 `==` 的情况是 `x == null`，一次排除 `null` 与 `undefined`。浮点比较、`NaN` 比较、正负零敏感场景，改用 `Object.is` 或容差比较。
:::

## 运算符：空值合并、可选链与逻辑赋值

ES2020 之后，处理「可能为空」的代码不必层层嵌套。`??` 只在左侧为 `null` 或 `undefined` 时取右侧值，不像 `||` 那样把 `0`、`''`、`false` 也当成缺失；`?.` 遇到 `null` 或 `undefined` 就短路返回 `undefined`，不继续访问后面的属性。

```js title="optional.js"
const input = { user: { name: 'Lee', score: 0 } };

console.log(input.user?.name);        // 'Lee'
console.log(input.missing?.x.y);      // undefined，短路，不报错
console.log(input.user?.score ?? 60); // 0，不是 60
console.log(input.user?.score || 60); // 60，0 被当成假值

const opts = { retries: 0, host: undefined, debug: false };
opts.retries ??= 3;                   // 保留 0
opts.host ??= 'localhost';
opts.debug ||= true;                  // false 是假值，会被覆盖
console.log(opts);                    // retries: 0, host, debug: true
```

`??` 与 `?.` 不能和 `||`、`&&` 不加括号地混写，规范要求显式加括号，否则语法错误，这个限制逼着人写清意图。`&&=` 只在左值为真值时赋值，`||=` 与之相反，`??=` 只在左值为空时赋值，三者的取舍就是「什么算缺失」。

`in` 判断属性是否存在于对象及其原型链上，`delete` 删除自有属性并返回布尔值，对数组下标使用只会留下空洞，`length` 不变。`instanceof` 检测右侧构造函数的 `prototype` 是否出现在左侧对象的原型链上，跨 realm 时会失效。逗号运算符依次求值每个操作数并返回最后一个，最普遍的用法在 `for` 头部更新多个变量。

```js title="operators.js"
const obj = { a: 1, hidden: undefined };
console.log('a' in obj);            // true
console.log('hidden' in obj);       // true，存在即为真
console.log(delete obj.a);          // true
console.log('a' in obj);            // false

let x = 1;
const y = (x += 1, x * 3);
console.log(y);                     // 6，返回最后一个表达式的值

class Point {}
const p = new Point();
console.log(p instanceof Point);    // true
console.log(p instanceof Object);   // true，原型链上都有
```

## 模板字符串与标签模板

模板字符串除了插值，还有两个常被忽略的能力：标签函数与原生多行文本。标签函数的第一个参数是字符串片段组成的数组，后面是各个插值；片段数组带着 `raw` 属性，保留反斜杠的原始写法，因此拼接 SQL、CSS-in-JS 样式与 i18n 翻译时可以安全地处理转义。

```js title="tagged.js"
function highlight(strings, ...values) {
  return strings.reduce((out, str, i) => {
    const v = i < values.length ? `<b>${values[i]}</b>` : '';
    return out + str + v;
  }, '');
}

const name = 'Ada';
console.log(highlight`Hi ${name}, ${3} items`);
// 'Hi <b>Ada</b>, <b>3</b> items'

const path = String.raw`C:\Users\dev\app.js`;
console.log(path);              // C:\Users\dev\app.js，反斜杠保留
console.log(`line1\nline2`);    // 换行生效
```

`String.raw` 是内置标签模板：普通模板里的 `\n` 是换行符，`` String.raw`\n` `` 得到的却是两个字符。写正则模板、Windows 路径、LaTeX 片段时，它能省去成串的转义。模板插值会触发 `toString`，与前面的 `price` 例子走的是同一套转换机制；嵌套模板超过两层就该先算出中间变量，否则可读性急剧下降。

## 数值类型的新补丁

ES2020+ 补了一批实用 API。`BigInt` 字面量以 `n` 结尾，`1n + 1` 会抛 `TypeError`，必须显式写成 `1n + 1n`；`Number.isSafeInteger` 用来守住精度边界；数字分隔符只用于字面量，不影响字符串解析。

```js title="numeric.js"
console.log(0.1 + 0.2);                     // 0.30000000000000004
console.log((0.1 + 0.2).toFixed(2));        // '0.30'，注意是字符串
console.log(Number.isInteger(3.0));         // true
console.log(Number.isSafeInteger(2 ** 53)); // false

const big = 9007199254740993n;
console.log(big + 1n);                      // 9007199254740994n
console.log(Number(big) === 9007199254740992); // true，转换丢精度
console.log(Number('1_000') + 0);           // NaN，分隔符不属于字符串
```

输入校验最可靠的方向是先 `trim`，再 `Number`，最后用 `Number.isFinite` 拦截 `NaN` 与无穷大。字符串侧的新方法包括支持负索引的 `at()`、取代正则 `g` 标志的 `replaceAll()`、用于对齐的 `padStart` 与 `padEnd`，以及能配合 `Object.entries` 完成「带条件过滤」的 `Object.fromEntries`。

::: note 分隔符只属于源码
`1_000_000` 中的下划线只在字面量里起作用，`Number('1_000_000')` 依然返回 `NaN`。解析后端返回的带单位、带分隔符的字符串时要先清洗，再转换。
:::

## 小结

- 运行时的类型判断不止 `typeof`：`null` 要用 `=== null`，数组用 `Array.isArray`，其余复杂对象用 `Object.prototype.toString` 取标签最稳妥。
- `var` 带提升且作用域是函数，`let` 与 `const` 是块级并为 TDZ 内访问直接抛错；默认选 `const`，需要重新赋值才用 `let`，几乎不需要 `var`。
- `for` 循环里用 `let` 时每轮迭代产生新绑定，闭包自然捕获当轮的值，这是异步回调不再打印同一末值的根本原因。
- 对象转原始值先看 `Symbol.toPrimitive`，再看 `valueOf` 与 `toString`；`+` 一旦沾上字符串就变成拼接，其余算术运算符只做数值运算。
- `parseInt` 从左往右读取尽可能多的数字，`Number` 要求整个字符串合法；前者解析带单位的输入，后者校验完整输入。
- 只有 8 个假值，空数组与空对象都是真值；日常统一写 `===`，只有 `x == null` 是值得保留的例外。
- `Object.is` 与 `===` 只在 `NaN` 与 `±0` 两处不同，框架用它判断状态是否真正变化。
- `??`、`?.`、`??=` 处理缺失值比 `||` 精确；标签模板能拿到原始字符串片段，常用于安全拼接与美化输出。
