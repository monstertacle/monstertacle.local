namespace Monstertacle.Local;

internal sealed record CliOptions(string Command, string WorkspacePath, Guid Id, string? Input, bool Json, bool Detach, bool AllowRun, EndConfirmation? Confirmation, Guid? After = null)
{
    internal SubscriptionAccess? Selection { get; init; }

    internal const string Usage = """
        monstertacle run [--workspace DIR] [--id UUID] [--after PREVIOUS_UUID | --subscription UUID] [--detach] [--json] TASK
        monstertacle status|watch|result|cancel UUID [--workspace DIR] [--json]
        monstertacle recovery UUID [--workspace DIR] [--json]
        monstertacle confirm-ended UUID --revision N --decision UUID --reason TEXT --evidence REF [--workspace DIR]
        monstertacle mcp --stdio --workspace DIR [--allow-run] [--subscription UUID]
        monstertacle enroll SUBSCRIPTION INSTALLATION PRINCIPAL CONVERSATION [--workspace DIR] [--json]
        monstertacle events SUBSCRIPTION [--after CURSOR] [--workspace DIR] [--json]
        monstertacle revoke SUBSCRIPTION [--workspace DIR] [--json]
        monstertacle drain|admission [--workspace DIR] [--json]
        monstertacle resume-admission DRAIN_EPOCH [--workspace DIR] [--json]
        monstertacle desktop-init|desktop-step PRIVATE_ROUTE_DIRECTORY
        monstertacle archive-verify-job JOBS_DIR JOB_ID [EXPECTED_MANIFEST_SHA256]
        monstertacle archive-verify JOBS_DIR WAITS_DIR WAIT_ID [EXPECTED_RECEIPT_SHA256]
        monstertacle native-export PRIVATE_DIRECTORY SOURCE_SHA256 DRAIN_EPOCH --workspace DIR
        monstertacle host|host-stop [--workspace DIR]
        Use '-' as TASK to read private task text from stdin. Save the UUID before a retry.
        """;

    internal static CliOptions Parse(string[] args)
    {
        string command = args[0];
        var fields = CliArguments.Read(args);
        var selection = CompletionArguments.Read(command, fields);
        Guid id = Guid.Empty;
        string? task = null;
        Guid? after = null;
        EndConfirmation? confirmation = null;
        switch (command)
        {
            case "run":
                fields.Require(1, "--id", "--detach", "--after", "--subscription");
                id = fields.Has("--id") ? CliArguments.Identifier(fields.Get("--id")) : Guid.NewGuid();
                task = fields.Positionals[0];
                after = fields.Get("--after") is { } parent ? CliArguments.Identifier(parent) : null;
                break;
            case "mcp":
                fields.Require(0, "--stdio", "--allow-run", "--subscription");
                if (!fields.Has("--stdio") || !fields.Has("--workspace")) throw new ArgumentException();
                break;
            case "enroll" or "events" or "revoke": id = selection!.Subscription; break;
            case "confirm-ended":
                fields.Require(1, "--decision", "--revision", "--evidence", "--reason");
                id = CliArguments.Identifier(fields.Positionals[0]);
                confirmation = fields.Confirmation();
                break;
            case "host" or "host-stop" or "drain" or "admission": fields.Require(0); break;
            case "watch" or "status" or "result" or "cancel" or "recovery" or "resume-admission":
                fields.Require(1);
                id = CliArguments.Identifier(fields.Positionals[0]);
                break;
            default: throw new ArgumentException();
        }
        return new(command, fields.Get("--workspace") ?? Directory.GetCurrentDirectory(), id, task, fields.Has("--json"),
            fields.Has("--detach"), fields.Has("--allow-run"), confirmation, after) { Selection = selection };
    }
}
