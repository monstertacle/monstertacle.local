using Monstertacle.Multisession.Contracts;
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
        if (!IsOutside(directory, storage))
            throw new ArgumentException("Choose a state directory outside the workspace.");
        string key = OperatingSystem.IsWindows() ? directory.ToUpperInvariant() : directory;
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        var statePath = Path.Combine(storage, Convert.ToHexStringLower(digest));
        string endpointKey = OperatingSystem.IsWindows() ? statePath.ToUpperInvariant() : statePath;
        byte[] endpoint = SHA256.HashData(Encoding.UTF8.GetBytes(endpointKey));
        return new(directory, statePath, "mst-local-" + Convert.ToHexStringLower(endpoint)[..40], new Guid(digest.AsSpan(0, 16)));
    }

    internal static bool IsOutside(string directory, string path)
    {
        var relative = Path.GetRelativePath(directory, path);
        return Path.IsPathFullyQualified(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    internal static string CanonicalDirectory(string path, bool requireExists = true)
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

    internal async ValueTask<NativeLease> AcquirePrivateDirectoryAsync(CancellationToken token)
    {
        string storage = Path.GetDirectoryName(StatePath)!;
        Directory.CreateDirectory(Path.GetDirectoryName(storage)!);
        // Share a root across workspaces. Hold its lease only while verifying or creating the child.
        for (int attempt = 0; ; attempt++)
        {
            bool exists = Directory.Exists(storage);
            try
            {
                await using var root = exists ? NativeLease.OpenExisting(storage) : NativeLease.CreateNew(storage);
                return Directory.Exists(StatePath) ? NativeLease.OpenExisting(StatePath) : NativeLease.CreateNew(StatePath);
            }
            catch (SessionOperationException e) when (attempt < 8 &&
                (e.Failure.Code == ErrorCode.StoreAlreadyOwned || !exists && Directory.Exists(storage)))
            {
                await Task.Delay(25, token);
            }
        }
    }

    internal async ValueTask<bool> HostOwnsStateAsync()
    {
        if (!Directory.Exists(StatePath)) return false;
        try { await using var probe = NativeLease.OpenExisting(StatePath); return false; }
        catch (SessionOperationException e) when (e.Failure.Code == ErrorCode.StoreAlreadyOwned) { return true; }
    }
}
