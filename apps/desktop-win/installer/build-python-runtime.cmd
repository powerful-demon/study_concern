@echo off
rem Build the bundled Python runtime (CPython + pandas + FastAPI) for the desktop app.
rem Output: installer\python-runtime\python.exe (gitignored, assembled from local sources).
rem Override sources with HONGJI_PY_BASE / HONGJI_PY_FASTAPI_VENV / HONGJI_PY_PANDAS_VENV.
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build-python-runtime.ps1" %*
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" echo [x] python runtime build failed, code=%RC%
if not defined HONGJI_NOPAUSE pause
exit /b %RC%