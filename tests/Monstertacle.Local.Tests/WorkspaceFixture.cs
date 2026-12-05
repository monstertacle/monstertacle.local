using System.Text.Json;

namespace Monstertacle.Local.Tests;

internal sealed class WorkspaceFixture : IDisposable
{
    internal string Root { get; } = Path.Combine(
        Environment.GetEnvironmentVariable("MONSTERTACLE_TEST_ROOT") ?? Path.GetTempPath(), "mst-tests-" + Guid.NewGuid().ToString("N"));
    internal string DirectoryPath => Path.Combine(Root, "workspace with spaces");
    internal Workspace Workspace => Workspace.Open(DirectoryPath);
    private readonly Dictionary<string,string?> previous = [];

    internal WorkspaceFixture()
    {
        Directory.CreateDirectory(DirectoryPath);
        if (Environment.GetEnvironmentVariable("MONSTERTACLE_TEST_ROOT") is not null)
            File.WriteAllText(Path.Combine(Root, ".testhost-pid"), Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Set("MONSTERTACLE_STATE_HOME", Path.Combine(Root, "state"));
        string dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ??
            (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Select(p => Path.Combine(p, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet")).First(File.Exists);
        string configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        string peer = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../AcpPeer/bin", configuration, "net11.0/AcpPeer.dll"));
        Set("MONSTERTACLE_ACP_EXECUTABLE", dotnet);
        Set("MONSTERTACLE_ACP_ARGS", JsonSerializer.Serialize(new[]{peer}));
    }

    internal void Set(string key, string? value)
    {
        previous.TryAdd(key, Environment.GetEnvironmentVariable(key));
        Environment.SetEnvironmentVariable(key, value);
    }

    public void Dispose()
    {
        foreach (var (key,value) in previous) Environment.SetEnvironmentVariable(key,value);
        Directory.Delete(Root,true);
    }
}
