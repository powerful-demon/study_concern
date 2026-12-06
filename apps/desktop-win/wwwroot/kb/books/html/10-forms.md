有人输入 `1381234` 就点了提交，服务端只回了"格式错误"，返回时输入框已经清空——一个手机号得重填三遍。这不是后端校验写得不好，而是浏览器从来不知道这一栏要收什么：控件全是 `type="text"`，提交按钮是一个 `onclick` 函数。HTML 表单的能力建立在"声明控件类型"上，丢掉这个前提，校验、键盘、自动填充、读屏全部失效。

## form 的五个提交属性

`<form>` 只负责三件事：收集哪些控件、以什么格式发出去、发到哪里去。真正影响提交的属性只有 `action`、`method`、`enctype`、`target`、`novalidate`。

提交时浏览器按固定顺序处理：收集**有 `name` 且未禁用**的控件，按 `type` 与校验属性逐项检查，校验失败则阻止提交并聚焦第一个不合规控件，最后按 `enctype` 编码后发出请求。

```html title="checkout.html"
<form action="/api/orders" method="post"
      enctype="multipart/form-data" novalidate>
  <!-- 控件写在这里 -->
</form>
```

`action` 是接收地址，省略时提交到当前页面 URL，用户一刷新就会重新提交一次。`method` 不是"发送方式"的差异，而是语义差异：`get` 把数据拼进查询串、可收藏可分享、必须幂等；`post` 把数据放进请求体、用于任何改变服务器状态的操作。

```text title="两种 method 的报文"
GET /search?q=html&page=2 HTTP/1.1
Host: example.com

POST /api/orders HTTP/1.1
Content-Type: application/x-www-form-urlencoded

title=%E8%AE%A2%E5%8D%95&qty=2
```

| 对比项 | `method="get"` | `method="post"` |
| --- | --- | --- |
| 数据位置 | URL 查询串 | 请求体 |
| 长度上限 | 受限，整条 URL 约 2000 字符 | 由服务器决定 |
| 是否幂等 | 必须幂等 | 不要求 |
| 浏览器行为 | 可收藏、可分享 | 刷新触发重提确认 |
| 典型场景 | 搜索、筛选、分页 | 登录、下单、删除 |

`enctype` 只在 `method="post"` 时有意义，默认 `application/x-www-form-urlencoded`；上传文件必须改成 `multipart/form-data`，否则文件控件只提交文件名。`target` 与链接语义相同，取 `_self`、`_blank`、`_parent`、`_top` 或某个 `iframe` 的 `name`。`novalidate` 关闭本次提交的原生校验界面，但控件的 `required`、`pattern` 等属性仍然生效。

::: warn novalidate 不等于放弃校验
加 `novalidate` 后浏览器不再弹气泡、不再阻止提交，但 `required`、`type="email"` 仍决定 `:invalid` 与 `checkValidity()` 的结果，读屏也照旧读出"必填"。表单框架用它接管 UI、继续用原生 API 取状态是正确的用法；指望它替代服务器校验则不是。
:::

## input 的主要类型

同一个 `<input>` 被 `type` 拆成二十多种控件。改 `type` 不是在换外观，而是在换取值、键盘、校验与提交规则。

### 文本与语义类型

`text` 不带任何约束；`password` 只是把显示变成圆点，**不提供加密**，密码仍以明文进入请求体；`search` 在部分浏览器里带清空叉号。`email` 要求形如 `a@b`，`url` 要求可解析成合法 URL，两者校验都很宽松。`tel` **什么都不校验**，它的价值是让移动端弹出拨号键盘，格式要靠 `pattern` 自己约束。

```html title="identity-fields.html"
<label for="username">用户名</label>
<input type="text" id="username" name="username"
       minlength="3" maxlength="20" required>

<label for="pwd">密码</label>
<input type="password" id="pwd" name="password"
       autocomplete="current-password" required>

<label for="mail">邮箱</label>
<input type="email" id="mail" name="email"
       autocomplete="email" required>

<label for="phone">手机号</label>
<input type="tel" id="phone" name="phone" maxlength="11"
       pattern="1[3-9]\d{9}" autocomplete="tel"
       title="11 位大陆手机号，以 1 开头">
```

### 数值、日期与颜色

