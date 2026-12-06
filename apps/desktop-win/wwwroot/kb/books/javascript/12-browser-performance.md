页面滚动时偶尔卡一下，点击按钮后要等半秒才出现反馈，首屏图片总是在文字之后才慢慢出现。这些体感的来源并不同：前者多半是主线程被长任务占住，后者可能是布局与绘制被反复触发，图片晚到则涉及加载优先级与缓存。性能优化的难点不在于技巧的数量，而在于把「用户感受到的慢」映射到渲染管线的具体环节上。

这条映射之所以难，是因为同一段代码在不同设备、不同网络、不同并发负载下的表现差异巨大。开发机上流畅的动画，到了中低端手机上可能每帧都超出预算；本地接口几十毫秒的响应，到了弱网环境会变成几秒。所以性能问题的第一手材料必须是现场数据，而不是开发者的体感。很多团队把优化做成「上线的最后一步」，后果是基线从未建立，改完之后也无法判断是变快了还是变慢了。

浏览器里有一句经验说法：一帧的预算大约是 16 毫秒，留给脚本执行的实际时间往往不到 10 毫秒。超过这个预算，下一帧就来不及提交，用户看到的是一次卡顿。所有「让主线程更闲」的手段，本质上都是在把每个任务压缩到预算之内，或者把任务移出主线程。这个数字也解释了为什么 50 毫秒被定义为长任务的门槛：它已经足以让用户感觉到输入延迟。

一帧内留给脚本的时间只是预算的一部分，样式计算、布局与绘制都要从中分走份额。因此「脚本只用了 8 毫秒」并不代表不会掉帧：若布局本身需要 20 毫秒，这一帧仍然会超时。评估时应当把脚本与渲染两部分的耗时相加，再与预算比较，而不是只看 JS 的执行时间。

还有一个常被忽略的视角：性能问题往往来自「首屏之后」。首屏加载最慢的那一次，用户多少有心理准备；真正让人烦躁的是点击筛选条件后列表要等两秒、切换标签页时白屏一下、输入框里打字却要延迟出现。这类问题的根因通常在「一次交互触发了整页重渲染」，而不是单个 API 用得不好。所以优化清单应当覆盖「首屏、交互、持续滚动」三类场景，而不是只盯加载阶段。

更麻烦的是，性能问题有「掩盖效应」：主线程被长任务占住时，其他问题会被一起放大，看起来处处都慢；而一旦把最长的那个任务拆掉，许多次级问题会同时消失。因此定位的第一步不是逐项排查，而是找到「最贵的那一处」，这也正是 Performance 面板存在的意义。

下面沿浏览器的渲染管线走一遍，从 HTML 到合成，逐环节说明它会做什么、什么时候会被迫重做，再用 Core Web Vitals 把这些环节量化，最后落到资源加载、Worker、虚拟列表与内存排查这些可操作的层面。

## 关键渲染路径：从字节到像素

浏览器把一段 HTML 变成屏幕上的像素，需要经过一条确定的流水线：

| 阶段 | 做什么 | 对应产物 | 主要开销来源 |
| --- | --- | --- | --- |
| 解析 | 流式解析 HTML，构建 DOM | DOM 树 | 阻塞解析的脚本、过大 DOM |
| 样式 | 解析 CSS，构建样式规则 | CSSOM | 大而深的 CSS、低效选择器 |
| 布局 | 计算每个盒子的位置与尺寸 | Render 树与几何信息 | 布局范围扩大、强制同步布局 |
| 绘制 | 生成绘制指令与图层 | 绘制记录、图层 | 大面积重绘、复杂阴影与滤镜 |
| 合成 | 把图层交给合成器，按帧组装 | 帧 | 图层过多、合成层内存 |

这条流水线的两个关键性质决定了优化的方向：一是**依赖关系严格**，任何阶段的输入变化都会让它之后的阶段重做；二是**并非每帧都全量执行**。如果一次修改只影响合成阶段的输入（例如只改 `transform`），浏览器可以跳过布局与绘制，直接把新图层交给合成器。绝大部分「动画优化」技巧，本质上都是在争取「只走合成」这条路。

```html title="index.html"
<!doctype html>
<html lang="zh-CN">
  <head>
    <meta charset="utf-8" />
    <title>关键渲染路径</title>
    <!-- CSS 会阻塞渲染：先拿到它，才能绘制首屏 -->
    <link rel="stylesheet" href="/style.css" />
    <!-- 脚本默认阻塞解析：加上 defer 让它不挡 HTML 解析 -->
    <script defer src="/app.js"></script>
  </head>
  <body>
    <h1>首屏内容</h1>
    <img src="/hero.avif" width="1200" height="600" alt="" />
  </body>
</html>
```

