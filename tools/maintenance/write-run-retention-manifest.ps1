#requires -Version 7.0

<##
.SYNOPSIS
Writes the small retention manifest for one completed run.

.DESCRIPTION
The producer's run-manifest.json remains authoritative for execution details.
This sidecar records retention class, recovery pointer, and the minimum files
needed to replay or audit the run. It is safe to run once after every run and
refuses to overwrite a different retention decision.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RunDirectory,
    [Parameter(Mandatory)][ValidateSet('canonical/retained', 'active revalidation', 'superseded', 'scratch/disposable')][string]$Classification,
    [ValidateSet('PASS', 'PARTIAL', 'BLOCKED', 'Unsupported', 'RuntimeFailure', 'Unrun', 'Unknown')][string]$Status = 'Unknown',
    [string]$ReplacementManifest = '',
    [string]$RecoveryPointer = '',
    [string[]]$RequiredEvidence = @('run-manifest.json'),
    [string]$RequiredEvidenceCsv = '',
    [switch]$AllowExistingEquivalent
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = [IO.Path]::GetFullPath($RunDirectory)
if (-not (Test-Path -LiteralPath $root -PathType Container)) {
    throw "Run directory does not exist: $root"
}
$retentionPath = Join-Path $root 'retention-manifest.json'
$producerPath = Join-Path $root 'run-manifest.json'

if ($Classification -eq 'superseded') {
    if ([string]::IsNullOrWhiteSpace($ReplacementManifest)) { throw 'Superseded evidence requires -ReplacementManifest.' }
    if ([string]::IsNullOrWhiteSpace($RecoveryPointer)) { throw 'Superseded evidence requires -RecoveryPointer.' }
}
if ($Classification -in @('canonical/retained', 'active revalidation') -and [string]::IsNullOrWhiteSpace($RecoveryPointer)) {
    $RecoveryPointer = 'run-manifest.json'
}

$requiredInput = if ($RequiredEvidenceCsv) { $RequiredEvidenceCsv -split ',' } else { $RequiredEvidence }
$required = @($requiredInput | ForEach-Object { $_.Trim() } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Select-Object -Unique)
foreach ($name in $required) {
    if (-not (Test-Path -LiteralPath (Join-Path $root $name) -PathType Leaf)) {
        throw "Required evidence is missing: $name"
    }
}

$producer = $null
if (Test-Path -LiteralPath $producerPath -PathType Leaf) {
    try { $producer = Get-Content -LiteralPath $producerPath -Raw | ConvertFrom-Json } catch { throw "Invalid producer manifest: $producerPath" }
}

$manifest = [ordered]@{
    schema = 'evidence-retention-manifest/v1'
    createdUtc = [DateTime]::UtcNow.ToString('o')
    runDirectory = $root
    producerManifest = if ($producer) { 'run-manifest.json' } else { $null }
    producerSchema = if ($producer -and $producer.PSObject.Properties.Name -contains 'schema') { [string]$producer.schema } else { $null }
    classification = $Classification
    status = $Status
    replacementManifest = if ($ReplacementManifest) { $ReplacementManifest } else { $null }
    recoveryPointer = if ($RecoveryPointer) { $RecoveryPointer } else { $null }
    requiredEvidence = $required
}

if (Test-Path -LiteralPath $retentionPath -PathType Leaf) {
    $existing = Get-Content -LiteralPath $retentionPath -Raw | ConvertFrom-Json
    $existingJson = $existing | ConvertTo-Json -Depth 12 -Compress
    $newJson = $manifest | ConvertTo-Json -Depth 12 -Compress
    if ($existingJson -ne $newJson -and -not $AllowExistingEquivalent) {
        throw "Retention manifest already exists with a different decision: $retentionPath"
    }
    Write-Output "retention-manifest status=EXISTS path=$retentionPath"
    return
}

$manifest | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $retentionPath -Encoding utf8
Write-Output "retention-manifest status=WRITTEN path=$retentionPath classification=$Classification status=$Status"
