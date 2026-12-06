链接是 Web 的本质。它看起来简单——给 `a` 一个 `href` 就完事，但 `target="_blank"` 埋着安全隐患、`javascript:` 协议会让页面跳走、锚点在不同浏览器里行为不同。这一章把链接讲透。

## href 的几种形态

```html title="同一个 a 元素，五种地址"
<!-- 1. 相对路径：相对于当前文档 -->
<a href="about.html">关于</a>
<a href="../docs/guide.html">上级目录</a>

<!-- 2. 站点绝对路径：相对于域名根 -->
<a href="/products/">商品</a>

<!-- 3. 带协议与域名的完整地址 -->
<a href="https://example.com/products/">商品</a>

<!-- 4. 页内锚点 -->
<a href="#faq">跳到常见问题</a>

<!-- 5. 其它协议 -->
<a href="mailto:support@example.com">发邮件</a>
<a href="tel:+8613800000000">打电话</a>
```

| 形态 | 解析基准 | 常见用途 |
| --- | --- | --- |
| `about.html` | 当前文件所在目录 | 同级页面 |
| `/about` | 域名根 | 站内主导航 |
| `https://...` | 完整地址 | 外链 |
| `#id` | 当前文档 | 页内跳转 |
| `mailto:` / `tel:` | 交给系统 | 联系方式 |

::: warn 路径大小写敏感
`About.html` 与 `about.html` 在 Windows 上都能打开，部署到 Linux 服务器就 404。文件名一律使用小写加连字符（`product-detail.html`）。
:::

## 锚点跳转与滚动偏移

```html title="页内锚点"
<nav>
  <a href="#intro">简介</a>
  <a href="#spec">规格</a>
</nav>

<section id="intro">
  <h2>简介</h2>
</section>

<section id="spec">
  <h2>规格</h2>
</section>
```

有固定顶栏时，跳转后标题会被遮住。用 CSS 的 `scroll-margin-top` 处理，不需要 JavaScript。

```css title="给锚点留出顶栏高度"
:target { outline: 2px solid #2563eb; }

section[id] {
  scroll-margin-top: 72px;
}

html {
  scroll-behavior: smooth;
}
```

| 属性 | 作用 |
| --- | --- |
| `scroll-margin-top` | 跳转后元素上方留白 |
| `scroll-padding-top` | 滚动容器的内边距补偿 |
| `:target` | 选中的锚点元素样式 |
| `scroll-behavior: smooth` | 平滑滚动 |

::: tip 老写法 `name` 属性不再需要
`<a name="section">` 是 HTML4 的锚点写法，现在统一用元素 `id`。浏览器仍兼容，但新代码不要写。
:::

## target 与安全

```html title="新窗口打开"
<a href="https://external.example.com" target="_blank"
   rel="noopener noreferrer">
  外部文档
</a>
```

| rel 值 | 作用 |
| --- | --- |
| `noopener` | 新页面拿不到 `window.opener` |
| `noreferrer` | 不发送 Referer，同时隐含 noopener |
| `nofollow` | 告诉搜索引擎不要传递权重 |
| `sponsored` | 标记广告或赞助链接 |
| `ugc` | 用户生成内容里的链接 |
| `noopener external` | 组合使用 |

::: danger `target="_blank"` 的经典漏洞
没有 `rel="noopener"` 时，新页面可以通过 `window.opener.location = "钓鱼站"` 把原页面换掉。现代浏览器对 `target="_blank"` 默认加了 `noopener`，但显式写上更稳妥，尤其是要兼容老浏览器时。
:::

## download 与文件下载

```html title="触发下载"
<!-- 同源文件：可以指定下载名 -->
<a href="/exports/report.pdf" download="2026年2月报表.pdf">
  下载报表
</a>

<!-- 跨域文件：download 会被忽略 -->
<a href="https://cdn.example.com/r.zip" download>下载</a>
```

::: note `download` 在跨域时无效
浏览器只对同源资源遵从 `download` 属性。跨域资源会因为安全策略被忽略，直接导航到该地址（如果服务器返回 `Content-Disposition: attachment` 则仍会下载）。
:::

