using System.Security.Cryptography;
using System.Text;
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
    Catalog catalog) : ISyncCommandHandler<GraphOperationCommand, string>
{
    /// <inheritdoc />
    public Result<string> Handle(GraphOperationCommand message, CancellationToken cancellation)
    {
        (BrainReceipt item, BrainSettings settings, bool external) =
            activations.Read(new(message.Run));
        if (!DiscoveryEvents.Unified || external || settings.HistoryLimit == 0
            || settings.RecallLimit == 0)
            throw new ApiError(403, "graph_unavailable");
        bool worker = DiscoveryEvents.IsDiscovery(item.EventId);
        long ceiling = Boundary(item, worker);
        using JsonDocument input = JsonDocument.Parse(message.Input);
        if (input.RootElement.ValueKind != JsonValueKind.Object)
            throw new ApiError(422, "invalid_memory");
        if (DiscoveryEvents.Navigation && !worker
            && message.Method is "directory" or "search_memory" or "read_memory")
        {
            var navigation = new MemoryNavigation(graph, conversations, message.Run, ceiling);
            return Result<string>.Success(navigation.Execute(
                message,
                input.RootElement,
                settings.RecallLimit));
        }
        string result = message.Method == "retrieveGraph"
            ? Recall(message.Run, input.RootElement, ceiling, Math.Min(4, settings.RecallLimit))
            : new GraphWriter(graph, discovery, catalog).Write(
                message,
                input.RootElement,
                item,
                ceiling);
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
        List<GraphMemory> matches = [];
        if (query.StartsWith("open:", StringComparison.Ordinal))
        {
            if (graph.Find(query[5..].Trim(), ceiling) is { } node)
                matches.Add(node);
        }
        else
        {
            if (query.StartsWith("search:", StringComparison.Ordinal))
                query = query[7..];
            matches = graph.Search(GraphDirectory.Terms(query), ceiling, limit);
        }
        foreach (GraphMemory node in matches)
            graph.Read(run, node);
        return JsonSerializer.Serialize(
            new { documents = matches.Select(n => GraphDirectory.Full(graph, n, ceiling)) },
            JsonSerializerOptions.Web);
    }
}

internal sealed class GraphWriter(IGraphStore graph, IDiscoveryReader discovery, Catalog catalog)
{
    private sealed record Proposal(
        MemoryBody? Payload,
        string? Id,
        long ExpectedRevision,
        string[]? Sources,
        string? Finding,
        string? Scope,
        string? Uncertainty);

