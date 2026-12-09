param(
    [string]$GameDir = $env:PROBABLY_STOLEN_DIR,
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$TestsDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RepoRoot = Split-Path -Parent $TestsDir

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
$ModDir = Join-Path $RepoRoot "Mod"
$ModDll = Join-Path $ModDir "AllInOneWaterSystem.dll"
$TestDataPath = Join-Path $TestsDir "test-data.json"
$CscPath = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

$StepFailures = New-Object System.Collections.Generic.List[string]

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " AllInOneWaterSystem Acceptance Test Suite" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

# -----------------------------------------------------------------
# Phase 1: Build + 5-item ModScanner Security Gate
# -----------------------------------------------------------------
if (-not $SkipBuild) {
    Write-Host "`n[Phase 1] Building DLL & running ModScanner security audit..." -ForegroundColor Cyan
    & (Join-Path $RepoRoot "build.ps1") -GameDir $GameDir -Audit
    if ($LASTEXITCODE -ne 0) {
        $StepFailures.Add("Phase 1: Build or ModScanner audit failed")
    }
} else {
    Write-Host "`n[Phase 1] Skipped build (-SkipBuild)" -ForegroundColor Yellow
}

# -----------------------------------------------------------------
# Phase 2: Mod Folder Hygiene, Manifest Schema & Localization Parity
# -----------------------------------------------------------------
Write-Host "`n[Phase 2] Checking Mod/ hygiene, manifest.xml & Localization parity..." -ForegroundColor Cyan

# 2a. Stray files check (no .bak, .cs, extra .dll)
$stray = Get-ChildItem -Path $ModDir -Recurse -File | Where-Object {
    ($_.Extension -in @(".bak", ".cs", ".pdb", ".exe")) -or
    ($_.Extension -eq ".dll" -and $_.Name -ne "AllInOneWaterSystem.dll")
}
if ($stray.Count -gt 0) {
    $StepFailures.Add("Phase 2a: Stray files in Mod/: " + (($stray | ForEach-Object { $_.FullName }) -join ", "))
    Write-Host "  [FAIL] Stray files detected in Mod/" -ForegroundColor Red
} else {
    Write-Host "  [PASS] Mod/ folder hygiene clean (no .bak/.cs/stray binaries)" -ForegroundColor Green
}

# 2b. Manifest schema check
[xml]$manifest = Get-Content -Path (Join-Path $ModDir "manifest.xml") -Encoding UTF8
$mNode = $manifest.Manifest
if ($null -eq $mNode -or $mNode.ID -ne "jackgamemods.all_in_one_water" -or $mNode.Assemblies.Assembly -ne "AllInOneWaterSystem.dll" -or $null -eq $mNode.Capabilities) {
    $StepFailures.Add("Phase 2b: manifest.xml schema invalid")
    Write-Host "  [FAIL] manifest.xml schema check" -ForegroundColor Red
} else {
    Write-Host ("  [PASS] manifest.xml valid (ID={0}, Version={1})" -f $mNode.ID, $mNode.ModVersion) -ForegroundColor Green
}

# 2c. Localization key parity across en.csv, zh-TW.csv, zh.csv
$testData = Get-Content -Path $TestDataPath -Encoding UTF8 -Raw | ConvertFrom-Json
$requiredKeys = @($testData.requiredLocalizationKeys)

function Read-LocKeys($csvPath) {
    $map = @{}
    foreach ($line in (Get-Content -Path $csvPath -Encoding UTF8)) {
        $trim = $line.Trim()
        if ([string]::IsNullOrEmpty($trim) -or $trim.StartsWith("#")) { continue }
        $idx = $line.IndexOf(',')
        if ($idx -le 0) { continue }
        $k = $line.Substring(0, $idx).Trim()
        $v = $line.Substring($idx + 1)
        $map[$k] = $v
    }
    return $map
}

$locales = @("en.csv", "zh-TW.csv", "zh.csv")
$locMaps = @{}
foreach ($loc in $locales) {
    $p = Join-Path $ModDir ("Localization\" + $loc)
    $locMaps[$loc] = Read-LocKeys $p
    $missing = @($requiredKeys | Where-Object { -not $locMaps[$loc].ContainsKey($_) })
    if ($missing.Count -gt 0) {
        $StepFailures.Add("Phase 2c: $loc missing keys: " + ($missing -join ", "))
        Write-Host ("  [FAIL] {0} missing {1} required keys" -f $loc, $missing.Count) -ForegroundColor Red
    } else {
        Write-Host ("  [PASS] {0} contains all {1} required keys (total={2})" -f $loc, $requiredKeys.Count, $locMaps[$loc].Count) -ForegroundColor Green
    }
}

# Verify cross-locale exact key parity
$enKeys = @($locMaps["en.csv"].Keys | Sort-Object)
foreach ($loc in @("zh-TW.csv", "zh.csv")) {
    $otherKeys = @($locMaps[$loc].Keys | Sort-Object)
    $diff = Compare-Object $enKeys $otherKeys
    if ($diff) {
        $StepFailures.Add("Phase 2c: Key mismatch between en.csv and $loc")
        Write-Host ("  [FAIL] Key parity mismatch: en.csv vs {0}" -f $loc) -ForegroundColor Red
    } else {
        Write-Host ("  [PASS] Exact 100% key parity: en.csv == {0}" -f $loc) -ForegroundColor Green
    }
}

# Verify CSV trailing space quoting rule on en.csv tooltip_jug_budget
$enBudgetVal = $locMaps["en.csv"]["tooltip_jug_budget"]
if ($enBudgetVal -match '^".*\s"$') {
    Write-Host "  [PASS] en.csv tooltip_jug_budget preserves trailing space with quotes" -ForegroundColor Green
} else {
    $StepFailures.Add("Phase 2c: en.csv tooltip_jug_budget missing quoted trailing space (got: $enBudgetVal)")
    Write-Host "  [FAIL] en.csv tooltip_jug_budget trailing space quoting" -ForegroundColor Red
}

# -----------------------------------------------------------------
# Phase 3: Compile & Run C# Unit + Edge-Case + IL/Harmony Test Harness
# -----------------------------------------------------------------
Write-Host "`n[Phase 3] Compiling & running C# unit, edge-case & IL regression tests..." -ForegroundColor Cyan

$TempDir = Join-Path ([System.IO.Path]::GetTempPath()) "AllInOneWaterSystemTests"
New-Item -ItemType Directory -Force -Path $TempDir | Out-Null
$TestExe = Join-Path $TempDir "AllInOneWaterTests.exe"
$TestSrc = Join-Path $TestsDir "AllInOneWaterTests.cs"

# Copy referenced runtime DLLs next to TestExe so CLR resolves them cleanly
# (Do NOT copy Unity's netstandard.dll next to the .NET 4.x exe; pass it only to csc.exe)
foreach ($dllName in @("Assembly-CSharp.dll", "DseCecil.dll", "0Harmony.dll", "UnityEngine.CoreModule.dll", "UnityEngine.dll", "UnityEngine.UI.dll", "UnityEngine.UIModule.dll", "UnityEngine.TextRenderingModule.dll", "Unity.TextMeshPro.dll")) {
    $srcDll = Join-Path $ManagedDir $dllName
    if (Test-Path $srcDll) {
        Copy-Item -Force $srcDll (Join-Path $TempDir $dllName)
    }
}
$staleNetstd = Join-Path $TempDir "netstandard.dll"
if (Test-Path $staleNetstd) { Remove-Item -Force $staleNetstd }
Copy-Item -Force $ModDll (Join-Path $TempDir "AllInOneWaterSystem.dll")

$CscArgs = @(
    "/nologo",
    "/target:exe",
    "/out:$TestExe",
    "/reference:$(Join-Path $ManagedDir 'netstandard.dll')",
    "/reference:$(Join-Path $TempDir 'AllInOneWaterSystem.dll')",
    "/reference:$(Join-Path $TempDir 'Assembly-CSharp.dll')",
    "/reference:$(Join-Path $TempDir 'DseCecil.dll')",
    "/reference:$(Join-Path $TempDir '0Harmony.dll')",
    "/reference:$(Join-Path $TempDir 'UnityEngine.CoreModule.dll')",
    "/reference:System.Web.Extensions.dll",
    $TestSrc
)

$compileOut = & $CscPath @CscArgs 2>&1
if ($LASTEXITCODE -ne 0) {
    Write-Host ($compileOut | Out-String) -ForegroundColor Red
    throw "Test harness compilation failed!"
}

& $TestExe (Join-Path $TempDir "AllInOneWaterSystem.dll") (Join-Path $TempDir "Assembly-CSharp.dll") $TestDataPath
if ($LASTEXITCODE -ne 0) {
    $StepFailures.Add("Phase 3: C# unit/IL test harness reported failures")
}

Write-Host "`n============================================================" -ForegroundColor Cyan
if ($StepFailures.Count -eq 0) {
    Write-Host " ALL ACCEPTANCE TESTS PASSED!" -ForegroundColor Green
    Write-Host "============================================================" -ForegroundColor Cyan
    exit 0
} else {
    Write-Host " ACCEPTANCE TESTS FAILED:" -ForegroundColor Red
    foreach ($f in $StepFailures) {
        Write-Host ("  - {0}" -f $f) -ForegroundColor Red
    }
    Write-Host "============================================================" -ForegroundColor Cyan
    exit 1
}
