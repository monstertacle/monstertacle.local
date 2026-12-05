using System.Text.Json;

namespace Monstertacle.Local;

internal sealed record ArchivedBlob(int Index, long Bytes, string Sha256);
internal sealed record ArchivedChild(string JobId, string RunId, string ManifestSha256, List<ArchivedBlob> Artifacts);
internal sealed record ArchivedOwner(string Lane, string Work, string ConfigDigest);

internal sealed record ArchivedBinding(ArchivedOwner Parent, string RequestDigest)
{
    internal void Verify(JsonElement job, JsonElement request)
    {
        ArchiveProof.Match(Parent.Lane, request.Text("parentLane"));
        ArchiveProof.Match(Parent.Work, request.Text("parentWorkId"));
        ArchiveProof.Digest(Parent.ConfigDigest, job.Text("parentConfigDigest"));
        ArchiveProof.Digest(RequestDigest, job.Text("requestDigest"));
    }
}

internal static class ArchivedChildVerifier
{
    internal static ArchivedChild Verify(string root, JsonElement link, JsonElement bindings, ArchivedOwner owner)
    {
        string id = link.Text("jobId");
        var location = link.Text("manifestPath").Replace('\\', '/').Split('/');
        if (location is not [.., var folder, "manifest.bin"] || folder != id || location.Contains("..")) throw new InvalidDataException();
        return Read(root, id, link.Text("resultDigest"), new(owner, bindings.Text(id)));
    }

    internal static ArchivedChild Read(string root, string id, string? expected, ArchivedBinding? binding = null)
    {
        var files = new ArchiveFiles(root, id);
        var job = files.Record("job.json");
        var request = ArchiveProof.Accepted(job, "accepted");
        ArchiveProof.Match(id, request.Text("id"));
        if (binding is not null) binding.Verify(job, request);
        var task = request.GetProperty("childHandover");
        ArchiveProof.Digest(job.Text("childRevision"), ArchiveProof.RecordHash(task));
        byte[] bytes = files.Read("manifest.bin", 65536);
        string digest = ArchiveProof.Hash(bytes);
        if (expected is not null) ArchiveProof.Digest(expected, digest);
        ArchiveProof.Digest(job.Text("acceptedDigest"), digest);
        var delivered = files.Record("delivery.json", 65536);
        ArchiveProof.Digest(delivered.Text("digest"), digest);
        var manifest = ArchiveProof.Json(bytes);
        if (!JsonElement.DeepEquals(manifest, delivered.GetProperty("manifest"))) throw new InvalidDataException();
        ArchiveProof.Match(id, manifest.Text("jobId"));
        string key = ArchiveProof.Hash(JsonSerializer.SerializeToUtf8Bytes(new[] { task.Text("workId"), task.Text("stepId") }));
        ArchiveProof.Digest(manifest.Text("workKey"), key);
        string runId = manifest.Text("runId");
        if (!ArchiveFiles.IsIdentifier(runId)) throw new InvalidDataException();
        return new(id, runId, digest, Blobs(files, manifest.GetProperty("artifacts")));
    }

    private static List<ArchivedBlob> Blobs(ArchiveFiles files, JsonElement artifacts)
    {
        if (artifacts.GetArrayLength() is < 1 or > 8) throw new InvalidDataException();
        var result = new List<ArchivedBlob>();
        int total = 0;
        foreach (var descriptor in artifacts.EnumerateArray())
        {
            int index = result.Count;
            byte[] content = files.Read($"artifact-{index}.bin", 8388608);
            total += content.Length;
            if (total > 16777216 || content.Length != descriptor.GetProperty("bytes").GetInt64()) throw new InvalidDataException();
            string sha = ArchiveProof.Hash(content);
            ArchiveProof.Digest(descriptor.Text("sha256"), sha);
            result.Add(new(index, content.Length, sha));
        }
        return result;
    }
}
