using System.Text.Json;

namespace Orux.Application.Recall.Commands;

internal sealed class MemoryNavigation(IGraphStore graph, string run, long ceiling)
{
    private readonly List<GraphMemory> delivered = [];
    private readonly Dictionary<string, long> seen = graph.Reads(run);

    internal string Execute(GraphOperationCommand command, JsonElement input, int limit)
    {
        object result = command.Method switch
        {
            "directory" => Directory(input),
            "search_memory" => Search(input, command.Operation, Math.Min(limit, 3)),
            "read_memory" => Read(input, command.Operation),
            _ => throw new ApiError(422, "invalid_memory"),
        };
        string text = JsonSerializer.Serialize(result, JsonSerializerOptions.Web);
        string digest = RecallTracking.RecallDigest(text);
        foreach (GraphMemory node in delivered)
            graph.Track(run, command.Operation, digest, node);
        return text;
    }

    private bool Directory(JsonElement input)
    {
        // The provider budget can displace additional turns after orientation.
        if (DiscoveryEvents.Immediate && input.TryGetProperty("recent", out JsonElement turns))
        {
            foreach (JsonElement turn in turns.EnumerateArray())
                graph.Expose(run, turn.GetProperty("memoryId").GetString()!);
        }
        foreach (JsonElement card in input.GetProperty("memoryIndex").EnumerateArray())
            graph.Expose(run, card.GetProperty("id").GetString()!);
        if (input.TryGetProperty("compacted", out JsonElement compacted)
            && compacted.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonElement key in compacted.GetProperty("memories").EnumerateArray())
            {
                if (graph.Find(key.GetString()!, ceiling) != null)
                    graph.Expose(run, key.GetString()!);
            }
        }
        return true;
    }

    private object Search(JsonElement input, string operation, int limit)
    {
        string query = Fields.Text(input, "query", 1024)
            ?? throw new ApiError(422, "invalid_query");
        long cursor = Fields.Number(input, "cursor", 0);
        if (cursor > int.MaxValue - limit)
            throw new ApiError(422, "invalid_cursor");
        List<GraphMemory> page = graph.Search(
            GraphDirectory.Terms(query),
            ceiling,
            limit + 1,
            (int)cursor);
        object[] cards = page.Take(limit).Select(Preview).ToArray();
        graph.Access(run, operation, "search_memory", cards.Length);
        return new { cards, nextCursor = page.Count > limit ? cursor + limit : (long?)null };
    }

    private object Preview(GraphMemory node)
    {
        graph.Expose(run, node.Id);
        return new
        {
            node.Id,
            node.Body.Title,
            node.Body.Description,
            visited = seen.GetValueOrDefault(node.Id) == node.Revision,
        };
    }

    private object Read(JsonElement input, string operation)
    {
        if (!input.TryGetProperty("ids", out JsonElement ids)
            || ids.ValueKind != JsonValueKind.Array || ids.GetArrayLength() is < 1 or > 4)
            throw new ApiError(422, "use_one_to_four_known_ids");
        GraphMemory[] nodes = ids.EnumerateArray().Select(Resolve).DistinctBy(n => n.Id).ToArray();
        bool refresh = input.TryGetProperty("refresh", out JsonElement flag)
            && flag.ValueKind == JsonValueKind.True;
        List<GraphMemory> fresh = [];
        List<string> previous = [];
        foreach (GraphMemory node in nodes)
        {
            if (!refresh && graph.Present(run, node))
                previous.Add(node.Id);
            else
                fresh.Add(node);
            seen[node.Id] = node.Revision;
            graph.Expose(run, node.Id);
            graph.Read(run, node);
        }
        graph.Access(run, operation, "read_memory", fresh.Count);
        return new { documents = fresh.Select(Document).ToArray(), alreadyInContext = previous };
    }

    private GraphMemory Resolve(JsonElement key)
    {
        if (key.ValueKind == JsonValueKind.String && key.GetString() is { Length: <= 80 } id
            && graph.Known(run, id) && graph.Find(id, ceiling) is { } node)
            return node;
        throw new ApiError(422, "use_known_memory_ids");
    }

    private object Document(GraphMemory node)
    {
        delivered.Add(node);
        List<object> links = [];
        HashSet<string> emitted = [node.Id];
        foreach (MemoryRelationship edge in graph.Neighbours(node.Id, ceiling))
        {
            bool forward = edge.Source == node.Id;
            string other = forward ? edge.Target : edge.Source;
            if (!emitted.Add(other) || graph.Find(other, ceiling) is not { } target)
                continue;
            graph.Expose(run, target.Id);
            links.Add(new
            {
                target.Id,
                target.Body.Title,
                target.Body.Description,
                visited = seen.GetValueOrDefault(target.Id) == target.Revision,
                direction = forward ? "out" : "in",
                relationship = edge.Label,
                edge.Kind,
            });
        }
        return new
        {
            node.Id,
            node.Revision,
            node.Body.Title,
            node.Body.Description,
            node.Body.Content,
            node.Updated,
            links,
        };
    }
}
