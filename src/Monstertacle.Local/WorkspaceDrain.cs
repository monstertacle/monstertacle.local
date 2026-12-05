using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local;

internal sealed record AdmissionStatus(Guid Workspace, Guid Owner, Guid? Epoch, long Queued, long Occupied, long Uncertain)
{
    public bool WritersDrained => Epoch.HasValue && Queued == 0 && Occupied == 0 && Uncertain == 0;
}

internal sealed class WorkspaceDrain(CompletionDatabase database, ISessionStatisticsStore store, Guid workspace)
{
    private (Guid Owner, Guid? Epoch) Identity => database.Query("SELECT ledger,drain FROM owner WHERE version=2",
        row => (row.GetGuid(0), row.IsDBNull(1) ? (Guid?)null : row.GetGuid(1))).Single();

    internal bool IsDraining => Identity.Epoch.HasValue;

    internal async Task<LocalReply> ExecuteAsync(LocalRequest call, CancellationToken token)
    {
        if (call.Operation == "drain")
            database.Write("UPDATE owner SET drain=$epoch WHERE version=2 AND drain IS NULL", ("$epoch", Guid.NewGuid()));

        var counts = await store.GetRuntimeStatisticsAsync(token);
        var identity = Identity;
        var status = new AdmissionStatus(workspace, identity.Owner, identity.Epoch, counts.QueuedRequests, counts.OccupiedReservations, counts.UncertainReservations);
        if (call.Operation == "resume-admission")
        {
            if (call.Id != status.Epoch) return LocalReply.Fail("stale_drain");
            if (!status.WritersDrained) return LocalReply.Fail("outstanding_writers");
            if (database.Write("UPDATE owner SET drain=NULL WHERE version=2 AND drain=$epoch", ("$epoch", call.Id)) != 1)
                return LocalReply.Fail("stale_drain");
            status = status with { Epoch = null };
        }
        return new LocalReply(true, State: status.Epoch.HasValue ? "Draining" : "Open") { Admission = status };
    }
}
