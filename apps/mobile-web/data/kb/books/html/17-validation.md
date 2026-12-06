代码在 Chrome 上正常、在 Safari 上错位、在某个旧版浏览器上样式全丢——这类问题几乎每个项目都会遇到。HTML 的排查有一套相对固定的方法。

## 校验：先排除结构问题

```bash title="三种校验"
# 1. 在线（官方）
# https://validator.w3.org/

# 2. 命令行
npx html-validate "src/**/*.html"

# 3. 编辑器插件
# HTMLHint / W3C Web Validator
```

```text title="最常见的五类校验错误"
① Element div not allowed as child of element p
② Duplicate attribute / Duplicate ID
③ The element button must not appear as a descendant of a
④ An img element must have an alt attribute
⑤ Bad value ... for attribute href
```

| 错误 | 说明 |
| --- | --- |
| 嵌套错误 | `p` 里放块级元素、`a` 里放 `a` |
| 重复 id | 必须全页唯一 |
| 缺少必需属性 | `img` 的 `alt`、`iframe` 的 `title` |
| 属性值非法 | `type` 写了不认识的值 |
| 未闭合元素 | 影响后续结构 |

::: tip 用 DOM 检查嵌套错误
浏览器会自动修复错误嵌套，所以源码里的错误在 Elements 面板里已经看不出来。判断方式是：写 `<p><div>x</div></p>`，看 Elements 里 `p` 是否被自动拆开——如果自动拆了，说明源码确实不合法。
:::

## 兼容性查询

```text title="确认特性可用范围"
caniuse.com          特性 × 浏览器版本矩阵
MDN                  "Browser compatibility" 表格
Baseline             官方分级：Widely available / Newly available
```

| 兼容级别 | 含义 |
| --- | --- |
| Baseline Widely available | 主流浏览器均支持 30 个月以上 |
| Baseline Newly available | 各大浏览器都支持，但还不满 30 个月 |
| 有限支持 | 部分浏览器或版本缺失 |

```js title="特性检测比 UA 判断可靠"
if ("showModal" in HTMLDialogElement.prototype) {
  dialog.showModal();
} else {
  fallbackDialog();
}

// CSS 特性检测
if (CSS.supports("display", "grid")) {
  // 用 grid
}
```

::: danger 不要用 UA 判断浏览器
User-Agent 字符串可以被伪装、被精简、被改写。判断「能不能用某个 API」永远用特性检测（`in`、`typeof`、`CSS.supports`），而不是判断浏览器名字。
:::

## 渐进增强与优雅降级

```html title="渐进增强：基础功能先成立"
<details>
  <summary>查看详情</summary>
  <p>这里是详细内容。</p>
</details>
```

| 策略 | 思路 |
| --- | --- |
| 渐进增强 | 先做最基础的 HTML，再用 CSS/JS 增强 |
| 优雅降级 | 先做完整版，再为旧环境降级 |

```html title="表单的原生校验 + JS 增强"
<form novalidate>
  <label for="email">邮箱</label>
  <input id="email" name="email" type="email" required>
  <button>订阅</button>
</form>

<script>
const form = document.querySelector("form");
form.addEventListener("submit", async (e) => {
  e.preventDefault();
  if (!form.reportValidity()) return;   // 用原生校验
  await submit(form);                    // 再走自定义流程
});
</script>
```

::: note 没有 JS 也要能用
表单能提交、链接能跳转、内容能读到——这是基线。JS 负责的是更顺滑的体验，而不是唯一通路。
:::

## 解析规则：浏览器很宽容

```html title="错误写法与浏览器实际行为"
<!-- 源码：p 里放 div -->
<p>文字<div>块</div></p>

<!-- 浏览器实际构造：p 被自动闭合 -->
<p>文字</p><div>块</div><p></p>

<!-- 源码：table 缺 tbody -->
<table><tr><td>x</td></tr></table>

<!-- 浏览器实际构造：自动插入 tbody -->
<table><tbody><tr><td>x</td></tr></tbody></table>
```

