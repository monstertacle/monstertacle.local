using System.Security.Cryptography;
using System.Text.Json;
using Monstertacle.Multisession.Contracts;

namespace Monstertacle.Local;

internal sealed record NativeHandoff(int Version, Guid Owner, Guid Epoch, string Workspace, string Profile,
    string Run, Guid Thread, Guid Turn, string Source, string Provider, string Model)
{
    internal static async Task<JsonDocument> ReadAsync(IStateDirectoryLease directory, string name, string? digest, CancellationToken token)
    {
        await directory.PrepareFileAsync(name, StateFileMode.OpenExisting, token);
        using var file = File.OpenRead(Path.Combine(directory.StateDirectory, name));
        if (file.Length is < 2 or > 65536) throw new InvalidDataException();
        var bytes = new byte[(int)file.Length];
        await file.ReadExactlyAsync(bytes, token);
        if (file.ReadByte() != -1) throw new InvalidDataException();
        if (digest is not null && !string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), digest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Source digest mismatch.");
        return JsonDocument.Parse(bytes, new JsonDocumentOptions { AllowDuplicateProperties = false });
    }

    internal void CheckEnrollment(string workspace, Guid epoch)
    {
        if (Version != 1 || Owner == Guid.Empty || Epoch != epoch || Thread == Guid.Empty || Turn == Guid.Empty ||
            Source is not ("cli" or "exec" or "vscode" or "appServer") || !Bounded(Run) || !Bounded(Provider) || !Bounded(Model) ||
            !SameDirectory(workspace, Workspace) || !SameDirectory(Profile, Profile) ||
            !Monstertacle.Local.Workspace.IsOutside(workspace, Profile))
            throw new InvalidDataException("Invalid handoff enrollment.");
    }

    private static bool Bounded(string value) => value is { Length: > 0 and <= 128 } &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':');

    internal static bool SameDirectory(string expected, string actual) =>
        Path.IsPathFullyQualified(actual) && string.Equals(expected, Monstertacle.Local.Workspace.CanonicalDirectory(actual),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    internal string? VerifySource(JsonElement document)
    {
        // Source writers may use Pascal or camel case. Ambiguous case aliases never select a field.
        var record = document.EnumerateObject().ToDictionary(p => p.Name, p => p.Value, StringComparer.OrdinalIgnoreCase);
        string? recordedModel = record["model"].GetString();
        if (record["id"].GetString() != Run || record["backend"].GetString() != "codex" ||
            recordedModel is not null && recordedModel != Model || record["sessionId"].GetGuid() != Thread ||
            !SameDirectory(Workspace, record["workspace"].GetString()!) || record["active"].GetBoolean() ||
            record["exitCode"].GetInt32() != 0 || !record["endedUtc"].TryGetDateTimeOffset(out _) ||
            new[] { "error", "failureKind", "retryAt" }.Any(k => record.TryGetValue(k, out var v) && v.ValueKind != JsonValueKind.Null))
            throw new InvalidDataException("A matching, successfully ended source run is required.");
        return recordedModel;
    }

    internal void VerifyThread(JsonElement thread)
    {
        if (thread.GetProperty("id").GetGuid() != Thread || thread.GetProperty("ephemeral").GetBoolean() ||
            thread.GetProperty("source").GetString() != Source || thread.GetProperty("modelProvider").GetString() != Provider ||
            thread.GetProperty("model").GetString() != Model || !SameDirectory(Workspace, thread.GetProperty("cwd").GetString()!) ||
            thread.GetProperty("status").GetProperty("type").GetString() is not ("idle" or "notLoaded"))
            throw new InvalidDataException("The enrolled saved history is unavailable.");
    }

    internal void VerifyTip(JsonElement turns)
    {
        if (turns.GetArrayLength() != 1 || turns[0].GetProperty("id").GetGuid() != Turn ||
            turns[0].GetProperty("status").GetString() != "completed" ||
            turns[0].GetProperty("itemsView").GetString() != "notLoaded" ||
            turns[0].GetProperty("completedAt").ValueKind != JsonValueKind.Number)
            throw new InvalidDataException("The enrolled completed turn is unavailable.");
    }
}
