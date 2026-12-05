using System.Text;
using System.Text.Json;

namespace Monstertacle.Local;

internal static class Program
{
    internal static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args is ["--help"] or ["-h"]) { Console.WriteLine(CliOptions.Usage); return 0; }
        if (args is ["--version"]) { Console.WriteLine(typeof(Program).Assembly.GetName().Version); return 0; }
        using var stop = new OperatorInterrupt();
        using var registration = System.Runtime.InteropServices.PosixSignalRegistration.Create(
            System.Runtime.InteropServices.PosixSignal.SIGINT, stop.Cancel);
        try
        {
            if (args is ["archive-verify-job", var jobRoot, var jobId, ..] && args.Length <= 4)
                return ArchiveCommand.Job(jobRoot, jobId, args.Length == 4 ? args[3] : null);
            if (args is ["archive-verify", var jobs, var waits, var id, ..] && args.Length <= 5)
                return ArchiveCommand.Run(jobs, waits, id, args.Length == 5 ? args[4] : null);
            if (args is ["desktop-init" or "desktop-step", var directory])
                return await DesktopCommand.RunAsync(args[0], directory, stop.Token);
            if (args is ["native-export", var staging, var digest, var epoch, "--workspace", var path])
                return await NativeExport.RunAsync(staging, digest, CliArguments.Identifier(epoch), Workspace.Open(path), stop.Token);
            return await InvokeAsync(CliOptions.Parse(args), stop.Token);
        }
        catch (OperationCanceledException) when (stop.Token.IsCancellationRequested) { return 130; }
        catch (ArgumentException) { Console.Error.WriteLine(CliOptions.Usage); return 2; }
        catch (Exception e) when (e is not OutOfMemoryException)
        { Console.Error.WriteLine($"Local operation failed ({e.GetType().Name})."); return 1; }
    }

    private static async Task<int> InvokeAsync(CliOptions options, CancellationToken token)
    {
        var workspace = Workspace.Open(options.WorkspacePath);
        var client = new LocalClient(workspace);
        switch (options.Command)
        {
            case "mcp": await McpEndpoint.ServeAsync(client, options.AllowRun, Console.OpenStandardInput(), Console.OpenStandardOutput(), token, options.Selection?.Subscription); return 0;
            case "host": await LocalServer.RunAsync(workspace, token); return 0;
        }
        string? input = options.Input == "-" ? await ReadTaskAsync(Console.OpenStandardInput(), token) : options.Input;
        string operation = options.Command == "watch" ? "status" : options.Command;
        if (operation == "run") Console.Error.WriteLine($"Request {options.Id:D}");
        var reply = await client.CallAsync(new(operation, options.Id, input, options.Confirmation, options.After) { Selection = options.Selection }, token);
        bool wait = options.Command == "watch" || options.Command == "run" && !options.Detach;
        if (wait) reply = await WaitAsync(client, options, reply, token);
        Print(reply, options.Json);
        return reply.Ok && (!wait || reply.State == "Succeeded") ? 0 : 1;
    }

    private static async Task<LocalReply> WaitAsync(LocalClient client, CliOptions options, LocalReply reply, CancellationToken token)
    {
        string? previous = null;
        while (reply.Ok && !reply.Terminal)
        {
            if (!options.Json && previous != reply.State) Console.Error.WriteLine(reply.State);
            previous = reply.State;
            await Task.Delay(250, token);
            reply = await client.CallAsync(new("status", options.Id), token);
        }
        if (options.Command == "run" && reply.State == "Succeeded") return await client.CallAsync(new("result", options.Id), token);
        return reply;
    }

    private static void Print(LocalReply reply, bool json)
    {
        if (json || reply.Feed is not null || reply.Admission is not null) Console.WriteLine(JsonSerializer.Serialize(reply, LocalProtocol.Json));
        else if (!reply.Ok) Console.Error.WriteLine(reply.Error);
        else if (reply.Output is not null) Console.WriteLine(reply.Output);
        else Console.WriteLine($"{reply.Id} {reply.State} {reply.Certainty} {reply.Revision}".Trim());
    }

    internal static async Task<string> ReadTaskAsync(Stream input, CancellationToken token)
    {
        using var bytes = new MemoryStream();
        byte[] buffer = new byte[4096];
        int n;
        while ((n = await input.ReadAsync(buffer, token)) > 0)
        {
            if (bytes.Length + n > LocalProtocol.MaxInputBytes) throw new ArgumentException();
            bytes.Write(buffer, 0, n);
        }
        return new UTF8Encoding(false, true).GetString(bytes.ToArray());
    }
}
