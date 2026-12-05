using System.Text.Json;

namespace Monstertacle.Local;

internal static class NativeExport
{
    private static readonly JsonSerializerOptions EnrollmentJson = new(LocalProtocol.Json) { PropertyNameCaseInsensitive = false };

    internal static async Task<int> RunAsync(string directory, string digest, Guid epoch, Workspace workspace, CancellationToken token)
    {
        if (digest.Length != 64 || !digest.All(char.IsAsciiHexDigit) || epoch == Guid.Empty) throw new ArgumentException();
        if (!Workspace.IsOutside(workspace.DirectoryPath, Workspace.CanonicalDirectory(directory))) throw new InvalidDataException();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        var ct = deadline.Token;
        await using var lease = NativeLease.OpenExisting(directory);
        using var enrollment = await NativeHandoff.ReadAsync(lease, "handoff.json", null, ct);
        var handoff = enrollment.RootElement.Deserialize<NativeHandoff>(EnrollmentJson) ?? throw new InvalidDataException();
        handoff.CheckEnrollment(workspace.DirectoryPath, epoch);
        using var source = await NativeHandoff.ReadAsync(lease, "source-run.json", digest, ct);
        string? recordedModel = handoff.VerifySource(source.RootElement);
        var client = new LocalClient(workspace);
        await VerifyDrainAsync(client, handoff, workspace, ct);
        using var codex = new CodexSocket();
        var hello = await codex.ConnectAsync(Path.Combine(directory, "codex.sock"), ct);
        if (!NativeHandoff.SameDirectory(handoff.Profile, hello.GetProperty("codexHome").GetString()!)) throw new InvalidDataException();
        var parameters = new { threadId = handoff.Thread, includeTurns = false };
        var snapshot = await codex.CallAsync("thread/read", parameters, ct);
        handoff.VerifyThread(snapshot.GetProperty("thread"));
        var turns = await codex.CallAsync("thread/turns/list", new { threadId = handoff.Thread, limit = 1, sortDirection = "desc", itemsView = "notLoaded" }, ct);
        handoff.VerifyTip(turns.GetProperty("data"));
        await VerifyDrainAsync(client, handoff, workspace, ct);
        Console.WriteLine(JsonSerializer.Serialize(new { kind = "historicalNativeRecord", workspace = workspace.TrustScope,
            handoff.Owner, handoff.Epoch, sourceRun = handoff.Run, sourceSha256 = digest.ToLowerInvariant(),
            sourceModelStatus = recordedModel is null ? "unspecified" : "recorded", sourceModel = recordedModel,
            observedThreadModel = handoff.Model, observedThreadProvider = handoff.Provider, thread = handoff.Thread,
            observedCompletedTurn = handoff.Turn }, LocalProtocol.Json));
        return 0;
    }

    private static async Task VerifyDrainAsync(LocalClient client, NativeHandoff handoff, Workspace workspace, CancellationToken token)
    {
        var admission = await client.ReadRunningAdmissionAsync(token);
        if (admission is not { WritersDrained: true } || admission.Owner != handoff.Owner ||
            admission.Epoch != handoff.Epoch || admission.Workspace != workspace.TrustScope)
            throw new InvalidDataException("The enrolled owner must be drained at the specified generation.");
    }
}
