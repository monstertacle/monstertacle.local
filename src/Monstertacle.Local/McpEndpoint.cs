using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace Monstertacle.Local;

internal static class McpEndpoint
{
    internal static async Task ServeAsync(LocalClient client, bool allowRun, Stream input, Stream output, CancellationToken token, Guid? subscription = null)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { ContentRootPath = AppContext.BaseDirectory });
        builder.Services.AddLogging(log => log.ClearProviders());
        builder.Services.AddSingleton(client);
        var server = builder.Services.AddMcpServer().WithStreamServerTransport(input, output);
        if (subscription is { } id)
        {
            builder.Services.AddSingleton(new SubscriptionAccess(id));
            server.WithTools<CompletionTools>();
            if (allowRun) server.WithTools<BoundSubmitTool>();
        }
        else
        {
            server.WithTools<ReadTools>();
            if (allowRun) server.WithTools<SubmitTool>();
        }
        using var host = builder.Build();
        await host.RunAsync(token);
    }
}

[McpServerToolType]
internal sealed class ReadTools(LocalClient client)
{
    [McpServerTool(Name = "local_status", ReadOnly = true), Description("Inspect a previously submitted request in the configured workspace.")]
    public Task<LocalReply> Status(Guid id, CancellationToken token) => client.CallAsync(new("status", id), token);

    [McpServerTool(Name = "local_result", ReadOnly = true), Description("Read the confirmed complete text and SHA-256 of a workspace request.")]
    public Task<LocalReply> Result(Guid id, CancellationToken token) => client.CallAsync(new("result", id), token);
}

[McpServerToolType]
internal sealed class SubmitTool(LocalClient client)
{
    [McpServerTool(Name = "local_run"), Description("Submit one task to the fixed trusted workspace. Retain the UUID for lookup and identical retries.")]
    public Task<LocalReply> Run(Guid id, string task, CancellationToken token, Guid? after = null)
        => client.CallAsync(new("run", id, task, After: after), token);
}
