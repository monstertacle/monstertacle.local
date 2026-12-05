using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Monstertacle.Local.Tests;

internal sealed class ArchiveSample : IDisposable
{
    internal string Root { get; } = Path.Combine(Path.GetTempPath(), "archive-" + Guid.NewGuid().ToString("N"));
    internal string Jobs => Path.Combine(Root, "jobs");
    internal string Waits => Path.Combine(Root, "waits");
    internal string Child => Path.Combine(Jobs, "child-1");
    internal string Parent => Path.Combine(Waits, "wait-1");
    internal string[] Args => ["archive-verify", Jobs, Waits, "wait-1"];
    internal string ReceiptDigest { get; }

    internal ArchiveSample()
    {
        Directory.CreateDirectory(Child);
        Directory.CreateDirectory(Parent);
        const string parentConfig = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
        var handover = new { @continue = true, workId = "work", stepId = "step", next = "synthetic input" };
        var jobRequest = new { id = "child-1", parentLane = "author", parentWorkId = "work", childHandover = handover };
        var jobDigest = Digest(Bytes(jobRequest));
        var request = new { id = "wait-1", parentLane = "author", waitHandover = handover, resumeHandover = handover, jobIds = new[] { "child-1" } };
        byte[] content = Encoding.UTF8.GetBytes("synthetic archived artifact");
        var artifact = new { path = "private-name", sha256 = Digest(content), bytes = content.Length };
        var key = Digest(JsonSerializer.SerializeToUtf8Bytes(new[] { "work", "step" }));
        var manifest = new { jobId = "child-1", workKey = key, runId = "native-1", artifacts = new[] { artifact } };
        var resultDigest = Digest(Bytes(manifest));
        var receipt = new
        {
            waitId = "wait-1",
            requestDigest = Digest(Bytes(request)),
            resumeRevision = Digest(Bytes(handover)),
            deliveries = new[] { new { jobId = "child-1", resultDigest, manifestPath = "/historical/location/child-1/manifest.bin" } }
        };
        ReceiptDigest = Digest(Bytes(receipt));
        Write(Child, "job.json", new
        {
            schema = 1,
            request = jobRequest,
            requestDigest = jobDigest,
            parentConfigDigest = parentConfig,
            childRevision = Digest(Bytes(handover)),
            phase = "accepted",
            acceptedDigest = resultDigest
        });
        Write(Child, "delivery.json", new { digest = resultDigest, manifest });
        File.WriteAllBytes(Path.Combine(Child, "manifest.bin"), Bytes(manifest));
        File.WriteAllBytes(Path.Combine(Child, "artifact-0.bin"), content);
        Write(Parent, "wait.json", new
        {
            schema = 1,
            request,
            requestDigest = Digest(Bytes(request)),
            parentConfigDigest = parentConfig,
            jobRequestDigests = new Dictionary<string, string> { ["child-1"] = jobDigest },
            phase = "resumed",
            receiptDigest = ReceiptDigest
        });
        Write(Parent, "receipt.json", receipt);
    }

    internal static void UpdateReceipt(string parent, Action<JsonNode> change)
    {
        Edit(parent, "receipt.json", change);
        var hash = Digest(File.ReadAllBytes(Path.Combine(parent, "receipt.json")));
        Edit(parent, "wait.json", node => node["receiptDigest"] = hash);
    }

    internal static void UpdateStandaloneManifest(string child, Action<JsonNode> change)
    {
        Edit(child, "manifest.bin", change);
        var bytes = File.ReadAllBytes(Path.Combine(child, "manifest.bin"));
        var hash = Digest(bytes);
        Edit(child, "job.json", node => node["acceptedDigest"] = hash);
        Edit(child, "delivery.json", node => { node["digest"] = hash; node["manifest"] = JsonNode.Parse(bytes); });
    }

    internal static void Edit(string directory, string file, Action<JsonNode> change)
    {
        string path = Path.Combine(directory, file);
        var node = JsonNode.Parse(File.ReadAllBytes(path))!;
        change(node);
        File.WriteAllBytes(path, Bytes(node));
    }

    private static void Write(string directory, string file, object item) => File.WriteAllBytes(Path.Combine(directory, file), Bytes(item));
    private static byte[] Bytes(object item) => JsonSerializer.SerializeToUtf8Bytes(item, new JsonSerializerOptions { WriteIndented = true });
    private static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    public void Dispose() => Directory.Delete(Root, true);
}
