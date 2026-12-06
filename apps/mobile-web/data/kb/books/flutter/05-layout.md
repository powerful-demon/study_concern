`Row` 里的文字被截断、`Expanded` 报 `RenderFlex overflowed`、`Container` 设了高度却不生效——布局问题在 Flutter 里占了大半的开发时间，而其中九成原因可以归结为一条规则。这条规则不是口诀式的「玄学」，它有确定的传递方向：**父组件给约束，子组件定尺寸，父组件定位置**。

理解方向的传递之后，`Expanded`、`SizedBox`、`ListView`、`LayoutBuilder` 的行为都能推出来，不需要靠试。

## 一条规则，三个动作

先看一个最小例子：父组件给子组件 `BoxConstraints(minWidth: 0, maxWidth: 360, ...)`，子组件在范围内选一个尺寸（比如文字的自然宽度），父组件再把子组件放到自己计算好的位置。

| 动作 | 谁在做 | 什么决定它 | Flutter 里的对应 |
| --- | --- | --- | --- |
| 给约束 | 父组件 | 自己的尺寸、子组件布局协议 | `BoxConstraints` |
| 定尺寸 | 子组件 | 内容大小、是否拉伸、是否撑满 | `RenderBox.size` |
| 定位置 | 父组件 | 子组件大小与父组件剩余空间 | `parentData.offset` |

一句话的反面例子：开发者常想着「我让子组件变大一点」，于是给子组件设尺寸；但如果父组件给的 `maxWidth` 就那么窄，子组件再想大也大不了。**约束永远优先于子组件的意愿**。

::: key 把约束想成区间
`BoxConstraints(minWidth, maxWidth, minHeight, maxHeight)` 是一个区间。子组件只能在这个区间里挑值。区间是「不可能」的（比如 min 大于 max）时直接 `assert` 失败，这就是 `RenderFlex overflowed` 的来源之一。
:::

## BoxConstraints 与 Unbounded

```text
有效的约束：min <= 期望值 <= max
 0 ────────────────────────── 360   maxWidth
 |- 文字自然宽度 -|                 子组件自己挑
父组件再来一个「拉伸」标志时，子组件取 max

无界（Unbounded）：maxHeight == double.infinity
    滚动容器的高度由内容决定，所以它给孩子的
    是「高度不限」，让孩子想多高就多高
```

常见的三种视角：

- **有限且紧**（`min == max`）：子组件尺寸被锁死，比如 `SizedBox(width: 48)` 外面。
- **有限且松**（`min < max`）：子组件有选择空间，比如大部分 `Column` 的水平方向。
- **无界**（`max == infinity`）：只在滚动方向出现，比如 `ListView` 的垂直方向给子项的是无界高度。

坑在这里：`ListView`、`SingleChildScrollView` 的滚动方向上是无界的，此时放一个 `Expanded` 进去，`Expanded` 会要求「剩余空间」，而剩余空间是无穷大，框架直接抛 `RenderFlex children have non-zero flex but incoming height constraints are unbounded`。同理，`ListView` 里不能放期望「撑满父级」的 Widget，因为它根本不知道父级多高。

## 常用布局 Widget

| Widget | 作用 | 一句话用法 |
| --- | --- | --- |
| `Container` | 组合了 `Padding`、`Align`、`DecoratedBox`、`SizedBox` | 少用，能拆成 `SizedBox`+`Padding`+`DecoratedBox` 就拆 |
| `Padding` | 加内边距 | 只想留白时用它，不要套 `Container` |
| `SizedBox` | 固定宽高，或撑开间距 | `SizedBox(height: 12)` 做间距最划算 |
| `DecoratedBox` | 画背景、边框 | 只画装饰、不改布局时最轻 |
| `Align` | 在约束内对齐子组件 | `Alignment.centerRight` |
| `Center` | `Align` 的 `center` 简写 | 居中 |
| `Row` / `Column` | 一维排列 | 靠 `mainAxis` 与 `crossAxis` 调 |
| `Flex` | 可切换方向的 `Row`/`Column` | 一般直接用 `Row`/`Column` |
| `Wrap` | 一维排列，放不下就换行 | 标签流、标签筛选 |
| `Stack` / `Positioned` | 层叠，可绝对定位 | 悬浮按钮、图片角标 |
| `Expanded` / `Flexible` | 按比例分配主轴剩余空间 | 列表配详情页 |
| `Spacer` | 可伸缩的空白 | 把两侧内容顶到两端 |
| `ListView` / `GridView` | 懒加载滚动列表 | 大数据量必须用 |
| `CustomScrollView` + slivers | 组合多种滚动片段 | 吸顶头、分组列表 |

