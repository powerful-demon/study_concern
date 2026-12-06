HTML 的默认样式很朴素，但正是这份朴素让它容易改：一行 CSS 就能把默认列表变成横排导航，把 `<button>` 变成主按钮。这一章从零搭出响应式布局。

## 从盒模型开始

```css title="统一盒模型"
*,
*::before,
*::after {
  box-sizing: border-box;
}

body {
  margin: 0;
  font-family: system-ui, -apple-system, "Segoe UI",
    "PingFang SC", "Microsoft YaHei", sans-serif;
  line-height: 1.6;
  color: #18181b;
  background: #fff;
}
```

| 属性 | 影响 |
| --- | --- |
| `box-sizing: border-box` | 宽高包含内边距与边框，布局计算直观 |
| `line-height: 1.6` | 中文正文的可读区间 |
| `system-ui` | 使用系统字体，加载零成本 |

::: tip 先用 reset，再谈样式
浏览器默认样式（`margin`、列表符号、按钮外观）各不相同。开头统一处理一遍，后面所有布局都不用再和默认样式打架。
:::

## 移动优先与视口

```html title="必须有的视口声明"
<meta name="viewport"
      content="width=device-width, initial-scale=1">
```

```css title="移动优先的媒体查询"
/* 默认样式就是手机样式 */
.cards {
  display: grid;
  gap: 16px;
  grid-template-columns: 1fr;
}

/* 平板及以上 */
@media (min-width: 640px) {
  .cards {
    grid-template-columns: repeat(2, 1fr);
  }
}

/* 桌面 */
@media (min-width: 1024px) {
  .cards {
    grid-template-columns: repeat(3, 1fr);
  }
}
```

::: warn 不要写 `maximum-scale=1`
`user-scalable=no` 或 `maximum-scale=1` 会禁止用户缩放，低视力用户无法放大阅读，这是明确的无障碍缺陷。
:::

## Flexbox：一维排列

```html title="页头：左右分布 + 垂直居中"
.site-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
  padding: 12px 20px;
  border-bottom: 1px solid #e7e5e4;
}

.nav {
  display: flex;
  gap: 20px;
  list-style: none;
  margin: 0;
  padding: 0;
}
```

| 属性 | 作用 |
| --- | --- |
| `justify-content` | 主轴对齐（横排时控制左右） |
| `align-items` | 交叉轴对齐（横排时控制上下） |
| `gap` | 子项间距，替代 margin 计算 |
| `flex: 1` | 占满剩余空间 |
| `flex-wrap: wrap` | 空间不足时换行 |

::: note `gap` 比 margin 好
用 `margin-right` 做间距，最后一个元素要写 `:last-child { margin-right: 0 }`。`gap` 自动处理首尾，是现代布局的首选。
:::

## Grid：二维布局

```css title="经典后台布局"
.layout {
  display: grid;
  grid-template-columns: 240px 1fr;
  grid-template-rows: 56px 1fr;
  grid-template-areas:
    "sidebar header"
    "sidebar main";
  min-height: 100vh;
}

.layout > .sidebar { grid-area: sidebar; }
.layout > .header  { grid-area: header; }
.layout > .main    { grid-area: main; overflow: auto; }

/* 手机上侧边栏收起到顶部 */
@media (max-width: 768px) {
  .layout {
    grid-template-columns: 1fr;
    grid-template-areas:
      "header"
      "sidebar"
      "main";
  }
}
```

| 属性 | 作用 |
| --- | --- |
| `grid-template-columns` | 定义列宽 |
| `repeat(auto-fill, minmax(240px, 1fr))` | 自动填充的卡片网格 |
| `grid-template-areas` | 用命名区域描述布局 |
| `place-items` | 同时居中两个轴 |
| `subgrid` | 子网格对齐父网格 |

```css title="自适应卡片网格（最常用的一行）"
.cards {
  display: grid;
  gap: 16px;
  grid-template-columns:
    repeat(auto-fill, minmax(240px, 1fr));
}
```

::: tip 很多「响应式」不需要媒体查询
`repeat(auto-fill, minmax(240px, 1fr))` 会随着容器宽度自动改变列数。只有「布局结构变化」（侧边栏收起、导航换行）才需要媒体查询。
:::

## 排版与可读性

