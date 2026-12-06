```js title="order-0.js"
setTimeout(() => console.log('timeout'), 0);
Promise.resolve().then(() => console.log('promise'));
console.log('script');
// 依次输出：script、promise、timeout
```

很多人能背出这段代码的输出是 `script`、`promise`、`timeout`，却说不清为什么在 `await` 之后、在 `requestAnimationFrame` 回调里、在 `setTimeout` 嵌套到第五层时，顺序会跟着变化。异步编程的困难不在语法，而在心智模型：JavaScript 只有一个主线程，所有「同时进行」的事情都是被一个顺序确定的调度器排队执行的结果，顺序判断错了，代码逻辑也就错了。

下面从调用栈讲起，把浏览器端的事件循环拆成可验证的规则，再沿 Promise、async/await、并发控制、取消与超时一路展开，最后处理定时器精度这个常被忽略的细节。

## 调用栈：单线程的执行边界

每当调用一个函数，引擎就在调用栈上压入一个执行帧，函数返回时弹出。栈是同步执行的唯一载体：栈上某段代码运行期间，浏览器无法执行其他脚本，也无法渲染页面。这意味着两件事：任何耗时操作都会阻塞整个页面；要并发，就必须让出调用栈。

还有一个相关概念是任务粒度。调用栈上的每个执行帧都由某段「任务」发起：脚本加载、事件回调、定时器回调、微任务续体，各是一个任务。任务之间是唯一的让出点，任务内部没有抢占。所以把一段长计算切成若干小任务，哪怕总工作量不变，页面的响应性也会显著不同，这正是用递归 `setTimeout` 或 `requestIdleCallback` 分片计算的原理。

让出调用栈的方式是把工作交给宿主环境：`setTimeout` 交给定时器线程，网络请求交给网络线程，用户交互由浏览器输入线程排队。这些任务完成后不会直接执行，而是被放进队列，等待事件循环在**调用栈清空之后**取出执行。

`await` 让出的只是当前函数的执行，并没有让出线程：`await` 之后仍要回到主线程继续执行，主线程上其他任务必须排队。这一点常被误解为「用了 `await` 就不卡页面」，实际上把一个大循环放进 `async` 函数里，页面照样会冻住，因为循环体本身从未让出调用栈。真正能让出主线程的只有两种手段：把工作交给其他线程（Web Worker），或把长任务拆成若干个由定时器、`requestAnimationFrame` 串起来的小任务。

```js title="chunked-work.js"
// 分片计算：每片处理一部分，片间让出主线程
async function processList(list, chunk, onProgress) {
  const result = [];
  for (let i = 0; i < list.length; i += chunk) {
    const part = list.slice(i, i + chunk);
    result.push(...part.map((x) => x * 2));
    onProgress(i + part.length, list.length);
    // 让出一轮宏任务，给输入与渲染留出机会
    await new Promise((r) => setTimeout(r, 0));
  }
  return result;
}

const data = Array.from({ length: 1000 }, (_, i) => i);
const out = await processList(data, 200, (done, total) => {
  console.log(`进度 ${done}/${total}`);
});
console.log(out.length);
```

分片的关键是控制单片耗时。单片过大会造成明显卡顿，过小则调度开销上升；经验上单片控制在 16ms 以内，接近一帧的预算。如果计算本身无法拆分（例如一次性解析一个巨大的 JSON），`structuredClone` 与 `JSON.parse` 都难以分片，正确做法是移入 Worker，或者干脆改由服务端处理后再下发。


```js title="stack-demo.js"
function a() {
  b();
  console.log('a 结束');       // 3
}

function b() {
  setTimeout(() => console.log('定时器'), 0); // 5
  Promise.resolve().then(() => console.log('微任务')); // 4
  console.log('b 结束');       // 2
}

console.log('start');          // 1
a();
console.log('end');            // 先于所有异步回调
// 输出：start b 结束 a 结束 end 微任务 定时器
```

## 事件循环：一个宏任务，清空微任务，再渲染

浏览器端的事件循环可以概括成四步，顺序不能换：

1. 从**宏任务队列**中取出**一个**任务执行（脚本首次执行本身也是一个宏任务）。
2. 执行完毕后，**清空微任务队列**：每执行一个微任务，如果它又产生了新的微任务，也一并执行，直到队列为空。
3. 如果浏览器认为需要渲染，执行渲染步骤：先执行 `requestAnimationFrame` 回调，再进行样式计算、布局、绘制与合成。
4. 回到第 1 步，进入下一个循环。

两个队列的会员身份决定了顺序：

| 类别 | 成员 | 每轮执行量 | 插入位置 |
| --- | --- | --- | --- |
| 宏任务 | `setTimeout`、I/O、UI 事件 | 一轮一个 | 各自独立 |
| 微任务 | `then`、`queueMicrotask` | 整轮清空 | 同一个 |

