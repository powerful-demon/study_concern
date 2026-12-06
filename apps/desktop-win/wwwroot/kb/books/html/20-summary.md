这一章是查漏补缺用的：常用元素与属性速查、表单类型对照、可访问性检查清单。写代码时能直接对照。

## 常用元素速查

| 元素 | 用途 |
| --- | --- |
| `html` `head` `body` | 文档三根 |
| `title` `meta` `link` | 元数据 |
| `header` `nav` `main` | 页面骨架 |
| `article` `section` `aside` `footer` | 内容分区 |
| `h1`–`h6` | 标题层级 |
| `p` `br` `hr` | 段落、换行、分隔 |
| `ul` `ol` `li` `dl` `dt` `dd` | 列表 |
| `a` | 链接 |
| `img` `picture` `figure` `figcaption` | 图片与图注 |
| `video` `audio` `track` | 音视频 |
| `table` `thead` `tbody` `tfoot` `tr` `th` `td` `caption` | 表格 |
| `form` `input` `select` `textarea` `button` `label` | 表单 |
| `fieldset` `legend` `datalist` `output` | 表单分组与辅助 |
| `details` `summary` `dialog` | 交互 |
| `span` `div` | 无语义容器 |
| `pre` `code` `kbd` `samp` | 代码 |
| `strong` `em` `mark` `small` `sub` `sup` | 文本语义 |
| `time` `abbr` `cite` `blockquote` `q` | 引用与时间 |
| `iframe` `canvas` `svg` | 嵌入与图形 |
| `template` `slot` | 模板与插槽 |

```html title="最小正确骨架"
<!doctype html>
<html lang="zh-CN">
<head>
  <meta charset="utf-8">
  <meta name="viewport"
        content="width=device-width, initial-scale=1">
  <title>页面标题</title>
  <meta name="description" content="一句话描述。">
</head>
<body>
  <main>
    <h1>页面标题</h1>
  </main>
</body>
</html>
```

## 全局属性

| 属性 | 作用 |
| --- | --- |
| `id` | 唯一标识，可做锚点与 `for` 关联 |
| `class` | 样式与行为挂钩 |
| `style` | 行内样式（少用） |
| `title` | 悬停提示（不能当 label） |
| `hidden` | 隐藏元素（不渲染） |
| `tabindex` | 键盘焦点顺序 |
| `lang` | 内容语言 |
| `dir` | 文字方向 `ltr`/`rtl` |
| `contenteditable` | 可编辑区域 |
| `draggable` | 可拖拽 |
| `data-*` | 自定义数据 |
| `aria-*` | 可访问性 |
| `role` | 语义角色 |

::: warn `title` 不能替代说明
`title` 的提示需要鼠标悬停才出现，触屏与键盘用户看不到。需要说明就用可见文本或 `aria-describedby`。
:::

## 表单类型对照

| `type` | 用途 | 移动端键盘 |
| --- | --- | --- |
| `text` | 单行文本 | 普通 |
| `password` | 密码 | 普通 |
| `email` | 邮箱 | 带 @ |
| `url` | 网址 | 带 / |
| `tel` | 电话 | 数字 |
| `number` | 数字（带步进器） | 数字 |
| `range` | 滑块 | — |
| `search` | 搜索 | 带搜索键 |
| `date` | 日期 | 日期选择 |
| `time` | 时间 | 时间选择 |
| `datetime-local` | 日期时间 | — |
| `month` `week` | 年月 / 年周 | — |
| `color` | 颜色 | 取色器 |
| `file` | 文件 | 相册/文件 |
| `checkbox` | 复选 | — |
| `radio` | 单选 | — |
| `hidden` | 隐藏字段 | — |
| `submit` `reset` `button` | 按钮 | — |

```html title="表单属性速查"
<input type="text" name="q" required minlength="2"
       maxlength="50" pattern="[a-zA-Z0-9]+"
       placeholder="仅限字母数字"
       autocomplete="off" inputmode="text">

<input type="email" name="email"
       autocomplete="email" required>

<input type="password" name="password"
       autocomplete="new-password" minlength="8" required>

<input type="file" name="avatar" accept="image/*"
       capture="user">

<input type="number" name="age" min="18" max="120"
       step="1" inputmode="numeric">
```

## meta 清单

