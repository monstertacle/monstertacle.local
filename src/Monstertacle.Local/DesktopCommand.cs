using System.Text.Json;
using Monstertacle.Multisession.Checkpoints.Delivery;
using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local;

internal static class DesktopCommand
{
    internal static async Task<int> RunAsync(string command, string directory, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var token = deadline.Token;
        await using var lease = NativeLease.OpenExisting(directory);
        var route = await DesktopRoute.ReadAsync(lease, token);
        var options = route.Options(directory);
        const string seal = "enrolled";
        bool marked = File.Exists(Path.Combine(directory, seal));
        bool stored = File.Exists(options.StatePath);
        if (marked != stored || !stored && command != "desktop-init")
        {
            Console.Error.WriteLine("Restore this channel's private directory, including its original enrollment and checkpoint.");
            return 4;
        }
        if (command == "desktop-init")
        {
            if (marked) throw new InvalidDataException("Channel already initialized.");
            await lease.PrepareFileAsync(seal, StateFileMode.CreateNew, token);
            using var initial = await DeliveryCheckpoint.OpenAsync(options, token);
            Console.WriteLine("{\"state\":\"initialized\"}");
            return 0;
        }
        using var checkpoint = await DeliveryCheckpoint.OpenExistingAsync(options, token);
        var state = await checkpoint.ReadAsync(token);
        Task<DesktopEvent?> Authorize(CancellationToken ct) => DesktopFeed.ReadAsync(route, directory, state.Position, ct);
        var next = await Authorize(token);
        using var socket = new CodexSocket();
        if (next is not null) await socket.ConnectAsync(route.Socket, token);
        var conversation = new CodexConversation(socket, route.Destination.Conversation);
        var outcome = await new DesktopDelivery(checkpoint, route.Destination).StepAsync(next, conversation, Authorize, directory, token);
        Console.WriteLine(JsonSerializer.Serialize(outcome, LocalProtocol.Json));
        return outcome.State is "accepted" or "idle" ? 0 : 3;
    }
}
