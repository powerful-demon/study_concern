内容站最怕两件事：搜索引擎抓不到、社交平台分享出去没有缩略图。这两件事大半靠 `<head>` 里的几行 meta 解决。这一章讲清楚元数据、SEO 与资源加载。

## head 里该有什么

```html title="一个信息完整的 head"
<head>
  <meta charset="utf-8">
  <meta name="viewport"
        content="width=device-width, initial-scale=1">

  <title>无线降噪耳机 · 声域商城</title>
  <meta name="description"
        content="主动降噪、40 小时续航、支持多设备切换。">

  <link rel="canonical" href="https://shop.example.com/p/1001">
  <link rel="icon" href="/favicon.ico" sizes="any">
  <link rel="apple-touch-icon" href="/apple-touch-icon.png">
  <link rel="manifest" href="/manifest.webmanifest">
  <link rel="preconnect" href="https://cdn.example.com">

  <meta property="og:type" content="product">
  <meta property="og:title" content="无线降噪耳机">
  <meta property="og:image" content="https://shop.example.com/og.jpg">
  <meta property="og:url" content="https://shop.example.com/p/1001">

  <link rel="stylesheet" href="/assets/app.css">
  <script src="/assets/app.js" defer></script>
</head>
```

::: warn charset 必须在最前面
`<meta charset>` 要出现在文档的前 1024 字节内。如果样式表或大段内容排在它前面，浏览器可能用错误编码解析，出现乱码，甚至整页内容错位。
:::

## title 与 description

```html title="写法对比"
<!-- 差：所有页面同一个标题 -->
<title>我的网站</title>

<!-- 好：具体 + 站点名，控制在 30 字内 -->
<title>无线降噪耳机 · 声域商城</title>
```

| 规则 | 说明 |
| --- | --- |
| 长度 | 标题约 30 个汉字内，描述约 80 个汉字内 |
| 唯一性 | 每个页面标题不同 |
| 顺序 | 具体内容在前，品牌在后 |
| 描述 | 一句完整的话，不堆关键词 |

::: tip description 不直接影响排名，但影响点击率
搜索引擎结果页展示的就是 title 与 description。写得具体、有信息量的描述能带来更高点击率，这比堆关键词有用得多。
:::

## 社交卡片：Open Graph 与 Twitter Card

```html title="分享到社交平台的预览"
<!-- Open Graph：微信、Facebook、LinkedIn、飞书等 -->
<meta property="og:type" content="article">
<meta property="og:site_name" content="声域商城">
<meta property="og:title" content="无线降噪耳机">
<meta property="og:description" content="主动降噪，40 小时续航。">
<meta property="og:image" content="https://shop.example.com/og-1001.jpg">
<meta property="og:image:width" content="1200">
<meta property="og:image:height" content="630">
<meta property="og:url" content="https://shop.example.com/p/1001">

<!-- Twitter / X 专用卡 -->
<meta name="twitter:card" content="summary_large_image">
<meta name="twitter:title" content="无线降噪耳机">
<meta name="twitter:image" content="https://shop.example.com/og-1001.jpg">
```

| 属性 | 说明 |
| --- | --- |
| `og:title` | 卡片标题，通常可与 title 不同 |
| `og:image` | **必须是绝对地址**，推荐 1200×630 |
| `og:url` | 规范地址，避免重复内容 |
| `og:type` | `article` / `product` / `website` |

::: danger og:image 用相对路径会失效
社交平台的抓取服务在服务器端解析，拿不到你的页面上下文。相对路径会直接失败，必须写完整的 `https://` 地址。
:::

## canonical 与重复内容

```html title="告诉搜索引擎哪个是主版本"
<!-- 带筛选参数的商品页 -->
<link rel="canonical" href="https://shop.example.com/p/1001">
```

| 场景 | 用法 |
| --- | --- |
| 同一内容多个 URL（分页、筛选、跟踪参数） | 指向主版本 |
| 移动端与桌面端分开 | 互相标注 |
| 不该被索引的页面 | 用 `robots` meta 或响应头 |

```html title="禁止索引"
<meta name="robots" content="noindex, nofollow">
```

::: note canonical 是「建议」不是命令
搜索引擎会参考 `canonical`，但如果页面内容差异过大，可能忽略它。真正的解决办法是尽量让同一内容只有一个 URL。
:::

## 结构化数据（JSON-LD）

```html title="商品结构化数据"
<script type="application/ld+json">
{
  "@context": "https://schema.org",
  "@type": "Product",
  "name": "无线降噪耳机",
  "image": "https://shop.example.com/p/1001.jpg",
  "description": "主动降噪、40 小时续航。",
  "brand": { "@type": "Brand", "name": "声域" },
  "offers": {
    "@type": "Offer",
    "price": "299.00",
    "priceCurrency": "CNY",
    "availability": "https://schema.org/InStock"
  }
}
</script>
```

