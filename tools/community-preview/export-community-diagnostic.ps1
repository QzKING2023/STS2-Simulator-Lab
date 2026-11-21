#requires -Version 7.0

[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('native', 'native-run', 'mod-worker', 'worker')][string]$Source,
    [string]$InputDirectory = '',
    [string]$OutputDirectory = '',
    [string]$InspectPath = ''
)

$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$project = Join-Path $repoRoot 'tools/community-preview/SimulatorLab.CommunityPreview.csproj'

if ([string]::IsNullOrWhiteSpace($InspectPath)) {
    if ([string]::IsNullOrWhiteSpace($InputDirectory)) {
        throw '-InputDirectory is required when exporting a bundle.'
    }
    $arguments = @('--source', $Source, '--input', $InputDirectory)
    if (-not [string]::IsNullOrWhiteSpace($OutputDirectory)) {
        $arguments += @('--output', $OutputDirectory)
    }
}
else {
    if (-not [string]::IsNullOrWhiteSpace($InputDirectory) -or -not [string]::IsNullOrWhiteSpace($OutputDirectory)) {
        throw '-InspectPath cannot be combined with export options.'
    }
    $arguments = @('--inspect', $InspectPath)
}

& dotnet run --project $project -- @arguments
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}