```css title="正文与标题"
:root {
  --measure: 68ch;
}

article > * {
  max-width: var(--measure);
  margin-inline: auto;
}

h1, h2, h3 {
  line-height: 1.25;
  margin-block: 1.2em 0.5em;
}

p {
  margin-block: 0 1em;
}

img {
  max-width: 100%;
  height: auto;
  display: block;
}
```

| 指标 | 建议 |
| --- | --- |
| 正文行宽 | 45–75 个字符（`ch` 单位） |
| 行高 | 1.5–1.8 |
| 字号 | 正文 ≥ 16px |
| 对比度 | 正文 ≥ 4.5:1 |

::: warn 用 `rem` 而不是 `px` 写字号
用户把浏览器默认字号调大时，`px` 不会跟着变，`rem` 会。`font-size: 62.5%` 加 `rem` 的老技巧现在不推荐，直接用默认 `16px` 基准即可。
:::

## 图片与媒体自适应

```css title="不会被撑破的图片"
img, video, canvas, svg {
  max-width: 100%;
  height: auto;
}

/* 宽表格允许横向滚动，而不是撑破布局 */
.prose table {
  display: block;
  overflow-x: auto;
  white-space: nowrap;
}
```

::: danger 溢出的根源通常是固定宽度
`width: 1200px` 的容器、`min-width` 过大的表格、没有 `max-width` 的图片，都会在手机上出现横向滚动条。写布局时默认思考「最窄 320px 时怎么办」。
:::

## 深色模式

```css title="跟随系统 + 手动覆盖"
:root {
  --bg: #fff;
  --text: #18181b;
  --line: #e7e5e4;
}

@media (prefers-color-scheme: dark) {
  :root {
    --bg: #0c0c0e;
    --text: #f4f4f5;
    --line: #26262b;
  }
}

[data-theme="light"] { --bg: #fff; --text: #18181b; --line: #e7e5e4; }

body {
  background: var(--bg);
  color: var(--text);
}
```

```js title="用户手动切换"
const root = document.documentElement;
const saved = localStorage.getItem("theme");
if (saved) root.dataset.theme = saved;

document.querySelector("#toggle").addEventListener("click", () => {
  const next = root.dataset.theme === "dark" ? "light" : "dark";
  root.dataset.theme = next;
  localStorage.setItem("theme", next);
});
```

## 常见布局模板

| 布局 | 关键 CSS |
| --- | --- |
| 居中容器 | `max-width: 1120px; margin-inline: auto` |
| 页脚吸底 | `min-height: 100vh; display: flex; flex-direction: column` + `main { flex: 1 }` |
| 两栏内容 | `grid-template-columns: 1fr 320px` |
| 卡片网格 | `repeat(auto-fill, minmax(240px, 1fr))` |
| 全屏遮罩弹窗 | `position: fixed; inset: 0; display: grid; place-items: center` |

```css title="页脚吸底"
body {
  min-height: 100vh;
  display: flex;
  flex-direction: column;
}

main {
  flex: 1;
}
```

::: key 布局的思考顺序
先问「有哪几块」（结构），再问「窄屏怎么排」（移动优先），最后问「宽屏怎么变」（媒体查询或自动网格）。反过来做，一定会改三遍。
:::

## 容器查询

```css title="按父容器宽度调整，而不是视口"
.card-wrap {
  container-type: inline-size;
}

@container (min-width: 400px) {
  .card {
    display: grid;
    grid-template-columns: 120px 1fr;
  }
}
```

::: note 什么时候用容器查询
同一个卡片组件既要放在窄侧栏、又要放在宽主区域时，媒体查询（按视口）就不合适了。容器查询按「组件自身可用宽度」判断，组件因此真正可复用。
:::

## 小结

- 开头统一 `box-sizing`、字体与行高，后面对付默认样式会轻松很多。
- 移动优先：默认样式按最窄屏幕写，用 `min-width` 逐步增强。
- 一维排列用 Flex，二维布局用 Grid，`gap` 取代 margin 计算。
- `repeat(auto-fill, minmax(...))` 能省掉大部分媒体查询。
- 正文行宽控制在 45–75 字符，字号用 `rem`，对比度至少 4.5:1。
- 溢出的根源多是固定宽度，写布局时先考虑 320px 宽的场景。
- 深色模式用 CSS 变量加 `prefers-color-scheme`，并提供手动切换。
- 组件级响应式用容器查询，视口级适配才用媒体查询。
