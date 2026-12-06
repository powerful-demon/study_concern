服务器日志里出现了十几个 `department=undefined`，前端代码分明写的是 `option.value = dep.id`。问题出在上传图片的表单上：某个下拉框忘了写 `name`，值根本没进请求体；同一表单里一个禁用的输入框同样没提交；图片栏目因为 `enctype` 用了默认值，文件只剩一个文件名。表单数据的"丢失"几乎从来不是网络问题，而是提交规则没被写对。

## 数据提交的机制

原生提交按固定顺序执行：收集控件 → 编码 → 组装请求 → 跟随响应。第一步就会静默丢数据。

浏览器只提交"成功控件"。一条控件要成为成功控件，必须同时满足下列条件：位于这个 `<form>` 内部（或通过 `form="表单id"` 关联到它）、拥有非空 `name`、没有被 `disabled` 禁用也没有处在禁用父级 `<fieldset>` 中、有值或处于勾选状态。任何一条不满足，控件就**完全不出现在请求里**——不是提交空字符串，而是根本不存在。

::: key name 是提交的唯一钥匙
`id` 用于 `label` 关联、CSS 与脚本查找，`name` 用于构造请求的键名，两者完全独立。一个控件可以只有 `id` 没有 `name`，页面上一切正常，就是提交不上。排查"字段丢了"的第一步永远是看有没有 `name`。
:::

### 同名控件产生数组

同一个 `name` 出现多次时，每次出现都产生一条键值对，服务器按同名键收集成数组。这是复选框组与多选下拉框的标准做法，也是"`req.body.tags` 有时是字符串、有时是数组"这个经典后端问题的根源：只勾一项时，多数解析器会把它还原成字符串。

```html title="multi-value.html"
<form action="/api/filters" method="get">
  <label><input type="checkbox" name="tag" value="css">
    CSS</label>
  <label><input type="checkbox" name="tag" value="js">
    JavaScript</label>
  <label><input type="checkbox" name="tag" value="a11y">
    无障碍</label>
  <button type="submit">筛选</button>
</form>
```

勾选两项时查询串是 `?tag=css&tag=a11y`；一项都不勾时 `tag` 键完全不存在。也就是说复选框组无法区分"空数组"与"没有这个参数"，需要严格区分的场合补一个 `<input type="hidden" name="tag" value="">`，或在后端统一兜底。

### 按钮的 name 与 value 会被提交

只有**被用来提交表单的那个按钮**会被提交，其余按钮不参与。若该按钮写了 `name` 与 `value`，这对值也会进入请求，多按钮表单靠它区分用户点了什么动作。

```html title="multi-action.html"
<form action="/api/orders/42" method="post">
  <input type="hidden" name="version" value="7">
  <button type="submit" name="action" value="save">保存草稿</button>
  <button type="submit" name="action" value="pay">去支付</button>
</form>
```

点"去支付"提交的是 `version=7&action=pay`。用 `onclick` 调 `form.submit()` 时**不会带上按钮的 `name`/`value`**：按钮信息属于"用户点了什么"，不属于"表单里有什么"。

### 两种编码格式

`enctype` 决定请求体怎么编码：

| 取值 | 编码方式 | 适用场景 |
| --- | --- | --- |
| `x-www-form-urlencoded` | 键值对百分号编码 | 默认值，纯文本字段 |
| `multipart/form-data` | 每字段独立分段，可带二进制 | 含文件上传的表单 |
| `text/plain` | 键与值用 `=` 连接，不编码 | 仅调试用 |

`application/x-www-form-urlencoded` 把空格编码成 `+`、中文编码成 UTF-8 百分号序列，与 GET 查询串规则一致。`multipart/form-data` 把每个字段装进一处独立的边界分隔段，文件字段还带 `Content-Disposition` 与文件名，因此能承载任意二进制内容。

```text title="multipart 请求体的结构"
--XyZ123
Content-Disposition: form-data; name="title"

季度报表
--XyZ123
Content-Disposition: form-data; name="file";
 filename="report.pdf"
Content-Type: application/pdf

<二进制内容>
--XyZ123--
```

