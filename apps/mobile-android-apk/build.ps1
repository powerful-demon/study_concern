# 红极客栈手机版 APK 构建（无 Gradle）
# 依赖：.tools/android-build/jdk（JDK 17+）、.tools/android-build/sdk（platform 34 + build-tools 34.0.0）
# 用法：双击 build.cmd，或 powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $MyInvocation.MyCommand.Path
$repo = Resolve-Path (Join-Path $project '..\..')
$toolRoot = Join-Path $repo '.tools\android-build'
$jdk = Join-Path $toolRoot 'jdk'
$sdk = Join-Path $toolRoot 'sdk'
$buildTools = Join-Path $sdk 'build-tools\34.0.0'
$androidJar = Join-Path $sdk 'platforms\android-34\android.jar'
$build = Join-Path $project 'build'
$dist = Join-Path $project 'dist'
$outApk = Join-Path $dist 'HongJiInn-Mobile-v0.10.1.apk'
$keystore = Join-Path $toolRoot 'debug.keystore'

function Require-Path($path, $what) {
  if (-not (Test-Path $path)) { throw "缺少 $what：$path" }
}

# aapt2 在 Windows 上会把 -A 目录里的 assets 写成反斜杠（assets\www\...），
# Android AssetManager 只认 assets/www/...，所以链接后统一重打包条目名。
function Normalize-ApkPaths($path) {
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  $tmp = $path + '.normalized'
  Remove-Item $tmp -Force -ErrorAction SilentlyContinue
  $source = [System.IO.Compression.ZipFile]::OpenRead($path)
  try {
    $target = [System.IO.Compression.ZipFile]::Open($tmp, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
      foreach ($entry in $source.Entries) {
        $name = $entry.FullName.Replace('\', '/')
        $level = [System.IO.Compression.CompressionLevel]::Optimal
        if ($name -eq 'resources.arsc') {
          $level = [System.IO.Compression.CompressionLevel]::NoCompression
        }
        $newEntry = $target.CreateEntry($name, $level)
        $newEntry.LastWriteTime = $entry.LastWriteTime
        $inStream = $entry.Open()
        $outStream = $newEntry.Open()
        try {
          $inStream.CopyTo($outStream)
        } finally {
          $outStream.Dispose()
          $inStream.Dispose()
        }
      }
    } finally {
      $target.Dispose()
    }
  } finally {
    $source.Dispose()
  }
  Move-Item -Force $tmp $path
}

Require-Path (Join-Path $jdk 'bin\javac.exe') 'JDK 17（.tools/android-build/jdk）'
Require-Path (Join-Path $buildTools 'aapt2.exe') 'Android build-tools 34.0.0'
Require-Path $androidJar 'Android platform 34 的 android.jar'
if (-not (Get-Command node -ErrorAction SilentlyContinue)) { throw '需要 Node.js 20+（同步 Web 资源）' }

$env:JAVA_HOME = $jdk
$env:Path = (Join-Path $jdk 'bin') + ';' + $env:Path

Write-Host ''
Write-Host '  红极客栈 · 手机版 APK'
Write-Host '  1/7 同步 Web 资源'
Push-Location $project
try { & node tools\sync-assets.mjs } finally { Pop-Location }
if ($LASTEXITCODE -ne 0) { throw '资源同步失败' }

Write-Host '  2/7 编译 Android 资源'
Remove-Item $build -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $build, $dist | Out-Null
$aapt2 = Join-Path $buildTools 'aapt2.exe'
& $aapt2 compile --dir (Join-Path $project 'app\src\main\res') -o (Join-Path $build 'res.zip')
if ($LASTEXITCODE -ne 0) { throw 'aapt2 compile 失败' }
Expand-Archive -Path (Join-Path $build 'res.zip') -DestinationPath (Join-Path $build 'compiled-res') -Force
$flatFiles = Get-ChildItem (Join-Path $build 'compiled-res') -Recurse -Filter *.flat | ForEach-Object FullName

Write-Host '  3/7 链接 APK 与 assets'
$assets = Join-Path $project 'app\src\main\assets'
& $aapt2 link -o (Join-Path $build 'base.apk') `
  -I $androidJar `
  --manifest (Join-Path $project 'AndroidManifest.xml') `
  -A $assets `
  $flatFiles
if ($LASTEXITCODE -ne 0) { throw 'aapt2 link 失败' }

Write-Host '  4/7 编译 Java 与 dex'
$classes = Join-Path $build 'classes'
New-Item -ItemType Directory -Force $classes | Out-Null
$javaFiles = Get-ChildItem (Join-Path $project 'app\src\main\java') -Recurse -Filter *.java | ForEach-Object FullName
& (Join-Path $jdk 'bin\javac.exe') -encoding UTF-8 -source 8 -target 8 -classpath $androidJar -d $classes $javaFiles
if ($LASTEXITCODE -ne 0) { throw 'javac 失败' }

$dex = Join-Path $build 'dex'
New-Item -ItemType Directory -Force $dex | Out-Null
$classFiles = Get-ChildItem $classes -Recurse -Filter *.class | ForEach-Object FullName
& (Join-Path $buildTools 'd8.bat') --lib $androidJar --min-api 23 --output $dex $classFiles
if ($LASTEXITCODE -ne 0) { throw 'd8 失败' }

& (Join-Path $jdk 'bin\jar.exe') uf (Join-Path $build 'base.apk') -C $dex classes.dex
if ($LASTEXITCODE -ne 0) { throw '写入 classes.dex 失败' }

Write-Host '  5/7 规范化 assets 路径'
Normalize-ApkPaths (Join-Path $build 'base.apk')

Write-Host '  6/7 对齐与签名'
$aligned = Join-Path $build 'aligned.apk'
& (Join-Path $buildTools 'zipalign.exe') -f 4 (Join-Path $build 'base.apk') $aligned
if ($LASTEXITCODE -ne 0) { throw 'zipalign 失败' }

if (-not (Test-Path $keystore)) {
  & (Join-Path $jdk 'bin\keytool.exe') -genkeypair -v -keystore $keystore -storepass android -alias androiddebugkey -keypass android -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Android Debug,O=Android,C=US"
  if ($LASTEXITCODE -ne 0) { throw '生成 debug keystore 失败' }
}

& (Join-Path $buildTools 'apksigner.bat') sign `
  --ks $keystore `
  --ks-key-alias androiddebugkey `
  --ks-pass pass:android `
  --key-pass pass:android `
  --out $outApk `
  $aligned
if ($LASTEXITCODE -ne 0) { throw 'apksigner 失败' }

Write-Host '  7/7 静态校验'
& (Join-Path $buildTools 'apksigner.bat') verify --verbose --print-certs $outApk
if ($LASTEXITCODE -ne 0) { throw 'APK 签名校验失败' }
& $aapt2 dump badging $outApk | Select-String -Pattern "package:|application-label:|launchable-activity:|sdkVersion|targetSdkVersion"

$size = (Get-Item $outApk).Length
Write-Host ''
Write-Host ('  APK 已生成：' + $outApk)
Write-Host ('  大小：' + [math]::Round($size / 1MB, 2) + ' MB (' + $size + ' 字节)')
Write-Host ''
