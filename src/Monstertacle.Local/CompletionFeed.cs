namespace Monstertacle.Local;

internal sealed record Enrollment(Guid Installation, Guid Principal, Guid Conversation);
internal sealed record SubscriptionAccess(Guid Subscription, Guid? Thread = null, long After = 0, Enrollment? Enrollment = null);
internal sealed record CompletionEvent(long Cursor, Guid EventId, Guid RequestId, string State, string Certainty, string? Sha256);
internal sealed record CompletionFeed(Guid Subscription, Guid Installation, Guid Principal, Guid Conversation, Guid Workspace,
    IReadOnlyList<CompletionEvent> Events);
