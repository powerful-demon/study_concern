把一段跑得好好的脚本改成模块，最常见的两个报错是 `Cannot use import statement outside a module` 和 `Warning: To load an ES module, set "type": "module"`。浏览器和 Node 默认都按传统脚本或 CommonJS 解析文件，`import` 是模块才有的语法，不告诉运行时「这是个模块」，语法在第一行就失败。

```html title="index.html"
<script type="module" src="./app.js"></script>
```

```json title="package.json"
{ "name": "demo", "private": true, "type": "module" }
```

第一段让浏览器把 `app.js` 当 ES 模块加载，第二段让 Node 把 `.js` 文件当 ESM 处理。模块化决定了作用域边界、加载顺序与循环依赖的处理方式，也决定了代码能否被工具静态分析与树摇。本章后半段接着讲解构的进阶用法与 DOM 的现代操作方式，事件的细节留到下一章。

## ESM 的导出与导入形式

ESM 用 `export` 声明公开接口，用 `import` 建立静态链接。改动只在定义处发生，导入方拿到的永远是实时绑定：导出方重新赋值，导入方立即看到新值，而不是一份拷贝。

```js title="math.js"
export const PI = 3.14;                 // 命名导出
export const square = (n) => n * n;
export function add(a, b) { return a + b; }
export default function mul(a, b) {     // 默认导出
  return a * b;
}
export class Vector {}
```

```js title="app.js"
import mul, { PI, add as plus, Vector } from './math.js';
import * as math from './math.js';
console.log(mul(2, 3), plus(PI, 1));    // 6 4.140000000000001
console.log(math.add(1, 2), math.default(1, 2)); // 3 2
```

导入语句会被整体提升，`import` 写在文件末尾也照样先执行；它也不能出现在 `if` 或函数体里，因为模块的依赖关系必须在代码执行前就确定。`import * as math` 得到命名空间对象，默认导出挂在 `math.default` 上。需要按条件加载时用 `import()`，它返回 `Promise`，可以放在任何位置。

| 形式 | 写法 | 说明 |
| --- | --- | --- |
| 命名导出 | `export const x = 1` | 可多个，导入名必须对应 |
| 重命名导入 | `import { x as y }` | 可在导入处改别名 |
| 默认导出 | `export default fn` | 每个模块最多一个 |
| 全部导入 | `import * as ns` | 命名空间对象，含 `default` |
| 只执行 | `import './side-effect.js'` | 不引入绑定，只跑副作用 |
| 动态导入 | `await import('./x.js')` | 返回命名空间对象的 Promise |
| 再导出 | `export * from './a.js'` | 转发命名导出，不含 `default` |

`export *` 不转发 `default`，需要转发时显式写 `export { default } from './a.js'`。用 `as` 可以同时导出两次别名的 `default`。入口文件常写 `export * from` 把若干子模块聚合成一个统一出口，框架的入口文件大量使用这种手法。

## 动态导入与代码分割

`import()` 是函数，返回 Promise，常用于路由级懒加载、按需加载重型依赖、以及在 `if` 里加载浏览器能力差异模块。打包器看到 `import()` 会把它切成独立的 chunk，只有真正执行到这一行时才会下载。

```js title="lazy.js"
async function initChart() {
  const { default: Chart } = await import('./chart.js');
  return new Chart(document.querySelector('#chart'));
}
async function loader() {                 // 能力检测后再加载
  if (!('IntersectionObserver' in window)) {
    await import('intersection-observer-polyfill');
  }
  return initChart();
}
loader().then((c) => console.log(typeof c)).catch(console.error);
```

动态导入的路径如果是变量（`import(\`./locales/${lang}.js\`)`），打包器无法完全静态分析，会退化成把整个目录打成一个包，切分效果消失。需要按语言拆分时，写成可枚举的映射，让工具能看出所有可能的路径。

## 模块解析、裸标识符与导入映射

`./math.js` 是相对路径，以 `/` 开头是根路径，`https://` 是完整 URL，三种写法都明确指向文件。`import x from 'lodash'` 这样不带前缀的写法叫裸标识符，浏览器原生不支持，交给打包器或导入映射处理。

```html title="importmap.html"
<script type="importmap">
{
  "imports": {
    "lodash-es": "https://esm.sh/lodash-es@4.17.21",
    "lodash-es/": "https://esm.sh/lodash-es@4.17.21/"
  }
}
</script>
```

导入映射必须出现在第一个模块脚本之前，键以 `/` 结尾表示前缀映射，`"lodash-es/"` 那条让子路径也能正确解析。它让纯手写的静态页面也能写裸标识符，常用于演示页与免构建的原型。浏览器与 Node 都要求相对导入写明扩展名，省略扩展名的写法只有打包器会帮忙补齐。

