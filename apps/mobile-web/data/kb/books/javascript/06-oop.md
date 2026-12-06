两行代码的结果都来自 `Object.prototype`，后面会解释原因。

```js title="chain.js"
const arr = [1, 2, 3];
console.log(arr.toString());  // '1,2,3'，数组继承了 Object 的实现
console.log(Object.getPrototypeOf(arr) === Array.prototype); // true
```

数组自己没有 `toString`，它从 `Array.prototype` 继承而来；这条从实例一路指向 `null` 的链就是原型链，属性查找沿着它一层层往上传，直到找到为止。`class` 语法只是给这套机制穿上了一件更规整的外衣，理解原型链之后，`extends`、`super`、`instanceof` 的行为都变得可推导。

## prototype、__proto__ 与 getPrototypeOf

三个名词经常被混用，实际指向两类东西：每个函数对象都带一个 `prototype` 属性，它是一个普通对象，将来会成为 `new` 出来的实例的原型；每个对象都有一个隐藏的原型引用，写作 `__proto__`，规范里的读法是 `Object.getPrototypeOf`。

```js title="prototype.js"
function User(name) { this.name = name; }
User.prototype.role = 'member';
const u = new User('Ada');
console.log(u.role);                          // 'member'，沿原型链找到
console.log(Object.getPrototypeOf(u) === User.prototype); // true
console.log(u.__proto__ === User.prototype);  // true，同一引用
console.log(u.hasOwnProperty('role'));        // false，role 在原型上
```

`__proto__` 是历史上的访问器，写在对象字面量里（`{ __proto__: base }`）会设置原型，其余情况应改用 `Object.getPrototypeOf` 与 `Object.setPrototypeOf`。`prototype` 只对函数有意义，普通对象有 `__proto__` 却没有 `prototype`。实例与函数之间还有一条 `constructor` 链：`u.constructor` 沿原型链找到 `User.prototype.constructor`，也就是 `User` 本身。

| 表达式 | 指向 | 说明 |
| --- | --- | --- |
| `User.prototype` | 原型对象 | 函数特有，`new` 时作为新实例的原型 |
| `Object.getPrototypeOf(u)` | `User.prototype` | 对象的原型引用，推荐写法 |
| `u.__proto__` | `User.prototype` | 同上，旧式访问器 |
| `u.constructor` | `User` | 来自原型对象的 `constructor` 属性 |

## 原型链查找与 constructor 被破坏

属性访问先查自有属性，没有就沿原型链往上找，直到 `null`。赋值则只在对象自身创建属性，即使原型上有同名属性也不会覆盖原型本身。这套「读沿链、写落自身」的规则，解释了为什么实例赋值不会污染其它实例。

```js title="lookup.js"
const proto = { greet() { return `hi ${this.name}`; } };
const obj = Object.create(proto);
obj.name = 'Ada';
console.log(obj.greet(), Object.hasOwn(obj, 'name')); // 'hi Ada' true
function Legacy() {}
const self = new Legacy();
Legacy.prototype = { replaced: true };
console.log(self.replaced);        // undefined，实例仍指向旧原型
console.log(new Legacy().constructor === Legacy); // false，丢了
```

手工替换 `prototype` 之后，`constructor` 指向新对象上的 `Object`，判定变成 `false`。要保留这条线必须显式补回 `Legacy.prototype.constructor = Legacy`；`class` 语法会自动维护它，这也是类写法更安全的原因之一。

## new 运算符做了哪四件事

`new Foo(...args)` 的语义可以拆成四步：创建一个新的空对象；把这个对象的原型设为 `Foo.prototype`；以新对象为 `this` 执行构造函数；如果构造函数返回了对象，就用返回值替换新对象，否则返回新对象。

```js title="new-steps.js"
function Point(x, y) {
  this.x = x;
  this.y = y;
  return { overridden: true };     // 返回对象，覆盖默认结果
}
console.log(new Point(1, 2));      // { overridden: true }

function Point2(x, y) {
  this.x = x;
  this.y = y;
  return 42;                       // 返回原始值，被忽略
}
const p = new Point2(1, 2);
console.log(p, Object.getPrototypeOf(p) === Point2.prototype);
```

