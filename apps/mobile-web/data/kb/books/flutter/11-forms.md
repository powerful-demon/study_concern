一个注册页能让新手踩遍 Flutter 交互层的坑：输入框内容不刷新、退出页面后 controller 泄漏、键盘把按钮顶出屏幕、点提交没反应、每次输入都重新校验一遍。这些问题都不难，难的是没意识到它们存在。本章按「输入框 → 焦点 → 表单校验 → 手势 → 动画」的顺序，把交互层真正会用到的部分过一遍。

## TextField 与 TextEditingController

`TextField` 管输入，`TextEditingController` 管输入内容。控制器是可变的可监听对象，能读 `text`、能设置选区、能清空，所以必须在 `State.dispose()` 里 `dispose()` 掉。忘了释放就是内存泄漏，热重载时尤其明显。

```dart title="lib/ui/phone_field.dart"
import 'package:flutter/material.dart';

class PhoneField extends StatefulWidget {
  const PhoneField({super.key, required this.onChanged});

  final ValueChanged<String> onChanged;

  @override
  State<PhoneField> createState() => _PhoneFieldState();
}

class _PhoneFieldState extends State<PhoneField> {
  late final TextEditingController _controller;
  late final FocusNode _focusNode;

  @override
  void initState() {
    super.initState();
    _controller = TextEditingController();
    _focusNode = FocusNode();
    _controller.addListener(_onTextChanged);
  }

  void _onTextChanged() {
    // 需要跟着输入实时变化的部分才重建
    if (mounted) setState(() {});
    widget.onChanged(_controller.text);
  }

  @override
  void dispose() {
    _controller.removeListener(_onTextChanged);
    _controller.dispose();
    _focusNode.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final count = _controller.text.length;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        TextField(
          controller: _controller,
          focusNode: _focusNode,
          keyboardType: TextInputType.phone,
          textInputAction: TextInputAction.next,
          maxLength: 11,
          textCapitalization: TextCapitalization.none,
          decoration: InputDecoration(
            labelText: '手机号',
            hintText: '用于接收验证码',
            prefixIcon: const Icon(Icons.phone_android),
            helperText: '已输入 $count / 11',
            border: const OutlineInputBorder(),
            errorText: count > 0 && count < 11 ? '手机号不足 11 位' : null,
          ),
          onSubmitted: (_) => _focusNode.unfocus(),
        ),
        TextButton(
          onPressed: () {
            _controller.clear();
            _focusNode.requestFocus();
          },
          child: const Text('清空重填'),
        ),
      ],
    );
  }
}
```

常用参数的取舍：

- `keyboardType`：只影响软键盘布局，不做任何校验。数字键盘照样能粘贴非数字，校验只能在 `validator` 或 `inputFormatters` 里做。
- `textInputAction`：决定键盘右下角按键是「下一项」还是「完成」。多字段表单里设 `next`，配合焦点自动跳到下一个。
- `maxLength`：会顺带显示计数器，想隐藏就 `counterText: ''`。注意 `maxLength` 按字符数算，emoji 和中文都算一个。
- `obscureText`：密码框用，切换明文时直接改这个值即可，控件本身会保持光标位置。

`TextEditingController` 是 `ValueListenable<TextEditingValue>`，单纯为了同步文本用 `controller.addListener` 就够了，不必 `setState`。只有校验提示这种依赖外部状态的才需要重建。

::: warn 控制器不要放在 build 里
在 `build()` 里 `TextEditingController()` 会每次重建都新建一个，光标和输入内容都会丢。要么放进 `State` 的字段，要么用 `late final` 在 `initState` 里创建。
:::

## 焦点、键盘与遮挡

点击输入框时，Flutter 把焦点给到对应的 `FocusNode`。输入往下一个字段跳，靠 `FocusScope.of(context).nextFocus()`；整个表单的焦点归属，靠外层 `FocusScope`。

