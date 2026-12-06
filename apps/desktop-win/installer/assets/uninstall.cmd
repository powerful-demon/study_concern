@echo off
rem Uninstall HongJi Inn: remove app binaries and shortcuts, keep the study database.
setlocal
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1"
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" echo [x] uninstall failed, code=%RC%
exit /b %RC%
