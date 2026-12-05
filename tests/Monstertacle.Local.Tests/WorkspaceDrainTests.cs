namespace Monstertacle.Local.Tests;

public sealed class WorkspaceDrainTests
{
    [Fact]
    public async Task DrainSurvivesRestartAndAllowsReadsAndOnlyPreviouslyAdmittedRetries()
    {
        using var scope = new WorkspaceFixture();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = timeout.Token;
        var client = new LocalClient(scope.Workspace);
        Guid first = Guid.NewGuid(), second = Guid.NewGuid();
        try
        {
            Assert.Equal(0, await Program.Main(["run", "--id", first.ToString(), "--workspace", scope.DirectoryPath, "first"]));
            Assert.Equal(0, await Program.Main(["drain", "--workspace", scope.DirectoryPath, "--json"]));
            var held = (await client.CallAsync(new("admission"), token)).Admission!;
            Assert.True(held.WritersDrained);
            Assert.NotEqual(Guid.Empty, held.Owner);
            Assert.Equal(scope.Workspace.TrustScope, held.Workspace);
            await client.CallAsync(new("host-stop"), token);
            Assert.Equal(held, (await client.CallAsync(new("drain"), token)).Admission);
            var submit = new SubmitTool(client);
            Assert.True((await submit.Run(first, "first", token)).Ok);
            Assert.Equal("workspace_drained", (await submit.Run(second, "second", token)).Error);
            Assert.Equal("not_found", (await client.CallAsync(new("status", second), token)).Error);
            Assert.True((await client.CallAsync(new("result", first), token)).Ok);
            Assert.Equal("request_conflict", (await submit.Run(first, "changed", token)).Error);
            Assert.Equal("stale_drain", (await client.CallAsync(new("resume-admission", Guid.NewGuid()), token)).Error);
            Assert.Equal(0, await Program.Main(["resume-admission", held.Epoch!.Value.ToString(), "--workspace", scope.DirectoryPath]));
            Assert.Null((await client.CallAsync(new("admission"), token)).Admission!.Epoch);
            var fresh = (await client.CallAsync(new("drain"), token)).Admission!;
            Assert.NotEqual(held.Epoch, fresh.Epoch);
            Assert.Equal("stale_drain", (await client.CallAsync(new("resume-admission", held.Epoch.Value), token)).Error);
            Assert.Single(await File.ReadAllLinesAsync(Path.Combine(scope.DirectoryPath, "calls.txt"), token));
        }
        finally { await client.CallAsync(new("host-stop"), token); }
    }

    [Fact]
    public async Task UncertainWriterAndQueuePreventTransferUntilActualRecoveryAndCompletion()
    {
        using var scope = new WorkspaceFixture();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = timeout.Token;
        var client = new LocalClient(scope.Workspace);
        Guid lost = Guid.NewGuid(), queued = Guid.NewGuid();
        try
        {
            Assert.Equal(1, await Program.Main(["run", "--id", lost.ToString(), "--workspace", scope.DirectoryPath, "lose-response"]));
            Assert.True((await client.CallAsync(new("run", queued, "second"), token)).Ok);
            var held = (await client.CallAsync(new("drain"), token)).Admission!;
            Assert.Equal((1L, 1L, 1L), (held.Queued, held.Occupied, held.Uncertain));
            Assert.False(held.WritersDrained);
            Assert.Equal("outstanding_writers", (await client.CallAsync(new("resume-admission", held.Epoch!.Value), token)).Error);
            Assert.Equal("workspace_drained", (await client.CallAsync(new("run", Guid.NewGuid(), "third"), token)).Error);
            var recovery = await client.CallAsync(new("recovery", lost), token);
            var evidence = new EndConfirmation(Guid.NewGuid(), recovery.Revision!.Value, "Disposable peer exited", "fixture-exit");
            Assert.True((await client.CallAsync(new("confirm-ended", lost, Confirmation: evidence), token)).Ok);
            Assert.Equal(0, await Program.Main(["watch", queued.ToString(), "--workspace", scope.DirectoryPath]));
            var done = (await client.CallAsync(new("admission"), token)).Admission!;
            Assert.True(done.WritersDrained);
            Assert.Equal(held.Epoch, done.Epoch);
            Assert.Equal("result_unavailable", (await client.CallAsync(new("result", lost), token)).Error);
        }
        finally { await client.CallAsync(new("host-stop"), token); }
    }

    [Fact]
    public async Task BoundPriorSchemaUpgradesOnceAndRetainsRevocationAndFutureEpoch()
    {
        using var scope = new WorkspaceFixture();
        var workspace = scope.Workspace;
        await using var directory = await workspace.AcquirePrivateDirectoryAsync(default);
        var original = await CompletionDatabase.OpenAsync(directory, default);
        Guid granted = Guid.NewGuid();
        var routes = new SubscriptionRegistry(original);
        Assert.True(routes.Enroll(granted, new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid())).Ok);
        Assert.True(routes.Revoke(granted).Ok);
        original.Write("BEGIN; ALTER TABLE owner DROP COLUMN drain; UPDATE owner SET version=1; COMMIT;");
        var migrated = await CompletionDatabase.OpenAsync(directory, default);
        Assert.Null(new SubscriptionRegistry(migrated).Active(granted));
        Guid epoch = Guid.NewGuid();
        migrated.Write("UPDATE owner SET drain=$epoch", ("$epoch", epoch));
        var reopened = await CompletionDatabase.OpenAsync(directory, default);
        Assert.Equal(epoch, Assert.Single(reopened.Query("SELECT drain FROM owner WHERE version=2", row => row.GetGuid(0))));
    }
}
