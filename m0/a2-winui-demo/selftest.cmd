@echo off
rem A2 自检：以管理员身份启动应用（绕过 Docker 命名管道的权限限制），
rem 页面自动发起一次运行，收到 ack 后退出并打印日志。
setlocal
cd /d "%~dp0"
set "PUB=%~dp0bin\Release\net8.0-windows10.0.19041.0\win-x64\publish"
set "EXE=%PUB%\HongJiInn.Demo.exe"
set "LOGDIR=%LOCALAPPDATA%\HongJiInn\logs"

if not exist "%EXE%" (
  echo [x] 没有发布产物，请先运行 build.cmd
  pause
  exit /b 1
)

if exist "%LOGDIR%\run.log" del /q "%LOGDIR%\run.log"
if exist "%LOGDIR%\startup.log" del /q "%LOGDIR%\startup.log"
if exist "%PUB%\out\run.log" del /q "%PUB%\out\run.log"
if exist "%PUB%\out\startup.log" del /q "%PUB%\out\startup.log"

echo 即将以管理员身份启动（会弹 UAC，请点「是」）...
powershell -NoProfile -Command "try { Start-Process -FilePath '%EXE%' -Verb RunAs -Wait -ErrorAction Stop } catch { Write-Host ('提权失败: ' + $_.Exception.Message); exit 2 }"
if errorlevel 2 (
  echo.
  echo [x] 提权被取消或失败。Docker 需要管理员令牌才能访问命名管道。
  pause
  exit /b 1
)

echo 退出码: %ERRORLEVEL%
echo.

set "RUNLOG=%LOGDIR%\run.log"
if not exist "%RUNLOG%" set "RUNLOG=%PUB%\out\run.log"
set "STARTUPLOG=%LOGDIR%\startup.log"
if not exist "%STARTUPLOG%" set "STARTUPLOG=%PUB%\out\startup.log"

if exist "%RUNLOG%" (
  echo ===== run.log =====
  type "%RUNLOG%"
  copy /y "%RUNLOG%" "%~dp0selftest-run.log" >nul
  echo.
  echo 日志已复制到: %~dp0selftest-run.log
) else (
  echo [x] 没有 run.log，说明没进到窗口。
  echo.
  if exist "%STARTUPLOG%" (
    echo ===== startup.log（启动阶段）=====
    type "%STARTUPLOG%"
    copy /y "%STARTUPLOG%" "%~dp0selftest-startup.log" >nul
  ) else (
    echo [x] 连 startup.log 都没有：崩在 .NET 运行时加载之前。
    echo     请改运行 diag.cmd。
  )
)
echo.
echo 通过标准：run.log 里出现 "ACK from JS" 和 "SELFTEST PASS"；
echo 出现 mode=docker 才说明 Docker 判题链路通了。
pause