一个细节：`Container` 本身没有独立的渲染能力，它只是一个语法糖，按参数组合出不同的子 Widget。参数越多，它包出来的层越多，`flutter inspector` 里会看到一长串。只想要一个 `color` 加 `padding` 时，写成 `Container(padding: ..., color: ...)` 已经是最简形式；但只想要背景色，就用 `ColoredBox`。

```dart title="lib/layout/basic_boxes.dart"
import 'package:flutter/widgets.dart';

Widget basicBoxes() {
  return Padding(
    padding: const EdgeInsets.all(16),
    child: DecoratedBox(
      decoration: BoxDecoration(
        color: const Color(0xFFF3F4F6),
        borderRadius: BorderRadius.circular(12),
      ),
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
        child: Row(
          children: [
            const Expanded(child: Text('标题很长的时候会自己折行')),
            const SizedBox(width: 8),
            const Text('12:30'),
          ],
        ),
      ),
    ),
  );
}
```

## Row / Column 的三组参数

`mainAxis` 是排列方向（`Row` 是水平，`Column` 是垂直），`crossAxis` 是垂直方向。三组参数各自解决的问题不同：

- `mainAxisAlignment`：主轴上有剩余空间时怎么分。`start`、`center`、`end`、`spaceBetween`、`spaceAround`、`spaceEvenly`。
- `crossAxisAlignment`：子组件在交叉轴上怎么对齐。`start`、`center`、`end`、`stretch`。
- `mainAxisSize`：主轴方向是否撑满父级。`max`（默认）撑满，`min` 只占内容大小。

溢出（黄黑条纹）几乎总是发生在主轴：子组件总宽大于可用宽度。`Row` 里的文字如果不放在 `Expanded` 或 `Flexible` 里，它会按自然宽度撑开，很快就撞到右边界。

```dart title="lib/layout/overflow_demo.dart"
import 'package:flutter/widgets.dart';

Widget withoutFlex() {
  // 窄屏上会溢出：两个 Text 都按自然宽度排列
  return const Row(
    children: [
      Text('一段比较长的说明文字', overflow: TextOverflow.ellipsis),
      SizedBox(width: 8),
      Text('12:30'),
    ],
  );
}

Widget withFlex() {
  // 正确做法：让可伸缩的内容吃掉剩余空间
  return const Row(
    children: [
      Expanded(
        child: Text(
          '一段比较长的说明文字',
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
        ),
      ),
      SizedBox(width: 8),
      Text('12:30'),
    ],
  );
}
```

::: warn 别用 SingleChildScrollView 包住溢出的 Row
`SingleChildScrollView(scrollDirection: Axis.horizontal)` 能让内容不被截断，但用户永远得横向拖，移动端体验很差。绝大多数溢出应该用 `Expanded` + `maxLines` + `ellipsis` 解决。
:::

## 弹性布局：Expanded、Flexible 与 IntrinsicHeight

`Flexible` 和 `Expanded` 是包含关系：`Expanded` 就是一个 `flex: 1, fit: FlexFit.tight` 的 `Flexible`。

- `Flexible(fit: FlexFit.loose)`：最多分到这么多，可以少要，子组件按自己的自然尺寸。
- `Expanded`（`FlexFit.tight`）：必须占满分配到的空间。

分配规则是**先分固定部分，再按 `flex` 比例分剩余部分**。剩余空间可能为负（内容本身已经超了），这时带 flex 的子组件会被压到 0 甚至溢出。

```dart title="lib/layout/flex_ratios.dart"
import 'package:flutter/widgets.dart';

Widget flexRatios() {
  return const Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      Expanded(flex: 2, child: ColoredBox(color: Color(0xFF60A5FA))),
      SizedBox(height: 8),
      Expanded(flex: 1, child: ColoredBox(color: Color(0xFF93C5FD))),
      SizedBox(height: 8),
      SizedBox(height: 64, child: Text('固定高度')),
    ],
  );
}
```

`IntrinsicHeight` / `IntrinsicWidth` 能让兄弟节点互相参考「自然高度」，实现等高卡片。代价是它要**对子组件多做几轮测量**（先问「你想多高」再算布局），复杂子树里可能变慢。能用 `Row` + `crossAxisAlignment: stretch` 或 `Table` 解决的，不要用 `IntrinsicHeight`。

## 滚动

