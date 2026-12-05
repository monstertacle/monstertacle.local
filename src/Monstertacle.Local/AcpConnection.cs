using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Monstertacle.Local;

internal sealed class AcpConnection : IAsyncDisposable
{
    private readonly Process agent;
    private readonly BoundedLines lines;
    private readonly Task drainErrors;
    private int sequence;

    internal AcpConnection(string workspace)
    {
        string? configured = Environment.GetEnvironmentVariable("MONSTERTACLE_ACP_EXECUTABLE");
        if (configured is not null && !Path.IsPathFullyQualified(configured)) throw new InvalidDataException();
        var info = new ProcessStartInfo(configured ?? "opencode") { WorkingDirectory = workspace, UseShellExecute = false,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = new UTF8Encoding(false, true) };
        string? configuredArgs = Environment.GetEnvironmentVariable("MONSTERTACLE_ACP_ARGS");
        string[] args = configuredArgs is null ? ["acp", "--pure"] :
            JsonSerializer.Deserialize<string[]>(configuredArgs) ?? throw new InvalidDataException();
        foreach (string arg in args) info.ArgumentList.Add(arg);
        agent = Process.Start(info) ?? throw new IOException();
        lines = new(agent.StandardOutput);
        drainErrors = agent.StandardError.BaseStream.CopyToAsync(Stream.Null);
    }

    internal async Task<JsonElement> RequestAsync(string method, object parameters, Action<JsonElement>? update, CancellationToken token)
    {
        int id = ++sequence;
        await WriteAsync(new { jsonrpc = "2.0", id, method, @params = parameters }, token);
        while (true)
        {
            using var doc = JsonDocument.Parse(await lines.ReadAsync(token));
            var msg = doc.RootElement;
            if (msg.GetProperty("jsonrpc").GetString() != "2.0") throw new InvalidDataException();
            if (msg.TryGetProperty("method", out var incoming))
            {
                if (msg.TryGetProperty("id", out var peerId))
                {
                    if (incoming.GetString() == "session/request_permission")
                        await WriteAsync(new { jsonrpc = "2.0", id = peerId, result = new { outcome = new { outcome = "cancelled" } } }, token);
                    else
                        await WriteAsync(new { jsonrpc = "2.0", id = peerId, error = new { code = -32601, message = "Unsupported client method" } }, token);
                }
                else if (incoming.GetString() == "session/update" && update is not null) update(msg.GetProperty("params"));
                continue;
            }
            if (msg.GetProperty("id").GetInt32() != id || msg.TryGetProperty("error", out _))
                throw new InvalidDataException();
            return msg.GetProperty("result").Clone();
        }
    }

    private async Task WriteAsync(object message, CancellationToken token)
    {
        await agent.StandardInput.WriteLineAsync(JsonSerializer.Serialize(message).AsMemory(), token);
        await agent.StandardInput.FlushAsync(token);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            agent.StandardInput.Close();
            if (!agent.HasExited) agent.Kill(entireProcessTree: true);
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            await agent.WaitForExitAsync(limit.Token);
            await drainErrors.WaitAsync(limit.Token);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or OperationCanceledException or System.ComponentModel.Win32Exception)
        { /* Closing transport cannot establish the outcome of an external task. */ }
        finally { agent.Dispose(); }
    }
}
