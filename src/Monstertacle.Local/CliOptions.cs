namespace Monstertacle.Local;

internal sealed record CliOptions(string Command, string WorkspacePath, Guid Id, string? Input, bool Json, bool Detach, bool AllowRun)
{
    internal const string Usage = """
        monstertacle run [--workspace DIR] [--id UUID] [--detach] [--json] TASK
        monstertacle status|watch|result|cancel UUID [--workspace DIR] [--json]
        monstertacle mcp --stdio --workspace DIR [--allow-run]
        monstertacle host|host-stop [--workspace DIR]
        Use '-' as TASK to read private task text from stdin. Save the UUID before a retry.
        """;

    internal static CliOptions Parse(string[] args)
    {
        string command = args[0];
        string? workspace = null;
        Guid id = Guid.Empty;
        var positional = new List<string>();
        var flags = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 1; i < args.Length; i++)
        {
            string item = args[i];
            if (item == "--") { positional.AddRange(args[(i + 1)..]); break; }
            if (!item.StartsWith("--", StringComparison.Ordinal)) { positional.Add(item); continue; }
            if (!flags.Add(item)) throw new ArgumentException();
            switch (item)
            {
                case "--workspace" when ++i < args.Length: workspace = args[i]; break;
                case "--id" when ++i < args.Length && Guid.TryParse(args[i], out id) && id != Guid.Empty: break;
                case "--stdio" or "--detach" or "--allow-run" or "--json": break;
                default: throw new ArgumentException();
            }
        }
        bool detach = flags.Contains("--detach"), allowRun = flags.Contains("--allow-run");
        if ((detach || flags.Contains("--id")) && command != "run" || (allowRun || flags.Contains("--stdio")) && command != "mcp")
            throw new ArgumentException();
        if (command == "mcp" && (workspace is null || !flags.Contains("--stdio"))) throw new ArgumentException();
        string? input = null;
        switch (command)
        {
            case "run" when positional.Count == 1:
                input = positional[0]; if (id == Guid.Empty) id = Guid.NewGuid(); break;
            case "status" or "result" or "watch" or "cancel" when positional.Count == 1 &&
                Guid.TryParse(positional[0], out id) && id != Guid.Empty: break;
            case "mcp" or "host" or "host-stop" when positional.Count == 0: break;
            default: throw new ArgumentException();
        }
        return new(command, workspace ?? Directory.GetCurrentDirectory(), id, input, flags.Contains("--json"), detach, allowRun);
    }
}
