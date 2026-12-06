Flutter 是自绘渲染，`Semantics` 树不会自动从 DOM 生成，所以无障碍与国际化要主动做。这些能力做得好，应用能覆盖更多用户、通过更多地区审核。

## 语义与屏幕阅读器

Flutter 通过 `Semantics` 把界面信息暴露给 TalkBack / VoiceOver。很多组件已内置语义（`Text`、`IconButton` 的 tooltip），但自绘或图片需要手动补：

```dart title="给图片和自定义按钮加语义"
Image.asset('assets/logo.png', semanticLabel: '公司 Logo');

Semantics(
  button: true,
  label: '收藏',
  child: GestureDetector(
    onTap: onFavorite,
    child: const Icon(Icons.star_border),
  ),
);
```

```dart title="合并与排除"
Semantics(
  container: true,
  explicitChildNodes: false,
  label: '订单 ¥199，已支付',
  child: ExcludeSemantics(
    child: Row(
      children: [const Text('¥199'), const Text('已支付')],
    ),
  ),
);
```

| 属性 | 作用 |
| --- | --- |
| `label` | 朗读的文本 |
| `button` | 标记为按钮 |
| `enabled` | 是否可操作 |
| `hint` | 操作提示 |
| `ExcludeSemantics` | 忽略子树（装饰性元素） |
| `MergeSemantics` | 合并子节点为一个朗读单元 |

## 无障碍检查清单

| 项目 | 要求 |
| --- | --- |
| 对比度 | 正文 4.5:1，大字 3:1 |
| 点击区域 | 至少 48x48 dp |
| 焦点顺序 | 自上而下、逻辑清晰 |
| 动态字号 | 支持系统字号放大 200% 不截断 |
| 颜色不是唯一信息 | 错误状态要带文字或图标 |
| 动画 | 尊重系统「减少动态效果」 |
| 语义完整 | 所有可交互元素有 label |

```dart title="字体缩放与减少动画"
final scale = MediaQuery.textScalerOf(context).scale(1);

return Text(
  '订单详情',
  style: TextStyle(fontSize: 16 * scale),
);

final reduceMotion = MediaQuery.disableAnimationsOf(context);
```

可以用 `flutter run` 加上无障碍检查：DevTools 的「Semantics」面板能看到完整的语义树。

## 国际化

```yaml title="pubspec.yaml"
dependencies:
  flutter:
    sdk: flutter
  flutter_localizations:
    sdk: flutter
  intl: ^0.20.0
```

```yaml title="l10n.yaml"
arb-dir: lib/l10n
template-arb-file: app_en.arb
output-localization-file: app_localizations.dart
```

```json title="lib/l10n/app_zh.arb"
{
  "@@locale": "zh",
  "hello": "你好，{name}",
  "@hello": {
    "placeholders": { "name": { "type": "String" } }
  },
  "itemsCount": "{count, plural, =0{没有订单} other{{count} 个订单}}"
}
```

```bash title="生成本地化"
flutter gen-l10n
```

```dart title="接入 MaterialApp"
MaterialApp(
  localizationsDelegates: AppLocalizations.localizationsDelegates,
  supportedLocales: AppLocalizations.supportedLocales,
  locale: const Locale('zh'),
  home: const HomePage(),
);
```

```dart title="使用文案"
final t = AppLocalizations.of(context)!;
return Text(t.hello('Ada'));
```

| 规则 | 说明 |
| --- | --- |
| 文案全部进 arb | 不要在代码里写死中文 |
| 复数与性别 | 用 ICU 语法，别用字符串拼接 |
| 日期数字 | 用 `intl` 的 `DateFormat` / `NumberFormat` |
| 布局 | 文字变长时用 `Flexible` 与自动换行 |
| RTL | 用 `start`/`end` 而不是 `left`/`right` |

```dart title="RTL 与布局方向"
Padding(
  // 用 start，不要用 left，以支持 RTL
  padding: EdgeInsetsDirectional.only(start: 16),
  child: const Text('hello'),
);
```

## 多端尺寸适配

| 方式 | 用途 |
| --- | --- |
| 断点（`LayoutBuilder`） | 手机/平板/桌面不同列数 |
| `MediaQuery.sizeOf` | 读屏宽高 |
| `SafeArea` | 刘海与手势条 |
| `FractionallySizedBox` | 按比例占宽 |
| `AspectRatio` | 保持图片比例 |

```dart title="安全区 + 断点"
Scaffold(
  body: SafeArea(
    child: LayoutBuilder(
      builder: (context, c) {
        final wide = c.maxWidth >= 840;
        return wide
            ? Row(children: [const SideNav(), const Expanded(child: Content())])
            : const Content();
      },
    ),
  ),
);
```

## 深色模式

```dart title="颜色一律走 ColorScheme"
Container(
  color: Theme.of(context).colorScheme.surfaceContainerHighest,
  child: Text(
    '未读消息',
    style: TextStyle(color: Theme.of(context).colorScheme.onSurfaceVariant),
  ),
);
```

深色模式不需要单独维护一套颜色，只要**不写死十六进制颜色**。

## 小结

- 语义要手动补齐：图片 `semanticLabel`、自绘按钮 `Semantics`；
- 无障碍关注对比度、点击区域、字号放大、颜色非唯一信息；
- 国际化用 arb + `flutter_gen`，复数用 ICU；
- 文案全部进资源文件，日期数字用 `intl`；
- `start`/`end` 代替 `left`/`right` 以支持 RTL；
- 适配靠断点与安全区，不要硬编码尺寸；
- 深色模式的关键是不写死颜色。

下一章讲桌面与 Web 端。
