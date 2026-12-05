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
function Invoke-Local([string[]]$Arguments) {
  $line = & $Cli @Arguments --workspace $workspace --json
  if ($LASTEXITCODE -ne 0) { throw "CLI failed: $($Arguments[0]) $line" }
  return $line | ConvertFrom-Json
}
try {
  $id = [guid]::NewGuid().ToString()
  $first = Invoke-Local @('run','--detach','--id',$id,'review workspace')
  if ($first.id -ne $id) { throw 'No durable receipt' }
  $again = Invoke-Local @('run','--detach','--id',$id,'review workspace')
  if ($again.id -ne $id) { throw 'Replay lost identity' }
  & $Cli run --workspace $workspace --detach --id $id 'different' 2>$null | Out-Null
  if ($LASTEXITCODE -eq 0) { throw 'Conflicting replay accepted' }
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
  $observation = & $Cli watch $uncertain --workspace $workspace --json | ConvertFrom-Json
  if ($LASTEXITCODE -eq 0 -or $observation.certainty -ne 'Unknown') { throw 'Lost agent response promoted to known completion' }
  Invoke-Local @('run','--detach','--id',$uncertain,'lose-response') | Out-Null
  if (@(Get-Content (Join-Path $workspace 'calls.txt')).Count -ne 2) { throw 'Uncertain job replayed' }
  & $Cli result $uncertain --workspace $workspace --json | Out-Null
  if ($LASTEXITCODE -eq 0) { throw 'Uncertain job exposed a final result' }
  Write-Output 'PASS uncertain operation stays unresolved across retry'
} finally {
  & $Cli host-stop --workspace $workspace --json 2>$null | Out-Null
  if (Test-Path $root) { Remove-Item -Recurse -Force $root }
}
