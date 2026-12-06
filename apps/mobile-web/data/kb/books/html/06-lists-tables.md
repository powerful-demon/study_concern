用 `div` 拼出来的「商品清单」，在屏幕阅读器里只是几段连续纯文本，既没有条数提示，也没有「第 2 项，共 5 项」的定位；用 `table` 做排版的老站，读屏软件会把侧栏按单元格念，报出「3 列 5 行」这类无意义位置。列表与表格是 HTML 里嵌套规则最严格的两个家族，辅助技术完全依赖这些结构给出准确播报。

## 无序列表与有序列表

`ul` 表示顺序无关的列举，`ol` 表示有先后顺序的列举，`li` 是唯一的列表项元素。`li` 必须直接是 `ul` 或 `ol` 的子元素，中间夹一个 `div`、少一层嵌套都会让结构失效。

```html title="lists-basic.html"
<h2>你需要准备</h2>
<ul>
  <li>编辑器</li>
  <li>浏览器</li>
  <li>本地静态服务器</li>
</ul>

<h2>发布步骤</h2>
<ol>
  <li>运行构建</li>
  <li>检查产物</li>
  <li>上传到静态托管</li>
</ol>
```

`ol` 提供了几个控制编号的属性，产品文档里的「续编号」与「倒计时」都靠它们实现。

| 属性 | 作用 | 示例 | 注意 |
| --- | --- | --- | --- |
| `start` | 起始编号 | `start="5"` | 只影响显示，不影响语义顺序 |
| `reversed` | 逆序编号 | `reversed` | 与 `start` 组合可自定义倒数起点 |
| `type` | 标记样式 | `type="A"` | 显示层面的选择，不改变语义 |
| `value` | 单项编号 | `<li value="10">` | 只用于 `ol` 的 `li` |

```html title="ol-attrs.html"
<!-- 从第 5 步继续：接上一段列表 -->
<ol start="5">
  <li>部署到预发环境</li>
  <li>执行回归测试</li>
</ol>

<!-- 从 2 倒数到 1 -->
<ol reversed start="2">
  <li>确认无回滚风险</li>
  <li>切换流量</li>
</ol>
```

`type` 接受 `1`、`a`、`A`、`i`、`I`；单个 `li` 的 `value` 可手动指定编号（如 `<li value="10">`）。它们属于呈现属性，更在意一致性时用 CSS 的 `list-style-type`。

### 嵌套与层级

嵌套列表时，子列表必须写在父级 `li` 的内部，而不是与父级 `li` 平级。否则浏览器会把子列表当作新列表，编号与层级全部错位。

```html title="lists-nested.html"
<ul>
  <li>
    前端
    <ul><li>HTML</li><li>CSS</li></ul>
  </li>
  <li>后端</li>
</ul>
```

技巧是：每个 `li` 的内容先写完整，再在闭合标签之前插入子列表。层级正确时，读屏软件把子项汇报为「第 1 项的列表，共 2 项」；子列表若与父级 `li` 平级，编号与层级都会错位。

### 导航为什么要用列表包链接

`nav` 里的菜单惯例是 `ul` 包 `li` 包 `a`。列表告诉辅助技术「这里有 5 个导航项」，读屏软件先播报条数再逐个读出；链接直接堆在 `div` 里时用户无法得知总数。

```html title="nav-list.html"
<nav aria-label="主导航">
  <ul>
    <li><a href="/">首页</a></li>
    <li><a href="/docs/" aria-current="page">文档</a></li>
    <li><a href="/blog/">博客</a></li>
  </ul>
</nav>
```

列表只负责结构，横向排布与间距交给 CSS 的 `display: flex` 或 `grid`。把 `list-style: none` 加上去之后，在 Safari 上还要留意它会移除列表语义，需要补 `role="list"` 来恢复——这是第 14 章会细讲的兼容细节。

## 描述列表

`dl` 表示「名称与描述成对出现」的列表，`dt` 是名称，`dd` 是描述。它适合键值对、术语表、FAQ 里的问与答，也适合元数据块。

```html title="dl.html"
<dl>
  <dt>状态</dt><dd>已支付</dd>
  <dt>金额</dt><dd>¥ 199.00</dd>
</dl>

<dl>
  <dt>如何申请退款？</dt>
  <dd>在订单详情页点击「申请退款」，填写原因后提交。</dd>
  <dt>退款多久到账？</dt>
  <dd>审核通过后 3 至 7 个工作日退回原支付渠道。</dd>
</dl>
```

| 元素 | 角色 | 说明 |
| --- | --- | --- |
| `dl` | 描述列表 | 一个 `dl` 内可以有多个 `dt` 与 `dd` |
| `dt` | 名称或术语 | 不能包含块级内容 |
| `dd` | 描述或定义 | 可以包含段落、列表等块级内容 |

一个 `dt` 可以对应多个 `dd`（多个值），多个 `dt` 也可以共享一个 `dd`（同义术语）。`dd` 默认有左缩进，通常用 CSS 的 `margin: 0` 重置。

