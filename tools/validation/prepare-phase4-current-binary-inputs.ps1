[CmdletBinding()]
param(
    [string]$SnapshotRoot = 'local-mods/workshop-snapshot-20261116-135113',
    [string]$OutputRoot = '.build/pinned-inputs'
)

$ErrorActionPreference = 'Stop'
$lab = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$snapshot = [IO.Path]::GetFullPath((Join-Path $lab $SnapshotRoot))
$output = [IO.Path]::GetFullPath((Join-Path $lab $OutputRoot))
$buildRoot = [IO.Path]::GetFullPath((Join-Path $lab '.build'))
$buildPrefix = $buildRoot.TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
if (!$output.StartsWith($buildPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw "OutputRoot must stay inside Lab .build: $output"
}

function Remove-SafeBuildDir([string]$path) {
    if (Test-Path -LiteralPath $path) {
        $item = Get-Item -LiteralPath $path -Force
        if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw "Refusing to delete reparse point directory: $path"
        }
        Remove-Item -LiteralPath $path -Recurse -Force
    }
}

function Sha256([string]$path) { (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant() }
function RequireFile([string]$path) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required current Workshop file is missing: $path" }
}
function WriteJson([string]$path, [object]$value) {
    $value | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $path -Encoding UTF8
}

$solverSource = Join-Path $snapshot '3790899961'
$solverDll = Join-Path $solverSource 'CombatSolver.dll'
$solverManifest = Join-Path $solverSource 'CombatSolver.json'
$solverLicense = Join-Path $solverSource 'LICENSE'
RequireFile $solverDll
RequireFile $solverManifest
RequireFile $solverLicense
$solverOut = Join-Path $output 'phase4-current-combatsolver-0.51.5'
Remove-SafeBuildDir $solverOut
New-Item -ItemType Directory -Path $solverOut -Force | Out-Null
Copy-Item $solverDll (Join-Path $solverOut 'CombatSolver.dll')
Copy-Item $solverManifest (Join-Path $solverOut 'CombatSolver.json')
Copy-Item $solverLicense (Join-Path $solverOut 'LICENSE')
WriteJson (Join-Path $solverOut 'solver-lock.json') ([ordered]@{
    schema = 'solver-binary-inputs/v1'
    version = '0.51.5'
    assemblies = @([ordered]@{ name = 'CombatSolver'; file = 'CombatSolver.dll'; sha256 = Sha256 (Join-Path $solverOut 'CombatSolver.dll') })
    source = @()
    licenseSha256 = Sha256 (Join-Path $solverOut 'LICENSE')
    manifestSha256 = Sha256 (Join-Path $solverOut 'CombatSolver.json')
    producer = "$SnapshotRoot/3790899961"
})

$foreseerSource = Join-Path $snapshot '3747531952'
$foreseerDll = Join-Path $foreseerSource 'lib/0.15.2/RandomForeseer.dll'
$foreseerManifest = Join-Path $foreseerSource 'RandomForeseer.json'
RequireFile $foreseerDll
RequireFile $foreseerManifest
$foreseerOut = Join-Path $output 'phase4-current-foreseer-0.15.2'
Remove-SafeBuildDir $foreseerOut
New-Item -ItemType Directory -Path $foreseerOut -Force | Out-Null
Copy-Item $foreseerDll (Join-Path $foreseerOut 'RandomForeseer.dll')
Copy-Item $foreseerManifest (Join-Path $foreseerOut 'RandomForeseer.json')
WriteJson (Join-Path $foreseerOut 'input-lock.json') ([ordered]@{
    schema = 'foreseer-binary-inputs/v1'
    version = '0.15.2'
    inputs = @()
    assemblies = @([ordered]@{ name = 'RandomForeseer'; file = 'RandomForeseer.dll'; sha256 = Sha256 (Join-Path $foreseerOut 'RandomForeseer.dll') })
    manifestSha256 = Sha256 (Join-Path $foreseerOut 'RandomForeseer.json')
    producer = "$SnapshotRoot/3747531952/lib/0.15.2"
})

[ordered]@{
    solverSnapshot = $solverOut
    solverVersion = '0.51.5'
    foreseerSnapshot = $foreseerOut
    foreseerVersion = '0.15.2'
} | ConvertTo-Json
