图片是最容易拖慢页面、也最容易忽略无障碍的资源。一张 4MB 的 PNG 能让移动端首屏多等三秒；缺少 `alt` 让屏幕阅读器用户完全不知道那里有什么。这一章讲清楚图片的写法与优化。

## img 的必填项

```html title="最小的正确写法"
<img src="avatar.webp" alt="张三的头像" width="64" height="64">
```

| 属性 | 是否必填 | 作用 |
| --- | --- | --- |
| `src` | 是 | 图片地址 |
| `alt` | 是（装饰图也要写 `alt=""`） | 替代文本 |
| `width` / `height` | 强烈建议 | 预留尺寸，避免布局抖动 |
| `loading` | 建议 | `lazy` 懒加载 |
| `decoding` | 可选 | `async` / `sync` 解码策略 |
| `fetchpriority` | 可选 | 首屏大图设 `high` |

::: danger 缺 width/height 会造成 CLS
不写宽高时，图片加载完成前高度是 0，加载后突然撑开，整页内容往下跳。这在 Core Web Vitals 里记为 CLS（布局偏移）。写上宽高，再用 CSS `max-width: 100%; height: auto` 保持响应式即可。
:::

## alt 的四种写法

```html title="按种类选择"
<!-- 1. 信息图：描述图片传达的信息 -->
<img src="chart-q4.png" alt="第四季度销售额环比增长 23%">

<!-- 2. 装饰图：留空，让屏幕阅读器跳过 -->
<img src="divider.svg" alt="">

<!-- 3. 链接里唯一的图片：描述去向 -->
<a href="/profile">
  <img src="avatar.webp" alt="查看个人主页">
</a>

<!-- 4. 复杂图（图表、流程图）：给短 alt + 详细描述 -->
<figure>
  <img src="flow.png" alt="订单处理流程" aria-describedby="flow-desc">
  <figcaption id="flow-desc">
    下单后依次经过支付、库存锁定、拣货、发货四个环节。
  </figcaption>
</figure>
```

| 情况 | `alt` 怎么写 |
| --- | --- |
| 照片、插图传达信息 | 简述它表达了什么 |
| 纯装饰、分隔线 | `alt=""`（不要省掉属性） |
| 图片在链接里 | 描述点击后会到哪里或做什么 |
| 图标配合文字 | `alt=""`，文字已说明 |
| 图标单独使用 | 描述功能，如 `alt="搜索"` |

::: warn 不要写「图片」「图像」开头
`alt="图片：红色连衣裙"` 会被读成「图片：图片：红色连衣裙」。直接写内容：`alt="红色连衣裙"`。
:::

## 响应式图片

给小屏手机加载 1920px 的大图是浪费。`srcset` 让浏览器按需选择。

```html title="按宽度提供多个版本"
<img
  src="photo-800.jpg"
  srcset="photo-400.jpg 400w,
          photo-800.jpg 800w,
          photo-1600.jpg 1600w"
  sizes="(max-width: 600px) 100vw, 800px"
  width="800" height="600"
  alt="城市夜景"
  loading="lazy">
```

| 属性 | 含义 |
| --- | --- |
| `srcset="... 400w"` | 提供多个宽度版本，`w` 表示实际像素宽 |
| `srcset="... 2x"` | 提供密度版本（高清屏用） |
| `sizes` | 告诉浏览器「这个图在页面上展示多宽」 |
| `src` | 兜底版本（不支持 srcset 的浏览器） |

::: tip `sizes` 决定选哪张
浏览器用 `sizes` 算出的显示宽度乘以设备像素比，去 `srcset` 里挑最接近的一张。不写 `sizes` 时默认 `100vw`，可能反而选了过大的图。最稳的写法是让 `sizes` 与 CSS 布局一致。
:::

## picture 与艺术方向

```html title="不同屏幕显示不同裁切"
<picture>
  <!-- 竖图给窄屏 -->
  <source media="(max-width: 600px)" srcset="hero-portrait.webp">
  <!-- 现代格式优先 -->
  <source type="image/avif" srcset="hero.avif">
  <source type="image/webp" srcset="hero.webp">
  <img src="hero.jpg" alt="门店外观" width="1200" height="600">
</picture>
```

| 场景 | 用 `srcset` | 用 `picture` |
| --- | --- | --- |
| 只是尺寸不同 | ✅ | 也可以 |
| 不同屏幕要不同构图 | ❌ | ✅ |
| 想优先现代格式并降级 | 配合 `type` 也行 | ✅ 更清晰 |
| 暗色模式换图 | ❌ | ✅ |