::: key 一个必须记住的不变式
微任务队列总是在**当前宏任务结束后、下一个宏任务开始前**被彻底清空。因此微任务里再产生微任务，仍然在本轮内执行完；而 `setTimeout(fn, 0)` 不管排在多早，都必须等所有微任务跑完。无限产生微任务会让页面彻底卡死，因为它永远轮不到渲染。
:::

::: note 渲染不是每轮都有
渲染步骤在两个宏任务之间执行，但浏览器会按 60Hz 左右的节奏合并，并非每个宏任务后都渲染。空转的 `setTimeout` 循环或大量同步任务会让渲染机会被推迟，表现就是掉帧。`requestAnimationFrame` 回调排在渲染之前执行，正好适合在此时读取布局或写入动画属性。
:::

### 一个可以自己验证的顺序题

```js title="order-1.js"
console.log('1 同步');

setTimeout(() => {
  console.log('2 宏任务');
  Promise.resolve().then(() => console.log('3 宏任务里的微任务'));
}, 0);

queueMicrotask(() => console.log('4 queueMicrotask'));

Promise.resolve()
  .then(() => {
    console.log('5 then');
    return Promise.resolve();          // 返回 promise 会多耗一轮微任务
  })
  .then(() => console.log('6 then 链的下一环'));

(async () => {
  console.log('7 同步部分');
  await null;                           // 等价于 await Promise.resolve()
  console.log('8 await 之后');
})();

console.log('9 同步结尾');
```

实际输出是 `1 7 9 4 5 8 6 3 2`。逐段对照规则就能自证：

- `1`、`7`、`9` 属于当前宏任务的同步代码，最先执行。
- `4` 是 `queueMicrotask` 排入的微任务，`5` 是第一个 `then`，`8` 是 `await` 之后的续体。三者在注册时都进入了微任务队列，按注册顺序执行。
- `6` 排在 `5` 的后面，因为 `then` 返回的 Promise 解析后又做了一次调度；`await null` 只消耗一轮，所以 `8` 早于 `6`。
- `2` 是宏任务，最后执行；执行时产生新的微任务 `3`，在同一个宏任务结束后立刻清空。

::: warn await 到底等几轮
`await value` 对非 Promise 值只让出一轮微任务；`await Promise.resolve()` 则会先解析外层 Promise，再解析返回值，往往需要多一轮。写「先后顺序依赖」的测试时，用 `await` 断言的时机必须显式等待，不能用 `setTimeout(0)` 猜测，那只是把问题推给时间片。
:::

`requestAnimationFrame` 的位置值得单独确认。它的回调不属于宏任务队列，也不属于微任务队列，而是在渲染步骤开始时执行：微任务清空之后、样式计算之前。所以在一轮里，顺序是「同步代码、所有微任务、rAF 回调、布局与绘制、下一个宏任务」。用 rAF 记录时间或批量修改样式，正是利用了「它在绘制前一刻运行」这一点。

```js title="raf-order.js"
const frame = () => {
  requestAnimationFrame(() => console.log('3 rAF'));
  Promise.resolve().then(() => console.log('2 微任务'));
  console.log('1 同步');
};
frame();
setTimeout(() => console.log('4 宏任务'), 0);
// 浏览器中的输出：1 同步、2 微任务、3 rAF、4 宏任务
```

需要注意的是「渲染步骤要不要执行」由浏览器决定：页面在后台、或者没有可见变化时，rAF 回调可能被推迟到下一帧甚至暂停。把关键逻辑只放在 rAF 里，就意味着它在隐藏标签页中不会执行；隐藏期间需要完成的工作应当用 `visibilitychange` 事件感知，或者退回到定时器。

### await 的等价改写

理解 `await` 的最好方式是手工改写成 `then`。`async` 函数返回一个 Promise，函数体同步执行到第一个 `await` 为止，之后的部分被包装成续体：

```js title="await-desugar.js"
async function load(id) {
  const res = await fetchOne(id);
  const data = await res.json();
  return data.items.length;
}

// 等价的 then 写法
function loadThen(id) {
  return fetchOne(id)
    .then((res) => res.json())
    .then((data) => data.items.length);
}

// fetchOne 是示意实现，便于在 Node 中运行
function fetchOne(id) {
  return new Promise((resolve) => {
    setTimeout(() => resolve({ json: async () => ({ items: [id] }) }), 10);
  });
}
```

`async` 函数的异常处理等价于连续两层 `then` 之间的错误传播：任何一个 `await` 的 Promise 被拒绝，剩余函数体都不会执行，拒绝原因直接传给返回的 Promise。这种改写不只是纸面上成立，现代引擎实现 `async/await` 的方式本身就围绕 Promise 的续体调度，调试器里的异步调用栈也按同一结构还原。因此遇到「`await` 后面的代码没执行」，第一反应应当是检查它上方的哪个 Promise 被拒绝了；遇到「`then` 链里的错误没被外层 `try/catch` 捕获」，也要意识到 `then` 回调运行在另一个微任务里，同步的 `try/catch` 罩不住它。

