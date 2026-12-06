# apps/mobile-android · 安卓端（v2 才启用）

**首版不做安卓**。v0.7 把它排在 v2，触发条件是「换设备需要同步」或「想给同学用」。

> 现阶段手机端先做了 **离线 PWA**：见 [`apps/mobile-web/`](../mobile-web/README.md) 与 [手机客户端](../../docs/手机客户端.md)；
> 另有一个 **WebView 壳 APK**（复用 PWA 资源、无需服务器）：见 [`apps/mobile-android-apk/`](../mobile-android-apk/README.md)。
> 本目录的 Kotlin + Compose 原生计划保持不变，等 v2 有明确需求时再启用；Web 端导出的数据与阅读器可直接复用。

## 为什么留这个目录

v0.6 的 D8 定了首版只做 Android、不做 iOS；技术栈是 Kotlin + Compose。如果现在删掉，
将来容易忘了这条决策，或者误以为「手机端一直没规划过」。

## 启用前的硬约束（来自 v0.6，已冻结）

- Kotlin + Jetpack Compose，原生写，不用 Flutter/Capacitor 起步（可留退路）；
- 手机端**只做五页**：今日 / 学习 / 题集 / 论文 / 我的；
- 手机端**不跑代码**、不提交判题（P2）；
- 包名 `com.hongjiinn.app`，应用名「红极客栈」；
- 所有文案走 `strings.xml`，中文首发。

## 现在能做的准备（可选，不阻塞）

- 所有 WinUI 界面按「可被 Web 复刻」写（组件化、不依赖独有能力）；
- 数据模型保持平台无关（`docs/领域模型.md` 全部是文本字段）。

> 首版连触屏适配都不做，别在这里花时间。
