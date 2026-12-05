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
$null = [IO.Directory]::CreateDirectory($run)
$workspaces = [IO.Directory]::CreateTempSubdirectory('mst-mut-').FullName
$checkout = Join-Path $workspaces 'checkout'
$controller = [Diagnostics.Process]::GetCurrentProcess()
$started = $controller.StartTime.ToUniversalTime().Ticks
$shell = $controller.MainModule.FileName
$start = [Diagnostics.ProcessStartInfo]::new($shell)
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
if ($IsLinux) {
    # Keep the supervisor alive when the interactive foreground process group receives Ctrl-C.
    $start.FileName = (Get-Command setsid -CommandType Application | Select-Object -First 1).Source
    $start.ArgumentList.Add('--wait')
    $start.ArgumentList.Add($shell)
    $started = (([IO.File]::ReadAllText("/proc/$PID/stat") -replace '^.*\) ', '') -split ' ')[19]
}
foreach ($arg in @('-NoProfile','-NonInteractive','-File',"$PSScriptRoot/metrics-runner.ps1",'-ControllerId',$PID,
        '-ControllerStart',$started,'-RunDirectory',$run,
        '-WorkspaceRoot',$workspaces,'-Framework',$framework,'-Minimum',$limits.minMutationScore)) {
    $start.ArgumentList.Add([string]$arg)
}
$supervisor = $null
try {
    # Give this run a unique executable identity even when a mutant changes its workspace arguments.
    $inputs = @(git -c core.quotepath=false ls-files --cached --others --exclude-standard -- src tests .config/dotnet-tools.json global.json NuGet.Config Monstertacle.Local.slnx 'Directory.Build.*' 'Directory.Packages.*')
    if ($LASTEXITCODE -or !$inputs.Count) { throw 'Cannot enumerate mutation build inputs.' }
    foreach ($inputFile in $inputs) {
        $source = Join-Path $root $inputFile
        if (![IO.File]::Exists($source)) { continue }
        $destination = Join-Path $checkout $inputFile
        $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
        [IO.File]::Copy($source, $destination)
    }
    $supervisor = [Diagnostics.Process]::Start($start)
    while (!$supervisor.WaitForExit(500)) { }
    $runnerCode = $supervisor.ExitCode
} finally {
    [IO.File]::WriteAllText("$run/stop", '')
    if ($supervisor) {
        if (!$supervisor.WaitForExit(30000)) { throw 'Mutation supervisor is still cleaning up its private workspaces.' }
        $supervisor.Dispose()
    } elseif ([IO.Directory]::Exists($workspaces)) { [IO.Directory]::Delete($workspaces) }
    $controller.Dispose()
}
$journal = Join-Path $run 'supervisor.log'
if (Test-Path -LiteralPath $journal) { Get-Content -LiteralPath $journal | Out-Host }
$raw = Join-Path $run 'reports/mutation-report.json'
if (!(Test-Path $raw -PathType Leaf)) { throw "Stryker produced no mutation report (exit $runnerCode)." }
$evidence = Get-Content -Raw $raw | ConvertFrom-Json -AsHashtable -Depth 100
$measured = foreach ($entry in $evidence.files.GetEnumerator()) {
    $path = [IO.Path]::GetFullPath($entry.Key, $evidence.projectRoot)
    $relative = [IO.Path]::GetRelativePath($checkout, $path).Replace('\', '/')
    if ($relative -cnotin $ProductSources) { throw "Unexpected mutation source $relative." }
    if (![string]::Equals([IO.File]::ReadAllText((Join-Path $root $relative)), $entry.Value.source, [StringComparison]::Ordinal)) {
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
