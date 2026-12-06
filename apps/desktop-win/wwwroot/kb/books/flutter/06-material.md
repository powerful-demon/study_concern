同名组件用 `package:flutter/material.dart`，主题用 `ThemeData`，但很多项目在这里踩了三个坑：主题色变不生效、局部覆盖写成了全局、深色模式没做。这一章先把设计系统讲清楚，再讲组件的选型与自适应。

## 主题体系

Flutter 的主题是一个 **`ThemeData`**，通过 `Theme.of(context)` 向下传递。Material 3（M3）默认开启，颜色来自一套 **ColorScheme** 而不是简单的主色。

```dart title="Material 3 主题"
import 'package:flutter/material.dart';

final lightTheme = ThemeData(
  useMaterial3: true,
  colorScheme: ColorScheme.fromSeed(
    seedColor: const Color(0xFF2563EB),
    brightness: Brightness.light,
  ),
  fontFamily: 'PingFang SC',
);

final darkTheme = ThemeData(
  useMaterial3: true,
  colorScheme: ColorScheme.fromSeed(
    seedColor: const Color(0xFF2563EB),
    brightness: Brightness.dark,
  ),
);
```

```dart title="挂到 MaterialApp"
MaterialApp(
  theme: lightTheme,
  darkTheme: darkTheme,
  themeMode: ThemeMode.system,   // 跟随系统
  home: const HomePage(),
);
```

**`ColorScheme.fromSeed` 会自动生成一整套协调的颜色**（primary、surface、error、onXxx 等）。不要手写 `Color(0xFF...)` 到处用，也不要用 `Colors.blue` 直接当主题色——这样深色模式会一塌糊涂。

| 角色 | 用途 | 建议 |
| --- | --- | --- |
| `primary` | 主按钮、选中态 | 用生成的，不要覆盖 |
| `secondary` | 次要强调 | 点缀 |
| `surface` | 卡片、底栏背景 | 代替写死的白色 |
| `onSurfaceVariant` | 次要文字 | 代替灰色常量 |
| `error` | 错误 | 语义色 |

::: warn 不要写死颜色
`Colors.white`、`Color(0xFFF5F5F5)` 这类值在浅色主题下没问题，一进深色主题就是白底白字。任何颜色都从 `Theme.of(context).colorScheme` 里取。
:::

## 组件主题

全局定制用 `ThemeData` 的组件主题：

```dart title="组件级主题"
FilledButtonThemeData(
  style: FilledButton.styleFrom(
    minimumSize: const Size.fromHeight(48),
    shape: RoundedRectangleBorder(
      borderRadius: BorderRadius.circular(12),
    ),
  ),
),

InputDecorationTheme(
  filled: true,
  border: OutlineInputBorder(borderRadius: BorderRadius.circular(12)),
),
```

局部覆盖用 `Theme` 包裹：

```dart title="局部主题"
Theme(
  data: Theme.of(context).copyWith(
    colorScheme: Theme.of(context).colorScheme.copyWith(
      primary: Colors.deepOrange,
    ),
  ),
  child: const FilledButton(onPressed: null, child: Text('删除')),
);
```

局部覆盖**只影响子树**，适合某个特殊区域；不要用它去「修全局」。

## Material 与 Cupertino

| | Material | Cupertino |
| --- | --- | --- |
| 风格 | Android / Google 设计语言 | iOS 原生观感 |
| 代表 | `Scaffold`、`AppBar`、`FilledButton` | `CupertinoPageScaffold`、`CupertinoButton` |
| 平台适配 | 通用 | 仅当 `Platform.isIOS` 时才用 |
| 推荐 | **默认用 Material** | 只在需要 iOS 细节时插入个别组件 |

::: note Flutter 3.50 的包拆分
从 3.50 起，内置的 `package:flutter/material.dart` 与 `package:flutter/cupertino.dart` **已正式废弃**，改用独立的 `package:material_ui` 与 `package:cupertino_ui`。迁移用 `dart fix --apply --code=migrate_design_widgets`。本文档示例仍以 `flutter/material.dart` 书写，便于与现有资料兼容。
:::

大多数项目「全家 Material + 少量 Cupertino 细节」就够了，比如返回手势、日期选择器。

## 组件选型

Flutter 组件很多，真正每天用的是这些：

