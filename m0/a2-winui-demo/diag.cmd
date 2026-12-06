@echo off
rem 诊断脚本：把启动阶段能拿到的所有信息都落到文件里，适合「双击闪退、没有日志」的情况。
rem 记录：进程退出码、stdout/stderr、startup.log（程序入口 Main 里就写）、run.log（自检）。
setlocal
cd /d "%~dp0"
set "PUB=%~dp0bin\Release\net8.0-windows10.0.19041.0\win-x64\publish"
set "EXE=%PUB%\HongJiInn.Demo.exe"
set "LOGDIR=%LOCALAPPDATA%\HongJiInn\logs"
set "HONGJI_SELFTEST=1"

echo ===== 基本信息 =====
echo 时间: %DATE% %TIME%
echo EXE: %EXE%
if exist "%EXE%" (echo EXE 存在) else (echo [x] EXE 不存在，请先 build.cmd & pause & exit /b 1)
echo 日志目录: %LOGDIR%
echo 系统:
ver

echo.
echo ===== 清理旧日志 =====
if exist "%LOGDIR%\run.log" del /q "%LOGDIR%\run.log"
if exist "%LOGDIR%\startup.log" del /q "%LOGDIR%\startup.log"
if exist "%PUB%\out\run.log" del /q "%PUB%\out\run.log"
if exist "%PUB%\out\startup.log" del /q "%PUB%\out\startup.log"

echo.
echo ===== 启动（阻塞等待）=====
start "" /b /wait "%EXE%" > "%~dp0launch-stdout.log" 2>&1
echo 退出码: %ERRORLEVEL%

echo.
echo ===== launch-stdout.log =====
if exist "%~dp0launch-stdout.log" (
  type "%~dp0launch-stdout.log"
) else (
  echo [空]
)

set "STARTUPLOG=%LOGDIR%\startup.log"
if not exist "%STARTUPLOG%" set "STARTUPLOG=%PUB%\out\startup.log"
set "RUNLOG=%LOGDIR%\run.log"
if not exist "%RUNLOG%" set "RUNLOG=%PUB%\out\run.log"

echo.
echo ===== startup.log =====
if exist "%STARTUPLOG%" (
  type "%STARTUPLOG%"
) else (
  echo [x] 没有 startup.log —— 崩在 Main 之前，见上面的退出码和 stdout
)

echo.
echo ===== run.log（自检）=====
if exist "%RUNLOG%" (
  type "%RUNLOG%"
) else (
  echo [无]
)

echo.
echo ===== 结果已保存 =====
echo launch-stdout.log 在本目录；日志在 %LOGDIR% 或 %PUB%\out。
echo 直接把这个窗口的内容截图或复制发回来即可。
pause
