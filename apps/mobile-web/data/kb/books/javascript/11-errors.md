`try/catch` 写得对不对，决定了一个项目在出问题时是「日志里一眼看到原因」还是「用户截图给你看白屏」。这一章讲错误的分类、传播路径、怎么捕获，以及怎么调试。

## 错误的五个来源

| 来源 | 典型表现 | 能否预防 |
| --- | --- | --- |
| 语法错误 | 整个文件不执行，构建期就报 | 是（构建 + ESLint） |
| 运行时错误 | `TypeError`、`ReferenceError` | 部分（类型检查 + 校验） |
| 逻辑错误 | 不报错但结果不对 | 只能靠测试 |
| 网络与外部依赖 | 超时、5xx、返回结构变了 | 部分（校验 + 重试） |
| 用户与环境 | 不支持的 API、异常输入 | 部分（特性检测 + 边界校验） |

::: note 语法错误不影响其他文件
浏览器加载脚本时，某个文件解析失败只会让那一个文件不执行，其他文件照常运行。但在打包后的产物里，整包会一起失败——这也是为什么构建期必须把语法错误拦住。
:::

## Error 对象

```js title="认识 Error"
const err = new Error("订单金额不合法");

console.log(err.message);    // 订单金额不合法
console.log(err.name);       // Error
console.log(err.stack);      // 错误信息 + 调用栈（属性名不是标准的）

// 标准内置子类
new TypeError("参数应该是数字");
new RangeError("数组长度必须是正整数");
new SyntaxError("JSON 格式错误");
new ReferenceError("访问了未声明的变量");
new URIError("URI 编码错误");
```

| 子类 | 触发场景 |
| --- | --- |
| `TypeError` | 调用了非函数、读 `null` 的属性 |
| `RangeError` | 数值越界、非法长度 |
| `SyntaxError` | 解析失败（`JSON.parse`、`eval`） |
| `ReferenceError` | 变量未声明 |
| `URIError` | `decodeURIComponent` 参数非法 |

::: warn `stack` 不是标准属性，但各引擎都实现了
错误捕获上报时 `err.stack` 是定位问题的关键信息。注意它是**惰性采集**的：同一个错误对象重复读取 `stack` 可能开销很大，且不同浏览器格式不同，上报前最好做一次截断。
:::

## 自定义错误

业务代码一定要用自定义错误类型，否则调用方只能匹配字符串。

```js title="errors.js"
export class AppError extends Error {
  constructor(message, code) {
    super(message);
    this.name = "AppError";
    this.code = code;
    // 修复 instanceof 在转译后失效的问题
    Object.setPrototypeOf(this, new.target.prototype);
  }
}

export class NotFoundError extends AppError {
  constructor(what) {
    super(`${what} 不存在`, "NOT_FOUND");
    this.name = "NotFoundError";
  }
}

export class ValidationError extends AppError {
  constructor(fields) {
    super("参数校验失败", "VALIDATION");
    this.name = "ValidationError";
    this.fields = fields;
  }
}

try {
  throw new NotFoundError("用户 42");
} catch (e) {
  if (e instanceof NotFoundError) {
    console.log(e.code);    // NOT_FOUND
  }
}
```

::: tip 为什么需要 `Object.setPrototypeOf`
用 Babel 把 `class` 转成 ES5 时，继承 `Error` 会丢掉原型链，`instanceof` 返回 `false`。这一行是为了在转译后的代码里保持原型链正确。目标是 ES2015+ 时可以省掉。
:::

## try/catch/finally

```js title="控制流语义"
function run() {
  try {
    const data = JSON.parse('{"a":}');
    return data;
  } catch (e) {
    console.error("解析失败：", e.message);
    return null;
  } finally {
    console.log("无论如何都执行");
  }
}

await run();
```

| 部分 | 执行时机 | 注意 |
| --- | --- | --- |
| `try` | 正常执行 | 里面只放**可能出错且能处理**的代码 |
| `catch` | 抛出异常时 | 参数在块内可见，出了块就没了 |
| `finally` | 无论成败 | 里面 `return` 会覆盖前面的返回值 |

::: warn finally 里的 return 会吞掉异常
`finally { return 1 }` 会让正在抛出的异常被静默丢弃。`finally` 只应该做清理（关闭连接、释放锁），不要有返回值。
:::

**捕获范围越小越好。** 把整个函数体包在 `try` 里，会把不相关的错误也吞掉，让真正的问题藏起来。

```js title="错误示范与正确示范"
// 错误：所有错误都被当成解析失败
try {
  const cfg = readConfig();
  const data = JSON.parse(raw);
  save(data);
} catch (e) {
  return fallback;         // 到底哪一步错了？
}

// 正确：只包住需要处理的那一句
const cfg = readConfig();
let data;
try {
  data = JSON.parse(raw);
} catch (e) {
  throw new ValidationError({ raw: "不是合法 JSON" });
}
save(data);
```

## 异步错误

同步代码的 `try/catch` 抓不到异步回调里的异常，这是最常见的漏网之处。

