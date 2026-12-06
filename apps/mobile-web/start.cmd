@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"

where node >nul 2>nul
if errorlevel 1 (
  echo.
  echo   [HongJi Inn] Node.js not found.
  echo   Install Node.js 20 or newer, then run this file again.
  echo.
  pause
  exit /b 1
)

node server.mjs %*
if errorlevel 1 (
  echo.
  echo   Server stopped. Press any key to close.
  pause >nul
)
