using System.IO.Pipelines;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Monstertacle.Local.Tests;

public sealed class BoundBridgeTests
{
    [Fact]
    public async Task RemoteWriterNeedsTheEnrolledThreadAndReaderLosesAccessOnRevocation()
    {
        using var scope = new WorkspaceFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var token = deadline.Token;
        var client = new LocalClient(scope.Workspace);
        var host = LocalServer.RunAsync(scope.Workspace, token);
        var origin = new Enrollment(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        Guid route = Guid.NewGuid();
        var input = new Pipe();
        var output = new Pipe();
        await using var send = input.Writer.AsStream();
        await using var receive = output.Reader.AsStream();
        var bridge = McpEndpoint.ServeAsync(client, true, input.Reader.AsStream(), output.Writer.AsStream(), token, route);
        try
        {
            Assert.True((await client.CallAsync(new("enroll", route) { Selection = new(route, Enrollment: origin) }, token)).Ok);
            await using var mcp = await McpClient.CreateAsync(new StreamClientTransport(send, receive), cancellationToken: token);
            var args = new Dictionary<string, object?> { ["id"] = Guid.NewGuid(), ["task"] = "review fixture" };
            await CheckSubmissionAsync(mcp, args, null, false, token);
            await CheckSubmissionAsync(mcp, args, Guid.NewGuid(), false, token);
            var continuation = new Dictionary<string, object?>(args) { ["after"] = Guid.NewGuid() };
            await CheckSubmissionAsync(mcp, continuation, origin.Conversation, false, token);
            await CheckSubmissionAsync(mcp, args, origin.Conversation, true, token);
            Assert.True((await client.CallAsync(new("revoke", route), token)).Ok);
            await CheckSubmissionAsync(mcp, args, origin.Conversation, false, token);
            var read = await mcp.CallToolAsync("local_events", new Dictionary<string, object?> { ["after"] = 0 }, cancellationToken: token);
            Assert.Equal("subscription_denied", Body(read).Error);
        }
        finally { await deadline.CancelAsync(); await Task.WhenAll(host, bridge); }
    }

    private static async Task CheckSubmissionAsync(McpClient mcp, Dictionary<string, object?> args, Guid? thread, bool expected, CancellationToken token)
    {
        var meta = thread is null ? null : new JsonObject { ["threadId"] = thread.ToString() };
        var reply = await mcp.CallToolAsync("local_run", args, options: new() { Meta = meta }, cancellationToken: token);
        Assert.Equal(expected, Body(reply).Ok);
    }

    private static LocalReply Body(CallToolResult result) =>
        JsonSerializer.Deserialize<LocalReply>(((TextContentBlock)result.Content.Single()).Text, LocalProtocol.Json)!;
}
