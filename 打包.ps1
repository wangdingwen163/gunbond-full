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

# 打包前先把「上次打开的场景」指针备份起来（跑完还原，见下方 Restore-LastScene）
$SceneFile0 = Join-Path $Repo "Library\LastSceneManagerSetup.txt"
if (Test-Path $SceneFile0) {
    Copy-Item $SceneFile0 "$SceneFile0.gunbondbak" -Force
    Write-Host "[场景指针] 已备份 -> $SceneFile0.gunbondbak"
}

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

# ---------- 保住「上次打开的场景」指针 ----------
# 惨痛教训（2026-10-01）：-batchmode 不打开任何场景，会把
#   Library\LastSceneManagerSetup.txt 写成 `sceneSetups: []`
# 下次开编辑器就得到一个空白 Untitled 场景（按 Play 没反应）。
# 这里：打包前备份 → 打包后还原；如果还原后依然是空的，就从
# EditorBuildSettings 的第一个场景自愈。
function Restore-LastScene {
    $SceneFile = Join-Path $Repo "Library\LastSceneManagerSetup.txt"
    $SceneBak  = "$SceneFile.gunbondbak"
    $ok = $false
    if (Test-Path $SceneBak) {
        Copy-Item $SceneBak $SceneFile -Force
        Remove-Item $SceneBak -Force -ErrorAction SilentlyContinue
        $txt = Get-Content $SceneFile -Raw -ErrorAction SilentlyContinue
        if ($txt -match '(?m)^\s*-\s*path:\s*\S') { $ok = $true }
    }
    if ($ok) { Write-Host "  [场景指针] 已还原（打包前的状态）"; return }

    $ebs = Join-Path $Repo "ProjectSettings\EditorBuildSettings.asset"
    if (-not (Test-Path $ebs)) { Write-Host "  [场景指针] 找不到 EditorBuildSettings，跳过"; return }
    $m = Select-String -Path $ebs -Pattern '^\s*path:\s*(\S.*?)\s*$' | Select-Object -First 1
    if (-not $m) { Write-Host "  [场景指针] EditorBuildSettings 里没有场景，跳过"; return }
    $scenePath = $m.Matches[0].Groups[1].Value
    $meta = (Join-Path $Repo ($scenePath -replace '/', '\')) + ".meta"
    if (-not (Test-Path $meta)) { Write-Host "  [场景指针] 找不到 $meta，跳过"; return }
    $g = Select-String -Path $meta -Pattern '^guid:\s*([0-9a-fA-F]+)' | Select-Object -First 1
    if (-not $g) { Write-Host "  [场景指针] meta 里没有 guid，跳过"; return }
    $guid = $g.Matches[0].Groups[1].Value
    New-Item -ItemType Directory -Force -Path (Split-Path $SceneFile) | Out-Null
    [System.IO.File]::WriteAllText($SceneFile, "sceneSetups:`n- path: $scenePath`n  guid: $guid`n")
    Write-Host "  [场景指针] 已自愈 -> $scenePath"
}
Restore-LastScene

Write-Host ("退出码 = {0}   耗时 = {1:N1}s" -f $p.ExitCode, $sw.Elapsed.TotalSeconds)
Write-Host ""
Write-Host "==== [BUILD] 行 ===="
if (Test-Path $Log) {
    Select-String -Path $Log -Pattern "\[BUILD\]" | ForEach-Object { Write-Output ("  " + ($_.Line -replace '^.*\[BUILD\] ', '')) }
    $err = (Select-String -Path $Log -Pattern "error CS\d+").Count
    Write-Output "  compile error CS = $err"
}
if ($p.ExitCode -ne 0) { exit $p.ExitCode }
