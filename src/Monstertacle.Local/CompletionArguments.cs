namespace Monstertacle.Local;

internal static class CompletionArguments
{
    internal static SubscriptionAccess? Read(string command, CliArguments args)
    {
        if (command == "enroll")
        {
            args.Require(4);
            var ids = args.Positionals.Select(CliArguments.Identifier).ToArray();
            return new(ids[0], Enrollment: new(ids[1], ids[2], ids[3]));
        }
        if (command is "events" or "revoke")
        {
            if (command == "events") args.Require(1, "--after");
            else args.Require(1);
            long after = 0;
            if (args.Has("--after") && (!long.TryParse(args.Get("--after"), out after) || after < 0)) throw new ArgumentException();
            return new(CliArguments.Identifier(args.Positionals[0]), After: after);
        }
        return args.Has("--subscription") ? new(CliArguments.Identifier(args.Get("--subscription"))) : null;
    }
}