```dart title="lib/ui/login_form_fields.dart"
import 'package:flutter/material.dart';

class LoginFormFields extends StatefulWidget {
  const LoginFormFields({super.key});

  @override
  State<LoginFormFields> createState() => _LoginFormFieldsState();
}

class _LoginFormFieldsState extends State<LoginFormFields> {
  final _emailFocus = FocusNode();
  final _passwordFocus = FocusNode();

  @override
  void dispose() {
    _emailFocus.dispose();
    _passwordFocus.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    // FocusTraversalGroup 限定 Tab 键的遍历顺序
    return FocusTraversalGroup(
      policy: OrderedTraversalPolicy(),
      child: Column(
        children: [
          TextField(
            autofocus: true, // 进入页面直接弹键盘
            focusNode: _emailFocus,
            keyboardType: TextInputType.emailAddress,
            textInputAction: TextInputAction.next,
            decoration: const InputDecoration(labelText: '邮箱'),
            onSubmitted: (_) => _passwordFocus.requestFocus(),
          ),
          TextField(
            focusNode: _passwordFocus,
            obscureText: true,
            textInputAction: TextInputAction.done,
            decoration: const InputDecoration(labelText: '密码'),
            // 收起键盘：交给最近的 FocusScope
            onSubmitted: (_) => FocusScope.of(context).unfocus(),
          ),
        ],
      ),
    );
  }
}
```

- `autofocus: true` 只在页面刚构建时生效，列表里每项都写就会抢焦点。
- `FocusScope.of(context).unfocus()` 收起键盘，比 `Navigator` 切页后的遗留焦点干净。
- `FocusTraversalGroup` 的 `OrderedTraversalPolicy` 让外接键盘的 Tab 顺序跟视觉顺序一致。桌面和 Web 上很关键。
- 键盘遮挡：`Scaffold` 默认 `resizeToAvoidBottomInset: true`，内容区会被压缩。把表单放进 `SingleChildScrollView`，`TextField` 滚动到可见区时才会跟随键盘上移。

```dart title="lib/ui/keyboard_safe_form.dart"
import 'package:flutter/material.dart';

class KeyboardSafeForm extends StatelessWidget {
  const KeyboardSafeForm({super.key});

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      // 需要自己控制整屏布局时才关掉，默认保持 true
      resizeToAvoidBottomInset: true,
      appBar: AppBar(title: const Text('反馈')),
      body: SafeArea(
        child: SingleChildScrollView(
          // 让最后一项也能滚到键盘上方
          padding: EdgeInsets.only(
            left: 16,
            right: 16,
            top: 16,
            bottom: MediaQuery.viewInsetsOf(context).bottom + 16,
          ),
          child: const Column(
            children: [
              TextField(
                maxLines: 5,
                minLines: 3,
                decoration: InputDecoration(
                  labelText: '问题描述',
                  alignLabelWithHint: true,
                ),
              ),
              SizedBox(height: 16),
              SizedBox(
                width: double.infinity,
                child: FilledButton(
                  onPressed: null,
                  child: Text('提交'),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
```

坑在这里：给 `SingleChildScrollView` 的 `padding` 手动加 `viewInsets`，和 `Scaffold` 的 `resizeToAvoidBottomInset` 同时打开，会出现「滚动区已经避开键盘，又额外留白一次」的效果。二选一：要么依赖 `Scaffold` 缩放，要么关掉缩放、自己用 `MediaQuery.viewInsetsOf` 处理。

## Form、TextFormField 与校验

`TextField` 单独用没问题，一旦要做「多个字段一起校验再提交」，就该上 `Form` + `GlobalKey<FormState>` + `TextFormField`。校验规则写在 `validator` 里，返回 `null` 表示通过，返回字符串就是错误提示。

