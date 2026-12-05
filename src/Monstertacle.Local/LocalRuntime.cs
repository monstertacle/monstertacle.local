using Monstertacle.Multisession;
using Monstertacle.Multisession.Contracts;
using Monstertacle.Multisession.Storage.Sqlite;

namespace Monstertacle.Local;

internal sealed class LocalRuntime(Workspace workspace, SessionRuntime runtime, CompletionSource completions, WorkspaceDrain drain) : IAsyncDisposable
{

    internal static async Task<LocalRuntime> OpenAsync(Workspace workspace, IStateDirectoryLease directory, CancellationToken token)
    {
        string path = Path.Combine(workspace.StatePath, "runtime");
        bool existing = Directory.Exists(path);
        var command = await AgentCommand.ReadOrCreateAsync(directory, token, requireExisting: existing);
        var database = await CompletionDatabase.OpenAsync(directory, token, command);
        var agent = new AcpProvider(command);
        var lease = existing ? NativeLease.OpenExisting(path) : NativeLease.CreateNew(path);
        ISessionStore? store = null;
        SessionRuntime? instance = null;
        try
        {
            var options = new RuntimeOptions { StateDirectory = path, Retention = new(true, null),
                MaxConcurrentRequests = 1, MaxQueuedRequests = 32, MaxInputBytes = LocalProtocol.MaxInputBytes,
                MaxOutputBytes = LocalProtocol.MaxOutputBytes };
            store = existing ? await SqliteStoreFactory.OpenExistingAsync(lease, workspace.TrustScope, options, token)
                : await SqliteStoreFactory.CreateNewAsync(lease, workspace.TrustScope, options, token);
            instance = new SessionRuntime(store, lease, [new("acp", AcpProvider.Adapter, 1, agent)],
                [new(WorkspaceAdmission.Profile, "acp", "agent-default", ExecutionKind.AgentTask, new("1", new Dictionary<string, string>()))]);
            await instance.StartAsync(options, token);
            return new(workspace, instance, new(database, workspace.TrustScope), new(database, store, workspace.TrustScope));
        }
        catch
        {
            if (instance is not null) await instance.DisposeAsync();
            else { if (store is not null) await store.DisposeAsync(); await lease.DisposeAsync(); }
            throw;
        }
    }

    internal async Task<LocalReply> ExecuteAsync(LocalRequest call, CancellationToken token)
    {
        if (call.Operation is "admission" or "drain" or "resume-admission") return await drain.ExecuteAsync(call, token);
        if (call.Id == Guid.Empty) return LocalReply.Fail("invalid_id");
        switch (call.Operation)
        {
            case "enroll": return completions.Routes.Enroll(call.Id, call.Selection?.Enrollment);
            case "revoke": return completions.Routes.Revoke(call.Id);
            case "events": return await completions.ReadAsync(call.Id, call.Selection?.After ?? 0,
                async (id, ct) => await runtime.Requests.GetRequestAsync(id, ct), token);
            case "recovery" or "confirm-ended": return await RecoverAsync(call, token);
            case "run":
                var refusal = await new WorkspaceAdmission(workspace, runtime, completions, drain).AdmitAsync(call, token);
                if (refusal is not null) return refusal;
                break;
            case "cancel": await runtime.Requests.CancelRequestAsync(call.Id, token); break;
            case "status" or "result": break;
            default: return LocalReply.Fail("unknown_operation");
        }
        var snapshot = await runtime.Requests.GetRequestAsync(call.Id, token);
        if (snapshot is null) return LocalReply.Fail("not_found");
        string? output = null;
        string? hash = null;
        if (call.Operation == "result")
        {
            hash = CompletionSource.Digest(snapshot);
            if (hash is null) return LocalReply.Fail("result_unavailable");
            output = snapshot.Result!.Output;
        }
        return new(true, call.Id, snapshot.State.ToString(), snapshot.Certainty.ToString(), output, hash, snapshot.Result?.Error?.Code.ToString());
    }

    private async Task<LocalReply> RecoverAsync(LocalRequest call, CancellationToken token)
    {
        var target = new RecoveryTarget(RecoveryTargetKind.RequestExecution, call.Id);
        if (call.Operation == "confirm-ended")
        {
            if (call.Confirmation is not { } d) return LocalReply.Fail("confirmation_required");
            await runtime.Recovery.ResolveRecoveryAsync(new(d.Decision, target, d.Revision, RecoveryDecisionKind.ConfirmEnded,
                d.Reason, d.Evidence), token);
            return new(true, call.Id, "DecisionRecorded");
        }
        var item = await runtime.Recovery.GetRecoveryCaseAsync(target, token);
        return item is null ? LocalReply.Fail("no_recovery_case") :
            new(true, call.Id, item.Status.ToString(), item.Certainty.ToString(), Revision: item.Revision);
    }

    public ValueTask DisposeAsync() => runtime.DisposeAsync();
}