`SingleChildScrollView` 把子内容整个布局出来，只是加上滚动偏移。子内容一多，内存和首帧时间都会线性增长。`ListView` 是懒加载的，`itemBuilder` 只为可见（及缓冲）区域创建 Widget，所以列表类页面必须用 `ListView`。

| 场景 | 用什么 | 原因 |
| --- | --- | --- |
| 一屏内容稍多、需要滚动 | `SingleChildScrollView` | 简单，全部布局 |
| 长列表、数据来自网络 | `ListView.builder` | 懒加载 |
| 分组列表、吸顶头部 | `CustomScrollView` + slivers | 可组合 |
| 页面内嵌一个可滚动的子页面 | `NestedScrollView` | 外层和内层滚动联动 |
| 下拉刷新 | `RefreshIndicator` | 需要可滚动子组件 |

`CustomScrollView` 用 sliver（滚动片段）拼装页面。`SliverAppBar` 会随着滚动收缩、折叠，是「大图头部 + 吸顶栏」的标准做法。

```dart title="lib/pages/sliver_page.dart"
import 'package:flutter/widgets.dart';

class SliverPage extends StatelessWidget {
  const SliverPage({super.key});

  @override
  Widget build(BuildContext context) {
    return CustomScrollView(
      slivers: [
        const SliverAppBar(
          expandedHeight: 180,
          pinned: true,
          flexibleSpace: FlexibleSpaceBar(
            title: Text('课程详情'),
          ),
        ),
        SliverPadding(
          padding: const EdgeInsets.all(16),
          sliver: SliverList.builder(
            itemCount: 30,
            itemBuilder: (context, index) => SizedBox(
              height: 72,
              child: Text('第 $index 节'),
            ),
          ),
        ),
      ],
    );
  }
}
```

下拉刷新用 `RefreshIndicator` 包住 `ListView` 即可。`onRefresh` 必须返回一个 `Future`，返回后动画才结束。

```dart title="lib/pages/refresh_page.dart"
import 'package:flutter/widgets.dart';

class RefreshPage extends StatelessWidget {
  const RefreshPage({super.key, required this.onRefresh});

  final Future<void> Function() onRefresh;

  @override
  Widget build(BuildContext context) {
    return RefreshIndicator(
      onRefresh: onRefresh,
      child: ListView.builder(
        physics: const AlwaysScrollableScrollPhysics(),
        itemCount: 20,
        itemBuilder: (context, index) =>
            SizedBox(height: 56, child: Text('第 $index 项')),
      ),
    );
  }
}
```

内容不足一屏时 `ListView` 默认不可滚动，`RefreshIndicator` 就没法触发，所以要显式加上 `AlwaysScrollableScrollPhysics`。

`NestedScrollView` 解决的是「页面本身能滚，里面又嵌了一个可滚列表」的冲突：外层头部随内层滚动一起收起，内层滚到顶再继续滚外层，`SliverAppBar` 的内建手势处理会自动接管。代价是它的 API 依赖 `SliverOverlapAbsorber`，嵌套超过一层时很容易出现局部刷新拿不到 `context` 的问题，能不嵌套就不嵌套。

::: note 滚动行为的取舍
`ListView` 和 `CustomScrollView` 默认都使用平台滚动物理（iOS 会橡皮筋回弹）。要统一行为，显式指定 `physics`，比如 `ClampingScrollPhysics`；要保留回弹又要限制范围，用 `BouncingScrollPhysics`。
:::

## 约束传播的五个实战结论

下面几条是日常调试时反复遇到的，记住它们比背 API 有用。

1. **`SizedBox` 在无界约束下无效**，高度只会占用无界区间里的最小值。放进 `ListView` 后 `SizedBox(height: 300)` 可能被忽略，用 `ConstrainedBox` 或直接给 `itemExtent`。
2. **`Container` 没有子组件时撑满父级给的约束**。`Container(color: red)` 在 `Scaffold` 里铺满全屏；而 `Container(height: 100, width: 100)` 有明确尺寸，只画 100×100。
3. **`ListView` 的子项不设尺寸时高度由内容决定**，内容本身没有高度（比如一个空的 `Container`）就会是 0。设 `itemExtent` 能显著提升滚动性能，因为它让框架不用逐个测量。
4. **`Center`、`Align` 在无界方向上不会强制子组件尺寸**，`Center(child: Text('...'))` 放进 `Column` 时会按文字大小收缩，需要撑满时得用 `Expanded` 或 `SizedBox.expand`。
5. **同一帧里父组件的尺寸可能还没定**，这就是 `LayoutBuilder` 只能拿约束不能拿尺寸的原因；需要知道尺寸时，在下一帧读 `context.size`，并先判空。

