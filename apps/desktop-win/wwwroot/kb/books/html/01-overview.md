HTML 是浏览器唯一直接理解的描述语言。写了十年代码的人也会在 `<label>` 该怎么配、`<section>` 与 `<div>` 的区别、表单为什么重复提交这些地方卡住。这一章先建立整体认知。

## HTML 是什么

HTML（HyperText Markup Language）用「标签」描述文档的结构与语义：哪里是标题、哪里是段落、哪段是导航、哪个控件接收输入。它不负责长相（CSS），也不负责行为（JS）。

```html title="三种技术各管一件事"
<!doctype html>
<html lang="zh-CN">
<head>
  <meta charset="utf-8">
  <title>商品详情</title>
  <link rel="stylesheet" href="style.css">
</head>
<body>
  <h1>无线耳机</h1>
  <p class="price">¥ 299</p>
  <button id="buy">立即购买</button>
  <script src="app.js" defer></script>
</body>
</html>
```

| 技术 | 职责 | 出问题时 |
| --- | --- | --- |
| HTML | 结构与语义 | 屏幕阅读器读不出、SEO 抓不到 |
| CSS | 外观与布局 | 页面错位、响应式失效 |
| JavaScript | 交互与数据 | 按钮没反应、请求失败 |

::: tip HTML 是「描述」，不是「程序」
HTML 没有变量、没有循环、没有逻辑分支。所有「根据条件显示不同内容」都靠服务端渲染、模板引擎或 JavaScript 生成 HTML。理解这一点，就不会在 HTML 里找「判断语句」。
:::

## 标准与版本

```text title="HTML 的版本演变"
HTML 4.01（1999）        表单、表格、框架流行
XHTML 1.0（2000）        要求严格 XML 语法
HTML5（2014）            语义元素、音视频、表单新类型
Living Standard（2016—）  不再分版本号，持续更新
```

::: note 现在没有「HTML6」
WHATWG 与 W3C 已经合作维护同一份 **HTML Living Standard**，特性持续加入，不再发布带版本号的新标准。日常说的「HTML5 新特性」指的是一批 2014 年前后加入的 API 与元素。
:::

HTML5 带来的主要变化：

| 类别 | 新增内容 |
| --- | --- |
| 语义元素 | `header`、`nav`、`main`、`article`、`section`、`aside`、`footer`、`figure` |
| 表单 | 十几种 `input` 类型、`required`/`pattern` 等原生校验 |
| 多媒体 | `video`、`audio`、`track` |
| 图形 | `canvas`、内联 `svg` |
| 交互 | `details`、`dialog`、`popover` |
| 存储与 API | `localStorage`、`fetch`、`history`、`geolocation` |

## 「语义化」到底解决什么

语义化不是风格偏好，它直接影响三件事：**无障碍**、**搜索引擎**、**可维护性**。

```html title="同一个页面，两种写法"
<!-- 只有外观结构 -->
<div class="top">
  <div class="title">新闻</div>
</div>
<div class="content">
  <div class="item">
    <div class="h">今日头条</div>
    <div class="p">内容摘要……</div>
  </div>
</div>

<!-- 语义结构 -->
<header>
  <h1>新闻</h1>
</header>
<main>
  <article>
    <h2>今日头条</h2>
    <p>内容摘要……</p>
  </article>
</main>
```

| 用户 | 第一种写法 | 第二种写法 |
| --- | --- | --- |
| 屏幕阅读器 | 只能逐个 div 念 | 可跳转到「主内容」「文章」 |
| 搜索引擎 | 不知道重点是标题 | 识别 h1/h2 与正文 |
| 同事维护 | 类名要靠猜 | 结构自解释 |
| 阅读模式 / 打印 | 无法提取正文 | 正常提取 |

::: warn 语义元素不能随便用
`main` 一个页面只能有一个，且不能嵌套在 `article` 里；`section` 应该有标题；`article` 用于「能独立分发的内容」。用错语义比用 `div` 更糟——屏幕阅读器会按错误的结构去导航。
:::

## 几个必须纠正的误解

**「标签必须闭合吗？」** 大多数元素需要闭合，但有一批「空元素」没有闭合标签：`img`、`br`、`hr`、`input`、`meta`、`link`、`source`、`track`、`wbr`。写 `<br>` 或 `<br />` 都可以，XML 风格的斜杠是可选的。

**「能在 HTML 里随便写自定义标签吗？」** 可以写 `<my-card>` 这类自定义元素，但它默认没有任何行为，样式也要自己写。真正的 Web Components 需要注册 JS 类。

**「标题的层级能跳吗？」** 不建议。`h1` 之后直接 `h3` 会让屏幕阅读器用户以为漏了一段内容。层级只表达结构，不要为了字号去选。

**「`<b>` 和 `<strong>` 有区别吗？」** 有。`<strong>` 表示重要性（语义），`<b>` 只是「引起注意」不强调重要性；样式上默认都是粗体，但屏幕阅读器对 `<strong>` 会有语气强调。

## 学习路线

```text title="按投入产出排序"
第 1 周  文档结构、语义化骨架、文本元素
第 2 周  列表与表格、链接与导航
第 3 周  图片、音视频、iframe
第 4 周  表单元素、表单控件、数据提交
第 5 周  交互元素、元数据与 SEO
第 6 周  可访问性与 ARIA、响应式布局
第 7 周  工程化、性能、校验与调试
长期     案例、规范、速查
```

三条建议：

1. **看到任何网站就按 F12 看结构。** 对比「语义写得好」与「div 堆砌」的差别，比读十篇文章有用。
2. **只用键盘走一遍自己的页面。** Tab 能不能到每个按钮、焦点到哪里、弹出的弹窗能不能关，这是可访问性的第一课。
3. **不要用 HTML 调样式。** 觉得 `h3` 太大就用 CSS 改字号，不要换成 `h5` 来「显得小一点」。

## 小结

- HTML 用标签描述结构与语义，CSS 管外观、JS 管行为，三者职责不混。
- 现行标准是持续更新的 HTML Living Standard，没有「HTML6」。
- HTML5 带来了语义元素、表单新类型、音视频与大量新 API。
- 语义化同时改善无障碍、SEO 与可维护性，不是风格问题。
- 语义元素用错比用 `div` 更糟，`main` 唯一且不能嵌进 `article`。
- 空元素没有闭合标签，自定义标签默认没有行为。
- 标题层级表达结构，不要为了字号去跳级。
- 学 HTML 最快的方式是看别人网站的源码，加上只用键盘走一遍自己的页面。
