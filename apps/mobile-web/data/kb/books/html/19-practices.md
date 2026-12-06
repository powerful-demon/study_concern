四个真实场景的完整结构：营销落地页、文章详情页、登录页、后台数据表格页。每个都给出可以直接复用的骨架。

## 案例一：营销落地页

```html title="landing.html"
<!doctype html>
<html lang="zh-CN">
<head>
  <meta charset="utf-8">
  <meta name="viewport"
        content="width=device-width, initial-scale=1">
  <title>声域降噪耳机 · 专注每一刻</title>
  <meta name="description"
        content="主动降噪、40 小时续航、多设备切换。">
</head>
<body>
  <a class="skip" href="#main">跳到正文</a>

  <header class="site-header">
    <a href="/" class="logo" aria-label="声域 首页">
      <img src="logo.svg" alt="" width="28" height="28">
      <span>声域</span>
    </a>
    <nav aria-label="主导航">
      <ul>
        <li><a href="#features">特性</a></li>
        <li><a href="#specs">规格</a></li>
        <li><a href="#buy">立即购买</a></li>
      </ul>
    </nav>
  </header>

  <main id="main">
    <section class="hero">
      <h1>专注每一刻</h1>
      <p>主动降噪，40 小时续航，多设备无缝切换。</p>
      <a class="btn btn-primary" href="#buy">立即购买</a>
      <img src="hero.webp" alt="耳机佩戴效果"
           width="1200" height="600" fetchpriority="high">
    </section>

    <section id="features">
      <h2>三大核心特性</h2>
      <ul class="feature-list">
        <li>
          <h3>自适应降噪</h3>
          <p>根据环境噪声实时调整降噪强度。</p>
        </li>
        <li>
          <h3>40 小时续航</h3>
          <p>充电 10 分钟可用 5 小时。</p>
        </li>
        <li>
          <h3>多设备切换</h3>
          <p>手机与电脑之间自动切换。</p>
        </li>
      </ul>
    </section>

    <section id="specs">
      <h2>技术规格</h2>
      <table>
        <caption>主要参数</caption>
        <tbody>
          <tr><th scope="row">重量</th><td>248 克</td></tr>
          <tr><th scope="row">续航</th><td>40 小时</td></tr>
          <tr><th scope="row">充电接口</th><td>USB-C</td></tr>
        </tbody>
      </table>
    </section>
  </main>

  <footer class="site-footer">
    <nav aria-label="页脚导航">
      <ul>
        <li><a href="/about">关于</a></li>
        <li><a href="/support">售后</a></li>
      </ul>
    </nav>
    <p><small>© 2026 声域 保留所有权利</small></p>
  </footer>
</body>
</html>
```

| 结构要点 | 原因 |
| --- | --- |
| 一个 `h1` | 页面主题唯一 |
| 每个 `section` 有 `h2` | 大纲清晰 |
| `skip` 链接 | 键盘用户可跳过导航 |
| 首屏图 `fetchpriority="high"` | 改善 LCP |

::: tip 骨架比样式更重要
先把 `header` / `main` / `section` / `footer` 与标题层级写对，样式随时能换。结构错了再改，等于重做。
:::

## 案例二：文章详情页

