`Object.assign` 与展开运算符看起来干的是同一件事，细看却在两个点上不同：

```js title="assign-vs-spread.js"
const target = { a: 1 };
console.log(Object.assign(target, { b: 2 }) === target); // true
console.log({ ...target } === target); // false，展开总是新对象
```

前者原地修改第一个参数并返回它，可能悄悄改写调用方传进来的对象；后者总是创建新对象，但只复刻一层。两者都只复制自有可枚举属性，嵌套引用原样保留，改副本的嵌套数组会连带改掉原对象。本章按「结构怎么建、数据怎么变、序列化怎么做、时间怎么格式化」把内置对象过一遍，重点放在一看就懂、一用就错的细节上。

## 对象字面量：简写、计算属性与方法

现代对象字面量补齐了三类语法：属性简写让变量名直接成为键名，计算属性名让键来自表达式，方法简写省掉 `function` 且不会变成构造函数。访问器把派生值包装成属性，读取时计算，写入时校验。

```js title="literal.js"
const name = 'Ada';
const key = 'role';
const user = {
  name,                      // 属性简写，等价于 name: name
  [key]: 'admin',            // 计算属性名
  greet() {                  // 方法简写，不能 new
    return `hi ${this.name}`;
  },
  get label() {
    return `${this.name}(${this.role})`;
  },
};
console.log(user.greet());        // 'hi Ada'
console.log(user.label);          // 'Ada(admin)'
```

计算属性在键是动态值时省去「先建对象再赋值」的两步，常用来聚合成字典：`Object.fromEntries(list.map((x) => [x.id, x]))`。方法简写取出后单独调用会丢失 `this`，这一点放到函数章展开。

## 属性描述符与 defineProperty

每个属性背后都有一组描述符：`value`、`writable`、`enumerable`、`configurable`，或者一对 `get` 与 `set`。字面量创建的属性上述三项均为真，`defineProperty` 创建的属性三项默认为假，这是两套 API 最容易混淆的地方。

```js title="descriptor.js"
const account = { balance: 100 };
Object.defineProperty(account, 'id', {
  value: 'u_1',
  writable: false,
  enumerable: false,
  configurable: false,
});
account.id = 'hacked';             // 静默失败（严格模式抛 TypeError）
console.log(account.id);           // 'u_1'
console.log(Object.keys(account)); // ['balance']，不可枚举
```

不可枚举属性不会出现在 `for...in`、`Object.keys`、展开与 `JSON.stringify` 中，适合放内部状态或隐藏标记。真实项目里需要「只读但可枚举」时必须显式写 `enumerable: true`，默认值常常让人踩坑。

::: tip 冻结与只读的区别
`writable: false` 只禁止赋值，`configurable: false` 只禁止重定义与删除，两者都不影响属性所指向对象内部的变化。`Object.freeze` 等价于把自有属性全部设成不可写、不可配置，同样只冻结一层。
:::

## Object 的常用静态方法与浅冻结

`Object.keys`、`Object.values`、`Object.entries` 只遍历自有可枚举属性，顺序为整数键升序、字符串键按插入顺序，`Symbol` 键不参与。`Object.fromEntries` 是逆运算。`Object.freeze` 冻结后 `push` 无效，但嵌套对象仍可修改，数组元素是对象时尤其容易误判。

```js title="object-static.js"
const scores = { alice: 90, bob: 75, carol: 88 };
const passed = Object.fromEntries(
  Object.entries(scores).filter(([, v]) => v >= 80),
);
console.log(passed);                  // { alice: 90, carol: 88 }
const copy = Object.assign({}, scores, { bob: 80 });
console.log(copy.bob, scores.bob);    // 80 75，原对象未被改写
const dict = Object.create(null);     // 无原型对象，适合做字典
dict.admin = true;
console.log('toString' in dict);      // false
const config = Object.freeze({ mode: 'prod', list: [1, 2] });
config.list.push(3);
console.log(config.mode, config.list.length); // 'prod' 3，嵌套未冻结
```

`Object.create(null)` 用作字典最安全：无论用户输入什么键，都不会撞上原型链上现成的 `toString`、`constructor`。深层冻结要递归并处理循环引用，代价不低，更适合导出配置常量而不是每个返回值。

## 数组的创建、稀疏性与方法选择

`new Array(3)` 的单数字参数被当作长度，得到空洞数组；`Array.of(3)` 永远得到单元素数组；`Array.from` 能从类数组或可迭代对象生成数组并附带映射函数。稀疏数组在各方法里的表现并不一致：`map` 跳过空洞，`join` 当空串，`for...of` 却遍历出 `undefined`。

