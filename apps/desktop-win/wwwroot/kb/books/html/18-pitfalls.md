HTML 的坑有个特点：**页面照样显示，但语义已经坏了**。屏幕阅读器读不出结构、搜索引擎抓不到重点、同事改不动代码。这一章把这些问题连面试题一起列清。

## div 泛滥

```html title="反例与正例"
<!-- 反例：全靠类名表达含义 -->
<div class="header">
  <div class="nav">
    <div class="nav-item">首页</div>
  </div>
</div>
<div class="content">
  <div class="article">
    <div class="title">标题</div>
    <div class="text">正文</div>
  </div>
</div>

<!-- 正例：元素本身就说明结构 -->
<header>
  <nav aria-label="主导航">
    <ul>
      <li><a href="/">首页</a></li>
    </ul>
  </nav>
</header>
<main>
  <article>
    <h1>标题</h1>
    <p>正文</p>
  </article>
</main>
```

::: key 判断该用哪个语义元素
问自己三个问题：这块内容**能不能独立分发**（→ `article`）、**有没有独立主题并且带标题**（→ `section`）、**是不是辅助内容**（→ `aside`）。都不满足就用 `div`，这不丢人。
:::

## 标题层级跳跃

```html title="错误与正确"
<!-- 错：为了字号选择标题 -->
<h1>产品</h1>
<h4>特性</h4>

<!-- 对：层级表达结构，字号交给 CSS -->
<h1>产品</h1>
<h2>特性</h2>

<style>
  h2 { font-size: 16px; }
</style>
```

| 问题 | 后果 |
| --- | --- |
| 跳级（h1 → h4） | 屏幕阅读器用户以为漏了内容 |
| 一页多个 h1 | 大纲混乱（HTML5 中不强制错误，但不推荐） |
| 用标题调字号 | 结构失真，改样式困难 |
| 没有标题 | `section` 失去意义 |

## 表单缺少 label

```html title="三种写法"
<!-- 差：只有 placeholder -->
<input type="email" placeholder="邮箱">

<!-- 好：label 的 for 关联 id -->
<label for="email">邮箱</label>
<input id="email" name="email" type="email">

<!-- 也可以包裹 -->
<label>
  邮箱
  <input name="email" type="email">
</label>
```

::: danger placeholder 不能替代 label
placeholder 在输入后就消失，用户回填时会忘记这一格填什么；屏幕阅读器对它的朗读支持也不一致。它可以作为「格式示例」，但必须有真正的 `label`。
:::

## 单选组缺少分组

```html title="radio 必须同 name 且配 fieldset"
<fieldset>
  <legend>配送方式</legend>

  <label>
    <input type="radio" name="ship" value="standard" checked>
    标准配送
  </label>

  <label>
    <input type="radio" name="ship" value="express">
    加急配送
  </label>
</fieldset>
```

| 错误 | 后果 |
| --- | --- |
| `name` 不相同 | 多选变单选、提交出多值 |
| 没有 `fieldset`/`legend` | 屏幕阅读器不知道这组选项是什么 |
| 没有 `label` | 只能听到「单选按钮」，不知道选什么 |

## 用非交互元素做交互

```html title="错误与正确"
<!-- 错：div 当按钮 -->
<div class="btn" onclick="save()">保存</div>

<!-- 对：button -->
<button type="button" onclick="save()">保存</button>
```

| 用 `div` 的代价 | 说明 |
| --- | --- |
| 键盘不可达 | Tab 到不了 |
| 空格键无效 | 按钮应支持 Enter 与 Space |
| 角色错误 | 屏幕阅读器报 `generic` 而非 `button` |
| 无法被表单关联 | 不能 `form` 提交 |

::: warn 加 `tabindex` 和 `role` 只是补救
给 `div` 加 `role="button" tabindex="0"` 并在键盘事件里处理 Enter/Space，能勉强可用，但代码量与出错率远高于直接用 `button` 加 CSS 重置样式。
:::

## 图片缺少 alt

```html title="按用途写"
<img src="chart.png" alt="2025 年销售额增长 23%">
<img src="spacer.png" alt="">
```

| 情况 | 写法 |
| --- | --- |
| 承载信息 | 描述信息内容 |
| 纯装饰 | `alt=""`（不是省略） |
| 链接内唯一内容 | 描述点击结果 |
| 图标配合文字 | `alt=""` |

::: note 省略 alt 与写空 alt 不一样
省略 `alt` 时，部分屏幕阅读器会把文件名念出来（`chart-2025-final-v3.png`）。写 `alt=""` 才会明确跳过。
:::

## 重复 id 与锚点失效

```html title="id 必须唯一"
<label for="name">姓名</label>
<input id="name">

<!-- 循环渲染时容易重复 -->
<div id="item">第一项</div>
<div id="item">第二项</div>   <!-- 错误 -->
```

| 后果 | 说明 |
| --- | --- |
| `for` 关联错乱 | label 可能指向第一项 |
| 锚点跳错位置 | `#item` 只能跳到第一个 |
| `getElementById` 只拿到第一个 | 逻辑 bug |

## 嵌套错误

