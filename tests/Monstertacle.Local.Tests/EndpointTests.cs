using System.IO.Pipelines;
using System.Runtime.InteropServices;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Monstertacle.Local.Tests;

public sealed class EndpointTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task AdvertisesOnlyGrantedMcpTools(bool allowRun, bool subscribed)
    {
        using var scope = new WorkspaceFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var input = new Pipe();
        var output = new Pipe();
        await using var send = input.Writer.AsStream();
        await using var receive = output.Reader.AsStream();
        var serving = McpEndpoint.ServeAsync(new(scope.Workspace), allowRun,
            input.Reader.AsStream(), output.Writer.AsStream(), deadline.Token, subscribed ? Guid.NewGuid() : null);
        try
        {
            await using var mcp = await McpClient.CreateAsync(new StreamClientTransport(send, receive), cancellationToken: deadline.Token);
            var tools = await mcp.ListToolsAsync(cancellationToken: deadline.Token);
            var expected = allowRun ? new[] { "local_result", "local_run", "local_status" } : ["local_result", "local_status"];
            if (subscribed) expected = allowRun ? ["local_events", "local_run"] : ["local_events"];
            Assert.Equal(expected, tools.Select(t => t.Name).Order(StringComparer.Ordinal));
        }
        finally { await deadline.CancelAsync(); await serving; }
    }

    [Fact]
    public void InterruptCancelsOnlyTheCurrentOperation()
    {
        using var first = new OperatorInterrupt();
        using var other = new OperatorInterrupt();
        var signal = new PosixSignalContext(PosixSignal.SIGINT);
        first.Cancel(signal);
        Assert.True(signal.Cancel);
        Assert.True(first.Token.IsCancellationRequested);
        Assert.False(other.Token.IsCancellationRequested);
    }
}
