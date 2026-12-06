@echo off
rem Build + publish the desktop app as self-contained (no .NET runtime required on target).
rem Toolchain lives at <repo>\.tools (SDK + offline NuGet feed), because this machine has no
rem global .NET install and the sandbox blocks schannel TLS for nuget.org.
setlocal
cd /d "%~dp0"
set "ROOT=%~dp0..\..\"
set "DOTNET=%ROOT%.tools\dotnet\dotnet.exe"

set "APPDATA=%ROOT%.tools\appdata"
set "LOCALAPPDATA=%ROOT%.tools\localappdata"
set "NUGET_PACKAGES=%ROOT%.tools\nuget"
set "DOTNET_CLI_HOME=%ROOT%.tools\home"
set "DOTNET_NOLOGO=1"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_CLI_UI_LANGUAGE=en"

if not exist "%DOTNET%" (
  echo [x] missing .NET SDK at %DOTNET%
  pause
  exit /b 1
)

"%DOTNET%" publish -c Release -r win-x64 --self-contained true ^
  --configfile "%ROOT%.tools\nuget.local.config" -p:PublishSingleFile=false
if errorlevel 1 (
  echo [x] build failed
  pause
  exit /b 1
)

rem W13: copy the bundled Python runtime next to the app (assembled by installer\build-python-runtime.cmd).
if exist "%~dp0installer\python-runtime\python.exe" (
  robocopy "%~dp0installer\python-runtime" "%~dp0bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\python" /E /NFL /NDL /NJH /NJS /NP >nul
  if errorlevel 8 (
    echo [x] python runtime copy failed
    pause
    exit /b 1
  )
  echo [ok] bundled python runtime copied to publish\python
) else (
  echo [!] installer\python-runtime missing - Python lessons will report a missing runtime.
  echo     Run installer\build-python-runtime.cmd once to assemble it.
)

rem W14: copy the bundled Node.js runtime next to the app (assembled by installer\build-node-runtime.cmd).
if exist "%~dp0installer\node-runtime\node.exe" (
  robocopy "%~dp0installer\node-runtime" "%~dp0bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\node" /E /NFL /NDL /NJH /NJS /NP >nul
  if errorlevel 8 (
    echo [x] node runtime copy failed
    pause
    exit /b 1
  )
  echo [ok] bundled node runtime copied to publish\node

  rem v0.8: third-party JavaScript libraries for the long course (express/lodash/zod/react/vue/typescript)
  if exist "%~dp0installer\node-libs\node_modules" (
    robocopy "%~dp0installer\node-libs\node_modules" "%~dp0bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\node\node_modules" /E /NFL /NDL /NJH /NJS /NP >nul
    if errorlevel 8 (
      echo [x] node libs copy failed
      pause
      exit /b 1
    )
    echo [ok] bundled node libraries copied to publish\node\node_modules
  ) else (
    echo [!] installer\node-libs\node_modules missing - JavaScript third-party chapters will fail.
    echo     Run installer\build-node-libs.cmd once to install them.
  )
) else (
  echo [!] installer\node-runtime missing - JavaScript lessons will report a missing runtime.
  echo     Run installer\build-node-runtime.cmd once to assemble it.
)

echo.
echo [ok] published to bin\Release\net8.0-windows10.0.19041.0\win-x64\publish
pause
