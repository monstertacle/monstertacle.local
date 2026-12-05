using System.IO.Pipes;
using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local;

internal static class LocalServer
{
    internal static async Task RunAsync(Workspace workspace, CancellationToken token)
    {
        await using var privateDirectory = await workspace.AcquirePrivateDirectoryAsync(token);
        await using var runtime = await LocalRuntime.OpenAsync(workspace, privateDirectory, token);
        using var admission = new SemaphoreSlim(1);
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(token);
        var clients = new List<Task>();
        NamedPipeServerStream listener = Listen(workspace);
        try
        {
            while (!stopping.IsCancellationRequested)
            {
                await listener.WaitForConnectionAsync(stopping.Token);
                var accepted = listener;
                listener = Listen(workspace);
                clients.RemoveAll(t => t.IsCompletedSuccessfully);
                clients.Add(ServeClientAsync(accepted, runtime, admission, stopping));
                if (clients.Count >= 24) await (await Task.WhenAny(clients));
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested) { }
        finally { listener.Dispose(); await Task.WhenAll(clients); }
    }

    private static NamedPipeServerStream Listen(Workspace workspace) => new(workspace.PipeName, PipeDirection.InOut,
        NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    private static async Task ServeClientAsync(NamedPipeServerStream connection, LocalRuntime runtime, SemaphoreSlim admission,
        CancellationTokenSource stopping)
    {
        await using var client = connection;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stopping.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var call = await LocalProtocol.ReadAsync<LocalRequest>(client, timeout.Token);
            await admission.WaitAsync(timeout.Token);
            try
            {
                LocalReply reply;
                bool stop = call.Operation == "host-stop";
                try { reply = stop ? new(true, State: "Stopping") : await runtime.ExecuteAsync(call, timeout.Token); }
                catch (SessionOperationException e) { reply = LocalReply.Fail(e.Failure.Code.ToString()); }
                await LocalProtocol.WriteAsync(client, reply, timeout.Token);
                if (stop) await stopping.CancelAsync();
            }
            finally { admission.Release(); }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or System.Text.Json.JsonException or InvalidDataException)
        { /* Closing an invalid or disconnected client leaves the listener available. */ }
    }
}
