using System.Text.Json;
using System.Text.Json.Nodes;

namespace Monstertacle.Local.Tests;

public sealed class NativeHandoffTests
{
    private static NativeHandoff Enroll() => new(1, Guid.NewGuid(), Guid.NewGuid(), Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar),
        Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar), "fixture-source", Guid.NewGuid(), Guid.NewGuid(), "cli", "loopback", "fixture");

    [Theory]
    [InlineData("Id", "\"different\"")]
    [InlineData("Backend", "\"another\"")]
    [InlineData("Model", "\"different\"")]
    [InlineData("SessionId", "\"00000000-0000-0000-0000-000000000000\"")]
    [InlineData("Workspace", "\"relative\"")]
    [InlineData("Active", "true")]
    [InlineData("ExitCode", "1")]
    [InlineData("EndedUtc", "\"unknown\"")]
    [InlineData("FailureKind", "\"uncertain\"")]
    [InlineData("Error", "\"unavailable\"")]
    [InlineData("RetryAt", "\"2026-01-01T10:00:00Z\"")]
    public void RefusesUnprovenTerminalSource(string field, string json)
    {
        var handoff = Enroll();
        var source = NativeExportTests.Source(handoff);
        source[field] = JsonNode.Parse(json);
        Assert.Throws<InvalidDataException>(() => handoff.VerifySource(JsonSerializer.SerializeToElement(source)));
    }

    [Theory]
    [InlineData("id", "\"00000000-0000-0000-0000-000000000000\"")]
    [InlineData("ephemeral", "true")]
    [InlineData("source", "\"unknown\"")]
    [InlineData("modelProvider", "\"different\"")]
    [InlineData("model", "\"different\"")]
    [InlineData("cwd", "\"relative\"")]
    [InlineData("status", "{\"type\":\"active\"}")]
    [InlineData("status", "{\"type\":\"systemError\"}")]
    public void RefusesDifferentOrActiveSavedThread(string field, string json)
    {
        var handoff = Enroll();
        var thread = NativeExportTests.ThreadInfo(handoff);
        thread[field] = JsonNode.Parse(json);
        Assert.Throws<InvalidDataException>(() => handoff.VerifyThread(JsonSerializer.SerializeToElement(thread)));
    }

    [Theory]
    [InlineData("id", "\"00000000-0000-0000-0000-000000000000\"")]
    [InlineData("status", "\"interrupted\"")]
    [InlineData("itemsView", "\"full\"")]
    [InlineData("completedAt", "null")]
    public void RefusesDifferentOrIncompleteTurn(string field, string json)
    {
        var handoff = Enroll();
        var tip = NativeExportTests.TipInfo(handoff);
        tip[field] = JsonNode.Parse(json);
        Assert.Throws<InvalidDataException>(() => handoff.VerifyTip(JsonSerializer.SerializeToElement(new[] { tip })));
    }

    [Fact]
    public void RequiresExplicitOperatorBindingsAndUnambiguousSourceProperties()
    {
        var handoff = Enroll();
        handoff.CheckEnrollment(handoff.Workspace, handoff.Epoch);
        NativeHandoff[] invalid = [handoff with { Version = 2 }, handoff with { Owner = Guid.Empty },
            handoff with { Epoch = Guid.NewGuid() }, handoff with { Thread = Guid.Empty }, handoff with { Turn = Guid.Empty },
            handoff with { Source = "subAgent" }, handoff with { Run = "" }, handoff with { Provider = "a/b" },
            handoff with { Model = "private text" }, handoff with { Workspace = "." }, handoff with { Profile = "." }, handoff with { Profile = handoff.Workspace }];
        foreach (var other in invalid)
            Assert.Throws<InvalidDataException>(() => other.CheckEnrollment(handoff.Workspace, handoff.Epoch));
        var missingModel = NativeExportTests.Source(handoff);
        missingModel.Remove("Model");
        Assert.Throws<KeyNotFoundException>(() => handoff.VerifySource(JsonSerializer.SerializeToElement(missingModel)));
        var ambiguous = NativeExportTests.Source(handoff);
        ambiguous["sEsSiOnId"] = handoff.Thread;
        Assert.Throws<ArgumentException>(() => handoff.VerifySource(JsonSerializer.SerializeToElement(ambiguous)));
        Assert.Throws<InvalidDataException>(() => handoff.VerifyTip(JsonSerializer.SerializeToElement(Array.Empty<object>())));
    }
}
