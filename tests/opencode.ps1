# Optional qualification with an installed OpenCode binary and a loopback-only model fixture.
param([Parameter(Mandatory)][string]$Cli, [Parameter(Mandatory)][string]$OpenCode)
$ErrorActionPreference = 'Stop'
$Cli = (Resolve-Path $Cli).Path
$OpenCode = (Resolve-Path $OpenCode).Path
$root = Join-Path ([IO.Path]::GetTempPath()) ('monstertacle-acp-' + [guid]::NewGuid())
$workspace = Join-Path $root 'workspace'
New-Item $workspace -ItemType Directory -Force | Out-Null
$socket = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$socket.Start()
$port = $socket.LocalEndpoint.Port
$socket.Stop()
$server = Start-Job -ArgumentList $port,$root -ScriptBlock {
  param($port,$root)
  $listener = [Net.HttpListener]::new()
  $listener.Prefixes.Add("http://127.0.0.1:$port/")
  $listener.Start()
  [IO.File]::WriteAllText((Join-Path $root 'ready'),'ready')
  $stopFile = Join-Path $root 'stop'
  try { while (!(Test-Path $stopFile)) {
    $pending = $listener.GetContextAsync()
    while (!$pending.Wait(250)) { if (Test-Path $stopFile) { return } }
    $request = $pending.GetAwaiter().GetResult()
    $response = $request.Response
    if ($request.Request.Url.AbsolutePath -ne '/v1/chat/completions') { $response.StatusCode=404; $response.Close(); continue }
    $reader = [IO.StreamReader]::new($request.Request.InputStream)
    $payload = $reader.ReadToEnd() | ConvertFrom-Json
    $reader.Dispose()
    if ($payload.stream) {
      $response.ContentType = 'text/event-stream'
      $frames = foreach ($part in @(@{role='assistant';content='verified through OpenCode ACP'},@{})) {
        $finish = if ($part.Count -eq 0) { 'stop' } else { $null }
        $chunk = @{id='fixture';object='chat.completion.chunk';created=1;model='fixture';choices=@(@{index=0;delta=$part;finish_reason=$finish})}
        'data: ' + ($chunk | ConvertTo-Json -Depth 10 -Compress)
      }
      $body = (($frames + 'data: [DONE]') -join "`n`n") + "`n`n"
    } else {
      $response.ContentType = 'application/json'
      $body = @{id='fixture';object='chat.completion';created=1;model='fixture';choices=@(@{index=0;message=@{role='assistant';content='verified through OpenCode ACP'};finish_reason='stop'})} | ConvertTo-Json -Depth 10 -Compress
    }
    $bytes = [Text.Encoding]::UTF8.GetBytes($body)
    $response.ContentLength64 = $bytes.Length
    $response.OutputStream.Write($bytes)
    $response.Close()
  } } finally { $listener.Close() }
}
$settings = @{
  model='fixture/fixture';small_model='fixture/fixture';share='disabled';enabled_providers=@('fixture')
  provider=@{fixture=@{npm='@ai-sdk/openai-compatible';name='Fixture';options=@{baseURL="http://127.0.0.1:$port/v1";apiKey='disposable'};models=@{fixture=@{name='Fixture';limit=@{context=8192;output=1024}}}}}
}
$profile = Join-Path $root 'private'
$setup = @{HOME=$profile;XDG_CONFIG_HOME="$profile/config";XDG_DATA_HOME="$profile/data";XDG_STATE_HOME="$profile/state";XDG_CACHE_HOME="$profile/cache";MONSTERTACLE_STATE_HOME="$profile/local";MONSTERTACLE_ACP_EXECUTABLE=$OpenCode;OPENCODE_CONFIG_CONTENT=($settings|ConvertTo-Json -Depth 15 -Compress);OPENCODE_DISABLE_MODELS_FETCH='true';OPENCODE_DISABLE_DEFAULT_PLUGINS='true'}
function Invoke-Isolated([string[]]$Arguments) {
  $start = [Diagnostics.ProcessStartInfo]::new($Cli)
  $start.UseShellExecute=$false
  $start.RedirectStandardOutput=$true
  $start.Environment.Clear()
  foreach ($n in @('PATH','DOTNET_ROOT','TMPDIR','TMP','TEMP','SystemRoot','COMSPEC','LANG')) {
    $v=[Environment]::GetEnvironmentVariable($n); if ($v) { $start.Environment[$n]=$v }
  }
  foreach ($n in $setup.Keys) { $start.Environment[$n]=$setup[$n] }
  foreach ($a in ($Arguments + @('--workspace',$workspace,'--json'))) { $start.ArgumentList.Add($a) }
  $p = [Diagnostics.Process]::Start($start)
  try {
    $line=$p.StandardOutput.ReadToEndAsync()
    if (!$p.WaitForExit(60000)) { $p.Kill($true); throw 'OpenCode qualification timed out' }
    $text=$line.WaitAsync([TimeSpan]::FromSeconds(5)).GetAwaiter().GetResult()
    if ($p.ExitCode -ne 0) { throw "Local client failed: $text" }
    return $text | ConvertFrom-Json
  } finally { $p.Dispose() }
}
try {
  for ($i=0; $i -lt 100 -and !(Test-Path "$root/ready"); $i++) { Start-Sleep -Milliseconds 100 }
  if (!(Test-Path "$root/ready")) { throw 'Loopback fixture did not start' }
  $output = Invoke-Isolated @('run','Return the fixture response.')
  if ($output.output -ne 'verified through OpenCode ACP') { throw 'Unexpected OpenCode response' }
  Write-Output 'PASS actual OpenCode ACP, local model fixture and confirmed workspace result'
} finally {
  try { Invoke-Isolated @('host-stop') | Out-Null } finally {
    [IO.File]::WriteAllText((Join-Path $root 'stop'),'stop')
    if (!(Wait-Job $server -Timeout 8)) { Stop-Job $server }
    Remove-Job $server -Force
    Remove-Item -Recurse -Force $root
  }
}
