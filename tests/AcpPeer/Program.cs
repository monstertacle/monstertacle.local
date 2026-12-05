using System.Text.Json;

if (args is ["desktop-feed"]) { await FeedPeer.ServeAsync(); return; }

string? line;
string? workspace = null;
string session = Guid.NewGuid().ToString("D");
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
            result = new { protocolVersion = 1, agentCapabilities = new { loadSession = !File.Exists("no-load") } };
            break;
        case "session/new":
            workspace = root.GetProperty("params").GetProperty("cwd").GetString();
            await File.AppendAllTextAsync(Path.Combine(workspace!, "sessions.txt"), $"new {session}\n");
            result = new { sessionId = session };
            break;
        case "session/load":
            (workspace, session) = await LoadSessionAsync(root.GetProperty("params"));
            result = new { };
            break;
        case "session/prompt":
            if (!await FinishPromptAsync(root.GetProperty("params"), workspace!, session)) return;
            result = new { stopReason = "end_turn" };
            break;
        default: throw new InvalidDataException();
    }
    Console.WriteLine(JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result }));
}

static async Task<(string Workspace, string Session)> LoadSessionAsync(JsonElement load)
{
    string workspace = load.GetProperty("cwd").GetString()!;
    string session = load.GetProperty("sessionId").GetString()!;
    await File.AppendAllTextAsync(Path.Combine(workspace!, "sessions.txt"), $"load {session}\n");
    WriteChunk(File.Exists("bad-replay") ? "unrelated" : session, "prior output");
    return (workspace, session);
}

static async Task<bool> FinishPromptAsync(JsonElement parameters, string workspace, string session)
{
    if (parameters.GetProperty("sessionId").GetString() != session) throw new InvalidDataException();
    string? prompt = parameters.GetProperty("prompt")[0].GetProperty("text").GetString();
    await File.AppendAllTextAsync(Path.Combine(workspace, "calls.txt"), "called\n");
    if (prompt == "lose-response") return false;
    await Task.Delay(350);
    WriteChunk(session, "Reviewed " + Path.GetFileName(workspace));
    return true;
}

static void WriteChunk(string sessionId, string text)
{
    var update = new { sessionUpdate = "agent_message_chunk", content = new { type = "text", text } };
    Console.WriteLine(JsonSerializer.Serialize(new { jsonrpc = "2.0", method = "session/update", @params = new { sessionId, update } }));
}
