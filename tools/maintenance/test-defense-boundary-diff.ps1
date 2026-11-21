[CmdletBinding()]
param(
    [string]$BaseRevision = "",
    [string]$Repository = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($Repository)) {
    $Repository = (Get-Location).Path
}

$repoRoot = (& git -C $Repository rev-parse --show-toplevel).Trim()
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($repoRoot)) {
    throw "The repository root could not be resolved from '$Repository'."
}

function Read-GitDiff {
    param([string[]]$Arguments)

    $lines = @(& git -C $repoRoot @Arguments)
    if ($LASTEXITCODE -ne 0) {
        throw "git diff failed: git $($Arguments -join ' ')"
    }
    return $lines
}

function Get-AddedLines {
    param([string[]]$DiffLines)

    $path = $null
    foreach ($line in $DiffLines) {
        if ($line.StartsWith("+++ b/", [StringComparison]::Ordinal)) {
            $path = $line.Substring(6)
            continue
        }
        $isAdded = $line.StartsWith("+", [StringComparison]::Ordinal)
        $isHeader = $line.StartsWith("+++", [StringComparison]::Ordinal)
        if ($isAdded -and (-not $isHeader) -and $null -ne $path) {
            [pscustomobject]@{ Path = $path; Text = $line.Substring(1) }
        }
    }
}

function Test-PolicyPath {
    param([string]$Path)

    $normalized = $Path.Replace('\', '/')
    $isDocumentation = $normalized.StartsWith("docs/", [StringComparison]::OrdinalIgnoreCase)
    $isFixture = $normalized.Contains("/fixtures/", [StringComparison]::OrdinalIgnoreCase)
    $isRootFixture = $normalized.StartsWith("tests/fixtures/", [StringComparison]::OrdinalIgnoreCase)
    if ($isDocumentation -or $isFixture -or $isRootFixture) {
        return $false
    }
    return $normalized -match "\.(cs|csproj|props|targets|ps1|py|json|yml|yaml)$"
}

$rules = @(
    [pscustomobject]@{
        Name = "game version literal"
        Pattern = '(?i)\b(?:targetGameVersion|TargetGameVersion|gameVersion|GameVersion)\s*[:=]\s*["''][0-9]+\.[0-9]+\.[0-9]+(?:[-+][0-9A-Za-z.-]+)?["'']'
    },
    [pscustomobject]@{
        Name = "game commit literal"
        Pattern = '(?i)\b(?:gameCommit|GameCommit)\s*[:=]\s*["''][0-9a-f]{7,40}["'']'
    },
    [pscustomobject]@{
        Name = "assembly hash literal"
        Pattern = '(?i)\b(?:mainAssemblyHash|MainAssemblyHash)\s*[:=]\s*[1-9][0-9]*\b'
    },
    [pscustomobject]@{
        Name = "SHA-256 literal"
        Pattern = '(?i)\b(?:gameReleaseInfoSha256|GameReleaseInfoSha256|snapshotContentSha256|SnapshotContentSha256|snapshotManifestSha256|SnapshotManifestSha256)\s*[:=]\s*["''][0-9a-f]{64}["'']'
    },
    [pscustomobject]@{
        Name = "build identifier literal"
        Pattern = '(?i)\b(?:lastBuildId|LastBuildID|lastBuildID)\s*[:=]\s*["''][0-9]+["'']'
    }
)

$diffSets = @()
if ([string]::IsNullOrWhiteSpace($BaseRevision) -or $BaseRevision -match '^0+$') {
    $diffSets += ,(Read-GitDiff @("diff", "--unified=0", "--no-ext-diff", "HEAD", "--"))
    $diffSets += ,(Read-GitDiff @("diff", "--cached", "--unified=0", "--no-ext-diff", "--", "."))
    $scope = "working tree against HEAD"
}
else {
    $diffSets += ,(Read-GitDiff @("diff", "--unified=0", "--no-ext-diff", "$BaseRevision...HEAD", "--"))
    $scope = "$BaseRevision...HEAD"
}

$violations = [System.Collections.Generic.List[object]]::new()
foreach ($diff in $diffSets) {
    foreach ($added in Get-AddedLines $diff) {
        if (!(Test-PolicyPath $added.Path)) { continue }
        foreach ($rule in $rules) {
            if ($added.Text -match $rule.Pattern) {
                $violations.Add([pscustomobject]@{
                    Path = $added.Path
                    Rule = $rule.Name
                    Text = $added.Text.Trim()
                })
            }
        }
    }
}

if ($violations.Count -gt 0) {
    foreach ($violation in $violations) {
        Write-Error ("Defense-boundary violation ({0}) in {1}: {2}" -f $violation.Rule, $violation.Path, $violation.Text)
    }
    exit 1
}

Write-Output "PASS defense-boundary diff probe: $scope; no new version, commit, build, or digest pins"
