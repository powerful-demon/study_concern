# Build the bundled Python runtime for HongJi Inn (W13 Python track).
#
# The desktop app ships a private CPython 3.12 + pandas + FastAPI + httpx so the
# Python lessons run on a clean Windows machine with no Python installed.
#
# Sources (override with parameters or environment variables):
#   HONGJI_PY_BASE         full CPython 3.12 install (default D:\study_system)
#   HONGJI_PY_FASTAPI_VENV venv that has fastapi/pydantic/starlette/httpx
#                          (default D:\study_system\fastapi\.venv)
#   HONGJI_PY_PANDAS_VENV  venv that has pandas/numpy/dateutil/tzdata
#                          (default D:\study_system\pythonstudy\venv)
#
# Output: installer\python-runtime (gitignored) with a `python.exe` at the root.
# build.cmd and build-setup.ps1 copy this folder into publish\python / stage\python.
#
# ASCII only: Windows PowerShell 5.1 reads BOM-less UTF-8 as ANSI, so this file
# must not contain non-ASCII comments.

param(
    [string]$BasePython = $env:HONGJI_PY_BASE,
    [string]$FastApiVenv = $env:HONGJI_PY_FASTAPI_VENV,
    [string]$PandasVenv = $env:HONGJI_PY_PANDAS_VENV
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($BasePython)) { $BasePython = 'D:\study_system' }
if ([string]::IsNullOrWhiteSpace($FastApiVenv)) { $FastApiVenv = 'D:\study_system\fastapi\.venv' }
if ([string]::IsNullOrWhiteSpace($PandasVenv)) { $PandasVenv = 'D:\study_system\pythonstudy\venv' }

$fast = Join-Path $FastApiVenv 'Lib\site-packages'
$pand = Join-Path $PandasVenv 'Lib\site-packages'
$dst = Join-Path $PSScriptRoot 'python-runtime'

foreach ($p in @($BasePython, $fast, $pand)) {
    if (-not (Test-Path $p)) { throw "missing python source path: $p" }
}
if (-not (Test-Path (Join-Path $BasePython 'python.exe'))) {
    throw "no python.exe under $BasePython (set HONGJI_PY_BASE to a CPython 3.12 install)"
}

Write-Host "[python] assembling runtime -> $dst"
if (Test-Path $dst) { Remove-Item $dst -Recurse -Force }
New-Item -ItemType Directory -Path $dst | Out-Null

# 1) Interpreter core
foreach ($f in @('python.exe', 'pythonw.exe', 'python3.dll', 'python3.exe', 'python312.dll', 'vcruntime140.dll', 'vcruntime140_1.dll')) {
    $src = Join-Path $BasePython $f
    if (Test-Path $src) { Copy-Item $src $dst }
}

function Copy-Tree([string]$Source, [string]$Target, [string[]]$ExcludeDirs) {
    $args = @($Source, $Target, '/E', '/NFL', '/NDL', '/NJH', '/NJS', '/NP')
    if ($ExcludeDirs.Count -gt 0) {
        $args += '/XD'
        $args += $ExcludeDirs
    }
    & robocopy @args | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE): $Source -> $Target" }
    $global:LASTEXITCODE = 0
}

# 2) Standard library, minus test/tk/docs/venv parts we do not ship
Copy-Tree (Join-Path $BasePython 'DLLs') (Join-Path $dst 'DLLs') @()
Copy-Tree (Join-Path $BasePython 'Lib') (Join-Path $dst 'Lib') @(
    'test', 'idlelib', 'ensurepip', 'tkinter', 'pydoc_data', 'lib2to3',
    'turtledemo', 'msilib', 'venv', 'site-packages', '__pycache__')
New-Item -ItemType Directory -Path (Join-Path $dst 'Lib\site-packages') | Out-Null

# 3) Third-party packages (Windows cp312 builds copied from the local venvs)
$fastPackages = @(
    'fastapi', 'starlette', 'pydantic', 'pydantic_core', 'typing_inspection',
    'annotated_types', 'annotated_doc', 'anyio', 'sniffio', 'idna', 'httpx',
    'httpx2', 'httpcore', 'httpcore2', 'h11', 'certifi', 'opentelemetry')
