namespace Monstertacle.Local.Tests;

public sealed class CompletionCommandTests
{
    [Fact]
    public async Task OperatorControlsOneWorkspaceSubscription()
    {
        using var scope = new WorkspaceFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var host = LocalServer.RunAsync(scope.Workspace, deadline.Token);
        await new LocalClient(scope.Workspace).CallAsync(new("status", Guid.NewGuid()), deadline.Token);
        string sub = Guid.NewGuid().ToString();
        string[] enroll = ["enroll", sub, Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), Guid.NewGuid().ToString(),
            "--workspace", scope.DirectoryPath, "--json"];
        try
        {
            Assert.Equal(0, await Program.Main(enroll));
            Assert.Equal(0, await Program.Main(enroll));
            Assert.Equal(0, await Program.Main(["events", sub, "--after", "0", "--workspace", scope.DirectoryPath, "--json"]));
            Assert.Equal(0, await Program.Main(["revoke", sub, "--workspace", scope.DirectoryPath, "--json"]));
            Assert.Equal(1, await Program.Main(enroll));
        }
        finally { await deadline.CancelAsync(); await host; }
    }
}