只要表单里有一个 `<input type="file">`，就**必须**用 `multipart/form-data`。用默认编码时提交的只是文件名字符串，接口表现为"上传成功，但文件是 0 字节"。另外，`filename` 是客户端提供的原始名称，可能含路径分隔符或 `..`，服务端必须先取 basename 再做白名单校验。

## 选择类控件

### select、optgroup、option

`<select>` 显示的是选项文本，提交的是 `<option>` 的 `value`；`value` 省略时提交选项文本本身——这就是"页面显示北京、接口却收到 110000"的差别来源。它的几个属性各有分工：

| 属性 | 作用 | 注意事项 |
| --- | --- | --- |
| `multiple` | 允许多选 | 提交为同名多条键值对 |
| `size` | 可见行数 | 大于 1 即渲染为列表框 |
| `required` | 至少选一项 | 配空值占位项才有效 |
| `disabled` | 禁用整个下拉 | 整组值都不会提交 |

`<optgroup>` 只负责分组展示，`label` 必填，组本身不可选。`<option>` 上的 `selected` 是初始选中项，`disabled` 让该项可见但不可选，处在禁用分组里的选项同样不可选、不提交；别把唯一的默认值也设为 `disabled`，否则表单一打开就处于非法状态。`value=""` 的"请选择"占位项让 `required` 真正生效：用户没改过，提交就会失败。

`multiple` 让下拉框可多选（按住 Ctrl 或 Cmd），提交时每个选中项产生一条同名键值对。多选下拉框的交互体验很差，移动端尤其如此，需要多选的场合更常见的是复选框组或带搜索的面板。

```html title="department.html"
<label for="dept">部门</label>
<select id="dept" name="dept" required>
  <option value="">请选择部门</option>
  <optgroup label="研发">
    <option value="fe">前端组</option>
    <option value="be" selected>后端组</option>
  </optgroup>
  <optgroup label="市场">
    <option value="seo">SEO 组</option>
    <option value="brand" disabled>品牌组（暂未开放）</option>
  </optgroup>
</select>

<label for="langs">掌握的语言</label>
<select id="langs" name="lang" multiple size="4">
  <option value="html" selected>HTML</option>
  <option value="css" selected>CSS</option>
  <option value="js">JavaScript</option>
  <option value="ts">TypeScript</option>
</select>
```

`<textarea>` 没有 `value` 属性，初始内容直接写在标签之间；`rows` 与 `cols` 只是初算尺寸，实际大小几乎总由 CSS 决定。它的内容按原样解析，`<br>`、`<b>` 都只是文本，不会变成换行或加粗——内容里的回车在提交时表示成换行符。展示时要保留换行得用 `white-space: pre-wrap`，或用 `textContent` 插入并交给浏览器转义，把用户输入拼进 `innerHTML` 是最常见的 XSS 入口之一。`maxlength` 按 UTF-16 码元计数，表情符号会被算作两个字符。

```html title="feedback.html"
<label for="note">备注</label>
<textarea id="note" name="note" rows="5" maxlength="500"
  placeholder="请描述问题出现的页面与步骤"></textarea>
```

## 按钮、label 与分组

### button 的三种 type

`<button>` 的默认 `type` 是 `submit`，这是最出名的一个问题：在表单里放一个"只用脚本做点什么"的按钮却忘了写 `type="button"`，点下去脚本执行了，表单也被提交了一次，页面刷新、用户输入全丢。

```html title="button-types.html"
<form action="/api/post/42" method="post">
  <label for="comment">评论</label>
  <textarea id="comment" name="comment"></textarea>
  <!-- 错：默认 type 就是 submit -->
  <button id="preview">预览</button>
  <!-- 对：只触发脚本 -->
  <button type="button" id="preview2">预览</button>
  <button type="submit">发布</button>
  <button type="reset">清空</button>
</form>
```

`type="reset"` 把表单恢复成 HTML 里写的初始值，而不是清空：带 `value="默认"` 的输入框重置后就是"默认"。它还会丢弃用户已输入的全部内容，没有二次确认时几乎不该出现。

### label 的两种关联方式

用 `for` 指向控件 `id`，或把控件包在 `<label>` 里，两种方式等价有效。包裹式少写一个 `id`，`for` 方式布局更自由。关联的收益不止"点文字也能聚焦输入框"：读屏把 label 文本当作控件的可访问名称，语音输入用户按名称定位控件，浏览器把它当作自动填充的提示。

