using System.Text;

namespace Monstertacle.Local.Tests;

public sealed class CliTests
{
    private const string Id = "12345678-1234-1234-1234-123456789abc";
    [Theory]
    [InlineData("run|--detach|--id|" + Id + "|--|--task", "run")]
    [InlineData("watch|" + Id, "watch")]
    [InlineData("mcp|--stdio|--workspace|/demo|--allow-run","mcp")]
    [InlineData("host-stop|--json","host-stop")]
    [InlineData("confirm-ended|" + Id + "|--revision|1|--decision|" + Id + "|--reason|done|--evidence|receipt","confirm-ended")]
    public void ParsesOperatorCommands(string input,string verb)
    {
        var parsed = CliOptions.Parse(input.Split('|'));
        Assert.Equal(verb,parsed.Command);
        if (verb == "run") { Assert.True(parsed.Detach); Assert.Equal("--task",parsed.Input); Assert.Equal(Guid.Parse(Id),parsed.Id); }
        if (verb == "mcp") Assert.True(parsed.AllowRun);
        if (verb == "confirm-ended") Assert.Equal(1,parsed.Confirmation!.Revision);
    }

    [Theory]
    [InlineData("other")] [InlineData("run")] [InlineData("result|bad")]
    [InlineData("host|--detach")] [InlineData("mcp|--stdio")] [InlineData("mcp|--workspace|/x")]
    [InlineData("host|--unknown")] [InlineData("host|--workspace")] [InlineData("host|--json|--json")]
    [InlineData("confirm-ended|" + Id)] [InlineData("run|--id|bad|task")]
    public async Task RefusesInvalidInvocation(string input) => Assert.Equal(2,await Program.Main(input.Split('|')));

    [Theory] [InlineData("--help")] [InlineData("-h")] [InlineData("--version")]
    public async Task InformationSucceeds(string arg) => Assert.Equal(0,await Program.Main([arg]));

    [Fact]
    public async Task ReadsBoundedUtf8Task()
    {
        using var valid = new MemoryStream(Encoding.UTF8.GetBytes("a\nβ"));
        Assert.Equal("a\nβ",await Program.ReadTaskAsync(valid,default));
        using var oversized = new MemoryStream(new byte[LocalProtocol.MaxInputBytes + 1]);
        await Assert.ThrowsAsync<ArgumentException>(()=>Program.ReadTaskAsync(oversized,default));
    }
}
