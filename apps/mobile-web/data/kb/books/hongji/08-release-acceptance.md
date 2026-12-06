发布一个版本要同时过「构建、冒烟、装包、装后验证、文档」五道关。这一章是操作清单，命令都在仓库根 `D:\study_system\study_concer` 下执行。

## 1. 构建桌面端

```cmd
cd apps\desktop-win
build.cmd
```

首次构建前先准备运行时（约 186.3 MB + 100.3 MB + 56.6 MB，gitignored）：

```cmd
installer\build-python-runtime.cmd
installer\build-node-runtime.cmd
installer\build-node-libs.cmd
```

工具链固定用 `.tools\dotnet\dotnet.exe` + 离线 NuGet 源，并设 `DOTNET_CLI_HOME` / `APPDATA` / `LOCALAPPDATA` / `NUGET_PACKAGES` 到 `.tools`。

## 2. 开发冒烟

```cmd
set HONGJI_NOPAUSE=1
smoke.cmd
```

必须看到 `SMOKE PASS`，重点断言：

| 断言 | 期望 |
| --- | --- |
| `course-levels` | 60/60（c 20 + py 20 + js 20） |
| `course-page` | blocks=73、tables=3、callouts=3、images=2/2 |
| `learn-page` | 3 章 / 60 关 |
| `judge-selftest` | 30/30，误判 0 |
| `python-selftest` / `js-selftest` | 各 15/15 |
| `python-levels` / `node-levels` | 各 15/15 |
| `problems-page` | 60 题 / 300 用例 / 240 提示 |

## 3. 内容工作台自检

```cmd
node services\admin\selftest.mjs
```

期望 `41/41` + `W6 SELFTEST PASS`。

## 4. 重打安装包

```cmd
apps\desktop-win\installer\build-setup.cmd -SkipPublish
```

- 产物 `installer\dist\HongJiInn-Setup-v0.8.0.exe` + `SHA256SUMS.txt`；
- 改版本时同步 `build-setup.ps1`、`build-setup.cmd`、`src/HongJiInn.Setup.cs`、installer README；
- 记录字节数与 SHA256。

## 5. 装后验证

1. 静默安装到全新临时目录：
   `setup.exe --silent --force --no-shortcut --no-launch --no-docker-prompt --dir ...\app --data-dir ...\data`；
2. 检查安装目录文件数/大小、首启库 60/60/300/240、进度 0；
3. 用安装后的 exe 跑 `HONGJI_SMOKE=1` + `HONGJI_DB_PATH` 指向首启库，确认 `SMOKE PASS`；
4. 跑 `uninstall.cmd`，确认退出码 0、程序删除、`hongji.db` 保留。

## 6. 文档

- 根 `README.md`：当前版本、包大小/SHA、快速开始、下一步；
- `apps/desktop-win/README.md`：本版本新增功能与踩坑；
- `installer/README.md`：产物、组成、已验证证据；
- `docs/验收清单-14天.md`：安装/阅读/判题/库检查项；
- 新的课程/功能文档。

## 通过标准

- 冒烟 `SMOKE PASS`，0 误判；
- 首启库内容与进度正确，卸载不丢数据；
- 长课阅读器图片/表格/提示框无渲染错误；
- 单次判题 ≤ 8 秒（冷启动/首次 import 除外）；
- 没有启动崩溃、数据丢失、进度回退。

::: warn 已知边界（需要正常桌面确认）
干净 Windows 双击安装、SmartScreen（安装包未签名）、WebView2 Evergreen 缺失、`docker-users` 的 UAC 加组、Monaco 语言切换。沙箱里的 0x8000FFFF 与 Docker 权限不足是环境限制，不是回归。
:::