## Promise：三种状态与两条规则

一个 Promise 只有三种状态：`pending`、`fulfilled`、`rejected`，状态一旦确定就不可逆。

状态不可逆带来一个重要后果：同一个 Promise 被多个地方 `then` 时，它们看到的是同一个结果，不会因为被消费而失效；反过来，想「重试」就不能复用旧的 Promise，必须重新调用创建它的函数。把创建与消费分开，也是把 Promise 缓存起来共享的前提，例如同一个用户的资料请求在页面上被多处使用，只发一次请求，返回同一个 Promise 给所有调用方。
围绕它有两组规则，几乎所有「Promise 坑」都能在这里找到解释。

**规则一：then 永远返回新的 Promise。** 回调的返回值决定新 Promise 的状态：返回普通值则 fulfilled；返回另一个 Promise（或 thenable）则跟随它的结果；抛出异常则 rejected。因此链式调用可以一直延伸，每一环都是独立的。

**规则二：错误沿链向下冒泡。** 链上任何一环抛出或被拒绝，会跳过后面所有 `then` 的成功回调，直到遇到一个 `catch`。这也是为什么「再挂一个 `catch` 就算处理了」是错的：`catch` 之后如果又 `then`，异常已被消费，后面的错误才会重新产生。

与 `catch` 配套的还有 `finally`，它不接收参数、也不改变结果，适合用来清理资源。在 async 函数里，`finally` 的作用同样明确：无论代码从哪一行返回或抛出，`finally` 块都会执行；如果 `finally` 里又发生异常或返回了值，它会覆盖原来的结果，这常是排查「返回值莫名其妙变了」的线索来源。


```js title="promise-chain.js"
const p = Promise.resolve(1)
  .then((v) => v + 1)                     // 2
  .then(() => {
    throw new Error('步骤失败');
  })
  .then(() => console.log('不会执行'))      // 被跳过
  .catch((err) => err.message)             // 捕获后恢复为 fulfilled
  .then((msg) => console.log('恢复值', msg)); // 恢复值 步骤失败

// 每次 then 都会把它排进微任务，即使前值已就绪
console.log(p instanceof Promise);          // true
```

::: danger 忘记 return 让链断掉
在 `then` 里启动了一个异步操作却没有 `return`，外层 Promise 会立刻 fulfilled，后续等待变成空等；如果内部操作失败，错误还会成为未处理的拒绝。链式写法里，`then` 回调最后一行几乎都应该有 `return`。
:::

### 组合工具：all、allSettled、race、any

| 方法 | 结果时机 | 失败条件 | 典型用途 |
| --- | --- | --- | --- |
| `Promise.all` | 全部成功时 | 任一拒绝即整体拒绝 | 并行请求多个必需资源 |
| `Promise.allSettled` | 全部结束（成功或失败） | 永不拒绝 | 批量操作后汇总每项结果 |
| `Promise.race` | 任一 settle（含拒绝） | 最先 settle 者决定 | 超时竞速、多镜像取最快 |
| `Promise.any` | 任一成功 | 全部拒绝才拒绝 | 多地址备选，有一个通就行 |

选用时最需要区分的是 `race` 与 `any`：`race` 抢的是「第一个结束」，失败也算结束，常用于超时；`any` 抢的是「第一个成功」，失败会被忽略直到全部失败，常用作镜像切换。`allSettled` 返回的每一项是 `{ status: 'fulfilled', value }` 或 `{ status: 'rejected', reason }`，批量任务的上报与重试都基于它。

```js title="promise-combinators.js"
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const ok = (v, ms) => sleep(ms).then(() => v);
const fail = (msg, ms) =>
  sleep(ms).then(() => Promise.reject(new Error(msg)));

const results = await Promise.allSettled([
  ok('A', 10),
  fail('B 失败', 20),
  ok('C', 5),
]);
console.log(results.map((r) => r.status));
// ['fulfilled', 'rejected', 'fulfilled']

const first = await Promise.any([fail('镜像一', 5), ok('镜像二', 10)]);
console.log(first);                   // 镜像二

const timeout = (ms) =>
  sleep(ms).then(() => Promise.reject(new Error('超时')));
console.log(await Promise.race([ok('数据', 20), timeout(50)])); // 数据
```

::: warn 并发数没有上限的问题
`Promise.all(array.map(fetch))` 会一次性发出所有请求。数组一万项时，浏览器对同源并发连接数的限制会让后半段在网络层排队，服务端可能直接限流。并发必须受控，见后面的请求池实现。
:::

## 从回调地狱到 async/await