    internal string Write(
        GraphOperationCommand command,
        JsonElement input,
        BrainReceipt item,
        long ceiling)
    {
        if (command.Method is not ("remember" or "encode") || command.Input.Length > 16384)
            throw new ApiError(422, "invalid_memory");
        catalog.Secrets.Reject(command.Input);
        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(command.Input)));
        string run = command.Run;
        if (graph.Receipt(run, command.Operation, digest) is { } saved)
            return saved.Length == 0 ? throw new ApiError(409, "graph_conflict") : saved;
        Proposal proposal = input.Deserialize<Proposal>(JsonSerializerOptions.Web)
            ?? throw new ApiError(422, "invalid_memory");
        GraphMemory node = Apply(proposal, input, item, ceiling);
        string result = JsonSerializer.Serialize(
            new { node.Id, node.Revision, persisted = true },
            JsonSerializerOptions.Web);
        graph.Record(run, command.Operation, digest, result);
        if (DiscoveryEvents.Navigation)
            graph.Expose(run, node.Id);
        else
            graph.Read(run, node);
        return result;
    }

    private GraphMemory Apply(Proposal edit, JsonElement input, BrainReceipt item, long ceiling)
    {
        string id = edit.Id ?? Guid.NewGuid().ToString("N");
        MemoryBody body = edit.Payload ?? new(edit.Scope!, edit.Uncertainty!, edit.Finding!);
        if (!body.Valid(id))
            throw new ApiError(422, "invalid_memory");
        ValidateText(body);
        Dictionary<string, long> seen = graph.Reads(item.RunId!);
        bool worker = DiscoveryEvents.IsDiscovery(item.EventId);
        long now = DiscoveryEvents.DiscoveryTime;
        GraphMemory? prior = Prior(edit, id, ceiling, seen);
        AddWindow(item, worker, seen);
        string[] replace = Replacements(input);
        if (!worker && replace.Length != 0)
            throw new ApiError(403, "discovery_required");
        long[] sources = Dependencies(edit, prior, seen, ceiling, replace);
        ValidateReplacement(id, replace, body, ceiling, seen, now);
        var node = new GraphMemory(
            id,
            (prior?.Revision ?? 0) + 1,
            prior?.Created ?? now,
            now,
            !worker,
            sources,
            body);
        graph.Save(node);
        foreach (string source in replace)
            graph.Retire(source, id, now);
        return node;
    }

    private void ValidateText(MemoryBody body)
    {
        catalog.Secrets.Reject(body.Title);
        catalog.Secrets.Reject(body.Description);
        catalog.Secrets.Reject(body.Content);
        foreach (MemoryArc link in body.Links ?? [])
            catalog.Secrets.Reject(link.Description);
    }

    private GraphMemory? Prior(
        Proposal edit,
        string id,
        long ceiling,
        Dictionary<string, long> seen)
    {
        GraphMemory? prior = edit.Id == null ? null : Current(id, ceiling, seen);
        if (prior != null && (!prior.Editable(edit.ExpectedRevision) || graph.InUse(id)))
            throw new ApiError(409, "graph_conflict");
        if (prior != null && id.StartsWith('m'))
            throw new ApiError(409, "merge_original_instead");
        return prior;
    }

    private static string[] Replacements(JsonElement input) =>
        input.TryGetProperty("payload", out JsonElement body)
            && body.ValueKind == JsonValueKind.Object
            && body.TryGetProperty("replace", out JsonElement ids)
            ? ids.Deserialize<string[]>() ?? [] : [];

    private void AddWindow(BrainReceipt item, bool worker, Dictionary<string, long> seen)
    {
        if (!worker)
            return;
        string key = DiscoveryEvents.DiscoveryItem(item.EventId);
        foreach (ExperienceProjection row in discovery.WindowMembers(key, 24))
            seen.TryAdd($"m{row.Seq}", 1);
    }

    private GraphMemory Current(string id, long ceiling, Dictionary<string, long> seen)
    {
        if (string.IsNullOrWhiteSpace(id) || graph.Find(id, ceiling) is not { } node
            || node.Id != id || seen.GetValueOrDefault(id) != node.Revision)
            throw new ApiError(409, "open_current_memory");
        return node;
    }

    private long[] Dependencies(
        Proposal edit,
        GraphMemory? prior,
        Dictionary<string, long> seen,
        long ceiling,
        string[] replace)
    {
        HashSet<long> sources = new(prior?.Sources ?? []);
        if (ceiling != long.MaxValue && edit.Sources is not { Length: > 0 })
            throw new ApiError(422, "sources_required");
        foreach (string key in (edit.Sources ?? []).Union(replace))
            sources.UnionWith(Current(key, ceiling, seen).Sources);
        return sources.Order().ToArray();
    }

    private void ValidateReplacement(
        string id,
        string[] replace,
        MemoryBody body,
        long ceiling,
        Dictionary<string, long> seen,
        long now)
    {
        foreach (MemoryArc link in body.Links ?? [])
        {
            _ = Current(link.Id, ceiling, seen);
            if (replace.Contains(link.Id))
                throw new ApiError(422, "self_reference");
        }
        foreach (string key in replace)
        {
            GraphMemory source = Current(key, ceiling, seen);
            if (!source.Replaceable(id, seen[key], now) || graph.InUse(key))
                throw new ApiError(409, "retention_protected");
        }
    }
}
