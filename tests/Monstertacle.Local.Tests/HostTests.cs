using System.Security.Cryptography;
using System.Text;

namespace Monstertacle.Local.Tests;

public sealed class HostTests
{
    [Fact]
    public async Task MultipleClientsObserveOneJobAndRestart()
    {
        using var scope = new WorkspaceFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var token = deadline.Token;
        var workspace = scope.Workspace;
        var server = LocalServer.RunAsync(workspace,token);
        var client = new LocalClient(workspace);
        Guid id = Guid.NewGuid();
        var run = new LocalRequest("run",id,"review workspace");
        try
        {
            var concurrent = await Task.WhenAll(Enumerable.Range(0,12).Select(_ => client.CallAsync(run,token)));
            Assert.All(concurrent,r=>{ Assert.True(r.Ok,r.Error); Assert.Equal(id,r.Id); });
            var conflict = await client.CallAsync(run with { Input="different" },token);
            Assert.Equal("request_conflict",conflict.Error);
            Assert.Equal(0,await Program.Main(["watch",id.ToString(),"--workspace",scope.DirectoryPath]));
            await CheckResultAsync(scope, client, id, token);
            Assert.Equal(0,await Program.Main(["run","review workspace","--id",id.ToString(),"--workspace",scope.DirectoryPath]));
            Assert.Equal(0,await Program.Main(["result",id.ToString(),"--json","--workspace",scope.DirectoryPath]));
        }
        finally { await client.CallAsync(new("host-stop"),token); await server; }
        Assert.False(await workspace.HostOwnsStateAsync());
        scope.Set("MONSTERTACLE_ACP_EXECUTABLE",Path.Combine(scope.Root,"missing"));
        server = LocalServer.RunAsync(workspace,token);
        try { Assert.Equal("Succeeded",(await client.CallAsync(new("status",id),token)).State); }
        finally { await client.CallAsync(new("host-stop"),token); await server; }
    }

    private static async Task CheckResultAsync(WorkspaceFixture scope, LocalClient client, Guid id, CancellationToken token)
    {
        var result = await new ReadTools(client).Result(id,token);
        Assert.Equal("Reviewed workspace with spaces",result.Output);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(result.Output!))),result.Sha256);
        Assert.Equal("Succeeded",(await new ReadTools(client).Status(id,token)).State);
        Assert.True((await new SubmitTool(client).Run(id,"review workspace",token)).Ok);
        Assert.Single(await File.ReadAllLinesAsync(Path.Combine(scope.DirectoryPath,"calls.txt"),token));
    }

    [Fact]
    public async Task UncertainDispatchFencesWorkspaceUntilAuditedDecision()
    {
        using var scope = new WorkspaceFixture();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token=deadline.Token;
        await using var directory = await scope.Workspace.AcquirePrivateDirectoryAsync(default);
        await using var runtime=await LocalRuntime.OpenAsync(scope.Workspace,directory,token);
        Guid first=Guid.NewGuid(), second=Guid.NewGuid();
        Assert.True((await runtime.ExecuteAsync(new("run",first,"lose-response"),token)).Ok);
        LocalReply lost;
        do { await Task.Delay(20,token); lost=await runtime.ExecuteAsync(new("status",first),token); } while(!lost.Terminal);
        Assert.Equal("Unknown",lost.Certainty);
        Assert.Equal("result_unavailable",(await runtime.ExecuteAsync(new("result",first),token)).Error);
        var recovery=await runtime.ExecuteAsync(new("recovery",first),token);
        Assert.True(recovery.Revision>0);
        Assert.True((await runtime.ExecuteAsync(new("run",second,"waiting"),token)).Ok);
        Assert.Equal("Queued",(await runtime.ExecuteAsync(new("status",second),token)).State);
        Assert.Equal("confirmation_required",(await runtime.ExecuteAsync(new("confirm-ended",first),token)).Error);
        Assert.True((await runtime.ExecuteAsync(new("cancel",second),token)).Ok);
        var decision = new EndConfirmation(Guid.NewGuid(),recovery.Revision!.Value,"Test process exited","fixture");
        Assert.True((await runtime.ExecuteAsync(new("confirm-ended",first,Confirmation:decision),token)).Ok);
        Assert.Equal("Cancelled",(await runtime.ExecuteAsync(new("status",second),token)).State);
        Assert.NotEqual("Succeeded",(await runtime.ExecuteAsync(new("status",first),token)).State);
    }

    [Fact]
    public async Task PublicErrorsStayBounded()
    {
        using var scope=new WorkspaceFixture();
        Guid id=Guid.NewGuid();
        var client=new LocalClient(scope.Workspace);
        Assert.Equal("not_found",(await client.CallAsync(new("status",id),default)).Error);
        Assert.Equal("Stopped",(await client.CallAsync(new("host-stop"),default)).State);
        await using var directory = await scope.Workspace.AcquirePrivateDirectoryAsync(default);
        await using var rt=await LocalRuntime.OpenAsync(scope.Workspace,directory,default);
        Assert.Equal("invalid_id",(await rt.ExecuteAsync(new("status"),default)).Error);
        Assert.Equal("invalid_input",(await rt.ExecuteAsync(new("run",id," "),default)).Error);
        Assert.Equal("unknown_operation",(await rt.ExecuteAsync(new("other",id),default)).Error);
        Assert.Equal("not_found",(await rt.ExecuteAsync(new("result",id),default)).Error);
        Assert.Equal("no_recovery_case",(await rt.ExecuteAsync(new("recovery",id),default)).Error);
    }
}
