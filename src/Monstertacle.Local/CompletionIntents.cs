namespace Monstertacle.Local;

internal sealed class CompletionIntents(CompletionDatabase database)
{
    internal const int MaximumRequests = 4096;
    internal const int MaximumPending = 64;

    internal LocalReply? Bind(Guid request, Guid? route, string fingerprint, bool alreadyAdmitted)
    {
        var saved = database.Query("SELECT route,fingerprint FROM intents WHERE request=$request",
            row => (Route: row.GetGuid(0), Fingerprint: row.GetString(1)), ("$request", request));
        if (saved.Count != 0)
            return saved[0].Route == route && saved[0].Fingerprint == fingerprint ? null : LocalReply.Fail("request_conflict");
        if (route is null) return null;
        if (alreadyAdmitted) return LocalReply.Fail("request_conflict");
        int inserted = database.Write("""
            INSERT INTO intents(request,route,fingerprint,event)
            SELECT $request,$route,$fingerprint,$event
            WHERE (SELECT COUNT(*) FROM intents)<$total
            AND (SELECT COUNT(*) FROM intents WHERE route=$route AND cursor IS NULL)<$pending
            """, ("$request", request), ("$route", route), ("$fingerprint", fingerprint), ("$event", Guid.NewGuid()),
            ("$total", MaximumRequests), ("$pending", MaximumPending));
        return inserted == 1 ? null : LocalReply.Fail("subscription_capacity");
    }

    internal List<(Guid Request, string Fingerprint)> Pending(Guid route) => database.Query(
        "SELECT request,fingerprint FROM intents WHERE route=$route AND cursor IS NULL ORDER BY rowid LIMIT $limit",
        row => (row.GetGuid(0), row.GetString(1)), ("$route", route), ("$limit", MaximumPending));

    internal void Complete(Guid request, Guid route, string state, string certainty, string? digest) =>
        database.Write("""
            UPDATE intents SET cursor=(SELECT COALESCE(MAX(cursor),0)+1 FROM intents WHERE route=$route),
            state=$state,certainty=$certainty,sha=$sha WHERE request=$request AND route=$route AND cursor IS NULL
            """, ("$state", state), ("$certainty", certainty), ("$sha", digest), ("$request", request), ("$route", route));

    internal long LastCursor(Guid route) => database.Query("SELECT COALESCE(MAX(cursor),0) FROM intents WHERE route=$route",
        row => row.GetInt64(0), ("$route", route)).Single();

    internal List<CompletionEvent> Page(Guid route, long after) => database.Query("""
        SELECT cursor,event,request,state,certainty,sha FROM intents WHERE route=$route AND cursor>$after ORDER BY cursor LIMIT 32
        """, row => new CompletionEvent(row.GetInt64(0), row.GetGuid(1), row.GetGuid(2), row.GetString(3),
            row.GetString(4), row.IsDBNull(5) ? null : row.GetString(5)), ("$route", route), ("$after", after));
}
