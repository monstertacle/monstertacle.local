using System.Text;
using System.Text.Json;

namespace Monstertacle.Local;

internal static class Program
{
    internal static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args is ["--help"] or ["-h"]) { Console.WriteLine(CliOptions.Usage); return 0; }
        if (args is ["--version"]) { Console.WriteLine(typeof(Program).Assembly.GetName().Version); return 0; }
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
        try
        {
            var options = CliOptions.Parse(args);
            var workspace = Workspace.Open(options.WorkspacePath);
            var client = new LocalClient(workspace);
            if (options.Command == "mcp") { await McpEndpoint.ServeAsync(client, options.AllowRun, stop.Token); return 0; }
            if (options.Command == "host") { await LocalServer.RunAsync(workspace, stop.Token); return 0; }
            string? task = options.Input == "-" ? await ReadTaskAsync(stop.Token) : options.Input;
            string verb = options.Command == "watch" ? "status" : options.Command;
            if (verb == "run") Console.Error.WriteLine($"Request {options.Id:D}");
            var reply = await client.CallAsync(new(verb, options.Id, task), stop.Token);
            if (reply.Ok && (options.Command == "watch" || options.Command == "run" && !options.Detach))
            {
                string? previous = null;
                while (reply.Ok && !reply.Terminal)
                {
                    if (!options.Json && previous != reply.State) Console.Error.WriteLine(reply.State);
                    previous = reply.State;
                    await Task.Delay(250, stop.Token);
                    reply = await client.CallAsync(new("status", options.Id), stop.Token);
                }
                if (options.Command == "run" && reply.State == "Succeeded")
                    reply = await client.CallAsync(new("result", options.Id), stop.Token);
            }
            if (options.Json) Console.WriteLine(JsonSerializer.Serialize(reply, LocalProtocol.Json));
            else if (!reply.Ok) Console.Error.WriteLine(reply.Error);
            else if (reply.Output is not null) Console.WriteLine(reply.Output);
            else Console.WriteLine($"{reply.Id} {reply.State} {reply.Certainty}".Trim());
            bool waited = options.Command == "watch" || options.Command == "run" && !options.Detach;
            return reply.Ok && (!waited || reply.State == "Succeeded") ? 0 : 1;
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { return 130; }
        catch (ArgumentException) { Console.Error.WriteLine(CliOptions.Usage); return 2; }
        catch (Exception e) when (e is not OutOfMemoryException)
        { Console.Error.WriteLine($"Local operation failed ({e.GetType().Name})."); return 1; }
    }

    private static async Task<string> ReadTaskAsync(CancellationToken token)
    {
        using var bytes = new MemoryStream();
        var input = Console.OpenStandardInput();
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
