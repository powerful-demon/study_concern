# JavaScript 轨道：15 关 + 15 题（W14）

> **历史文档（W14，v0.7 短关）**：v0.8 已将 JavaScript 轨道重建为 **20 关长课**（`v8.js.01`–`v8.js.20`，正文 217,655 字符，2 条官方来源/关）。旧 `js.*` 15 关已标记 `retired`（不删、进度保留），不再出现在学习路径。当前课程口径见 [v0.8-课程重建.md](v0.8-课程重建.md)；本文仅存档 W14 的判题/运行时设计与旧关卡清单。
>
> v0.7 LB-1 首版只要求 C 与 Python；W13 补齐 Python 后，W14 按同一套语言抽象加入 **JavaScript（Node.js）**：
> **JavaScript 章 15 关 + JavaScript 题库 15 题**，运行时随安装包内置，干净 Windows 不需要预装 Node.js。

## 1. 交付范围

| 项 | 数量 | 状态 |
| --- | --- | --- |
| JavaScript 关卡 | 15 | `approved`，每关正文 + 可运行示例 + 2 条官方来源 |
| JavaScript 题目 | 15 | `published`，每题 5 个用例（含 ≥1 边界）、4 级提示、参考正解 + 错解 |
| 判题自检 | 15 正解 + 15 错解 | 正解 15/15、错解拦下 15/15、0 误判（`mode=node`） |
| 关卡示例自检 | 15 | 15/15 与 `expected_output` 逐字一致 |
| 学习路径 / 题集 | 4 章 / 60 关、60 题 | C 30 + Python 15 + JavaScript 15；题集仍为 16 个专题 |

内容与 C/Python 章不重复：C 章讲语法与指针，Python 章讲数据与 Web 框架，JavaScript 章从语言核心（类型/函数/闭包/类/异步）走到 Node.js 的 `fs` / `path` / `http` / `assert`，每关示例都能在 `node main.js` 下真跑。

## 2. 内置运行时（安装包随附）

安装包在 `app\node\` 下带一个私有 Node.js，桌面端优先使用它：

| 组件 | 版本 | 说明 |
| --- | --- | --- |
| Node.js | v26.11.1（Windows x64） | 只带自包含的 `node.exe`，不装 npm 依赖 |
| 许可证 | Node.js MIT | `app\node\licenses\NODE-LICENSE.txt` |
| 清单 | `NODE-RUNTIME.txt` | 构建时间、来源、版本 |

- 组装命令：`apps\desktop-win\installer\build-node-runtime.cmd`（默认从 `D:\study_system\nodejs\node.exe` 复制，可用 `HONGJI_NODE_EXE` / `HONGJI_NODE_LICENSE` 覆盖来源）。
- 产物 `apps\desktop-win\installer\node-runtime\` 约 **100.3 MB / 3 个文件**（gitignored，不入库）。
- 查找顺序：`<app>\node\node.exe` → 环境变量 `HONGJI_NODE` → `PATH` 上的 `node.exe`。
- 缺运行时不会假装通过：判题返回 `error`，结果页写明「找不到 Node.js 运行时」。
- 组装脚本会自检 `fs` / `path` / `http` / `crypto` / `assert`、类私有字段、BigInt，并跑一次 `node --check`。

## 3. 判题与运行

- **真执行**：写 `main.js` → `node --check main.js` 语法检查（10 s）→ 每个用例 `node main.js`（5 s 超时、stdout/stderr 各截断 64 KB）。
- **不走 Docker**：安装包已经内置 `node.exe`，本机执行比每次拉容器快一个量级，也与 Python 轨道一致；结果页与日志明确标注「内置 Node.js」。C 判题仍按 LB-4 优先 Docker、不可用时降级本机 gcc。
- **stdin/stdout 统一 UTF-8**：`ProcessRunner` 用无 BOM 的 UTF-8 写 stdin，`fs.readFileSync(0, 'utf8')` / `console.log` 中文题面与输入不会乱码。
- **CommonJS 约定**：判题文件固定为 `main.js`，默认按 CommonJS 执行；`require('node:fs')` 等内置模块可直接用。顶层 `await` 属于 ESM，不在本轨道范围（关卡里用 `async` 函数包裹）。
- 学习闭环不变：关卡示例输出与期望一致 → `progress_level.done`；题目判题 → `submission` + `progress_problem`；错题进今日页「最近错题」。

## 4. 15 关清单

| # | id | 标题 | 示例要点 |
| --- | --- | --- | --- |
| 1 | `js.basics-01` | 变量、类型与严格相等 | `typeof`、`===` vs `==`、浮点误差 |
| 2 | `js.basics-02` | 字符串与模板字面量 | `${}`、`padStart`、`split/join` |
| 3 | `js.basics-03` | 数组与 map / filter / reduce | 链式调用、金额取整 |
| 4 | `js.basics-04` | 对象、解构与展开 | 解构默认值、浅拷贝 |
| 5 | `js.func-01` | 函数、箭头函数与 this | 默认参数、剩余参数、方法里的 `this` |
| 6 | `js.func-02` | 闭包与高阶函数 | 计数器、一次性函数 |
| 7 | `js.oop-01` | 类、继承与私有字段 | `extends` / `super` / `#guests` / `get` |
| 8 | `js.oop-02` | Map、Set 与迭代 | `Map` 插入顺序、`Set` 去重 |
| 9 | `js.async-01` | Promise 与 then 链 | `resolve`、链式 `return` |
| 10 | `js.async-02` | async/await 与错误处理 | `try/catch/finally`、`throw` |
| 11 | `js.io-01` | JSON 序列化与解析 | `JSON.parse`、`stringify(..., null, 2)` |
| 12 | `js.node-01` | Node 模块、path 与 process | `path.parse`、`path.posix.join`、`process.argv` |
| 13 | `js.node-02` | fs 读写与临时目录 | `mkdtempSync`、`writeFileSync`、`rmSync` |
| 14 | `js.web-01` | 用内置 http 起一个 JSON 接口 | `createServer`、`listen(0)`、`http.get` |
| 15 | `js.test-01` | 用 assert 写自检 | `assert.equal` / `deepEqual` / `throws` |

