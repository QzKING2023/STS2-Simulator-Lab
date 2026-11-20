#requires -Version 7.0

[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
    [Parameter(Mandatory)][string]$Path,
    [switch]$Apply
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$runsRoot = [IO.Path]::GetFullPath((Join-Path $repoRoot '.build/runs'))
$target = [IO.Path]::GetFullPath($Path)
$prefix = $runsRoot.TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar

if (-not $target.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Probe path must stay under .build/runs: $target"
}
if ([string]::Equals($target, $runsRoot, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The .build/runs root cannot be removed.'
}

$runsItem = Get-Item -LiteralPath $runsRoot -Force -ErrorAction Stop
$targetItem = Get-Item -LiteralPath $target -Force -ErrorAction Stop
if (($runsItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Runs root is a reparse point: $runsRoot" }
if (($targetItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Probe path is a reparse point: $target" }
if (-not ($targetItem -is [IO.DirectoryInfo])) { throw "Probe path is not a directory: $target" }

Write-Output "probe path=$target apply=$([bool]$Apply)"
if (-not $Apply) {
    Write-Output 'NO_DELETE pass -Apply after reviewing the exact path.'
    return
}

if ($PSCmdlet.ShouldProcess($target, 'Remove native probe directory')) {
    Remove-Item -LiteralPath $target -Recurse -Force -ErrorAction Stop
    Write-Output "PASS removed native probe path=$target"
}