`<script>` 默认是同步执行的：浏览器遇到它必须停下解析、下载并执行完，才继续构建 DOM。`defer` 让脚本在解析完成后、`DOMContentLoaded` 之前按顺序执行；`async` 则下载完立即执行，与解析顺序无关。首屏关键路径上，脚本阻塞得越久，首次绘制就越晚。

DOM 的规模同样影响整条流水线。节点越多，样式匹配、布局树构建与绘制指令生成的成本越高；嵌套越深，布局的计算量越大。上万节点的长列表会让每次布局都明显变慢，这也是虚拟列表存在的原因。评价 DOM 规模不必追求某个数字，关键看交互时 `Recalculate Style` 与 `Layout` 的耗时占比是否随内容增长而线性上升。

样式改动的影响面也有规律：修改根节点的字号会导致整棵树重新计算样式，修改一个叶子的颜色通常只影响局部。排查「改一处、卡全局」的问题时，先在 Performance 面板里看 `Recalculate Style` 覆盖的节点数量，再决定是否把大范围的样式变更收敛到更小的容器上。

## 重排与重绘：哪些修改会触发全链路

修改 CSS 属性，触发的范围并不相同。可以按「是否改变几何」与「是否改变外观」分三类：

| 修改类型 | 触发链路 | 典型属性 |
| --- | --- | --- |
| 重排类 | 重排+重绘 | `width`、`height`、`margin`、`padding`、`top`、`font-size`、`display` |
| 外观变化 | 绘制、合成 | `color`、`background`、`border-radius`、`box-shadow`、`visibility` |
| 合成变化 | 仅合成 | `transform`、`opacity`、`filter`（部分情况） |

重排（layout）之所以昂贵，是因为布局具有「传染性」：改动一个元素可能让它后面的兄弟元素、父容器甚至整页重新计算。重绘（paint）只重画受影响区域，但在大面积渐变、阴影、毛玻璃效果下同样不便宜。

`transform` 与 `opacity` 能走合成层，是因为它们的作用可以被表达为一个变换矩阵或透明度，合成器线程持有图层纹理，可以直接在 GPU 上完成，主线程即使正忙，动画也不会卡住。这也是「用 `transform: translate` 做位移动画、而不是改 `left/top`」的完整理由，不只是「性能更好」四个字。

图层不是越多越好。每个图层都是一份独立的纹理，占用显存，合成时也要逐层上传与混合。浏览器会按 `will-change`、`transform`、`opacity` 动画、`position: fixed`、`filter` 等条件自动创建图层，开发者只需要在必要时「临时提示」。另一个常见现象是「层爆炸」：一个列表里每个项都加了 `will-change: transform`，滚动时显存瞬间飙升，表现反而是卡顿与崩溃。

合成的另一项收益是「滚动与惯性滚动不依赖主线程」。页面滚动本身由合成器推进，只要没有监听 `scroll` 并在回调里修改布局，滚动可以在主线程繁忙时继续流畅进行。反过来，一旦 `scroll` 监听里读写 DOM，滚动就会退化成「跟主线程走」，卡顿立刻显现。

合成层还带来了「异步滚动」：用户滚动时合成器可以先按旧内容平移画面，等主线程空闲时再补齐新区域的内容，这在首屏之后的快速滑动中尤其明显。代价是主线程跟不上时，用户会看到短暂空白或旧内容残留，因此滚动驱动的固定顶栏、吸顶元素应尽量用 `position: sticky` 这类合成友好方案，而不是每帧用脚本修改位置。

```css title="animation.css"
.panel {
  /* 交给合成器：不触发布局与绘制 */
  transform: translate3d(0, 0, 0);
  transition: transform 200ms ease, opacity 200ms ease;
}

.panel.is-open {
  transform: translate3d(0, 0, 0) scale(1);
  opacity: 1;
}

/* 避免的同时：left 会触发重排 */
.legacy-panel {
  position: absolute;
  left: 0;
  transition: left 200ms ease;
}
```

除了属性选择，还有一个常被忽视的手段是 `contain`。给容器声明 `contain: layout` 或 `contain: paint`，等于告诉浏览器「这个容器的内部布局与外部无关」，局部变化就只需要在容器内重排与重绘。列表、卡片、图表这类独立区块加上 `contain` 之后，滚动时的重绘范围会明显收窄；若更激进地使用 `content-visibility: auto`，屏幕外的内容连渲染都会被跳过。风险在于这些属性会改变布局的边界条件，使用前要确认容器内部的定位与溢出行为没有被依赖。

::: warn will-change 不是越多越好
`will-change: transform` 会提前提示浏览器创建图层，看似能让动画更顺滑，但每个图层都占用显存与 GPU 时间。大量元素常驻 `will-change`，在移动端会明显增加内存压力，反而造成掉帧与崩溃。正确用法是「即将动画时加上，动画结束后移除」，或者只在少数关键元素上使用。
:::

## 强制同步布局：读写交替的代价

