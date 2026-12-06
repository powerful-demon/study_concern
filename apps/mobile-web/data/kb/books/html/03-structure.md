打开一个看似简单的页面，按下 F12 却看到标签层层套叠、顶部压着十几行 `meta` 和 `link`；删掉其中某一行，页面立刻从「规规矩矩」变成「字号忽大忽小、边距四处错位」。这类现象背后，是一份 HTML 文档固定要回答的问题：浏览器按哪套规则解析它？用什么字符编码？在搜索结果和标签页里叫什么名字？脚本什么时候加载？

## 文档的整体骨架

一份 HTML 文档由三部分构成：`doctype` 声明、根元素 `html`、以及 `html` 内部的 `head` 与 `body`。浏览器读到的第一件事是声明，第二件事是根元素上的语言，然后才逐个解析头部信息和正文。

```html title="minimal.html"
<!doctype html>
<html lang="zh-CN">
<head>
  <meta charset="utf-8">
  <meta name="viewport"
        content="width=device-width, initial-scale=1">
  <title>页面标题 · 站点名</title>
</head>
<body>
  <h1>页面标题</h1>
  <p>正文从这里开始。</p>
</body>
</html>
```

这十几行是后面所有章节的地基：`doctype` 决定解析模式，`lang` 决定语言，`charset` 决定解码，`viewport` 决定手机上的缩放，`title` 决定窗口与书签里显示什么。

## `<!doctype html>` 与两种解析模式

历史上浏览器有标准模式与怪异模式两套渲染规则，开关就是 `doctype` 声明。写对了走标准模式；写错或干脆不写，怪异模式就会接管，盒模型宽度、行高继承与图片基线对齐全部换成旧行为。

```html title="doctype-compare.html"
<!-- 标准模式：现代渲染规则 -->
<!doctype html>

<!-- 怪异模式：去掉 doctype 就退化成这套 -->
<html>
  <head><title>没有 doctype</title></head>
  <body>
    <div style="width:100px;padding:10px;border:1px solid">
      怪异模式下这行字的总宽度是 100px
    </div>
  </body>
</html>
```

真正的危险不在漏写，而在「以为写了」：`doctype` 之前多出 BOM、XML 声明 `<?xml version="1.0"?>` 或模板插入的注释块，都会让浏览器退化成怪异模式。

| 声明状态 | 渲染模式 | 典型后果 |
| --- | --- | --- |
| `<!doctype html>` | 标准模式 | 现代盒模型与布局规则 |
| 完全缺失 | 怪异模式 | 宽度含内边距、行高异常 |
| 拼写错误、位置错乱 | 怪异或兼容模式 | 部分规则回退，排查困难 |
| 老式 HTML 4 声明 | 部分兼容模式 | 内联元素尺寸计算不同 |

::: warn `doctype` 必须排在最前
文档里除了空格和注释，`<!doctype html>` 之前不应出现任何内容。用模板拼页面时，最外层模板常被悄悄插入内容，检查构建产物时不要只看渲染结果。
:::

## `<html lang>`：给整份文档标注语言

`lang` 属性告诉浏览器与辅助技术这份文档使用什么语言，影响读屏发声语音、断词位置、引号样式、中文字形选择，也影响搜索引擎判断受众。值是 BCP 47 语言标记，格式为「语言-地区」，用连字符分隔；整份文档用 `html` 上的 `lang`，局部外来文字用元素自身的 `lang` 覆盖。

```html title="lang-examples.html"
<html lang="zh-CN">        <!-- 简体中文（中国大陆） -->
<html lang="zh-Hant-TW">   <!-- 繁体中文（台湾） -->
<html lang="en-GB">        <!-- 英式英语 -->

<p lang="zh-CN">
  订单编号 <span lang="en">ORD-20260201</span> 已发货。
</p>
```