::: tip 浏览器 ESM 的几个限制
`file://` 协议下模块会被 CORS 拦下，需要起一个本地静态服务器；模块默认延迟执行（等同 `defer`），并在严格模式与独立作用域中运行，顶层 `this` 是 `undefined` 而不是 `window`。
:::

## 模块的求值一次、循环依赖与顶层 await

模块只求值一次。即使被多个文件导入，模块体也只执行一遍，之后共享同一份实例。循环依赖不会被禁止：对方模块体执行完之前，导入的绑定已经存在但尚未初始化，此时读取会抛暂时性死区错误。

```js title="a.js"
import { bName } from './b.js';
export const aName = 'A';
console.log('a 执行', bName);       // 顺序执行完 b 之后才轮到
```

```js title="b.js"
import { aName } from './a.js';
export const bName = 'B';
console.log('b 执行');
```

入口 `a.js` 开始执行，遇到导入先求值 `b.js`；`b.js` 又导入 `a.js`，发现对方正在求值，于是直接拿到尚未完成的绑定继续往下跑，打印 `'b 执行'`，随后回到 `a.js` 打印 `'a 执行 B'`。如果 `b.js` 在模块顶层读取 `aName`，拿到的就是未初始化的绑定，直接抛错。把依赖改成函数调用、延迟到运行时再读取，就能绕开这个问题。

顶层 `await` 是模块独有的能力，它让整个模块的求值变成异步，导入这个模块的文件会等到它完成。

```js title="config.js"
const res = await fetch('/api/config');   // 顶层 await
export const config = await res.json();
```

```js title="main.js"
import { config } from './config.js';     // 等到 config.js 完成
console.log(config.theme);
```

顶层 `await` 只能出现在模块里，CommonJS 与普通脚本中都会报语法错误。它适合加载配置、初始化数据库连接等一次性准备工作，但会让依赖链上的所有模块都被推迟，滥用会让首屏变慢。

## CommonJS 与 ESM 的差异

CommonJS 是 Node 早期的模块系统：用 `require()` 同步加载，`module.exports` 与 `exports` 导出对象，`__dirname`、`__filename` 提供路径信息，每个文件是一个独立的函数作用域，顶层 `this` 指向 `module.exports`。

```js title="cjs.js"
const path = require('node:path');
exports.name = 'cjs';
module.exports.say = () => `from ${__filename}`;
module.exports.dir = path.resolve(__dirname);
console.log(this === module.exports);        // true
console.log(require('node:path') === path);  // true，模块缓存
```

`exports` 只是 `module.exports` 的初始引用，直接给 `exports` 赋值（`exports = {...}`）不会改变导出结果，必须写 `module.exports = {...}`。`require` 同步读取文件并执行，返回值被缓存，同一路径第二次调用直接拿缓存。

| 维度 | CommonJS | ESM |
| --- | --- | --- |
| 语法 | `require` 与 `module.exports` | `import` 与 `export` |
| 加载时机 | 运行时同步加载 | 解析期静态链接 |
| 顶层 `this` | `module.exports` | `undefined` |
| 严格模式 | 默认不开启 | 始终开启 |
| 插值路径 | `__dirname`、`__filename` | `import.meta.url` |
| 动态加载 | `require()` 任意位置 | `import()` 返回 Promise |
| 树摇 | 几乎无法静态分析 | 打包器可静态分析 |

ESM 文件中拿不到 `__dirname`，需要自己从 `import.meta.url` 推导。

```js title="esm-node.js"
import { fileURLToPath } from 'node:url';
import { dirname } from 'node:path';

const __filename = fileURLToPath(import.meta.url);
const __dirname = dirname(__filename);
console.log(__filename, import.meta.url.startsWith('file:'));
```

::: warn 不要在 CommonJS 里 require 静态 ESM
新版 Node 支持从 ESM 里 `require` 同步模块，但反过来在 CommonJS 里 `require` 一个含顶层 `await` 的 ESM 文件会直接抛错，只能改用 `import()`。项目里两种格式混用时，统一看 `package.json` 的 `"type"` 字段与文件扩展名（`.mjs` 强制 ESM，`.cjs` 强制 CommonJS）。
:::

## 打包器如何弥合两种模块

Vite、Webpack、Rollup、esbuild 都做了同一件事：把两种语法统一成内部模块图，再做依赖分析、转换与输出。开发阶段 Vite 把裸标识符重写成 `/node_modules/.vite/deps/...` 的预构建产物，生产阶段则把模块合并成少数几个 chunk。