```dart title="lib/ui/register_page.dart"
import 'package:flutter/material.dart';

class RegisterPage extends StatefulWidget {
  const RegisterPage({super.key});

  @override
  State<RegisterPage> createState() => _RegisterPageState();
}

class _RegisterPageState extends State<RegisterPage> {
  final _formKey = GlobalKey<FormState>();
  AutovalidateMode _autoMode = AutovalidateMode.disabled;
  String? _savedEmail;
  bool _submitting = false;

  String? _validateEmail(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) return '邮箱不能为空';
    final ok = RegExp(r'^[\w.+-]+@[\w-]+\.[\w.-]+$').hasMatch(text);
    return ok ? null : '邮箱格式不正确';
  }

  Future<void> _submit() async {
    // 第一次提交前不自动校验，提交失败后再逐字符校验
    if (!_formKey.currentState!.validate()) {
      setState(() => _autoMode = AutovalidateMode.onUserInteraction);
      return;
    }
    _formKey.currentState!.save();
    setState(() => _submitting = true);
    await Future<void>.delayed(const Duration(milliseconds: 600));
    if (!mounted) return;
    setState(() => _submitting = false);
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(content: Text('已提交：$_savedEmail')),
    );
  }

  void _reset() {
    _formKey.currentState!.reset();
    setState(() {
      _autoMode = AutovalidateMode.disabled;
      _savedEmail = null;
    });
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('注册')),
      body: Form(
        key: _formKey,
        autovalidateMode: _autoMode,
        canPop: false,
        onPopInvokedWithResult: (didPop, _) async {
          if (didPop) return;
        },
        child: ListView(
          padding: const EdgeInsets.all(16),
          children: [
            TextFormField(
              decoration: const InputDecoration(labelText: '邮箱'),
              keyboardType: TextInputType.emailAddress,
              textInputAction: TextInputAction.next,
              validator: _validateEmail,
              onSaved: (value) => _savedEmail = value!.trim(),
            ),
            const SizedBox(height: 12),
            TextFormField(
              decoration: const InputDecoration(labelText: '密码'),
              obscureText: true,
              validator: (v) =>
                  (v ?? '').length >= 8 ? null : '至少 8 位',
              onSaved: (_) {},
            ),
            const SizedBox(height: 24),
            FilledButton(
              onPressed: _submitting ? null : _submit,
              child: _submitting
                  ? const SizedBox.square(
                      dimension: 18,
                      child: CircularProgressIndicator(strokeWidth: 2),
                    )
                  : const Text('注册'),
            ),
            TextButton(onPressed: _reset, child: const Text('重置')),
          ],
        ),
      ),
    );
  }
}
```

`AutovalidateMode` 的三种取值，决定了「什么时候报红」：

| 取值 | 行为 | 适用场景 |
| --- | --- | --- |
| `disabled` | 只有 `validate()` 被调用时才校验 | 表单刚打开，避免一进来就满屏红字 |
| `onUserInteraction` | 用户改过某个字段后，该字段开始实时校验 | 第一轮提交失败后的体验最佳 |
| `always` | 每次重新构建都校验 | 字段很少、出错成本高的场景 |

`onSaved` 只在 `save()` 时被调用，适合把多个字段一次性收集成模型。想边输边保存，用 `onChanged`。`reset()` 会清空 `TextFormField` 的值并回到初始状态，但不会重置你放在 `State` 里的其他字段，别以为一个 `reset()` 全搞定。

::: key 校验与提交是两件事
`validate()` 返回 `true` 只代表规则通过，不代表请求成功。提交按钮要单独维护 `_submitting`，否则用户连点三次会发三个请求。把按钮的 `onPressed` 设成 `null` 是最简单的防重入。
:::

## 异步校验与防抖

「用户名是否被占用」这种校验必须请求服务端。直接在 `validator` 里 `await` 是错的：`validator` 是同步签名，返回 `Future<String?>` 会直接编译报错，硬绕过去也会让校验结果和表单状态脱节。

正确做法是拆成两步：同步规则在 `validator` 里，异步检查在外面用防抖触发。