```dart title="lib/layout/constraints_probe.dart"
import 'package:flutter/widgets.dart';

/// 打印父级给的约束，可用来验证上面的结论。
class ConstraintProbe extends StatelessWidget {
  const ConstraintProbe({super.key, required this.child});

  final Widget child;

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(
      builder: (context, constraints) {
        // ignore: avoid_print
        print('constraints: $constraints');
        return child;
      },
    );
  }
}

Widget unwrappedInScroll() {
  return ListView(
    children: [
      // 这里的 SizedBox 高度是 300，但实际是「区间 300 到无穷」
      ConstraintProbe(child: const SizedBox(height: 300)),
    ],
  );
}
```

## LayoutBuilder 与 MediaQuery

`LayoutBuilder` 在布局阶段把父级给的约束回调出来，适合做**基于可用空间**的响应式；`MediaQuery` 拿的是整个屏幕或窗口的信息，适合做「设备级」适配。两者不要混用：一个内容区的宽度不等于屏幕宽度。

```dart title="lib/pages/responsive_grid.dart"
import 'package:flutter/widgets.dart';

class ResponsiveGrid extends StatelessWidget {
  const ResponsiveGrid({super.key, required this.items});

  final List<String> items;

  @override
  Widget build(BuildContext context) {
    // 只订阅内边距：其他 MediaQuery 属性变化不会触发重建
    final safe = MediaQuery.viewPaddingOf(context);
    return Padding(
      padding: EdgeInsets.fromLTRB(
        16 + safe.left,
        16 + safe.top,
        16 + safe.right,
        16,
      ),
      child: LayoutBuilder(
        builder: (context, constraints) {
          final columns = constraints.maxWidth >= 720
              ? 4
              : constraints.maxWidth >= 480
                  ? 3
                  : 2;
          final width =
              (constraints.maxWidth - 8 * (columns - 1)) / columns;
          return Wrap(
            spacing: 8,
            runSpacing: 8,
            children: [
              for (final item in items)
                SizedBox(
                  width: width,
                  height: width,
                  child: ColoredBox(
                    color: const Color(0xFFE5E7EB),
                    child: Center(child: Text(item)),
                  ),
                ),
            ],
          );
        },
      ),
    );
  }
}
```

坑在这里：`LayoutBuilder` 不能在滚动方向的无界约束下依赖 `maxHeight`，此时 `maxHeight` 是 `double.infinity`，拿去算尺寸会得到 `Infinity`。先判断 `constraints.maxHeight.isFinite`，或者只依赖 `maxWidth`。

`viewPaddingOf` 只订阅屏幕安全区那一个属性；如果只关心有没有遮挡，也可以在 `Padding` 外面套 `SafeArea`，它本来就按 `MediaQuery.padding` 缩进，只是会多包一层 `MediaQuery`。两者选一个即可，别叠加，否则内边距会被加两遍。

::: tip MediaQuery 的正确取法
`MediaQuery.of(context)` 会让当前 Widget 在**任何**属性变化时都重建；`MediaQuery.sizeOf(context)`、`MediaQuery.paddingOf(context)` 只订阅对应属性，性能更好，也是官方推荐写法。Flutter 3.50 起 `MediaQuery.of` 整包取出已经被标记为不推荐用法。
:::

## 小结

- 布局只有一条规则：父组件给约束，子组件定尺寸，父组件定位置；推不出来的情况都可以用这条规则解释。
- `BoxConstraints` 是一个区间，滚动方向上的 `max == infinity` 就是「无界」，`Expanded` 在无界方向必然报错。
- `Row`/`Column` 的溢出几乎都发生在主轴，解法是用 `Expanded`/`Flexible` 让可伸缩内容参与分配。
- `Expanded` 是完全分配（`tight`），`Flexible` 是可以少要（`loose`），`flex` 只作用于剩余空间。
- `IntrinsicHeight` 会多轮测量，除非别无办法，否则不要用。
- 长列表用 `ListView.builder` 而不是 `SingleChildScrollView`，`itemExtent` 能进一步提速。
- `CustomScrollView` + `SliverAppBar` 是吸顶折叠头的标准组合，`RefreshIndicator` 需要可滚动子组件。
- `LayoutBuilder` 看的是父级给的约束，`MediaQuery` 看的是屏幕；用 `sizeOf` 这种细粒度访问器减少重建。
