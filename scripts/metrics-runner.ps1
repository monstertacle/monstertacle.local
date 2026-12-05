[CmdletBinding()]
param(
    [Parameter(Mandatory)] [int] $ControllerId,
    [Parameter(Mandatory)] [long] $ControllerStart,
    [Parameter(Mandatory)] [string] $WorkspaceRoot,
    [Parameter(Mandatory)] [string] $RunDirectory,
    [Parameter(Mandatory)] [string] $Framework,
    [Parameter(Mandatory)] [int] $Minimum
)
$ErrorActionPreference = 'Stop'
$testProject = (Resolve-Path "$WorkspaceRoot/checkout/tests/Monstertacle.Local.Tests").Path
$assembly = [IO.Path]::GetFullPath("$testProject/bin/Debug/$Framework/monstertacle.dll")
$peerAssembly = [IO.Path]::GetFullPath("$WorkspaceRoot/checkout/tests/AcpPeer/bin/Debug/net11.0/AcpPeer.dll")
$separator = [regex]::Escape([IO.Path]::DirectorySeparatorChar.ToString())
$workspacePattern = [regex]::Escape($WorkspaceRoot) + $separator + 'mst-tests-[0-9a-f]{32}' + $separator + 'workspace with spaces'
$windowsHostCommand = '^(?:"[^"]+"|\S+)\s+"?' + [regex]::Escape($assembly) + '"?(?:\s|$)'

$escapedPeer = [regex]::Escape($peerAssembly)
$windowsPeerCommand = '^(?:"[^"]+"|\S+)\s+(?:"' + $escapedPeer + '"|(?=\S+\s*$)' + $escapedPeer + ')\s*$'

function Stop-FixtureProcess([int] $processId, [string] $scope) {
    try { $fixtureProcess = [Diagnostics.Process]::GetProcessById($processId); $null = $fixtureProcess.Handle }
    catch [ArgumentException] { return } catch [InvalidOperationException] { return }
    try {
        # Re-read identity after acquiring a process handle, so a recycled candidate PID cannot authorize a kill.
        if ($IsWindows) {
            $candidate = Get-CimInstance Win32_Process -Filter "ProcessId = $processId AND Name = 'dotnet.exe'"
            $expectedCommand = if ($scope -eq 'Peers') { $windowsPeerCommand } else { $windowsHostCommand }
            if (!$candidate -or $candidate.CommandLine -notmatch $expectedCommand) { return }
            $workspace = if ($candidate.CommandLine -match ('\s--workspace\s+"(' + $workspacePattern + ')"\s*$')) { $Matches[1] }
        } else {
            try {
                $command = [IO.File]::ReadAllText("/proc/$processId/cmdline").Split([char]0, [StringSplitOptions]::RemoveEmptyEntries)
            } catch [IO.IOException] { return } catch [UnauthorizedAccessException] { return }
            if ($command.Count -lt 2 -or [IO.Path]::GetFileName($command[0]) -cne 'dotnet') { return }
            if ($scope -eq 'Peers') {
                if ($command.Count -ne 2 -or $command[1] -cne $peerAssembly) { return }
            } elseif ($command[1] -cne $assembly) { return }
            $workspace = if ($command.Count -eq 5 -and $command[3] -ceq '--workspace' -and $command[4] -cmatch ('^' + $workspacePattern + '$')) { $command[4] }
        }
        if ($scope -eq 'OrphanHosts' -and $workspace) {
            $marker = Join-Path ([IO.Path]::GetDirectoryName($workspace)) '.testhost-pid'
            if ([IO.File]::Exists($marker)) {
                try {
                    $testHostId = 0
                    if (![int]::TryParse([IO.File]::ReadAllText($marker), [ref]$testHostId)) { return }
                    if (Get-Process -Id $testHostId -ErrorAction SilentlyContinue) { return }
                } catch [IO.IOException] { return }
            }
        }
        if (!$fixtureProcess.HasExited) {
            $fixtureProcess.Kill()
            if ($scope -eq 'Peers') { Add-Content -LiteralPath $journal -Value "Stopped private ACP test peer $processId." }
        }
        if (!$fixtureProcess.WaitForExit(3000)) { throw "Isolated fixture process $processId did not stop." }
    } catch [InvalidOperationException] { } finally { $fixtureProcess.Dispose() }
}

