安装包是一个单文件 exe：用 Windows 自带 .NET Framework 4.8 的 `csc.exe` 编译，把 `payload.zip` 作为嵌入资源。目标机器不需要预装 .NET 8 / SDK / Python / Node / npm。

## 当前产物

| 项 | 值 |
| --- | --- |
| 文件 | `installer\dist\HongJiInn-Setup-v0.8.0.exe` |
| 大小 | 186.5 MB（195,597,824 字节） |
| SHA256 | `F5D5750CFFE6617CE9B2A5B3D5DC87A18A346B6096F73E1937687711784AA417` |
| 解压后 | 11,632 个文件 / 534 MB |
| 首启库 | 60 关长课 + 60 题 + 300 用例 + 240 提示，1,253,376 字节 |

## 包里有什么

- 桌面端 self-contained 发布产物（WinUI 3 + .NET 8）；
- **Python 运行时** `python\`：CPython 3.12.10 + pandas 3.1.0 + numpy 2.5.4 + FastAPI 0.165.0 + pydantic 2.14.4 + httpx 0.29.0 + requests 2.34.2 + SQLAlchemy 2.1.9 + Flask 3.1.3 + pytest 9.2.0 + beautifulsoup4 4.15.0 + rich 15.0.0，186.3 MB / 7,711 文件；
- **Node 运行时** `node\`：Node.js v26.11.1 `node.exe`，100.3 MB / 3 文件；
- **Node 第三方库** `node\node_modules`：express 5.3.0 / lodash 4.18.1 / zod 4.6.7 / react 19.3.1 / react-dom 19.3.1 / vue 3.5.47 / @vue/server-renderer 3.5.47 / typescript 5.9.3，56.6 MB / 3,284 文件；
- 首启库 `seed\hongji.db`；
- 程序文件里的 `wwwroot\course\` 77 幅图；
- `uninstall.cmd` / `uninstall.ps1`。

## 构建链路

```cmd
cd apps\desktop-win
installer\build-python-runtime.cmd   :: 组装内置 Python（一次性，gitignored）
installer\build-node-runtime.cmd     :: 组装内置 Node.js（一次性）
installer\build-node-libs.cmd        :: npm ci 安装 Node 第三方库（一次性）
build.cmd                            :: 发布桌面端 + 复制 python/ node/ node_modules/
installer\build-setup.cmd            :: → dist\HongJiInn-Setup-v0.8.0.exe
```

`build-setup.ps1` 支持 `-SkipPublish` 复用已有 publish，只重打安装包。

::: warn 编码坑
`build-setup.ps1` 含中文，**必须保存为 UTF-8 with BOM**。编辑工具常会去掉 BOM，Windows PowerShell 5.1 会按 ANSI 读，报「字符串没有结束符」。构建前用 `UTF8Encoding($true)` 重写一次。
:::

## 安装行为

- 默认装到 `%LOCALAPPDATA%\HongJiInn\app`，当前用户，无需管理员；
- 如果 `%LOCALAPPDATA%\HongJiInn\hongji.db` 已存在则保留，不覆盖学习数据；
- 创建开始菜单/桌面快捷方式（失败只警告）；
- 询问是否加入 `docker-users` 组（可选，跳过则 C 判题降级本机 gcc）；
- 安装后启动应用。

静默参数：`--silent --force --no-shortcut --no-launch --no-docker-prompt --dir <path> --data-dir <path>`。

## 为什么能离线

Python 的第三方包和 Node 的 `node_modules` 都随包分发；Python 的 Windows cp312 扩展无法在 Linux 判题镜像里加载，所以必须内置 Windows 解释器。代价是包大、解压慢，但干净 Windows 双击就能用。
