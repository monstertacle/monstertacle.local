using System.Security.Cryptography;
using System.Text.Json;

namespace Monstertacle.Local.Tests;

public sealed class ArchiveVerificationTests
{
    [Fact]
    public async Task PublicVerifierReadsTheSealedBundleWithAnIndependentDigest()
    {
        using var sample = new ArchiveSample();
        string[] files = Directory.GetFiles(sample.Root, "*", SearchOption.AllDirectories);
        var before = files.ToDictionary(file => file, File.GetLastWriteTimeUtc);
        var previous = Console.Out;
        using var output = new StringWriter();
        try { Console.SetOut(output); Assert.Equal(0, await Program.Main(sample.Args)); }
        finally { Console.SetOut(previous); }
        var report = JsonDocument.Parse(output.ToString()).RootElement;
        var child = Assert.Single(report.GetProperty("children").EnumerateArray());
        Assert.Equal("child-1", child.GetProperty("jobId").GetString());
        Assert.Single(child.GetProperty("artifacts").EnumerateArray());
        Assert.DoesNotContain("synthetic", output.ToString());
        Assert.DoesNotContain("private-name", output.ToString());
        Assert.DoesNotContain("historical/location", output.ToString());
        Assert.Equal(0, await Program.Main([.. sample.Args, sample.ReceiptDigest]));
        Assert.Equal(before, Directory.GetFiles(sample.Root, "*", SearchOption.AllDirectories)
            .ToDictionary(file => file, File.GetLastWriteTimeUtc));
    }
    [Fact]
    public async Task SingleAcceptedChildCanBeVerifiedWithoutAWaitOrRemoteGrant()
    {
        using var sample = new ArchiveSample();
        Directory.Delete(sample.Waits, true);
        string digest = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(sample.Child, "manifest.bin"))));
        string[] read = ["archive-verify-job", sample.Jobs, "child-1"];
        Assert.Equal(0, await Program.Main(read));
        Assert.Equal(0, await Program.Main([.. read, digest]));
        Assert.Equal(1, await Program.Main([.. read, new string('B', 64)]));
        ArchiveSample.Edit(sample.Child, "job.json", node => node["phase"] = "dispatched");
        Assert.Equal(1, await Program.Main(read));
        Assert.False(Directory.Exists(sample.Waits));
    }

    [Theory]
    [InlineData("artifact")]
    [InlineData("size")]
    [InlineData("manifest")]
    [InlineData("delivery")]
    [InlineData("identity")]
    [InlineData("repetitions")]
    [InlineData("owner")]
    [InlineData("requests")]
    [InlineData("path")]
    [InlineData("phase")]
    [InlineData("receipt")]
    [InlineData("anchor")]
    [InlineData("missing")]
    [InlineData("directory")]
    [InlineData("too-large")]
    public async Task CorruptOrUnboundEvidenceYieldsNoReceipt(string fault)
    {
        using var sample = new ArchiveSample();
        string[] args = sample.Args;
        switch (fault)
        {
            case "anchor": args = [.. args, new string('B', 64)]; break;
            case "path": args[^1] = "../child-1"; break;
            case "artifact": File.WriteAllText(Path.Combine(sample.Child, "artifact-0.bin"), "mismatch"); break;
            case "missing": File.Delete(Path.Combine(sample.Child, "artifact-0.bin")); break;
            case "too-large": File.WriteAllBytes(Path.Combine(sample.Child, "manifest.bin"), new byte[65537]); break;
            default: DamageRecord(sample, fault); break;
        }
        var previous = Console.Out;
        using var captured = new StringWriter();
        try { Console.SetOut(captured); Assert.Equal(1, await Program.Main(args)); }
        finally { Console.SetOut(previous); }
        Assert.Empty(captured.ToString());
    }

    private static void DamageRecord(ArchiveSample sample, string fault)
    {
        switch (fault)
        {
            case "directory":
                string blob = Path.Combine(sample.Child, "artifact-0.bin");
                File.Delete(blob);
                Directory.CreateDirectory(blob);
                break;
            case "manifest": ArchiveSample.Edit(sample.Child, "manifest.bin", node => node["jobId"] = "elsewhere"); break;
            case "owner": ArchiveSample.Edit(sample.Child, "job.json", node => node["parentConfigDigest"] = new string('D', 64)); break;
            case "identity": ArchiveSample.Edit(sample.Child, "job.json", node => node["request"]!["id"] = "elsewhere"); break;
            case "requests": ArchiveSample.Edit(sample.Parent, "wait.json", node => node["jobRequestDigests"]!["child-1"] = new string('C', 64)); break;
            case "phase": ArchiveSample.Edit(sample.Parent, "wait.json", node => node["phase"] = "waiting"); break;
            case "repetitions": File.WriteAllText(Path.Combine(sample.Parent, "wait.json"), """{"schema":1,"schema":1}"""); break;
            case "delivery": ArchiveSample.Edit(sample.Child, "delivery.json", node => node["manifest"]!["runId"] = "unrelated"); break;
            case "size": ArchiveSample.Edit(sample.Child, "delivery.json", node => node["manifest"]!["artifacts"]![0]!["bytes"] = 0); break;
            case "receipt": ArchiveSample.Edit(sample.Parent, "receipt.json", node => node["waitId"] = "unrelated"); break;
        }
    }

    [Fact]
    public async Task ArchiveReadsRefuseLinuxLinksAndSpecialFiles()
    {
        if (!OperatingSystem.IsLinux()) return;
        using var sample = new ArchiveSample();
        string blob = Path.Combine(sample.Child, "artifact-0.bin"), source = blob + ".saved";
        File.Move(blob, source);
        File.CreateSymbolicLink(blob, source);
        Assert.Equal(1, await Program.Main(sample.Args));
        File.Delete(blob);
        using var create = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("mkfifo") { ArgumentList = { blob } })!;
        await create.WaitForExitAsync();
        Assert.Equal(0, create.ExitCode);
        Assert.Equal(1, await Program.Main(sample.Args).WaitAsync(TimeSpan.FromSeconds(4)));
        string linked = Path.Combine(sample.Root, "alias");
        Directory.CreateSymbolicLink(linked, sample.Jobs);
        Assert.Equal(1, await Program.Main(["archive-verify", linked, sample.Waits, "wait-1"]));
    }

}