```bash title="terminal"
npm create vite@latest demo -- --template vanilla
cd demo && npm i && npm run dev
npx vite build
```

构建产物里，`import()` 被转成按 chunk 拆分的加载器，`require` 被包装成函数调用，`__dirname` 在多格式输出时由插件注入。这也解释了为什么同一种代码既能跑在 Node 的 CommonJS 项目里，也能跑在浏览器里：真正执行前，语法已经换成目标环境认识的形式。

## 解构模式进阶

上一章讲过解构的基础，这里补四个容易踩的点：默认值的求值时机、解构中的剩余、交换变量、从返回值里取多个值。

```js title="destructure-advanced.js"
const [a = 1, b = a + 1] = [];        // 默认值按顺序求值
console.log(a, b);                    // 1 2
let x = 1;
let y = 2;
[x, y] = [y, x];                      // 交换，不需要临时变量
console.log(x, y);                    // 2 1
const { id, ...rest } = { id: 7, name: 'Ada', age: 30 };
console.log(rest);                    // { name: 'Ada', age: 30 }
const [first, ...others] = 'Ada Lovelace Byron'.split(' ');
console.log(first, others.join(' ')); // 'Ada' 'Lovelace Byron'
```

默认值只在值严格等于 `undefined` 时生效；解构目标里的剩余必须是最后一个，收集的是浅拷贝；数组的解构与位置绑定，跳过的位置只能用逗号占位。解构与可选链可以配合，但可选链只是安全读取，不会补默认值，需要默认值仍然要靠解构的默认值或 `??`。

## 可选链与空值合并的组合

接口返回的嵌套结构里任何一层都可能是空，`obj?.a?.b ?? fallback` 是处理这种情况的标准写法：`?.` 负责安全访问，`??` 负责缺失时的兜底，两者分工明确，也不会像 `||` 那样把 `0` 和 `''` 误判为缺失。

```js title="optional-chain.js"
const response = { data: { user: { name: 'Ada', tags: [] } } };
const tags = response.data?.user?.tags ?? [];
console.log(tags.length);        // 0
console.log(response.data?.user?.avatar ?? 'default.png');
const count = { value: 0 }.value ?? 10;
console.log(count);              // 0，不是 10
const cfg = {};
cfg.host ??= 'localhost';
cfg.port ??= 8080;
console.log(cfg.host, cfg.port);                // 'localhost' 8080
```

可选链不能用在赋值左侧（`obj?.a = 1` 是语法错误），也不能直接调用一个可能不存在的方法而不加括号：`obj.fn?.()` 是「函数存在才调用」，`(obj.fn)?.()` 才是对结果做可选链。链太长时先把它拆成具名变量，阅读与调试都会轻松很多。

## DOM：选择元素与节点类型

浏览器把 HTML 解析成一棵文档树，根是 `document`，页面上每个元素、文本、注释都是节点。常用选择 API 只有三个：`querySelector` 与 `querySelectorAll` 接受 CSS 选择器，`getElementById` 用 id 直接取，速度最快。

```js title="select.js"
const nav = document.querySelector('nav.main');
const items = document.querySelectorAll('.main li');
console.log(nav.nodeType);           // 1，元素节点
console.log(items.length);           // 只含元素子节点
console.log(nav.firstChild.nodeType); // 3，文本节点也被算作子节点
```

节点类型用 `nodeType` 判断：`1` 元素、`3` 文本、`8` 注释、`9` 文档、`11` 文档片段。实际业务几乎只操作元素节点，因此 `children`、`parentElement` 这一组「元素版」属性比 `childNodes`、`parentNode` 更省心；`querySelectorAll` 返回的是静态 `NodeList`，选择之后新增的元素不会出现在里面。

## textContent 与 innerHTML

`textContent` 读写纯文本，`innerHTML` 读写 HTML 字符串。两者最关键的差别在安全：把用户输入拼进 `innerHTML` 就是 XSS 漏洞的入口，而 `textContent` 永远不会执行标签。

```js title="content.js"
const box = document.querySelector('#box');
const userInput = '<img src=x onerror="alert(1)">';
box.textContent = userInput;      // 安全，按字面显示
console.log(box.children.length); // 0，没有解析出元素

const strong = document.createElement('strong');
strong.textContent = '加粗';
box.replaceChildren(strong);      // 只保留这一个子节点
console.log(box.innerHTML);       // '<strong>加粗</strong>'
```

拼接与显示用户内容时，优先用 `textContent`；需要富文本时，先经过白名单清洗（如 DOMPurify）再交给 `innerHTML`。`innerHTML` 还会触发页面的 HTML 解析器，频繁使用会让浏览器反复重排，批量插入应当用文档片段。