$pandasPackages = @('pandas', 'pandas.libs', 'numpy', 'numpy.libs', 'dateutil', 'tzdata')

foreach ($p in $fastPackages) {
    $src = Join-Path $fast $p
    if (Test-Path $src) { Copy-Item $src (Join-Path $dst 'Lib\site-packages') -Recurse -Force }
    else { Write-Host "[python] note: fastapi env has no $p (optional)" }
}
foreach ($p in $pandasPackages) {
    $src = Join-Path $pand $p
    if (-not (Test-Path $src)) { throw "missing required pandas package: $src" }
    Copy-Item $src (Join-Path $dst 'Lib\site-packages') -Recurse -Force
}

# Single-file modules shipped as .py, not directories
foreach ($f in @('typing_extensions.py', 'six.py')) {
    $cand = @((Join-Path $fast $f), (Join-Path $pand $f)) | Where-Object { Test-Path $_ } | Select-Object -First 1
    if ($cand) { Copy-Item $cand (Join-Path $dst 'Lib\site-packages') -Force }
}

# 3b) v0.8 long-course third-party libraries (same CPython 3.12 ABI).
#     Copied from local venvs so a clean Windows install needs no pip/network.
$fstudy = 'D:\study_system\fstudy\.venv\Lib\site-packages'
$libSources = @($fstudy, $fast, $pand)
$libPackages = @(
    'requests', 'urllib3', 'charset_normalizer', 'idna', 'certifi',
    'sqlalchemy', 'typing_extensions.py',
    'pytest', '_pytest', 'py.py', 'pluggy', 'iniconfig', 'packaging', 'colorama',
    'rich', 'markdown_it', 'mdurl', 'pygments',
    'flask', 'werkzeug', 'jinja2', 'itsdangerous', 'click', 'blinker', 'markupsafe',
    'bs4', 'soupsieve'
)
foreach ($pkg in $libPackages) {
    $srcPkg = $null
    $srcRoot = $null
    foreach ($src in $libSources) {
        $candidate = Join-Path $src $pkg
        if (Test-Path $candidate) { $srcPkg = $candidate; $srcRoot = $src; break }
    }
    if ($null -eq $srcPkg) { throw "missing required python library: $pkg" }
    Copy-Item $srcPkg (Join-Path $dst 'Lib\site-packages') -Recurse -Force

    # Copy importlib.metadata info (flask/pytest/rich inspect their own version at import time)
    $baseName = $pkg -replace '\.py$', ''
    if ($baseName -eq 'bs4') { $baseName = 'beautifulsoup4' }
    foreach ($src in $libSources) {
        Get-ChildItem $src -Directory -Filter "$baseName-*.dist-info" -ErrorAction SilentlyContinue | ForEach-Object {
            Copy-Item $_.FullName (Join-Path $dst 'Lib\site-packages') -Recurse -Force
        }
    }
}

# Drop tests only; keep prebuilt __pycache__ so per-case imports stay fast
foreach ($pkg in @('pandas', 'numpy', 'fastapi', 'starlette', 'pydantic', 'httpx', 'httpx2', 'httpcore', 'httpcore2', 'anyio', 'opentelemetry')) {
    $tests = Join-Path $dst "Lib\site-packages\$pkg\tests"
    if (Test-Path $tests) { Remove-Item $tests -Recurse -Force }
}

# 4) Licenses for everything we redistribute
$licenses = Join-Path $dst 'licenses'
New-Item -ItemType Directory -Path $licenses | Out-Null
Copy-Item (Join-Path $BasePython 'LICENSE.txt') (Join-Path $licenses 'PYTHON-LICENSE.txt') -ErrorAction SilentlyContinue