::: note `picture` 里的 `img` 必须有
`<picture>` 里的 `<img>` 是真正被渲染的元素，没有它浏览器什么也不显示。它就是兜底，也承载 `alt` 与宽高。
:::

## 懒加载与性能

```html title="三种加载提示"
<!-- 首屏大图：优先加载 -->
<img src="hero.avif" alt="首屏主视觉"
     width="1600" height="900"
     fetchpriority="high" decoding="async">

<!-- 首屏以下的图：懒加载 -->
<img src="product.webp" alt="商品图"
     width="400" height="400" loading="lazy">

<!-- 用 JS 手动控制（需要更精细策略时） -->
<img id="late" data-src="gallery.jpg" alt="相册">
```

```js title="用 IntersectionObserver 精细控制"
const io = new IntersectionObserver((entries) => {
  for (const e of entries) {
    if (!e.isIntersecting) continue;
    const img = e.target;
    img.src = img.dataset.src;
    io.unobserve(img);
  }
});

document.querySelectorAll("[data-src]").forEach((el) => io.observe(el));
```

::: warn 首屏图片不要 lazy
`loading="lazy"` 会让首屏主视觉等到布局计算后才开始下载，反而拖慢 LCP。首屏图用默认加载，并加 `fetchpriority="high"`。
:::

## 格式怎么选

| 格式 | 适合 | 体积 |
| --- | --- | --- |
| JPEG | 照片 | 中 |
| PNG | 需要透明、图标 | 大 |
| WebP | 照片与插画通用 | 小（比 JPEG 小 25–35%） |
| AVIF | 照片，追求极致体积 | 最小（编码慢） |
| SVG | 图标、Logo、图表 | 极小且无损缩放 |

```html title="SVG 图标内联"
<button aria-label="关闭">
  <svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true">
    <path d="M6 6l12 12M18 6L6 18" stroke="currentColor" stroke-width="2"/>
  </svg>
</button>
```

::: tip 用 `<picture>` 同时提供 WebP 与 JPEG
`<source type="image/webp">` + `<img src="x.jpg">` 是最省事的渐进方案：支持 WebP 的浏览器用小图，不支持的自动回落到 JPEG。
:::

## figure 与 figcaption

```html title="带说明的图"
<figure>
  <img src="chart.png" alt="月活用户趋势" width="640" height="360">
  <figcaption>2025 年 1 月至 12 月月活用户变化</figcaption>
</figure>
```

| 元素 | 作用 |
| --- | --- |
| `figure` | 独立的内容单元（图、代码、引用块） |
| `figcaption` | 它的标题或说明，可与内容互相引用 |

::: note `figure` 不只能包图片
`<figure>` 也可以包代码块、表格、引用、甚至一小段视频。判断标准是「这块内容在正文里被引用，移走会影响阅读」。
:::

## SVG 与 canvas

| 需求 | 选择 |
| --- | --- |
| 图标、Logo、简单插画 | 内联 SVG |
| 需要 CSS 改颜色、可访问 | 内联 SVG |
| 大量数据点、逐帧动画、游戏 | `canvas` |
| 图片需要缩放不糊 | SVG |
| 复杂图表 | 图表库（内部多用 SVG 或 canvas） |

```html title="canvas 只要求尺寸与降级文本"
<canvas id="chart" width="640" height="360">
  你的浏览器不支持 canvas，请查看图表数据表格。
</canvas>
```

::: warn canvas 里的内容屏幕阅读器读不到
canvas 画出来的像素不在无障碍树里。需要提供等价的文本描述、数据表格或 `aria-label`，否则信息类图表对辅助技术用户完全不可见。
:::

## 小结

- `img` 必须有 `src` 与 `alt`，装饰图也要写 `alt=""` 而不是省略。
- 一定要写 `width`/`height`，配合 CSS 自适应，避免布局抖动。
- `alt` 按「信息图、装饰图、链接内图片、复杂图」四种情况分别处理。
- `srcset` + `sizes` 让浏览器按屏幕宽度选图，`sizes` 要与实际布局一致。
- 需要不同构图或格式降级时用 `picture`，里面的 `img` 不可省。
- 首屏图用默认加载并设 `fetchpriority`。
- 格式选择：照片用 WebP/AVIF，图标用 SVG，需要透明用 PNG/WebP。
- canvas 内容不在无障碍树里，必须提供等价文本。
