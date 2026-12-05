using System.IO.Pipes;
using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local;

internal static class LocalServer
{
    internal static async Task RunAsync(Workspace workspace, CancellationToken token)
    {
        workspace.PreparePrivateDirectory();
        using var owner = new FileStream(Path.Combine(workspace.StatePath, "host.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        await using var runtime = await LocalRuntime.OpenAsync(workspace, token);
        while (!token.IsCancellationRequested)
        {
            await using var client = new NamedPipeServerStream(workspace.PipeName, PipeDirection.InOut, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await client.WaitForConnectionAsync(token);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            bool stop = false;
            try
            {
                var call = await LocalProtocol.ReadAsync<LocalRequest>(client, timeout.Token);
                LocalReply reply;
                try
                {
                    stop = call.Operation == "host-stop";
                    reply = stop ? new(true, State: "Stopping") : await runtime.ExecuteAsync(call, timeout.Token);
                }
                catch (SessionOperationException e) { reply = LocalReply.Fail(e.Failure.Code.ToString()); }
                await LocalProtocol.WriteAsync(client, reply, timeout.Token);
            }
            catch (Exception e) when (e is IOException or OperationCanceledException or System.Text.Json.JsonException or InvalidDataException)
            { /* A disconnected or invalid caller owns only this connection. */ }
            if (stop) break;
        }
    }
}