```js title="array-create.js"
console.log(new Array(3).length);    // 3，空洞数组
console.log(Array.of(3));            // [3]，单元素
console.log(Array.from({ length: 3 }, (_, i) => i * 2)); // [0, 2, 4]
console.log(Array.from(new Set([1, 1, 2]))); // [1, 2]
const sparse = [1, , 3];
console.log(sparse.length, 1 in sparse); // 3 false，下标 1 是空洞
console.log(sparse.map((x) => x * 2));   // [2, <1 empty>, 6]
```

数组方法按「是否改变原数组」分两类：`push`、`splice`、`sort`、`reverse`、`fill` 会原地修改，其余多数返回新值；ES2023 新增的 `toSorted`、`toReversed`、`with`、`toSpliced` 正是不改原数组的对应操作。

| 需求 | 写法 | 是否改原数组 |
| --- | --- | --- |
| 映射与过滤 | `map(fn)`、`filter(fn)` | 否 |
| 查找与判断 | `find`、`findIndex`、`some`、`every`、`includes` | 否 |
| 展平一层 | `flat(1)` 或 `flatMap(fn)` | 否 |
| 取末尾、替换下标 | `at(-1)`、`with(i, v)` | 否 |
| 排序与取反 | `toSorted(cmp)`、`toReversed()` | 否 |
| 原地插入删除 | `splice`、`push`、`pop`、`shift` | 是 |
| 不改原数组的对应写法 | `toSpliced`、`with`、`concat` | 否 |

```js title="array-chain.js"
const orders = [
  { id: 1, city: '上海', total: 120 },
  { id: 2, city: '北京', total: 80 },
  { id: 3, city: '上海', total: 200 },
];
const sumByCity = orders.reduce((acc, o) => {
  acc[o.city] = (acc[o.city] ?? 0) + o.total;
  return acc;
}, {});
console.log(sumByCity);            // { '上海': 320, '北京': 80 }
console.log(orders.at(-1).id);     // 3
console.log(orders.some((o) => o.total > 150)); // true
console.log([1, 2, 3].with(1, 9));              // [1, 9, 3]
```

`reduce` 万能但可读性会下降，能用专用方法就别用它。不带初始值时它拿第一个元素当种子，空数组抛 `TypeError`，公共函数里永远显式传初始值。`includes` 与 `indexOf` 的差别在 `NaN`：`[NaN].indexOf(NaN)` 返回 -1，`[NaN].includes(NaN)` 返回 `true`，判断存在性统一用 `includes`。

## sort 的字典序陷阱

`sort` 不带比较函数时把所有元素转成字符串再按 UTF-16 码元比较，`[10, 9, 1].sort()` 得到 `[1, 10, 9]`。它还原地修改数组，在依赖引用比较的框架里极易引发「明明改了却不刷新」。`slice` 取左闭右开区间返回新数组，`splice` 原地增删并返回被删元素。

```js title="sort.js"
const nums = [10, 9, 100, 1];
console.log(nums.sort());                    // [1, 10, 100, 9]
console.log(nums.toSorted((a, b) => a - b)); // [1, 9, 10, 100]

const users = [{ name: 'bob', age: 30 }, { name: 'amy', age: 25 }];
const ordered = users.toSorted(
  (a, b) => a.age - b.age || a.name.localeCompare(b.name),
);
console.log(ordered.map((u) => u.name)); // ['amy', 'bob']
console.log(users[0].name);              // 'bob'，原数组没变

const list = ['a', 'b', 'c', 'd'];
console.log(list.slice(1, 3), list.splice(1, 1, 'x'));
console.log(list);                       // ['a', 'x', 'c', 'd']
```

比较函数只需返回负数、零或正数；字符串排序用 `localeCompare`，它按本地区域规则处理大小写，`{ numeric: true }` 还能让 `file10` 排在 `file9` 之后。ES2023 起 `sort` 要求稳定排序，相等元素保持相对顺序。`slice` 取左闭右开区间返回新数组，`splice` 原地增删并返回被删元素，两者名字相似、语义完全不同。

## Set、Map 与弱引用集合

去重、键值对、插入顺序、键不限于字符串，这些需求都指向 `Set` 与 `Map`。`Object` 的键只能是字符串或 `Symbol`，把对象当键会被转成 `'[object Object]'`，而 `Map` 会用引用本身。

