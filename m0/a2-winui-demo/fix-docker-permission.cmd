@echo off
rem 把当前用户加入 docker-users 组，修 Windows 命名管道 permission denied。
rem 直接双击即可：脚本发现没有管理员权限会自己请求提权。
rem 改完必须注销/重启才生效。
setlocal
cd /d "%~dp0"

net session >nul 2>&1
if errorlevel 1 (
  echo 需要管理员权限，正在请求提权...
  powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
  exit /b
)

echo ===== 当前 docker-users 组 =====
net localgroup docker-users 2>nul
if errorlevel 1 (
  echo 组不存在，创建 docker-users ...
  net localgroup docker-users /add
)

echo.
echo ===== 把 %USERNAME% 加入 docker-users =====
net localgroup docker-users "%USERNAME%" /add

echo.
echo ===== 结果 =====
net localgroup docker-users

echo.
echo [重要] 组权限要重新登录才生效：
echo   1. 注销当前 Windows 账号，重新登录（或重启）
echo   2. 启动 Docker Desktop，等它就绪
echo   3. 双击 docker-check.cmd 验证
pause
