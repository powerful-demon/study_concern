红极客栈 v0.11.2 · 绿色版（免安装）
====================================

1. 用「文件资源管理器」解压整个文件夹到任意位置（路径尽量短，不要放在 C:\Program Files 下）。
2. 双击「启动红极客栈.cmd」。
3. 学习进度保存在本目录 data\hongji.db；整个文件夹可以拷到 U 盘或另一台电脑继续用。

说明：
- 这是免安装版，不写注册表、不创建开始菜单/桌面快捷方式。
- 首次启动会把 seed\hongji.db 复制成 data\hongji.db；如果 data\hongji.db 已存在则保留。
- Docker 判题不可用时自动走本机 gcc；Python / Node.js 已随包内置。
- 需要 64 位 Windows 10/11。

如果双击「启动红极客栈.cmd」没反应：
- 先看 data 目录是否能写（不要解压到只读目录）；
- 再看 %LOCALAPPDATA%\HongJiInn\logs\startup.log 或本目录 out\startup.log 的最后几行。
