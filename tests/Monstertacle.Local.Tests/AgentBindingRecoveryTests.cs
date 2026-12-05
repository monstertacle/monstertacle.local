namespace Monstertacle.Local.Tests;

public sealed class AgentBindingRecoveryTests
{
    [Fact]
    public async Task IncompleteRestoreCannotBindExistingStoreToAnotherAgent()
    {
        using var scope = new WorkspaceFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var workspace = scope.Workspace;
        var token = deadline.Token;
        await using var directory = await workspace.AcquirePrivateDirectoryAsync(token);
        Guid id = Guid.NewGuid();
        await using (var original = await LocalRuntime.OpenAsync(workspace, directory, token))
        {
            Assert.True((await original.ExecuteAsync(new("run", id, "original agent"), token)).Ok);
            LocalReply state;
            do
            {
                await Task.Delay(20, token);
                state = await original.ExecuteAsync(new("status", id), token);
            } while (!state.Terminal);
            Assert.Equal("Succeeded", state.State);
        }
        string config = Path.Combine(directory.StateDirectory, "agent.json");
        string saved = config + ".saved";
        File.Move(config, saved);
        scope.Set("MONSTERTACLE_ACP_EXECUTABLE", Path.Combine(scope.Root, "replacement-agent"));
        var failure = await Record.ExceptionAsync(async () =>
        {
            await using var unexpected = await LocalRuntime.OpenAsync(workspace, directory, token);
        });
        Assert.NotNull(failure);
        Assert.False(File.Exists(config));
        File.Move(saved, config);
        await using var restored = await LocalRuntime.OpenAsync(workspace, directory, token);
        var result = await restored.ExecuteAsync(new("result", id), token);
        Assert.True(result.Ok);
        Assert.Equal("Reviewed workspace with spaces", result.Output);
        Assert.Single(await File.ReadAllLinesAsync(Path.Combine(scope.DirectoryPath, "calls.txt"), token));
    }
}
