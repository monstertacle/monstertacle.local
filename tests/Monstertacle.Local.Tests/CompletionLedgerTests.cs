using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local.Tests;

public sealed class CompletionLedgerTests : IAsyncLifetime
{
    private static readonly Enrollment Origin = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    private readonly WorkspaceFixture scope = new();
    private IStateDirectoryLease directory = null!;
    private CompletionDatabase database = null!;
    private CompletionSource source = null!;

    public async Task InitializeAsync()
    {
        directory = await scope.Workspace.AcquirePrivateDirectoryAsync(default);
        database = await CompletionDatabase.OpenAsync(directory, default);
        source = new CompletionSource(database, scope.Workspace.TrustScope);
    }

    public async Task DisposeAsync()
    {
        await directory.DisposeAsync();
        scope.Dispose();
    }

    [Fact]
    public async Task PrivateLedgerRemembersBindingsAndRejectsLateOrRevokedSubscriptions()
    {
        Guid subscription = Guid.NewGuid(), id = Guid.NewGuid();
        var run = new LocalRequest("run", id) { Selection = new(subscription, Origin.Conversation) };
        Assert.Equal("invalid_enrollment", source.Routes.Enroll(subscription, Origin with { Principal = Guid.Empty }).Error);
        Assert.True(source.Routes.Enroll(subscription, Origin).Ok);
        Assert.False(source.Routes.Enroll(subscription, Origin with { Conversation = Guid.NewGuid() }).Ok);
        Assert.Equal("request_conflict", source.Bind(run, "same", true)?.Error);
        Assert.Null(source.Bind(run, "same", false));
        Assert.Null(source.Bind(run, "same", true));
        Assert.Equal("request_conflict", source.Bind(run, "changed", false)?.Error);
        Assert.Equal("request_conflict", source.Bind(run with { Selection = null }, "same", false)?.Error);
        Assert.Equal("subscription_denied", source.Bind(run with { Selection = new(subscription, Guid.NewGuid()) }, "same", false)?.Error);
        var reopened = new CompletionSource(await CompletionDatabase.OpenAsync(directory, default), scope.Workspace.TrustScope);
        var pending = await reopened.ReadAsync(subscription, 0, (_, _) => Task.FromResult<RequestSnapshot?>(null), default);
        Assert.Empty(pending.Feed!.Events);
        Assert.Equal((id, "same"), Assert.Single(reopened.Intents.Pending(subscription)));
        Assert.True(reopened.Routes.Revoke(subscription).Ok);
        Assert.False(reopened.Routes.Enroll(subscription, Origin).Ok);
        Assert.False(reopened.Routes.Revoke(Guid.NewGuid()).Ok);
        Assert.False((await reopened.ReadAsync(subscription, 0, (_, _) => throw new InvalidOperationException(), default)).Ok);
        Assert.Equal("subscription_denied", reopened.Bind(run, "same", true)?.Error);
    }

    [Fact]
    public async Task BackpressureAndStablePaginationPreserveEveryAcceptedIntent()
    {
        Guid subscription = Guid.NewGuid();
        Assert.True(source.Routes.Enroll(subscription, Origin).Ok);
        for (int i = 0; i < CompletionIntents.MaximumPending; i++)
            Assert.Null(source.Intents.Bind(Guid.NewGuid(), subscription, "fingerprint", false));
        Assert.Equal("subscription_capacity", source.Intents.Bind(Guid.NewGuid(), subscription, "fingerprint", false)?.Error);
        var blocked = await source.ReadAsync(subscription, 0, (id, _) =>
            Task.FromResult<RequestSnapshot?>(new(id, id, 1, RequestState.Running, ExecutionCertainty.Unknown, null) { SubmissionFingerprint = "fingerprint" }), default);
        Assert.Empty(blocked.Feed!.Events);
        var first = await source.ReadAsync(subscription, 0, (id, _) =>
            Task.FromResult<RequestSnapshot?>(new(id, id, 1, RequestState.Failed, ExecutionCertainty.Unknown, null) { SubmissionFingerprint = "fingerprint" }), default);
        Assert.Equal(32, first.Feed!.Events.Count);
        Assert.All(first.Feed.Events, item => { Assert.Null(item.Sha256); Assert.Equal("Unknown", item.Certainty); });
        var next = await source.ReadAsync(subscription, 32, (_, _) => throw new InvalidOperationException(), default);
        Assert.Equal(Enumerable.Range(33, 32).Select(n => (long)n), next.Feed!.Events.Select(e => e.Cursor));
        Assert.Equal(64, first.Feed.Events.Concat(next.Feed.Events).Select(item => item.EventId).Distinct().Count());
        Assert.Null(source.Intents.Bind(Guid.NewGuid(), subscription, "fingerprint", false));
    }

    [Fact]
    public async Task ReconciliationRejectsAnotherAdmissionWithTheSameRequestId()
    {
        Guid route = Guid.NewGuid(), request = Guid.NewGuid();
        Assert.True(source.Routes.Enroll(route, Origin).Ok);
        Assert.Null(source.Intents.Bind(request, route, "enrolled", false));
        var wrong = new RequestSnapshot(request, request, 1, RequestState.Failed, ExecutionCertainty.Unknown, null)
        { SubmissionFingerprint = "another" };
        var reply = await source.ReadAsync(route, 0, (_, _) => Task.FromResult<RequestSnapshot?>(wrong), default);
        Assert.Equal("request_conflict", reply.Error);
        Assert.Equal(0, source.Intents.LastCursor(route));
    }

    [Fact]
    public async Task LifetimeLimitsRejectNewIdentitiesAndKeepTheOriginalRouteReadable()
    {
        Guid subscription = Guid.NewGuid(), request = Guid.NewGuid();
        Assert.True(source.Routes.Enroll(subscription, Origin).Ok);
        Assert.Null(source.Intents.Bind(request, subscription, "original", false));
        // Seed the durable history directly so the test does not dispatch thousands of tasks.
        database.Write("""
            WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM n WHERE i+1<$limit)
            INSERT INTO intents(request,route,fingerprint,event) SELECT i,'archived','saved',i FROM n
            """, ("$limit", CompletionIntents.MaximumRequests));
        database.Write("""
            WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM n WHERE i+1<$limit)
            INSERT INTO routes(id,installation,principal,conversation,revoked) SELECT i,'saved','saved','saved',1 FROM n
            """, ("$limit", SubscriptionRegistry.MaximumSubscriptions));
        Assert.False(source.Routes.Enroll(Guid.NewGuid(), Origin).Ok);
        Assert.True(source.Routes.Enroll(subscription, Origin).Ok);
        Assert.Null(source.Intents.Bind(request, subscription, "original", true));
        Assert.Equal("subscription_capacity", source.Intents.Bind(Guid.NewGuid(), subscription, "new", false)?.Error);
    }
}
