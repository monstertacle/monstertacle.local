using System.Text;

namespace Monstertacle.Local.Tests;

public sealed class ProtocolFramingTests
{
    [Fact]
    public async Task RpcFramesRemainIndividuallyReadableAndRejectIncompletePayload()
    {
        using var buffer = new MemoryStream();
        var id = Guid.NewGuid();
        await LocalProtocol.WriteAsync(buffer, new LocalRequest("status", id), CancellationToken.None);
        await LocalProtocol.WriteAsync(buffer, new LocalRequest("result", id), CancellationToken.None);
        buffer.Position = 0;
        var first = await LocalProtocol.ReadAsync<LocalRequest>(buffer, CancellationToken.None);
        Assert.Equal(new LocalRequest("status", id), first);
        buffer.SetLength(buffer.Length - 1);
        await Assert.ThrowsAsync<EndOfStreamException>(() => LocalProtocol.ReadAsync<LocalRequest>(buffer, CancellationToken.None));
    }

    [Fact]
    public async Task LineDecoderPreservesFollowingFramesAndEnforcesItsLimit()
    {
        string record = new('r', 1024 * 1024);
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(record + "\nsmall\n" + record + "x\n"));
        using var reader = new StreamReader(input);
        var lines = new BoundedLines(reader);
        Assert.Equal(record, await lines.ReadAsync(default));
        Assert.Equal("small", await lines.ReadAsync(default));
        await Assert.ThrowsAsync<InvalidDataException>(() => lines.ReadAsync(default));
    }
}
