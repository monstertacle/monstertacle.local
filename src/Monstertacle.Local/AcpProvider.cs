using System.Text.Json;
using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local;

internal sealed class AcpProvider(AgentCommand command) : ISessionProvider
{
    internal const string Adapter = AcpTurn.Adapter;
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
        if (binding.SessionReference is not null) return AcpTurn.Failure(ExecutionCertainty.Unknown, ErrorCode.SessionBlocked);
        bool promptIssued = false;
        try
        {
            string cwd = request.Session.ExecutionContext.WorkspaceDirectory ?? throw new InvalidDataException();
            await using var acp = new AcpConnection(cwd, command);
            var initialized = await acp.RequestAsync("initialize", new { protocolVersion = 1, clientCapabilities = new { } }, null, token);
            if (initialized.GetProperty("protocolVersion").GetInt32() != 1) throw new InvalidDataException();
            var opened = await acp.RequestAsync("session/new", new { cwd, mcpServers = Array.Empty<object>() }, null, token);
            string native = opened.GetProperty("sessionId").GetString() ?? throw new InvalidDataException();
            if (string.IsNullOrWhiteSpace(native) || native.Length > 256) throw new InvalidDataException();
            await observe(new(ProviderObservationKind.SessionEstablished, native), token);
            var turn = new AcpTurn(native, request.MaxOutputBytes);
            var prompt = new { sessionId = native, prompt = new[] { new { type = "text", text = request.Input } } };
            promptIssued = true;
            var reply = await acp.RequestAsync("session/prompt", prompt, turn.Update, token);
            return turn.Finish(reply);
        }
        catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or InvalidOperationException
            or ArgumentException or FormatException or InvalidDataException or System.ComponentModel.Win32Exception or OperationCanceledException)
        {
            return AcpTurn.Failure(promptIssued ? ExecutionCertainty.Unknown : ExecutionCertainty.NotStarted,
                e is OperationCanceledException ? ErrorCode.Cancelled : ErrorCode.ProviderUnavailable);
        }
    }

    public ValueTask<ProviderReply> InspectAsync(ProviderSessionContext context, string operationId, CancellationToken token)
        => ValueTask.FromResult(AcpTurn.Failure(ExecutionCertainty.Unknown, ErrorCode.UnsupportedProviderAction));
    public ValueTask<ProviderReply> CancelAsync(ProviderSessionContext context, string operationId, CancellationToken token)
        => ValueTask.FromResult(AcpTurn.Failure(ExecutionCertainty.Unknown, ErrorCode.UnsupportedProviderAction));
}
