using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Monstertacle.Local;

internal sealed record DesktopEvent(long Cursor, Guid EventId, Guid RequestId, string State, string Certainty, string? Sha256)
{
    internal void Validate(long after)
    {
        bool succeeded = State == "Succeeded";
        if (Cursor != checked(after + 1) || EventId == Guid.Empty || RequestId == Guid.Empty ||
            State is not ("Succeeded" or "Failed" or "Cancelled" or "Interrupted" or "TimedOut") ||
            Certainty is not ("ConfirmedEnded" or "Unknown" or "NotStarted") || succeeded && Certainty != "ConfirmedEnded" ||
            Sha256 is not null && (!succeeded || Sha256.Length != 64 || !Sha256.All(char.IsAsciiHexDigitLower)))
            throw new InvalidDataException("Invalid terminal notification.");
    }
}

internal static class DesktopFeed
{
    internal static async Task<DesktopEvent?> ReadAsync(DesktopRoute route, string directory, long after, CancellationToken token)
    {
        var transport = new StdioClientTransport(new() { Command = route.Feed.Executable, Arguments = route.Feed.Arguments,
            WorkingDirectory = directory });
        await using var client = await McpClient.CreateAsync(transport, cancellationToken: token);
        var reply = await client.CallToolAsync("local_events", new Dictionary<string, object?> { ["after"] = after }, cancellationToken: token);
        if (reply.IsError == true) throw new InvalidDataException("Source refused the event read.");
        var body = reply.StructuredContent ?? JsonSerializer.Deserialize<JsonElement>(((TextContentBlock)reply.Content.Single()).Text);
        return First(body, route.Destination, after);
    }

    internal static DesktopEvent? First(JsonElement body, DesktopIdentity destination, long after)
    {
        if (!body.GetProperty("ok").GetBoolean()) throw new UnauthorizedAccessException();
        var feed = body.GetProperty("feed");
        if (feed.Deserialize<DesktopIdentity>(JsonSerializerOptions.Web) != destination) throw new UnauthorizedAccessException();
        var events = feed.GetProperty("events");
        if (events.GetArrayLength() == 0) return null;
        var item = events[0].Deserialize<DesktopEvent>(LocalProtocol.Json) ?? throw new InvalidDataException();
        item.Validate(after);
        return item;
    }
}
