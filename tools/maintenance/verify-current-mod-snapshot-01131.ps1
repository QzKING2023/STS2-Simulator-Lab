[CmdletBinding()]
param(
    [string]$WorkshopRoot = 'D:\SteamLibrary\steamapps\workshop\content\2868840',
    [string]$WorkshopAcf = 'D:\SteamLibrary\steamapps\workshop\appworkshop_2868840.acf',
    [string]$PinRoot = '.build\pinned-inputs\sts2-0.113.1'
)

$ErrorActionPreference = 'Stop'
$script = Join-Path $PSScriptRoot 'verify-phase01-01131-freeze.ps1'
& $script `
    -WorkshopRoot $WorkshopRoot `
    -WorkshopAcf $WorkshopAcf `
    -PinRoot $PinRoot `
    -SnapshotRoot 'local-mods\workshop-snapshot-20261116-135113' `
    -SnapshotManifest 'local-mods\workshop-snapshot-20261116-135113.manifest.json'
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
