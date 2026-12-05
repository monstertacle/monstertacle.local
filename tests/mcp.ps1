param([Parameter(Mandatory)][string]$Cli, [Parameter(Mandatory)][string]$Workspace,
  [Parameter(Mandatory)][string]$Id, [switch]$Writable, [string]$FollowUpId, [string[]]$TransportArguments)
$ErrorActionPreference = 'Stop'
$start = [Diagnostics.ProcessStartInfo]::new($Cli)
$start.UseShellExecute = $false
$start.RedirectStandardInput = $true
$start.RedirectStandardOutput = $true
$commandArgs = if ($TransportArguments) { $TransportArguments } else { @('mcp','--stdio','--workspace',$Workspace) }
foreach ($arg in $commandArgs) { $start.ArgumentList.Add($arg) }
if ($Writable) { $start.ArgumentList.Add('--allow-run') }
$proc = [Diagnostics.Process]::Start($start)
$seq = 0
function Send-Frame($frame) {
  $proc.StandardInput.WriteLine(($frame | ConvertTo-Json -Depth 15 -Compress))
  $proc.StandardInput.Flush()
}
function Invoke-Rpc($method,$parameters) {
  $script:seq++
  Send-Frame @{ jsonrpc='2.0'; id=$script:seq; method=$method; params=$parameters }
  do {
    $text = $proc.StandardOutput.ReadLineAsync().WaitAsync([TimeSpan]::FromSeconds(15)).GetAwaiter().GetResult()
    if (!$text) { throw 'MCP connection closed before reply' }
    $msg = $text | ConvertFrom-Json
  } while ($msg.id -ne $script:seq)
  return $msg
}
try {
  $hello = Invoke-Rpc 'initialize' @{ protocolVersion='2025-11-25'; capabilities=@{}; clientInfo=@{name='qualification';version='1'} }
  if (!$hello.result.serverInfo) { throw 'MCP handshake failed' }
  Send-Frame @{jsonrpc='2.0';method='notifications/initialized'}
  $tools = (Invoke-Rpc 'tools/list' @{}).result.tools
  if ('local_status' -notin $tools.name -or ('local_run' -in $tools.name) -ne $Writable.IsPresent) { throw 'MCP permissions differ' }
  if ($Writable) {
    $created = Invoke-Rpc 'tools/call' @{name='local_run';arguments=@{id=$Id;task='review workspace'}}
    if ($created.error -or $created.result.isError) { throw 'Explicit MCP submission failed' }
    if ($FollowUpId) {
      $reply = (Invoke-Rpc 'tools/call' @{name='local_run';arguments=@{id=$FollowUpId;after=$Id;task='follow-up'}}).result
      $accepted = $reply.structuredContent
      if (!$accepted) { $accepted = $reply.content[0].text | ConvertFrom-Json }
      if ($reply.isError -or !$accepted.ok -or $accepted.id -ne $FollowUpId) { throw 'MCP follow-up was refused' }
    }
  } else {
    $denied = Invoke-Rpc 'tools/call' @{name='local_run';arguments=@{id=$Id;task='never execute'}}
    if (!$denied.error -and !$denied.result.isError) { throw 'Read-only MCP accepted a mutation' }
  }
  $read = (Invoke-Rpc 'tools/call' @{name='local_result'; arguments=@{id=$Id}}).result
  $result = $read.structuredContent
  if (!$result) { $result = $read.content[0].text | ConvertFrom-Json }
  if ($read.isError -or $result.id -ne $Id -or $result.output -ne 'Reviewed workspace with spaces') { throw 'Different MCP job or response' }
  Write-Output 'PASS MCP negotiation, capability boundary and original result'
} finally {
  try { $proc.StandardInput.Close() } catch [System.IO.IOException] { }
  if (!$proc.WaitForExit(5000)) { $proc.Kill($true); $proc.WaitForExit() }
  $proc.Dispose()
}