| 标记 | 含义 | 常见误用 |
| --- | --- | --- |
| `zh-CN` | 简体中文 | 写成 `zh_cn` 或裸 `zh` |
| `zh-Hant` | 繁体中文 | 台湾场景漏写 `-TW` |
| `en` | 任意英语 | 强迫症式只写 `en-US` |
| `und` | 语言未知 | 误写成空字符串 |

::: tip 产品名与代码不需要标语言
`<code>`、`<kbd>` 里的内容由浏览器与读屏软件按专用规则处理，不必再加 `lang`。拼音、注音等混排场景除外，可配合第 05 章的注音元素处理。
:::

## `<head>` 里该放什么

`head` 里的内容不会直接显示，却决定文档如何被解析、索引与加载。合格头部按重要性排列：编码在前，视口其次，标题与描述居中，资源引用靠后。

| 内容 | 必需度 | 作用 |
| --- | --- | --- |
| `meta charset` | 必需 | 字符编码，须在 1024 字节内 |
| `meta viewport` | 几乎必需 | 移动端视口与初始缩放 |
| `title` | 必需 | 标签页、书签、搜索结果标题 |
| `meta description` | 建议 | 搜索摘要，可能被改写 |
| `link rel="icon"` | 建议 | 标签页图标 |
| `link rel="canonical"` | 多址站点 | 声明规范网址 |
| `link rel="preconnect"` | 性能相关 | 提前与第三方域建连接 |

```html title="head-complete.html"
<head>
  <meta charset="utf-8">
  <meta name="viewport"
        content="width=device-width, initial-scale=1">
  <title>订单详情 · 商城</title>
  <meta name="description"
        content="查看订单状态、物流进度与退款入口。">
  <link rel="icon" href="/favicon.svg" type="image/svg+xml">
  <link rel="canonical" href="https://shop.example.com/orders/1024">
  <link rel="preconnect" href="https://cdn.example.com" crossorigin>
  <link rel="stylesheet" href="/assets/app.css">
</head>
```

### `meta charset` 与乱码

编码声明必须在文档的前 1024 字节内出现，因为浏览器只预读这么多字节就决定如何解码。把它压在几十条 `link` 之后、或者放在被模板插入的大段注释之后，就可能超出窗口，中文页面于是整屏变成问号方块。

```html title="charset-order.html"
<!-- 正确：charset 紧跟 head 开始标签 -->
<head>
  <meta charset="utf-8">
  <title>商品列表</title>
</head>

<!-- 错误：字符编码被推到几百字节之后 -->
<head>
  <meta name="description" content="很长的一段描述……">
  <meta name="keywords" content="关键词……">
  <!-- 中间还可能被构建工具插入注释 -->
  <meta charset="utf-8">
</head>
```

出现乱码时按顺序排查三处：文件的保存编码、`meta charset` 的声明、响应头 `Content-Type` 里的 `charset`。改 `meta charset` 并不能修复已按错误编码保存的内容，源文件必须真正转成 UTF-8。

### `title` 的写法

`title` 同时出现在标签页、书签、历史记录、搜索结果与读屏软件的页面标题播报里。写法建议「本页主题 · 站点名」，本页主题在前，长标题被截断时先丢掉的是站点名而不是主题。

```html title="title-patterns.html"
<title>订单详情 · 商城</title>
<title>退款政策 · 帮助中心 · 商城</title>
<title>2026 春季新品发布会回顾 · 品牌官网</title>
```

不要堆关键词，也不要写「首页」「详情页」这类没有信息量的词。标题过长时，浏览器标签页会截断，重要信息要留在前半段。

剩下几项常被忽略：`viewport` 缺了它，手机浏览器会按约 980px 的虚拟宽度渲染再整体缩小；`link rel="icon"` 指定标签页图标，现代浏览器优先接受 SVG；`canonical` 用于多个网址指向同一内容时声明首选版本；`preconnect` 提示浏览器提前与关键第三方域完成 DNS 与 TLS 握手。细节见第 13 章。

## `body` 的结构

`body` 承载所有可见内容。常见错误写法是把内容平铺成长串 `div`：

