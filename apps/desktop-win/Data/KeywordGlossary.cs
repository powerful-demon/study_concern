using System.Text.RegularExpressions;

namespace HongJiInn.Desktop.Data;

/// <summary>
/// v0.11 关键词词表：把「读代码前先懂这几个词」做成可查询的数据。
///
/// 设计取舍：
/// - 每个词只给一句人话解释，不求完整；正文里自然会展开。
/// - <see cref="Aliases"/> 用于在正文/代码里匹配（英文按单词边界、中文按子串），
///   避免 `for` 命中 `format` 这类误报。
/// - 按章分类；阅读器只取与本关正文/示例代码真正相关的词。
/// </summary>
public static class KeywordGlossary
{
    public sealed record KeywordTerm(string Term, string[] Aliases, string Category, string Meaning);

    /// <summary>按章取相关词：先按本关内容命中数排序，再按词表顺序稳定排序。</summary>
    /// <param name="prefer">本章导读手工挑的词：命中时加权，保证「指针深入」先列指针而不是 printf。</param>
    public static List<(KeywordTerm Term, int Count)> Detect(
        string text, string? category, int max = 6, IReadOnlyList<string>? prefer = null)
    {
        var ordered = new List<(KeywordTerm Term, int Count, int Index, double Score)>();
        for (var i = 0; i < All.Length; i++)
        {
            var term = All[i];
            if (category is not null && !string.Equals(term.Category, category, StringComparison.Ordinal))
                continue;
            var count = CountMatches(text, term);
            if (count == 0) continue;

            var score = Weight(term, count);
            if (prefer is not null)
            {
                var rank = -1;
                for (var p = 0; p < prefer.Count; p++)
                {
                    if (!string.Equals(prefer[p], term.Term, StringComparison.Ordinal)) continue;
                    rank = p;
                    break;
                }
                if (rank >= 0) score *= 4.0 + (prefer.Count - rank) * 0.4;
            }
            ordered.Add((term, count, i, score));
        }

        return ordered
            .OrderByDescending(e => e.Score)
            .ThenBy(e => e.Index)
            .Take(max)
            .Select(e => (e.Term, e.Count))
            .ToList();
    }

    /// <summary>在给定词表里按名字精确取词（章节导读手工挑词用）。</summary>
    public static KeywordTerm? Find(string name) =>
        All.FirstOrDefault(t => string.Equals(t.Term, name, StringComparison.Ordinal));

    private static double Weight(KeywordTerm term, int count)
    {
        // 中文术语通常更具体，权重略高；通用语法词（if/for/return）权重低一点，
        // 这样一章里不会前 6 个全是 if/for。
        double baseWeight = term.Term.Any(c => c >= 0x4E00) ? 1.15 : 1.0;
        if (term.Term is "if" or "for" or "while" or "return" or "else" or "循环" or "分支" or "函数")
            baseWeight *= 0.55;
        return count * baseWeight;
    }

    private static int CountMatches(string text, KeywordTerm term)
    {
        var count = 0;
        foreach (var alias in term.Aliases.Append(term.Term))
        {
            if (string.IsNullOrWhiteSpace(alias)) continue;
            if (alias.All(c => c < 128))
            {
                // 英文标识符按单词边界匹配，`->`、`===` 这类符号直接子串匹配
                if (alias.Any(c => !char.IsLetterOrDigit(c) && c != '_'))
                {
                    count += CountOccurrences(text, alias);
                }
                else
                {
                    count += Regex.Matches(text, $@"(?<![A-Za-z0-9_]){Regex.Escape(alias)}(?![A-Za-z0-9_])").Count;
                }
            }
            else
            {
                count += CountOccurrences(text, alias);
            }
        }
        return count;
    }

