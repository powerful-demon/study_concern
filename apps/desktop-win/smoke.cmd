@echo off
rem Headless smoke test: five nav pages + learn list + level reader + lab + W5 judge selftest, then exit.
rem Expect "SMOKE PASS" in run.log. Set HONGJI_NOPAUSE=1 to skip the final pause (scripts).
setlocal
cd /d "%~dp0"
set "PUB=%~dp0bin\Release\net8.0-windows10.0.19041.0\win-x64\publish"
set "EXE=%PUB%\HongJiInn.Desktop.exe"
set "LOGDIR=%LOCALAPPDATA%\HongJiInn\logs"

if not exist "%EXE%" (
  echo [x] not built yet. Run build.cmd first.
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)

set "HONGJI_SMOKE=1"
if exist "%LOGDIR%\run.log" del /q "%LOGDIR%\run.log"
if exist "%LOGDIR%\startup.log" del /q "%LOGDIR%\startup.log"
if exist "%PUB%\out\run.log" del /q "%PUB%\out\run.log"
if exist "%PUB%\out\startup.log" del /q "%PUB%\out\startup.log"

echo Running smoke test...
start "" /wait "%EXE%"

rem The app writes to LOCALAPPDATA, but falls back to <publish>\out when that is not writable.
rem Pick whichever log actually contains SMOKE PASS; otherwise show one for diagnosis.
set "PASS=0"
set "RUNLOG="
if exist "%LOGDIR%\run.log" findstr /c:"SMOKE PASS" "%LOGDIR%\run.log" >nul 2>&1 && set "RUNLOG=%LOGDIR%\run.log"
if not defined RUNLOG if exist "%PUB%\out\run.log" findstr /c:"SMOKE PASS" "%PUB%\out\run.log" >nul 2>&1 && set "RUNLOG=%PUB%\out\run.log"
if defined RUNLOG set "PASS=1"
if not defined RUNLOG if exist "%LOGDIR%\run.log" set "RUNLOG=%LOGDIR%\run.log"
if not defined RUNLOG if exist "%PUB%\out\run.log" set "RUNLOG=%PUB%\out\run.log"

echo.
if defined RUNLOG (
  type "%RUNLOG%"
) else (
  echo [x] no run.log
)
echo.

if "%PASS%"=="0" (
  echo [x] smoke test did not pass
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)

rem W5: judge checks must have written their log lines (SMOKE PASS already implies zero failed checks).
findstr /c:"smoke judge-env" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] judge environment log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"smoke judge-selftest" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] judge selftest log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"smoke judge-result passed" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] judge result page log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
findstr /c:"smoke judge-result failed" "%RUNLOG%" >nul 2>&1
if errorlevel 1 (
  echo [x] failed judge result page log missing
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)

echo [ok] SMOKE PASS
if not defined HONGJI_NOPAUSE pause
