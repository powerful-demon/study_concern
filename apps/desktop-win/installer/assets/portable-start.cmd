@echo off
rem HongJi Inn portable launcher (no install, no registry writes)
setlocal
cd /d "%~dp0"

if not exist "data" mkdir "data"
if not exist "data\hongji.db" if exist "seed\hongji.db" copy /y "seed\hongji.db" "data\hongji.db" >nul

set "HONGJI_DB_PATH=%~dp0data\hongji.db"
start "" "HongJiInn.Desktop.exe"