| 常见类型 | 用于 |
| --- | --- |
| `Article` | 新闻、博客 |
| `Product` | 商品 |
| `BreadcrumbList` | 面包屑 |
| `FAQPage` | 常见问题 |
| `Organization` | 公司信息 |

::: tip JSON-LD 是搜索引擎最喜欢的形式
微数据（`itemprop` 属性）与 RDFa 也能表达结构化数据，但 JSON-LD 与页面结构解耦、维护成本最低。用官方的 Rich Results Test 验证。
:::

## 图标与 PWA manifest

```html title="图标与站点信息"
<link rel="icon" href="/favicon.ico" sizes="32x32">
<link rel="icon" href="/icon.svg" type="image/svg+xml">
<link rel="apple-touch-icon" href="/apple-touch-icon.png">
<meta name="theme-color" content="#2563eb">
```

```json title="manifest.webmanifest"
{
  "name": "声域商城",
  "short_name": "声域",
  "start_url": "/",
  "display": "standalone",
  "background_color": "#ffffff",
  "theme_color": "#2563eb",
  "icons": [
    { "src": "/icon-192.png", "sizes": "192x192", "type": "image/png" },
    { "src": "/icon-512.png", "sizes": "512x512", "type": "image/png" }
  ]
}
```

| 文件 | 作用 |
| --- | --- |
| `favicon.ico` | 标签页图标（老浏览器兜底） |
| `icon.svg` | 现代浏览器，支持深色模式 |
| `apple-touch-icon.png` | iOS 添加到主屏 |
| `manifest.webmanifest` | 安装到桌面、启动画面 |

## 资源加载提示

```html title="预加载与预连接"
<!-- 预连接：提前完成 DNS + TCP + TLS -->
<link rel="preconnect" href="https://fonts.example.com">
<link rel="dns-prefetch" href="https://cdn.example.com">

<!-- 预加载：让关键资源提前开始下载 -->
<link rel="preload" href="/fonts/inter.woff2" as="font"
      type="font/woff2" crossorigin>

<!-- 预取：下一个页面可能用到的资源 -->
<link rel="prefetch" href="/next-page.html">

<!-- 模块预加载 -->
<link rel="modulepreload" href="/assets/app.js">
```

| rel 值 | 时机 | 用途 |
| --- | --- | --- |
| `preconnect` | 立刻 | 第三方域的连接预热 |
| `dns-prefetch` | 立刻 | 只做 DNS 解析（兼容性更好） |
| `preload` | 立刻 | 当前页的关键资源 |
| `prefetch` | 空闲时 | 下一个页面可能用到的资源 |
| `modulepreload` | 立刻 | ES Module 依赖图 |

::: warn preload 用错反而更慢
`preload` 的资源优先级很高。给几十张图片都加 `preload`，会挤占真正关键的首屏资源，整体变慢。只 preload 首屏必需的一两个字体或图片。
:::

## 语言与多语言站点

```html title="lang 与 hreflang"
<html lang="zh-CN">
  <head>
    <link rel="alternate" hreflang="en-US"
          href="https://example.com/en/">
    <link rel="alternate" hreflang="zh-CN"
          href="https://example.com/zh/">
    <link rel="alternate" hreflang="x-default"
          href="https://example.com/">
  </head>
</html>

<!-- 页面内某段是英文时单独标注 -->
<p>产品的英文名是 <span lang="en">SoundField Pro</span>。</p>
```

| 用法 | 说明 |
| --- | --- |
| `<html lang="zh-CN">` | 声明整页主语言，影响朗读与断词 |
| `hreflang` | 告诉搜索引擎各语言版本 |
| `x-default` | 没有语言匹配时的兜底页 |
| 局部 `lang` | 段落内混用其他语言 |

## 小结

- `<meta charset>` 必须在文档前 1024 字节内，视口 meta 不能少。
- 每个页面都要有唯一的 ``title`` 与具体的 `description`。
- 社交卡片靠 Open Graph，`og:image` 必须是绝对地址，推荐 1200×630。
- 有重复内容时用 `canonical` 指向主版本，不该收录的页面用 `robots: noindex`。
- 结构化数据优先用 JSON-LD，与页面结构解耦、好维护。
- 图标至少提供 `favicon.ico`、SVG 图标、`apple-touch-icon` 三份。
- `preload` 是高优先级提示，只给首屏真正的关键资源。
- 多语言站点用 `lang` 与 `hreflang`，页内混用时局部标注 `lang`。