浏览器是「惰性布局」的：写操作只标记脏标记，等真正需要读取布局信息或到达渲染帧时才统一计算。这个设计让连续的写操作可以批量合并，代价是**一旦读取布局信息，浏览器就必须立刻把脏标记处理完**再返回准确结果。如果代码在循环里「写、读、写、读」，每一轮都会触发一次完整的同步布局，这就是 layout thrashing。

```js title="layout-thrashing.js"
const items = document.querySelectorAll('.item');

// 反例：每轮都先写宽度、再读高度，读操作强制同步布局
items.forEach((el) => {
  el.style.width = el.parentElement.clientWidth / 3 + 'px';
  console.log(el.offsetHeight);      // 每次读取都触发一次布局
});

// 正例：先集中读，再集中写
const widths = Array.from(items, (el) => el.parentElement.clientWidth / 3);
items.forEach((el, i) => {
  el.style.width = widths[i] + 'px';
});
```

识别方式很简单：在 DevTools 的 Performance 录制里搜索 `Recalculate Style` 与 `Layout` 的次数，若在动画或滚动中频繁出现，且多个 `Layout` 之间夹着脚本，基本可以确定是读写交替。另一个高频来源是在 `requestAnimationFrame` 回调里修改样式后又立即读取尺寸，正确做法是把「读」放在帧的早期或 `MutationObserver` 回调里，把「写」集中到最后一处。

在 Performance 面板里定位时，可以按任务聚合、按类型过滤，把「脚本」与「渲染」的耗时分开看。若一次任务里出现了 `Layout` 且它的上方直接挂着某个脚本函数，调用栈会告诉你是哪一行触发了它；Chrome 还会在帧视图里给超预算的帧标红。比起逐行读代码去猜哪里写了布局读取，这个证据链要可靠得多。

::: key 一个判断口诀
凡是名称里带 `offset`、`client`、`scroll` 的读取，以及 `getBoundingClientRect`、`getComputedStyle`，都会强制布局计算。把它们从循环里拿出来，或改用不依赖布局的方式（`transform`、`IntersectionObserver`），就能避开大部分 thrashing。
:::

滚动监听是最容易触发 thrashing 的场景：用户滚动时浏览器已经在准备下一帧的布局，若脚本在 `scroll` 回调里读取位置并立刻修改样式，等于在每帧布局完成前又插了一次布局。稳妥的做法是回调里只记下 `scrollTop`，在 `requestAnimationFrame` 中统一计算并写入样式；如果只是判断「元素是否进入视口」，直接交给 `IntersectionObserver`，连读取都不需要。

## Core Web Vitals：把体感变成数字

Core Web Vitals 用三个指标概括用户对加载、交互与视觉稳定性的感受。它们的取值口径会随版本调整，使用时以官方文档为准，重点是理解含义与常见手段：

| 指标 | 衡量什么 | 常见问题 | 优化手段 |
| --- | --- | --- | --- |
| LCP | 最大内容绘制时间 | 首图过大、字体慢 | 预加载、压缩、SSR |
| INP | 用户交互到页面响应的延迟 | 长任务占满主线程 | 拆分长任务、让出主线程、Worker |
| CLS | 布局偏移累计 | 图片无尺寸、插入广告 | 预留尺寸、占位骨架 |

三个指标对应的优化各有侧重。LCP 的关键在于「让关键资源更早到达」：首图用 `<img>` 而不是 CSS 背景图，交给预扫描器优先发现；服务端渲染首屏 HTML 减少客户端等待；字体用 `size-adjust` 或系统字体栈避免换字导致的重绘。INP 的关键在于「不要一次占住主线程超过 50ms」：把长任务切片，用 `scheduler.yield()` 或 `setTimeout` 让出，输入处理只做必要工作，把重计算移入 Worker。CLS 的关键在于「预留空间」：所有 `<img>` 与 `<iframe>` 都写 `width` 与 `height`，动态插入内容用 `min-height` 占位，字体加载期间用 `font-display: swap` 配合尺寸匹配。

以 INP 为例，一次交互的耗时由三段组成：输入事件从产生到回调开始执行的排队时间、回调本身的处理时间、以及处理完成后到下一次渲染呈现的延迟。长任务只会拉长第一段与第三段，而糟糕的手写逻辑则同时拉长三段。优化的优先级由此确定：先拆长任务，再减少回调里的同步工作，最后才是把渲染的提交时间提前。三者顺序颠倒，往往改完看不出效果。

度量之外还需要关注预算的分配。一次页面加载里，网络、解析、执行、渲染各自都要花时间，把其中一项压到极致、其余不变，整体提升往往有限。合理的做法是先给每一段设定心理预算（例如首屏资源到达不超过 1 秒、脚本执行不超过 300 毫秒），逐项对照，哪一段超得最多就先改哪一段。