```css title="dl.css"
dl { display: grid; grid-template-columns: 8em 1fr; gap: 8px 16px; }
dt { font-weight: 600; }
dd { margin: 0; }
.table-scroll { overflow-x: auto; max-width: 100%; }
```

::: note `dl` 不是万能列表
目录、步骤、操作清单用 `ul` 或 `ol` 更准确。`dl` 的前提是「名称-描述」的配对关系；列表项之间没有配对关系时硬用 `dl`，读屏播报会变成一串孤立的术语。
:::

## 表格的完整结构

表格的结构元素比列表多，每个都有明确职责。一张合格的数据表从外到内依次是：`table`、`caption`、`colgroup`、`thead`、`tbody`、`tfoot`，以及行 `tr` 与单元格 `th`、`td`。

```html title="table-structure.html"
<table>
  <caption>2026 年第一季度销售数据</caption>
  <colgroup>
    <col>
    <col span="3" class="num">
  </colgroup>
  <thead>
    <tr>
      <th scope="col">地区</th>
      <th scope="col">一月</th>
      <th scope="col">二月</th>
      <th scope="col">三月</th>
    </tr>
  </thead>
  <tbody>
    <tr><th scope="row">华东</th><td>128</td><td>146</td><td>172</td></tr>
    <tr><th scope="row">华南</th><td>96</td><td>108</td><td>121</td></tr>
  </tbody>
  <tfoot>
    <tr><th scope="row">合计</th><td>224</td><td>254</td><td>293</td></tr>
  </tfoot>
</table>
```

`caption` 必须紧跟 `table` 开始标签。它既是可见标题，也是读屏软件进入表格时播报的名称，比在外面另写 `h3` 更直接。

### 表头单元格与 `scope`

`th` 与 `td` 的区别不在于加粗，而在于它是「某一范围数据的表头」。`scope` 告诉辅助技术这个表头作用于哪一组单元格：

| `scope` 取值 | 作用范围 | 使用位置 |
| --- | --- | --- |
| `col` | 整列 | 顶部的列标题 |
| `row` | 整行 | 每行开头的行标题 |
| `colgroup` | 由 `col` 定义的整组列 | 跨多列的分组标题 |
| `rowgroup` | 由 `thead` 或 `tbody` 定义的整组行 | 分组的行标题 |

```html title="scope-example.html"
<table>
  <caption>各门店月度到访人次</caption>
  <thead>
    <tr><td></td><th scope="col" colspan="2">上半年</th></tr>
    <tr><td></td><th scope="col">一月</th><th scope="col">二月</th></tr>
  </thead>
  <tbody>
    <tr><th scope="row">建国路店</th><td>1 280</td><td>1 190</td></tr>
  </tbody>
</table>
```

`scope` 是最省事、兼容性最好的表头关联方式。只在结构复杂到 `scope` 表达不清时，才需要退回 `headers` 属性手动列出表头 `id`。

### 合并单元格与可访问性混乱

`colspan` 与 `rowspan` 解决视觉问题，却让单元格的二维坐标难以推算：读屏软件要按表头与坐标重建每个单元的上下文，跨得越多越容易出错。

```html title="merged-cells.html"
<table>
  <caption>培训安排</caption>
  <thead>
    <tr>
      <th scope="col">日期</th>
      <th scope="col">上午</th>
      <th scope="col">下午</th>
    </tr>
  </thead>
  <tbody>
    <tr>
      <th scope="row" rowspan="2">周一</th>
      <td colspan="2">产品培训（全天）</td>
    </tr>
    <tr><td>现场答疑</td><td>分组讨论</td></tr>
  </tbody>
</table>
```

三个降低风险的做法：合并后仍保留表头行（不要连表头一起合并）；每一行第一个单元格用 `th scope="row"`；合并单元格里尽量避免再嵌列表或段落。

需要手动关联时，给表头加 `id`，再用 `headers` 列出：`<td headers="m1 l1">12 000</td>` 表示该单元格同时关联「一月」列与「差旅」行。`headers` 的值是空格分隔的 `id` 列表，它比 `scope` 啰嗦，也更容易写错：`id` 拼错不会报错，只是关联静默失效，因此应当是最后手段。

### 可排序列

表格支持排序时，要让辅助技术知道当前排序状态。`th` 上放一个按钮（不要给 `th` 本身绑点击），并用 `aria-sort` 标注状态。`aria-sort` 的合法值只有 `ascending`、`descending`、`none`、`other`。

```html title="sortable-table.html"
<table>
  <caption>订单列表</caption>
  <thead>
    <tr>
      <th scope="col" aria-sort="ascending">
        <button type="button" data-sort="id">订单号</button></th>
      <th scope="col" aria-sort="none">
        <button type="button" data-sort="amount">金额</button></th>
    </tr>
  </thead>
  <tbody>
    <tr><th scope="row">#1024</th><td>¥ 199.00</td></tr>
    <tr><th scope="row">#1018</th><td>¥ 349.00</td></tr>
  </tbody>
</table>
```

