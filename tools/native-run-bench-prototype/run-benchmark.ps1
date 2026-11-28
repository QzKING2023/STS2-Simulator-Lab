#requires -Version 7.0
# PROTOTYPE (throwaway benchmark for Wayfinder #65):
# Measures fresh-process vs pooled-worker and multi-process scaling for pure-native Stats cohort mode.
[CmdletBinding()]
param(
    [string]$GamePath = 'D:\SteamLibrary\steamapps\common\Slay the Spire 2',
    [string]$Encounter = '',
    [switch]$SkipBuild,
    [switch]$Quick
)

$ErrorActionPreference = 'Stop'
$labRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$benchRoot = Join-Path $labRoot '.build\bench-prototype'
$binOut = Join-Path $benchRoot 'bin'
$resultsDir = Join-Path $benchRoot 'results'
$workersDir = Join-Path $labRoot '.build\runs\bench-prototype'
$dataDir = Join-Path $GamePath 'data_sts2_windows_x86_64'

if (!(Test-Path -LiteralPath (Join-Path $dataDir 'sts2.dll') -PathType Leaf)) {
    throw "sts2.dll not found under $dataDir"
}

function Remove-SafeBenchDir {
    param([string]$Path)
    if (!(Test-Path -LiteralPath $Path)) { return }
    $full = [IO.Path]::GetFullPath($Path)
    $prefixBench = [IO.Path]::GetFullPath($benchRoot).TrimEnd('\') + '\'
    $prefixWorkers = [IO.Path]::GetFullPath($workersDir).TrimEnd('\') + '\'
    if (!$full.StartsWith($prefixBench, [StringComparison]::OrdinalIgnoreCase) -and !$full.StartsWith($prefixWorkers, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to delete outside benchRoot/workersDir: $full"
    }
    $item = Get-Item -LiteralPath $full -Force
    if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
        throw "Refusing to delete reparse point: $full"
    }
    Remove-Item -LiteralPath $full -Recurse -Force
}

New-Item -ItemType Directory -Path $benchRoot, $resultsDir, $workersDir -Force | Out-Null

# 1. Build BenchWorker
if (!$SkipBuild) {
    Write-Host "[bench] Building BenchWorker against $dataDir ..."
    $csproj = Join-Path $PSScriptRoot 'BenchWorker.csproj'
    & dotnet build $csproj -c Release -o $binOut --nologo --ignore-failed-sources -p:NuGetAudit=false "-p:Sts2DataDir=$dataDir" "-p:LabRoot=$labRoot"
    if ($LASTEXITCODE -ne 0) { throw "dotnet build failed with exit code $LASTEXITCODE" }

    $runtimeDataNames = @(
        'Sentry.dll', 'Sentry.Godot.dll', 'Steamworks.NET.dll',
        'SmartFormat.dll', 'SmartFormat.ZString.dll', 'JetBrains.Annotations.dll',
        'MonoMod.Backports.dll', 'MonoMod.ILHelpers.dll',
        'SharpGen.Runtime.dll', 'SharpGen.Runtime.COM.dll',
        'Vortice.DirectX.dll', 'Vortice.DXGI.dll', 'Vortice.Mathematics.dll',
        'System.IO.Hashing.dll'
    )
    foreach ($name in $runtimeDataNames) {
        $src = Join-Path $dataDir $name
        if (Test-Path -LiteralPath $src -PathType Leaf) {
            Copy-Item -LiteralPath $src -Destination (Join-Path $binOut $name) -Force
        }
    }
    $runtimeRootNames = @(
        'libsentry.windows.release.x86_64.dll',
        'libGodotFmod.windows.template_release.x86_64.dll',
        'libspine_godot.windows.template_release.x86_64.dll'
    )
    foreach ($name in $runtimeRootNames) {
        $src = Join-Path $GamePath $name
        if (Test-Path -LiteralPath $src -PathType Leaf) {
            Copy-Item -LiteralPath $src -Destination (Join-Path $binOut $name) -Force
        }
    }
}

$workerDll = Join-Path $binOut 'BenchWorker.dll'
if (!(Test-Path -LiteralPath $workerDll -PathType Leaf)) {
    throw "BenchWorker.dll missing at $workerDll"
}

function Invoke-WorkerBatch {
    param(
        [string]$Label,
        [string]$Mode,
        [int]$Workers,
        [int]$CountPerWorker,
        [string]$DeterminismSeed = '',
        [int]$SampleEvery = 0
    )

    $batchRoot = Join-Path $workersDir $Label
    Remove-SafeBenchDir -Path $batchRoot
    New-Item -ItemType Directory -Path $batchRoot -Force | Out-Null

    $procs = [System.Collections.Generic.List[object]]::new()
    $sw = [System.Diagnostics.Stopwatch]::StartNew()

    for ($w = 0; $w -lt $Workers; $w++) {
        $wRoot = Join-Path $batchRoot "w$w"
        $jsonOut = Join-Path $resultsDir "$Label-w$w.json"
        if (Test-Path -LiteralPath $jsonOut) { Remove-Item -LiteralPath $jsonOut -Force }

        $argList = [System.Collections.Generic.List[string]]::new()
        $argList.Add($workerDll)
        $argList.Add('--mode'); $argList.Add($Mode)
        $argList.Add('--count'); $argList.Add($CountPerWorker.ToString())
        $argList.Add('--seed-prefix'); $argList.Add("$Label-W$w-")
        $argList.Add('--worker-root'); $argList.Add($wRoot)
        $argList.Add('--json-out'); $argList.Add($jsonOut)
        if ($Encounter) { $argList.Add('--encounter'); $argList.Add($Encounter) }
        if ($DeterminismSeed) { $argList.Add('--determinism-seed'); $argList.Add($DeterminismSeed) }
        if ($SampleEvery -gt 0) { $argList.Add('--sample-every'); $argList.Add($SampleEvery.ToString()) }

        $psi = [System.Diagnostics.ProcessStartInfo]::new('dotnet')
        foreach ($a in $argList) { $psi.ArgumentList.Add($a) }
        $psi.UseShellExecute = $false
        $psi.RedirectStandardOutput = $true
        $psi.RedirectStandardError = $true
        $psi.Environment['BENCH_STS2_DATA_DIR'] = $dataDir

        $p = [System.Diagnostics.Process]::Start($psi)
        $procs.Add([pscustomobject]@{ Index = $w; Process = $p; JsonOut = $jsonOut })
    }

    $workerResults = [System.Collections.Generic.List[object]]::new()
    foreach ($entry in $procs) {
        $stdout = $entry.Process.StandardOutput.ReadToEnd()
        $stderr = $entry.Process.StandardError.ReadToEnd()
        $entry.Process.WaitForExit()
        if ($entry.Process.ExitCode -ne 0) {
            throw "Worker $($entry.Index) in batch '$Label' failed (exit $($entry.Process.ExitCode)):`nSTDOUT: $stdout`nSTDERR: $stderr"
        }
        $parsed = Get-Content -LiteralPath $entry.JsonOut -Raw | ConvertFrom-Json
        $workerResults.Add($parsed)
    }
    $sw.Stop()

    $totalTasks = $Workers * $CountPerWorker
    $wallSec = [Math]::Max(0.001, $sw.Elapsed.TotalSeconds)
    $avgBootMs = ($workerResults | ForEach-Object { $_.boot.totalBootMs } | Measure-Object -Average).Average
    $maxWorkMs = ($workerResults | ForEach-Object { $_.workloadMs } | Measure-Object -Maximum).Maximum
    $maxPeakWs = ($workerResults | ForEach-Object { $_.memory.peakWorkingSetMb } | Measure-Object -Maximum).Maximum
    $sumPeakWs = ($workerResults | ForEach-Object { $_.memory.peakWorkingSetMb } | Measure-Object -Sum).Sum
    $sumPrivMb = ($workerResults | ForEach-Object { $_.memory.final.privateBytesMb } | Measure-Object -Sum).Sum
    $sumVictories = ($workerResults | ForEach-Object { $_.outcomes.victories } | Measure-Object -Sum).Sum
    $sumDeaths = ($workerResults | ForEach-Object { $_.outcomes.deaths } | Measure-Object -Sum).Sum
    $sumFlowStops = ($workerResults | ForEach-Object { $_.outcomes.flowStops } | Measure-Object -Sum).Sum

    $steadyRate = [Math]::Round($totalTasks / [Math]::Max(0.001, ($maxWorkMs / 1000.0)), 2)
    $e2eRate = [Math]::Round($totalTasks / $wallSec, 2)

    Write-Host ("[bench] {0,-24} P={1,-2} total={2,-4} wall={3,7:F2}s e2e={4,7:F2}/s steady={5,7:F2}/s boot={6,5:F0}ms peakWS/w={7,5:F1}MB sumWS={8,6:F1}MB v={9} d={10} fs={11}" -f `
        $Label, $Workers, $totalTasks, $wallSec, $e2eRate, $steadyRate, $avgBootMs, $maxPeakWs, $sumPeakWs, $sumVictories, $sumDeaths, $sumFlowStops)

    return [ordered]@{
        label = $Label
        mode = $Mode
        workers = $Workers
        countPerWorker = $CountPerWorker
        totalTasks = $totalTasks
        batchWallSec = [Math]::Round($wallSec, 3)
        endToEndThroughputPerSec = $e2eRate
        steadyStateThroughputPerSec = $steadyRate
        avgBootMs = [Math]::Round($avgBootMs, 1)
        maxPeakWorkingSetMbPerWorker = [Math]::Round($maxPeakWs, 1)
        aggregatePeakWorkingSetMb = [Math]::Round($sumPeakWs, 1)
        aggregatePrivateMb = [Math]::Round($sumPrivMb, 1)
        victories = $sumVictories
        deaths = $sumDeaths
        flowStops = $sumFlowStops
        workerDetails = $workerResults
    }
}

$freshCount = if ($Quick) { 3 } else { 5 }
$encSingleCount = if ($Quick) { 30 } else { 500 }
$encSample = if ($Quick) { 10 } else { 50 }
$runSingleCount = if ($Quick) { 6 } else { 50 }
$runSample = if ($Quick) { 2 } else { 10 }
$parallelList = if ($Quick) { @(1, 2, 4) } else { @(1, 2, 4, 8, 12, 16) }
$encScalePerWorker = if ($Quick) { 20 } else { 200 }
$runScalePerWorker = if ($Quick) { 3 } else { 15 }

Write-Host "[bench] Hardware: logicalCPUs=$([Environment]::ProcessorCount) RAM=$([Math]::Round([GC]::GetGCMemoryInfo().TotalAvailableMemoryBytes / 1GB, 1))GB"
$releaseInfo = Get-Content -LiteralPath (Join-Path $GamePath 'release_info.json') -Raw | ConvertFrom-Json

# A. Fresh-process-per-run baseline (sequential)
$freshEncResults = @()
$freshEncSw = [System.Diagnostics.Stopwatch]::StartNew()
for ($i = 0; $i -lt $freshCount; $i++) {
    $det = if ($i -eq 0) { 'DET-ENC-1' } else { '' }
    $freshEncResults += Invoke-WorkerBatch -Label "fresh-enc-$i" -Mode 'encounter' -Workers 1 -CountPerWorker 1 -DeterminismSeed $det
}
$freshEncSw.Stop()

$freshRunResults = @()
$freshRunSw = [System.Diagnostics.Stopwatch]::StartNew()
for ($i = 0; $i -lt $freshCount; $i++) {
    $det = if ($i -eq 0) { 'DET-RUN-1' } else { '' }
    $freshRunResults += Invoke-WorkerBatch -Label "fresh-run-$i" -Mode 'full-run' -Workers 1 -CountPerWorker 1 -DeterminismSeed $det
}
$freshRunSw.Stop()

# B. Single-worker pooled baseline + memory creep + determinism
$pooledEncSingle = Invoke-WorkerBatch -Label 'pooled-enc-single' -Mode 'encounter' -Workers 1 -CountPerWorker $encSingleCount -DeterminismSeed 'DET-ENC-1' -SampleEvery $encSample
$pooledRunSingle = Invoke-WorkerBatch -Label 'pooled-run-single' -Mode 'full-run' -Workers 1 -CountPerWorker $runSingleCount -DeterminismSeed 'DET-RUN-1' -SampleEvery $runSample

# Determinism verification
function Compare-Determinism {
    param($FreshBatch, $PooledBatch)
    $freshFp = $FreshBatch.workerDetails[0].determinism[0]
    $pooledFps = $PooledBatch.workerDetails[0].determinism
    $fields = @('outcome', 'flowStopSubtype', 'act', 'floor', 'finalHp', 'combatsCompleted', 'turnsTotal', 'cardsPlayed', 'directDamage', 'blockGained', 'unblockedDamageTaken')
    $allMatch = $true
    $diffs = @()
    foreach ($fp in $pooledFps) {
        foreach ($f in $fields) {
            if ("$($freshFp.$f)" -ne "$($fp.$f)") {
                $allMatch = $false
                $diffs += "index=$($fp.index) field=$f fresh=$($freshFp.$f) pooled=$($fp.$f)"
            }
        }
    }
    return [ordered]@{
        passed = $allMatch
        fresh = $freshFp
        pooled = $pooledFps
        diffs = $diffs
    }
}

$detEnc = Compare-Determinism -FreshBatch $freshEncResults[0] -PooledBatch $pooledEncSingle
$detRun = Compare-Determinism -FreshBatch $freshRunResults[0] -PooledBatch $pooledRunSingle
Write-Host "[bench] Determinism Encounter: passed=$($detEnc.passed) diffs=$($detEnc.diffs.Count)"
Write-Host "[bench] Determinism Full-Run : passed=$($detRun.passed) diffs=$($detRun.diffs.Count)"

# C. Multi-process scaling
$encScaling = @()
foreach ($p in $parallelList) {
    $encScaling += Invoke-WorkerBatch -Label "scale-enc-p$p" -Mode 'encounter' -Workers $p -CountPerWorker $encScalePerWorker
}

$runScaling = @()
foreach ($p in $parallelList) {
    $runScaling += Invoke-WorkerBatch -Label "scale-run-p$p" -Mode 'full-run' -Workers $p -CountPerWorker $runScalePerWorker
}

$summary = [ordered]@{
    generatedUtc = [DateTime]::UtcNow.ToString('o')
    gameVersion = $releaseInfo.version
    gameCommit = $releaseInfo.commit
    logicalCpus = [Environment]::ProcessorCount
    totalRamGb = [Math]::Round([GC]::GetGCMemoryInfo().TotalAvailableMemoryBytes / 1GB, 1)
    quick = [bool]$Quick
    freshEncounter = [ordered]@{
        runs = $freshCount
        totalWallSec = [Math]::Round($freshEncSw.Elapsed.TotalSeconds, 3)
        throughputPerSec = [Math]::Round($freshCount / [Math]::Max(0.001, $freshEncSw.Elapsed.TotalSeconds), 3)
        avgSecPerRun = [Math]::Round($freshEncSw.Elapsed.TotalSeconds / $freshCount, 3)
        avgBootMs = [Math]::Round(($freshEncResults | ForEach-Object { $_.avgBootMs } | Measure-Object -Average).Average, 1)
    }
    freshFullRun = [ordered]@{
        runs = $freshCount
        totalWallSec = [Math]::Round($freshRunSw.Elapsed.TotalSeconds, 3)
        throughputPerSec = [Math]::Round($freshCount / [Math]::Max(0.001, $freshRunSw.Elapsed.TotalSeconds), 3)
        avgSecPerRun = [Math]::Round($freshRunSw.Elapsed.TotalSeconds / $freshCount, 3)
        avgBootMs = [Math]::Round(($freshRunResults | ForEach-Object { $_.avgBootMs } | Measure-Object -Average).Average, 1)
    }
    pooledEncounterSingle = $pooledEncSingle
    pooledFullRunSingle = $pooledRunSingle
    determinismEncounter = $detEnc
    determinismFullRun = $detRun
    encounterScaling = $encScaling
    fullRunScaling = $runScaling
}

$summaryJsonPath = Join-Path $benchRoot 'benchmark-results.json'
$summary | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $summaryJsonPath -Encoding utf8
Write-Host "[bench] Saved results to $summaryJsonPath"
