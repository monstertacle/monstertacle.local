using System.Text.Json;

namespace Monstertacle.Local;

internal static class ArchiveCommand
{
    internal static int Job(string jobs, string id, string? expected)
    {
        var child = ArchivedChildVerifier.Read(jobs, id, expected);
        Console.WriteLine(JsonSerializer.Serialize(child, LocalProtocol.Json));
        return 0;
    }

    internal static int Run(string jobs, string waits, string id, string? expected)
    {
        var files = new ArchiveFiles(waits, id);
        var wait = files.Record("wait.json");
        var request = ArchiveProof.Accepted(wait, "resumed");
        ArchiveProof.Match(id, request.Text("id"));
        byte[] bytes = files.Read("receipt.json", 131072);
        string receiptSha256 = ArchiveProof.Hash(bytes);
        ArchiveProof.Digest(wait.Text("receiptDigest"), receiptSha256);
        if (expected is not null) ArchiveProof.Digest(expected, receiptSha256);
        var receipt = ArchiveProof.Json(bytes);
        ArchiveProof.Match(id, receipt.Text("waitId"));
        ArchiveProof.Digest(wait.Text("requestDigest"), receipt.Text("requestDigest"));
        ArchiveProof.Digest(receipt.Text("resumeRevision"), ArchiveProof.RecordHash(request.GetProperty("resumeHandover")));
        var children = VerifyLinks(jobs, request, wait, receipt.GetProperty("deliveries"));
        Console.WriteLine(JsonSerializer.Serialize(new { waitId = id, receiptSha256, children }, LocalProtocol.Json));
        return 0;
    }

    private static List<ArchivedChild> VerifyLinks(string jobs, JsonElement request, JsonElement wait, JsonElement links)
    {
        var ids = request.GetProperty("jobIds");
        int count = ids.GetArrayLength();
        var bindings = wait.GetProperty("jobRequestDigests");
        if (count is < 1 or > 16 || links.GetArrayLength() != count || bindings.EnumerateObject().Count() != count)
            throw new InvalidDataException();
        var remaining = ids.EnumerateArray().Select(i => i.GetString()).ToHashSet(StringComparer.Ordinal);
        var owner = new ArchivedOwner(request.Text("parentLane"), request.GetProperty("waitHandover").Text("workId"), wait.Text("parentConfigDigest"));
        var children = new List<ArchivedChild>();
        foreach (var link in links.EnumerateArray())
        {
            if (!remaining.Remove(link.Text("jobId"))) throw new InvalidDataException();
            children.Add(ArchivedChildVerifier.Verify(jobs, link, bindings, owner));
        }
        return children;
    }
}
