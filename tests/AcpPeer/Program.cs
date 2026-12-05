using System.Text.Json;

if (args is ["desktop-feed"]) { await FeedPeer.ServeAsync(); return; }

string? line;
string? workspace = null;
const string session = "disposable-fixture";
while ((line = Console.ReadLine()) is not null)
{
    using var doc = JsonDocument.Parse(line);
    var root = doc.RootElement;
    if (!root.TryGetProperty("method", out var method)) continue;
    var id = root.GetProperty("id").GetInt32();
    object result;
    switch (method.GetString())
    {
        case "initialize":
            result = new { protocolVersion = 1, agentCapabilities = new { } };
            break;
        case "session/new":
            workspace = root.GetProperty("params").GetProperty("cwd").GetString();
            result = new { sessionId = session };
            break;
        case "session/prompt":
            var prompt = root.GetProperty("params").GetProperty("prompt")[0].GetProperty("text").GetString();
            await File.AppendAllTextAsync(Path.Combine(workspace!, "calls.txt"), "called\n");
            if (prompt == "lose-response") return;
            await Task.Delay(350);
            var update = new { sessionUpdate = "agent_message_chunk", content = new { type = "text", text = "Reviewed " + Path.GetFileName(workspace) } };
            Console.WriteLine(JsonSerializer.Serialize(new { jsonrpc = "2.0", method = "session/update", @params = new { sessionId = session, update } }));
            result = new { stopReason = "end_turn" };
            break;
        default: throw new InvalidDataException();
    }
    Console.WriteLine(JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result }));
}
