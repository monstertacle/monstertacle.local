using System.Security.Cryptography;
using System.Text;

namespace Monstertacle.Local;

internal sealed record Workspace(string DirectoryPath, string StatePath, string PipeName, Guid TrustScope)
{
    internal static Workspace Open(string path)
    {
        var directory = CanonicalDirectory(path);
        string home = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string storage = Environment.GetEnvironmentVariable("MONSTERTACLE_STATE_HOME") ?? Path.Combine(home, "Monstertacle", "Local");
        if (!Path.IsPathFullyQualified(storage)) throw new ArgumentException("State home must be absolute.");
        // Resolve existing ancestors before checking the boundary, including workspace symlink aliases.
        storage = CanonicalDirectory(storage, requireExists: false);
        var relative = Path.GetRelativePath(directory, storage);
        if (!Path.IsPathFullyQualified(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new ArgumentException("Choose a state directory outside the workspace.");
        string key = OperatingSystem.IsWindows() ? directory.ToUpperInvariant() : directory;
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        var statePath = Path.Combine(storage, Convert.ToHexStringLower(digest));
        byte[] endpoint = SHA256.HashData(Encoding.UTF8.GetBytes(statePath));
        return new(directory, statePath, "mst-local-" + Convert.ToHexStringLower(endpoint)[..40], new Guid(digest.AsSpan(0, 16)));
    }

    private static string CanonicalDirectory(string path, bool requireExists = true)
    {
        var full = Path.GetFullPath(path);
        var current = Path.GetPathRoot(full)!;
        foreach (var component in full[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            var next = new DirectoryInfo(Path.Combine(current, component));
            current = next.LinkTarget is null ? next.FullName : next.ResolveLinkTarget(true)!.FullName;
        }
        if (requireExists && !Directory.Exists(current)) throw new DirectoryNotFoundException();
        return Path.TrimEndingDirectorySeparator(current);
    }

    internal void PreparePrivateDirectory()
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(StatePath);
        else
        {
            const UnixFileMode owner = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
            Directory.CreateDirectory(StatePath, owner);
            if ((File.GetUnixFileMode(StatePath) & ~owner) != 0) throw new UnauthorizedAccessException("State directory is not private.");
        }
    }
}