还要区分「交互是否可感知」。指标统计只采纳有用户输入的交互，程序触发的变更不计入 INP，但同样会影响页面流畅度。一个由定时器触发的重渲染如果耗时过长，用户会在下一次交互时感受到排队，指标最终仍会把它算进去。因此优化不能只盯着「被统计到的那几次交互」。

对 LCP 来说，还要区分元素类型：文本型 LCP 取决于字体与首次绘制阻塞，图片型 LCP 取决于资源到达与解码时间，视频型则取决于封面帧。排查时先用 Lighthouse 的「LCP 元素」定位具体是哪一个，再针对性地预加载或调整渲染策略。

衡量指标时要明确数据来源。实验室数据用于验证「修改是否起作用」，真实用户数据用于验证「是否值得修改」。两者缺一不可：只做实验室数据，可能优化了开发机的代表性样本；只看字段数据，又无法知道具体改哪一行代码。

采集端还要防两类干扰：一是采样率，上报量过大时按比例采样是必要的，但要保证每次会话完整上报，否则第 75 百分位会被截断失真；二是异常值，弱网与低端机会制造极长的耗时，直接取平均会把噪声当成趋势，所以业界统一用百分位而不是平均值来评估。

```js title="cls-layout.js"
// 图片必须声明宽高比，否则加载完成后会撑开布局
const img = new Image();
img.src = '/card.avif';
img.width = 640;
img.height = 360;
img.alt = '卡片封面';

// 动态插入的内容先占位，再填充
const container = document.createElement('div');
container.style.minHeight = '120px';
container.textContent = '加载中…';

// 字体加载完成后只影响文本，不推动整体布局
document.fonts.ready.then(() => {
  console.log('字体可用', document.fonts.size);
});
```

::: warn 指标要在真实用户侧采集
实验室数据（Lighthouse、Performance 面板）能发现问题，但不能代表真实分布。Core Web Vitals 的评估基于真实用户的第 75 百分位数据，因此采集时要用 `PerformanceObserver` 上报字段数据，并按用户分桶，而不是只盯着本地机器的漂亮分数。
:::

## 用观察器与标记度量

`PerformanceObserver` 可以在指标产生时被动接收，不需要轮询。配合 `performance.mark` 与 `performance.measure`，可以在自己的代码里标记关键阶段，把「业务意义上的一段耗时」与浏览器的原生条目放在同一条时间线上。

```js title="perf-observer.js"
// 采集 LCP：注意只在页面不可见后取最终值
let lcp = 0;
new PerformanceObserver((list) => {
  const entries = list.getEntries();
  lcp = entries[entries.length - 1].startTime;
}).observe({ type: 'largest-contentful-paint', buffered: true });

// 采集布局偏移：累加每次偏移
let cls = 0;
new PerformanceObserver((list) => {
  for (const entry of list.getEntries()) {
    if (!entry.hadRecentInput) cls += entry.value;
  }
}).observe({ type: 'layout-shift', buffered: true });

// 采集长任务：超过 50ms 视为阻塞主线程
new PerformanceObserver((list) => {
  for (const t of list.getEntries()) {
    console.warn('长任务', Math.round(t.duration), t.name);
  }
}).observe({ type: 'longtask' });

// 自定义标记：把业务阶段放进性能时间线
performance.mark('render-start');
requestAnimationFrame(() => {
  performance.mark('render-end');
  const m = performance.measure('列表首帧', 'render-start', 'render-end');
  console.log('首帧耗时', m.duration, 'LCP', lcp, 'CLS', cls);
});
```

INP 的采集更复杂：它由交互延迟、处理时长、呈现延迟三者组成，浏览器会为每个交互产生 `event` 与 `first-input` 条目。实践中通常只采集最差的那几次交互，并在上报里带上交互目标与脚本位置，否则拿到一个数字也无法定位问题。

## 资源加载：优先级才是一切

浏览器加载资源不是「照顺序来」，而是按优先级调度。几个声明式提示能显著影响优先级：

| 手段 | 作用 | 使用场景 |
| --- | --- | --- |
| `rel="preload"` | 提前以高优先级下载 | 首屏图片、关键字体、关键脚本 |
| `rel="prefetch"` | 空闲时低优先级预取 | 下一页可能用到的资源 |
| `rel="preconnect"` | 提前建立连接 | 第三方域名、CDN |
| `fetchpriority="high"` | 提升单个资源优先级 | 首屏大图、LCP 元素 |
| `loading="lazy"` | 视口附近才加载 | 首屏之外的图片与 iframe |

```html title="resource-hints.html"
<link rel="preconnect" href="https://cdn.example.com" crossorigin />
<link rel="preload" as="image" href="/hero.avif"
      fetchpriority="high" />
<link rel="prefetch" href="/next-page.js" as="script" />

<!-- 首屏图片：不要懒加载，反而要提优先级 -->
<img src="/hero.avif" width="1200" height="630"
     fetchpriority="high" alt="首屏主图" />

<!-- 首屏之外：懒加载 + 明确尺寸 -->
<img src="/card-1.avif" width="320" height="200"
     loading="lazy" decoding="async" alt="卡片一" />
```

