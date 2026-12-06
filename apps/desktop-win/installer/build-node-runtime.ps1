# Build the bundled Node.js runtime for HongJi Inn (W14 JavaScript track).
#
# The desktop app ships a private node.exe so the JavaScript lessons run on a
# clean Windows machine with no Node.js installed.
#
# Sources (override with parameters or environment variables):
#   HONGJI_NODE_EXE     full path to node.exe (default D:\study_system\nodejs\node.exe)
#   HONGJI_NODE_LICENSE full path to the Node.js LICENSE
#                       (default: LICENSE next to node.exe)
#
# Output: installer\node-runtime (gitignored) with a `node.exe` at the root.
# build.cmd and build-setup.ps1 copy this folder into publish\node / stage\node.
#
# ASCII only: Windows PowerShell 5.1 reads BOM-less UTF-8 as ANSI, so this file
# must not contain non-ASCII comments.

param(
    [string]$NodeExe = $env:HONGJI_NODE_EXE,
    [string]$License = $env:HONGJI_NODE_LICENSE
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($NodeExe)) { $NodeExe = 'D:\study_system\nodejs\node.exe' }
if ([string]::IsNullOrWhiteSpace($License)) {
    $License = Join-Path (Split-Path $NodeExe -Parent) 'LICENSE'
}

$dst = Join-Path $PSScriptRoot 'node-runtime'

if (-not (Test-Path $NodeExe)) {
    throw "missing node.exe: $NodeExe (set HONGJI_NODE_EXE)"
}
if (-not (Test-Path $License)) {
    throw "missing Node.js LICENSE: $License (set HONGJI_NODE_LICENSE)"
}

Write-Host "[node] assembling runtime -> $dst"
if (Test-Path $dst) { Remove-Item $dst -Recurse -Force }
New-Item -ItemType Directory -Path $dst | Out-Null

# 1) Interpreter core (node.exe is self-contained on Windows; no DLL payload needed)
Copy-Item $NodeExe (Join-Path $dst 'node.exe') -Force

# 2) License for redistribution
$licenseDir = Join-Path $dst 'licenses'
New-Item -ItemType Directory -Path $licenseDir | Out-Null
Copy-Item $License (Join-Path $licenseDir 'NODE-LICENSE.txt') -Force

# 3) Quick verification (version + core modules + modern syntax)
$node = Join-Path $dst 'node.exe'
$version = & $node --version
if ($LASTEXITCODE -ne 0) { throw "bundled node.exe cannot run" }
$version = $version.Trim()

$verify = @'
const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const crypto = require('node:crypto');
const assert = require('node:assert/strict');

class Ticket {
  #seat = 8;
  seat() { return this.#seat; }
}
const hash = crypto.createHash('sha256').update('hongji').digest('hex').slice(0, 8);
const ok = fs.existsSync(__filename)
  && typeof path.join === 'function'
  && typeof http.createServer === 'function'
  && new Ticket().seat() === 8
  && typeof Promise.resolve === 'function'
  && hash.length === 8
  && 2n ** 8n === 256n;
assert.equal(ok, true);
console.log('NODE-RUNTIME-OK', process.version, hash);
'@
$verifyFile = Join-Path $dst '_verify_runtime.js'
$verify | Set-Content $verifyFile -Encoding ASCII
& $node $verifyFile
$verifyExit = $LASTEXITCODE
Remove-Item $verifyFile -Force -ErrorAction SilentlyContinue
if ($verifyExit -ne 0) { throw "bundled node verification failed" }

# 4) Syntax check path used by the judge (node --check main.js)
$syntaxFile = Join-Path $dst '_verify_syntax.js'
"const value = [1, 2, 3].reduce((a, b) => a + b, 0);`nconsole.log(value);" |
    Set-Content $syntaxFile -Encoding ASCII
& $node --check $syntaxFile
$checkExit = $LASTEXITCODE
Remove-Item $syntaxFile -Force -ErrorAction SilentlyContinue
if ($checkExit -ne 0) { throw "bundled node --check failed" }

# 5) Manifest
$manifest = @(
    'HongJi Inn bundled Node.js runtime (W14)',
    "built: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')",
    "node: $version",
    'path: node.exe at runtime root (publish\node\node.exe / install app\node\node.exe)',
    "sources: $NodeExe | $License",
    'licenses: see .\licenses\NODE-LICENSE.txt (Node.js MIT)'
)
$manifest | Set-Content (Join-Path $dst 'NODE-RUNTIME.txt') -Encoding ASCII

$size = (Get-ChildItem $dst -Recurse -File | Measure-Object Length -Sum).Sum
$count = (Get-ChildItem $dst -Recurse -File).Count
Write-Host ("[node] done: {0:N1} MB / {1} files" -f ($size / 1MB), $count)
Write-Host "[node] runtime: $dst"