| 需求 | 组件 |
| --- | --- |
| 页面骨架 | `Scaffold`、`SafeArea` |
| 顶部导航 | `AppBar`、`SliverAppBar` |
| 列表 | `ListView.builder`、`ListView.separated` |
| 网格 | `GridView.builder` |
| 按钮 | `FilledButton`、`OutlinedButton`、`TextButton`、`IconButton` |
| 输入 | `TextField`、`TextFormField` |
| 选择 | `Switch`、`Checkbox`、`Radio`、`SegmentedButton` |
| 弹层 | `showDialog`、`showModalBottomSheet`、`SnackBar` |
| 加载 | `CircularProgressIndicator`、骨架屏自绘 |

```dart title="列表页"
Scaffold(
  appBar: AppBar(title: const Text('订单')),
  body: ListView.separated(
    itemCount: orders.length,
    separatorBuilder: (_, _) => const Divider(height: 1),
    itemBuilder: (context, i) => ListTile(
      title: Text(orders[i].title),
      subtitle: Text(orders[i].date),
      trailing: Text(orders[i].amount),
      onTap: () => context.push('/orders/${orders[i].id}'),
    ),
  ),
);
```

## 响应式与自适应

这里的两个词要分清：

| 概念 | 含义 | 例子 |
| --- | --- | --- |
| 响应式 | 同一套 UI 随尺寸重排 | 手机单列、平板双列 |
| 自适应 | 随平台换观感 | iOS 用 `CupertinoButton` |

**响应式**用 `LayoutBuilder` 或 `MediaQuery` 判断宽度断点：

```dart title="按宽度切换列数"
LayoutBuilder(
  builder: (context, constraints) {
    final columns = constraints.maxWidth > 900
        ? 4
        : constraints.maxWidth > 600
            ? 3
            : 2;

    return GridView.builder(
      gridDelegate: SliverGridDelegateWithFixedCrossAxisCount(
        crossAxisCount: columns,
        mainAxisSpacing: 12,
        crossAxisSpacing: 12,
      ),
      itemCount: products.length,
      itemBuilder: (_, i) => ProductCard(product: products[i]),
    );
  },
);
```

**自适应**用 `Theme.of(context).platform` 而不是 `dart:io` 的 `Platform`（后者在 Web 上不可用）：

```dart title="按平台切换控件"
final isCupertino = Theme.of(context).platform == TargetPlatform.iOS;

return isCupertino
    ? CupertinoButton(child: const Text('继续'), onPressed: onNext)
    : FilledButton(onPressed: onNext, child: const Text('继续'));
```

## 设计令牌

一个健康的设计系统应该集中管理间距、圆角、字号：

```dart title="lib/theme/tokens.dart"
abstract final class Spacing {
  static const xs = 4.0;
  static const sm = 8.0;
  static const md = 16.0;
  static const lg = 24.0;
  static const xl = 32.0;
}

abstract final class Radius {
  static const card = BorderRadius.all(Radius.circular(12));
}
```

在组件里用 `Spacing.md` 而不是魔法数字 `16`，改设计时改一处，全局一致。

## 深色模式与系统外观

```dart title="跟随系统并支持手动切换"
MaterialApp(
  theme: lightTheme,
  darkTheme: darkTheme,
  themeMode: ThemeMode.system,
  builder: (context, child) {
    // 背景透明区域的系统 UI 样式
    return AnnotatedRegion<SystemUiOverlayStyle>(
      value: Theme.of(context).brightness == Brightness.dark
          ? SystemUiOverlayStyle.light
          : SystemUiOverlayStyle.dark,
      child: child!,
    );
  },
);
```

手动切换时把 `themeMode` 存进状态管理，重启后恢复。

## 小结

- 主题用 `ThemeData` + `ColorScheme.fromSeed`，颜色一律从 `Theme.of(context)` 取；
- 全局定制用组件主题，局部覆盖用 `Theme` 包裹；
- 日常组件以 Material 为主，Cupertino 只在 iOS 细节时插入；
- 响应式靠断点，自适应靠 `Theme.of(context).platform`；
- 设计令牌集中管理间距与圆角，避免魔法数字；
- 深色模式从第一天就要规划；
- 3.50 起 Material/Cupertino 拆成独立包，注意迁移。

下一章讲状态管理：状态到底放在哪。