用 `Object.create` 与手动调用也能模拟这四步，这正是旧式继承的写法来源。箭头函数没有 `prototype`，调用 `new` 时抛 `TypeError`；`class` 构造器只能用 `new` 调用，直接调用会报错，这是对「忘记写 `new`」最直接的防护。

## 原型式继承与 ES5 组合继承的问题

早期实现继承有两种典型写法：`Object.create(proto)` 直接指定原型，或者「构造函数继承实例属性 + 原型链继承共享方法」的组合继承。后一种写起来最像 Java，问题也最多：实例属性被复制、共享方法被逼着画在原型上、属性覆盖顺序依赖手写顺序。

```js title="es5-inherit.js"
function Animal(name) { this.name = name; }
Animal.prototype.speak = function () {
  return `${this.name} makes a sound`;
};

function Dog(name, breed) {
  Animal.call(this, name);         // 借用父构造函数
  this.breed = breed;
}
Dog.prototype = Object.create(Animal.prototype);
Dog.prototype.constructor = Dog;   // 手工修回 constructor
Dog.prototype.bark = function () {
  return `${this.name} barks`;
};

const d = new Dog('Rex', 'lab');
console.log(d.speak(), d.bark());  // 'Rex makes a sound' 'Rex barks'
console.log(d instanceof Dog, d instanceof Animal); // true true
```

这段代码能工作，但每一步都需要记忆：忘了 `Animal.call` 就丢属性，忘了 `Object.create` 就共享原型，忘了修 `constructor` 就查错类型。`class` 把这些步骤固化进语法，写出来的结果与上面完全等价。

## class 的基本结构与类字段

`class` 声明不会被提升，必须先定义后使用。`constructor` 在 `new` 时调用，实例方法挂在 `prototype` 上，静态方法挂在类本身，`get` 与 `set` 定义访问器，`static {}` 静态块在类定义时执行一次，适合做静态初始化。

```js title="class-basic.js"
class Timer {
  static created = 0;              // 静态字段，挂在类上
  #ticks = 0;                      // 私有字段，外部无法访问
  label;
  constructor(label = 'timer') {
    this.label = label;
    Timer.created += 1;
  }
  static { Timer.AT = new Date().toISOString(); }  // 静态块
  tick() { this.#ticks += 1; return this; }
  get ticks() { return this.#ticks; }
  set ticks(v) {
    if (!Number.isInteger(v)) throw new TypeError('整数');
    this.#ticks = v;
  }
}
const t = new Timer('a').tick().tick();
console.log(t.ticks, Timer.created); // 2 1
console.log(Object.hasOwn(t, 'label')); // true，类字段是自有属性
```

类字段（`label;`、`#ticks = 0`）在构造函数体执行之前按定义顺序初始化，所以 `#ticks` 在任何方法被调用前已经就位。类方法默认不可枚举，`for...in` 遍历不到，这与 `Class.prototype.x = fn` 的旧写法不同。

## 私有字段与方法、static 私有成员

`#` 开头的成员是真正的私有，编译器层面禁止外部访问，外部触摸会直接抛 `SyntaxError` 或 `TypeError`，不是靠约定实现的「下划线私有」。私有方法可以内部调用，静态私有成员只能由类自身的静态逻辑访问。

```js title="private.js"
class BankAccount {
  #balance = 0;
  static #count = 0;
  constructor(initial) {
    this.deposit(initial);
    BankAccount.#count += 1;
  }
  deposit(amount) {
    this.#assert(amount);
    this.#balance += amount;
    return this;
  }
  #assert(amount) {               // 私有方法
    if (!(amount > 0)) throw new RangeError('金额必须为正');
  }
  get balance() { return this.#balance; }
  static get count() { return BankAccount.#count; }
  static isAccount(v) { return #balance in v; } // 私有字段归属检测
}
const acc = new BankAccount(100).deposit(50);
console.log(acc.balance, BankAccount.count); // 150 1
console.log(BankAccount.isAccount(acc));        // true
console.log(BankAccount.isAccount({}));         // false，非本类
try {
  acc.deposit(-1);
} catch (e) {
  console.log(e.name);            // 'RangeError'
}
```

