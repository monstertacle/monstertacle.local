using System.Diagnostics;
using System.IO.Pipes;
using System.Reflection;

namespace Monstertacle.Local;

internal sealed class LocalClient(Workspace workspace)
{
    internal async Task<LocalReply> CallAsync(LocalRequest request, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(25));
        var timer = Stopwatch.StartNew();
        bool started = false;
        while (true)
        {
            await using var pipe = OpenPipe();
            try { await pipe.ConnectAsync(160, deadline.Token); }
            catch (TimeoutException)
            {
                if (!started)
                {
                    if (request.Operation == "host-stop" && !await workspace.HostOwnsStateAsync()) return new(true, State: "Stopped");
                    if (request.Operation is not ("run" or "enroll" or "drain" or "host-stop") && !Directory.Exists(workspace.StatePath))
                        return LocalReply.Fail("not_found");
                    if (request.Operation != "host-stop") StartDetached();
                    started = true;
                }
                if (timer.Elapsed > TimeSpan.FromSeconds(12)) return LocalReply.Fail("host_unavailable");
                await Task.Delay(60, deadline.Token);
                continue;
            }
            // Once connected, any lost response is uncertain. Only a caller retaining the request ID may retry.
            var reply = await ExchangeAsync(pipe, request, deadline.Token);
            if (request.Operation == "host-stop")
                while (await workspace.HostOwnsStateAsync()) await Task.Delay(40, deadline.Token);
            return reply;
        }
    }

    internal async Task<AdmissionStatus?> ReadRunningAdmissionAsync(CancellationToken token)
    {
        await using var pipe = OpenPipe();
        try { await pipe.ConnectAsync(160, token); }
        catch (TimeoutException) { return null; }
        return (await ExchangeAsync(pipe, new("admission"), token)).Admission;
    }

    private NamedPipeClientStream OpenPipe() => new(".", workspace.PipeName, PipeDirection.InOut,
        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    private static async Task<LocalReply> ExchangeAsync(Stream pipe, LocalRequest request, CancellationToken token)
    {
        await LocalProtocol.WriteAsync(pipe, request, token);
        return await LocalProtocol.ReadAsync<LocalReply>(pipe, token);
    }

    private void StartDetached()
    {
        bool embedded = Assembly.GetEntryAssembly() != Assembly.GetExecutingAssembly();
        string self = embedded ? "dotnet" : Environment.ProcessPath ?? throw new InvalidOperationException();
        var info = new ProcessStartInfo(self)
        {
            UseShellExecute = false,
            StartDetached = true,
            InheritedHandles = []
        };
        if (Path.GetFileNameWithoutExtension(self).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            info.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        info.ArgumentList.Add("host");
        info.ArgumentList.Add("--workspace");
        info.ArgumentList.Add(workspace.DirectoryPath);
        using var child = Process.Start(info) ?? throw new InvalidOperationException();
    }
}