$distNames = @(
    'pandas-*', 'numpy-*', 'fastapi-*', 'pydantic-*', 'pydantic_core-*',
    'starlette-*', 'httpx-*', 'httpx2-*', 'httpcore-*', 'httpcore2-*',
    'anyio-*', 'typing_extensions-*', 'typing_inspection-*', 'annotated_types-*',
    'annotated_doc-*', 'python_dateutil-*', 'tzdata-*', 'six-*', 'idna-*',
    'certifi-*', 'h11-*', 'sniffio-*', 'opentelemetry_api-*', 'opentelemetry_sdk-*')
foreach ($pattern in $distNames) {
    $info = @(
        (Get-ChildItem $fast -Directory -Filter $pattern -ErrorAction SilentlyContinue),
        (Get-ChildItem $pand -Directory -Filter $pattern -ErrorAction SilentlyContinue)
    ) | Select-Object -First 1
    if (-not $info) { continue }
    $license = Get-ChildItem $info.FullName -File -Filter 'LICENSE*' -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $license) { continue }
    $target = Join-Path $licenses (($info.Name -replace '-[0-9].*$', '') + '-' + $license.Name)
    Copy-Item $license.FullName $target -Force
}

# 5) Manifest + quick verification (imports, TestClient, pandas)
$py = Join-Path $dst 'python.exe'
$env:PYTHONWARNINGS = 'ignore'
$versions = & $py -B -c "import sys, importlib.metadata as m, pandas, fastapi, pydantic, httpx, starlette, requests, sqlalchemy, flask, pytest, bs4, rich; print(sys.version.split()[0], pandas.__version__, fastapi.__version__, pydantic.__version__, httpx.__version__, starlette.__version__, requests.__version__, sqlalchemy.__version__, flask.__version__, pytest.__version__, bs4.__version__, m.version('rich'))"
if ($LASTEXITCODE -ne 0) { throw "bundled python cannot import its packages" }

$manifest = @(
    'HongJi Inn bundled Python runtime (W13; v0.8 long-course libraries)',
    "built: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')",
    "python: $versions",
    'packages: pandas, numpy, fastapi, pydantic, starlette, httpx, requests, sqlalchemy, flask, pytest, beautifulsoup4, rich',
    'sources: ' + $BasePython + ' | ' + $FastApiVenv + ' | ' + $PandasVenv,
    'licenses: see .\licenses (Python PSF, pandas/numpy BSD, FastAPI/starlette/httpx MIT/BSD)'
)
$manifest | Set-Content (Join-Path $dst 'PYTHON-RUNTIME.txt') -Encoding ASCII

$verify = @'
import warnings
warnings.filterwarnings("ignore")
import sys
import pandas as pd
from fastapi import FastAPI
from fastapi.testclient import TestClient

app = FastAPI()

@app.get("/hi")
def hi():
    return {"ok": True}

client = TestClient(app)
resp = client.get("/hi")
assert resp.status_code == 200, resp.status_code
assert resp.json() == {"ok": True}, resp.text
frame = pd.DataFrame({"a": [1, 2, 3]})
assert int(frame["a"].sum()) == 6
print("PYTHON-RUNTIME-OK", sys.version.split()[0], pd.__version__)
'@
$verifyFile = Join-Path $dst '_verify_runtime.py'
$verify | Set-Content $verifyFile -Encoding ASCII
& $py -B -W ignore $verifyFile
$verifyExit = $LASTEXITCODE
Remove-Item $verifyFile -Force -ErrorAction SilentlyContinue
if ($verifyExit -ne 0) { throw "bundled python verification failed" }

# Precompile the standard library so the first user run is not paying for it
& $py -B -m compileall -q (Join-Path $dst 'Lib')
if ($LASTEXITCODE -ne 0) { Write-Host '[python] note: stdlib compileall reported an error (runtime still usable)' }

$size = (Get-ChildItem $dst -Recurse -File | Measure-Object Length -Sum).Sum
$count = (Get-ChildItem $dst -Recurse -File).Count
Write-Host ("[python] done: {0:N1} MB / {1} files" -f ($size / 1MB), $count)
Write-Host "[python] runtime: $dst"
