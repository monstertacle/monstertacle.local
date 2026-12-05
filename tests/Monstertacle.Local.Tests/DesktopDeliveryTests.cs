using System.Text.Json;
using Monstertacle.Multisession.Checkpoints.Delivery;

namespace Monstertacle.Local.Tests;

public sealed class DesktopDeliveryTests
{
    private readonly DesktopIdentity id = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
    private readonly DesktopEvent first = new(1, Guid.NewGuid(), Guid.NewGuid(), "Failed", "Unknown", null);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReopensOneExplicitRouteAndAcceptsOnlySavedEvidence(bool loseResponse)
    {
        using var fixture = new WorkspaceFixture();
        await using var peer = new DesktopPeer(id.Conversation) { Drop = loseResponse, Archived = true };
        await peer.StartAsync();
        string directory = fixture.Workspace.StatePath;
        var peerArgs = JsonSerializer.Deserialize<string[]>(Environment.GetEnvironmentVariable("MONSTERTACLE_ACP_ARGS")!)!;
        var route = new DesktopRoute(id, peer.SocketPath, new(Environment.GetEnvironmentVariable("MONSTERTACLE_ACP_EXECUTABLE")!, [..peerArgs, "desktop-feed"]));
        await using (var lease = await fixture.Workspace.AcquirePrivateDirectoryAsync(CancellationToken.None))
        {
            await lease.PrepareFileAsync("route.json", Monstertacle.Multisession.Contracts.StateFileMode.CreateNew, CancellationToken.None);
            await File.WriteAllTextAsync(Path.Combine(directory, "route.json"), JsonSerializer.Serialize(route, LocalProtocol.Json));
        }
        await WritePage(directory, 0, first);
        await WritePage(directory, 1);
        await VerifyDeliveryAsync(peer, directory, route, loseResponse);
    }

    private async Task VerifyDeliveryAsync(DesktopPeer peer, string directory, DesktopRoute route, bool loseResponse)
    {
        await VerifyPreparationAsync(peer, directory, route);
        peer.Incomplete = true;
        var competing = await Task.WhenAll(Program.Main(["desktop-step", directory]), Program.Main(["desktop-step", directory]));
        Assert.Contains(loseResponse ? 1 : 3, competing);
        Assert.All(competing, code => Assert.Contains(code, new[] { 1, 3 }));
        string bytes = Assert.Single(peer.Sent);
        var packet = JsonSerializer.Deserialize<DesktopPacket>(bytes, LocalProtocol.Json)!;
        Assert.Equal(id, packet.Destination);
        Assert.Equal(first, packet.Event);
        Assert.Matches("^[0-9a-f]{64}$", packet.Attempt);
        peer.Drop = false;
        await File.WriteAllTextAsync(Path.Combine(directory, "feed-0.json"), "{\"ok\":false}");
        Assert.Equal(1, await Program.Main(["desktop-step", directory]));
        await WritePage(directory, 0, first);
        Assert.Equal(3, await Program.Main(["desktop-step", directory]));
        peer.Incomplete = false;
        Assert.Equal(0, await Program.Main(["desktop-step", directory]));
        Assert.Equal(0, await Program.Main(["desktop-step", directory]));
        Assert.Single(peer.Sent);
        Assert.Equal(1, peer.ResumeCount);
        await VerifyStoredReceiptAsync(route, directory, packet, peer);
        await VerifyStaleCheckpointAsync(route, directory, peer);
    }

    private static async Task VerifyPreparationAsync(DesktopPeer peer, string directory, DesktopRoute route)
    {
        Assert.Equal(4, await Program.Main(["desktop-step", directory]));
        Assert.Equal(0, await Program.Main(["desktop-init", directory]));
        File.Copy(route.Options(directory).StatePath, Path.Combine(directory, "before-send.sqlite"));
        Assert.Equal(1, await Program.Main(["desktop-init", directory]));
        Assert.Equal(1, await Program.Main(["desktop-step", directory]));
        Assert.Empty(peer.Sent);
        peer.Archived = false;
        peer.Oversized = true;
        Assert.Equal(3, await Program.Main(["desktop-step", directory]));
        Assert.Empty(peer.Sent);
        peer.Oversized = false;
    }

    private static async Task VerifyStoredReceiptAsync(DesktopRoute route, string directory, DesktopPacket packet, DesktopPeer peer)
    {
        using var checkpoint = await DeliveryCheckpoint.OpenExistingAsync(route.Options(directory), CancellationToken.None);
        var state = await checkpoint.ReadAsync(CancellationToken.None);
        Assert.Equal(1, state.Position);
        var receipt = JsonSerializer.Deserialize<DesktopReceipt>(state.Acknowledgement!, LocalProtocol.Json)!;
        Assert.Equal(new SavedItem(peer.Turn.ToString(), "item-0"), receipt.Evidence);
        Assert.Equal(packet, receipt.Packet);
        checkpoint.Dispose();
        File.Move(route.Options(directory).StatePath, Path.Combine(directory, "backup.sqlite"));
        Assert.Equal(4, await Program.Main(["desktop-init", directory]));
        Assert.Equal(4, await Program.Main(["desktop-step", directory]));
        Assert.False(File.Exists(route.Options(directory).StatePath));
        File.Move(Path.Combine(directory, "backup.sqlite"), route.Options(directory).StatePath);
        Assert.Equal(0, await Program.Main(["desktop-step", directory]));
        Assert.Single(peer.Sent);
    }

    private static async Task VerifyStaleCheckpointAsync(DesktopRoute route, string directory, DesktopPeer peer)
    {
        File.Copy(Path.Combine(directory, "before-send.sqlite"), route.Options(directory).StatePath, true);
        Assert.Equal(3, await Program.Main(["desktop-step", directory]));
        Assert.Single(peer.Sent);
        using var checkpoint = await DeliveryCheckpoint.OpenExistingAsync(route.Options(directory), CancellationToken.None);
        var state = await checkpoint.ReadAsync(CancellationToken.None);
        Assert.Equal(DeliveryPhase.Pending, state.Phase);
        Assert.Equal(0, state.Position);
        Assert.Equal(0, state.Attempts);
        Assert.Null(state.Acknowledgement);
    }

    private Task WritePage(string directory, int after, params DesktopEvent[] events)
    {
        var page = new { ok = true, feed = new { id.Subscription, id.Installation, id.Principal, id.Workspace, id.Conversation, events } };
        return File.WriteAllTextAsync(Path.Combine(directory, $"feed-{after}.json"), JsonSerializer.Serialize(page, LocalProtocol.Json));
    }
}
