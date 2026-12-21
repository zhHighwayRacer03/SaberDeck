<#
.SYNOPSIS
    Builds, tests, installs and packages SaberDeck (Beat Saber 1.40.x / 1.42.x mod).

.DESCRIPTION
    Works with Windows PowerShell 5.1 and PowerShell 7. Requires the .NET SDK (6.0 or newer; 8.0 recommended).
    No NuGet packages are downloaded: all references come from your local Beat Saber installation.

.PARAMETER BeatSaberDir
    Beat Saber 1.40.x or 1.42.x folder (contains "Beat Saber.exe"). The build follows its game version. Defaults to $env:BEAT_SABER_DIR.

.PARAMETER Configuration
    Debug or Release (default Release).

.PARAMETER Install
    Copies SaberDeck.dll into <BeatSaberDir>\Plugins. Beat Saber must be closed. An existing SaberDeck.dll
    is backed up to <BeatSaberDir>\UserData\SaberDeck\Backups first. No other files are touched.

.PARAMETER Package
    Creates artifacts\SaberDeck-<version>-bs1.40.0-to-1.40.8.zip or ...-bs1.42.0-to-1.42.3.zip with the correct Plugins\ layout.

.PARAMETER SkipTests
    Skips the unit/mock tests.

.EXAMPLE
    .\Build-SaberDeck.ps1 -BeatSaberDir "C:\Users\me\Desktop\BSManager\BSInstances\1.40.8" -Install
