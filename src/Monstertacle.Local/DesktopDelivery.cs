using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Monstertacle.Multisession.Checkpoints.Delivery;

namespace Monstertacle.Local;

internal sealed record DesktopPacket(string Attempt, DesktopIdentity Destination, DesktopEvent Event);
internal sealed record DesktopReceipt(DesktopPacket Packet, string PayloadSha256, SavedItem Evidence);
internal sealed record DeliveryStep(string State, long Cursor, DesktopReceipt? Receipt = null);

internal sealed class DesktopDelivery(IDeliveryCheckpoint checkpoint, DesktopIdentity destination)
{
    internal async Task<DeliveryStep> StepAsync(DesktopEvent? next, CodexConversation conversation,
        Func<CancellationToken, Task<DesktopEvent?>> authorize, string stateDirectory, CancellationToken token)
    {
        var state = await checkpoint.ReadAsync(token);
        if (next is null && state.Pending is null) return new("idle", state.Position, state.Acknowledgement is null ? null : JsonSerializer.Deserialize<DesktopReceipt>(state.Acknowledgement, LocalProtocol.Json));
        if (next is null) throw new InvalidDataException("The source no longer attests the pending event.");
        if (state.Pending is null) state = await StageAsync(next, token);
        var pending = state.Pending ?? throw new InvalidDataException();
        var packet = JsonSerializer.Deserialize<DesktopPacket>(pending.Payload.Span, LocalProtocol.Json) ?? throw new InvalidDataException();
        if (packet.Destination != destination || packet.Event != next) throw new InvalidDataException("Pending event differs from the authorized source.");
        string payload = Encoding.UTF8.GetString(pending.Payload.Span);
        await conversation.CheckAvailableAsync(token);
        if (state.Phase == DeliveryPhase.Pending)
        {
            var prior = await conversation.InspectAsync(payload, packet, beforeSend: true, token);
            if (prior.ConflictingEvent || prior.Item is not null) return new("event_already_observed", state.Position);
            if (!prior.Complete) return new("history_unavailable", state.Position);
            await conversation.ResumeAsync(token);
            if (await authorize(token) != next) throw new UnauthorizedAccessException();
            await checkpoint.MarkSendingAsync(token);
            string turn = await conversation.SendAsync(payload, token);
            await ObservedTurn.SaveAsync(stateDirectory, packet.Attempt, turn, token);
        }
        else if (state.Phase != DeliveryPhase.Sending) return new("uncertain", state.Position);
        return await ReconcileAsync(packet, pending, conversation, authorize, stateDirectory, token);
    }

    private async Task<DeliveryStep> ReconcileAsync(DesktopPacket packet, PendingItem pending, CodexConversation conversation,
        Func<CancellationToken, Task<DesktopEvent?>> authorize, string stateDirectory, CancellationToken token)
    {
        string payload = Encoding.UTF8.GetString(pending.Payload.Span);
        var history = await conversation.InspectAsync(payload, packet, beforeSend: false, token);
        var match = history.Item;
        if (!history.Complete || match is null || !ObservedTurn.Agrees(stateDirectory, packet.Attempt, match.Turn)) return new("uncertain", packet.Event.Cursor - 1);
        if (await authorize(token) != packet.Event) throw new UnauthorizedAccessException();
        var receipt = new DesktopReceipt(packet, pending.Digest, match);
        await checkpoint.AcceptAsync(pending.Payload, JsonSerializer.Serialize(receipt, LocalProtocol.Json), token);
        return new("accepted", packet.Event.Cursor, receipt);
    }

    private async Task<CheckpointState> StageAsync(DesktopEvent next, CancellationToken token)
    {
        var packet = new DesktopPacket(Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)), destination, next);
        await checkpoint.StageAsync(next.Cursor, JsonSerializer.SerializeToUtf8Bytes(packet, LocalProtocol.Json), token);
        return await checkpoint.ReadAsync(token);
    }
}
