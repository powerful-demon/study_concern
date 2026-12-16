using System.Text.RegularExpressions;

namespace HongJiInn.Desktop.Data;

/// <summary>一行代码的讲解：行号、原始代码、这句人话。</summary>
public sealed record CodeLineNote(int Line, string Code, string Note);

/// <summary>
/// v0.11 代码逐行讲解：给阅读器里每个代码块加一个「这段代码在做什么」折叠区。
///
/// 规则是「够用就好」：先取行内注释（作者写的最准），再按语言匹配常见结构，
/// 最后回落到关键词词表。讲不清的行宁可不标，不硬编一句误导的话。
/// </summary>
public static class CodeExplainer
{
    private sealed record Rule(string[] Langs, Regex Pattern, string Note);

    private static readonly string[] CLike = ["c"];
    private static readonly string[] Cpp = ["cpp"];
    private static readonly string[] Py = ["python"];
    private static readonly string[] Js = ["javascript"];
    private static readonly string[] Html = ["html"];
    private static readonly string[] Css = ["css"];
    private static readonly string[] Sh = ["bash"];
    private static readonly string[] Docker = ["docker"];
    private static readonly string[] Dart = ["flutter"];

    private static readonly Rule[] Rules =
    [
        // ── C++（v0.12）─────────────────────────────────────
        new(Cpp, Rx(@"^\s*#include\s*[<""](?<x>[^>""]+)"), "引入头文件 {x}：预处理阶段把声明复制进来，C++ 标准库头文件不再带 .h。"),
        new(Cpp, Rx(@"\bstd::"), "std:: 是标准库命名空间，cout/vector/string/unique_ptr 都在里面。"),
        new(Cpp, Rx(@"\b(class|struct)\s+(?<x>\w+)"), "定义类型 {x}：class 默认私有、struct 默认公有；构造函数初始化、析构函数清理。"),
        new(Cpp, Rx(@"\btemplate\s*<"), "模板声明：把类型作为参数，编译器按实际类型生成代码。"),
        new(Cpp, Rx(@"\b(virtual|override|final)\b"), "虚函数多态：基类指针按实际对象类型调用；override 让编译器检查是否真的重写。"),
        new(Cpp, Rx(@"\b(unique_ptr|shared_ptr|weak_ptr|make_unique|make_shared)\b"), "智能指针自动管理堆对象生命周期：unique_ptr 独占、shared_ptr 引用计数、weak_ptr 打破循环引用。"),
        new(Cpp, Rx(@"\b(move|forward)\s*[<(]"), "std::move 把对象转成右值引用以触发移动构造/赋值；它本身不移动任何东西。"),
        new(Cpp, Rx(@"\b(constexpr|consteval|constinit)\b"), "编译期求值：constexpr 变量/函数可在编译期算出来，constinit 只保证静态初始化。"),
        new(Cpp, Rx(@"\b(auto|decltype)\b"), "类型推断：auto 由初始化表达式推导类型，decltype 取表达式的静态类型。"),
        new(Cpp, Rx(@"\[\s*[=&]?\s*\]\s*\("), "Lambda 表达式：方括号里是捕获列表（[=] 按值、[&] 按引用），圆括号是参数。"),
        new(Cpp, Rx(@"\b(try|catch|throw|noexcept)\b"), "异常处理：throw 抛出、try/catch 捕获；noexcept 声明函数不抛异常，影响移动与容器优化。"),
        new(Cpp, Rx(@"\b(std::thread|std::mutex|lock_guard|unique_lock|std::atomic)\b"), "并发原语：thread 起线程、mutex 保护共享数据、atomic 做原子操作；注意加锁顺序防死锁。"),
        new(Cpp, Rx(@"\b(cout|cerr|cin)\b"), "标准流：cout 输出、cerr 错误输出、cin 输入；`<<` / `>>` 是流运算符。"),
        new(Cpp, Rx(@"\b(vector|string|map|unordered_map|set|array|deque|list)\s*<"), "STL 容器：vector 动态数组、map 有序映射、unordered_map 哈希表；按访问/插入需求选。"),
        new(Cpp, Rx(@"\b(for|while)\s*\("), "循环：按条件重复执行；range-for 写成 `for (auto& x : v)` 遍历容器。"),
        new(Cpp, Rx(@"\b(if|else|switch)\b"), "条件分支：按条件选择执行路径；switch 的每个 case 末尾通常要 break。"),
        new(Cpp, Rx(@"^return\b"), "返回结果给调用者；main 返回 0 表示正常结束。"),

        // ── C ──────────────────────────────────────────────
        new(CLike, Rx(@"^#include\s*[<""](?<x>[^>""]+)"), "引入头文件 {x}：预处理阶段把它的声明复制进来，后面的代码才能用里面声明的类型和函数。"),
        new(CLike, Rx(@"^#define\s+(?<x>\w+)"), "宏定义 {x}：预处理阶段做文本替换，没有类型检查；能用 const 或函数就别用宏。"),
        new(CLike, Rx(@"\bint\s+main\s*\("), "程序入口 main：操作系统从这里开始执行。"),
        new(CLike, Rx(@"^return\s+0\s*;"), "返回 0 给操作系统，表示程序正常结束。"),
        new(CLike, Rx(@"\bprintf\s*\("), "printf：按格式字符串输出。%d 整数、%lld long long、%s 字符串、%.2f 两位小数、\\n 换行。"),
        new(CLike, Rx(@"\bscanf\s*\("), "scanf：按格式从 stdin 读输入。普通变量前面要加 & 取地址；数组/字符串名本身已是地址，不用加。"),
        new(CLike, Rx(@"\b(getchar|putchar)\s*\("), "逐个字符读写：getchar 返回下一个字符（读到结尾返回 EOF），putchar 输出一个字符。"),
        new(CLike, Rx(@"\b(long\s+long|double|float|char|int)\s+\**\w+"), "声明变量：前面的类型决定占多大内存、能表示什么范围。"),
        new(CLike, Rx(@"\bfor\s*\("), "for 循环：先初始化，再判断继续条件，每轮结束后更新计数器。"),
        new(CLike, Rx(@"\bwhile\s*\("), "while 循环：条件为真就重复执行，适合次数不固定的场景。"),
        new(CLike, Rx(@"\b(if|else\s+if|else)\b"), "条件分支：按条件选择执行路径，从上往下依次判断。"),
        new(CLike, Rx(@"\b(malloc|calloc|realloc)\s*\("), "在堆上申请内存；申请到的内存不会自动清零（calloc 会），用完必须 free。"),
        new(CLike, Rx(@"\bfree\s*\("), "归还 malloc 申请的内存；free 之后那块地址不能再访问。"),
        new(CLike, Rx(@"\b(struct|union|enum)\b"), "定义/使用自定义类型：把多个字段打包在一起，或给整数常量起名字。"),
        new(CLike, Rx(@"->"), "p->field 是指针访问结构体成员，等价于 (*p).field。"),
        new(CLike, Rx(@"\bsizeof\s*\("), "sizeof 算类型/变量占多少字节；编译期就能确定，不会真的运行表达式。"),
        new(CLike, Rx(@"\b(strlen|strcmp|strcpy|strcat|strncpy)\s*\("), "C 字符串函数：strlen 数长度、strcmp 比较、strcpy/strcat 复制拼接，都要自己保证目标缓冲区够大。"),
        new(CLike, Rx(@"\b(fopen|fclose|fgets|fread|fwrite|fprintf)\s*\("), "文件操作：fopen 打开得到 FILE*，读写完 fclose 关闭；失败时返回 NULL。"),
        new(CLike, Rx(@"\b(switch|case|break)\b"), "switch 多分支：按值跳转，case 末尾通常要 break，否则会继续往下执行。"),
        new(CLike, Rx(@"\bassert\s*\("), "断言：调试期条件不成立就终止程序；发布版定义 NDEBUG 可以去掉。"),
        new(CLike, Rx(@"\bNULL\b"), "NULL 表示空指针；解引用空指针会崩溃。"),

        // ── Python ─────────────────────────────────────────
        new(Py, Rx(@"^\s*(import|from)\s+(?<x>[\w.]+)"), "导入模块 {x}：把它的名字拿进当前命名空间。"),
        new(Py, Rx(@"^\s*def\s+(?<x>\w+)\s*\("), "定义函数 {x}：冒号后缩进的部分是函数体。"),
        new(Py, Rx(@"^\s*class\s+(?<x>\w+)"), "定义类 {x}：用 class 声明对象模板，__init__ 负责初始化。"),
        new(Py, Rx(@"__name__\s*==\s*[""']__main__[""']"), "只有直接运行这个文件时才执行下面的代码；被 import 时不执行。"),
        new(Py, Rx(@"^\s*for\s+.*\s+in\s+.*:"), "for 循环：依次从序列里取出元素，每轮执行一次循环体。"),
        new(Py, Rx(@"^\s*while\s+.*:"), "while 循环：条件为真就继续，注意循环里要让条件最终变假。"),
        new(Py, Rx(@"^\s*(if|elif|else)\b.*:"), "条件分支：按缩进确定属于哪个分支。"),
        new(Py, Rx(@"^\s*return\b"), "返回结果给调用者；没有 return 时函数返回 None。"),
        new(Py, Rx(@"\bprint\s*\("), "print：把值输出到 stdout，多个参数之间默认用空格分隔。"),
        new(Py, Rx(@"\bsys\.stdin\b"), "sys.stdin 是标准输入；read() 一次读完，readline() 读一行。"),
        new(Py, Rx(@"^\s*(try|except|finally|raise)\b"), "异常处理：try 里放可能出错的代码，except 捕获，finally 一定执行。"),
        new(Py, Rx(@"^\s*with\s+"), "with：进入时调用 __enter__，退出时调用 __exit__ 自动清理（文件、锁、连接）。"),
        new(Py, Rx(@"\blambda\b"), "lambda：匿名函数，只能写一个表达式，常用于排序 key、回调。"),
        new(Py, Rx(@"\[\s*.*\s+for\s+.*\]"), "列表推导式：一行完成「遍历 + 筛选 + 变换」，生成新列表。"),
        new(Py, Rx(@"\byield\b"), "yield：把函数变成生成器，按需逐个产出值，不一次性占满内存。"),
        new(Py, Rx(@"\basync\s+def\b|\bawait\b"), "async/await：异步函数与等待点，await 处会让出控制权给事件循环。"),
        new(Py, Rx(@"\bf[""']"), "f-string：花括号里的表达式会被求值后填进字符串。"),
        new(Py, Rx(@"\binput\s*\("), "input：从 stdin 读一行字符串，需要数字时自己 int()/float() 转换。"),
        new(Py, Rx(@"\brange\s*\("), "range：生成整数序列；range(a, b) 是左闭右开，不含 b。"),
        new(Py, Rx(@"\b(len|sum|min|max|sorted|enumerate|zip)\s*\("), "Python 内置函数：len 长度、sum 求和、min/max 最值、sorted 排序、enumerate 带下标、zip 并行遍历。"),
        new(Py, Rx(@"^\s*\w+\s*=\s*"), "赋值：把右边的结果绑定到左边的名字；Python 变量只是对象的引用。"),

        // ── JavaScript ─────────────────────────────────────
        new(Js, Rx(@"\b(const|let|var)\s+(?<x>\w+)"), "声明变量 {x}：const 不能重新绑定，let 块级作用域，var 是旧写法。"),
        new(Js, Rx(@"\bfunction\s+(?<x>\w+)"), "定义函数 {x}；函数是一等公民，可以赋值、传参、返回。"),
        new(Js, Rx(@"=>"), "箭头函数：`(参数) => 表达式`；它没有自己的 this，继承外层。"),
        new(Js, Rx(@"\bconsole\.log\s*\("), "console.log：把值打印到 stdout（Node 里末尾会自动换行）。"),
        new(Js, Rx(@"\brequire\s*\("), "require：CommonJS 的模块加载；Node 内置模块（fs/http/path）也这样拿。"),
        new(Js, Rx(@"^\s*import\s+"), "ES Module 的 import：从别的模块拿导出，模块默认是严格模式。"),
        new(Js, Rx(@"\bfor\s*\("), "for 循环：初始化；继续条件；每轮更新。"),
        new(Js, Rx(@"\bfor\s*\(.*\bof\b"), "for...of：直接遍历数组/可迭代对象的值。"),
        new(Js, Rx(@"\bwhile\s*\("), "while 循环：条件为真就重复执行。"),
        new(Js, Rx(@"\b(if|else)\b\s*[\({]?"), "条件分支：按条件选择执行路径。"),
        new(Js, Rx(@"\breturn\b"), "返回结果；没有 return 时函数返回 undefined。"),
        new(Js, Rx(@"\bJSON\.(parse|stringify)\s*\("), "JSON.parse 把字符串变对象，JSON.stringify 把对象变字符串。"),
        new(Js, Rx(@"\bfs\.readFileSync\s*\("), "同步读文件；传 0 表示读标准输入，'utf8' 表示按文本解码。"),
        new(Js, Rx(@"\bprocess\.stdin\b"), "process.stdin 是标准输入流；逐块读或一次性读完都可以。"),
        new(Js, Rx(@"\b(async|await|Promise)\b"), "异步：Promise 表示未来结果，await 等它完成，async 函数返回 Promise。"),
        new(Js, Rx(@"\.(then|catch|finally)\s*\("), "Promise 链：then 处理成功、catch 处理失败、finally 收尾。"),
        new(Js, Rx(@"\b(document\.|querySelector|addEventListener)"), "DOM 操作：选元素、绑事件；浏览器代码才有这些 API。"),
        new(Js, Rx(@"\b(class|extends|constructor)\b"), "类/继承：本质是原型链的语法糖，constructor 里初始化实例。"),
        new(Js, Rx(@"\bthis\b"), "this 由调用方式决定；箭头函数继承外层 this。"),
        new(Js, Rx(@"^\s*(try|catch|finally|throw)\b"), "错误处理：throw 抛错，try/catch 捕获，finally 收尾。"),
        new(Js, Rx(@"\.(map|filter|reduce|forEach)\s*\("), "数组方法：map 变换、filter 筛选、reduce 累加、forEach 遍历。"),
        new(Js, Rx(@"\bsetTimeout\s*\("), "setTimeout：至少等这么久后执行一次；时间不保证精确。"),
        new(Js, Rx(@"^\s*module\.exports\b"), "CommonJS 导出：把值挂到 module.exports，别的文件 require 就能拿到。"),

        // ── HTML ───────────────────────────────────────────
        new(Html, Rx(@"<!doctype\s+html", RegexOptions.IgnoreCase), "<!doctype html>：告诉浏览器用标准模式渲染。"),
        new(Html, Rx(@"<html\b"), "<html>：文档根元素；lang 属性声明页面语言。"),
        new(Html, Rx(@"<head\b"), "<head>：放不显示在页面里的元信息（字符集、标题、样式表）。"),
        new(Html, Rx(@"<meta\b"), "<meta>：文档级元信息，如 charset、viewport、description。"),
        new(Html, Rx(@"<link\b"), "<link>：引入外部资源，最常见的是样式表。"),
        new(Html, Rx(@"<script\b"), "<script>：引入或内联 JS；defer 等解析完再执行，async 下载完就执行。"),
        new(Html, Rx(@"<style\b"), "<style>：内联样式表。"),
        new(Html, Rx(@"<h[1-6]\b"), "标题标签：h1 是页面主标题，层级按内容结构用，不要跳级。"),
        new(Html, Rx(@"<(div|span)\b"), "通用容器：div 是块级、span 是行内，本身没有语义，只在没有更合适的标签时用。"),
        new(Html, Rx(@"<(header|nav|main|article|section|aside|footer)\b"), "语义化结构标签：告诉读屏和搜索引擎这块是页眉/导航/主内容/文章/侧栏/页脚。"),
        new(Html, Rx(@"<a\b"), "链接：href 指向目标地址，target=\"_blank\" 会新窗口打开。"),
        new(Html, Rx(@"<img\b"), "图片：src 是地址，alt 是替代文字（加载失败、读屏时用）。"),
        new(Html, Rx(@"<form\b"), "表单：method 决定提交方式，action 决定提交到哪。"),
        new(Html, Rx(@"<(input|label|button|select|textarea)\b"), "表单控件：input 输入、label 关联字段、button 提交，name 决定提交的字段名。"),
        new(Html, Rx(@"<table\b|<(tr|td|th)\b"), "表格：只用于表格数据；th 是表头、td 是单元格。"),
        new(Html, Rx(@"<(ul|ol|li)\b"), "列表：ul 无序、ol 有序，li 是列表项。"),
        new(Html, Rx(@"</\w+>"), "结束标签：和最近的同名开始标签配对，中间是它的内容。"),

        // ── CSS ────────────────────────────────────────────
        new(Css, Rx(@"^[^{}]+\{" ), "选择器 + 声明块：花括号里的属性只作用于匹配到的元素。"),
        new(Css, Rx(@"display\s*:"), "display 决定盒子类型：block/flex/grid/none 等。"),
        new(Css, Rx(@"(flex|grid)\b"), "flex/grid 布局：一维排列用 flex，二维网格用 grid。"),
        new(Css, Rx(@"@media\b"), "@media 媒体查询：按屏幕宽度等条件应用不同样式（响应式）。"),
        new(Css, Rx(@"(margin|padding)\s*:"), "margin 是外边距、padding 是内边距；两者都不算进内容宽高（取决于 box-sizing）。"),
        new(Css, Rx(@"position\s*:"), "position：static/relative/absolute/fixed/sticky，决定元素怎么定位。"),
        new(Css, Rx(@"(color|background)\s*:"), "颜色/背景；注意文字与背景的对比度要够。"),
        new(Css, Rx(@"font-(size|weight|family)\s*:"), "字体设置：字号、字重、字体族。"),
        new(Css, Rx(@"z-index\s*:"), "z-index 控制堆叠顺序，只在定位元素上生效。"),
        new(Css, Rx(@"!important"), "!important 强制覆盖其他规则；能不用就不用，会让样式难维护。"),

        // ── Bash / Linux ───────────────────────────────────
        new(Sh, Rx(@"^\s*(sudo|apt|apt-get|dnf|yum|apk)\b"), "包管理/提权：安装软件或执行需要管理员权限的命令。"),
        new(Sh, Rx(@"\b(systemctl|journalctl|service)\b"), "服务管理：systemctl 启停/看状态，journalctl 看日志。"),
        new(Sh, Rx(@"^\s*(cd|pwd|ls|cat|echo|rm|cp|mv|mkdir|touch)\b"), "文件/目录操作：切换、查看、复制、移动、删除。"),
        new(Sh, Rx(@"\b(chmod|chown|umask)\b"), "权限设置：chmod 改读/写/执行位，chown 改所有者。"),
        new(Sh, Rx(@"\b(ps|top|htop|kill|pkill|killall)\b"), "进程：查看运行中的程序，或发信号结束它。"),
        new(Sh, Rx(@"\b(grep|sed|awk|cut|sort|uniq|wc|head|tail)\b"), "文本处理工具：查找、替换、按列处理、排序去重、统计行数。"),
        new(Sh, Rx(@"\b(ssh|scp|rsync)\b"), "远程：登录远程机器或传输文件。"),
        new(Sh, Rx(@"\b(df|du|mount|lsblk)\b"), "磁盘：看分区占用、目录大小、挂载情况。"),
        new(Sh, Rx(@"\b(tar|gzip|unzip|zip)\b"), "压缩/解压：tar -xzf 解压、tar -czf 打包压缩。"),
        new(Sh, Rx(@"\b(crontab|cron)\b"), "定时任务：按五段式时间表达式周期执行。"),
        new(Sh, Rx(@"\bexport\s+\w+="), "环境变量：export 对当前 shell 及其子进程生效。"),
        new(Sh, Rx(@"\|"), "管道：把前一个命令的 stdout 接到后一个命令的 stdin。"),
        new(Sh, Rx(@"\d?>"), "重定向：> 覆盖写文件、>> 追加、2> 接错误输出。"),

        // ── Dockerfile ─────────────────────────────────────
        new(Docker, Rx(@"^\s*FROM\s+(?<x>\S+)"), "基础镜像 {x}：后面所有指令都从它开始叠加。"),
        new(Docker, Rx(@"^\s*WORKDIR\s+"), "工作目录：后续指令都在这个目录里执行，不存在会自动创建。"),
        new(Docker, Rx(@"^\s*COPY\s+"), "把宿主机文件复制进镜像；放在依赖安装之后可以利用层缓存。"),
        new(Docker, Rx(@"^\s*RUN\s+"), "构建时执行命令，生成新的一层；尽量合并命令、清理缓存。"),
        new(Docker, Rx(@"^\s*(CMD|ENTRYPOINT)\s+"), "容器启动命令：ENTRYPOINT 固定入口，CMD 提供默认参数。"),
        new(Docker, Rx(@"^\s*EXPOSE\s+"), "声明容器监听的端口（文档作用，实际映射靠 -p）。"),
        new(Docker, Rx(@"^\s*ENV\s+"), "构建期环境变量，会留在镜像里；密钥不要写这里。"),
        new(Docker, Rx(@"^\s*USER\s+"), "切换运行用户；用非 root 用户跑容器更安全。"),
        new(Docker, Rx(@"^\s*VOLUME\s+"), "声明数据卷挂载点，数据不随容器删除而丢。"),

        // ── Dart / Flutter ─────────────────────────────────
        new(Dart, Rx(@"\bclass\s+(?<x>\w+)\s+extends\s+StatefulWidget"), "有状态组件 {x}：状态放在对应的 State 类里。"),
        new(Dart, Rx(@"\bclass\s+(?<x>\w+)\s+extends\s+StatelessWidget"), "无状态组件 {x}：只根据构造参数渲染。"),
        new(Dart, Rx(@"\bbuild\s*\(\s*BuildContext"), "build 方法：返回当前状态的 UI 树，不要在这里做重活。"),
        new(Dart, Rx(@"\bsetState\s*\("), "setState：告诉框架数据变了，请重建这个组件。"),
        new(Dart, Rx(@"\b(Future|async|await)\b"), "异步：Future 表示未来值，async/await 用同步写法等待它。"),
        new(Dart, Rx(@"\b(const|final|var)\s+\w+"), "变量声明：const 编译期常量、final 只能赋值一次、var 自动推断类型。"),
        new(Dart, Rx(@"\b(Widget|Row|Column|Stack|Container|Expanded)\b"), "Widget：Flutter 的 UI 由这些不可变组件组合而成。"),
        new(Dart, Rx(@"\bNavigator\.(push|pop)\b"), "页面导航：push 打开新页面，pop 返回。"),
    ];