```js title="map-set.js"
const seen = new Set();
seen.add(1).add(2).add(1);
console.log([...seen], seen.size);  // [1, 2] 2
const cache = new Map();
cache.set({ id: 1 }, 'a');
console.log(cache.get({ id: 1 }));  // undefined，对象按引用比较
const users = [{ name: 'amy', age: 25 }];
const byName = new Map(users.map((u) => [u.name, u]));
console.log(byName.get('amy').age); // 25
```

`WeakMap` 与 `WeakSet` 的键必须是对象，且对键是弱引用：外部引用丢弃后条目自动回收，因此不可枚举、没有 `size`。它们适合做「给对象附加私有数据又不阻止回收」，常被用来实现节点缓存与框架内部状态。

| 集合 | 键类型 | 可否遍历 | 弱引用 | 典型用途 |
| --- | --- | --- | --- | --- |
| `Set` | 任意值 | 可以 | 否 | 去重、成员判断 |
| `Map` | 任意值 | 可以 | 否 | 键值表、对象到数据的映射 |
| `WeakMap` | 只能是对象 | 不可以 | 是 | 私有数据、节点缓存 |
| `WeakSet` | 只能是对象 | 不可以 | 是 | 「已处理过」标记 |

::: note 弱集合为什么不能遍历
遍历到一半时 GC 可能清掉条目，语义无法保证，规范因此取消了遍历能力。需要统计时，`Map` 加手动删除才是正确做法。`WeakRef` 与 `FinalizationRegistry` 能观察回收时机，但调度不确定，不适合承载业务逻辑。
:::

## 解构与展开的取值规则

解构把取值模式写成目标的结构。默认值只在对应位置为 `undefined` 时生效，`null` 会照原样赋进去，这是最常见的误解。函数参数的解构要带上 `= {}`，否则调用方不传实参会抛「不能解构 undefined」。

```js title="destructure.js"
const [x, y = 0, z = x * 2] = [3, 4];
console.log(x, y, z);              // 3 4 6
const { name: userName, role = 'guest', meta: { tag } = {} } = {
  name: 'Ada',
  meta: { tag: 'vip' },
};
console.log(userName, role, tag);  // 'Ada' 'guest' 'vip'
const draw = ({ size = 'md', color = 'blue' } = {}) => [size, color];
console.log(draw({ size: 'lg' })); // ['lg', 'blue']
```

`...` 在调用或字面量里是展开，在赋值目标或形参里是剩余。展开是浅拷贝：后出现的属性覆盖前面的，但嵌套对象整体替换而不是深层合并；解构出来剩余对象的顺序也不可依赖。从对象上取方法时解构会丢失 `this`，必须绑回原对象。

```js title="spread.js"
const base = { theme: 'light', opts: { a: 1 } };
const next = { ...base, theme: 'dark' };
console.log(next.opts === base.opts);   // true，嵌套共享引用
const nums = [3, 1, 2];
const [head, ...tail] = [...nums, 4];
console.log(Math.max(...nums), head, tail); // 3 3 [1, 2, 4]
```

`Math.max(...hugeArray)` 在超大数组上会抛「参数过多」的 `RangeError`，因为展开等价于逐元素传参，几万个以上就该改用 `reduce`。字符串展开成数组按码点切分，比 `split('')` 更适合处理 emoji 与生僻字。

## JSON 序列化的坑与 structuredClone

`JSON.stringify` 只认识 JSON 支持的类型，其余按「尽量不为 null」的规则处理：`undefined`、函数、`Symbol` 作对象属性时被忽略，出现在数组里变成 `null`；`NaN` 与 `Infinity` 变成 `null`；`Date` 借 `toJSON` 变成 ISO 字符串；`Map`、`Set`、正则序列化成 `{}`；循环引用直接抛 `TypeError`。

```js title="json.js"
const payload = {
  a: undefined,
  b: () => 1,
  c: NaN,
  d: new Date('2024-01-01T00:00:00Z'),
  e: new Map([['k', 1]]),
  f: [undefined, 1],
};
console.log(JSON.stringify(payload));
// {"c":null,"d":"2024-01-01T00:00:00.000Z","e":{},"f":[null,1]}
const cyclic = { name: 'root' };
cyclic.self = cyclic;
try {
  JSON.stringify(cyclic);
} catch (e) {
  console.log(e.name);              // 'TypeError'
}
const plain = { id: 1, toJSON: () => ({ id: 1 }) };
console.log(JSON.stringify(plain)); // {"id":1}，自定义序列化
```

