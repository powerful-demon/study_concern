# 红极客栈卸载脚本（由安装程序释放到程序目录）
# 只删除程序文件与快捷方式；%LOCALAPPDATA%\HongJiInn\hongji.db 里的学习数据保留。
# 程序目录不能在脚本运行期间直接删除（会连带删除正在执行的 uninstall.cmd），
# 所以写一个临时清理脚本、延迟 2 秒后再删目录。
$ErrorActionPreference = 'SilentlyContinue'

$dir = $PSScriptRoot
Get-Process HongJiInn.Desktop -ErrorAction SilentlyContinue | Stop-Process -Force

$startFolder = Join-Path ([Environment]::GetFolderPath('Programs')) '红极客栈'
$links = @(
    (Join-Path $startFolder '红极客栈.lnk'),
    (Join-Path $startFolder '卸载红极客栈.lnk')
)
foreach ($link in $links) {
    if (Test-Path $link) { Remove-Item $link -Force }
}
if (Test-Path $startFolder) { Remove-Item $startFolder -Force }

$desktop = [Environment]::GetFolderPath('DesktopDirectory')
if ($desktop) {
    $desktopLink = Join-Path $desktop '红极客栈.lnk'
    if (Test-Path $desktopLink) { Remove-Item $desktopLink -Force }
}

$cleanup = Join-Path $env:TEMP ('hongji-cleanup-' + [Guid]::NewGuid().ToString('N') + '.cmd')
$lines = @(
    '@echo off',
    'ping -n 3 127.0.0.1 >nul',
    ('rmdir /s /q "' + $dir + '"')
)
Set-Content -Path $cleanup -Value $lines -Encoding ASCII
& cmd.exe /c ('start "" /b cmd /c "' + $cleanup + '"')

Write-Host '红极客栈已卸载。学习数据仍保留在 %LOCALAPPDATA%\HongJiInn\hongji.db。'
Start-Sleep -Milliseconds 300
exit 0
