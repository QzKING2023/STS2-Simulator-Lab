[CmdletBinding()]
param(
    [string]$FoundationSummary = '.build/evidence/phase4/foundation-smoke-summary.json',
    [string]$CombinationEvidence = '.build/runs/phase4-combat-solver-randomforeseer-01131/evidence.json',
    [string]$ProfilePath = 'docs/reports/phase0-canonical-input-profile-01131-current.json'
)

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
function Full([string]$path) { [IO.Path]::GetFullPath((Join-Path $root $path)) }
function Require([bool]$condition, [string]$message) { if (!$condition) { throw "FAIL $message" } }

$profile = Get-Content -LiteralPath (Full $ProfilePath) -Raw | ConvertFrom-Json
$summary = Get-Content -LiteralPath (Full $FoundationSummary) -Raw | ConvertFrom-Json
Require ($profile.targetGameVersion -eq '0.113.1' -and $profile.gameCommit -eq 'd09d48e5' -and [int64]$profile.mainAssemblyHash -eq 358281912) 'canonical game identity'
Require ($summary.schema -eq 'phase4-foundation-smoke-summary/v1') 'foundation summary schema'
Require ($summary.profile.id -eq $profile.profileId -and $summary.profile.digest -eq $profile.profileDigest) 'foundation profile lineage'
Require ($summary.foundationGate -in @('PASS','PARTIAL','UNSUPPORTED','RUNTIME_FAILURE')) 'foundation gate has a closed classification'
Require (@($summary.freshProcessRuns).Count -eq 3) 'three foundation smoke outcomes'

foreach ($run in @($summary.freshProcessRuns)) {
    $manifestPath = Full ([string]$run.runManifest)
    Require (Test-Path -LiteralPath $manifestPath -PathType Leaf) "$($run.modId) run manifest exists"
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    Require ($manifest.profileId -eq $profile.profileId -and $manifest.profileDigest -eq $profile.profileDigest) "$($run.modId) profile lineage"
    Require ($manifest.targetGameVersion -eq $profile.targetGameVersion) "$($run.modId) target game"
    Require ($run.cleanup.assemblyLoadContextCreated -is [bool]) "$($run.modId) ALC creation observation"
    if ($run.cleanup.assemblyLoadContextCreated) {
        Require ($manifest.isolation.assemblyLoadContextUnloaded -eq $true) "$($run.modId) collectible cleanup"
    }
    Require ($run.status -in @('PASS','PARTIAL','Partial','UNSUPPORTED','Unsupported','RUNTIME_FAILURE','RuntimeFailure')) "$($run.modId) closed status"
    if ($run.status -notin @('PASS')) {
        Require (-not [string]::IsNullOrWhiteSpace([string]$run.stableErrorCode)) "$($run.modId) stable non-pass code"
        Require (-not [string]::IsNullOrWhiteSpace([string]$run.reproduction)) "$($run.modId) reproduction input"
        Require (-not [string]::IsNullOrWhiteSpace([string]$run.evidencePath)) "$($run.modId) evidence path"
        Require (-not [string]::IsNullOrWhiteSpace([string]$run.followUpScope)) "$($run.modId) follow-up scope"
    }
}

$ritsu = @($summary.freshProcessRuns) | Where-Object modId -eq 'STS2-RitsuLib'
Require ($ritsu.status -eq 'RuntimeFailure' -and $ritsu.stableErrorCode -eq 'MOD-W003') 'RitsuLib exact variant stop'

$combo = Get-Content -LiteralPath (Full $CombinationEvidence) -Raw | ConvertFrom-Json
Require ($combo.schema -eq 'phase4-foundation-smoke/v1' -and $combo.status -eq 'RUNTIME_FAILURE') 'combination classification'
Require ($combo.stableErrorCode -eq 'NATIVE-BUILD-004') 'combination stable code'
Require ($combo.profileId -eq $profile.profileId -and $combo.profileDigest -eq $profile.profileDigest) 'combination profile lineage'
Require (-not [string]::IsNullOrWhiteSpace([string]$combo.reproduction.command)) 'combination reproduction input'
Require (-not [string]::IsNullOrWhiteSpace([string]$combo.followUp)) 'combination follow-up scope'
Require (@($combo.attempts).Count -eq 2) 'two independent combination attempts'
foreach ($attempt in @($combo.attempts)) {
    $attemptPath = Full ([string]$attempt.manifest)
    Require (Test-Path -LiteralPath $attemptPath -PathType Leaf) "$($attempt.id) evidence manifest exists"
    $attemptManifest = Get-Content -LiteralPath $attemptPath -Raw | ConvertFrom-Json
    Require ($attemptManifest.outcome -eq 'RuntimeFailure' -and $attemptManifest.stableErrorCode -eq 'NATIVE-BUILD-004') "$($attempt.id) build failure lineage"
    Require ($attemptManifest.profileLineage.profileId -eq $profile.profileId) "$($attempt.id) profile lineage"
}

Require ($summary.nativeRunBuild.status -in @('PASS','PARTIAL','Unsupported','UNSUPPORTED','RuntimeFailure','RUNTIME_FAILURE')) 'native build closed status'
if ($summary.nativeRunBuild.status -ne 'PASS') {
    Require (-not [string]::IsNullOrWhiteSpace([string]$summary.nativeRunBuild.stableErrorCode)) 'native build stable code'
    Require (-not [string]::IsNullOrWhiteSpace([string]$summary.nativeRunBuild.reproduction)) 'native build reproduction input'
    Require (-not [string]::IsNullOrWhiteSpace([string]$summary.nativeRunBuild.evidencePath)) 'native build evidence path'
    Require (-not [string]::IsNullOrWhiteSpace([string]$summary.nativeRunBuild.followUpScope)) 'native build follow-up scope'
}

Write-Output 'PASS phase4 foundation evidence and lineage'
