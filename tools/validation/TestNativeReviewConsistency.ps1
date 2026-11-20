#requires -Version 7.0

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ReportPath,
    [Parameter(Mandatory)][string]$RunDirectory,
    [Parameter(Mandatory)][string]$ReviewerDll
)

$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$reportFile = [IO.Path]::GetFullPath($ReportPath)
$runRoot = [IO.Path]::GetFullPath($RunDirectory)
$reviewer = [IO.Path]::GetFullPath($ReviewerDll)
foreach ($path in @($reportFile, $runRoot, $reviewer)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Required review input not found: $path" }
}

$report = Get-Content -LiteralPath $reportFile -Raw | ConvertFrom-Json
$runManifestPath = Join-Path $runRoot 'run-manifest.json'
$runBuildManifestPath = Join-Path $runRoot 'build-manifest.json'
$reviewerBuildManifestPath = Join-Path ([IO.Path]::GetDirectoryName($reviewer)) '..\..\..\build-manifest.json'
if (-not (Test-Path -LiteralPath $runManifestPath -PathType Leaf)) { throw "Run manifest not found: $runManifestPath" }
if (-not (Test-Path -LiteralPath $runBuildManifestPath -PathType Leaf)) { throw "Run build manifest not found: $runBuildManifestPath" }
if (-not (Test-Path -LiteralPath ([IO.Path]::GetFullPath($reviewerBuildManifestPath)) -PathType Leaf)) {
    throw "Reviewer build manifest not found: $([IO.Path]::GetFullPath($reviewerBuildManifestPath))"
}

$runBuildManifest = Get-Content -LiteralPath $runBuildManifestPath -Raw | ConvertFrom-Json
$reviewerBuildManifest = Get-Content -LiteralPath ([IO.Path]::GetFullPath($reviewerBuildManifestPath)) -Raw | ConvertFrom-Json

if ($runBuildManifest.buildId -ne $reviewerBuildManifest.buildId) {
    throw "Reviewer build $($reviewerBuildManifest.buildId) does not match run build $($runBuildManifest.buildId)."
}

$primaryPath = $report.runs.primary
if ([string]::IsNullOrWhiteSpace($primaryPath)) { throw 'Report does not declare runs.primary.' }
$primaryDirectory = Split-Path -Parent $primaryPath
$primaryFull = if ([IO.Path]::IsPathRooted($primaryDirectory)) {
    [IO.Path]::GetFullPath($primaryDirectory)
} else {
    [IO.Path]::GetFullPath((Join-Path $repoRoot $primaryDirectory))
}
if (-not [string]::Equals($primaryFull, $runRoot, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Report primary path '$primaryPath' does not match review run '$runRoot'."
}

$reviewOutput = @(& dotnet $reviewer --review $runRoot 2>&1)
$reviewExit = $LASTEXITCODE
$reviewMessage = (($reviewOutput | Where-Object { $_ -and $_.ToString() -notmatch '^SentryGodotInitializer:' } | Select-Object -Last 1) -join '').Trim()
$direct = $report.directReviewer
if ($null -eq $direct) { throw 'Report does not declare directReviewer.' }

$expectedStatus = if ($reviewExit -eq 0) { 'PASS' } else { 'RUNTIME_FAILURE' }
if ($direct.status -ne $expectedStatus) {
    throw "Report directReviewer.status '$($direct.status)' disagrees with reviewer exit $reviewExit ($expectedStatus)."
}
if ($direct.error -and $direct.error -ne $reviewMessage) {
    throw "Report directReviewer.error '$($direct.error)' disagrees with reviewer output '$reviewMessage'."
}
if ($direct.command -notmatch [Regex]::Escape([IO.Path]::GetFileName($runRoot))) {
    throw 'Report directReviewer.command does not target the selected primary run.'
}

Write-Output "PASS native review consistency build=$($runBuildManifest.buildId) status=$expectedStatus run=$runRoot"
