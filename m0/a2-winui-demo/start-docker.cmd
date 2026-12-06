@echo off
rem 一键启动 Docker Desktop 并等待守护进程就绪（最多 180 秒）。
rem 用户级安装的 Docker Desktop 没有 com.docker.service，必须由当前用户启动。
setlocal
cd /d "%~dp0"
set "DD=%LOCALAPPDATA%\Programs\DockerDesktop\Docker Desktop.exe"

if not exist "%DD%" (
  echo [x] 找不到 Docker Desktop: %DD%
  echo     请确认它装在当前用户目录下。
  pause
  exit /b 1
)

echo ===== 1. 启动 Docker Desktop =====
echo 路径: %DD%
start "" "%DD%"
echo 已发出启动请求。如果弹出 UAC 或条款窗口，请在弹窗里点允许/接受。

echo.
echo ===== 2. 等待守护进程就绪（最多 180 秒）=====
for /l %%i in (1,1,36) do (
  docker info >nul 2>&1
  if not errorlevel 1 goto ready
  echo   等待中 %%i/36 ...
  ping -n 6 127.0.0.1 >nul
)
echo [x] 180 秒内没起来。
goto fail

:ready
echo.
echo ===== 3. Docker 已就绪 =====
docker info --format "Server={{.ServerVersion}}  OS={{.OSType}}  Arch={{.Architecture}}"
echo.
echo 下一步：双击 docker-check.cmd 拉取判题镜像，然后再跑 selftest.cmd。
pause
exit /b 0

:fail
echo.
echo ===== 最近的 Docker Desktop 日志 =====
powershell -NoProfile -Command "Get-Content \"$env:LOCALAPPDATA\Docker\log\host\Docker Desktop.exe.log\" -Tail 15 -ErrorAction SilentlyContinue"
echo.
echo 如果 Docker Desktop 窗口里弹了错误提示，请截图发回来。
pause
exit /b 1
