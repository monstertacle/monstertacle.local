using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Monstertacle.Local;

[McpServerToolType]
internal sealed class CompletionTools(LocalClient client, SubscriptionAccess selection)
{
    [McpServerTool(Name = "local_events", ReadOnly = true), Description("Read a bounded page of completion metadata for the enrolled conversation, after its cursor.")]
    public Task<LocalReply> Events(long after, CancellationToken token) =>
        client.CallAsync(new("events", selection.Subscription) { Selection = selection with { After = after } }, token);
}

[McpServerToolType]
internal sealed class BoundSubmitTool(LocalClient client, SubscriptionAccess selection)
{
    [McpServerTool(Name = "local_run"), Description("Submit one task to the registered workspace from the enrolled conversation.")]
    public Task<LocalReply> Run(Guid id, string task, RequestContext<CallToolRequestParams> context, CancellationToken token)
    {
        if (context.Params?.Arguments?.Keys.Except(["id", "task"], StringComparer.Ordinal).Any() == true)
            return Task.FromResult(LocalReply.Fail(SubscriptionRegistry.Denied));
        if (context.Params?.Meta?["threadId"] is not JsonValue value || !value.TryGetValue<string>(out string? text)
            || !Guid.TryParse(text, out var thread) || thread == Guid.Empty)
            return Task.FromResult(LocalReply.Fail(SubscriptionRegistry.Denied));
        return client.CallAsync(new("run", id, task) { Selection = selection with { Thread = thread } }, token);
    }
}