私有字段的隔离是每个实例独立的，不能通过 `Object.keys`、`JSON.stringify` 或展开看到。需要序列化时，显式提供 `toJSON` 或把字段挑出来。私有成员也是判断「是否属于本类」的可靠依据：`#x in obj` 语法可以在不抛错的前提下检测一个对象是否带有该私有字段。

## extends 与 super

`extends` 建立两条链：子类原型的原型指向父类原型，子类（构造器本身）的原型指向父类。`super()` 调用父类构造器，`super.method()` 在实例方法里沿父类原型查找，`super.method()` 在静态方法里沿父类自身查找。

```js title="extends.js"
class Shape {
  constructor(name) { this.name = name; }
  area() { return 0; }
  describe() { return `${this.name} ${this.area()}`; }
  static create(name) { return new this(name); }
}
class Square extends Shape {
  #side;
  constructor(side) {
    super('square');              // 必须先调用，才能用 this
    this.#side = side;
  }
  area() { return this.#side ** 2; }
}
const sq = new Square(3);
console.log(sq.describe(), sq instanceof Shape); // 'square 9' true
console.log(Object.getPrototypeOf(Square) === Shape); // true
console.log(Shape.create('x') instanceof Shape);      // true
```

派生类的 `constructor` 里，`super()` 之前访问 `this` 会抛 `ReferenceError`，因为 `this` 要到父构造器执行后才绑定。若子类没有写 `constructor`，语法会自动生成一个转发全部参数并调用 `super(...args)` 的构造器。`super.method()` 的查找起点是父类原型，而不是 `this`，所以即便子类重写了同名方法，也能安全地复用父类实现。

::: warn super 不能解构复用
`const { area } = super` 这样的写法不合法，`super` 只能用在成员访问形式。需要复用父类方法时直接调用 `super.area()`；需要把父类方法单独传出去时，先用 `Field.prototype.area.call(this)` 显式绑定调用者。
:::

## instanceof 与 Symbol.hasInstance

`instanceof` 的判定规则是：右侧的 `Symbol.hasInstance` 方法返回 `true`。默认实现就是检查左侧对象的原型链上是否存在右侧的 `prototype`。自定义 `Symbol.hasInstance` 可以让类接受鸭子类型的对象，框架里常见的「可迭代」「可序列化」标记就靠这一手。

```js title="instanceof.js"
class Duck {
  static [Symbol.hasInstance](obj) {
    return typeof obj?.quack === 'function';   // 自定义判定
  }
}
const fake = { quack() {} };
console.log(fake instanceof Duck);        // true，鸭子类型
console.log(fake instanceof Object);      // true，原型链兜底
```

::: danger 原型链的原子操作代价高
`Object.setPrototypeOf` 与给对象新增原型会打乱引擎对隐藏类的假设，V8 中这类对象会失去内联缓存优化，性能可能骤降十倍以上。需要「无原型对象」时用 `Object.create(null)` 一步建好，别先用 `{}` 再改原型。
:::

## 混入与组合优于继承

单继承的类层次很快会遇到「既要可序列化又要可缓存」这类横切需求，多层继承随之变成意大利面条。混入（mixin）用函数把若干方法复制到原型上，组合则更进一步：不再继承，而是把能力作为成员挂上去。

```js title="mixin.js"
const Cached = (Base) => class extends Base {
  #cache = new Map();
  memo(key, fn) {
    if (!this.#cache.has(key)) this.#cache.set(key, fn());
    return this.#cache.get(key);
  }
};
class Model {}
class User extends Cached(Model) {
  constructor(name) { super(); this.name = name; }
}
const u = new User('Ada');
console.log(u.memo('x', () => 1 + 1));   // 2
console.log(u instanceof Model, u instanceof User); // true true
```