每关正文 ≤ 600 字，结构为「类比 / 反例 / 结论 + 本关要点」，来源为 MDN 中文文档与 Node.js 官方 API 文档（共 30 条）。

## 5. 15 题清单

| # | id | 标题 | 难度 | 专题 | 用例 |
| --- | --- | --- | --- | --- | --- |
| 1 | `js-sum-range` | 1 到 n 的和 | easy | 循环 / 数学 | 5 |
| 2 | `js-word-frequency` | 词频统计 | easy | 字符串 / 哈希 | 5 |
| 3 | `js-two-sum` | 两数之和（下标） | medium | 数组 / 哈希 | 5 |
| 4 | `js-brackets` | 有效括号 | medium | 栈 / 字符串 | 5 |
| 5 | `js-group-sales` | JSON 分组求和 | medium | JSON / 哈希 | 5 |
| 6 | `js-flatten` | 嵌套数组扁平化 | easy | 数组 / 递归 | 5 |
| 7 | `js-matrix-transpose` | 矩阵转置 | easy | 数组 / 矩阵 | 5 |
| 8 | `js-merge-intervals` | 合并区间 | medium | 数组 / 排序 | 5 |
| 9 | `js-top-k-words` | 前 K 个高频词 | medium | 哈希 / 排序 | 5 |
| 10 | `js-palindrome` | 回文判断 | easy | 字符串 / 双指针 | 5 |
| 11 | `js-binary-search` | 二分查找 | easy | 二分 / 数组 | 5 |
| 12 | `js-json-deep-sum` | JSON 深层求和 | medium | JSON / 递归 | 5 |
| 13 | `js-rle` | 行程长度编码 | easy | 字符串 / 循环 | 5 |
| 14 | `js-caesar` | 凯撒密码 | easy | 字符串 / 循环 | 5 |
| 15 | `js-reverse-words` | 反转单词顺序 | easy | 字符串 | 5 |