    private static int CountOccurrences(string text, string needle)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }
        return count;
    }

    public static readonly KeywordTerm[] All =
    [
        // ── C 语言 ─────────────────────────────────────────────
        new("编译", ["gcc", "编译", "链接器"], "c", "把 .c 源码翻译成机器码：预处理 → 编译 → 汇编 → 链接四步，出错阶段不同，提示也不同。"),
        new("#include", ["#include", "头文件"], "c", "预处理指令：把标准库或自己写的头文件内容整段复制进来，所以叫「包含」而不是「导入」。"),
        new("指针", ["指针", "->"], "c", "变量里存的是另一个变量的地址；`*p` 解引用取那个变量的值，`&x` 取 x 的地址。"),
        new("数组", ["数组", "[]"], "c", "一段连续内存，用下标访问；C 不检查越界，数组名在多数场合会退化成指向首元素的指针。"),
        new("字符串", ["字符串", "strlen", "char *"], "c", "以 `'\\0'` 结尾的字符数组；没有长度字段，所以用 `strlen` 数长度、用 `strcmp` 比较。"),
        new("未定义行为", ["未定义行为", "UB", "undefined behavior"], "c", "标准没规定结果的行为（越界、读未初始化变量、有符号溢出）；编译器怎么优化都不能算它的错。"),
        new("函数", ["函数", "return"], "c", "把一段逻辑封装成可复用的名字；声明放头文件、定义放 .c，调用时按值传参。"),
        new("结构体", ["结构体", "struct"], "c", "把多个字段打包成一种新类型；普通变量用 `.` 访问，指针用 `->`。"),
        new("malloc / free", ["malloc", "free", "calloc", "realloc"], "c", "从堆上申请 / 归还内存；忘记 free 会泄漏，free 之后继续用会变成悬垂指针。"),
        new("for", ["for"], "c", "计数循环：先初始化，再判断条件，每轮结束后执行更新；三段都可以省略。"),
        new("while", ["while"], "c", "条件循环：条件为真就重复执行，适合次数不定的场景。"),
        new("if / else", ["if", "else", "switch"], "c", "按条件选择执行路径；`else if` 是从上往下依次判断。"),
        new("printf", ["printf", "%d", "%lld", "%s"], "c", "按格式字符串输出：`%d` 整数、`%lld` long long、`%s` 字符串、`%.2f` 两位小数、`\\n` 换行。"),
        new("scanf", ["scanf", "getchar", "fgets"], "c", "按格式读 stdin；普通变量前面要加 `&`（数组/字符串名本身已是地址，不用加）。"),
        new("整数类型", ["int", "long long", "short", "unsigned"], "c", "`int` 通常 32 位，`long long` 至少 64 位；超过范围的有符号溢出属于未定义行为。"),
        new("类型转换", ["类型转换", "(double)", "(int)"], "c", "把一种类型显式转成另一种；`(double)a / b` 可以避免整数除法把小数截掉。"),
        new("宏", ["#define", "宏"], "c", "预处理阶段的文本替换，没有类型检查；能用 `const` 或函数就别用宏。"),
        new("static", ["static"], "c", "函数内的 static 变量只初始化一次、跨调用保留；文件级 static 把符号限制在本文件。"),
        new("const", ["const"], "c", "承诺不修改这个值；改它编译器会报错，也能让编译器做更好的优化。"),
        new("递归", ["递归"], "c", "函数调用自己；必须有终止条件，否则栈会溢出。"),
        new("文件读写", ["fopen", "fclose", "fread", "fwrite", "fprintf"], "c", "用 `FILE*` 打开文件，读写完 `fclose`；文本模式与二进制模式在 Windows 上换行处理不同。"),
        new("位运算", ["位运算", ">>", "<<"], "c", "直接操作二进制位；常见于标志位、掩码、哈希与压缩。"),
        new("枚举", ["enum"], "c", "给一组整数常量起名字，让代码比魔法数字好读。"),
        new("联合", ["union"], "c", "多个字段共用同一块内存；同一时刻只有一个字段是有效的。"),
        new("函数指针", ["函数指针", "回调"], "c", "指向函数的指针，可以做回调、跳转表；声明时括号位置很关键。"),
        new("assert", ["assert", "断言"], "c", "调试期检查条件，失败就终止；发布版可以用 `NDEBUG` 关掉。"),
        new("gdb", ["gdb", "断点", "调试"], "c", "命令行调试器：断点、单步、查看变量；编译时加 `-g` 才有符号信息。"),
        new("缓冲区", ["缓冲区", "buffer", "overflow"], "c", "临时存放数据的内存；写入超过容量就是缓冲区溢出，C 最危险的错误之一。"),
        new("内存泄漏", ["内存泄漏", "leak"], "c", "申请了内存却没有释放，程序越跑占用越多，最终可能耗尽。"),
        new("复杂度", ["O(n)", "O(log n)", "复杂度"], "c", "衡量算法随规模增长的成本；常见大小：O(1) < O(log n) < O(n) < O(n log n) < O(n²)。"),

        // ── Python ─────────────────────────────────────────────
        new("解释器", ["解释器", "CPython", "python.exe"], "python", "Python 代码由解释器逐行执行；安装包内置的是 CPython 3.12。"),
        new("缩进", ["缩进", "indent"], "python", "Python 用缩进表示代码块，不用大括号；同一块里的缩进必须一致。"),
        new("列表 list", ["列表", "list", "append"], "python", "有序可变容器；`append` 追加、`pop` 弹出、切片取子列表。"),
        new("字典 dict", ["字典", "dict", "键值对"], "python", "键值对哈希表，查找是 O(1)；键必须可哈希（list 不行，tuple 可以）。"),
        new("元组 tuple", ["元组", "tuple"], "python", "不可变的有序序列，常用来一次返回多个值。"),
        new("集合 set", ["集合", "set"], "python", "自动去重、支持交并差；判断 `in` 是 O(1)。"),
        new("切片", ["切片", "[:", "[::"], "python", "`a[start:stop:step]`，左闭右开；`a[::-1]` 是反转。"),
        new("推导式", ["推导式", "comprehension"], "python", "用一行生成列表/字典/集合，例如 `[x*x for x in nums if x > 0]`。"),
        new("生成器", ["生成器", "yield", "generator"], "python", "按需逐个产出值，不一次性占满内存；用 `yield` 或生成器表达式。"),
        new("迭代器", ["迭代器", "iterator", "iter("], "python", "实现 `__iter__` / `__next__` 的对象；`for` 循环背后就是在驱动迭代器。"),
        new("函数 def", ["def ", "函数"], "python", "用 `def` 定义；参数支持默认值、`*args`、`**kwargs`。"),
        new("作用域", ["作用域", "global", "nonlocal"], "python", "函数内赋值默认产生局部变量；要改外层变量得用 `global` / `nonlocal`。"),
        new("类 class", ["class ", "类", "__init__"], "python", "用 `class` 定义对象模板；`__init__` 负责初始化实例。"),
        new("异常", ["异常", "try", "except", "raise"], "python", "错误用异常传递；`try/except/finally` 捕获并收尾。"),
        new("with", ["with ", "上下文管理器"], "python", "`with` 进入/退出时自动清理资源，常用于文件、锁、数据库连接。"),
        new("类型注解", ["类型注解", "typing", ": int", ": str"], "python", "给变量/参数/返回值标类型；运行时不强制，但编辑器和 mypy 能检查。"),
        new("模块与包", ["import ", "from ", "模块", "包"], "python", "一个 `.py` 文件是模块；带 `__init__.py` 的目录是包。"),
        new("标准库", ["标准库", "os.", "sys.", "json.", "re."], "python", "随解释器一起装的模块：os/sys/json/re/math/datetime/collections 等。"),
        new("pandas", ["pandas", "DataFrame", "Series", "pd."], "python", "表格数据处理库；DataFrame 是二维表，Series 是一列，按列做向量化运算。"),
        new("FastAPI", ["FastAPI", "APIRouter", "@app."], "python", "用类型注解描述接口的 Web 框架；Pydantic 负责请求/响应校验，自动生成 OpenAPI 文档。"),
        new("Pydantic", ["Pydantic", "BaseModel", "model_validate"], "python", "用模型类声明数据结构并做校验/序列化；FastAPI 的请求体就是它。"),
        new("虚拟环境", ["虚拟环境", "venv", "pip"], "python", "隔离项目依赖的解释器环境；`python -m venv .venv` 创建。"),
        new("垃圾回收", ["垃圾回收", "GC", "引用计数"], "python", "以引用计数为主、循环垃圾回收为辅；`del` 只是删名字，不一定立刻释放内存。"),
        new("GIL", ["GIL", "全局解释器锁"], "python", "CPython 的全局解释器锁：同一时刻只有一个线程执行字节码，CPU 密集任务要用多进程。"),
        new("async / await", ["async ", "await ", "asyncio"], "python", "事件循环驱动的并发写法，适合 I/O 密集；`await` 处会让出控制权。"),
        new("pytest", ["pytest", "assert"], "python", "测试框架：写 `test_*.py` 函数，用 `assert` 断言，自动发现并运行。"),
        new("装饰器", ["装饰器", "decorator", "@"], "python", "接收函数并返回新函数的可调用对象；`@` 是语法糖。"),
        new("可变默认参数", ["默认参数", "=[]"], "python", "`def f(x=[])` 的默认列表在多次调用间共享，是经典坑；默认值用 None 再新建。"),
        new("深浅拷贝", ["深拷贝", "浅拷贝", "deepcopy", "copy."], "python", "浅拷贝只复制第一层，嵌套对象仍共享；`copy.deepcopy` 递归复制。"),
        new("JSON", ["json.", "json.loads", "json.dumps"], "python", "`json.loads` 把字符串解析成对象，`json.dumps` 反过来；`ensure_ascii=False` 保留中文。"),

        // ── JavaScript ─────────────────────────────────────────
        new("引擎", ["V8", "引擎", "Node.js"], "javascript", "浏览器或 Node.js 里执行 JS 的引擎；安装包内置 Node.js 26，命令行练习直接跑。"),
        new("let / const", ["let ", "const ", "var "], "javascript", "`const` 不能重新绑定，`let` 是块级作用域，`var` 是旧写法的函数作用域 + 变量提升。"),
        new("typeof", ["typeof"], "javascript", "查基本类型；数组要用 `Array.isArray`，`null` 的 typeof 是 'object'（历史遗留）。"),
        new("对象 object", ["对象", "object", "{}"], "javascript", "键值对集合；用 `.` 或 `[]` 访问，键本质是字符串/Symbol。"),
        new("数组 array", ["数组", "Array", ".push(", ".map(", ".filter("], "javascript", "有序列表；`map/filter/reduce` 是函数式处理三件套。"),
        new("函数 function", ["function ", "=>", "箭头函数"], "javascript", "用 `function` 或箭头函数定义；箭头函数没有自己的 `this`。"),
        new("闭包", ["闭包", "closure"], "javascript", "函数记住了定义时所在作用域的变量，即使外层函数已经返回。"),
        new("this", ["this"], "javascript", "由调用方式决定；箭头函数继承外层 `this`，普通函数看是谁调用它。"),
        new("原型", ["原型", "prototype", "__proto__"], "javascript", "对象通过原型链继承属性和方法；`class` 只是它的语法糖。"),
        new("class", ["class ", "extends", "constructor"], "javascript", "基于原型继承的类语法；`constructor` 里初始化实例。"),
        new("模块", ["import ", "export ", "require("], "javascript", "ES Module 用 `import/export`；CommonJS 用 `require/module.exports`。"),
        new("解构", ["解构", "const {", "const ["], "javascript", "一次从对象/数组里取出多个值，例如 `const {a, b} = obj`。"),
        new("Promise", ["Promise", ".then(", ".catch("], "javascript", "表示未来结果的异步对象；`then` 处理成功、`catch` 处理失败。"),
        new("async / await", ["async ", "await "], "javascript", "用同步写法写异步；`await` 等待 Promise，只能在 async 函数里用。"),
        new("事件循环", ["事件循环", "event loop", "setTimeout"], "javascript", "单线程 + 任务队列；同步代码先跑完，再依次处理微任务、宏任务。"),
        new("JSON", ["JSON.parse", "JSON.stringify"], "javascript", "`JSON.parse` 字符串转对象，`JSON.stringify` 对象转字符串。"),
        new("DOM", ["DOM", "document.", "querySelector", "addEventListener"], "javascript", "浏览器把 HTML 解析成文档树；用选择器找元素、监听事件。"),
        new("严格模式", ["use strict", "严格模式"], "javascript", "禁止一些静默错误（给未声明变量赋值等）；ES Module 默认就是严格模式。"),
        new("===", ["===", "!=="], "javascript", "同时比较类型和值；`==` 会做隐式类型转换，容易踩坑。"),
        new("try / catch", ["try {", "catch", "throw"], "javascript", "`throw` 抛错，`try/catch` 捕获，`finally` 收尾。"),
        new("定时器", ["setTimeout", "setInterval"], "javascript", "延迟/周期执行；时间只是最短等待，不保证准时。"),
        new("防抖 / 节流", ["防抖", "节流", "debounce", "throttle"], "javascript", "控制高频事件的触发次数：防抖等停止后再执行，节流按固定间隔执行。"),
        new("TypeScript", ["TypeScript", "tsc", "类型系统"], "javascript", "给 JS 加静态类型的超集，编译后变成普通 JS。"),
        new("Node.js 模块", ["fs.", "http.", "path.", "process."], "javascript", "Node 内置模块：`fs` 读写文件、`http` 起服务、`path` 处理路径、`process` 拿环境与参数。"),
        new("npm", ["npm", "package.json"], "javascript", "Node 包管理器；`package.json` 记录依赖和脚本。"),
        new("构建工具", ["Vite", "Webpack", "打包"], "javascript", "把模块打包/转译、提供开发服务器与热更新。"),
        new("性能", ["重排", "重绘", "性能"], "javascript", "减少强制同步布局、批量改 DOM、把长任务切片，避免阻塞主线程。"),
        new("内存泄漏", ["内存泄漏", "leak"], "javascript", "未解绑的事件监听、长期持有大对象的闭包、未清理的定时器都会让内存只增不减。"),
        new("复杂度", ["O(n)", "O(log n)", "复杂度"], "javascript", "衡量算法随规模增长的成本；JS 里常数因子大，但趋势同样重要。"),

        // ── HTML ───────────────────────────────────────────────
        new("标签", ["标签", "<html>", "<div>", "<span>"], "html", "用尖括号写出的结构单元；成对出现（`<p>...</p>`）或自闭合（`<img />`）。"),
        new("属性", ["属性", "class=", "id=", "href="], "html", "写在开始标签里的配置，如 `class`、`id`、`href`；`data-*` 可以存自定义数据。"),
        new("语义化", ["语义化", "<header>", "<nav>", "<main>", "<article>"], "html", "用能表达含义的标签（header/nav/main/article），让屏幕阅读器、搜索引擎和同事都读得懂。"),
        new("DOM", ["DOM", "文档树"], "html", "浏览器把 HTML 解析成的节点树；JS 通过它增删改页面。"),
        new("表单", ["表单", "<form>", "<input>", "<button>"], "html", "收集用户输入；`name` 决定提交的字段名，`required/pattern` 做原生校验。"),
        new("无障碍", ["无障碍", "a11y", "aria-", "alt="], "html", "让屏幕阅读器、键盘用户也能用：语义标签、`alt`、`label`、`aria-*`。"),
        new("doctype", ["<!doctype", "doctype"], "html", "告诉浏览器用标准模式渲染；写 `<!doctype html>` 就够。"),
        new("meta", ["<meta", "charset", "viewport"], "html", "文档级元信息：字符集、视口、描述、SEO 标签。"),
        new("块级 / 行内", ["块级", "行内", "display"], "html", "块级元素独占一行（div/p），行内元素随文字排（span/a）；最终由 CSS display 决定。"),
        new("链接", ["<a ", "href"], "html", "超链接；`href` 是目标地址，`target=\"_blank\"` 新窗口打开。"),
        new("图片", ["<img", "src=", "alt="], "html", "`src` 指定图片地址，`alt` 是加载失败/读屏时的替代文字。"),
        new("表格", ["<table>", "<tr>", "<td>", "<th>"], "html", "表格数据用 table/thead/tbody/tr/th/td；不要拿表格做页面布局。"),
        new("列表", ["<ul>", "<ol>", "<li>"], "html", "无序列表 ul、有序列表 ol，列表项都是 li。"),
        new("script", ["<script", "defer", "async"], "html", "引入或内联 JS；`defer` 等解析完再按顺序执行，`async` 下载完就执行。"),
        new("iframe", ["<iframe"], "html", "在页面里嵌入另一个页面；注意安全（sandbox）和性能。"),
        new("SEO", ["SEO", "搜索引擎"], "html", "让搜索引擎理解页面：语义标签、title/meta description、结构化数据。"),
        new("HTML Living Standard", ["Living Standard", "HTML5"], "html", "现在的 HTML 不再分版本号，由 WHATWG 持续更新；日常说的 HTML5 指 2014 年前后那批特性。"),
        new("canvas / svg", ["<canvas", "<svg"], "html", "canvas 用像素绘图、适合游戏/图表；svg 是矢量图形、可被 CSS/JS 操作。"),
        new("details / dialog", ["<details>", "<dialog>", "popover"], "html", "原生折叠面板与对话框，少写很多 JS。"),
        new("localStorage", ["localStorage", "sessionStorage"], "html", "浏览器本地存储字符串键值对；同步 API，容量约 5 MB。"),
        new("fetch", ["fetch("], "html", "浏览器发 HTTP 请求的 API，返回 Promise。"),

        // ── Node.js ────────────────────────────────────────────
        new("运行时", ["运行时", "Node.js", "node.exe"], "nodejs", "Node.js 让 JS 脱离浏览器运行在服务端；安装包内置 node.exe。"),
        new("事件循环", ["事件循环", "event loop", "libuv"], "nodejs", "Node 用单线程事件循环 + 线程池处理 I/O；回调/ Promise 在其中排队执行。"),
        new("模块系统", ["require(", "module.exports", "import "], "nodejs", "CommonJS 用 require/exports，ESM 用 import/export；同一个项目别混用。"),
        new("fs", ["fs.", "readFile", "writeFile"], "nodejs", "文件系统模块；有同步/回调/Promise 三套 API，服务端优先用异步。"),
        new("path", ["path.", "join(", "resolve("], "nodejs", "处理路径拼接与解析，跨平台比手写字符串安全。"),
        new("http", ["http.", "createServer"], "nodejs", "内置 HTTP 模块，几十行就能起一个服务；实际项目多用 Express/Fastify。"),
        new("npm", ["npm", "package.json", "node_modules"], "nodejs", "包管理器；`package.json` 记录依赖与脚本，`node_modules` 是安装结果。"),
        new("Buffer", ["Buffer", "二进制"], "nodejs", "Node 里表示二进制数据的类；读文件、网络包都会遇到。"),
        new("Stream", ["Stream", "流", "pipe("], "nodejs", "按块处理数据，不必一次读进内存；适合大文件与网络转发。"),
        new("process", ["process.", "process.env", "argv"], "nodejs", "当前进程对象：环境变量、命令行参数、退出码、标准输入输出。"),
        new("环境变量", ["环境变量", "env"], "nodejs", "部署时注入的配置（端口、密钥）；不要写死在代码里。"),
        new("中间件", ["中间件", "middleware", "next()"], "nodejs", "请求处理链上的函数；Express 里靠 `next()` 传递。"),
        new("Express", ["Express", "app.get", "app.use"], "nodejs", "最常用的 Node Web 框架；路由 + 中间件模型。"),
        new("错误处理", ["错误处理", "try/catch", "error handler"], "nodejs", "异步错误要显式捕获或交给统一的错误中间件，否则进程可能崩。"),
        new("worker_threads", ["worker_threads", "cluster"], "nodejs", "CPU 密集任务用工作线程/多进程，别堵住事件循环。"),
        new("调试", ["调试", "inspect", "断点"], "nodejs", "`node --inspect` 配合 Chrome DevTools 断点调试。"),
        new("性能", ["性能", "profiling", "基准"], "nodejs", "先测再优化：看事件循环延迟、内存快照、火焰图。"),
        new("安全", ["安全", "注入", "XSS", "CSRF"], "nodejs", "校验输入、参数化查询、设置安全响应头，别把用户输入直接拼进命令/SQL。"),

        // ── React ──────────────────────────────────────────────
        new("组件", ["组件", "component", "function App"], "react", "UI 的复用单元，本质是返回 JSX 的函数。"),
        new("JSX", ["JSX", "<div>", "return ("], "react", "在 JS 里写类 HTML 的语法，编译后变成 React.createElement 调用。"),
        new("props", ["props"], "react", "父组件传给子组件的数据，只读，不能直接改。"),
        new("state", ["state", "useState"], "react", "组件内部会变化的数据；用 setState 触发重新渲染。"),
        new("useState", ["useState"], "react", "声明一个状态值和更新函数：`const [x, setX] = useState(0)`。"),
        new("useEffect", ["useEffect"], "react", "处理副作用（请求、订阅、定时器）；依赖数组决定何时重跑。"),
        new("依赖数组", ["依赖数组", "[]"], "react", "useEffect 的第二个参数；空数组只跑一次，遗漏依赖会读到旧值。"),
        new("受控组件", ["受控组件", "value=", "onChange"], "react", "表单值由 state 控制，输入时先更新 state 再回显。"),
        new("key", ["key="], "react", "列表项的身份标识；用稳定 id，别用下标，否则重排会错位。"),
        new("条件渲染", ["条件渲染", "&&", "三元"], "react", "用 `cond && <X/>` 或三元表达式决定渲染哪块。"),
        new("Context", ["Context", "createContext", "useContext"], "react", "跨层级共享数据，避免一层层传 props。"),
        new("useReducer", ["useReducer"], "react", "把复杂状态更新收进 reducer 函数，适合多字段联动。"),
        new("useMemo / useCallback", ["useMemo", "useCallback"], "react", "缓存计算结果/函数引用，避免不必要的重渲染；不要滥用。"),
        new("ref", ["useRef", "ref="], "react", "拿到 DOM 节点或存跨渲染的可变值，改它不会触发渲染。"),
        new("自定义 Hook", ["自定义 Hook", "use"], "react", "把可复用的状态逻辑抽成 `useXxx` 函数。"),
        new("React Router", ["React Router", "useNavigate", "Route"], "react", "前端路由：URL 与组件树的映射。"),
        new("SSR / RSC", ["SSR", "RSC", "服务端组件"], "react", "服务端渲染首屏 HTML；RSC 让部分组件只在服务端运行。"),
        new("错误边界", ["错误边界", "ErrorBoundary"], "react", "捕获子树渲染错误并显示兜底 UI；函数组件需要库或类组件实现。"),
        new("性能", ["性能", "重渲染", "memo"], "react", "先用 Profiler 找瓶颈，再考虑 memo/拆分状态，别过早优化。"),

        // ── Vue ────────────────────────────────────────────────
        new("组件", ["组件", "component", "defineComponent"], "vue", "Vue 的复用单元，一个 `.vue` 文件通常就是一个组件。"),
        new("模板", ["模板", "template", "v-"], "vue", "用类 HTML 的模板描述 UI，指令以 `v-` 开头。"),
        new("响应式", ["响应式", "reactive", "ref("], "vue", "数据变化自动更新视图；Vue 3 用 Proxy 实现。"),
        new("ref / reactive", ["ref(", "reactive("], "vue", "`ref` 包基本类型（用 .value 访问），`reactive` 包对象。"),
        new("computed", ["computed"], "vue", "由依赖推导出的缓存值，依赖不变就不重算。"),
        new("watch", ["watch", "watchEffect"], "vue", "监听数据变化执行副作用；watchEffect 自动收集依赖。"),
        new("props / emit", ["props", "emit", "defineProps", "defineEmits"], "vue", "父传子用 props，子通知父用 emit。"),
        new("v-model", ["v-model"], "vue", "表单双向绑定，本质是 value + input 事件的语法糖。"),
        new("v-if / v-for", ["v-if", "v-for", "v-show"], "vue", "条件渲染与列表渲染；v-for 记得给稳定 key。"),
        new("生命周期", ["生命周期", "onMounted", "onUnmounted"], "vue", "组件创建/挂载/更新/卸载的钩子；组合式 API 用 onXxx。"),
        new("组合式 API", ["组合式 API", "setup", "Composition"], "vue", "把相关逻辑放一起的写法，替代选项式 API 的分散配置。"),
        new("Pinia", ["Pinia", "store"], "vue", "Vue 官方推荐的状态管理库。"),
        new("Vue Router", ["Vue Router", "router-link", "useRoute"], "vue", "前端路由；`router-link` 导航、`useRoute` 取参数。"),
        new("插槽", ["插槽", "slot"], "vue", "让父组件向子组件传入模板片段。"),
        new("过渡", ["过渡", "transition", "animation"], "vue", "用 `<Transition>` 给进入/离开加动画。"),
        new("SSR", ["SSR", "Nuxt", "服务端渲染"], "vue", "服务端渲染首屏；Nuxt 是常用框架。"),
        new("性能", ["性能", "shallowRef", "v-once"], "vue", "大对象用 shallowRef、静态内容 v-once，减少不必要的响应式开销。"),

        // ── Next.js ────────────────────────────────────────────
        new("App Router", ["App Router", "app/", "layout"], "nextjs", "Next.js 13+ 的路由目录：`app/` 下的文件夹即路由，`page.tsx` 是页面。"),
        new("布局 layout", ["layout", "children"], "nextjs", "多个页面共享的外壳；切换路由时布局不重新挂载。"),
        new("服务端组件", ["服务端组件", "Server Component", "use server"], "nextjs", "默认在服务端渲染、不打包进浏览器；不能直接用 useState。"),
        new("客户端组件", ["客户端组件", "use client"], "nextjs", "文件顶部写 `'use client'`，才能用状态、事件和浏览器 API。"),
        new("路由", ["路由", "route", "params"], "nextjs", "文件夹嵌套形成 URL；`[id]` 是动态段，`params` 里取。"),
        new("数据获取", ["fetch(", "async function", "await"], "nextjs", "服务端组件里直接 await fetch；Next 会做请求去重与缓存。"),
        new("缓存", ["缓存", "cache", "revalidate"], "nextjs", "fetch 默认缓存；用 `revalidate` 或 `no-store` 控制新鲜度。"),
        new("API 路由", ["route.ts", "API 路由", "NextResponse"], "nextjs", "`app/api/**/route.ts` 导出 GET/POST 处理函数，做后端接口。"),
        new("中间件", ["middleware.ts", "中间件"], "nextjs", "请求到达页面前执行，常用于鉴权、重定向。"),
        new("metadata", ["metadata", "generateMetadata"], "nextjs", "声明式设置 title/description/OG 等 SEO 信息。"),
        new("图片优化", ["next/image", "Image"], "nextjs", "自动压缩、懒加载、按尺寸生成响应式图片。"),
        new("SSR / SSG / ISR", ["SSR", "SSG", "ISR"], "nextjs", "服务端渲染 / 构建时静态生成 / 增量静态再生成，按数据新鲜度选。"),
        new("部署", ["部署", "Vercel", "standalone"], "nextjs", "可部署到 Vercel 或 Node 服务器；`output: 'standalone'` 打出精简产物。"),

        // ── FastAPI ────────────────────────────────────────────
        new("路由", ["@app.get", "@router.", "APIRouter"], "fastapi", "用装饰器把 URL + 方法绑定到函数；`APIRouter` 用于拆分模块。"),
        new("路径参数", ["路径参数", "{id}", "path parameter"], "fastapi", "URL 里的 `{id}`，函数参数同名即可拿到，并自动做类型转换。"),
        new("查询参数", ["查询参数", "query", "Query("], "fastapi", "URL 里 `?key=value` 的参数；函数参数有默认值即视为可选查询参数。"),
        new("请求体", ["请求体", "body", "BaseModel"], "fastapi", "POST/PUT 的 JSON 体；用 Pydantic 模型声明后自动校验。"),
        new("Pydantic 模型", ["BaseModel", "Field(", "model_dump"], "fastapi", "用类声明字段与约束；`Field(gt=0)` 这类规则会在校验时生效。"),
        new("依赖注入", ["Depends", "依赖注入"], "fastapi", "用 `Depends` 声明公共依赖（数据库、鉴权），框架按需调用并复用。"),
        new("状态码", ["status_code", "HTTPException", "404"], "fastapi", "成功用 2xx，客户端错误 4xx，服务端 5xx；`HTTPException` 直接返回错误响应。"),
        new("响应模型", ["response_model"], "fastapi", "声明返回结构，框架会过滤多余字段并按模型序列化。"),
        new("中间件", ["middleware", "@app.middleware"], "fastapi", "请求前后执行的函数，常用于日志、计时、CORS。"),
        new("CORS", ["CORS", "CORSMiddleware"], "fastapi", "浏览器跨域策略；用 `CORSMiddleware` 明确允许来源。"),
        new("异步", ["async def", "await"], "fastapi", "I/O 密集接口用 `async def`，别在 async 函数里做阻塞调用。"),
        new("OpenAPI", ["OpenAPI", "/docs", "swagger"], "fastapi", "自动生成的接口文档，`/docs` 可以直接试调用。"),
        new("测试", ["TestClient", "pytest"], "fastapi", "用 `TestClient` 在进程内发请求，配合 pytest 做接口测试。"),

        // ── Docker ─────────────────────────────────────────────
        new("镜像", ["镜像", "image", "docker build"], "docker", "只读模板，包含文件系统与启动配置；容器是镜像的运行实例。"),
        new("容器", ["容器", "container", "docker run"], "docker", "隔离运行的进程，共享宿主机内核；用完即删。"),
        new("Dockerfile", ["Dockerfile", "FROM", "RUN"], "docker", "构建镜像的配方：每条指令生成一层，顺序影响缓存命中。"),
        new("层缓存", ["层缓存", "cache", "layer"], "docker", "没变的层直接复用；把变化少的指令放前面、`COPY` 放后面。"),
        new("卷", ["卷", "volume", "-v "], "docker", "持久化数据或把宿主机目录挂进容器；容器删了卷还在。"),
        new("网络", ["网络", "network", "bridge"], "docker", "容器间通信方式；同一自定义网络里可以用服务名互访。"),
        new("端口映射", ["端口映射", "-p ", "ports"], "docker", "`-p 宿主:容器` 把容器端口暴露到宿主机；只绑 127.0.0.1 更安全。"),
        new("compose", ["compose", "docker-compose", "services"], "docker", "用 YAML 描述多容器应用，一条命令起停。"),
        new("registry", ["registry", "docker hub", "push"], "docker", "镜像仓库；`pull` 拉、`push` 推，注意 tag 与架构。"),
        new("多阶段构建", ["多阶段", "multi-stage", "AS build"], "docker", "构建阶段与运行阶段分开，最终镜像只带运行所需文件，体积更小。"),
        new("ENTRYPOINT / CMD", ["ENTRYPOINT", "CMD"], "docker", "容器启动命令；ENTRYPOINT 固定入口，CMD 提供默认参数。"),
        new("资源限制", ["资源限制", "--memory", "--cpus"], "docker", "用 `--memory` / `--cpus` 限制容器，防止一个容器拖垮宿主机。"),
        new("健康检查", ["healthcheck", "HEALTHCHECK"], "docker", "声明容器是否就绪；编排系统据此重启或摘流量。"),
        new("清理", ["prune", "rm ", "rmi"], "docker", "定期 `docker system prune` 清理停止的容器、悬空镜像和缓存。"),

        // ── Linux ──────────────────────────────────────────────
        new("shell", ["shell", "bash", "zsh"], "linux", "命令解释器；你输入的每行命令由它解析后交给系统执行。"),
        new("命令", ["命令", "ls", "cd", "pwd"], "linux", "可执行程序；`ls` 列目录、`cd` 切换、`pwd` 看当前路径。"),
        new("管道", ["管道", "|"], "linux", "把前一个命令的输出接到后一个命令的输入，例如 `ps aux | grep node`。"),
        new("重定向", [">", ">>", "2>"], "linux", "把输出写到文件：`>` 覆盖、`>>` 追加、`2>` 接错误输出。"),
        new("权限", ["权限", "chmod", "chown", "rwx"], "linux", "文件有读/写/执行三组权限；`chmod 755` 是常见设置。"),
        new("进程", ["进程", "ps ", "kill", "top"], "linux", "运行中的程序；`ps` 查看、`kill` 发信号、`top/htop` 看资源。"),
        new("文件系统", ["文件系统", "mount", "/etc", "/var"], "linux", "一切皆文件；`/etc` 配置、`/var` 可变数据、`/tmp` 临时文件。"),
        new("包管理", ["apt", "yum", "dnf", "apk"], "linux", "安装/升级软件；Debian 系用 apt、RHEL 系用 dnf。"),
        new("systemd", ["systemd", "systemctl", "service"], "linux", "服务管理：`systemctl start/stop/status`，开机自启用 `enable`。"),
        new("环境变量", ["环境变量", "export", "PATH"], "linux", "进程可见的键值配置；`export` 对当前 shell 生效，写进 `~/.bashrc` 持久化。"),
        new("ssh", ["ssh", "scp", "密钥"], "linux", "远程登录与文件传输；用密钥认证比密码安全。"),
        new("grep / sed / awk", ["grep", "sed", "awk"], "linux", "文本三件套：grep 查找、sed 替换、awk 按列处理。"),
        new("tar", ["tar", "gzip", "解压"], "linux", "打包/解包；`tar -xzf` 解压、`tar -czf` 打包压缩。"),
        new("cron", ["cron", "crontab"], "linux", "定时任务；五段式时间表达式，注意时区与日志。"),
        new("日志", ["日志", "journalctl", "/var/log"], "linux", "排错第一现场；`journalctl -u 服务名` 看 systemd 日志。"),
        new("磁盘", ["磁盘", "df", "du", "磁盘满"], "linux", "`df -h` 看分区、`du -sh *` 看目录占用；磁盘满会导致服务异常。"),

        // ── Flutter ────────────────────────────────────────────
        new("Widget", ["Widget", "widget"], "flutter", "Flutter 里一切皆 Widget：UI 的不可变描述，重建成本很低。"),
        new("build", ["build(", "build 方法"], "flutter", "Widget 的 build 方法返回当前状态的 UI 树。"),
        new("状态", ["状态", "state"], "flutter", "会变化、变化后要刷新 UI 的数据；分局部状态与全局状态。"),
        new("setState", ["setState"], "flutter", "StatefulWidget 里通知框架「数据变了，请重建」。"),
        new("StatelessWidget", ["StatelessWidget"], "flutter", "无状态组件，只根据构造参数渲染。"),
        new("StatefulWidget", ["StatefulWidget", "createState"], "flutter", "带可变状态的组件，状态放在对应的 State 类里。"),
        new("布局", ["布局", "Row", "Column", "Expanded"], "flutter", "用 Row/Column/Stack/Expanded 组合布局；约束从上往下传、尺寸从下往上报。"),
        new("导航", ["导航", "Navigator", "routes"], "flutter", "页面跳转与返回；`Navigator.push/pop`，或用路由表。"),
        new("pubspec", ["pubspec.yaml", "依赖"], "flutter", "声明依赖、资源、字体；改完跑 `flutter pub get`。"),
        new("包", ["包", "package", "pub.dev"], "flutter", "从 pub.dev 引入的第三方库；注意平台支持与版本约束。"),
        new("异步", ["Future", "async", "await"], "flutter", "Dart 的异步模型；`Future` 表示未来值，`await` 等待它完成。"),
        new("动画", ["动画", "AnimationController", "Tween"], "flutter", "用 AnimationController + Tween 驱动，或直接用隐式动画组件。"),
        new("主题", ["主题", "ThemeData", "MaterialApp"], "flutter", "集中管理颜色、字体、组件默认样式。"),
        new("平台通道", ["平台通道", "Platform Channel", "MethodChannel"], "flutter", "Dart 与原生的通信桥；调用相机、蓝牙等平台能力时用。"),
        new("测试", ["测试", "widget test", "flutter test"], "flutter", "widget 测试验证 UI 行为；`flutter test` 运行。"),
        new("性能", ["性能", "重绘", "const"], "flutter", "尽量用 const 构造、缩小 rebuild 范围、避免在 build 里做重活。"),

        // ── C++（v0.12）────────────────────────────────────────
        new("编译", ["编译", "编译器", "链接器", "g++", "clang++"], "cpp", "C++ 源码经预处理、编译、汇编、链接四步变成可执行文件；模板在编译期实例化，所以头文件与编译选项很关键。"),
        new("CMake", ["CMake", "cmake", "CMakeLists.txt"], "cpp", "跨平台构建系统生成器：用 CMakeLists.txt 描述目标与依赖，再生成 Makefile 或工程文件。"),
        new("命名空间", ["命名空间", "namespace", "std::"], "cpp", "把名字划进一个作用域，避免不同库重名；标准库都在 `std::` 里。"),
        new("引用", ["引用", "&ref", "T&"], "cpp", "给已有对象起的别名，必须初始化且不能改绑；传参时避免拷贝，const T& 可接临时值。"),
        new("const", ["const", "constexpr"], "cpp", "承诺不修改对象；`constexpr` 进一步要求编译期可求值，让计算在编译期完成。"),
        new("类", ["类", "class", "struct"], "cpp", "把数据与操作封装在一起；构造/析构管理生命周期，访问控制区分 public/private。"),
        new("构造函数", ["构造函数", "初始化列表", "constructor"], "cpp", "对象创建时自动调用；成员初始化列表直接初始化成员，比在函数体里赋值更高效。"),
        new("析构函数", ["析构函数", "析构", "~"], "cpp", "对象销毁时自动调用；RAII 靠它释放资源，多态基类要声明为 virtual。"),
        new("虚函数", ["虚函数", "virtual", "override", "vtable"], "cpp", "通过虚表在运行时按实际类型分派；基类指针调用派生类实现，基类析构函数也应为 virtual。"),
        new("模板", ["模板", "template", "concepts", "SFINAE"], "cpp", "编译期泛型：用类型参数生成具体代码；C++20 concepts 让约束与报错更清晰。"),
        new("STL", ["STL", "标准模板库", "std::"], "cpp", "标准库的容器、算法、迭代器与函数对象集合；优先用现成容器而不是手写数组。"),
        new("vector", ["vector", "push_back", "emplace_back"], "cpp", "动态数组容器：连续内存、随机访问 O(1)，尾部增删均摊 O(1)，扩容时迭代器会失效。"),
        new("迭代器", ["迭代器", "iterator", "begin()", "end()"], "cpp", "容器与算法之间的通用游标；不同容器支持不同类别，修改容器可能让迭代器失效。"),
        new("智能指针", ["智能指针", "unique_ptr", "shared_ptr", "weak_ptr"], "cpp", "自动管理堆对象生命周期：unique_ptr 独占、shared_ptr 引用计数、weak_ptr 打破循环引用。"),
        new("RAII", ["RAII", "资源获取即初始化"], "cpp", "把资源交给对象生命周期管理：构造获取、析构释放，异常栈展开时也能正确清理。"),
        new("移动语义", ["移动语义", "std::move", "右值引用", "移动构造"], "cpp", "把临时对象或不再需要的对象的资源「搬走」而不是深拷贝；std::move 只是把值转成右值引用。"),
        new("Lambda", ["Lambda", "lambda", "捕获列表"], "cpp", "就地写匿名函数；`[=]` 按值捕获、`[&]` 按引用捕获，生命周期要自己保证。"),
        new("异常", ["异常", "try", "catch", "throw", "noexcept"], "cpp", "throw 抛出、catch 捕获，沿调用栈展开并析构局部对象；noexcept 影响移动与容器选择。"),
        new("并发", ["并发", "线程", "std::thread", "mutex", "atomic"], "cpp", "std::thread 起线程，mutex/lock_guard 保护共享数据，atomic 做无锁同步，注意死锁与数据竞争。"),
        new("未定义行为", ["未定义行为", "UB", "悬垂", "悬垂引用"], "cpp", "标准不规定结果的行为：悬垂指针/引用、越界、有符号溢出、释放后使用；编译器可任意优化。"),

        // ── Python 爬虫（v0.12）────────────────────────────────
        new("爬虫", ["爬虫", "spider", "抓取"], "spider", "按一定规则自动请求网页并提取数据的程序；核心链路是请求、解析、存储、调度。"),
        new("HTTP", ["HTTP", "HTTPS", "状态码", "请求头"], "spider", "请求—响应协议；方法、状态码、请求头、Cookie 决定服务器怎么回你，抓包先看这些。"),
        new("requests", ["requests", "Session", "session"], "spider", "Python 最常用的 HTTP 客户端；用 Session 复用连接与 Cookie，记得设 timeout 和重试。"),
        new("Cookie", ["Cookie", "cookie", "JWT"], "spider", "服务器存在浏览器端的状态凭证；请求时带上它才能访问登录后的页面，注意过期与池化。"),
        new("BeautifulSoup", ["BeautifulSoup", "bs4"], "spider", "HTML 解析库：按标签、属性或 CSS 选择器查找节点，容错好、速度一般。"),
        new("XPath", ["XPath", "xpath", "lxml"], "spider", "用路径表达式在 XML/HTML 树里选节点；lxml 支持 XPath，适合结构化提取。"),
        new("正则", ["正则", "正则表达式", "re.findall", "re.search"], "spider", "描述文本模式的表达式；适合从非结构化文本里提取片段，页面解析优先用选择器。"),
        new("JSON", ["JSON", "json", "JSONPath"], "spider", "结构化数据交换格式；接口与页面内嵌数据常见，用 json.loads 解析后再按字段取值。"),
        new("Playwright", ["Playwright", "Selenium", "无头浏览器"], "spider", "真实浏览器自动化：处理 JS 动态渲染、滚动、点击与登录；比直接请求慢，能不用就少用。"),
        new("Scrapy", ["Scrapy", "scrapy", "Spider"], "spider", "Python 爬虫框架：Spider 定义规则，Middleware 处理请求，Pipeline 清洗入库，异步调度。"),
        new("分布式", ["分布式", "scrapy-redis", "Redis", "多机"], "spider", "把请求队列与去重集合放到 Redis，多台机器共享，才能水平扩展抓取规模。"),
        new("代理池", ["代理池", "代理", "proxy", "IP 池"], "spider", "一组可用代理 IP 及校验/淘汰机制；用于分散请求来源，注意合规与成本。"),
        new("验证码", ["验证码", "滑块", "风控", "指纹"], "spider", "识别自动化请求的挑战；不要硬绕，优先官方接口、降低请求频率或人工介入。"),
        new("并发", ["并发", "异步", "asyncio", "aiohttp", "httpx", "线程池"], "spider", "用线程/进程/协程同时推进多个请求；关键是限速、失败重试与有界队列。"),
        new("反爬", ["反爬", "robots", "合规", "退避", "限速"], "spider", "网站限制自动抓取的手段与你应当守的规则；遵守 robots 与服务条款，合理限速。"),
        new("存储", ["存储", "SQLite", "MySQL", "MongoDB", "CSV"], "spider", "把清洗后的字段落盘：CSV 简单、SQLite 本地、MySQL 关系型、MongoDB 文档型，记得去重。"),
        new("数据清洗", ["数据清洗", "清洗", "字段", "去重"], "spider", "把抓到的原始文本规范成可用字段：去空白、统一类型、去重、处理缺失与异常。"),
        new("监控", ["日志", "监控", "重试", "断点"], "spider", "记录请求量、失败率与数据质量；日志、告警、断点续爬让长跑任务可控。"),

        // ── 算法（v0.12）────────────────────────────────────────
        new("复杂度", ["复杂度", "大 O", "O(n)", "时间复杂度", "空间复杂度"], "algo", "衡量算法随输入规模增长的耗时/内存趋势，忽略常数与低阶项。"),
        new("递归", ["递归", "recursion", "递归树"], "algo", "函数调用自身把问题缩小到子问题；必须写清边界与递推关系，注意栈深度。"),
        new("分治", ["分治", "归并排序", "快速选择"], "algo", "把问题拆成若干独立子问题，分别求解后合并；复杂度常用主定理分析。"),
        new("排序", ["排序", "sort", "快排", "归并排序", "堆排序"], "algo", "把序列按序排列；比较排序下界是 O(n log n)，快排平均快、归并稳定、数据范围小时可计数排序。"),
        new("二分查找", ["二分", "二分查找", "lower_bound", "二分答案"], "algo", "在单调序列/答案空间上每次排除一半；先确认单调性，再统一区间写法避免死循环。"),
        new("双指针", ["双指针", "滑动窗口", "对撞指针", "快慢指针"], "algo", "用两个下标协同扫描数组/字符串；单调性保证每个指针只前进不退，把 O(n²) 降到 O(n)。"),
        new("哈希表", ["哈希", "哈希表", "散列", "dict", "字典"], "algo", "用散列函数把键映射到桶，平均 O(1) 查找/插入；注意冲突、扩容与最坏情况。"),
        new("链表", ["链表", "ListNode", "哨兵节点"], "algo", "节点靠指针相连的线性结构；插入删除 O(1) 但不支持随机访问，常配哨兵节点与快慢指针。"),
        new("栈", ["栈", "stack", "单调栈"], "algo", "后进先出结构；用于括号匹配、表达式求值、单调栈与回溯现场恢复。"),
        new("队列", ["队列", "queue", "单调队列", "优先队列"], "algo", "先进先出结构；BFS 用普通队列，滑动窗口最值用单调队列，取最值可用优先队列。"),
        new("二叉树", ["二叉树", "BST", "二叉搜索树", "遍历"], "algo", "每个节点最多两个孩子的树；前中后序与层序遍历是基础，BST 左小右大但可能退化。"),
        new("堆", ["堆", "优先队列", "TopK", "堆排序"], "algo", "满足堆序的完全二叉树，用数组存储；上浮/下沉 O(log n)，线性建堆，适合 TopK 与调度。"),
        new("图", ["图论", "BFS", "DFS", "邻接表", "邻接矩阵"], "algo", "由顶点与边组成；用邻接表或矩阵存储，BFS/DFS 负责遍历，注意有向/无向与环。"),
        new("最短路", ["最短路", "Dijkstra", "Bellman-Ford", "Floyd"], "algo", "求顶点间最小代价路径：非负权用 Dijkstra，负权用 Bellman-Ford，多源用 Floyd。"),
        new("并查集", ["并查集", "路径压缩", "Kruskal", "Prim"], "algo", "维护不相交集合，支持合并与查询同集合；路径压缩+按秩合并近似 O(α(n))，Kruskal 要用它。"),
        new("回溯", ["回溯", "剪枝", "决策树"], "algo", "在决策树上深度优先搜索并撤销选择；排序去重与可行性剪枝决定效率。"),
        new("贪心", ["贪心", "交换论证", "区间调度"], "algo", "每步取局部最优，需要证明不会影响全局最优（常靠交换论证）；不满足时用 DP。"),
        new("动态规划", ["动态规划", "DP", "状态转移", "背包"], "algo", "用状态表示子问题、用转移方程组合结果；关键是状态定义、无后效性与边界初始化。"),
        new("字符串", ["字符串", "KMP", "Trie", "字符串哈希"], "algo", "字符序列上的算法：哈希判等、KMP 前缀函数匹配、Trie 前缀查询、Manacher 回文。"),
        new("位运算", ["位运算", "异或", "lowbit", "快速幂"], "algo", "直接操作二进制位；集合枚举、lowbit、异或消去与快速幂都靠它，注意溢出与优先级。"),
        new("高级数据结构", ["线段树", "树状数组", "ST 表", "单调栈"], "algo", "区间查询/更新的进阶结构：树状数组常数小、线段树支持懒标记、ST 表做静态 RMQ。"),

        // ── C 语言算法（v0.12）──────────────────────────────────
        new("C11", ["C11", "C99", "C23", "C 语言"], "algo-c", "本章代码统一按 C11 标准，用固定宽度整数、结构体与手动内存管理实现算法。"),
        new("数组退化", ["数组退化", "退化为指针", "数组名"], "algo-c", "数组名在多数表达式里退化成指向首元素的指针，传参后 `sizeof` 得到的是指针大小，要额外传长度。"),
        new("指针", ["指针", "->", "*p"], "algo-c", "C 的地址操作核心：取地址、解引用、指针算术；手写链表/树/哈希表都靠它，越界与悬垂要自己防。"),
        new("结构体", ["结构体", "struct", "typedef"], "algo-c", "把多个字段打包成新类型；C 里用它定义链表节点、树节点、堆元素与哈希桶。"),
        new("malloc / free", ["malloc", "free", "calloc", "realloc"], "algo-c", "C 手动堆内存管理：申请后判空、用完释放；谁申请谁释放，避免泄漏与释放后使用。"),
        new("qsort", ["qsort", "比较器", "compar"], "algo-c", "标准库的通用排序函数，需要提供比较回调；排序结构体数组时比较器要判空并处理溢出。"),
        new("整数溢出", ["溢出", "long long", "INT_MAX", "INF"], "algo-c", "C 的 int 通常 32 位，运算结果超出范围会溢出（有符号还是未定义行为）；预处理与最短路长度用 long long。"),
        new("复杂度", ["复杂度", "大 O", "O(n)"], "algo-c", "衡量算法随规模增长的时间/空间趋势；C 实现还要额外估算 int 与数组占用的内存。"),
        new("递归", ["递归", "调用栈", "栈溢出"], "algo-c", "C 函数直接或间接调用自身；每个调用占栈帧，深度过大会栈溢出，记得写终止条件。"),
        new("排序", ["排序", "快排", "归并排序", "堆排序"], "algo-c", "手写冒泡/插入/归并/快排/堆排序；理解分区、合并与稳定性，工程里可直接用 qsort。"),
        new("二分查找", ["二分", "二分查找", "lower_bound"], "algo-c", "在有序数组上折半排除；C 里注意 `mid = lo + (hi - lo) / 2` 防溢出与区间开闭一致性。"),
        new("双指针", ["双指针", "滑动窗口", "快慢指针"], "algo-c", "两个下标协同扫描数组或字符串；C 字符串以 `\\0` 结尾，窗口长度要自己算。"),
        new("手写哈希表", ["哈希表", "开放寻址", "链地址", "散列"], "algo-c", "C 没有内置字典：用开放寻址或链地址法自己实现，注意负载因子、扩容与键的内存释放。"),
        new("链表", ["链表", "哨兵节点", "ListNode"], "algo-c", "用结构体与指针串起节点；哨兵节点简化头插删，反转与快慢指针是高频题。"),
        new("栈与队列", ["栈", "队列", "循环队列", "单调栈", "单调队列"], "algo-c", "用数组手写栈与循环队列，理解栈顶/队头队尾指针；单调栈与单调队列用来求下一步更大元素与滑窗最值。"),
        new("二叉树", ["二叉树", "BST", "二叉搜索树", "中序遍历"], "algo-c", "用结构体节点与左右指针表示；递归/迭代遍历、BST 插入删除与树形 DP 都建立在这上面。"),
        new("堆", ["堆", "最小堆", "堆排序", "堆优化"], "algo-c", "用数组表示的完全二叉树，手写上浮/下沉；支持 O(log n) 插入取最值，堆排序与 Dijkstra 优化都用它。"),
        new("图", ["图论", "邻接表", "邻接矩阵", "链式前向星", "BFS", "DFS"], "algo-c", "C 里常用邻接表或链式前向星存图；BFS 求无权最短路，DFS 求连通分量与环。"),
        new("并查集", ["并查集", "路径压缩", "按秩合并"], "algo-c", "用父指针数组维护集合；查找时路径压缩、合并时按秩，Kruskal 与连通性判断的基础。"),
        new("动态规划", ["动态规划", "DP", "背包", "状态转移"], "algo-c", "用数组保存子问题答案；C 里注意二维数组内存布局、边界初始化与滚动数组优化。"),
        new("回溯", ["回溯", "剪枝", "八皇后", "N 皇后"], "algo-c", "递归尝试决策树并恢复现场；全局数组标记已用列/对角线，排序后去重与剪枝。"),
        new("贪心", ["贪心", "交换论证", "区间调度"], "algo-c", "每步选局部最优；用结构体数组排序后按区间右端点扫描，需交换论证证明正确。"),
        new("字符串算法", ["KMP", "前缀函数", "Trie", "strlen", "strcmp"], "algo-c", "C 字符串以 `\\0` 结尾、没有长度字段；手写 strlen/strcmp 与 KMP、Trie 时注意缓冲区长度。"),
        new("线段树", ["线段树", "树状数组", "ST 表", "lowbit"], "algo-c", "区间查询/修改的高级结构：树状数组用 lowbit、线段树支持懒标记、ST 表做 O(1) 静态 RMQ。"),
    ];
}