::: danger 这些误区很常见
把首屏图片写成 `loading="lazy"`，会延迟 LCP；`preload` 了用不上的资源，会抢走带宽并触发「未使用预加载」警告；对每个第三方域名都 `preconnect`，连接数反而拖慢；`prefetch` 了体积巨大的整页包，会让用户在切页前就耗尽流量。提示是给浏览器的建议，滥用会变成干扰。
:::

### HTTP 缓存与压缩

缓存策略决定了「第二次访问还要不要下载」。区分两类资源最简单：带内容哈希的静态资源可以长期强缓存，HTML 入口则必须每次校验，否则用户永远看不到新版本。

```text title="cache-control 示例"
# 带哈希的静态资源：一年强缓存，内容变了文件名就变
Cache-Control: public, max-age=31536000, immutable

# HTML：每次请求都重新校验
Cache-Control: no-cache
ETag: "a1b2c3"

# 接口数据：短缓存 + 后台刷新
Cache-Control: private, max-age=60, stale-while-revalidate=300
```

`ETag` 与 `Last-Modified` 配合 304 响应，能在内容未变时省掉响应体；`immutable` 告诉浏览器在有效期内连校验都不要做。压缩层面，文本资源优先使用 Brotli，图片则要按场景选择格式：

| 图片格式 | 特点 | 适用场景 |
| --- | --- | --- |
| WebP | 兼容性好，压缩率优于 JPEG | 通用照片与插画 |
| AVIF | 压缩率最高，编码较慢 | 高质量大图、首屏主图 |
| SVG | 矢量、体积极小 | 图标、简单插画 |
| PNG | 无损、体积大 | 需要透明与锐利边缘的场景 |

图片优化的收益通常最大，但要点不只是换格式：**按实际展示尺寸出图**才是第一原则。一张 4000px 宽的图放进 400px 的卡片，再多压缩也浪费；用 `srcset` 加 `sizes` 让浏览器按视口选择合适尺寸，配合 CDN 的按需裁剪，效果远好于盲目压缩。

字体是另一个容易被低估的体积来源。中文字体动辄几 MB，直接加载会让首屏文本长时间不可见。可行的办法是子集化：按页面实际用到的字符裁剪字体，或对常用字符做首屏子集、其余字符延迟加载；同时用 `font-display: swap` 保证文本先以回退字体呈现，再用尺寸匹配的回退字体减少换字时的位移。图标则优先使用 SVG，避免为几十个图标加载一套整套图标字体。

图像之外的资源同样存在「该不该现在加载」的问题。第三方脚本是最难控制的一类：统计、客服、广告往往体积不小且无法修改，最佳策略是延迟到首屏渲染完成后再注入，或用 `async` 加 `defer` 保证它们不阻塞关键路径；能托管到自有域名或使用 `preconnect` 降低连接成本的地方就降低连接成本。任何第三方脚本都要评估「不为它付出首屏代价」是否可行。

```html title="responsive-image.html"
<!-- 浏览器按视口宽度与 DPR 选择最合适的文件 -->
<img
  src="/img/hero-800.avif"
  srcset="/img/hero-400.avif 400w, /img/hero-800.avif 800w,
          /img/hero-1600.avif 1600w"
  sizes="(max-width: 600px) 100vw, 50vw"
  width="1600" height="800" alt="产品主图"
  fetchpriority="high" />
```

`srcset` 的 `w` 描述符与 `sizes` 配合，浏览器自己完成选择，不需要脚本。`sizes` 写错会直接导致选错文件，表现为移动端加载了超大图或桌面端图片发虚，是图片优化里最常见也最容易忽略的错误。

缓存策略还与「用户如何拿到新版本」直接相关。强缓存很长的资源必须靠文件名里的内容哈希来失效，而 HTML 入口不能强缓存，否则新版本永远发布不出去。用 Service Worker 做离线缓存时，同样要设计版本切换：新的缓存名生效后，旧缓存要主动清理，并配合「更新后提示用户刷新」的交互，避免用户长期停留在旧版本。

一条实用的自检清单：打开 DevTools 的 Network 面板，勾选 Disable cache 前后各刷新一次，对比传输字节与请求数的差异；再切到「Slow 3G」与「低端设备」节流，观察首屏需要多久才能出现可交互的按钮。这两个视角能快速暴露「本地很快、线上很慢」的典型问题，比只看 Lighthouse 分数更接近真实体验。

## requestAnimationFrame 与 requestIdleCallback

动画的标准做法是在 `requestAnimationFrame` 回调里更新属性，用 `performance.now()` 计算进度，而不是累加固定值。这样即使掉帧，动画的总时长也不会漂移，位置始终由时间决定。