用回调处理多步异步，嵌套层数会随步骤线性增长，错误处理要重复写在每一层，这正是「回调地狱」的由来。Promise 链把嵌套拍平，async/await 再把它改写成同步代码的外形，对调用栈与异常的处理也更接近直觉。这段演进用同一个业务描述最清楚：先取用户，再用用户 id 取订单，最后取订单详情。

```js title="evolution.js"
// 回调时代：每一步都要重复错误分支
function loadByCallback(uid, done) {
  getUser(uid, (err, user) => {
    if (err) return done(err);
    getOrders(user.id, (err2, orders) => {
      if (err2) return done(err2);
      getOrderDetail(orders[0], (err3, detail) => {
        if (err3) return done(err3);
        done(null, detail);
      });
    });
  });
}

// Promise 链：错误集中到末尾，仍然需要搭结构
function loadByPromise(uid) {
  return getUserP(uid)
    .then((user) => getOrdersP(user.id))
    .then((orders) => getOrderDetailP(orders[0]));
}

// async/await：线性阅读，try/catch 覆盖整段
async function loadByAwait(uid) {
  try {
    const user = await getUserP(uid);
    const orders = await getOrdersP(user.id);
    return await getOrderDetailP(orders[0]);
  } catch (err) {
    console.error('加载失败', err);
    throw err;                       // 决定继续向上抛还是在这里兜底
  }
}

function getUserP(id) {
  return Promise.resolve({ id, name: 'u' });
}
function getOrdersP(id) {
  return Promise.resolve([{ id, no: 'A1' }]);
}
function getOrderDetailP(no) {
  return Promise.resolve({ no, total: 99 });
}
console.log(await loadByAwait(1));
```

这也解释了混用两种写法时最常见的两个问题。第一个是在 `forEach` 里写 `await`：`Array.prototype.forEach` 不会等待回调返回的 Promise，循环会立刻走完，`await` 只让每个回调各自挂起，既不串行也不保证全部完成。需要串行时用 `for...of`，需要并发时用 `map` 配合 `Promise.all`。

```js title="foreach-await.js"
const ids = [1, 2, 3];
const slow = (id) => new Promise((r) => setTimeout(() => r(id), 50));

// 错误：forEach 不等待，下面的日志先于任何结果打印
ids.forEach(async (id) => console.log('forEach', await slow(id)));
console.log('forEach 之后的同步代码');

// 正确：并发全部完成后再继续
const all = await Promise.all(ids.map((id) => slow(id)));
console.log('并行结果', all);

// 正确：串行，且每一项完成后再开始下一项
for (const id of ids) {
  console.log('串行', await slow(id));
}
```

第二个问题是在 `await` 之后丢失状态。异步函数从暂停到恢复之间，外部环境可能已经变了：DOM 节点被移除、用户切换了页面、组件已经卸载。凡是在 `await` 之后访问共享状态，都要先确认它仍然有效，这正是取消机制存在的理由。

## 串行的循环与受控的并发

`for (const x of list) await task(x)` 是串行执行，每一项都等前一项完成，总耗时是各项之和。彼此独立的任务应该并发，但也不能无限并发。
选择串行还是并发，应当按依赖关系判断，而不是按「看起来快」判断。后一项的输入依赖前一项的输出，就必须串行；彼此独立，就应当并发；只有一部分独立时，先分组，再对每组并发。接口有速率限制、或后续步骤要读取前一步写入的数据时，并发反而会制造一致性错误。

还要区分「I/O 并发」与「计算并发」。网络与文件请求在等待期间真的不占主线程，所以并发有效；而纯计算的「并发」只是把多段同步代码轮流执行，总时间不会变短，还会拖长每一段的响应延迟。计算密集的场景应当把任务交给 Web Worker（第 12 章会给出 Worker 卸载计算的具体做法），在主线程只保留结果汇总与渲染。


```js title="concurrency.js"
const t = (v, ms) => new Promise((r) => setTimeout(() => r(v), ms));
const items = Array.from({ length: 6 }, (_, i) => i);

// 1) 串行：总耗时是各项之和
const serial = [];
for (const id of items) serial.push(await t(id, 100));

// 2) 全并发：总耗时是最慢那一项
const parallel = await Promise.all(items.map((id) => t(id, 100)));

// 3) 受控并发：最多同时 2 个，结果保持原顺序
async function pool(list, limit, worker) {
  const results = new Array(list.length);
  let next = 0;
  async function run() {
    while (next < list.length) {
      const i = next++;
      try {
        results[i] = { status: 'ok', value: await worker(list[i], i) };
      } catch (err) {
        results[i] = { status: 'err', reason: err };
      }
    }
  }
  const lanes = Array.from({ length: Math.min(limit, list.length) }, run);
  await Promise.all(lanes);
  return results;
}

const capped = await pool(items, 2, (id) => t(`item-${id}`, 100));
console.log(serial.length, parallel.length, capped[5]);
```

