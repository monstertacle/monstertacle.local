using System.Security.Cryptography;
using System.Text;
using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local;

internal sealed class CompletionSource(CompletionDatabase database, Guid workspace)
{
    internal SubscriptionRegistry Routes { get; } = new(database);
    internal CompletionIntents Intents { get; } = new(database);

    internal LocalReply? Bind(LocalRequest call, string fingerprint, bool alreadyAdmitted)
    {
        if (call.Selection is { } scope)
        {
            var route = Routes.Active(scope.Subscription);
            if (route is null || scope.Thread is { } thread && thread != route.Conversation)
                return LocalReply.Fail(SubscriptionRegistry.Denied);
        }
        return Intents.Bind(call.Id, call.Selection?.Subscription, fingerprint, alreadyAdmitted);
    }

    internal async Task<LocalReply> ReadAsync(Guid subscription, long after,
        Func<Guid, CancellationToken, Task<RequestSnapshot?>> lookup, CancellationToken token)
    {
        var route = Routes.Active(subscription);
        if (route is null) return LocalReply.Fail(SubscriptionRegistry.Denied);
        if (after < 0 || after > Intents.LastCursor(subscription)) return LocalReply.Fail("invalid_cursor");
        foreach (var (request, fingerprint) in Intents.Pending(subscription))
        {
            var snapshot = await lookup(request, token);
            if (snapshot is null) continue;
            if (snapshot.RequestId != request || snapshot.SubmissionFingerprint != fingerprint) return LocalReply.Fail("request_conflict");
            if (snapshot.State is RequestState.Queued or RequestState.Running) continue;
            Intents.Complete(request, subscription, snapshot.State.ToString(), snapshot.Certainty.ToString(), Digest(snapshot));
        }
        var events = Intents.Page(subscription, after);
        return new LocalReply(true) { Feed = new(subscription, route.Installation, route.Principal, route.Conversation, workspace, events) };
    }

    internal static string? Digest(RequestSnapshot snapshot)
    {
        if (snapshot.State != RequestState.Succeeded || snapshot.Certainty != ExecutionCertainty.ConfirmedEnded
            || snapshot.Result is not { OutputComplete: true } result) return null;
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(result.Output)));
    }
}