## 导航：不止是导航栏

```html title="主导航"
<nav aria-label="主导航">
  <ul>
    <li><a href="/" aria-current="page">首页</a></li>
    <li><a href="/products/">商品</a></li>
    <li><a href="/about/">关于</a></li>
  </ul>
</nav>
```

```html title="面包屑"
<nav aria-label="面包屑">
  <ol>
    <li><a href="/">首页</a></li>
    <li><a href="/books/">图书</a></li>
    <li aria-current="page">JavaScript 权威指南</li>
  </ol>
</nav>
```

```html title="分页"
<nav aria-label="分页">
  <a href="?page=1" rel="prev">上一页</a>
  <a href="?page=3" rel="next">下一页</a>
</nav>
```

| 场景 | 语义写法 |
| --- | --- |
| 主导航 | `nav` + `ul` + `a` |
| 面包屑 | `nav` + `ol`（顺序有意义） |
| 分页 | `nav` + `rel="prev"` / `rel="next"` |
| 页脚链接组 | `nav` 或普通 `ul` |
| 当前页 | `aria-current="page"` |

::: tip 一个页面可以有多个 nav
主导航、面包屑、分页、页脚链接各用一个 `nav` 是合理的。用 `aria-label` 区分它们的用途，屏幕阅读器才能报出「分页 导航」。
:::

## 不要用链接做的事

```html title="常见误用"
<!-- 反例一：用链接做按钮 -->
<a href="#" onclick="submitForm()">提交</a>

<!-- 反例二：用 javascript: 协议 -->
<a href="javascript:void(0)" onclick="toggle()">展开</a>

<!-- 反例三：空 href 改造成按钮 -->
<a href="">删除</a>
```

| 需求 | 正确元素 |
| --- | --- |
| 跳转到另一个页面 | `a` |
| 触发一个动作 | `button` |
| 提交表单 | `button type="submit"` |
| 页内跳转 | `a href="#id"` |

::: danger 用 a 当按钮会失去键盘语义
`<a>` 按 Enter 触发，`<button>` 按 Enter 与空格都触发，且屏幕阅读器会报「按钮」。想做成按钮的样式就给 `button` 写 CSS，不要拿链接硬套。
:::

## 图片、块级内容作为链接

```html title="整块内容可点击"
<a href="/articles/42" class="card">
  <img src="cover.webp" alt="">
  <h3>文章标题</h3>
  <p>摘要……</p>
</a>
```

::: note 链接内图片的 alt
如果图片在链接里且链接文字已经说明了去处，图片的 `alt` 留空（`alt=""`），避免屏幕阅读器重复朗读；如果图片本身是唯一内容，则必须写清描述。
:::

## 外链标识

```html title="给外链加提示"
<a href="https://example.org" target="_blank"
   rel="noopener noreferrer" class="external">
  外部文档<span class="sr-only">（在新窗口打开）</span>
</a>
```

```css title="用伪元素标识外链"
.external::after {
  content: " ↗";
}
```

::: warn 图标要靠文字说明
只用一个箭头图标告诉用户「会在新窗口打开」，屏幕阅读器用户完全不知道。用 `.sr-only` 的隐藏文本补上说明。
:::

## 小结

- `href` 支持相对、绝对、站点根、页内锚点与 `mailto:`/`tel:` 五类地址。
- 文件名统一小写，Windows 正常、Linux 404 是最常见的路径事故。
- 固定顶栏遮挡锚点用 `scroll-margin-top`，无需 JavaScript。
- 新窗口链接要带 `rel="noopener"`。
- `download` 对跨域资源无效，真正可靠的是服务端的 `Content-Disposition`。
- 导航用 `nav` + `ul`，当前页用 `aria-current="page"`，多个导航用 `aria-label` 区分。
- 跳转用 `a`、动作与提交用 `button`，不要互相替代。
- 链接内图片的 `alt` 按「是否重复说明」决定留空还是写描述。