之所以强调「由时间决定位置」，是因为连续动画的每一帧间隔并不相等：设备刷新率可能是 60Hz、120Hz 甚至 90Hz，后台标签页会让帧率降下来，主线程的波动也会让两帧之间相差十几毫秒。用「每帧固定增加 2px」的写法，在不同设备上速度完全不同；用时间比例插值，则能保持一致的观感。

用 `requestAnimationFrame` 做动画还有一个好处：页面切到后台时回调会暂停，不需要额外处理「后台继续跑动画」的问题；用户开启「减少动态效果」偏好时，也可以通过 `matchMedia('(prefers-reduced-motion: reduce)')` 判断后直接跳到结束状态，这也是无障碍要求的一部分。

`requestAnimationFrame` 回调的执行时机在样式计算之前，因此可以在回调里读取布局、之后写入样式，但同一帧内的读取与写入依然要分开：先读完所有需要的信息，再统一写入，避免在同一回调里交替读写造成强制布局。

```js title="raf-animation.js"
function animateTo(el, toX, duration = 300) {
  const start = performance.now();
  const from = 0;
  let raf = 0;

  function step(now) {
    const p = Math.min(1, (now - start) / duration);
    const eased = 1 - Math.pow(1 - p, 3); // easeOutCubic
    const x = from + (toX - from) * eased;
    el.style.transform = `translate3d(${x}px, 0, 0)`;
    if (p < 1) raf = requestAnimationFrame(step);
  }

  raf = requestAnimationFrame(step);
  return () => cancelAnimationFrame(raf);   // 返回取消函数便于清理
}

const box = document.createElement('div');
const stop = animateTo(box, 240, 500);
setTimeout(stop, 800);
```

`requestIdleCallback` 则用于「不着急、但要做」的低优先级工作：把统计上报、预计算、清理缓存这类任务放进空闲时间，一帧有剩余预算时才执行。它的回调会收到 `timeRemaining()`，据此决定这一轮做多少工作，做不完就再排一次。兼容性上，Safari 支持较晚，生产代码应当做特性检测并回退到 `setTimeout`。

两者并不是替代关系。动画与任何「必须在这一帧看到结果」的更新用 `requestAnimationFrame`，因为延迟一帧就是一次肉眼可见的卡顿；日志上报、缓存预热、离线数据的增量同步这类「晚一点没关系」的工作用 `requestIdleCallback`，因为它会让出主线程，即使页面正忙也不会抢占。把低优先级工作放进 rAF，会在每一帧与动画争夺预算；把动画放进 idle，就会出现「没有空闲就不动」的怪现象。

```js title="idle-tasks.js"
const tasks = Array.from({ length: 20 }, (_, i) => () => i);
let index = 0;

// 环境支持时用空闲回调，否则回退到定时器
const schedule = typeof requestIdleCallback === 'function'
  ? requestIdleCallback
  : (fn) => setTimeout(() => fn({ timeRemaining: () => 8 }), 16);

function runIdle(deadline) {
  while (index < tasks.length && deadline.timeRemaining() > 2) {
    tasks[index++]();
  }
  if (index < tasks.length) schedule(runIdle);
  else console.log('空闲任务全部完成', index);
}

schedule(runIdle);
```

## Web Worker：把计算搬出主线程

主线程要负责渲染、输入响应与脚本执行，任何超过 50ms 的计算都会表现为「点击没反应」。Web Worker 在独立线程里运行脚本，与主线程通过消息通信，是卸载计算最直接的手段。

```js title="worker-main.js"
const worker = new Worker('/worker.js', { type: 'module' });

worker.addEventListener('message', (e) => {
  const { id, result } = e.data;
  console.log('收到结果', id, result.length);
});

worker.addEventListener('error', (e) => {
  console.error('Worker 出错', e.message);
});

// 传一个可转移对象：所有权转移，不复制
const buffer = new Float64Array(1 << 20);
worker.postMessage({ id: 1, buffer: buffer.buffer }, [buffer.buffer]);
console.log('转移后主线程长度', buffer.byteLength); // 0
```

```js title="worker.js"
// Worker 内没有 window 与 document，但可以做计算与调用 fetch
self.addEventListener('message', (e) => {
  const { id, buffer } = e.data;
  const arr = new Float64Array(buffer);
  const total = arr.reduce((sum, v) => sum + v, 0);
  self.postMessage({ id, result: `总和 ${total}` });
});

setTimeout(() => {
  const buf = new Float64Array(4).fill(2);
  self.postMessage({ id: 0, buffer: buf.buffer }, [buf.buffer]);
}, 0);
```

