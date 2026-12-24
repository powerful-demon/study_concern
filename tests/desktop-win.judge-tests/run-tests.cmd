@echo off
setlocal
set "ROOT=%~dp0..\.."
for %%I in ("%~dp0..\..") do set "ROOT=%%~fI"
set "DOTNET=%ROOT%\.tools\dotnet\dotnet.exe"
set "APPDATA=%ROOT%\.tools\appdata"
set "LOCALAPPDATA=%ROOT%\.tools\localappdata"
set "NUGET_PACKAGES=%ROOT%\.tools\nuget"
set "DOTNET_CLI_HOME=%ROOT%\.tools\home"
set "DOTNET_NOLOGO=1"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_CLI_UI_LANGUAGE=en"
set "TEMP=%ROOT%\.tools\tmp"
set "TMP=%ROOT%\.tools\tmp"

if not exist "%DOTNET%" (
  echo dotnet not found at "%DOTNET%"
  exit /b 1
)
if not exist "%TEMP%" mkdir "%TEMP%"

"%DOTNET%" restore "%~dp0DesktopJudgeTests.csproj" --configfile "%ROOT%\.tools\nuget.local.config" --nologo
if errorlevel 1 exit /b %errorlevel%

"%DOTNET%" run --project "%~dp0DesktopJudgeTests.csproj" -c Release --no-restore
exit /b %errorlevel%
