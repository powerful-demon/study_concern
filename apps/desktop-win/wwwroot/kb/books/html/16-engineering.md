手写几个 HTML 文件很轻松，但要维护一个有 50 个页面的站点，重复的页头页脚、没压缩的图片、无处安放的资源文件就会变成负担。这一章讲 HTML 层面的工程化与性能。

## 站点组织

```text title="可维护的目录结构"
site/
├── index.html
├── products/
│   ├── index.html
│   └── detail.html
├── assets/
│   ├── css/
│   │   ├── base.css
│   │   └── components.css
│   ├── js/
│   └── img/
│       ├── hero@2x.webp
│       └── icons/
├── favicon.ico
├── robots.txt
└── sitemap.xml
```

| 约定 | 理由 |
| --- | --- |
| 目录一律小写、用连字符 | Linux 区分大小写 |
| 资源集中在 `assets/` | 方便加缓存头 |
| 图片按用途分子目录 | 便于批量压缩 |
| 每个页面一个目录 + `index.html` | URL 干净（`/products/`） |

::: tip 文件名就是 URL
`/products/detail.html` 与 `/products/detail` 是两个不同的地址，后者需要服务器配置。用「目录 + index.html」的形式可以省掉 `.html` 后缀，部署在静态托管上也无需额外配置。
:::

## 复用页头页脚

纯 HTML 没有 `include`，重复的导航只能靠工具解决。

```html title="用自定义元素 + fetch 做局部复用"
<site-header active="products"></site-header>

<main>...</main>

<site-footer></site-footer>

<script type="module">
  for (const tag of ["site-header", "site-footer"]) {
    const el = document.querySelector(tag);
    const res = await fetch(`/partials/${tag}.html`);
    el.innerHTML = await res.text();
  }
</script>
```

| 方案 | 适合 | 代价 |
| --- | --- | --- |
| 手工复制粘贴 | 3 个页面以下 | 改一处要改 N 处 |
| 服务端模板（Jinja、EJS、PHP） | 有后端 | 需要运行时 |
| 静态站点生成器（Eleventy、Hugo） | 内容站 | 需要构建流程 |
| 前端运行时 include | 无构建、页面少 | 首屏多一次请求 |
| Web Components | 需要交互的组件 | 需要 JS |

::: warn 运行时 include 会影响首屏
先渲染空标签再拉片段，用户会看到内容「跳一下」。内容型站点用静态生成器在构建时把页头合并进去，体验更好。
:::

## 静态站点生成器

```bash title="Eleventy：最接近纯 HTML 的生成器"
npm init -y
npm install @11ty/eleventy --save-dev
npx eleventy --serve
```

```html title="_includes/base.njk"
<!doctype html>
<html lang="zh-CN">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>{{ title }} · 声域</title>
  <link rel="stylesheet" href="/assets/css/base.css">
</head>
<body>
  <a class="skip" href="#main">跳到正文</a>
  {% include "header.njk" %}
  <main id="main">{{ content | safe }}</main>
  {% include "footer.njk" %}
</body>
</html>
```

```md title="products/earbuds.md"
---
layout: base.njk
title: 无线降噪耳机
---

## 主要特性

- 主动降噪
- 40 小时续航
```

::: note 生成器的本质是「模板 + 数据 → HTML」
构建产物仍然是纯静态 HTML，部署只需要静态托管。需要 SEO、需要首屏快、又不想维护后端时，这是最合适的方案。
:::

## 压缩与优化

```bash title="压缩 HTML / CSS / JS"
npm i -D html-minifier-terser

npx html-minifier-terser \
  --collapse-whitespace \
  --remove-comments \
  --minify-css true \
  --minify-js true \
  -o dist/index.html src/index.html
```

```bash title="图片与字体"
# 图片压缩与转格式
npx sharp-cli -i src/a.png -o dist/a.webp

# 字体子集化（只保留用到的字符）
npx subset-font Inter.ttf Inter-subset.woff2 \
  --text-file=chars.txt
```

| 资源 | 优化手段 | 典型收益 |
| --- | --- | --- |
| 图片 | WebP/AVIF、按需尺寸、懒加载 | 40–70% |
| 字体 | 子集化、`font-display: swap` | 首屏快 0.3–1s |
| CSS | 压缩、去掉未使用规则 | 20–60% |
| JS | 压缩、按需加载 | 50–80% |
| HTML | 压缩、gzip/brotli | 60–80% |

