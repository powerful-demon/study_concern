@echo off
rem Docker 判题环境预检：确认守护进程在、镜像已拉好、且用需求 7.3 的沙箱参数能跑通。
rem 用法：先手动启动 Docker Desktop，等托盘鲸鱼图标稳定，再双击本脚本。
setlocal
cd /d "%~dp0"

echo ===== 1. Docker 是否在运行 =====
docker version
if errorlevel 1 (
  echo.
  echo [x] 连不上 Docker 守护进程：请先从开始菜单启动 Docker Desktop，等图标稳定后重试。
  pause
  exit /b 1
)

echo.
echo ===== 2. 引擎信息 =====
docker info --format "Server={{.ServerVersion}}  OS={{.OSType}}  Arch={{.Architecture}}"

echo.
echo ===== 3. 拉取判题镜像 python:3.12-alpine =====
docker pull python:3.12-alpine
if errorlevel 1 (
  echo [x] 镜像拉取失败，检查网络或 Docker 登录状态。
  pause
  exit /b 1
)

echo.
echo ===== 4. 用需求 7.3 的沙箱参数试跑 =====
docker run --rm --network none --user 65534:65534 --read-only --memory 256m --cpus 1 --pids-limit 64 python:3.12-alpine python -c "print('hello from container')"
echo 退出码: %ERRORLEVEL%

echo.
echo ===== 完成 =====
echo 如果上面打印了 hello from container，说明判题环境就绪。
echo 接着双击 selftest.cmd，日志里应出现 mode=docker，并给出毫秒数。
pause
