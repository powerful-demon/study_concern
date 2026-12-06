@echo off
rem Install the third-party Node.js libraries bundled with the v0.8 JavaScript long course.
rem Output: installer\node-libs\node_modules (gitignored), copied into publish\node\node_modules
rem and installer stage\node\node_modules.
rem Requires Node.js 22.5+ and either network access to the npm registry or a warm npm cache.
setlocal
cd /d "%~dp0node-libs"
if not exist package.json (
  echo [x] missing node-libs\package.json
  if not defined HONGJI_NOPAUSE pause
  exit /b 1
)
call npm ci --omit=dev --no-audit --no-fund
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" (
  echo [x] npm ci failed, code=%RC%
  if not defined HONGJI_NOPAUSE pause
  exit /b %RC%
)
node -e "const fs=require('fs'); const p=require('./package.json'); const lines=['HongJi Inn bundled Node.js libraries (v0.8)','built: '+new Date().toISOString(),'libraries: '+Object.keys(p.dependencies).sort().map(k=>k+'@'+p.dependencies[k]).join(', ')]; fs.writeFileSync('NODE-LIBS.txt', lines.join('\r\n')+'\r\n');"
echo [ok] node libs installed at %~dp0node-libs\node_modules
if not defined HONGJI_NOPAUSE pause
exit /b 0
