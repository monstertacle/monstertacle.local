using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local.Tests;

public sealed class RuntimeReviewTests
{
    // The test peer observes the actual wire, including replies to permission and unsupported requests.
    private const string Peer = """
        param([string]$Scenario)
        $ErrorActionPreference = 'Stop'
        $ProgressPreference = 'SilentlyContinue'
        [Console]::InputEncoding = [Text.UTF8Encoding]::new($false)
        [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
        function Send($value) {
          [Console]::WriteLine(($value | ConvertTo-Json -Compress -Depth 10))
          [Console]::Out.Flush()
        }
        function Read-Frame { [Console]::ReadLine() | ConvertFrom-Json -AsHashtable }
        $hello = Read-Frame
        if ($hello.method -ne 'initialize' -or $hello.params.clientCapabilities.Count -ne 0) { exit 2 }
        $version = if ($Scenario -eq 'version') { 2 } else { 1 }
        Send @{jsonrpc='2.0';id=$hello.id;result=@{protocolVersion=$version}}
        $open = Read-Frame
        if ($open.method -ne 'session/new' -or $open.params.cwd -ne (Get-Location).Path) { exit 3 }
        $sid = if ($Scenario -eq 'empty-id') { '' } else { 'native-test' }
        Send @{jsonrpc='2.0';id=$open.id;result=@{sessionId=$sid}}
        $prompt = Read-Frame
        if ($prompt.method -ne 'session/prompt' -or $prompt.params.sessionId -ne $sid -or $prompt.params.prompt[0].text -ne 'review') { exit 4 }
        if ($Scenario -eq 'lost') { exit 0 }
        if ($Scenario -eq 'rpc-id') {
          Send @{jsonrpc='2.0';id=($prompt.id + 42);result=@{stopReason='end_turn'}}
          exit 0
        }
        Send @{jsonrpc='2.0';id='permission';method='session/request_permission';params=@{}}
        $answer = Read-Frame
        if ($answer.id -ne 'permission' -or $answer.result.outcome.outcome -ne 'cancelled') { exit 5 }
        Send @{jsonrpc='2.0';id=70;method='unknown/client-method';params=@{}}
        $answer = Read-Frame
        if ($answer.id -ne 70 -or $answer.error.code -ne -32601) { exit 6 }
        $target = if ($Scenario -eq 'other-session') { 'different-native-session' } else { $sid }
        $content = @{type='text';text='αβ'}
        Send @{jsonrpc='2.0';method='session/update';params=@{sessionId=$target;update=@{sessionUpdate='agent_message_chunk';content=$content}}}
        Send @{jsonrpc='2.0';id=$prompt.id;result=@{stopReason=$Scenario}}
        """;

    [Theory]
    [InlineData("end_turn", 4, RequestState.Succeeded, ExecutionCertainty.ConfirmedEnded)]
    [InlineData("end_turn", 3, RequestState.Failed, ExecutionCertainty.ConfirmedEnded)]
    [InlineData("refusal", 4, RequestState.Failed, ExecutionCertainty.ConfirmedEnded)]
    [InlineData("cancelled", 4, RequestState.Cancelled, ExecutionCertainty.ConfirmedEnded)]
    [InlineData("unknown-stop-reason", 4, RequestState.Failed, ExecutionCertainty.Unknown)]
    [InlineData("other-session", 4, RequestState.Failed, ExecutionCertainty.Unknown)]
    [InlineData("rpc-id", 4, RequestState.Failed, ExecutionCertainty.Unknown)]
    [InlineData("lost", 4, RequestState.Failed, ExecutionCertainty.Unknown)]
    [InlineData("version", 4, RequestState.Failed, ExecutionCertainty.NotStarted)]
    [InlineData("empty-id", 4, RequestState.Failed, ExecutionCertainty.NotStarted)]
    public async Task AcpTurnRespectsNativeIdentityConsentAndEvidence(string scenario, int bytes, RequestState state, ExecutionCertainty certainty)
    {
        string path = Directory.CreateTempSubdirectory("local-agent-test-").FullName;
        try
        {
            string script = Path.Combine(path, "acp peer.ps1");
            await File.WriteAllTextAsync(script, Peer);
            string pwsh = OperatingSystem.IsWindows() ? "pwsh.exe" : "pwsh";
            string binary = Environment.GetEnvironmentVariable("PATH")!.Split(Path.PathSeparator)
                .Select(dir => Path.Combine(dir, pwsh)).First(File.Exists);
            ProviderSessionContext session = new(Guid.NewGuid(), "fixture", ExecutionKind.AgentTask, new(path, "fixture"), new Dictionary<string, string>());
            ProviderCall call = new(session, session.SessionId, Guid.NewGuid(), "review", TimeSpan.FromSeconds(15), bytes);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var provider = new AcpProvider(new AgentCommand(Path.GetFullPath(binary), ["-NoLogo", "-NoProfile", "-File", script, scenario]));
            var observations = new List<ProviderObservation>();
            var binding = await provider.OpenAsync(session, timeout.Token);
            var outcome = await provider.SendAsync(call, binding, (item, _) =>
            {
                observations.Add(item);
                return ValueTask.CompletedTask;
            }, timeout.Token);
            Assert.Equal(state, outcome.Outcome);
            Assert.Equal(certainty, outcome.Certainty);
            Assert.Equal(state == RequestState.Succeeded ? "αβ" : "", outcome.Output);
            Assert.Equal(state == RequestState.Succeeded, outcome.OutputComplete);
            if (certainty != ExecutionCertainty.NotStarted)
                Assert.Contains(observations, item => item.Kind == ProviderObservationKind.SessionEstablished && item.Reference == "native-test");
        }
        finally
        {
            Directory.Delete(path, true);
        }
    }
}
