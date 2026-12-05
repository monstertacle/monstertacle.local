using System.Text;
using System.Text.Json;
using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local;

internal sealed class AcpTurn(string native, int maxBytes)
{
    internal const string Adapter = "acp-v1";
    internal static ProviderReply Failure(ExecutionCertainty certainty, ErrorCode code) =>
        new(code == ErrorCode.Cancelled ? RequestState.Cancelled : RequestState.Failed, certainty, "", false, null, new(code, certainty));

    private readonly StringBuilder output = new();
    private int bytes;
    private bool truncated;

    internal void Update(JsonElement envelope)
    {
        if (envelope.GetProperty("sessionId").GetString() != native) throw new InvalidDataException();
        var update = envelope.GetProperty("update");
        if (update.GetProperty("sessionUpdate").GetString() != "agent_message_chunk") return;
        var content = update.GetProperty("content");
        if (content.GetProperty("type").GetString() != "text") { truncated = true; return; }
        string text = content.GetProperty("text").GetString() ?? throw new InvalidDataException();
        if (truncated || Encoding.UTF8.GetByteCount(text) > maxBytes - bytes) { truncated = true; return; }
        bytes += Encoding.UTF8.GetByteCount(text);
        output.Append(text);
    }

    internal ProviderReply Finish(JsonElement reply)
    {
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
}
