namespace Monstertacle.Local;

internal sealed class SubscriptionRegistry(CompletionDatabase database)
{
    internal const int MaximumSubscriptions = 256;
    internal const string Denied = "subscription_denied";

    internal Enrollment? Active(Guid subscription) => database.Query(
        "SELECT installation, principal, conversation FROM routes WHERE id=$id AND revoked=0",
        row => new Enrollment(row.GetGuid(0), row.GetGuid(1), row.GetGuid(2)), ("$id", subscription)).SingleOrDefault();

    internal LocalReply Enroll(Guid id, Enrollment? route)
    {
        if (route is null || route.Installation == Guid.Empty || route.Principal == Guid.Empty || route.Conversation == Guid.Empty)
            return LocalReply.Fail("invalid_enrollment");
        database.Write("""
            INSERT OR IGNORE INTO routes(id,installation,principal,conversation)
            SELECT $id,$installation,$principal,$conversation WHERE (SELECT COUNT(*) FROM routes)<$limit
            """, ("$id", id), ("$installation", route.Installation), ("$principal", route.Principal),
            ("$conversation", route.Conversation), ("$limit", MaximumSubscriptions));
        return Active(id) == route ? new(true, id, "Enrolled") : LocalReply.Fail(Denied);
    }

    internal LocalReply Revoke(Guid id) =>
        database.Write("UPDATE routes SET revoked=1 WHERE id=$id", ("$id", id)) == 1
            ? new(true, id, "Revoked") : LocalReply.Fail(Denied);
}