`number` 只接受合法数字，可用 `min`/`max`/`step` 约束；输入非法时，脚本读到的 `value` 是空字符串，所以金额这类必须精确的值适合它，需要千分位等自由格式的场景反而该用 `text` 配 `inputmode="decimal"`。`range` 是拖动条，永远没有"空"状态，默认从 `min` 开始，适合调节而非填写，因此几乎必须配一个可见的当前值。

日期时间被拆成五种粒度，取值格式固定：

| 类型 | `value` 示例 | 典型用途 |
| --- | --- | --- |
| `date` | `2026-12-05` | 生日、预约日期 |
| `time` | `14:30` | 提醒时间、营业时间 |
| `datetime-local` | `2026-12-05T14:30` | 本地会议时间 |
| `month` | `2026-12` | 账单周期、信用卡有效期 |
| `week` | `2026-W49` | 排班、周报 |

```html title="number-and-datetime.html"
<label for="qty">数量</label>
<input type="number" id="qty" name="qty"
       min="1" max="99" step="1" value="1">

<label for="vol">音量</label>
<input type="range" id="vol" name="volume"
       min="0" max="100" step="5" value="60">
<output for="vol" id="volOut">60</output>

<label for="birthday">出生日期</label>
<input type="date" id="birthday" name="birthday"
       max="2026-12-05">

<label for="meeting">会议时间</label>
<input type="datetime-local" id="meeting" name="meeting">

<label for="renew">续费月份</label>
<input type="month" id="renew" name="renew">

<label for="plan">计划周</label>
<input type="week" id="plan" name="plan">
```

`color` 的值固定是 7 位 `#rrggbb`，没有透明度输入，需要更精细控制时用文本输入配自绘色板。

::: note email 与 url 的校验很宽松
`type="email"` 只检查"有 `@`、两边都有内容"，`a@b` 也能通过；`type="url"` 只检查结构，不检查能不能访问。域名后缀、一次性邮箱、链接可达性，全部要由服务器判断。
:::

::: warn 日期值的时区
`datetime-local` 的 `value` **不带时区**，表示"用户本地的这个时刻"，服务器必须明确按哪个时区解释，否则跨时区用户看到的会议时间会整体偏移。
:::

### 文件

`file` 的 `value` 不能由 HTML 预设，只能由用户选择，提交的也不是控件上的文字而是文件本身。`accept` 过滤可选类型，`multiple` 允许一次多选，`capture` 在移动端直接调起相机（`user` 前置、`environment` 后置）。`accept` 只是筛选器，用户可以切到"所有文件"，类型与大小必须在服务器端再校验。

```html title="upload.html"
<label for="avatar">头像（1 张）</label>
<input type="file" id="avatar" name="avatar"
       accept="image/png,image/jpeg" capture="user">

<label for="photos">作品照片</label>
<input type="file" id="photos" name="photos"
       accept="image/*" multiple
       aria-describedby="photosHint">
<p id="photosHint">最多 9 张，单张不超过 5MB。</p>
```

### checkbox 与 radio

`checkbox` 是独立开关，同一个 `name` 可以出现多次，提交时**每个被勾选项产生一条键值对**，后端据此还原成数组。`value` 不写时默认提交 `"on"`，所以复选框一定要显式写 `value`。

`radio` 靠**相同的 `name`** 分组、组内互斥，每个单选框都要有自己的 `value`，也要有**自己的** `<label>`——用一个文本节点包住整组不算关联，读屏用户聚焦到第二个选项时会听不到这个选项在问什么。

```html title="choices.html"
<fieldset>
  <legend>感兴趣的方向</legend>
  <label><input type="checkbox" name="topic" value="css">
    CSS</label>
  <label><input type="checkbox" name="topic" value="js">
    JavaScript</label>
  <label><input type="checkbox" name="topic" value="a11y">
    无障碍</label>
</fieldset>

<fieldset>
  <legend>使用频次</legend>
  <label><input type="radio" name="freq" value="daily" checked>
    每天</label>
  <label><input type="radio" name="freq" value="weekly">
    每周</label>
</fieldset>
```

### 按钮与隐藏值

`submit` 提交表单，`reset` 把控件恢复成 HTML 里写的初始值，`button` 什么都不做、只留给脚本。三者外观一致、行为完全不同，按钮文字必须能预判结果；`reset` 常被误当成"取消"，对填了半屏的用户几乎等于数据丢失。`image` 用图片当提交按钮并额外提交点击坐标 `x`、`y`，已被 `<button>` 内嵌 `<img alt="...">` 取代。