```html title="article.html"
<!doctype html>
<html lang="zh-CN">
<head>
  <meta charset="utf-8">
  <meta name="viewport"
        content="width=device-width, initial-scale=1">
  <title>如何写出语义化的 HTML · 前端手记</title>
  <meta name="description"
        content="从 div 泛滥到语义骨架，一次完整的重构记录。">
  <link rel="canonical" href="https://blog.example.com/p/semantic-html">
  <meta property="og:type" content="article">
  <meta property="og:title" content="如何写出语义化的 HTML">
  <meta property="og:image" content="https://blog.example.com/og/1.jpg">
</head>
<body>
  <nav aria-label="面包屑">
    <ol>
      <li><a href="/">首页</a></li>
      <li><a href="/posts/">文章</a></li>
      <li aria-current="page">语义化 HTML</li>
    </ol>
  </nav>

  <main id="main">
    <article>
      <header>
        <h1>如何写出语义化的 HTML</h1>
        <p class="meta">
          <span>作者：林可</span>
          <time datetime="2026-02-01">2026 年 2 月 1 日</time>
          <span>阅读约 8 分钟</span>
        </p>
      </header>

      <nav aria-label="本文目录">
        <h2>目录</h2>
        <ol>
          <li><a href="#why">为什么要语义化</a></li>
          <li><a href="#how">怎么改</a></li>
        </ol>
      </nav>

      <section id="why">
        <h2>为什么要语义化</h2>
        <p>读屏用户依靠地标与标题导航……</p>
        <blockquote cite="https://www.w3.org/WAI/">
          <p>语义化是无障碍的起点。</p>
        </blockquote>
      </section>

      <section id="how">
        <h2>怎么改</h2>
        <pre><code>&lt;div class="title"&gt; → &lt;h1&gt;</code></pre>
        <figure>
          <img src="before-after.png" alt="改造前后的结构对比"
               width="800" height="420" loading="lazy">
          <figcaption>图 1：改造前后的 DOM 结构对比</figcaption>
        </figure>
      </section>

      <footer>
        <p>标签：<a href="/tags/html">HTML</a>、
          <a href="/tags/a11y">无障碍</a></p>
      </footer>
    </article>

    <aside aria-label="相关文章">
      <h2>相关阅读</h2>
      <ul>
        <li><a href="/p/forms">表单可访问性实践</a></li>
        <li><a href="/p/seo">结构化数据入门</a></li>
      </ul>
    </aside>
  </main>
</body>
</html>
```

::: note `article` 里的 `header` 与 `footer`
`header`/`footer` 可以出现在多个层级：页面级、`article` 级都可以有。外层的 `article > header` 放标题与作者信息，`footer` 放标签与相关操作，是标准的文章结构。
:::

## 案例三：登录页

```html title="login.html"
<!doctype html>
<html lang="zh-CN">
<head>
  <meta charset="utf-8">
  <meta name="viewport"
        content="width=device-width, initial-scale=1">
  <title>登录 · 声域商城</title>
</head>
<body>
  <main class="auth">
    <h1>登录</h1>

    <form action="/api/login" method="post" novalidate>
      <div class="field">
        <label for="account">手机号或邮箱</label>
        <input id="account" name="account" type="text"
               autocomplete="username" required>
      </div>

      <div class="field">
        <label for="password">密码</label>
        <input id="password" name="password" type="password"
               autocomplete="current-password" required
               minlength="8">
      </div>

      <div class="field-inline">
        <input id="remember" name="remember" type="checkbox"
               value="1">
        <label for="remember">记住我</label>
      </div>

      <button type="submit">登录</button>
      <p><a href="/reset">忘记密码？</a></p>
    </form>

    <p>
      还没有账号？<a href="/register">注册</a>
    </p>
  </main>
</body>
</html>
```

| 细节 | 作用 |
| --- | --- |
| `autocomplete="username"` | 浏览器自动填充 |
| `autocomplete="current-password"` | 密码管理器识别 |
| `type="password"` | 输入掩码 |
| `minlength` | 原生校验 |
| `label` + `id` | 点击文字可聚焦 |

::: warn 登录表单不要只靠前端
`required` 与 `minlength` 只是体验优化，服务端必须重新校验。前端校验能被绕过。
:::

## 案例四：后台数据表格页