```dart title="lib/ui/username_async_field.dart"
import 'dart:async';

import 'package:flutter/material.dart';

class UsernameAsyncField extends StatefulWidget {
  const UsernameAsyncField({super.key});

  @override
  State<UsernameAsyncField> createState() => _UsernameAsyncFieldState();
}

class _UsernameAsyncFieldState extends State<UsernameAsyncField> {
  final _controller = TextEditingController();
  Timer? _debounce;
  String? _remoteError;
  bool _checking = false;
  int _requestSeq = 0;

  // 模拟服务端：前三个名字已被占用
  Future<bool> _isTaken(String name) async {
    await Future<void>.delayed(const Duration(milliseconds: 300));
    return ['admin', 'root', 'test'].contains(name);
  }

  void _onChanged(String value) {
    _debounce?.cancel();
    setState(() {
      _remoteError = null;
      _checking = false;
    });
    if (value.trim().length < 3) return;

    _debounce = Timer(const Duration(milliseconds: 400), () async {
      final seq = ++_requestSeq;
      setState(() => _checking = true);
      final taken = await _isTaken(value.trim());
      // 只接受最后一次请求的结果，避免旧响应覆盖新输入
      if (!mounted || seq != _requestSeq) return;
      setState(() {
        _checking = false;
        _remoteError = taken ? '该用户名已被占用' : null;
      });
    });
  }

  @override
  void dispose() {
    _debounce?.cancel();
    _requestSeq++;
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return TextField(
      controller: _controller,
      onChanged: _onChanged,
      decoration: InputDecoration(
        labelText: '用户名',
        suffixIcon: _checking
            ? const Padding(
                padding: EdgeInsets.all(12),
                child: SizedBox.square(
                  dimension: 16,
                  child: CircularProgressIndicator(strokeWidth: 2),
                ),
              )
            : null,
        errorText: _remoteError,
      ),
    );
  }
}
```

三个细节决定这段代码是否可靠：

- 防抖：每次输入都 `cancel()` 上一个 `Timer`，只有停止输入 400ms 才发请求。直接每次 `onChanged` 都请求，一个词下来就是十几个请求。
- 防竞态：用递增的 `_requestSeq` 标记请求，响应回来时序号对不上就丢弃。否则「先发的慢响应」会覆盖「后发的快响应」。
- 卸载保护：`await` 之后先判断 `mounted`，再碰 `setState`。

::: danger 不要把异步结果塞回 validator
把服务端结果存在 `State` 里，交给 `InputDecoration.errorText` 显示，比试图从 `validator` 里返回一个 `Future` 可靠得多。异步校验失败时，提交按钮的可用状态要同步更新。
:::

## 手势：点击、长按、拖拽、左滑删除

手势识别从简单到复杂有四个层次：装饰水波纹用 `InkWell`，需要精确的按下 / 抬起时机用 `GestureDetector`，跨控件拖放用 `Draggable` / `DragTarget`，列表项左滑删除用 `Dismissible`。