```html title="body-rough.html"
<body>
  <div class="top">站点名 导航 搜索</div>
  <div class="post">
    <div class="post-title">标题</div>
    <div class="post-body">正文……</div>
  </div>
  <div class="bottom">版权信息</div>
</body>
```

它在视觉上可以和正式页面一模一样，但对读屏软件来说只是五个无名的盒子。语义化的改写放在第 04 章，这里只建立标准：**能在键盘上一键跳到的区域、能被屏幕阅读器念出名字的区域，才值得用专门元素去表达**。

## 样式与脚本的引入方式

样式用 `link` 引入并放在 `head` 里，让首屏在绘制前拿到规则，避免无样式闪烁。`script` 的位置与属性组合则决定脚本何时下载、何时执行、是否阻塞解析。

```html title="script-modes.html"
<link rel="stylesheet" href="/assets/app.css">

<!-- 1. 默认：解析到这里就停下，下载并立即执行 -->
<script src="/assets/vendor.js"></script>
<!-- 2. async：并行下载，下载完立刻执行，顺序不定 -->
<script src="/assets/tracker.js" async></script>
<!-- 3. defer：并行下载，解析完成后按顺序依次执行 -->
<script src="/assets/app.js" defer></script>
<!-- 4. module：默认等价于 defer，且作用域独立 -->
<script type="module" src="/assets/main.js"></script>
```

| 方式 | 下载时机 | 执行时机 | 顺序保证 | 适用场景 |
| --- | --- | --- | --- | --- |
| 默认 `<script>` | 解析时同步 | 下载完立刻 | 按文档顺序 | 少数需同步执行的关键脚本 |
| `defer` | 并行 | 文档解析完成后 | 有 | 依赖 DOM 的业务脚本 |
| `async` | 并行 | 下载完立刻 | 无 | 独立统计、广告、埋点 |
| `type="module"` | 并行 | 解析完成后 | 有 | 现代模块化入口 |
| 内联脚本 | 不适用 | 解析到即执行 | 按位置 | 极短的启动逻辑 |

结论很直接：业务脚本用 `defer` 放 `head` 或 `body` 末尾，互不依赖的第三方脚本用 `async`，ES 模块项目把入口写成 `type="module"`，内联脚本只留给极短的启动逻辑。`module` 与 `defer` 的区别在于作用域：模块脚本自带严格模式、顶层 `await` 与独立作用域，变量不会挂到 `window` 上。

::: note 内联脚本与 defer 不能共存
`defer` 只对外部脚本生效；内联脚本必须放在 `head` 末尾、保持极短且不引起重排。
:::

```html title="script-placement.html"
<head>
  <meta charset="utf-8">
  <title>仪表盘</title>
  <script>
    // 极短的主题初始化，必须在首帧前完成
    document.documentElement.dataset.theme =
      localStorage.getItem('theme') || 'light';
  </script>
  <script src="/assets/app.js" defer></script>
</head>
```

## 元素、属性与书写规范

HTML 由元素构成：开始标签、属性、内容、结束标签。没有内容也不需要结束标签的元素叫空元素（void element），如 `br`、`img`、`input`、`hr`、`meta`、`link`。

```html title="syntax-rules.html"
<!-- 普通元素：开始标签 + 内容 + 结束标签 -->
<p class="lead">引言段落</p>

<!-- 空元素没有结束标签；布尔属性只写名字 -->
<img src="/a.png" alt="示意图" width="320" height="180">
```

规范写法可以总结成几条硬性约定：

- 标签与属性名一律小写；HTML 虽然不区分大小写，但 XHTML 思维残留会带来风格混乱。
- 属性值一律用双引号；属性值里含双引号时用 `&quot;` 转义，不要改用单引号混搭。
- 布尔属性只写名字，写成 `disabled="disabled"` 或 `disabled=""` 都能工作，但 `disabled` 更清楚。
- 空元素直接写 `>`，自闭合斜杠 `/>` 在 HTML 里被忽略，没有任何效果。
- `id` 必须唯一，是锚点与 `label for`、`aria-*` 的引用依据；`class` 可复用。
- 不得重复同一属性；`class` 多个值用空格分隔。