```html title="label-ways.html"
<!-- 方式一：for + id -->
<label for="nick">昵称</label>
<input type="text" id="nick" name="nick">
<!-- 方式二：包裹 -->
<label>昵称 <input type="text" name="nick2"></label>
```

一个 `label` 只能关联一个控件；需要多个说明时，用 `label` 描述"叫什么"，用 `aria-describedby` 指向"怎么填"。`<fieldset>` 把相关控件圈成一个整体，`<legend>` 是这组的标题：视觉上未必必要，语义上不可或缺，进入一组单选或复选时读屏会先读出 `legend`，用户才知道这一组在问什么。

```html title="group.html"
<fieldset>
  <legend>通知方式</legend>
  <label><input type="radio" name="notify" value="mail">
    邮件</label>
  <label><input type="radio" name="notify" value="sms">
    短信</label>
</fieldset>

<fieldset disabled>
  <legend>企业版功能</legend>
  <label><input type="text" name="sso"> 单点登录域名</label>
</fieldset>
```

`<fieldset disabled>` 是一个常被低估的工具：一次性禁用内部全部控件，这些控件同时被排除在提交之外、跳过 Tab 焦点。做"未解锁的下一步""无权限的只读区"时，比逐个加 `disabled` 更不易遗漏。

::: danger 同名单选用 div 包起来的代价
用 `<div>` 分组时视觉上还成组，语义上却是一盘散沙：读屏读不出组名，`required` 无法表示"组内必选一项"，用户按 Tab 走一遍不知道漏了哪一组。组名只能由 `<legend>` 提供，`aria-label` 挂到其中一个 `<input>` 上只会给那一项改名。
:::

## 输出与进度类控件

`<output>` 承载表单计算结果，`for` 列出它依赖的控件 `id`。`<progress>` 表示任务的完成程度（有终点），`<meter>` 表示已知范围内的标量读数（仪表，没有终点）。

```html title="quantity.html"
<label for="price">单价</label>
<input type="number" id="price" name="price" value="99" min="0">

<label for="count">数量</label>
<input type="number" id="count" name="count" value="2" min="1">

<output for="price count" id="total">198</output>

<p>网盘容量 <meter id="used" min="0" max="100"
  low="60" high="85" value="72">72%</meter></p>
```

```js title="quantity.js"
const price = document.querySelector('#price');
const count = document.querySelector('#count');
const total = document.querySelector('#total');

function recalc() {
  const sum = Number(price.value) * Number(count.value);
  total.value = Number.isFinite(sum) ? sum.toFixed(2) : '—';
}

[price, count].forEach((el) => el.addEventListener('input', recalc));
```

上传进度是 0 到 100% 的任务，用 `<progress value max>`；磁盘占用率是持续变化的读数，用 `<meter>`。`<progress>` 不写 `value` 表示"不确定进度"，正是等待网络响应时的正确表达。`<datalist>` 的支持已经稳定，主流桌面浏览器都能弹出候选并按输入过滤，但候选框样式不可定制，部分安卓浏览器只显示少量候选，它适合"常见值提示"而不适合"必须从列表中选择"。

::: note 展示控件不提交
`<meter>`、`<progress>`、`<output>` 都是展示控件，不带 `name` 也不会被提交。要把这些读数交给服务器，需要另配隐藏字段，或把可编辑的值改由 `<input type="range">` 承载。
:::

## 原生校验 API

| API | 性质 | 用途 |
| --- | --- | --- |
| `checkValidity()` | 读取 | 返回整体是否合法，并派发 `invalid` |
| `reportValidity()` | 操作 | 不合法时聚焦首个错误项并弹提示 |
| `setCustomValidity(msg)` | 操作 | 设置自定义错误，空串表示清除 |
| `validationMessage` | 读取 | 取当前错误文案，用于自绘提示 |
| `:valid` / `:invalid` | CSS | 按校验状态上样式 |

