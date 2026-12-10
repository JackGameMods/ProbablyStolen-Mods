param(
    [string]$GameDir = $env:PROBABLY_STOLEN_DIR,
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$TestsDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$SkillRoot = "e:\SteamLibrary\steamapps\workshop\content\.agents\skills\probably-stolen-modding"
$SourceCs = Join-Path $SkillRoot "src\BuyerDemandGrid.cs"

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
$ModDir = Join-Path $GameDir "Mods\BuyerDemandGrid"
$ModDll = Join-Path $ModDir "BuyerDemandGrid.dll"
$CscPath = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

$StepFailures = New-Object System.Collections.Generic.List[string]

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " BuyerDemandGrid Acceptance & Regression Test Suite" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan

# -----------------------------------------------------------------
# Phase 1: Dry-Run C# 5 Compile + ModScanner caps=none Audit
# -----------------------------------------------------------------
$stageDir = Join-Path $env:TEMP "ps_buyer_demand_grid_test"
New-Item -ItemType Directory -Force -Path $stageDir | Out-Null
$stageDll = Join-Path $stageDir "BuyerDemandGrid.dll"

if (-not $SkipBuild) {
    Write-Host "`n[Phase 1] Compiling BuyerDemandGrid.cs (C# 5) & running ModScanner audit..." -ForegroundColor Cyan
    $refDlls = @(
        "mscorlib.dll", "netstandard.dll", "System.dll", "System.Core.dll",
        "Assembly-CSharp.dll", "0Harmony.dll", "UnityEngine.dll",
        "UnityEngine.CoreModule.dll", "UnityEngine.AudioModule.dll",
        "UnityEngine.InputLegacyModule.dll", "UnityEngine.ImageConversionModule.dll",
        "UnityEngine.JSONSerializeModule.dll", "UnityEngine.TextRenderingModule.dll",
        "UnityEngine.UIModule.dll", "UnityEngine.UI.dll", "Unity.TextMeshPro.dll"
    )
    $refs = @()
    foreach ($d in $refDlls) {
        $full = Join-Path $ManagedDir $d
        if (Test-Path $full) { $refs += "/r:`"$full`"" }
    }
    & $CscPath /noconfig /nologo /target:library /optimize+ /nostdlib $refs /out:"$stageDll" "$SourceCs"
    if ($LASTEXITCODE -ne 0) {
        $StepFailures.Add("Phase 1a: C# 5 compilation failed")
        Write-Host "  [FAIL] Compilation failed" -ForegroundColor Red
    } else {
        Write-Host "  [PASS] C# 5 compile clean" -ForegroundColor Green
        $script:inResolve = $false
        [System.AppDomain]::CurrentDomain.add_AssemblyResolve({
            param($s, $e)
            if ($script:inResolve) { return $null }
            $script:inResolve = $true
            try {
                $name = ($e.Name -split ',')[0] + ".dll"
                $p = Join-Path $ManagedDir $name
                if (Test-Path $p) { return [System.Reflection.Assembly]::LoadFrom($p) }
                return $null
            } finally {
                $script:inResolve = $false
            }
        })
        $a = [System.Reflection.Assembly]::LoadFrom((Join-Path $ManagedDir "Assembly-CSharp.dll"))
        $ms = $a.GetType("ModScanner")
        $res = $ms.GetMethod("Scan").Invoke($null, @([string[]]@($stageDll), $null, $null, $true))
        $capsCount = ($res.Capabilities | Measure-Object).Count
        $depCount = ($res.DeprecatedCapabilities | Measure-Object).Count
        $pendCount = ($res.Pending | Measure-Object).Count
        $findCount = $res.Findings.Count
        if ($capsCount -ne 0 -or $depCount -ne 0 -or $pendCount -ne 0 -or $findCount -ne 0) {
            $StepFailures.Add("Phase 1b: ModScanner flagged caps=$capsCount dep=$depCount pend=$pendCount findings=$findCount")
            Write-Host "  [FAIL] ModScanner audit failed" -ForegroundColor Red
        } else {
            Write-Host "  [PASS] ModScanner audit clean (caps=none, 0 findings)" -ForegroundColor Green
        }
    }
} else {
    $stageDll = $ModDll
    Write-Host "`n[Phase 1] Skipped build (-SkipBuild)" -ForegroundColor Yellow
}

# -----------------------------------------------------------------
# Phase 2: Mod Folder Hygiene, Manifest Schema/UTF-8 & Localization Parity
# -----------------------------------------------------------------
Write-Host "`n[Phase 2] Checking Mod folder hygiene, manifest.xml & Localization parity..." -ForegroundColor Cyan

$stray = Get-ChildItem -Path $ModDir -Recurse -File | Where-Object {
    ($_.Extension -in @(".bak", ".cs", ".pdb", ".exe")) -or
    ($_.Extension -eq ".dll" -and $_.Name -ne "BuyerDemandGrid.dll")
}
if ($stray.Count -gt 0) {
    $StepFailures.Add("Phase 2a: Stray files in $ModDir")
    Write-Host "  [FAIL] Stray files detected" -ForegroundColor Red
} else {
    Write-Host "  [PASS] Mod folder hygiene clean" -ForegroundColor Green
}

$manifestRaw = [System.IO.File]::ReadAllText((Join-Path $ModDir "manifest.xml"), [System.Text.Encoding]::UTF8)
[xml]$manifest = $manifestRaw
$mNode = $manifest.Manifest
if ($null -eq $mNode -or $mNode.ID -ne "jackgamemods.buyer_demand_grid" -or $mNode.Assemblies.Assembly -ne "BuyerDemandGrid.dll" -or $null -eq $mNode.Capabilities) {
    $StepFailures.Add("Phase 2b: manifest.xml schema invalid")
    Write-Host "  [FAIL] manifest.xml schema check" -ForegroundColor Red
} elseif ($manifestRaw.Contains([char]0xFFFD)) {
    $StepFailures.Add("Phase 2b: manifest.xml invalid UTF-8")
    Write-Host "  [FAIL] manifest.xml UTF-8 check" -ForegroundColor Red
} else {
    Write-Host ("  [PASS] manifest.xml valid & clean UTF-8 (ID={0}, Version={1})" -f $mNode.ID, $mNode.ModVersion) -ForegroundColor Green
}

$locales = @("zh-TW.csv", "zh.csv", "en.csv")
$requiredKeys = @(
    "__locale_probe__", "panel_title", "auto_on", "auto_off",
    "btn_auto_stock", "btn_junk_on", "btn_junk_off", "btn_return_all", "btn_next_client",
    "lbl_scale", "btn_apply", "badge_fake", "tip_will_expose", "tip_safe_fake",
    "tip_rep_risk", "lbl_variety_tag"
)
foreach ($loc in $locales) {
    $csvPath = Join-Path (Join-Path $ModDir "Localization") $loc
    if (-not (Test-Path $csvPath)) {
        $StepFailures.Add("Phase 2c: Missing Localization/$loc")
        Write-Host "  [FAIL] Missing Localization/$loc" -ForegroundColor Red
        continue
    }
    $raw = [System.IO.File]::ReadAllText($csvPath, [System.Text.Encoding]::UTF8)
    $keys = @{}
    foreach ($line in ($raw -split "`r?`n")) {
        $t = $line.Trim()
        if ([string]::IsNullOrEmpty($t) -or $t.StartsWith("#")) { continue }
        $idx = $line.IndexOf(',')
        if ($idx -gt 0) {
            $k = $line.Substring(0, $idx).Trim()
            $v = $line.Substring($idx + 1).Trim()
            if (-not [string]::IsNullOrEmpty($v)) { $keys[$k] = $v }
        }
    }
    $missing = @($requiredKeys | Where-Object { -not $keys.ContainsKey($_) })
    if ($missing.Count -gt 0 -or $raw.Contains([char]0xFFFD)) {
        $StepFailures.Add("Phase 2c: Localization/$loc missing keys: $($missing -join ', ')")
        Write-Host "  [FAIL] Localization/$loc missing: $($missing -join ', ')" -ForegroundColor Red
    } else {
        Write-Host ("  [PASS] Localization/{0} ({1} keys)" -f $loc, $keys.Count) -ForegroundColor Green
    }
}

# -----------------------------------------------------------------
# Phase 3: Compiled C# Unit & Regression Tests
# -----------------------------------------------------------------
Write-Host "`n[Phase 3] Compiling & running BuyerDemandGridTests.cs..." -ForegroundColor Cyan
$testExe = Join-Path $stageDir "BuyerDemandGridTests.exe"
$testCs = Join-Path $TestsDir "BuyerDemandGridTests.cs"
& $CscPath /noconfig /nologo /target:exe /r:"mscorlib.dll" /r:"System.dll" /r:"System.Core.dll" /out:"$testExe" "$testCs"
if ($LASTEXITCODE -ne 0) {
    $StepFailures.Add("Phase 3: Test harness compile failed")
    Write-Host "  [FAIL] Test harness compile failed" -ForegroundColor Red
} else {
    & $testExe "$stageDll" "$SourceCs" "$ManagedDir"
    if ($LASTEXITCODE -ne 0) {
        $StepFailures.Add("Phase 3: One or more unit/regression tests failed")
    }
}

Remove-Item -Recurse -Force $stageDir -ErrorAction SilentlyContinue

Write-Host "`n============================================================" -ForegroundColor Cyan
if ($StepFailures.Count -eq 0) {
    Write-Host " ALL BUYERDEMANDGRID REGRESSION TESTS PASSED!" -ForegroundColor Green
    Write-Host "============================================================" -ForegroundColor Cyan
    exit 0
} else {
    Write-Host " FAILED ($($StepFailures.Count) phase issue(s)):" -ForegroundColor Red
    foreach ($f in $StepFailures) { Write-Host "  - $f" -ForegroundColor Red }
    Write-Host "============================================================" -ForegroundColor Cyan
    exit 1
}
