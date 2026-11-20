[CmdletBinding()]
param(
    [string]$BuildManifest = '.build/native-build/headless-godot-e014362/build-manifest.json',
    [string]$CanonicalProfilePath = 'docs/reports/phase1-canonical-input-profile-01131-s1.json',
    [string]$PreflightPath = '.build/evidence/phase6a/cv4-p3-s6a-preflight-ready.json',
    [string]$ResolutionPath = '.build/evidence/phase6a/cv4-p3-s6a-resolution-runtime-evidence.json',
    [string]$OutputDirectory = ''
)

$ErrorActionPreference = 'Stop'
$labRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$output = if ($OutputDirectory) {
    $OutputDirectory
} else {
    Join-Path $labRoot ('.build\runs\hefty-tablet-regression-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmssfff'))
}
New-Item -ItemType Directory -Path $output -Force | Out-Null

$config = Get-Content -Raw -LiteralPath (Join-Path $labRoot '.build\runs\cv4-s6a-native-manual-20261119\foundation-config.json') | ConvertFrom-Json
$config.AssemblyPaths | Add-Member -MemberType NoteProperty -Name 'BaseLibCompatibilityHelper' -Value '3737335127/BaseLib/BaseLibCompatibilityHelper.dll'
$helperMod = [pscustomobject]@{
    Id = 'BaseLibCompatibilityHelper'
    VirtualPath = 'BaseLibCompatibilityHelper'
    ManifestPath = '3737335127/BaseLib/BaseLibCompatibilityHelper.json'
    ManifestFile = 'BaseLibCompatibilityHelper.json'
    AssemblyPaths = @('3737335127/BaseLib/BaseLibCompatibilityHelper.dll')
    Initialize = $true
    VirtualFiles = [pscustomobject]@{
        'BaseLibCompatibilityHelper.json' = '3737335127/BaseLib/BaseLibCompatibilityHelper.json'
        'BaseLibCompatibilityHelper.dll' = '3737335127/BaseLib/BaseLibCompatibilityHelper.dll'
    }
}
$config.Mods = @($helperMod) + @($config.Mods)
$configDirectory = Join-Path (Split-Path -Parent $output) ((Split-Path -Leaf $output) + '-config')
New-Item -ItemType Directory -Path $configDirectory -Force | Out-Null
$configPath = Join-Path $configDirectory 'foundation-config.json'
$config | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $configPath -Encoding utf8

$runner = Join-Path $labRoot 'tools\native-run\run-native-slice.ps1'
$env:SIMULATORLAB_FOUNDATION_FIXTURE = '1'
$env:SIMULATORLAB_FOUNDATION_CONFIG = $configPath
$arguments = @(
    '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $runner,
    '-BuildManifest', (Join-Path $labRoot $BuildManifest),
    '-OutputDirectory', $output,
    '-Scenario', 'foundation-fixture',
    '-Seed', 'CV4_P3_HEADLESS_E014362_01',
    '-CanonicalProfilePath', (Join-Path $labRoot $CanonicalProfilePath),
    '-PreflightPath', (Join-Path $labRoot $PreflightPath),
    '-ResolutionPath', (Join-Path $labRoot $ResolutionPath),
    '-ModId', 'P3MakotoMod',
    '-RunKind', 'primary',
    '-ProcessTimeoutSeconds', '120'
)

Push-Location $labRoot
try {
    & pwsh @arguments
    $exitCode = $LASTEXITCODE
}
finally {
    Pop-Location
}
$resultPath = Join-Path $output 'result.json'
$tracePath = Join-Path $output 'trace.jsonl'
if (-not (Test-Path -LiteralPath $resultPath) -or -not (Test-Path -LiteralPath $tracePath)) {
    throw "Hefty Tablet regression did not produce result evidence at $output"
}

$result = Get-Content -Raw -LiteralPath $resultPath | ConvertFrom-Json
$trace = Get-Content -Raw -LiteralPath $tracePath
$errorText = [string]$result.result.Error
$passed =
    $exitCode -eq 0 -and
    $result.result.Stop -ne 'EngineError' -and
    $errorText -notmatch 'RUN-E-ENGINE|FromChooseACardScreen|NullReferenceException' -and
    $trace -match '"kind":"choice-requested"' -and
    $trace -match '"kind":"choice-resolved"' -and
    $trace -match '"kind":"choice-returned"'

if (-not $passed) {
    throw "Hefty Tablet card selection regression failed. stop=$($result.result.Stop), exit=$exitCode, output=$output"
}

Write-Output "PASS Hefty Tablet card selection completed with native choice evidence. output=$output"