#>
[CmdletBinding()]
param(
    [string]$BeatSaberDir = $env:BEAT_SABER_DIR,
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$Install,
    [switch]$Package,
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0

function Write-Step([string]$Text) { Write-Host "==> $Text" -ForegroundColor Cyan }
function Fail([string]$Text) { Write-Host "ERROR: $Text" -ForegroundColor Red; exit 1 }

$RepoRoot = $PSScriptRoot
$Project = Join-Path $RepoRoot 'src\SaberDeck\SaberDeck.csproj'
$TestProject = Join-Path $RepoRoot 'tests\SaberDeck.Tests\SaberDeck.Tests.csproj'
$TargetGameVersion = '1.40.0-to-1.40.8'   # set from BeatSaberVersion.txt below

# ---------- validation ----------
Write-Step 'Checking prerequisites'
if ([string]::IsNullOrWhiteSpace($BeatSaberDir)) {
    Fail 'BeatSaberDir is not set. Pass -BeatSaberDir "...\BSInstances\1.40.8" or set $env:BEAT_SABER_DIR.'
}
$BeatSaberDir = $BeatSaberDir.TrimEnd('\', '/')
$required = @(
    'Beat Saber.exe',
    'Beat Saber_Data\Managed\Main.dll',
    'Beat Saber_Data\Managed\IPA.Loader.dll',
    'Libs\Newtonsoft.Json.dll',
    'Plugins\BSML.dll',
    'Plugins\SiraUtil.dll'
)
foreach ($rel in $required) {
    $p = Join-Path $BeatSaberDir $rel
    if (-not (Test-Path -LiteralPath $p)) { Fail "Missing '$p'. Is BeatSaberDir correct and are BSIPA, BSML and SiraUtil installed?" }
}
$versionFile = Join-Path $BeatSaberDir 'BeatSaberVersion.txt'
if (Test-Path -LiteralPath $versionFile) {
    $gameVersion = (Get-Content -LiteralPath $versionFile -Raw).Trim()
    if ($gameVersion.StartsWith('1.42.')) { $TargetGameVersion = '1.42.0-to-1.42.3' }
    elseif ($gameVersion.StartsWith('1.40.')) { $TargetGameVersion = '1.40.0-to-1.40.8' }
    else { Write-Warning "Game version is '$gameVersion'. SaberDeck supports 1.40.x and 1.42.x; other versions are untested." }
    Write-Host "    Beat Saber $gameVersion (package: bs$TargetGameVersion)"
}

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) { Fail '.NET SDK not found. Install it with:  winget install Microsoft.DotNet.SDK.8' }
$sdks = & dotnet --list-sdks
if (-not $sdks) { Fail 'dotnet is installed but no SDK was found. Install it with:  winget install Microsoft.DotNet.SDK.8' }
Write-Host "    .NET SDK: $((($sdks | Select-Object -Last 1) -split ' ')[0])"

# ---------- version consistency ----------
$props = Get-Content -LiteralPath (Join-Path $RepoRoot 'Directory.Build.props') -Raw
if ($props -notmatch '<SaberDeckVersion>([^<]+)</SaberDeckVersion>') { Fail 'SaberDeckVersion not found in Directory.Build.props' }
$Version = $Matches[1]
$manifest = Get-Content -LiteralPath (Join-Path $RepoRoot 'src\SaberDeck\manifest.json') -Raw | ConvertFrom-Json
if ($manifest.version -ne $Version) { Fail "Version mismatch: Directory.Build.props=$Version, manifest.json=$($manifest.version)" }
Write-Host "    SaberDeck $Version"

# ---------- build ----------
Write-Step "Building SaberDeck ($Configuration)"
& dotnet build $Project -c $Configuration "-p:BeatSaberDir=$BeatSaberDir" --nologo
if ($LASTEXITCODE -ne 0) { Fail 'Build failed (see errors above).' }
$Dll = Join-Path $RepoRoot "src\SaberDeck\bin\$Configuration\SaberDeck.dll"
if (-not (Test-Path -LiteralPath $Dll)) { Fail "Build output not found: $Dll" }
Write-Host "    Output: $Dll"

# ---------- tests ----------
if (-not $SkipTests) {
    Write-Step 'Running unit and mock-OBS tests (simulated, not real OBS)'
    & dotnet run --project $TestProject -c $Configuration "-p:BeatSaberDir=$BeatSaberDir" --nologo
    if ($LASTEXITCODE -ne 0) { Fail 'Tests failed.' }
}

# ---------- install ----------
if ($Install) {
    Write-Step 'Installing into Beat Saber'
    $running = Get-Process -Name 'Beat Saber' -ErrorAction SilentlyContinue
    if ($running) { Fail 'Beat Saber is running. Close the game and run the command again.' }
    $pluginsDir = Join-Path $BeatSaberDir 'Plugins'
    $target = Join-Path $pluginsDir 'SaberDeck.dll'
    if (Test-Path -LiteralPath $target) {
        $backupDir = Join-Path $BeatSaberDir 'UserData\SaberDeck\Backups'
        New-Item -ItemType Directory -Force -Path $backupDir | Out-Null
        $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
        $backup = Join-Path $backupDir "SaberDeck.dll.$stamp.bak"
        Copy-Item -LiteralPath $target -Destination $backup -Force
        Write-Host "    Backup of previous SaberDeck.dll: $backup"
    }
    Copy-Item -LiteralPath $Dll -Destination $target -Force
    Write-Host "    Installed: $target"
}

# ---------- package ----------
if ($Package) {
    Write-Step 'Creating release ZIP'
    $artifacts = Join-Path $RepoRoot 'artifacts'
    $staging = Join-Path $artifacts 'staging'
    if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
    New-Item -ItemType Directory -Force -Path (Join-Path $staging 'Plugins') | Out-Null
    Copy-Item -LiteralPath $Dll -Destination (Join-Path $staging 'Plugins\SaberDeck.dll')
    Copy-Item -LiteralPath (Join-Path $RepoRoot 'LICENSE') -Destination (Join-Path $staging 'SaberDeck-LICENSE.txt')
    $zip = Join-Path $artifacts "SaberDeck-$Version-bs$TargetGameVersion.zip"
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
    Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $zip
    Remove-Item -LiteralPath $staging -Recurse -Force
    Write-Host "    Package: $zip"
}

Write-Host ''
Write-Host "Done. SaberDeck $Version" -ForegroundColor Green
