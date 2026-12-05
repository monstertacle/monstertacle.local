using System.Text.Json;

namespace Monstertacle.Local;

internal static class AcpSession
{
    internal static async Task<string> ConnectAsync(AcpConnection connection, string cwd, string? persisted, CancellationToken token)
    {
        var hello = await connection.RequestAsync("initialize", new { protocolVersion = 1, clientCapabilities = new { } }, null, token);
        if (hello.GetProperty("protocolVersion").GetInt32() != 1) throw new InvalidDataException();
        var servers = Array.Empty<object>();
        if (persisted is null)
        {
            var opened = await connection.RequestAsync("session/new", new { cwd, mcpServers = servers }, null, token);
            return Validate(opened.GetProperty("sessionId").GetString());
        }
        Validate(persisted);
        if (!hello.GetProperty("agentCapabilities").TryGetProperty("loadSession", out var load) || load.ValueKind != JsonValueKind.True)
            throw new InvalidDataException();
        var loaded = await connection.RequestAsync("session/load", new { cwd, sessionId = persisted, mcpServers = servers }, update =>
        {
            if (update.GetProperty("sessionId").GetString() != persisted) throw new InvalidDataException();
        }, token);
        if (loaded.ValueKind != JsonValueKind.Object) throw new InvalidDataException();
        return persisted;
    }

    private static string Validate(string? id) =>
        !string.IsNullOrWhiteSpace(id) && id.Length <= 256 ? id : throw new InvalidDataException();
}