```html title="orders.html"
<!doctype html>
<html lang="zh-CN">
<head>
  <meta charset="utf-8">
  <meta name="viewport"
        content="width=device-width, initial-scale=1">
  <title>订单列表 · 声域后台</title>
</head>
<body>
  <main id="main">
    <header>
      <h1>订单列表</h1>
      <p>共 128 条记录</p>
    </header>

    <form role="search" action="/orders" method="get">
      <label for="q">搜索订单号或手机号</label>
      <input id="q" name="q" type="search"
             placeholder="例如 20260201001">
      <label for="status">状态</label>
      <select id="status" name="status">
        <option value="">全部</option>
        <option value="paid">已支付</option>
        <option value="shipped">已发货</option>
      </select>
      <button type="submit">筛选</button>
    </form>

    <div class="table-scroll" role="region"
         aria-label="订单表格" tabindex="0">
      <table>
        <caption>2026 年 2 月订单</caption>
        <thead>
          <tr>
            <th scope="col">订单号</th>
            <th scope="col">客户</th>
            <th scope="col" aria-sort="descending">金额</th>
            <th scope="col">状态</th>
            <th scope="col">操作</th>
          </tr>
        </thead>
        <tbody>
          <tr>
            <td><a href="/orders/1001">20260201001</a></td>
            <td>李雷</td>
            <td>¥ 199.00</td>
            <td><span class="badge badge-ok">已支付</span></td>
            <td><button type="button">详情</button></td>
          </tr>
          <tr>
            <td><a href="/orders/1002">20260201002</a></td>
            <td>韩梅梅</td>
            <td>¥ 88.00</td>
            <td><span class="badge">待发货</span></td>
            <td><button type="button">详情</button></td>
          </tr>
        </tbody>
        <tfoot>
          <tr>
            <th scope="row">合计</th>
            <td colspan="4">¥ 287.00</td>
          </tr>
        </tfoot>
      </table>
    </div>

    <nav aria-label="分页">
      <a href="?page=1" rel="prev">上一页</a>
      <span>第 2 / 13 页</span>
      <a href="?page=3" rel="next">下一页</a>
    </nav>
  </main>
</body>
</html>
```

| 要点 | 说明 |
| --- | --- |
| `caption` | 表格的标题，读屏会先念它 |
| `th scope` | 明确每个表头管行还是管列 |
| `aria-sort` | 告诉读屏当前排序列与方向 |
| `role="region"` + `tabindex="0"` | 宽表格可横向滚动且可键盘聚焦 |
| 操作按钮用 `button` | 键盘可达 |

::: danger 表格滚动容器必须可聚焦
`overflow-x: auto` 的容器用鼠标能滚，键盘用户却滚不了。加 `tabindex="0"` 与 `role="region"` 加 `aria-label`，键盘才能进入并滚动。
:::

## 命名与代码规范

| 项目 | 约定 |
| --- | --- |
| 文件名 | 小写 + 连字符（`order-detail.html`） |
| `id` | 小写 + 连字符，页面唯一 |
| `class` | 语义化命名（`order-list`），避免 `red-box` |
| 缩进 | 两个空格，标签层级清晰 |
| 属性顺序 | `class` → `id` → 其它 → 事件 |
| 布尔属性 | 只写属性名（`required` 而非 `required="true"`） |
| 引号 | 统一双引号 |

```html title="属性顺序示例"
<button type="button"
        class="btn btn-primary"
        id="submit"
        aria-describedby="hint"
        disabled>
  提交
</button>
```

## 可复用页面骨架

```html title="base.html 骨架"
<!doctype html>
<html lang="zh-CN">
<head>
  <meta charset="utf-8">
  <meta name="viewport"
        content="width=device-width, initial-scale=1">
  <title>页面标题 · 站点名</title>
  <meta name="description" content="一句话描述这个页面。">
  <link rel="canonical" href="https://example.com/path">
  <link rel="icon" href="/favicon.ico">
  <link rel="stylesheet" href="/assets/css/app.css">
  <script src="/assets/js/app.js" defer></script>
</head>
<body>
  <a class="skip" href="#main">跳到正文</a>

  <header class="site-header">
    <a href="/" class="logo">站点名</a>
    <nav aria-label="主导航">
      <ul>
        <li><a href="/" aria-current="page">首页</a></li>
      </ul>
    </nav>
  </header>

  <main id="main">
    <h1>页面标题</h1>
  </main>

  <footer class="site-footer">
    <p><small>© 2026 站点名</small></p>
  </footer>
</body>
</html>
```

## 小结

- 先写对 `header`/`main`/`section`/`footer` 与标题层级，样式随时能换。
- 落地页一页一个 `h1`，每个 `section` 配 `h2`，加 `skip` 链接。
- 文章页用 `article > header` 放标题与元信息，`time` 标签带 `datetime`。
- 登录表单必须 `label` + `id` 关联，并写对 `autocomplete`。
- 后台表格要有 `caption`、`th scope`、可排序的 `aria-sort`。
- 宽表格的滚动容器要 `tabindex="0"` + `role="region"`，键盘才能滚动。
- 命名小写加连字符，布尔属性只写名字，属性顺序统一。
- 把这些骨架存成模板，新页面从结构正确的起点开始。