    private static readonly Dictionary<string, string> CategoryOf = new(StringComparer.OrdinalIgnoreCase)
    {
        ["c"] = "c",
        ["cpp"] = "cpp",
        ["c++"] = "cpp",
        ["python"] = "python",
        ["javascript"] = "javascript",
        ["js"] = "javascript",
        ["html"] = "html",
        ["css"] = "html",
        ["bash"] = "linux",
        ["sh"] = "linux",
        ["shell"] = "linux",
        ["docker"] = "docker",
        ["dockerfile"] = "docker",
        ["flutter"] = "flutter",
        ["dart"] = "flutter",
    };

    private static readonly string[] ScriptLangs = ["c", "python", "javascript"];

    public static bool IsCodeLanguage(string info)
    {
        var lang = NormalizeLang(info);
        return CategoryOf.ContainsKey(lang) && lang is not ("text" or "json" or "yaml" or "sql");
    }

    public static string NormalizeLang(string info)
    {
        var first = (info ?? string.Empty).Trim().ToLowerInvariant();
        var space = first.IndexOf(' ');
        if (space > 0) first = first[..space];
        return first switch
        {
            "py" => "python",
            "js" => "javascript",
            "ts" => "javascript",
            "jsx" => "javascript",
            "tsx" => "javascript",
            "node" => "javascript",
            "c++" => "cpp",
            "sh" => "bash",
            "shell" => "bash",
            "dockerfile" => "docker",
            "dart" => "flutter",
            "htm" => "html",
            _ => first,
        };
    }

