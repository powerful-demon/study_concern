@echo off
rem Start the local content workbench (W6). It only binds 127.0.0.1.
rem Requires Node.js 22.5+ (uses the built-in node:sqlite module).
setlocal
cd /d "%~dp0"

where node >nul 2>&1
if errorlevel 1 (
  echo [x] Node.js not found. Install Node 22.5+ and add it to PATH.
  pause
  exit /b 1
)

if not defined HONGJI_ADMIN_PORT set "HONGJI_ADMIN_PORT=8080"
node server.mjs
if errorlevel 1 pause
