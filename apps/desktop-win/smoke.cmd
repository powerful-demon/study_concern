@echo off
rem Headless smoke test: cycle through all five pages, then exit.
rem Expect "SMOKE PASS" in run.log.
setlocal
cd /d "%~dp0"
set "PUB=%~dp0bin\Release\net8.0-windows10.0.19041.0\win-x64\publish"
set "EXE=%PUB%\HongJiInn.Desktop.exe"
set "LOGDIR=%LOCALAPPDATA%\HongJiInn\logs"

if not exist "%EXE%" (
  echo [x] not built yet. Run build.cmd first.
  pause
  exit /b 1
)

set "HONGJI_SMOKE=1"
if exist "%LOGDIR%\run.log" del /q "%LOGDIR%\run.log"
if exist "%LOGDIR%\startup.log" del /q "%LOGDIR%\startup.log"
if exist "%PUB%\out\run.log" del /q "%PUB%\out\run.log"
if exist "%PUB%\out\startup.log" del /q "%PUB%\out\startup.log"

echo Running smoke test...
start "" /wait "%EXE%"

set "RUNLOG=%LOGDIR%\run.log"
if not exist "%RUNLOG%" set "RUNLOG=%PUB%\out\run.log"

echo.
if exist "%RUNLOG%" (
  type "%RUNLOG%"
) else (
  echo [x] no run.log
)
echo.
pause