混入本质仍是继承链，层数一多，方法来源同样难以追踪，而且两个混入定义同名方法时会静默覆盖。组合的写法是「有一个」而不是「是一个」：把缓存器、序列化器作为独立对象注入，测试与替换都更简单。

```js title="composition.js"
const createCache = () => {
  const store = new Map();
  return {
    remember: (k, fn) => {          // 命中则复用，未命中才计算
      if (!store.has(k)) store.set(k, fn());
      return store.get(k);
    },
  };
};
class Profile {
  constructor(cache = createCache()) {
    this.cache = cache;            // 组合：能力作为成员
  }
  load(id) {
    return this.cache.remember(id, () => ({ id, name: 'Ada' }));
  }
}
const p = new Profile();
console.log(p.load(1) === p.load(1));   // true，命中缓存
```

::: ok 选择的经验法则
需求能用「是一个」描述、层次不超过两级、且变化点集中时用继承；出现第三层、或者子类只想复用一两个方法时，立刻换成组合与混入。框架里的插件、中间件、策略对象几乎都是组合的思路。
:::

## 跨 realm 与多包场景下的 instanceof

`instanceof` 依赖原型链的身份。同一份代码跑在两个 realm（iframe、Web Worker、`vm` 上下文）里，各自有独立的 `Array`、`Object` 构造器，原型链互不相通，`iframe.contentWindow.Array` 造出来的数组在宿主页判定为 `false`。多包场景同理：项目里同时装了 lodash 的多个版本，它们导出的类彼此也不是同一身份。

```js title="cross-realm.js"
// 页面里嵌一个同源 iframe，取出它自己的 Array 构造器
const iframe = document.createElement('iframe');
document.body.append(iframe);
const foreign = new iframe.contentWindow.Array(1, 2, 3);
console.log(foreign instanceof Array);   // false，原型链来自另一 realm
console.log(Array.isArray(foreign));     // true，依靠内部槽
iframe.remove();
```

结论很清楚：判断内置类型用专门的静态方法（`Array.isArray`、`Object.prototype.toString`），判断「具备某种能力」用鸭子类型（检测方法是否存在），只有判断「某个具体类的实例」时才依赖 `instanceof`，并且要在同 realm、同包实例的前提下。

```js title="duck.js"
const isThenable = (v) => v != null && typeof v.then === 'function';
console.log(isThenable({ then() {} }));        // true
console.log(isThenable(Promise.resolve()));    // true
const describe = (v) => Object.prototype.toString.call(v).slice(8, -1);
console.log([describe([]), describe({}), describe(null)].join(','));
```

## 小结

- 每个函数都有 `prototype`，`new` 时它成为实例的原型；对象读取原型的推荐写法是 `Object.getPrototypeOf`，`__proto__` 只是历史访问器。
- 属性读沿原型链上行直到 `null`，写永远落在对象自身；手工替换 `prototype` 会丢掉 `constructor`，`class` 会自动维护它。
- `new` 的四步是：建新对象、设原型、以它为 `this` 执行构造器、按返回值决定结果；返回原始值被忽略，返回对象会替换结果。
- `class` 不会被提升，实例方法挂在原型上且不可枚举，类字段在构造器体之前按顺序初始化，`static {}` 在定义时执行一次。
- `#` 私有成员在语言层面隔离外部访问，可用 `#x in obj` 检测；`super()` 必须先于任何 `this` 访问，`super.method()` 的查找起点是父类原型。
- `instanceof` 基于原型链身份，跨 realm 或多版本包会失效；判断内置类型用 `Array.isArray` 与 `toString` 标签，判断能力用鸭子类型。
- `Object.setPrototypeOf` 会破坏引擎优化，需要无原型对象时用 `Object.create(null)` 一步建好。
- 继承只用「是一个」且层次不超过两级；横切能力优先用混入，变化点多的场景直接改成组合，「有一个」比「是一个」更易替换与测试。
