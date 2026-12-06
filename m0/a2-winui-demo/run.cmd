@echo off
rem 交互运行：不自动退出，可以手动编辑代码、点「运行」。
rem 用自包含发布版，不需要预装 .NET 运行时。
setlocal
cd /d "%~dp0"
set "PUB=%~dp0bin\Release\net8.0-windows10.0.19041.0\win-x64\publish"
set "EXE=%PUB%\HongJiInn.Demo.exe"
if not exist "%EXE%" (
  echo [x] 没有发布产物，请先运行 build.cmd
  pause
  exit /b 1
)
start "" "%EXE%"
