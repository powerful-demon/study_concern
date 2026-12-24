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
$outApk = Join-Path $dist 'HongJiInn-Mobile-v0.13.0.apk'
$keystore = Join-Path $toolRoot 'debug.keystore'

function Require-Path($path, $what) {
  if (-not (Test-Path $path)) { throw "缺少 $what：$path" }
}

# 注意：不要用 System.IO.Compression.ZipArchive 重打包整个 APK。
# PowerShell 5.1 / .NET Framework 的 CompressionLevel.NoCompression 实际仍以
# Deflate 写入（method 8），会把 aapt2 原本 Stored 的 resources.arsc 压掉；
# Android 11+ 要求 resources.arsc 未压缩且 4 字节对齐，否则安装报 -124
# （界面文案「该安装包与您的系统不兼容」）。
# aapt2 34 在本机会把 assets 写成 assets\www\...；check-apk.mjs --fix-names
# 只在 ZIP 里原地把文件名中的 \ 改成 /（长度相同，不动压缩数据/偏移），
# 再由 zipalign 对齐，避免整包重打包把 resources.arsc 压掉。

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

Write-Host '  5/7 校验 APK 结构（resources.arsc 必须 Stored）'
$checkApk = Join-Path $project 'tools\check-apk.mjs'
& node $checkApk (Join-Path $build 'base.apk') --fix-names
if ($LASTEXITCODE -ne 0) { throw 'APK 结构校验失败（resources.arsc 被压缩会导致 Android 11+ 报 -124）' }

Write-Host '  6/7 对齐与签名'
$aligned = Join-Path $build 'aligned.apk'
& (Join-Path $buildTools 'zipalign.exe') -f 4 (Join-Path $build 'base.apk') $aligned
if ($LASTEXITCODE -ne 0) { throw 'zipalign 失败' }
& node $checkApk $aligned --require-aligned
if ($LASTEXITCODE -ne 0) { throw 'zipalign 后 APK 校验失败' }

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

& node $checkApk $outApk --require-aligned
if ($LASTEXITCODE -ne 0) { throw '签名后 APK 校验失败' }

Write-Host '  7/7 静态校验'
& (Join-Path $buildTools 'apksigner.bat') verify --verbose --print-certs $outApk
if ($LASTEXITCODE -ne 0) { throw 'APK 签名校验失败' }
& $aapt2 dump badging $outApk | Select-String -Pattern "package:|application-label:|launchable-activity:|sdkVersion|targetSdkVersion"

$size = (Get-Item $outApk).Length
Write-Host ''
Write-Host ('  APK 已生成：' + $outApk)
Write-Host ('  大小：' + [math]::Round($size / 1MB, 2) + ' MB (' + $size + ' 字节)')
Write-Host ''
