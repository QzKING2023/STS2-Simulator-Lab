#requires -Version 7.0

<##
.SYNOPSIS
Validates retention manifests, M2 report links, and the workspace inventory.
#>

[CmdletBinding()]
param(
    [string]$MatrixPath = '.build/runs/m2-6-fixed-roster-20261113/fixed-roster-matrix.json',
    [string]$AcceptanceReportPath = 'docs/mods/stage-reports/m2-8-acceptance-and-next-route-20261113.md',
    [string]$InventoryPath = '.build/workspace-inventory.json',
    [switch]$RequireRetentionManifests,
    [switch]$StrictEvidenceRoots,
    [switch]$SkipCoreChecks
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))

function Resolve-RepoPath {
    param([Parameter(Mandatory)][string]$Path)
    if ([IO.Path]::IsPathRooted($Path)) { return [IO.Path]::GetFullPath($Path) }
    return [IO.Path]::GetFullPath((Join-Path $repoRoot $Path))
}

function Require-File {
    param([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)][string]$Message)
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw $Message }
}

function Test-ReportLinks {
    param([Parameter(Mandatory)][string]$Path)
    $reportRoot = Split-Path -Parent $Path
    $missing = [Collections.Generic.List[string]]::new()
    foreach ($line in Get-Content -LiteralPath $Path) {
        foreach ($match in [regex]::Matches($line, '\[[^\]]+\]\(([^)#]+)(?:#[^)]+)?\)')) {
            $target = $match.Groups[1].Value
            if ($target -match '^(https?|mailto):') { continue }
            $candidate = [IO.Path]::GetFullPath((Join-Path $reportRoot $target))
            if (-not (Test-Path -LiteralPath $candidate)) { [void]$missing.Add($target) }
        }
    }
    return @($missing)
}

function Read-Json {
    param([Parameter(Mandatory)][string]$Path)
    try { return Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json }
    catch { throw "Invalid JSON: $Path" }
}

$matrixPath = Resolve-RepoPath $MatrixPath
$reportPath = Resolve-RepoPath $AcceptanceReportPath
$inventoryPath = Resolve-RepoPath $InventoryPath
Require-File $matrixPath 'M2-6 matrix is missing.'
Require-File $reportPath 'M2-8 acceptance report is missing.'
Require-File $inventoryPath 'Workspace inventory is missing. Run inventory-workspace.ps1 first.'

$matrix = Read-Json $matrixPath
if ($matrix.schema -ne 'sts2-fixed-roster-dual-gate-matrix/v1') { throw "Unexpected matrix schema: $($matrix.schema)" }
if ($matrix.rows.Count -ne $matrix.target.denominator) { throw 'Matrix denominator does not match row count.' }
if ($matrix.aggregate -notin @('PASS', 'PARTIAL', 'BLOCKED')) { throw "Invalid matrix aggregate: $($matrix.aggregate)" }
$allowed = @('PASS', 'PARTIAL', 'BLOCKED', 'Unsupported', 'RuntimeFailure', 'Unrun')
$missingEvidenceRoots = [Collections.Generic.List[string]]::new()
foreach ($row in $matrix.rows) {
    foreach ($field in @('foundation', 'flow', 'content', 'stability', 'platform', 'aggregate')) {
        if ($row.$field -notin $allowed) { throw "$($row.mod): invalid $field status '$($row.$field)'" }
    }
    Require-File (Resolve-RepoPath $row.evidence_report) "$($row.mod): evidence report is missing."
    if ($row.evidence_root -and -not (Test-Path -LiteralPath (Resolve-RepoPath $row.evidence_root) -PathType Container)) {
        [void]$missingEvidenceRoots.Add($row.mod)
    }
}
if ($StrictEvidenceRoots -and $missingEvidenceRoots.Count -gt 0) {
    throw "Evidence roots are missing: $($missingEvidenceRoots -join ', ')"
}

$matrixValidator = Join-Path $repoRoot 'tools/validation/TestM26FixedRosterMatrix.ps1'
if (Test-Path -LiteralPath $matrixValidator -PathType Leaf) {
    & pwsh -NoProfile -File $matrixValidator -MatrixPath $matrixPath
    if ($LASTEXITCODE -ne 0) { throw "M2-6 matrix validator failed with exit code $LASTEXITCODE." }
}