实现并发上限的常见思路有两种：一是「池」，先创建固定数量的工人，让它们从同一个队列反复取任务，任何时刻并行度都不会超过工人数；二是「滑动窗口」，在一个批次的请求完成后再补下一个。前者实现简单，任务还在增加时也不会突然突破上限；后者在需要动态调整并发、或每一批有依赖关系时更合适。两者都需要保证结果顺序与输入顺序一致，否则界面上会出现「结果和列表项对不上」的错位。本节末尾的请求池按输入下标写回结果，天然保持顺序。

另一种常见错误是「先 Promise.all 再筛失败项」。`Promise.all` 在第一个失败时就整体拒绝，失败的 Promise 被扔进回收站，但仍在进行的其他请求既不会被取消，也不会被报告，失败信息只留下第一条。需要完整结果时用 `Promise.allSettled`；需要失败即停止时，在 `catch` 里主动 `abort` 其余请求，让取消与失败两条路径都明确。

时间紧迫的另一个手段是「先渲染再补齐」，即先把骨架屏渲染出来，让首屏可交互，再在后台并发加载各个区块。这会改变感知性能，但不改变实际完成顺序，因此每个区块必须独立处理 loading 与 error 状态，不能让一个区块的失败拖垮整页。

### async/await 的位置

`async/await` 并没有替代 Promise，它只是 `then` 的语法糖：函数返回的仍然是 Promise，等待的仍然是 Promise。理解这一点，才能理解为什么 `await` 的拒绝必须有人处理，为什么异步函数的错误不会同步抛出，也才能在需要组合时自然地退回 `then`。

请求池的写法要点是「固定数量的工人反复从队列取活」，而不是启动大批任务后等待。它天然实现了并发上限，又不会因为某一项失败而中断其他项。若要「失败即停止」，把内部的 `try/catch` 去掉，让错误沿 `Promise.all` 冒泡即可。

两种常见反模式值得点名。第一种是「先 `Promise.all` 再筛失败项」：`Promise.all` 在第一个失败时就整体拒绝，其余仍在进行的请求既不会被取消，也不会被报告，失败信息只留下第一条，需要完整结果时应改用 `allSettled`，需要失败即停时则在 `catch` 里主动 `abort` 其余请求。第二种是「用批处理代替限流」：把数组切成 10 块依次 `Promise.all`，每一块内部仍是全并发，慢的那一块会拖住整体节奏，且无法在任务动态增加时保持上限。

还有一种提升感知性能的手段与并发上限并不冲突：先把骨架屏渲染出来，再在后台并发加载各区块。它改变的是用户看到结果的时间，而不是实际完成顺序，因此每个区块都必须独立处理加载中与失败状态，不能让一个区块的失败拖垮整页。

::: tip 什么时候该限制并发
纯计算任务在主线程上并发也不会变快，只会互相拖慢；网络请求的并发上限则取决于浏览器连接数、服务端限流与下游数据库压力。经验值是同一域名 4–6 个，跨域接口不超过 10 个，与服务端确认过 QPS 限制后再定。批量导入这类场景最好走服务端批量接口，而不是靠前端压并发。
:::

## 错误处理：try/catch 只能罩住 await

`try/catch` 能捕获 `await` 表达式的拒绝，因为拒绝会在 `await` 处被重新抛出为异常；但它捕获不到「启动了但没等待」的异步错误。下面两种写法结果完全不同：

```js title="error-capture.js"
async function work() {
  // 能捕获：await 把拒绝变成同步异常
  try {
    await Promise.reject(new Error('A'));
  } catch (e) {
    console.log('捕获', e.message);
  }

  // 捕获不到：Promise 没有被等待，拒绝成为全局未处理
  try {
    setTimeout(() => Promise.reject(new Error('B')), 0);
  } catch {
    console.log('永远打印不出来');
  }
}

work();
setTimeout(() => console.log('主流程继续'), 10);
```

为什么会有这种差异，原因仍是调度：`await` 把「等待」变成了函数的暂停点，拒绝在恢复执行时以 `throw` 的形式出现，所以 `try/catch` 作用域正好覆盖它；而 `setTimeout` 回调里的 Promise 从未被任何 `await` 或 `then` 连接，它拒绝时没有任何调用者等待，只能交给全局。判断一段代码会不会产生未处理拒绝，就看它的每个 Promise 是否都在某个地方被 `await`、`then` 或 `catch` 接住。

浏览器对未处理的 Promise 拒绝会触发全局 `unhandledrejection` 事件。它是异步错误上报的最后一道网，适合做监控埋点，但不应该用来代替局部处理。与之配套的还有 `rejectionhandled`，当拒绝后来又被 `catch` 接住时触发，可用来修正误报。还有一个时间细节容易被误解：`unhandledrejection` 不是拒绝发生的那一刻同步触发的，而是在微任务队列清空后仍未有人处理时才触发，因此「先拒绝、稍后再挂 `catch`」的写法在某些场景下可能同时收到两条事件。

