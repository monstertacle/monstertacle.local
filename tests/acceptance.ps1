param([Parameter(Mandatory)][string]$Cli, [Parameter(Mandatory)][string]$Peer)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
if (!(Test-Path $Cli -PathType Leaf)) { throw 'Published CLI missing' }
$Cli = (Resolve-Path $Cli).Path
$Peer = (Resolve-Path $Peer).Path
$root = Join-Path ([System.IO.Path]::GetTempPath()) ('monstertacle-qualification-' + [guid]::NewGuid())
$workspace = Join-Path $root 'workspace with spaces'
New-Item $workspace -ItemType Directory -Force | Out-Null
$env:MONSTERTACLE_STATE_HOME = Join-Path $root 'state'
$env:MONSTERTACLE_ACP_EXECUTABLE = (Get-Command dotnet).Source
$env:MONSTERTACLE_ACP_ARGS = ConvertTo-Json -AsArray $Peer -Compress
function Invoke-CheckedProcess([string[]]$Arguments, [switch]$ExpectFailure) {
  $start = [Diagnostics.ProcessStartInfo]::new($Cli)
  $start.UseShellExecute = $false
  $start.RedirectStandardOutput = $true
  $start.RedirectStandardError = $true
  foreach ($value in ($Arguments + @('--workspace',$workspace,'--json'))) { $start.ArgumentList.Add($value) }
  $proc = [Diagnostics.Process]::Start($start)
  try {
    $stdout = $proc.StandardOutput.ReadToEndAsync()
    $stderr = $proc.StandardError.ReadToEndAsync()
    if (!$proc.WaitForExit(45000)) {
      $proc.Kill($true)
      throw "Timed out waiting for $($Arguments[0])"
    }
    $line = $stdout.WaitAsync([TimeSpan]::FromSeconds(5)).GetAwaiter().GetResult()
    $diagnostic = $stderr.WaitAsync([TimeSpan]::FromSeconds(5)).GetAwaiter().GetResult()
    if (($proc.ExitCode -ne 0) -ne $ExpectFailure.IsPresent) { throw "Unexpected exit $($proc.ExitCode) from $($Arguments[0]): $line $diagnostic" }
    if ($line) { return $line | ConvertFrom-Json }
  } finally { $proc.Dispose() }
}
function Invoke-Local([string[]]$Arguments) { Invoke-CheckedProcess $Arguments }
try {
  $id = [guid]::NewGuid().ToString()
  $first = Invoke-Local @('run','--detach','--id',$id,'review workspace')
  if ($first.id -ne $id) { throw 'No durable receipt' }
  $again = Invoke-Local @('run','--detach','--id',$id,'review workspace')
  if ($again.id -ne $id) { throw 'Replay lost identity' }
  Invoke-CheckedProcess @('run','--detach','--id',$id,'different') -ExpectFailure | Out-Null
  $result = Invoke-Local @('watch',$id)
  if ($result.state -ne 'Succeeded' -or $result.certainty -ne 'ConfirmedEnded') { throw "Unexpected outcome $($result.state) $($result.certainty)" }
  $captured = Invoke-Local @('result',$id)
  if ($captured.output -ne 'Reviewed workspace with spaces' -or $captured.sha256.Length -ne 64) { throw 'Invalid result' }
  & "$PSScriptRoot/mcp.ps1" -Cli $Cli -Workspace $workspace -Id $id
  & "$PSScriptRoot/mcp.ps1" -Cli $Cli -Workspace $workspace -Id $id -Writable
  Invoke-Local @('host-stop') | Out-Null
  $after = Invoke-Local @('result',$id)
  if ($after.sha256 -ne $captured.sha256) { throw 'Restart lost result' }
  if (@(Get-Content (Join-Path $workspace 'calls.txt')).Count -ne 1) { throw 'Duplicate execution' }
  Write-Output 'PASS detached admission, replay, conflict, confirmed result, restart and one dispatch'
  $uncertain = [guid]::NewGuid().ToString()
  Invoke-Local @('run','--detach','--id',$uncertain,'lose-response') | Out-Null
  $observation = Invoke-CheckedProcess @('watch',$uncertain) -ExpectFailure
  if ($observation.certainty -ne 'Unknown') { throw 'Lost agent response promoted to known completion' }
  Invoke-Local @('run','--detach','--id',$uncertain,'lose-response') | Out-Null
  if (@(Get-Content (Join-Path $workspace 'calls.txt')).Count -ne 2) { throw 'Uncertain job replayed' }
  Invoke-CheckedProcess @('result',$uncertain) -ExpectFailure | Out-Null
  Write-Output 'PASS uncertain operation stays unresolved across retry'
  $case = Invoke-Local @('recovery',$uncertain)
  if ($case.revision -lt 1) { throw 'Missing recovery revision' }
  $next = [guid]::NewGuid().ToString()
  Invoke-Local @('run','--detach','--id',$next,'after recovery') | Out-Null
  Start-Sleep -Milliseconds 500
  if (@(Get-Content (Join-Path $workspace 'calls.txt')).Count -ne 2) { throw 'Uncertain writer lost its reservation' }
  $decision = [guid]::NewGuid().ToString()
  Invoke-CheckedProcess @('confirm-ended',$uncertain,'--revision',"$($case.revision + 1)",'--decision',$decision,'--evidence','fixture-process-exited','--reason','Disposable peer ended') -ExpectFailure | Out-Null
  Invoke-Local @('confirm-ended',$uncertain,'--revision',"$($case.revision)",'--decision',$decision,'--reason','Disposable peer ended','--evidence','fixture-process-exited') | Out-Null
  $released = Invoke-Local @('watch',$next)
  if ($released.state -ne 'Succeeded') { throw 'Confirmed recovery did not release workspace' }
  if ((Invoke-Local @('status',$uncertain)).state -eq 'Succeeded') { throw 'Recovery invented success' }
  $child = [guid]::NewGuid().ToString()
  & "$PSScriptRoot/mcp.ps1" -Cli $Cli -Workspace $workspace -Id $id -Writable -FollowUpId $child
  $continued = Invoke-Local @('run','--after',$id,'--id',$child,'follow-up')
  if ($continued.sha256 -ne $captured.sha256) { throw 'Follow-up output contains replay history' }
  $native = @(Get-Content (Join-Path $workspace 'sessions.txt'))
  if ($native[-1] -ne $native[0].Replace('new ', 'load ')) { throw 'MCP follow-up lost native identity' }
  Write-Output 'PASS workspace fencing and revision-bound recovery'
  $route = [guid]::NewGuid().ToString()
  $origin = [guid]::NewGuid().ToString()
  $bound = [guid]::NewGuid().ToString()
  Invoke-Local @('enroll',$route,[guid]::NewGuid().ToString(),[guid]::NewGuid().ToString(),$origin) | Out-Null
  $unadmitted = [guid]::NewGuid().ToString()
  Invoke-CheckedProcess @('run','--detach','--id',$unadmitted,'--after',$child,'--subscription',$route,'bound continuation') -ExpectFailure | Out-Null
  Invoke-CheckedProcess @('status',$unadmitted) -ExpectFailure | Out-Null
  $answer = Invoke-Local @('run','--subscription',$route,'--id',$bound,'bound request')
  Invoke-Local @('host-stop') | Out-Null
  $feed = (Invoke-Local @('events',$route,'--after','0')).feed
  if ($feed.conversation -ne $origin -or $feed.events.Count -ne 1 -or $feed.events[0].requestId -ne $bound -or
      $feed.events[0].sha256 -ne $answer.sha256 -or $feed.events[0].cursor -ne 1) { throw 'Incorrect completion route or result identity' }
  Invoke-Local @('revoke',$route) | Out-Null
  Invoke-CheckedProcess @('events',$route) -ExpectFailure | Out-Null
  Write-Output 'PASS bound completion event survives host restart, preserves digest and checks revocation'
} finally {
  Invoke-Local @('host-stop') | Out-Null
  if (Test-Path $root) { Remove-Item -Recurse -Force $root }
}
