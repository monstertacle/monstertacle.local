using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local.Tests;

public sealed class StateOwnershipTests
{
    [Fact]
    public async Task PrivateWorkspaceFilesSatisfyNativeOwnershipThroughStateRootAlias()
    {
        using var scope = new WorkspaceFixture();
        string real = Path.Combine(scope.Root, "private-state");
        string alias;
        if (OperatingSystem.IsLinux())
        {
            Directory.CreateDirectory(real, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            alias = Directory.CreateSymbolicLink(Path.Combine(scope.Root, "state-alias"), real).FullName;
        }
        else
        {
            alias = real.ToUpperInvariant();
        }
        scope.Set("MONSTERTACLE_STATE_HOME", alias);
        Workspace throughAlias = scope.Workspace;
        scope.Set("MONSTERTACLE_STATE_HOME", real);
        Assert.Equal(throughAlias.PipeName, scope.Workspace.PipeName);
        Assert.Equal(throughAlias.TrustScope, scope.Workspace.TrustScope);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token);
        Task host = LocalServer.RunAsync(throughAlias, stop.Token);
        try
        {
            await using var pipe = new System.IO.Pipes.NamedPipeClientStream(".", throughAlias.PipeName,
                System.IO.Pipes.PipeDirection.InOut, System.IO.Pipes.PipeOptions.Asynchronous | System.IO.Pipes.PipeOptions.CurrentUserOnly);
            Task ready = pipe.ConnectAsync(deadline.Token);
            if (await Task.WhenAny(host, ready) == host) await host;
            await ready;
        }
        finally { await stop.CancelAsync(); await host.WaitAsync(deadline.Token); }
        await using var lease = await scope.Workspace.AcquirePrivateDirectoryAsync(deadline.Token);
        Assert.True(lease.IsHeld);
        // Native validation checks owner, file type and ACL/mode, including the directory itself.
        await lease.PrepareFileAsync("agent.json", StateFileMode.OpenExisting, deadline.Token);
    }

    [Fact]
    public async Task SharedStateRootIsRejectedBeforeWorkspaceFilesAreCreated()
    {
        using var scope = new WorkspaceFixture();
        string root = Path.Combine(scope.Root, "shared-state");
        var directory = Directory.CreateDirectory(root);
        scope.Set("MONSTERTACLE_STATE_HOME", root);
        if (OperatingSystem.IsWindows())
        {
            var acl = directory.GetAccessControl();
            var everyone = new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.WorldSid, null);
            acl.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(everyone,
                System.Security.AccessControl.FileSystemRights.Read, System.Security.AccessControl.AccessControlType.Allow));
            directory.SetAccessControl(acl);
        }
        else if (OperatingSystem.IsLinux())
        {
            File.SetUnixFileMode(root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead);
        }
        await Assert.ThrowsAsync<SessionOperationException>(async () =>
        {
            await using var unexpected = await scope.Workspace.AcquirePrivateDirectoryAsync(default);
        });
        Assert.False(Directory.Exists(scope.Workspace.StatePath));
    }

    [Fact]
    public async Task ReopeningAgentSelectionRefusesSharedFilePermissions()
    {
        using var scope = new WorkspaceFixture();
        await using var lease = await scope.Workspace.AcquirePrivateDirectoryAsync(default);
        await AgentCommand.ReadOrCreateAsync(lease, default);
        string path = Path.Combine(lease.StateDirectory, "agent.json");
        if (OperatingSystem.IsWindows())
        {
            var file = new FileInfo(path);
            var acl = file.GetAccessControl();
            var everyone = new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.WorldSid, null);
            acl.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(everyone,
                System.Security.AccessControl.FileSystemRights.Read, System.Security.AccessControl.AccessControlType.Allow));
            file.SetAccessControl(acl);
        }
        else if (OperatingSystem.IsLinux())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
        }
        await Assert.ThrowsAsync<SessionOperationException>(async () => await AgentCommand.ReadOrCreateAsync(lease, default));
    }
}
