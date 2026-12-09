param(
    [string]$SteamUser = "",
    [string]$PublishedFileId = "",
    [ValidateSet("Public", "FriendsOnly", "Private", "Unlisted")]
    [string]$Visibility = "Public",
    [string]$ChangeNote = "v0.9.0 - All-in-One Water System",
    [switch]$UpdateDescription,
    [switch]$PackageOnly
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$BuildScript = Join-Path $RepoRoot "build.ps1"
$ModDir = Join-Path $RepoRoot "Mod"
$ManifestPath = Join-Path $ModDir "manifest.xml"
$PreviewPath = Join-Path $ModDir "preview.png"
$WorkshopIdFile = Join-Path $RepoRoot "workshop_id.txt"
$ToolsDir = Join-Path $RepoRoot ".tools"
$SteamCmdDir = Join-Path (Split-Path -Parent (Split-Path -Parent $RepoRoot)) ".tools\steamcmd"
$SteamCmdExe = Join-Path $SteamCmdDir "steamcmd.exe"
$DistDir = Join-Path $RepoRoot "dist"

# 1. Compile & run Probably Stolen's ModScanner zero-reflection audit
& $BuildScript -Audit

# 2. Verify Mod folder contains zero stray binaries / backups
$stray = Get-ChildItem -Path $ModDir -Recurse -File | Where-Object {
    $_.Extension -notin @(".xml", ".csv", ".png") -and $_.Name -ne "CounterRiskAutoCallGuard.dll"
}
if ($stray) {
    throw "Blocked: stray files detected inside Mod/ ($($stray.FullName -join ', ')). Remove them before publishing."
}

$manifestXml = [xml]([System.IO.File]::ReadAllText($ManifestPath, [System.Text.Encoding]::UTF8))
$modVersion = $manifestXml.Manifest.ModVersion.Trim()
$modTitle = $manifestXml.Manifest.Name.Trim()
$modSummary = $manifestXml.Manifest.Description.Trim()

# 3. Build clean GitHub Release ZIP archive (dist/CounterRiskAutoCallGuard-v<ver>.zip)
New-Item -ItemType Directory -Force -Path $DistDir | Out-Null
$zipStageRoot = Join-Path $ToolsDir "release_stage"
$zipModFolder = Join-Path $zipStageRoot "CounterRiskAutoCallGuard"
if (Test-Path $zipStageRoot) { Remove-Item -Recurse -Force $zipStageRoot }
New-Item -ItemType Directory -Force -Path (Join-Path $zipModFolder "Localization") | Out-Null

Copy-Item -LiteralPath $ManifestPath -Destination (Join-Path $zipModFolder "manifest.xml") -Force
Copy-Item -LiteralPath (Join-Path $ModDir "CounterRiskAutoCallGuard.dll") -Destination (Join-Path $zipModFolder "CounterRiskAutoCallGuard.dll") -Force
if (Test-Path $PreviewPath) {
    Copy-Item -LiteralPath $PreviewPath -Destination (Join-Path $zipModFolder "preview.png") -Force
}
Copy-Item -Path (Join-Path $ModDir "Localization\*.csv") -Destination (Join-Path $zipModFolder "Localization\") -Force

$zipPath = Join-Path $DistDir ("CounterRiskAutoCallGuard-v{0}.zip" -f $modVersion)
if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
Compress-Archive -Path $zipModFolder -DestinationPath $zipPath -Force
Write-Host "[Package] Created GitHub Release archive -> $zipPath" -ForegroundColor Green

if ($PackageOnly) {
    Write-Host "[Done] PackageOnly complete. Pass -SteamUser <YourSteamAccount> to upload to Steam Workshop." -ForegroundColor Cyan
    exit 0
}

if ([string]::IsNullOrWhiteSpace($SteamUser)) {
    throw "Please pass -SteamUser <YourSteamAccountName> to upload to Steam Workshop (or -PackageOnly to only build the release ZIP)."
}

# 4. Resolve PublishedFileId (0 = create new Workshop item; existing ID = update in-place)
if ([string]::IsNullOrWhiteSpace($PublishedFileId) -and (Test-Path $WorkshopIdFile)) {
    $savedId = (Get-Content -LiteralPath $WorkshopIdFile -Raw).Trim()
    if ($savedId -match '^\d+$' -and $savedId -ne "0") {
        $PublishedFileId = $savedId
    }
}
$isFirstUpload = [string]::IsNullOrWhiteSpace($PublishedFileId) -or $PublishedFileId -eq "0"
if ($isFirstUpload) { $PublishedFileId = "0" }

$visCode = switch ($Visibility) {
    "Public"      { "0" }
    "FriendsOnly" { "1" }
    "Private"     { "2" }
    "Unlisted"    { "3" }
}

# 5. Ensure official Valve SteamCMD is present in .tools/steamcmd/
if (-not (Test-Path $SteamCmdExe)) {
    Write-Host "[SteamCMD] Downloading official Valve SteamCMD into $SteamCmdDir ..." -ForegroundColor Cyan
    New-Item -ItemType Directory -Force -Path $SteamCmdDir | Out-Null
    $steamZip = Join-Path $ToolsDir "steamcmd.zip"
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -Uri "https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip" -OutFile $steamZip -UseBasicParsing
    Expand-Archive -LiteralPath $steamZip -DestinationPath $SteamCmdDir -Force
    Remove-Item -LiteralPath $steamZip -Force
}

# 6. Generate VDF (include BBCode description on first upload or when -UpdateDescription is passed)
$vdfPath = Join-Path $ToolsDir "workshop_upload.vdf"
$bbcodePath = Join-Path $RepoRoot "docs\STEAM_WORKSHOP_BBCODE.txt"
$workshopDesc = if (Test-Path $bbcodePath) { [System.IO.File]::ReadAllText($bbcodePath, [System.Text.Encoding]::UTF8).Trim() } else { $modSummary }
$escapedContent = $zipModFolder.Replace('\', '\\')
$escapedPreview = (Join-Path $zipModFolder "preview.png").Replace('\', '\\')
$escapedNote = $ChangeNote.Replace('"', '\"')
$escapedTitle = $modTitle.Replace('"', '\"')
$escapedDesc = $workshopDesc.Replace('\', '\\').Replace('"', '\"')

$vdfLines = @(
    '"workshopitem"',
    '{',
    '    "appid"            "4348910"',
    ('    "publishedfileid"  "{0}"' -f $PublishedFileId),
    ('    "contentfolder"    "{0}"' -f $escapedContent),
    ('    "previewfile"      "{0}"' -f $escapedPreview),
    ('    "visibility"       "{0}"' -f $visCode),
    ('    "changenote"       "{0}"' -f $escapedNote)
)
if ($isFirstUpload -or $UpdateDescription) {
    $vdfLines += ('    "title"            "{0}"' -f $escapedTitle)
    $vdfLines += ('    "description"      "{0}"' -f $escapedDesc)
}
$vdfLines += '}'
[System.IO.File]::WriteAllLines($vdfPath, $vdfLines, (New-Object System.Text.UTF8Encoding($false)))

Write-Host "[Workshop] Launching SteamCMD for AppID 4348910 (PublishedFileId=$PublishedFileId, Visibility=$Visibility) ..." -ForegroundColor Cyan
Write-Host "[Workshop] Enter your Steam password and Steam Guard code if prompted." -ForegroundColor Yellow

& $SteamCmdExe +login $SteamUser +workshop_build_item "$vdfPath" +quit
if ($LASTEXITCODE -ne 0) {
    Write-Warning "SteamCMD exited with code $LASTEXITCODE. Check output above."
}

# 7. Extract newly assigned PublishedFileId from VDF and persist to workshop_id.txt
$afterVdf = [System.IO.File]::ReadAllText($vdfPath, [System.Text.Encoding]::UTF8)
$m = [regex]::Match($afterVdf, '"publishedfileid"\s+"(\d+)"')
if ($m.Success -and $m.Groups[1].Value -ne "0") {
    $finalId = $m.Groups[1].Value
    [System.IO.File]::WriteAllText($WorkshopIdFile, $finalId + "`r`n", (New-Object System.Text.UTF8Encoding($false)))
    Write-Host ""
    Write-Host "[Success] Steam Workshop Item ID : $finalId (saved to workshop_id.txt)" -ForegroundColor Green
    Write-Host "[Success] Workshop Page URL      : https://steamcommunity.com/sharedfiles/filedetails/?id=$finalId" -ForegroundColor Green
    Write-Host "[Tip] Paste docs\STEAM_WORKSHOP_BBCODE.txt into your Workshop page description and upload docs\images\*.png as screenshots!" -ForegroundColor Cyan
}