几条必须知道的限制：Worker 里不能直接操作 DOM；`postMessage` 默认使用结构化克隆，复制成本随数据量增长，大数组应使用可转移对象（`transfer`）把所有权交出去；`SharedArrayBuffer` 可以让双方共享内存，但需要跨源隔离响应头（`COOP` 与 `COEP`），并且必须自行处理竞态。

适合：大型 JSON 解析、图像像素处理、加解密、复杂排序与统计、语法高亮。不适合：需要频繁访问 DOM 的操作、数据量很小但调用极频繁的任务（通信开销会盖过计算本身）。判断标准是「单次计算是否超过 5ms」与「数据是否适合转移」。

工程上有两个细节会决定 Worker 是否真的有用。第一是通信频率：每帧给 Worker 发一次几十 KB 的结构化对象，克隆成本可能超过计算收益，应当改为批量发送、或在 Worker 内维护累积状态。第二是 Worker 的创建成本：每个 Worker 都会占用一个线程与内存，列表里每行都创建一个 Worker 很快就会耗尽资源，正确做法是建一个固定数量的线程池，由主线程分发任务。

对于内联代码或动态生成的脚本，可以用 `Blob` 加 `URL.createObjectURL` 创建 Worker，省去额外的网络请求：

```js title="inline-worker.js"
const source = `
  self.onmessage = (e) => {
    let sum = 0;
    for (let i = 0; i < e.data; i++) sum += i;
    self.postMessage(sum);
  };
`;
const url = URL.createObjectURL(
  new Blob([source], { type: 'text/javascript' }),
);
const worker = new Worker(url);
worker.onmessage = (e) => {
  console.log('求和结果', e.data);
  worker.terminate();                 // 用完即终止，释放线程
  URL.revokeObjectURL(url);           // 对象 URL 也要释放
};
worker.postMessage(100000);
```

`terminate()` 会立刻中断 Worker 的当前任务，适合「结果不再需要」的场景；若需要优雅收尾，则通过 `postMessage` 发送一条取消指令，让 Worker 自己退出循环。两种方式对应不同的语义，选择前先确认取消是否要求清理中间状态。

线程池的组织方式与第 09 章的请求池同构：创建固定数量 Worker，用队列分发任务，任务完成后再取下一个。区别在于 Worker 的生命周期更长，需要处理「某个任务意外抛错导致 Worker 无法继续」的情况，做法是监听 `error` 事件后 `terminate()` 并补充一个新 Worker，同时把该任务标记为失败，避免队列永久卡住。

## 虚拟列表与批量 DOM

一次渲染一万条数据，瓶颈通常不在 JavaScript，而在 DOM 节点数量与随之而来的样式计算。虚拟列表只渲染可见区域加上少量缓冲，用「占位高度」维持滚动条长度。

```js title="virtual-list.js"
function createVirtualList({ container, itemHeight, total, render }) {
  container.style.overflowY = 'auto';
  container.style.position = 'relative';

  const spacer = document.createElement('div');
  spacer.style.height = total * itemHeight + 'px';
  container.appendChild(spacer);

  const content = document.createElement('div');
  content.style.position = 'absolute';
  content.style.top = '0';
  content.style.left = '0';
  content.style.right = '0';
  container.appendChild(content);

  let lastStart = -1;
  const paint = () => {
    const { scrollTop, clientHeight } = container;
    const start = Math.max(0, Math.floor(scrollTop / itemHeight) - 3);
    const end = Math.min(
      total,
      start + Math.ceil(clientHeight / itemHeight) + 6,
    );
    if (start === lastStart) return;
    lastStart = start;
    const frag = document.createDocumentFragment();
    for (let i = start; i < end; i++) {
      const row = document.createElement('div');
      row.style.position = 'absolute';
      row.style.height = itemHeight + 'px';
      row.style.top = i * itemHeight + 'px';
      row.textContent = render(i);
      frag.appendChild(row);
    }
    content.replaceChildren(frag);        // 一次性替换，避免逐条重排
  };

  container.addEventListener('scroll', paint, { passive: true });
  paint();
}

const container = document.createElement('div');
container.style.height = '400px';
createVirtualList({
  container,
  itemHeight: 36,
  total: 10000,
  render: (i) => `第 ${i + 1} 行`,
});
console.log(container.children.length);
```

`DocumentFragment` 与 `replaceChildren` 的价值在于「只产生一次 DOM 变更」：先离线构建，再一次性插入，避免每插入一个节点都触发一次样式与布局计算。分页渲染是同一思路的另一种形态：先渲染首屏，用户滚动到边界再追加下一批，并配合 `IntersectionObserver` 触发加载。

虚拟列表的难点在高度不固定的场景。等高的行可以用「序号乘行高」直接算出位置，一旦某一行高度不同，就必须维护累积高度表，并在行内图片加载完成、文本换行变化时重新测量。此时滚动位置的稳定性变得重要：重新测量后若总高度变化，浏览器会按比例调整滚动偏移，表现为「滚动条跳动」。稳妥的解法是给行预留最小高度，或使用 `content-visibility: auto` 让浏览器跳过屏幕外内容的渲染，而不必自己管理测量。

