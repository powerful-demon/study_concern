用屏幕阅读器打开一个全由 `div` 搭出来的后台页面，第一遍听到的往往是一长串「组、组、组、链接、链接、链接」，没有区域名，也没有跳转入口。内容本身没变，变的只是标签名：把外层几个 `div` 换成 `main`、`nav`、`aside`，读屏软件就多出了可以一键跳转的地标，搜索引擎也认得正文边界。

## 为什么不能全用 `div`

`div` 是块级无语义容器，本身不携带任何含义。它能撑起布局，却撑不起结构：读屏软件在 `div` 上停顿，不播报任何角色；键盘用户无法用快捷键在区域之间跳转；搜索引擎也缺少整块内容的边界信息。换成语义元素后，浏览器会把这些元素映射成可访问性树里的角色，一次改动就能同时惠及无障碍、SEO 与代码可读性。

| 需求 | 全 `div` 写法 | 语义化写法 |
| --- | --- | --- |
| 屏幕阅读器列出区域 | 无区域列表 | 地标可直接跳转 |
| 搜索引擎识别正文 | 依赖内容密度猜测 | 明确的 `main` 边界 |
| 团队定位代码 | 靠类名约定 | 标签本身就是说明 |
| 键盘跳转 | 只能逐个 Tab | 区域导航一键跳转 |

::: warn 语义元素不负责外观
浏览器对语义元素只给一条默认的块级样式，`header`、`nav`、`article` 在页面里看起来和 `div` 没有区别。样式一律交给 CSS，不要因为「换了标签还是原样」而退回去。
:::

## 区块元素的定义与选择标准

HTML 提供了一组专门描述页面区域的元素。它们的区别不在外观，而在「这块内容是什么」。

| 元素 | 定义 | 典型内容 | 是否默认地标 |
| --- | --- | --- | --- |
| `header` | 章节的页眉 | 标题、logo、面包屑、搜索框 | 顶层时生成 banner |
| `nav` | 主要导航链接集合 | 菜单、目录、分页 | 生成 navigation |
| `main` | 文档主导内容 | 本页核心内容 | 生成 main |
| `article` | 可独立分发的内容 | 文章、评论、卡片 | 不生成 |
| `section` | 带主题的内容分组 | 章节、功能区 | 有可访问名称时生成 |
| `aside` | 与主内容旁支相关的补充 | 侧栏、相关推荐、广告 | 生成 complementary |
| `footer` | 章节的页脚 | 版权、联系方式、相关链接 | 顶层时生成 contentinfo |

选择标准可以简化成三个问题：内容离开页面后能否单独成立（`article`）；它是否属于同一个主题下的一层结构（`section`）；它是否是旁边内容的补充（`aside`）。

### `article` 与 `section` 的区分

最常见的争论是：一篇文章该用 `article` 还是 `section`。判断方法是看内容能否被单独摘出来放进 RSS、分享卡片或搜索结果摘要。博客正文、论坛帖子、单条评论、商品卡片都满足这个条件；而「安装步骤」这类只是文章内部的一层结构，用 `section`。

```html title="article-vs-section.html"
<!-- 可以单独分发：用 article -->
<article>
  <h2>从零部署静态站点</h2>
  <p>文章摘要……</p>
</article>

<!-- 文章内部的分层主题：用 section -->
<article>
  <h1>从零部署静态站点</h1>
  <section>
    <h2>准备构建产物</h2>
    <p>……</p>
  </section>
  <section>
    <h2>配置 CDN</h2>
    <p>……</p>
  </section>
</article>
```

`article` 之间可以互相嵌套：评论区里的每条评论是一个 `article`，整块评论区可以是外层 `article` 里的一个 `section`。

### `section` 必须要有标题

`section` 的语义是「一个有主题的内容分组」。主题通过标签内的标题元素声明，所以规范要求 `section` 最好带一个 `h1` 至 `h6`。没有标题的 `section` 对读屏用户来说等同于一个更长的 `div`，在区域列表里只显示「区域」而无名可报。