$missingLinks = @(Test-ReportLinks $reportPath)
if ($missingLinks.Count -gt 0) { throw "M2-8 report has missing links: $($missingLinks -join ', ')" }
$reportText = Get-Content -LiteralPath $reportPath -Raw
if ($reportText -notmatch '(?i)M2-7.*(cancel|取消)') { throw 'M2-8 report does not record the canceled M2-7 scope.' }
if ($reportText -notmatch '(?i)0\.113\.0') { throw 'M2-8 report does not record the 0.113.0 next route.' }

$inventory = Read-Json $inventoryPath
if ($inventory.schema -ne 'workspace-inventory/v1') { throw "Unexpected inventory schema: $($inventory.schema)" }
foreach ($category in @('run', 'native-build', 'snapshot', 'logs', 'planning-docs')) {
    if ($null -eq $inventory.categories.$category) { throw "Inventory category missing: $category" }
}

$runRoot = Resolve-RepoPath '.build/runs'
$retentionManifests = @()
$producerManifests = @()
$embeddedRetentionCount = 0
$missingRetentionCount = 0
if (Test-Path -LiteralPath $runRoot -PathType Container) {
    $retentionManifests = @(Get-ChildItem -LiteralPath $runRoot -Recurse -Filter retention-manifest.json -File -Force -ErrorAction SilentlyContinue)
    $producerManifests = @(Get-ChildItem -LiteralPath $runRoot -Recurse -Filter run-manifest.json -File -Force -ErrorAction SilentlyContinue)
}

$classes = @('canonical/retained', 'active revalidation', 'superseded', 'scratch/disposable')
foreach ($file in $retentionManifests) {
    $manifest = Read-Json $file.FullName
    if ($manifest.schema -ne 'evidence-retention-manifest/v1') { throw "Unexpected retention schema: $($file.FullName)" }
    if ($manifest.classification -notin $classes) { throw "Invalid retention class: $($file.FullName)" }
    if ($manifest.classification -eq 'superseded') {
        if ([string]::IsNullOrWhiteSpace($manifest.replacementManifest) -or [string]::IsNullOrWhiteSpace($manifest.recoveryPointer)) {
            throw "Superseded manifest lacks replacement or recovery pointer: $($file.FullName)"
        }
        if (-not (Test-Path -LiteralPath (Join-Path $file.DirectoryName $manifest.recoveryPointer) -PathType Leaf)) {
            throw "Superseded recovery pointer is missing: $($file.FullName)"
        }
    }
    foreach ($required in @($manifest.requiredEvidence)) {
        if (-not (Test-Path -LiteralPath (Join-Path $file.DirectoryName $required) -PathType Leaf)) {
            throw "Retention manifest points at missing evidence: $($file.FullName) -> $required"
        }
    }
}
foreach ($file in $producerManifests) {
    $producer = Read-Json $file.FullName
    if ($producer.PSObject.Properties.Name -contains 'retention') {
        if ($producer.retention.classification -notin $classes) { throw "Invalid embedded retention class: $($file.FullName)" }
        $embeddedRetentionCount++
    }
}
$missingRetentionCount = $producerManifests.Count - $retentionManifests.Count - $embeddedRetentionCount
if ($RequireRetentionManifests -and $missingRetentionCount -gt 0) {
    throw "Every run must have retention metadata. producer=$($producerManifests.Count) sidecars=$($retentionManifests.Count) embedded=$embeddedRetentionCount missing=$missingRetentionCount"
}

if (-not $SkipCoreChecks) {
    $core = Join-Path $repoRoot 'tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj'
    Require-File $core 'Core checks project is missing.'
    & dotnet run --project $core -c Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw "Core checks failed with exit code $LASTEXITCODE." }
}

Write-Output "PASS evidence retention matrixRows=$($matrix.rows.Count) reportLinks=0 missingEvidenceRoots=$($missingEvidenceRoots.Count) retentionSidecars=$($retentionManifests.Count) embeddedRetention=$embeddedRetentionCount missingRetention=$missingRetentionCount producerManifests=$($producerManifests.Count)"
