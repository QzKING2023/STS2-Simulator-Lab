[CmdletBinding()]
param(
    [string]$ProfilePath = 'docs/reports/phase1-canonical-input-profile-01131-s1.json',
    [string]$SnapshotRoot = 'local-mods/workshop-snapshot-20261116-135113',
    [string]$FixturePath = 'tests/fixtures/preflight-harmless/harmless-api-drift.json'
)

$ErrorActionPreference = 'Stop'
function Get-TextSha256([string]$Text) {
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($Text))).ToLowerInvariant()
}
function Convert-ToCanonicalJson($Value) {
    if ($null -eq $Value) { return 'null' }
    if ($Value -is [bool]) { return $Value.ToString().ToLowerInvariant() }
    if ($Value -is [string]) { return ($Value | ConvertTo-Json -Compress) }
    if ($Value -is [System.Collections.IEnumerable] -and $Value -isnot [string]) {
        return '[' + ((@($Value) | ForEach-Object { Convert-ToCanonicalJson $_ }) -join ',') + ']'
    }
    $properties = @($Value.PSObject.Properties | Sort-Object Name | ForEach-Object {
        (($_.Name | ConvertTo-Json -Compress)) + ':' + (Convert-ToCanonicalJson $_.Value)
    })
    if ($properties.Count -eq 0) { return ($Value | ConvertTo-Json -Compress -Depth 4) }
    return '{' + ($properties -join ',') + '}'
}
$profile = Get-Content -Raw -LiteralPath $ProfilePath | ConvertFrom-Json
$profileErrors = @()
if ($profile.targetGameVersion -ne '0.113.1') { $profileErrors += 'canonical target is not 0.113.1' }
if ($profile.profileId -ne 'sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1') { $profileErrors += 'unexpected canonical profile id' }
$profileForDigest = $profile | ConvertTo-Json -Depth 32 | ConvertFrom-Json
$profileForDigest.profileDigest = ''
$computedProfileDigest = Get-TextSha256 (Convert-ToCanonicalJson $profileForDigest)
if ($computedProfileDigest -ne ([string]$profile.profileDigest).ToLowerInvariant()) { $profileErrors += 'canonical profile digest does not match profile content' }
$snapshotManifestPath = "$SnapshotRoot.manifest.json"
$snapshotManifest = Get-Content -Raw -LiteralPath $snapshotManifestPath | ConvertFrom-Json
$snapshotManifestDigest = (Get-FileHash -Algorithm SHA256 -LiteralPath $snapshotManifestPath).Hash.ToLowerInvariant()
if ($snapshotManifestDigest -ne ([string]$profile.snapshotManifestSha256).ToLowerInvariant()) { $profileErrors += 'snapshot manifest digest does not match canonical profile' }
if (([string]$snapshotManifest.SnapshotContentSha256).ToLowerInvariant() -ne ([string]$profile.snapshotContentSha256).ToLowerInvariant()) { $profileErrors += 'snapshot content digest does not match canonical profile' }

$ritsuRoot = Join-Path $SnapshotRoot '3747602295'
$compatRoot = Join-Path $ritsuRoot 'compat'
$variants = @(Get-ChildItem -LiteralPath $compatRoot -Directory | ForEach-Object {
    $targetFile = Join-Path $_.FullName 'compat-target.txt'
    [ordered]@{ target = (Get-Content -Raw -LiteralPath $targetFile).Trim(); directory = $_.Name }
})
$exact1131 = @($variants | Where-Object target -eq '0.113.1')

$fixture = Get-Content -Raw -LiteralPath $FixturePath | ConvertFrom-Json
$sourcePath = Join-Path (Get-Location) 'tests/fixtures/stage3-cache/harmless-api-drift.source'
$sourceDigest = (Get-FileHash -Algorithm SHA256 -LiteralPath $sourcePath).Hash.ToLowerInvariant()
$checks = [ordered]@{
    canonicalProfile = $profileErrors.Count -eq 0
    exactTargetVariantAbsent = $exact1131.Count -eq 0
    variantsObserved = @($variants | Sort-Object target)
    sourceDigestMatchesFixture = $sourceDigest -eq $fixture.sourceDigest
    repairedDigestDeclared = ([string]$fixture.repairedDigest).Length -eq 64
    repairOutcomeStable = $fixture.outcome -eq 'Repaired' -and $fixture.stableCode -eq 'PREFLIGHT-REPAIRED-001' -and $fixture.canContinue
    profileLineageRecorded = ([string]$profile.profileDigest).Length -eq 64 -and $profile.producers.worker -eq 'mod-worker-run/v1' -and $profile.producers.collector -eq 'native-run-collector/v1'
    profileDigestRecomputed = $computedProfileDigest -eq ([string]$profile.profileDigest).ToLowerInvariant()
    snapshotManifestDigestMatches = $snapshotManifestDigest -eq ([string]$profile.snapshotManifestSha256).ToLowerInvariant()
    snapshotContentDigestMatches = ([string]$snapshotManifest.SnapshotContentSha256).ToLowerInvariant() -eq ([string]$profile.snapshotContentSha256).ToLowerInvariant()
}
$failed = @($checks.GetEnumerator() | Where-Object { $_.Value -is [bool] -and -not $_.Value })
$result = [ordered]@{ schema='s3-catalog-lineage-audit/v1'; profileId=$profile.profileId; profileDigest=$profile.profileDigest; checks=$checks; status=if($failed.Count -eq 0){'PASS'}else{'PARTIAL'} }
$result | ConvertTo-Json -Depth 8
if ($failed.Count -gt 0) { exit 1 }
