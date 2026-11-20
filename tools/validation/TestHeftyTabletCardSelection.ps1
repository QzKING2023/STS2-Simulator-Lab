[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$FoundationConfigPath,
    [string]$BuildManifest = '.build/native-build/headless-godot-e014362/build-manifest.json',
    [string]$CanonicalProfilePath = 'docs/reports/phase1-canonical-input-profile-01131-s1.json',
    [string]$PreflightPath = '.build/evidence/phase6a/cv4-p3-s6a-preflight-ready.json',
    [string]$ResolutionPath = '.build/evidence/phase6a/cv4-p3-s6a-resolution-runtime-evidence.json',
    [string]$Seed = 'CV4_P3_HEADLESS_E014362_01',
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

$configSourcePath = if ([IO.Path]::IsPathRooted($FoundationConfigPath)) {
    [IO.Path]::GetFullPath($FoundationConfigPath)
} else {
    [IO.Path]::GetFullPath((Join-Path $labRoot $FoundationConfigPath))
}
$config = Get-Content -Raw -LiteralPath $configSourcePath | ConvertFrom-Json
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
$variables = @{
    SIMULATORLAB_FOUNDATION_FIXTURE = '1'
    SIMULATORLAB_FOUNDATION_CONFIG = $configPath
}
$previous = @{}
foreach ($name in $variables.Keys) {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name)
    [Environment]::SetEnvironmentVariable($name, $variables[$name])
}

function Invoke-RegressionRun {
    param(
        [string]$Name,
        [ValidateSet('primary', 'repeat', 'replay', 'failure')]
        [string]$RunKind,
        [string]$ReplayPath = '',
        [string]$Control = ''
    )
    $runOutput = Join-Path $output $Name
    $arguments = @(
        '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $runner,
        '-BuildManifest', (Join-Path $labRoot $BuildManifest),
        '-OutputDirectory', $runOutput,
        '-Scenario', 'foundation-fixture',
        '-Seed', $Seed,
        '-CanonicalProfilePath', (Join-Path $labRoot $CanonicalProfilePath),
        '-PreflightPath', (Join-Path $labRoot $PreflightPath),
        '-ResolutionPath', (Join-Path $labRoot $ResolutionPath),
        '-ModId', 'P3MakotoMod',
        '-RunKind', $RunKind,
        '-ProcessTimeoutSeconds', '120'
    )
    if ($ReplayPath) { $arguments += @('-ReplayPath', $ReplayPath) }
    if ($Control) { $arguments += @('-Control', $Control) }
    Push-Location $labRoot
    try {
        & pwsh @arguments
        $exitCode = $LASTEXITCODE
    }
    finally {
        Pop-Location
    }
    $resultPath = Join-Path $runOutput 'result.json'
    $tracePath = Join-Path $runOutput 'trace.jsonl'
    if (-not (Test-Path -LiteralPath $resultPath) -or -not (Test-Path -LiteralPath $tracePath)) {
        throw "Hefty Tablet regression did not produce result evidence at $runOutput"
    }
    [pscustomobject]@{
        Name = $Name
        ExitCode = $exitCode
        Output = $runOutput
        Result = Get-Content -Raw -LiteralPath $resultPath | ConvertFrom-Json
        Trace = Get-Content -Raw -LiteralPath $tracePath
    }
}

try {
    $primary = Invoke-RegressionRun -Name 'primary' -RunKind 'primary'
    $repeat = Invoke-RegressionRun -Name 'repeat' -RunKind 'repeat'
    $replayPath = Join-Path $primary.Output 'route.json'
    $replay = if (Test-Path -LiteralPath $replayPath) {
        Invoke-RegressionRun -Name 'replay' -RunKind 'replay' -ReplayPath $replayPath
    } else { $null }
    $failure = Invoke-RegressionRun -Name 'failure' -RunKind 'failure' -Control 'runtime-failure'

    foreach ($run in @($primary, $repeat, $replay)) {
        if ($null -eq $run) { throw 'Hefty Tablet replay did not produce a route.json input.' }
        $errorText = [string]$run.Result.result.Error
        if ($run.ExitCode -ne 0 -or $run.Result.result.Stop -eq 'EngineError' -or $errorText -match 'RUN-E-ENGINE|FromChooseACardScreen|NullReferenceException') {
            throw "Hefty Tablet card selection regression failed for $($run.Name). stop=$($run.Result.result.Stop), exit=$($run.ExitCode), output=$($run.Output)"
        }
        if ($run.Trace -notmatch '"kind":"choice-requested"' -or $run.Trace -notmatch '"kind":"choice-resolved"' -or $run.Trace -notmatch '"kind":"choice-returned"') {
            throw "Hefty Tablet card selection evidence is incomplete for $($run.Name). output=$($run.Output)"
        }
    }
    foreach ($file in @('route.json', 'choices.json', 'final-state.json')) {
        $primaryHash = (Get-FileHash -LiteralPath (Join-Path $primary.Output $file)).Hash
        foreach ($run in @($repeat, $replay)) {
            $runHash = (Get-FileHash -LiteralPath (Join-Path $run.Output $file)).Hash
            if ($runHash -ne $primaryHash) {
                throw "Hefty Tablet $file differs between primary and $($run.Name). output=$($run.Output)"
            }
        }
    }
    if ($failure.ExitCode -eq 0 -or $failure.Result.result.Stop -notin @('RuntimeFailure', 'EnvironmentBlocked')) {
        throw "Hefty Tablet failure control did not retain a typed failure. stop=$($failure.Result.result.Stop), exit=$($failure.ExitCode), output=$($failure.Output)"
    }
    Write-Output "PASS Hefty Tablet card selection primary/repeat/replay and typed failure completed. output=$output"
}
finally {
    foreach ($name in $previous.Keys) {
        [Environment]::SetEnvironmentVariable($name, $previous[$name])
    }
}