上面的例子在浏览器控制台里能得到符合预期的结果，是因为 `setTimeout` 回调里的拒绝确实没有被任何 `then` 或 `catch` 连接。把同样的写法放进 `async` 函数并 `return` 出去，情况就不同了：返回的 Promise 会被调用方接住，错误随之变成「已处理」。这提示一条排查经验——遇到「明明有 `catch` 却还是报未处理拒绝」，要检查被拒绝的到底是哪一个 Promise，而不是只确认函数体里写了 `try`。

```js title="global-handlers.js"
window.addEventListener('unhandledrejection', (e) => {
  // 上报时带上 promise 与原因，便于定位
  console.warn('未处理的拒绝', e.reason);
  e.preventDefault();                 // 阻止控制台默认红字（仅开发期）
});

window.addEventListener('rejectionhandled', (e) => {
  console.log('迟到的处理', e.promise);
});
```

::: danger 吞掉拒绝比崩溃更危险
空 `catch {}` 会让错误彻底消失：数据没更新、界面停在加载态、监控一片安静。即使是「预期内」的失败，也要至少上报一次或转为用户可理解的状态。可接受的做法是统一封装一个 `safe(promise, fallback)`，内部记录日志后返回兜底值。
:::

## 取消与超时：AbortSignal 是通用语言

异步操作的最大难点不是开始，而是结束。用户切走了页面、输入框又改了内容，旧请求仍可能返回并覆盖新结果。`AbortSignal` 提供了统一的取消协议：`fetch`、`addEventListener`、部分 Web API 都接受它。

用法上有几个要点：控制器与信号成对使用，信号传给下游，控制器自己保留；`abort()` 之后信号永久处于已取消状态，不能「重新启用」，下一次操作必须新建控制器。超时定时器无论成功还是失败都要 `clearTimeout`，否则页面停留期间会积攒大量空转的定时器。若同一个操作既可能被用户取消、又可能超时，用 `AbortSignal.any` 合并两个来源，错误处理时再根据 `signal.reason` 区分是哪一种，而不是靠匹配错误信息猜。

```js title="abort.js"
// 带超时的通用执行器：成功、失败、超时、取消四种结局
async function runWithTimeout(task, ms, external) {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort('timeout'), ms);
  const signal = external
    ? AbortSignal.any([controller.signal, external])
    : controller.signal;
  try {
    return await task(signal);
  } finally {
    clearTimeout(timer);
  }
}

const request = (signal) => fetch('/api/config', { signal });
const ctl = new AbortController();

runWithTimeout(request, 5000, ctl.signal)
  .then((res) => res.json())
  .catch((err) => {
    if (err.name === 'AbortError') return; // 取消不是错误
    console.error(err);
  });

// 用户离开页面或发起新操作时取消
setTimeout(() => ctl.abort('用户切换'), 30);

// 也支持基于 Promise 的等待形式
const stop = new Promise((resolve) => {
  setTimeout(() => resolve('到点'), 5);
});
console.log(await stop);
```

`AbortSignal.timeout(ms)` 是更简洁的内置封装，返回在超时后被拒绝的信号；`AbortSignal.any([...])` 把多个取消源合并。注意 `AbortError` 与超时错误要区分处理：前者是用户的意图，不应该上报为异常。

超时还有两种实现路线，选择要看语义。第一种是上面的 `AbortSignal` 路线：真正中止请求，节省带宽与连接，但要求下游 API 支持信号。第二种是 `Promise.race` 路线：请求继续执行，只是不再等待结果。后者写起来简单，却会让已经放弃的请求在后台继续占用连接，还会在服务端产生无人接收的结果；只有在下游完全不支持取消时才应该使用，并且要在结果回来时主动丢弃。


## 竞态：让最后一次请求生效

搜索框每输入一个字符就发请求，网络不稳定时，先发的请求可能后返回，界面就会闪回旧结果。这叫竞态，根因是「结果到达顺序」与「请求发起顺序」不一致。修法不是加延迟，而是给每个请求编号或取消旧请求。

```js title="race-last-wins.js"
let seq = 0;
let current = null;

async function search(keyword) {
  const id = ++seq;                    // 每次请求分配递增序号
  current?.abort();                    // 取消上一个仍在进行的请求
  current = new AbortController();

  const res = await fetch(
    `/api/search?q=${encodeURIComponent(keyword)}`,
    { signal: current.signal },
  ).catch((err) => {
    if (err.name === 'AbortError') return null; // 主动取消，静默
    throw err;
  });

  if (!res || id !== seq) return;      // 序号已过期，丢弃结果
  render(await res.json());
}

function render(list) {
  console.log('渲染结果', list);
}
```

