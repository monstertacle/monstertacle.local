using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text.Json;

namespace Monstertacle.Local;

internal sealed class CodexSocket : IDisposable
{
    private readonly ClientWebSocket socket = new();
    private readonly byte[] buffer = new byte[8192];
    private int sequence;

    internal async Task<JsonElement> ConnectAsync(string path, CancellationToken token)
    {
        using var transport = new HttpMessageInvoker(new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false,
            UseCookies = false, ConnectCallback = (_, ct) => ConnectUnixAsync(path, ct) });
        await socket.ConnectAsync(new Uri("ws://localhost/"), transport, token);
        var hello = await CallAsync("initialize", new { clientInfo = new { name = "monstertacle_local", version = "1" } }, token);
        await SendAsync(new { method = "initialized" }, token);
        return hello;
    }

    private static async ValueTask<Stream> ConnectUnixAsync(string path, CancellationToken token)
    {
        var connection = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            await connection.ConnectAsync(new UnixDomainSocketEndPoint(path), token);
            return new NetworkStream(connection, ownsSocket: true);
        }
        catch { connection.Dispose(); throw; }
    }

    internal async Task<JsonElement> CallAsync(string method, object parameters, CancellationToken token)
    {
        int id = ++sequence;
        await SendAsync(new { id, method, @params = parameters }, token);
        while (true)
        {
            using var doc = await ReadAsync(token);
            var message = doc.RootElement;
            if (message.TryGetProperty("method", out _))
            {
                // The destination may broadcast unrelated requests. Its enrolled execution client owns approvals.
                continue;
            }
            if (message.GetProperty("id").GetInt32() != id || message.TryGetProperty("error", out _)) throw new InvalidDataException();
            return message.GetProperty("result").Clone();
        }
    }

    private Task SendAsync(object value, CancellationToken token) => socket.SendAsync(
        new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(value)), WebSocketMessageType.Text, true, token);

    private async Task<JsonDocument> ReadAsync(CancellationToken token)
    {
        using var bytes = new MemoryStream();
        ValueWebSocketReceiveResult frame;
        do
        {
            frame = await socket.ReceiveAsync(buffer.AsMemory(), token);
            if (frame.MessageType != WebSocketMessageType.Text || bytes.Length + frame.Count > 1024 * 1024) throw new InvalidDataException();
            bytes.Write(buffer, 0, frame.Count);
        } while (!frame.EndOfMessage);
        return JsonDocument.Parse(bytes.GetBuffer().AsMemory(0, checked((int)bytes.Length)));
    }

    public void Dispose() => socket.Dispose();
}