| 容错行为 | 后果 |
| --- | --- |
| 自动闭合标签 | CSS 选择器与实际结构不一致 |
| 自动插入 `tbody` | 直接选 `table > tr` 会失效 |
| 忽略未知属性 | 拼写错误静默失效 |
| 移动错位元素 | 布局与预期完全不同 |

::: warn 容错是「能显示」不是「正确」
浏览器会把错误 HTML 修补成能渲染的结构，但修补的结果可能与你的 CSS 和 JS 预期不一致。这就是「本地看着正常，上线后布局崩了」的常见原因。
:::

## 常见布局问题排查

| 现象 | 原因 | 修法 |
| --- | --- | --- |
| 手机出现横向滚动条 | 固定宽度或宽表格 | `max-width: 100%`、表格加滚动容器 |
| 图片把父元素撑宽 | 缺 `max-width: 100%` | 给 `img` 加 `max-width: 100%; height: auto` |
| 元素重叠 | 定位与 `z-index` | 检查 `position` 与层叠上下文 |
| 高度塌陷 | 浮动未清除 | 改用 flex/grid，或 `clearfix` |
| 100vh 在手机上偏大 | 移动端地址栏收起 | 用 `100dvh` |
| 字体导致布局偏移 | 字体加载前后字宽不同 | `font-display: swap` + `size-adjust` |

```css title="常见兜底规则"
img, video, iframe { max-width: 100%; }

:where(html) {
  -webkit-text-size-adjust: 100%;
}

.full-screen {
  min-height: 100dvh;
}
```

## 调试手段

| 手段 | 用途 |
| --- | --- |
| Elements 面板实时改属性 | 验证某个属性是否影响表现 |
| 右键 → Inspect 的「Computed」 | 看最终生效的值与来源 |
| 设备模拟（Ctrl+Shift+M） | 快速切手机视口 |
| `document.querySelectorAll` | 批量统计结构与属性 |
| Lighthouse | 一次性看性能、无障碍、SEO |
| axe DevTools | 专项查可访问性问题 |

```js title="批量检查页面质量"
// 缺 alt 的图片
[...document.images]
  .filter((img) => !img.hasAttribute("alt"))
  .forEach((img) => console.warn("缺 alt", img.src));

// 空链接
[...document.querySelectorAll("a")]
  .filter((a) => !a.textContent.trim() && !a.querySelector("img[alt]"))
  .forEach((a) => console.warn("空链接", a.href));

// 标题层级跳跃
const levels = [...document.querySelectorAll("h1,h2,h3,h4,h5,h6")]
  .map((h) => Number(h.tagName[1]));
levels.forEach((lv, i) => {
  if (i > 0 && lv - levels[i - 1] > 1) {
    console.warn("标题跳跃", levels[i - 1], "→", lv);
  }
});
```

::: tip 在 Console 里跑一遍就是一次轻量审查
上面几段代码能立刻发现漏写 `alt`、空链接、标题跳级这三类最常见问题。把它们存成浏览器片段，每次发版前跑一次。
:::

## 小结

- 先用校验器排除结构错误，浏览器会自动修复，源码里的错在 Elements 里看不出来。
- 兼容性用 caniuse 与 MDN 查，判断能否使用永远用特性检测而不是 UA。
- 渐进增强是基线：没有 JS 也要能提交、能跳转、能阅读。
- 浏览器容错强，但修补结果可能与 CSS/JS 预期不符。
- 手机横向滚动条多半是固定宽度，图片一定要 `max-width: 100%`。
- 移动端整屏高度用 `100dvh`，不要用 `100vh`。
- 用内联脚本批量检查 `alt`、空链接、标题层级，成本低收益高。
- Lighthouse 与 axe DevTools 能一次覆盖性能、无障碍与 SEO 的常见问题。
