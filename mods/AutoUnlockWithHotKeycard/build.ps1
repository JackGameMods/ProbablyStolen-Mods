param(
    [string]$GameDir = $env:PROBABLY_STOLEN_DIR,
    [switch]$Deploy,
    [switch]$Audit
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path

if ([string]::IsNullOrWhiteSpace($GameDir)) {
    $candidates = @(
        "E:\SteamLibrary\steamapps\common\Probably Stolen",
        "C:\Program Files (x86)\Steam\steamapps\common\Probably Stolen",
        "D:\SteamLibrary\steamapps\common\Probably Stolen"
    )
    foreach ($c in $candidates) {
        if (Test-Path (Join-Path $c "Probably Stolen_Data\Managed\Assembly-CSharp.dll")) {
            $GameDir = $c
            break
        }
    }
}

if ([string]::IsNullOrWhiteSpace($GameDir) -or -not (Test-Path $GameDir)) {
    throw "Could not locate 'Probably Stolen' installation. Pass -GameDir <path> or set PROBABLY_STOLEN_DIR."
}

$ManagedDir = Join-Path $GameDir "Probably Stolen_Data\Managed"
$CscPath = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $CscPath)) {
    throw "csc.exe not found at $CscPath"
}

$SrcFile = Join-Path $RepoRoot "src\AutoUnlockWithHotKeycard.cs"
$ModStagingDir = Join-Path $RepoRoot "Mod"
$OutDll = Join-Path $ModStagingDir "AutoUnlockWithHotKeycard.dll"

$Refs = @(
    "mscorlib.dll",
    "netstandard.dll",
    "System.dll",
    "System.Core.dll",
    "Assembly-CSharp.dll",
    "0Harmony.dll",
    "UnityEngine.dll",
    "UnityEngine.CoreModule.dll",
    "UnityEngine.InputLegacyModule.dll",
    "UnityEngine.UIModule.dll",
    "UnityEngine.UI.dll",
    "UnityEngine.JSONSerializeModule.dll",
    "UnityEngine.ImageConversionModule.dll",
    "UnityEngine.AudioModule.dll",
    "UnityEngine.TextRenderingModule.dll",
    "Unity.TextMeshPro.dll"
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

Write-Host "[Build] Compiling AutoUnlockWithHotKeycard.dll ..." -ForegroundColor Cyan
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
    foreach ($p in $scan.Pending) {
        Write-Host ("    [PENDING] {0}" -f $p) -ForegroundColor Red
    }
    foreach ($finding in $scan.Findings) {
        Write-Host ("    [FINDING] {0}" -f $finding) -ForegroundColor Yellow
    }
    foreach ($hf in $scan.HardFlags) {
        Write-Host ("    [HARDFLAG] {0}" -f $hf) -ForegroundColor Red
    }
    if ($scan.Capabilities.Count -gt 0 -or $scan.DeprecatedCapabilities.Count -gt 0 -or $scan.Pending.Count -gt 0 -or $scan.Findings.Count -gt 0 -or $scan.HardFlags.Count -gt 0) {
        throw "ModScanner security audit failed! Mod must remain 100% zero-capability (caps=none, 0 pending, 0 findings)."
    }
}

if ($Deploy) {
    $TargetModDir = Join-Path $GameDir "Mods\AutoUnlockWithHotKeycard"
    $TargetLocDir = Join-Path $TargetModDir "Localization"
    New-Item -ItemType Directory -Force -Path $TargetLocDir | Out-Null
    $TargetManifestPath = Join-Path $TargetModDir "manifest.xml"
    [xml]$devManifest = [System.IO.File]::ReadAllText((Join-Path $ModStagingDir "manifest.xml"), [System.Text.Encoding]::UTF8)
    $cleanName = $devManifest.Manifest.Name.Trim()
    if (-not $cleanName.StartsWith("[DEV] ")) {
        $devManifest.Manifest.Name = "[DEV] " + $cleanName
    }
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    $sw = New-Object System.IO.StreamWriter($TargetManifestPath, $false, $utf8NoBom)
    try { $devManifest.Save($sw) } finally { $sw.Dispose() }
    Copy-Item -Force $OutDll (Join-Path $TargetModDir "AutoUnlockWithHotKeycard.dll")
    $PreviewPng = Join-Path $ModStagingDir "preview.png"
    if (Test-Path $PreviewPng) {
        Copy-Item -Force $PreviewPng (Join-Path $TargetModDir "preview.png")
    }
    Copy-Item -Force (Join-Path $ModStagingDir "Localization\*.csv") $TargetLocDir
    Write-Host "[Deploy] Deployed cleanly to $TargetModDir" -ForegroundColor Green
}
