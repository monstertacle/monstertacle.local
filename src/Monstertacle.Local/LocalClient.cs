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
            await using var pipe = new NamedPipeClientStream(".", workspace.PipeName, PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try { await pipe.ConnectAsync(160, deadline.Token); }
            catch (TimeoutException)
            {
                if (!started)
                {
                    if (request.Operation == "host-stop" && !await workspace.HostOwnsStateAsync()) return new(true, State: "Stopped");
                    if (request.Operation is not ("run" or "host-stop") && !Directory.Exists(workspace.StatePath))
                        return LocalReply.Fail("not_found");
                    if (request.Operation != "host-stop") StartDetached();
                    started = true;
                }
                if (timer.Elapsed > TimeSpan.FromSeconds(12)) return LocalReply.Fail("host_unavailable");
                await Task.Delay(60, deadline.Token);
                continue;
            }
            // Once connected, any lost response is uncertain. Only a caller retaining the request ID may retry.
            await LocalProtocol.WriteAsync(pipe, request, deadline.Token);
            var reply = await LocalProtocol.ReadAsync<LocalReply>(pipe, deadline.Token);
            if (request.Operation == "host-stop")
                while (await workspace.HostOwnsStateAsync()) await Task.Delay(40, deadline.Token);
            return reply;
        }
    }

    private void StartDetached()
    {
        bool embedded = Assembly.GetEntryAssembly() != Assembly.GetExecutingAssembly();
        string self = embedded ? "dotnet" : Environment.ProcessPath ?? throw new InvalidOperationException();
        var info = new ProcessStartInfo { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        if (OperatingSystem.IsLinux())
        {
            info.FileName = "/usr/bin/setsid";
            info.ArgumentList.Add(self);
        }
        else if (OperatingSystem.IsWindows()) info.FileName = self;
        else throw new PlatformNotSupportedException();
        if (Path.GetFileNameWithoutExtension(self).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            info.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        info.ArgumentList.Add("host");
        info.ArgumentList.Add("--workspace");
        info.ArgumentList.Add(workspace.DirectoryPath);
        using var child = Process.Start(info) ?? throw new InvalidOperationException();
        child.StandardInput.Close();
    }
}
