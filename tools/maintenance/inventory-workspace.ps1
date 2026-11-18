#requires -Version 7.0

<##
.SYNOPSIS
Creates a size inventory for generated workspace output.

.DESCRIPTION
The inventory is read-only. It classifies top-level generated content into
run, native-build, snapshot, logs, and planning-docs categories. Reparse
points are skipped and never followed.
#>

[CmdletBinding()]
param(
    [string]$OutputPath = '.build/workspace-inventory.json',
    [switch]$NoWrite
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$output = if ([IO.Path]::IsPathRooted($OutputPath)) { [IO.Path]::GetFullPath($OutputPath) } else { [IO.Path]::GetFullPath((Join-Path $repoRoot $OutputPath)) }
$buildRoot = Join-Path $repoRoot '.build'

function Test-ReparsePoint {
    param([Parameter(Mandatory)][IO.FileSystemInfo]$Item)
    return (($Item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0)
}

function Get-TreeInventory {
    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][string]$Category,
        [Parameter(Mandatory)][string]$RelativeRoot
    )

    $resolved = [IO.Path]::GetFullPath($Path)
    if (-not (Test-Path -LiteralPath $resolved)) { return @() }

    $files = [Collections.Generic.List[object]]::new()
    $directories = [Collections.Generic.Stack[IO.DirectoryInfo]]::new()
    $rootItem = Get-Item -LiteralPath $resolved -Force
    if ($rootItem -is [IO.FileInfo]) {
        if (-not (Test-ReparsePoint $rootItem)) {
            [void]$files.Add([pscustomobject]@{
                category = $Category
                path = $RelativeRoot.Replace('\', '/')
                bytes = [long]$rootItem.Length
                modifiedUtc = $rootItem.LastWriteTimeUtc.ToString('o')
            })
        }
        return @($files)
    }

    if (Test-ReparsePoint $rootItem) { return @() }
    $directories.Push([IO.DirectoryInfo]$rootItem)
    while ($directories.Count -gt 0) {
        $current = $directories.Pop()
        foreach ($entry in $current.EnumerateFileSystemInfos('*', [IO.EnumerationOptions]@{
            AttributesToSkip = [IO.FileAttributes]::None
            IgnoreInaccessible = $false
            RecurseSubdirectories = $false
            ReturnSpecialDirectories = $false
        })) {
            if (Test-ReparsePoint $entry) { continue }
            if ($entry -is [IO.DirectoryInfo]) {
                $directories.Push([IO.DirectoryInfo]$entry)
                continue
            }
            $relative = $entry.FullName.Substring($repoRoot.Length).TrimStart('\', '/')
            [void]$files.Add([pscustomobject]@{
                category = $Category
                path = $relative.Replace('\', '/')
                bytes = [long]$entry.Length
                modifiedUtc = $entry.LastWriteTimeUtc.ToString('o')
            })
        }
    }
    return @($files)
}

function Get-CategoryInventory {
    param([Parameter(Mandatory)][string]$Category)

    switch ($Category) {
        'run' { return Get-TreeInventory (Join-Path $buildRoot 'runs') 'run' '.build/runs' }
        'native-build' { return Get-TreeInventory (Join-Path $buildRoot 'native-build') 'native-build' '.build/native-build' }
        'snapshot' {
            return @(
                Get-TreeInventory (Join-Path $repoRoot 'local-mods') 'snapshot' 'local-mods'
                Get-TreeInventory (Join-Path $buildRoot 'pinned-inputs') 'snapshot' '.build/pinned-inputs'
            )
        }
        'planning-docs' {
            $roots = @('README.md', 'AGENTS.md', 'GLOSSARY.md', 'docs')
            $rows = [Collections.Generic.List[object]]::new()
            foreach ($root in $roots) {
                foreach ($row in @(Get-TreeInventory (Join-Path $repoRoot $root) 'planning-docs' $root)) { [void]$rows.Add($row) }
            }
            return @($rows)
        }
        'logs' {
            $rows = [Collections.Generic.List[object]]::new()
            if (Test-Path -LiteralPath $buildRoot -PathType Container) {
                foreach ($file in Get-ChildItem -LiteralPath $buildRoot -File -Recurse -Force -ErrorAction SilentlyContinue) {
                    if (Test-ReparsePoint $file) { continue }
                    if ($file.Extension.ToLowerInvariant() -notin @('.log', '.trace', '.jsonl')) { continue }
                    $relative = $file.FullName.Substring($repoRoot.Length).TrimStart('\', '/')
                    if ($relative -match '^(\.build/(runs|native-build|pinned-inputs)|local-mods)(/|$)') { continue }
                    [void]$rows.Add([pscustomobject]@{
                        category = 'logs'
                        path = $relative.Replace('\', '/')
                        bytes = [long]$file.Length
                        modifiedUtc = $file.LastWriteTimeUtc.ToString('o')
                    })
                }
            }
            return @($rows)
        }
        default { throw "Unknown inventory category: $Category" }
    }
}

$allRows = [Collections.Generic.List[object]]::new()
$categories = [ordered]@{}
foreach ($category in @('run', 'native-build', 'snapshot', 'logs', 'planning-docs')) {
    $rows = @(Get-CategoryInventory $category)
    $bytes = [long]0
    foreach ($row in $rows) { $bytes += [long]$row.bytes; [void]$allRows.Add($row) }
    $categories[$category] = [ordered]@{
        files = $rows.Count
        bytes = $bytes
        items = $rows
    }
}

$inventory = [ordered]@{
    schema = 'workspace-inventory/v1'
    generatedUtc = [DateTime]::UtcNow.ToString('o')
    repository = $repoRoot
    categories = $categories
    totals = [ordered]@{
        files = $allRows.Count
        bytes = (($allRows | Measure-Object -Property bytes -Sum).Sum ?? 0)
    }
}

$json = $inventory | ConvertTo-Json -Depth 12
if (-not $NoWrite) {
    New-Item -ItemType Directory -Path (Split-Path -Parent $output) -Force | Out-Null
    Set-Content -LiteralPath $output -Value $json -Encoding utf8
    Write-Output "workspace-inventory path=$output files=$($inventory.totals.files) bytes=$($inventory.totals.bytes)"
}
else {
    Write-Output $json
}
