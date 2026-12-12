@echo off
rem Build the HongJi Inn v0.11.2 installer (single self-contained exe, no .NET required).
rem Output: apps\desktop-win\installer\dist\HongJiInn-Setup-v0.11.2.exe
rem Uses Windows PowerShell 5.1 (in-box), so it also works on a clean dev machine.
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build-setup.ps1" %*
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" echo [x] setup build failed, code=%RC%
if not defined HONGJI_NOPAUSE pause
exit /b %RC%