```html title="section-needs-heading.html"
<!-- 好：标题说明本节主题 -->
<section aria-labelledby="faq-title">
  <h2 id="faq-title">常见问题</h2>
  <p>……</p>
</section>

<!-- 坏：没有标题，用 div 反而更诚实 -->
<section>
  <p>一堆内容</p>
</section>
```

如果只是要包一层容器给 CSS 或脚本用，直接写 `div`。给 `section` 套上 `aria-label` 也能让它出现在地标列表里，但那通常意味着这块内容值得有真实可见的标题。

::: key `section` 与 `div` 的分水岭
问自己「这一块能不能起一个标题」。能，用 `section` 并真的写上标题；不能，用 `div`。这条判断比任何嵌套规则都更实用。
:::

## 嵌套规则与地标

七个区块元素可以嵌套使用，但有两条硬规则必须遵守：`main` 在整个文档中只能出现一次，且不能嵌套在 `article`、`aside`、`nav`、`header`、`footer` 内部。`header` 与 `footer` 则没有数量限制，页面顶部的站点页眉是一个 `header`，`article` 内部的标题区是另一个 `header`。

```html title="nested-regions.html"
<body>
  <header>
    <h1>站点名</h1>
    <nav aria-label="主导航">…</nav>
  </header>
  <main>
    <article>
      <header>
        <h2>文章标题</h2>
        <p><time datetime="2026-02-01">2026 年 2 月 1 日</time></p>
      </header>
      <p>正文……</p>
      <footer><p>作者与许可信息</p></footer>
    </article>
    <aside aria-labelledby="related">
      <h2 id="related">相关阅读</h2>
      <ul><li><a href="/a">另一篇</a></li></ul>
    </aside>
  </main>
  <footer><p>© 2026 站点名</p></footer>
</body>
```

需要注意的是地标的生成条件：只有当 `header`、`footer` 是 `body` 的直接子元素（或 `div` 包裹的直接子元素）时，才会映射为 banner 与 contentinfo 地标；嵌套在 `article` 里的 `header` 只是该文章自己的页眉，不进入地标列表。

| 元素 | 数量 | 嵌套限制 | 说明 |
| --- | --- | --- | --- |
| `main` | 文档中唯一 | 不能放进 `article` 等区块 | 放主内容，不要包导航 |
| `header` | 可多个 | 无 | 顶层为 banner，内层为文章页眉 |
| `footer` | 可多个 | 无 | 顶层为 contentinfo，内层为文章页脚 |
| `nav` | 可多个 | 无 | 多个时用 `aria-label` 区分 |
| `aside` | 可多个 | 无 | 每个都会生成地标 |

### 地标与屏幕阅读器

地标（landmark）是浏览器暴露给辅助技术的一组页面区域。NVDA 按 `D` 在区域间跳转，JAWS 按 `R` 打开区域列表，VoiceOver 用旋转器里的「地标」项。它并非 ARIA 专属概念：`header`、`nav`、`main`、`aside`、`footer` 正确使用时自动生成对应地标。

```html title="landmarks.html"
<body>
  <a class="skip" href="#main">跳到正文</a>
  <header>站点页眉 → banner</header>
  <nav aria-label="主导航">主导航 → navigation</nav>
  <main id="main">主内容 → main</main>
  <aside aria-labelledby="tips">
    <h2 id="tips">小贴士</h2>
    补充内容 → complementary
  </aside>
  <footer>版权信息 → contentinfo</footer>
</body>
```

同一个页面出现多个 `nav` 时（顶部主导航、侧栏章节导航、页脚链接组），必须用 `aria-label` 或 `aria-labelledby` 给每个导航命名，否则读屏软件的「导航」地标列表里会出现三条无法区分的条目。

::: tip 跳转链接不是可选项
页面顶部第一个可聚焦元素应当是指向 `#main` 的跳转链接，样式上用绝对定位藏在视口之外，获得焦点时再显示。这是键盘用户跳过整条导航栏的唯一低成本方式，第 14 章会给出完整样式。
:::

