namespace Monstertacle.Local;

internal sealed class CliArguments
{
    private static readonly HashSet<string> ValueOptions = ["--workspace", "--id", "--revision", "--decision", "--reason", "--evidence", "--subscription", "--after"];
    private static readonly HashSet<string> Switches = ["--stdio", "--allow-run", "--json", "--detach"];
    private readonly Dictionary<string, string?> options = new(StringComparer.Ordinal);
    internal List<string> Positionals { get; } = [];

    internal static CliArguments Read(string[] args)
    {
        var parsed = new CliArguments();
        for (int i = 1; i < args.Length; i++)
        {
            string item = args[i];
            if (item == "--") { parsed.Positionals.AddRange(args[(i + 1)..]); break; }
            if (!item.StartsWith("--", StringComparison.Ordinal)) { parsed.Positionals.Add(item); continue; }
            string? value = null;
            if (ValueOptions.Contains(item))
            {
                if (++i == args.Length) throw new ArgumentException();
                value = args[i];
            }
            else if (!Switches.Contains(item)) throw new ArgumentException();
            if (!parsed.options.TryAdd(item, value)) throw new ArgumentException();
        }
        return parsed;
    }

    internal string? Get(string flag) => options.GetValueOrDefault(flag);
    internal bool Has(string flag) => options.ContainsKey(flag);
    internal void Require(int positionals, params string[] allowed)
    {
        if (Positionals.Count != positionals || options.Keys.Except(allowed).Except(["--workspace", "--json"]).Any())
            throw new ArgumentException();
    }

    internal static Guid Identifier(string? text) => Guid.TryParse(text, out var guid) && guid != Guid.Empty ? guid : throw new ArgumentException();

    internal EndConfirmation Confirmation()
    {
        string? reason = Get("--reason"), evidence = Get("--evidence");
        if (!long.TryParse(Get("--revision"), out long revision) || revision <= 0 ||
            string.IsNullOrWhiteSpace(reason) || string.IsNullOrWhiteSpace(evidence)) throw new ArgumentException();
        return new(Identifier(Get("--decision")), revision, reason, evidence);
    }
}