```js title="sortable-table.js"
function sortBy(key, dir) {
  const ths = document.querySelectorAll('thead th');
  ths.forEach((th) => {
    th.setAttribute('aria-sort', 'none');
  });
  document.querySelector(`[data-sort="${key}"]`)
    .closest('th')
    .setAttribute('aria-sort', dir);
}
sortBy('amount', 'descending');
```

`aria-sort` 只能加在 `th` 上，同一时刻只有一列处于升序或降序，其余列写 `none`。排序后还要考虑焦点保持，按钮重新渲染时焦点不应丢到 `body`。

::: warn 排序不能只改视觉顺序
只调整 `tbody` 里 `tr` 的 CSS `order`，会让读屏软件读到的顺序与视觉顺序不一致。排序必须真正重排 DOM 节点，或者明确告知用户当前只是视觉排序。
:::

## 表格不该用来做布局

在 Grid 与 Flex 普及前，不少页面用 `table` 搭建多栏布局，代价是：读屏软件把整页当数据表播报行列位置；浏览器在表格外多包一层匿名表格盒；响应式几乎无解。

```html title="layout-bad.html"
<!-- 不要这样：用表格排版页面 -->
<table>
  <tr>
    <td><nav>侧栏导航</nav></td>
    <td><main>正文内容</main></td>
  </tr>
</table>
```

改成语义元素加 CSS 布局即可。表格只留给真正的二维数据：行与列关系清晰、需要横向比对。

## 宽表格的响应式做法

手机屏幕放不下多列表格时，最稳妥的做法不是把表格拆成卡片，而是给它一个横向滚动容器。滚动容器需要带上可访问名称，否则键盘用户无法聚焦到该区域进行滚动。

```html title="table-scroll.html"
<div class="table-scroll" role="region"
     aria-label="订单列表，可横向滚动" tabindex="0">
  <table>
    <caption>订单列表</caption>
    <thead>
      <tr>
        <th scope="col">订单号</th>
        <th scope="col">客户</th>
        <th scope="col">金额</th>
        <th scope="col">状态</th>
      </tr>
    </thead>
    <tbody>
      <tr>
        <th scope="row">#1024</th><td>张三</td>
        <td>¥ 199.00</td><td>已支付</td>
      </tr>
    </tbody>
  </table>
</div>
```

`role="region"` 加 `aria-label` 让容器成为有名字的可导航区域；`tabindex="0"` 让容器可以获得键盘焦点，否则键盘用户无法用方向键横向滚动，只能看到被截断的列。容器样式即 `overflow-x: auto` 加 `max-width: 100%`，滚动条始终可见，避免触屏用户误以为表格只有这几列。

::: tip 用 CSS 隐藏列而不是删列
屏幕较窄时隐藏次要列（例如「备注」）比整表重排风险小得多。用 `.table-scroll td:nth-child(4), .table-scroll th:nth-child(4) { display: none; }` 会在可访问性树里一起隐藏，顺序也保持一致。
:::

## `<div>` 与 `<span>` 的定位

`div` 是块级无语义容器，`span` 是行内无语义容器，唯一职责是承载样式钩子与脚本锚点。

```html title="div-span.html"
<article class="card">
  <h2 class="card-title">标题</h2>
  <p class="card-body">
    这是一段正文，其中 <span class="badge">新</span> 表示刚上架。
  </p>
</article>
```

判断顺序是：有语义元素就用语义元素，需要包一层只为布局或脚本服务时才用 `div`、`span`。嵌套超过两三层 `div` 通常说明结构该重新设计。

::: ok 选择容器的顺序
先找元素：`ul` 还是 `dl`？`section` 还是 `article`？标题怎么分级？都答不上来时，`div` 才是正确答案。给 `div` 起一个能读懂的类名（`card`、`toolbar`），比给它加 `aria-label` 更诚实。
:::

## 小结

- `li` 必须直接是 `ul` 或 `ol` 的子元素，嵌套列表要写在父级 `li` 内部，否则编号与层级错位。
- `ol` 的 `start`、`reversed`、`type`、`value` 控制编号，`type` 属于呈现层面的选择。
- 导航菜单用 `ul` 包 `li` 包 `a`，配合 `aria-current="page"` 标记当前项，横向排布交给 CSS。
- `dl` 适合键值对、术语表与 FAQ；`dt` 是名称，`dd` 是描述，一个 `dt` 可对应多个 `dd`。
- 表格结构按 `caption`、`colgroup`、`thead`、`tbody`、`tfoot` 组织，`caption` 同时是表格的可访问名称。
- `th` 配 `scope="col|row|colgroup|rowgroup"` 是最可靠的表头关联方式，`headers` 属性只是兜底。
- `colspan` 与 `rowspan` 会削弱可访问性，合并时保留表头行、行首用 `th scope="row"`。
- 可排序列把按钮放在 `th` 内，用 `aria-sort` 标注状态；宽表格用 `role="region"` 加 `aria-label` 的滚动容器承载；`div` 与 `span` 只做无语义容器。