## 创建、插入与批量替换

现代 DOM API 补齐了一批一次调用就能完成的操作：`append` 与 `prepend` 可一次插入多个节点或字符串，`before` 与 `after` 在自身前后插入，`replaceWith` 替换自身，`replaceChildren` 清空并替换全部子节点，`insertAdjacentHTML` 在指定位置插入 HTML 字符串。

```js title="dom-create.js"
const list = document.querySelector('#list');
const fragment = document.createDocumentFragment();
for (const name of ['Ada', 'Linus', 'Grace']) {
  const li = document.createElement('li');
  li.textContent = name;
  li.dataset.index = String(fragment.childNodes.length);
  fragment.append(li);
}
list.replaceChildren(fragment);           // 一次插入，只触发一次重排
list.firstElementChild.after('插入在第二个之前');
list.insertAdjacentHTML('beforeend', '<li class="new">new</li>');
console.log(list.querySelectorAll('li').length); // 4
```

文档片段是「脱离文档的容器」，往里面加节点不会触发布局，最后整体插入一次。与之相对，循环里逐个 `append` 到真实 DOM 会让浏览器重复计算样式与布局，元素一多就明显卡顿。`insertAdjacentHTML` 的四个位置参数是 `beforebegin`、`afterbegin`、`beforeend`、`afterend`，比拼接字符串再整体赋值更可控。

## dataset、classList 与表单读取

`.data-user-id` 这类属性在 JS 里通过 `dataset` 读写，`data-user-id` 对应 `dataset.userId`，命名是驼峰转写。`classList` 提供 `add`、`remove`、`toggle`、`contains` 与 `replace`，比拼接 `className` 字符串安全得多。`form.elements` 是表单控件的集合，既可以用 `name` 索引，也可以用 `namedItem` 取值。

```js title="attributes.js"
const card = document.querySelector('.card');
card.dataset.userId = '42';
console.log(card.getAttribute('data-user-id'));  // '42'
card.classList.add('active');
card.classList.toggle('active', true);           // 强制添加
console.log(card.classList.contains('active'));  // true

const form = document.querySelector('form');
form.addEventListener('submit', (e) => {
  e.preventDefault();                            // 阻止默认提交
  console.log(Object.fromEntries(new FormData(form)));
  console.log(form.elements.age.value);          // 按名字取控件
});
```

`form.elements` 是表单控件的集合，既可以用 `name` 索引，也可以用 `namedItem` 取值。`FormData` 会自动收集所有启用控件的值，多选框与文件字段也在其列，转成对象时用 `Object.fromEntries(data)` 最省事；需要处理重复字段名时，遍历 `entries()` 自行归并。输入框的 `value` 永远返回字符串，数字字段记得显式转换。

::: note 后续阅读
本章只覆盖了 DOM 的读取与写入。事件监听、捕获与冒泡、事件委托、表单校验、`fetch` 请求、`IntersectionObserver` 与其他浏览器 API，都在第 08 章「事件、DOM 与浏览器 API」里展开；`MutationObserver` 与渲染性能的关系则在第 12 章。
:::

## 小结

- ESM 用静态的 `import` 与 `export` 建立依赖，导入得到的是实时绑定；导入声明会被提升且必须在顶层，条件加载与懒加载交给动态 `import()`。
- `export *` 不转发 `default`，需要转发时显式写 `export { default } from`；入口聚合文件大量使用再导出。
- 裸标识符需要打包器或导入映射解析，浏览器与 Node 都要求相对导入写明扩展名，`file://` 下模块会被 CORS 拦住。
- 模块只求值一次，循环依赖时对方绑定可能尚未初始化；顶层 `await` 让整个模块异步完成，也让依赖它的模块一起推迟。
- CommonJS 同步加载、顶层 `this` 是 `module.exports`、有 `__dirname`；ESM 始终严格模式，用 `import.meta.url` 推导路径，`package.json` 的 `type` 字段决定 `.js` 的解析方式。
- 打包器把两种模块语法统一成模块图再做切分，`import()` 的路径若为变量，代码分割会退化为整包加载。
- 解构默认值按顺序求值且只对 `undefined` 生效，剩余元素是浅拷贝，`[a, b] = [b, a]` 可以无临时变量交换；`?.` 配 `??` 处理嵌套缺失比 `||` 更准确。
- DOM 读取优先 `querySelector`，写入优先 `textContent`；批量插入用文档片段加 `replaceChildren`，属性用 `dataset` 与 `classList`，表单用 `FormData` 收集。
