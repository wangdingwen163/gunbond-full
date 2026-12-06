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

# ---------- 法务文件随包分发 ----------
# Apache 2.0（LuckiestGuy 字体）要求「分发时附带许可全文」。
# 游戏致谢页已写明「许可全文随游戏附带（LICENSES 目录）」—— 若目录不存在，那句话就是假的。
# 做法：扫描输出根下所有含 GUNBOND.exe 的目录，把 LICENSES/ 与三个法务文档复制进去。
function Copy-Legal {
    $legalFiles = @("EULA.md", "PRIVACY.md", "THIRD_PARTY_LICENSES.md")
    $licDir = Join-Path $Repo "LICENSES"
    # 只处理当前构建产物；_archive_* 是历史版本快照，不改动
    $targets = @(Get-ChildItem $Out -Directory -ErrorAction SilentlyContinue | Where-Object {
        $_.Name -notlike "_archive*" -and (Test-Path (Join-Path $_.FullName "GUNBOND.exe"))
    })
    if ($targets.Count -eq 0) { Write-Host "  [法务] 输出目录下没有含 GUNBOND.exe 的子目录，跳过"; return }
    foreach ($t in $targets) {
        foreach ($f in $legalFiles) {
            $src = Join-Path $Repo $f
            if (Test-Path $src) { Copy-Item $src $t.FullName -Force }
        }
        if (Test-Path $licDir) {
            $dst = Join-Path $t.FullName "LICENSES"
            if (Test-Path $dst) { Remove-Item $dst -Recurse -Force }
            Copy-Item $licDir $dst -Recurse -Force
        }
        $licN = 0
        $dstLic = Join-Path $t.FullName "LICENSES"
        if (Test-Path $dstLic) { $licN = @(Get-ChildItem $dstLic -File).Count }
        Write-Host ("  [法务] {0} → 3 个文档 + LICENSES/{1} 个文件" -f $t.Name, $licN)
    }
}
Copy-Legal

# ---------- 【M1 · 2026-11-23】排除 Burst 调试目录 ----------
# Unity 在某些配置下会生成 GUNBOND_BurstDebugInformation_DoNotShip；
# 它名字就写着 DoNotShip，但打包脚本原来不管它 ⇒ 每次都被打进发布目录。
function Remove-BurstDebug {
    $dirs = @(Get-ChildItem $Out -Directory -Recurse -Depth 2 -ErrorAction SilentlyContinue |
              Where-Object { $_.Name -like "*BurstDebugInformation*" })
    if ($dirs.Count -eq 0) { Write-Host "  [Burst] 无调试目录，跳过"; return }
    foreach ($d in $dirs) {
        $sz = [int]((Get-ChildItem $d.FullName -Recurse -File -ErrorAction SilentlyContinue |
                     Measure-Object Length -Sum).Sum / 1KB)
        Remove-Item $d.FullName -Recurse -Force -ErrorAction SilentlyContinue
        Write-Host ("  [Burst] 已删 " + $d.Name + " (" + $sz + " KB)")
    }
}
Remove-BurstDebug

# ---------- 【S3·2026-11-26】清掉诊断探针产物 ----------
# 教训：v0.2gh11 第一次打包后，我在**发布目录里**跑了一次 GB_UISHOT 探针做烟测，
#   探针把 14 张验收截图写进 <包>\uishop\ —— 差点把调试截图当发行内容发出去。
# 规矩：只要输出目录里出现 uishop / probeshot，一律删；发版前不靠人记得。
function Remove-ProbeOutput {
    # 只扫「本次构建产物」目录（mono-release / il2cpp-release / *-dev）；
    # 绝不动 GUNBOND_Trial_v* 成品包 —— 2026-11-26 因为扫太宽，把玩家在 gh11 里按 F11 的 40 张截图删了。
    $dirs = @(Get-ChildItem $Out -Directory -Recurse -Depth 2 -ErrorAction SilentlyContinue |
              Where-Object { $_.Name -in @("uishop", "probeshot", "shots") -and
                             $_.FullName -match '\\(mono|il2cpp)-(release|dev)\\' })
    if ($dirs.Count -eq 0) { Write-Host "  [探针] 无诊断产物，跳过"; return }
    foreach ($d in $dirs) {
        Remove-Item $d.FullName -Recurse -Force -ErrorAction SilentlyContinue
        Write-Host ("  [探针] 已删 " + $d.FullName.Replace($Out, "<Out>"))
    }
}
Remove-ProbeOutput

Write-Host ("退出码 = {0}   耗时 = {1:N1}s" -f $p.ExitCode, $sw.Elapsed.TotalSeconds)
Write-Host ""
Write-Host "==== [BUILD] 行 ===="
if (Test-Path $Log) {
    Select-String -Path $Log -Pattern "\[BUILD\]" | ForEach-Object { Write-Output ("  " + ($_.Line -replace '^.*\[BUILD\] ', '')) }
    $err = (Select-String -Path $Log -Pattern "error CS\d+").Count
    Write-Output "  compile error CS = $err"
}
if ($p.ExitCode -ne 0) { exit $p.ExitCode }
