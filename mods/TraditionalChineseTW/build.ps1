param(
    [switch]$Deploy,
    [switch]$Audit,
    [string]$GameDir = "E:\SteamLibrary\steamapps\common\Probably Stolen"
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$SrcFile = Join-Path $RepoRoot "src\TraditionalChineseTW.cs"
$ModStagingDir = Join-Path $RepoRoot "Mod"
$OutDll = Join-Path $ModStagingDir "TraditionalChineseTW.dll"
$ManagedDir = Join-Path $GameDir "Probably Stolen_Data\Managed"

$CscPath = @(
    "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
    "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $CscPath) { throw "Cannot find .NET Framework 4 csc.exe" }
if (-not (Test-Path $ManagedDir)) { throw "Cannot find game Managed directory at: $ManagedDir" }

$Refs = @(
    "mscorlib.dll",
    "netstandard.dll",
    "System.dll",
    "System.Core.dll",
    "Assembly-CSharp.dll",
    "0Harmony.dll",
    "UnityEngine.dll",
    "UnityEngine.CoreModule.dll",
    "UnityEngine.TextRenderingModule.dll",
    "UnityEngine.TextCoreFontEngineModule.dll",
    "UnityEngine.UIModule.dll",
    "UnityEngine.UI.dll",
    "Unity.TextMeshPro.dll",
    "Unity.Localization.dll",
    "Unity.ResourceManager.dll"
)

$CscArgs = @(
    "/noconfig",
    "/nostdlib",
    "/target:library",
    "/optimize+",
    "/nologo",
    "/out:$OutDll"
)

foreach ($r in $Refs) {
    $rp = Join-Path $ManagedDir $r
    if (Test-Path $rp) {
        $CscArgs += "/reference:$rp"
    }
}
$CscArgs += $SrcFile

Write-Host "[Build] Compiling TraditionalChineseTW.dll ..." -ForegroundColor Cyan
$output = & $CscPath @CscArgs 2>&1
if ($LASTEXITCODE -ne 0) {
    Write-Host ($output | Out-String) -ForegroundColor Red
    throw "Compilation failed with exit code $LASTEXITCODE"
}
if ($output) {
    Write-Host ($output | Out-String) -ForegroundColor Yellow
}
Write-Host "[Build] Success -> $OutDll" -ForegroundColor Green

if ($Audit) {
    Write-Host "[Audit] Running Probably Stolen ModScanner check ..." -ForegroundColor Cyan
    foreach ($dep in @("DseCecil.dll", "0Harmony.dll", "UnityEngine.CoreModule.dll", "Assembly-CSharp.dll")) {
        $dp = Join-Path $ManagedDir $dep
        if (Test-Path $dp) {
            try { [System.Reflection.Assembly]::LoadFrom($dp) | Out-Null } catch {}
        }
    }
    $dllList = New-Object "System.Collections.Generic.List[string]"
    $dllList.Add($OutDll)
    $allowed = New-Object "System.Collections.Generic.List[string]"
    foreach ($f in (Get-ChildItem $ManagedDir -Filter "*.dll")) {
        $allowed.Add([System.IO.Path]::GetFileNameWithoutExtension($f.Name))
    }
    $scan = [ModScanner]::Scan($dllList, $allowed, $ModStagingDir, $false)
    Write-Host ("  Capabilities           : {0}" -f ($scan.Capabilities -join ", ")) -ForegroundColor Green
    Write-Host ("  DeprecatedCapabilities : {0}" -f ($scan.DeprecatedCapabilities -join ", ")) -ForegroundColor Green
    Write-Host ("  Pending (12/10 Refuse) : {0}" -f $scan.Pending.Count) -ForegroundColor Green
    Write-Host ("  Findings               : {0}" -f $scan.Findings.Count) -ForegroundColor Green
    Write-Host ("  HardFlags              : {0}" -f $scan.HardFlags.Count) -ForegroundColor Green
    foreach ($p in $scan.Pending) { Write-Host ("    [PENDING] {0}" -f $p) -ForegroundColor Red }
    foreach ($finding in $scan.Findings) { Write-Host ("    [FINDING] {0}" -f $finding) -ForegroundColor Yellow }
    foreach ($hf in $scan.HardFlags) { Write-Host ("    [HARDFLAG] {0}" -f $hf) -ForegroundColor Red }
    if ($scan.Capabilities.Count -gt 0 -or $scan.DeprecatedCapabilities.Count -gt 0 -or $scan.Pending.Count -gt 0 -or $scan.Findings.Count -gt 0 -or $scan.HardFlags.Count -gt 0) {
        throw "ModScanner security audit failed! Mod must remain 100% zero-capability (caps=none, 0 pending, 0 findings)."
    }
}

if ($Deploy) {
    $TargetModDir = Join-Path $GameDir "Mods\TraditionalChineseTW"
    New-Item -ItemType Directory -Force -Path (Join-Path $TargetModDir "data") | Out-Null
    $TargetManifestPath = Join-Path $TargetModDir "manifest.xml"
    [xml]$devManifest = [System.IO.File]::ReadAllText((Join-Path $ModStagingDir "manifest.xml"), [System.Text.Encoding]::UTF8)
    $cleanName = $devManifest.Manifest.Name.Trim()
    if (-not $cleanName.StartsWith("[DEV] ")) {
        $devManifest.Manifest.Name = "[DEV] " + $cleanName
    }
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    $sw = New-Object System.IO.StreamWriter($TargetManifestPath, $false, $utf8NoBom)
    try { $devManifest.Save($sw) } finally { $sw.Dispose() }
    Copy-Item -LiteralPath $OutDll -Destination (Join-Path $TargetModDir "TraditionalChineseTW.dll") -Force
    Copy-Item -Path (Join-Path $ModStagingDir "data\*.tsv") -Destination (Join-Path $TargetModDir "data\") -Force
    Write-Host "[Deploy] Deployed to $TargetModDir" -ForegroundColor Green
}
