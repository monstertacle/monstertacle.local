using System.Text;
using Monstertacle.Multisession;
using Monstertacle.Multisession.Contracts;
using Monstertacle.Multisession.Requests;

namespace Monstertacle.Local;

internal sealed class WorkspaceAdmission(Workspace workspace, SessionRuntime runtime, CompletionSource completions, WorkspaceDrain drain)
{
    internal const string Profile = "workspace-agent";

    internal async Task<LocalReply?> AdmitAsync(LocalRequest call, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(call.Input) || Encoding.UTF8.GetByteCount(call.Input) > LocalProtocol.MaxInputBytes)
            return LocalReply.Fail("invalid_input");

        if (call.Selection is not null && call.After.HasValue) return LocalReply.Fail(SubscriptionRegistry.Denied);
        var previous = call.After is { } id ? await runtime.Requests.GetRequestAsync(id, token) : null;
        if (call.After.HasValue && previous is null) return LocalReply.Fail("predecessor_not_found");
        Guid sessionId = previous?.SessionId ?? call.Id;
        var submission = new SubmitRequest(sessionId, call.Input, TimeSpan.FromMinutes(30), workspace.PipeName, true);

        var existing = await runtime.Requests.GetRequestAsync(call.Id, token);
        if (existing is null && drain.IsDraining)
            return LocalReply.Fail(call.Selection is null ? "workspace_drained" : SubscriptionRegistry.Denied);
        string fingerprint = RequestSubmissionFingerprint.Compute(submission);
        var bindingError = completions.Bind(call, fingerprint, existing is not null);
        if (bindingError is not null) return bindingError;
        if (existing is not null)
        {
            bool follows = previous is null || existing.Sequence == previous.Sequence + 1;
            return follows && existing.SubmissionFingerprint == fingerprint
                ? null : LocalReply.Fail("request_conflict");
        }
        if (previous is null)
        {
            if (await runtime.Sessions.GetSessionAsync(sessionId, token) is null)
                await runtime.Sessions.CreateSessionAsync(sessionId, Profile, new(workspace.DirectoryPath, workspace.PipeName), token);
        }
        else if (!await CanContinueAsync(previous, token)) return LocalReply.Fail("predecessor_unavailable");

        await runtime.Requests.SubmitAsync(call.Id, submission, token);
        return null;
    }

    private async Task<bool> CanContinueAsync(RequestSnapshot previous, CancellationToken token)
    {
        if (previous is not { State: RequestState.Succeeded, Certainty: ExecutionCertainty.ConfirmedEnded, Result.OutputComplete: true })
            return false;
        string? cursor = null;
        do
        {
            var page = await runtime.Requests.ListRequestsAsync(previous.SessionId, 16, cursor, token);
            if (page.Items.Any(item => item.Sequence > previous.Sequence)) return false;
            cursor = page.NextCursor;
        } while (cursor is not null);
        return true;
    }
}