| meta | 作用 |
| --- | --- |
| `charset="utf-8"` | 编码，必须最前 |
| `viewport` | 移动端视口 |
| `description` | 搜索结果摘要 |
| `robots` | 索引与爬取控制 |
| `theme-color` | 浏览器工具栏颜色 |
| `og:title` `og:image` | 社交卡片 |
| `format-detection` | 关闭号码自动识别 |

```html title="常用 meta"
<meta charset="utf-8">
<meta name="viewport"
      content="width=device-width, initial-scale=1">
<meta name="description" content="页面摘要。">
<meta name="theme-color" content="#2563eb">
<meta name="format-detection" content="telephone=no">
<meta property="og:title" content="标题">
<meta property="og:image" content="https://example.com/og.jpg">
```

## 可访问性检查清单

```text title="发布前逐条核对"
结构
  □ 每页只有一个 h1，标题不跳级
  □ 有 header / nav / main / footer 地标
  □ main 只有一个
  □ 有 skip 链接能跳到正文

文本
  □ 正文对比度 ≥ 4.5:1
  □ 不用颜色单独传达信息

图片与媒体
  □ 每张 img 有 alt（装饰图写 alt=""）
  □ 视频有字幕轨
  □ 自动播放且静音，并能暂停

表单
  □ 每个控件有 label
  □ 单选/复选组用 fieldset + legend
  □ 错误提示与 aria-describedby 关联
  □ 只用键盘能完成提交

交互
  □ 所有点击都能用键盘触发
  □ 焦点可见（不要去掉 :focus-visible）
  □ 弹窗打开后焦点进入，关闭后回到触发元素

其它
  □ iframe 有 title
  □ 不禁止缩放（无 user-scalable=no）
  □ 触摸目标 ≥ 44×44px
```

::: tip 最快的自检方式
拔掉鼠标，只用 Tab 与 Enter 走一遍核心流程。如果中途卡住、看不到焦点、或者关不掉弹窗，那就是可访问性问题——这一遍比读十条规范都有效。
:::

## HTML5 特性索引

| 特性 | 元素或属性 |
| --- | --- |
| 语义结构 | `header` `nav` `main` `article` `section` `aside` `footer` `figure` |
| 表单增强 | 新 `input` 类型、`required` `pattern` `datalist` `output` |
| 多媒体 | `video` `audio` `track` `source` |
| 图形 | `canvas`、内联 `svg` |
| 交互 | `details` `summary` `dialog` `popover` |
| 数据属性 | `data-*` |
| 模板 | `template` `slot` |
| 加载优化 | `loading="lazy"` `fetchpriority` `rel="preload"` |
| 存储与 API | `localStorage` `sessionStorage` `fetch` `history` `geolocation` |

## 一页速记

```text title="最容易忘的点"
charset 必须在最前            否则乱码
viewport 不能少               否则手机上缩成小图
不用 user-scalable=no          禁止缩放是无障碍缺陷
img 必须写 alt                 装饰图写 alt=""
img 要写 width/height          否则布局抖动（CLS）
首屏图不要 loading="lazy"       用 fetchpriority="high"
a 跳转 / button 动作           div 当按钮键盘不可达
target="_blank" 加 rel         防 window.opener 篡改
label 的 for 指向 id           点击文字才能聚焦
同名 radio 才是单选组           配 fieldset + legend
布尔属性只写名字               required 而非 required="true"
宽表格滚动容器要 tabindex="0"   否则键盘滚不了
```

::: key 学 HTML 的终点
不是背完标签，而是能回答三个问题：**这段内容该用什么元素表达**、**能不能只用键盘和读屏软件完成操作**、**这段结构会让搜索引擎理解成什么**。三件事分别对应第 4、14、13 章。
:::

## 小结

- 元素与属性速查表可以当写代码时的手边参考。
- 全局属性里 `title` 不能当说明，`tabindex` 要慎用。
- 表单类型选对能自动获得校验与移动端键盘。
- meta 六项是标配：charset、viewport、description、theme-color、og、robots。
- 可访问性清单按结构、文本、媒体、表单、交互五组核查。
- 最快的自检是拔掉鼠标只用键盘走一遍。
- HTML5 的新特性可以按「结构、表单、媒体、图形、交互、加载」六类记忆。
- 判断代码质量看三件事：元素选得对不对、键盘能不能用、搜索引擎读不读得懂。