- 全部原创（`source_type='original'`），题面与用例自写；每题至少 1 个边界用例。
- 只依赖 Node.js 内置模块与语言本身，离线可判；不引入 npm 包，避免运行时膨胀与供应链问题。
- 错解都能正常运行（语法错误机制单独测），但至少会被一个用例拦下。

## 6. 验收命令

```cmd
:: 1) 首次构建前组装内置 Node.js（约 10 秒，产物 100.3 MB）
apps\desktop-win\installer\build-node-runtime.cmd

:: 2) 构建桌面端（会把 node\ 复制进 publish）
apps\desktop-win\build.cmd

:: 3) 冒烟（C 30 题 + Python 15 题 + JavaScript 15 题 + 30 个关卡示例）
set HONGJI_NOPAUSE=1
apps\desktop-win\smoke.cmd
```

冒烟必须看到：

```text
problems-page count=60 original=48 adapted=12 ... groups=16 ... c=30 py=15 js=15
judge-selftest total=30 ref=30 wrong=30 misjudged=0 ...
python-selftest total=15 ref=15 wrong=15 misjudged=0 ... mode=python
python-levels total=15 passed=15 failed=0 mode=python
js-selftest total=15 ref=15 wrong=15 misjudged=0 ... mode=node
node-levels total=15 passed=15 failed=0 mode=node
SMOKE PASS
```

单独验证内置运行时：

```cmd
apps\desktop-win\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\node\node.exe --version
apps\desktop-win\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\node\node.exe -e "console.log(process.version, typeof require('node:fs').readFileSync)"
```

## 7. 已知边界（如实记录）

- **JavaScript 在本机执行，不是容器隔离**：超时 5 s、输出截断 64 KB、语法检查都在，但没有 Docker 的 `--network none` / `--read-only`；学生代码理论上可访问文件与网络。适合单人自用；多用户场景需要换成带 Node 的受限容器/沙箱。
- **安装包变大**：内置 Python（W13）+ 内置 Node.js（W14）让安装包从 ~117 MB 增到 **154.7 MB**（解压后 434.1 MB / 5816 文件；详见 `installer/README.md` 的 SHA256 与大小）。
- **Node 版本随构建机**：当前产物固定为 v26.11.1；要升级就换 `HONGJI_NODE_EXE` 指向新版 node.exe 后重跑组装与安装包构建（SHA 会变，需同步文档）。
- **CommonJS**：判题文件是 `main.js`，不启用 ESM（`import` / 顶层 `await` 会报错）；关卡示例与题目 starter 都按 CommonJS 写。
- **Monaco 语言切换未在本沙箱目视验证**：WebView2 报 `0x8000FFFF`，冒烟走本机编辑器降级；`lab.html` 已把 `javascript` 传给 Monaco，正常桌面需按验收清单确认高亮与 `main.js` 标签。
- **来源未联网核验**：MDN / Node.js 官方链接按稳定 URL 录入；沙箱不能联网逐个 HEAD，正常桌面可点开确认。
- **内容工作台未扩展 JavaScript**：W6 工作台仍只产出 C 关；JavaScript 内容按 W14 种子直接交付（与 W9 题库、W13 Python 同一模式）。

## 8. 文件位置

| 文件 | 内容 |
| --- | --- |
| `apps\desktop-win\Data\SeedJavaScriptContent.cs` | 15 关正文/示例/来源 |
| `apps\desktop-win\Data\SeedProblemsJs.cs` | 15 题题面/用例/提示/正解/错解 |
| `apps\desktop-win\Judge\NodeRuntime.cs` | Node.js 定位与体检 |
| `apps\desktop-win\Judge\NodeRunner.cs` | 语法检查、单次运行 |
| `apps\desktop-win\Judge\JudgeService.cs` | JavaScript 判题路径（`lang=javascript`，`Mode=node`） |
| `apps\desktop-win\Judge\NodeLevelSelfTest.cs` | 15 关示例自检 |
| `apps\desktop-win\Judge\JudgeSelfTest.cs` | C 30 / Python 15 / JavaScript 15 判题自检 |
| `apps\desktop-win\installer\build-node-runtime.ps1` | 内置运行时组装脚本 |
| `apps\desktop-win\wwwroot\lab.html` | Monaco C / Python / JavaScript 三语言模式 |
