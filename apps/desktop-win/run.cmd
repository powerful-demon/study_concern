@echo off
rem Launch the published desktop app (self-contained).
setlocal
cd /d "%~dp0"
set "EXE=%~dp0bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\HongJiInn.Desktop.exe"
if not exist "%EXE%" (
  echo [x] not built yet. Run build.cmd first.
  pause
  exit /b 1
)
start "" "%EXE%"