`hidden` 不渲染、不可聚焦、不参与校验，但**会提交**，适合携带返回地址之类的上下文。它的值一开始可见可改，凡是涉及权限、价格、库存的数据都必须由服务器重新确认。

```html title="buttons.html"
<button type="submit">提交订单</button>
<button type="reset">恢复初始值</button>
<button type="button" id="saveDraft">存为草稿</button>

<input type="hidden" name="next" value="/orders">
```

## 校验与输入体验属性

原生校验是一组属性而不是一段脚本：写对属性，浏览器自己完成"阻止提交、聚焦出错项、显示提示"。

| 属性 | 适用类型 | 作用 |
| --- | --- | --- |
| `required` | 文本、日期、选择、文件 | 值不能为空 |
| `pattern` | 文本类 | 整串匹配该正则 |
| `min` / `max` | 数字、日期、时间 | 数值或时间上下限 |
| `step` | 数字、日期、时间 | 合法值的步长 |
| `minlength` / `maxlength` | 文本类、`textarea` | 字符数上下限 |

`pattern` 默认要求**整串匹配**（等价于 `^(?:pattern)$`），不必自己补首尾锚点。`min`/`max`/`step` 只约束值，不约束输入，金额框里照样能敲出 `10.005`，提交时才被判非法。而 `type` 带来的移动端键盘差异往往比格式校验更有价值：`email` 弹带 `@` 的键盘，`tel` 与 `number` 弹数字键盘，`url` 弹带 `/` 的键盘。

`placeholder` 是占位提示，输入即消失、对比度低、不参与提交。用它代替 `label` 的输入框，在用户填到一半时就无法回忆起这一栏问的是什么，读屏用户也常常只听到一个空输入框。

`autocomplete` 是收益最高、使用率最低的属性，取值来自标准列表：

| 取值 | 含义 | 常见控件 |
| --- | --- | --- |
| `name` / `email` / `tel` | 姓名、邮箱、电话 | 收货人、联系方式 |
| `current-password` | 登录密码 | 登录页 |
| `new-password` | 新密码 | 注册页、改密页 |
| `one-time-code` | 短信验证码 | 验证码输入 |
| `postal-code`、`street-address` | 地址 | 收货地址 |
| `off` | 不要自动填充 | 极少需要 |

注册页与改密页的密码框必须写 `new-password`，写成 `current-password` 或 `off` 会让浏览器反复询问保存密码、拒绝生成强密码。`one-time-code` 让 iOS Safari 与部分安卓浏览器直接从短信提取验证码，几乎零成本。

`inputmode` 覆盖软键盘布局而不改变数据类型（`numeric`、`decimal`、`tel`、`email`、`url`、`search`、`none`），`enterkeyhint` 决定回车键的文案与图标（`next`、`done`、`go`、`search`、`send`）。最后一项用 `done`、中间项用 `next`、筛选框用 `search`，与用户直觉一致。

```html title="mobile-hints.html"
<label for="amount">金额</label>
<input id="amount" name="amount"
       inputmode="decimal" enterkeyhint="next">

<label for="sms">验证码</label>
<input id="sms" name="code" autocomplete="one-time-code"
       inputmode="numeric" maxlength="6"
       enterkeyhint="done">
```

`list` 把输入框与 `<datalist>` 关联，提供"可输入也可选择"的候选值，适合城市、标签这类"有常用值但不穷举"的场景。候选界面由浏览器决定、样式几乎不可控，不能替代带搜索与键盘导航的自定义下拉框。`multiple` 在 `email` 上允许逗号分隔多个地址，在 `file` 上允许多选文件。

```html title="datalist.html"
<label for="city">城市</label>
<input type="text" id="city" name="city" list="cities">
<datalist id="cities">
  <option value="北京"></option>
  <option value="上海"></option>
  <option value="广州"></option>
</datalist>
```

`readonly` 与 `disabled` 都让控件"不能改"，但只有 `readonly` 还属于表单：它可聚焦、可复制、**会被提交**、参与校验；`disabled` 跳过 Tab，**不提交**。所以"需要这个值出现在请求里"时不要用 `disabled`。