```js title="validate.js"
const form = document.querySelector('#signup');
const mail = form.elements.email;

// 跨字段：邮箱不得与已注册地址重复
async function checkUnique() {
  const url = '/api/unique?email=' + encodeURIComponent(mail.value);
  const res = await fetch(url);
  const { taken } = await res.json();
  mail.setCustomValidity(taken ? '该邮箱已被注册' : '');
}

mail.addEventListener('blur', checkUnique);

form.addEventListener('submit', (event) => {
  if (!form.checkValidity()) {
    event.preventDefault();
    form.reportValidity();
  }
});

// 需要走完整流程时用 requestSubmit，submit() 会跳过校验与监听器
form.requestSubmit(form.querySelector('[name="action"]'));
```

`setCustomValidity` 设置的非空消息会一直残留到手动清除，最常见的"表单死活提交不了"就是设完忘了用空字符串重置。另一个坑是 `:invalid` 从一开始就匹配：空的必填框在用户还没动手填时就被判为非法，红色边框一进页面就出现。常规做法是改用 `:user-invalid`，或在失焦后才上样式。

`event.preventDefault()` 只取消默认的整页跳转，`submit` 事件照常派发，所以用 `submit` 事件拦截表单再自行用 `fetch` 提交是推荐写法；用按钮的 `click` 事件拦截则要额外处理"在输入框里按回车"的情况。

::: ok 渐进增强的提交路径
把 `<form action method>` 指向可用的服务端地址，再在 `submit` 事件里 `preventDefault()` 改用 `fetch`。脚本挂了表单还能原生提交，脚本正常就是局部更新，两边的体验都保住了。
:::

## 一个完整的筛选表单

下面的后台筛选表单演示了多种控件、分组、同名多值与提交按钮的 `name`/`value`，并用脚本做跨字段校验：

```html title="filters.html"
<form action="/admin/orders" method="get">
  <fieldset>
    <legend>订单筛选</legend>
    <label for="kw">关键词</label>
    <input type="search" id="kw" name="q" enterkeyhint="search"
           placeholder="订单号、收货人">
    <label for="status">状态</label>
    <select id="status" name="status">
      <option value="">全部</option>
      <option value="paid">已付款</option>
      <option value="shipped">已发货</option>
    </select>
    <label for="from">开始日期</label>
    <input type="date" id="from" name="from">
    <label for="to">结束日期</label>
    <input type="date" id="to" name="to"
           aria-describedby="toHint">
    <p id="toHint">留空表示不限。</p>
  </fieldset>

  <fieldset>
    <legend>渠道</legend>
    <label><input type="checkbox" name="channel" value="web">
      网页</label>
    <label><input type="checkbox" name="channel" value="app">
      App</label>
  </fieldset>

  <input type="hidden" name="page" value="1">
  <button type="submit" name="action" value="filter">筛选</button>
  <a href="/admin/orders">清除条件</a>
</form>
```

```js title="filters.js"
const form = document.querySelector('form');
const from = form.elements.from;
const to = form.elements.to;

function syncRange() {
  const bad = from.value && to.value && to.value < from.value;
  to.setCustomValidity(bad ? '结束日期不能早于开始日期' : '');
}

[from, to].forEach((el) => el.addEventListener('input', syncRange));
```

筛选用 `method="get"` 是对的：结果可收藏、可分享、可回退，刷新也不会重复执行写操作。注意别把几十个筛选项全塞进查询串，URL 长度有上限。

## 小结

- 只有"成功控件"才会提交：必须有非空 `name`、未禁用、不在禁用的父级 `fieldset` 中；不满足的控件在请求中完全不存在。
- 同名控件提交时产生多条键值对，服务器要能处理"只有一项"与"一项都没有"两种情况。
- 只有被用来提交的那个按钮，其 `name`/`value` 会进入请求；`form.submit()` 提交时不会带上它。
- `application/x-www-form-urlencoded` 是默认编码，含文件上传时必须改成 `multipart/form-data`，否则只提交文件名。
- `<button>` 的默认 `type` 是 `submit`，只做脚本动作的按钮要显式写 `type="button"`；`fieldset disabled` 可一次排除整组控件。
- `label` 用 `for` + `id` 或包裹式关联，它是可访问名称的来源；同名单选组的组名只能由 `<legend>` 提供。
- `checkValidity()` 读取、`reportValidity()` 聚焦并提示、`setCustomValidity()` 设置自定义错误，后者必须用空字符串清除。
- 需要走完整提交流程时用 `requestSubmit()`；`submit()` 跳过校验与监听器，只适合确知后果的场合。
