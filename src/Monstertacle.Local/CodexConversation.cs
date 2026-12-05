using System.Text.Json;

namespace Monstertacle.Local;

internal sealed record SavedItem(string Turn, string Item);

internal sealed class CodexConversation(CodexSocket socket, Guid threadId)
{
    private const string ToolName = "monstertacle_completion";

    internal async Task CheckAvailableAsync(CancellationToken token)
    {
        var listing = await socket.CallAsync("thread/list", new { includedThreadIds = new[] { threadId }, archived = false, limit = 1,
            sourceKinds = new[] { "appServer", "cli", "vscode" } }, token);
        var threads = listing.GetProperty("data");
        if (threads.GetArrayLength() != 1 || threads[0].GetProperty("id").GetGuid() != threadId || threads[0].GetProperty("ephemeral").GetBoolean())
            throw new InvalidDataException("The enrolled saved conversation is unavailable.");
    }

    internal async Task ResumeAsync(CancellationToken token)
    {
        var resumed = await socket.CallAsync("thread/resume", new { threadId, excludeTurns = true }, token);
        if (resumed.GetProperty("thread").GetProperty("id").GetGuid() != threadId) throw new InvalidDataException();
    }

    internal async Task<string> SendAsync(string payload, CancellationToken token)
    {
        var response = await socket.CallAsync("turn/start", new { threadId, input = Array.Empty<object>(), toolOutput = new { name = ToolName, output = payload } }, token);
        return response.GetProperty("turn").GetProperty("id").GetGuid().ToString();
    }

    internal async Task<SavedHistory> InspectAsync(string payload, DesktopPacket packet, bool beforeSend, CancellationToken token)
    {
        var snapshot = new SavedHistory(payload, packet);
        string? cursor = null;
        // Reserve an extra page for the destination turn when checking capacity before a send.
        int pages = beforeSend ? 15 : 16;
        for (int page = 0; page < pages; page++)
        {
            var history = await socket.CallAsync("thread/turns/list", new { threadId, cursor, limit = 32, itemsView = "full" }, token);
            if (!snapshot.Observe(history.GetProperty("data"))) return snapshot;
            cursor = history.GetProperty("nextCursor").GetString();
            if (cursor is null) { snapshot.Complete = true; break; }
        }
        return snapshot;
    }
}
