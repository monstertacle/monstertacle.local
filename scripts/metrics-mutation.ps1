[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $OutputDirectory,
    [Parameter(Mandatory)] [string[]] $ProductSources
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/..").Path
$limits = Get-Content -Raw (Join-Path $root 'codemetr-indicators.json') | ConvertFrom-Json -AsHashtable
# A unique destination ensures an interrupted runner can never reuse an old score.
$run = Join-Path $OutputDirectory ('mutation/' + [guid]::NewGuid().ToString('N'))
$framework = if ($IsWindows) { 'net11.0-windows' } else { 'net11.0' }
Push-Location "$root/tests/Monstertacle.Local.Tests"
try {
    dotnet tool run dotnet-stryker -- --project Monstertacle.Local.csproj --target-framework $framework `
        --reporter Json --output $run --concurrency 4 --break-at $limits.minMutationScore --break-on-initial-test-failure
    $runnerCode = $LASTEXITCODE
} finally { Pop-Location }
$raw = Join-Path $run 'reports/mutation-report.json'
if (!(Test-Path $raw -PathType Leaf)) { throw "Stryker produced no mutation report (exit $runnerCode)." }
$evidence = Get-Content -Raw $raw | ConvertFrom-Json -AsHashtable -Depth 100
$measured = foreach ($entry in $evidence.files.GetEnumerator()) {
    $path = [IO.Path]::GetFullPath($entry.Key, $evidence.projectRoot)
    $relative = [IO.Path]::GetRelativePath($root, $path).Replace('\', '/')
    if ($relative -cnotin $ProductSources) { throw "Unexpected mutation source $relative." }
    if (![string]::Equals([IO.File]::ReadAllText($path), $entry.Value.source, [StringComparison]::Ordinal)) {
        throw "Mutation source differs from the checkout for $relative."
    }
    $relative
}
if (!$measured -or (Compare-Object $ProductSources $measured)) { throw 'Mutation report does not cover the complete product source inventory.' }
$file = Join-Path $OutputDirectory 'mutation.json'
dotnet tool run codemetr-csharp -- analyze src --mutation-report $raw > $file
if ($LASTEXITCODE) { throw 'Codemetr rejected the Stryker report.' }
$metric = (Get-Content -Raw $file | ConvertFrom-Json -AsHashtable).mutation
Write-Host ("Mutation score {0:N1}% over {1} detected and {2} undetected mutants." -f $metric.score, $metric.detected, $metric.undetected)
if ($runnerCode -or $metric.sha256 -ne (Get-FileHash $raw).Hash -or !$metric.statusCounts.Killed -or
    $metric.statusCounts.RuntimeError -or $metric.statusCounts.Pending -or $null -eq $metric.score -or $metric.score -lt $limits.minMutationScore) {
    throw "Mutation gate failed (minimum $($limits.minMutationScore)%, runner exit $runnerCode). See $file and $raw."
}
$assessed = $metric.detected + $metric.undetected
$total = $assessed + $metric.excluded
if (100 * $metric.excluded / $total -gt $limits.maxExcludedMutantPercentage -or
    100 * $metric.statusCounts.Timeout / $assessed -gt $limits.maxTimeoutMutantPercentage -or
    100 * $metric.statusCounts.NoCoverage / $assessed -gt $limits.maxUncoveredMutantPercentage) {
    throw "Excess excluded, timed-out or uncovered mutants. See $file."
}