`AbortController` 在 `fetch` 之外也被越来越多 API 接受：`addEventListener` 的 `signal` 选项、部分浏览器 API、Node 的流与定时器都支持它。统一使用 `AbortSignal` 的收益是取消链条可组合：用户点击取消时，一个 `abort()` 就能级联取消下游所有请求，而不是在每一层维护 `if (cancelled) return`。

还有一点是取消的边界：真正的浏览器网络请求会因 `abort` 被中止，但如果任务本身在服务端触发了一个不可逆的写操作（下单、扣款），前端取消不会回滚服务端。此时把「取消」定义为「忽略结果」更准确，服务端仍应返回完整的处理结果，前端根据幂等键去重。前端取消只解决界面一致性问题，事务一致性必须由服务端保证。

两层保护缺一不可：`abort` 能真正节省带宽，但在请求已经返回、只是渲染排在后面的情况下无能为力；序号比对能兜住所有「结果已到但仍被丢弃」的情况。同样的模式适用于 tab 切换、表单自动保存、长列表分页加载。

竞态在「多步共享状态」时更复杂。例如两个并发的加载流程都要先检查缓存、再请求、最后写回缓存，中间如果没有「标记最新」的机制，后启动的流程可能被先启动的流程写回覆盖。解决思路只有两类：要么让每个流程持有自己的状态快照，结束时以快照为准写回；要么引入版本号，在写回时比较版本，较旧的版本直接丢弃。前者适合小型模块，后者适合跨模块共享的全局状态。


竞态还有一个更隐蔽的变体：写操作被回读覆盖。用户点了两次「保存」，第一次请求携带旧数据、第二次携带新数据，但网络让第一次后到达，服务端最终落库的是旧值。请求侧的顺序控制解决不了这个问题，必须由服务端用版本号或时间戳做乐观锁，前端在冲突时提示刷新。前端能做的是给写请求加幂等键，并对同一表单的并发提交加禁用态。

在调试竞态时，最有效的手段是给每个请求打上可追踪的 id 并记录发起与返回时间。只看到「偶现结果错乱」而无从下手，往往是因为日志里没有区分具体是哪一次请求的结果，补上 id 之后，问题通常在几分钟内就能复现。

## 定时器的精度：为什么 setInterval 会漂移

`setTimeout` 的延迟是**最短等待时间**，不是精确时间。它表示「至少 10ms 后再考虑执行」，实际执行还取决于宏任务队列里前面排了多少任务、浏览器是否正在渲染、页面是否在后台。嵌套超过五层时，规范要求的最小延迟被提升到 4ms；后台标签页中定时器会被节流到 1 秒甚至更长。

正因如此，定时器不应该被用来做「准时」的事。倒计时展示应当以结束时间戳为准，定时器只负责触发刷新；轮询间隔应当允许抖动，并在回调里比较上次成功时间；动画帧用 `requestAnimationFrame`，它在渲染前执行，天然与显示器刷新同步，掉帧时也会跟着变慢而不是堆积。

```js title="countdown.js"
function countdown(endAt, onTick) {
  let raf = 0;
  const loop = () => {
    const left = Math.max(0, endAt - Date.now()); // 始终以结束时间为准
    onTick(left);
    if (left > 0) raf = requestAnimationFrame(loop);
  };
  loop();                                  // 首帧立即渲染
  return () => cancelAnimationFrame(raf);
}

const cancel = countdown(Date.now() + 3000, (ms) => {
  console.log('剩余毫秒', Math.floor(ms / 100) * 100);
});
setTimeout(cancel, 3200);
```

这个写法在处理后台恢复时同样稳健：页面从后台切回，`Date.now()` 已经跳过了被节流的时间，下一帧计算出的剩余毫秒仍然正确，不需要补偿窗口。

传入 `0` 表示「尽快」，但并不等于「立即」：规范允许实现把过小的延迟抬升到 4ms 左右，真实的最小间隔取决于浏览器与系统定时器精度。需要「下一帧之后」用 `requestAnimationFrame`，需要「本轮同步代码结束后」用 `queueMicrotask`，需要「空闲时」用 `requestIdleCallback`，三者都比特意传 `0` 更准确。


`setInterval` 在这一点上更糟：它按固定间隔把回调塞进队列，如果某次回调耗时超过间隔，后续回调就会堆积并连着执行，表现为「漂移加突发」。需要稳定节奏时钟（如倒计时、轮询）时，用递归 `setTimeout` 并基于真实时间计算下一次延迟：

下面的实现维护一个「下一次应当执行」的绝对时间点，每次回调后再按时钟重新计算剩余延迟。这样即使某一次被推迟，后续也会自动追上，不会把误差一路累加；当落后超过一整个周期时，直接跳过欠账，避免恢复时连续补发一串回调。