```dart title="lib/ui/gesture_demo.dart"
import 'package:flutter/material.dart';

class GestureDemo extends StatelessWidget {
  const GestureDemo({super.key});

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('手势')),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          // InkWell：Material 的水波纹 + 无障碍默认支持
          InkWell(
            onTap: () => _toast(context, 'tap'),
            onLongPress: () => _toast(context, 'long press'),
            borderRadius: BorderRadius.circular(12),
            child: const Padding(
              padding: EdgeInsets.all(16),
              child: Text('点我 / 长按我'),
            ),
          ),
          const SizedBox(height: 16),
          // GestureDetector：拿到按下与抬起两个时刻
          GestureDetector(
            onTapDown: (d) => debugPrint('down at ${d.localPosition}'),
            onTapUp: (d) => debugPrint('up at ${d.localPosition}'),
            onLongPress: () => _toast(context, 'gesture long press'),
            child: Container(
              height: 64,
              color: Theme.of(context).colorScheme.secondaryContainer,
              alignment: Alignment.center,
              child: const Text('GestureDetector'),
            ),
          ),
          const SizedBox(height: 16),
          _SwipeToDeleteExample(),
          const SizedBox(height: 16),
          const _DragDropRow(),
        ],
      ),
    );
  }

  void _toast(BuildContext context, String text) {
    ScaffoldMessenger.of(context)
        .showSnackBar(SnackBar(content: Text(text)));
  }
}

class _SwipeToDeleteExample extends StatefulWidget {
  @override
  State<_SwipeToDeleteExample> createState() => _SwipeToDeleteExampleState();
}

class _SwipeToDeleteExampleState extends State<_SwipeToDeleteExample> {
  final _items = List<String>.generate(4, (i) => '条目 ${i + 1}');

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        for (final item in _items)
          Dismissible(
            key: ValueKey(item),
            direction: DismissDirection.endToStart, // 只允许从右往左
            background: Container(
              color: Theme.of(context).colorScheme.errorContainer,
              alignment: Alignment.centerRight,
              padding: const EdgeInsets.only(right: 24),
              child: const Icon(Icons.delete),
            ),
            onDismissed: (_) {
              setState(() => _items.remove(item));
              ScaffoldMessenger.of(context).showSnackBar(
                SnackBar(
                  content: Text('已删除 $item'),
                  action: SnackBarAction(
                    label: '撤销',
                    onPressed: () => setState(() => _items.insert(0, item)),
                  ),
                ),
              );
            },
            child: ListTile(title: Text(item)),
          ),
      ],
    );
  }
}

class _DragDropRow extends StatelessWidget {
  const _DragDropRow();

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        Draggable<String>(
          data: '卡片',
          feedback: const Material(
            elevation: 4,
            child: Padding(
              padding: EdgeInsets.all(12),
              child: Text('卡片'),
            ),
          ),
          child: const Card(child: Padding(
            padding: EdgeInsets.all(12),
            child: Text('拖我'),
          )),
        ),
        const SizedBox(width: 24),
        DragTarget<String>(
          onAcceptWithDetails: (details) {
            ScaffoldMessenger.of(context).showSnackBar(
              SnackBar(content: Text('收到 ${details.data}')),
            );
          },
          builder: (context, candidate, rejected) => Container(
            width: 120,
            height: 64,
            color: candidate.isNotEmpty
                ? Colors.green.shade100
                : Colors.grey.shade200,
            alignment: Alignment.center,
            child: const Text('放这里'),
          ),
        ),
      ],
    );
  }
}
```

- `InkWell` 需要处于 `Material` 之下才有水波纹。如果按钮没有涟漪，多半是被 `Container` 的 `color` 盖住了，换 `Ink` 或 `Material`。
- `onTapDown` 在按下瞬间触发，`onTapUp` 在抬手时触发，`onTapCancel` 在按下后移出区域时触发。想做「按住放大」，用 `onTapDown` / `onTapCancel` 配合一个 `AnimatedScale`。
- `Dismissible` 的 `key` 必须稳定且唯一，用列表下标会删错项。删除不能撤销的产品，在 `confirmDismiss` 里弹确认框再返回 `true` / `false`。
- 拖放只为「一句话理解」：`Draggable` 提供数据，`DragTarget` 接收数据，跨列表拖拽也是这两个。

::: note 手势冲突
`Dismissible` 放在横向 `PageView` 或 `ListView` 里，滑动方向会被外层先吃掉。`direction`、`gestureSettings`，以及外层 `Scrollable` 的滚动方向，要同时考虑。实在冲突，换成 `flutter_slidable` 这类专门组件更省事。
:::

## 动画：隐式、显式与 Hero

动画分两类。**隐式动画**只要属性变了就自动过渡，代码最少；**显式动画**用 `AnimationController` 手动驱动，能做重复、反向、链式组合。

