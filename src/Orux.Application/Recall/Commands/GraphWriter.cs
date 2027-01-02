using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Orux.Application.Recall.Commands;

internal sealed class GraphWriter(
    IGraphStore graph,
    IDiscoveryReader discovery,
    IConversationReader conversations,
    Catalog catalog)
{
    private sealed record Proposal(
        MemoryBody? Payload,
        string? Id,
        long ExpectedRevision,
        string[]? Sources,
        string? Finding,
        string? Scope,
        string? Uncertainty);

    internal void Capture(long sequence, string run, bool retain)
    {
        ExperienceProjection? turn = conversations.ExperiencePage(null, sequence, sequence, 1)
            .SingleOrDefault();
        if (turn == null)
            return;
        MemoryBody body = MemoryBody.FromExchange(turn.Message, turn.Reply, turn.Tools);
        GraphMemory node = Save(body, [sequence], retain, sequence: sequence);
        foreach (string key in graph.Consulted(run))
        {
            if (graph.Find(key, sequence) is { } target && target.Id != node.Id)
                graph.Connect(new(node.Id, target.Id, "consultation", "consulted during work"));
        }
    }

    internal GraphMemory Summarise(string text, GraphMemory? previous, long[] direct)
    {
        long[] sources = [.. previous?.Sources ?? [], .. direct];
        var body = new MemoryBody(
            "Conversation summary",
            $"Earlier exchanges from {GraphMemory.Address(direct[0])} to " +
                GraphMemory.Address(direct[^1]),
            text);
        GraphMemory node = Save(body, sources, true, direct: direct);
        if (previous != null)
            graph.Connect(new(node.Id, previous.Id, "provenance", "previous summary"));
        return node;
    }

    internal string Write(
        GraphOperationCommand command,
        JsonElement input,
        BrainReceipt item,
        long ceiling)
    {
        if (command.Method is not ("remember" or "encode"))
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
        graph.Expose(run, node.Id);
        return result;
    }

    private GraphMemory Apply(Proposal edit, JsonElement input, BrainReceipt item, long ceiling)
    {
        MemoryBody body = edit.Payload ?? new(edit.Scope!, edit.Uncertainty!, edit.Finding!);
        Dictionary<string, long> seen = graph.Reads(item.RunId!);
        bool worker = DiscoveryEvents.IsDiscovery(item.EventId);
        GraphMemory? prior = Prior(edit, ceiling, seen);
        AddWindow(item, worker, seen);
        string[] replace = Replacements(input);
        if (!worker && replace.Length != 0)
            throw new ApiError(403, "discovery_required");
        long[] sources = Dependencies(edit, prior, seen, ceiling, replace);
        GraphMemory node = Save(
            body,
            sources,
            !worker,
            prior: prior,
            authorize: candidate => ValidateReplacement(candidate, replace, ceiling, seen));
        foreach (string source in replace)
            graph.Retire(source, node.Id, node.Updated);
        return node;
    }

    private GraphMemory Save(
        MemoryBody body,
        long[] sources,
        bool protect,
        long? sequence = null,
        GraphMemory? prior = null,
        Action<GraphMemory>? authorize = null,
        long[]? direct = null)
    {
        string id = prior?.Id ?? GraphMemory.Address(sequence ?? graph.NextMemoryNumber());
        if (!body.Valid(id))
            throw new ApiError(422, "invalid_memory");
        ValidateText(body);
        long now = DiscoveryEvents.DiscoveryTime;
        var node = new GraphMemory(
            id,
            (prior?.Revision ?? 0) + 1,
            prior?.Created ?? now,
            now,
            protect,
            sources,
            body);
        authorize?.Invoke(node);
        graph.Save(node, direct);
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
        long ceiling,
        Dictionary<string, long> seen)
    {
        GraphMemory? prior = edit.Id == null ? null : Current(edit.Id, ceiling, seen);
        if (prior != null && (!prior.Editable(edit.ExpectedRevision) || graph.InUse(prior.Id)))
            throw new ApiError(409, "graph_conflict");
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
            seen.TryAdd(GraphMemory.Address(row.Seq), 1);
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
        GraphMemory candidate,
        string[] replace,
        long ceiling,
        Dictionary<string, long> seen)
    {
        foreach (MemoryArc link in candidate.Body.Links ?? [])
        {
            _ = Current(link.Id, ceiling, seen);
            if (replace.Contains(link.Id))
                throw new ApiError(422, "self_reference");
        }
        foreach (string key in replace)
        {
            GraphMemory source = Current(key, ceiling, seen);
            if (!source.Replaceable(candidate.Id, seen[key], candidate.Updated)
                || graph.InUse(key))
                throw new ApiError(409, "retention_protected");
        }
    }
}