## 标题层级

`h1` 到 `h6` 表达内容的层级关系。规范并不禁止一页多个 `h1`，但 `h1` 一般留给页面主题，其余按 `h2`、`h3` 顺序展开。读屏软件把标题列表当目录播报，跳级会让目录变形。

```html title="heading-order.html"
<!-- 好：层级连续 -->
<h1>产品文档</h1>
<h2>安装</h2>
<h3>系统要求</h3>
<h3>安装步骤</h3>
<h2>配置</h2>
<h3>网络配置</h3>

<!-- 坏：为了字号小而跳级 -->
<h1>产品文档</h1>
<h4>安装</h4>
<p class="small">正文……</p>
<h2>配置</h2>
```

标题元素的默认字号各不相同，这导致大量页面把标题当成排版工具：本该用 `h3` 的地方写成 `h5`，只为了字号更小。正确做法是保持标题的语义层级，字号与行高全部交给 CSS 重置，例如 `h1 { font-size: 2rem }` 一类规则。

```css title="headings.css"
h1, h2, h3, h4, h5, h6 {
  margin: 0;
  line-height: 1.25;
  font-weight: 700;
}
h1 { font-size: clamp(1.6rem, 4vw, 2.4rem); }
h2 { font-size: 1.5rem; }
h3 { font-size: 1.2rem; }
```

### `hgroup` 与副标题

标题跟着一行副标题时，用 `hgroup` 把主标题与副标题归为一组，语义上表示「一个多级标题」。旧版规范里 `hgroup` 会隐藏首个标题之外的元素，现行 Living Standard 已取消这一处理，它现在只是把主副标题打包的组合元素。

用法就是外层 `hgroup` 包住 `h1` 与随后的副标题 `p`。只为一两行文字引入 `hgroup` 并不划算，真正的可用性提升来自标题层级本身是否正确。

## `<address>` 的语义边界

`address` 用于表示离它最近的文章或页面所属联系信息，最常见的是文章作者的联系方式、页脚里组织的地址与邮箱。它**不是**用来包任意地址文本的通用容器，也不应该包裹与联系信息无关的内容。

```html title="address.html"
<article>
  <h1>如何写好网页标题</h1>
  <p>正文……</p>
  <footer>
    <address>
      作者：<a href="mailto:edit@example.com">编辑部</a>
    </address>
  </footer>
</article>

<!-- 不需要联系方式时不要用 address -->
<p>公司地址：北京市朝阳区某路 1 号</p>
```

`address` 默认是斜体，常被误当成通用「地址外观」。文本不带作者或组织归属关系时，用 `p` 更准确。

## 完整的语义骨架

把前面的规则拼起来，可以得到一个博客与后台通用的骨架。它保留了跳转链接、多导航命名、文章内页眉页脚与侧栏地标。

```html title="blog-skeleton.html"
<body>
  <a class="skip" href="#main">跳到正文</a>
  <header class="site-head">
    <a href="/" class="logo">站点名</a>
    <nav aria-label="主导航">
      <ul>
        <li><a href="/posts/">文章</a></li>
        <li><a href="/about/">关于</a></li>
      </ul>
    </nav>
  </header>

  <main id="main">
    <h1>最新文章</h1>
    <article>
      <header>
        <h2><a href="/posts/a">文章标题</a></h2>
        <p>
          <time datetime="2026-02-01">2026 年 2 月 1 日</time>
          <span> · </span><span>8 分钟</span>
        </p>
      </header>
      <p>摘要……</p>
      <footer><a href="/posts/a#comments">3 条评论</a></footer>
    </article>
    <nav aria-label="分页">
      <a href="?page=2">下一页</a>
    </nav>
  </main>

  <aside aria-labelledby="side-title">
    <h2 id="side-title">热门标签</h2>
    <ul><li><a href="/t/html">HTML</a></li></ul>
  </aside>

  <footer><p><small>© 2026 站点名</small></p></footer>
</body>
```

