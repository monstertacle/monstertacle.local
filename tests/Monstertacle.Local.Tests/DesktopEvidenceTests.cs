using System.Text.Json;

namespace Monstertacle.Local.Tests;

public sealed class DesktopEvidenceTests
{
    private const string Payload = "{\"attempt\":\"only-this-attempt\"}";
    private static readonly Guid Turn = Guid.NewGuid();
    private static object Output(string text, string item = "item", string? scope = null) =>
        new { type = "functionCallOutput", name = "monstertacle_completion", @namespace = scope, id = item, output = text };
    private static JsonElement History(params object[] items) => JsonSerializer.SerializeToElement(
        new { nextCursor = (string?)null, data = new[] { new { id = Turn, itemsView = "full", items } } });

    private static SavedItem? Match(JsonElement history, string bytes)
    {
        var scan = new SavedHistory(bytes, bytes == Payload ? "only-this-attempt" : "another-attempt");
        return scan.Observe(history.GetProperty("data")) ? scan.Item : null;
    }

    [Fact]
    public void IdentifiesTheExactItemAmongDifferentOutputsInOneTurn()
    {
        var user = new { type = "userMessage", text = Payload };
        var eventA = Output(Payload, "a");
        var eventB = Output("other", "b");
        var history = History(user, Output(Payload, scope: "another"), eventB, eventA);
        Assert.Equal(new SavedItem(Turn.ToString(), "a"), Match(history, Payload));
        Assert.Equal(new SavedItem(Turn.ToString(), "b"), Match(history, "other"));
        Assert.Null(Match(History(user, eventB), Payload));
        Assert.Null(Match(History(eventA, eventA), Payload));
        Assert.Null(Match(History(eventA, Output("{\"attempt\":\"only-this-attempt\",\"extra\":1}")), Payload));
        Assert.Null(Match(History(Output(Payload, " ")), Payload));
        var summary = JsonSerializer.SerializeToElement(new { nextCursor = (string?)null, data = new[] { new { itemsView = "summary" } } });
        Assert.Null(Match(summary, Payload));
    }

    [Theory]
    [InlineData("Queued", "NotStarted", null)]
    [InlineData("Failed", "InProgress", null)]
    [InlineData("Succeeded", "Unknown", null)]
    [InlineData("Succeeded", "ConfirmedEnded", "wrong-digest")]
    [InlineData("Interrupted", "Unknown", "wrong-digest")]
    public void RefusesInvalidTerminalSemantics(string state, string certainty, string? digest)
    {
        var invalid = new DesktopEvent(1, Guid.NewGuid(), Guid.NewGuid(), state, certainty, digest);
        Assert.Throws<InvalidDataException>(() => invalid.Validate(0));
    }

    [Fact]
    public void RequiresEveryScopeFieldNextPositionAndBothIdentities()
    {
        Guid key = Guid.NewGuid();
        var identity = new DesktopIdentity(key, key, key, key, key);
        var item = new DesktopEvent(9, key, key, "Succeeded", "ConfirmedEnded", new string('a', 64));
        var feed = new { identity.Subscription, identity.Installation, identity.Principal, identity.Workspace, identity.Conversation, events = new[] { item } };
        var body = JsonSerializer.SerializeToElement(new { ok = true, feed }, LocalProtocol.Json);
        Assert.Equal(item, DesktopFeed.First(body, identity, 8));
        Assert.Throws<UnauthorizedAccessException>(() => DesktopFeed.First(body, identity with { Principal = Guid.NewGuid() }, 8));
        Assert.Throws<InvalidDataException>(() => DesktopFeed.First(body, identity, 7));
        Assert.Throws<InvalidDataException>(() => (item with { RequestId = Guid.Empty }).Validate(8));
        Assert.Throws<InvalidDataException>(() => (item with { EventId = Guid.Empty }).Validate(8));
        Assert.Throws<InvalidDataException>(() => (item with { Sha256 = new string('A', 64) }).Validate(8));
    }
}
