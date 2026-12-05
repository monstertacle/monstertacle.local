param([Parameter(Mandatory)][string]$Cli, [Parameter(Mandatory)][string]$Peer)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$cliPath = (Resolve-Path $Cli).Path
$scratch = [IO.Directory]::CreateTempSubdirectory('local-handoff-').FullName
$workspace = (New-Item (Join-Path $scratch 'workspace') -ItemType Directory).FullName
$oldRoot = Join-Path $scratch 'old'
$newRoot = Join-Path $scratch 'new'
$previous = @{}
foreach ($key in 'MONSTERTACLE_STATE_HOME','MONSTERTACLE_ACP_EXECUTABLE','MONSTERTACLE_ACP_ARGS') { $previous[$key] = [Environment]::GetEnvironmentVariable($key) }
$env:MONSTERTACLE_ACP_EXECUTABLE = (Get-Command dotnet).Source
$env:MONSTERTACLE_ACP_ARGS = ConvertTo-Json -AsArray (Resolve-Path $Peer).Path -Compress

function Invoke-TestOwner($root, [string[]]$command, [switch]$Refused) {
    $env:MONSTERTACLE_STATE_HOME = $root
    $reply = & $cliPath @command --workspace $workspace --json | ConvertFrom-Json
    if (($LASTEXITCODE -ne 0) -ne $Refused.IsPresent) { throw "Unexpected exit from $($command[0])" }
    return $reply
}
function Switch-TestOwner($source, $destination, [switch]$Reverse, [switch]$Refused) {
    $from, $to = if ($Reverse) { $newRoot, $oldRoot } else { $oldRoot, $newRoot }
    $caught = $false
    try {
        $helper = Join-Path (Split-Path $cliPath) 'scripts/switch-workspace-owner.ps1'
        $null = & $helper -Cli $cliPath -Workspace $workspace `
            -SourceRoot $from -SourceOwner $source.owner -SourceEpoch $source.epoch `
            -DestinationRoot $to -DestinationOwner $destination.owner -DestinationEpoch $destination.epoch
    } catch { if (!$Refused) { throw }; $caught = $true }
    if ($Refused -and !$caught) { throw 'Expected transfer refusal' }
}
try {
    $first = [guid]::NewGuid().ToString()
    $second = [guid]::NewGuid().ToString()
    $lost = [guid]::NewGuid().ToString()
    $digest = (Invoke-TestOwner $oldRoot @('run','--id',$first,'old result')).sha256
    $old = (Invoke-TestOwner $oldRoot @('drain')).admission
    $new = (Invoke-TestOwner $newRoot @('drain')).admission
    if (!$digest -or $old.owner -eq $new.owner -or $old.workspace -ne $new.workspace) { throw 'Private owner binding missing' }
    $wrong = $new.PSObject.Copy()
    $wrong.epoch = [guid]::NewGuid().ToString()
    Switch-TestOwner $old $wrong -Refused
    Switch-TestOwner $old $new
    $blocked = Invoke-TestOwner $oldRoot @('run','--id',$second,'new result') -Refused
    if ($blocked.error -ne 'workspace_drained') { throw 'Source admitted a new writer' }
    $result = Invoke-TestOwner $newRoot @('run','--id',$second,'new result')
    $null = Invoke-TestOwner $newRoot @('host-stop')
    $repeat = Invoke-TestOwner $newRoot @('run','--id',$second,'new result')
    if (!$result.sha256 -or $result.sha256 -ne $repeat.sha256) { throw 'Lost result custody after retry' }
    $null = Invoke-TestOwner $newRoot @('run','--id',$lost,'lose-response') -Refused
    $blocked = (Invoke-TestOwner $newRoot @('drain')).admission
    if ($blocked.writersDrained -or $blocked.uncertain -ne 1) { throw 'Uncertain writer missing' }
    Switch-TestOwner $blocked $old -Reverse -Refused
    if (!(Invoke-TestOwner $oldRoot @('admission')).admission.writersDrained) { throw 'Rollback reopened old writer during uncertainty' }
    $case = Invoke-TestOwner $newRoot @('recovery',$lost)
    $null = Invoke-TestOwner $newRoot @('confirm-ended',$lost,'--decision',[guid]::NewGuid().ToString(),'--revision',$case.revision,
        '--reason','Disposable test peer exited','--evidence','fixture-exit')
    $cleared = (Invoke-TestOwner $newRoot @('admission')).admission
    Switch-TestOwner $cleared $old -Reverse
    $null = Invoke-TestOwner $newRoot @('run','--id',[guid]::NewGuid().ToString(),'blocked after rollback') -Refused
    if ((Invoke-TestOwner $oldRoot @('result',$first)).sha256 -ne $digest -or
        (Invoke-TestOwner $newRoot @('result',$second)).sha256 -ne $result.sha256) { throw 'Historical result custody changed' }
    if (@(Get-Content (Join-Path $workspace 'calls.txt')).Count -ne 3) { throw 'Unexpected extra native dispatch' }
    Write-Output 'PASS two distinct owners, forward transfer, restart, blocked uncertain rollback, explicit recovery, reverse transfer and original result custody'
} finally {
    try {
        foreach ($root in $oldRoot,$newRoot) { if (Test-Path $root) { $null = Invoke-TestOwner $root @('host-stop') } }
    } finally {
        foreach ($entry in $previous.GetEnumerator()) { [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value) }
        Remove-Item -Recurse -Force -LiteralPath $scratch
    }
}
