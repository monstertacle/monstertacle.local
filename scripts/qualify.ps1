param([string]$Output = 'artifacts/local')
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$rid = if ($IsWindows) { 'win-x64' } elseif ($IsLinux) { 'linux-x64' } else { throw 'Supported systems: Linux x64 and Windows x64' }
dotnet restore Monstertacle.Local.slnx --locked-mode
dotnet build Monstertacle.Local.slnx -c Release --no-restore
dotnet test tests/Monstertacle.Local.Tests -c Release --no-build --logger 'console;verbosity=normal'
dotnet publish src/Monstertacle.Local -c Release -r $rid --self-contained true --no-restore -o $Output
$exe = if ($IsWindows) { 'monstertacle.exe' } else { 'monstertacle' }
& "$PSScriptRoot/../tests/acceptance.ps1" -Cli (Join-Path $Output $exe) -Peer 'tests/AcpPeer/bin/Release/net11.0/AcpPeer.dll'
& "$PSScriptRoot/../tests/handoff.ps1" -Cli (Join-Path $Output $exe) -Peer 'tests/AcpPeer/bin/Release/net11.0/AcpPeer.dll'