```js title="drift-free-timer.js"
function startTicker(fn, interval) {
  let expected = performance.now() + interval;
  let stopped = false;

  function tick() {
    if (stopped) return;
    const now = performance.now();
    fn(now);                                // 回调只关心「现在」
    expected += interval;
    // 已经落后太多时跳过欠账，避免突发连续执行
    if (now - (expected - interval) > interval) {
      expected = now + interval;
    }
    setTimeout(tick, Math.max(0, expected - now));
  }

  tick();
  return () => {
    stopped = true;
  };
}

const stop = startTicker((t) => console.log(Math.round(t)), 1000);
setTimeout(stop, 3500);                     // 约 3.5 秒后停止
```

::: note 用时间戳而不是计数
凡是需要「过去了多久」的逻辑，都应在回调里读取 `performance.now()` 或 `Date.now()` 并计算差值，而不是累加 `setInterval` 的次数。后台节流与页面卡顿都会让计数累积误差，而时间戳始终准确。
:::

## 预判顺序与排查手段

事件循环模型的价值在于预判。写完一段包含定时器、Promise 与渲染的代码，应当在运行前就能说出大致的执行顺序；遇到顺序不符合预期时，能用「宏任务、微任务、渲染」的分层解释找到原因，而不是靠加 `setTimeout` 碰运气。能稳定解释顺序的开发者在调试异步问题时效率明显更高，因为他们知道该在哪一层插入日志。

调试手段也应当配合这个模型。`console.log` 本身是同步的，但通过 `console.trace` 可以看到调用栈，从栈里能看出回调是由哪一段调度触发的；在 Chrome DevTools 的 Performance 面板里，微任务清空的时间被算进当前任务内，长任务被标记为超过 50ms 的红色块，这些信息可以验证前面的判断。

另外，理解事件循环的收益还体现在代码评审里：看到深层嵌套的 `setTimeout`、看到循环里未加限制的 `await`、看到没有兜底的 `then`，都能立刻联想到对应的风险。这些模式会不断出现，把风险与原因绑定在一起，就能在评审时快速识别。还有一个经常被忽视的外部因素：浏览器扩展注入的脚本、第三方埋点脚本与页面共享同一个主线程，它们制造的长任务同样会让事件循环的表现偏离预期，排查顺序问题时把「其他脚本」也纳入考虑范围，往往能省掉大量猜测。

## 浏览器与 Node 的事件循环不是同一套

浏览器端的事件循环相对简单：宏任务与微任务两层，渲染夹在两轮之间；浏览器对页面可见性、用户输入、跨文档消息等任务会做优先级处理，输入事件通常先于定时器执行以保证交互及时，这种顺序并非规范强制，依赖它写代码并不可靠。Node.js 的事件循环由 libuv 驱动，分为多个阶段（定时器、待处理回调、轮询、检查等），每个阶段结束后清空微任务，而微任务又分为 `process.nextTick` 队列与 Promise 队列，前者优先级更高。所以同样一段 `setTimeout` 与 `Promise` 混排的代码，在 Node 里输出的顺序可能与浏览器不同。JavaScript 在 Deno、Worker、Service Worker 里也有各自的调度规则，微任务语义相同，宏任务阶段的划分却不同。这些差异是服务端开发的核心话题，第 16 章会结合流与并发模型展开。

## 小结

- 调用栈是同步执行的唯一载体，耗时同步代码会阻塞渲染与交互；`await` 只让出当前函数，不会让出主线程，长任务要靠 Worker 或分片才能不卡页面。
- 浏览器事件循环的顺序是「一个宏任务、清空全部微任务、必要时渲染」，微任务永远先于下一个宏任务，`requestAnimationFrame` 位于渲染步骤之前。
- `await` 只是 `then` 的语法糖：`await value` 让出一轮微任务，`await Promise` 需要多轮，顺序断言必须用显式等待而不是猜时间。
- `then` 返回新 Promise，错误沿链冒泡直到遇到 `catch`；`all`、`allSettled`、`race`、`any` 分别在「全部成功」「全部结束」「最先结束」「最先成功」上给出结果。
- 循环内的 `await` 是串行，独立任务用 `Promise.all` 并发，但必须用手写请求池限制并发上限，`forEach` 里写 `await` 两种目的都达不成。
- `try/catch` 只能捕获被 `await` 的拒绝，未处理的拒绝交给 `unhandledrejection`，空 `catch` 吞错比崩溃更难排查。
- 取消与超时统一用 `AbortController` 与 `AbortSignal.any`，竞态问题用「取消旧请求加序号比对」保证最后一次生效。
- `setTimeout` 的延迟只是下限，嵌套与后台节流都会让它失真；`setInterval` 会漂移，稳定节奏应改用递归 `setTimeout` 配合真实时间计算。

