namespace Monstertacle.Local.Tests;

public sealed class WorkspaceTests
{
    [Fact]
    public void StateMustBeOutsideTheWorkspace()
    {
        using var scope = new WorkspaceFixture();
        scope.Set("MONSTERTACLE_STATE_HOME", "relative");
        Assert.Throws<ArgumentException>(() => scope.Workspace);
        scope.Set("MONSTERTACLE_STATE_HOME", scope.DirectoryPath);
        Assert.Throws<ArgumentException>(() => scope.Workspace);
        scope.Set("MONSTERTACLE_STATE_HOME", Path.Combine(scope.DirectoryPath, "child"));
        Assert.Throws<ArgumentException>(() => scope.Workspace);
        Assert.Throws<DirectoryNotFoundException>(() => Workspace.Open(Path.Combine(scope.Root, "absent")));
    }

    [Fact]
    public async Task AgentDiscoveryPinsTheAbsoluteCommandAcrossRestarts()
    {
        using var scope = new WorkspaceFixture();
        await using var directory = await scope.Workspace.AcquirePrivateDirectoryAsync(default);
        scope.Set("MONSTERTACLE_ACP_EXECUTABLE", null);
        scope.Set("MONSTERTACLE_ACP_ARGS", null);
        scope.Set("PATH", "." + Path.PathSeparator + scope.Root);
        await Assert.ThrowsAsync<FileNotFoundException>(() => AgentCommand.ReadOrCreateAsync(directory, default));
        string executable = Path.Combine(scope.Root, OperatingSystem.IsWindows() ? "opencode.exe" : "opencode");
        File.WriteAllText(executable, "");
        var command = await AgentCommand.ReadOrCreateAsync(directory, default);
        Assert.Equal(executable, command.Executable);
        Assert.Equal(new[] { "acp", "--pure" }, command.Arguments);
        scope.Set("PATH", null);
        scope.Set("MONSTERTACLE_ACP_EXECUTABLE", "foreign");
        var recovered = await AgentCommand.ReadOrCreateAsync(directory, default);
        Assert.Equal(command.Executable, recovered.Executable);
        Assert.Equal(command.Arguments, recovered.Arguments);
    }
}
