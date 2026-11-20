#requires -Version 7.0

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$DllPath,
    [string]$FixturePath = 'tests/fixtures/native-runtime-rng-inventory.json'
)

$ErrorActionPreference = 'Stop'
$dll = [IO.Path]::GetFullPath($DllPath)
$fixture = [IO.Path]::GetFullPath($FixturePath)
if (-not (Test-Path -LiteralPath $dll -PathType Leaf)) { throw "NativeRun DLL not found: $dll" }
if (-not (Test-Path -LiteralPath $fixture -PathType Leaf)) { throw "RNG inventory fixture not found: $fixture" }

function Invoke-InventoryCase {
    param(
        [Parameter(Mandatory)][string]$Name,
        [Parameter(Mandatory)][int]$ExpectedExit
    )

    $output = @(& dotnet $dll --check-runtime-rng-inventory $fixture $Name 2>&1)
    $actualExit = $LASTEXITCODE
    if ($actualExit -ne $ExpectedExit) {
        throw "RNG inventory case '$Name' exited $actualExit, expected $ExpectedExit. Output: $($output -join ' ')"
    }
    if ($ExpectedExit -eq 1 -and -not (($output -join "`n") -match 'Runtime RNG inventory mismatch')) {
        throw "RNG inventory case '$Name' did not report the expected rejection. Output: $($output -join ' ')"
    }
    Write-Output "PASS runtime RNG inventory case=$Name exit=$actualExit"
}

Invoke-InventoryCase -Name 'fourStream' -ExpectedExit 0
Invoke-InventoryCase -Name 'legacyThreeStream' -ExpectedExit 0
Invoke-InventoryCase -Name 'unknownStream' -ExpectedExit 1
