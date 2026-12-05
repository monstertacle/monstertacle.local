namespace Monstertacle.Local.Tests;

public sealed class DetachedHostTests
{
    [Fact]
    public async Task FirstSubmissionStartsAnIndependentHostAndRetainsOneResult()
    {
        using var scope = new WorkspaceFixture();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var workspace = scope.Workspace;
        var client = new LocalClient(workspace);
        var id = Guid.NewGuid();
        var request = new LocalRequest("run", id, "review workspace");
        Assert.False(Directory.Exists(workspace.StatePath));
        try
        {
            var receipt = await client.CallAsync(request, timeout.Token);
            Assert.True(receipt.Ok, receipt.Error);
            Assert.Equal(id, receipt.Id);
            var observer = new LocalClient(workspace);
            LocalReply state;
            do
            {
                await Task.Delay(30, timeout.Token);
                state = await observer.CallAsync(new("status", id), timeout.Token);
            } while (!state.Terminal);
            Assert.Equal("Succeeded", state.State);
            var result = await observer.CallAsync(new("result", id), timeout.Token);
            Assert.Equal("Reviewed workspace with spaces", result.Output);
            Assert.True((await observer.CallAsync(request, timeout.Token)).Ok);
            Assert.Single(await File.ReadAllLinesAsync(Path.Combine(scope.DirectoryPath, "calls.txt"), timeout.Token));
        }
        finally
        {
            using var shutdown = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            await client.CallAsync(new("host-stop"), shutdown.Token);
        }
        Assert.False(await workspace.HostOwnsStateAsync());
    }
}