需要保留 `Map`、`Date`、`undefined` 甚至循环引用时，用 `structuredClone`。它基于结构化克隆算法，支持多数内置类型与循环引用，但会丢弃函数、`Symbol`、DOM 节点，克隆出的对象也不保留原型上的自定义方法。

```js title="clone.js"
const source = { when: new Date(), map: new Map([['a', 1]]) };
source.self = source;
const copy = structuredClone(source);
console.log(copy.self === copy);            // true，循环被保留
console.log(copy.map instanceof Map);       // true
console.log(copy.map === source.map);       // false，深拷贝
try {
  structuredClone({ run: () => 1 });
} catch (e) {
  console.log(e.name);  // 'DataCloneError'，函数不可克隆
}
```

::: warn toJSON 会悄悄改写报文
`JSON.stringify` 自动调用对象上的 `toJSON`，所以给 `Date` 加了字段或给业务对象加了 `toJSON` 之后，序列化结果可能与源码写的不一样。调接口前先打印一次实际字符串，比对着源码推理快得多。
:::

## Date、Intl、Math 与 Number

`Date` 的坑足够单独成章，日常只需记住几条：`new Date('2024-01-01')` 这种纯日期字符串按 UTC 解析，而带时间的本地格式按本地时区解析；`getMonth` 返回 0 到 11；它也不处理时区夏令时之外的历法问题。现代代码用 `Intl` 做展示格式化，用时间戳做比较与排序。

```js title="date-intl.js"
const d = new Date('2024-03-05T08:30:00Z');
console.log(d.getUTCMonth());              // 2，三月
console.log(d.toISOString());              // '2024-03-05T08:30:00.000Z'
const money = new Intl.NumberFormat('zh-CN', {
  style: 'currency',
  currency: 'CNY',
}).format(12345.6);
console.log(money);                        // '¥12,345.60'
const rel = new Intl.RelativeTimeFormat('zh-CN', { numeric: 'auto' });
console.log(rel.format(-1, 'day'));        // '昨天'
const dt = new Intl.DateTimeFormat('zh-CN', {
  dateStyle: 'medium',
  timeStyle: 'short',
  timeZone: 'Asia/Shanghai',
}).format(d);
console.log(dt);                           // '2024年3月5日 16:30'
```

`Intl` 让千分位、货币符号、月份名称、复数形式不再靠手写，构造函数开销较大，循环或渲染里应复用实例。

```js title="math-number.js"
console.log(Math.max(1, 5, 3));                 // 5
console.log(Math.round(2.5), Math.round(-2.5)); // 3 -2，负数要注意
console.log((1234.5678).toFixed(2));            // '1234.57'，返回字符串
console.log(Number.isFinite('12'));             // false，不做转换
console.log(Math.trunc(-3.7), Math.sign(-3.7)); // -3 -1，取整与符号
console.log(Math.floor(Math.random() * 6) + 1 >= 1); // true，掷骰子
```

::: ok 金额计算的惯例
以「分」为单位存整数，展示时再除以 100 交给 `Intl.NumberFormat`。这样既避开浮点误差，也省掉到处 `toFixed` 的麻烦；跨币种还要考虑汇率精度，那属于后端与定点库的职责。
:::

## 小结

- `Object.assign` 原地修改第一个参数，展开总是创建新对象；两者都只浅拷贝自有可枚举属性，嵌套引用在副本之间共享。
- `defineProperty` 创建的属性默认不可写、不可枚举、不可配置，与字面量默认全真相反；不可枚举属性不会进入展开、`JSON.stringify` 与 `for...in`。
- `Object.keys`、`values`、`entries` 只遍历自有可枚举属性，`Object.fromEntries` 是逆运算；`Object.create(null)` 适合做字典，避免原型链污染。
- `Object.freeze` 只冻结一层，深层冻结要处理循环引用；冻结最适合导出的配置常量，而不是每个返回值。
- `sort` 默认按字符串比较且原地修改，数字排序必须给比较函数，字符串排序用 `localeCompare`；需要保持不变性时用 `toSorted`、`with`、`toSpliced`。
- `reduce` 应当显式传初始值，`includes` 与 `indexOf` 对 `NaN` 结论不同，稀疏数组在各方法里表现不一致，创建数组优先 `Array.from`。
- `Set` 与 `Map` 支持任意类型的键，`WeakMap` 与 `WeakSet` 只能以对象为键且不可遍历，适合给对象挂私有数据而不阻止回收。
- `JSON.stringify` 丢掉 `undefined`、函数与 `Symbol`，遇循环引用抛错；需要完整克隆时用 `structuredClone`，展示数字与时间时优先 `Intl`。