```html title="几种常见错误嵌套"
<!-- 错：p 里放块级 -->
<p>文字<div>块</div></p>

<!-- 错：a 里放 a -->
<a href="/a">外层 <a href="/b">内层</a></a>

<!-- 错：ul 里直接放 div -->
<ul><div>不是 li</div></ul>

<!-- 错：button 里放交互元素 -->
<button>点我 <a href="/x">链接</a></button>
```

::: tip 交互元素不能嵌套
`a`、`button`、`input` 这类交互元素不能再包含其他交互元素。浏览器会拆开它们，结果与你写的完全不一样，键盘与读屏行为也会乱。
:::

## table 只用来做布局

```html title="表格只承载数据"
<table>
  <caption>2026 年 2 月销售额</caption>
  <thead>
    <tr><th scope="col">城市</th><th scope="col">金额</th></tr>
  </thead>
  <tbody>
    <tr><th scope="row">上海</th><td>128,000</td></tr>
    <tr><th scope="row">北京</th><td>96,500</td></tr>
  </tbody>
</table>
```

| 判断 | 正确做法 |
| --- | --- |
| 数据有行列关系 | 用 `table`，配 `caption` 与 `th scope` |
| 只是为了对齐布局 | 用 grid / flex |
| 响应式宽表格 | 外层滚动容器 + `role="region"` |

## 其他高频问题

| 问题 | 修法 |
| --- | --- |
| `target="_blank"` 无 `rel` | 加 `rel="noopener noreferrer"` |
| 缺 `viewport` meta | 加 `width=device-width, initial-scale=1` |
| `user-scalable=no` | 删掉，禁止缩放是无障碍缺陷 |
| 中文乱码 | `meta charset="utf-8"` 放最前 |
| 用 `<br>` 排版 | 用 `p` 分段、`margin` 控制间距 |
| 用 `<b>` 代替 `strong` | 强调重要性用 `strong` |
| 图片没写宽高 | 加 `width`/`height` 防抖动 |
| 首屏图 `loading="lazy"` | 去掉，改用 `fetchpriority="high"` |

## 高频面试题

```text title="1. HTML5 有哪些新特性"
语义元素：header/nav/main/article/section/aside/footer/figure
表单：新增 input 类型、原生校验、datalist
多媒体：video/audio/track
图形：canvas、内联 svg
交互：details/dialog/popover
存储与 API：localStorage、fetch、history、geolocation
```

```text title="2. 语义化有什么好处"
无障碍：屏幕阅读器可按地标跳转
SEO：搜索引擎理解结构与重点
可维护性：结构自解释，样式与结构解耦
其它：阅读模式、打印提取正文、暗色模式适配更好
```

```text title="3. 为什么写 <!DOCTYPE html>"
让浏览器进入标准模式，而不是怪异模式
怪异模式下盒模型等规则与旧 IE 一致
标准模式下 box-sizing 默认 content-box，页面按规范渲染
```

```text title="4. 空元素有哪些"
area base br col embed hr img input link meta
param source track wbr
它们没有子节点，也没有闭合标签
```

```text title="5. src 与 href 的区别"
href  指向外部资源（样式表、链接），建立关联
src   嵌入内容本身（脚本、图片、iframe），会下载并替换
浏览器对两者的预加载与阻塞行为不同
```

```text title="6. 块级与行内元素"
块级：独占一行，默认可设宽高（div、p、h1-h6、ul、li）
行内：随文字流排列（span、a、strong、em、code）
现代实践不要再纠结，用 CSS display 控制
```

```text title="7. label 有什么作用"
点击文字即可聚焦对应控件，扩大点击区域
屏幕阅读器朗读控件名称
绑定方式：for + id，或包裹控件
```

```text title="8. iframe 的优缺点"
优点：隔离样式与脚本、嵌入第三方内容
缺点：性能开销大、影响可访问性、SEO 不友好
建议：懒加载、写 title、慎用 sandbox 组合
```

```text title="9. 移动端适配怎么做"
meta viewport 声明
移动优先的媒体查询
flex/grid 流式布局
响应式图片 srcset/sizes
触摸目标至少 44×44px
```

```text title="10. 如何提升首屏速度"
关键 CSS 优先、图片压缩与尺寸正确
首屏图 fetchpriority=high，其它图 lazy
字体子集化 + font-display: swap
第三方脚本 defer 或点击后再加载
图片写宽高避免 CLS
```

## 小结

- `div` 泛滥牺牲无障碍与 SEO，但也不能为了语义硬套 `section`。
- 标题层级只表达结构，字号交给 CSS，不要跳级。
- 表单控件必须有 `label`，单选组必须同名并配 `fieldset`/`legend`。
- 交互一律用 `button`/`a`，`div` 加 `role`/`tabindex` 只是补救。
- `alt` 按用途写，装饰图写 `alt=""`。
- `id` 必须唯一，嵌套时不能把交互元素放进交互元素。
- 表格只承载数据，并写 `caption`。
- 缺 `viewport`、`charset` 位置错、`target="_blank"` 无 `rel` 是最容易犯的三类低级错误。
