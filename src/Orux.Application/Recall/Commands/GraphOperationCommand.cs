using System.Text.Json;

namespace Orux.Application.Recall.Commands;

/// <summary>Processes one local graph tool call under the current activation.</summary>
public sealed record GraphOperationCommand(
    string Run,
    string Operation,
    string Method,
    string Input) : ICommand<string>;

internal sealed class GraphOperationHandler(
    IGraphStore graph,
    IDiscoveryReader discovery,
    IConversationReader conversations,
    ActivationReader activations,
    GraphWriter writer) : ISyncCommandHandler<GraphOperationCommand, string>
{
    /// <inheritdoc />
    public Result<string> Handle(GraphOperationCommand message, CancellationToken cancellation)
    {
        (BrainReceipt item, BrainSettings settings, bool external) =
            activations.Read(new(message.Run));
        if (external || settings.HistoryLimit == 0
            || settings.RecallLimit == 0)
            throw new ApiError(403, "graph_unavailable");
        bool worker = DiscoveryEvents.IsDiscovery(item.EventId);
        long ceiling = Boundary(item, worker);
        using JsonDocument input = JsonDocument.Parse(message.Input);
        if (input.RootElement.ValueKind != JsonValueKind.Object)
            throw new ApiError(422, "invalid_memory");
        if (!worker
            && message.Method is "directory" or "search_memory" or "read_memory" or "memory_tree")
        {
            var navigation = new MemoryNavigation(graph, conversations, message.Run, ceiling);
            return Result<string>.Success(navigation.Execute(
                message,
                input.RootElement,
                settings.RecallLimit));
        }
        string result = message.Method == "retrieveGraph"
            ? Recall(message.Run, input.RootElement, ceiling, Math.Min(4, settings.RecallLimit))
            : writer.Write(message, input.RootElement, item, ceiling);
        return Result<string>.Success(result);
    }

    private long Boundary(BrainReceipt item, bool worker)
    {
        if (worker)
            return discovery.WindowBoundary(item.RunId)
                ?? throw new ApiError(403, "inactive_window");
        if (!BrainInbox.IsOperatorEvent(item.EventId)
            || conversations.HasExplicitRoute(item.EventId))
            throw new ApiError(403, "graph_unavailable");
        return long.MaxValue;
    }

    private string Recall(string run, JsonElement input, long ceiling, int limit)
    {
        if (!input.TryGetProperty("query", out JsonElement value)
            || value.ValueKind != JsonValueKind.String)
            throw new ApiError(422, "invalid_query");
        string query = value.GetString()!.Trim();
        string? cursor = Fields.Text(input, "cursor", 128);
        List<GraphMemory> matches = [];
        if (query.StartsWith("open:", StringComparison.Ordinal))
        {
            if (graph.Find(query[5..].Trim(), ceiling) is { } node)
                matches.Add(node);
        }
        else
        {
            if (cursor != null)
                throw new ApiError(422, "invalid_cursor");
            if (query.StartsWith("search:", StringComparison.Ordinal))
                query = query[7..];
            matches = graph.Search(GraphDirectory.Terms(query), ceiling, limit);
        }
        GraphMemory[] nodes = matches.Select(n => GraphDirectory.Restore(conversations, n))
            .ToArray();
        MemoryPages result = MemoryPages.Build(
            nodes,
            cursor,
            node => GraphDirectory.Describe(graph, node, ceiling),
            MemoryPages.Budget);
        foreach (GraphMemory node in result.Complete(nodes, cursor))
            graph.Read(run, node);
        return JsonSerializer.Serialize(result, JsonSerializerOptions.Web);
    }
}
