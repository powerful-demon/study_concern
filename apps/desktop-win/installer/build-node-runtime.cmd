@echo off
rem Build the bundled Node.js runtime for the desktop app (W14 JavaScript track).
rem Output: installer\node-runtime\node.exe (gitignored, assembled from local sources).
rem Override sources with HONGJI_NODE_EXE / HONGJI_NODE_LICENSE.
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build-node-runtime.ps1" %*
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" echo [x] node runtime build failed, code=%RC%
if not defined HONGJI_NOPAUSE pause
exit /b %RC%