::: tip 图片通常是最大的优化项
一个页面动辄几 MB，八成来自图片。先把图片转成 WebP 并按实际显示尺寸导出，收益比压缩 JS 大一个数量级。
:::

## 首屏关键资源

```html title="让首屏更快开始"
<head>
  <meta charset="utf-8">
  <link rel="preload" href="/fonts/inter-subset.woff2"
        as="font" type="font/woff2" crossorigin>
  <link rel="preconnect" href="https://cdn.example.com">
  <link rel="stylesheet" href="/assets/css/critical.css">
  <link rel="stylesheet" href="/assets/css/rest.css" media="print"
        onload="this.media='all'">
</head>
```

```html title="首屏图片优先"
<img src="hero.webp" alt="首屏主视觉"
     width="1400" height="700"
     fetchpriority="high" decoding="async">
```

| 优化 | 影响指标 |
| --- | --- |
| 关键 CSS 内联或优先加载 | FCP / LCP |
| 图片写上宽高 | CLS |
| 首屏图 `fetchpriority="high"` | LCP |
| 第三方脚本 `defer` / 懒加载 | INP |
| 字体 `font-display: swap` | FCP |

## CSS 与 JS 的引入方式

```html title="推荐顺序"
<head>
  <!-- 样式放 head：避免无样式闪烁 -->
  <link rel="stylesheet" href="/assets/app.css">

  <!-- 脚本加 defer：不阻塞解析，按顺序执行 -->
  <script src="/assets/app.js" defer></script>

  <!-- 模块脚本默认 defer -->
  <script type="module" src="/assets/main.js"></script>
</head>
```

| 写法 | 下载 | 执行 | 阻塞解析 |
| --- | --- | --- | --- |
| `<script>` | 同步 | 立即 | 是 |
| `<script defer>` | 并行 | DOM 解析完 | 否 |
| `<script async>` | 并行 | 下载完立即 | 短暂 |
| `<script type="module">` | 并行 | 解析完（默认 defer） | 否 |

::: warn 放在 body 末尾已经过时
老教程常说「脚本放 `</body>` 前」。现在用 `defer` 放在 `head` 里更好：能更早开始下载，还不阻塞解析。
:::

## 缓存与部署

```bash title="nginx 缓存策略"
location /assets/ {
  expires 1y;
  add_header Cache-Control "public, immutable";
}

location ~* \.html$ {
  add_header Cache-Control "no-cache";
}
```

| 资源类型 | 缓存策略 |
| --- | --- |
| 带哈希的静态资源 | 一年 + `immutable` |
| HTML | `no-cache`（每次校验） |
| 图标、manifest | 一周 |
| 接口 | 由业务决定 |

::: danger HTML 不能长缓存
HTML 文件名不会变，长缓存会让用户一直看到旧页面。给 HTML 设 `no-cache`，资源文件加哈希后再长缓存，这是最稳的组合。
:::

## Core Web Vitals

| 指标 | 衡量 | HTML 侧手段 |
| --- | --- | --- |
| LCP | 最大内容绘制时间 | 首屏图优先、字体子集、减少阻塞 |
| INP | 交互响应延迟 | 减少第三方脚本、拆分长任务 |
| CLS | 布局偏移 | 图片写宽高、字体 `size-adjust`、预留广告位 |

## 站点地图与 robots

```text title="robots.txt"
User-agent: *
Disallow: /admin/
Sitemap: https://example.com/sitemap.xml
```

```xml title="sitemap.xml"
<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
  <url>
    <loc>https://example.com/products/earbuds</loc>
    <lastmod>2026-02-01</lastmod>
  </url>
</urlset>
```

::: note 站点地图是提交给人看不如给爬虫看
`robots.txt` 负责「不要抓什么」，`sitemap.xml` 负责「有哪些页面值得抓」。两者配合，新站点的收录速度会快很多。
:::

## 小结

- 目录小写、资源集中在 `assets/`、页面用「目录 + index.html」，URL 才干净。
- 页头页脚复用要靠模板引擎或静态生成器，运行时 include 会有内容跳动。
- 静态生成器的产物仍是纯 HTML，兼顾 SEO 与首屏速度。
- 图片压缩与格式转换通常是收益最大的一步。
- 关键 CSS 优先、首屏图 `fetchpriority="high"`、字体子集化，直接改善 LCP。
- 脚本用 `defer` 放 head，不要沿用「放 body 末尾」的老做法。
- HTML 设 `no-cache`，资源加哈希后长缓存。
- `robots.txt` 与 `sitemap.xml` 配合，新站收录更快。
