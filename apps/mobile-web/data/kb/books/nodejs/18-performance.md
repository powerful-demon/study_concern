性能优化最忌讳「凭感觉改」。正确顺序永远是：**先量，再定位，最后改**。Node.js 的性能问题有很强的规律性，按这一章的清单走，大部分问题半小时内能定位。

## 第一步：先把指标打出来

没有指标的优化是猜。至少要有这几个：

| 指标 | 看什么 | 工具 |
| --- | --- | --- |
| QPS / 吞吐 | 每秒处理多少请求 | 压测工具 |
| P95 / P99 延迟 | 慢请求有多慢 | 压测、APM、Prometheus |
| 错误率 | 5xx / 4xx 比例 | 日志、APM |
| 事件循环延迟 | **同步阻塞的直接证据** | `collectDefaultMetrics` |
| 内存 / RSS | 是否在涨 | `process.memoryUsage()` |
| CPU 使用率 | 是否打满 | 系统监控 |

**事件循环延迟**是 Node.js 特有的指标，它衡量「事件循环每轮花了多久才处理下一个任务」。超过 100ms 基本说明有同步阻塞；超过 1s 说明严重卡顿。

```js title="自测事件循环延迟"
import { monitorEventLoopDelay } from 'node:perf_hooks';

const h = monitorEventLoopDelay({ resolution: 20 });
h.enable();

setInterval(() => {
  console.log('p50(ms)=', h.percentile(50) / 1e6, 'max(ms)=', h.max / 1e6);
}, 5000);
```

## 第二步：用压测拿到基线

```bash title="常用压测命令"
# 安装 autocannon（Node 写的，轻量）
npm i -g autocannon
autocannon -c 100 -d 30 http://localhost:3000/api/items

# 或者 wrk
wrk -t4 -c100 -d30s http://localhost:3000/api/items
```

压测时同步看三样东西：CPU 使用率、内存、P99。**如果 CPU 没满但延迟很高，多半是在等 IO 或有同步阻塞；CPU 满了就要找热点函数。**

## 第三步：找热点

```bash title="CPU Profile"
node --cpu-prof --cpu-prof-dir=./profiles dist/index.js
# 压一会儿后 Ctrl+C，去 chrome://inspect 的 Profiler 面板打开 .cpuprofile
```

热点通常集中在这几类：

1. **同步计算**：`JSON.parse` 一个几十 MB 的字符串、大数组排序、正则回溯；
2. **同步 IO**：`readFileSync`、`execSync`；
3. **序列化**：每个请求都把大对象 `JSON.stringify` 一遍；
4. **N+1 查询**：每行数据再查一次库；
5. **第三方库的同步部分**：图片处理、加密、模板渲染。

## 利用多核：cluster 还是多副本

Node 单进程只用到一个核。两种扩容思路：

| 方案 | 做法 | 适合 |
| --- | --- | --- |
| 多副本 | K8s `replicas`、PM2 cluster | 云上、容器化（**首选**） |
| 单机 cluster | `cluster` 模块 / PM2 `-i max` | 一台物理机直接跑 |

容器环境用多副本，让编排层决定扩缩容；不要在容器里再开一窝进程，会让监控、内存限制、日志变得不可控。

## CPU 密集任务：搬到 worker_threads

```js title="workers/image.worker.js"
import { parentPort, workerData } from 'node:worker_threads';

// 假设这里是一个 CPU 密集的同步函数
const result = heavyTransform(workerData.input);
parentPort.postMessage(result);
```

```js title="src/services/image.js"
import { Worker } from 'node:worker_threads';

export function runHeavy(input) {
  return new Promise((resolve, reject) => {
    const worker = new Worker(new URL('../workers/image.worker.js', import.meta.url), {
      workerData: { input },
    });
    worker.once('message', resolve);
    worker.once('error', reject);
    worker.once('exit', (code) => {
      if (code !== 0) reject(new Error(`worker 退出码 ${code}`));
    });
  });
}
```

