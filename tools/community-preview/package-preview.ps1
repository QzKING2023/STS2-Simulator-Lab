#requires -Version 7.0

<##
.SYNOPSIS
Builds a reviewable Developer Compatibility Preview package under .build.

.DESCRIPTION
The package is assembled from explicit source and documentation paths. Game
and Mod inputs are never copied. By default the script publishes the
community preview as a single-file runner. An existing runner may be supplied
with -RunnerPath; it is copied into the package's runner directory and is the
only binary permitted in the package.
##>
[CmdletBinding()]
param(
    [string]$OutputDirectory = '',
    [string]$RunnerPath = '',
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$labRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$buildRoot = [IO.Path]::GetFullPath((Join-Path $labRoot '.build'))
$outputRoot = if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    Join-Path $buildRoot 'community-preview-package'
} else {
    [IO.Path]::GetFullPath($OutputDirectory, $labRoot)
}

function Assert-UnderBuildRoot {
    param([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)][string]$Description)
    $full = [IO.Path]::GetFullPath($Path)
    $prefix = $buildRoot.TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    if (-not $full.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "$Description must stay under .build: $full"
    }
    $cursor = $buildRoot
    foreach ($segment in ([IO.Path]::GetRelativePath($buildRoot, $full) -split '[\\/]') | Where-Object { $_ }) {
        $item = Get-Item -LiteralPath $cursor -Force -ErrorAction SilentlyContinue
        if ($null -ne $item -and (Test-ReparsePoint $item)) {
            throw "$Description crosses a reparse point: $($item.FullName)"
        }
        $cursor = Join-Path $cursor $segment
    }
    $finalItem = Get-Item -LiteralPath $cursor -Force -ErrorAction SilentlyContinue
    if ($null -ne $finalItem -and (Test-ReparsePoint $finalItem)) {
        throw "$Description is a reparse point: $cursor"
    }
    return $full
}

