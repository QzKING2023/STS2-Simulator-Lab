[CmdletBinding()]
param(
    [string]$ProfilePath = 'docs/reports/phase1-canonical-input-profile-01131-s1.json',
    [string]$PreflightPath = '.build/evidence/phase6a/p3-preflight-s1.json',
    [string]$BuildManifestPath = '.build/native-build/cv4-p3-s1/build-manifest.json',
    [string]$PrimaryRun = '.build/runs/mod-worker-20261119-020132-768-1ce8f91c395c4131b1dda214d016b186/run-manifest.json',
    [string]$RepeatRun = '.build/runs/mod-worker-20261119-020219-926-e1af05ef50264f67acec7a8e5339f76d/run-manifest.json',
    [string]$ReplayRun = '.build/runs/mod-worker-20261119-020221-731-f318ca0d4ff249d1b8a7b93cbe70663f/run-manifest.json',
    [string]$FailureRun = '.build/runs/mod-worker-20261119-020223-575-d59c701bbbd1454ba2f08047024f8ee3/run-manifest.json'
)

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
function Full([string]$Path) { [IO.Path]::GetFullPath((Join-Path $root $Path)) }
function ReadJson([string]$Path) {
    $full = Full $Path
    if (!(Test-Path -LiteralPath $full -PathType Leaf)) { throw "missing JSON evidence: $Path" }
    return Get-Content -LiteralPath $full -Raw | ConvertFrom-Json
}
function Require([bool]$Condition, [string]$Message) { if (!$Condition) { throw "FAIL $Message" } }

$profile = ReadJson $ProfilePath
$preflight = ReadJson $PreflightPath
$build = ReadJson $BuildManifestPath
Require ($profile.profileId -eq 'sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1') 'S1 profile ID'
Require ($profile.profileDigest -eq '20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067') 'S1 profile digest'
Require ($profile.runtimeFamily.familyId -eq 'sts2-0.113.x' -and $profile.dataProfile.profileId -eq 'sts2-data-0.113.1' -and $profile.adapterVersion -eq 'native-run/0.113.x') 'runtime family and data profile lineage'
Require ($build.manifest.canonicalProfile.profileId -eq $profile.profileId -and $build.manifest.canonicalProfile.profileDigest -eq $profile.profileDigest) 'native build profile lineage'
Require ($preflight.profileId -eq $profile.profileId -and $preflight.profileDigest -eq $profile.profileDigest) 'preflight profile lineage'
Require ($preflight.modId -eq 'P3MakotoMod' -and $preflight.modVersion -eq '1.0.5') 'P3 identity'
Require ($preflight.sourceAssemblySha256 -match '^[0-9a-fA-F]{64}$') 'P3 source digest'
Require ($preflight.outcome -eq 'Unsupported' -and $preflight.originalBytesPreserved -eq $true) 'P3 preflight stop'
Require (@($preflight.issues).Count -eq 2) 'P3 preflight issue count'
Require (@($preflight.issues | Where-Object { $_.stableCode -eq 'MOD-CATALOG-SOURCE-UNSUPPORTED' }).Count -eq 1) 'P3 source-version stop'
Require (@($preflight.issues | Where-Object { $_.stableCode -eq 'SNAPSHOT-VARIANT-UNSUPPORTED' }).Count -eq 1) 'P3 exact-variant stop'
Require ($null -eq $preflight.repairedAssemblySha256) 'unsupported preflight has no repaired digest'

$runs = @(
    @{ Name = 'primary'; Path = $PrimaryRun; Seed = 'STS2-01131-CURRENT-PRIMARY' },
    @{ Name = 'repeat'; Path = $RepeatRun; Seed = 'STS2-01131-CURRENT-REPEAT' },
    @{ Name = 'replay'; Path = $ReplayRun; Seed = 'STS2-01131-CURRENT-PRIMARY' }
)
$stopCodes = [Collections.Generic.HashSet[string]]::new()
foreach ($entry in $runs) {
    $run = ReadJson $entry.Path
    Require ($run.profileId -eq $profile.profileId -and $run.profileDigest -eq $profile.profileDigest) "$($entry.Name) profile lineage"
    Require ($run.seed -eq $entry.Seed) "$($entry.Name) seed"
    Require ($run.inputDigest -match '^[0-9a-fA-F]{64}$') "$($entry.Name) input digest"
    Require ($run.resolutionLineage.resolutionDigest -match '^[0-9a-fA-F]{64}$') "$($entry.Name) resolution digest"
    Require (@($run.resolutionLineage.dependencyClosure) -contains 'P3MakotoMod' -and @($run.resolutionLineage.dependencyClosure) -contains 'STS2-RitsuLib') "$($entry.Name) dependency closure"
    Require ($run.status -eq 'failed' -and $run.outcome -eq 'RuntimeFailure' -and $run.stableErrorCode -eq 'MOD-W003') "$($entry.Name) stable worker stop"
    Require ($null -ne $run.preflightLineage -and $run.preflightLineage.outcome -eq 'Unsupported') "$($entry.Name) preflight lineage"
    Require ($run.preflightLineage.reportDigest -eq $preflight.reportDigest) "$($entry.Name) preflight digest"
    Require ($null -eq $run.preflightLineage.repairedAssemblySha256 -and $null -eq $run.preflightLineage.recoveryPointer) "$($entry.Name) no-repair lineage"
    Require (@($run.errors | Where-Object { $_.stableCode -eq 'MOD-W003' }).Count -ge 1) "$($entry.Name) exact variant stop"
    [void]$stopCodes.Add([string]$run.stableErrorCode)
}
Require ($stopCodes.Count -eq 1 -and $stopCodes.Contains('MOD-W003')) 'primary/repeat/replay agree on stop code'

$failure = ReadJson $FailureRun
Require ($failure.profileId -eq $profile.profileId -and $failure.profileDigest -eq $profile.profileDigest) 'failure profile lineage'
Require ($failure.status -eq 'failed' -and $failure.outcome -eq 'RuntimeFailure' -and $failure.stableErrorCode -eq 'MOD-W001') 'controlled failure classification'
Require ($null -eq $failure.preflightLineage) 'controlled failure has no preflight lineage'
Require (@($failure.errors | Where-Object { $_.stableCode -eq 'MOD-W001' }).Count -eq 1) 'controlled missing-preflight stop'

Write-Output 'PASS phase6a P3 bootstrap evidence and lineage'
