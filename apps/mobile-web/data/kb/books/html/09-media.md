页面里嵌入视频、音频或第三方内容，一行标签就能做到；但自动播放被拦、手机流量被吃掉、iframe 拖慢首屏——这些坑只有踩过才知道。这一章讲清楚媒体的写法与边界。

## video 的基本结构

```html title="带字幕与海报的视频"
<video
  src="intro.mp4"
  controls
  width="640"
  height="360"
  poster="intro-poster.jpg"
  preload="metadata">
  你的浏览器不支持 video，可以
  <a href="intro.mp4">下载视频</a>。
</video>
```

| 属性 | 作用 |
| --- | --- |
| `controls` | 显示浏览器原生控件 |
| `poster` | 播放前显示的封面图 |
| `preload` | `none` / `metadata` / `auto` |
| `loop` | 循环播放 |
| `muted` | 静音 |
| `playsinline` | iOS 上内联播放，不自动全屏 |
| `width` / `height` | 预留尺寸，避免抖动 |

::: warn `preload="auto"` 会浪费流量
`auto` 会让浏览器积极下载整个视频，内容包括用户根本不会看的。除了确定是首屏主视频，一律用 `metadata`（只取时长与尺寸）。
:::

## 多格式与字幕轨

```html title="多个源 + 字幕"
<video controls width="640" height="360"
       poster="poster.jpg" playsinline>
  <source src="clip.webm" type="video/webm">
  <source src="clip.mp4" type="video/mp4">

  <track kind="subtitles" src="zh.vtt"
         srclang="zh" label="中文" default>
  <track kind="captions" src="zh-captions.vtt"
         srclang="zh" label="中文（含音效）">
  <track kind="chapters" src="chapters.vtt" srclang="zh">

  你的浏览器不支持 video。
</video>
```

| `<track>` 的 kind | 内容 |
| --- | --- |
| `subtitles` | 翻译字幕（语言与视频不同） |
| `captions` | 含音效描述的字幕（给听障用户） |
| `descriptions` | 画面描述（给视障用户，部分浏览器不支持） |
| `chapters` | 章节导航 |
| `metadata` | 脚本用的元数据 |

```text title="WebVTT 字幕文件格式"
WEBVTT

00:00:00.000 --> 00:00:03.500
第一句话

00:00:03.500 --> 00:00:07.000
第二句话，可以换行
继续这段字幕
```

::: danger 自动播放必须静音
现代浏览器只允许「静音 + playsinline」的视频自动播放。`autoplay` 不加 `muted` 会被直接拦下，且控制台不会明确告诉你原因。需要自动播放一律写 `autoplay muted playsinline`，并明确这是用户预期的体验。
:::

## audio

```html title="音频"
<audio controls preload="metadata">
  <source src="podcast.mp3" type="audio/mpeg">
  <source src="podcast.ogg" type="audio/ogg">
  你的浏览器不支持 audio，可以
  <a href="podcast.mp3">下载收听</a>。
</audio>
```

| 场景 | 建议 |
| --- | --- |
| 背景音乐 | 默认静音，用按钮控制 |
| 播客 | `preload="metadata"` + 时长显示 |
| 语音留言 | 播放前先拿到用户授权（麦克风） |

::: note `controls` 不可省略
不加 `controls` 时，视频没有任何播放控制，用户只能靠自定义 UI。除非你在外面写了一套完整的播放器控件（进度条、音量、字幕切换），否则必须加。
:::

## iframe：嵌入第三方页面

```html title="三种常见嵌入"
<!-- 1. 视频（YouTube 官方推荐写法） -->
<iframe
  src="https://www.youtube.com/embed/VIDEO_ID"
  title="产品介绍视频"
  width="560" height="315"
  loading="lazy"
  allow="accelerometer; encrypted-media; picture-in-picture"
  referrerpolicy="strict-origin-when-cross-origin"
  allowfullscreen>
</iframe>

<!-- 2. 地图 -->
<iframe
  src="https://maps.example.com/embed?q=shanghai"
  title="门店位置地图"
  width="600" height="400"
  loading="lazy">
</iframe>

<!-- 3. 内联 HTML 片段（srcdoc） -->
<iframe srcdoc="<p>沙箱里的内容</p>" title="预览"></iframe>
```