function Clear-FixtureProcesses([ValidateSet('OrphanHosts','AllHosts','Peers')] [string] $scope) {
    if ($IsWindows) {
        $tag = [IO.Path]::GetFileName($WorkspaceRoot)
        foreach ($candidate in Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe' AND CommandLine LIKE '%$tag%'") {
            Stop-FixtureProcess $candidate.ProcessId $scope
        }
        return
    }
    foreach ($directory in [IO.Directory]::EnumerateDirectories('/proc')) {
        $id = 0
        if (![int]::TryParse([IO.Path]::GetFileName($directory), [ref]$id)) { continue }
        try {
            if ([IO.File]::ReadAllText("$directory/comm").TrimEnd() -cne 'dotnet') { continue }
            if (![IO.File]::ReadAllText("$directory/cmdline").Contains($WorkspaceRoot, [StringComparison]::Ordinal)) { continue }
        } catch [IO.IOException] { continue } catch [UnauthorizedAccessException] { continue }
        Stop-FixtureProcess $id $scope
    }
}

function Remove-FixtureDirectory {
    if (!(Test-Path -LiteralPath $WorkspaceRoot)) { return }
    for ($attempt = 0; ; $attempt++) {
        # End hosts before looking for peers they could have launched during the host scan.
        Clear-FixtureProcesses AllHosts
        Clear-FixtureProcesses Peers
        try {
            # Windows build outputs can carry the read-only attribute, and a just-exited testhost can hold a transient file lock.
            Remove-Item -LiteralPath $WorkspaceRoot -Recurse -Force -ErrorAction Stop
            return
        } catch {
            if ($attempt -ge 15) {
                if ([IO.File]::Exists($peerAssembly)) {
                    Add-Content -LiteralPath $journal -Value "ACP test assembly attributes: $([IO.File]::GetAttributes($peerAssembly)); cleanup HRESULT: $($_.Exception.HResult)."
                }
                throw
            }
            Start-Sleep -Seconds 1
        }
    }
}

$journal = Join-Path $RunDirectory 'supervisor.log'
$controller = $null
$runner = $null
$result = 1
try {
    $controller = [Diagnostics.Process]::GetProcessById($ControllerId)
    $started = if ($IsLinux) { (([IO.File]::ReadAllText("/proc/$ControllerId/stat") -replace '^.*\) ', '') -split ' ')[19] }
        else { $controller.StartTime.ToUniversalTime().Ticks }
    if ([long]$started -ne $ControllerStart) { throw 'Mutation controller identity changed.' }
    $start = [Diagnostics.ProcessStartInfo]::new((Get-Command dotnet -CommandType Application | Select-Object -First 1).Source)
    $start.WorkingDirectory = $testProject
    $start.UseShellExecute = $false
    # Build services must release all handles on this run's private checkout when the build ends.
    $start.Environment['MSBUILDDISABLENODEREUSE'] = '1'
    $start.Environment['DOTNET_CLI_USE_MSBUILD_SERVER'] = '0'
    $start.Environment['UseSharedCompilation'] = 'false'
    $start.Environment['MONSTERTACLE_TEST_ROOT'] = $WorkspaceRoot
    $start.Environment['MONSTERTACLE_STATE_HOME'] = Join-Path $WorkspaceRoot 'state'
    foreach ($arg in @('tool','run','dotnet-stryker','--','--project','Monstertacle.Local.csproj','--target-framework',$Framework,
            '--reporter','Json','--output',$RunDirectory,'--concurrency','4','--break-at',$Minimum,'--break-on-initial-test-failure')) {
        $start.ArgumentList.Add([string]$arg)
    }
    $runner = [Diagnostics.Process]::Start($start)
    while (!$runner.WaitForExit(1500)) {
        if ($controller.HasExited -or (Test-Path "$RunDirectory/stop")) { throw 'Mutation controller stopped.' }
        Clear-FixtureProcesses OrphanHosts
    }
    $result = $runner.ExitCode
    Add-Content -LiteralPath $journal -Value "Stryker exited with code $result."
} catch {
    Add-Content -LiteralPath $journal -Value "Mutation runner failed: $($_.Exception.Message)"
    throw
} finally {
    try {
        if ($runner -and !$runner.HasExited) { $runner.Kill($true); $runner.WaitForExit() }
        Remove-FixtureDirectory
        Add-Content -LiteralPath $journal -Value 'Private host and directory cleanup completed.'
    } catch {
        Add-Content -LiteralPath $journal -Value "Private cleanup failed: $($_.Exception.Message)"
        throw
    } finally {
        if ($runner) { $runner.Dispose() }
        if ($controller) { $controller.Dispose() }
    }
}
exit $result