分页与虚拟列表的取舍取决于数据是否需要保持完整。需要「搜索高亮并保留全部命中」的场景，虚拟列表更合适；只是「滚动加载更多」的场景，分页加 `IntersectionObserver` 实现简单、对 SEO 也更友好。

批量 DOM 还有一层容易忽略的成本：每次插入节点都可能触发样式与布局计算，而节点的 `innerHTML` 重新解析同样昂贵。对于需要反复更新的区域，优先复用现有节点、只改文本与属性，而不是整体重建；必须重建时，先离线构建 fragment，再一次性替换，并确保替换时没有正在进行的过渡动画，否则动画会因节点消失而中断。

## 内存泄漏排查

性能问题有时并非计算太多，而是内存控制不住。排查手法按顺序使用：先用 Performance 面板录制一段时间，观察 JS 堆曲线是否持续上升；再用堆快照对比，找出「本该被回收」却没有消失的对象。

```js title="memory-probe.js"
// performance.memory 只在 Chromium 系浏览器中可用，且精度受限
const mem = performance.memory;
if (mem) console.log('已用堆', Math.round(mem.usedJSHeapSize / 1e6), 'MB');

// 主动触发一次 GC 后再快照，才能看到真实的可回收量
function snapshotAfterGC() {
  if (typeof gc !== 'function') {
    console.info('需要 --expose-gc 或 GC 按钮');
    return;
  }
  gc();
  return performance.memory?.usedJSHeapSize;
}

setTimeout(() => console.log(snapshotAfterGC()), 100);
```

堆快照的读法：对比两次快照的「对象数」与「浅层大小」差值，按构造函数排序，重点看 `Detached HTMLElement`、不断增长的数组、意外保留的 `DOMNode`。展开某个可疑对象，沿着 retainers 路径向上追溯到根，就能找到「谁在抓着它不放」。第 10 章列出的五类泄漏场景在快照里都有对应特征，这张表可以直接对照。

一套可复用的排查流程大致是这样：先打开 Performance 面板录制「进入页面、操作三次、离开页面」，看内存曲线是否在每次操作后阶梯式上升；再在操作前后各拍一张堆快照，切到比较视图，按「分配数」排序；对可疑构造函数展开，看它的 retained size 与 retainers，如果根路径经过某个事件监听、定时器或数组，就找到了源头。许多泄漏会在修复后立刻表现为「稳定平台」而非「持续上升」，这就是可验证的证据。

另一个容易忽略的排查面是「堆外的内存」。WebGL 纹理、`ArrayBuffer`、Blob 与 DOM 节点本身并不总在 JS 堆里统计，仅在快照中观察 JS 对象可能看不到增长，却仍会出现卡顿甚至崩溃。这时要结合浏览器的内存面板与任务管理器观察整体占用，并主动检查资源的显式释放：`ImageBitmap.close()`、`revokeObjectURL`、`terminate()` 都应当在用完后立即调用。

::: danger 性能优化的顺序
先测量，再改代码。靠直觉优化最常见的结果是「把 CPU 时间换成了内存泄漏」。正确的顺序是：用 Performance 面板找到最长的任务与最频繁的布局，用字段数据确认这是真实用户的问题，再做单点修改，最后用同样的方法复测。没有测量基线的「优化」无法证明有效，也无法防止回退。
:::

## 小结

- 关键渲染路径是「解析、样式、布局→绘制→合成」的流水线，任何阶段的输入变化都会让它之后的阶段重做，优化就是争取让改动只走合成。
- 重排会被传染、重绘有面积成本，`transform` 与 `opacity` 能交给合成器；`will-change` 应临时使用而非常驻，否则换来显存压力。
- 名称带 `offset`、`client`、`scroll` 的读取与 `getBoundingClientRect` 都会强制同步布局，循环里必须把读写分离、集中批量执行。
- LCP 靠关键资源更早到达，INP 靠不占住主线程，CLS 靠预留尺寸与稳定的字体加载，三者都要用真实用户的字段数据评估。
- `PerformanceObserver` 与 `performance.mark/measure` 是量化手段，自行采集时要区分实验室环境与真实分布，长任务与布局偏移都要单独立项。
- 资源提示要有节制：首屏图不要懒加载、关键资源才 preload、第三方域名才 preconnect；缓存按「带哈希的静态资源」与「HTML 入口」分别设置。
- `requestAnimationFrame` 负责动画与帧内读写，`requestIdleCallback` 负责低优先级后台任务，两者都不能用来保证某段代码按时执行。
- 计算密集任务交给 Web Worker 并优先使用可转移对象，列表用虚拟列表与分片渲染，内存问题先用 Performance 面板与堆快照定位再改代码。

