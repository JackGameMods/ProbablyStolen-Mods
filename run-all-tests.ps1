param(
    [string]$GameDir = $env:PROBABLY_STOLEN_DIR,
    [string]$Mod = "All",
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$ModsRoot = Join-Path $RepoRoot "mods"

$AllMods = Get-ChildItem -Path $ModsRoot -Directory | Sort-Object Name | ForEach-Object { $_.Name }

$Targets = if ($Mod -eq "All") {
    $AllMods
} else {
    @($AllMods | Where-Object { $_ -ieq $Mod })
}

if ($Targets.Count -eq 0) {
    Write-Host "Unknown mod '$Mod'. Valid values: All, $($AllMods -join ', ')" -ForegroundColor Red
    exit 2
}

$Results = New-Object System.Collections.Generic.List[object]

foreach ($name in $Targets) {
    $scriptPath = Join-Path (Join-Path $ModsRoot $name) "tests\run-tests.ps1"
    Write-Host "`n############################################################" -ForegroundColor Magenta
    Write-Host ("# Running Tests: {0}" -f $name) -ForegroundColor Magenta
    Write-Host "############################################################" -ForegroundColor Magenta

    if (-not (Test-Path $scriptPath)) {
        Write-Host ("  [FAIL] Missing test runner: {0}" -f $scriptPath) -ForegroundColor Red
        $Results.Add([PSCustomObject]@{ Mod = $name; Status = "MISSING"; ExitCode = -1 })
        continue
    }

    $argsList = @()
    if (-not [string]::IsNullOrWhiteSpace($GameDir)) { $argsList += @("-GameDir", $GameDir) }
    if ($SkipBuild) { $argsList += "-SkipBuild" }

    & powershell -ExecutionPolicy Bypass -File $scriptPath @argsList
    $code = $LASTEXITCODE
    $Results.Add([PSCustomObject]@{
        Mod = $name
        Status = if ($code -eq 0) { "PASS" } else { "FAIL" }
        ExitCode = $code
    })
}

Write-Host "`n============================================================" -ForegroundColor Cyan
Write-Host " MASTER ACCEPTANCE TEST SUMMARY (All Published Mods)" -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan
$failCount = 0
foreach ($r in $Results) {
    if ($r.Status -eq "PASS") {
        Write-Host ("  [PASS] {0}" -f $r.Mod) -ForegroundColor Green
    } else {
        Write-Host ("  [{0}] {1} (exit={2})" -f $r.Status, $r.Mod, $r.ExitCode) -ForegroundColor Red
        $failCount++
    }
}
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host (" Total: {0} | Passed: {1} | Failed: {2}" -f $Results.Count, ($Results.Count - $failCount), $failCount) -ForegroundColor $(if ($failCount -eq 0) { "Green" } else { "Red" })
Write-Host "============================================================" -ForegroundColor Cyan

exit $(if ($failCount -eq 0) { 0 } else { 1 })
