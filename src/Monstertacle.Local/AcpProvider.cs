using System.Text;
using System.Text.Json;
using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local;

internal sealed class AcpProvider : ISessionProvider
{
    internal const string Adapter = "acp-v1";
    public ProviderCapabilities Capabilities { get; } = new(false, true, false, false, true);

    public ValueTask<ProviderBinding> OpenAsync(ProviderSessionContext context, CancellationToken token)
        => ValueTask.FromResult(new ProviderBinding(Adapter, 1, null, null));

    public ValueTask<ProviderBinding> ReopenAsync(ProviderSessionContext context, ProviderBinding binding, CancellationToken token)
        => binding.AdapterId == Adapter && binding.FormatVersion == 1
            ? ValueTask.FromResult(binding) : throw new InvalidDataException();

    public async ValueTask<ProviderReply> SendAsync(ProviderCall request, ProviderBinding binding,
        Func<ProviderObservation, CancellationToken, ValueTask> observe, CancellationToken token)
    {
        // Each job owns a single native turn. Never open a replacement for a previously bound session.
        if (binding.SessionReference is not null) return Failure(ExecutionCertainty.Unknown, ErrorCode.SessionBlocked);
        bool promptIssued = false;
        try
        {
            string cwd = request.Session.ExecutionContext.WorkspaceDirectory ?? throw new InvalidDataException();
            await using var acp = new AcpConnection(cwd);
            var initialized = await acp.RequestAsync("initialize", new { protocolVersion = 1, clientCapabilities = new { } }, null, token);
            if (initialized.GetProperty("protocolVersion").GetInt32() != 1) throw new InvalidDataException();
            var opened = await acp.RequestAsync("session/new", new { cwd, mcpServers = Array.Empty<object>() }, null, token);
            string native = opened.GetProperty("sessionId").GetString() ?? throw new InvalidDataException();
            if (string.IsNullOrWhiteSpace(native) || native.Length > 256) throw new InvalidDataException();
            await observe(new(ProviderObservationKind.SessionEstablished, native), token);
            var output = new StringBuilder();
            int bytes = 0;
            bool truncated = false;
            void Update(JsonElement envelope)
            {
                if (envelope.GetProperty("sessionId").GetString() != native) throw new InvalidDataException();
                var update = envelope.GetProperty("update");
                if (update.GetProperty("sessionUpdate").GetString() != "agent_message_chunk") return;
                var content = update.GetProperty("content");
                if (content.GetProperty("type").GetString() != "text") { truncated = true; return; }
                string text = content.GetProperty("text").GetString() ?? throw new InvalidDataException();
                if (truncated || Encoding.UTF8.GetByteCount(text) > request.MaxOutputBytes - bytes) { truncated = true; return; }
                bytes += Encoding.UTF8.GetByteCount(text);
                output.Append(text);
            }
            var prompt = new { sessionId = native, prompt = new[] { new { type = "text", text = request.Input } } };
            promptIssued = true;
            var reply = await acp.RequestAsync("session/prompt", prompt, Update, token);
            string? reason = reply.GetProperty("stopReason").GetString();
            if (reason != "end_turn")
            {
                if (reason is "max_tokens" or "max_turn_requests" or "refusal" or "cancelled")
                    return Failure(ExecutionCertainty.ConfirmedEnded, reason == "cancelled" ? ErrorCode.Cancelled : ErrorCode.ExecutionFailed);
                return Failure(ExecutionCertainty.Unknown, ErrorCode.ExecutionFailed);
            }
            if (truncated) return Failure(ExecutionCertainty.ConfirmedEnded, ErrorCode.OutputLimitExceeded);
            return new(RequestState.Succeeded, ExecutionCertainty.ConfirmedEnded, output.ToString(), true,
                new(Adapter, 1, native, null), null);
        }
        catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or InvalidOperationException
            or ArgumentException or FormatException or InvalidDataException or System.ComponentModel.Win32Exception or OperationCanceledException)
        {
            return Failure(promptIssued ? ExecutionCertainty.Unknown : ExecutionCertainty.NotStarted,
                e is OperationCanceledException ? ErrorCode.Cancelled : ErrorCode.ProviderUnavailable);
        }
    }

    private static ProviderReply Failure(ExecutionCertainty certainty, ErrorCode code) =>
        new(code == ErrorCode.Cancelled ? RequestState.Cancelled : RequestState.Failed, certainty, "", false, null, new(code, certainty));

    public ValueTask<ProviderReply> InspectAsync(ProviderSessionContext context, string operationId, CancellationToken token)
        => ValueTask.FromResult(Failure(ExecutionCertainty.Unknown, ErrorCode.UnsupportedProviderAction));
    public ValueTask<ProviderReply> CancelAsync(ProviderSessionContext context, string operationId, CancellationToken token)
        => ValueTask.FromResult(Failure(ExecutionCertainty.Unknown, ErrorCode.UnsupportedProviderAction));
}
