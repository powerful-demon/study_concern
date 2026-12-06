@echo off
rem 编译并发布自包含版本（.NET 8 运行时 + Windows App SDK 一起打进输出目录）。
rem 为什么要自包含：这台机器没装 .NET 运行时，框架依赖版双击 exe 会闪退。
rem 为什么要离线 NuGet 源：本机 .NET 的 TLS 在代理沙箱里不可用，restore 连不上 nuget.org；
rem 包是用 Node 的 TLS 预先下到 .tools\feed 的。
setlocal
cd /d "%~dp0"
set "ROOT=%~dp0"
set "DOTNET=%~dp0..\..\.tools\dotnet\dotnet.exe"

set "APPDATA=%~dp0..\..\.tools\appdata"
set "LOCALAPPDATA=%~dp0..\..\.tools\localappdata"
set "NUGET_PACKAGES=%~dp0..\..\.tools\nuget"
set "DOTNET_CLI_HOME=%~dp0..\..\.tools\home"
set "DOTNET_NOLOGO=1"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_CLI_UI_LANGUAGE=en"

if not exist "%DOTNET%" (
  echo [x] 缺少 .NET SDK：.tools\dotnet 不存在
  pause
  exit /b 1
)

"%DOTNET%" publish -c Release -r win-x64 --self-contained true ^
  --configfile .tools\nuget.local.config -p:PublishSingleFile=false
if errorlevel 1 (
  echo [x] 编译/发布失败。缺包时用: node fetch-nuget.mjs 包名@latest
  pause
  exit /b 1
)

echo.
echo [ok] 发布完成：bin\Release\net8.0-windows10.0.19041.0\win-x64\publish
echo      运行 selftest.cmd 做自检，或 run.cmd 交互使用
pause