```js title="三种情况"
// 1. throw 发生在回调里：catch 抓不到
try {
  setTimeout(() => {
    throw new Error("boom");
  }, 0);
} catch (e) {
  console.log("永远不会执行");
}

// 2. Promise 拒绝：catch 抓不到
try {
  Promise.reject(new Error("boom"));
} catch (e) {
  console.log("也是不会执行");
}

// 3. await 的拒绝：能抓到
try {
  await Promise.reject(new Error("boom"));
} catch (e) {
  console.log("抓到了：", e.message);
}
```

::: danger 未处理的 Promise 拒绝会让进程退出
Node 15 之后，未处理的 rejection 默认终止进程。浏览器里则只是控制台报错，但功能已经坏了。所有 `promise` 都要有 `.catch` 或 `await` + `try`，或者用全局 `unhandledrejection` 兜底。
:::

## 全局兜底

```js title="浏览器端错误上报"
window.addEventListener("error", (event) => {
  // 资源加载失败时 event.message 为 undefined
  if (!event.message) {
    report({ type: "resource", target: event.target?.src });
    return;
  }
  report({
    type: "js",
    message: event.message,
    filename: event.filename,
    lineno: event.lineno,
    colno: event.colno,
    stack: event.error?.stack,
  });
});

window.addEventListener("unhandledrejection", (event) => {
  report({
    type: "promise",
    reason: String(event.reason?.message ?? event.reason),
    stack: event.reason?.stack,
  });
});

function report(payload) {
  // 用 sendBeacon 保证页面卸载时也能发出去
  navigator.sendBeacon(
    "/api/log",
    new Blob([JSON.stringify(payload)], {
      type: "application/json",
    })
  );
}
```

| 事件 | 捕获内容 |
| --- | --- |
| `window.onerror` / `error` | 同步运行时错误、资源加载失败 |
| `unhandledrejection` | 未处理的 Promise 拒绝 |
| `error` 事件的冒泡 | 不冒泡，资源错误要在捕获阶段监听 |
| `console.error` | 只是日志，不能当监控 |

::: note 上报要做去重与限流
SDK 自身出错、循环报错、同一个错误每分钟几十次，都会把日志打爆。按「错误指纹 + 时间窗口」去重，并给单页设置上报上限。
:::

## 防御式写法

```js title="与其到处 try，不如在边界校验"
// 1. 接收外部数据先校验
function parseUser(raw) {
  if (typeof raw !== "object" || raw === null) {
    throw new ValidationError({ raw: "不是对象" });
  }
  const { id, name } = raw;
  if (!Number.isInteger(id) || typeof name !== "string") {
    throw new ValidationError({ raw: "字段类型错误" });
  }
  return { id, name };
}

// 2. 数组索引访问要判空
const first = list?.at(0) ?? null;

// 3. 消耗性 API 用 AbortController 兜底超时
const ac = new AbortController();
setTimeout(() => ac.abort(), 5000);
const res = await fetch(url, { signal: ac.signal });
```

```js title="别用 try/catch 做流程控制"
// 反例：靠抛错判断存在与否
function exists(path) {
  try {
    readFileSync(path);
    return true;
  } catch {
    return false;
  }
}

// 正例：用专门的判断 API
function exists(path) {
  return existsSync(path);
}
```

## 调试手段

```bash title="按顺序试"
# 1. 看 Console 第一条错误（后面的常是连锁反应）
# 2. 断点：Sources 面板，或在代码里写 debugger
# 3. 条件断点：右键行号 → Add conditional breakpoint
# 4. 日志断点：右键行号 → Add logpoint，不暂停
# 5. Network 面板过滤 XHR，看请求与响应
# 6. 黑盒脚本：右键调用栈里的库文件 → Blackbox script
```

| 现象 | 优先怀疑 |
| --- | --- |
| `Cannot read properties of undefined` | 上一层返回了 `undefined`，或缺 `await` |
| 报错位置和写的代码对不上 | sourcemap 没生成 / 没加载 |
| 偶发、刷新就好 | 时序问题、未处理的异步、缓存 |
| 只在生产环境出错 | 压缩混淆、环境变量、浏览器差异 |
| 页面白屏但控制台干净 | 检查 Network 里是否有失败请求 |

::: tip `debugger` 也能用在打包产物里
生产环境临时排查时，在 Sources 里对压缩代码下断点，配合 Pretty Print（`{}` 按钮）格式化，比重新发版快得多。
:::

## 小结

- 错误分语法、运行时、逻辑、网络、环境五类，能拦截前两类就该在构建期拦截。
- 业务错误用自定义 `Error` 子类并带 `code`，调用方用 `instanceof` 判断而不是匹配字符串。
- 继承 `Error` 时加 `Object.setPrototypeOf(this, new.target.prototype)`，避免转译后 `instanceof` 失效。
- `finally` 只做清理，不要在其中 `return`，否则会吞掉异常。
- `try` 只包住需要处理的那一句，包太大等于把问题藏起来。
- 异步错误只有 `await` 的拒绝能被 `try/catch` 抓到，其余靠 `.catch` 与全局事件兜底。
- 全局用 `error` + `unhandledrejection` 上报，做指纹去重与限流。
- 与其到处 `try`，不如在边界校验参数、给请求加超时。