注意：worker 的创建有成本，频繁创建销毁很亏。用**工作线程池**（`piscina` 等库）复用 worker，或者干脆把这类任务拆成独立服务。

## 缓存：最便宜的优化

| 层次 | 方案 | 命中率与一致性 |
| --- | --- | --- |
| 进程内 | `Map` + TTL（单 worker 有效） | 高、但多副本不一致 |
| 共享 | Redis | 高、多副本一致 |
| HTTP | `Cache-Control`、ETag | 由客户端 / CDN 承担 |
| 数据库 | 查询缓存、物化视图 | 依赖数据库 |

```js title="带 TTL 的进程内缓存"
const cache = new Map();

export async function getCached(key, ttlMs, loader) {
  const hit = cache.get(key);
  if (hit && hit.expires > Date.now()) return hit.value;

  const value = await loader();
  cache.set(key, { value, expires: Date.now() + ttlMs });
  return value;
}
```

缓存必须考虑：键要带用户 / 租户维度（否则串数据）、过期时间加抖动（避免同时失效）、写操作要主动失效。

## 数据库：N+1 和索引

```js title="N+1 的典型形态"
// ✗ 100 个订单 → 101 次查询
for (const order of orders) {
  order.user = await userRepo.findById(order.userId);
}

// ✓ 一次批量查
const userIds = [...new Set(orders.map((o) => o.userId))];
const users = await userRepo.findByIds(userIds);
const byId = new Map(users.map((u) => [u.id, u]));
for (const order of orders) order.user = byId.get(order.userId);
```

ORM 的 `include` / `with` 本质也是批量查，但嵌套两层以上会变成多个笛卡尔积，要配合 `EXPLAIN` 看。

慢查询的排查顺序是：**看执行计划（`EXPLAIN`）→ 看有没有走索引 → 看扫描行数 → 看是否 SELECT * 取了不需要的字段**。

## V8 内存与 GC

Node 默认堆上限约 1.5–2GB（64 位），超过就 OOM。可以调：

```bash title="调整堆上限"
node --max-old-space-size=4096 dist/index.js
```

但这只是缓解。真正要看的是「为什么内存会涨」。用堆快照对比：

```text title="内存泄漏排查步骤"
1. node --inspect dist/index.js
2. chrome://inspect → Memory → Heap snapshot，抓一张
3. 压测 / 等 10 分钟，再抓一张
4. 选 Comparison，比较 retained size 的增长
5. 找到持有最多旧对象的全局变量 / 缓存 / 事件监听
```

常见的泄漏源：

- 全局 `Map` / 数组无限增长（缓存没上限、日志缓冲区）；
- 事件监听器没移除（每个请求 `emitter.on` 一次）；
- 定时器没清理；
- 闭包持有大对象；
- `Buffer` / `ArrayBuffer` 被意外长期引用。

## 优化请求链路

一个接口慢，拆开看是哪个环节：

```text title="一次请求的耗时构成"
网络
 → Node 接收
 → 中间件（鉴权、日志、限流）
 → 参数校验
 → 业务逻辑
 → 数据库 / 外部服务（通常是主要耗时）
 → 序列化响应
```

- 外部服务串行调用？改成 `Promise.all` 并发；
- 每次都查同一条字典表？加缓存；
- 返回整个对象包含大字段？只选需要的；
- 响应体太大？分页，或改用字段选择（`?fields=id,name`）。

## 小结

- 先指标、再压测、再 profile，别凭感觉；
- 事件循环延迟超过 100ms，说明有同步阻塞；
- 多核靠多副本（容器）或 cluster（单机），别在容器里开一窝进程；
- CPU 密集任务进 worker_threads，配合线程池复用；
- 缓存按进程内 → Redis → HTTP 分层，键要带用户维度；
- N+1 和缺索引是数据库最常见的两个问题；
- 内存泄漏用堆快照对比，查全局容器、监听器、定时器；
- 链路优化优先看外部调用是否可并发、数据是否可缓存、响应是否可裁剪。

下一章讲工程化与生态：CLI、日志、monorepo、发包和 Bun/Deno。
