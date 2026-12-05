using System.Net.WebSockets;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Monstertacle.Local.Tests;

internal sealed class CodexTestSocket(string path, Func<string?, JsonElement, object?> respond) : IAsyncDisposable
{
    private readonly WebApplication application = Build(path);

    private static WebApplication Build(string path)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.ListenUnixSocket(path));
        return builder.Build();
    }

    internal async Task StartAsync()
    {
        application.UseWebSockets();
        application.Run(context => HandleAsync(context, respond));
        await application.StartAsync();
    }

    private static async Task HandleAsync(HttpContext context, Func<string?, JsonElement, object?> respond)
    {
        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        byte[] buffer = new byte[16384];
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                var frame = await socket.ReceiveAsync(buffer.AsMemory(), context.RequestAborted);
                if (frame.MessageType != WebSocketMessageType.Text) return;
                using var doc = JsonDocument.Parse(buffer.AsMemory(0, frame.Count));
                var request = doc.RootElement;
                if (!request.TryGetProperty("id", out var id)) continue;
                var result = respond(request.GetProperty("method").GetString(), request.GetProperty("params"));
                if (result is null) { socket.Abort(); return; }
                var response = JsonSerializer.SerializeToUtf8Bytes(new { id, result });
                await socket.SendAsync(response.AsMemory(), WebSocketMessageType.Text, true, context.RequestAborted);
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or IOException) { }
    }

    public async ValueTask DisposeAsync()
    {
        await application.DisposeAsync();
        File.Delete(path);
    }
}
