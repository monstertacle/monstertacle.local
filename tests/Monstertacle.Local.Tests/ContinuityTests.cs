namespace Monstertacle.Local.Tests;

public sealed class ContinuityTests
{
    [Fact]
    public async Task RestartLoadsOriginalSessionAndCompetingSuccessorsAdmitOneTurn()
    {
        using var scope = new WorkspaceFixture();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var token = timeout.Token;
        var client = new LocalClient(scope.Workspace);
        Guid first = Guid.NewGuid(), second = Guid.NewGuid(), third = Guid.NewGuid();
        try
        {
            Assert.Equal(0, await Program.Main(["run", "--workspace", scope.DirectoryPath, "--id", first.ToString(), "first"]));
            await client.CallAsync(new("host-stop"), token);
            Assert.Equal(0, await Program.Main(["run", "--workspace", scope.DirectoryPath, "--after", first.ToString(), "--id", second.ToString(), "second"]));
            var submit = new SubmitTool(client);
            var results = await Task.WhenAll(submit.Run(third, "third", token, second), submit.Run(Guid.NewGuid(), "competing", token, second));
            Assert.Single(results, item => item.Ok);
            Assert.Single(results, item => item.Error == "predecessor_unavailable");
            Guid winner = results.Single(item => item.Ok).Id!.Value;
            Assert.Equal(0, await Program.Main(["watch", winner.ToString(), "--workspace", scope.DirectoryPath]));
            Assert.Equal("Reviewed workspace with spaces", (await client.CallAsync(new("result", second), token)).Output);
            Assert.True((await submit.Run(second, "second", token, first)).Ok);
            Assert.Equal("request_conflict", (await submit.Run(second, "changed", token, first)).Error);
            Assert.Equal("request_conflict", (await submit.Run(second, "second", token, second)).Error);
            Assert.Equal("request_conflict", (await submit.Run(second, "second", token)).Error);
            Assert.Equal("predecessor_not_found", (await submit.Run(Guid.NewGuid(), "missing", token, Guid.NewGuid())).Error);
            var sessions = await File.ReadAllLinesAsync(Path.Combine(scope.DirectoryPath, "sessions.txt"), token);
            string native = Assert.Single(sessions, line => line.StartsWith("new ", StringComparison.Ordinal))[4..];
            Assert.Equal(new[] { $"new {native}", $"load {native}", $"load {native}" }, sessions);
            Assert.Equal(3, (await File.ReadAllLinesAsync(Path.Combine(scope.DirectoryPath, "calls.txt"), token)).Length);
        }
        finally { await client.CallAsync(new("host-stop"), token); }
    }

    [Theory]
    [InlineData("no-load", "keep-going", "NotStarted", 1, 1)]
    [InlineData("bad-replay", "keep-going", "NotStarted", 2, 1)]
    [InlineData("ordinary", "lose-response", "Unknown", 2, 2)]
    public async Task FailedContinuationCannotOpenAReplacementOrAcceptAnotherTurn(
        string mode, string input, string certainty, int connections, int prompts)
    {
        using var scope = new WorkspaceFixture();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = timeout.Token;
        Guid first = Guid.NewGuid(), second = Guid.NewGuid();
        var client = new LocalClient(scope.Workspace);
        try
        {
            Assert.Equal(0, await Program.Main(["run", "--id", first.ToString(), "--workspace", scope.DirectoryPath, "first"]));
            await File.WriteAllTextAsync(Path.Combine(scope.DirectoryPath, mode), "", token);
            Assert.Equal(1, await Program.Main(["run", "--id", second.ToString(), "--after", first.ToString(), "--workspace", scope.DirectoryPath, input]));
            Assert.Equal(certainty, (await client.CallAsync(new("status", second), token)).Certainty);
            Assert.Equal("result_unavailable", (await client.CallAsync(new("result", second), token)).Error);
            Assert.Equal("predecessor_unavailable", (await client.CallAsync(new("run", Guid.NewGuid(), "next", After: second), token)).Error);
            Assert.Equal(connections, (await File.ReadAllLinesAsync(Path.Combine(scope.DirectoryPath, "sessions.txt"), token)).Length);
            Assert.Equal(prompts, (await File.ReadAllLinesAsync(Path.Combine(scope.DirectoryPath, "calls.txt"), token)).Length);
        }
        finally { await client.CallAsync(new("host-stop"), token); }
    }
}
