#requires -Version 7.0

<##
.SYNOPSIS
Reviews or writes retention sidecars for existing producer run manifests.

.DESCRIPTION
Backfill is separate from acceptance and cleanup. The default is a dry-run.
Use -Apply only after reviewing the printed run list. Existing sidecars are
never overwritten.
#>

[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'Medium')]
param(
    [string]$RunRoot = '.build/runs',
    [switch]$Apply,
    [ValidateRange(1, 100000)][int]$MaxCount = 10000
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$root = if ([IO.Path]::IsPathRooted($RunRoot)) { [IO.Path]::GetFullPath($RunRoot) } else { [IO.Path]::GetFullPath((Join-Path $repoRoot $RunRoot)) }
if (-not (Test-Path -LiteralPath $root -PathType Container)) { throw "Run root is missing: $root" }

function Get-Status {
    param($Manifest)
    $status = if ($Manifest.PSObject.Properties.Name -contains 'status') { [string]$Manifest.status } else { '' }
    $terminal = if ($Manifest.PSObject.Properties.Name -contains 'terminal') { [string]$Manifest.terminal } else { '' }
    $stop = if ($Manifest.PSObject.Properties.Name -contains 'stop') { [string]$Manifest.stop } else { '' }
    if ($status -eq 'succeeded' -or $terminal -in @('RunVictory', 'Death')) { return 'PASS' }
    if ($status -eq 'blocked' -or $stop -eq 'EnvironmentBlocked') { return 'BLOCKED' }
    if ($stop -eq 'Unsupported') { return 'Unsupported' }
    if ($stop -in @('RuntimeFailure', 'EngineError', 'DifferentialMismatch', 'InvalidAction', 'ProcessCrashed')) { return 'RuntimeFailure' }
    if ($stop -eq 'BudgetExceeded') { return 'PARTIAL' }
    return 'Unrun'
}

$rows = [Collections.Generic.List[object]]::new()
foreach ($producerFile in Get-ChildItem -LiteralPath $root -Recurse -Filter run-manifest.json -File -Force -ErrorAction SilentlyContinue) {
    $retentionPath = Join-Path $producerFile.DirectoryName 'retention-manifest.json'
    if (Test-Path -LiteralPath $retentionPath -PathType Leaf) { continue }
    $manifest = try { Get-Content -LiteralPath $producerFile.FullName -Raw | ConvertFrom-Json } catch { continue }
    $required = [Collections.Generic.List[string]]::new()
    foreach ($name in @('run-manifest.json', 'canonical-input.json', 'input-summary.json', 'process.json', 'result.json', 'worker.log')) {
        if (Test-Path -LiteralPath (Join-Path $producerFile.DirectoryName $name) -PathType Leaf) { [void]$required.Add($name) }
    }
    [void]$rows.Add([pscustomobject]@{
        runDirectory = $producerFile.DirectoryName
        status = Get-Status $manifest
        requiredEvidence = ($required -join ',')
    })
}

if ($rows.Count -gt $MaxCount -and -not $Apply) {
    throw "Backfill found $($rows.Count) runs, above MaxCount=$MaxCount. Review a smaller root or raise the limit."
}
Write-Output "retention-backfill mode=$(if($Apply){'APPLY'}else{'DRY-RUN'}) candidates=$($rows.Count)"
foreach ($row in $rows | Sort-Object runDirectory) { Write-Output ("candidate path={0} status={1} required={2}" -f $row.runDirectory, $row.status, $row.requiredEvidence) }

if (-not $Apply) { return }
if ($rows.Count -gt $MaxCount) { throw "Backfill candidate count exceeds MaxCount=$MaxCount." }
foreach ($row in $rows) {
    if (-not $PSCmdlet.ShouldProcess($row.runDirectory, 'Write retention-manifest.json')) { throw "Confirmation declined: $($row.runDirectory)" }
    $producerPath = Join-Path $row.runDirectory 'run-manifest.json'
    $producer = Get-Content -LiteralPath $producerPath -Raw | ConvertFrom-Json
    $manifest = [ordered]@{
        schema = 'evidence-retention-manifest/v1'
        createdUtc = [DateTime]::UtcNow.ToString('o')
        runDirectory = [IO.Path]::GetFullPath($row.runDirectory)
        producerManifest = 'run-manifest.json'
        producerSchema = if ($producer.PSObject.Properties.Name -contains 'schema') { [string]$producer.schema } else { $null }
        classification = 'canonical/retained'
        status = $row.status
        replacementManifest = $null
        recoveryPointer = 'run-manifest.json'
        requiredEvidence = @($row.requiredEvidence -split ',' | Where-Object { $_ })
    }
    $manifest | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $row.runDirectory 'retention-manifest.json') -Encoding utf8
}
Write-Output "retention-backfill status=SUCCEEDED written=$($rows.Count)"
