[CmdletBinding()]
param(
    [string]$GameRoot = 'D:\SteamLibrary\steamapps\common\Slay the Spire 2',
    [string]$WorkshopRoot = 'D:\SteamLibrary\steamapps\workshop\content\2868840',
    [string]$WorkshopAcf = 'D:\SteamLibrary\steamapps\workshop\appworkshop_2868840.acf',
    [string]$PinRoot = '.build\pinned-inputs\sts2-0.113.1',
    [string]$SnapshotRoot = 'local-mods\workshop-snapshot-20261116-082333',
    [string]$SnapshotManifest = 'local-mods\workshop-snapshot-20261116-082333.manifest.json'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Get-Sha256([string]$Path) {
    (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Get-Rows([string]$Root) {
    $fullRoot = (Resolve-Path -LiteralPath $Root).Path
    @(
        Get-ChildItem -LiteralPath $fullRoot -Recurse -File -Force |
            ForEach-Object {
                [pscustomobject]@{
                    relativePath = [IO.Path]::GetRelativePath($fullRoot, $_.FullName).Replace('\', '/')
                    length = [int64]$_.Length
                    sha256 = Get-Sha256 $_.FullName
                }
            } |
            Sort-Object relativePath
    )
}

function Assert-Equal([object]$Expected, [object]$Actual, [string]$Message) {
    if ($Expected -ne $Actual) {
        throw "$Message (expected '$Expected', actual '$Actual')"
    }
}

$lockPath = Join-Path $PinRoot 'input-lock.json'
if (-not (Test-Path -LiteralPath $lockPath -PathType Leaf)) { throw "Missing game input lock: $lockPath" }
$lock = Get-Content -Raw -LiteralPath $lockPath | ConvertFrom-Json
Assert-Equal '0.113.1' $lock.gameVersion 'game version drifted'
Assert-Equal 'd09d48e5' $lock.gameCommit 'game commit drifted'
if (@($lock.files).Count -ne 21) { throw "game input lock must contain 21 files" }
$releasePath = Join-Path $GameRoot 'release_info.json'
if (-not (Test-Path -LiteralPath $releasePath -PathType Leaf)) { throw "Missing game release info: $releasePath" }
$release = Get-Content -Raw -LiteralPath $releasePath | ConvertFrom-Json
Assert-Equal 'v0.113.1' $release.version 'live game version drifted'
Assert-Equal $lock.gameCommit $release.commit 'live game commit differs from the pin'

$lockMismatches = @()
$sourceMismatches = @()
foreach ($row in @($lock.files)) {
    $path = Join-Path $PinRoot ($row.path -replace '/', '\')
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { $lockMismatches += "$($row.path):missing"; continue }
    $item = Get-Item -LiteralPath $path
    $hash = Get-Sha256 $path
    if ($item.Length -ne [int64]$row.length -or $hash -ne [string]$row.sha256) {
        $lockMismatches += "$($row.path):hash-or-length"
    }
    $sourcePath = Join-Path $GameRoot ($row.path -replace '/', '\')
    if (-not (Test-Path -LiteralPath $sourcePath -PathType Leaf)) { $sourceMismatches += "$($row.path):missing"; continue }
    $sourceItem = Get-Item -LiteralPath $sourcePath
    $sourceHash = Get-Sha256 $sourcePath
    if ($sourceItem.Length -ne [int64]$row.length -or $sourceHash -ne [string]$row.sha256) {
        $sourceMismatches += "$($row.path):hash-or-length"
    }
}
if ($lockMismatches.Count) { throw "game input lock verification failed: $($lockMismatches -join ', ')" }
if ($sourceMismatches.Count) { throw "live game does not match the pinned input lock: $($sourceMismatches -join ', ')" }

if (-not (Test-Path -LiteralPath $WorkshopAcf -PathType Leaf)) { throw "Missing Workshop state: $WorkshopAcf" }
$acf = Get-Content -Raw -LiteralPath $WorkshopAcf
foreach ($key in 'NeedsUpdate', 'NeedsDownload') {
    if ($acf -notmatch ('"' + $key + '"\s+"0"')) { throw "Workshop state is not stable: $key" }
}
if ($acf -notmatch '"LastBuildID"\s+"26660232"') { throw 'Workshop build ID drifted' }

if (-not (Test-Path -LiteralPath $WorkshopRoot -PathType Container)) { throw "Missing live Workshop root: $WorkshopRoot" }
if (-not (Test-Path -LiteralPath $SnapshotRoot -PathType Container)) { throw "Missing frozen snapshot: $SnapshotRoot" }
if (-not (Test-Path -LiteralPath $SnapshotManifest -PathType Leaf)) { throw "Missing snapshot manifest: $SnapshotManifest" }
$sourceRows = Get-Rows $WorkshopRoot
$snapshotRows = Get-Rows $SnapshotRoot
$sourceJson = $sourceRows | ConvertTo-Json -Compress
$snapshotJson = $snapshotRows | ConvertTo-Json -Compress
Assert-Equal $sourceRows.Count $snapshotRows.Count 'snapshot row count drifted'
if ($sourceJson -ne $snapshotJson) { throw 'live Workshop and frozen snapshot inventories differ' }
$manifest = Get-Content -Raw -LiteralPath $SnapshotManifest | ConvertFrom-Json
$expectedSnapshotId = Split-Path -Leaf (Resolve-Path -LiteralPath $SnapshotRoot)
Assert-Equal $expectedSnapshotId $manifest.SnapshotDirectory 'snapshot ID drifted'
Assert-Equal $snapshotRows.Count $manifest.FileCount 'manifest file count drifted'
Assert-Equal (($snapshotRows | Measure-Object -Property length -Sum).Sum) $manifest.TotalBytes 'manifest byte count drifted'
if ([string]::IsNullOrWhiteSpace([string]$manifest.SnapshotContentSha256)) { throw 'manifest content digest is missing' }

$exactVariant = if ($manifest.PSObject.Properties['ExactVariantStatus']) { $manifest.ExactVariantStatus } else { [ordered]@{ status = 'UNSUPPORTED'; code = 'SNAPSHOT-VARIANT-UNSUPPORTED'; reason = 'no exact 0.113.1 compatibility directory in the frozen packages' } }
$result = [ordered]@{
    game = [ordered]@{ version = $lock.gameVersion; commit = $lock.gameCommit; files = @($lock.files).Count; pinRoot = $PinRoot }
    workshop = [ordered]@{ needsUpdate = 0; needsDownload = 0; lastBuildId = 26660232; sourceRows = $sourceRows.Count }
    snapshot = [ordered]@{ id = $manifest.SnapshotDirectory; rows = $snapshotRows.Count; bytes = (($snapshotRows | Measure-Object -Property length -Sum).Sum); contentSha256 = $manifest.SnapshotContentSha256; manifestSha256 = Get-Sha256 $SnapshotManifest }
    exactVariant = $exactVariant
}
$result | ConvertTo-Json -Depth 6
