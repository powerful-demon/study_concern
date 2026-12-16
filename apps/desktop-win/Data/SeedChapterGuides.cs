namespace HongJiInn.Desktop.Data;

/// <summary>
/// v0.11 章节导读：在每一章开始前，先讲清「这一章解决什么问题、要先懂哪几个词、
/// 代码长什么样、按什么顺序读、最容易错在哪」。
///
/// 数据是手写的，不是从正文自动抽的：章节导读写的是「读法」，不是内容摘要，
/// 自动生成只会得到同义反复。关键词引用 <see cref="KeywordGlossary"/> 里的词条，
/// 每章额外给一句「在这一章里它具体指什么」。
/// </summary>
public static class SeedChapterGuides
{
    public sealed record KeywordNote(string Term, string Here);

    public sealed record Guide(
        string ChapterId,
        string Eyebrow,
        string Goal,
        string[] Outcomes,
        KeywordNote[] Keywords,
        string PrimerMd,
        string[] Route,
        string[] Pitfalls,
        string KbNote);

    public static Guide? Find(string chapterId) =>
        All.FirstOrDefault(g => string.Equals(g.ChapterId, chapterId, StringComparison.Ordinal));

    public static readonly Guide[] All =
    [
        new(
            ChapterId: "c",
            Eyebrow: "CHAPTER · C 语言",
            Goal: "C 是一门「把控制权和安全责任一起交给你」的语言。这一章从编译模型、类型、指针一路讲到内存、结构体、标准库和工程化，目标不是背语法，而是能判断一段代码在什么情况下会出问题。",
            Outcomes:
            [
                "能说清一个 .c 文件从源码到可执行文件经过哪四步，以及每类报错发生在哪一步",
                "能看懂指针、数组、字符串之间的关系，知道什么时候会越界或悬垂",
                "能独立写一个 50 行以内、通过 gcc -std=c11 -Wall 的小程序",
            ],
            Keywords:
            [
                new("编译", "每个示例都要经过「预处理 → 编译 → 汇编 → 链接」，第 2 关专门讲工具链。"),
                new("#include", "几乎每个示例的第一行，它把 printf/scanf 的声明复制进来。"),
                new("指针", "第 5 关开始是重头戏：`&x` 取地址、`*p` 解引用，数组名会退化成指针。"),
                new("数组", "第 9 关讲字符串、第 12 关讲数据结构，都建立在对连续内存的理解上。"),
                new("字符串", "C 字符串是 `'\\0'` 结尾的字符数组，长度要自己数、比较要用 strcmp。"),
                new("未定义行为", "第 18 关整章在讲；越界、读未初始化变量、有符号溢出都算。"),
                new("malloc / free", "第 6 关内存管理、第 12 关链表都靠它，谁申请谁释放。"),
                new("结构体", "第 7 关：把多个字段打包成新类型，是链表的节点、也是模块化数据的基础。"),
            ],
            PrimerMd: """
                这一章的代码都以一个 `main` 函数为入口，从标准输入读、往标准输出写。先认三样东西：

                ```c
                #include <stdio.h>          /* 引入标准输入输出库 */

                int main(void) {
                    int n = 0;              /* 声明 + 初始化 */
                    scanf("%d", &n);        /* 读输入：& 取地址 */
                    printf("%d\n", n);      /* 按格式输出：%d 整数、\n 换行 */
                    return 0;               /* 0 表示正常结束 */
                }
                ```

                每行在做什么、`#include` 为什么不是「导入库」、`&n` 为什么不能省，正文里都会展开；先有个整体印象再读，效率高得多。
                """,
            Route:
            [
                "第 1–4 关：编译模型、工具链、类型、流程控制。读完后你应该能自己写 hello world 并解释每一行。",
                "第 5–10 关：指针、内存、结构体、预处理、字符串、文件。这是 C 的分水岭，建议每关都跑一遍示例。",
                "第 11–20 关：标准库、数据结构、系统编程、工程化、调试与陷阱。按需精读，做项目时再回来查。",
            ],
            Pitfalls:
            [
                "把 `#include` 当成 Python 的 import：它只是文本复制，不负责链接。",
                "看到 `int` 就以为能装下所有整数：1e9 的平方会溢出，要用 long long。",
                "数组越界、读未初始化变量「测试时没崩」就以为没问题：那是未定义行为，换编译器就可能出事。",
            ],
            KbNote: "知识库里的《C 语言手册》是同一套内容的原文，适合查细节；这里是学习路径，按关拆好、每关配可运行示例和关键词。"),

        new(
            ChapterId: "py",
            Eyebrow: "CHAPTER · Python 语言",
            Goal: "Python 用缩进和动态类型换来了极高的表达效率。这一章从解释器、内置类型、函数和类讲到迭代器、并发、数据科学包和 CPython 内部，重点是「知道每一步背后发生了什么」，而不是只会调库。",
            Outcomes:
            [
                "能说清列表/字典/集合各自的查找成本，并为一道题选对容器",
                "能写出带类型注解、带异常处理、能跑 pytest 的小模块",
                "能判断什么时候该用 async、什么时候该用多进程（GIL 的边界）",
            ],
            Keywords:
            [
                new("解释器", "安装包内置 CPython 3.12；示例和题目都由它执行，不依赖系统 Python。"),
                new("列表 list", "第 3 关讲内置类型，题目里的数组基本都用 list 处理。"),
                new("字典 dict", "两数之和、词频统计这类题的核心：用空间换时间，把查找降到 O(1)。"),
                new("推导式", "第 3–4 关之后会反复出现，一行完成筛选 + 变换。"),
                new("生成器", "第 8 关：处理大文件、大序列时不要一次性建列表。"),
                new("异常", "第 9 关：不要用裸 except 吞掉所有错误，要捕获具体的异常类型。"),
                new("类型注解", "第 6 关：`list[int]`、`X | None` 这些写法运行时不检查，但工具和 FastAPI 都靠它。"),
                new("pandas", "第 12 关与题集里的表格题：按列向量化，别写逐行 for 循环。"),
                new("FastAPI", "第 13 关与接口题：路由 + Pydantic 模型 + 自动文档。"),
                new("GIL", "第 11 关：CPU 密集任务用多进程，I/O 密集用线程/异步。"),
            ],
            PrimerMd: """
                Python 的代码块靠缩进，不靠大括号；一个函数从 `def` 开始，冒号后换行缩进：

                ```python
                import sys

                def main() -> None:
                    data = sys.stdin.read().split()   # 一次读完，按空白切分
                    n = int(data[0])
                    total = sum(range(1, n + 1))      # 内置函数 + 生成器
                    print(total)                      # 输出到 stdout

                if __name__ == "__main__":
                    main()
                ```

                先认 `import`、`def`、缩进、`print` 这四样，后面每一关的代码都长在这个骨架上。
                """,
            Route:
            [
                "第 1–4 关：解释器、环境、内置类型、流程控制与函数。先把「缩进即作用域」练熟。",
                "第 5–11 关：类、类型注解、模块、迭代器、异常、对象模型、并发。这是从会写到写好的分界。",
                "第 12–20 关：数据科学、Web、测试、工程化、标准库、CPython 内部。按方向挑着读，做项目时回来查。",
            ],
            Pitfalls:
            [
                "用 `def f(x=[])` 当默认参数：默认列表在多次调用间共享，是经典坑。",
                "以为 `del` 会立刻释放内存：它只删名字，引用计数归零才回收。",
                "在 async 函数里调用阻塞 API：整个事件循环会被卡住。",
            ],
            KbNote: "知识库里的《Python 手册》是原文，适合查 API；学习路径这边每关多了关键词、可运行示例和自测，读完能立刻验证。"),

        new(
            ChapterId: "js",
            Eyebrow: "CHAPTER · JavaScript 语言",
            Goal: "JavaScript 的坑大多不在语法，而在 this、原型、异步和事件循环这些「运行时约定」。这一章从类型和对象讲到闭包、原型、Promise、DOM 和 Node，目标是能读懂别人写的 JS，也能解释它为什么这样跑。",
            Outcomes:
            [
                "能说清 let/const/var 的区别、`===` 与 `==` 的区别、this 由谁决定",
                "能写出基于 Promise/async 的异步流程，并解释微任务与宏任务的执行顺序",
                "能用 Node.js 读写文件、起一个最小 HTTP 服务",
            ],
            Keywords:
            [
                new("引擎", "安装包内置 Node.js 26；实验室的 JavaScript 题都在这上面跑。"),
                new("let / const", "第 3 关：默认用 const，需要重新赋值才用 let，var 只在读老代码时出现。"),
                new("函数 function", "第 5 关：普通函数和箭头函数的 this 行为不一样。"),
                new("闭包", "第 5 关：循环里用 var 注册回调、结果全是最后一个值，就是闭包的经典坑。"),
                new("原型", "第 6 关：`class` 只是原型继承的语法糖，方法在 prototype 上。"),
                new("this", "第 5 关：`obj.f()` 里 this 是 obj；拆出来单独调用就丢了。"),
                new("Promise", "第 9 关：`then` 返回新 Promise，错误要 `catch` 或 `try/await`。"),
                new("事件循环", "第 9–10 关：同步代码先跑完，微任务优先于宏任务。"),
                new("DOM", "第 8 关：浏览器里的一切交互都从选元素、绑事件开始。"),
                new("Node.js 模块", "第 16 关：fs/http/path/process 是服务端最常用的四个内置模块。"),
            ],
            PrimerMd: """
                JavaScript 的代码块用大括号，语句以分号结尾（可省略但建议写）；函数是一等公民：

                ```javascript
                const fs = require('fs');

                function main() {
                  const data = fs.readFileSync(0, 'utf8').split(/\s+/).filter(Boolean);
                  const n = Number(data[0]);
                  let total = 0;
                  for (let i = 1; i <= n; i++) total += i;
                  console.log(total);            // 输出到 stdout
                }

                main();
                ```

                先认 `const`/`let`、函数、`require`、`console.log` 这四样；this、原型、异步这些「运行时约定」后面几关专门讲。
                """,
            Route:
            [
                "第 1–4 关：运行环境、语法基元、对象与数组。先把类型和 `===` 弄清楚。",
                "第 5–10 关：函数与 this、原型与类、模块与 DOM、事件、异步、执行机制。这是 JS 的核心难点。",
                "第 11–20 关：错误处理、渲染性能、测试、工程化、TypeScript、Node 服务端、设计模式、存储、面试与速查。",
            ],
            Pitfalls:
            [
                "用 `==` 比较：`'1' == 1` 为 true，隐式转换会埋雷，统一用 `===`。",
                "在循环里用 var 声明并注册回调：闭包共享同一个变量，结果全是最后一项。",
                "以为 `setTimeout(fn, 0)` 会立刻执行：它要等当前同步代码和微任务都跑完。",
            ],
            KbNote: "知识库里的《JavaScript 手册》是原文；学习路径这边每关都有可运行示例、关键词和自测，适合按顺序练。"),

        new(
            ChapterId: "v9.html",
            Eyebrow: "READING · HTML",
            Goal: "HTML 不是「画页面」，而是用标签描述文档的结构与语义。这一章建立整体认知：语义化到底解决什么、表单为什么总出问题、浏览器如何把 HTML 变成 DOM。",
            Outcomes:
            [
                "能区分 HTML / CSS / JavaScript 各自负责什么，不在 HTML 里找判断和循环",
                "能写出语义正确的页面骨架，并解释 header/nav/main/article 的用途",
                "能看懂表单的 name、label、required 各自在提交和校验里起什么作用",
            ],
            Keywords:
            [
                new("标签", "整章的基本单位：`<h1>` 是标题、`<p>` 是段落、`<button>` 是按钮。"),
                new("语义化", "本章的主线：为什么用 `<header>` 而不是 `<div class=\"header\">`。"),
                new("DOM", "浏览器解析 HTML 后得到的节点树，JS 操作的就是它。"),
                new("表单", "本章后半段的重点：`<form>`、`<input>`、`<label>` 与提交行为。"),
                new("无障碍", "语义化最直接的收益：屏幕阅读器和键盘用户能不能用。"),
                new("script", "`defer` / `async` 决定脚本什么时候执行，和第 7 章 DOM 相关。"),
            ],
            PrimerMd: """
                HTML 由「标签 + 属性 + 文本」组成，标签成对出现：

                ```html
                <!doctype html>
                <html lang="zh-CN">
                <head>
                  <meta charset="utf-8">
                  <title>商品详情</title>
                </head>
                <body>
                  <h1>无线耳机</h1>
                  <p class="price">¥ 299</p>
                  <button id="buy">立即购买</button>
                </body>
                </html>
                ```

                读的时候先看结构：谁包着谁（嵌套）、哪个标签表达什么含义（语义）、属性在配置什么。
                """,
            Route:
            [
                "第 1–4 关：HTML 是什么、标准与版本、文档结构、语义化。先把「描述结构」这个定位立住。",
                "第 5–12 关：文本、链接、图片、列表、表格、表单、无障碍。每关都对照一个真实页面看。",
                "第 13–20 关：多媒体、canvas/svg、元信息、SEO、性能与常见面试题。按需精读。",
            ],
            Pitfalls:
            [
                "用 `<div>` 堆出所有结构：屏幕阅读器读不出重点，SEO 也抓不到。",
                "表单控件不配 `<label>`：点击文字无法聚焦输入框，读屏也读不出字段名。",
                "把 `<table>` 当布局工具：表格只用于表格数据。",
            ],
            KbNote: "知识库是本手册的原文，适合全文检索；学习路径这边每关开头有导读和关键词、结尾有 3 道自测，读完能确认自己真的看懂了。"),

        new(
            ChapterId: "v9.nodejs",
            Eyebrow: "READING · Node.js",
            Goal: "Node.js 把 JavaScript 带到服务端，核心不是语法，而是「单线程 + 事件循环 + 非阻塞 I/O」这套运行时模型。这一章从模块系统讲到 fs、http、流、进程和部署。",
            Outcomes:
            [
                "能解释 Node 为什么适合 I/O 密集、不适合 CPU 密集",
                "能用 fs/path/http 写一个最小服务，并知道什么时候该用 Stream",
                "能看懂 package.json、环境变量和错误处理在工程里的位置",
            ],
            Keywords:
            [
                new("运行时", "Node.js 就是 JS 的运行时；没有 DOM，多了 fs/http/process 这些能力。"),
                new("事件循环", "本章的底层主线：为什么回调、Promise、setTimeout 的执行顺序是这样。"),
                new("模块系统", "CommonJS 的 require 与 ESM 的 import 不能随便混用。"),
                new("fs", "读写文件：同步 API 会阻塞事件循环，服务端优先用异步。"),
                new("http", "内置 HTTP 模块，是 Express 这类框架的地基。"),
                new("Stream", "大文件、代理转发要用流，别把整个文件读进内存。"),
                new("process", "环境变量、命令行参数、退出码都从这里拿。"),
                new("worker_threads", "CPU 密集任务要开工作线程，别堵住主线程。"),
            ],
            PrimerMd: """
                Node 程序通常从一个入口文件开始，用 `require` 或 `import` 拿内置模块：

                ```javascript
                const http = require('http');

                const server = http.createServer((req, res) => {
                  res.writeHead(200, { 'Content-Type': 'text/plain; charset=utf-8' });
                  res.end('ok\n');
                });

                server.listen(3000, '127.0.0.1');
                ```

                重点看 `createServer` 的回调：请求来了才执行，这就是事件循环驱动的写法。
                """,
            Route:
            [
                "第 1–5 关：认识 Node、事件循环、模块、fs、path。先能读写文件。",
                "第 6–12 关：http、Buffer、Stream、process、环境变量、中间件、Express。能起服务、处理请求。",
                "第 13–20 关：错误处理、并发、调试、性能、安全、部署。做项目时对照读。",
            ],
            Pitfalls:
            [
                "在请求处理里用 `readFileSync`：单个慢请求会卡住所有请求。",
                "以为 Node 多线程：JS 执行是单线程的，并发靠事件循环和线程池。",
                "把密钥写进代码：应该走环境变量，别提交到仓库。",
            ],
            KbNote: "知识库是手册原文，适合查 API；学习路径每关有导读、关键词和自测，按顺序读能建立运行时模型。"),

        new(
            ChapterId: "v9.react",
            Eyebrow: "READING · React",
            Goal: "React 的核心是「UI = f(state)」：组件根据 props/state 渲染，状态变了就重新渲染。这一章从 JSX、状态、副作用讲到 Context、性能和服务端组件。",
            Outcomes:
            [
                "能说清 props 和 state 的区别，知道什么时候该把状态提上去",
                "能正确使用 useEffect 的依赖数组，避免死循环和旧值问题",
                "能判断一次重渲染是否必要，并用 Profiler 而不是猜来优化",
            ],
            Keywords:
            [
                new("组件", "本章的基本单位：一个返回 JSX 的函数。"),
                new("JSX", "看起来像 HTML，实际是 JS 表达式，编译后是 createElement。"),
                new("props", "父传子、只读；子组件不能改 props。"),
                new("state", "组件内部会变的数据，用 setState 触发重渲染。"),
                new("useState", "最基础的状态 Hook：`const [x, setX] = useState(0)`。"),
                new("useEffect", "副作用（请求、订阅、定时器）都放这里，依赖数组决定何时重跑。"),
                new("key", "列表项身份；用下标当 key 会在重排时错位。"),
                new("Context", "跨层级共享数据，避免 props 层层传递。"),
                new("性能", "先用 React DevTools Profiler 找瓶颈，再考虑 memo/拆分。"),
            ],
            PrimerMd: """
                一个函数组件接收 props、返回 JSX；状态用 Hook 声明：

                ```jsx
                import { useState } from 'react';

                function Counter({ step = 1 }) {
                  const [count, setCount] = useState(0);
                  return (
                    <button onClick={() => setCount(count + step)}>
                      点了 {count} 次
                    </button>
                  );
                }
                ```

                先认「组件 = 函数」「props 进、JSX 出」「setState 触发重渲染」这三件事。
                """,
            Route:
            [
                "第 1–5 关：组件、JSX、props、state、事件。先能写一个带交互的组件。",
                "第 6–12 关：副作用、受控组件、列表与 key、Context、useReducer、性能 Hooks、ref。",
                "第 13–20 关：路由、数据获取、SSR/RSC、错误边界、测试、性能与工程化。",
            ],
            Pitfalls:
            [
                "直接修改 state 对象：React 用引用比较，改了对象但引用没变不会重渲染。",
                "useEffect 依赖数组漏项：闭包读到旧值，界面不更新。",
                "把派生数据也放进 state：能从 props/state 算出来的就别存。",
            ],
            KbNote: "知识库是手册原文；学习路径每关多了导读、关键词和自测，读完能立刻检查自己是否理解了渲染模型。"),

        new(
            ChapterId: "v9.vue",
            Eyebrow: "READING · Vue",
            Goal: "Vue 的核心是响应式：数据变了，视图自动更新。这一章从模板、ref/reactive、computed 讲到组件通信、路由、Pinia 和性能。",
            Outcomes:
            [
                "能说清 ref 和 reactive 的区别，知道什么时候用 computed 而不是 watch",
                "能写出 props 进、emit 出的组件，并用 v-model 处理表单",
                "能判断哪些数据该放组件内、哪些该进 Pinia",
            ],
            Keywords:
            [
                new("响应式", "本章主线：Vue 3 用 Proxy 追踪依赖，数据变则视图更新。"),
                new("模板", "类 HTML 的模板 + `v-` 指令，最终编译成渲染函数。"),
                new("ref / reactive", "基本类型用 ref（.value 访问），对象用 reactive。"),
                new("computed", "由依赖推导出的缓存值，依赖不变就不重算。"),
                new("watch", "需要执行副作用（请求、打印、操作 DOM）时才用。"),
                new("props / emit", "父传子 props、子通知父 emit，单向数据流。"),
                new("v-model", "表单双向绑定的语法糖，本质是 value + input 事件。"),
                new("Pinia", "跨组件共享状态时再用，别把什么都塞进全局。"),
            ],
            PrimerMd: """
                一个 Vue 单文件组件由模板、脚本、样式三部分组成：

                ```vue
                <script setup>
                import { ref, computed } from 'vue';

                const count = ref(0);
                const doubled = computed(() => count.value * 2);
                </script>

                <template>
                  <button @click="count++">点了 {{ count }} 次（两倍：{{ doubled }}）</button>
                </template>
                ```

                先认 `ref` 的 `.value`、`computed` 的缓存、模板里的 `{{ }}` 插值。
                """,
            Route:
            [
                "第 1–5 关：组件、模板、响应式、ref/reactive、computed。先把响应式模型建立起来。",
                "第 6–12 关：watch、组件通信、v-model、列表渲染、生命周期、组合式 API、路由、Pinia。",
                "第 13–20 关：插槽、过渡、SSR、测试、性能、工程化。按需精读。",
            ],
            Pitfalls:
            [
                "解构 reactive 对象：解构出来的值会失去响应性，要用 toRefs。",
                "该用 computed 却用 watch 手动赋值：多一份状态就多一处不同步。",
                "v-for 用下标当 key：列表重排时会复用错节点。",
            ],
            KbNote: "知识库是手册原文；学习路径每关有导读、关键词和自测，适合按顺序建立响应式直觉。"),

        new(
            ChapterId: "v9.nextjs",
            Eyebrow: "READING · Next.js",
            Goal: "Next.js 把路由、渲染、数据获取和部署打包成一套约定。这一章围绕 App Router 讲清：哪些代码在服务端跑、哪些在客户端跑、缓存什么时候生效。",
            Outcomes:
            [
                "能说清服务端组件和客户端组件的边界，知道 useState 该放哪边",
                "能用 app/ 目录定义路由、布局、动态段和 API 路由",
                "能判断一个 fetch 该不该缓存、多久重新验证",
            ],
            Keywords:
            [
                new("App Router", "`app/` 下的目录结构就是路由；`page.tsx` 是页面、`layout.tsx` 是共享外壳。"),
                new("服务端组件", "默认在服务端渲染，不能直接用 useState/事件。"),
                new("客户端组件", "文件顶部 `'use client'`，才能用状态和浏览器 API。"),
                new("路由", "文件夹嵌套形成 URL，`[id]` 是动态段。"),
                new("数据获取", "服务端组件里直接 await fetch，框架负责去重和缓存。"),
                new("缓存", "fetch 默认缓存；用 revalidate / no-store 控制新鲜度。"),
                new("API 路由", "`app/api/**/route.ts` 导出 GET/POST，就是后端接口。"),
                new("SSR / SSG / ISR", "三种渲染策略，按数据新鲜度和成本选。"),
            ],
            PrimerMd: """
                App Router 的页面就是一个默认导出的组件，路由由文件位置决定：

                ```tsx
                // app/posts/[id]/page.tsx
                export default async function PostPage({ params }: { params: { id: string } }) {
                  const res = await fetch(`https://api.example.com/posts/${params.id}`);
                  const post = await res.json();
                  return <article><h1>{post.title}</h1><p>{post.body}</p></article>;
                }
                ```

                注意它是 `async` 的：服务端组件可以直接 await，客户端组件不行。
                """,
            Route:
            [
                "第 1–5 关：App Router、页面与布局、服务端/客户端组件、路由。先分清代码跑在哪。",
                "第 6–12 关：数据获取、缓存、API 路由、中间件、metadata、图片优化。",
                "第 13–20 关：渲染策略、部署、性能、测试、常见坑。按需精读。",
            ],
            Pitfalls:
            [
                "在服务端组件里用 useState：会直接报错，要拆出客户端组件。",
                "以为 fetch 每次都拿最新数据：默认可能命中缓存，要显式 revalidate。",
                "把敏感逻辑写进客户端组件：`'use client'` 的代码会打包进浏览器。",
            ],
            KbNote: "知识库是手册原文；学习路径每关有导读、关键词和自测，读完能确认自己分清了服务端/客户端边界。"),

        new(
            ChapterId: "v9.fastapi",
            Eyebrow: "READING · FastAPI",
            Goal: "FastAPI 把「类型注解」变成接口契约：参数从哪来、请求体长什么样、返回什么，都写在函数签名里，框架负责校验和文档。这一章从路由讲到依赖注入、校验、CORS 和测试。",
            Outcomes:
            [
                "能分清路径参数、查询参数、请求体各自从哪里读",
                "能用 Pydantic 模型做校验，并用 HTTPException 返回正确的状态码",
                "能用 TestClient 给接口写测试，知道依赖注入怎么复用",
            ],
            Keywords:
            [
                new("路由", "`@app.get('/items/{id}')` 把 URL 和方法绑定到函数。"),
                new("路径参数", "URL 里的 `{id}`，函数参数同名即可拿到。"),
                new("查询参数", "`?limit=10` 这种；函数参数有默认值就是可选查询参数。"),
                new("请求体", "POST/PUT 的 JSON，用 Pydantic 模型声明。"),
                new("Pydantic 模型", "字段类型 + Field 约束，框架自动校验并给出 422。"),
                new("依赖注入", "`Depends` 声明公共依赖（数据库、鉴权），按需复用。"),
                new("状态码", "`status_code=201`、`HTTPException(404)`；别所有错误都返回 200。"),
                new("CORS", "浏览器跨域要显式允许来源，否则前端请求被拦。"),
            ],
            PrimerMd: """
                一个最小接口：函数签名就是接口契约，返回值直接序列化成 JSON。

                ```python
                from fastapi import FastAPI, HTTPException
                from pydantic import BaseModel

                app = FastAPI()

                class Item(BaseModel):
                    name: str
                    price: float

                @app.post("/items")
                def create_item(item: Item):
                    if item.price < 0:
                        raise HTTPException(status_code=400, detail="价格不能为负")
                    return {"name": item.name, "price": item.price}
                ```

                先认 `@app.get/post`、Pydantic 模型、`HTTPException` 三样，后面都是在这上面加约束。
                """,
            Route:
            [
                "第 1–5 关：路由、路径/查询参数、请求体、Pydantic 校验。先能写 CRUD。",
                "第 6–12 关：依赖注入、状态码、响应模型、中间件、CORS、异步。",
                "第 13–20 关：OpenAPI、测试、部署、性能与常见坑。按需精读。",
            ],
            Pitfalls:
            [
                "把查询参数和请求体搞混：GET 一般没有请求体，参数从 URL 来。",
                "所有错误都返回 200 + 自定义错误码：HTTP 状态码本身就是契约。",
                "在 async 接口里调用阻塞库：整个事件循环会被拖慢。",
            ],
            KbNote: "知识库是手册原文；学习路径每关有导读、关键词和自测，题集里的接口题还能直接跑 pytest 验证。"),

        new(
            ChapterId: "v9.docker",
            Eyebrow: "READING · Docker",
            Goal: "Docker 用镜像和容器把「环境」变成可交付的产物。这一章讲清镜像分层、容器生命周期、卷与网络、compose 编排，以及怎么把镜像做小、做安全。",
            Outcomes:
            [
                "能说清镜像和容器的关系，以及 Dockerfile 每条指令生成什么",
                "能写一个多阶段构建的 Dockerfile，让最终镜像只带运行所需文件",
                "能用 compose 起多容器应用，并用卷持久化数据",
            ],
            Keywords:
            [
                new("镜像", "只读模板；`docker build` 产出，`docker run` 运行成容器。"),
                new("容器", "隔离的进程，共享宿主机内核；用完即删，数据要放卷里。"),
                new("Dockerfile", "构建配方，每条指令一层；顺序决定缓存命中。"),
                new("层缓存", "没变的层复用；把 COPY 放后面能少失效。"),
                new("卷", "持久化数据；容器删了卷还在。"),
                new("端口映射", "`-p 127.0.0.1:8080:8080` 只绑本机，别默认暴露公网。"),
                new("compose", "用一个 YAML 描述多容器应用，一条命令起停。"),
                new("多阶段构建", "构建阶段装编译器，运行阶段只拷产物，镜像能小一个量级。"),
            ],
            PrimerMd: """
                一个多阶段 Dockerfile：构建阶段装依赖，运行阶段只留产物。

                ```dockerfile
                FROM node:22 AS build
                WORKDIR /app
                COPY package*.json ./
                RUN npm ci
                COPY . .
                RUN npm run build

                FROM node:22-slim
                WORKDIR /app
                COPY --from=build /app/dist ./dist
                EXPOSE 3000
                CMD ["node", "dist/main.js"]
                ```

                先认 `FROM` / `WORKDIR` / `COPY` / `RUN` / `CMD` 五条指令，其余都是它们的组合。
                """,
            Route:
            [
                "第 1–5 关：镜像、容器、Dockerfile、层缓存、运行与调试。先能构建和运行。",
                "第 6–12 关：卷、网络、端口、compose、registry、多阶段构建。",
                "第 13–20 关：资源限制、健康检查、安全、清理、CI 与常见坑。",
            ],
            Pitfalls:
            [
                "把数据写进容器：容器一删就没了，要用卷。",
                "`COPY . .` 放在 `npm ci` 前面：任何源码改动都会让依赖层缓存失效。",
                "用 `latest` 标签上线：不可复现，出问题无法回滚到确定版本。",
            ],
            KbNote: "知识库是手册原文；学习路径每关有导读、关键词和自测，读完能对照自己的 Dockerfile 检查。"),

        new(
            ChapterId: "v9.linux",
            Eyebrow: "READING · Linux",
            Goal: "Linux 的命令行是一套组合工具：每个命令只做一件事，用管道和重定向拼起来。这一章从文件与权限讲到进程、包管理、systemd、日志和排错。",
            Outcomes:
            [
                "能用 grep/sed/awk 和管道完成常见的文本处理",
                "能看懂权限位、进程状态、磁盘占用，并定位一个服务为什么起不来",
                "能写 crontab、看 journalctl 日志、用 ssh 管理远程机器",
            ],
            Keywords:
            [
                new("shell", "命令解释器；你输入的每行都由它解析。"),
                new("管道", "把上一个命令的输出接到下一个命令的输入，组合出复杂功能。"),
                new("重定向", "`>` 覆盖、`>>` 追加、`2>` 接错误输出。"),
                new("权限", "rwx 三组；`chmod 755`、`chown` 是最常用的两个。"),
                new("进程", "`ps` 查看、`kill` 发信号、`top` 看资源。"),
                new("systemd", "服务管理：start/stop/status/enable，日志用 journalctl 看。"),
                new("环境变量", "`export` 对当前 shell 生效；写进 `~/.bashrc` 才持久。"),
                new("日志", "排错第一现场：`journalctl -u 服务名`、`/var/log`。"),
            ],
            PrimerMd: """
                命令行是「命令 + 参数 + 管道」的组合：

                ```bash
                ps aux | grep node            # 列出进程，筛出 node
                df -h                         # 看磁盘占用
                systemctl status nginx        # 看服务状态
                journalctl -u nginx -n 50     # 看最近 50 行服务日志
                chmod 755 deploy.sh           # 所有者 rwx，其他人 r-x
                ```

                读的时候注意三件事：命令在哪个目录执行、输入从哪来、输出到哪去。
                """,
            Route:
            [
                "第 1–5 关：shell、文件与目录、权限、查看文件、管道与重定向。先把日常操作练熟。",
                "第 6–12 关：进程、包管理、systemd、环境变量、ssh、文本三件套、磁盘。",
                "第 13–20 关：日志、cron、网络排查、性能、安全、脚本与常见故障。",
            ],
            Pitfalls:
            [
                "`rm -rf` 前不确认路径：先 `pwd`、先 `ls`，变量拼路径要格外小心。",
                "把 `export` 写进命令行就以为永久生效：新开 shell 就没了，要写进配置文件。",
                "磁盘满了只看 `df`：还要用 `du -sh *` 找是哪个目录占的。",
            ],
            KbNote: "知识库是手册原文；学习路径每关有导读、关键词和自测，读完能马上在终端里验证。"),

        new(
            ChapterId: "v9.flutter",
            Eyebrow: "READING · Flutter",
            Goal: "Flutter 用 Widget 描述 UI、用 Element/RenderObject 完成布局与绘制。这一章从 Widget、状态、布局讲到导航、异步、动画、平台通道和性能。",
            Outcomes:
            [
                "能说清 Widget 与 State 的关系，知道 setState 到底触发了什么",
                "能用 Row/Column/Expanded 组合布局，并解释约束是怎么传的",
                "能判断一次 rebuild 是否必要，用 const 和拆分组件减少重绘",
            ],
            Keywords:
            [
                new("Widget", "一切皆 Widget：不可变的 UI 描述，重建成本很低。"),
                new("build", "返回当前状态的 UI 树；别在里面做重活。"),
                new("状态", "会变化、变化后要刷新 UI 的数据。"),
                new("setState", "通知框架「数据变了，请重建」。"),
                new("布局", "Row/Column/Stack/Expanded；约束从上往下、尺寸从下往上。"),
                new("导航", "`Navigator.push/pop` 或路由表。"),
                new("异步", "`Future` + `async/await`；别在 build 里 await。"),
                new("性能", "const 构造、缩小 rebuild 范围、避免在 build 里做重活。"),
            ],
            PrimerMd: """
                一个带状态的计数器：Widget 描述 UI，State 持有数据。

                ```dart
                class Counter extends StatefulWidget {
                  const Counter({super.key});
                  @override
                  State<Counter> createState() => _CounterState();
                }

                class _CounterState extends State<Counter> {
                  int count = 0;

                  @override
                  Widget build(BuildContext context) {
                    return ElevatedButton(
                      onPressed: () => setState(() => count++),
                      child: Text('点了 $count 次'),
                    );
                  }
                }
                ```

                先认 `StatefulWidget` / `State` / `build` / `setState` 四样。
                """,
            Route:
            [
                "第 1–5 关：Widget、build、状态、setState、无状态/有状态组件。先能写交互界面。",
                "第 6–12 关：布局、导航、pubspec、异步、列表、表单、动画。",
                "第 13–20 关：主题、平台通道、测试、性能、工程化与发布。",
            ],
            Pitfalls:
            [
                "在 build 里发请求或做重计算：每次重建都会重复执行。",
                "直接改 State 里的字段而不 setState：界面不会刷新。",
                "到处用 Expanded 却不理解约束：常见于 Row 里放不可伸缩的超宽子组件。",
            ],
            KbNote: "知识库是手册原文；学习路径每关有导读、关键词和自测，适合边写边对照。"),

        new(
            ChapterId: "v9.cpp",
            Eyebrow: "READING · C++",
            Goal: "C++ 在 C 的基础上加了类、模板、RAII 与现代标准。这一章从工具链和类型出发，讲清对象生命周期、多态、STL、智能指针、移动语义、并发与工程实践，目标是能看懂现代 C++ 代码并写出资源安全的程序。",
            Outcomes:
            [
                "能说清值类别、拷贝与移动的区别，知道什么时候该用 const 引用或 std::move",
                "能用 RAII 与智能指针管理资源，不手写裸 new/delete",
                "能选对 STL 容器与算法，并看懂模板、concepts 与 CMake 工程的基本结构",
            ],
            Keywords:
            [
                new("编译", "每个示例都经历预处理、编译、汇编、链接；模板在编译期实例化，头文件要自洽。"),
                new("CMake", "第 2 关用 CMakeLists.txt 组织目标与依赖；编译命令与警告选项也在这一关。"),
                new("命名空间", "标准库在 `std::` 里，`using namespace std` 在头文件里不要写。"),
                new("引用", "函数参数常用 `const T&` 避免拷贝；引用必须绑定对象，不能改绑。"),
                new("类", "第 6 关讲构造/析构与运算符重载；第 7 关讲继承与虚函数多态。"),
                new("虚函数", "多态靠虚表在运行时分派；基类析构函数必须声明为 virtual。"),
                new("模板", "第 8、17 关：函数/类模板、SFINAE 与 C++20 concepts，让泛型代码在编译期生成。"),
                new("智能指针", "第 11 关：unique_ptr 独占所有权、shared_ptr 引用计数、weak_ptr 防循环引用。"),
                new("移动语义", "第 12 关：右值引用与移动构造把资源搬走而不是深拷贝；买完记得写 noexcept。"),
                new("RAII", "资源交还给对象生命周期：构造获取、析构释放，异常展开时也能正确清理。"),
            ],
            PrimerMd: """
                C++ 程序从 `main` 开始，但真正的看点是对象怎么拥有资源：

                ```cpp
                #include <iostream>
                #include <memory>
                #include <vector>

                int main() {
                    std::vector<int> nums{1, 2, 3};
                    auto ptr = std::make_unique<int>(42);   // RAII：ptr 离开作用域自动 delete
                    for (int n : nums) std::cout << n << ' ';
                    std::cout << *ptr << '\n';
                    return 0;
                }
                ```

                先认 `std::vector`、范围 for、`std::make_unique` 与 `auto`；后面的章节会展开它们背后的生命周期、模板与所有权规则。
                """,
            Route:
            [
                "第 1–4 关：认识 C++、工具链、基础类型、控制流与命名空间。先能编译运行单个文件。",
                "第 5–12 关：指针与内存、类与对象、继承多态、模板、STL 容器与算法、智能指针、移动语义。这是 C++ 的主体。",
                "第 13–20 关：异常、并发、I/O、现代新特性、模板元编程、性能、陷阱与速查。做项目时回来查。",
            ],
            Pitfalls:
            [
                "把 C++ 当成「带 class 的 C」：裸 new/delete、手写拷贝构造和析构正是最容易出错的地方。",
                "项目里到处 `using namespace std;`：在头文件中会污染所有包含它的文件。",
                "以为 `std::move` 真的会移动：它只是类型转换；被移动后的对象仍处于有效但未指定状态。",
            ],
            KbNote: "知识库里的《C++ 学习手册》是同一套内容的原文，适合查语法与特性对照；学习路径这边每关有导读、关键词和 3 道自测。"),

        new(
            ChapterId: "v9.spider",
            Eyebrow: "READING · Python 爬虫",
            Goal: "爬虫是一条从「发请求」到「落地可用数据」的完整链路。这一章从 HTTP 与抓包讲起，覆盖 requests、HTML/JSON 解析、浏览器自动化、并发、Scrapy、登录态、代理池与合规，目标是能写出稳定、守规矩、可维护的采集脚本。",
            Outcomes:
            [
                "能用 requests.Session 完成带请求头、Cookie、超时与重试的抓取",
                "能从 HTML、XPath、正则与页面内嵌 JSON 中稳定提取字段并清洗入库",
                "能判断什么时候用浏览器自动化或 Scrapy，并知道限速、退避与合规的边界",
            ],
            Keywords:
            [
                new("爬虫", "第 1 关先给全景：请求、解析、存储、调度四条腿，以及合规边界。"),
                new("HTTP", "第 3 关：方法、状态码、请求头、Cookie 与编码压缩，抓包先看这些。"),
                new("requests", "第 4 关：GET/POST、Session、超时重试、代理与流式下载。"),
                new("Cookie", "第 3、14 关：会话凭证怎么带、怎么过期、怎么做 Cookie 池。"),
                new("BeautifulSoup", "第 5 关：按标签与 CSS 选择器查找节点；大页面可换 lxml。"),
                new("XPath", "第 6 关：用路径在 DOM 树里选中节点，配合正则与 JSON 提取。"),
                new("Playwright", "第 8 关：页面靠 JS 动态渲染时再开真实浏览器，注意等待与资源控制。"),
                new("Scrapy", "第 12 关：Spider / Item / Pipeline / Middleware 的分工与配置。"),
                new("反爬", "第 10、16 关：识别频率限制与风控，合理限速退避，遵守 robots 与服务条款。"),
            ],
            PrimerMd: """
                一个最小请求与解析链路通常长这样：

                ```python
                import requests
                from bs4 import BeautifulSoup

                resp = requests.get("https://example.com/books", timeout=10)
                resp.raise_for_status()
                soup = BeautifulSoup(resp.text, "html.parser")
                titles = [a.get_text(strip=True) for a in soup.select(".book-title")]
                print(titles)
                ```

                关键点只有三个：请求要带对头与会话、解析要按页面结构选稳定选择器、写完要检查返回状态与编码。
                """,
            Route:
            [
                "第 1–7 关：认识爬虫、环境调试、HTTP 与抓包、requests、HTML/结构化解析、清洗与存储。先能抓一个静态站。",
                "第 8–13 关：浏览器自动化、接口分析、验证码与风控、并发异步、Scrapy、分布式调度。开始处理动态页与规模。",
                "第 14–20 关：登录态、代理池、反爬合规、数据管道与监控、部署运维、陷阱与速查。做长期任务时对照。",
            ],
            Pitfalls:
            [
                "不设 timeout 与重试：一个慢响应就把整个脚本挂住或直接崩掉。",
                "用 XPath/正则硬匹配整段 HTML：页面一改结构就静默抓空，优先选稳定属性并及时校验字段数。",
                "把「绕过风控」当默认方案：先看 robots、服务条款与官方 API，降低频率比换代理更根本。",
            ],
            KbNote: "知识库里的《Python 爬虫学习手册》是原文；学习路径每关补了导读、关键词与 3 道自测，读完能确认自己真的看懂了。"),

        new(
            ChapterId: "v9.algo",
            Eyebrow: "READING · 算法",
            Goal: "算法不是背模板，而是「把问题拆小、估算代价、选对结构」。这一章用 Python 从复杂度分析讲起，覆盖排序、二分、双指针、哈希、链表、树、堆、图论、回溯、贪心与动态规划，目标是拿到题能先判断用什么思路、为什么可行。",
            Outcomes:
            [
                "能估算一段代码的时间与空间复杂度，并用数据范围反推可接受的算法",
                "能根据题型选对数据结构：哈希、栈/队列、堆、并查集、树与图遍历",
                "能写出带边界与剪枝的回溯/DP，并说清状态定义与转移方程",
            ],
            Keywords:
            [
                new("复杂度", "第 2 关：大 O 与均摊分析，先会估算再动手写。"),
                new("递归", "第 3 关：递归三要素、调用栈与记忆化搜索。"),
                new("排序", "第 4 关：快排、归并、堆排与计数/基数排序的取舍。"),
                new("二分查找", "第 5 关：单调性前提、lower_bound 写法与二分答案。"),
                new("哈希表", "第 7 关：散列、冲突、扩容，以及前缀和加哈希。"),
                new("动态规划", "第 17 关：状态定义、背包、LIS/LCS、编辑距离与区间 DP。"),
                new("图", "第 12–14 关：BFS/DFS、最短路与最小生成树，先建好图的表示。"),
            ],
            PrimerMd: """
                以二分查找为例，先认「单调区间 + 两个边界」：

                ```python
                def lower_bound(nums, target):
                    lo, hi = 0, len(nums)
                    while lo < hi:
                        mid = (lo + hi) // 2
                        if nums[mid] < target:
                            lo = mid + 1
                        else:
                            hi = mid
                    return lo
                ```

                `lo < hi` 配合半开区间 `[lo, hi)`，循环结束时 `lo` 就是第一个 `>= target` 的位置；区间写法统一后就不会死循环。
                """,
            Route:
            [
                "第 1–7 关：路线、复杂度、递归分治、排序、二分、双指针、哈希。先把基础工具练熟。",
                "第 8–14 关：链表、栈队列、树、堆、图遍历、最短路、并查集。覆盖面试最常考的数据结构。",
                "第 15–20 关：回溯、贪心、动态规划、字符串、位运算与数学、高级结构与面试地图。按题型查漏补缺。",
            ],
            Pitfalls:
            [
                "不估复杂度就开写：先看数据范围，n=1e5 时 O(n²) 会超时。",
                "背模板不看单调性/无后效性前提：二分、贪心、DP 用错前提会给出看似对的错解。",
                "只过样例不测边界：空数组、单元素、重复值、整数溢出是最常见的失分点。",
            ],
            KbNote: "知识库里的《算法学习手册》是原文，可以按小节查阅；学习路径这边每关有导读、关键词与 3 道自测，按顺序读能建立题型地图。"),

        new(
            ChapterId: "v9.algo-c",
            Eyebrow: "READING · C 语言算法",
            Goal: "同一套算法用 C11 手写，难点从「思路」变成「内存、指针与边界」。这一章强调数组退化、结构体节点、malloc/free、qsort、整数溢出与手写哈希表，目标是能把 Python 级思路落成可编译、不越界、能释放的 C 代码。",
            Outcomes:
            [
                "能用手写结构体与指针实现链表、栈/队列、堆、哈希表与邻接表",
                "能解释数组退化、指针算术、内存对齐与整数溢出对算法实现的影响",
                "能用 qsort、long long、边界检查与 free 写出通过多组用例的 C 实现",
            ],
            Keywords:
            [
                new("C11", "整章示例统一用 C11 标准；编译时加 `-std=c11 -Wall -Wextra`。"),
                new("数组退化", "数组传参会退化成指针，必须额外传长度；`sizeof(arr)` 在函数里不可靠。"),
                new("指针", "节点与容器都靠指针连接：取地址、解引用、判空，指针用错会直接段错误。"),
                new("结构体", "用 `typedef struct Node {...} Node;` 定义链表/树/堆节点和哈希桶。"),
                new("malloc / free", "手写容器要成对申请与释放；先判空，返回前释放每一层，避免泄漏。"),
                new("qsort", "标准库通用排序：写比较回调，返回负数/0/正数；结构体排序常用它。"),
                new("整数溢出", "int 通常是 32 位；最短路距离、计数与预处理用 long long，INF 要留余量。"),
                new("手写哈希表", "C 没有 dict：开放寻址或链地址法自己写，注意负载因子、扩容与键的释放。"),
            ],
            PrimerMd: """
                用 C 手写一个最小动态数组，先看清指针与内存的关系：

                ```c
                #include <stdio.h>
                #include <stdlib.h>

                int main(void) {
                    int cap = 4, n = 0;
                    int *a = malloc(sizeof(int) * cap);
                    if (!a) return 1;
                    for (int i = 0; i < 10; i++) {
                        if (n == cap) { cap *= 2; a = realloc(a, sizeof(int) * cap); }
                        a[n++] = i * i;
                    }
                    printf("%d %d\n", n, a[n - 1]);
                    free(a);
                    return 0;
                }
                ```

                这里要同时盯住四件事：`malloc` 判空、扩容后旧指针被 `realloc` 接管、长度 `n` 自己维护、最后 `free`。
                """,
            Route:
            [
                "第 1–7 关：路线、复杂度、递归、排序、二分、双指针、手写哈希表。先把 C 实现的基本功打稳。",
                "第 8–14 关：链表、栈队列、树、堆、图、最短路、并查集。重点练结构体节点与内存释放。",
                "第 15–20 关：回溯、贪心、DP、字符串、位运算与数学、高级结构与面试地图。注意二维数组与溢出。",
            ],
            Pitfalls:
            [
                "把 Python 的习惯搬过来：数组越界/空指针在 C 里不会抛异常，可能当场崩溃或悄悄写坏内存。",
                "忘记释放或重复释放：每棵树/链表/哈希表都要写清所有权与销毁函数。",
                "用 int 存路径长度与累加和：大输入下溢出；`mid = (lo + hi) / 2` 也可能溢出，改写 `lo + (hi - lo) / 2`。",
            ],
            KbNote: "知识库里的《C 语言算法学习手册》是原文，可与《算法学习手册》对照看思路与实现；学习路径每关有导读、关键词和自测。"),
    ];
}
