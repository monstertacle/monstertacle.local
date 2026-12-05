using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local.Tests;

public sealed class NativeSessionRecoveryTests
{
    [Fact]
    public async Task NativeSessionCannotResumeOrReportUnsupportedRecoveryAsConfirmed()
    {
        string root = Path.GetTempPath();
        var provider = new AcpProvider(new AgentCommand(Path.Combine(root, Guid.NewGuid().ToString()), []));
        ProviderSessionContext session = new(Guid.NewGuid(), "fixture", ExecutionKind.AgentTask,
            new(root, "fixture"), new Dictionary<string, string>());
        var binding = new ProviderBinding(AcpProvider.Adapter, 1, "original-session", null);
        Assert.False(provider.Capabilities.SupportsInspection);
        Assert.False(provider.Capabilities.SupportsCancellation);
        Assert.Equal(binding, await provider.ReopenAsync(session, binding, default));
        ProviderCall call = new(session, session.SessionId, Guid.NewGuid(), "rerun", TimeSpan.FromSeconds(1), 16);
        var replay = await provider.SendAsync(call, binding, (_, _) => throw new InvalidOperationException(), default);
        Assert.Equal(ErrorCode.SessionBlocked, replay.Error?.Code);
        var inspect = await provider.InspectAsync(session, "operation", default);
        var cancel = await provider.CancelAsync(session, "operation", default);
        Assert.Equal(ErrorCode.UnsupportedProviderAction, inspect.Error?.Code);
        Assert.Equal(ErrorCode.UnsupportedProviderAction, cancel.Error?.Code);
        Assert.All(new[] { replay, inspect, cancel }, result =>
        {
            Assert.Equal(ExecutionCertainty.Unknown, result.Certainty);
            Assert.False(result.OutputComplete);
            Assert.Empty(result.Output);
        });
    }
}
