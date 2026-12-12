# 红极客栈 v0.11.1 安装包构建
#
# 产物：installer\dist\HongJiInn-Setup-v0.11.1.exe
#   - 单文件 exe（.NET Framework 4.8 csc 编译，Win10/11 自带 Framework，不需要预装 .NET 8）
#   - 内嵌桌面端发布产物 + 首启内容库（12 章 / 236 关：60 关可运行长课 + 176 关阅读课 + 60 题 + 528 道阅读自测 + 160 个语言变体 + 77 幅漫画/图解 + 13 本知识库）+ 内置 Python / Node.js + 第三方库
#
# 依赖：仓库根 .tools 下的 .NET SDK、Node.js 22.5+（node:sqlite）、Windows PowerShell。
# 用法：双击 build-setup.cmd，或
#   powershell -NoProfile -ExecutionPolicy Bypass -File apps\desktop-win\installer\build-setup.ps1
#   -SkipPublish  跳过桌面端 publish（复用已有 publish 目录）

param(
    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'
$PSScriptRootPath = $PSScriptRoot
$root = (Resolve-Path (Join-Path $PSScriptRootPath '..\..\..')).Path
$dotnet = Join-Path $root '.tools\dotnet\dotnet.exe'
if (-not (Test-Path $dotnet)) {
    throw "missing .NET SDK: $dotnet（先按 apps\desktop-win\build.cmd 准备 .tools）"
}

$env:APPDATA = Join-Path $root '.tools\appdata'
$env:LOCALAPPDATA = Join-Path $root '.tools\localappdata'
$env:NUGET_PACKAGES = Join-Path $root '.tools\nuget'
$env:DOTNET_CLI_HOME = Join-Path $root '.tools\home'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_CLI_UI_LANGUAGE = 'en'

$desktopProject = Join-Path $root 'apps\desktop-win\HongJiInn.Desktop.csproj'
$publish = Join-Path $root 'apps\desktop-win\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish'
$nugetConfig = Join-Path $root '.tools\nuget.local.config'

if (-not $SkipPublish) {
    Write-Host '[1/5] 发布桌面端（self-contained）…'
    & $dotnet publish $desktopProject -c Release -r win-x64 --self-contained true `
        --configfile $nugetConfig -p:PublishSingleFile=false
    if ($LASTEXITCODE -ne 0) { throw "desktop publish failed: $LASTEXITCODE" }
}
else {
    Write-Host '[1/5] 跳过桌面端 publish（-SkipPublish）'
}

$desktopExe = Join-Path $publish 'HongJiInn.Desktop.exe'
if (-not (Test-Path $desktopExe)) { throw "publish output missing: $desktopExe" }

Write-Host '[2/5] 准备安装载荷（程序文件 + 内置 Python / Node.js + 首启内容库 + 卸载脚本）…'
$stage = Join-Path $PSScriptRootPath 'stage'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory $stage | Out-Null

# 排除测试库 / 冒烟日志 / WebView2 用户数据 / 临时工作目录 / 两个内置运行时；安装器会单独放 seed\hongji.db 与运行时目录。
& robocopy $publish $stage /E `
    /XD (Join-Path $publish 'data') (Join-Path $publish 'out') (Join-Path $publish 'webview2') `
        (Join-Path $publish 'HongJiInn.Desktop.exe.WebView2') (Join-Path $publish 'work') `
        (Join-Path $publish 'python') (Join-Path $publish 'node') `
    /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy failed: $LASTEXITCODE" }
$global:LASTEXITCODE = 0

# W13：内置 Python（CPython + pandas + FastAPI），由 build-python-runtime.cmd 组装
$pythonRuntime = Join-Path $PSScriptRootPath 'python-runtime'
if (-not (Test-Path (Join-Path $pythonRuntime 'python.exe'))) {
    throw "missing bundled Python runtime: $pythonRuntime（先跑 apps\desktop-win\installer\build-python-runtime.cmd）"
}
& robocopy $pythonRuntime (Join-Path $stage 'python') /E /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy python runtime failed: $LASTEXITCODE" }
$global:LASTEXITCODE = 0

# W14：内置 Node.js（JavaScript 学习轨道），由 build-node-runtime.cmd 组装
$nodeRuntime = Join-Path $PSScriptRootPath 'node-runtime'
if (-not (Test-Path (Join-Path $nodeRuntime 'node.exe'))) {
    throw "missing bundled Node.js runtime: $nodeRuntime（先跑 apps\desktop-win\installer\build-node-runtime.cmd）"
}
& robocopy $nodeRuntime (Join-Path $stage 'node') /E /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy node runtime failed: $LASTEXITCODE" }
$global:LASTEXITCODE = 0

# v0.8：JavaScript 长课第三方库（express / lodash / zod / react / vue / typescript）
$nodeLibs = Join-Path $PSScriptRootPath 'node-libs\node_modules'
if (-not (Test-Path $nodeLibs)) {
    throw "missing bundled Node.js libraries: $nodeLibs（先跑 apps\desktop-win\installer\build-node-libs.cmd）"
}
& robocopy $nodeLibs (Join-Path $stage 'node\node_modules') /E /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy node libraries failed: $LASTEXITCODE" }
$global:LASTEXITCODE = 0

$seedDir = Join-Path $stage 'seed'
New-Item -ItemType Directory $seedDir | Out-Null
$seedSource = Join-Path $publish 'data\hongji.db'
$node = (Get-Command node -ErrorAction Stop).Source
& $node (Join-Path $PSScriptRootPath 'make-seed-db.mjs') $seedSource (Join-Path $seedDir 'hongji.db')
if ($LASTEXITCODE -ne 0) { throw "seed database failed: $LASTEXITCODE" }

Copy-Item (Join-Path $PSScriptRootPath 'assets\uninstall.cmd') $stage -Force
Copy-Item (Join-Path $PSScriptRootPath 'assets\uninstall.ps1') $stage -Force

Write-Host '[3/5] 压缩 payload…'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$payload = Join-Path $PSScriptRootPath 'payload.zip'
if (Test-Path $payload) { Remove-Item $payload -Force }
# 用 ZipArchive 逐文件写入：Windows PowerShell 5.1 的 CreateFromDirectory 重载不齐，逐文件也方便控制进度。
$zipStream = [System.IO.File]::Open($payload, [System.IO.FileMode]::Create)
try {
    $archive = [System.IO.Compression.ZipArchive]::new(
        $zipStream, [System.IO.Compression.ZipArchiveMode]::Create, $false)
    try {
        $files = Get-ChildItem $stage -Recurse -File
        $baseLength = $stage.TrimEnd('\').Length + 1
        foreach ($file in $files) {
            $relative = $file.FullName.Substring($baseLength).Replace('\', '/')
            # PS 5.1 的 .NET Framework 只有单参 CreateEntry；默认即 Optimal 压缩。
            $entry = $archive.CreateEntry($relative)
            $entryStream = $entry.Open()
            try {
                $source = [System.IO.File]::OpenRead($file.FullName)
                try { $source.CopyTo($entryStream) } finally { $source.Dispose() }
            }
            finally { $entryStream.Dispose() }
        }
    }
    finally { $archive.Dispose() }
}
finally { $zipStream.Dispose() }
Write-Host ("      payload: {0:N1} MB / {1} files" -f ((Get-Item $payload).Length / 1MB), $files.Count)

Write-Host '[4/5] 用 Windows 自带 csc 编译安装程序（单文件 exe，.NET Framework 4.8）…'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "missing csc.exe: $csc" }
$dist = Join-Path $PSScriptRootPath 'dist'
if (-not (Test-Path $dist)) { New-Item -ItemType Directory $dist | Out-Null }
$target = Join-Path $dist 'HongJiInn-Setup-v0.11.1.exe'
if (Test-Path $target) { Remove-Item $target -Force }
$source = Join-Path $PSScriptRootPath 'src\HongJiInn.Setup.cs'
& $csc /nologo /target:exe /platform:x64 /optimize+ "/out:$target" `
    "/resource:$payload,payload.zip" `
    /r:System.dll /r:System.Core.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Windows.Forms.dll `
    $source
if ($LASTEXITCODE -ne 0) { throw "csc failed: $LASTEXITCODE" }
if (-not (Test-Path $target)) { throw "setup exe missing: $target" }

Write-Host '[5/5] 计算校验和并清理临时文件…'
$hash = (Get-FileHash $target -Algorithm SHA256).Hash
$size = (Get-Item $target).Length
"$hash  HongJiInn-Setup-v0.11.1.exe" | Set-Content (Join-Path $dist 'SHA256SUMS.txt') -Encoding ASCII
# 安装说明与绿色版说明一起放进 dist，方便打包发给别人
Copy-Item (Join-Path $PSScriptRootPath 'assets\安装说明.txt') $dist -Force
Remove-Item $stage -Recurse -Force
Remove-Item $payload -Force

Write-Host ''
Write-Host '[ok] 安装包已生成'
Write-Host ("      {0}" -f $target)
Write-Host ("      大小 {0:N1} MB" -f ($size / 1MB))
Write-Host ("      SHA256 {0}" -f $hash)
