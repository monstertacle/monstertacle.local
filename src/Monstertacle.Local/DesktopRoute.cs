using System.Security.Cryptography;
using System.Text.Json;
using Monstertacle.Multisession.Checkpoints.Delivery;
using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local;

internal sealed record DesktopIdentity(Guid Subscription, Guid Installation, Guid Principal, Guid Workspace, Guid Conversation)
{
    internal bool IsBound => Subscription != Guid.Empty && Installation != Guid.Empty && Principal != Guid.Empty &&
        Workspace != Guid.Empty && Conversation != Guid.Empty;
}

internal sealed record DesktopRoute(DesktopIdentity Destination, string Socket, AgentCommand Feed)
{
    internal static async Task<DesktopRoute> ReadAsync(IStateDirectoryLease directory, CancellationToken token)
    {
        const string name = "route.json";
        await directory.PrepareFileAsync(name, StateFileMode.OpenExisting, token);
        using var file = File.OpenRead(Path.Combine(directory.StateDirectory, name));
        if (file.Length > 8192) throw new InvalidDataException();
        var route = await JsonSerializer.DeserializeAsync<DesktopRoute>(file, LocalProtocol.Json, token);
        if (route?.Destination?.IsBound != true || !Path.IsPathFullyQualified(route.Socket) ||
            route.Feed?.Arguments is null || !Path.IsPathFullyQualified(route.Feed.Executable) || route.Feed.Arguments.Any(a => a is null))
            throw new InvalidDataException("Invalid desktop enrollment.");
        return route;
    }

    internal DeliveryCheckpointOptions Options(string directory)
    {
        string digest = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this, LocalProtocol.Json)));
        var channel = new DeliveryChannel(Destination.Installation.ToString(), Destination.Subscription.ToString(), digest);
        return new(Path.Combine(directory, "delivery.sqlite"), channel);
    }
}