| 不推荐 | 推荐 | 原因 |
| --- | --- | --- |
| `<DIV ID='a'>` | `<div id="a">` | 大小写、引号风格统一 |
| `<br/>` | `<br>` | HTML 中斜杠无意义 |
| `disabled="true"` | `disabled` | 布尔属性语义 |
| `class="a" class="b"` | `class="a b"` | 重复属性被忽略 |
| `href = "#"` | `href="#"` | 多余空格影响可读性 |

### `data-*` 自定义属性

需要一个不影响样式、只给脚本读取的标记时用 `data-*`：以 `data-` 开头的属性都会进入元素的 `dataset`。它适合小体量、与元素紧密相关的数据，大段结构化数据应走接口。

```html title="data-attrs.html"
<button type="button"
        data-action="refund"
        data-order-id="1024"
        data-confirm="确定要申请退款吗？">
  申请退款
</button>

<script>
  const btn = document.querySelector('[data-action="refund"]');
  const { action, orderId } = btn.dataset; // orderId 来自 data-order-id
  console.log(action, orderId);            // "refund" "1024"
</script>
```

### `<base>` 的坑

`base` 元素可以改写文档中所有相对网址的基准地址，实际上几乎只在需要把所有相对链接统一指向某个子目录时值得用。问题在于它的作用域是全文档：普通链接、图片、脚本、样式引用以及 `#` 锚点同时被改写，排查时很难定位到最后是谁改的。

```html title="base-pitfall.html"
<head>
  <base href="/app/">
</head>
<body>
  <!-- 以下链接都指向 /app/about.html -->
  <a href="about.html">关于</a>
  <!-- 页内锚点也被改写，跳到 /app/ 而不是当前页 -->
  <a href="#top">回到顶部</a>
</body>
```

### 一份可直接套用的模板

前面所有要点的最终形态：

```html title="template.html"
<!doctype html>
<html lang="zh-CN">
<head>
  <meta charset="utf-8">
  <meta name="viewport"
        content="width=device-width, initial-scale=1">
  <title>页面主题 · 站点名</title>
  <link rel="icon" href="/favicon.svg" type="image/svg+xml">
  <link rel="stylesheet" href="/assets/app.css">
  <script src="/assets/app.js" defer></script>
</head>
<body>
  <a href="#main" class="skip">跳到正文</a>
  <header class="site-header">
    <strong>站点名</strong>
    <nav aria-label="主导航">
      <a href="/">首页</a>
      <a href="/docs/">文档</a>
    </nav>
  </header>
  <main id="main">
    <h1>页面主题</h1>
    <p>正文内容。</p>
  </main>
  <footer class="site-footer"><p><small>© 2026 站点名</small></p></footer>
</body>
</html>
```

## 小结

- `<!doctype html>` 必须排在文档第一位，缺失或写在错误位置会把浏览器推入怪异模式，盒模型与行高规则随之改变。
- `<html lang="zh-CN">` 使用 BCP 47 语言标记，决定读屏语音、断词与字形，局部外来文字用元素级 `lang` 覆盖。
- `meta charset` 必须出现在文档前 1024 字节内，且与文件保存编码、服务器响应头三者一致，否则出现中文乱码。
- `title` 采用「本页主题 · 站点名」的顺序，`meta description`、`rel="icon"`、`rel="canonical"`、`rel="preconnect"` 各司其职。
- 脚本加载按需选择：业务脚本用 `defer`，独立第三方用 `async`，模块入口用 `type="module"`，内联脚本保持极短。
- 书写规范统一为小写标签、双引号属性值、布尔属性只写名字，空元素不加自闭合斜杠。
- `data-*` 属性存入 `dataset`，适合存放与元素绑定的小体量业务数据。
- `<base>` 会改写全文档相对网址与页内锚点，除统一基路径外应避免使用。
