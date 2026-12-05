using System.Text.Json;

internal static class FeedPeer
{
    internal static async Task ServeAsync()
    {
        while (await Console.In.ReadLineAsync() is { } line)
        {
            using var doc = JsonDocument.Parse(line);
            var request = doc.RootElement;
            if (!request.TryGetProperty("id", out var id)) continue;
            object reply = request.GetProperty("method").GetString() switch
            {
                "initialize" => new { id, jsonrpc = "2.0", result = new { protocolVersion = "2025-11-25", capabilities = new { tools = new { } }, serverInfo = new { name = "fixture", version = "1" } } },
                "tools/call" => Read(id, request.GetProperty("params")),
                _ => new { id, jsonrpc = "2.0", error = new { code = -32601, message = "unknown method" } }
            };
            Console.WriteLine(JsonSerializer.Serialize(reply));
        }
    }

    private static object Read(JsonElement id, JsonElement parameters)
    {
        if (parameters.GetProperty("name").GetString() != "local_events") throw new InvalidDataException();
        long after = parameters.GetProperty("arguments").GetProperty("after").GetInt64();
        string body = File.ReadAllText($"feed-{after}.json");
        return new { id, jsonrpc = "2.0", result = new { content = new[] { new { type = "text", text = body } } } };
    }
}