    /// <summary>逐行讲解；空行和讲不清的行会被跳过。</summary>
    public static List<CodeLineNote> Explain(string code, string langInfo)
    {
        var lang = NormalizeLang(langInfo);
        var category = CategoryOf.TryGetValue(lang, out var cat) ? cat : lang;
        var notes = new List<CodeLineNote>();
        var lines = (code ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var raw = lines[i];
            var text = raw.Trim();
            if (text.Length == 0) continue;
            if (text is "{" or "}" or "};" or "});" or ")" or "});") continue;

            var note = CommentNote(text, lang);
            note ??= RuleNote(text, lang);
            note ??= GlossaryNote(text, category);

            if (!string.IsNullOrWhiteSpace(note))
            {
                if (notes.Count > 0 && notes[^1].Note == note && i - notes[^1].Line <= 2)
                    continue; // 连续几行同一件事，只标第一行，避免刷屏
                notes.Add(new CodeLineNote(i + 1, text.Length > 100 ? text[..100] + "…" : text, note));
            }
        }
        return notes;
    }

    private static string? CommentNote(string text, string lang)
    {
        // 只把「整行注释」当作讲解：行尾注释常常在说别的事（比如打印结果），
        // 拿它解释这一行会误导初学者。
        if (lang is "c" or "cpp" or "javascript")
        {
            if (text.StartsWith("//", StringComparison.Ordinal) && text.Length > 3)
                return Clean(text[2..]);
            if (text.StartsWith("/*", StringComparison.Ordinal) && text.Length > 4)
                return Clean(text.TrimStart('/', '*').TrimEnd('*', '/'));
        }
        else if (lang == "python")
        {
            if (text.StartsWith("#", StringComparison.Ordinal) && text.Length > 2)
                return Clean(text[1..]);
        }
        else if (lang == "html")
        {
            if (text.StartsWith("<!--", StringComparison.Ordinal) && text.Length > 6)
                return Clean(text[4..].Replace("-->", string.Empty));
        }
        else if (lang is "bash" or "docker")
        {
            if (text.StartsWith("#", StringComparison.Ordinal) && !text.StartsWith("#!", StringComparison.Ordinal)
                && text.Length > 2)
                return Clean(text[1..]);
        }
        else if (lang == "css")
        {
            if (text.StartsWith("/*", StringComparison.Ordinal) && text.Length > 4)
                return Clean(text.TrimStart('/', '*').TrimEnd('*', '/'));
        }
        else if (lang == "flutter")
        {
            if (text.StartsWith("//", StringComparison.Ordinal) && text.Length > 3)
                return Clean(text[2..]);
        }
        return null;
    }

    private static string Clean(string comment) => comment.Trim().Trim('*', '/', '-', ' ').Trim();

    private static string? RuleNote(string text, string lang)
    {
        foreach (var rule in Rules)
        {
            if (!rule.Langs.Contains(lang, StringComparer.OrdinalIgnoreCase)) continue;
            var match = rule.Pattern.Match(text);
            if (!match.Success) continue;
            var note = rule.Note;
            if (match.Groups["x"].Success)
                note = note.Replace("{x}", match.Groups["x"].Value);
            return note;
        }
        return null;
    }

    private static string? GlossaryNote(string text, string category)
    {
        if (!ScriptLangs.Contains(category) && category is not ("cpp" or "html" or "linux" or "docker" or "flutter"))
            return null;
        var hits = KeywordGlossary.Detect(text, category, 2);
        if (hits.Count == 0) return null;
        return "本行用到：" + string.Join("；", hits.Select(h => $"{h.Term.Term}（{h.Term.Meaning}）"));
    }

    private static Regex Rx(string pattern, RegexOptions options = RegexOptions.None) =>
        new(pattern, RegexOptions.Compiled | options);
}
