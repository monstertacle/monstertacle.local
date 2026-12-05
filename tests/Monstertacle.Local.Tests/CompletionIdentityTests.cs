using Microsoft.Data.Sqlite;

namespace Monstertacle.Local.Tests;

public sealed class CompletionIdentityTests
{
    [Fact]
    public async Task LegacyOwnerAndSdkStoreGainOnePinnedLedgerWithoutChangingAgent()
    {
        using var scope = new WorkspaceFixture();
        var workspace = scope.Workspace;
        await using var directory = await workspace.AcquirePrivateDirectoryAsync(default);
        var recorded = await AgentCommand.ReadOrCreateAsync(directory, default);
        string config = Path.Combine(directory.StateDirectory, "agent.json");
        var legacyConfig = await File.ReadAllBytesAsync(config);
        // Keep the native SDK store while reproducing the agent.json format and files present in v0.1.0.
        await using (await LocalRuntime.OpenAsync(workspace, directory, default)) { }
        await File.WriteAllBytesAsync(config, legacyConfig);
        File.Delete(Path.Combine(directory.StateDirectory, "completion-v1.db"));
        scope.Set("MONSTERTACLE_ACP_EXECUTABLE", Path.Combine(scope.Root, "unrelated"));
        await using (await LocalRuntime.OpenAsync(workspace, directory, default)) { }
        var migrated = await AgentCommand.ReadOrCreateAsync(directory, default);
        Assert.NotNull(migrated.CompletionStore);
        Assert.Equal(recorded.Executable, migrated.Executable);
        Assert.Equal(recorded.Arguments, migrated.Arguments);
        await using (await LocalRuntime.OpenAsync(workspace, directory, default)) { }
        Assert.Equal(migrated.CompletionStore, (await AgentCommand.ReadOrCreateAsync(directory, default)).CompletionStore);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("empty")]
    [InlineData("table")]
    [InlineData("identity")]
    public async Task EstablishedOwnerRejectsIncompleteLedger(string damage)
    {
        using var scope = new WorkspaceFixture();
        await using var directory = await scope.Workspace.AcquirePrivateDirectoryAsync(default);
        var original = await CompletionDatabase.OpenAsync(directory, default);
        var route = new SubscriptionRegistry(original);
        Guid subscription = Guid.NewGuid();
        Assert.True(route.Enroll(subscription, new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid())).Ok);
        Assert.True(route.Revoke(subscription).Ok);
        var path = Path.Combine(directory.StateDirectory, "completion-v1.db");
        switch (damage)
        {
            case "missing": File.Delete(path); break;
            case "empty": File.WriteAllBytes(path, []); break;
            case "table": original.Write("DROP TABLE intents"); break;
            default: original.Write("UPDATE owner SET ledger=$other", ("$other", Guid.NewGuid())); break;
        }
        var error = await Record.ExceptionAsync(() => CompletionDatabase.OpenAsync(directory, default));
        Assert.NotNull(error);
        Assert.True(error is InvalidDataException or IOException or SqliteException or Monstertacle.Multisession.Contracts.SessionOperationException);
    }
}
