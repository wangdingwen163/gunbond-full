# GUNBOND 一键打包（Windows x64）
#
# 用法：
#   powershell -ExecutionPolicy Bypass -File 打包.ps1            # IL2CPP Release（推荐）
#   powershell -ExecutionPolicy Bypass -File 打包.ps1 -Mono      # Mono（快，本机没装 IL2CPP 模块时用）
#   powershell -ExecutionPolicy Bypass -File 打包.ps1 -Dev       # Development Build
#   powershell -ExecutionPolicy Bypass -File 打包.ps1 -Out "D:/Builds"

param(
    [switch]$Mono,
    [switch]$Dev,
    [string]$Out = "E:/GUNBOND_Builds"
)

$ErrorActionPreference = "Stop"

$Unity    = "D:\Unity\2022.3.62f3c1\Editor\Unity.exe"
$Repo     = "E:\openclaw\workspace\study-agent\留学就业参考\源代码\shoot"
$LogDir   = Join-Path $Repo "Logs"
$Stamp    = Get-Date -Format "yyyyMMdd_HHmmss"
$Log      = Join-Path $LogDir "build_$Stamp.log"

if (-not (Test-Path $Unity)) { throw "找不到 Unity: $Unity" }
if (-not (Test-Path $Repo))  { throw "找不到工程: $Repo" }
New-Item -ItemType Directory -Force -Path $LogDir | Out-Null

$unityArgs = @(
    "-batchmode", "-nographics", "-quit",
    "-projectPath", $Repo,
    "-logFile", $Log,
    "-executeMethod", "BuildScript.BuildWindows",
    "-out", $Out
)
if ($Mono) { $unityArgs += "-mono" }
if ($Dev)  { $unityArgs += "-dev" }

Write-Host "Unity   : $Unity"
Write-Host "工程    : $Repo"
Write-Host "输出    : $Out"
Write-Host "日志    : $Log"
Write-Host "参数    : $($unityArgs -join ' ')"
Write-Host ""

$sw = [System.Diagnostics.Stopwatch]::StartNew()
$p  = Start-Process -FilePath $Unity -ArgumentList $unityArgs -PassThru -NoNewWindow
$p.WaitForExit()
$sw.Stop()

Write-Host ("退出码 = {0}   耗时 = {1:N1}s" -f $p.ExitCode, $sw.Elapsed.TotalSeconds)
Write-Host ""
Write-Host "==== [BUILD] 行 ===="
if (Test-Path $Log) {
    Select-String -Path $Log -Pattern "\[BUILD\]" | ForEach-Object { Write-Output ("  " + ($_.Line -replace '^.*\[BUILD\] ', '')) }
    $err = (Select-String -Path $Log -Pattern "error CS\d+").Count
    Write-Output "  compile error CS = $err"
}
if ($p.ExitCode -ne 0) { exit $p.ExitCode }
