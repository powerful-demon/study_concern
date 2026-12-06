HTML 不需要编译，用记事本写都能跑。但「能跑」和「改得动」差很远：没有校验、没有格式化、不刷新浏览器，一个标签打歪就能让你查半小时。这一章把工具链配好。

## 编辑器

```text title="推荐 VS Code 插件"
HTML CSS Support          标签与类名补全
HTMLHint                  实时提示 HTML 问题
Prettier                  统一格式化
Live Server               本地预览 + 自动刷新
axe Accessibility Linter  可访问性问题即时提示
```

```json title=".vscode/settings.json"
{
  "editor.formatOnSave": true,
  "editor.defaultFormatter": "esbenp.prettier-vscode",
  "emmet.triggerExpansionOnTab": true,
  "files.associations": { "*.html": "html" }
}
```

::: tip Emmet 是效率核心
输入 `ul>li*3>a` 再按 Tab，会展开成三层列表。常用组合：`div.card>h2+p`、`nav>ul>li*4`、`form>input:email+button`、`table>tr*3>td*2`。熟练之后写结构快三倍以上。
:::

## 本地预览

直接双击 `.html` 文件用 `file://` 协议打开，能看静态页面，但有几件事不正常：需要 `fetch` 的页面被 CORS 拦住、相对路径的模块化脚本加载失败、某些 API 要求安全上下文。

```bash title="起一个本地服务器"
# Python（装了 Python 就有）
python -m http.server 8000

# Node（npx 直接跑，不用安装）
npx serve .

# VS Code 里：右键 → Open with Live Server
```

| 方式 | 适合 |
| --- | --- |
| 双击打开 | 纯静态、无脚本交互 |
| `python -m http.server` | 最省事，任何机器都能跑 |
| Live Server 插件 | 改文件自动刷新 |
| Vite / Next | 已有构建流程的项目 |

::: warn `file://` 与 `http://` 不是一回事
本地文件协议下，`fetch("./data.json")` 会被浏览器当作跨域请求拦掉，ES Module 的 `import` 也常常失败。看到「CORS 错误」先确认是不是直接双击打开的。
:::

## 浏览器开发者工具

DevTools 的 Elements 面板是读 HTML 的主窗口。

| 面板 | 用途 |
| --- | --- |
| Elements | 查看实时 DOM、编辑属性、看盒模型 |
| Console | 执行 JS、看报错、`$0` 取选中元素 |
| Network | 看资源加载、状态码、体积 |
| Lighthouse | 一次性给出性能、无障碍、SEO 评分 |
| Accessibility（侧栏） | 查看元素的可访问性树与计算名称 |

```html title="在 Console 里验证结构"
<!-- 选中元素后可以在 Console 里执行 -->
<!-- $0 表示 Elements 面板当前选中的元素 -->

$0.tagName                 // "SECTION"
$0.closest("main")         // 最近的 main 祖先
document.querySelectorAll("h1").length
document.activeElement     // 当前焦点元素
```

::: tip 用「无障碍树」检查语义
Chrome DevTools 的 Elements → Accessibility 侧栏会显示浏览器实际暴露给屏幕阅读器的角色与名称。如果 `<div class="btn">` 显示的角色是 `generic` 而不是 `button`，就说明它不能被辅助技术识别为按钮。
:::

## 校验：HTML 不允许「差不多就行」

浏览器对错误 HTML 有很强的容错能力，写错了照样显示，但结构可能已经乱掉（例如把 `<p>` 嵌在 `<p>` 里会被自动拆开）。

```bash title="三种校验方式"
# 1. 在线校验（官方）
#    https://validator.w3.org/  粘贴代码或上传文件

# 2. 命令行（装了 npm 之后）
npx html-validate "src/**/*.html"

# 3. VS Code 插件
#    HTMLHint / W3C Web Validator
```

```json title=".htmlvalidate.json"
{
  "extends": ["html-validate:recommended"],
  "rules": {
    "no-inline-style": "warn",
    "require-sri": "off",
    "wcag/h37": "error"
  }
}
```

常见校验错误与含义：

| 报错 | 原因 |
| --- | --- |
| Element `div` not allowed as child of `p` | 块级元素不能放在段落里 |
| Duplicate ID | 页面里 `id` 必须唯一 |
| The `alt` attribute is required | `img` 缺少替代文本 |
| Stray start tag | 多余或未闭合的标签 |

::: danger 浏览器容错会掩盖问题
`<table><tr><td>` 少了 `tbody`、`<ul>` 里放了 `<div>`、`<p>` 嵌套 `<p>`——浏览器会自动「修正」，但你写的 CSS 选择器与屏幕阅读器的理解都会和预期不同。校验器能提前发现这些问题。
:::

## 格式化

```json title=".prettierrc"
{
  "printWidth": 80,
  "tabWidth": 2,
  "htmlWhitespaceSensitivity": "css",
  "singleQuote": false
}
```

| 选项 | 作用 |
| --- | --- |
| `printWidth` | 折行宽度 |
| `htmlWhitespaceSensitivity` | `css` 按 CSS 显示方式决定是否换行 |
| `bracketSameLine` | `>` 是否与最后一个属性同行 |

::: note 不要手调缩进
HTML 的嵌套很深时手动对齐几乎不可能保持。交给格式化工具，团队里统一配置，代码评审时只看语义改动。
:::

## 从静态页到项目

```text title="最小的站点结构"
site/
├── index.html
├── about.html
├── assets/
│   ├── css/
│   ├── js/
│   └── img/
└── favicon.ico
```

```html title="在页面里引用资源"
<link rel="stylesheet" href="assets/css/base.css">
<link rel="icon" href="favicon.ico">
<img src="assets/img/hero.webp" alt="首屏插图">
<script src="assets/js/app.js" defer></script>
```

::: tip 用相对路径，不要用绝对路径
`/assets/css/base.css` 只在网站根目录下有效，把站点放进子目录（如 `example.com/site/`）就全 404。用相对路径 `assets/css/base.css` 在绝大多数场景下更安全。
:::

## 调试流程

| 现象 | 先查什么 |
| --- | --- |
| 样式没生效 | Elements 里选择器有没有被划掉、加载是否 404 |
| 中文乱码 | `meta charset` 是否为 `utf-8` 且在前 |
| 手机端显示挤成一列 | 缺少 `viewport` 的 meta |
| 点击没反应 | Console 有没有报错、元素是否被遮挡 |
| 结构错乱 | 用校验器查标签嵌套 |

## 小结

- HTML 不需要构建，但需要编辑器插件、本地服务器与校验器。
- Emmet 是写结构的效率核心，`ul>li*3` 这类缩写值得花十分钟掌握。
- 用 `python -m http.server` 起本地服务器，避免 `file://` 带来的 CORS 与模块加载问题。
- DevTools 的 Elements 与 Accessibility 侧栏是读结构、查语义的主要工具。
- 浏览器容错很强，写错也显示，所以必须用校验器与 HTMLHint。
- 格式化交给 Prettier 并统一配置，不要手调缩进。
- 资源引用用相对路径，站点放进子目录也不会坏。
- 排查问题时先看 404、`meta charset`、`viewport`、控制台报错这四项。
