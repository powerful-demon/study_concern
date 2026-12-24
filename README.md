# 红极客栈（HongJi Inn）

一个帮学习者把「今天学什么」变成「今天跑通了什么」的 **离线学习桌面应用**：学习路径、可运行动手实验、真编译判题、技术知识库和阅读自测全部装在一个本机应用里。Windows 桌面端使用 **WinUI 3 + .NET 8 + SQLite**，另附离线 Web / 手机端（PWA + APK）；不依赖服务端，学习数据只保存在本机。

[![GitHub release](https://img.shields.io/github/v/release/powerful-demon/study_concern?label=release)](https://github.com/powerful-demon/study_concern/releases/latest)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078D6)](#下载安装)
[![Desktop](https://img.shields.io/badge/desktop-WinUI%203%20%2B%20.NET%208-512BD4)](apps/desktop-win/README.md)
[![Mobile](https://img.shields.io/badge/mobile-Offline%20PWA%20%2B%20APK-3DDC84)](apps/mobile-web/README.md)

## 下载安装

**当前版本：v0.12.1** → [GitHub Releases](https://github.com/powerful-demon/study_concern/releases/latest)（历史版本页面；v0.12.1 本地构建产物见下表）

| 文件 | 说明 | 大小 | SHA256 |
| --- | --- | --- | --- |
| `HongJiInn-Setup-v0.12.1.exe` | Windows 10/11 x64 安装包，双击安装到 `%LOCALAPPDATA%\HongJiInn\app` | 191.2 MB | `6F0384231F07C707ED88E01BC2422E37FE5E9A985DEBA9375731F791452FDE7B` |
| `HongJiInn-Portable-v0.12.1.zip` | 免安装绿色版，解压后双击「启动红极客栈.cmd」 | 194.1 MB | `04C1B81DFD7B26C0616E2706851FB68051FC3569302E2571E10BAFE2D24D4280` |
| `SHA256SUMS.txt` | 两个安装包的校验和 | — | — |
| `安装说明.txt` | 安装、覆盖升级与卸载说明 | — | — |

安装包内置 **17 本 / 324 章知识库**、**16 章 / 316 关学习路径**（60 关可运行 + 256 关阅读）、**60 题题库**、**768 道阅读自测** 与 **160 个语言变体**，以及内置 Python 3.12（pandas / FastAPI / requests 等）与 Node.js 26。首启写入内容库，之后可完全离线使用。

## 界面预览

| 今日 | 学习路径 |
| --- | --- |
| ![今日](docs/images/today.png) | ![学习路径](docs/images/learn.png) |
| **C++ 阅读关 · 逐行说明** | **知识库 · C++ 手册** |
| ![逐行说明](docs/images/cpp-explainer.png) | ![知识库](docs/images/knowledge-cpp.png) |

阅读自测（答对 2/3 解锁「标记已读」）见 [docs/images/reading-quiz.png](docs/images/reading-quiz.png)。

## 主要功能

- **学习路径**：16 章 / 316 关。C / Python / JavaScript 三章共 60 个可运行长课；fstudy 的 13 个方向共 256 个阅读型关卡（v0.12 新增 C++、Python 爬虫、算法、C 语言算法各 20 关）。
- **阅读体验**：每关有本关导读、关键词与 3 道自测；C++ 等方向的代码块提供「逐行说明」；章节有章节导读、学习目标、读法路线与误区。
- **知识库**：17 本 / 324 章离线手册（fstudy 16 本 + 自写《红极客栈实战》8 章），书目 / 章节 / H2 小节三级折叠，章节内可搜索。
- **实验室与判题**：内置 Monaco 编辑器，C / Python / JavaScript 真编译真运行；Docker 可用时走固定参数容器（`gcc:13`），不可用时明确提示并降级本机 gcc；题目支持三语言变体、4 级提示与判题结果页。
- **题集**：60 题（算法 35 / 解法 25），300 个用例、240 条提示、160 个语言变体；错题回到今日页。
- **极简白主题（v0.12）**：对齐 fstudy 设计 token（`#FAFAF9` 底、`#FFFFFF` 卡片、`#2563EB` 蓝 accent），代码块保留深色卡片。
- **本机数据**：SQLite 保存进度、错题与统计；「我的」页支持 Markdown 导出、清空进度、本地统计开关与环境体检；不收集数据、不上传。
- **手机端**：`apps/mobile-web/` 提供离线 PWA（今日 / 学习 / 知识库 / 我的，只读 + 进度存 localStorage），可另打包 Android WebView APK。

## 仓库结构

```
.
├─ apps/
│  ├─ desktop-win/          WinUI 3 桌面端（今日/学习/知识库/实验室/题集/判题/我的）+ installer 安装包
│  ├─ mobile-web/           离线 Web / 手机端 PWA（原生 HTML/CSS/JS，零依赖）
│  ├─ mobile-android-apk/   Android WebView 壳（无 Gradle 构建，内置 PWA 资源）
│  └─ mobile-android/       v2 原生客户端占位
├─ docs/                    需求、领域模型、课程/知识库/迭代文档、截图
├─ design/hongji-inn/       设计原型与规范
├─ services/                本机内容工作台（W6，Node + SQLite，仅 127.0.0.1）
├─ packages/                contracts / content / judge 规格与配置
├─ m0/                      M0 技术验证原型（A1 采集 / A2 WinUI / A3 生成）
└─ infra/                   compose 占位与端口约定
```

知识库书稿在 `apps/desktop-win/wwwroot/kb/`（随程序发布）；手机端已提交的离线数据在 `apps/mobile-web/data/`、`course/`、`icons/`。

## 从源码运行

需要 Windows 10/11 x64、.NET 8 SDK（仓库开发时使用 `.tools/` 内离线 SDK，不入库）和 Node.js 22.5+。

```cmd
cd apps\desktop-win

:: 首次构建前组装随包运行时（体积较大，均 gitignored）
installer\build-python-runtime.cmd
installer\build-node-runtime.cmd
installer\build-node-libs.cmd

build.cmd        :: Release 构建（首次约 1–2 分钟）
run.cmd          :: 启动桌面端
```

构建安装包（产物在 `apps\desktop-win\installer\dist\`，gitignored）：

```cmd
apps\desktop-win\installer\build-setup.cmd
:: → HongJiInn-Setup-v0.12.1.exe
```

覆盖安装时检测到已有学习数据会保留 `hongji.db`；详细安装/卸载说明见 [安装说明](apps/desktop-win/installer/README.md) 与 `assets/安装说明.txt`。

### 手机端（离线 PWA）

```cmd
cd apps\mobile-web
start.cmd        :: http://localhost:4173，并打印手机可访问的局域网地址
```

### 手机 APK（可选）

需要 JDK 17 + Android SDK platform 34 / build-tools 34（放在 `.tools/android-build`）：

```cmd
cd apps\mobile-android-apk
build.cmd        :: → dist\HongJiInn-Mobile-v0.10.2.apk
```

### 内容工作台（开发用）

```cmd
services\admin\start.cmd
:: 浏览器打开 http://127.0.0.1:8080/admin；真实生成前设置 DEEPSEEK_API_KEY
node services\admin\selftest.mjs    :: 自检 41/41
```

## 文档

| 文档 | 说明 |
| --- | --- |
| [v0.12 知识库同步与极简白](docs/v0.12-知识库同步与极简白.md) | **当前口径（v0.12）**：17 本 324 章知识库、4 条新学习路径、导读/自测/关键词/逐行说明、极简白主题、产物与验收 |
| [知识库](docs/知识库.md) | 知识库数据格式、分组、扩写与打包方法 |
| [学习路径扩展](docs/学习路径-v0.9.md) | 学习路径 16 章 / 316 关、阅读型关卡与迁移 |
| [v0.11 试用反馈迭代](docs/v0.11-试用反馈迭代.md) | 章节导读 / 关键词 / 逐行说明、实验室语言切换、阅读自测、三语言变体 |
| [v0.8 课程重建](docs/v0.8-课程重建.md) | 60 关长课清单、77 幅图、内置第三方库、v0.7 规格差异 |
| [手机客户端](docs/手机客户端.md) | 离线 PWA 的形态取舍、四 Tab、数据管线、PWA/离线、APK 壳与已知限制 |
| [手机 APK 壳](apps/mobile-android-apk/README.md) | WebView 壳 + 内置 PWA 资源的构建、签名、安装与更新 |
| [领域模型](docs/领域模型.md) | SQLite 表结构、状态机 |
| [需求文档 v0.7](docs/需求文档-v0.7.md) / [v0.6](docs/需求文档-v0.6.md) | 历史需求与冻结版全量需求 |
| [14 天验收清单](docs/验收清单-14天.md) | 安装、长课阅读、内置库、每日记录与每周检查点 |
| [项目进展记录](docs/项目进展.md) | W1–W20 阶段状态、历史验收项与 W9 题库明细 |
| [桌面端 README](apps/desktop-win/README.md) | 桌面端构建、冒烟、内容管线与安装包细节 |
| [安装器 README](apps/desktop-win/installer/README.md) | 安装包版本历史、产物计数与验证记录 |

## 技术选择

| 选择 | 原因 |
| --- | --- |
| WinUI 3 + .NET 8 + Windows App SDK 1.6 | 原生 Windows 桌面 + 自包含发布（目标机不必装 .NET 运行时） |
| 极简白界面（v0.12） | 对齐 fstudy 设计 token：米白底、白卡片、细线、蓝色唯一强调；代码块保留深色卡片；原型在 `design/hongji-inn/` |
| WebView2 + 本地 Monaco | 复杂编辑界面放在 Web，原生只做壳，资源全部本地打包；受限环境 WebView2 起不来时显式降级本机编辑器 |
| Docker 判题 + 本机 gcc 降级 | Docker 可用时真隔离、固定参数（`--network none`、只读、内存/CPU 限额、5 s 超时、64 KB 截断）；不可用时明确提示后走本机 gcc |
| 内置 Python 3.12 / Node.js 26 | 例题与题目要真跑第三方包，不依赖用户预装运行时 |
| SQLite | 首版无服务端，避免过早引入网络依赖；数据只在本机 |
| 内容工作台：Node 自带 `node:sqlite` | 本机 Web 工作台不占桌面端工期；只绑 `127.0.0.1`；DeepSeek（OpenAI 兼容）生成内容，无 key 时拒绝生成 |

## 硬约束（改代码前先看）

1. **本地服务只绑 `127.0.0.1`**：compose 写 `"127.0.0.1:8080:8080"`，禁止 `"8080:8080"`。
2. **判题容器参数固定**：`--network none`、`--user`、`--read-only`、`--memory 256m`（Java 512m）、`--cpus 1`、`--pids-limit 64`、5 s 超时、64 KB 截断。
3. **终审不可绕过**：无跳过、无批量通过、无后门；直接调用发布接口必须 403。
4. **代码必须真跑**：生成的示例代码要真编译 + 运行 + 输出比对。
5. **不删内容**：过期关卡/题目加 `retired` 与横幅，不物理删除；旧进度保留。

## 已知限制

- 桌面端只提供 **Windows x64** 构建；没有 macOS/Linux 原生客户端。
- 手机端数据仍是 **v0.10 导出**（12 章 236 关 / 13 本 244 章），未同步 v0.11/v0.12 的导读、自测、新书与新路径；手机端不运行代码、不判题。
- 干净 Windows 上的 SmartScreen、卸载、完整首启验收仍需按 [14 天验收清单](docs/验收清单-14天.md) 复跑；Docker 守护进程真正运行时的 `gcc:13` 路径未在受限环境验证，Docker 不可用时自动降级本机 gcc。
- v0.12.1 已修复今日页、学习页与 Markdown 导出的完成数口径：只统计现行 `approved` / `published` 关，保留但不计入已归档 `retired` 旧关的完成记录；修复证据见 [未完成事项分析](docs/未完成事项分析-v0.12.md)。
- 《红极客栈实战》知识库为 8 章，未随 v0.12 扩充。

## 反馈与问题

欢迎在 [Issues](https://github.com/powerful-demon/study_concern/issues) 反馈问题。提交问题时请附上：

- 应用版本（状态栏 / 设置页）与 Windows 版本；
- 复现步骤、期望结果与实际结果；
- 相关日志：`%LOCALAPPDATA%\HongJiInn\logs\run.log`、`setup.log`（安装问题时）；
- 如涉及判题，请注明 Docker 是否运行、实验室状态栏显示的是 Docker 还是本机 gcc。

## 许可

本项目暂未声明开源许可证；公开仓库用于学习与交流，如需复用代码/内容请先通过 Issue 联系作者。