::: ok 三段式校验
HTML 属性负责常见规则与即时反馈，JavaScript 负责跨字段规则（两次密码一致、结束日期晚于开始日期），服务器负责最终校验。前两层出错只影响体验，最后一层出错就是数据事故。
:::

## 完整的注册表单

把上面所有规则拼成一个可以直接交付的注册页：`fieldset` 分组、每项都有可见 `label`、关键字段配好 `autocomplete` 与 `inputmode`，密码用脚本做跨字段一致性校验。

```html title="register.html"
<form action="/api/register" method="post" novalidate>
  <h2>创建账号</h2>

  <fieldset>
    <legend>账号信息</legend>

    <label for="regName">用户名</label>
    <input id="regName" name="username" type="text"
           autocomplete="username" required
           minlength="3" maxlength="20"
           pattern="[a-zA-Z][a-zA-Z0-9_]{2,19}"
           aria-describedby="regNameHint">
    <p id="regNameHint">3–20 位，以字母开头。</p>

    <label for="regMail">邮箱</label>
    <input id="regMail" name="email" type="email"
           autocomplete="email" inputmode="email" required>

    <label for="regPwd">密码</label>
    <input id="regPwd" name="password" type="password"
           autocomplete="new-password" required minlength="10">

    <label for="regPwd2">确认密码</label>
    <input id="regPwd2" name="passwordConfirm" type="password"
           autocomplete="new-password" required minlength="10">
  </fieldset>

  <fieldset>
    <legend>个人资料</legend>

    <label for="regAvatar">头像</label>
    <input id="regAvatar" name="avatar" type="file"
           accept="image/png,image/jpeg" capture="user">

    <label for="regBirth">生日</label>
    <input id="regBirth" name="birthday" type="date"
           max="2026-12-05">

    <label for="regPhone">手机号</label>
    <input id="regPhone" name="phone" type="tel"
           autocomplete="tel" pattern="1[3-9]\d{9}"
           maxlength="11" title="11 位大陆手机号">
  </fieldset>

  <label>
    <input type="checkbox" name="agree" value="yes" required>
    我已阅读并同意<a href="/terms">服务条款</a>
  </label>

  <button type="submit">注册</button>
  <button type="reset">恢复初始值</button>
</form>
```

`novalidate` 让脚本接管提示 UI，但校验状态仍来自原生属性：

```js title="register.js"
const form = document.querySelector('form');
const pwd = document.querySelector('#regPwd');
const pwd2 = document.querySelector('#regPwd2');

function checkMatch() {
  const bad = pwd2.value !== '' && pwd2.value !== pwd.value;
  pwd2.setCustomValidity(bad ? '两次输入的密码不一致' : '');
}

pwd.addEventListener('input', checkMatch);
pwd2.addEventListener('input', checkMatch);

form.addEventListener('submit', (event) => {
  if (!form.checkValidity()) {
    event.preventDefault();
    form.reportValidity();   // 聚焦第一个错误项并弹出提示
    return;
  }
  // 校验通过，可原生提交或改用 fetch
});
```

`setCustomValidity('')` 是清空自定义错误的唯一方式。一旦设置了非空字符串，控件会一直处于 `:invalid`，直到用空字符串重置——这是"表单永远提交不了"最常见的原因。

## 小结

- `<form>` 只有五个提交属性：`action`、`method`、`enctype`、`target`、`novalidate`，其余行为都在控件与服务器上。
- `get` 必须幂等、适合搜索与筛选，`post` 用于写操作；上传文件必须配 `enctype="multipart/form-data"`。
- `type` 同时决定校验、软键盘与提交值的格式，不要一律用 `text` 兜底；`tel` 不校验格式，需自配 `pattern`。
- 同名 `checkbox` 提交时产生多条键值对，`radio` 靠相同 `name` 分组，每项都要有自己的 `value` 与 `label`。
- `placeholder` 不能代替 `label`，补充说明用 `aria-describedby` 指向可见提示。
- `autocomplete`、`inputmode`、`enterkeyhint` 决定了移动端能否一次填对，注册页密码必须用 `new-password`。
- `readonly` 可聚焦、会提交；`disabled` 跳过聚焦且**不提交**，需要值进入请求时不要用它。
- `setCustomValidity` 设置后必须用空字符串清除，否则表单会永久停留在非法状态。
