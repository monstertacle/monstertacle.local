using System.Text.Json.Nodes;

namespace Monstertacle.Local.Tests;

public sealed class ArchiveBindingTests
{
    [Theory]
    [InlineData("foreign-link")]
    [InlineData("foreign-id")]
    [InlineData("wrong-resume")]
    [InlineData("duplicate")]
    [InlineData("missing")]
    public async Task ValidReceiptHashAloneCannotAlterParentOrChildCustody(string edit)
    {
        using var sample = new ArchiveSample();
        ArchiveSample.UpdateReceipt(sample.Parent, node =>
        {
            var links = node["deliveries"]!.AsArray();
            switch (edit)
            {
                case "foreign-link": links[0]!["manifestPath"] = "/outside/another-job/manifest.bin"; break;
                case "foreign-id": links[0]!["jobId"] = "another-child"; break;
                case "wrong-resume": node["resumeRevision"] = new string('B', 64); break;
                case "duplicate": links.Add(links[0]!.DeepClone()); break;
                case "missing": links.Clear(); break;
            }
        });
        Assert.Equal(1, await Program.Main(sample.Args));
    }

    [Theory]
    [InlineData("wrong-child")]
    [InlineData("wrong-work")]
    [InlineData("unsafe-run")]
    [InlineData("missing-artifacts")]
    [InlineData("wrong-size")]
    [InlineData("wrong-hash")]
    public async Task SelfConsistentManifestStillRequiresItsJobAndArtifactEvidence(string edit)
    {
        using var sample = new ArchiveSample();
        ArchiveSample.UpdateStandaloneManifest(sample.Child, node =>
        {
            var descriptors = node["artifacts"]!.AsArray();
            switch (edit)
            {
                case "wrong-child": node["jobId"] = "other-child"; break;
                case "wrong-work": node["workKey"] = new string('A', 64); break;
                case "unsafe-run": node["runId"] = "/etc/passwd"; break;
                case "missing-artifacts": descriptors.Clear(); break;
                case "wrong-size": descriptors[0]!["bytes"] = 0; break;
                case "wrong-hash": descriptors[0]!["sha256"] = new string('A', 64); break;
            }
        });
        Assert.Equal(1, await Program.Main(["archive-verify-job", sample.Jobs, "child-1"]));
    }
}
