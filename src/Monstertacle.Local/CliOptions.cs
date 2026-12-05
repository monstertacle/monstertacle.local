namespace Monstertacle.Local;

internal sealed record CliOptions(string Command, string WorkspacePath, Guid Id, string? Input, bool Json, bool Detach, bool AllowRun, EndConfirmation? Confirmation, Guid? After = null)
{
    internal const string Usage = """
        monstertacle run [--workspace DIR] [--id UUID] [--after PREVIOUS_UUID] [--detach] [--json] TASK
        monstertacle status|watch|result|cancel UUID [--workspace DIR] [--json]
        monstertacle recovery UUID [--workspace DIR] [--json]
        monstertacle confirm-ended UUID --revision N --decision UUID --reason TEXT --evidence REF [--workspace DIR]
        monstertacle mcp --stdio --workspace DIR [--allow-run]
        monstertacle host|host-stop [--workspace DIR]
        Use '-' as TASK to read private task text from stdin. Save the UUID before a retry.
        """;

    internal static CliOptions Parse(string[] args)
    {
        string command = args[0];
        var fields = CliArguments.Read(args);
        Guid id = Guid.Empty;
        string? task = null;
        EndConfirmation? confirmation = null;
        switch (command)
        {
            case "run":
                fields.Require(1, "--id", "--detach", "--after");
                id = fields.Has("--id") ? CliArguments.Identifier(fields.Get("--id")) : Guid.NewGuid();
                task = fields.Positionals[0];
                break;
            case "mcp":
                fields.Require(0, "--stdio", "--allow-run");
                if (!fields.Has("--stdio") || !fields.Has("--workspace")) throw new ArgumentException();
                break;
            case "confirm-ended":
                fields.Require(1, "--decision", "--revision", "--evidence", "--reason");
                id = CliArguments.Identifier(fields.Positionals[0]);
                confirmation = fields.Confirmation();
                break;
            case "host" or "host-stop": fields.Require(0); break;
            case "watch" or "status" or "result" or "cancel" or "recovery":
                fields.Require(1);
                id = CliArguments.Identifier(fields.Positionals[0]);
                break;
            default: throw new ArgumentException();
        }
        return new(command, fields.Get("--workspace") ?? Directory.GetCurrentDirectory(), id, task, fields.Has("--json"),
            fields.Has("--detach"), fields.Has("--allow-run"), confirmation,
            fields.Has("--after") ? CliArguments.Identifier(fields.Get("--after")) : null);
    }
}
