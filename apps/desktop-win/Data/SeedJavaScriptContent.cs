using System.Text.Json;

namespace HongJiInn.Desktop.Data;

/// <summary>
/// W14 JavaScript 章 15 关：正文、可运行示例与来源。
/// 示例都跑过并核对输出（见 docs/JavaScript-15关15题.md 的验收命令）。
/// </summary>
public static class SeedJavaScriptContent
{
    public const string ChapterId = "js";
    public const string ChapterTitle = "JavaScript 语言";
    public const int ChapterSort = 4;

    public sealed record Source(string Url, string Title, string UsedFor);

    public sealed record Level(
        string Id, string Node, string Title, string BodyMd, string Code,
        string ExpectedOutput, string CardBack, Source[] Sources);

    public static readonly Level[] Levels =
    [
        new(
            Id: "js.basics-01",
            Node: "js.basics-01",
            Title: "变量、类型与严格相等",
            BodyMd: """
            **类比**：JavaScript 的变量像客栈里可换内容的门牌——同一个名字可以先挂「整数」，再挂「字符串」，类型跟着值走。
            
            **反例**：`1 == '1'` 是 `true`。`==` 会先做隐式类型转换再比较，规则又长又反直觉；`null == undefined` 也是 true。线上事故里不少「明明不相等却进去了」都源于此。
            
            **结论**：判断相等一律用 `===` / `!==`；需要数字时显式 `Number(...)`，需要文本时显式 `String(...)`。浮点数有二进制误差：`0.1 + 0.2 !== 0.3`，比较金额用整数分或先 `toFixed`。
            
            ## 本关要点
            - `typeof` 返回 `'number'` / `'string'` / `'boolean'` / `'object'` / `'undefined'`
            - `===` 比较类型和值，不做隐式转换
            - `Number('42')` 转数字，`String(42)` 转字符串
            - 浮点结果不要直接和字面量比大小
            
            跑一遍下面的例子，注意 `===` 与 `==` 的两行输出为什么不同。
            """,
            Code: """
            const price = 12.5;
            const name = '阿客';
            console.log(typeof price, typeof name, typeof true);
            console.log(1 === '1', 1 == '1');
            console.log(Number('42') + 1, String(42) + '!');
            console.log(0.1 + 0.2);
            """,
            ExpectedOutput: """
            number string boolean
            false true
            43 42!
            0.30000000000000004
            """,
            CardBack: "相等一律用 ===；Number/String 做显式转换；0.1 + 0.2 有二进制误差，别直接和字面量比。",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Guide/Grammar_and_types", "MDN：JavaScript 语法与数据类型", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Operators/Strict_equality", "MDN：严格相等（===）", "事实核对"),
            ]),
        new(
            Id: "js.basics-02",
            Node: "js.basics-02",
            Title: "字符串与模板字面量",
            BodyMd: """
            **类比**：模板字面量是「带插座的字符串」——反引号里的 `${表达式}` 会被求值后塞进文本，拼字符串不用再数加号。
            
            **反例**：`'共 ' + n + ' 位'` 在变量多时很容易漏空格或漏引号；而 `'茶'.padStart(4, '·')` 也别想当然——`padStart` 按 UTF-16 码元计数，一个汉字算 1 个，表情符号可能算 2 个。
            
            **结论**：优先用模板字面量；`split` / `join` / `slice` / `padStart` 都返回新字符串，不改原值。字符串是只读的，下标赋值不会生效。
            
            ## 本关要点
            - 反引号 + `${}` 插值，可以放任意表达式
            - `split(分隔符)` 切分，`join(分隔符)` 拼回
            - `slice` 左闭右开，支持负下标
            - `padStart` 补到指定长度（按码元）
            
            跑一遍下面的例子，注意「茶」补了三个点而不是两个。
            """,
            Code: """
            const guest = '阿客';
            const nights = 3;
            console.log(`${guest} 住 ${nights} 晚`);
            console.log('茶'.padStart(4, '·'));
            console.log('菜单：茶,面,饼'.split('：')[1].split(',').join(' / '));
            console.log('红极客栈'.slice(0, 2), 'abc'.toUpperCase());
            """,
            ExpectedOutput: """
            阿客 住 3 晚
            ···茶
            茶 / 面 / 饼
            红极 ABC
            """,
            CardBack: "模板字面量用反引号和 ${}；split/join 做切分拼接；padStart 按 UTF-16 码元计数。",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Template_literals", "MDN：模板字面量", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Global_Objects/String/padStart", "MDN：String.prototype.padStart", "事实核对"),
            ]),
        new(
            Id: "js.basics-03",
            Node: "js.basics-03",
            Title: "数组与 map / filter / reduce",
            BodyMd: """
            **类比**：数组方法像客栈后厨的三道工序——`filter` 挑出要用的食材，`map` 逐个加工，`reduce` 把一盘菜合成一笔账。
            
            **反例**：`prices.map(p => p * 1.1)` 会得到一串带小数的金额；如果再 `reduce` 相加，浮点误差会累积。而且 `map` 不改变原数组，想原地改要用 `forEach` 或下标赋值。
            
            **结论**：`filter` / `map` 返回新数组，`reduce(回调, 初始值)` 返回一个累计值。链式调用时先想清楚每一步的元素类型；金额先取整再汇总。
            
            ## 本关要点
            - `filter` 保留回调返回 true 的元素
            - `map` 一对一转换，长度不变
            - `reduce` 的第二个参数是初始值，务必写
            - `Math.round` 处理金额的取整
            
            跑一遍下面的例子，核对筛选、加价、合计三步的结果。
            """,
            Code: """
            const prices = [12, 18, 6, 30];
            const expensive = prices.filter((p) => p >= 12);
            const withTax = expensive.map((p) => Math.round(p * 1.1));
            const total = withTax.reduce((sum, p) => sum + p, 0);
            console.log(expensive.join(','));
            console.log(withTax.join(','));
            console.log(total);
            """,
            ExpectedOutput: """
            12,18,30
            13,20,33
            66
            """,
            CardBack: "filter/map 返回新数组，reduce 记得给初始值；金额先取整再汇总，避免浮点误差。",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Global_Objects/Array", "MDN：Array", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Global_Objects/Array/reduce", "MDN：Array.prototype.reduce", "事实核对"),
            ]),
        new(
            Id: "js.basics-04",
            Node: "js.basics-04",
            Title: "对象、解构与展开",
            BodyMd: """
            **类比**：解构像按房号取行李——`const { room } = order` 直接从对象里取出 `room`；展开 `...` 像把整箱行李复制一份再改其中一件。
            
            **反例**：`const next = order; next.room = '...'` 只是复制了引用，改 `next` 会连 `order` 一起改。展开 `{ ...order }` 才是浅拷贝；但嵌套对象仍是共享引用。
            
            **结论**：解构支持默认值、重命名和嵌套；展开用于浅拷贝与合并，后写的字段覆盖先写的。`Object.entries` 把对象转成 `[键, 值]` 数组，适合遍历。
            
            ## 本关要点
            - `const { a, b: renamed, c = 默认值 } = obj`
            - 数组也能解构：`const [first] = items`
            - `{ ...obj, key: value }` 生成新对象
            - 展开是浅拷贝，嵌套对象仍共享
            
            跑一遍下面的例子，注意 `next.room` 变了而 `order.room` 没变。
            """,
            Code: """
            const order = { guest: '阿客', room: '天字一号', items: ['茶', '面'] };
            const { guest, room, items: [first] } = order;
            const next = { ...order, room: '地字二号', nights: 2 };
            console.log(guest, room, first);
            console.log(next.room, next.nights);
            console.log(Object.entries(order).map(([k, v]) => `${k}=${v}`).join('; '));
            """,
            ExpectedOutput: """
            阿客 天字一号 茶
            地字二号 2
            guest=阿客; room=天字一号; items=茶,面
            """,
            CardBack: "解构能取名、给默认值、拆嵌套；展开是浅拷贝，合并时后写字段覆盖先写字段。",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Operators/Destructuring_assignment", "MDN：解构赋值", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Operators/Spread_syntax", "MDN：展开语法", "事实核对"),
            ]),
        new(
            Id: "js.func-01",
            Node: "js.func-01",
            Title: "函数、箭头函数与 this",
            BodyMd: """
            **类比**：普通函数像「谁喊我我就跟谁走」的伙计——`this` 由调用方式决定；箭头函数像「我是谁的人就听谁的」——`this` 在定义时从外层捕获，之后不再改变。
            
            **反例**：把对象方法拆出来单独调用，普通函数的 `this` 就丢了；用箭头函数写对象方法，`this` 又指不到对象本身。两种写法各有场景，不是谁更高级。
            
            **结论**：对象方法用普通函数（或简写方法），回调、数组方法里用箭头函数。默认参数、剩余参数 `...nums` 让签名更稳；`'use strict'` 下丢 `this` 会直接报错，而不是悄悄指向全局。
            
            ## 本关要点
            - 函数声明会提升，箭头函数赋给变量不会
            - 默认参数：`function greet(name = '客人')`
            - 剩余参数：`(...nums) => nums.reduce(...)`
            - 箭头函数没有自己的 `this` / `arguments`
            
            跑一遍下面的例子，注意 `inn.hello()` 里的 `this` 指向 `inn`。
            """,
            Code: """
            'use strict';
            
            function greet(name = '客人') {
              return `你好，${name}`;
            }
            const welcome = (name = '客人') => `欢迎，${name}`;
            const sum = (...nums) => nums.reduce((total, n) => total + n, 0);
            
            const inn = {
              name: '红极客栈',
              hello() {
                return `这里是${this.name}`;
              },
            };
            
            console.log(greet());
            console.log(welcome('阿客'));
            console.log(sum(1, 2, 3, 4));
            console.log(inn.hello());
            """,
            ExpectedOutput: """
            你好，客人
            欢迎，阿客
            10
            这里是红极客栈
            """,
            CardBack: "普通函数的 this 看调用方式，箭头函数继承外层 this；对象方法用普通函数，回调用箭头函数。",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Guide/Functions", "MDN：函数", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Functions/Arrow_functions", "MDN：箭头函数", "事实核对"),
            ]),
        new(
            Id: "js.func-02",
            Node: "js.func-02",
            Title: "闭包与高阶函数",
            BodyMd: """
            **类比**：闭包像客栈前台交给你的一个带锁抽屉——函数返回后，外层变量仍被这个抽屉引用着，只有抽屉里的函数能读写它。
            
            **反例**：在 `for (var i = ...)` 里创建函数，所有函数共享同一个 `i`，最后都读到循环结束的值。用 `let` 或每次调用工厂函数创建独立作用域才能隔离。
            
            **结论**：闭包 = 函数 + 它定义时所在的作用域。可以用它做计数器、一次性函数、缓存；代价是被引用的变量不会被回收，别在闭包里长期持有大对象。
            
            ## 本关要点
            - 内层函数能访问外层函数的局部变量
            - 每次调用工厂函数都会创建一套独立变量
            - 高阶函数：参数或返回值是函数
            - 闭包会延长外层变量的生命周期
            
            跑一遍下面的例子，注意两个 `counter.inc()` 改的是同一个 `count`。
            """,
            Code: """
            function makeCounter() {
              let count = 0;
              return {
                inc: () => ++count,
                value: () => count,
              };
            }
            
            const once = (fn) => {
              let used = false;
              return (...args) => {
                if (used) return '已用过';
                used = true;
                return fn(...args);
              };
            };
            
            const counter = makeCounter();
            counter.inc();
            counter.inc();
            console.log(counter.value());
            const payOnce = once((amount) => `支付 ${amount} 元`);
            console.log(payOnce(30));
            console.log(payOnce(50));
            """,
            ExpectedOutput: """
            2
            支付 30 元
            已用过
            """,
            CardBack: "闭包让外层局部变量在内层函数里继续存活；工厂函数每次调用都创建独立作用域。",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Closures", "MDN：闭包", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Guide/Functions", "MDN：函数与作用域", "事实核对"),
            ]),
        new(
            Id: "js.oop-01",
            Node: "js.oop-01",
            Title: "类、继承与私有字段",
            BodyMd: """
            **类比**：类像客栈的房型模板：`Room` 规定每间房有名字、床位数和入住人数；`Suite` 继承它，再加自己的描述方式。
            
            **反例**：在构造函数外直接改 `this.beds`，外部代码就能把床位数改成负数；只用 `_beds` 下划线约定，挡不住真改。`#` 私有字段是语言级保护，类外访问直接语法错误。
            
            **结论**：`class` + `constructor` 定义模板，`extends` / `super()` 做继承，`get` 定义只读属性，`#field` 定义私有字段。私有字段只能在声明它的类内部读写。
            
            ## 本关要点
            - `constructor` 里初始化实例字段
            - `extends` 继承，子类构造函数先 `super(...)`
            - `get free()` 定义取值器，像属性一样访问
            - `#guests` 私有字段，类外不可见
            
            跑一遍下面的例子，注意第二次入住后空位变成 0，超出的 4 人被截断。
            """,
            Code: """
            class Room {
              #guests = 0;
              constructor(name, beds) {
                this.name = name;
                this.beds = beds;
              }
              checkIn(n = 1) {
                this.#guests = Math.min(this.beds, this.#guests + n);
                return this.#guests;
              }
              get free() {
                return this.beds - this.#guests;
              }
            }
            
            class Suite extends Room {
              constructor() {
                super('天字套房', 4);
              }
              describe() {
                return `${this.name}：还剩 ${this.free} 个空位`;
              }
            }
            
            const suite = new Suite();
            suite.checkIn(3);
            console.log(suite.describe());
            suite.checkIn(5);
            console.log(suite.describe());
            """,
            ExpectedOutput: """
            天字套房：还剩 1 个空位
            天字套房：还剩 0 个空位
            """,
            CardBack: "class 定义模板，extends/super 继承，get 定义取值器，#field 是类内私有的真保护。",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Classes", "MDN：类", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Classes/Private_properties", "MDN：私有属性", "事实核对"),
            ]),
        new(
            Id: "js.oop-02",
            Node: "js.oop-02",
            Title: "Map、Set 与迭代",
            BodyMd: """
            **类比**：`Map` 是带标签的行李架，键可以是任何类型，按插入顺序排列；`Set` 是去重名单，同一个值只留一份。
            
            **反例**：用普通对象当字典，键会被转成字符串：`obj[1]` 和 `obj['1']` 是同一个键，`obj[{}]` 变成 `'[object Object]'`。键不是字符串时，别用对象凑合。
            
            **结论**：需要「键 → 值」且键不一定是字符串时用 `Map`；只关心去重或成员判断时用 `Set`。两者都能被 `for...of` 迭代，`Map` 迭代出 `[键, 值]` 数组。
            
            ## 本关要点
            - `new Map([[k, v], ...])`，`get` / `set` / `has`
            - `new Set([...])` 自动去重
            - `for (const [k, v] of map)` 按插入顺序迭代
            - `[...set]` 展开成数组再排序
            
            跑一遍下面的例子，注意 `Set` 只剩两个标签，`Map` 按插入顺序输出。
            """,
            Code: """
            const menu = new Map([
              ['茶', 12],
              ['面', 18],
            ]);
            menu.set('饼', 6);
            console.log(menu.get('面'), menu.has('酒'));
            
            const tags = new Set(['茶', '面', '茶']);
            console.log([...tags].sort().join(','));
            
            for (const [name, price] of menu) {
              if (price >= 12) console.log(name, price);
            }
            """,
            ExpectedOutput: """
            18 false
            茶,面
            茶 12
            面 18
            """,
            CardBack: "Map 的键可以是任意类型且保持插入顺序，Set 自动去重；两者都能 for...of 迭代。",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Global_Objects/Map", "MDN：Map", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Global_Objects/Set", "MDN：Set", "事实核对"),
            ]),
        new(
            Id: "js.async-01",
            Node: "js.async-01",
            Title: "Promise 与 then 链",
            BodyMd: """
            **类比**：Promise 像一张取餐小票——下单时拿到的不是菜，而是一个「稍后凭票取」的承诺；`.then` 就是排队取餐的下一步。
            
            **反例**：在 `.then` 回调里忘记 `return`，下一个 `.then` 拿到的是 `undefined`，链条悄悄断了；`new Promise` 里抛错如果没 `reject`，错误会变成未处理的异常。
            
            **结论**：`new Promise((resolve, reject) => ...)` 包装异步操作；`.then` 返回新 Promise，回调里 `return` 的值会传给下一个 `.then`；`.catch` 收错误；`.finally` 做收尾。链式调用要保证每一步都有返回值。
            
            ## 本关要点
            - Promise 有三种状态：pending / fulfilled / rejected
            - `.then` 的回调返回值会进入下一环
            - 定时器用 `setTimeout` 模拟耗时操作
            - 错误用 `.catch` 接住，别让它变成未处理异常
            
            跑一遍下面的例子，注意两样菜是按「先点先上」的顺序打印的。
            """,
            Code: """
            const cook = (item, ms) =>
              new Promise((resolve) => setTimeout(() => resolve(`${item} 好了`), ms));
            
            cook('茶', 10)
              .then((text) => {
                console.log(text);
                return cook('面', 5);
              })
              .then((text) => console.log(text))
              .then(() => console.log('两样都上齐了'));
            """,
            ExpectedOutput: """
            茶 好了
            面 好了
            两样都上齐了
            """,
            CardBack: "Promise 用 resolve/reject 收尾，then 的返回值传给下一环；别忘了 return，否则链会断。",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Global_Objects/Promise", "MDN：Promise", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Guide/Using_promises", "MDN：使用 Promise", "事实核对"),
            ]),
        new(
            Id: "js.async-02",
            Node: "js.async-02",
            Title: "async/await 与错误处理",
            BodyMd: """
            **类比**：`async/await` 是把 Promise 小票换成了「等叫号」——代码看起来像同步，实际在等异步结果；`try/catch` 就是万一厨房出错时的处理窗口。
            
            **反例**：只写 `await` 不写 `try/catch`，被拒绝的 Promise 会变成未处理异常；在 `forEach` 里写 `await` 也不会等，因为 `forEach` 不认识 async 回调。要顺序等待请用 `for...of`。
            
            **结论**：`async` 函数一定返回 Promise；`await` 后面接 Promise，失败会抛异常，用 `try/catch/finally` 处理。多个互不依赖的任务可以 `Promise.all` 并发，别串行白等。
            
            ## 本关要点
            - `async function` 的返回值会被包成 Promise
            - `await` 只在 async 函数（或模块顶层）里可用
            - `try/catch/finally` 与同步代码写法一致
            - 并发用 `Promise.all`，顺序依赖才逐个 `await`
            
            跑一遍下面的例子，注意失败分支也会执行 `finally`。
            """,
            Code: """
            const fetchMenu = async (closed) => {
              if (closed) throw new Error('厨房打烊');
              return ['茶', '面'];
            };
            
            async function order(closed) {
              try {
                const menu = await fetchMenu(closed);
                console.log('点单成功：' + menu.join('、'));
              } catch (error) {
                console.log('错误：' + error.message);
              } finally {
                console.log('收银台结束');
              }
            }
            
            order(false);
            order(true);
            """,
            ExpectedOutput: """
            点单成功：茶、面
            收银台结束
            错误：厨房打烊
            收银台结束
            """,
            CardBack: "async 返回 Promise，await 的拒绝用 try/catch 接；forEach 里的 await 不会被等待，顺序等待用 for...of。",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Statements/async_function", "MDN：async function", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Statements/try...catch", "MDN：try...catch", "事实核对"),
            ]),
        new(
            Id: "js.io-01",
            Node: "js.io-01",
            Title: "JSON 序列化与解析",
            BodyMd: """
            **类比**：JSON 是客栈和外部世界交换单据的通用格式——`JSON.stringify` 把对象写成单据，`JSON.parse` 把单据读回对象。
            
            **反例**：`JSON.parse('{')` 会直接抛 `SyntaxError`；`JSON.stringify` 遇到 `undefined`、函数、`Symbol` 会静默丢掉对应字段，遇到循环引用直接抛错。别把 JSON 当成能保存一切对象的保险箱。
            
            **结论**：`JSON.stringify(value, replacer, space)` 的第三个参数控制缩进；`JSON.parse` 出来的都是普通对象/数组，日期会变成字符串。网络与文件里的 JSON 先校验再使用。
            
            ## 本关要点
            - `JSON.stringify` 输出合法 JSON 字符串
            - `space` 参数美化缩进（2 表示两空格）
            - `JSON.parse` 失败会抛 `SyntaxError`
            - `undefined` / 函数字段不会出现在 JSON 里
            
            跑一遍下面的例子，注意缩进后的结构。
            """,
            Code: """
            const raw = '{"name":"阿客","age":17,"tags":["茶","住店"]}';
            const guest = JSON.parse(raw);
            guest.age += 1;
            
            console.log(`${guest.name} ${guest.age} 岁`);
            console.log(JSON.stringify({ id: 7, tags: guest.tags }, null, 2));
            console.log(JSON.parse('{"ok":true}').ok);
            """,
            ExpectedOutput: """
            阿客 18 岁
            {
              "id": 7,
              "tags": [
                "茶",
                "住店"
              ]
            }
            true
            """,
            CardBack: "JSON.stringify 第三参控制缩进，JSON.parse 失败抛 SyntaxError；undefined/函数字段会被丢弃。",
            Sources:
            [
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Global_Objects/JSON", "MDN：JSON", "讲法参考"),
                new("https://developer.mozilla.org/zh-CN/docs/Web/JavaScript/Reference/Global_Objects/JSON/stringify", "MDN：JSON.stringify", "事实核对"),
            ]),
        new(
            Id: "js.node-01",
            Node: "js.node-01",
            Title: "Node 模块、path 与 process",
            BodyMd: """
            **类比**：Node 把「操作系统提供的东西」拆成一个个内置模块：`node:path` 管路径，`node:process` 管当前进程，`require('node:xxx')` 就是去仓库按编号取货。
            
            **反例**：手写 `'dir/' + name` 拼路径，在 Windows 上分隔符是 `\`，一不小心就多一个或少一个；用 `path.join` / `path.resolve` 才能跟平台走。把用户输入直接拼进路径，还可能被 `../` 穿越。
            
            **结论**：路径操作一律走 `path`；`path.parse` 拆出 `dir` / `name` / `ext`；`process.argv` 是命令行参数数组（前两项是 node 和脚本路径），`process.version` 是当前 Node 版本。
            
            ## 本关要点
            - `require('node:path')` / `require('node:fs')` 用内置模块前缀更明确
            - `path.parse` 拆路径，`path.basename` 取文件名
            - `path.posix.join` 在任意平台都用 `/`
            - `process.argv` 长度在 `node main.js` 时是 2
            
            跑一遍下面的例子，注意 `path.parse` 拆出来的名字和扩展名。
            """,
            Code: """
            const path = require('node:path');
            
            const info = path.parse('/var/inn/menu/tea.txt');
            console.log(info.name, info.ext);
            console.log(path.basename('/var/inn/menu/tea.txt'));
            console.log(path.posix.join('inn', 'menu', 'tea.txt'));
            console.log(process.version.startsWith('v'), process.argv.length);
            """,
            ExpectedOutput: """
            tea .txt
            tea.txt
            inn/menu/tea.txt
            true 2
            """,
            CardBack: "路径操作走 node:path；parse 拆目录/名字/扩展名；process.argv 前两项是 node 和脚本。",
            Sources:
            [
                new("https://nodejs.org/api/path.html", "Node.js：path 模块", "讲法参考"),
                new("https://nodejs.org/api/process.html", "Node.js：process 对象", "事实核对"),
            ]),
        new(
            Id: "js.node-02",
            Node: "js.node-02",
            Title: "fs 读写与临时目录",
            BodyMd: """
            **类比**：`fs` 是客栈的档案柜——`writeFileSync` 存一张纸条，`readFileSync` 取回来；`fs.mkdtempSync` 先开一个临时抽屉，用完再删掉。
            
            **反例**：把临时文件固定写到程序目录，换台机器就可能没有写权限；写完不删，临时目录越积越多。Windows 上文件被占用时删除还会抛错，`fs.rmSync(..., { force: true })` 也不能删正在被打开的文件。
            
            **结论**：临时文件用 `os.tmpdir()` + `fs.mkdtempSync`；读写明确指定 `'utf8'`；用 `try/finally` 保证清理。同步 API 适合小脚本，大文件或高并发用流或异步 API。
            
            ## 本关要点
            - `fs.mkdtempSync(path.join(os.tmpdir(), 前缀))` 创建唯一临时目录
            - `fs.writeFileSync` / `fs.readFileSync` 配 `'utf8'`
            - `fs.rmSync(dir, { recursive: true, force: true })` 清理
            - `fs.existsSync` 判断存在性
            
            跑一遍下面的例子，注意删除前后的 `existsSync`。
            """,
            Code: """
            const fs = require('node:fs');
            const os = require('node:os');
            const path = require('node:path');
            
            const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'hongji-'));
            const file = path.join(dir, 'note.txt');
            try {
              fs.writeFileSync(file, '茶钱 12 文', 'utf8');
              const text = fs.readFileSync(file, 'utf8');
              console.log(text, fs.existsSync(file));
              fs.rmSync(file);
              console.log('删除后还在？', fs.existsSync(file));
            } finally {
              fs.rmSync(dir, { recursive: true, force: true });
            }
            """,
            ExpectedOutput: """
            茶钱 12 文 true
            删除后还在？ false
            """,
            CardBack: "临时文件放 os.tmpdir()+mkdtempSync，读写指定 utf8，try/finally 清理。",
            Sources:
            [
                new("https://nodejs.org/api/fs.html", "Node.js：fs 文件系统", "讲法参考"),
                new("https://nodejs.org/api/os.html", "Node.js：os 模块", "事实核对"),
            ]),
        new(
            Id: "js.web-01",
            Node: "js.web-01",
            Title: "用内置 http 起一个 JSON 接口",
            BodyMd: """
            **类比**：`http.createServer` 像客栈门口的值班台：每个请求进来，值班台回一张 JSON 单子；`server.listen` 是开门营业，`server.close` 是打烊。
            
            **反例**：端口写死 3000，换个环境就可能被占用；请求处理里忘记 `res.end()`，客户端会一直等到超时。`listen(0)` 让系统分配空闲端口，测试时最省心。
            
            **结论**：`http.createServer((req, res) => ...)` 创建服务；`res.writeHead(status, headers)` 设状态码与响应头；`res.end(body)` 结束响应。客户端用 `http.get` 发请求，记得在 `end` 事件里取完整响应体。
            
            ## 本关要点
            - `server.listen(0, '127.0.0.1')` 由系统分配端口
            - `res.writeHead` + `res.end` 完成响应
            - `http.get` 的响应体要按 `data` 事件拼接
            - 用完 `server.close()` 释放端口
            
            跑一遍下面的例子，注意端口是运行时分配的，输出里的路径来自请求。
            """,
            Code: """
            const http = require('node:http');
            
            const server = http.createServer((req, res) => {
              res.writeHead(200, { 'content-type': 'application/json' });
              res.end(JSON.stringify({ ok: true, path: req.url }));
            });
            
            server.listen(0, '127.0.0.1', () => {
              const { port } = server.address();
              http.get({ host: '127.0.0.1', port, path: '/menu' }, (res) => {
                let body = '';
                res.setEncoding('utf8');
                res.on('data', (chunk) => (body += chunk));
                res.on('end', () => {
                  console.log(res.statusCode, body);
                  server.close();
                });
              });
            });
            """,
            ExpectedOutput: "200 {\"ok\":true,\"path\":\"/menu\"}",
            CardBack: "createServer 收请求、writeHead+end 回响应；listen(0) 让系统分配端口，用完 close 释放。",
            Sources:
            [
                new("https://nodejs.org/api/http.html", "Node.js：http 模块", "讲法参考"),
                new("https://nodejs.org/api/http.html#httpgeturl-options-callback", "Node.js：http.get", "事实核对"),
            ]),
        new(
            Id: "js.test-01",
            Node: "js.test-01",
            Title: "用 assert 写自检",
            BodyMd: """
            **类比**：`assert` 像客栈的验房清单：每写完一个函数，就用几条断言把「应该成立的事实」钉住；清单全过，才敢交给客人。
            
            **反例**：只 `console.log` 肉眼看输出，改一行代码可能悄悄改坏边界；断言失败会直接抛 `AssertionError`，比「看起来差不多」可靠得多。
            
            **结论**：`assert.equal` 比相等，`assert.deepEqual` 比对对象/数组结构，`assert.throws` 验证该抛错的地方确实抛了。Node 内置的 `node:assert/strict` 默认就是严格模式，别引第三方库也能写自检。
            
            ## 本关要点
            - `assert.equal(actual, expected)` 比 `===`
            - `assert.deepEqual` 逐层比较对象/数组
            - `assert.throws(fn, 匹配规则)` 验证异常
            - `node:assert/strict` 的断言默认严格相等
            
            跑一遍下面的例子，三个断言全过才会打印最后一行。
            """,
            Code: """
            const assert = require('node:assert/strict');
            
            const add = (a, b) => a + b;
            assert.equal(add(2, 3), 5);
            assert.deepEqual([1, 2].map((n) => n * 2), [2, 4]);
            assert.throws(() => JSON.parse('{'), /JSON/);
            
            console.log('3 个断言全部通过');
            """,
            ExpectedOutput: "3 个断言全部通过",
            CardBack: "assert.equal 比相等，deepEqual 比结构，throws 验证异常；自检比肉眼对输出可靠。",
            Sources:
            [
                new("https://nodejs.org/api/assert.html", "Node.js：assert 断言", "讲法参考"),
                new("https://nodejs.org/api/assert.html#assertthrowsfn-error-message", "Node.js：assert.throws", "事实核对"),
            ]),
    ];

    /// <summary>level.runnable_json 的形状：{lang, code, expected_output}（lang 固定 javascript）。</summary>
    public static string RunnableJson(string code, string expectedOutput) =>
        JsonSerializer.Serialize(new { lang = "javascript", code, expected_output = expectedOutput });
}