后台布局的结构略有不同：侧栏是主要导航而非补充内容，因此用 `nav` 而不是 `aside`；页面标题区独立成 `header`；表格、筛选器与批量操作放进 `main`。

```html title="admin-skeleton.html"
<body>
  <a class="skip" href="#main">跳到内容</a>
  <header class="admin-bar">
    <strong>控制台</strong>
    <nav aria-label="用户菜单">
      <a href="/profile">个人资料</a>
      <a href="/logout">退出</a>
    </nav>
  </header>

  <div class="admin-shell">
    <nav class="admin-side" aria-label="后台导航">
      <ul>
        <li><a href="/orders" aria-current="page">订单</a></li>
        <li><a href="/users">用户</a></li>
      </ul>
    </nav>

    <main id="main">
      <h1>订单管理</h1>
      <section aria-labelledby="filters">
        <h2 id="filters">筛选</h2>
        <form action="/orders"><input name="q" aria-label="关键词"></form>
      </section>
      <section aria-labelledby="list">
        <h2 id="list">订单列表</h2>
        <p>表格放在这里。</p>
      </section>
    </main>
  </div>

  <footer><p><small>内部系统 · 请勿外传</small></p></footer>
</body>
```

两个骨架的共同点是：每个 `section` 都有可见标题，每个 `nav` 都有可区分的名字，`main` 唯一且只在 `main` 里放主内容。`div` 只在真正需要布局容器的地方出现（例如 `.admin-shell`）。

## 大纲算法已被移除

早期 HTML5 草案有一套「大纲算法」：把标题写在 `section` 里，浏览器就按嵌套层级自动推导文档结构，甚至允许每段 `section` 重新从 `h1` 开始。它从未被主流浏览器完整实现，也没进入辅助技术的可访问性树，最终从 Living Standard 中删除。现在通行的做法是：

- 用真实的 `h1` 至 `h6` 顺序表达层级，嵌套再深也不重置标题级别。
- 依赖 `section` 的 `aria-labelledby` 或标题文字来命名区域，而不是依赖大纲推导。
- 在单页应用里切换视图时，用脚本更新 `document.title` 与主标题，保证「跳到主内容」后仍能定位到当前视图。

```js title="spa-title.js"
function setView(view) {
  document.title = `${view.title} · 控制台`;
  const h1 = document.querySelector('main h1');
  if (h1) h1.textContent = view.title;
}
```

切换视图后要同时更新 `document.title` 与 `main` 里的主标题，否则浏览器历史记录、书签与读屏播报仍停留在上一个视图。

::: note 标题不是导航的唯一手段
即使采用了正确的标题层级，也仍然需要跳转链接与地标。屏幕阅读器用户同时使用标题列表、地标列表和链接列表三种方式，任何一种缺失都会让其中一部分用户绕远路。
:::

::: ok 自查清单
区域元素是否有可见标题？多个 `nav` 是否都有 `aria-label`？`main` 是否唯一且不包导航？标题层级是否连续？页面首个可聚焦元素是否为跳转链接？这五个问题检查完，骨架基本可用。
:::

## 小结

- `div` 只承担布局，语义元素承担结构与可访问性角色，前者能撑起样式，后者才撑起区域与地标。
- `header`、`nav`、`main`、`aside`、`footer` 分别映射 banner、navigation、main、complementary、contentinfo 地标。
- `article` 判断标准是内容能否单独分发；`section` 表示同一主题下的分组，并且应当有可见标题。
- `main` 在文档中只能出现一次，不能嵌套在 `article`、`aside`、`nav` 等区块内部；`header` 与 `footer` 可以在多个层级重复出现。
- 多个 `nav` 必须用 `aria-label` 区分，否则地标列表里会出现无法辨认的重复条目。
- 标题按 `h1` 至 `h6` 顺序表达层级，字号交给 CSS；`hgroup` 用于主标题与副标题的组合。
- `address` 只表示与最近文章或组织相关的联系方式，不是通用地址容器。
- 大纲算法已被移除，结构层级必须靠标题顺序、区域命名与跳转链接显式表达。