function Test-ReparsePoint {
    param([Parameter(Mandatory)][IO.FileSystemInfo]$Item)
    return (($Item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0)
}

function Remove-OutputSafely {
    param([Parameter(Mandatory)][string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return }
    $item = Get-Item -LiteralPath $Path -Force
    if (-not ($item -is [IO.DirectoryInfo]) -or (Test-ReparsePoint $item)) {
        throw "Package output is not a plain directory: $Path"
    }
    foreach ($child in Get-ChildItem -LiteralPath $Path -Recurse -Force) {
        if (Test-ReparsePoint $child) {
            throw "Package output contains a reparse point: $($child.FullName)"
        }
    }
    Remove-Item -LiteralPath $Path -Recurse -Force
}

function Copy-Tree {
    param([Parameter(Mandatory)][string]$RelativePath, [Parameter(Mandatory)][string]$Destination)
    $source = Join-Path $labRoot $RelativePath
    if (-not (Test-Path -LiteralPath $source)) { throw "Package input is missing: $RelativePath" }
    $sourceItem = Get-Item -LiteralPath $source -Force
    if (Test-ReparsePoint $sourceItem) { throw "Package input is a reparse point: $source" }
    foreach ($item in Get-ChildItem -LiteralPath $source -Recurse -Force) {
        if (Test-ReparsePoint $item) { throw "Package input contains a reparse point: $($item.FullName)" }
    }
    $target = Join-Path $Destination $RelativePath
    $parent = Split-Path -Parent $target
    New-Item -ItemType Directory -Path $parent -Force | Out-Null
    Copy-Item -LiteralPath $source -Destination $target -Recurse -Force
}

function Copy-File {
    param([Parameter(Mandatory)][string]$RelativePath, [Parameter(Mandatory)][string]$Destination)
    $source = Join-Path $labRoot $RelativePath
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { throw "Package input is missing: $RelativePath" }
    $sourceItem = Get-Item -LiteralPath $source -Force
    if (Test-ReparsePoint $sourceItem) { throw "Package input is a reparse point: $source" }
    $target = Join-Path $Destination $RelativePath
    $parent = Split-Path -Parent $target
    New-Item -ItemType Directory -Path $parent -Force | Out-Null
    Copy-Item -LiteralPath $source -Destination $target -Force
}

function Remove-GeneratedDirectories {
    param([Parameter(Mandatory)][string]$Root)
    $generated = @(Get-ChildItem -LiteralPath $Root -Recurse -Directory -Force -ErrorAction Stop |
        Where-Object { $_.Name -in @('bin', 'obj', '.build') } |
        Sort-Object { $_.FullName.Length } -Descending)
    foreach ($directory in $generated) {
        if (Test-ReparsePoint $directory) {
            throw "Package source contains a reparse-point generated directory: $($directory.FullName)"
        }
        Remove-Item -LiteralPath $directory.FullName -Recurse -Force
    }
}

$outputRoot = Assert-UnderBuildRoot $outputRoot 'Package output'
$manifestRelative = 'docs/preview/PREVIEW_PACKAGE_MANIFEST.json'
$includedTrees = @('src', 'tests', 'tools/community-preview', 'docs/preview')
$includedFiles = @(
    'README.md',
    'LICENSE',
    'THIRD_PARTY_NOTICES.md',
    'docs/reports/phase0-canonical-input-profile-01131-current.json'
)

if (-not [string]::IsNullOrWhiteSpace($RunnerPath)) {
    $runner = [IO.Path]::GetFullPath($RunnerPath)
    if (-not (Test-Path -LiteralPath $runner -PathType Leaf)) { throw "Runner is missing: $runner" }
    $runnerItem = Get-Item -LiteralPath $runner -Force
    if (Test-ReparsePoint $runnerItem) { throw "Runner is a reparse point: $runner" }
}

$runnerPlan = if ($RunnerPath) {
    [IO.Path]::GetFullPath($RunnerPath)
} else {
    'dotnet publish tools/community-preview/SimulatorLab.CommunityPreview.csproj (win-x64 single-file)'
}
$plan = [ordered]@{
    output = $outputRoot
    runner = $runnerPlan
    included = @($includedTrees + $includedFiles + 'runner/SimulatorLab.CommunityPreview.exe')
    excluded = @('game binaries/assets', 'Mod DLL/EXE/PCK/resource payloads', 'saves, Steam, cloud, Workshop inputs', 'decompiled sources', 'private research and original run directories')
}
if ($DryRun) {
    $plan | ConvertTo-Json -Depth 5
    return
}

New-Item -ItemType Directory -Path $buildRoot -Force | Out-Null
$staging = Join-Path $buildRoot ('.staging-community-preview-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $staging -Force | Out-Null
try {
    foreach ($tree in $includedTrees) { Copy-Tree -RelativePath $tree -Destination $staging }
    foreach ($file in $includedFiles) { Copy-File -RelativePath $file -Destination $staging }
    Remove-GeneratedDirectories -Root $staging
    $runnerTarget = Join-Path $staging 'runner/SimulatorLab.CommunityPreview.exe'
    New-Item -ItemType Directory -Path (Split-Path -Parent $runnerTarget) -Force | Out-Null
    if ($RunnerPath) {
        Copy-Item -LiteralPath ([IO.Path]::GetFullPath($RunnerPath)) -Destination $runnerTarget -Force
    } else {
        $runnerPublishRoot = Join-Path $buildRoot ('.runner-publish-' + [Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $runnerPublishRoot -Force | Out-Null
        try {
            $project = Join-Path $labRoot 'tools/community-preview/SimulatorLab.CommunityPreview.csproj'
            & dotnet publish $project -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o $runnerPublishRoot
            if ($LASTEXITCODE -ne 0) { throw "Runner publish failed with exit code $LASTEXITCODE." }
            $publishedRunner = Join-Path $runnerPublishRoot 'SimulatorLab.CommunityPreview.exe'
            if (-not (Test-Path -LiteralPath $publishedRunner -PathType Leaf)) {
                throw "Runner publish did not produce: $publishedRunner"
            }
            Copy-Item -LiteralPath $publishedRunner -Destination $runnerTarget -Force
        }
        finally {
            if (Test-Path -LiteralPath $runnerPublishRoot) {
                Remove-OutputSafely -Path $runnerPublishRoot
            }
        }
    }

    $manifest = Get-Content -LiteralPath (Join-Path $labRoot $manifestRelative) -Raw | ConvertFrom-Json
    $manifest | Add-Member -NotePropertyName generatedUtc -NotePropertyValue ([DateTime]::UtcNow.ToString('o'))
    $manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $staging 'PACKAGE-MANIFEST.json') -Encoding utf8NoBOM

    $forbidden = @(Get-ChildItem -LiteralPath $staging -Recurse -File -Force | Where-Object {
        $relative = [IO.Path]::GetRelativePath($staging, $_.FullName).Replace('\', '/')
        ($_.Extension -in @('.pck', '.sav', '.res', '.tres')) -or
        ($_.Extension -in @('.dll', '.exe') -and -not $relative.Equals('runner/SimulatorLab.CommunityPreview.exe', [StringComparison]::OrdinalIgnoreCase)) -or
        $relative -match '(^|/)(local-mods|steamapps|saves|workshop|private-research)(/|$)'
    })
    if ($forbidden.Count -gt 0) { throw "Package contains excluded artifacts: $($forbidden.FullName -join ', ')" }

    Remove-OutputSafely -Path $outputRoot
    New-Item -ItemType Directory -Path (Split-Path -Parent $outputRoot) -Force | Out-Null
    Move-Item -LiteralPath $staging -Destination $outputRoot -Force
    Write-Output "Package: $outputRoot"
}
finally {
    if (Test-Path -LiteralPath $staging) {
        Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
    }
}