```dart title="lib/ui/implicit_animations.dart"
import 'package:flutter/material.dart';

class ImplicitAnimationDemo extends StatefulWidget {
  const ImplicitAnimationDemo({super.key});

  @override
  State<ImplicitAnimationDemo> createState() =>
      _ImplicitAnimationDemoState();
}

class _ImplicitAnimationDemoState extends State<ImplicitAnimationDemo> {
  bool _expanded = false;
  bool _visible = true;
  int _index = 0;

  static const _labels = ['待支付', '已发货', '已完成'];

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('隐式动画')),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          AnimatedContainer(
            duration: const Duration(milliseconds: 300),
            curve: Curves.easeOutCubic,
            width: _expanded ? 280 : 140,
            height: _expanded ? 160 : 80,
            decoration: BoxDecoration(
              color: _expanded ? Colors.indigo : Colors.indigo.shade200,
              borderRadius: BorderRadius.circular(_expanded ? 24 : 8),
            ),
            alignment: Alignment.center,
            child: const Text(
              'AnimatedContainer',
              style: TextStyle(color: Colors.white),
            ),
          ),
          const SizedBox(height: 16),
          AnimatedOpacity(
            opacity: _visible ? 1 : 0,
            duration: const Duration(milliseconds: 250),
            child: const Text('我会淡入淡出，但始终占位'),
          ),
          const SizedBox(height: 16),
          AnimatedSwitcher(
            duration: const Duration(milliseconds: 250),
            transitionBuilder: (child, animation) => FadeTransition(
              opacity: animation,
              child: ScaleTransition(scale: animation, child: child),
            ),
            child: Chip(
              // key 变了，AnimatedSwitcher 才认为是新内容
              key: ValueKey(_index),
              label: Text(_labels[_index]),
            ),
          ),
          const SizedBox(height: 16),
          Wrap(
            spacing: 8,
            children: [
              FilledButton(
                onPressed: () => setState(() => _expanded = !_expanded),
                child: const Text('容器'),
              ),
              FilledButton(
                onPressed: () => setState(() => _visible = !_visible),
                child: const Text('透明度'),
              ),
              FilledButton(
                onPressed: () => setState(
                  () => _index = (_index + 1) % _labels.length,
                ),
                child: const Text('切换内容'),
              ),
            ],
          ),
        ],
      ),
    );
  }
}
```

隐式动画的三个坑：`AnimatedSwitcher` 的 `child` 必须换 `key` 才会触发切换；`AnimatedOpacity` 只改透明度、不移除占据的空间，要彻底消失用 `Visibility` 或 `AnimatedSwitcher`；`AnimatedContainer` 每次重建都新建 `BoxDecoration` 也不贵，但 `child` 里放很重的子树，动画期间会跟着重建。

显式动画用 `AnimationController` 驱动，靠 `SingleTickerProviderStateMixin` 提供 `vsync`（垂直同步信号）：

```dart title="lib/ui/pulse_button.dart"
import 'package:flutter/material.dart';

class PulseButton extends StatefulWidget {
  const PulseButton({super.key, required this.onPressed});

  final VoidCallback onPressed;

  @override
  State<PulseButton> createState() => _PulseButtonState();
}

class _PulseButtonState extends State<PulseButton>
    with SingleTickerProviderStateMixin {
  late final AnimationController _controller;
  late final Animation<double> _scale;

  @override
  void initState() {
    super.initState();
    _controller = AnimationController(
      vsync: this, // Ticker 跟着页面生命周期自动暂停
      duration: const Duration(milliseconds: 800),
    );
    _scale = Tween<double>(begin: 1, end: 1.12).animate(
      CurvedAnimation(parent: _controller, curve: Curves.easeInOut),
    );
    _controller.repeat(reverse: true);
  }

  @override
  void dispose() {
    _controller.dispose(); // 必须释放，否则 Ticker 泄漏
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    // 只重建依赖动效的那一小块，不重建整页
    return ScaleTransition(
      scale: _scale,
      child: FilledButton(
        onPressed: widget.onPressed,
        child: const Text('开始学习'),
      ),
    );
  }
}
```

