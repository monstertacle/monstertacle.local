using Monstertacle.Multisession.Contracts;
using System.Text.Json;

namespace Monstertacle.Local;

/// <summary>The first operator-selected command is retained across process restarts.</summary>
internal sealed record AgentCommand(string Executable, string[] Arguments)
{
    internal static async Task<AgentCommand> ReadOrCreateAsync(IStateDirectoryLease directory, CancellationToken token, bool requireExisting = false)
    {
        const string name = "agent.json";
        string path = Path.Combine(directory.StateDirectory, name);
        if (File.Exists(path))
        {
            await directory.PrepareFileAsync(name, StateFileMode.OpenExisting, token);
            using var stored = File.OpenRead(path);
            return Validate(JsonSerializer.Deserialize<AgentCommand>(stored, LocalProtocol.Json));
        }
        if (requireExisting) throw new InvalidDataException("Existing runtime requires its recorded agent configuration.");
        var supplied = Environment.GetEnvironmentVariable("MONSTERTACLE_ACP_EXECUTABLE") ?? FindOpenCode();
        var raw = Environment.GetEnvironmentVariable("MONSTERTACLE_ACP_ARGS");
        string[] args = raw is null ? ["acp", "--pure"] : JsonSerializer.Deserialize<string[]>(raw) ?? throw new InvalidDataException();
        var command = Validate(new(supplied, args));
        string temporary = name + "." + Guid.NewGuid().ToString("N");
        string temporaryPath = Path.Combine(directory.StateDirectory, temporary);
        await directory.PrepareFileAsync(temporary, StateFileMode.CreateNew, token);
        try
        {
            using (var file = File.OpenWrite(temporaryPath))
            {
                JsonSerializer.Serialize(file, command, LocalProtocol.Json);
                file.Flush(true);
            }
            File.Move(temporaryPath, path);
        }
        finally { File.Delete(temporaryPath); }
        return command;
    }

    private static AgentCommand Validate(AgentCommand? command)
    {
        if (command is null || string.IsNullOrWhiteSpace(command.Executable) || !Path.IsPathFullyQualified(command.Executable)
            || command.Arguments is null || command.Arguments.Any(arg => arg is null))
            throw new InvalidDataException("Agent configuration requires an absolute executable and an argument vector.");
        return command;
    }

    private static string FindOpenCode()
    {
        string name = OperatingSystem.IsWindows() ? "opencode.exe" : "opencode";
        var entries = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator);
        foreach (var folder in entries.Where(Path.IsPathFullyQualified))
        {
            string file = Path.Combine(folder, name);
            if (File.Exists(file)) return file;
        }
        throw new FileNotFoundException("Install OpenCode or configure an ACP executable.");
    }
}
