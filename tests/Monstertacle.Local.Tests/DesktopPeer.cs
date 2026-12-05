using System.Text.Json;

namespace Monstertacle.Local.Tests;

internal sealed class DesktopPeer : IAsyncDisposable
{
    private readonly CodexTestSocket listener;
    internal string SocketPath { get; } = Path.Combine(Path.GetTempPath(), "ms-" + Guid.NewGuid().ToString("N")[..10]);
    internal Guid Turn { get; } = Guid.NewGuid();
    internal List<string> Sent { get; } = [];
    internal bool Drop { get; set; }
    internal int ResumeCount { get; private set; }
    internal bool Oversized { get; set; }
    internal bool Archived { get; set; }
    internal bool Incomplete { get; set; }

    private readonly Guid thread;

    internal DesktopPeer(Guid thread)
    {
        this.thread = thread;
        listener = new(SocketPath, Respond);
    }

    internal Task StartAsync() => listener.StartAsync();

    private object? Respond(string? method, JsonElement args)
    {
        if (method == "initialize") return new { };
        if (method == "thread/list")
        {
            Assert.Equal(thread, args.GetProperty("includedThreadIds")[0].GetGuid());
            Assert.False(args.GetProperty("archived").GetBoolean());
            return new { data = Archived ? [] : new[] { new { id = thread, ephemeral = false } } };
        }
        Assert.Equal(thread, args.GetProperty("threadId").GetGuid());
        if (method == "thread/resume")
        {
            ResumeCount++;
            return new { thread = new { id = thread } };
        }
        if (method == "turn/start")
        {
            Assert.Empty(args.GetProperty("input").EnumerateArray());
            var tool = args.GetProperty("toolOutput");
            Assert.Equal("monstertacle_completion", tool.GetProperty("name").GetString());
            Sent.Add(tool.GetProperty("output").GetString()!);
            return Drop ? null : new { turn = new { id = Turn } };
        }
        Assert.Equal("thread/turns/list", method);
        var outputs = Sent.Select((p, i) => new { type = "functionCallOutput", name = "monstertacle_completion", id = $"item-{i}", output = p });
        int page = int.Parse(args.GetProperty("cursor").GetString() ?? "0", System.Globalization.CultureInfo.InvariantCulture);
        // Distinct preceding pages model a saved conversation with more than 64 turns.
        if (page < 3 || Oversized || Incomplete && Sent.Count > 0)
        {
            var older = Enumerable.Range(0, 32).Select(_ => new { itemsView = "full", items = Array.Empty<object>() });
            return new { nextCursor = (page + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), data = older };
        }
        return new { nextCursor = (string?)null, data = new[] { new { id = Turn, itemsView = "full", items = outputs } } };
    }

    public ValueTask DisposeAsync() => listener.DisposeAsync();
}