| 属性 | 作用 |
| --- | --- |
| `title` | 必填，屏幕阅读器用它描述框架内容 |
| `loading="lazy"` | 进入视口附近才加载 |
| `sandbox` | 限制框架内的能力 |
| `allow` | 授权特定权限（全屏、摄像头、自动播放） |
| `allowfullscreen` | 允许全屏 |
| `referrerpolicy` | 控制 Referer 泄露 |
| `srcdoc` | 直接内联 HTML 源码 |

::: warn iframe 是性能黑洞
每个 iframe 都会加载独立的文档与脚本。首屏放三个第三方 iframe，LCP 基本没救。第三方嵌入一律 `loading="lazy"`，或改成「点击后再加载」的占位图方案。
:::

## sandbox：给不可信内容上锁

```html title="最严格的沙箱"
<iframe
  src="https://untrusted.example.com/widget"
  title="第三方小工具"
  sandbox
  loading="lazy">
</iframe>
```

| sandbox 值 | 允许什么 |
| --- | --- |
| （空，仅 `sandbox`） | 最严格：不能执行脚本、不能提交表单、不能跳转 |
| `allow-scripts` | 允许执行脚本 |
| `allow-same-origin` | 允许访问同源存储与 cookie |
| `allow-forms` | 允许提交表单 |
| `allow-popups` | 允许 `window.open` |
| `allow-fullscreen`（用 `allowfullscreen`） | 允许全屏 |

::: danger `allow-scripts` + `allow-same-origin` 等于没沙箱
两者同时开启时，框架内的脚本可以访问父页面的同源资源，等于绕过了沙箱。除非内容确实来自你自己的域，否则不要同时给。
:::

## 点击后再加载

```html title="懒加载占位图方案"
<link rel="stylesheet" href="yt.css">

<div class="video-embed" data-id="VIDEO_ID">
  <button type="button">
    <img src="thumbnail.jpg" alt="播放产品介绍视频">
  </button>
</div>

<script>
document.querySelectorAll(".video-embed").forEach((box) => {
  box.querySelector("button").addEventListener("click", () => {
    const id = box.dataset.id;
    const iframe = document.createElement("iframe");
    iframe.src = `https://www.youtube.com/embed/${id}?autoplay=1`;
    iframe.title = "产品介绍视频";
    iframe.allow = "autoplay; encrypted-media; picture-in-picture";
    iframe.allowFullscreen = true;
    box.replaceChildren(iframe);
  });
});
</script>
```

::: tip 「点击加载」是三方嵌入的标准做法
首屏只放一张缩略图（几十 KB），点击后才创建 iframe。这样首屏不会被第三方脚本拖累，也避免了一进入页面就加载用户根本不看的视频。
:::

## 多媒体可访问性清单

| 内容 | 做到 |
| --- | --- |
| 视频 | 提供字幕（`track kind="captions"`） |
| 语音类音频 | 提供文字稿 |
| 自动播放 | 默认静音，且提供暂停按钮 |
| 纯装饰视频 | `muted autoplay loop`，且不承载信息 |
| 闪烁内容 | 每秒不超过 3 次闪烁 |
| iframe | 必须有 `title` |

::: danger 没字幕的视频对听障用户等于空白
`track` 字幕不只是「多语言」需求，它是无障碍要求。有旁白、对话的音频内容都应当提供文字稿或字幕。
:::

## 小结

- `preload="metadata"` 是默认选择，`auto` 会浪费流量。
- 自动播放必须同时写 `muted` 与 `playsinline`，否则会被浏览器拦截。
- 多格式用 `<source>`，字幕用 `<track>`，字幕文件是 `.vtt`。
- iframe 必须写 `title`，第三方嵌入一律 `loading="lazy"`。
- `sandbox` 里同时给 `allow-scripts` 与 `allow-same-origin` 等于没锁。
- 「点击后再加载」是嵌入视频与地图的推荐做法。
- 有语音内容的媒体必须提供字幕或文字稿，这是无障碍要求。
- 闪烁与自动播放都要考虑光敏性癫痫与前庭功能障碍用户。
