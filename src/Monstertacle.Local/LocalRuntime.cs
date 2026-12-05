using System.Security.Cryptography;
using System.Text;
using Monstertacle.Multisession;
using Monstertacle.Multisession.Contracts;
using Monstertacle.Multisession.Requests;
using Monstertacle.Multisession.Storage.Sqlite;
#if WINDOWS
using NativeLease = Monstertacle.Multisession.Windows.WindowsStateDirectoryLease;
#else
using NativeLease = Monstertacle.Multisession.Linux.LinuxStateDirectoryLease;
#endif

namespace Monstertacle.Local;

internal sealed class LocalRuntime(Workspace workspace, SessionRuntime runtime) : IAsyncDisposable
{
    private const string Profile = "workspace-agent";

    internal static async Task<LocalRuntime> OpenAsync(Workspace workspace, CancellationToken token)
    {
        string path = Path.Combine(workspace.StatePath, "runtime");
        bool existing = Directory.Exists(path);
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
            var agent = new AcpProvider();
            instance = new SessionRuntime(store, lease, [new("acp", AcpProvider.Adapter, 1, agent)],
                [new(Profile, "acp", "agent-default", ExecutionKind.AgentTask, new("1", new Dictionary<string, string>()))]);
            await instance.StartAsync(options, token);
            return new(workspace, instance);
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
        if (call.Id == Guid.Empty) return LocalReply.Fail("invalid_id");
        if (call.Operation == "run")
        {
            if (string.IsNullOrWhiteSpace(call.Input) || Encoding.UTF8.GetByteCount(call.Input) > LocalProtocol.MaxInputBytes)
                return LocalReply.Fail("invalid_input");
            var submission = new SubmitRequest(call.Id, call.Input, TimeSpan.FromMinutes(30), workspace.PipeName, true);
            var prior = await runtime.Requests.GetRequestAsync(call.Id, token);
            if (prior is null)
            {
                if (await runtime.Sessions.GetSessionAsync(call.Id, token) is null)
                    await runtime.Sessions.CreateSessionAsync(call.Id, Profile, new(workspace.DirectoryPath, workspace.PipeName), token);
                await runtime.Requests.SubmitAsync(call.Id, submission, token);
            }
            else if (prior.SubmissionFingerprint != RequestSubmissionFingerprint.Compute(submission))
                return LocalReply.Fail("request_conflict");
        }
        else if (call.Operation == "cancel") await runtime.Requests.CancelRequestAsync(call.Id, token);
        else if (call.Operation is not ("status" or "result")) return LocalReply.Fail("unknown_operation");
        var snapshot = await runtime.Requests.GetRequestAsync(call.Id, token);
        if (snapshot is null) return LocalReply.Fail("not_found");
        string? output = null;
        string? hash = null;
        if (call.Operation == "result")
        {
            if (snapshot.State != RequestState.Succeeded || snapshot.Certainty != ExecutionCertainty.ConfirmedEnded
                || snapshot.Result is not { OutputComplete: true } result) return LocalReply.Fail("result_unavailable");
            output = result.Output;
            hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(output)));
        }
        return new(true, call.Id, snapshot.State.ToString(), snapshot.Certainty.ToString(), output, hash, snapshot.Result?.Error?.Code.ToString());
    }

    public ValueTask DisposeAsync() => runtime.DisposeAsync();
}