`Ticker` 是动画的时钟，每个 tick 回调都对应一次屏幕刷新（60Hz 是 16.6ms 一帧，120Hz 是 8.3ms）。`vsync: this` 把 Ticker 绑定到 `State`，页面不可见时自动暂停，`dispose()` 后自动停止。

动画性能的三条规则：

1. 优先用 `AnimatedBuilder` / `ScaleTransition` 这类只重建子树的写法，不要在 `_controller.addListener(() => setState(() {}))` 里重建整页。
2. 位移和缩放用 `Transform`、`ScaleTransition`，不要每帧改 `Padding` 或 `margin`，后者会触发布局。
3. 动画要有明确时长（150–300ms 是交互反馈的常用区间），同时尊重系统的「减弱动态效果」设置。

**Hero** 用于页面间的共享元素转场：两个页面给同一个逻辑元素设置相同的 `tag`，导航时 Flutter 自动补间位置和尺寸。

```dart title="lib/ui/hero_detail.dart"
import 'package:flutter/material.dart';

class PhotoGrid extends StatelessWidget {
  const PhotoGrid({super.key});

  @override
  Widget build(BuildContext context) {
    return GridView.count(
      crossAxisCount: 3,
      padding: const EdgeInsets.all(8),
      children: [
        for (var i = 0; i < 9; i++)
          GestureDetector(
            onTap: () => Navigator.of(context).push(
              MaterialPageRoute<void>(
                builder: (_) => PhotoDetail(index: i),
              ),
            ),
            child: Hero(
              tag: 'photo-$i',
              child: Container(
                margin: const EdgeInsets.all(4),
                color: Colors.primaries[i % Colors.primaries.length],
              ),
            ),
          ),
      ],
    );
  }
}

class PhotoDetail extends StatelessWidget {
  const PhotoDetail({super.key, required this.index});

  final int index;

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(),
      body: Center(
        child: Hero(
          tag: 'photo-$index',
          child: Container(
            width: 280,
            height: 280,
            color: Colors.primaries[index % Colors.primaries.length],
          ),
        ),
      ),
    );
  }
}
```

在同一条路由里出现两个相同 `tag` 的 `Hero`，运行时会直接抛异常：`There are multiple heroes that share the same tag`。列表里每项的 `tag` 必须带唯一标识，别用常量。

::: tip 何时不该做动画
启动闪屏、列表滚动、表单提交本身已经有感知反馈，再叠一层动画只会拖慢。先保证交互正确、响应及时，再考虑动效。状态驱动的列表增删，用 `AnimatedList` 或隐式动画配合稳定 `key` 实现，比整页过渡更自然。
:::

## 小结

1. `TextEditingController` 和 `FocusNode` 都在 `State` 里创建、在 `dispose()` 里释放，在构建里创建会丢输入和光标。
2. `keyboardType` 只换键盘布局，不做校验；真正的规则写在 `validator` 或 `inputFormatters`。
3. 多字段一起校验用 `Form` + `GlobalKey<FormState>`；`AutovalidateMode` 决定报红时机，「首次提交后」切到 `onUserInteraction` 最舒服。
4. 异步校验不能放进 `validator`，用防抖 + 请求序号丢弃过期响应，结果通过 `errorText` 显示。
5. 键盘遮挡：保持 `resizeToAvoidBottomInset` 为 `true`，表单放进 `SingleChildScrollView`，不要再手动叠一次 `viewInsets` 留白。
6. 点击用 `InkWell`（有水波纹）、长按用 `onLongPress`、左滑删除用 `Dismissible` 且 `key` 必须唯一。
7. 隐式动画少写代码，显式动画能重复和反向；`vsync: this` 让 Ticker 跟页面生命周期对齐，`dispose()` 释放它是硬性要求。
8. 动画只重建该重建的子树，位移缩放走 `Transform` 系而不是改布局参数；`Hero` 的 `tag` 必须全局唯一。
