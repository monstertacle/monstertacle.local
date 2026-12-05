[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Cli,
    [Parameter(Mandatory)][string]$Workspace,
    [Parameter(Mandatory)][string]$SourceRoot,
    [Parameter(Mandatory)][guid]$SourceOwner,
    [Parameter(Mandatory)][guid]$SourceEpoch,
    [Parameter(Mandatory)][string]$DestinationRoot,
    [Parameter(Mandatory)][guid]$DestinationOwner,
    [Parameter(Mandatory)][guid]$DestinationEpoch
)
$ErrorActionPreference = 'Stop'
$executable = (Resolve-Path -LiteralPath $Cli).Path
$directory = (Resolve-Path -LiteralPath $Workspace).Path
$roots = @((Resolve-Path -LiteralPath $SourceRoot).Path, (Resolve-Path -LiteralPath $DestinationRoot).Path)
if ($roots[0] -eq $roots[1] -or $SourceOwner -eq $DestinationOwner) { throw 'Two distinct enrolled owners are required.' }

function Invoke-Owner([string]$Root, [string[]]$Arguments) {
    $start = [Diagnostics.ProcessStartInfo]::new($executable)
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.Environment['MONSTERTACLE_STATE_HOME'] = $Root
    foreach ($arg in ($Arguments + @('--workspace', $directory, '--json'))) { $start.ArgumentList.Add($arg) }
    $process = [Diagnostics.Process]::Start($start)
    try {
        $json = $process.StandardOutput.ReadToEndAsync()
        if (!$process.WaitForExit(35000)) { $process.Kill(); throw 'Owner acknowledgement unavailable. Inspect both admissions.' }
        if ($process.ExitCode) { throw 'Owner refused the operation. Inspect both admissions.' }
        $reply = ($json.GetAwaiter().GetResult() | ConvertFrom-Json)
        if (!$reply.ok -or !$reply.admission) { throw 'Owner returned no admission state.' }
        return $reply.admission
    } finally { $process.Dispose() }
}

# Cooperating transfers take locks at both roots, in a consistent order, before either can resume.
$locks = [Collections.Generic.List[IDisposable]]::new()
try {
    foreach ($root in ($roots | Sort-Object -CaseSensitive)) {
        $locks.Add([IO.File]::Open((Join-Path $root 'local-owner-transfer.lock'), 'OpenOrCreate', 'ReadWrite', 'None'))
    }
    $source = Invoke-Owner $roots[0] @('admission')
    $destination = Invoke-Owner $roots[1] @('admission')
    if ($source.owner -ne $SourceOwner -or $destination.owner -ne $DestinationOwner -or
        !$source.workspace -or $source.workspace -ne $destination.workspace) { throw 'Workspace or enrolled owner mismatch.' }
    if (!$source.writersDrained -or !$destination.writersDrained -or
        $source.epoch -ne $SourceEpoch -or $destination.epoch -ne $DestinationEpoch) {
        throw 'Both owners must report the specified drain generation and zero outstanding writers.'
    }
    $opened = Invoke-Owner $roots[1] @('resume-admission', $DestinationEpoch.ToString())
    $sourceAfter = Invoke-Owner $roots[0] @('admission')
    if ($opened.epoch -or $opened.owner -ne $DestinationOwner -or
        !$sourceAfter.writersDrained -or $sourceAfter.epoch -ne $SourceEpoch -or $sourceAfter.owner -ne $SourceOwner) {
        throw 'Transfer acknowledgement incomplete. Inspect both admissions.'
    }
    [pscustomobject]@{workspace=$source.workspace; closedOwner=$SourceOwner; openOwner=$DestinationOwner} | ConvertTo-Json -Compress
} finally {
    foreach ($handle in $locks) { $handle.Dispose() }
}
