using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local.Tests;

public sealed class NativeExportTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExportsOnlyMetadataFromExactOwnerGenerationAndReadOnlyPeer(bool unspecified)
    {
        using var fixture = new WorkspaceFixture();
        var client = new LocalClient(fixture.Workspace);
        string directory = Path.Combine(Path.GetTempPath(), "mh-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var drain = (await client.CallAsync(new("drain"), default)).Admission!;
            var handoff = new NativeHandoff(1, drain.Owner, drain.Epoch!.Value, fixture.Workspace.DirectoryPath, directory,
                "source-run", Guid.NewGuid(), Guid.NewGuid(), "exec", "fixture", "fixture");
            string digest = await StageAsync(directory, handoff, unspecified);
            var methods = new List<string?>();
            var thread = ThreadInfo(handoff);
            var tip = TipInfo(handoff);
            string profile = directory;
            object? Read(string? method, JsonElement args)
            {
                methods.Add(method);
                if (method == "initialize") return new { codexHome = profile };
                Assert.Equal(handoff.Thread, args.GetProperty("threadId").GetGuid());
                if (method == "thread/read")
                {
                    Assert.False(args.GetProperty("includeTurns").GetBoolean());
                    return new { thread };
                }
                Assert.Equal("thread/turns/list", method);
                Assert.Equal(1, args.GetProperty("limit").GetInt32());
                Assert.Equal("desc", args.GetProperty("sortDirection").GetString());
                Assert.Equal("notLoaded", args.GetProperty("itemsView").GetString());
                return new { data = new[] { tip } };
            }
            await using var peer = new CodexTestSocket(Path.Combine(directory, "codex.sock"), Read);
            await peer.StartAsync();
            string[] cli = ["native-export", directory, digest, handoff.Epoch.ToString(), "--workspace", handoff.Workspace];
            await VerifyExportAsync(cli, unspecified);
            Assert.Equal(new[] { "initialize", "thread/read", "thread/turns/list" }, methods);
            await VerifyRestartAsync(fixture.Workspace, client, cli);
            profile = fixture.DirectoryPath;
            Assert.Equal(1, await Program.Main(cli));
            cli[2] = new string('0', 64);
            Assert.Equal(1, await Program.Main(cli));
            cli[2] = digest;
            await client.CallAsync(new("resume-admission", handoff.Epoch), default);
            await client.CallAsync(new("drain"), default);
            Assert.Equal(1, await Program.Main(cli));
            Assert.Equal(7, methods.Count);
            Assert.False(File.Exists(Path.Combine(fixture.DirectoryPath, "calls.txt")));
        }
        finally
        {
            await client.CallAsync(new("host-stop"), default);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static async Task VerifyExportAsync(string[] cli, bool unspecified)
    {
        var stdout = Console.Out;
        using var output = new StringWriter();
        try { Console.SetOut(output); Assert.Equal(0, await Program.Main(cli)); }
        finally { Console.SetOut(stdout); }
        using var report = JsonDocument.Parse(output.ToString());
        var root = report.RootElement;
        Assert.Equal(unspecified ? "unspecified" : "recorded", root.GetProperty("sourceModelStatus").GetString());
        Assert.Equal(!unspecified, root.TryGetProperty("sourceModel", out _));
        Assert.Equal("fixture", root.GetProperty("observedThreadModel").GetString());
        Assert.Equal("fixture", root.GetProperty("observedThreadProvider").GetString());
    }

    private static async Task VerifyRestartAsync(Workspace workspace, LocalClient client, string[] cli)
    {
        await client.CallAsync(new("host-stop"), default);
        Assert.Equal(1, await Program.Main(cli));
        Assert.False(await workspace.HostOwnsStateAsync());
        await client.CallAsync(new("admission"), default);
        Assert.Equal(0, await Program.Main(cli));
    }

    internal static JsonObject Source(NativeHandoff record) => new()
    {
        ["Id"] = record.Run, ["Backend"] = "codex", ["Model"] = record.Model, ["SessionId"] = record.Thread,
        ["Workspace"] = record.Workspace, ["Active"] = false, ["ExitCode"] = 0, ["EndedUtc"] = DateTimeOffset.UtcNow
    };

    internal static JsonObject ThreadInfo(NativeHandoff record) => new()
    {
        ["id"] = record.Thread, ["ephemeral"] = false, ["source"] = record.Source, ["modelProvider"] = record.Provider,
        ["model"] = record.Model, ["cwd"] = record.Workspace, ["status"] = new JsonObject { ["type"] = "notLoaded" }
    };

    internal static JsonObject TipInfo(NativeHandoff record) => new()
    {
        ["id"] = record.Turn, ["status"] = "completed", ["itemsView"] = "notLoaded", ["completedAt"] = 12L
    };

    private static async Task<string> StageAsync(string directory, NativeHandoff handoff, bool unspecified)
    {
        await using var lease = NativeLease.CreateNew(directory);
        await lease.PrepareFileAsync("handoff.json", StateFileMode.CreateNew, default);
        await lease.PrepareFileAsync("source-run.json", StateFileMode.CreateNew, default);
        await File.WriteAllTextAsync(Path.Combine(directory, "handoff.json"), JsonSerializer.Serialize(handoff, LocalProtocol.Json));
        var record = Source(handoff);
        if (unspecified) record["Model"] = null;
        byte[] source = JsonSerializer.SerializeToUtf8Bytes(record);
        await File.WriteAllBytesAsync(Path.Combine(directory, "source-run.json"), source);
        return Convert.ToHexString(SHA256.HashData(source));
    }
}
